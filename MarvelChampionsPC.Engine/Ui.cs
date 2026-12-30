using System;
using System.Collections.Generic;

namespace MarvelChampionsPC.Engine
{
    /// <summary>선택지 하나.</summary>
    public sealed class Choice
    {
        public string Label { get; set; } = "";
        public string Detail { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public object Tag { get; set; }
        public string CardCode { get; set; }
        /// <summary>탭 카드 선택 창에서 이 선택지가 속한 탭 이름(예: 이벤트/업그레이드). 비면 탭 없음.</summary>
        public string Group { get; set; } = "";

        /// <summary>탭 아래 성향 필터 탭 이름(예: 공격/보호). 비면 필터 없음(역할 빌딩).</summary>
        public string SubGroup { get; set; } = "";

        /// <summary>
        /// v2.0.1 — 선택지에 딸린 엔진 쪽 객체(ReactionOffer 등).
        /// Tag 는 UI 가 '어떤 카드를 눌렀는지' 찾는 데 쓰고, 엔진은 이 값을 쓴다.
        /// (난입을 모두 '손패에서 난입 가능' 방식으로 통일하면서, Tag 에 카드를 넣어도
        ///  엔진이 원래 객체를 잃지 않게 분리했다.)
        /// </summary>
        public object Data { get; set; }

        /// <summary>
        /// v2.0 Phase 4 — 이 선택지가 가리키는 플레이어(0-based). -1 이면 플레이어와 무관하다.
        /// UI 는 고른 선택지의 이 값으로 그 플레이어의 플레이매트로 자동 전환한다(DUO_SPEC 8.1 D-4).
        /// </summary>
        public int PlayerIndex { get; set; } = -1;

        public Choice() { }
        public Choice(string label) { Label = label; }
        public Choice(string label, string detail) { Label = label; Detail = detail; }
        public Choice(string label, string detail, object tag) { Label = label; Detail = detail; Tag = tag; }
    }

    /// <summary>선택 요청의 처리 방식. UI가 팝업 대신 보드에서 직접 받을지 결정한다.</summary>
    public enum ChoiceMode
    {
        /// <summary>일반 선택 팝업.</summary>
        Dialog,
        /// <summary>보드의 적(빌런·하수인)을 직접 클릭.</summary>
        TargetEnemy,
        /// <summary>보드의 음모(메인·부가)를 직접 클릭.</summary>
        TargetScheme,
        /// <summary>보드의 캐릭터(히어로·동료)를 직접 클릭.</summary>
        TargetCharacter,
        /// <summary>손패의 카드를 직접 클릭(버리기 등) — 안내 바에 취소 버튼을 둔다.</summary>
        TargetHand,
        /// <summary>빌런의 공격 — 막을 카드를 직접 클릭하거나 '그냥 맞기'.</summary>
        Defense,
        /// <summary>조우 카드 공개 — 가운데에 카드가 뜨고 클릭하면 닫힌다.</summary>
        EncounterReveal,
        /// <summary>난입 기회 — 손패의 난입 카드를 클릭하면 곧바로 발동한다(여러 장이면 클릭한 장이 쓰인다).</summary>
        Interrupt
    }

    /// <summary>방어 창에 함께 적는 부스트 카드의 ★ 능력 한 건(카드명 + boostText 원문).</summary>
    public sealed class BoostStarNote
    {
        public string CardName { get; set; } = "";
        public string Text { get; set; } = "";
    }

    /// <summary>UI에 띄우는 질문.</summary>
    public sealed class ChoicePrompt
    {
        public string Title { get; set; } = "선택";
        public string Message { get; set; } = "";
        public List<Choice> Options { get; } = new List<Choice>();
        public string PreviewCode { get; set; }
        private bool _cancelable = true;
        /// <summary>
        /// 취소할 수 있는가. CancelLabel을 null로 둔 창은 "반드시 골라야 한다"는
        /// 뜻으로 쓰여 왔는데(새롭고 개선된·사기 진작·폭탄 피해 분배 등),
        /// Cancelable 기본값이 true라 모바일에 취소 버튼이 뜨고 취소하면
        /// 첫 후보/기본값이 대신 적용됐다(2026-12-18). 문구가 없으면
        /// 취소 자체가 없는 것으로 본다.
        /// </summary>
        public bool Cancelable
        {
            get => _cancelable && CancelLabel != null;
            set => _cancelable = value;
        }
        public ChoiceMode Mode { get; set; } = ChoiceMode.Dialog;

