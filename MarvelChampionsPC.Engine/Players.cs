using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.0 Phase 1 — 한 플레이어의 상태(카드 구역 · 신원 · 라운드/페이즈 1회 플래그 · 1회성 보정).
    ///
    /// 지금까지 <see cref="Game"/> 가 1인 기준 단일 필드로 들고 있던 것들을 그대로 옮겨 담는다.
    /// <see cref="Game"/> 에는 같은 이름의 **호환 프로퍼티**가 남아 있고, 그것들은 <see cref="Game.Active"/>
    /// (지금 규칙을 처리 중인 플레이어)를 가리킨다. 1인 게임에서는 Active = Players[0] 이므로
    /// 기존 코드 1,378곳과 테스트 2,059개가 **한 글자도 바뀌지 않고** 그대로 동작한다.
    ///
    /// 원칙:
    ///  · 필드 이름·타입은 <see cref="Game"/> 시절과 같게 유지한다(참조 코드를 고치지 않기 위해).
    ///  · 파생 속성은 자기 필드로만 계산하되, Game 쪽 보정 헬퍼를 부를 때는
    ///    <c>using (G.As(this))</c> 로 Active 를 자기 자신으로 맞춘다(2인에서도 올바른 값).
    ///  · 이 클래스는 규칙을 판단하지 않는다. 규칙은 여전히 Game 이 갖는다(P1 규칙).
    /// </summary>
    public sealed class PlayerState
    {
        /// <summary>역참조 — Game 쪽 상태(조우 덱·빌런·음모)를 읽어야 하는 계산에 쓴다.</summary>
        public readonly Game G;
        /// <summary>0부터의 자리.</summary>
        public readonly int Index;
        /// <summary>표시용 이름 — "플레이어 1".</summary>
        public readonly string Label;

        // ── 상태(2인 규칙) ─────────────────────────────
        /// <summary>이 플레이어가 탈락했는가(히어로 HP 0). v2.0 Phase 2 에서 채운다.</summary>
        public bool Defeated;
        /// <summary>이번 라운드에 이 플레이어의 턴이 끝났는가. v2.0 Phase 2 에서 채운다.</summary>
        public bool TurnDoneThisRound;

        // ── 카드 구역 (표 A-1) ─────────────────────────
        public readonly List<Card> Deck = new List<Card>();
        public readonly List<Card> Hand = new List<Card>();
        public readonly List<Card> Discard = new List<Card>();
        public readonly List<Card> Play = new List<Card>();

        // ── 신원 (표 A-2) ──────────────────────────────
        public Card Identity;
        public CardDef HeroDef;
        public CardDef AlterDef;
        /// <summary>이 플레이어가 고른 영웅 덱(네메시스·의무 카드 정보). 2인에서 플레이어별로 다르다.</summary>
        public HeroDeckInfo HeroDeck;
        /// <summary>
        /// 지금 형태. 값을 넣으면 **그 형태의 아이덴티티 카드 면으로 Identity.Def 도 함께 맞춘다**
        /// (v3.13.4 — 일상 폼인데 Identity.Def 가 HeroDef 로 남아 [[어벤져]] 같은 히어로 면 특성이
        ///  일상에서도 참으로 나오던 버그). 3면 영웅(앤트맨·와스프)·SP//dr·아이언하트는 HeroDef 자체가
        ///  지금 면을 가리키므로 그대로 쓴다.
        /// </summary>
        public Form Form
        {
            get { return _form; }
            set
            {
                _form = value;
                if (Identity == null) return;
                CardDef face = value == Form.Hero ? HeroDef : AlterDef;
                if (face != null) Identity.Def = face;
            }
        }
        private Form _form = Form.AlterEgo;
        /// <summary>이번 라운드에 형태를 바꿨는가.</summary>
        public bool FormChangedThisRound;

        /// <summary>지금 히어로의 크기(일반 영웅은 Normal).</summary>
        public HeroSize Size = HeroSize.Normal;
        /// <summary>타이니 면 히어로 카드(12001a · 13001a).</summary>
        public CardDef TinyHeroDef;
        /// <summary>자이언트 면 히어로 카드(12001c · 13001c). 없으면 3면 영웅이 아니다.</summary>
        public CardDef GiantHeroDef;
        // v3.16.2 (Wave 7-3) — 엔젤 3면 아이덴티티의 세 번째 면(아크엔젤 42001c).
        public CardDef ArchangelDef;
        /// <summary>엔젤(42001a) · 아크엔젤(42001c) 중 지금 히어로 면.</summary>
        public bool IsAngelThreeForm { get { return ArchangelDef != null && HeroDef != null && (HeroDef.Code == "42001a" || HeroDef.Code == "42001c"); } }
        // v3.16.2 — 단계당 1회(생명의 천사·죽음의 천사) · 라운드당 1회(재생) · 42008 판정.
        public int W73AngelLifeStamp = -1;
        public int W73AngelDeathStamp = -1;
        public int W73RegrowthRound = -1;
        public int W73PlayedAerialThisPhase = -1;

        // ── 1회 플래그 · 보정 (표 A-3) ─────────────────
        public bool ScientistUsed;
        public bool HeroAbilityUsed;
        public bool FuturistUsed;
        // v3.12 — 사이클롭스 옵틱 블래스트 · 끊임없는 훈련(각각 라운드 1회) · 피닉스 사이오닉 유대(페이즈 1회)
        public bool W63OpticBlastUsed;
        public bool W63TrainingUsed;
        public bool W63PsionicBondUsed;
        /// <summary>제니퍼 월터스 '이의 있습니다!' — 라운드당 1회.</summary>
        public bool ObjectUsed;
        /// <summary>이번 페이즈 동안 얻은 [[비행]] 특성(로켓 부츠).</summary>
        public bool AerialTemp;
        /// <summary>라운드 끝까지 얻은 [[비행]] 특성(자가 추진 활공 04039 — 웨이브2 재검사).</summary>
        public bool AerialRoundTemp;
        public int LeadFromTheFront;   // 코어 확인 필요 정리 — 선두 지휘 중첩 횟수(보정은 누적, RRG v1.8 p.29 Modifiers)
        public int HelicarrierBonus;

        /// <summary>스티브 로저스 — 이번 라운드 첫 동료 비용 -1을 썼는가.</summary>
        public bool AllyDiscountUsed;
        // 어벤져스 타워 할인은 플레이어별이 아니라 게임 전역이다(Game.AvengerAllyDiscount 참조).
        /// <summary>어벤져스 집결! — 라운드당 1회.</summary>
        public bool AvengersAssembleUsed;
        /// <summary>이번에 플레이한 이벤트가 주는 피해/위협 보정(커져라!·작아져라!).</summary>
        public int EventDamageBonus;
        public int EventThreatBonus;
        /// <summary>
        /// 구간53 같은 패턴 — 공격 에너지(32047·35020) 대기 보너스. 원문 "that
        /// event deals 1 additional damage"는 사이버네틱 팔(54002)과 같은 문구라
        /// 이벤트 총 +1(첫 피해 인스턴스에만)이다. 커져라!처럼 인스턴스마다
        /// 붙는 EventDamageBonus와 섞지 않으려고 따로 둔다.
        /// </summary>
        public int AttackEnergyBonusPending;
        public string _bonusSource = "";
        /// <summary>구간28 번역 — 피해·위협 보정을 준 카드 이름(로그 표기용).</summary>
        public string _bonusDamageName = "";
        public string _bonusThreatName = "";

        /// <summary>페이즈당 1회 제한(토르의 '덤벼라' · 스티븐의 '타고난 재능').</summary>
        public bool Wave1BPhaseUsed;
        /// <summary>v3.16.2 — 사일록 [사이 에너지] 업그레이드의 히어로 자원(소진 → 자원 생성)을 쓴 횟수 표시용.</summary>
        public int W73PsiResourceUses;
        /// <summary>이번 방어에서 '필사의 방어'를 썼는가(피해 0이면 히어로 준비).</summary>
        public bool DesperateDefenseUsed;
        /// <summary>이번 라운드 오딘손의 '자격'을 썼는가.</summary>
        public bool OdinsonUsed;
        /// <summary>이번 라운드 브루스 배너의 '실험 연구'를 썼는가.</summary>
        public bool BannerResearchUsed;
        /// <summary>블랙 위도우의 '임무 준비'를 이번 페이즈에 썼는가.</summary>
        public bool MissionPrepUsed;
        /// <summary>v3.13.3 — 호크아이(클린트 바튼)의 '애착 무기'(04001b)를 이번 페이즈에 썼는가.</summary>
        public bool WeaponOfChoiceUsed;
        /// <summary>v3.13.8 — 와스프(나디아 반 다인)의 'G.I.R.L.'(13001b)을 이번 라운드에 썼는가.</summary>
        public bool WspGirlUsed;
        /// <summary>v3.13.8 — 퀵실버·스칼렛 위치의 '초능력 남매'(14001b·15001b)를 이번 라운드에 썼는가.</summary>
        public bool W2SiblingsUsed;
        /// <summary>이번 공격에 적용할 기본 공격 보정(헐크 스매시·능숙한 일격·묵직한 일격·팀워크).</summary>
        public int AttackBoost;
        public bool AttackBoostOverkill;
        /// <summary>이번 공격에 동료를 소진했는가(팀워크).</summary>
        public Card _teamworkAlly;
        /// <summary>직전 적 공격이 준 피해(연출·표시용).</summary>
        public int EnemyAttackDamage;
        // 구간22 재검수 E6/P1 — 부스트 취소 상태는 플레이어별이 아니라 게임/활성화 단위다.
        // 교차 방어로 Active가 바뀌어도 레이스·목표 확보 취소가 사라지면 안 되므로
        // Game 쪽 필드(_cancelBoostAbilityAll·_canceledBoostCards, Players.cs 아래)로 옮겼다.
        /// <summary>이벤트 비용 추가(1회성).</summary>
        public int EventCostPenalty;
        /// <summary>v3.14.3 — 09027 신체적 피로: 다음 이벤트를 플레이한 뒤 버려야 하는 의무 카드.</summary>
        public Card Wave1BPendingObligation;

        /// <summary>이번 페이즈에 이미 쓴 '페이즈당 1회' 능력(초고속 · 혼돈 통제).</summary>
        public bool V192PhaseUsed;
        /// <summary>이번 라운드에 이미 쓴 '라운드당 1회' 능력.</summary>
        public bool V192RoundUsed;
        /// <summary>이번 턴(라운드) 동안의 손패 크기 보정(상황 파악·패기 등).</summary>
        public int V192HandBonus;
        /// <summary>이번 라운드 동안의 기본 능력 보정(최고 속도 등).</summary>
        public int V192RoundAtk, V192RoundThw, V192RoundDef;
        /// <summary>v3.16.10 — 역병(45083): 다음 빌런 페이즈까지 아이덴티티 본문이 없는 것으로 취급.</summary>
        public bool W83IdentityBlank;
        /// <summary>이번 턴 동안의 공격/저지 보정(거인의 힘 등).</summary>
        public int V192TurnAtk, V192TurnThw;
        /// <summary>급속 성장(13005) +2가 이번 기본 능력 사용에 걸려 있는가(사용 뒤 되돌림).</summary>
        public bool V192RapidGrowthAtk, V192RapidGrowthThw, V192RapidGrowthDef;
        /// <summary>물러서지 않는다(14014) — 이번 방어에서 피해를 받지 않으면 공격한 적을 기절.</summary>
        public bool V192NoDamageStun;

        /// <summary>최후의 저항(15029)으로 이번 공격에 준 공격력. 쓰였으면 그 동료를 공격 뒤 버린다.</summary>
        public bool V193LastStandUsed;
        /// <summary>스피드(15010)의 '저지한 뒤 준비'는 라운드당 1회.</summary>
        public bool V193SpeedReadyUsed;

        /// <summary>라운드당 1회 능력의 사용 여부(스파이더우먼 이중 요원).</summary>
        public bool Wave2PhaseUsed;
        /// <summary>골리앗의 이번 페이즈 버프 — 페이즈 끝에 버린다.</summary>
        public Card GoliathBoosted;
        /// <summary>이번 라운드에 이미 쓴 성향(스파이더우먼).</summary>
        public readonly HashSet<Faction> Wave2AspectUsedThisRound = new HashSet<Faction>();

        /// <summary>이번 활성화 동안 레커의 공격력 보정(신비한 연결 부스트).</summary>
        public int VillainTempAtkBonus;
        /// <summary>v3.13.3 — 이번 활성화 동안 빌런의 암약력 보정(태스크마스터 ★부스트).</summary>
        public int VillainTempSchBonus;

        /// <summary>와칸다 포에버! 연속 처리의 보복 누적(v1.9.2 TODO 4).</summary>
        public int _wakandaRetaliate;
        public Card _wakandaTarget;

        /// <summary>닥터 스트레인지의 [[인보케이션]] 덱(5장).</summary>
        public readonly List<Card> InvocationDeck = new List<Card>();
        public readonly List<Card> InvocationDiscard = new List<Card>();

        /// <summary>방금 플레이한 카드의 결제 결과(동료 등장 반응에서 쓴다).</summary>
        public PaymentResult PlayingPayment;

        // ── v2.8 (Wave 3 3/3) — 스타로드·가모라·드랙스·베놈
        /// <summary>스타로드 '무모한 계획'으로 받은 뒷면 조우 카드(빌런 페이즈에 공개한다).</summary>
        public readonly List<Card> FacedownEncounters = new List<Card>();
        /// <summary>이번 라운드에 '무모한 계획'의 비용 -3을 썼는가.</summary>
        public bool StarLordDiscountUsed;
        /// <summary>이번 페이즈에 공생체 유대(피해 1 → 만능 1)를 썼는가.</summary>
        public bool VenomBondUsed;
        /// <summary>가모라 '기교'(공격 이벤트 뒤 위협 1)를 이번 페이즈에 썼는가.</summary>
        public bool GamoraTechniqueUsed;
        /// <summary>가모라 '정밀함'(저지 이벤트 뒤 피해 1)을 이번 페이즈에 썼는가.</summary>
        public bool GamoraPrecisionUsed;
        /// <summary>
        /// v2.9 — 미스터 나이프(17026): "교전 중인 플레이어가 각 빌런 페이즈에 처음 공개하는
        /// 배반 카드는 쇄도를 얻습니다." 이번 빌런 페이즈에 이미 발동했는가.
        /// </summary>
        public bool MisterKnifeTreacherySurgedThisPhase;
        /// <summary>이번 라운드에 이 플레이어가 손에서 플레이한 카드 수(가모라 '이번 라운드 첫 카드').</summary>
        public int CardsPlayedThisRound;
        /// <summary>다음 동료의 자원 비용 감소(베놈 "어서 타", 20027).</summary>
        public int NextAllyDiscount;
        /// <summary>이번 턴에 공격 이벤트를 플레이했는가(가모라 18007).</summary>
        public bool AttackEventPlayedThisTurn;
        /// <summary>이번 턴에 저지 이벤트를 플레이했는가(가모라 18006).</summary>
        public bool ThwartEventPlayedThisTurn;
        /// <summary>v3.7 (3-2) — 이번 라운드에 도서관 미궁(16085a)의 히어로 행동을 썼는가(플레이어당 1회).</summary>
        public bool GmwLibraryUsedThisRound;

        // ── v3.0 (Wave 4 2/3) — 스펙트럼·아담 워록
        /// <summary>스펙트럼의 지금 에너지 형태(앞면 업그레이드 코드). 없으면 빈 문자열.</summary>
        public string SpectrumForm = "";
        public readonly List<string> SpectrumFormsSeen = new List<string>();
        /// <summary>제어 상실(21026) — 에너지 형태를 바꿀 수 없다.</summary>
        public bool SpectrumLocked;
        /// <summary>아담 워록 '전투 마법사'를 이번 페이즈에 썼는가.</summary>
        public bool BattleMageUsed;

        // ── v3.1 (Wave 4 3/3) — 네뷸라 · 워 머신 · 비전
        /// <summary>네뷸라 '사이버 개조'를 이번 라운드에 썼는가.</summary>
        public bool NebulaCyberUsed;
        /// <summary>비전 '밀도 조작'을 이번 라운드에 썼는가.</summary>
        public bool VisionDensityUsed;
        /// <summary>워 머신 '제임스 로즈' 행동을 이번 페이즈에 썼는가.</summary>
        public bool WmAlterUsed;

        // ── v3.9 (Wave 6-1) — 콜로서스 · 섀도우캣
        /// <summary>섀도우캣 '위상 제어'를 이번 라운드에 썼는가.</summary>
        public bool W6PhaseControlUsed;

        // ── v3.13 (Wave 6-4) — 울버린 · 스톰
        /// <summary>스톰의 날씨 덱(플레이 밖 3장) — 셋업·교체로 오간다.</summary>
        public readonly List<Card> W64WeatherDeck = new List<Card>();
        /// <summary>스톰 '날씨 제어'를 이번 라운드에 썼는가.</summary>
        public bool W64WeatherUsed;
        /// <summary>이번 빌런 페이즈에 급속 냉동으로 줄어든 공격력 누적.</summary>
        public int W64FrostStacks;
        /// <summary>'내게로, 나의 엑스맨!'으로 플레이에 놓은 동료의 Uid.</summary>
        public string W64ToMeAllyUid;

        // ── v3.14 (Wave 6-5) — 갬빗 · 로그
        /// <summary>갬빗 '카드 충전'을 이번 라운드에 썼는가.</summary>
        public bool W65ChargeUsed;
        /// <summary>로그 '피부 접촉'을 이번 라운드에 썼는가.</summary>
        public bool W65SkinContactUsed;
        /// <summary>토큰을 얻어 온 대상의 특성(라운드 끝에 지운다).</summary>
        public readonly List<string> W65CopiedTraits = new List<string>();
        /// <summary>'오늘은 안 돼!'를 썼고 피해를 받지 않았는지 판정 대기 중인가.</summary>
        public bool W65NotToday;

        // ── v3.3 (Wave 5 2/3) — 사악한 동기
        /// <summary>어지러운 반사신경 — 이번 페이즈에 이미 썼는가(고스트 스파이더).</summary>
        public bool GhostSpiderReadyUsedThisPhase;
        /// <summary>냉혈하게(27029) — 이 공격이 끝날 때까지 이벤트를 쓸 수 없다.</summary>
        public bool SmEventLocked;
        /// <summary>이번 라운드에 이중 생활(27032)을 썼는가.</summary>
        public bool SmSecondLifeUsedThisRound;
        /// <summary>이번 라운드에 도시의 거리(27065)를 썼는가.</summary>
        public bool SmCityStreetsUsedThisRound;
        /// <summary>베놈 — 아이덴티티 위에 놓인 뒷면 부스트 카드.</summary>
        public readonly List<Card> SmIdentityBoosts = new List<Card>();
        /// <summary>27134 "위협인가, 재앙인가?" — 다음 턴 동안 형태를 바꿀 수 없다.</summary>
        public bool SmFormLockedNextTurn;
        /// <summary>v3.15.10 — 12025 캐시 돌보기: 다음 턴이 끝날 때까지 형태를 바꿀 수 없다.</summary>
        public bool V192FormLockedNextTurn;
        /// <summary>2026-12-15 의무 감사 — 12025 잠금이 끝나는 라운드(다음 턴 플레이어 페이즈 종료).</summary>
        public int V192FormLockedUntilRound;
        /// <summary>v3.15.10 — 14024 속도에 대한 갈망: 다음 턴이 끝날 때까지 아이덴티티를 준비시킬 수 없다.</summary>
        public bool V192CannotReadyNextTurn;
        /// <summary>웨이브2 재검사 — 14024 준비 금지가 끝나는 라운드(그 라운드 플레이어 페이즈 종료 시 자연 준비는 허용).</summary>
        public int V192CannotReadyUntilRound;
        /// <summary>27182 소형 다트의 '라운드당 1회' 일상 행동.
        /// v3.15.17 — 공용 게이트(LimitUsage)로 이관해 더 이상 읽지 않는다.
        /// 필드·리셋(VillainPhase.cs)은 두지 않는다(지우면 다른 파일의 리셋이 깨진다).</summary>
        public bool SmCompactDartsUsedThisRound;
        /// <summary>27183 충격 흡수 슈트(기본) — 이번 빌런 페이즈 공격당 피해 -1.</summary>
        public bool SmCdSuitActiveThisPhase;
        /// <summary>27136 고급 글라이더 — 라운드당 1회 추가 활성화.</summary>
        public bool SmGliderExtraUsedThisRound;
        /// <summary>v3.15.11 — '라운드/단계당 최대 1장' 이벤트를 이번 라운드에 쓴 카드 코드(17015·19030·20027).</summary>
        public readonly HashSet<string> Wave3OnceUsed = new HashSet<string>();

        // ── v3.4 (Wave 5 3/3) — 노바 · 아이언하트 · 스파이더햄 · SP//dr
        /// <summary>노바 포스 해방 — 이번 라운드가 끝날 때까지 격파·마지막 위협 제거에 반응한다.</summary>
        public bool NovaForceThisRound;
        /// <summary>구역 스캔(29008) — 이번 라운드 조우 덱 맨 위를 볼 수 있다.</summary>
        public bool SectorScanThisRound;

        /// <summary>이 플레이어의 앞면 에너지 형태 업그레이드(없으면 null).</summary>
        public Card SpectrumFaceUpForm
        {
            get
            {
                if (Play == null) return null;
                return Play.FirstOrDefault(c => c.Def != null &&
                    (c.Def.Code == "21002" || c.Def.Code == "21003" || c.Def.Code == "21004") && !c.FaceDown);
            }
        }

        /// <summary>스펙트럼인가(아이덴티티 기준).</summary>
        public bool IsSpectrum => HeroDef != null && HeroDef.Code == "21001a";
        /// <summary>아담 워록인가.</summary>
        public bool IsAdamWarlock => HeroDef != null && HeroDef.Code == "21031a";

        /// <summary>카드 사용 취소 → 롤백용 스냅샷(카드 플레이·발동이 겹치면 바깥 것을 쓴다).</summary>
        public Game.PlayTxn _playTxn;

        public PlayerState(Game g, int index)
        {
            G = g;
            Index = index;
            Label = "플레이어 " + (index + 1);
        }

        // ══════════════════════════════════════════════ 파생 속성 (지금 Game 의 것을 그대로 옮김)

        public int MaxHandSize
        {
            get
            {
                using (G.As(this))
                {
                    int v = Form == Form.Hero ? HeroHandSize : AlterDef.Hand + G.Wave1BHandBonus + G.Wave4HandBonus();   // 구간24 재검수 — 비전 일상 면 비실체 손패 +1은 일상 형태 손패에 붙는다(히어로 손패 경로에만 있어 죽어 있었다)
                    v -= Play.Count(c => c.Def.Code == "04165");   // v1.9.0 계엄령 (2026-12-15 의무 감사 — 장수만큼)
                    // v3.15.7 — 바이퍼(04054): "바이퍼가 당신과 교전 중인 동안 당신의 손패 크기가 1 줄어듭니다."
                    if (G.Minions.Any(m => m != null && m.Def != null && m.Def.Code == "04054" && m.EngagedWith == this))
                        v -= 1;
                    v += G.SmHandBonus();                                 // v3.3 바보의 낙원
                    v += G.SmSymbioteSuitBonus();                        // 웨이브5 재검사 D — 27191 손패 +1
                    v += G.W66HandBonus();                                // v3.15 모조 게임(판타지)
                    v += G.W74HandBonus();                                // v3.16.3 위험하게 살아라 +2
                    v += G.W72HandBonus(this);                           // 웨이브7 검수 C — 운명에 맡겨라 +2 · 템포 +1
                    v += V192HandBonus;                                  // v1.9.2 상황 파악
                    v += G.W95HandBonus();                               // Wave 9 — 목숨을 건 승부(51041)
                    v += G.W116HandBonus(this);                          // Wave 11 구간 F — 핸드와의 과거(63013) 손패 +1
                    v += G.W117HandBonus(this);                          // Wave 11 구간 G — 친절한 행인(64013) 손패 +1
                    return Math.Max(0, v);
                }
            }
        }

        /// <summary>히어로 형태의 손패 크기 — 아이언맨은 [[기술]] 업그레이드 수만큼 늘어난다(최대 7).</summary>
        public int HeroHandSize
        {
            get
            {
                using (G.As(this))
                {
                    int v = HeroDef.Hand;
                    if (HeroDef.Code == "01029a") v = Math.Min(7, 1 + TechUpgradeCount);
                    v += G.Wave1BHandBonus;
                    v += G.Wave3HeroHandBonus();      // v2.8 스타로드의 헬멧
                    v += G.Wave4HandBonus();          // v3.1 비전 비실체
                    return Math.Max(0, v);
                }
            }
        }

        /// <summary>당신이 조종하는 [[기술]] 업그레이드 수.</summary>
        public int TechUpgradeCount
        {
            get
            {
                int n = 0;
                foreach (Card c in Play)
                    // 코어 재검사 — 부분 문자열 검사는 Technique 특성까지 Tech로 셌다.
                    if (c.Def.Kind == CardType.Upgrade && G.HasTrait(c, "Tech")) n++;
                return n;
            }
        }

        public string IdentityName { get { var d = Form == Form.Hero ? HeroDef : AlterDef; LogNameTracker.NoteDef(d, Identity != null ? Identity.Uid : null); return d.Ko; } }
        public string HeroName { get { LogNameTracker.NoteDef(HeroDef, Identity != null ? Identity.Uid : null); return HeroDef.Ko; } }
        public string AlterName { get { LogNameTracker.NoteDef(AlterDef, Identity != null ? Identity.Uid : null); return AlterDef.Ko; } }

        /// <summary>지금 히어로가 비행 특성을 가졌는가(코스믹 플라이트·로켓 부츠).</summary>
        public bool Aerial
        {
            get
            {
                using (G.As(this))
                {
                    // 코어 검수 — 코스믹 플라이트(01017): "Captain Marvel gains the Aerial trait"라
                    // 히어로 형태에서만 비행이고, 본문이 무효면 특성도 없다.
                    return AerialTemp || AerialRoundTemp
                        || (Form == Form.Hero && Play.Any(c => c.Def.Code == "01017" && !G.IsTextBlanked(c)))
                        || G.Wave1BAerial
                        || G.Wave3HeroAerial()
                        || (Play.Any(c => c.Def.Code == "16039" && !G.IsTextBlanked(c)) && Form == Form.Hero)   // v2.7 로켓 추진 부츠 (구간14 확정9 — 본문 무효면 비행 특성도 없음)
                        || (Play.Any(c => c.Def.Code == "13009" && !G.IsTextBlanked(c)) && HeroIs("13001a") && Form == Form.Hero)   // 구간13 — "Wasp gains"라 히어로 형태에서만
                        || G.Wave4AerialBonus()   // v3.1 개량 섀시 · 태양 보석 · 아라고른
                        || (Play.Any(c => c.Def.Code == "28009" && !G.IsTextBlanked(c)) && HeroIs("28001a") && Form == Form.Hero)   // v3.4 슈퍼노바 헬멧 — "Nova gains"라 히어로 형태에서만
                        || G.W63HeroAerial()    // v3.12 피닉스 슈트
                        || G.W64StormAerial()   // v3.13 스톰의 망토
                        || G.W65TouchedAerial()   // v3.14 접촉(동료) — 로그
                        || Play.Any(c => c.Def.Code == "46006" && !G.IsTextBlanked(c))   // Wave 8 — 아이스 슬라이드 비행
                        || (Play.Any(c => c.Def.Code == "49005" && !G.IsTextBlanked(c)) && HeroIs("49001a") && Form == Form.Hero)   // v3.16.11 — 매그니토의 망토: 매그니토는 [[비행]]
                        || Play.Any(c => c.Def.Code == "56032" && !G.IsTextBlanked(c))   // 구간33 E7 — 날개 형태 비행도 Aerial 판정에 포함
                        || G.W91AerialActive(this);   // 구간33 E7 — 퓨리의 비행차(50040) 라운드 끝까지 비행
                }
            }
        }

        /// <summary>히어로의 보복(블랙 팬서).</summary>
        public int HeroRetaliate
        {
            get
            {
                using (G.As(this))
                {
                    return HeroDef.Retaliate + G.Wave3HeroRetaliateBonus() + (Play.Any(c => c.Def.Code == "03009") ? 1 : 0)
                        + (Play.Any(c => c.Def.Code == "10010") ? 1 : 0) + G.V192HeroRetaliateBonus()
                        // 웨이브3 재검사 — 불굴(16016)은 '남은 체력 ≥ 시작 체력'일 때 보복 1.
                        + (Play.Any(c => c.Def.Code == "16016" && !G.IsTextBlanked(c)) && Identity.MaxHp - Identity.Damage >= HeroDef.Hp ? 1 : 0)
                        + G.W82HeroRetaliateBonus(this)   // v3.16.9 — 매직의 신비한 갑옷 보복 1
                        + G.MtsHeroRetaliateBonus()   // v3.0 펄서 실드
                        + G.Wave4HeroRetaliateBonus() // v3.1 무기 명인 · 비전의 망토
                        + G.SmTechRetaliate()         // v3.3 웨이브 브레이서
                        + G.W63HeroRetaliateBonus()   // v3.12 피닉스 슈트 (해방)
                        + G.W64WeatherRetaliate(Identity)   // v3.13 허리케인 — 각 캐릭터 보복 1
                        + G.W65HeroRetaliateBonus()    // v3.14 접촉(빌런) — 로그 보복 1
                        + G.HoodRetaliateBonus(Identity)   // 24062 하수도 통로 — 캐릭터 각각 보복 1
                        + (G.W6MansionRetaliateAura ? 1 : 0)   // 웨이브6 검수 C — 카페테리아(32127b) 각 캐릭터 보복 1
                        + (Play.Any(c => c.Def.Code == "41011" && !G.IsTextBlanked(c)) ? 1 : 0)   // v3.16.2 — 무기 훈련(사일록) 보복 1
                        + G.W74HeroRetaliateBonus()   // v3.16.3 — 아다만티움 도금(X-23) 보복 1
                        + G.W84RetaliateBonus(Identity)   // 나이트크롤러 검수 — 커트의 커틀러스(48004) 보복 1
                        + (Play.Any(c => c.Def.Code == "53034" && !G.IsTextBlanked(c)) ? 1 : 0)   // Wave 9 — 캡틴 아메리카의 방패 보복 1
                        + G.W101HeroRetaliateBonus()   // Wave 10 — 중장갑 형태·양날의 검 보복
                        + G.W103RetaliateBonus(Identity)   // Wave 10 — 캡의 방패(56143) 보복 1
                        + G.W106HeroRetaliateBonus()   // Wave 10 — 페르세우스의 방패+건틀릿 보복
                        + G.W111HeroRetaliateBonus()  // Wave 11 — 로닌 보복 1
                        + G.W115HeroRetaliateBonus(this)   // Wave 11 구간 E — 메탈 브레이서(62010) 보복
                        + G.W117HeroRetaliateBonus(this)   // Wave 11 구간 G — 용을 구현하다(64009) 기 카운터만큼 보복
                        + G.W73RetaliateBonus(Identity);   // 구간41 E3 — 공중 민첩성(아크엔젤) 이번 공격 보복 1
                }
            }
        }

        public int HeroThw
        {
            get
            {
                using (G.As(this))
                {
                    int v = HeroDef.Thw;
                    foreach (Card c in BonusCards)
                    {
                        if (c.Def.Code == "01065" && !G.IsTextBlanked(c)) v += 1;      // 히어로의 직감 — 정리1A C7 본문 무효 시 보정 없음
                        // v1.9.0 — 캠페인 기본 저지 업그레이드
                        if (c.Def.Code == "04159a" || c.Def.Code == "04159b") v += 1;
                        if (c.Def.Code == "04046" && !G.IsTextBlanked(c)) v += 1;      // 히어로의 직감 (웨이브2 재검사 — 본문 무효 시 보정 없음)
                        if (c.Def.Code == "04166") v -= 1;      // 반영웅 선전
                        // v2.7 — 로켓 추진 부츠(히어로 형태 저지 +1)
                        if (c.Def.Code == "16039" && Form == Form.Hero && !G.IsTextBlanked(c)) v += 1;   // 웨이브3 재검사 — 본문 무효 시 보정 없음
                        // v3.15.11 — 복종의 물약(16123): 장착된 아이덴티티 -1
                        if (c.Def.Code == "16123" && !G.IsTextBlanked(c)) v -= 1; // 구간16 재검수 — 본문 무효면 -1 없음
                        if (c.Def.Code == "40173") v -= 1;      // 웨이브7 검수 C — 사이킥 관성 -1
                        // v3.15.12 — 히어로의 직감(22019): 히어로 저지 +1
                        if (c.Def.Code == "22019" && !G.IsTextBlanked(c)) v += 1;
                        // v3.16.2 — 사이-나이프(41002a): 사일록 저지 +1
                        if (c.Def.Code == "41002a" && !G.IsTextBlanked(c)) v += 1;   // 웨이브7 검수 — 본문 무효 시 보정 없음
                        if (c.Def.Code == "46006" && !G.IsTextBlanked(c)) v += 1;   // Wave 8 — 아이스 슬라이드 저지 +1
                        if (c.Def.Code == "52009" && !G.IsTextBlanked(c)) v += 1;   // Wave 9 — 유기 거미줄 저지 +1
                    }
                    // 구간63 E10 — 아이덴티티에 붙은 조우 장착물의 인쇄 암약/저지 수치
                    // (오토바이 60187 +1 등). 코드 특례로 이미 센 카드는 제외한다.
                    if (Identity != null)
                        foreach (Card c in Identity.Attachments)
                            if (c.Def != null && c.Def.Kind == CardType.Attachment && !G.IsTextBlanked(c) &&
                                c.Def.Code != "40173" && c.Def.Code != "16149")
                                v += c.Def.Sch + c.Def.Thw;
                    // 파워 스톤(16149) 인쇄 +1 SCH/THW — 히어로에게 붙으면 저지 +1(2026-12-17 전수 대조, 실물 아이콘).
                    if (BonusCards.Any(c => c.Def.Code == "16149" && !G.IsTextBlanked(c))) v += 1;
                    v += G.W66FriendlyThwBonus();   // v3.15 M은 모조(범죄)
                    v += LeadFromTheFront;
                    v += Identity.TempThw;
                    v += G.V192HeroThwBonus();        // v1.9.2
                    v += G.Wave1BHeroThwBonus();
                    v += G.Wave3HeroThwBonus();       // v2.8 가디언즈의 지도자
                    v += G.MtsHeroThwBonus();         // v3.0 스펙트럼 포톤 · 노른 스톤
                    v += G.Wave4BNebulaPenalty(Identity);   // v3.15.12 자기 보존(22029)
                    v += G.Wave4HeroThwBonus();       // v3.1 네뷸라 굴하지 않는 집념
                    v += G.HoodThwBonus(Identity);    // v3.1 비밀 아지트
                    v += G.SmTechThwBonus();          // v3.3 S.H.I.E.L.D. 기술
                    v += G.W5FHeroThwBonus();         // v3.4 유기 거미줄
                    if (G.IsColossus && Play.Any(c => c.Def.Code == "32004" && !G.IsTextBlanked(c))) v += 1;   // v3.9 강철의 의지
                    v += G.W63HeroThwBonus();         // v3.12 피닉스 포스 (해방 -2)
                    v += G.W64StormThwBonus();        // v3.13 스톰의 왕관
                    v += G.W65HeroThwBonus();          // v3.14 로그의 재킷(아군에게 접촉)  
                    v += G.W71HeroThwBonus(this);       // v3.16 테크노바이러스 정화(승리 영역) +1
                    v += G.W74HeroThwBonus();           // v3.16.3 감시 전문가 +1 · "이제 화났어" -1
                    v += G.W82HeroThwBonus(this);       // v3.16.9 — 매직의 왕관([mental]/[wild] 맨 위 카드)
                    v += G.W84HeroThwBonus(this);       // v3.16.11 — 주빌리의 코트
                    v += G.W84HeroThwStatic(this);      // v3.16.11 — 매그니토의 갑옷(이번 라운드)
                    v += G.W93HeroStatBonus(this, false);   // v3.16.14 — 방사선 피폭
                    v += G.W95StatBonus(Identity);          // Wave 9 — 오코예 단계 보정
                    v += G.W101HeroStatBonus(this, "thw");  // Wave 10 — 형태 변환·단련 저지 보정
                    v += G.W105HeroThwBonus(this);          // Wave 10 — 영웅적 단련(58021) 저지 +1
                    v += G.W106StatBonus(Identity);         // Wave 10 — 올림푸스의 사자(59016)
                    v += G.W111HeroThwBonus(this);          // Wave 11 — 최선의 공격은... 방어 대체
                    v += G.W114HeroThwBonus(this);          // Wave 11 구간 D — 타고난 통찰(61036) +1
                    v += G.W115HeroStatBonus(this, false);  // Wave 11 구간 E — 의로운 목적(62019)
                    // 구간61 E5 — 최선의 공격은...(60052): THW 대신 DEF를 쓰고
                    // THW 보정은 전부 무시한다(DEF 보정은 HeroDef_에 이미 반영).
                    if (G.W111BestOffense(this)) return HeroDef_;
                    return Math.Max(0, v);
                }
            }
        }

        public int HeroAtk
        {
            get
            {
                using (G.As(this))
                {
                    int v = HeroDef.Atk;
                    foreach (Card c in BonusCards)
                    {
                        if (c.Def.Code == "01057") v += 1;      // 격투 훈련
                        if (c.Def.Code == "01028" && !G.IsTextBlanked(c)) v += 2;      // 초인적 힘 (쉬헐크) — 구간1 재검수 본문 무효면 보정 없음
                        // v1.9.0 — 호크아이의 활 · 격투 훈련 · 캠페인 기본 공격 업그레이드
                        if (c.Def.Code == "04002" && !G.IsTextBlanked(c)) v += 1;   // 웨이브2 재검사 — 본문 무효 시 보정 없음
                        if (c.Def.Code == "04041" && !G.IsTextBlanked(c)) v += 1;
                        if (c.Def.Code == "04160a" || c.Def.Code == "04160b") v += 1;
                        if (c.Def.Code == "04166") v -= 1;      // 반영웅 선전
                        // v2.7 — 로켓 사이버네틱 골격(히어로 형태 공격 +1)
                        if (c.Def.Code == "16035" && Form == Form.Hero && !G.IsTextBlanked(c)) v += 1;   // 웨이브3 재검사 — 본문 무효 시 보정 없음
                        // v3.15.11 — 복종의 물약(16123): 장착된 아이덴티티 -1
                        if (c.Def.Code == "16123" && !G.IsTextBlanked(c)) v -= 1; // 구간16 재검수 — 본문 무효면 -1 없음
                        if (c.Def.Code == "40173") v -= 1;      // 웨이브7 검수 C — 사이킥 관성 -1
                        if (c.Def.Code == "40092") v -= 1;   // 웨이브7 검수 B — 억제 목걸이 인쇄 -1 ATK
                        // v3.15.12 — 격투 훈련(25017): 히어로 공격 +1
                        if (c.Def.Code == "25017" && !G.IsTextBlanked(c)) v += 1;
                        // 웨이브4 검수 B — 드래곤팽(25006): 발키리 본인·히어로 형태일 때 상시 공격 +1.
                        // BonusCards는 이 플레이어의 카드만이라 2인에서 다른 플레이어에게 새지 않는다.
                        // 죽음의 빛 적 공격 시 추가 +1(합계 +2)은 ValkyrieAttackBonus가 맡는다.
                        if (c.Def.Code == "25006" && HeroIs("25001a") && Form == Form.Hero && !G.IsTextBlanked(c)) v += 1;
                        // v3.16.2 — 사이-카타나(41002b): 사일록 공격 +1
                        if (c.Def.Code == "41002b" && !G.IsTextBlanked(c)) v += 1;   // 웨이브7 검수 — 본문 무효 시 보정 없음
                        if (c.Def.Code == "46006" && !G.IsTextBlanked(c)) v += 1;   // Wave 8 — 아이스 슬라이드 공격 +1
                        // 인쇄 +1 ATK 장착물이 히어로에게 붙은 경우(2026-12-17 전수 대조, 실물 아이콘).
                        if ((c.Def.Code == "16149" || c.Def.Code == "22030") && !G.IsTextBlanked(c)) v += 1;   // 파워 스톤 · 치명적인 무기
                        if (c.Def.Code == "44040" && !G.IsTextBlanked(c)) v += 1;   // 구간42 E5 — 재생 방지 광선 인쇄 +1 ATK
                    }
                    // 구간63 E10 — 아이덴티티에 붙은 조우 장착물의 인쇄 공격 수치
                    // (스포츠카 60186 +1 등). 코드 특례로 이미 센 카드는 제외한다.
                    if (Identity != null)
                        foreach (Card c in Identity.Attachments)
                            if (c.Def != null && c.Def.Kind == CardType.Attachment && !G.IsTextBlanked(c) &&
                                c.Def.Code != "40173" && c.Def.Code != "40092" &&
                                c.Def.Code != "16149" && c.Def.Code != "22030" && c.Def.Code != "44040")
                                v += c.Def.Atk;
                    v += LeadFromTheFront;
                    v += Identity.TempAtk;
                    v += G.V192HeroAtkBonus();        // v1.9.2
                    v += G.Wave1BHeroAtkBonus();
                    v += G.Wave3HeroAtkBonus();       // v2.8 드랙스 복수 카운터·단검·격투 훈련
                    v += G.MtsHeroAtkBonus();         // v3.0 스펙트럼 감마 · 노른 스톤
                    v += G.Wave4BNebulaPenalty(Identity);   // v3.15.12 자기 보존(22029)
                    v += G.Wave4HeroAtkBonus();       // v3.1 비전 밀집 · 네뷸라 굴하지 않는 집념
                    v += G.HoodAtkBonus(Identity);    // v3.1 뒷골목 아지트
                    v += G.SmTechAtkBonus();          // v3.3 S.H.I.E.L.D. 기술
                    v += G.W5FHeroAtkBonus();         // v3.4 거대 나무 망치
                    if (G.IsColossus && Play.Any(c => c.Def.Code == "32005" && !G.IsTextBlanked(c))) v += 1;   // v3.9 티타늄 근육
                    v += G.W63HeroAtkBonus();         // v3.12 피닉스 포스 (해방 +2)
                    v += G.W64WeatherAtkMod(Identity);   // v3.13 뇌우 +1 · 눈보라 -1
                    v += G.W64HeroAtkBonus();         // v3.13 아다만티움 골격
                    v += G.W71HeroAtkBonus(this);     // v3.16 테크노바이러스 정화(승리 영역) +1
                    v += G.W65HeroAtkBonus();          // v3.14 로그의 재킷(적에게 접촉)
                    v -= G.W66FriendlyAtkPenalty();    // v3.15 법과 질서(범죄) — 아군 공격 -2
                    v += G.W6MansionAtkBonus(Identity);   // 웨이브6 검수 C — 안뜰(32129b) 각 캐릭터 공격 +1
                    v += G.W74HeroAtkBonus(Identity);     // v3.16.3 X-23 발톱 · 전투 전문가 · "이제 화났어" · 레이저 소드
                    v += G.W82HeroAtkBonus(this);         // v3.16.9 — 소울소드([physical]/[wild] 맨 위 카드)
                    v += G.W84HeroAtkBonus(this);         // v3.16.11 — 주빌리의 선글라스
                    v += G.W84HeroAtkStatic(this);        // v3.16.11 — 매그니토의 갑옷(이번 라운드)
                    v += G.W93HeroStatBonus(this, true);   // v3.16.14 — 방사선 피폭·하늘의 지배자
                    v += G.W95StatBonus(Identity);          // Wave 9 — 오코예 단계 보정
                    v += G.W101HeroStatBonus(this, "atk");  // Wave 10 — 형태 변환·단련 공격 보정
                    v += G.W105HeroAtkBonus(this);          // Wave 10 — 끼워진 카드마다 공격 +1
                    v += G.W106StatBonus(Identity);         // Wave 10 — 올림푸스의 사자(59016)
                    v += G.W111HeroAtkBonus(this);          // Wave 11 — 빌리 클럽 +1 · 최선의 공격은... 방어 대체
                    v += G.W114HeroAtkBonus(this);          // Wave 11 구간 D — 타고난 공격성(61034) +1
                    v += G.W115HeroStatBonus(this, true);   // Wave 11 구간 E — 의로운 목적(62019)
                    // 구간61 E5 — 최선의 공격은...(60052): ATK 대신 DEF를 쓰고
                    // ATK 보정(빌리 클럽 등)은 전부 무시한다.
                    if (G.W111BestOffense(this)) return HeroDef_;
                    return Math.Max(0, v);
                }
            }
        }

        /// <summary>히어로의 방어력 — 헬멧·코스믹 플라이트 등 반영.</summary>
        public int HeroDef_
        {
            get
            {
                using (G.As(this))
                {
                    int v = HeroDef.Def;
                    foreach (Card c in BonusCards)
                    {
                        if (c.Def.Code == "01016") v += Aerial ? 2 : 1;   // 캡틴 마블의 헬멧
                        if (c.Def.Code == "01081") v += 1;   // 방탄조끼
                        if (c.Def.Code == "03009") v += 1;   // 캡틴 아메리카의 방패
                        // v1.9.0 — 캠페인 기본 방어 업그레이드
                        if (c.Def.Code == "04161a" || c.Def.Code == "04161b") v += 1;
                        if (c.Def.Code == "04166") v -= 1;      // 반영웅 선전
                        // v3.15.11 — 복종의 물약(16123): 장착된 아이덴티티 방어 -1
                        if (c.Def.Code == "16123" && !G.IsTextBlanked(c)) v -= 1; // 구간16 재검수 — 본문 무효면 -1 없음
                        // v3.16.2 — 무술 훈련(41009): 사일록 방어 +1
                        if (c.Def.Code == "41009" && !G.IsTextBlanked(c)) v += 1;
                        if (c.Def.Code == "46006" && !G.IsTextBlanked(c)) v += 1;   // Wave 8 — 아이스 슬라이드 방어 +1
                        if (c.Def.Code == "53013" && !G.IsTextBlanked(c) && HeroIs("53001a")) v += 1;   // Wave 9 — 비브라늄 미세 직조: 팔콘 방어 +1
                        if (c.Def.Code == "53034" && !G.IsTextBlanked(c)) v += 1;   // Wave 9 — 캡틴 아메리카의 방패 방어 +1
                        // 웨이브4 검수 B — 발키리의 창(25005): 발키리 본인·히어로 형태일 때 상시 방어 +1.
                        // BonusCards는 이 플레이어의 카드만이라 2인에서 다른 플레이어에게 새지 않는다.
                        // 죽음의 빛 적 방어 시 추가 +1(합계 +2)은 ValkyrieDefenseBonus가 맡는다.
                        if (c.Def.Code == "25005" && HeroIs("25001a") && Form == Form.Hero && !G.IsTextBlanked(c)) v += 1;
                    }
                    v += Identity.TempDef;
                    if (V192RapidGrowthDef) v += 2;   // 급속 성장(13005) 기본 방어 사용 중 +2
                    v += G.V192HeroDefBonus();        // v1.9.2
                    v += G.Wave1BHeroDefBonus();
                    v += G.MtsHeroDefBonus();         // v3.0 스펙트럼 펄서 · 노른 스톤
                    v += G.Wave4BNebulaPenalty(Identity);   // v3.15.12 자기 보존(22029)
                    v += G.Wave4HeroDefBonus();       // v3.1 비전 밀집
                    v += G.SmTechDefBonus();          // v3.3 웨이브 브레이서
                    v += G.W72CampaignDefBonus();     // v3.16.1 — 방어 준비 완료
                    v += G.W84HeroDefBonus(this);         // v3.16.11 — 커트의 커틀러스
                    v += G.W84HeroDefStatic(this);        // v3.16.11 — 매그니토의 갑옷(이번 라운드)
                    v += G.W64StormDefBonus();        // v3.13 스톰의 망토
                    v += G.W71HeroDefBonus(this);     // v3.16 테크노바이러스 정화(승리 영역) +1
                    v += G.W74HeroDefBonus();         // v3.16.3 방어 전문가 +1
                    v += G.W82HeroDefBonus(this);     // v3.16.9 — 신비한 갑옷([energy]/[wild] 맨 위 카드)
                    v += G.W101HeroStatBonus(this, "def");  // Wave 10 — 형태 변환·단련 방어 보정
                    v += G.W106StatBonus(Identity);         // Wave 10 — 올림푸스의 사자(59016)
                    v += G.W111HeroDefBonus(this);          // Wave 11 — 타고난 반사신경·최선의 공격은...·로닌
                    v += G.W114HeroDefBonus(this);          // Wave 11 구간 D — 가죽 재킷(61011) 제시카 방어 +2
                    v += G.W117HeroDefBonus(this);          // Wave 11 구간 G — 루크 케이지(64022) 특성 공유 시 방어 +1
                    return Math.Max(0, v);
                }
            }
        }

        public int HeroRec
        {
            get
            {
                return AlterDef.Rec + (BonusCards.Any(c => c.Def.Code == "05033" && !G.IsTextBlanked(c)) ? 2 : 0)
                    + (BonusCards.Any(c => c.Def.Code == "10008" && !G.IsTextBlanked(c)) ? 2 : 0)
                    + (BonusCards.Any(c => c.Def.Code == "04162a" || c.Def.Code == "04162b") ? 1 : 0)   // v1.9.0 캠페인 기본 회복
                    + (BonusCards.Any(c => c.Def.Code == "27191" && !G.IsTextBlanked(c)) ? 1 : 0)   // 웨이브5 재검사 D — 27191 회복 +1
                    + G.Wave4RecBonus()    // v3.1 비전 밀집
                    + G.W63AlterEgoRecBonus()   // v3.12 휴식 시간
                    + G.W84ChapelRecBonus(this)   // 나이트크롤러 검수 — 커트의 예배당(48003) REC +1
                    + G.W105RecBonus(this)        // Wave 10 — 자비스(58024) 단계 끝까지 회복 +2
                    + G.W111RecBonus(this);       // Wave 11 — 매기 수녀 일상 +3
            }
        }

        /// <summary>
        /// 히어로 수치 보정을 주는 이 플레이어의 카드 — 플레이 영역 + 아이덴티티에 장착된 카드.
        /// (v2.0 Phase 3: 예전에는 Play 만 보아서, 아이덴티티에 붙은 01057 격투 훈련의 +1 이 빠졌다.
        ///  지금은 01057 이 플레이 영역으로 가지만, 어떤 경로로든 아이덴티티에 붙은 같은 카드도 빠짐없이 센다.)
        /// </summary>
        public IEnumerable<Card> BonusCards
        {
            get
            {
                foreach (Card c in Play) yield return c;
                if (Identity != null)
                    foreach (Card a in Identity.Attachments) yield return a;
            }
        }

        public int AllyLimit
        {
            get { using (G.As(this)) { return 3 + (Play.Any(c => c.Def.Code == "01073" || c.Def.Code == "53022") ? 1 : 0) + G.Wave1AllyLimitBonus() + G.Wave3AllyLimitBonus() + G.W63AllyLimitBonus() + G.MtsAllyLimitBonus() + G.W66AllyLimitModifier() + (Play.Any(c => c.Def != null && c.Def.Code == "22021" && !G.IsTextBlanked(c)) ? 1 : 0) + G.W97FlightSquadronAllyLimit(this); } }
        }

        /// <summary>동료 수 — v3.15.10: 12014 스팅어 · v3.15.12: 21180b 코스모 · 21139b 오딘은 "동료 한도에 포함되지 않는다".</summary>
        public int AllyCount { get { return Play.Count(c => G.CountsTowardAllyLimit(this, c)); } }

        /// <summary>3면 변신 영웅인가.</summary>
        public bool IsThreeForm { get { return GiantHeroDef != null && TinyHeroDef != null; } }

        /// <summary>이 영웅(히어로 면)이 그 카드인가 — 3면 영웅은 타이니 면 코드로도 확인한다.</summary>
        public bool HeroIs(string code)
        {
            if (HeroDef != null && HeroDef.Code == code) return true;
            if (TinyHeroDef != null && TinyHeroDef.Code == code) return true;
            return false;
        }

        public bool IsTiny { get { return Form == Form.Hero && Size == HeroSize.Tiny; } }
        public bool IsGiant { get { return Form == Form.Hero && Size == HeroSize.Giant; } }

        /// <summary>카드 플레이 비용 추가(마법적 정지).</summary>
        public bool V192MagicSuspension
        {
            get { return Identity != null && Identity.Attachments.Any(a => a.Def.Code == "15026"); }
        }

        /// <summary>인보케이션 덱 맨 위 카드(없으면 null).</summary>
        public Card InvocationTop { get { return InvocationDeck.Count > 0 ? InvocationDeck[0] : null; } }

        public string InvocationSummary
        {
            get
            {
                return $"인보케이션 {InvocationDeck.Count}장" + (InvocationDiscard.Count > 0 ? $" · 버림 {InvocationDiscard.Count}" : "");
            }
        }
    }

    public sealed partial class Game
    {
        /// <summary>구간37 A5 — 동료 한도에 세는 동료인가(AllyCount·한도 초과 버리기
        /// 후보가 같은 기준을 쓴다). 한도 제외 동료(스팅어·코스모·오딘·매그니토·
        /// 켈리·몰록·구출된 포로·호프·롱샷·연결 동료·구출 동료 등)는 세지 않는다.</summary>
        public bool CountsTowardAllyLimit(PlayerState owner, Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Ally || c.Def.Permanent) return false;
            switch (c.Def.Code)
            {
                case "12014": case "21180b": case "21139a": case "21139b":
                case "32172b": case "32066": case "32088b": case "40079":
                case "50091": case "40130": case "39071":
                case "55063": case "55064": case "55065": case "55066":
                    return false;
            }
            if (W93IsRescuedAlly(c)) return false;
            if (owner != null && W84LinkedAllyFree(owner, c)) return false;
            return true;
        }

        // ══════════════════════════════════════════════ 플레이어 목록 · Active 컨텍스트 (v2.0)

        /// <summary>이 게임의 모든 플레이어. Phase 1 에서는 항상 1명이다.</summary>
        public readonly List<PlayerState> Players = new List<PlayerState>();

        /// <summary>지금 규칙을 처리 중인 플레이어(0-based).</summary>
        public int ActiveIndex;

        /// <summary>이번 라운드의 선 플레이어(0-based). Phase 1 에서는 항상 0.</summary>
        public int FirstPlayerIndex;

        /// <summary>지금 규칙을 처리 중인 플레이어. 1인 게임에서는 항상 Players[0].</summary>
        public PlayerState Active { get { return Players[ActiveIndex]; } }

        /// <summary>
        /// 이 게임의 플레이어 수. 지금은 1인 전용이라 항상 1이다(Phase 2 에서 2인 허용).
        /// [per_hero] 값(카드 인쇄의 '플레이어당 N')은 이 수를 곱해 해석한다.
        /// </summary>
        public int PlayerCount { get { return Players.Count; } }

        /// <summary>플레이어가 하나도 없으면 만든다(1인 게임: Players[0]).</summary>
        private void EnsurePlayers()
        {
            if (Players.Count == 0)
            {
                Players.Add(new PlayerState(this, 0));
                ActiveIndex = 0;
                FirstPlayerIndex = 0;
            }
            if (ActiveIndex < 0 || ActiveIndex >= Players.Count) ActiveIndex = 0;
        }

        /// <summary>
        /// v2.0 Phase 2 — 플레이어 수를 n(1 또는 2)으로 맞춘다.
        /// 기존 PlayerState 는 재사용하고(9.3 설계 메모), 모자랄 때만 새로 만든다.
        /// 줄일 때는 뒤쪽 플레이어를 잘라낸다(1인 게임으로 돌아갈 때).
        /// </summary>
        public void EnsurePlayerCount(int n)
        {
            if (n < 1) n = 1;
            if (n > 2) n = 2;
            EnsurePlayers();
            while (Players.Count < n) Players.Add(new PlayerState(this, Players.Count));
            if (Players.Count > n) Players.RemoveRange(n, Players.Count - n);
            if (ActiveIndex < 0 || ActiveIndex >= Players.Count) ActiveIndex = 0;
            if (FirstPlayerIndex < 0 || FirstPlayerIndex >= Players.Count) FirstPlayerIndex = 0;
        }

        /// <summary>탈락하지 않은 플레이어들(플레이어 순서).</summary>
        public List<PlayerState> LivingPlayers
        {
            get
            {
                var list = new List<PlayerState>();
                foreach (PlayerState p in PlayersInPlayerOrder()) if (!p.Defeated) list.Add(p);
                return list;
            }
        }

        /// <summary>
        /// v3.8.4 — 선 플레이어부터 플레이어 순서대로 도는, 탈락하지 않은 플레이어 목록.
        /// (수렁 아이콘의 추가 조우 카드를 '플레이어 순서'로 나눌 때 쓴다.)
        /// </summary>
        /// <summary>
        /// 구간5B — 선 플레이어부터 플레이어 순서대로 도는 전 플레이어 목록(탈락 포함).
        /// "각 플레이어/플레이어 순서대로" 효과 해결은 고정 배열 순서가 아니라 이 순서를 쓴다.
        /// 탈락 제외는 각 호출처의 기존 판정을 그대로 둔다(집합은 Players와 같고 순서만 다르다).
        /// </summary>
        public List<PlayerState> PlayersInPlayerOrder()
        {
            var list = new List<PlayerState>();
            if (Players.Count == 0) return list;
            int start = Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex));
            for (int k = 0; k < Players.Count; k++)
                list.Add(Players[(start + k) % Players.Count]);
            return list;
        }

        public List<PlayerState> LivingPlayersFromFirst()
        {
            var list = new List<PlayerState>();
            if (Players.Count == 0) return list;
            int start = Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex));
            for (int k = 0; k < Players.Count; k++)
            {
                PlayerState p = Players[(start + k) % Players.Count];
                if (!p.Defeated) list.Add(p);
            }
            return list;
        }

        /// <summary>이 카드를 소유한 플레이어(아이덴티티로 찾는다). 없으면 null.</summary>
        public PlayerState PlayerOf(Card identity)
        {
            if (identity == null) return null;
            foreach (PlayerState p in Players) if (p.Identity == identity) return p;
            return null;
        }

        /// <summary>모든 플레이어의 플레이 영역(카드 소유 구역)을 합친 것 — 고유 카드 판정용(3.9).</summary>
        public IEnumerable<Card> AllPlay
        {
            get
            {
                foreach (PlayerState p in Players)
                    foreach (Card c in p.Play) yield return c;
            }
        }

        /// <summary>플레이어 순서상 다음 사람(끝이면 첫 사람) — 선 플레이어 토큰 이동용.</summary>
        public PlayerState NextPlayer(PlayerState p)
        {
            if (Players.Count == 0) return null;
            int i = p == null ? 0 : p.Index;
            return Players[(i + 1) % Players.Count];
        }

        /// <summary>지금 플레이어 다음 순서의, 아직 탈락하지 않은 플레이어. 없으면 null.</summary>
        public PlayerState NextLivingPlayer(PlayerState p)
        {
            if (Players.Count == 0) return null;
            int start = p == null ? 0 : p.Index;
            for (int k = 1; k <= Players.Count; k++)
            {
                PlayerState q = Players[(start + k) % Players.Count];
                if (!q.Defeated) return q;
            }
            return null;
        }

        /// <summary>
        /// 규칙 처리 중 Active 를 이 플레이어로 맞춘다. 중첩 사용 가능.
        /// <c>using (As(p)) { ... }</c> — struct 라 할당이 없다.
        /// </summary>
        public ActiveScope As(PlayerState p)
        {
            int saved = ActiveIndex;
            if (p != null) ActiveIndex = p.Index;
            return new ActiveScope(this, saved);
        }

        /// <summary>Active 를 p 로 맞춰 동작을 실행하고 되돌린다(플레이어 경계를 넘는 루프용).</summary>
        public void RunFor(PlayerState p, Action action)
        {
            using (As(p)) { action(); }
        }

        public struct ActiveScope : IDisposable
        {
            private readonly Game _g;
            private readonly int _saved;
            internal ActiveScope(Game g, int saved) { _g = g; _saved = saved; }
            public void Dispose()
            {
                if (_g != null && _g.ActiveIndex != _saved) _g.ActiveIndex = _saved;
            }
        }

        // ══════════════════════════════════════─ 조우 측 효과 컨텍스트 (v3.8.4)

        /// <summary>
        /// 지금 해결 중인 효과가 조우 카드·빌런·시나리오 같은 **조우 측** 출처인 깊이.
        /// 원작 RRG: 위기 아이콘은 플레이어 카드의 메인 음모 위협 제거만 막고 조우 카드 능력은 막지 않는다.
        /// 조우 카드 해결·조우 핸들러 실행 동안 이 값이 0보다 크면 <see cref="RemoveThreat"/> 는
        /// 출처를 <see cref="ThreatRemovalSource.Encounter"/> 로 본다.
        /// </summary>
        public int EncounterEffectDepth;

        /// <summary>지금 조우 측(조우 카드·빌런·시나리오) 효과를 해결하는 중인가.</summary>
        public bool InEncounterEffect { get { return EncounterEffectDepth > 0; } }

        /// <summary><c>using (AsEncounterEffect()) { ... }</c> — 조우 측 효과 범위. 중첩 가능.</summary>
        public EncounterEffectScope AsEncounterEffect()
        {
            EncounterEffectDepth++;
            return new EncounterEffectScope(this);
        }

        public struct EncounterEffectScope : IDisposable
        {
            private readonly Game _g;
            internal EncounterEffectScope(Game g) { _g = g; }
            public void Dispose()
            {
                if (_g != null && _g.EncounterEffectDepth > 0) _g.EncounterEffectDepth--;
            }
        }

        // ══════════════════════════════════════─ 효과 출처 추적 (2026-12-17)
        // 카드 효과가 발동해 선택/처리가 필요할 때, 어떤 카드의 효과인지와
        // 무슨 일이 일어나는지를 창 맨 위에 보여 주기 위한 범위.
        // 발동 지점(카드 플레이·능력 발동·반응 실행·조우 해결 등)에서
        // using (EffectScope(card, summary)) 로 감싸면, 그 안에서 뜨는
        // ChoicePrompt에 Choose()가 출처를 실어 준다. 중첩하면 안쪽이 우선한다.

        // 구간14 재검수 C — 출처 카드 객체와 그 조종자까지 함께 싣는다.
        // "당신이 준 피해"(로켓 16029a·16032 등)는 Active가 누구인지가 아니라
        // 피해를 준 카드가 누구의 아이덴티티/조종 카드인지로 판정해야 하기 때문이다
        // (로켓 턴 동료 능력 피해는 제외, 다른 플레이어 턴 로켓 조종 업그레이드
        // 피해는 포함). 조종자는 범위를 여는 시점에 확정한다 — 해결 도중 카드가
        // 버린 더미로 가거나 장착이 풀려도 출처가 바뀌지 않게.
        private readonly List<(string Name, string Code, string Summary, Card Source, PlayerState Controller, bool AttackLabel, bool ThwartLabel, int Id)> _effectStack =
            new List<(string, string, string, Card, PlayerState, bool, bool, int)>();
        private int _effectScopeSeq;

        /// <summary>구간49 A4 — 지금 해결 중인 가장 안쪽 효과 범위의 고유 번호(없으면 0).
        /// 같은 능력 해결 안에서 피해가 여러 번 나뉘어 들어가도 공격 트리거를 한 번만
        /// 발동시키는 중복 방지 키로 쓴다.</summary>
        public int CurrentEffectScopeId =>
            _effectStack.Count > 0 ? _effectStack[_effectStack.Count - 1].Id : 0;

        /// <summary>
        /// 정리2 묶음1 — 능력 라벨 공용 판정. 인쇄 특성([[Attack]]·[[Thwart]])이나
        /// 본문 라벨((attack)·(attack/thwart)·(defense/thwart) 등)이 있으면 그 분류의
        /// 능력이다. 카드에 능력이 여럿이면 어느 능력을 해결 중인지 범위만으로 가릴 수
        /// 없어 카드 단위 판정이다(기존 [[Attack]] 이벤트 판정과 같은 거칠기).
        /// </summary>
        public static bool DefHasAbilityLabel(CardDef def, string label)
        {
            if (def == null || string.IsNullOrEmpty(label)) return false;
            if (TraitsContain(def.Traits, label)) return true;
            string t = (def.TextEn ?? "").ToLowerInvariant();
            string l = label.ToLowerInvariant();
            return t.Contains("(" + l + ")") || t.Contains("(" + l + "/") ||
                   t.Contains("/" + l + ")") || t.Contains("/" + l + "/");
        }

        /// <summary>지금 해결 중인 가장 안쪽 능력이 (attack) 라벨인가.
        /// 이벤트 플레이 범위(PlayCard)는 해결이 끝난 뒤의 반응까지 감싸므로 라벨을
        /// 싣지 않고, 이벤트 해결 중 판정은 ResolvingEventCard가 맡는다. 반응·난입
        /// offer 범위(UseOffer)는 이벤트 카드여도 그 능력 자체라 라벨을 싣는다.</summary>
        public bool CurrentAbilityIsAttack =>
            _effectStack.Count > 0 && _effectStack[_effectStack.Count - 1].AttackLabel;

        /// <summary>지금 해결 중인 가장 안쪽 능력이 (thwart) 라벨인가.</summary>
        public bool CurrentAbilityIsThwart =>
            _effectStack.Count > 0 && _effectStack[_effectStack.Count - 1].ThwartLabel;

        // 큰 변경(2026-12-25) — 라벨 능력 단위화 1차: 카드 단위 판정이 기본값이고,
        // 한 카드에 공격/비공격·공격/저지 능력이 섞인 경우(태양 광선 26008·적응형
        // 깃털 42003·전략 회의 61019·에너지 채널 01018) 해결 지점이 능력 단위
        // 라벨을 명시해 덮는다. 이벤트는 ResolvingEventCard 카드 단위 판정 위에
        // EventAbilityLabelScope로, 비이벤트 능력·반응 offer는 EffectScope의
        // attackLabel/thwartLabel 인자로 덮는다. 명시가 없으면 종전 카드 단위
        // 판정 그대로라 기존 호출처 동작은 바뀌지 않는다.
        private readonly List<(bool? Attack, bool? Thwart)> _eventAbilityLabels =
            new List<(bool?, bool?)>();

        /// <summary>해결 중 이벤트의 지금 능력이 (attack) 라벨인가(능력 단위 명시 우선).</summary>
        public bool CurrentEventAbilityIsAttack =>
            ResolvingEventCard != null &&
            (_eventAbilityLabels.Count > 0 && _eventAbilityLabels[_eventAbilityLabels.Count - 1].Attack.HasValue
                ? _eventAbilityLabels[_eventAbilityLabels.Count - 1].Attack.Value
                : DefHasAbilityLabel(ResolvingEventCard.Def, "Attack"));

        /// <summary>해결 중 이벤트의 지금 능력이 (thwart) 라벨인가(능력 단위 명시 우선).</summary>
        public bool CurrentEventAbilityIsThwart =>
            ResolvingEventCard != null &&
            (_eventAbilityLabels.Count > 0 && _eventAbilityLabels[_eventAbilityLabels.Count - 1].Thwart.HasValue
                ? _eventAbilityLabels[_eventAbilityLabels.Count - 1].Thwart.Value
                : DefHasAbilityLabel(ResolvingEventCard.Def, "Thwart"));

        /// <summary>모달 이벤트의 한쪽 능력 해결 구간에 능력 단위 라벨을 명시한다.</summary>
        public EventAbilityLabelScopeHandle EventAbilityLabelScope(bool? attack, bool? thwart)
        {
            _eventAbilityLabels.Add((attack, thwart));
            return new EventAbilityLabelScopeHandle(this);
        }

        public struct EventAbilityLabelScopeHandle : IDisposable
        {
            private readonly Game _g;
            internal EventAbilityLabelScopeHandle(Game g) { _g = g; }
            public void Dispose()
            {
                if (_g != null && _g._eventAbilityLabels.Count > 0)
                    _g._eventAbilityLabels.RemoveAt(_g._eventAbilityLabels.Count - 1);
            }
        }

        /// <summary>지금 해결 중인 가장 안쪽 효과의 출처(없으면 빈 값).</summary>
        public (string Name, string Code, string Summary) CurrentEffect =>
            _effectStack.Count > 0
                ? (_effectStack[_effectStack.Count - 1].Name,
                   _effectStack[_effectStack.Count - 1].Code,
                   _effectStack[_effectStack.Count - 1].Summary)
                : ("", "", "");

        /// <summary>구간14 재검수 C — 지금 해결 중인 가장 안쪽 효과의 출처 카드(없으면 null).
        /// 안쪽 범위가 카드 없이 열렸으면 바깥 카드로 거슬러 올라가지 않는다
        /// (그 피해는 바깥 카드가 준 것이 아니다).</summary>
        public Card CurrentEffectSourceCard =>
            _effectStack.Count > 0 ? _effectStack[_effectStack.Count - 1].Source : null;

        /// <summary>구간14 재검수 C — 출처 카드의 조종자(범위를 연 시점 확정, 없으면 null).</summary>
        public PlayerState CurrentEffectController =>
            _effectStack.Count > 0 ? _effectStack[_effectStack.Count - 1].Controller : null;

        // ══════════════ 큰 작업 1번 — 출처·행위자 추적 구조 변경 (2026-12-26)
        // DealDamage/RemoveThreat/PlaceThreat 진입점에서 출처 이름이 실물 카드
        // 하나로 유일하게 확정되면 그 카드를 이 스택에 실어, 하위 판정
        // (인쇄 자원·행위자·출처 캐릭터)이 이름 재탐색·활성 플레이어 추정 없이
        // 출처 카드와 조종자를 그대로 쓴다. 라벨·창 표시는 건드리지 않는다
        // (EffectScope와 분리 — 공격 라벨 판정 변화 방지).
        private readonly List<Card> _resolvedSourceStack = new List<Card>();

        /// <summary>진입점에서 확정된 출처 카드(없으면 null).</summary>
        public Card CurrentResolvedSourceCard =>
            _resolvedSourceStack.Count > 0 ? _resolvedSourceStack[_resolvedSourceStack.Count - 1] : null;

        public ResolvedSourceScope PushResolvedSource(Card source)
        {
            _resolvedSourceStack.Add(source);
            return new ResolvedSourceScope(this);
        }

        public struct ResolvedSourceScope : IDisposable
        {
            private readonly Game _g;
            internal ResolvedSourceScope(Game g) { _g = g; }
            public void Dispose()
            {
                if (_g != null && _g._resolvedSourceStack.Count > 0)
                    _g._resolvedSourceStack.RemoveAt(_g._resolvedSourceStack.Count - 1);
            }
        }

        /// <summary>출처를 확정하지 못해 폴백(활성 플레이어 추정·이름 모호 등)을 쓴 지점 기록.
        /// 같은 항목은 한 번만 남긴다. 남은 폴백 목록 보고·회귀 확인용.</summary>
        public readonly List<string> SourceFallbackLog = new List<string>();

        public void RecordSourceFallback(string kind, string sourceName)
        {
            string entry = kind + ": " + (string.IsNullOrEmpty(sourceName) ? "(이름 없음)" : sourceName);
            if (SourceFallbackLog.Count < 200 && !SourceFallbackLog.Contains(entry))
                SourceFallbackLog.Add(entry);
        }

        /// <summary>출처 이름이 실물 카드 하나로 유일하게 확정되는가.
        /// 같은 이름 실물이 여럿이어도 카드 코드와 조종자가 전부 같으면 하나로 본다.
        /// 코드나 조종자가 갈리면 추정하지 않고 null + 폴백 기록.</summary>
        public Card ResolveSourceCardUnique(string sourceName)
        {
            string name = NormalizeSourceCardName(sourceName);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (IEnumerable<Card> zone in new[] { InPlayCards(), OffPlayCards() })
            {
                Card found = null;
                string foundCode = null;
                PlayerState foundCtl = null;
                bool any = false, ambiguous = false;
                foreach (Card c in zone)
                {
                    if (c == null || c.Def == null || c.Name != name) continue;
                    any = true;
                    PlayerState ctl = EffectSourceControllerOf(c) ?? c.Owner;
                    if (found == null) { found = c; foundCode = c.Def.Code; foundCtl = ctl; }
                    else if (c.Def.Code != foundCode || !ReferenceEquals(ctl, foundCtl))
                        ambiguous = true;
                }
                if (!any) continue;
                if (ambiguous)
                {
                    RecordSourceFallback("동명 이종/조종자 갈림", sourceName);
                    return null;
                }
                return found;
            }
            return null;
        }

        /// <summary>
        /// 정리2 묶음2 근사7·10 공용 — 이번 피해의 출처 카드가 그 인쇄 자원을 가졌는가.
        /// 해결 중 이벤트 → 타격 중인 공격자 → 효과 출처 범위 카드 순으로 확정하고,
        /// 어느 것도 없으면 출처 이름으로 플레이 영역·아이덴티티를 찾는 폴백을 쓴다
        /// (노출된 저거너트 40122b의 이름 휴리스틱과 모조 5장의 범위 판정을 하나로 합침).
        /// 출처 카드가 확정됐으면 이름 폴백으로 뒤집지 않는다.
        /// 정리4 묶음A 근사7 — 범위를 열지 않는 직접 DealDamage도 출처를 판정하게
        /// 이름 폴백을 전 구역(플레이·손패·덱·버린 더미·조우·따로 빼 둠·장착물)과
        /// 카드 데이터베이스(같은 한글명 정의가 전부 일치할 때만)로 넓혔다.
        /// 출처 문자열의 꼬리표("(부스트)"·"(압살)"·"보복 (이름)"·"이름 암약")는
        /// 실제 카드명으로 정규화한다. 호출부 수백 곳에 인자를 박는 대신
        /// DealDamage의 선택적 sourceCard 인자(알려진 자리만 연결)와 이 폴백을
        /// 겹쳐 누락이 구조적으로 사라지게 한다.
        /// </summary>
        public bool SourceHasPrintedResource(string type, string sourceName = null)
        {
            Card src = ResolvingEventCard ?? GmwCurrentStrikeAttacker ?? CurrentEffectSourceCard ?? CurrentResolvedSourceCard;
            if (src != null && src.Def != null)
                return src.Def.Res != null && src.Def.Res.Contains(type);
            if (sourceName == "기본 공격" && Active != null && Active.Identity != null &&
                Active.Identity.Def != null && Active.Identity.Def.Res != null)
                return Active.Identity.Def.Res.Contains(type);
            string name = NormalizeSourceCardName(sourceName);
            if (string.IsNullOrEmpty(name)) return false;
            // 1) 지금 판에 있는 실물(플레이 영역·아이덴티티·적·음모·장착물)
            bool? inPlay = PrintedResourceOfNamed(InPlayCards(), name, type);
            if (inPlay.HasValue) return inPlay.Value;
            // 2) 그 밖의 구역 실물(손패·덱·버린 더미·조우 덱/버린 더미·따로 빼 둠)
            bool? elsewhere = PrintedResourceOfNamed(OffPlayCards(), name, type);
            if (elsewhere.HasValue) return elsewhere.Value;
            // 3) 실물이 어느 구역에도 없으면(게임에서 제거 등) 데이터베이스 정의 —
            //    같은 한글명 정의가 전부 같은 답일 때만 확정한다(동명 이종 카드 오판 방지).
            var defs = CardDatabase.All.Values
                .Where(d => d != null && d.Ko == name).ToList();
            if (defs.Count == 0) return false;
            bool any = defs.Any(d => d.Res != null && d.Res.Contains(type));
            bool all = defs.All(d => d.Res != null && d.Res.Contains(type));
            return any && all;
        }

        /// <summary>정리4 묶음A — 출처 문자열에서 실제 카드명만 뽑는다.
        /// "보복 (이름)"→이름, "이름 (부스트)/(압살)/(선동)"→이름, "이름 암약"→이름.
        /// 라벨뿐인 출처("보복"·"결과 피해"·"압살" 등)는 빈 문자열이라 판정하지 않는다
        /// (그 자리는 DealDamage sourceCard 인자로 출처 캐릭터를 직접 넘긴다).</summary>
        public static string NormalizeSourceCardName(string sourceName)
        {
            if (string.IsNullOrWhiteSpace(sourceName)) return "";
            string s = sourceName.Trim();
            if (s.StartsWith("보복 (") && s.EndsWith(")"))
                return s.Substring(4, s.Length - 5).Trim();
            foreach (string suffix in new[] { " (부스트)", " (압살)", " (선동)", " 암약" })
                if (s.EndsWith(suffix)) { s = s.Substring(0, s.Length - suffix.Length).Trim(); break; }
            if (s == "보복" || s == "결과 피해" || s == "압살" || s == "기본 공격" ||
                s == "기본 저지" || s == "테스트 모드" || s == "캠페인 진행")
                return "";
            return s;
        }

        /// <summary>같은 이름 실물이 있으면 인쇄 자원 보유 여부. 동명 실물의 답이 갈리면
        /// 종전 판정(하나라도 있으면 보유)을 유지하고, 없으면 null.</summary>
        private bool? PrintedResourceOfNamed(IEnumerable<Card> cards, string name, string type)
        {
            // 큰 작업 1번 — 동명 실물의 답이 갈리면 "하나라도 있으면 보유"로 추정하지
            // 않는다. 확정할 수 없으면 폴백 기록을 남기고 null(미확정)로 돌려준다.
            bool found = false, any = false, all = true;
            foreach (Card c in cards)
            {
                if (c == null || c.Def == null || c.Name != name) continue;
                found = true;
                bool has = c.Def.Res != null && c.Def.Res.Contains(type);
                any |= has;
                all &= has;
            }
            if (!found) return null;
            if (any && !all)
            {
                RecordSourceFallback("동명 이종 인쇄 자원 갈림", name);
                return null;
            }
            return any;
        }

        /// <summary>정리4 묶음A — 판에 있는 카드 전부(장착물 포함).</summary>
        public IEnumerable<Card> InPlayCards()
        {
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                if (p.Identity != null)
                {
                    yield return p.Identity;
                    foreach (Card a in p.Identity.Attachments) yield return a;
                }
                foreach (Card c in p.Play)
                {
                    yield return c;
                    foreach (Card a in c.Attachments) yield return a;
                }
            }
            foreach (Card e in Enemies)
            {
                yield return e;
                foreach (Card a in e.Attachments) yield return a;
            }
            if (MainScheme != null)
            {
                yield return MainScheme;
                foreach (Card a in MainScheme.Attachments) yield return a;
            }
            foreach (Card s in SideSchemes)
            {
                yield return s;
                foreach (Card a in s.Attachments) yield return a;
            }
        }

        /// <summary>정리4 묶음A — 판 밖에 있는 카드 전부(손패·덱·버린 더미·조우·따로 빼 둠).</summary>
        public IEnumerable<Card> OffPlayCards()
        {
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                foreach (Card c in p.Hand) yield return c;
                foreach (Card c in p.Deck) yield return c;
                foreach (Card c in p.Discard) yield return c;
                foreach (Card c in p.FacedownEncounters) yield return c;
            }
            foreach (Card c in EncounterDeck) yield return c;
            foreach (Card c in EncounterDiscard) yield return c;
            foreach (Card c in SetAside) yield return c;
        }

        /// <summary>
        /// 정리2 묶음2 근사9·11 공용 — 이번 피해를 준 플레이어(출처 조종자).
        /// 타격 중인 공격자의 조종자 → 해결 중 이벤트의 조종자 → 효과 출처 범위의
        /// 조종자 순으로 확정하고, 없으면 출처 이름으로 아이덴티티·플레이 영역을
        /// 찾는 폴백을 쓴다. 조우 측 출처면 null이다.
        /// </summary>
        public PlayerState DamageSourcePlayer(string sourceName = null)
        {
            if (GmwCurrentStrikeAttacker != null)
            {
                if (Enemies.Contains(GmwCurrentStrikeAttacker)) return null;
                PlayerState striker = ControllerOf(GmwCurrentStrikeAttacker);
                if (striker != null) return striker;
            }
            if (ResolvingEventCard != null)
                return EffectSourceControllerOf(ResolvingEventCard);
            if (CurrentEffectSourceCard != null)
                return CurrentEffectController;
            if (CurrentResolvedSourceCard != null)
                return EffectSourceControllerOf(CurrentResolvedSourceCard) ?? CurrentResolvedSourceCard.Owner;
            // 정리4 묶음A 근사8 — 범위 카드가 없어도 범위 코드가 조우 카드면 조우 측이다
            // (종전에는 범위를 연 시점의 활성 플레이어로 추정됐다).
            if (CurrentEffectIsEncounter) return null;
            return ResolveNamedSourceController(sourceName);
        }

        /// <summary>정리4 묶음A 근사8 — 지금 효과 범위의 출처가 조우 측인가.
        /// 범위 카드가 조우 진영이거나, 카드 없이 코드만 실렸는데 그 정의가 조우 카드인 경우.</summary>
        public bool CurrentEffectIsEncounter
        {
            get
            {
                Card src = CurrentEffectSourceCard;
                if (src != null && src.Def != null) return src.Def.Faction == Faction.Encounter;
                string code = CurrentEffect.Code;
                if (string.IsNullOrEmpty(code)) return false;
                CardDef def = CardDatabase.CanonicalDef(code);
                return def != null && def.Faction == Faction.Encounter;
            }
        }

        /// <summary>정리4 묶음A 근사8 — 출처 이름으로 그 카드의 조종자를 찾는다.
        /// 판 위 실물 → 판 밖 실물(손패·덱·버린 더미 등) 순으로 보고, 동명 실물의
        /// 조종자가 갈리면 확정할 수 없어 null이다(호출부 폴백). 조우 카드 이름이면
        /// 조종자가 없어 null이고, 실물이 없는데 DB 정의가 전부 조우 카드여도 null이다.</summary>
        public PlayerState ResolveNamedSourceController(string sourceName)
        {
            string name = NormalizeSourceCardName(sourceName);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (IEnumerable<Card> zone in new[] { InPlayCards(), OffPlayCards() })
            {
                PlayerState found = null;
                bool any = false, ambiguous = false;
                foreach (Card c in zone)
                {
                    if (c == null || c.Def == null || c.Name != name) continue;
                    any = true;
                    PlayerState ctl = EffectSourceControllerOf(c) ?? c.Owner;
                    if (ctl == null) continue;   // 조우 카드 실물 — 조종자 없음
                    if (found == null) found = ctl;
                    else if (!ReferenceEquals(found, ctl)) ambiguous = true;
                }
                if (any)
                {
                    if (ambiguous) RecordSourceFallback("동명 조종자 갈림", sourceName);
                    return ambiguous ? null : found;
                }
            }
            return null;
        }

        /// <summary>
        /// 정리4 묶음A 근사8 — 지금 피해/위협 이동의 행위 플레이어.
        /// 조우 효과면 null(플레이어 제한 밖), 그 외에는 출처 조종자
        /// (타격자 → 해결 중 이벤트 → 효과 범위 → 출처 이름 실물) 기준이고,
        /// 어느 것으로도 확정할 수 없을 때만 활성 플레이어로 추정한다.
        /// 과거로 되돌리기(40033) 제한·격파 출처 판정이 이 기준을 공유한다.
        /// </summary>
        public PlayerState ActingPlayer(string sourceName = null)
        {
            if (InEncounterEffect) return null;
            PlayerState actor = DamageSourcePlayer(sourceName);
            if (actor != null) return actor;
            // 출처가 조우 측으로 확정됐으면 활성 플레이어로 추정하지 않는다.
            if (CurrentEffectIsEncounter) return null;
            if (GmwCurrentStrikeAttacker != null && Enemies.Contains(GmwCurrentStrikeAttacker))
                return null;
            string name = NormalizeSourceCardName(sourceName);
            if (!string.IsNullOrEmpty(name))
            {
                var named = InPlayCards().Concat(OffPlayCards())
                    .Where(c => c != null && c.Def != null && c.Name == name).ToList();
                if (named.Count > 0 && named.All(c => c.Def.Faction == Faction.Encounter))
                    return null;   // 조우 카드 실물이 출처 — 플레이어 행위자가 아니다
                if (named.Count == 0)
                {
                    var defs = CardDatabase.All.Values.Where(d => d != null && d.Ko == name).ToList();
                    if (defs.Count > 0 && defs.All(d => d.Faction == Faction.Encounter))
                        return null;
                }
            }
            // 큰 작업 1번 — 여기까지 오면 출처를 확정할 수 없어 활성 플레이어로
            // 추정하는 잔여 폴백이다. 지점을 기록해 목록으로 남긴다.
            if (Players.Count > 0) RecordSourceFallback("행위자 활성 플레이어 추정", sourceName);
            return Players.Count > 0 ? Active : null;
        }

        /// <summary>
        /// 정리4 묶음A 근사15 — 위협을 더하거나 제거하는 캐릭터(교통 체증 60189 판정용).
        /// 명시 출처 캐릭터가 없을 때: 효과 범위 카드가 캐릭터면 그 캐릭터, 장착물이면
        /// 붙은 캐릭터, 해결 중 이벤트면 낸 플레이어의 아이덴티티, 범위 카드가
        /// 서포트·업그레이드(캐릭터 아님)면 없음. 범위가 없으면 출처 이름 실물
        /// (캐릭터·장착물·버린 더미 이벤트의 소유자 아이덴티티)로 찾고,
        /// "기본 저지"는 활성 아이덴티티다.
        /// </summary>
        public Card ThreatSourceCharacter(string sourceName = null)
        {
            Card src = CurrentEffectSourceCard ?? CurrentResolvedSourceCard;
            if (src != null && src.Def != null)
            {
                if (IsCharacterCard(src)) return src;
                if (src.Host != null && IsCharacterCard(src.Host)) return src.Host;
                if (src.Def.Kind == CardType.Event)
                {
                    PlayerState ctl = CurrentEffectController ?? EffectSourceControllerOf(src) ?? Active;
                    return ctl != null ? ctl.Identity : null;
                }
                return null;   // 서포트·업그레이드 등 캐릭터가 아닌 출처
            }
            if (ResolvingEventCard != null)
            {
                PlayerState ctl = EffectSourceControllerOf(ResolvingEventCard) ?? Active;
                return ctl != null ? ctl.Identity : null;
            }
            if (sourceName == "기본 저지") return Active != null ? Active.Identity : null;
            string name = NormalizeSourceCardName(sourceName);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (Card c in InPlayCards())
            {
                if (c == null || c.Def == null || c.Name != name) continue;
                if (IsCharacterCard(c)) return c;
                if (c.Host != null && IsCharacterCard(c.Host)) return c.Host;
                return null;   // 판 위 비캐릭터가 출처로 확정됨
            }
            foreach (Card c in OffPlayCards())
            {
                if (c == null || c.Def == null || c.Name != name) continue;
                if (c.Def.Kind == CardType.Event)
                {
                    PlayerState owner = EffectSourceControllerOf(c) ?? c.Owner;
                    return owner != null ? owner.Identity : null;
                }
                return null;
            }
            return null;
        }

        /// <summary>캐릭터 카드인가(아이덴티티·동료·빌런·하수인).</summary>
        public bool IsCharacterCard(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (Players.Any(p => p != null && p.Identity == c)) return true;
            return c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Villain ||
                   c.Def.Kind == CardType.Minion;
        }

        /// <summary>실제 발동 카드로 효과 범위를 연다. summary는 효과 한 줄 요약(없으면 생략).</summary>
        public EffectSourceScope EffectScope(Card source, string summary = null,
                                             bool? attackLabel = null, bool? thwartLabel = null)
        {
            string name = source != null && source.Def != null ? source.Def.Ko : "";
            string code = source != null && source.Def != null ? source.Def.Code : "";
            return EffectScope(name, code, summary, source, attackLabel: attackLabel, thwartLabel: thwartLabel);
        }

        /// <summary>카드 객체 없이 이름·코드로 효과 범위를 연다(반응 offer 등).
        /// <paramref name="source"/>를 알면 함께 넘겨 피해 출처 판정에 쓴다.
        /// 라벨은 출처 카드(없으면 코드의 카드 정의)에서 읽되, 이벤트 카드는
        /// <paramref name="abilityLabel"/>을 명시한 경우에만 싣는다(플레이 범위 상속 방지).</summary>
        public EffectSourceScope EffectScope(string name, string code, string summary = null, Card source = null,
                                             bool abilityLabel = false,
                                             bool? attackLabel = null, bool? thwartLabel = null,
                                             PlayerState controllerOverride = null)
        {
            // 큰 작업 1번 — 조종자를 아는 호출부(반응 offer 소유자 등)는 명시로 넘긴다.
            // 카드 객체가 없어도 코드가 조우 카드면 조종자가 없고, 이름이 실물 하나로
            // 확정되면 그 조종자를 쓴다. 그래도 모르면 활성 플레이어 추정 + 기록.
            PlayerState controller;
            if (controllerOverride != null) controller = controllerOverride;
            else if (source != null) controller = EffectSourceControllerOf(source);
            else
            {
                CardDef codeDef = !string.IsNullOrEmpty(code) ? CardDatabase.CanonicalDef(code) : null;
                if (codeDef != null && codeDef.Faction == Faction.Encounter) controller = null;
                else
                {
                    Card named = ResolveSourceCardUnique(name);
                    if (named != null) controller = EffectSourceControllerOf(named) ?? named.Owner;
                    else
                    {
                        controller = Active;
                        RecordSourceFallback("효과 범위 조종자 활성 플레이어 추정", name);
                    }
                }
            }
            CardDef def = source != null ? source.Def
                : (!string.IsNullOrEmpty(code) ? CardDatabase.CanonicalDef(code) : null);
            bool label = def != null && (abilityLabel || def.Kind != CardType.Event);
            // 큰 변경 — 능력 단위 라벨 명시가 있으면 카드 단위 판정을 덮는다.
            _effectStack.Add((name ?? "", code ?? "", summary ?? "", source, controller,
                attackLabel ?? (label && DefHasAbilityLabel(def, "Attack")),
                thwartLabel ?? (label && DefHasAbilityLabel(def, "Thwart")), ++_effectScopeSeq));
            return new EffectSourceScope(this);
        }

        /// <summary>
        /// 구간14 재검수 C — 효과 출처 카드의 조종자.
        /// 아이덴티티는 그 플레이어, 플레이 영역 카드는 그 영역의 플레이어,
        /// 장착물은 소유자(다른 플레이어 캐릭터·적에게 붙어 있어도 낸 사람이 조종),
        /// 손패·덱·버린 더미 카드는 그 더미의 플레이어다. 조우 카드는 조종자가 없다.
        /// </summary>
        public PlayerState EffectSourceControllerOf(Card c)
        {
            if (c == null || c.Def == null) return null;
            if (c.Def.Faction == Faction.Encounter) return null;
            foreach (PlayerState p in Players)
                if (p != null && p.Identity == c) return p;
            // 장착물은 붙은 캐릭터의 조종자가 아니라 소유자가 조종한다
            // (HoodControlledCards의 "다른 플레이어에게 장착했지만 조종자는 나"와 같은 기준).
            Card host = c.Host;
            if (host == null)
            {
                foreach (Card h in AllPlay.Concat(Players.Where(p => p != null && p.Identity != null).Select(p => p.Identity))
                             .Concat(Enemies).Concat(SideSchemes)
                             .Concat(MainScheme != null ? new[] { MainScheme } : new Card[0]))
                    if (h != null && h.Attachments != null && h.Attachments.Contains(c)) { host = h; break; }
            }
            if (host != null)
            {
                if (c.Owner != null) return c.Owner;
                foreach (PlayerState p in Players)
                    if (p != null && (p.Identity == host || p.Play.Contains(host))) return p;
                return null;   // 적·음모에 붙은 소유자 없는 장착물 — 조우 측이다
            }
            foreach (PlayerState p in Players)
                if (p != null && p.Play.Contains(c)) return p;
            foreach (PlayerState p in Players)
                if (p != null && (p.Hand.Contains(c) || p.Deck.Contains(c) || p.Discard.Contains(c))) return p;
            return c.Owner;
        }

        public struct EffectSourceScope : IDisposable
        {
            private readonly Game _g;
            internal EffectSourceScope(Game g) { _g = g; }
            public void Dispose()
            {
                if (_g != null && _g._effectStack.Count > 0)
                    _g._effectStack.RemoveAt(_g._effectStack.Count - 1);
            }
        }

        // ══════════════════════════════════════─ 하수인 격파 출처 추적 (결정 목록 14번)

        /// <summary>
        /// 가장 최근에 격파된 하수인을 격파한 플레이어. 조우 효과로 격파됐으면 null.
        /// "당신이 하수인을 격파한 뒤"(영웅의 전당 06017·25016 등) 판정에 쓴다.
        /// </summary>
        public PlayerState LastMinionDefeatCredit;

        /// <summary>
        /// 가장 최근에 격파된 부가 음모를 격파한 플레이어. 조우 효과로 격파됐으면 null.
        /// "이 음모를 격파한 플레이어"(크로스본즈의 공격 04070·하이드라에게 붙잡히다 04107·
        /// 포로 수용소 04141·히드라 증원 04143 등) 판정에 쓴다. CompleteSideScheme 진입 시 확정한다.
        /// </summary>
        public PlayerState LastSchemeDefeatCredit;

        /// <summary>큰 작업 1번 — 가장 최근 부가 음모 격파의 출처 카드/캐릭터.
        /// 넬슨 앤 머독(60015)처럼 격파한 카드 자체가 조건인 판정에 쓴다.
        /// CompleteSideScheme 진입 시 확정한다(모르면 null).</summary>
        public Card LastSchemeDefeatSourceCard;
        public Card LastSchemeDefeatSourceCharacter;

        /// <summary>
        /// 구간13 — 가장 최근 하수인 격파가 "아이덴티티 본인 또는 플레이한 이벤트"에
        /// 의한 것인가. 와스프(13001a) 작지만 강하다는 격파 주체를 와스프/이벤트로
        /// 한정하므로 동료 공격·서포트 효과 격파는 제외해야 한다. 격파 확정 시점에
        /// GmwCurrentStrikeAttacker(타격 주체)·ResolvingEventCard(해결 중 이벤트)로 판정한다.
        /// </summary>
        public bool LastMinionDefeatByIdentityOrEvent;

        /// <summary>
        /// 구간13 — 가장 최근 부가 음모 격파가 "히어로 저지 또는 플레이한 이벤트"에
        /// 의한 것인가(와스프 13001a용). 동료 저지(AllyThwart)·직접 제거 서포트 효과는 제외.
        /// </summary>
        public bool LastSchemeDefeatByIdentityOrEvent;

        /// <summary>
        /// 지금 이 순간 하수인/부가 음모가 격파되면 그 격파의 출처로 볼 플레이어.
        /// 조우 측 효과(<see cref="InEncounterEffect"/>) 해결 중이면 조우 효과로 보아 null,
        /// 그 외에는 규칙을 처리 중인 플레이어(<see cref="Active"/>)로 본다.
        /// 플레이어 카드·동료·히어로 능력은 모두 소유 플레이어를 Active 로 맞춰 해결되므로
        /// (2인 교차 반응은 As(owner) 범위) 이 판정으로 격파자를 가릴 수 있다.
        /// </summary>
        /// <summary>구간32 P3 — 대의를 위한 열정(32164)처럼 조우 효과가 '격파될 때'
        /// 능력을 직접 해결시킬 때, 그 능력의 "격파한 플레이어"로 볼 플레이어.</summary>
        public PlayerState DefeatCreditOverride { get; set; }

        public PlayerState CurrentDefeatCredit()
        {
            if (DefeatCreditOverride != null) return DefeatCreditOverride;
            if (InEncounterEffect || Players.Count == 0) return null;
            // 정리4 묶음A 근사8 — 활성 플레이어 추정이 아니라 출처 조종자 기준.
            // 다른 플레이어 턴에 내 반응/동료가 격파하면 그 플레이어가 격파자다.
            return ActingPlayer();
        }

        /// <summary>
        /// 결정(2026-12-26) — 최대 체력 감소로 인한 격파의 격파자.
        /// 보정 제거 등 플레이어 효과로 최대 체력이 줄어 격파되면 그 플레이어가
        /// 격파자다. 조우 효과 해결 중이라도 지금 효과 출처가 플레이어 카드면
        /// (반응/난입으로 보정을 제거한 경우) 그 조종자를 격파자로 본다.
        /// 조우 효과 자체가 보정을 제거한 경우에는 격파자가 없다.
        /// </summary>
        public PlayerState MaxHpReductionDefeatCredit()
        {
            if (DefeatCreditOverride != null) return DefeatCreditOverride;
            if (Players.Count == 0) return null;
            if (CurrentEffectSourceCard != null && !CurrentEffectIsEncounter)
                return CurrentEffectController ?? ActingPlayer();
            if (InEncounterEffect || CurrentEffectIsEncounter) return null;
            return ActingPlayer();
        }

        /// <summary>최대 체력 감소 격파를 격파자 기록과 함께 해결한다.</summary>
        public void WithMaxHpDefeatCredit(Action defeat, PlayerState explicitCredit = null)
        {
            PlayerState prev = DefeatCreditOverride;
            PlayerState credit = explicitCredit ?? MaxHpReductionDefeatCredit();
            if (credit != null) DefeatCreditOverride = credit;
            try { defeat?.Invoke(); }
            finally { DefeatCreditOverride = prev; }
        }

        /// <summary>플레이 영역 카드의 조종자. 어느 플레이어 영역에도 없으면 소유자(Owner).</summary>
        public PlayerState ControllerOf(Card c)
        {
            if (c == null) return null;
            foreach (PlayerState p in Players)
                if (p.Play.Contains(c) || p.Identity == c) return p;
            return c.Owner;
        }

        // ══════════════════════════════════════════════ 호환 프로퍼티
        // 지금까지 Game 의 필드였던 것들과 같은 이름·같은 모양. Active 를 가리킨다.
        // (기존 엔진 1,378곳과 테스트가 이 이름을 그대로 쓴다.)

        // ── 카드 구역
        public List<Card> Deck { get { return Active.Deck; } }
        public List<Card> Hand { get { return Active.Hand; } }
        public List<Card> Discard { get { return Active.Discard; } }
        public List<Card> Play { get { return Active.Play; } }

        // ── 신원
        public Card Identity { get { return Active.Identity; } set { Active.Identity = value; } }
        public CardDef HeroDef { get { return Active.HeroDef; } set { Active.HeroDef = value; } }
        public CardDef AlterDef { get { return Active.AlterDef; } set { Active.AlterDef = value; } }
        /// <summary>영웅 덱 정보 — Active 기준(2인에서는 플레이어마다 다르다).</summary>
        public HeroDeckInfo HeroDeck { get { return Active.HeroDeck; } set { Active.HeroDeck = value; } }
        public Form Form { get { return Active.Form; } set { Active.Form = value; } }
        public bool FormChangedThisRound { get { return Active.FormChangedThisRound; } set { Active.FormChangedThisRound = value; } }
        public HeroSize Size { get { return Active.Size; } set { Active.Size = value; } }
        public CardDef TinyHeroDef { get { return Active.TinyHeroDef; } set { Active.TinyHeroDef = value; } }
        public CardDef GiantHeroDef { get { return Active.GiantHeroDef; } set { Active.GiantHeroDef = value; } }

        // ── 1회 플래그 · 보정
        public bool ScientistUsed { get { return Active.ScientistUsed; } set { Active.ScientistUsed = value; } }
        public bool HeroAbilityUsed { get { return Active.HeroAbilityUsed; } set { Active.HeroAbilityUsed = value; } }
        public bool FuturistUsed { get { return Active.FuturistUsed; } set { Active.FuturistUsed = value; } }
        public bool ObjectUsed { get { return Active.ObjectUsed; } set { Active.ObjectUsed = value; } }
        public bool AerialTemp { get { return Active.AerialTemp; } set { Active.AerialTemp = value; } }
        public bool AerialRoundTemp { get { return Active.AerialRoundTemp; } set { Active.AerialRoundTemp = value; } }
        public int LeadFromTheFront { get { return Active.LeadFromTheFront; } set { Active.LeadFromTheFront = value; } }
        public int HelicarrierBonus { get { return Active.HelicarrierBonus; } set { Active.HelicarrierBonus = value; } }

        public bool AllyDiscountUsed { get { return Active.AllyDiscountUsed; } set { Active.AllyDiscountUsed = value; } }

        /// <summary>
        /// 어벤져스 타워(03024·04021·21020) — "이번 단계에 플레이되는 다음 [[어벤져]] 동료
        /// 비용 -1". 원문에 "you play" 제한이 없어 누가 내든 적용되므로(2026-12-24 구간5 결정)
        /// 플레이어별 필드가 아니라 게임 전역 값이다. 단계 끝에 만료된다.
        /// </summary>
        private int _avengerAllyDiscount;
        public int AvengerAllyDiscount { get { return _avengerAllyDiscount; } set { _avengerAllyDiscount = value; } }
        public bool AvengersAssembleUsed { get { return Active.AvengersAssembleUsed; } set { Active.AvengersAssembleUsed = value; } }
        public int EventDamageBonus { get { return Active.EventDamageBonus; } set { Active.EventDamageBonus = value; } }
        public int AttackEnergyBonusPending { get { return Active.AttackEnergyBonusPending; } set { Active.AttackEnergyBonusPending = value; } }
        public int EventThreatBonus { get { return Active.EventThreatBonus; } set { Active.EventThreatBonus = value; } }
        private string _bonusSource { get { return Active._bonusSource; } set { Active._bonusSource = value; } }

        public bool Wave1BPhaseUsed { get { return Active.Wave1BPhaseUsed; } set { Active.Wave1BPhaseUsed = value; } }
        public bool DesperateDefenseUsed { get { return Active.DesperateDefenseUsed; } set { Active.DesperateDefenseUsed = value; } }
        public bool OdinsonUsed { get { return Active.OdinsonUsed; } set { Active.OdinsonUsed = value; } }
        public bool BannerResearchUsed { get { return Active.BannerResearchUsed; } set { Active.BannerResearchUsed = value; } }
        public bool MissionPrepUsed { get { return Active.MissionPrepUsed; } set { Active.MissionPrepUsed = value; } }
        public bool WeaponOfChoiceUsed { get { return Active.WeaponOfChoiceUsed; } set { Active.WeaponOfChoiceUsed = value; } }
        public bool WspGirlUsed { get { return Active.WspGirlUsed; } set { Active.WspGirlUsed = value; } }
        public bool W2SiblingsUsed { get { return Active.W2SiblingsUsed; } set { Active.W2SiblingsUsed = value; } }
        public int AttackBoost { get { return Active.AttackBoost; } set { Active.AttackBoost = value; } }
        public bool AttackBoostOverkill { get { return Active.AttackBoostOverkill; } set { Active.AttackBoostOverkill = value; } }
        private Card _teamworkAlly { get { return Active._teamworkAlly; } set { Active._teamworkAlly = value; } }
        public int EnemyAttackDamage { get { return Active.EnemyAttackDamage; } set { Active.EnemyAttackDamage = value; } }
        // ── 구간22 재검수 E6/P1 — 부스트 취소 상태(게임/활성화 단위)
        // 전에는 Active 플레이어에 있어, 교차 방어로 Active가 바뀌면 레이스(22012)·
        // 목표 확보(08024) 취소가 사라졌다. 활성화 단위로 게임에 두고, 새 부스트를
        // 뽑을 때와 부스트 해결이 끝날 때 정리한다(중첩 활성화는 스냅샷이 복원).
        private bool _cancelBoostAbilityAll;
        private readonly HashSet<Card> _canceledBoostCards = new HashSet<Card>();
        /// <summary>구간22 재검수 — 카드별로 이미 취소된 인쇄 아이콘 수(노스타·공중 곡예·무산!·위기일발).
        /// 운도 실력(40047)이 같은 아이콘을 두 번 빼지 않게 한다.</summary>
        private readonly Dictionary<Card, int> _boostIconsCanceledByCard = new Dictionary<Card, int>();
        /// <summary>구간22 재검수 — ★능력으로 얻은 아이콘 보정(GMW +2/+3·아이콘 보정 등)의 카드별 기록.
        /// 운도 실력이 취소할 때 인쇄 아이콘과 함께 되돌린다.</summary>
        private readonly Dictionary<Card, int> _boostStarIconBonus = new Dictionary<Card, int>();

        /// <summary>이번 공격의 모든 "부스트" 능력을 무시하는가(공중 민첩성 42004).</summary>
        public bool CancelBoostAbility { get { return _cancelBoostAbilityAll; } set { _cancelBoostAbilityAll = value; } }

        /// <summary>구간10 — 이 부스트 카드의 ★능력이 취소됐는가(전역 무시 또는 카드별 취소).</summary>
        public bool BoostAbilityCanceled(Card b)
        {
            return _cancelBoostAbilityAll || (b != null && _canceledBoostCards.Contains(b));
        }

        /// <summary>구간10 — 이 부스트 카드의 ★능력만 취소한다(목표 확보·위기일발·레이스).</summary>
        public void CancelBoostAbilityOf(Card b)
        {
            if (b != null) _canceledBoostCards.Add(b);
        }

        /// <summary>구간22 재검수 — 부스트 취소 상태를 활성화 단위로 비운다.</summary>
        public void ClearBoostCancelState()
        {
            _cancelBoostAbilityAll = false;
            _canceledBoostCards.Clear();
            _boostIconsCanceledByCard.Clear();
            _boostStarIconBonus.Clear();
        }

        /// <summary>구간22 재검수 — 이 카드의 인쇄 아이콘 중 이미 취소된 수.</summary>
        public int BoostIconsCanceledOf(Card b) =>
            b != null && _boostIconsCanceledByCard.TryGetValue(b, out int n) ? n : 0;

        /// <summary>구간22 재검수 — 이 카드의 인쇄 아이콘 취소를 기록한다.</summary>
        public void RecordBoostIconsCanceled(Card b, int n)
        {
            if (b == null || n <= 0) return;
            _boostIconsCanceledByCard[b] = BoostIconsCanceledOf(b) + n;
        }

        /// <summary>구간22 재검수 — ★능력으로 얻은 아이콘 보정을 카드별로 기록한다.</summary>
        public void RecordBoostStarIcons(Card b, int n)
        {
            if (b == null || n <= 0) return;
            _boostStarIconBonus[b] = BoostStarIconsOf(b) + n;
        }

        /// <summary>구간22 재검수 — 이 카드의 ★능력으로 얻은 아이콘 보정 합.</summary>
        public int BoostStarIconsOf(Card b) =>
            b != null && _boostStarIconBonus.TryGetValue(b, out int n) ? n : 0;
        public int EventCostPenalty { get { return Active.EventCostPenalty; } set { Active.EventCostPenalty = value; } }

        public bool V192PhaseUsed { get { return Active.V192PhaseUsed; } set { Active.V192PhaseUsed = value; } }
        public bool V192RoundUsed { get { return Active.V192RoundUsed; } set { Active.V192RoundUsed = value; } }
        public int V192HandBonus { get { return Active.V192HandBonus; } set { Active.V192HandBonus = value; } }
        public int V192RoundAtk { get { return Active.V192RoundAtk; } set { Active.V192RoundAtk = value; } }
        public int V192RoundThw { get { return Active.V192RoundThw; } set { Active.V192RoundThw = value; } }
        public int V192RoundDef { get { return Active.V192RoundDef; } set { Active.V192RoundDef = value; } }
        public int V192TurnAtk { get { return Active.V192TurnAtk; } set { Active.V192TurnAtk = value; } }
        public int V192TurnThw { get { return Active.V192TurnThw; } set { Active.V192TurnThw = value; } }
        public bool V192NoDamageStun { get { return Active.V192NoDamageStun; } set { Active.V192NoDamageStun = value; } }

        public bool V193LastStandUsed { get { return Active.V193LastStandUsed; } set { Active.V193LastStandUsed = value; } }
        public bool V193SpeedReadyUsed { get { return Active.V193SpeedReadyUsed; } set { Active.V193SpeedReadyUsed = value; } }

        public bool Wave2PhaseUsed { get { return Active.Wave2PhaseUsed; } set { Active.Wave2PhaseUsed = value; } }
        public Card GoliathBoosted { get { return Active.GoliathBoosted; } set { Active.GoliathBoosted = value; } }
        public HashSet<Faction> Wave2AspectUsedThisRound { get { return Active.Wave2AspectUsedThisRound; } }

        public int VillainTempAtkBonus { get { return Active.VillainTempAtkBonus; } set { Active.VillainTempAtkBonus = value; } }
        public int VillainTempSchBonus { get { return Active.VillainTempSchBonus; } set { Active.VillainTempSchBonus = value; } }

        private int _wakandaRetaliate { get { return Active._wakandaRetaliate; } set { Active._wakandaRetaliate = value; } }
        private Card _wakandaTarget { get { return Active._wakandaTarget; } set { Active._wakandaTarget = value; } }

        public List<Card> InvocationDeck { get { return Active.InvocationDeck; } }
        public List<Card> InvocationDiscard { get { return Active.InvocationDiscard; } }
        public Card InvocationTop { get { return Active.InvocationTop; } }
        public string InvocationSummary { get { return Active.InvocationSummary; } }
        public PaymentResult PlayingPayment { get { return Active.PlayingPayment; } set { Active.PlayingPayment = value; } }
        private PlayTxn _playTxn { get { return Active._playTxn; } set { Active._playTxn = value; } }

        // ── 파생 속성 (자기 플레이어 기준 계산)
        // ── v2.8 (Wave 3 3/3) — Active 위임 프로퍼티
        public bool StarLordDiscountUsed { get { return Active.StarLordDiscountUsed; } set { Active.StarLordDiscountUsed = value; } }
        public bool GmwLibraryUsedThisRound { get { return Active.GmwLibraryUsedThisRound; } set { Active.GmwLibraryUsedThisRound = value; } }
        public bool VenomBondUsed { get { return Active.VenomBondUsed; } set { Active.VenomBondUsed = value; } }
        public bool GamoraTechniqueUsed { get { return Active.GamoraTechniqueUsed; } set { Active.GamoraTechniqueUsed = value; } }
        public bool GamoraPrecisionUsed { get { return Active.GamoraPrecisionUsed; } set { Active.GamoraPrecisionUsed = value; } }
        public bool MisterKnifeTreacherySurgedThisPhase
        {
            get { return Active.MisterKnifeTreacherySurgedThisPhase; }
            set { Active.MisterKnifeTreacherySurgedThisPhase = value; }
        }
        public int CardsPlayedThisRound
        {
            get { return Active.CardsPlayedThisRound; }
            set { Active.CardsPlayedThisRound = value; }
        }
        public int NextAllyDiscount
        {
            get { return Active.NextAllyDiscount; }
            set { Active.NextAllyDiscount = value; }
        }
        public bool AttackEventPlayedThisTurn { get { return Active.AttackEventPlayedThisTurn; } set { Active.AttackEventPlayedThisTurn = value; } }
        public bool ThwartEventPlayedThisTurn { get { return Active.ThwartEventPlayedThisTurn; } set { Active.ThwartEventPlayedThisTurn = value; } }
        // v3.1 — 네뷸라 · 비전 · 워 머신 1회 플래그
        public bool NebulaCyberUsed { get { return Active.NebulaCyberUsed; } set { Active.NebulaCyberUsed = value; } }
        public bool VisionDensityUsed { get { return Active.VisionDensityUsed; } set { Active.VisionDensityUsed = value; } }
        /// <summary>v3.9 — 섀도우캣 '위상 제어' 라운드 1회.</summary>
        public bool W6PhaseControlUsed { get { return Active.W6PhaseControlUsed; } set { Active.W6PhaseControlUsed = value; } }
        /// <summary>v3.13 — 스톰의 날씨 덱.</summary>
        public List<Card> W64WeatherDeck { get { return Active.W64WeatherDeck; } }
        /// <summary>v3.13 — 스톰 '날씨 제어' 라운드 1회.</summary>
        public bool W64WeatherUsed { get { return Active.W64WeatherUsed; } set { Active.W64WeatherUsed = value; } }
        /// <summary>v3.13 — 급속 냉동 누적(페이즈 한정).</summary>
        public int W64FrostStacks { get { return Active.W64FrostStacks; } set { Active.W64FrostStacks = value; } }
        // v3.14 — 갬빗 · 로그 1회 플래그
        public bool W65ChargeUsed { get { return Active.W65ChargeUsed; } set { Active.W65ChargeUsed = value; } }
        public bool W65SkinContactUsed { get { return Active.W65SkinContactUsed; } set { Active.W65SkinContactUsed = value; } }
        public bool W65NotToday { get { return Active.W65NotToday; } set { Active.W65NotToday = value; } }
        public bool WmAlterUsed { get { return Active.WmAlterUsed; } set { Active.WmAlterUsed = value; } }

        public int MaxHandSize { get { return Active.MaxHandSize; } }
        public int HeroHandSize { get { return Active.HeroHandSize; } }
        public int TechUpgradeCount { get { return Active.TechUpgradeCount; } }
        public string IdentityName { get { return Active.IdentityName; } }
        public string HeroName { get { return Active.HeroName; } }
        public string AlterName { get { return Active.AlterName; } }
        public bool Aerial { get { return Active.Aerial; } }
        public int HeroRetaliate { get { return Active.HeroRetaliate; } }
        public int HeroThw { get { return Active.HeroThw; } }
        public int HeroAtk { get { return Active.HeroAtk; } }
        public int HeroDef_ { get { return Active.HeroDef_; } }
        public int HeroRec { get { return Active.HeroRec; } }
        public int AllyLimit { get { return Active.AllyLimit; } }
        public int AllyCount { get { return Active.AllyCount; } }
        public bool IsThreeForm { get { return Active.IsThreeForm; } }
        /// <summary>v3.16.2 — 엔젤(일상 / 엔젤 / 아크엔젤) 3면 아이덴티티인가(UI 버튼 판정).</summary>
        public bool IsAngelThreeForm { get { return Active.IsAngelThreeForm; } }
        public CardDef ArchangelDef { get { return Active.ArchangelDef; } set { Active.ArchangelDef = value; } }
        public bool HeroIs(string code) { return Active.HeroIs(code); }
        public bool IsTiny { get { return Active.IsTiny; } }
        public bool IsGiant { get { return Active.IsGiant; } }
        public bool V192MagicSuspension { get { return Active.V192MagicSuspension; } }
    }
}
