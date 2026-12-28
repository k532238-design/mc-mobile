using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MarvelChampionsPC.Engine
{
    public enum CardType
    {
        Hero, AlterEgo, Ally, Event, Upgrade, Support, Resource, Obligation,
        Villain, MainScheme, SideScheme, Minion, Treachery, Attachment, Environment,
        /// <summary>v3.16.0 (Wave 7-1) — 플레이어가 내는 부가 음모(NeXt Evolution).</summary>
        PlayerSideScheme
    }

    public enum Phase { Setup, Player, Villain, Ended }
    public enum Form { AlterEgo, Hero }
    public enum Zone { Deck, Hand, Discard, Play, EncounterDeck, EncounterDiscard, SetAside, Removed,
        /// <summary>v2.7 — 컬렉터 1의 '수집품' 영역(플레이 밖 공용).</summary>
        Collection,
        /// <summary>v2.7 — 승리 영역(승리 X 카드).</summary>
        Victory }

    [Flags]
    public enum Status { None = 0, Stunned = 1, Confused = 2, Tough = 4 }

    public enum Faction { Hero, Justice, Aggression, Leadership, Protection, Basic, Encounter, Campaign, Pool }

    public sealed class CardDef
    {
        public string Code { get; set; } = "";
        public string Ko { get; set; } = "";
        public string En { get; set; } = "";
        /// <summary>
        /// v3.13.3 — 부제(subtitle). 같은 이름의 다른 인격·캐릭터를 가른다.
        /// 예: 호크아이(04011, Kate Bishop)는 호크아이 영웅(04001a, Clint Barton)과 공존할 수 있다.
        /// </summary>
        public string Subname { get; set; } = "";
        public string Stage { get; set; } = "";
        public CardType Kind { get; set; }
        public string Set { get; set; } = "";
        public Faction Faction { get; set; }
        public int Cost { get; set; } = -1;
        public int Atk { get; set; }
        public int Thw { get; set; }
        public int Def { get; set; }
        public int Hp { get; set; }
        public int Rec { get; set; }
        public int Sch { get; set; }
        public int Threat { get; set; }
        public int BaseThreat { get; set; }
        /// <summary>v3.6 — 시작 위협이 인원 수로 늘지 않는 카드(캉 3B 3종). 원작 인쇄가 고정값이다.</summary>
        public bool BaseThreatFixed { get; set; }
        public int Esc { get; set; }
        public int Boost { get; set; }
        public int Hand { get; set; }
        public int Hazard { get; set; }
        public int Accel { get; set; }
        public int Qty { get; set; } = 1;
        /// <summary>덱당 최대 장수(인쇄된 덱 제한). 고유 카드는 1장.</summary>
        public int DeckLimit { get; set; } = 3;
        /// <summary>
        /// v3.16.3 — 플레이어당 비용(3[per_hero]): 게임을 시작한 플레이어 수를 곱한다(44046 쉬는 시간).
        /// </summary>
        public bool CostPerHero { get; set; }
        /// <summary>
        /// v3.16.3 — 연결(Linked): 덱에 넣지 못하고, 연결 카드를 부르는 카드가 덱에 있으면 셋업 때 따로 빼 둔다
        /// (43034~43037 전문화 업그레이드 — 특수 훈련 43021).
        /// </summary>
        public bool Linked { get; set; }
        /// <summary>동료가 공격한 뒤 입는 결과 피해(기본 1).</summary>
        public int AtkConseq { get; set; } = 1;
        /// <summary>동료가 저지한 뒤 입는 결과 피해(기본 1).</summary>
        public int ThwConseq { get; set; } = 1;
        public bool Unique { get; set; }
        /// <summary>플레이어마다 최대 1장 제한.</summary>
        public bool MaxOnePerPlayer { get; set; }
        /// <summary>인쇄 문구("플레이어당 최대 1장")로부터 유추한 제한인가(v2.0 Phase 3).</summary>
        public bool MaxOneFromText { get; set; }
        /// <summary>경호 — 이 하수인과 교전하는 동안 빌런을 공격할 수 없다(정발판 명칭: 경호).</summary>
        public bool Guard { get; set; }
        /// <summary>보복 N — 이 캐릭터가 공격받은 뒤 공격한 캐릭터에게 피해 N.</summary>
        public int Retaliate { get; set; }
        /// <summary>제한 — 플레이어당 플레이 영역에 최대 2장까지만 유지할 수 있는 카드.</summary>
        public bool Restricted { get; set; }
        /// <summary>쇄도 — 효과를 해결한 뒤 조우 카드를 1장 더 공개한다.</summary>
        public bool Surge { get; set; }
        /// <summary>가속 — 빌런 페이즈에 메인 음모 위협 +N.</summary>
        public int AccelValue => Accel;
        /// <summary>
        /// v3.8.2 — 증폭(Amplify): 플레이 영역에 있는 증폭 아이콘 1개마다 적 활성화의
        /// 부스트 카드에 부스트 아이콘 +1. 카드에 인쇄된 아이콘 수(cards.json `amplify`).
        /// </summary>
        public int Amplify { get; set; }
        /// <summary>위기 — 이 음모가 있는 동안 메인 음모의 위협을 제거할 수 없다.</summary>
        public bool Crisis { get; set; }
        public string Text { get; set; } = "";
        public string TextEn { get; set; } = "";
        /// <summary>★ 부스트로 공개될 때만 적용되는 효과문(데이터에서 &lt;hr /&gt; 뒤 문단을 분리).</summary>
        public string BoostText { get; set; } = "";
        /// <summary>★ 부스트 영문 원문(cards.json boostTextEn, 구간52 T3).</summary>
        public string BoostTextEn { get; set; } = "";
        /// <summary>플레이버 텍스트(한국어).</summary>
        public string Flavor { get; set; } = "";
        public string Traits { get; set; } = "";
        public List<string> Res { get; set; } = new List<string>();
        /// <summary>
        /// 플레이 영역에 들어올 때 인쇄된 기본 카운터 수(cards.json 의 defaultCounters).
        /// v1.8.9 — 수동 switch-case 누락(아이언 피스트·야간 간호사·향상된 체격)을 막기 위해 데이터로 옮겼다.
        /// </summary>
        public int DefaultCounters { get; set; }
        /// <summary>카운터 이름(cards.json 의 counterName) — 예: 신비, 의료, 화살.</summary>
        public string CounterName { get; set; } = "";
        /// <summary>선동 X — 이 카드가 공개될 때 메인 음모에 위협 X를 놓는다(v1.9.0).</summary>
        public int Incite { get; set; }
        /// <summary>영속 — 이 카드는 플레이를 떠날 수 없다(캠페인 업그레이드).</summary>
        public bool Permanent { get; set; }
        /// <summary>관통 — 공격 전에 대상의 강인함 상태 카드를 버린다.</summary>
        public bool Piercing { get; set; }
        /// <summary>원거리 — 이 공격은 보복을 무시한다.</summary>
        public bool Ranged { get; set; }
        /// <summary>신속 — 하수인이 교전한 뒤 곧바로 공격한다.</summary>
        public bool Quickstrike { get; set; }
        /// <summary>캠페인 전용 카드 — 덱 빌딩 풀에 넣지 않는다(v1.9.0).</summary>
        public bool CampaignOnly { get; set; }

        /// <summary>
        /// v3.12 — 임시(Temporary): 라운드가 끝날 때 플레이 영역에서 버린다.
        /// (사이클롭스의 적 장착 전술 — 단, 야전 사령관이 있으면 하수인에 붙은 것은 임시를 잃는다.)
        /// </summary>
        public bool Temporary { get; set; }

        /// <summary>
        /// v3.12 — 런타임에 다른 카드로 바뀐 정의의 원본(정신 지배로 하수인 → 동료).
        /// 플레이 영역을 떠나면 <see cref="Card.OriginalDef"/> 로 되돌린다.
        /// </summary>
        public bool RuntimeOnly { get; set; }

        // ── v3.3 (Wave 5 2/3) — 인쇄 키워드 플래그 (Wave5Keywords 가 cards.json 본문에서 채운다)
        /// <summary>침착 — 같은 종류의 상태 카드 2장이어야 기절·혼란.</summary>
        public bool Steady { get; set; }
        /// <summary>완강 — 기절·혼란 상태가 될 수 없다.</summary>
        public bool StalwartKeyword { get; set; }
        /// <summary>순찰 — 교전하는 동안 메인 음모 저지 불가.</summary>
        public bool PatrolKeyword { get; set; }
        /// <summary>악당 — 활성화할 때 부스트 카드 1장.</summary>
        public bool Villainous { get; set; }
        /// <summary>강인함 인쇄 — 등장할 때 강인함 상태 카드를 가진다.</summary>
        public bool ToughOnEntry { get; set; }
        /// <summary>방해 X[per_hero] — 인쇄값. 0 이면 없음.</summary>
        public int HinderPerHero { get; set; }
        /// <summary>승리 X — 인쇄값(승리 -1 은 -1). 0 이면 없음.</summary>
        public int VictoryValue { get; set; }
        /// <summary>승리 X 인쇄 여부 — 승리 0도 승리 영역으로 가므로 값과 따로 둔다(웨이브9 검수).</summary>
        public bool HasVictory { get; set; }

        /// <summary>
        /// v3.15 (Wave 6-6) — 체력이 '플레이어당 X'([per_hero])로 인쇄된 하수인.
        /// (모조매니아: 깜짝 도전자 39007 · 드래곤 39042 · 크라켄 39050)
        /// </summary>
        public bool HpPerHero { get; set; }

        /// <summary>
        /// v3.10 — 협동(Teamwork (트레이트)): 이 하수인이 등장해 플레이어와 교전한 뒤,
        /// 같은 트레이트를 가진 다른 하수인이 플레이 영역에 있으면 그 트레이트의 협동 하수인들이
        /// 각자 교전 중인 플레이어에게 활성화한다. 값은 트레이트의 영문 표기(예: Acolyte).
        /// </summary>
        public string TeamworkTrait { get; set; } = "";

        /// <summary>v3.5 — 위험(Peril): 이 카드를 해결하는 동안 다른 플레이어가 도울 수 없다.</summary>
        public bool Peril
        {
            get
            {
                string t = (TextEn ?? "") + " " + (Text ?? "");
                if (t.IndexOf("Peril", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                return (Text ?? "").StartsWith("위험", StringComparison.Ordinal);
            }
        }

        public bool IsCharacter =>
            Kind == CardType.Hero || Kind == CardType.AlterEgo || Kind == CardType.Ally ||
            Kind == CardType.Villain || Kind == CardType.Minion;

        public bool IsScheme => Kind == CardType.MainScheme || Kind == CardType.SideScheme ||
                                Kind == CardType.PlayerSideScheme;

        public string Display => Ko;

        public string TypeName
        {
            get
            {
                switch (Kind)
                {
                    case CardType.Hero: return "히어로";
                    case CardType.AlterEgo: return "일상";
                    case CardType.Ally: return "동료";
                    case CardType.Event: return "이벤트";
                    case CardType.Upgrade: return "업그레이드";
                    case CardType.Support: return "서포트";
                    case CardType.Resource: return "자원";
                    case CardType.Obligation: return "의무";
                    case CardType.Villain: return "빌런";
                    case CardType.MainScheme: return "메인 음모";
                    case CardType.SideScheme: return "부가 음모";
                    case CardType.PlayerSideScheme: return "플레이어 부가 음모";
                    case CardType.Minion: return "하수인";
                    case CardType.Treachery: return "배반";
                    case CardType.Attachment: return "장착";
                    case CardType.Environment: return "환경";
                    default: return "";
                }
            }
        }

        public string FactionName
        {
            get
            {
                switch (Faction)
                {
                    case Faction.Hero: return "히어로";
                    case Faction.Justice: return "정의";
                    case Faction.Aggression: return "공격";
                    case Faction.Leadership: return "지휘";
                    case Faction.Protection: return "보호";
                    case Faction.Basic: return "기본";
                    case Faction.Campaign: return "캠페인";
                    case Faction.Pool: return "Pool";
                    default: return "조우";
                }
            }
        }
    }

    /// <summary>플레이 중인 카드 한 장(런타임 상태).</summary>
    public sealed class Card
    {
        public string Uid { get; set; } = "";
        public CardDef Def { get; set; }
        /// <summary>
        /// v3.12 — 정신 지배(34009)처럼 카드 종류가 바뀌는 효과가 붙였을 때의 원래 정의.
        /// 플레이 영역을 떠나면 <see cref="Game.ResetCard"/> 가 원래 정의로 되돌린다.
        /// </summary>
        public CardDef OriginalDef { get; set; }
        public Zone Zone { get; set; }
        private bool _exhausted;
        /// <summary>
        /// 웨이브2 확인 필요 46 — 속도에 대한 갈망(14024) "다음 턴이 끝날 때까지
        /// 아이덴티티를 준비할 수 없다". TryReady를 거치지 않는 직접 대입
        /// (Identity.Exhausted = false) 경로까지 전부 막기 위해 카드 자체에 플래그를 건다.
        /// 금지가 풀리는 지점(본인 턴 종료·만료 라운드 페이즈 종료)에서 Game이 내린다.
        /// </summary>
        public bool CannotReady;
        /// <summary>구간4 — 꽁꽁 묶인(02048)처럼 장착물이 붙어 있는 동안의 준비 금지.
        /// CannotReady와 분리해 자연 준비·만료 처리가 지우지 못하게 한다.</summary>
        public bool CannotReadyLocked;
        public bool Exhausted
        {
            get => _exhausted;
            set { if (!value && (CannotReady || CannotReadyLocked)) return; _exhausted = value; }
        }
        public int Damage { get; set; }
        public int Threat { get; set; }
        public int Counters { get; set; }
        /// <summary>구간31 A5 — 붐붐(32090) 폭탄 카운터 전용. 일반 Counters와 섞지 않는다.</summary>
        public int BombCounters { get; set; }
        /// <summary>구간42 A1 — 블랙아웃(44053) 인쇄 칸 비트마스크(에너지2·정신2·육체2).</summary>
        public int BlackoutSlots { get; set; }
        /// <summary>구간42 A2 — 틱택토(44057) 3×3 칸 비트마스크(행=에너지·정신·육체).</summary>
        public int TicTacToeSlots { get; set; }

        /// <summary>
        /// v3.0 (Wave 4 2/3) — [[침착]](Steady) 상태 카드 수.
        /// 침착한 캐릭터는 같은 종류의 상태 카드가 2장 있어야 기절·혼란으로 취급한다.
        /// 1장일 때는 Status 플래그를 세우지 않고 이 수만 올린다(2장째에서 플래그).
        /// </summary>
        public int StunCards { get; set; }
        public int ConfuseCards { get; set; }

        /// <summary>
        /// v3.0 — 앞면/뒷면 카드(스펙트럼의 에너지 형태 업그레이드가 뒷면으로 시작한다).
        /// </summary>
        public bool FaceDown { get; set; }

        private Status _status;
        /// <summary>상태이상. 침착 대기 카드(1장)는 플래그가 아니라 StunCards/ConfuseCards 로 센다.</summary>
        public Status Status
        {
            get { return _status; }
            set
            {
                // 플래그가 내려가면(공격/암약으로 소모) 침착 대기 카드도 함께 정리한다.
                if ((_status & Status.Stunned) != 0 && (value & Status.Stunned) == 0) StunCards = 0;
                if ((_status & Status.Confused) != 0 && (value & Status.Confused) == 0) ConfuseCards = 0;
                if ((_status & Status.Tough) != 0 && (value & Status.Tough) == 0) ToughCards = 0;
                _status = value;
            }
        }

        /// <summary>
        /// v3.5 — 강인함 상태 카드 장수. 아르마딜로처럼 '원하는 만큼' 가질 수 있는 적이 2장 이상이면
        /// 1장을 소모해도 상태가 유지된다(Status.Tough 플래그 + 이 수).
        /// </summary>
        public int ToughCards { get; set; }

        /// <summary>v3.5 — 인쇄된 체력이 없는 캐릭터(헬라 부상 면·컬렉터 B면). 피해는 받지만 격파되지 않는다.</summary>
        public bool NoHitPoints { get; set; }

        /// <summary>v3.5 — 동료를 하수인으로 취급 중(전사한 전사·매혹·조종된 정신). 암약은 기본 저지(THW)를 쓴다.</summary>
        public bool AsMinion { get; set; }

        public Card Host { get; set; }
        /// <summary>뒷면 드론처럼 다른 카드를 대신하는 런타임 카드가 가리키는 원본 카드.</summary>
        public Card Origin { get; set; }
        public List<Card> Attachments { get; } = new List<Card>();
        /// <summary>v3.3 — 이 빌런 위에 놓인 뒷면 부스트 카드(폭력적 성향 등).</summary>
        public List<Card> FacedownBoosts { get; } = new List<Card>();
        /// <summary>다른 카드의 효과로 얻은 특성(예: 명예 어벤져 → [[어벤져]]). 인쇄된 특성에 더해진다.</summary>
        public List<string> GrantedTraits { get; } = new List<string>();
        /// <summary>
        /// v2.0 Phase 2 — 이 카드를 소유한 플레이어(아이덴티티·동료·업그레이드·서포트·의무).
        /// null 이면 공유 카드(조우·환경)다. 1인 게임에서는 쓰지 않는다.
        /// </summary>
        public PlayerState Owner;
        /// <summary>
        /// v2.0 Phase 2 — 이 하수인과 교전 중인 플레이어. null 이면 교전 상대가 정해지지 않았다.
        /// 하수인 활성화는 이 플레이어 기준으로 처리한다(2.4 H13 · 3.6).
        /// 정리 3단계 항목14 — 공개 필드에서 프로퍼티로 바꿨다. 전역 대입 지점이
        /// 전부 세터를 거쳐 교전 변경 훅(EngagementHook.cs)에 통지되므로, 등장
        /// 때뿐 아니라 효과로 교전 상대가 바뀌거나 탈락 승계 때도 "교전하면"
        /// 반응(블랙 스완 21182b)이 난다.
        /// </summary>
        private PlayerState _engagedWith;
        public PlayerState EngagedWith
        {
            get { return _engagedWith; }
            set
            {
                PlayerState old = _engagedWith;
                if (ReferenceEquals(old, value)) return;
                _engagedWith = value;
                Game g = GameRef ?? (value != null ? value.G : null)
                         ?? (old != null ? old.G : null)
                         ?? (Owner != null ? Owner.G : null);
                if (g != null) g.OnEngagedWithChanged(this, old, value);
            }
        }

        /// <summary>봇 전 조합(2026-12-26) — 취소 롤백 전용 교전 상대 복원.
        /// 훅을 거치면 취소된 교전이 롤백 대입으로 다시 격발하므로 필드만 되돌린다.
        /// 취소 구간에서 쌓인 교전 대기는 상대 불일치로 유효성 검사에서 걸러진다.</summary>
        internal void SetEngagedWithSilent(PlayerState value) { _engagedWith = value; }

        /// <summary>
        /// 구간11 재검수 C — 캉 시간대 분리 중 이 카드가 들어온 시간대 index.
        /// Owner 없는 부가 음모·교전 상대 없는 하수인·환경처럼 소속으로 시간대를
        /// 가릴 수 없는 카드는 진입/생성 시점에 여기에 기록해 양쪽 시간대 후보에
        /// 중복으로 들어가지 않게 한다. -1이면 기록 없음(분리 전 진입 등),
        /// -2이면 양쪽 시간대 모두 적용(결정9 — 분리 전 소속 없던 환경 카드).
        /// 필드를 떠나면 ResetCard가 -1로 되돌린다.
        /// </summary>
        public int KangZoneTag = -1;

        /// <summary>
        /// 구간22 재검수 C A5 — 이 카드가 속한 게임 역참조(<see cref="Game.NewCard"/>가 심는다).
        /// MaxHp 게터가 장착물 본문 무효를 판정하려면 게임 상태(기술 절도·비비안 등)가
        /// 필요한데, 소유자 없는 조우 장착물(45066·13029 등)은 Owner.G로 닿을 수 없다.
        /// 직접 `new Card`로 만든 카드는 비어 있을 수 있어 게터가 Owner.G 등으로 폴백한다.
        /// </summary>
        public Game GameRef;

        private int _maxHp;
        /// <summary>
        /// 최대 체력 — 기본값(<see cref="MaxHpBase"/>)에 **장착물의 인쇄 체력(hp) 보정**을 더한 값.
        /// v3.15.10 — 13029 비틀 아머 MK IV("장착된 캐릭터는 최대 체력 +4를 얻습니다")가
        /// 데이터 `hp: 4` 만으로 모든 적에게 적용된다. 장착물이 떨어지면(Attachments 에서 빠지면)
        /// 저절로 사라지므로 부착·해제 때 수치를 더하고 빼는 이중 계산이 없다.
        /// </summary>
        public int MaxHp
        {
            get
            {
                int v = _maxHp;
                // 구간22 재검수 C A5 — 장착물 본문이 무효면 체력 보정도 없다(명예 가디언
                // 22035 등). 게임 참조는 GameRef → Owner.G → EngagedWith.G 순으로 찾고,
                // 장착물 쪽 참조도 본다(소유자 없는 조우 장착물 45066·인쇄 Hp 장착물 포함).
                // 참조를 전혀 못 찾으면(게임 밖에서 만든 카드) 무효 판정을 건너뛴다.
                Game g = GameRef ?? (Owner != null ? Owner.G : null)
                         ?? (EngagedWith != null ? EngagedWith.G : null);
                for (int i = 0; i < Attachments.Count; i++)
                {
                    Card a = Attachments[i];
                    if (a == null || a.Def == null || a.FaceDown) continue;
                    int bonus = 0;
                    if (a.Def.Kind == CardType.Attachment && a.Def.Hp > 0) bonus += a.Def.Hp;
                    // v3.16.2 — 엑스포스 신병(42032): 장착된 캐릭터는 최대 체력 +1(업그레이드 장착물).
                    if (a.Def.Code == "42032") bonus += 1;
                    // v3.15.12 — 명예 가디언(22035): 장착된 캐릭터는 체력 +1.
                    if (a.Def.Code == "22035") bonus += 1;   // 웨이브4 재검사 — 명예 가디언은 업그레이드라 Kind 검사에 걸려 +1이 안 붙었다
                    // v3.16.9 — 45015 사이드킥: 장착된 동료는 체력 +2(업그레이드라 위 Kind 검사에 걸린다).
                    if (a.Def.Code == "45015") bonus += 2;
                    // 웨이브8 검수 — 필사의 수단(45176): 장착된 동료 체력 +1.
                    if (a.Def.Code == "45176") bonus += 1;
                    // Wave 11 구간 E — 검은 띠(62037): 장착된 동료 체력 +1(아이덴티티는 RecalcIdentity가 맡아 이중 방지).
                    if (a.Def.Code == "62037" && Def != null && Def.Kind == CardType.Ally) bonus += 1;
                    // 웨이브8 검수 A — 유전자 실험(45066): 장착된 하수인 체력 +2.
                    if (a.Def.Code == "45066") bonus += 2;
                    // 구간44 A2 — 가장 적합한 자(45109) +5 · 잔혹한 실험(45124) +2 ·
                    // 임페리얼 가드 병사(45145) +4. 직접 MaxHp 가산이면 본문 무효나
                    // 장착물 이탈 뒤에도 남아 게터 동적 보정으로 옮겼다.
                    if (a.Def.Code == "45109") bonus += 5;
                    if (a.Def.Code == "45124") bonus += 2;
                    if (a.Def.Code == "45145") bonus += 4;
                    if (a.Def.Code == "47026") bonus += 3;   // 구간46 A1 — 전투 슈트 동적 보정
                    Game ag = g ?? a.GameRef ?? (a.Owner != null ? a.Owner.G : null);
                    int perHero = ag != null ? ag.PlayerCount : 1;
                    // 잔존 근사 11 — 장착 시 MaxHp에 직접 더하던 상시 체력 보정을
                    // 전부 게터 동적 보정으로 옮겼다. 본문이 무효면 아래 무효 검사로
                    // 꺼지고, 장착물이 떠나면 자동으로 빠진다(직접 가산·차감 이중 계산 없음).
                    // 특정 캐릭터 문구(도발·요르문간드·적응형 장갑·호프를 붙잡은 자)는
                    // 그 캐릭터에게 붙었을 때만 적용한다.
                    switch (a.Def.Code)
                    {
                        case "07035":   // 도발 — 파일드라이버 체력 +3
                            if (Def != null && Def.Kind == CardType.Villain && Def.Set == "piledriver") bonus += 3;
                            break;
                        case "21189b":  // 요르문간드 — 로키 체력 +4[per_hero]
                            if (Def != null && Def.Kind == CardType.Villain && Def.Set == "loki") bonus += 4 * perHero;
                            break;
                        case "32096":   // 적응형 장갑 — 빌런 체력 +8(픽서 리다이렉트 포함)
                            if (ag == null || ag.Villain == this || ag.W97IsFixerRedirected(a)) bonus += 8;
                            break;
                        case "40105b":  // 호프를 붙잡은 자(절박) — 빌런 체력 +6[per_hero]
                            if (Def != null && Def.Kind == CardType.Villain) bonus += 6 * perHero;
                            break;
                        case "01163": bonus += 3; break;   // 유전자 강화
                        case "27028": bonus += 4; break;   // 실험용 주사
                        case "32077": bonus += 5; break;   // 우월한 유전자
                        case "32115": bonus += 2; break;   // 유닛 업그레이드
                        case "32170": bonus += 4; break;   // 나노 센티넬 기술
                        case "04117": case "04118": case "04119": bonus += 2; break;   // 졸라 기술 장착
                        case "56080": bonus += 2; break;   // 징집
                        case "57029": bonus += 4; break;   // 매드 잭의 발판
                        case "39067": bonus += 3 * perHero; break;   // 생사 불문
                        case "55034a": bonus += 2 * perHero; break;   // 강렬한 집중
                        case "55034b": bonus += 3 * perHero; break;   // 완전한 집중
                        case "24038": bonus += 4; break;   // 홀로 실드 발생기
                        case "24040": bonus += 3; break;   // 기술 건틀릿
                        case "29031": bonus += 3; break;   // 사이보그 기술
                        case "32044": bonus += 2; break;   // 게이트키퍼
                        case "27172": bonus += 1; break;   // 오랜 원한
                    }
                    if (bonus == 0) continue;
                    if (ag != null && ag.IsTextBlanked(a)) continue;
                    v += bonus;
                    // v3.16 — 프로토타입(40068): 행운 카운터 1개마다 체력 +1.
                }
                // 잔존 근사 11 — "불멸의" 클로(01127) 부가 음모가 플레이 영역에 있는
                // 동안 클로 체력 +10. 음모 본문이 무효거나 음모가 떠나면 꺼진다.
                if (Def != null && Def.En == "Klaw" && Def.Kind == CardType.Villain && g != null &&
                    g.SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "01127" && !g.IsTextBlanked(s)))
                    v += 10;
                // 구간45 A3 — 어비스 프렐레이트(45181b)만 뒷면 장착 카드 1장당 체력 +2.
                // 감독관(45181a) 원문·AoA 캠페인 룰(감독관/임무)에 +2 근거가 없어
                // 결정(2026-12-25)으로 a면에는 적용하지 않는다.
                if (Def != null && Def.Code == "45181b" &&
                    (g == null || !g.IsTextBlanked(this)))
                    v += 2 * Attachments.Count(a => a != null && a.FaceDown);
                // v3.16.11 — 신병 모집 연결 동료 인드라(49036): 조종자 아이덴티티가
                // [[뮤턴트]]·[[엑스맨]]일 때만 체력 +2(인쇄·부여 특성 모두 본다).
                if (Def != null && Def.Code == "49036" && Owner != null && Owner.Identity != null &&
                    ((g != null && (g.HasTrait(Owner.Identity, "Mutant") ||
                     g.HasTrait(Owner.Identity, "X-Men"))) ||
                     Owner.Identity.GrantedTraits.Contains("Mutant") ||
                     Owner.Identity.GrantedTraits.Contains("X-Men") ||
                     Owner.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "33035" && !a.FaceDown)))
                    v += 2;
                if (Def != null && Def.Code == "40068") v += Counters;
                // Wave 9 — 아틀라스(52035): 성장 카운터 1개마다 체력 +2.
                if (Def != null && Def.Code == "52035" && !FaceDown) v += Counters * 2;
                // Wave 9 — 매료된 투사(55018): [[매료된]] 아이덴티티와 교전 중이면 체력 +3.
                if (Def != null && Def.Code == "55018" && EngagedWith != null && EngagedWith.Identity != null &&
                    EngagedWith.Identity.Attachments.Any(a => a.Def != null &&
                        (a.Def.Code == "55007b" || a.Def.Code == "55008b" || a.Def.Code == "55009b" ||
                         a.Def.Code == "55010b" || a.Def.Code == "55011b")))
                    v += 3;
                return v;
            }
            set { _maxHp = value; }
        }

        /// <summary>v3.15.10 — 장착물 보정을 뺀 기본 최대 체력(스냅샷·되돌리기용).</summary>
        public int MaxHpBase
        {
            get { return _maxHp; }
            set { _maxHp = value; }
        }
        /// <summary>이번 페이즈 동안의 공격 보정(선두 지휘·비전 등).</summary>
        public int TempAtk { get; set; }
        /// <summary>이번 페이즈 동안의 저지 보정.</summary>
        public int TempThw { get; set; }
        /// <summary>이번 페이즈 동안의 방어 보정.</summary>
        public int TempDef { get; set; }

        public Card(CardDef def) { Def = def; }

        /// <summary>
        /// 카드 이름 — 로그 문구에 쓰이는 순간 실제 인스턴스를 로그 추적기에 남긴다
        /// (2026-12-17, LogNameTracker). UI 가 이름으로 카드를 다시 찾지 않게 하기 위함.
        /// </summary>
        public string Name
        {
            get
            {
                LogNameTracker.Note(this);
                return Def.Ko;
            }
        }
        public bool Ready => !Exhausted;
        // 웨이브6 검수 A — 텔레파시 구속(32059)이 장착된 동안 기절 상태다(상태 카드와 별개 상시 효과).
        public bool Stunned => (Status & Status.Stunned) != 0 ||
            (Attachments != null && Attachments.Any(a => a.Def != null && a.Def.Code == "32059"));
        // 구간30 P2 — 화이트 퀸(32056)은 FAQ대로 실제 혼란 상태 카드를 계속 놓는다.
        // 옛 상시 플래그는 호환용으로만 남기고 판정에는 쓰지 않는다.
        public bool ConfusedByWhiteQueen { get; set; }
        public bool Confused => (Status & Status.Confused) != 0;
        public bool Tough => (Status & Status.Tough) != 0 || ToughCards > 0;
        /// <summary>침착 대기 상태 카드가 1장 있는가(아직 기절·혼란은 아니다).</summary>
        public bool PendingStun => StunCards > 0 && !Stunned;
        public bool PendingConfuse => ConfuseCards > 0 && !Confused;

        public override string ToString() => $"{Def.Ko}({Def.Code})";
    }

    // Extreme = 렉킹 크루 전용(A 아래 B). Low/Heroic = 맨션 어택(스커미시/히로익)·
    // 로키(루키/히로익) 전용 — 빌런 격파 목표 수만 표준/전문가에서 한 단계씩 넓힌다.
    // 기존 값의 숫자(저장·전송 호환)를 바꾸지 않게 새 값은 뒤에 붙인다.
    public enum Difficulty { Normal, Expert, Extreme, Low, Heroic }

    /// <summary>결정 사안 5·6 — 시나리오별 난이도 구성·표기·순위의 공용 판정.</summary>
    public static class DifficultyRules
    {
        /// <summary>스커미시/루키·히로익 버튼이 있는 시나리오인가.</summary>
        public static bool HasLowHeroic(string scenarioKey) =>
            scenarioKey == "mansion_attack" || scenarioKey == "loki";

        /// <summary>전문가 구성(전문가 조우 세트·B면 빌런)을 쓰는 난이도인가.</summary>
        public static bool IsExpertBase(Difficulty d) => d == Difficulty.Expert || d == Difficulty.Heroic;

        /// <summary>표준 구성(표준 조우 세트·A면 빌런)을 쓰는 난이도인가.</summary>
        public static bool IsNormalBase(Difficulty d) => d == Difficulty.Normal || d == Difficulty.Low;

        /// <summary>클리어 기록 순위 — 높을수록 상위 난이도다(익스트림은 히로익과 같은 최상위).</summary>
        public static int Rank(Difficulty d) =>
            d == Difficulty.Low ? 0 :
            d == Difficulty.Normal ? 1 :
            d == Difficulty.Expert ? 2 : 3;

        /// <summary>그 시나리오에서 고를 수 있는 난이도(버튼 순서).</summary>
        public static List<Difficulty> Available(string scenarioKey)
        {
            if (HasLowHeroic(scenarioKey))
                return new List<Difficulty> { Difficulty.Low, Difficulty.Normal, Difficulty.Expert, Difficulty.Heroic };
            if (scenarioKey == "wrecking_crew")
                return new List<Difficulty> { Difficulty.Normal, Difficulty.Expert, Difficulty.Extreme };
            return new List<Difficulty> { Difficulty.Normal, Difficulty.Expert };
        }

        /// <summary>그 시나리오에서 쓸 수 없는 난이도면 표준으로 되돌린다.</summary>
        public static Difficulty Normalize(string scenarioKey, Difficulty d) =>
            Available(scenarioKey).Contains(d) ? d : Difficulty.Normal;

        /// <summary>맨션 어택·로키의 빌런 격파 목표 수(스커미시/루키 1·표준 2·전문가 3·히로익 4).</summary>
        public static int VillainTarget(Difficulty d) =>
            d == Difficulty.Low ? 1 :
            d == Difficulty.Expert ? 3 :
            d == Difficulty.Heroic ? 4 : 2;

        /// <summary>난이도 버튼 영문 표기 — Low는 시나리오마다 이름이 다르다.</summary>
        public static string LabelEn(string scenarioKey, Difficulty d) =>
            d == Difficulty.Low ? (scenarioKey == "loki" ? "ROOKIE" : "SKIRMISH") :
            d == Difficulty.Expert ? "EXPERT" :
            d == Difficulty.Heroic ? "HEROIC" :
            d == Difficulty.Extreme ? "EXTREME" : "STANDARD";

        /// <summary>난이도 한글 표기(로그·기록용).</summary>
        public static string LabelKo(string scenarioKey, Difficulty d) =>
            d == Difficulty.Low ? (scenarioKey == "loki" ? "루키" : "스커미시") :
            d == Difficulty.Expert ? "전문가" :
            d == Difficulty.Heroic ? "히로익" :
            d == Difficulty.Extreme ? "익스트림" : "일반";

        /// <summary>클리어 기록 배지 짧은 표기.</summary>
        public static string BadgeKo(string scenarioKey, Difficulty d) =>
            d == Difficulty.Low ? (scenarioKey == "loki" ? "루키" : "스커미시") :
            d == Difficulty.Expert ? "익스" :
            d == Difficulty.Heroic ? "히로익" :
            d == Difficulty.Extreme ? "익스트림" : "스탠";

        /// <summary>모바일 전송용 난이도 키.</summary>
        public static string Key(Difficulty d) =>
            d == Difficulty.Low ? "low" :
            d == Difficulty.Expert ? "expert" :
            d == Difficulty.Heroic ? "heroic" :
            d == Difficulty.Extreme ? "extreme" : "normal";
    }

    /// <summary>메인 음모 단계 하나.</summary>
    public sealed class MainStageInfo
    {
        public string Code { get; set; } = "";
        public int Threat { get; set; }
        public int Esc { get; set; }
        /// <summary>이 단계가 완료되면 패배하는가.</summary>
        public bool Lose { get; set; }
        /// <summary>
        /// v3.10 — 임계치가 인쇄되지 않은 메인 음모(카드에 'Threat: —').
        /// 세이버투스 1B(32063b) · 센티넬의 밤 1B(32087b) · 형제단의 습격!(32125b)은
        /// 위협으로 완료되지 않는다(다른 효과로 진행하거나, 빌런 격파가 곧 승리다).
        /// </summary>
        public bool NoThreshold { get; set; }
    }

    /// <summary>시나리오 정의(빌런 단계·메인 음모·조우 세트).</summary>
    public sealed class ScenarioInfo
    {
        public string Key { get; set; } = "";
        public string Ko { get; set; } = "";
        public string En { get; set; } = "";
        public string Set { get; set; } = "";
        public string Recommend { get; set; } = "";
        /// <summary>특별 준비 처리 키(예: klaw).</summary>
        public string Setup { get; set; } = "";
        /// <summary>상품 팩 키(코어 = "core"). 같은 팩 안에서만 미해금 시나리오를 목록에 보여 준다.</summary>
        public string Pack { get; set; } = "";
        /// <summary>해금 전에도 목록에 보이는가(흑백 표시). Wave 확장팩처럼 숨기려면 false.</summary>
        public bool VisibleBeforeUnlock { get; set; } = true;
        /// <summary>이 시나리오의 일반 클리어가 필요한 선행 시나리오 키(해금 조건).</summary>
        public string UnlockAfter { get; set; } = "";
        public List<string> Normal { get; } = new List<string>();
        public List<string> Expert { get; } = new List<string>();
        public List<MainStageInfo> Main { get; } = new List<MainStageInfo>();
        public List<string> Encounter { get; } = new List<string>();
        /// <summary>이 시나리오 팩 동봉 모듈러 키(추천 모듈러와 별도로 정렬 2순위, 선택 제한 아님).</summary>
        public List<string> Modules { get; } = new List<string>();

        /// <summary>
        /// v3.15 — 여러 모듈러 세트를 골라 쓰는 시나리오(모조매니아: 마고그 1 · 스파이럴 3 · 모조 1+인원).
        /// 0 이면 예전처럼 모듈러 한 세트만 고른다.
        /// </summary>
        public int ModulesPick { get; set; }

        /// <summary>모듈러를 쓰지 않는 시나리오(렉킹 크루) — 표준·전문가 세트도 섞지 않는다.</summary>
        public bool NoModules { get; set; }

        /// <summary>렉킹 크루 — 동시에 등장하는 빌런 4명(일반/전문가).</summary>
        public List<string> CrewVillains { get; } = new List<string>();
        public List<string> CrewExpert { get; } = new List<string>();
        /// <summary>렉킹 크루 — 각 빌런의 부가 음모 4장(같은 순서).</summary>
        public List<string> CrewSchemes { get; } = new List<string>();

        /// <summary>v1.9.0 — 캠페인 키(레드 스컬의 부상 = "redskull"). 비어 있으면 캠페인 시나리오가 아니다.</summary>
        public string CampaignKey { get; set; } = "";
        /// <summary>캠페인 안에서의 순서(1~5). 영웅별 순차 해금에 쓴다.</summary>
        public int CampaignOrder { get; set; }
        /// <summary>항상 함께 쓰는 모듈러(원작 조우 덱 구성). 비어 있으면 플레이어가 1개 고른다.</summary>
        public List<string> FixedModules { get; } = new List<string>();
        public bool IsCampaign => !string.IsNullOrEmpty(CampaignKey);
        public bool HasFixedModules => FixedModules.Count > 0;
        /// <summary>v3.16.10 — 스탠다드 세트 대신 스탠다드 III(과거의 추격)를 쓴다(에이지 오브 아포칼립스).</summary>
        public bool Standard3 { get; set; }

        // 익스트림은 A(Normal) 빌런으로 시작하고 B(Expert)가 그 아래 놓인다.
        public List<string> Villains(Difficulty d) => DifficultyRules.IsExpertBase(d) && Expert.Count > 0 ? Expert : Normal;
    }

    /// <summary>모듈 조우 세트.</summary>
    public sealed class ModuleInfo
    {
        public string Key { get; set; } = "";
        public string Ko { get; set; } = "";
        public string En { get; set; } = "";
        public List<string> Cards { get; } = new List<string>();
    }

    /// <summary>영웅별 추천 기본 덱.</summary>
    public sealed class HeroDeckInfo
    {
        public string Key { get; set; } = "";
        public string Ko { get; set; } = "";
        public string Sub { get; set; } = "";
        public string Faction { get; set; } = "";
        /// <summary>영웅 팩 키(코어 = "core"). 기본 팩이 아니면 해금 전까지 잠긴다.</summary>
        public string Pack { get; set; } = "core";
        public string Hero { get; set; } = "";
        public string Alter { get; set; } = "";
        public string Deck { get; set; } = "";
        /// <summary>이 영웅의 의무 카드 코드 — 조우 덱에 1장 섞인다.</summary>
        public string Obligation { get; set; } = "";
        /// <summary>네메시스 하수인 코드(따로 빼 두었다가 '과거의 그림자'로 등장).</summary>
        public string NemesisMinion { get; set; } = "";
        /// <summary>네메시스 부가 음모 코드.</summary>
        public string NemesisScheme { get; set; } = "";
    }

    /// <summary>게임 시작 설정 — 시나리오/난이도/모듈/영웅 덱.</summary>
    public sealed class GameSetup
    {
        public string ScenarioKey { get; set; } = "rhino";
        public Difficulty Difficulty { get; set; } = Difficulty.Normal;
        public string ModuleKey { get; set; } = "bomb_scare";
        public string HeroKey { get; set; } = "spider-man";
        /// <summary>커스텀 덱(덱 빌딩에서 저장한 카드 목록). 비어 있으면 추천 기본 덱을 쓴다.</summary>
        public List<string> CustomDeck { get; set; }
        public string CustomDeckName { get; set; } = "";

        /// <summary>
        /// 결정 사안 10 — 더 후드 시나리오의 모듈러 선택(전체 풀에서 정확히 7종).
        /// 비어 있거나 7종이 아니면 무작위로 채우고, 그중 무작위 1종이 조우 덱에 들어간다.
        /// </summary>
        public List<string> HoodModules { get; set; } = new List<string>();

        /// <summary>
        /// v3.15 — 여러 모듈러 세트를 고르는 시나리오(모조매니아: 마고그 1 · 스파이럴 3 · 모조 1+인원).
        /// 비어 있으면 셋업이 무작위로 채운다.
        /// </summary>
        public List<string> MultiModules { get; set; } = new List<string>();

        /// <summary>
        /// 결정 사안 4 — 요구 모듈러 개수를 채운 뒤 개수 밖으로 따로 추가하는 세트
        /// (호프 서머스·롱샷만). 요구 선택에 이미 들어 있으면 엔진이 중복을 뺀다.
        /// </summary>
        public List<string> ExtraModules { get; set; } = new List<string>();

        /// <summary>
        /// 결정 사안 13 — 표준 II 대체 세트. 켜면 조우 덱의 표준 세트 카드가
        /// 표준 II 카드로 교체돼 들어간다(모듈러 요구 개수를 차지하지 않는다).
        /// 스탠다드 III를 쓰는 시나리오에서는 III가 우선해 적용되지 않는다.
        /// </summary>
        public bool StandardII { get; set; }

        /// <summary>
        /// 결정 사안 13 — 전문가 II 대체 세트. 켜면 전문가 난이도에서 전문가 세트
        /// 카드가 전문가 II 카드로 교체돼 들어간다(모듈러 요구 개수를 차지하지 않는다).
        /// 전문가 세트가 들어가지 않는 표준 난이도에서는 적용되지 않는다.
        /// </summary>
        public bool ExpertII { get; set; }

        /// <summary>모듈러·메인 음모 선택을 다른 셋업으로 복사한다(시작·재시작 경로 공용).</summary>
        public void CopySelectionTo(GameSetup other)
        {
            if (other == null) return;
            other.HoodModules = HoodModules != null ? new List<string>(HoodModules) : new List<string>();
            other.MultiModules = MultiModules != null ? new List<string>(MultiModules) : new List<string>();
            other.ExtraModules = ExtraModules != null ? new List<string>(ExtraModules) : new List<string>();
            other.StandardII = StandardII;
            other.ExpertII = ExpertII;
            other.MainSchemeStage1 = MainSchemeStage1 ?? "";
            other.MainSchemeStage2 = MainSchemeStage2 ?? "";
            other.MultiHostSession = MultiHostSession;
        }

        /// <summary>
        /// 시빌 워 메인 음모 선택 — 1단계 메인 음모 카드 코드(예: "56121b").
        /// 비어 있으면 리더별 사전 구성(추천)을 그대로 쓴다. 같은 진영 1단계 목록에 없는
        /// 코드가 들어오면 선택 전체를 무시하고 사전 구성으로 시작한다.
        /// </summary>
        public string MainSchemeStage1 { get; set; } = "";
        /// <summary>시빌 워 메인 음모 선택 — 2단계 메인 음모 카드 코드. 규칙은 1단계와 같다.</summary>
        public string MainSchemeStage2 { get; set; } = "";

        // ── v2.0 Phase 2 — 듀오(2핸드 솔로) 셋업
        /// <summary>
        /// 플레이어 수(1 또는 2). 기본값 1 — 기존 1인 생성자·호출부는 이 값을 건드리지 않으므로
        /// 지금까지의 1인 동작이 그대로 유지된다.
        /// </summary>
        public int PlayerCount { get; set; } = 1;
        /// <summary>두 번째 플레이어의 영웅 키. PlayerCount 가 2 일 때만 쓴다.</summary>
        public string HeroKey2 { get; set; } = "";
        /// <summary>두 번째 플레이어의 커스텀 덱.</summary>
        public List<string> CustomDeck2 { get; set; }
        public string CustomDeck2Name { get; set; } = "";
        /// <summary>
        /// 멀티 호스트 세션인가. 참이면 2P는 게스트라 해금(M-18)은 게스트 본인
        /// 기준으로 이미 확인된 것으로 보고 호스트 진행도로 다시 막지 않는다.
        /// 캠페인 진행도는 호스트(1P) 슬롯에만 저장한다(M-5a).
        /// </summary>
        public bool MultiHostSession { get; set; }

        /// <summary>2인 게임인가.</summary>
        public bool IsDuo { get { return PlayerCount >= 2; } }

        /// <summary>i번째(0-based) 플레이어의 영웅 키.</summary>
        public string HeroKeyFor(int i)
        {
            return i == 1 && !string.IsNullOrEmpty(HeroKey2) ? HeroKey2 : HeroKey;
        }

        /// <summary>i번째 플레이어의 커스텀 덱.</summary>
        public List<string> CustomDeckFor(int i)
        {
            return i == 1 ? CustomDeck2 : CustomDeck;
        }

        /// <summary>i번째 플레이어의 커스텀 덱 이름.</summary>
        public string CustomDeckNameFor(int i)
        {
            return i == 1 ? (CustomDeck2Name ?? "") : (CustomDeckName ?? "");
        }

        public GameSetup() { }
        public GameSetup(string scenario, Difficulty difficulty, string module, string hero)
        {
            ScenarioKey = scenario; Difficulty = difficulty; ModuleKey = module; HeroKey = hero;
        }

        /// <summary>2인 셋업 편의 생성자.</summary>
        public GameSetup(string scenario, Difficulty difficulty, string module, string hero, string hero2)
        {
            ScenarioKey = scenario; Difficulty = difficulty; ModuleKey = module;
            HeroKey = hero; HeroKey2 = hero2; PlayerCount = 2;
        }
    }

    /// <summary>
    /// 시빌 워 메인 음모 선택 카탈로그 — 원본 룰은 같은 진영의 1단계 중 1개,
    /// 2단계 중 1개를 골라 메인 음모 덱을 만든다. 시빌 워 박스 4종씩에
    /// 신서조이드 스맥다운의 쉬헐크(등록찬성파)·비전(저항군) 음모 1종씩이 더해져
    /// 진영마다 5종씩이며, 두 팩의 메인 음모는 서로 섞어 쓸 수 있다
    /// (시나리오 구성 전수조사 구간12). 리더별 사전 구성(추천)은
    /// 각 시나리오의 Main[0]/Main[1] 이며, UI는 그 항목에 '추천'을 표시한다.
    /// 전부 1단계 위협 7·위험 증가 1, 2단계 위협 9·위험 증가 1·패배 단계다.
    /// </summary>
    public static class CivilWarMainSchemes
    {
        private static readonly string[] ProRegStage1 = { "56063b", "56096b", "56121b", "56122b", "57005b" };
        private static readonly string[] ProRegStage2 = { "56064b", "56097b", "56123b", "56124b", "57006b" };
        private static readonly string[] ResistanceStage1 = { "56141b", "56172b", "56199b", "56200b", "57044b" };
        private static readonly string[] ResistanceStage2 = { "56142b", "56173b", "56201b", "56202b", "57045b" };

        /// <summary>메인 음모를 고를 수 있는 시빌 워 리더 시나리오인가.</summary>
        public static bool IsLeaderScenario(string scenarioKey)
        {
            return scenarioKey == "iron_man_leader" || scenarioKey == "captain_marvel_leader"
                || scenarioKey == "captain_america_leader" || scenarioKey == "spider_woman_leader"
                || scenarioKey == "she_hulk_leader" || scenarioKey == "vision_leader";
        }

        private static bool IsProReg(string scenarioKey)
        {
            return scenarioKey == "iron_man_leader" || scenarioKey == "captain_marvel_leader"
                || scenarioKey == "she_hulk_leader";
        }

        /// <summary>이 리더 진영의 1단계 메인 음모 코드 목록(리더가 아니면 빈 배열).</summary>
        public static string[] Stage1Options(string scenarioKey)
        {
            if (!IsLeaderScenario(scenarioKey)) return new string[0];
            return IsProReg(scenarioKey) ? ProRegStage1 : ResistanceStage1;
        }

        /// <summary>이 리더 진영의 2단계 메인 음모 코드 목록(리더가 아니면 빈 배열).</summary>
        public static string[] Stage2Options(string scenarioKey)
        {
            if (!IsLeaderScenario(scenarioKey)) return new string[0];
            return IsProReg(scenarioKey) ? ProRegStage2 : ResistanceStage2;
        }

        /// <summary>
        /// 선택이 유효한가 — 빈 코드는 "사전 구성 유지"라 유효하고, 비어 있지 않은 코드는
        /// 같은 진영·같은 단계 목록에 있어야 한다. 하나라도 틀리면 선택 전체가 무효다.
        /// </summary>
        public static bool IsValidChoice(string scenarioKey, string stage1, string stage2)
        {
            if (!IsLeaderScenario(scenarioKey)) return false;
            if (!string.IsNullOrEmpty(stage1) && Array.IndexOf(Stage1Options(scenarioKey), stage1) < 0) return false;
            if (!string.IsNullOrEmpty(stage2) && Array.IndexOf(Stage2Options(scenarioKey), stage2) < 0) return false;
            return true;
        }
    }

    public static class CardDatabase
    {
        private static readonly Dictionary<string, CardDef> Table = new Dictionary<string, CardDef>();
        private static bool _loaded;

        private static bool TextHasMaxOnePerPlayer(CardDef d)
        {
            string t = (d.TextEn ?? "") + " " + (d.Text ?? "");
            return t.IndexOf("Max 1 per player", StringComparison.OrdinalIgnoreCase) >= 0
                || t.Contains("플레이어당 최대 1장");
        }

        public static IReadOnlyDictionary<string, CardDef> All
        {
            get { Ensure(); return Table; }
        }

        private static void Ensure()
        {
            if (_loaded) return;
            _loaded = true;
            string json = ReadJson();
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                foreach (JsonProperty prop in root.GetProperty("cards").EnumerateObject())
                {
                    CardDef d = Parse(prop.Value);
                    Table[d.Code] = d;
                }
                var meta = new Dictionary<string, List<string>>();
                if (root.TryGetProperty("deck", out JsonElement deckEl))
                {
                    var list = new List<string>();
                    foreach (JsonElement e in deckEl.EnumerateArray())
                    {
                        int n = e.GetProperty("n").GetInt32();
                        string code = e.GetProperty("code").GetString();
                        for (int i = 0; i < n; i++) list.Add(code);
                    }
                    meta["deck"] = list;
                }
                if (root.TryGetProperty("encounter", out JsonElement encEl))
                {
                    var list = new List<string>();
                    foreach (JsonElement e in encEl.EnumerateArray())
                    {
                        int n = e.GetProperty("n").GetInt32();
                        string code = e.GetProperty("code").GetString();
                        for (int i = 0; i < n; i++) list.Add(code);
                    }
                    meta["encounter"] = list;
                }
                Meta = meta;

                if (root.TryGetProperty("decks", out JsonElement decksEl))
                {
                    foreach (JsonProperty p in decksEl.EnumerateObject())
                        _decks[p.Name] = Expand(p.Value.GetProperty("entries"));
                }
                if (root.TryGetProperty("standard", out JsonElement stdEl))
                    _standard.AddRange(Expand(stdEl));
                if (root.TryGetProperty("standard3", out JsonElement std3El))
                    _standard3.AddRange(Expand(std3El));
                if (root.TryGetProperty("expert", out JsonElement expEl))
                    _expert.AddRange(Expand(expEl));
                if (root.TryGetProperty("modules", out JsonElement modsEl))
                {
                    foreach (JsonElement m in modsEl.EnumerateArray())
                    {
                        var mi = new ModuleInfo
                        {
                            Key = Str(m, "key"), Ko = Str(m, "ko"), En = Str(m, "en")
                        };
                        mi.Cards.AddRange(Expand(m.GetProperty("entries")));
                        _modules.Add(mi);
                    }
                }
                // v3.10 — 캠페인 전용 덱(미래의 과거).
                if (root.TryGetProperty("campaignDecks", out JsonElement campDecksEl) && campDecksEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty p in campDecksEl.EnumerateObject())
                    {
                        if (p.Value.ValueKind != JsonValueKind.Object) continue;
                        var mi = new ModuleInfo
                        {
                            Key = p.Name, Ko = Str(p.Value, "ko"), En = Str(p.Value, "en")
                        };
                        if (p.Value.TryGetProperty("entries", out JsonElement ce))
                            mi.Cards.AddRange(Expand(ce));
                        _campaignDecks[p.Name] = mi;
                    }
                }
                if (root.TryGetProperty("herodecks", out JsonElement heroesEl))
                {
                    foreach (JsonElement h in heroesEl.EnumerateArray())
                    {
                        string heroPack = Str(h, "pack");
                        _heroDecks.Add(new HeroDeckInfo
                        {
                            Key = Str(h, "key"), Ko = Str(h, "ko"), Sub = Str(h, "sub"),
                            Faction = Str(h, "faction"), Hero = Str(h, "hero"),
                            Pack = string.IsNullOrEmpty(heroPack) ? "core" : heroPack,
                            Alter = Str(h, "alter"), Deck = Str(h, "deck"),
                            Obligation = Str(h, "obligation"),
                            NemesisMinion = NemesisPart(h, "minion"),
                            NemesisScheme = NemesisPart(h, "scheme")
                        });
                    }
                }
                if (root.TryGetProperty("scenarios", out JsonElement scenEl))
                {
                    foreach (JsonElement s in scenEl.EnumerateArray())
                    {
                        var si = new ScenarioInfo
                        {
                            Key = Str(s, "key"), Ko = Str(s, "ko"), En = Str(s, "en"),
                            Set = Str(s, "set"), Recommend = Str(s, "recommend"), Setup = Str(s, "setup"),
                            Pack = Str(s, "pack"), UnlockAfter = Str(s, "unlockAfter"),
                            VisibleBeforeUnlock = !(s.TryGetProperty("visibleBeforeUnlock", out JsonElement vb) && vb.ValueKind == JsonValueKind.False)
                        };
                        si.ModulesPick = Int(s, "modulesPick");
                        if (string.IsNullOrEmpty(si.Pack)) si.Pack = si.Set;
                        if (s.TryGetProperty("modules", out JsonElement mods) && mods.ValueKind == JsonValueKind.Array)
                            foreach (JsonElement mk in mods.EnumerateArray())
                                if (mk.ValueKind == JsonValueKind.String) si.Modules.Add(mk.GetString());
                        if (s.TryGetProperty("villain", out JsonElement v))
                        {
                            if (v.TryGetProperty("normal", out JsonElement n))
                                foreach (JsonElement x in n.EnumerateArray()) si.Normal.Add(x.GetString());
                            if (v.TryGetProperty("expert", out JsonElement ex))
                                foreach (JsonElement x in ex.EnumerateArray()) si.Expert.Add(x.GetString());
                        }
                        if (s.TryGetProperty("main", out JsonElement mainEl))
                        {
                            foreach (JsonElement m in mainEl.EnumerateArray())
                            {
                                si.Main.Add(new MainStageInfo
                                {
                                    Code = Str(m, "code"),
                                    Threat = Int(m, "threat"),
                                    Esc = Int(m, "esc", 1),
                                    Lose = m.TryGetProperty("lose", out JsonElement l) && l.ValueKind == JsonValueKind.True,
                                    NoThreshold = m.TryGetProperty("noThreshold", out JsonElement nt) && nt.ValueKind == JsonValueKind.True
                                });
                            }
                        }
                        if (s.TryGetProperty("noModules", out JsonElement nm) && nm.ValueKind == JsonValueKind.True)
                            si.NoModules = true;
                        if (s.TryGetProperty("standard3", out JsonElement s3) && s3.ValueKind == JsonValueKind.True)
                            si.Standard3 = true;
                        si.CampaignKey = Str(s, "campaign");
                        si.CampaignOrder = Int(s, "campaignOrder");
                        if (s.TryGetProperty("fixedModules", out JsonElement fm) && fm.ValueKind == JsonValueKind.Array)
                            foreach (JsonElement x in fm.EnumerateArray())
                                if (x.ValueKind == JsonValueKind.String) si.FixedModules.Add(x.GetString());
                        if (s.TryGetProperty("crew", out JsonElement crewEl) && crewEl.ValueKind == JsonValueKind.Array)
                            foreach (JsonElement x in crewEl.EnumerateArray())
                                if (x.ValueKind == JsonValueKind.String) si.CrewVillains.Add(x.GetString());
                        if (s.TryGetProperty("crewExpert", out JsonElement crewExEl) && crewExEl.ValueKind == JsonValueKind.Array)
                            foreach (JsonElement x in crewExEl.EnumerateArray())
                                if (x.ValueKind == JsonValueKind.String) si.CrewExpert.Add(x.GetString());
                        if (s.TryGetProperty("crewSchemes", out JsonElement crewScEl) && crewScEl.ValueKind == JsonValueKind.Array)
                            foreach (JsonElement x in crewScEl.EnumerateArray())
                                if (x.ValueKind == JsonValueKind.String) si.CrewSchemes.Add(x.GetString());
                        if (s.TryGetProperty("entries", out JsonElement ent))
                            si.Encounter.AddRange(Expand(ent));
                        _scenarios.Add(si);
                    }
                }
            }
        }

        public static Dictionary<string, List<string>> Meta { get; private set; } = new Dictionary<string, List<string>>();

        // ── 재판 카드 통합(v1.8.1)
        private static Dictionary<string, string> _canonical;

        /// <summary>
        /// 같은 효과·같은 영문명으로 다시 인쇄된 카드(예: 에너지 01088/03021/05019…)의 대표 코드.
        /// 덱 빌딩 풀과 저장 덱은 이 대표 코드 하나로 통일한다(코어 세트 우선, 그다음 코드 순).
        /// </summary>
        public static string Canonical(string code)
        {
            Ensure();
            if (string.IsNullOrEmpty(code)) return code;
            BuildCanonical();
            return _canonical.TryGetValue(code, out string canon) ? canon : code;
        }

        /// <summary>대표 카드 정의(모르는 코드면 null).</summary>
        public static CardDef CanonicalDef(string code)
        {
            string canon = Canonical(code);
            return canon != null && Table.TryGetValue(canon, out CardDef d) ? d : null;
        }

        private static string ReprintKey(CardDef d)
        {
            if (d == null) return null;
            if (string.IsNullOrWhiteSpace(d.En)) return null;
            // 영문명이 같고 카드 종류·성향·기본 수치가 같으면 같은 카드의 재판으로 본다
            // (재판마다 효과문 표기가 "덱마다/덱당 최대 1장"처럼 조금씩 다르다).
            // v3.2 — 기본 수치까지 비교하는 이유: 같은 영문명이라도 수치가 다른 카드가 있다.
            //   (기본 '스파이더맨' 동료 13019·27017·27049·31022 — 서로 다른 카드다.)
            //   수치를 빼면 이들이 한 카드로 묶여 팩 귀속이 엉뚱해진다(해금 안 한 팩 카드가 잠기거나 풀린다).
            return d.Kind + "|" + d.Faction + "|" + d.En.Trim().ToLowerInvariant() + "|" +
                   d.Cost + "|" + d.Atk + "|" + d.Thw + "|" + d.Def + "|" + d.Hp;
        }

        private static void BuildCanonical()
        {
            if (_canonical != null) return;
            _canonical = new Dictionary<string, string>(StringComparer.Ordinal);
            var groups = new Dictionary<string, List<CardDef>>(StringComparer.Ordinal);
            foreach (CardDef d in Table.Values)
            {
                if (!IsBuildableForDeck(d)) continue;
                string key = ReprintKey(d);
                if (key == null) continue;
                if (!groups.TryGetValue(key, out List<CardDef> list))
                {
                    list = new List<CardDef>();
                    groups[key] = list;
                }
                list.Add(d);
            }
            foreach (List<CardDef> list in groups.Values)
            {
                if (list.Count < 2) continue;
                list.Sort((a, b) =>
                {
                    bool ac = a.Set == "core", bc = b.Set == "core";
                    if (ac != bc) return ac ? -1 : 1;
                    return string.CompareOrdinal(a.Code, b.Code);
                });
                string canon = list[0].Code;
                foreach (CardDef d in list) _canonical[d.Code] = canon;
            }
        }

        /// <summary>덱 빌딩 풀에 들어가는 카드 종류인가(성향·공용, 영웅 고유/조우 제외).</summary>
        private static bool IsBuildableForDeck(CardDef d)
        {
            if (d == null) return false;
            if (d.Faction == Faction.Hero || d.Faction == Faction.Encounter || d.Faction == Faction.Campaign) return false;
            if (d.CampaignOnly) return false;
            switch (d.Kind)
            {
                case CardType.Ally:
                case CardType.Event:
                case CardType.Upgrade:
                case CardType.Support:
                case CardType.Resource:
                case CardType.PlayerSideScheme:   // v3.16 — 플레이어 부가 음모
                    return true;
                default:
                    return false;
            }
        }

        // ── 덱 / 모듈 / 시나리오 / 영웅 덱
        private static readonly Dictionary<string, List<string>> _decks = new Dictionary<string, List<string>>();
        private static readonly List<ScenarioInfo> _scenarios = new List<ScenarioInfo>();
        private static readonly List<ModuleInfo> _modules = new List<ModuleInfo>();
        private static readonly Dictionary<string, ModuleInfo> _campaignDecks =
            new Dictionary<string, ModuleInfo>(StringComparer.Ordinal);
        private static readonly List<HeroDeckInfo> _heroDecks = new List<HeroDeckInfo>();
        private static readonly List<string> _standard = new List<string>();
        /// <summary>v3.16.10 — 스탠다드 III(45075a 과거의 추격 외 6면).</summary>
        private static readonly List<string> _standard3 = new List<string>();
        private static readonly List<string> _expert = new List<string>();

        /// <summary>전문가 모드에서만 조우 덱에 섞는 전문가 조우 세트.</summary>
        public static List<string> ExpertSet { get { Ensure(); return new List<string>(_expert); } }

        /// <summary>영웅의 네메시스 세트 카드 코드(하수인·부가 음모 포함, 의무 제외).</summary>
        public static List<string> NemesisSet(string heroKey)
        {
            Ensure();
            HeroDeckInfo h = HeroDeck(heroKey);
            var list = new List<string>();
            if (h == null || string.IsNullOrEmpty(h.Hero)) return list;
            if (!Table.TryGetValue(h.Hero, out CardDef hero)) return list;
            string set = hero.Set + "_nemesis";
            foreach (CardDef d in Table.Values)
                if (d.Set == set) list.Add(d.Code);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static string NemesisPart(JsonElement h, string name)
        {
            if (!h.TryGetProperty("nemesis", out JsonElement n) || n.ValueKind != JsonValueKind.Object) return "";
            return Str(n, name);
        }

        public static IReadOnlyList<ScenarioInfo> Scenarios { get { Ensure(); return _scenarios; } }
        public static IReadOnlyList<ModuleInfo> Modules { get { Ensure(); return _modules; } }
        public static IReadOnlyList<HeroDeckInfo> HeroDecks { get { Ensure(); return _heroDecks; } }

        public static ScenarioInfo Scenario(string key)
        {
            Ensure();
            foreach (ScenarioInfo s in _scenarios) if (s.Key == key) return s;
            return _scenarios.Count > 0 ? _scenarios[0] : null;
        }

        public static ModuleInfo Module(string key)
        {
            Ensure();
            foreach (ModuleInfo m in _modules) if (m.Key == key) return m;
            return _modules.Count > 0 ? _modules[0] : null;
        }

        /// <summary>
        /// v3.10 — 캠페인 전용 덱(예: 뮤턴트 제네시스의 '미래의 과거'). 일반 모듈러가 아니므로
        /// 시나리오 조우 덱에 섞지 않고, 캠페인 지시가 카드를 한 장씩 조우 덱에 넣는다.
        /// </summary>
        public static ModuleInfo CampaignDeck(string key)
        {
            Ensure();
            return _campaignDecks.TryGetValue(key, out ModuleInfo m) ? m : null;
        }

        public static HeroDeckInfo HeroDeck(string key)
        {
            Ensure();
            foreach (HeroDeckInfo h in _heroDecks) if (h.Key == key) return h;
            return _heroDecks.Count > 0 ? _heroDecks[0] : null;
        }

        public static List<string> DeckCards(string key)
        {
            Ensure();
            return _decks.TryGetValue(key, out List<string> list) ? new List<string>(list) : new List<string>();
        }

        /// <summary>결정 사안 13 — 표준 세트 카드 목록(표준 II 켜짐이면 교체, 스탠다드 III 시나리오는 III 우선).</summary>
        private static List<string> StandardCards(ScenarioInfo scenario, bool standardII)
        {
            if (scenario != null && scenario.Standard3) return _standard3;
            if (standardII)
            {
                ModuleInfo m = Module("standard_ii");
                if (m != null && m.Key == "standard_ii" && m.Cards.Count > 0) return m.Cards;
            }
            return _standard;
        }

        /// <summary>결정 사안 13 — 전문가 세트 카드 목록(전문가 II 켜짐이면 교체).</summary>
        private static List<string> ExpertCards(bool expertII)
        {
            if (expertII)
            {
                ModuleInfo m = Module("expert_ii");
                if (m != null && m.Key == "expert_ii" && m.Cards.Count > 0) return m.Cards;
            }
            return _expert;
        }

        /// <summary>시나리오 세트 + 표준 세트 + 모듈 세트 + 선택한 영웅의 의무 카드로 조우 덱을 구성한다.</summary>
        public static List<string> BuildEncounter(ScenarioInfo scenario, ModuleInfo module, HeroDeckInfo hero = null, Difficulty difficulty = Difficulty.Normal,
            bool standardII = false, bool expertII = false)
        {
            Ensure();
            var list = new List<string>();
            if (scenario != null) list.AddRange(scenario.Encounter);
            if (scenario == null || !scenario.NoModules)
            {
                list.AddRange(StandardCards(scenario, standardII));
                if (DifficultyRules.IsExpertBase(difficulty)) list.AddRange(ExpertCards(expertII));
                // v1.9.0 — 원작 조우 덱 구성이 정해진 시나리오(레드 스컬의 부상)는 고정 모듈러를 모두 넣는다.
                if (scenario != null && scenario.HasFixedModules)
                {
                    foreach (string key in scenario.FixedModules)
                    {
                        ModuleInfo fmx = Module(key);
                        if (fmx != null) list.AddRange(fmx.Cards);
                    }
                }
                else if (module != null) list.AddRange(module.Cards);
            }
            if (hero != null && !string.IsNullOrEmpty(hero.Obligation) && Table.ContainsKey(hero.Obligation))
                list.Add(hero.Obligation);
            return list;
        }

        /// <summary>
        /// v2.0 Phase 2 — 영웅 여러 명의 조우 덱(각 영웅의 의무 카드를 모두 넣는다).
        /// 3.10: 조우 덱에는 영웅마다 의무 카드 1장이 들어간다(2인 = 2장).
        /// 영웅이 하나면 <see cref="BuildEncounter(ScenarioInfo, ModuleInfo, HeroDeckInfo, Difficulty)"/> 와 같은 결과다.
        /// </summary>
        public static List<string> BuildEncounter(ScenarioInfo scenario, ModuleInfo module, IList<HeroDeckInfo> heroes, Difficulty difficulty = Difficulty.Normal,
            bool standardII = false, bool expertII = false)
        {
            Ensure();
            var list = new List<string>();
            if (scenario != null) list.AddRange(scenario.Encounter);
            if (scenario == null || !scenario.NoModules)
            {
                list.AddRange(StandardCards(scenario, standardII));
                if (DifficultyRules.IsExpertBase(difficulty)) list.AddRange(ExpertCards(expertII));
                if (scenario != null && scenario.HasFixedModules)
                {
                    foreach (string key in scenario.FixedModules)
                    {
                        ModuleInfo fmx = Module(key);
                        if (fmx != null) list.AddRange(fmx.Cards);
                    }
                }
                else if (module != null) list.AddRange(module.Cards);
            }
            if (heroes != null)
            {
                foreach (HeroDeckInfo h in heroes)
                {
                    if (h == null || string.IsNullOrEmpty(h.Obligation)) continue;
                    if (Table.ContainsKey(h.Obligation)) list.Add(h.Obligation);
                }
            }
            return list;
        }

        private static List<string> Expand(JsonElement array)
        {
            var list = new List<string>();
            foreach (JsonElement e in array.EnumerateArray())
            {
                int n = e.GetProperty("n").GetInt32();
                string code = e.GetProperty("code").GetString();
                for (int i = 0; i < n; i++) list.Add(code);
            }
            return list;
        }

        private static string ReadJson()
        {
            var asm = typeof(CardDatabase).Assembly;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (name.EndsWith("cards.json", StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream s = asm.GetManifestResourceStream(name))
                    using (var r = new StreamReader(s))
                        return r.ReadToEnd();
                }
            }
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "Data", "cards.json"),
                Path.Combine(AppContext.BaseDirectory, "cards.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MarvelChampionsPC.Engine", "Data", "cards.json"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Data", "cards.json"),
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return File.ReadAllText(c);
            }
            throw new FileNotFoundException("cards.json 을 찾을 수 없습니다. Data 폴더를 확인하세요.");
        }

        private static CardDef Parse(JsonElement e)
        {
            var d = new CardDef
            {
                Code = Str(e, "code"),
                Ko = Str(e, "ko"),
                En = Str(e, "en"),
                Subname = Str(e, "subname"),
                Stage = Str(e, "stage"),
                Set = Str(e, "set"),
                Text = Str(e, "text"),
                TextEn = Str(e, "textEn"),
                BoostText = Str(e, "boostText"),
                BoostTextEn = Str(e, "boostTextEn"),
                Flavor = Str(e, "flavor"),
                Traits = Str(e, "traits"),
                Cost = Int(e, "cost", -1),
                Atk = Int(e, "atk"),
                Thw = Int(e, "thw"),
                Def = Int(e, "def"),
                Hp = Int(e, "hp"),
                Rec = Int(e, "rec"),
                Sch = Int(e, "sch"),
                Threat = Int(e, "threat"),
                BaseThreat = Int(e, "baseThreat"),
                BaseThreatFixed = Flag(e, "baseThreatFixed"),
                Esc = Int(e, "esc"),
                Boost = Int(e, "boost"),
                Hand = Int(e, "hand"),
                Hazard = Int(e, "hazard"),
                Accel = Int(e, "accel"),
                Amplify = Int(e, "amplify"),
                Qty = Int(e, "qty", 1),
                DeckLimit = Int(e, "deckLimit", 3),
                CostPerHero = e.TryGetProperty("costPerHero", out JsonElement cph) && cph.ValueKind == JsonValueKind.True,
                Linked = e.TryGetProperty("linked", out JsonElement lk) && lk.ValueKind == JsonValueKind.True,
                AtkConseq = Int(e, "atkConseq", 1),
                ThwConseq = Int(e, "thwConseq", 1),
                DefaultCounters = Int(e, "defaultCounters"),
                CounterName = Str(e, "counterName"),
            };
            if (e.TryGetProperty("temporary", out JsonElement tmp) && tmp.ValueKind == JsonValueKind.True) d.Temporary = true;
            if (e.TryGetProperty("unique", out JsonElement uq) && uq.ValueKind == JsonValueKind.True) d.Unique = true;
            if (e.TryGetProperty("maxOne", out JsonElement mo) && mo.ValueKind == JsonValueKind.True) d.MaxOnePerPlayer = true;
            // v2.0 Phase 3 (4.3 E) — 데이터에 maxOne 플래그가 빠져 있어도 인쇄 문구가
            // "플레이어당 최대 1장 / Max 1 per player" 이면 그 제한을 따른다.
            // (카드 36장 중 19장이 플래그 없이 들어 있어, 한 플레이어가 같은 카드를 두 장 놓을 수 있었다.)
            if (!d.MaxOnePerPlayer && TextHasMaxOnePerPlayer(d))
            {
                d.MaxOnePerPlayer = true;
                d.MaxOneFromText = true;
            }
            if (e.TryGetProperty("guard", out JsonElement gd) && gd.ValueKind == JsonValueKind.True) d.Guard = true;
            if (e.TryGetProperty("surge", out JsonElement sg) && sg.ValueKind == JsonValueKind.True) d.Surge = true;
            d.Incite = Int(e, "incite");
            if (e.TryGetProperty("permanent", out JsonElement pm) && pm.ValueKind == JsonValueKind.True) d.Permanent = true;
            if (e.TryGetProperty("piercing", out JsonElement pc) && pc.ValueKind == JsonValueKind.True) d.Piercing = true;
            if (e.TryGetProperty("steady", out JsonElement sd) && sd.ValueKind == JsonValueKind.True) d.Steady = true;
            if (e.TryGetProperty("ranged", out JsonElement rg) && rg.ValueKind == JsonValueKind.True) d.Ranged = true;
            if (e.TryGetProperty("quickstrike", out JsonElement qs) && qs.ValueKind == JsonValueKind.True) d.Quickstrike = true;
            // v3.15 — 모조매니아의 [per_hero] 인쇄 체력 하수인.
            if (e.TryGetProperty("hpPerHero", out JsonElement hph) && hph.ValueKind == JsonValueKind.True) d.HpPerHero = true;
            if (e.TryGetProperty("campaignOnly", out JsonElement co) && co.ValueKind == JsonValueKind.True) d.CampaignOnly = true;
            d.Crisis = Flag(e, "crisis");
            if (e.TryGetProperty("restricted", out JsonElement rs) && rs.ValueKind == JsonValueKind.True) d.Restricted = true;
            d.Retaliate = Int(e, "retaliate");
            d.Kind = (CardType)Enum.Parse(typeof(CardType), Str(e, "type"));
            string fac = Str(e, "faction");
            d.Faction = Faction.Basic;
            if (!string.IsNullOrEmpty(fac))
            {
                string f = char.ToUpperInvariant(fac[0]) + fac.Substring(1);
                if (Enum.TryParse(f, out Faction parsed)) d.Faction = parsed;
            }
            if (e.TryGetProperty("res", out JsonElement res))
            {
                foreach (JsonElement r in res.EnumerateArray()) d.Res.Add(r.GetString());
            }
            Wave5Keywords.Apply(d);
            // v3.10 — 협동(Teamwork (트레이트)) — 영문 원문에서 트레이트를 읽는다.
            var tw = System.Text.RegularExpressions.Regex.Match(d.TextEn ?? "",
                @"Teamwork\s*\(\[\[([^\]]+)\]\]\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (tw.Success)
            {
                string tr = tw.Groups[1].Value.Trim();
                d.TeamworkTrait = char.ToUpperInvariant(tr[0]) + tr.Substring(1).ToLowerInvariant();
            }
            return d;
        }

        private static string Str(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.String) return "";
            return v.GetString() ?? "";
        }

        private static int Int(JsonElement e, string name, int def = 0)
        {
            if (e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number)
                return v.GetInt32();
            return def;
        }

        /// <summary>
        /// 웨이브8 데이터 후속 — cards.json에 불리언 true와 정수 1이 섞여 들어 있는
        /// 플래그(baseThreatFixed·crisis)를 양쪽 모두 읽는다. 전에는 Int(...)로 읽어
        /// 불리언 true(기존 baseThreatFixed 23장·crisis 2장)가 조용히 무시됐다.
        /// </summary>
        private static bool Flag(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v)) return false;
            if (v.ValueKind == JsonValueKind.True) return true;
            if (v.ValueKind == JsonValueKind.Number) return v.GetInt32() != 0;
            return false;
        }

        // ── 팩 소유(해금 연동) — v1.8.1

        /// <summary>
        /// 이 카드가 속한 팩 — "core" / 영웅 키(예: thor) / 시나리오 키(예: wrecking_crew, gob).
        /// 모르면 빈 문자열(제한 없음). 재판 카드는 코어 대표 코드 기준이라 코어로 판정된다.
        /// </summary>
        public static string PackOwner(string code)
        {
            Ensure();
            string canon = Canonical(code);
            if (string.IsNullOrEmpty(canon)) return "";
            if (Table.TryGetValue(canon, out CardDef def))
            {
                string bySet = OwnerOfSet(def.Set);
                if (!string.IsNullOrEmpty(bySet)) return bySet;
            }
            return OwnerOfPrefix(canon);
        }

        private static Dictionary<string, string> _setOwners;

        private static string OwnerOfSet(string set)
        {
            if (string.IsNullOrEmpty(set)) return "";
            if (_setOwners == null)
            {
                _setOwners = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (HeroDeckInfo h in _heroDecks)
                {
                    if (!string.IsNullOrEmpty(h.Hero) && Table.TryGetValue(h.Hero, out CardDef hd) && !string.IsNullOrEmpty(hd.Set))
                        _setOwners[hd.Set] = h.Key;
                }
                foreach (ScenarioInfo sc in _scenarios)
                {
                    if (string.IsNullOrEmpty(sc.Set) || _setOwners.ContainsKey(sc.Set)) continue;
                    _setOwners[sc.Set] = sc.Pack == "gob" ? "gob" : sc.Key;
                }
            }
            return _setOwners.TryGetValue(set, out string owner) ? owner : "";
        }

        /// <summary>세트 표기가 없는 카드(재판·기본 자원 등)는 코드 앞자리로 팩을 가른다.</summary>
        private static string OwnerOfPrefix(string code)
        {
            string p = code.Length >= 2 ? code.Substring(0, 2) : "";
            switch (p)
            {
                case "01": return "core";
                case "02": return "gob";                 // 그린 고블린 팩(위험한 사업 · 돌연변이 화학식)
                case "03": return "captain-america";
                case "05": return "ms-marvel";
                case "06": return "thor";
                case "07": return "wrecking_crew";
                case "08": return "bwid";
                case "09": return "drs";
                case "10": return "hlk";
                case "04": return "trors";             // 레드 스컬의 부상(캠페인 확장)
                // v3.8.2 — Wave 2(과거와 미래의 캉 · 앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치).
                //  이 다섯 줄이 없어서 진행도 0 에서도 11~15번 카드가 모두 열려 있었다
                //  (캉 모듈러 3종 temporal · anachronauts · mot 포함).
                case "11": return "kang";
                case "12": return "ant-man";
                case "13": return "wasp";
                case "14": return "quicksilver";
                case "15": return "scarlet-witch";
                case "16": return "gmw";               // 갤럭시의 수배자들(캠페인 확장)
                case "17": return "star-lord";
                case "18": return "gamora";
                case "19": return "drax";
                case "20": return "venom";
                case "21": return "mts";                 // 매드 타이탄의 그림자(캠페인 확장)
                case "22": return "nebula";
                case "23": return "war-machine";
                case "24": return "hood";                // 더 후드(시나리오 팩)
                case "25": return "valkyrie";
                case "26": return "vision";
                case "27": return "sm";                   // 사악한 동기(캠페인 확장)
                case "28": return "nova";
                case "29": return "ironheart";
                case "30": return "spider-ham";
                case "31": return "spdr";
                case "32": return "mut_gen";            // 뮤턴트 제네시스(캠페인 확장 · Wave 6)
                case "33": return "cyclops";            // v3.12 — 사이클롭스 영웅 팩
                case "34": return "phoenix";            // v3.12 — 피닉스 영웅 팩
                case "35": return "wolverine";          // v3.13 — 울버린 영웅 팩
                case "36": return "storm";              // v3.13 — 스톰 영웅 팩
                case "37": return "gambit";             // v3.14 — 갬빗 영웅 팩
                case "38": return "rogue";              // v3.14 — 로그 영웅 팩
                case "39": return "mojo";               // v3.15 — 모조매니아 시나리오 팩
                case "40": return "next_evol";          // v3.16 — 넥스트 에볼루션(캠페인 확장 · Wave 7)
                case "41": return "psylocke";          // v3.16.2 — 사일록 영웅 팩
                case "42": return "angel";              // v3.16.2 — 엔젤 영웅 팩
                case "43": return "x23";                // v3.16.3 — X-23 영웅 팩
                case "44": return "deadpool";           // v3.16.3 — 데드풀 영웅 팩
                case "45": return "aoa";                // v3.16.9 — 에이지 오브 아포칼립스(플레이어 성향·기본)
                case "46": return "iceman";             // Wave 8 — 아이스맨 영웅 팩
                case "47": return "jubilee";             // v3.16.11 — 주빌리 영웅 팩
                case "48": return "ncrawler";            // v3.16.11 — 나이트크롤러 영웅 팩
                case "49": return "magneto";             // v3.16.11 — 매그니토 영웅 팩
                case "50": return "aos";                 // v3.16.14 — 에이전트 오브 S.H.I.E.L.D.(캠페인 확장)
                case "51": return "black-panther-shuri"; // Wave 9 — 블랙 팬서(슈리) 영웅 팩
                case "52": return "silk";                // Wave 9 — 실크 영웅 팩
                case "53": return "falcon";              // Wave 9 — 팔콘 영웅 팩
                case "54": return "winter-soldier";      // Wave 9 — 윈터 솔저 영웅 팩
                case "55": return "tt";                  // Wave 9 — 트릭스터 테이크오버(시나리오 팩)
                case "56": return "cw";                  // Wave 10 — 시빌 워(캠페인 확장)
                case "57": return "synthezoid";          // Wave 10 — 신서조이드 스맥다운(시나리오 팩)
                case "58": return "wonder-man";          // Wave 10 — 원더맨 영웅 팩
                case "59": return "hercules";            // Wave 10 — 헤라클레스 영웅 팩
                case "60": return "fne";                 // Wave 11 — 악을 두려워 말라(캠페인 확장)
                case "61": return "jessica-jones";       // Wave 11 구간 D — 제시카 존스 영웅 팩
                case "62": return "luke-cage";           // Wave 11 구간 E — 루크 케이지 영웅 팩
                case "63": return "elektra";     // Wave 11 구간 F — 엘렉트라 영웅 팩
                case "64": return "iron-fist";   // Wave 11 구간 G — 아이언 피스트 영웅 팩
                default: return "";
            }
        }

        public static CardDef Get(string code)
        {
            Ensure();
            if (!Table.TryGetValue(code, out CardDef d))
                throw new KeyNotFoundException("알 수 없는 카드 코드: " + code);
            return d;
        }

        /// <summary>
        /// v3.7 (0-22) — 이 카드 코드가 어느 영웅의 아이덴티티(일상·히어로 어느 면이든)인지 찾는다.
        /// 다면 영웅(앤트맨·와스프의 타이니/자이언트, 아이언하트 버전 2·3, SP//dr)은 등록된 대표 코드와
        /// 다른 면 코드를 쓰므로, 그 면도 같은 영웅으로 돌려준다.
        /// (이 값으로 카드 상세의 '지금 폼 파란 강조' 두 칸을 그린다.)
        /// </summary>
        public static HeroDeckInfo HeroDeckOfCard(string code)
        {
            Ensure();
            if (string.IsNullOrEmpty(code)) return null;
            foreach (HeroDeckInfo h in _heroDecks)
                if (h.Hero == code || h.Alter == code) return h;
            switch (code)
            {
                case "42001c": return HeroDeck("angel");        // v3.16.2 — 엔젤 3면 아이덴티티(아크엔젤)
                case "12001c": return HeroDeck("ant-man");      // 앤트맨 자이언트 면
                case "13001c": return HeroDeck("wasp");         // 와스프 자이언트 면
                case "29002a": case "29002b":                    // 아이언하트 버전 2
                case "29003a": case "29003b":                    // 아이언하트 버전 3
                    return HeroDeck("ironheart");
                case "31002b": return HeroDeck("spdr");        // SP//dr 조종 업그레이드
                case "32031a": case "32031b":                  // 섀도우캣 질량 형태(고체 상태·위상 상태)
                    return HeroDeck("shadowcat");
                case "34002a": case "34002b":                  // v3.12 피닉스 포스(억제·해방)
                    return HeroDeck("phoenix");
                case "36002": case "36003": case "36004": case "36005":   // v3.13 스톰 날씨 서포트
                    return HeroDeck("storm");
                case "38002": return HeroDeck("rogue");   // v3.14 로그의 접촉
                default: return null;
            }
        }

        /// <summary>덱 구성(코드 목록)을 돌려준다.</summary>
        public static List<string> DeckList()
        {
            Ensure();
            return Meta.TryGetValue("deck", out List<string> list) ? new List<string>(list) : new List<string>();
        }

        public static List<string> EncounterList()
        {
            Ensure();
            return Meta.TryGetValue("encounter", out List<string> list) ? new List<string>(list) : new List<string>();
        }
    }
}