        /// <summary>
        /// 선택지가 전부 비활성이어도 카드 선택 창으로 보여 준다.
        /// 덱 맨 위 탐색처럼 '본 카드 자체'를 확인시켜야 하는 창용 — 조건에 맞는
        /// 카드가 없으면 전 옵션이 비활성이 되는데, 그때 반응 창으로 보내면
        /// 본 카드가 화면에 하나도 안 보인다(제시카 드류의 아파트 실기 제보).
        /// </summary>
        public bool ForceCardChoice { get; set; }

        /// <summary>
        /// 선택지가 손패 카드다(턴 종료 손패 버림 등) — UI 는 손패에 있는 카드 모양 그대로
        /// 보여 준다. 동료(체력 있음)만 길고 나머지 카드는 짧게 잘리던 카드 선택 창 양식과 달리,
        /// 모든 카드를 손패와 같은 크기·같은 잘라내기로 통일한다.
        /// </summary>
        public bool HandCards { get; set; }

        /// <summary>취소 버튼 문구(예: 난입 안 함).</summary>
        public string CancelLabel { get; set; } = "취소";

        /// <summary>
        /// v2.0 Phase 4 — 이 창이 대상으로 삼는 플레이어(0-based). -1 이면 특정 플레이어가 없다.
        /// 듀오 UI 는 이 값이 있으면 창을 띄우기 전에 그 플레이어의 플레이매트로 자동 전환한다
        /// (방어 창 · 조우 카드 공개 · "각 플레이어" 효과). DUO_SPEC 8.1 D-4.
        /// </summary>
        public int PlayerIndex { get; set; } = -1;

        /// <summary>PlayerIndex 의 표시 이름(예: "플레이어 2"). 없으면 빈 문자열.</summary>
        public string PlayerLabel { get; set; } = "";

        /// <summary>보드 클릭으로 UI가 직접 골라 준 카드(있으면 엔진이 이 값을 우선 사용).</summary>
        public Card PickedCard { get; set; }

        /// <summary>
        /// v3.5 — 게임 종료 뒤에도 반드시 플레이어에게 물어야 하는 선택(캠페인 보상 등).
        /// 켜지 않으면 게임이 끝난 뒤의 Choice 는 창을 띄우지 않고 마지막 선택지를 돌려준다.
        /// 테스트 모드에서 빌런을 처치해 Win() 이 끝난 뒤 캠페인 보상 창이 뜨지 않고 4번째 카드가
        /// 자동으로 들어가던 버그의 수정.
        /// </summary>
        public bool AfterGame { get; set; }

        /// <summary>공격 피해처럼 화면에 크게 보여 줄 수치.</summary>
        public int Amount { get; set; }

        /// <summary>방어 선택에서 보여 줄 최종 방어력(기본+효과 반영).</summary>
        public int Defense { get; set; }

        /// <summary>공격·암약의 기본값(부스트 제외). 반응 창에 '공격 + 부스트 = 최종'을 보여 준다(v1.8.3).</summary>
        public int BaseAmount { get; set; }
        /// <summary>이번 활성화의 부스트 아이콘 합.</summary>
        public int BoostIcons { get; set; }
        /// <summary>방어 선택 시점에 뒷면으로 주어진 부스트 카드 장수.</summary>
        public int BoostCardCount { get; set; }
        /// <summary>반응 창 계산 줄의 첫 낱말 — 공격 / 암약.</summary>
        public string AttackWord { get; set; } = "공격";

        /// <summary>방어 창 위에 크게 띄우는 제목 — "빌런 공격!" 또는 "하수인 공격!"(v1.8.3).</summary>
        public string AttackTitle { get; set; } = "";

        /// <summary>
        /// 방어 창에 함께 보여 줄 공격자 카드 코드·이름(2026-12-18) — 누가
        /// 공격하는지 창만 봐서는 알 수 없다는 제보로, 모바일 방어 창 옆에
        /// 공격자 카드 커팅 이미지를 작게 붙인다. 이름 텍스트 매칭이 아니라
        /// 실제 공격자 인스턴스에서 채운다.
        /// </summary>
        public string AttackerCode { get; set; } = "";
        public string AttackerName { get; set; } = "";

        /// <summary>반응 창에 '공격 + 부스트 = 최종' 계산 줄을 보여 줄 수 있는가.</summary>
        public bool ShowBoostMath => BoostIcons > 0 && Amount > 0;

        /// <summary>공격자/출처 이름.</summary>
        public string SourceName { get; set; } = "";

        /// <summary>
        /// 이 선택을 요구한 효과의 출처 카드 이름(2026-12-17) — 실제 발동 카드에서
        /// 추적해 채운다(Game.EffectScope / PreviewCode). UI는 창 맨 위에
        /// "카드 이름!"으로 보여 준다. 이름 텍스트 매칭으로 만들지 않는다.
        /// </summary>
        public string EffectSource { get; set; } = "";
        /// <summary>출처 카드 코드(있으면). 카드 그림·상세 연결용.</summary>
        public string EffectSourceCode { get; set; } = "";
        /// <summary>무슨 일이 일어나는지 한 줄 요약(예: "음모에서 위협 3을 제거합니다.").</summary>
        public string EffectSummary { get; set; } = "";

        /// <summary>
        /// 방어 창에 함께 보여 줄 이번 공격 부스트 카드들의 ★ 능력.
        /// 부스트 창을 지나쳐도 방어 선언 시점에 다시 확인할 수 있게 엔진이 채운다.
        /// (★ 능력이 취소됐거나 이번 공격의 부스트가 아니면 비어 있다.)
        /// </summary>
        public List<BoostStarNote> BoostStars { get; } = new List<BoostStarNote>();

        /// <summary>
        /// 조우 단계 공개 멘트 — 이번 조우 단계에서 몇 번째 공개인지 / 전체 장수.
        /// 기존 뒷면·기본·수렁·쇄도를 모두 세며, 쇄도로 늘어나면 전체 장수도 늘어난다.
        /// 0 이면 표시하지 않는다(조우 단계 밖의 공개).
        /// </summary>
        public int EncounterIndex { get; set; }
        public int EncounterTotal { get; set; }
        /// <summary>이 카드가 추가 공개되는 사유 — "수렁" / "쇄도!" 등. 기본·기존 뒷면은 빈 문자열.</summary>
        public string EncounterReason { get; set; } = "";

        /// <summary>함께 크게 보여 줄 추가 카드 코드(2페이즈 연출 등).</summary>
        public List<string> ExtraCodes { get; } = new List<string>();

        // ── v1.9.9 — 난입! 창의 다중 선택

        /// <summary>
        /// 이 창에서 여러 장을 한 번에 골라 쓸 수 있는가(난입 창).
        /// 켜면 UI 는 카드를 클릭으로 토글해 고르고 [사용] 한 번으로 모두 쓴다.
        /// </summary>
        public bool AllowMulti { get; set; }

        /// <summary>UI 가 체크한 선택지 번호들 — 여럿을 한 번에 쓰기로 했을 때 채워진다.</summary>
        public List<int> MultiPicked { get; } = new List<int>();

        /// <summary>여러 장을 고른 상태인가(비어 있으면 예전처럼 단일 선택 결과를 쓴다).</summary>
        public bool HasMultiPick => MultiPicked != null && MultiPicked.Count > 0;

        /// <summary>다중 선택 확정 버튼 문구(예: 손패 버림의 '버린다'). 비면 UI 기본값.</summary>
        public string ConfirmLabel { get; set; } = "";

        /// <summary>아무것도 고르지 않았을 때 확정 버튼 문구(예: '넘기기'). 비면 ConfirmLabel 을 그대로 쓴다.</summary>
        public string EmptyConfirmLabel { get; set; } = "";

        /// <summary>다중 선택에서 확정하려면 최소 몇 장을 골라야 하는가(손패 초과 버림의 초과분). 0이면 제한 없음.</summary>
        public int MultiMinPick { get; set; }

        /// <summary>
        /// 탭으로 나뉜 카드 선택 창(뮤턴트 제네시스 역할 빌딩) — 선택지의
        /// <see cref="Choice.Group"/> 별로 탭을 만들고, 카드는 덱빌딩 풀과 같은
        /// 크기(PC 폭 126 · 모바일 60×84)로 쭉 나열한다. 확정 버튼은 아래 가운데.
        /// </summary>
        public bool TabbedCards { get; set; }

        /// <summary>탭(그룹)마다 고를 수 있는 최대 장수. 0이면 제한 없음. 역할 빌딩은 탭마다 1장.</summary>
        public int GroupPickLimit { get; set; }

        /// <summary>
        /// 다중 선택 확정 버튼으로 답했는가 — 아무것도 고르지 않고 확정하면
        /// MultiPicked 가 비어 있어, 단일 선택 폴백(봇·테스트 기본 응답)과
        /// 구분하려고 UI가 켠다.
        /// </summary>
        public bool MultiAnswered { get; set; }

        /// <summary>
        /// 잔존 근사 14(2026-12-26) — 쉬는 시간(44046) 타이머 창인가.
        /// 켜면 UI는 경과 시간과 현재 회복량(1분당 1)을 실시간으로 보여 주고
        /// [회복한다] 버튼만 둔다. 누른 시점의 경과 초를
        /// <see cref="TimerElapsedSeconds"/>에 실어 돌려준다.
        /// </summary>
        public bool BreakTimer { get; set; }

        /// <summary>타이머 창에서 UI가 재서 돌려주는 경과 초(미측정 -1).</summary>
        public int TimerElapsedSeconds { get; set; } = -1;

        public ChoicePrompt Add(string label, object tag = null, string detail = null, bool enabled = true, int playerIndex = -1)
        {
            // v3.7 (3-3) — 카드에 적힌 효과만 선택지로 보여 준다: 취소 버튼과 똑같은 문구의 선택지는 중복이므로 넣지 않는다.
            //  (예: '무모한 계획'의 '그냥 낸다' + 취소 '그냥 낸다'. 취소는 Choose 가 -1 로 돌려주므로 결과가 같다.)
            if (Cancelable && label != null && label.Trim() == (CancelLabel ?? "").Trim()) return this;
            Options.Add(new Choice(label, detail ?? "", tag) { Enabled = enabled, PlayerIndex = playerIndex });
            return this;
        }

        /// <summary>태그 문자열로 선택지 index 를 찾는다(없으면 -1).</summary>
        public int IndexOfTag(string tag)
        {
            for (int i = 0; i < Options.Count; i++)
                if (Options[i].Tag is string s && s == tag) return i;
            return -1;
        }
    }

    /// <summary>결제에 쓸 수 있는 자원 한 단위.</summary>
    public sealed class ResourceOption
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string Type { get; set; } = "wild";     // mental / physical / energy / wild
        public int Value { get; set; } = 1;
        public Card Card { get; set; }
        public string Source { get; set; } = "hand";  // hand / webshooter / scientist
        /// <summary>v3.6 — 다른 플레이어가 대납하는 자원이면 그 플레이어의 자리(0-based), 아니면 -1.</summary>
        public int HelpFromIndex { get; set; } = -1;
        /// <summary>v3.6 — 이 자원을 빌려 준 플레이어(대납). 없으면 null.</summary>
        public PlayerState HelpFrom { get; set; }
    }

    /// <summary>결제 요청.</summary>
    public sealed class PaymentRequest
    {
        /// <summary>멀티 0단계 — 이 결제 창의 주인(0-based). -1 이면 활성 플레이어.</summary>
        public int PlayerIndex { get; set; } = -1;
        /// <summary>멀티 M-7 — 대납 선택지가 실려 [요청하기] 대상인 결제인가.</summary>
        public bool HelpRequestAllowed { get; set; }
        public string Title { get; set; } = "비용 지불";
        public string Message { get; set; } = "";
        public string CardKo { get; set; } = "";
        public CardDef Card { get; set; }
        /// <summary>
        /// 실제로 내야 하는 최종 비용 — 헬리캐리어 등 모든 비용 감소가 이미 반영된 값이다.
        /// UI 는 이 값을 그대로 요구해야 하며, 여기서 할인을 또 빼면 이중 할인이 된다
        /// (UX 2차 섹션 5: 거미줄 날아차기 3 -&gt; 헬리캐리어 -1 = 2인데 모바일 결제창이
        /// Discount 를 한 번 더 빼서 1로 계산하던 버그).
        /// </summary>
        public int Cost { get; set; }
        /// <summary>
        /// 폐기 예정 — 항상 0이다. 예전에는 헬리캐리어 할인액을 실어 보냈으나 Cost 에 이미
        /// 반영돼 있어 UI 가 또 빼는 이중 할인의 원인이 됐다. 표시용 할인액은 DiscountInfo 를 쓴다.
        /// </summary>
        public int Discount { get; set; }
        /// <summary>표시 전용 — Cost 에 이미 반영된 헬리캐리어 할인액("(헬리캐리어 -1)" 표기용). 절대 Cost 에서 또 빼지 않는다.</summary>
        public int DiscountInfo { get; set; }
        public List<ResourceOption> Options { get; } = new List<ResourceOption>();
        public bool RequirePhysical { get; set; }
        public int PhysicalNeeded { get; set; }
        /// <summary>에너지 자원만 요구한다(캡틴 마블 재충전 등).</summary>
        public bool RequireEnergy { get; set; }
        public int EnergyNeeded { get; set; }
        /// <summary>특정 자원을 하나씩 요구한다(예: "emp" = 에너지·정신·육체 각 1).</summary>
        public string RequireMix { get; set; } = "";
        public string CancelLabel { get; set; } = "취소";
        /// <summary>
        /// 결제를 취소할 수 있는가. CancelLabel이 null이면 취소 불가
        /// (음파 폭발처럼 다른 선택지가 없어 반드시 내야 하는 결제).
        /// 모바일은 빈 공간 탭이 취소라, 이 값이 false면 그 탭도 막아야 한다.
        /// </summary>
        public bool Cancelable => CancelLabel != null;
        /// <summary>확인 버튼 문구(에너지 채널 등 여러 개를 고르는 결제).</summary>
        public string ConfirmLabel { get; set; } = "지불하기";
        /// <summary>정해진 비용 없이 원하는 만큼(최소 MinAmount) 지불한다 — 에너지 채널의 X개 소비.</summary>
        public bool OpenAmount { get; set; }
        public int MinAmount { get; set; } = 1;
        /// <summary>
        /// 헬리캐리어 등 '행동(Action) 비용 감소'를 쓸 수 있는가.
        /// v1.8.7 — 기본값을 false 로 바꿨다. 행동 능력은 플레이어 단계의 행동 타이밍에만 발동하므로,
        /// 카드를 플레이하는 결제(PlayCardCore)에서만 true 로 켠다. 빌런 단계·난입·반응 결제 창에는 뜨지 않는다.
        /// </summary>
        public bool DiscountAllowed { get; set; } = false;
        /// <summary>지금 내려는 카드 자신 — 결제 대상에서 제외되어야 한다.</summary>
        public Card PlayingCard { get; set; }
    }

    /// <summary>결제 결과.</summary>
    public sealed class PaymentResult
    {
        /// <summary>멀티 M-7 — 이 결제에서 대납(Source == "help")으로 낸 자원의 합.</summary>
        public int HelpTotal
        {
            get
            {
                int t = 0;
                foreach (ResourceOption o in Used) if (o != null && o.Source == "help") t += o.Value;
                return t;
            }
        }
        public bool Cancelled { get; set; }
        /// <summary>결제 중에 사용한 비용 감소(헬리캐리어 등).</summary>
        public int Discount { get; set; }
        public List<ResourceOption> Used { get; } = new List<ResourceOption>();
        public int Total => Sum();
        public bool HasType(string t)
        {
            foreach (ResourceOption o in Used)
            {
                if (o.Type == t || o.Type == "wild") return true;
            }
            return false;
        }
        public int CountPhysical()
        {
            int n = 0;
            foreach (ResourceOption o in Used) if (o.Type == "physical") n += o.Value;
            return n;
        }
        private int Sum()
        {
            int t = 0;
            foreach (ResourceOption o in Used) t += o.Value;
            return t;
        }
    }

    public enum AnimKind
    {
        Shake, Flash, Banner, BigBanner,
        /// <summary>빌런이 부웅 떠오르며 붉은 테두리 — 공격 예고.</summary>
        Charge,
        /// <summary>공격자가 대상에게 날아가 타격.</summary>
        Strike,
        /// <summary>부착물이 대상에게 날아가 장착.</summary>
        Attach,
        /// <summary>화면 중앙에 조우 카드가 뒤집혀 등장.</summary>
        EncounterReveal,
        /// <summary>변신 연출.</summary>
        Transform,
        /// <summary>상태이상(기절!/혼란!) — 화면 가운데 큰 글자(v1.8.3).</summary>
        Status,
        /// <summary>아군 히어로 카드가 스킬로 날아가 때리는 연출.</summary>
        HeroStrike,
        /// <summary>카드가 사라지는 연출(페이드/축소).</summary>
        Destroy,
        /// <summary>v1.9.10 — 플레이어 단계 ↔ 빌런 단계가 넘어갈 때 화면 가운데 '단계전환!' 을 약 1초 크게 띄우는 연출.</summary>
        PhaseChange,
        /// <summary>
        /// 실제 피해가 들어간 순간 — 대상 위에 피해 숫자 팝업 + 흔들림/번쩍임/화면 흔들림.
        /// text 는 피해량(강한 피해는 "!" 접두). DealDamage·MoveDamage·결과 피해 등
        /// 모든 피해 경로가 이 하나로 통일된다(돌진 충돌 연출과 이중 재생 방지).
        /// </summary>
        Damage,
        /// <summary>강인함이 피해를 막은 순간 — 방패 깨짐 연출 + "0". text 는 막은 피해량.</summary>
        ToughBreak,
        /// <summary>격파된 순간 — 카드가 부서지며 사라지는 연출(버리기 페이드와 구분). text 는 카드 코드.</summary>
        Defeat,
        /// <summary>플레이어 덱 재셔플 연출.</summary>
        PlayerShuffle,
        /// <summary>조우 덱 재셔플 연출.</summary>
        EncounterShuffle
    }

    /// <summary>엔진이 UI에 요구하는 것들.</summary>
    public interface IUi
    {
        /// <summary>선택지를 띄우고 고른 index 를 돌려준다. -1 이면 취소.</summary>
        int Choose(ChoicePrompt prompt);

        /// <summary>비용 지불.</summary>
        PaymentResult Pay(PaymentRequest request);

        void Refresh();

        /// <summary>연출. attackerUid 는 때리는 쪽 카드(없으면 빌런).</summary>
        void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null);

        void Sound(SoundKind kind);

        void GameOver(bool win, string reason);

        /// <summary>연출이 보이도록 잠깐 화면을 갱신하며 기다린다(테스트 UI는 무시).</summary>
        void Pause(int milliseconds);

        /// <summary>
        /// 부스트 카드 공개 연출 — 한 장씩 순차 누적 합계로 보여 준다(2026-12-30).
        /// baseValue 는 이 카드 앞까지의 누적(첫 장은 기본값), totalIcons 는 이번 카드가 더하는 몫,
        /// icons 는 이번 카드의 부스트 아이콘 수다. 결과 = baseValue + totalIcons.
        /// </summary>
        void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons);

        /// <summary>2페이즈 전환 연출 — 새 빌런 카드와 부가 음모를 상세 카드로 보여 준다.</summary>
        void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption);

        /// <summary>
        /// 메인 음모 단계 전환 연출(v1.8.4) — 1B→2A/2B→3A 처럼 다음 음모로 넘어갈 때 새 음모 카드를 보여 준다.
        /// </summary>
        void ShowSchemeAdvance(Card newScheme, string caption);

        /// <summary>
        /// 카드 한 장을 화면 중앙에 크게 보여 준다(v1.9.3 — 캉 2단계 '시간의 지배자(2B)' 연출).
        /// caption 은 카드 이름만 적는다(부가 설명 금지 원칙).
        /// </summary>
        void ShowBigCard(Card card, string caption);

        /// <summary>확인 팝업 — 어떤 카드가 빠지거나 돌아왔는지 알린다.</summary>
        void Notify(string title, string message, string cardCode = null);

        /// <summary>
        /// 뽑은 카드를 잠깐 보여 준다(블랙 캣 등 일부만 가져오는 카드).
        /// caption 이 있으면 카드 아래에 그 문구를 함께 적는다 — 버린 카드에 따라 효과가 달라질 때
        /// 실제로 적용되는 효과를 알려 주기 위한 것(v1.8.6).
        /// </summary>
        void RevealTaken(IList<Card> cards, string caption = null);

        /// <summary>승리 뒤 진행도 — 새 기록·새 해금을 알리는 팝업/배너.</summary>
        void ShowVictoryProgress(VictoryReport report);

        /// <summary>
        /// v2.0.1 — 2인 게임에서 이 플레이어의 플레이매트로 화면을 옮긴다.
        /// 빌런 단계는 플레이어마다 따로 활성화하므로, 부스트 카드를 뽑기 **전에** 그 대상의 매트로
        /// 먼저 넘어가야 한다. 1인·테스트 UI 는 아무 것도 하지 않는다(기본 구현).
        /// </summary>
        void FocusPlayer(int index) { }
    }

    /// <summary>여러 장의 부스트 카드를 한 화면에 나란히 보여 줄 수 있는 UI(v1.8.3).
    /// 2026-12-30부터 엔진은 부스트를 한 장씩 ShowBoost로 순차 공개한다(이 경로는 쓰지 않는다).</summary>
    public interface IBatchBoostUi
    {
        void ShowBoosts(IList<Card> boosts, BoostKind kind, int baseValue, int totalIcons);
    }

    /// <summary>부스트가 적용되는 활성화 종류.</summary>
    public enum BoostKind
    {
        /// <summary>빌런 공격 — 기본 공격 + 부스트 = 총 피해.</summary>
        Attack,
        /// <summary>빌런 암약 — 기본 암약 + 부스트 = 총 위협.</summary>
        Scheme
    }

    public enum SoundKind
    {
        Click,
        /// <summary>카드 내기(저코스트).</summary>
        PlayCard,
        /// <summary>고코스트 카드를 쾅.</summary>
        Slam,
        HitLight,
        HitHeavy,
        Thwart,
        Heal,
        Draw,
        Bad,
        Win,
        Lose,
        Phase,
        Transform,
        Reveal,
        /// <summary>지금 폼에서는 쓸 수 없는 카드를 눌렀을 때.</summary>
        Deny,
        /// <summary>빌런 단계(페이즈) 전환 — 콰앙 하고 뒤흔드는 강타음(v1.8.1).</summary>
        Impact,
        /// <summary>덱에 카드를 담을 때(v1.8.2).</summary>
        DeckAdd,
        /// <summary>덱에서 카드를 뺄 때(v1.8.2).</summary>
        DeckRemove,
        /// <summary>덱을 다시 섞을 때.</summary>
        Shuffle,
        /// <summary>카드 클릭(손패 사용·결제 토글·보드 카드 클릭·멀리건·대납) — 2026-12-29.</summary>
        CardSnap
    }
}
