using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        public readonly IUi Ui;
        public readonly Random Rng;
        /// <summary>멀티 0단계 — 이 판의 시드. 입력 로그와 함께 리플레이 복구에 쓴다.</summary>
        public readonly int Seed;
        /// <summary>멀티 0단계 — 입력 로그(선택·결제 결과). 시드와 함께 보관하면 동일 상태 재현 가능.</summary>
        public readonly List<string> InputLog = new List<string>();

        // ── 플레이어
        // v2.0 Phase 1 — 플레이어 수(PlayerCount) · 카드 구역(Deck/Hand/Discard/Play)은
        // Players.cs 의 PlayerState 로 옮겼다. Game 에는 같은 이름의 호환 프로퍼티가 남아 Active 를 가리킨다.

        // ── 조우
        public List<Card> EncounterDeck = new List<Card>();
        public List<Card> EncounterDiscard = new List<Card>();
        public List<Card> SideSchemes = new List<Card>();
        public List<Card> Minions = new List<Card>();
        public List<Card> SetAside = new List<Card>();

        // ── 빌런
        // v2.0 Phase 5 (D-3) — Villain · MainScheme · Threat 는 KangDuo.cs 의 프로퍼티다.
        //   시간대 분리 중에는 '지금 처리 중인 플레이어가 있는 시간대'의 값을 돌려준다.
        public int VillainStage;              // 시나리오 빌런 단계 index
        public int MainStageIndex;
        /// <summary>웨이브2 확인 필요 24 — 이미 진행을 마친 메인 음모 카드 인스턴스.
        /// 단계 진행 중 강제 반응이 위협을 더 놓아 AdvanceMainScheme가 재진입해도
        /// 같은 단계의 다음 단계 공개(04128→04129b 등)가 두 번 일어나지 않게 막는다.</summary>
        private readonly HashSet<Card> _advancedMainSchemes = new HashSet<Card>();

        // ── 신원 (Identity/HeroDef/AlterDef/Form 등은 Players.cs 의 PlayerState 로 이동 — 호환 프로퍼티)

        // ── 진행
        public int Round = 1;
        public Phase Phase = Phase.Setup;
        /// <summary>
        /// v3.15.16 — Limit once per 공용 사용량(RRG p.26-27, Cards/LimitTracker.cs).
        /// (카드 인스턴스, 능력, 기간)별 횟수를 센다. PlayCanceledException 롤백은 PlayerState
        /// 스냅샷만 되돌리므로, 개시 뒤 취소돼도 사용량은 소진된 채 남는다.
        /// </summary>
        public Cards.LimitUsage LimitUsage { get; private set; }
        /// <summary>
        /// v3.15.16 — 능력/카드 해결 공용 장부(RRG p.37 "RESOLVE", Cards/ResolveLedger.cs).
        /// (카드 코드, 능력 식별자, 트리거, 라운드/페이즈/순서 번호)를 해결 시점에 기록한다.
        /// LimitUsage(사용 횟수·개시 시점 차감)와 Reactions.cs 의 중복 방지 가드와는 역할이 다르다
        /// — 이 장부는 "이번 라운드/페이즈에 이 능력이 해결됐는가"를 묻는 해결 사실 기록이다.
        /// </summary>
        public Cards.ResolveLedger ResolveLedger { get; private set; }
        /// <summary>지금 단계 이름 — 반응 창 제목 앞에 붙인다(v1.8.5): 플레이어 단계·위험 증가 단계·빌런 단계·조우 단계.</summary>
        public string StageLabel = "플레이어 단계";
        /// <summary>메인 음모에 놓인 가속 토큰 수(쉬헐크 의무 카드 등).</summary>
        public int MainAccel;
        /// <summary>
        /// 조우 단계 공개 멘트의 최근 순번/전체 장수(Encounter.cs 세션 추적과 동기화).
        /// 실제 표시는 ChoicePrompt.EncounterIndex/Total/Reason을 쓴다.
        /// </summary>
        public int EncounterRevealIndex;
        public int EncounterRevealTotal;
        /// <summary>v1.8.7 — 비용을 지불하는 중인가(UI 가 손패 버림 연출 대기를 건너뛰는 데 쓴다).</summary>
        public bool PayingCost;
        /// <summary>
        /// 직전 공격을 대신 막은 동료(v1.8.7). null 이면 영웅(또는 영웅이 없음)이 공격 대상이었다.
        /// 보복(Retaliate)은 이 값에 따라 영웅/동료 각각에게 발동한다.
        /// </summary>
        public Card LastDefender;
        public Card BoostCard;
        public int BoostIcons;
        /// <summary>이번 활성화의 기본 공격/암약 값 — 반응 창의 '공격 + 부스트 = 최종' 계산 줄에 쓴다(v1.8.3).</summary>
        public int BoostMathBase;
        public readonly List<Card> BoostCards = new List<Card>();

        public bool GameEnded;
        /// <summary>이 판을 버렸는가 — '처음부터'로 새 게임을 시작하면 진행 중이던 빌런 루프를 즉시 빠져나온다(v1.8.3).</summary>
        public bool Abandoned;
        public bool PlayerWon;
        public string EndReason = "";

        // ── 설정
        public GameSetup Setup;
        public ScenarioInfo Scenario;
        // v2.0 Phase 2 — HeroDeck 은 PlayerState 로 옮겼다(호환 프로퍼티는 Players.cs).
        public readonly List<MainStageInfo> MainStages = new List<MainStageInfo>();

        /// <summary>진행도·해금 (UI가 넣어 준다 — 없으면 기록하지 않는다).</summary>
        public Progress Progress;
        /// <summary>직전 승리의 진행도 결과(해금·기록).</summary>
        public VictoryReport LastVictory { get; private set; }

        public readonly List<string> Log = new List<string>();
        /// <summary>
        /// Log 와 같은 순서의 카드 참조 목록(2026-12-17) — 각 줄에서 실제로 쓰인
        /// 카드(LogCardRef). UI 는 이름 매칭 없이 이 참조로만 로그 태그를 단다.
        /// </summary>
        public readonly List<List<LogCardRef>> LogRefs = new List<List<LogCardRef>>();
        private int _uid;

        public Game(IUi ui, int? seed = null)
        {
            Ui = ui;
            Seed = seed ?? Environment.TickCount;
            Rng = new Random(Seed);
            LimitUsage = new Cards.LimitUsage(this);   // v3.15.16 — Limit once per 공용 사용량
            ResolveLedger = new Cards.ResolveLedger(this);   // v3.15.16 — 능력/카드 해결 공용 장부
            EnsurePlayers();
            HeroDef = CardDatabase.Get("01001a");
            AlterDef = CardDatabase.Get("01001b");
        }

        public int MainSchemeMax
        {
            get
            {
                // v3.3 — 베놈 고블린: 메인 음모 3장이 각자의 임계치를 가진다.
                if (IsVenomGoblin && SmMains.Count > 0) return SmSchemeCap(SmGliderIndex);
                int v = MainSchemeMaxBase;
                // v3.11 — 뮤타젠 구름(02018b)은 목표 위협 11[per_hero] 고정이다.
                //  '+X'는 **에스컬레이션**이지 목표 위협이 아니다(카드 인쇄값 +X = 플레이 영역 고블린 수).
                // v3.11 — 네뷸라 '워프 드라이브 가동 (2B)'도 목표 위협 9[per_hero] 고정이며
                //  '+X'(회피 카운터)는 에스컬레이션이다. (v3.7의 3+회피 계산은 잘못된 읽음이라 되돌린다.)
                if (Play.Any(c => (c.Def.Code == "06031" || c.Def.Code == "50053") && !IsTextBlanked(c)) ||
                    (MainScheme != null && MainScheme.Attachments.Any(c => (c.Def.Code == "06031" || c.Def.Code == "50053") && !IsTextBlanked(c)))) v += 4;   // 감시 아래(재판 50053 포함, 구간8 본문 무효 검사)
                // v3.16.3 — 44011 아직 안 끝났어...: 장착된 음모의 목표 위협은 가속 토큰 1개당 +2.
                // 구간11 재검수 B — 캉 2B 토큰(Kang2BAccel)은 이 음모 위 토큰이 아니다.
                if (MainScheme != null && MainScheme.Attachments.Any(c => c.Def != null && c.Def.Code == "44011" && !IsTextBlanked(c)))
                    v += 2 * (Kang2BInPlay ? 0 : IsTowerDefense ? TdAccelOf(MainScheme) : Math.Max(0, MainAccel));
                v += W102MainSchemeMaxDelta();   // Wave 10 — 네거티브 존 감옥(56064b) 아래 뒷면 카드마다 목표 위협 -1
                return v;
            }
        }

        /// <summary>메인 음모 단계의 인쇄 임계치(동적 보정 제외).</summary>
        public int MainSchemeMaxBase
        {
            get
            {
                if (MainStages.Count == 0) return 7;
                int i = Math.Max(0, Math.Min(MainStages.Count - 1, MainStageIndex));
                // 웨이브8 검수 B — 아포칼립스의 시대(45103b): 목표 위협 X[per_hero],
                // X = 아포칼립스의 인쇄 체력 수치(실물 이미지의 인당 아이콘 확인).
                if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "45103b")
                    return (Villain != null && Villain.Def != null ? Math.Max(1, Villain.Def.Hp) : 10) * PlayerCount;
                // v3.10 — 인쇄 임계치가 없는 메인 음모('Threat: —')는 위협으로 완료되지 않는다.
                if (MainStages[i].NoThreshold) return 999;
                return MainStages[i].Threat * KangSchemeScale;   // v2.0 Phase 2 — 인쇄값 기준(3.7 H5) · P5 시간대는 1인 스케일
            }
        }

        /// <summary>지금 메인 음모의 임계치가 실시간으로 계산되는가(v3.11 — 고정 임계치만 쓴다).</summary>
        public bool MainSchemeDynamic
        {
            get { return false; }
        }

        /// <summary>동적 임계치의 X 값 — 플레이 영역의 [[고블린]] 적(빌런·하수인) 수.</summary>
        public int GoblinEnemyCount
        {
            get
            {
                int n = 0;
                if (Villain != null && HasTrait(Villain, "Goblin")) n++;
                foreach (Card m in Minions) if (HasTrait(m, "Goblin")) n++;
                return n;
            }
        }

        /// <summary>UI 표시용 임계치 문구 — v3.11은 임계치가 고정이라 빈 문자열.</summary>
        public string MainSchemeMaxNote
        {
            get { return ""; }
        }

        // ── 특성(트레이트) ─────────────────────────────────────────

        /// <summary>한국어·영어로 섞여 있는 특성 표기를 하나로 맞춘다.</summary>
        private static readonly Dictionary<string, string> TraitAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "어벤져", "Avenger" }, { "고블린", "Goblin" }, { "기술", "Tech" },
            // v3.7 (0-20) — 새 표기와 옛 표기를 모두 같은 특성으로 읽는다.
            { "테크", "Tech" }, { "테크닉", "Technique" }, { "기법", "Technique" },
            { "스킬", "Skill" }, { "기능", "Skill" },
            { "공격", "Attack" }, { "저지", "Thwart" }, { "방어", "Defense" },
            { "방어구", "Armor" }, { "초능력", "Superpower" }, { "비행", "Aerial" },
            { "페르소나", "Persona" }, { "하이드라", "Hydra" }, { "안드로이드", "Android" },
            { "무기", "Weapon" }, { "장소", "Location" }, { "용병", "Mercenary" },
            // v3.15.5 — 코어 조우 카드가 한글 특성("악의 지배자들.")만 갖고 있어
            //  HasTrait(…, "Masters of Evil") 이 잡지 못하던 것을 옛 표기까지 인정해 막는다.
            { "악의 지배자들", "Masters of Evil" },
            { "정예", "Elite" }, { "전술", "Tactic" }, { "스파이", "Spy" },
            // 코어 재검사 — 캡틴 마블/캐럴 댄버스(군인)·영감(상태) 등 한글 특성 별칭 누락.
            { "군인", "Soldier" }, { "상태", "Condition" },
            // v3.15.7 — 업소빙 맨의 환경 특성 4종(04080~04083)이 한글로 들어와 있어
            //  영문으로 판정하는 모든 조건(04078 강제 반응 · 04086~04090)이 실패하던 것을 막는다.
            { "나무", "Wood" }, { "얼음", "Ice" }, { "돌", "Stone" }, { "금속", "Metal" },
            // Wave 10 — 시빌 워 특성 별칭(표시명은 TraitNameKo 담당 구간).
            { "미등록", "Unregistered" }, { "용병 히어로", "Hero for Hire" }, { "썬더볼트", "Thunderbolt" },
            // Wave 11 — 데어데블·에코 특성 별칭.
            { "감각", "Sense" }, { "무술가", "Martial Artist" }, { "미드나이트 선", "Midnight Sun" }, { "춤", "Dance" },
            // Wave 11 — 부하 빌런 특성 별칭(Underling→부하는 구간 C 목록과 공통이라 그쪽에서).
            { "핸드", "Hand" }, { "마지아", "Maggia" }, { "조종", "Influenced" }, { "닌자", "Ninja" },
            // Wave 11 구간 C — 시나리오·캠페인·모듈러 특성 별칭.
            { "미술품", "Art" }, { "수감자", "Prisoner" }, { "데일리 뷰글", "Daily Bugle" },
            { "재난", "Disaster" }, { "완료", "Completed" }, { "실패", "Failed" },
            { "츄리닝", "Tracksuit" }, { "부하", "Underling" }, { "경찰", "Police" },
            { "차량", "Vehicle" }, { "속은", "Deceived" },
            // Wave 11 구간 F·G — 엘렉트라·아이언 피스트 특성 별칭(닌자·핸드·춤·무술가는 위 표에 있음).
            { "곡예", "Acrobatic" }, { "쿤룬", "K'un-Lun" }
        };

        /// <summary>
        /// 특성 문자열("Avenger. Soldier." 등)을 하나씩 풀어 준다.
        /// v3.15.2 — "S.H.I.E.L.D." 처럼 이름 안에 마침표가 든 특성은 통째로 하나로 읽는다.
        ///  (전에는 "S.H.I.E.L.D. Spy." 가 S · H · I · E · L · D · Spy 일곱 개로 쪼개져,
        ///   HasTrait(c, "S.H.I.E.L.D.") 가 어떤 카드에서도 참이 되지 않았다 — 덤덤 듀건·에이전트 13·
        ///   본토 개입 등 [[S.H.I.E.L.D.]] 연동 카드가 통째로 발동하지 않던 원인.)
        /// </summary>
        public static IEnumerable<string> TraitList(string traits)
        {
            if (string.IsNullOrEmpty(traits)) yield break;
            // TraitNames() 와 같은 방식 — S.H.I.E.L.D. 를 표식으로 바꿔 두고, 뒤에 다른 특성이
            // 바로 오면("S.H.I.E.L.D. Spy.") 구분자를 넣어 끊어 읽은 뒤 되돌린다.
            string s = traits.Replace("S.H.I.E.L.D.", "__SHIELD__").Replace("A.I.M.", "__AIM__");
            s = s.Replace("__SHIELD__ ", "__SHIELD__.").Replace("__AIM__ ", "__AIM__.");
            foreach (string raw in s.Split(new[] { '.', ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = raw.Replace("__SHIELD__", "S.H.I.E.L.D.").Replace("__AIM__", "A.I.M.").Trim();
                if (t.Length == 0) continue;
                string canon;
                yield return TraitAliases.TryGetValue(t, out canon) ? canon : t;
            }
        }

        /// <summary>특성 문자열에 해당 특성이 있는가(한국어·영어 표기 모두 인정).</summary>
        public static bool TraitsContain(string traits, string trait)
        {
            if (string.IsNullOrEmpty(traits) || string.IsNullOrEmpty(trait)) return false;
            string canon;
            string key = TraitAliases.TryGetValue(trait, out canon) ? canon : trait;
            foreach (string t in TraitList(traits))
                if (string.Equals(t, key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>카드의 지금 특성 목록 — 인쇄된 특성 + 다른 카드가 부여한 특성.</summary>
        public List<string> GetTraits(Card c)
        {
            var list = new List<string>();
            if (c == null) return list;
            foreach (string t in TraitList(c.Def.Traits))
                if (!list.Contains(t)) list.Add(t);
            foreach (string t in c.GrantedTraits)
                if (!list.Contains(t)) list.Add(t);
            // 구간10 — 레비테이션 망토(09009)·묠니르(06009)가 부여하는 [[비행]]도 특성 목록에 포함한다.
            if (!list.Contains("Aerial") && HasTrait(c, "Aerial")) list.Add("Aerial");
            return list;
        }

        /// <summary>카드가 지금 해당 특성을 가졌는가(부여된 특성 포함).</summary>
        public bool HasTrait(Card c, string trait)
        {
            if (c == null || string.IsNullOrEmpty(trait)) return false;
            string canon;
            string key = TraitAliases.TryGetValue(trait, out canon) ? canon : trait;
            if (TraitsContain(c.Def.Traits, key)) return true;
            foreach (string g in c.GrantedTraits)
                if (string.Equals(g, key, StringComparison.OrdinalIgnoreCase)) return true;
            // v3.16 — 테크노바이러스 정화(40006)가 승리 영역에 있으면 케이블·네이선 서머스는 [[사이오닉]].
            if (string.Equals(key, "Psionic", StringComparison.OrdinalIgnoreCase) && W71CablePsionicGrant(c))
                return true;
            // v3.15.12 — 명예 가디언(22035): 장착된 캐릭터는 [[가디언]] 특성을 얻는다.
            if (string.Equals(key, "Guardian", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "22035" && !IsTextBlanked(a)))
                return true;
            // 웨이브5 재검사 — 위대한 거미줄의 전사(30029): 장착된 캐릭터는 [[웹 워리어]]를 얻는다.
            if (string.Equals(key, "Web-Warrior", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "30029" && !IsTextBlanked(a)))   // 구간29 A2
                return true;
            // 웨이브6 검수 C — 나노 센티넬 기술(32170): 장착된 하수인은 [[센티넬]] 특성을 얻는다.
            if (string.Equals(key, "Sentinel", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "32170" && !IsTextBlanked(a)))
                return true;
            // v3.16.2 — 엑스포스 신병(42032): 장착된 캐릭터는 [[엑스포스]] 특성을 얻는다.
            if (string.Equals(key, "X-Force", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "42032" && !IsTextBlanked(a)))
                return true;
            if (W72GrantedTrait(c, key)) return true;   // 웨이브7 검수 C — 비행/괴력/텔레파시 특성 부여
            if (W93GrantedTrait(c, key)) return true;   // v3.16.14 — 어댑토이드 환경 특성 부여
            if (W99GrantedTrait(c, key)) return true;   // Wave 9 — 마법 부여 [[저항]]/[[매료된]]
            if (W96GrantedTrait(c, key)) return true;   // Wave 9 — 유기 거미줄(52009) [[비행]]
            if (W102GrantedTrait(c, key)) return true;   // Wave 10 — [[미등록]] · 로켓 부츠 [[비행]] · 징집 [[어벤져]]
            if (W104GrantedTrait(c, key)) return true;   // Wave 10 — 피의 빚(57072) [[추적당함]]
            if (W112GrantedTrait(c, key)) return true;
            if (string.Equals(key, "Elite", StringComparison.OrdinalIgnoreCase) && W94IsReluctantFoe(c)) return true; // 구간50 E7 마지못한 적   // Wave 11 — 암시의 힘(60108) 각 하수인 [[조종]]
            // 구간10 — 레비테이션 망토(09009)·묠니르(06009): 조종 플레이어의 아이덴티티가
            // [[비행]]을 얻는다. Wave1BAerial/Players.Aerial만 반영돼 있어 HasTrait 직접 검사
            // 카드(비행 조건 효과 등)에는 잡히지 않던 것을 맞춘다. 본문 무효면 특성도 없다.
            if (string.Equals(key, "Aerial", StringComparison.OrdinalIgnoreCase) &&
                Players.Any(pl => pl.Identity == c && pl.Play.Any(u => u.Def != null &&
                    (u.Def.Code == "09009" || u.Def.Code == "06009") && !IsTextBlanked(u))))
                return true;
            // 구간14 재검수 B — 아이덴티티의 [[비행]]은 소유자 Aerial 속성과 연결한다.
            // 추진 부츠(16039)·코스믹 플라이트(01017)를 비롯한 부여 카드의 형태·
            // 본문 무효 검사는 Players.Aerial이 이미 하므로 여기서 그대로 따른다.
            if (string.Equals(key, "Aerial", StringComparison.OrdinalIgnoreCase))
            {
                PlayerState aerialOwner = Players.FirstOrDefault(pl => pl != null && pl.Identity == c);
                if (aerialOwner != null && aerialOwner.Aerial) return true;
            }
            // 웨이브5 재검사 — 고블러 글라이더(30027): 장착된 하수인은 [[비행]]을 얻는다.
            if (string.Equals(key, "Aerial", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && (a.Def.Code == "30027" || a.Def.Code == "45090" || a.Def.Code == "53039") && !IsTextBlanked(a)))
                return true;
            // 웨이브8 검수 — 임페리얼 가드 병사(45145): 장착된 하수인은 [[임페리얼 가드]]를 얻는다.
            if (string.Equals(key, "Imperial Guard", StringComparison.OrdinalIgnoreCase) &&
                c.Attachments != null && c.Attachments.Any(a => a.Def != null && a.Def.Code == "45145" && !IsTextBlanked(a)))
                return true;
            return false;
        }

        public bool HasTrait(CardDef d, string trait)
        {
            return d != null && TraitsContain(d.Traits, trait);
        }

        /// <summary>
        /// 잔존 근사 30 (2026-12-26) — 정의만 아는 판정(비용 계산 등)의
        /// 부여 특성 포함 판정. 인쇄 특성이거나, 손패 취급 영역의 같은 코드
        /// 실물이 지금 그 특성을 가졌으면 참이다(능숙한 집중 IsSuperpowerCard와
        /// 같은 기준). 실물을 알면 HasTrait(Card)를 쓴다.
        /// </summary>
        public bool HasTraitForDef(CardDef def, string trait, Card instance = null)
        {
            if (instance != null) return HasTrait(instance, trait);
            if (def == null) return false;
            if (HasTrait(def, trait)) return true;
            return HandLikeCards().Any(c => c.Def != null && c.Def.Code == def.Code &&
                                            HasTrait(c, trait));
        }

        /// <summary>특성의 한국어 표시 이름.</summary>
        public static string TraitNameKo(string trait)
        {
            if (string.IsNullOrEmpty(trait)) return "";
            switch (trait.Trim())
            {
                case "Avenger": return "어벤져";
                case "Goblin": return "고블린";
                case "Tech": return "테크";   // v3.7 (0-20) — 기술/기능 잔여 번역 제거
                case "Attack": return "공격";
                case "Thwart": return "저지";
                case "Defense": return "방어";
                case "Armor": return "방어구";
                case "Superpower": return "초능력";
                case "Aerial": return "비행";
                case "Persona": return "페르소나";
                case "Therapist": return "치료사";   // Wave 9 — 닥터 싱클레어(52017)
                case "Mystic": return "신비";
                case "Spell": return "주문";
                case "Invocation": return "인보케이션";
                case "Item": return "아이템";
                case "Weapon": return "무기";
                case "Artifact": return "유물";
                case "Location": return "장소";
                case "Condition": return "상태";
                case "Preparation": return "준비";
                case "Low": return "낮음";      // v3.16.14 — 경계 수준(50090a)
                case "High": return "높음";     // v3.16.14 — 경계 수준(50090b)
                case "Batroc's Brigade": return "바트록의 여단";
                case "Spy": return "스파이";
                case "Soldier": return "군인";
                case "Genius": return "천재";
                case "Gamma": return "감마";
                case "Asgard": return "아스가르드";
                case "Hydra": return "하이드라";
                case "Criminal": return "범죄자";
                case "Elite": return "정예";
                case "Tactic": return "전술";
                case "Wrecking Crew": return "렉킹 크루";
                case "Champion": return "챔피언";
                case "Defender": return "디펜더";
                case "Brute": return "투사";
                case "Wakanda": return "와칸다";
                case "Black Panther": return "블랙 팬서";
                case "Vehicle": return "탈것";
                case "Traitor": return "배신자";
                case "Android": return "안드로이드";
                case "Title": return "칭호";
                case "Mercenary": return "용병";
                case "Hero for Hire": return "고용 영웅";
                case "S.H.I.E.L.D.": return "S.H.I.E.L.D.";
                case "A.I.M.": return "A.I.M.";   // v3.16.14
                case "Thunderbolt": return "썬더볼트";   // v3.16.14
                case "Dora Milaje": return "도라 밀라제";   // Wave 9 코드 51
                case "Redeemed": return "구원받음";   // Wave 9 코드 51
                case "Serpent Society": return "서펜트 소사이어티";   // Wave 9 코드 53
                case "Agent of Atlas": return "아틀라스 요원";        // Wave 9 코드 53
                case "Leviathan": return "레비아탄";     // v3.16.14 — 마리아 힐 네메시스
                case "Board Member": return "이사";       // v3.16.14 — S.H.I.E.L.D. 이사회
                case "Unmasked": return "가면 벗음";      // v3.16.14 — 바론 제모
                case "Adaptoid": return "어댑토이드";   // v3.16.14
                case "Rescued": return "구출됨";   // v3.16.14
                case "Enchantment": return "마법 부여";   // Wave 9 코드 55
                case "Defiant": return "저항";
                case "Possessed": return "빙의된";
                case "'Pool": return "'풀";
                case "Means": return "수단";
                case "Motive": return "동기";
                case "Opportunity": return "기회";
                case "Temptation": return "매혹";
                case "Avatar of Loki": return "로키의 화신";
                case "Synergy": return "시너지";
                case "Dark Elf": return "다크 엘프";
                case "Psionic": return "사이오닉";   // v3.16.14
                // v1.8.9 — 스모크 테스트가 찾아낸 미번역 특성(데이터에 있던 표기)
                case "S.H.I.E.L.D. Soldier": return "S.H.I.E.L.D. 군인";
                // v1.9.0 — 레드 스컬의 부상에서 새로 나온 특성
                case "Arrow": return "화살";
                case "Experimental": return "실험용";
                case "Wood": return "나무";
                case "Ice": return "얼음";
                case "Stone": return "돌";
                case "Metal": return "금속";
                case "Captive": return "포로";
                case "Mutate": return "돌연변이";
                case "S.H.I.E.L.D. Spy": return "S.H.I.E.L.D. 스파이";
                case "Drone": return "드론";
                case "Scientist": return "과학자";
                case "Skill": return "스킬";   // v1.8.7 — 정발판 표기(기능 → 스킬)
                case "Assassin": return "암살자";
                case "Thief": return "도둑";      // v3.14 — 갬빗 · 로그
                case "Guild": return "길드";      // v3.14 — 도둑 길드 · 암살자 길드
                case "Attorney": return "변호사";
                case "Sense": return "감각";            // Wave 11 — 데어데블 [[감각]] 덱
                case "Martial Artist": return "무술가"; // Wave 11
                case "Midnight Sun": return "미드나이트 선"; // Wave 11
                case "Dance": return "춤";              // Wave 11 — 에코
                case "Hand": return "핸드";             // Wave 11 — 부하 빌런
                case "Maggia": return "마지아";         // Wave 11
                case "Influenced": return "조종";       // Wave 11 — 퍼플맨
                case "Ninja": return "닌자";            // Wave 11
                case "Acrobatic": return "곡예";        // Wave 11 구간 F — 엘렉트라
                case "K'un-Lun": return "쿤룬";         // Wave 11 구간 G — 아이언 피스트
                case "Art": return "미술품";           // Wave 11 구간 C
                case "Prisoner": return "수감자";      // Wave 11 구간 C
                case "Daily Bugle": return "데일리 뷰글"; // Wave 11 구간 C
                case "Disaster": return "재난";        // Wave 11 구간 C
                case "Completed": return "완료";       // Wave 11 구간 C
                case "Failed": return "실패";          // Wave 11 구간 C
                case "Tracksuit": return "츄리닝";     // Wave 11 구간 C
                case "Underling": return "부하";       // Wave 11 구간 C
                case "Deceived": return "속은";        // Wave 11 구간 C
                case "Maxim": return "격언";           // Wave 11 구간 E — 루크 케이지
                case "Bird": return "새";
                case "Businessman": return "사업가";
                case "Cyborg": return "사이보그";
                case "Giant": return "자이언트";
                case "Inhuman": return "인휴먼";
                case "King": return "왕";
                case "Kree": return "크리";
                case "Olympus": return "올림푸스";
                case "Robot": return "로봇";
                // v1.9.2 — 앤트맨·와스프·퀵실버·스칼렛 위치·캉에서 새로 나온 특성
                case "Tiny": return "타이니";
                case "Civilian": return "시민";
                case "Ants": return "개미";
                case "Brotherhood of Mutants": return "뮤턴트 형제단";
                case "Creature": return "생명체";
                case "Temporal": return "시간적";
                case "Dimension": return "차원";      // v3.16.9 — 45032 림보(차원)
                case "Limbo": return "림보";          // v3.16.9 — 매직 네메시스(벨라스코·심·위치파이어)
                case "X-Factor": return "엑스팩터";
                // v2.6 — 갤럭시의 수배자들(Wave 3)에서 새로 나온 특성
                case "Guardian": return "가디언";
                case "Badoon": return "바둔";
                case "Elder": return "엘더";
                case "Bounty Hunter": return "현상금 사냥꾼";
                case "Accuser Corps": return "고발자 군단";
                case "Nova Corps": return "노바 군단";
                case "Space Knight": return "우주 기사";
                case "Symbiote": return "심비오트";
                case "Infinity Stone": return "인피니티 스톤";
                case "Technique": return "테크닉";   // v3.7 (0-20)
                case "Illusion": return "환영";
                case "Ghost": return "유령";
                case "Leviatron": return "레비아트론";
                case "Milano Mod": return "밀라노 개조";
                case "Outlaw": return "무법자";
                case "Scoundrel": return "건달";
                case "Wounded": return "부상";
                // v2.9 — 매드 타이탄의 그림자(Wave 4)에서 새로 나온 특성
                case "Black Order": return "블랙 오더";
                case "Titan": return "타이탄";
                case "Cosmic Entity": return "코스믹 존재";
                case "Crossfire\u0027s Crew": return "크로스파이어 크루";
                case "Masters of Evil": return "악의 지배자들";   // v3.15.5 — 카드 본문([[악의 지배자들]])·모듈명과 통일
                case "Undead": return "언데드";
                case "Enthralled": return "매료된";
                case "Minion": return "하수인";
                case "Vampire": return "뱀파이어";
                case "Dragon": return "용";
                case "Setting": return "배경";
                case "Stronghold": return "요새";
                case "Damaged": return "손상";
                case "Team": return "팀";
                // v3.2 — 사악한 동기(Wave 5)에서 새로 나온 특성
                case "Web-Warrior": return "웹 워리어";
                case "Cartoon": return "카툰";
                case "Inheritor": return "인헤리터";
                case "Chitauri": return "치타우리";
                case "Interface": return "인터페이스";
                case "Active": return "활성";
                case "Inactive": return "비활성";
                case "Pilot": return "조종사";
                case "Spider": return "거미";
                case "Enhanced": return "강화";
                case "Quiet": return "고요";
                case "Ringing": return "울림";
                case "Trap!": return "함정!";
                case "Chase!": return "추격!";
                case "Standard Mode Only": return "표준 모드 전용";
                case "Expert Mode Only": return "전문가 모드 전용";
                case "Version 1": return "버전 1";
                case "Version 2": return "버전 2";
                case "Version 3": return "버전 3";
                case "Activation Order 1": return "활성화 순서 1";
                case "Activation Order 2": return "활성화 순서 2";
                case "Activation Order 3": return "활성화 순서 3";
                case "Activation Order 4": return "활성화 순서 4";
                case "Activation Order 5": return "활성화 순서 5";
                case "Activation Order 6": return "활성화 순서 6";
                // v3.9 — 뮤턴트 제네시스(Wave 6)에서 새로 나온 특성
                case "Mutant": return "뮤턴트";
                case "X-Men": return "엑스맨";
                case "Hellfire": return "헬파이어";
                case "Training": return "훈련";
                // v3.10 — 뮤턴트 제네시스 박스(Wave 6-2)에서 새로 나온 특성
                case "Sentinel": return "센티넬";
                case "Acolyte": return "아콜라이트";
                case "Magnetic": return "자성";
                case "Shapeshifter": return "변신술사";
                case "Senator": return "의원";
                case "Mission": return "임무";
                // v3.12 — 사이클롭스 · 피닉스에서 새로 나온 특성
                case "Restrained": return "억제";
                case "Unleashed": return "해방";
                case "Controlled": return "지배됨";
                case "Phoenix": return "피닉스";
                case "Marauder": return "약탈자";
                // v3.15 — 모조매니아(Wave 6-6)에서 새로 나온 특성
                case "Clone": return "클론";
                case "Thespian": return "배우";
                case "Spineless": return "무척추";
                case "Escaped": return "도주";
                case "Cornered": return "궁지";
                case "Booing Crowd": return "야유하는 관중";
                case "Cheering Crowd": return "환호하는 관중";
                case "Underdogs": return "언더독";
                case "Tag Team": return "태그 팀";
                case "Show": return "쇼";
                case "Spinning": return "회전 중";
                case "Stopped": return "멈춤";
                case "Program": return "프로그램";
                case "Werewolf": return "늑대인간";
                case "Troll": return "트롤";
                case "Bounty": return "현상금";
                // v3.13 — 울버린 · 스톰에서 새로 나온 특성
                case "Weather": return "날씨";
                case "X-Force": return "엑스포스";
                case "Morlock": return "모록";
                case "Reaver": return "레이버";
                // v3.16 — 넥스트 에볼루션(Wave 7-1)에서 새로 나온 특성
                case "Mutant Liberation Front": return "뮤턴트 해방 전선";
                case "Posse": return "패거리";
                case "Deadpool Corps": return "데드풀 군단";
                case "Nasty Boy": return "내스티 보이즈";
                case "Specialization": return "전문화";
                case "Metagame": return "메타게임";
                case "Psi-Energy": return "사이 에너지";
                case "Confident": return "자신만만";
                case "Desperate": return "절박";
                case "Excalibur": return "엑스칼리버";
                case "Zombie": return "좀비";
                // v3.16.10 — 에이지 오브 아포칼립스(Wave 8-3)에서 새로 나온 특성 19종
                case "Horsemen": return "기사";
                case "Prelate": return "프렐레이트";
                case "Finished": return "완료";
                case "Dark Riders": return "다크 라이더스";
                case "Imperial Guard": return "임페리얼 가드";
                case "Overseer": return "감독관";
                case "Clan Akkaba": return "아카바 일족";
                case "New": return "뉴";
                case "Genosha": return "제노샤";
                case "Biomorph": return "바이오모프";
                case "Cyberpath": return "사이버패스";
                case "Infinite": return "인피니트";
                case "Tracker": return "추적자";
                case "Celestial": return "셀레스티얼";
                case "Queen": return "여왕";
                case "Neyaphem": return "네야펨";
                case "Regressed": return "퇴행";
                // 이미 한글로 들어 있는 데이터(정발 표기)는 그대로 둔다.
                // v3.7 (0-20) — 예전 표기(기능·기법·기술)로 남은 데이터도 같은 특성으로 읽는다.
                case "기술": return "테크";
                case "기법": return "테크닉";
                case "기능": return "스킬";
                // Wave 10 — 시빌 워·신서조이드 스맥다운·원더맨·헤라클레스에서 새로 나온 특성
                case "Shapeshift": return "형태 변환";
                case "Skrull": return "스크럴";
                case "Police": return "경찰";
                case "Atlantis": return "아틀란티스";
                case "Eternal": return "이터널";
                case "Labor": return "과업";
                case "Gift": return "선물";
                case "Young Avenger": return "영 어벤져";
                default: return trait.Trim();
            }
        }

        /// <summary>특성 하나의 검색어들 — 영문 원표기·한글 표시명·옛 표기 별칭(기술→테크 등).</summary>
        public static IEnumerable<string> TraitSearchTerms(string trait)
        {
            if (string.IsNullOrEmpty(trait)) yield break;
            string canon;
            string key = TraitAliases.TryGetValue(trait.Trim(), out canon) ? canon : trait.Trim();
            yield return key;
            string ko = TraitNameKo(key);
            if (!string.IsNullOrEmpty(ko) && ko != key) yield return ko;
            foreach (var kv in TraitAliases)
                if (string.Equals(kv.Value, key, StringComparison.OrdinalIgnoreCase))
                    yield return kv.Key;
        }

        /// <summary>
        /// 카드의 특성(Traits)을 한글 목록으로 — "어벤져", "신비". 데이터는 "Avenger. Mystic." 처럼
        /// 마침표로 구분하며, S.H.I.E.L.D. 처럼 마침표가 든 이름은 한 덩어리로 묶어 읽는다(v1.8.6).
        /// </summary>
        public static List<string> TraitNames(CardDef def)
        {
            var list = new List<string>();
            if (def == null || string.IsNullOrEmpty(def.Traits)) return list;
            // S.H.I.E.L.D. 뒤에 바로 다른 특성이 오면("S.H.I.E.L.D. Spy.") 구분자를 넣어 끊어 읽는다.
            string s = def.Traits.Replace("S.H.I.E.L.D.", "__SHIELD__").Replace("__SHIELD__ ", "__SHIELD__.")
                .Replace("A.I.M.", "__AIM__").Replace("__AIM__ ", "__AIM__.");
            foreach (string raw in s.Split('.'))
            {
                string t = raw.Replace("__SHIELD__", "S.H.I.E.L.D.").Replace("__AIM__", "A.I.M.").Trim();
                if (t.Length == 0) continue;
                string ko = TraitNameKo(t);
                if (ko.Length == 0 || list.Contains(ko)) continue;
                list.Add(ko);
            }
            return list;
        }

        /// <summary>카드 특성 표시 문구 — "어벤져, 신비". 특성이 없으면 빈 문자열.</summary>
        public static string TraitsText(CardDef def)
        {
            List<string> names = TraitNames(def);
            return names.Count == 0 ? "" : string.Join(", ", names);
        }

        /// <summary>
        /// 동료 부제(원래 이름)의 한국어 표시 이름. 데이터의 subname은 고유 카드 판정에
        /// 영문으로 쓰이므로 그대로 두고, 화면 표시만 이 표로 바꾼다(2026-12-18).
        /// 일상 형태 한글명·카드명 괄호 표기가 있는 인물은 그 표기를 따른다.
        /// </summary>
        public static string SubnameKo(string subname)
        {
            if (string.IsNullOrEmpty(subname)) return "";
            switch (subname.Trim())
            {
                case "Aaron Stack": return "아론 스택";
                case "Abby Boylen": return "애비 보일런";
                case "Adam Brashear": return "애덤 브라셔";
                case "Addy Brock": return "애디 브록";
                case "Aldrif Odinsdottir": return "알드리프 오딘스도티르";
                case "Alex Summers": return "알렉스 서머스";
                case "Alexis": return "알렉시스";
                case "All-Father": return "올파더";
                case "Amadeus Cho": return "아마데우스 조";
                case "Amka Aliyak": return "암카 알리야크";
                case "Angela Del Toro": return "안젤라 델 토로";
                case "Anya Corazon": return "아냐 코라손";
                case "Aquaria Neptunia": return "아콰리아 넵투니아";
                case "Ava Ayala": return "아바 아얄라";
                case "Ben Reilly": return "벤 라일리";
                case "Betsy Braddock": return "벳시 브래독";
                case "Bill Foster": return "빌 포스터";
                case "Billy Braddock": return "빌리 브래독";
                case "Bobbi Morse": return "바비 모스";
                case "Bonita Juarez": return "보니타 후아레스";
                case "Bruce Banner": return "브루스 배너";
                case "Brunnhilde": return "브룬힐데";
                case "Bucky Barnes": return "버키 반스";
                case "Carol Danvers": return "캐럴 댄버스";
                case "Cassie Lang": return "캐시 랭";
                case "Charles Xavier": return "찰스 자비에";
                case "Cindy Moon": return "신디 문";
                case "Clint Barton": return "클린트 바튼";
                case "Daisy Johnson": return "데이지 존슨";
                case "Dane Whitman": return "데인 휘트먼";
                case "Dani Moonstar": return "대니 문스타";
                case "Danny Rand": return "대니 랜드";
                case "Doreen Green": return "도린 그린";
                case "Eddie Brock": return "에디 브록";
                case "Eden Fesi": return "에덴 페시";
                case "Elektra Natchios": return "엘렉트라 나치오스";
                case "Elijah Bradley": return "일라이자 브래들리";
                case "Eric Brooks": return "에릭 브룩스";
                case "Erik Lehnsherr": return "에릭 렌셔";
                case "Felicia Hardy": return "펠리시아 하디";
                case "Fernanda Rodriguez": return "페르난다 로드리게스";
                case "Flash Thompson": return "플래시 톰슨";
                case "Greer Grant Nelson": return "그리어 그랜트 넬슨";
                case "Gwen Stacy": return "그웬 스테이시";
                case "Hank McCoy": return "행크 맥코이";
                case "Hank Pym": return "행크 핌";
                case "Heather Douglas": return "헤더 더글러스";
                case "Hobie Brown": return "호비 브라운";
                case "Hunter": return "헌터";
                case "Illyana Rasputin": return "일리아나 라스푸틴";
                case "Jack Harrison": return "잭 해리슨";
                case "Jacques Duquesne": return "자크 뒤케인";
                case "James Rhodes": return "제임스 로즈";
                case "Jane Foster": return "제인 포스터";
                case "Janet Van Dyne": return "재닛 반 다인";
                case "Jean Grey": return "진 그레이";
                case "Jennifer Walters": return "제니퍼 월터스";
                case "Jericho Drumm": return "제리코 드럼";
                case "Jessica Drew": return "제시카 드류";
                case "Joaquin Torres": return "호아킨 토레스";
                case "John Walker": return "존 워커";
                case "Johnny Blaze": return "조니 블레이즈";
                case "Jubilation Lee": return "주빌레이션 리";
                case "Julia Carpenter": return "줄리아 카펜터";
                case "Julio Richter": return "훌리오 릭터";
                case "Kaine": return "케인";
                case "Kamala Khan": return "카말라 칸";
                case "Kate Bishop": return "케이트 비숍";
                case "Kitty Pryde": return "키티 프라이드";
                case "Kurt Wagner": return "커트 바그너";
                case "Lana Baumgartner": return "라나 바움가르트너";
                case "Lin Lie": return "린 리";
                case "Logan": return "로건";
                case "Lorna Dane": return "로나 데인";
                case "Lunella Lafayette": return "루넬라 라파예트";
                case "Marc Spector": return "마크 스펙터";
                case "Margo Kess": return "마고 케스";
                case "Mary Walker": return "메리 워커";
                case "Matt Murdock": return "맷 머독";
                case "Matthew Hawk": return "매튜 호크";
                case "Mattie Franklin": return "매티 프랭클린";
                case "May Reilly": return "메이 라일리";
                case "Maya Lopez": return "마야 로페즈";
                case "Megan Gwynn": return "메건 그윈";
                case "Miguel O'Hara": return "미겔 오하라";
                case "Miles Morales": return "마일스 모랄레스";
                case "Nadia Van Dyne": return "나디아 반 다인";
                case "Natasha Romanoff": return "나타샤 로마노프";
                case "Nathaniel Richards": return "너새니얼 리처즈";
                case "Nezhno Abidemi": return "네즈노 아비데미";
                case "Noh-Varr": return "노-바르";
                case "Odinson": return "오딘손";
                case "Ororo Munroe": return "오로로 먼로";
                case "Otto Octavius": return "오토 옥타비우스";
                case "Patsy Walker": return "패치 워커";
                case "Pavitr Prabhakar": return "파비트르 프라바카르";
                case "Peni Parker": return "페니 파커";
                case "Peter Parker": return "피터 파커";
                case "Peter Porker": return "피터 포커";
                case "Peter Quill": return "피터 퀼";
                case "Phyla-Vell": return "파일라-벨";
                case "Pietro Maximoff": return "피에트로 막시모프";
                case "Puddlegulp": return "퍼들걸프";
                case "Qureshi Gupta": return "쿠레시 굽타";
                case "Rachel Summers": return "레이철 서머스";
                case "Rahne Sinclair": return "레인 싱클레어";
                case "Rayshaun Lucas": return "레이숀 루카스";
                case "Raz Malhotra": return "라즈 말호트라";
                case "Richard Rider": return "리처드 라이더";
                case "Robert Reynolds": return "로버트 레이놀즈";
                case "Ruth Aldine": return "루스 알딘";
                case "Sam Alexander": return "샘 알렉산더";
                case "Sam Chung": return "샘 청";
                case "Sam Guthrie": return "샘 거스리";
                case "Sam Wilson": return "샘 윌슨";
                case "Santo Vaccarro": return "산토 바카로";
                case "Scott Lang": return "스콧 랭";
                case "Scott Summers": return "스콧 서머스";
                case "Sean Cassidy": return "숀 캐시디";
                case "Sharon Carter": return "샤론 카터";
                case "Sharra Neramani": return "샤라 네라마니";
                case "Shiro Yoshida": return "시로 요시다";
                case "Simon Williams": return "사이먼 윌리엄스";
                case "Sooraya Qadir": return "수라야 카디르";
                case "Stakar Ogord": return "스타카르 오고르드";
                case "Steve Mouser": return "스티브 마우서";
                case "Steve Rogers": return "스티브 로저스";
                case "T'Challa": return "티찰라";
                case "T'Naga": return "티나가";
                case "Tabitha Smith": return "태비사 스미스";
                case "Tandy Bowen": return "탠디 보웬";
                case "Thomas Shepherd": return "토머스 셰퍼드";
                case "Tony Stark": return "토니 스타크";
                case "Tyrone Johnson": return "타이론 존슨";
                case "Vance Astro": return "밴스 아스트로";
                case "Victor Alvarez": return "빅터 알바레즈";
                case "Wanda Maximoff": return "완다 막시모프";
                case "Warren Worthington III": return "워런 워딩턴 3세";
                case "Wendell Vaughn": return "웬델 본";
                case "William Kaplan": return "윌리엄 캐플런";
                case "Yo-Yo Rodriguez": return "요요 로드리게스";
                case "Zak-Del": return "자크-델";
                default: return subname.Trim();
            }
        }

        /// <summary>최대 체력을 다시 계산하는 중인가 — 계산 안에서 동료를 격파할 때 재진입을 막는다.</summary>
        private bool _refreshingGrantedTraits;

        /// <summary>
        /// 다른 카드의 효과로 얻는 특성과 그에 따른 체력을 다시 계산한다.
        /// 명예 어벤져([[어벤져]] 부여 · 장착된 캐릭터 체력 +1) · 강화 슈트(12018, +2) · 팀 훈련(+1) ·
        /// 핌 카운터 동료(앤트맨 12011 · 와스프 13012 — 기본 0 + 카운터 1개마다 +1).
        /// 최대 체력이 줄어 누적 피해가 최대 체력 이상이 된 동료는 원작대로 격파한다.
        /// </summary>
        public void RefreshGrantedTraits()
        {
            if (_refreshingGrantedTraits) return;
            _refreshingGrantedTraits = true;
            try
            {
                // 2026-12-24 구간5 — 명예 어벤져(03025)·스카이 사이클(04015)처럼 다른
                // 플레이어 캐릭터에 장착하는 카드의 특성·체력이 그 플레이어 차례까지
                // 미뤄지지 않도록 전 플레이어를 각각 Active로 맞춰 다시 계산한다.
                // 적(빌런·하수인) 쪽은 원래 활성 플레이어 기준으로 한 번만 계산한다
                // (옐로재킷 하수인의 거인/타이니 판정이 마지막 플레이어로 덮이지 않게).
                PlayerState original = Active;
                if (Players == null || Players.Count <= 1) RefreshGrantedTraitsCore(true);
                else
                {
                    foreach (PlayerState pl in Players)
                    {
                        if (pl == null) continue;
                        using (As(pl)) RefreshGrantedTraitsCore(pl == original);
                    }
                }
            }
            finally { _refreshingGrantedTraits = false; }
        }

        private void RefreshGrantedTraitsCore(bool enemySide)
        {
            W113SyncDeceivedAllies();   // Wave 11 중앙 검수 — 바론 제모(60145) 속은 동료 AsMinion 동기화
            var chars = new List<Card>();
            if (Identity != null) chars.Add(Identity);
            chars.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally));
            foreach (Card c in chars) c.GrantedTraits.Clear();
            if (enemySide)
            {
                if (Villain != null) Villain.GrantedTraits.Clear();
                foreach (Card m in Minions) m.GrantedTraits.Clear();
            // 구간63 E11 — 비행 혈청(60191)이 빌런에게 붙어도 [[비행]]을 유지한다.
            if (Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "60191" && !IsTextBlanked(a)) &&
                !Villain.GrantedTraits.Contains("Aerial"))
                Villain.GrantedTraits.Add("Aerial");
            // 구간60 E8 — 히드라를 처치하라(59002) 장착 하수인은 [[정예]]를 계속 얻는다.
            foreach (Card m in Minions)
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "59002" && !IsTextBlanked(a)) &&
                    !m.GrantedTraits.Contains("Elite"))
                    m.GrantedTraits.Add("Elite");
            }

            // v3.5 — 동료를 하수인으로 취급하는 장착(전사한 전사·매혹)의 부여 특성을 다시 붙인다.
            foreach (Card m in enemySide ? Minions : Enumerable.Empty<Card>())
            {
                // 웨이브5 검수 A — 실험용 주사(27028): 장착된 하수인은 [[생명체]] 특성을 얻는다.
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "27028" && !IsTextBlanked(a)) && !m.GrantedTraits.Contains("Creature"))
                    m.GrantedTraits.Add("Creature");
                // 47026 전투 슈트 — 장착된 하수인은 [[비행]] 특성을 얻는다(새로고침 때 지워지지 않게).
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "47026" && !IsTextBlanked(a)) && !m.GrantedTraits.Contains("Aerial"))
                    m.GrantedTraits.Add("Aerial");
                // 구간63 E11 — 비행 혈청(60191): 장착된 적은 [[비행]]을 얻는다.
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "60191" && !IsTextBlanked(a)) && !m.GrantedTraits.Contains("Aerial"))
                    m.GrantedTraits.Add("Aerial");
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "21153") && !m.GrantedTraits.Contains("Undead"))
                    m.GrantedTraits.Add("Undead");
                if (m.Attachments.Any(a => a.Def != null && (a.Def.Code == "21178" || a.Def.Code == "25031")) && !m.GrantedTraits.Contains("Enthralled"))
                    m.GrantedTraits.Add("Enthralled");
                // v3.13 — 빙의(36038)로 하수인이 된 동료는 [[지배됨]] 특성을 유지한다.
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "36038") && !m.GrantedTraits.Contains("Controlled"))
                    m.GrantedTraits.Add("Controlled");
                // 구간62 E5 — 조종(60100)으로 하수인이 된 동료는 [[조종]] 특성을 유지한다
                // (새로고침이 지워 퍼플맨 경호·악당·순찰이 붙지 않던 문제).
                // 같은 변환인 '풀'화(44041)·"잃어버린" 아이(47027)도 함께 유지한다.
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "60100") && !m.GrantedTraits.Contains("Influenced"))
                    m.GrantedTraits.Add("Influenced");
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "44041") && !m.GrantedTraits.Contains("'Pool"))
                    m.GrantedTraits.Add("'Pool");
                if (m.Attachments.Any(a => a.Def != null && a.Def.Code == "47027") && !m.GrantedTraits.Contains("Regressed"))
                    m.GrantedTraits.Add("Regressed");
                // v3.15.10 — 12027 옐로재킷: 당신이 [[거인]] 히어로 형태인 동안 [[거인]] 특성을 얻는다.
                // 구간12-12 — 「당신」은 Active가 아니라 앤트맨 플레이어다.
                PlayerState antMan = V192AntManPlayer();
                if (m.Def != null && m.Def.Code == "12027" && antMan != null && antMan.IsGiant && !IsTextBlanked(m) &&
                    !m.GrantedTraits.Contains("Giant"))
                    m.GrantedTraits.Add("Giant");
                // 웨이브2 결정 32 — 옐로재킷: [[타이니]] 히어로 형태인 동안 [[타이니]] 특성도 얻는다.
                if (m.Def != null && m.Def.Code == "12027" && antMan != null && antMan.IsTiny && !IsTextBlanked(m) &&
                    !m.GrantedTraits.Contains("Tiny"))
                    m.GrantedTraits.Add("Tiny");
                // Wave 11 중앙 검수 — 바론 제모(60145): 속은 동료는 [[속은]] 특성을 유지한다.
                if (m.AsMinion && m.Threat > 0 && Minions.Any(z => z.Def != null && z.Def.Code == "60145" && !IsTextBlanked(z)) &&
                    !m.GrantedTraits.Contains("Deceived"))
                    m.GrantedTraits.Add("Deceived");
            }
            // Wave 11 중앙 검수 — 검은 띠(62037): 장착된 캐릭터는 [[무술가]] 특성을 얻는다.
            //   새로고침이 활성 플레이어 것만 지우므로 전 플레이어 아이덴티티·동료를 훑어
            //   띠가 있으면 부여하고, 없으면 낡은 부여를 거둔다(부여 출처는 62037뿐이다).
            foreach (PlayerState pl in Players)
            {
                if (pl == null) continue;
                var beltChars = new List<Card>();
                if (pl.Identity != null) beltChars.Add(pl.Identity);
                beltChars.AddRange(pl.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                foreach (Card bc in beltChars)
                {
                    bool belt = bc.Attachments.Any(a => a.Def != null && a.Def.Code == "62037" && !IsTextBlanked(a));
                    if (belt && !bc.GrantedTraits.Contains("Martial Artist")) bc.GrantedTraits.Add("Martial Artist");
                    else if (!belt) bc.GrantedTraits.Remove("Martial Artist");
                }
            }

            foreach (Card c in chars)
            {
                // 구간40 E8 — 호프 서머스(40204)는 조종자 아이덴티티의 특성을 얻는다.
                // 새로고침이 지운 뒤 현재 면 인쇄 특성+부여 특성을 다시 붙인다.
                if (c.Def.Code == "40204" && !IsTextBlanked(c) && Identity != null && Identity.Def != null)
                {
                    foreach (string t in TraitList(Identity.Def.Traits).Concat(Identity.GrantedTraits))
                        if (!c.GrantedTraits.Contains(t)) c.GrantedTraits.Add(t);
                }
                // 웨이브2 재검사 — 앤트맨 동료(13002)는 조종자 형태에 따라 [[자이언트]]/[[타이니]] 특성을 얻는다.
                if (c.Def.Code == "13002" && !IsTextBlanked(c))
                {
                    if (IsGiant && !c.GrantedTraits.Contains("Giant")) c.GrantedTraits.Add("Giant");
                    if (IsTiny && !c.GrantedTraits.Contains("Tiny")) c.GrantedTraits.Add("Tiny");
                }
                // 웨이브5 재검사 — 스노우가드(29023) 변화 카운터 2개: [[비행]] 특성.
                if (c.Def.Code == "29023" && c.Counters == 2 && !IsTextBlanked(c) && !c.GrantedTraits.Contains("Aerial"))
                    c.GrantedTraits.Add("Aerial");
                bool honorary = c.Attachments.Any(a => a.Def.Code == "03025" && !IsTextBlanked(a)); // 구간5 재검수 — 본문 무효면 특성 없음
                if (honorary && !c.GrantedTraits.Contains("Avenger")) c.GrantedTraits.Add("Avenger");
                // v3.12 — 명예 엑스맨(33035): 장착된 캐릭터는 [[엑스맨]] 특성을 얻는다.
                if (W63HasHonoraryXMen(c) && !c.GrantedTraits.Contains("X-Men")) c.GrantedTraits.Add("X-Men");
                // 구간51 E7 — 구원(51036)이 장착된 동료는 [[구원받음]]이다. 정신 지배·카르마로
                // 동료가 된 하수인(OriginalDef)만 [[지배됨]]을 유지한다(텍스트가 비어 있다).
                Card redemption = c.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "51036");
                if (redemption != null && !IsTextBlanked(redemption) && !c.GrantedTraits.Contains("Redeemed"))
                    c.GrantedTraits.Add("Redeemed");
                else if (redemption == null && c.OriginalDef != null && !c.GrantedTraits.Contains("Controlled"))
                    c.GrantedTraits.Add("Controlled");
                // v3.13.3 — 스카이 사이클(04015): 장착된 동료는 [[비행]] 특성을 얻는다.
                if (c.Def.Kind == CardType.Ally && c.Attachments.Any(a => a.Def != null && a.Def.Code == "04015" && !IsTextBlanked(a)) &&
                    !c.GrantedTraits.Contains("Aerial")) c.GrantedTraits.Add("Aerial");
            }
            // v3.14.3 — 비행을 부여하는 카드(묠니르 06009 · 레비테이션 망토 09009 등)는 아이덴티티에
            //   [[비행]] 특성을 실제로 붙인다. 지금까지는 Aerial 프로퍼티만 참이어서
            //   HasTrait(Identity, "Aerial") 로 검사하는 카드(06014 이리 와! 등)가 발동하지 않았다.
            if (Identity != null && Active != null && Active.Identity == Identity && Active.Aerial &&
                !Identity.GrantedTraits.Contains("Aerial")) Identity.GrantedTraits.Add("Aerial");
            // 구간48 E4 — 퓨리의 비행차(50040): 라운드 끝까지 얻은 [[비행]]은 특성
            // 재계산(GrantedTraits.Clear) 뒤에도 이번 라운드 동안 다시 붙인다.
            if (Identity != null && Active != null && Active.Identity == Identity &&
                W91AerialActive(Active) && !Identity.GrantedTraits.Contains("Aerial"))
                Identity.GrantedTraits.Add("Aerial");
            // v3.12 — 피닉스 포스(34002a/b): 당신은 [[억제]] 또는 [[해방]] 특성을 얻는다.
            if (Identity != null)
            {
                string forceTrait = W63ForceTrait();
                if (!string.IsNullOrEmpty(forceTrait) && !Identity.GrantedTraits.Contains(forceTrait))
                    Identity.GrantedTraits.Add(forceTrait);
                // v3.14 — 접촉(38002): 라운드가 끝날 때까지 장착된 캐릭터의 특성을 얻는다.
                if (Active != null)
                {
                    foreach (string copied in Active.W65CopiedTraits)
                    {
                        if (string.IsNullOrEmpty(copied)) continue;
                        if (!Identity.GrantedTraits.Contains(copied)) Identity.GrantedTraits.Add(copied);
                    }
                }
            }

            // v2.8 — 스타로드(히어로): 당신이 조종하는 각 동료는 [[가디언]] 특성을 얻는다.
            // 웨이브3 재검사 — Active가 스타로드가 아니어도 그 플레이어 동료에게 붙인다.
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.HeroDef == null || pl.HeroDef.Code != "17001a" || pl.Form != Form.Hero || pl.Defeated) continue;
                foreach (Card c in pl.Play.Where(x => x.Def.Kind == CardType.Ally))
                    if (!c.GrantedTraits.Contains("Guardian")) c.GrantedTraits.Add("Guardian");
            }

            W84RefreshChildrenTraits();   // v3.16.11 — 원자의 아이들(49037) 특성 부여 재계산
            W91RefreshMariaTraits();      // v3.16.14 — 마리아 힐(50001a) 동료 S.H.I.E.L.D. 특성 부여
            W98RefreshTraits();           // Wave 9 — 부국장 [[S.H.I.E.L.D.]] · 윈터 마스크 [[스파이]] 부여
            W101RefreshTraits();          // Wave 10 — 날개 형태(56032) 헐클링 [[비행]] 부여
            W84ReapplyRogueTraits();   // 나이트크롤러 검수 — 로그(48012)가 복사한 특성 유지

            // 명예 어벤져가 붙은 동료는 체력 +1 (떨어진 뒤에는 원래대로 돌아간다).
            var collapsed = new List<Card>();
            foreach (Card ally in chars.Where(c => c.Def.Kind == CardType.Ally).ToList())
            {
                int bonus = ally.Attachments.Count(a => a.Def.Code == "03025" && !IsTextBlanked(a)); // 구간5 재검수
                bonus += V194ReinforcedSuitBonus(ally);                     // v1.9.4 강화 슈트(12018) +2
                bonus += ally.Attachments.Count(a => a.Def.Code == "18030" && !IsTextBlanked(a));   // v2.8 통신 이식 장치 +1 (웨이브3 재검사 — 본문 무효면 보정 없음)
                bonus += ally.Attachments.Count(a => a.Def.Code == "54033" && !IsTextBlanked(a));   // Wave 9 — 부국장 체력 +1
                if (Play.Any(c => c.Def.Code == "04016" && !IsTextBlanked(c))) bonus += 1;   // v1.9.0 팀 훈련 (웨이브2 재검사 — 본문 무효 시 보정 없음)
                // v3.16.9 — 45013 팀 훈련(에이지 오브 아포칼립스 재판)도 같은 보정.
                if (!Play.Any(c => c.Def.Code == "04016" && !IsTextBlanked(c)) &&
                    Play.Any(c => c.Def.Code == "45013" && !IsTextBlanked(c))) bonus += 1;
                // v1.9.4 — 앤트맨(12011)·와스프(13012) 동료는 기본 체력 0 이고 핌 카운터 1개마다 +1.
                // (v1.9.2 에서는 이 재계산이 핌 카운터를 덮어써 최대 체력이 0 이 되었다.)
                int baseHp = ally.Def.Hp;
                if (ally.Def.Code == "12011" || ally.Def.Code == "13012") baseHp += ally.Counters;
                baseHp += W5FAllyHpBonus(ally);   // v3.4 VEN#m 심 카운터 · 스노우가드
                baseHp += W6AllyHpBonus(ally);    // v3.9 방어 훈련 · 공격 훈련 · 게이트키퍼
                baseHp += W63AllyHpBonus(ally);   // v3.12 데인저 룸 훈련 · 임무 훈련 · 명예 엑스맨
                baseHp += W64AllyHpBonus(ally);   // v3.13 언캐니 엑스맨 +1
                baseHp += W97SpectrumHpBonus(ally);   // Wave 9 — 스펙트럼(53018) [energy]/[wild] 끼운 카드 체력 +2
                baseHp += W106AllyHpBonus(ally);      // Wave 10 — 나모라(59019) 동료 체력 보정
                bonus += W114AllyHpBonus(ally);       // Wave 11 구간 D — 타고난 영감(61037) 동료 체력 +1
                int max = baseHp + bonus;
                // Wave 11 중앙 검수 — 검은 띠(62037) 동료 체력 +1은 Card.MaxHp 게터가 더하므로
                //   기본값(max)에 다시 더하면 이중 계산이다. 유효 최대치로만 판정한다.
                // 구간22 재검수 C A5 — 게터 보정은 62037만이 아니다(22035·42032·45015·
                //   45176·인쇄 Hp 장착물, 본문 무효면 0). 현재 게터 보정분(MaxHp-MaxHpBase)을
                //   그대로 유효 최대치에 얹어 격파·클램프 판정이 실제 최대치와 어긋나지 않게 한다.
                int getterBonus = ally.MaxHp - ally.MaxHpBase;
                int effectiveMax = max + getterBonus;
                // 본문 무효 등으로 게터 보정만 사라지면 기본값이 그대로라 위 조건만으로는
                // 건너뛰어 격파 판정을 놓친다 — 누적 피해가 유효 최대치 이상이면 계속 본다.
                if (ally.MaxHp == effectiveMax && ally.MaxHpBase == max
                    && (effectiveMax <= 0 || ally.Damage < effectiveMax)) continue;
                ally.MaxHp = max;
                // 강화 슈트가 떨어져 최대 체력이 줄었는데 누적 피해가 그 이상이면 그 동료는 격파된다.
                if (effectiveMax > 0 && ally.Damage >= effectiveMax) collapsed.Add(ally);
                else if (ally.Damage > effectiveMax) ally.Damage = effectiveMax;
            }
            foreach (Card fallen in collapsed)
            {
                if (Play.Contains(fallen))
                {
                    Say($"{Josa.Eun(fallen.Name)} 최대 체력이 줄어 격파됩니다.");
                    DefeatAlly(fallen);
                }
            }
        }

        /// <summary>
        /// 메인 음모 임계치 판정 — 동적 임계치가 줄어들 때(고블린 격파 등) 완료·패배를 다시 본다.
        /// </summary>
        public void CheckMainSchemeThreshold()
        {
            if (GameEnded || MainScheme == null || Threat <= 0) return;
            if (IsTowerDefense) return;   // v3.0 — 타워 디펜스는 단계 완료 대신 강제 난입으로 처리한다.
            // v3.3 — 베놈 고블린은 3장 각자의 임계치로 판정한다.
            if (IsVenomGoblin) { if (Threat >= MainSchemeMax) SmCompleteMainScheme(SmGliderIndex, "메인 음모 위협 도달"); return; }
            if (Threat < MainSchemeMax) return;
            MainStageInfo stage = CurrentMainStage;
            Say($"메인 음모 위협 {Josa.Iga(Threat)} 임계치 {MainSchemeMax}에 도달했습니다.");
            // v3.16 — 시간 도약(40013): 완료되기 전에 승리 영역의 부가 음모로 위협 4를 옮길 수 있다.
            if (W71TemporalLeapInterrupt()) return;
            // v3.15 — 마고그 1B: 완료 대신 챔피언에 평점을 놓고 위협을 비운다.
            if (W66MagogMainSchemeInterrupt()) return;
            if (stage != null && stage.Lose)
            {
                ConfirmSchemeCompletion(MainScheme, "메인 음모 완성!");
                Lose("메인 음모의 임계치에 도달했습니다.");
                return;
            }
            AdvanceMainScheme();
        }

        public MainStageInfo CurrentMainStage
        {
            get
            {
                if (MainStages.Count == 0) return null;
                int i = Math.Max(0, Math.Min(MainStages.Count - 1, MainStageIndex));
                return MainStages[i];
            }
        }

        // MaxHandSize · HeroHandSize · TechUpgradeCount · IdentityName 은 Players.cs 의 PlayerState 로 이동했다.

        public int VillainAtk
        {
            get
            {
                int v = Villain.Def.Atk + Villain.TempAtk;
                foreach (Card a in Villain.Attachments)
                {
                    if (a.Def.Kind != CardType.Attachment) continue;
                    if (IsTextBlanked(a)) continue;   // 웨이브8 검수 — 본문 무효 장착물은 수치 보정도 없다
                    v += a.Def.Atk;   // 구간36 — 39006·39027 atk 데이터 1로 교정, 특례 제거
                }
                if (SideSchemes.Any(s => s.Def.Code == "02027" && !IsTextBlanked(s)) && HasTrait(Villain, "Goblin")) v += 1;
                v += Wave2VillainAtkBonus();     // v1.9.0 — 레드 스컬은 부가 음모 1개당 +1
                v += V192KangAtkBonus();         // v1.9.2 — 라마-투트
                v += GmwVillainAtkBonus();       // v2.7 — 파워 스톤 · 컬렉터 (A) +
                v += GmwAlarmBonus();            // v2.7 — 경보를 울려라
                v += Wave3EnemyAtkBonus();       // v2.8 약자를 솎아내다(19026)
                v += MtsVillainAtkBonus();       // v3.0 헬라
                v += HoodAtkBonus(Villain);      // v3.1 뒷골목 아지트
                v += SmVillainAtkBonus();        // v3.3 고양된 사기 · 팀워크
                v += W5FEnemyAtkBonus(Villain);  // v3.4 아르마딜로 중무장 돌격 · 루시아
                v += W64WeatherAtkMod(Villain);  // v3.13 뇌우 +1 · 눈보라 -1
                v += W63MinionAtkBonus(Villain); // 웨이브6 검수 — 숙련된 방어(33006) -1
                v += VillainTempAtkBonus;         // v3.13.3 — 태스크마스터 ★부스트(이번 활성화 한정)
                v += W6MansionAtkBonus(Villain);   // 웨이브6 검수 C — 안뜰(32129b) 각 캐릭터 공격 +1
                v += W72VillainAtkBonus();         // v3.16.1 — 저거너트 모멘텀 카운터
                v -= W74EnemyAtkPenalty(Villain);   // v3.16.3 — 찔린 상처(43012): 장착된 적 공격 -1
                v -= W81EnemyStatPenalty(Villain);   // Wave 8 — 동상(46002): 장착 수만큼 공격 -1
                v += W92AlertVillainBonus;           // v3.16.14 — 경계 수준 높음: 바트록 공격 +1
                v += W93VillainAtkBonus();           // v3.16.14 — 역공학 +X · 하늘의 지배자
                v += W97TechPacAtkBonus(Villain);    // Wave 9 — 테크 팩(53040) 다른 [[테크]] 장착마다 +1
                // v3.15 — 스파이럴의 검: 남은 검 카운터 1개당 공격 +1
                foreach (Card a in Villain.Attachments)
                    if (a.Def != null && a.Def.Code == "39018" && !IsTextBlanked(a)) v += a.Counters;
                return Math.Max(0, v);
            }
        }

        public int VillainScheme
        {
            get
            {
                int v = Villain.Def.Sch + GmwVillainSchemeBonus() + MtsVillainSchemeBonus() + SmVillainSchemeBonus() + VillainTempSchBonus;
                // v3.15.5 — 장착물의 인쇄 +N 암약 아이콘을 더한다(VillainAtk 가 장착의 atk 를 더하는 것과 같은 규칙).
                //  예: 01141 프로그램 송신기(+1 SCH)가 장착되어 있어도 울트론의 암약이 1 낮게 계산되던 버그.
                foreach (Card a in Villain.Attachments)
                {
                    if (a == null || a.Def == null) continue;
                    if (IsTextBlanked(a)) continue;   // 웨이브8 검수 — 본문 무효 장착물은 수치 보정도 없다
                    v += a.Def.Sch;   // 구간36 — 39006·39027 sch 데이터 1로 교정, 특례 제거
                }
                v -= W81EnemyStatPenalty(Villain);   // Wave 8 — 동상(46002): 장착 수만큼 암약 -1
                v += W92AlertVillainBonus;           // v3.16.14 — 경계 수준 높음: 바트록 암약 +1
                v += W93VillainSchBonus();           // v3.16.14 — 역공학 +X
                v += W102VillainSchBonus();          // Wave 10 — 아이언맨 [[테크]] 장착물마다 암약 +1(최대 +3)
                return Math.Max(0, v);
            }
        }

        public int VillainRetaliate
        {
            get
            {
                int v = IsTextBlanked(Villain) ? 0 : Villain.Def.Retaliate;   // 구간9 근사 — 인쇄 보복은 본문 무효면 없음
                foreach (Card a in Villain.Attachments)
                    if (!IsTextBlanked(a)) v += a.Def.Retaliate;   // 웨이브8 검수 — 본문 무효면 보복 보정 해제
                if (Villain.Attachments.Any(a => a.Def.Code == "04103" && !IsTextBlanked(a))) v += 1;   // 태스크마스터의 방패
                // v3.15.7 — 통증 억제 장치(04118)는 이제 데이터 retaliate 1 로 처리한다(아래 장착물 합산).
                v += Villain.Attachments.Count(a => a.Def.Code == "16097" && !IsTextBlanked(a));   // 구간15 E7 — 사본마다 보복 1, 본문 무효면 없음
                if (Villain.Attachments.Any(a => a.Def.Code == "27149" && !IsTextBlanked(a))) v += 1;   // 웨이브5 재검사 C — 운동 에너지 갑옷 보복 1
                if (Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "32149" && !IsTextBlanked(a))) v += 1;   // 웨이브6 검수 C — 자기 방울(32149) 보복 1
                v += MtsVillainRetaliateBonus();   // v3.0 타노스의 투구
                v += HoodVillainRetaliateBonus();  // v3.1 더 후드의 망토
                // 39028 독침 꼬리 보복 2도 데이터 retaliate로 위에서 이미 합산된다(이중 합산 금지).
                return v;
            }
        }

        /// <summary>히어로의 보복(블랙 팬서) — Players.cs 의 PlayerState.HeroRetaliate 로 이동했다.</summary>

        /// <summary>캐릭터 한 명의 보복 수치(빌런·하수인·동료 공통).</summary>
        public int RetaliateOf(Card c)
        {
            if (c == null) return 0;
            if (c == Villain) return VillainRetaliate + W113RetaliateBonus(c) + HoodRetaliateBonus(c) + W64WeatherRetaliate(c) + W6RetaliateBonus(c) + (W6MansionRetaliateAura ? 1 : 0) + W72RetaliateBonus(c) + W83RetaliateBonus(c) + W84RetaliateBonus(c) + W104RetaliateBonus(c) + W103RetaliateBonus(c) + W74RetaliateBonus(c);   // 구간41 E9 — 복수의 이름으로 빌런도 보복 1   // Wave 10 — 캡의 방패(56143) 보복 1   // Wave 10 — 비전의 망토(57048) 보복 1   // 웨이브6 검수 C — 카페테리아는 빌런도 포함   // 웨이브6 검수 B — 32062·32095 보복 1   // 24062 하수도 통로 · 24064 최고의 인재 / v3.13 허리케인
            // 웨이브2 재검사 — 본문이 무효인 카드(U.S. 에이전트 04014 등)의 보복 키워드는 없다.
            int v = IsTextBlanked(c) ? 0 : c.Def.Retaliate;
            if (W6MansionRetaliateAura) v += 1;   // 웨이브6 검수 C — 카페테리아(32127b) 각 캐릭터 보복 1
            // 구간33 E1 — 록슬라이드(33013) 보복 1은 한글 본문 키워드 파서로 Def.Retaliate=1이
            //   이미 잡히므로 코드 특례 +1을 또 더하면 보복 2가 된다(특례 삭제).
            foreach (Card a in c.Attachments) if (!IsTextBlanked(a)) v += a.Def.Retaliate;
            // 구간52 P7 — 운동 에너지 갑옷(27149)이 픽서에게 붙으면 픽서가 보복 1.
            if (c.Attachments.Any(a => a.Def != null && a.Def.Code == "27149" &&
                W97IsFixerRedirected(a) && !IsTextBlanked(a))) v += 1;
            v += W6RetaliateBonus(c);   // 웨이브6 검수 B — 32115 유닛 업그레이드 보복 1
            v += MtsRetaliateBonusFor(c);   // 웨이브4 재검사 — 비활성 코버스의 글레이브(21104) 보복 1
            v += HoodRetaliateBonus(c);   // v3.1 홀로 실드 · 하수도 통로 · 최고의 인재
            v += W64WeatherRetaliate(c);  // 웨이브6 검수 — 허리케인: 각 캐릭터 보복 1(하수인·동료 포함)
            v += W5FRetaliateBonus(c);    // v3.4 사이보그 기술
            v += W72RetaliateBonus(c) + W72CampaignRetaliateBonus(c);   // v3.16.1 기세 · 방어 준비 완료
            // v3.15.10 — 12027 옐로재킷: [[거인]] 히어로 형태인 동안 보복 1을 얻는다.
            // 구간12-12 — 「당신」은 Active가 아니라 앤트맨 플레이어다.
            PlayerState antMan = c.Def != null && c.Def.Code == "12027" ? V192AntManPlayer() : null;
            if (antMan != null && antMan.IsGiant && !IsTextBlanked(c)) v += 1;
            // 웨이브5 재검사 — 스노우가드(29023) 변화 카운터 3개: 보복 1.
            if (c.Def != null && c.Def.Code == "29023" && c.Counters == 3 && !IsTextBlanked(c)) v += 1;
            // v3.15.12 — C10: 맨드릴(24016) 보복 X — 플레이 영역의 혼란 상태 캐릭터 수.
            // 재검사 — 아군·적군 캐릭터 전부다(아이덴티티·동료·빌런·하수인).
            //  전에는 AllPlay(플레이어 카드만)라 혼란한 하수인·빌런·아이덴티티가 빠졌다.
            if (c.Def != null && c.Def.Code == "24016" && !IsTextBlanked(c))
            {
                v += Players.Count(p => p != null && !p.Defeated && p.Identity != null && p.Identity.Confused);
                v += AllPlay.Count(x => x != null && x.Def != null && x.Def.Kind == CardType.Ally && x.Confused);
                v += Enemies.Count(x => x != null && x.Confused);
            }
            v += W73RetaliateBonus(c);   // v3.16.2 — 공중 민첩성(아크엔젤) 이번 공격 보복 1
            v += W74RetaliateBonus(c);   // v3.16.3 — 복수의 이름으로(43030): 각 적 보복 1
            v += W83RetaliateBonus(c);   // v3.16.10 — 우누스(유전자 풀)·금속 날개
            v += W84RetaliateBonus(c);   // 나이트크롤러 검수 — 커트의 커틀러스(48004)
            v += W101RetaliateBonus(c);  // Wave 10 — 중장갑 형태·양날의 검(아이덴티티만)
            v += W102RetaliateBonus(c);  // Wave 10 — 지구 최강의 히어로들(56077) 키워드 공유분
            v += W104RetaliateBonus(c);  // Wave 10 — 비전의 망토(57048) 보복 1
            v += W103RetaliateBonus(c);  // Wave 10 — 캡의 방패(56143) 보복 1
            v += W111RetaliateBonus(c);  // Wave 11 — 로닌 보복 1
            v += W113RetaliateBonus(c);  // Wave 11 구간 C — 근육 덩어리(60167) 보복 1
            return v;
        }

        // HeroThw · HeroAtk · HeroDef_ · HeroRec · AllyLimit · AllyCount 는 Players.cs 의
        // PlayerState 로 이동했다(자기 플레이어 기준 계산 + Game 호환 프로퍼티).

        public IEnumerable<Card> Enemies
        {
            get
            {
                if (IsWreckingCrew || IsTowerDefense || IsSinisterSix || IsFourHorsemen)
                {
                    foreach (Card v in CrewVillains) yield return v;
                }
                else if (Villain != null && !W66MagogDefeated)
                {
                    // 웨이브7 확인 필요 3 — 본문 무효로 격파된 마고그는 승리 불가 문구 때문에
                    // 게임이 계속돼도 이미 격파된 적이라 대상 목록에서 뺀다.
                    yield return Villain;
                }
                foreach (Card m in Minions) yield return m;
            }
        }

        /// <summary>
        /// 하수인 한 명이 지금 경호를 가지는가 — 인쇄 경호와 동적 부여(장착·환경·메인/부가 음모·빌런 등)를
        /// 모두 모은 단일 판정. 규칙 판정(GuardMinionInPlay)과 화면 경호 마크가 같은 판정을 쓴다.
        /// 교전 상대·경호 무시(섀도우캣)는 여기 포함하지 않는다 — 마크는 하수인 자체의 경호 여부다.
        /// </summary>
        public bool MinionHasGuard(Card m)
        {
            if (m == null || m.Def == null || !Minions.Contains(m)) return false;
            if (W93IsSupportMinion(m)) return false;   // 지원대 하수인은 교전 전이라 경호가 작동하지 않는다
            if (W101LosesGuard(m)) return false;       // 사냥당함(56007) 장착 하수인은 경호 상실
            // 구간9 근사 — 인쇄된 경호는 본문이 무효면 사라진다(부여된 경호는 유지).
            return (m.Def.Guard && !IsTextBlanked(m))
                   || W5FGrantGuard(m)                 // 제닉스(30034): 인헤리터 하수인
                   || W66IceTeroidInPlay               // 아이스-테로이드 M(39059): 각 하수인
                   || m.Attachments.Any(a => a.Def != null && a.Def.Code == "04117" && !IsTextBlanked(a))   // 방어 프로그래밍 장착
                   || (!IsTextBlanked(m) && (m.Def.Code == "01101" || m.Def.Code == "01106b" || m.Def.Code == "01120"
                   || m.Def.Code == "01143" || m.Def.Code == "01182"))
                   || (W6SentinelGuardAura && HasTrait(m, "Sentinel"))   // 센티넬 공장·마스터 몰드의 계획
                   || W72HasGuard(m)                   // 도주 중 2B: 약탈자 하수인
                   || W83HasGuard(m)                   // 달의 푸른 지대·잔혹한 실험(45124) 장착
                   || W93HasGuard(m)                   // 썬더볼트 메인 음모
                   || W102HasGuard(m)                  // S.H.I.E.L.D. 순찰대·국토 안보·어벤져 키워드 공유
                   || W103MinionHasGuard(m)            // 디펜더스·단결 촉구
                   || W112HasGuard(m)                  // 퍼플맨: 조종 하수인
                   || W113MinionHasGuard(m)            // 최종 국면·경찰 저지선
                   || (HasTrait(m, "Acolyte") &&
                       SideSchemes.Any(s => s.Def != null && s.Def.Code == "32165" && !IsTextBlanked(s)));   // 아콜라이츠
        }

        /// <summary>
        /// 하수인 한 명이 지금 순찰(Patrol)을 가지는가 — 인쇄 키워드와 동적 부여(제닉스·아이스-테로이드 M·
        /// 게이트키퍼·퍼플맨 III·호위 차량·경찰 저지선·심비오트 환경)를 모두 모은 단일 판정.
        /// 규칙 판정(PatrolBlocksMainAgainstActive)과 화면 순찰 마크가 같은 판정을 쓴다.
        /// 교전 상대·순찰 무시(섀도우캣)는 여기 포함하지 않는다 — 마크는 하수인 자체의 순찰 여부다.
        /// </summary>
        public bool MinionHasPatrol(Card m)
        {
            if (m == null || m.Def == null || !Minions.Contains(m)) return false;
            return (m.Def.PatrolKeyword && !IsTextBlanked(m))
                   || W5FGrantPatrol(m)                 // 제닉스(30032): 인헤리터 하수인
                   || W66IceTeroidInPlay               // 아이스-테로이드 M(39059): 각 하수인
                   || W112HasPatrol(m)                 // 퍼플맨 III(60099): [[조종]] 하수인
                   || W113MinionHasPatrol(m)           // 호위 차량(60130)·경찰 저지선(60185)
                   || m.Attachments.Any(a => a.Def != null && a.Def.Code == "32044" && !IsTextBlanked(a))   // 게이트키퍼(본문 무효면 순찰 없음)
                   || (m.Def.Code == "27123" && SmSymbioteEnvironments().Count > 0);
        }

        public bool GuardMinionInPlay
        {
            get
            {
                // v3.9 — 섀도우캣(위상 상태)과 섀도우캣 동료(32002)는 경호를 무시한다.
                if (W6IgnoresGuard) return false;
                if (W73IgnoresGuardPatrol) return false;   // 구간40 E5 — 41010 사이오닉 훈련
                // 경호(Guard): "While this minion is engaged with you, you cannot attack the villain."
                // 다른 플레이어와 교전 중인 경호 하수인은 내 빌런 공격을 막지 않는다.
                return Minions.Any(m => (m.EngagedWith == null || m.EngagedWith == Active) && MinionHasGuard(m));
            }
        }

        // ────────────────────────────────────────────── 울트론 드론

        /// <summary>뒷면 드론 카드의 런타임 정의.</summary>
        public static CardDef MakeDroneDef()
        {
            return new CardDef
            {
                Code = "drone",
                Ko = "울트론 드론",
                En = "Ultron Drone",
                Kind = CardType.Minion,
                Set = "ultron",
                Faction = Faction.Encounter,
                Cost = -1,
                Atk = 1,
                Sch = 1,
                Hp = 1,
                Traits = "Drone.",
                // v1.8.4 — 이름·설명에 '(뒷면)' 표기를 남기지 않는다(사용자 요청).
                Text = "기본 암약 1, 기본 공격력 1, 기본 체력 1.",
                TextEn = "Base SCH 1, base ATK 1, base hit points 1."
            };
        }

        /// <summary>플레이 영역의 드론 하수인.</summary>
        public List<Card> Drones
        {
            get { return Minions.Where(m => m.Def.Code == "drone").ToList(); }
        }

        /// <summary>울트론 드론 환경 카드(플레이 영역).</summary>
        public Card UltronDronesEnv
        {
            // 구간3 재검수 — 환경은 셋업한 플레이어 영역에 있어 2인에서 다른 플레이어가
            // 활성일 때도 찾아야 한다(Play는 활성 플레이어 영역뿐).
            get { return AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "01140"); }
        }

        /// <summary>드론의 공격력·체력 보정(강화 드론 +1/+1, 울트론 III +1/+1).</summary>
        public int DroneBonus
        {
            get
            {
                int n = 0;
                Card env = UltronDronesEnv;
                if (env != null) n += env.Attachments.Count(a => a.Def.Code == "01142" && !IsTextBlanked(a));   // 구간3 재검수 — 본문 무효면 +1/+1 없음
                if (Villain != null && Villain.Def.Code == "01136" && !IsTextBlanked(Villain)) n += 1;   // 잔존 근사 11 — 본문 무효면 +1/+1 없음
                return n;
            }
        }

        /// <summary>
        /// v3.15.5 — 울트론 (III)의 "[[드론]] 하수인은 각각 공격력 +1, 체력 +1":
        /// 뒷면 드론(런타임 "drone")이 아닌 카드(01143 고급 울트론 드론 등 특성이 Drone 인 하수인)의 보정.
        /// 뒷면 드론은 위 <see cref="DroneBonus"/> · <see cref="RefreshDroneStats"/> 가 맡는다(이중 계산 방지).
        /// 카드 정의(CardDatabase)는 공유 객체라 직접 고치지 않고 계산할 때마다 더한다.
        /// </summary>
        public int DroneTraitBonus(Card m)
        {
            if (m == null || m.Def == null) return 0;
            if (m.Def.Code == "drone") return 0;
            if (Villain == null || Villain.Def.Code != "01136" || IsTextBlanked(Villain)) return 0;   // 잔존 근사 11
            return HasTrait(m, "Drone") ? 1 : 0;
        }

        /// <summary>PlayerCount 반영 전 인쇄 체력([per_hero] 포함).</summary>
        public int PrintedHp(CardDef d)
        {
            if (d == null) return 0;
            return d.Hp * (d.HpPerHero ? PlayerCount : 1);
        }

        /// <summary>플레이 영역의 모든 드론 수치를 현재 보정에 맞춘다.</summary>
        public void RefreshDroneStats()
        {
            int bonus = DroneBonus;
            var defeated = new List<Card>();
            foreach (Card d in Drones)
            {
                // 잔존 근사 11 — 유전자 강화(01163) +3은 MaxHp 게터 동적 보정이라
                // 기본값에는 넣지 않는다(넣으면 게터와 이중 계산).
                d.MaxHp = 1 + bonus;
                d.Def.Atk = 1 + bonus;
                d.Def.Hp = d.MaxHp;
                if (d.Damage >= d.MaxHp) defeated.Add(d);
            }
            // v3.15.5 — 특성이 [[드론]] 인 일반 하수인(01143 고급 울트론 드론)도 체력 +1 을 갖는다.
            foreach (Card m in Minions.Where(x => x != null && x.Def != null && x.Def.Code != "drone" && HasTrait(x, "Drone")).ToList())
            {
                // 잔존 근사 11 — 01163 +3은 게터 동적 보정이라 기본값에서 뺀다.
                int baseMax = PrintedHp(m.Def) + DroneTraitBonus(m);
                if (m.MaxHpBase != baseMax) m.MaxHp = baseMax;
                if (m.Damage >= m.MaxHp) defeated.Add(m);
            }
            // 보정이 사라져 남은 체력이 없어진 드론은 격파된다(피해를 잘라 살려 두지 않는다).
            foreach (Card d in defeated)
                if (!GameEnded && Minions.Contains(d)) DefeatMinion(d);
        }

        /// <summary>당신의 덱 맨 위 카드를 뒷면으로 교전 중인 드론 하수인으로 플레이에 놓는다.</summary>
        public Card PutDroneIntoPlay(string reason = null)
        {
            Card origin = null;
            if (Deck.Count > 0) { origin = Deck[0]; Deck.RemoveAt(0); }
            else if (Discard.Count > 0)
            {
                // v3.12.1 — 원작 FAQ(01150): 덱이 비었으면 버린 더미를 섞어 새 덱을 만든 뒤 그 맨 위를 쓰고,
                //   덱을 다시 섞였으므로 뒷면 조우 카드 1장을 받는다.
                foreach (Card c in Discard) { ResetCard(c); Deck.Add(c); c.Zone = Zone.Deck; }
                Discard.Clear();
                Shuffle(Deck);
                Say("덱이 비어 버린 카드 더미를 섞어 다시 만듭니다. (뒷면 조우 카드 1장)");
                Wave3GiveFacedownEncounter(Active, "덱 재순환");
                MtsAfterDeckReset(Active);
                if (Deck.Count > 0) { origin = Deck[0]; Deck.RemoveAt(0); }
            }
            if (origin == null) { Say("드론으로 놓을 카드가 없습니다."); return null; }
            origin.Owner = Active;   // 구간3 — 격파 시 소유주 버린 더미로 (덱 카드 Owner 미지정 보정)
            var d = new Card(MakeDroneDef()) { Uid = NextUid(), Zone = Zone.Play, MaxHp = 1, Origin = origin };
            ResetCard(d);
            d.Zone = Zone.Play;
            d.MaxHp = 1;
            d.EngagedWith = Active;   // v2.0 Phase 2 — 드론은 만든 플레이어와 교전한다
            Minions.Add(d);
            RefreshDroneStats();
            Say($"{(string.IsNullOrEmpty(reason) ? "" : reason + ": ")}덱 맨 위 카드를 뒷면 드론 하수인으로 놓습니다. (공격 {d.Def.Atk}/체력 {d.MaxHp})");
            Ui.Animate(AnimKind.Banner, null, "드론 등장!");
            Ui.Sound(SoundKind.Bad);
            // v1.8.7 — 드론도 '하수인이 플레이에 들어온' 것이므로 호크아이의 반응이 그대로 발동한다.
            OfferHawkeyeOnMinionEnter(d);
            // 큰 변경 1 — 매복(13017) 등 교전 반응은 EngagedWith 대입에서
            // 교전 훅이 이미 제시했다(드론과도 교전하게 된다).
            Ui.Refresh();
            return d;
        }

        // ────────────────────────────────────────── 셋업

        // v3.15.18 — 항목 C: 플레이어 셋업 능력(RRG Appendix II 16단계)은 멀리건(15단계) 뒤다.
        //   멀리건을 실제로 띄우는 경로는 UI(Menu.cs StartGameCore)뿐이라, 그쪽이
        //   deferPlayerSetupAbilities: true 로 NewGame 을 부르고 멀리건이 끝난 뒤
        //   ResolvePlayerSetupAbilities()를 직접 부른다. 기본값(false)인 경로(테스트·골든 런·
        //   봇 등 멀리건이 없는 경로)는 예전처럼 NewGame 안에서 해결하므로, 셋업 능력이
        //   아예 해결되지 않는 회귀가 생기지 않는다.
        private bool _deferPlayerSetupAbilities;
        private bool _playerSetupAbilitiesPending;

        /// <summary>플레이어 셋업 능력(16단계)이 아직 해결되지 않고 남아 있는가(연기된 셋업에서만 true).</summary>
        public bool PlayerSetupAbilitiesPending { get { return _playerSetupAbilitiesPending; } }

        public void NewGame()
        {
            NewGame(null);
        }

        /// <summary>
        /// v2.0 Phase 2 — 셋업의 PlayerCount 에 따라 1인/2인 셋업으로 나뉜다.
        /// PlayerCount 가 1(기본값)이면 예전 본문(NewGameSolo)을 **한 글자도 바꾸지 않고** 그대로 탄다.
        /// <paramref name="deferPlayerSetupAbilities"/> 가 true 면 플레이어 셋업 능력(16단계)을
        /// NewGame 안에서 해결하지 않고 남겨 둔다 — 호출 쪽이 멀리건(15단계)이 끝난 뒤
        /// <see cref="ResolvePlayerSetupAbilities"/>를 불러야 한다(Menu.cs StartGameCore).
        /// </summary>
        public void NewGame(GameSetup setup, bool deferPlayerSetupAbilities = false)
        {
            // 시나리오 전용 난이도(익스트림·스커미시/루키·히로익)는 해당 시나리오에서만 쓴다.
            if (setup != null)
                setup.Difficulty = DifficultyRules.Normalize(setup.ScenarioKey, setup.Difficulty);
            _deferPlayerSetupAbilities = deferPlayerSetupAbilities;
            _playerSetupAbilitiesPending = true;
            int want = setup != null ? setup.PlayerCount : 1;
            if (want < 1) want = 1;
            if (want > 2) want = 2;
            EnsurePlayerCount(want);
            if (want >= 2) { NewGameDuo(setup); return; }
            // 2인 → 1인으로 돌아올 때 남는 영웅 전용 덱(인보케이션)을 정리한다.
            foreach (PlayerState p in PlayersInPlayerOrder()) { p.InvocationDeck.Clear(); p.InvocationDiscard.Clear(); }
            NewGameSolo(setup);
        }

        /// <summary>
        /// 시빌 워 메인 음모 선택 적용 — MainStages를 사전 구성으로 채운 직후에 부른다.
        /// 선택이 없거나(빈 코드) 잘못된 진영·단계 코드면 사전 구성을 그대로 둔다.
        /// 전부 1단계 위협 7·위험 증가 1, 2단계 위협 9·위험 증가 1·패배 단계라 수치도 함께 맞춘다.
        /// </summary>
        private void ApplyCivilWarMainSchemeChoice()
        {
            if (Setup == null || Scenario == null || MainStages.Count < 2) return;
            string s1 = Setup.MainSchemeStage1 ?? "";
            string s2 = Setup.MainSchemeStage2 ?? "";
            if (s1.Length == 0 && s2.Length == 0) return;
            if (!CivilWarMainSchemes.IsValidChoice(Scenario.Key, s1, s2)) return;
            if (s1.Length > 0)
                MainStages[0] = new MainStageInfo { Code = s1, Threat = 7, Esc = 1, Lose = false };
            if (s2.Length > 0)
                MainStages[1] = new MainStageInfo { Code = s2, Threat = 9, Esc = 1, Lose = true };
        }

        private void NewGameSolo(GameSetup setup)
        {
            EnsurePlayers();
            Active.Defeated = false;
            Active.TurnDoneThisRound = false;
            Setup = setup ?? new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Scenario = CardDatabase.Scenario(Setup.ScenarioKey);
            HeroDeck = CardDatabase.HeroDeck(Setup.HeroKey);
            if (Scenario == null) throw new InvalidOperationException("시나리오를 찾을 수 없습니다: " + Setup.ScenarioKey);
            if (HeroDeck == null) throw new InvalidOperationException("영웅 덱을 찾을 수 없습니다: " + Setup.HeroKey);
            if (Progress != null)
            {
                bool scenarioOpen = Scenario.IsCampaign
                    ? Progress.IsCampaignScenarioOpen(Setup.HeroKey, Scenario)
                    : Progress.IsScenarioUnlocked(Setup.ScenarioKey);
                if (!scenarioOpen)
                    throw new InvalidOperationException(Scenario.IsCampaign
                        ? $"캠페인 {Scenario.CampaignOrder}번째 시나리오입니다: {Scenario.Ko} — 앞 시나리오를 먼저 클리어해야 합니다."
                        : $"아직 해금되지 않은 시나리오입니다: {Scenario.Ko} ({Progress.UnlockRequirementText(Setup.ScenarioKey)})");
                if (!Progress.IsHeroUnlocked(Setup.HeroKey))
                    throw new InvalidOperationException("아직 해금되지 않은 영웅입니다: " + HeroDeck.Ko);
            }
            // v3.17.21 (2026-12-31) — 듀오 캠페인을 시작만 하고 나갔거나 패배한 뒤(0단계) 남은
            // Duo 표시·듀오 영웅 쌍은 1인 캠페인 진행을 방해하지 않도록 먼저 지운다. 1단계 이상
            // 진행한 캠페인이면 그대로 둔다.
            if (Progress != null && Scenario.IsCampaign)
                Progress.ClearStaleDuoAttempt(Setup.HeroKey, Scenario.CampaignKey);
            // v3.16.40 — 캠페인 빌런 난이도는 처음 정한 값으로 고정(조우 덱·빌런 단계보다 먼저).
            ApplyCampaignVillainDifficultyLock();
            // v3.1 — 더 후드: 모듈러 세트 9종 중 7종을 골라 1종을 조우 덱에 넣는다(원작 1A 셋업).
            if (Scenario.Pack == "hood") HoodSelectModules();
            // v3.15 — 모조매니아: 모듈러 1~3세트를 고른다(조우 덱을 만들기 전).
            if (Scenario.Pack == "mojo") W66SelectModules();
            if (Scenario.Key == "thunderbolts") W93SelectModules();   // v3.16.14 — 썬더볼트 모듈러 1+인원 세트
            if (string.IsNullOrEmpty(Setup.ModuleKey)) Setup.ModuleKey = Scenario.Recommend;
            NormalizeReplacementModuleChoice();   // 결정 사안 13 — 예전 모듈러 선택을 교체 토글로
            ModuleInfo module = CardDatabase.Module(Setup.ModuleKey);
            // v3.15 — 모조매니아는 모듈러를 셋업이 직접 배치한다(일반 경로 제외).
            if (Scenario.Pack == "mojo" || Scenario.Key == "thunderbolts") module = null;

            HeroDef = CardDatabase.Get(HeroDeck.Hero);
            AlterDef = CardDatabase.Get(HeroDeck.Alter);
            SetupV192Identity();

            Deck.Clear(); Hand.Clear(); Discard.Clear(); Play.Clear();
            EncounterDeck.Clear(); EncounterDiscard.Clear();
            DealtEncounterCards.Clear();   // 봇 전 조합(2026-12-26) — 지난 판 배분 잔재 정리
            SideSchemes.Clear(); Minions.Clear(); SetAside.Clear();
            Collection.Clear(); VictoryDisplay.Clear();
            GmwInfiniteVillainHp = false; GmwLibraryFlipped = false;
            MainStages.Clear(); MainStages.AddRange(Scenario.Main);
            ApplyCivilWarMainSchemeChoice();   // 시빌 워 메인 음모 선택(없으면 사전 구성)
            MainStageIndex = 0;
            _kangStages.Clear(); KangRegionIndex = -1;
            if (Scenario.Setup == "kang") SetupKangStages();
            Villain = null; VillainStage = 0; BoostCard = null; BoostIcons = 0; BoostCards.Clear();
            Round = 1; Form = Form.AlterEgo; FormChangedThisRound = false;
            ScientistUsed = false; HeroAbilityUsed = false; FuturistUsed = false; ObjectUsed = false;
            V192PhaseUsed = false; V192RoundUsed = false;
            WspGirlUsed = false; W2SiblingsUsed = false;   // v3.13.8 새 라운드 1회 행동
            V192RoundAtk = 0; V192RoundThw = 0; V192RoundDef = 0;
            PlayingPayment = null;
            ResetV192TurnBonuses();
            AerialTemp = false; AerialRoundTemp = false; LeadFromTheFront = 0; HelicarrierBonus = 0; MainAccel = 0;
            TdAccel[0] = 0; TdAccel[1] = 0;
            GameEnded = false; PlayerWon = false; EndReason = "";
            _noEncounterNotified = false;
            LastVictory = null;
            Phase = Phase.Setup;

            Identity = new Card(HeroDef) { Uid = NextUid(), Zone = Zone.Play, MaxHp = HeroDef.Hp, GameRef = this };   // 구간22 재검수 C A5
            SyncIdentityDef();   // v3.13.4 — 게임은 일상 형태로 시작한다(Identity.Def = AlterDef, 특성도 일상 면)

            foreach (string code in DeckCodesForSetup())
            {
                Card c = NewCard(code);
                c.Zone = Zone.Deck;
                Deck.Add(c);
            }
            Shuffle(Deck);

            foreach (string code in CardDatabase.BuildEncounter(Scenario, module, HeroDeck, Setup.Difficulty, Setup.StandardII, Setup.ExpertII))
            {
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            AddExtraModuleCards();   // 결정 사안 4 — 호프·롱샷 개수 밖 추가
            Shuffle(EncounterDeck);

            // v3.15.3 — 익스퍼트 캠페인 모드: 1단계(첫 빌런) 시작 때 한 번만 묻고 캠페인 슬롯에 저장한다.
            EnsureCampaignExpertChoice();

            // v1.9.0 — 캠페인(레드 스컬의 부상): 덱에 추가된 캠페인 카드와 익스퍼트 의무 카드.
            SetupCampaignScenario();

            // 네메시스 조우 세트는 따로 빼 둔다 — '과거의 그림자'가 하수인·부가 음모를 공개하고 나머지를 섞는다.
            foreach (string code in CardDatabase.NemesisSet(Setup.HeroKey))
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                SetAside.Add(c);
            }

            List<string> stages = CurrentVillainStages();
            if (stages.Count == 0) throw new InvalidOperationException("빌런 단계가 없습니다: " + Scenario.Key);
            CrewVillains.Clear();
            CrewUnderVillains.Clear();
            CrewSchemes.Clear();
            ActiveCrewIndex = 0;
            if (Scenario.Setup != "wrecking_crew")
            {
                Villain = NewCard(stages[0]);
                Villain.Zone = Zone.Play;
                Villain.MaxHp = Villain.Def.Hp * PlayerCount;   // v2.0 Phase 2 — 빌런 체력 ×플레이어 수 (H1)
                if (Villain.Def.ToughOnEntry) Villain.Status |= Status.Tough;   // v3.3 베놈(강인함)
                VillainStage = 0;
            }
            if (HeroDef.Code == "09001a") SetupInvocationDeck();

            MainScheme = NewCard(MainStages[0].Code);
            MainScheme.Zone = Zone.Play;
            Threat = 0;

            Log.Clear();
            Say("═══ 마블 챔피언스 ═══");
            string diff = DifficultyRules.LabelKo(Scenario.Key, Setup.Difficulty);
            Say($"{HeroName} vs {Scenario.Ko} — {(module != null ? module.Ko : "")} ({diff})");
            if (Setup.CustomDeck != null && Setup.CustomDeck.Count > 0)
                Say($"커스텀 덱: '{Setup.CustomDeckName}' ({Setup.CustomDeck.Count}장)");
            if (Villain != null)
                Say($"{Villain.Name} HP {Villain.MaxHp} / 메인 음모 '{MainScheme.Name}' 임계치 {MainSchemeMax}");
            else
                Say($"렉킹 크루 / 메인 음모 '{MainScheme.Name}' 임계치 {MainSchemeMax}");
            // v3.15.18 — 항목 C: 피터 퀼·플래시 톰슨(Wave3HeroSetup)은 손에 카드를 넣는
            //   "Setup" 능력이라 ResolvePlayerSetupAbilities(16단계, 멀리건 뒤)로 옮겼다.
            //   아래 형태 셋업(스펙트럼·비전·발키리·SP//dr)은 플레이 영역에 놓는 카드라
            //   멀리건으로 버릴 수 없어 기존 위치를 유지한다.
            MtsHeroSetup(Active);     // v3.0 — 스펙트럼 에너지 형태 셋업
            Wave4HeroSetup(Active);   // v3.1 — 비전 밀도 형태 · 발키리 죽음의 빛 셋업
            W5FSetup(Active);         // v3.4 — SP//dr 비활성 슈트 셋업
            Phase = Phase.Player;

            RunScenarioSetup();
            if (GameEnded) return;
            // v3.15.17 — 항목 L: RRG Appendix II 14단계 "Draw Cards"는 시나리오 셋업(12·13단계)
            //   뒤다. 예전에는 셋업 전에 뽑아서, 덱에서 찾는 셋업(티찰라 예지·스티브 로저스 방패)이
            //   손패로 빠진 카드를 못 찾고 손패가 6장·7장으로 들쭉날쭉했다. 이제는 시나리오 셋업이
            //   끝난 뒤에 뽑고, 플레이어 셋업 능력(16단계)은 멀리건(15단계) 뒤에 해결하므로
            //   (연기 경로) 셋업으로 손에 넣은 카드를 멀리건으로 버릴 수 없다. 손패 크기는
            //   이 시점의 MaxHandSize로 잰다
            //   (v3.14.3 — '지금 형태의 손패 크기'만큼 뽑는다. 6장 하드코딩이면 일상 손패가 5장인
            //   영웅(오딘손·브루스 배너 등)이 한 장 더 뽑아 시작했다).
            W114StartingSetup(Active);   // Wave 11 구간 D — 시작(61034·61036·61037) 손패 뽑기 전
            int startHand = MaxHandSize;
            Say($"{AlterName}으로 시작합니다. 손패 {startHand}장을 뽑고 멀리건을 고르세요.");
            DrawRefill(startHand, true);   // 의무가 빠지면 그만큼 마저 뽑는다
            GmwResolveCollector1ExpertSetup();   // 구간2·3 검수 — 손패 뒤 익스퍼트 캠페인 지시
            SayStage("플레이어 단계");
        }

        /// <summary>이번 게임에 쓸 덱 구성 — 커스텀 덱이 있으면 그것, 없으면 추천 기본 덱.</summary>
        private List<string> DeckCodesForSetup()
        {
            if (Setup != null && Setup.CustomDeck != null && Setup.CustomDeck.Count > 0)
                return new List<string>(Setup.CustomDeck);
            return CardDatabase.DeckCards(HeroDeck.Deck);
        }

        /// <summary>시나리오별 준비 처리.</summary>
        private void RunScenarioSetup()
        {
            // GMW 익스퍼트 캠페인 셋업 순서(원작): 남은 체력 설정 → 유닛 1개로 인쇄 체력까지
            // 회복 선택이 먼저고, 그다음 시나리오/메인 음모·빌런 When Revealed 다.
            // 예전에는 GmwCampaignSetup 끝(시나리오 셋업 뒤)에서 불러, 콜렉터 (II) 공개
            // 효과(덱 맨 위 수집품/피해 3)가 먼저 뜨고 그 피해까지 회복으로 메꿀 수 있었다.
            GmwCampaignHealthCarry();
            if (GameEnded) return;

            // v2.0 Phase 4 — 시작 메인 음모(1B)의 '공개될 때' 중 "각 플레이어" 효과(2인).
            // 1인에서는 no-op 이므로 기존 셋업 동작은 그대로다.
            //   (울트론 01137b · NORAD 공격 01138a · 종말의 카운트다운 01139a 같은 카드가 여기에 걸린다.
            //    지금까지 울트론은 SetupUltron 이 따로 드론을 놓아 왔으므로 그쪽은 중복되지 않게 정리했다.)
            // 시나리오 구성 전수조사 구간1 — 클로·울트론은 1A 셋업(방어 네트워크 탐색 /
            // 드론 환경 배치)이 1B 공개보다 먼저다(RRG Appendix II 12a→12b). 여기서
            // 먼저 해결하면 1B 하수인 탐색이 방어 네트워크가 덱에 있는 상태에서 돌고,
            // 드론이 환경보다 먼저 놓인다. 두 시나리오는 각 Setup 안에서 1A 뒤에 부른다.
            if (Scenario.Key != "klaw" && Scenario.Key != "ultron")
                DuoEachPlayerMainSchemeRevealed(MainScheme);
            if (GameEnded) return;

            // 전문가 모드는 두 번째 단계 빌런으로 시작한다 — 그 단계의 공개 효과를 처리한다.
            if (DifficultyRules.IsExpertBase(Setup.Difficulty) && Scenario.Expert.Count > 0 && !IsWreckingCrew && !IsKang)
            {
                Say($"{Villain.Name}로 시작합니다 (전문가).");
                // 구간39 E8·E9 — 저거너트·시니스터·스트라이프는 메인 음모 1B 공개·
                // 시나리오 셋업 뒤에 1회만 공개 효과를 해결한다(RunW72ScenarioSetup).
                if (IsJuggernautScenario || IsSinisterScenario || IsStryfeScenario)
                    W72DeferExpertVillainReveal();
                else if (Scenario.Key == "taskmaster" || Scenario.Key == "red_skull" ||
                         Scenario.Key == "collector1" ||
                         Scenario.Key == "rhino" || Scenario.Key == "klaw" ||
                         Scenario.Key == "mutagen_formula")
                {
                    // 시나리오 구성 전수조사 구간1·2·3 — 전문가 시작 빌런의 '공개될 때'는
                    // 1A 셋업·1B 공개 뒤에 해결한다(RRG Appendix II 12a→12b→12c).
                    // 먼저 해결하면 태스크마스터 포로 동료·레드 스컬 부가 음모/잠자는 자가
                    // 조우 카드로 배분될 수 있고, 박물관 잠입은 수집품에 넣은 카드가
                    // 셋업의 Collection.Clear()에 지워져 어느 구역에도 없게 되며,
                    // 돌연변이 화학식은 고블린 노예가 덱에 남은 채 뒷면 조우 카드가
                    // 배분돼 뽑힐 수 있는 카드가 달라진다. 라이노 (II)·클로 (II) 탐색도
                    // 같은 순서로 미룬다.
                    W72DeferExpertVillainReveal();
                }
                else if (W92VillainIsBlackWidow)
                    W92DeferExpertVillainReveal();   // 구간49 E1 — 시작 위협 뒤에 공개 효과
                else if (IsSandmanScenario)
                {
                    // 시나리오 구성 전수조사 구간5 — 샌드맨 (II) '공개될 때'(밀려드는 모래)는
                    // 메인 음모 1A 셋업으로 도시의 거리가 놓인 뒤에 해결한다(RRG 셋업 순서:
                    // 1A Setup → 1B 공개 → 빌런 공개). 여기서 먼저 부르면 SmCityStreets가
                    // 아직 없어 효과가 사라졌다. SmSetupSandman이 배치 뒤 1회 해결한다.
                }
                else if (IsDarkBeastScenario)
                {
                    // 구간44 E5 — 다크 비스트 (II) 공개 효과는 환경 세트를 따로 뺀 뒤
                    // W83SetupDarkBeast가 1회만 해결한다. 여기서 먼저 부르면 풀이 비어
                    // 각 플레이어에게 뒷면 조우 카드를 주고, 셋업에서 또 줘서 2장이 된다.
                }
                else if (IsEbonyMaw || IsThanos)
                {
                    // 시나리오 구성 전수조사 구간4 — 에보니 모 (II)·타노스 (II)의
                    // '공개될 때'는 메인 음모 1B 공개(주문 배분·버린 더미 섞기 /
                    // 스톤·생크추어리) 뒤에 해결한다(RRG 셋업 순서: 1A Setup →
                    // 1B 공개 → 빌런 공개). SetupEbonyMaw·SetupThanos가 배치 뒤
                    // 1회 해결한다. 전에는 OnVillainRevealed가 MTS 공개 효과를
                    // 부르지 않아 전문가 시작 단계 효과가 아예 사라졌다.
                }
                else if (PlayerCount > 1)
                {
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        using (As(p)) OnVillainRevealed(Villain);
                    }
                }
                else OnVillainRevealed(Villain);
            }

            if (!string.IsNullOrEmpty(Scenario.Setup))
            {
                switch (Scenario.Setup)
                {
                    case "klaw":
                        SetupKlaw();
                        break;
                    case "ultron":
                        SetupUltron();
                        break;
                    case "risky_business":
                        SetupRiskyBusiness();
                        break;
                    case "mutagen_formula":
                        SetupMutagenFormula();
                        break;
                    case "wrecking_crew":
                        SetupWreckingCrew();
                        break;
                    // v1.9.0 — 레드 스컬의 부상 빌런 5종
                    case "crossbones":
                    case "absorbing_man":
                    case "taskmaster":
                    case "zola":
                    case "red_skull":
                        RunWave2Setup();
                        break;
                    // v1.9.2 — 과거와 미래의 캉
                    case "kang":
                        SetupKangScenario();
                        break;
                }
            }

            // 영웅별 셋업 — v2.0 Phase 2: 플레이어마다 자기 덱 기준으로 처리한다(1인은 그대로 1회).
            // v2.7 — 갤럭시의 수배자들 시나리오 5종 준비(환경·밀라노·수집품·파워 스톤·캠페인).
            RunGmwScenarioSetup();
            // v3.0 — 매드 타이탄의 그림자 시나리오 5종 준비(에보니 모·타워 디펜스·타노스·헬라·로키).
            RunMtsScenarioSetup();
            // 웨이브4 재검사 C — 인피니티 건틀렛 모듈러를 다른 시나리오에 넣어도
            //   셋업(건틀렛 장착·스톤 덱 분리)이 돼야 한다(타노스·로키는 위에서 이미 했다).
            if (Setup != null && Setup.ModuleKey == "infinity_gauntlet" && MtsGauntlet == null && Villain != null)
                MtsSetupInfinityGauntlet();
            // 시나리오 구성 전수조사 구간4 — 함선 지휘 모듈러를 GMW 밖 시나리오에
            // 넣어도 밀라노(16142, Permanent·Setup)는 첫 번째 플레이어 조종 아래
            // 플레이 영역에서 시작한다. 전에는 GMW 시나리오 셋업에서만 놓아
            // 다른 시나리오에서는 밀라노를 소진하는 선택지가 전부 사라졌다.
            // 조우 덱에 함선 지휘 카드가 실제로 있을 때만 놓는다(고정 모듈러
            // 시나리오에서 모듈 선택이 무시된 경우·박물관 탈출의 따로 빼 둔
            // 함선 지휘 세트는 제외 — 그쪽은 덱에 카드가 없다).
            if (GmwMilano == null && EncounterDeck.Any(c => c.Def != null &&
                    (c.Def.Code == "16143" || c.Def.Code == "16144" || c.Def.Code == "16145" ||
                     c.Def.Code == "16146" || c.Def.Code == "16147" || c.Def.Code == "16148")))
                GmwPlaceMilano("함선 지휘 셋업");
            // v3.1 — 더 후드 시나리오 준비(모듈러 따로 놓기 · 1B 반칙).
            RunHoodScenarioSetup();
            // v3.3 — 사악한 동기 시나리오 5종 준비(모래·종탑·환영·활성 카운터·글라이더).
            RunSmScenarioSetup();
            // v3.10 — 뮤턴트 제네시스 시나리오 5종 + 캠페인 준비.
            RunW6ScenarioSetup();
            // v3.15 — 모조매니아 시나리오 3종 준비(평점 경쟁 · 쇼 덱 · 장르의 수레바퀴).
            RunW66ScenarioSetup();
            // v3.16.1 — 넥스트 에볼루션 시나리오 5종 + 캠페인 준비.
            RunW72ScenarioSetup();
            RunW83ScenarioSetup();   // v3.16.10 — 에이지 오브 아포칼립스 시나리오 5종 + 캠페인
            RunW92ScenarioSetup();   // v3.16.14 — AoS 블랙 위도우·바트록 셋업
            RunW93ScenarioSetup();   // v3.16.14 — AoS M.O.D.O.K.·썬더볼츠 셋업
            RunW94ScenarioSetup();   // v3.16.14 — AoS 바론 제모 + 캠페인(이사회·증거)
            RunW99ScenarioSetup();   // Wave 9 코드 55 — 트릭스터 테이크오버 셋업
            RunW102ScenarioSetup();  // Wave 10 — 시빌 워 등록 찬성파 리더 셋업
            RunW103ScenarioSetup();  // Wave 10 — 시빌 워 저항군 리더 셋업
            RunW104ScenarioSetup();  // Wave 10 — 신서조이드 스맥다운 셋업
            RunW113ScenarioSetup();  // Wave 11 구간 C — 시나리오 6종·캠페인·모듈러 셋업(부하 빌런 선택이 먼저다)
            RunW112ScenarioSetup();  // Wave 11 — 부하 빌런 5종 셋업
            // v3.1 — 표준 II / 전문가 II 환경 카드(24049 계열)는 셋업에 플레이 영역에 놓는다.
            Wave4StandardIISetup();
            if (GameEnded) return;
            // v3.15.18 — 항목 C: 플레이어 셋업 능력(Appendix II 16단계)은 드로우(14)·멀리건(15) 뒤다.
            //   멀리건을 띄우는 UI 경로(Menu.cs StartGameCore)는 연기(defer)를 켜고 멀리건이 끝난 뒤
            //   ResolvePlayerSetupAbilities()를 직접 부른다. 연기하지 않은 경로(테스트·골든 런 등
            //   멀리건이 없는 경로)는 여기서 바로 해결해 셋업 능력이 남지 않게 한다.
            if (!_deferPlayerSetupAbilities) ResolvePlayerSetupAbilities();
            // v1.9.0 — 캠페인 체력 이월(익스퍼트). v2.0 P5 — 플레이어 루프 밖에서 한 번만 불러
            //   듀오에서도 플레이어마다 한 번씩 적용된다(1인은 예전과 같은 한 번).
            ApplyCampaignHealthCarry();
            Wave2PlaceRecordedDelayThreat();
            // v3.6 — 메인 음모의 시작 위협(인쇄 BaseThreat × 인원)을 놓는다.
            V36PlaceMainSchemeStartThreat();
            W72ResolveExpertVillainReveal();   // 구간39 E8·E9 — 시작 위협 뒤 전문가 빌런 공개 1회
            W92ResolveExpertVillainReveal();   // 구간49 E1 — 블랙 위도우 (II) 공개 위협이 시작 위협에 덮이지 않게
            // 웨이브5 검수 — 평판 5 노드 셋업 위협 1(시작 위협에 덮이지 않게 지연분 적용, 멱등).
            SmApplyPendingSetupThreat();
            W66ApplyPendingCampaignThreat();   // 모조매니아 기록 카드 위협(시작 위협 뒤)
            // 시나리오 구성 전수조사 구간13 — 미술관 강도 캠페인 진행 위협(시작 위협 뒤 적용, 멱등).
            W113ApplyPendingCampaignThreat();
            // 시나리오 구성 전수조사 구간4 — 로난 익스퍼트 캠페인 셋업 위협 +1(시작 위협 뒤, 멱등).
            GmwApplyPendingExpertThreat();
            // v3.15.10 — 캉의 도래 (1B) '공개될 때: 각 플레이어에게 조우 카드 1장' (1인 경로).
            V192KangRevealMainScheme1B();
        }

        /// <summary>
        /// 플레이어 셋업 능력(RRG Appendix II 16단계 "Resolve Player Setup Abilities" —
        /// 플레이어 카드의 "Setup" 능력). 드로우(14단계)·멀리건(15단계) 뒤에 해결한다.
        ///  · 연기 경로(deferPlayerSetupAbilities: true)에서는 Menu.cs StartGameCore가
        ///    솔로·2인 모두 멀리건이 끝난 뒤 이 메서드를 부른다 — 셋업으로 손에 넣은
        ///    카드(캡틴 방패·엘리먼트 건·유기 강철 등)를 멀리건으로 버릴 수 없다.
        ///  · 연기하지 않은 경로는 RunScenarioSetup 끝에서 바로 부른다(멀리건이 없는
        ///    테스트·골든 런에서 셋업 능력이 해결되지 않는 회귀 방지).
        ///  · 한 번만 해결된다 — 이미 해결됐거나 NewGame 전이면 아무것도 하지 않는다.
        ///    시나리오 셋업 중 게임이 끝났으면 해결하지 않고 대기 상태만 푼다.
        ///  · 찾는 셋업은 멀리건 뒤 덱·버린 더미를 본다. 찾을 카드가 이미 시작 손패에
        ///    뽑혀 있으면(방패·엘리먼트 건) 중복으로 만들지 않고 그대로 손에 둔다.
        /// </summary>
        public void ResolvePlayerSetupAbilities()
        {
            if (!_playerSetupAbilitiesPending) return;
            _playerSetupAbilitiesPending = false;
            if (GameEnded) return;
            W113ResolveDeferredCampaignSearch();   // 구간63 A5 — 멀리건 뒤 캠페인 환경 탐색
            if (GameEnded) return;
            foreach (PlayerState player in PlayersInPlayerOrder())
            {
                if (player.Defeated) continue;
                using (As(player))
                {
            // 피터 퀼·플래시 톰슨(Wave3HeroSetup) — 손에 카드를 넣는 셋업이라 여기로 옮겼다.
            //   엘리먼트 건이 시작 손패에 이미 뽑혀 있으면 Wave3HeroSetup이 덱·버린 더미에서
            //   못 찾고 새 카드를 만들어 중복되므로, 그 경우만 건너뛴다(플래시는 무관).
            bool quillGunInHand = AlterDef != null && AlterDef.Code == "17001b"
                && Hand.Any(c => c.Def != null && c.Def.Code == "17007");
            if (!quillGunInHand) Wave3HeroSetup(player);
            // 티찰라의 예지 — 셋업: [[블랙 팬서]] 업그레이드 1장을 찾아 손에 넣는다.
            if (AlterDef.Code == "01040b")
            {
                // 코어 재검사 — "Search your deck for a [[Black Panther]] upgrade"라
                // 어느 업그레이드를 가져올지 플레이어가 고른다(덱 맨 앞 자동 선택 아님).
                var bpUpgrades = Deck.Where(c => c.Def.Kind == CardType.Upgrade && HasTrait(c, "Black Panther")).ToList();
                Card found = bpUpgrades.Count > 0
                    ? PickSearchCandidate("예지 (셋업) — 가져올 [[블랙 팬서]] 업그레이드", bpUpgrades)
                    : null;
                if (found != null)
                {
                    Deck.Remove(found);
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Say($"예지(셋업): 덱에서 {Josa.Eul(found.Name)} 찾아 손에 넣습니다.");
                }
                Shuffle(Deck);
            }
            // 스티브 로저스의 셋업 — 덱과 버린 더미에서 캡틴 아메리카의 방패를 찾아 손에 넣는다.
            if (AlterDef.Code == "03001b")
            {
                Card shield = Deck.FirstOrDefault(c => c.Def.Code == "03009")
                              ?? Discard.FirstOrDefault(c => c.Def.Code == "03009");
                if (shield != null)
                {
                    Deck.Remove(shield);
                    Discard.Remove(shield);
                    ResetCard(shield);
                    shield.Zone = Zone.Hand;
                    EnterHand(Active, shield);
                    Say("셋업: 캡틴 아메리카의 방패를 찾아 손에 넣습니다.");
                }
                Shuffle(Deck);   // v3.15.18 — 03001b 셋업 탐색(RRG p.39): 찾지 못해도 섞는다
            }
            RecalcIdentity();
            W6HeroSetup(player);   // v3.9 — 콜로서스 유기 강철 찾기 · 섀도우캣 질량 형태 놓기
            W63HeroSetup(player);  // v3.12 — 피닉스 포스(억제 면 · 파워 카운터 4)
            W64HeroSetup(player);  // v3.13 — 스톰 날씨 덱 4장 · 셋업 1장
            W65HeroSetup(player);  // v3.14 — 로그 접촉 따로 빼 두기
            W71HeroSetup(player);  // v3.16 — 네이 선 서머스 병사 X (플레이어 부가 음모 탐색)
            W73HeroSetup(player);  // v3.16.2 — 사일록 [[사이 에너지]] 2장 · 엔젤 아크엔젤 면
            W74HeroSetup(player);  // v3.16.3 — X-23 발톱 · 연결 4장 따로 빼기 · 'Pool 성향 무한 데드풀들의 위기
            W81HeroSetup(player);  // Wave 8 — 아이스맨 동상 6장 따로 빼기
            W84HeroSetup(player);  // v3.16.11 — 신병 모집(49020) 연결 동료 따로 빼기
            W91HeroSetup(player);  // v3.16.14 — 닉 퓨리 슈트 형태 셋업(돌격 면)
            W95HeroSetup(player);  // Wave 9 — 구원(51036) 연결 카드 따로 빼기
            W105HeroSetup(player); // Wave 10 — 이온 신체 구조(58002)·카메오(58031) 셋업
            W106HeroSetup(player); // Wave 10 — 과업·선물 덱 셋업
            W111HeroSetup(player); // Wave 11 — 데어데블 [[감각]] 덱·타고난 반사신경 시작 카드
            W114HeroSetup(player); // Wave 11 구간 D — 앨리어스 탐정사무소(61002) 셋업
            W116HeroSetup(player); // Wave 11 구간 F — 닌자 덱 6장·이중 배신 연결 3장 따로 빼기
                }
            }
            W94ResolveEvidenceSetup();   // v3.16.14 — 캠페인 증거 셋업 능력(플레이어 루프 뒤)
        }

        /// <summary>울트론 시나리오 셋업 — 드론 환경을 놓고 1B 를 공개한다.</summary>
        private void SetupUltron()
        {
            Card env = NewCard("01140");
            env.Zone = Zone.Play;
            Play.Add(env);
            Say("울트론 드론 환경 카드를 플레이에 놓습니다.");

            // 시나리오 구성 전수조사 구간1 — 1B 공개는 1A 셋업(드론 환경 배치) 뒤다
            // (RRG Appendix II 12a→12b). 2인은 여기서 각 플레이어 몫을 놓고,
            // 1인은 예전과 같다.
            if (PlayerCount > 1)
                DuoEachPlayerMainSchemeRevealed(MainScheme);
            else
            {
                Say($"{MainScheme.Name} 공개: 각 플레이어는 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
                PutDroneIntoPlay(MainScheme.Name);
            }
            Ui.Refresh();
        }

        /// <summary>히어로 체력 보정(마크 V 아머 +6, 로켓 부츠 +1)을 반영한다.</summary>
        /// <summary>
        /// v3.13.4 — 아이덴티티 카드의 면(Identity.Def)을 지금 형태에 맞춘다.
        ///  · 일상 폼이면 AlterDef, 히어로 폼이면 HeroDef(3면 영웅은 지금 크기의 면).
        ///  · 목적: HasTrait(Identity, …) 가 형태에 따라 다른 특성([[어벤져]]·[[스파이]] 등)을 읽게 한다.
        ///    (예전에는 일상 폼에서도 HeroDef 의 특성이 그대로 읽혔다.)
        ///  · 모든 형태 변경은 PlayerState.Form 세터가 이미 맞추지만, 셋업처럼 Identity 카드를
        ///    HeroDef 로 새로 만드는 자리와, 히어로 카드 자체를 갈아 끼우는 자리(아이언하트 레벨 업)를
        ///    위해 이 헬퍼를 남겨 둔다 — RecalcIdentity 가 매번 한 번 더 맞춘다.
        /// </summary>
        public void SyncIdentityDef()
        {
            if (Identity == null) return;
            CardDef face = Form == Form.Hero ? HeroDef : AlterDef;
            if (face != null && !ReferenceEquals(Identity.Def, face)) Identity.Def = face;
        }

        /// <summary>
        /// 구간5B — 아이덴티티가 쓰러지려 할 때의 "쓰러지는 대신" 체인 공용 헬퍼.
        /// 피해 격파(DealDamage)와 최대 체력 감소 격파(RecalcIdentity)가 같은 순서로 쓴다.
        /// 호출 시 Active가 owner여야 한다(각 카드의 조건은 각 헬퍼가 본다).
        /// </summary>
        public bool TryIdentityDefeatReplacement(PlayerState owner)
        {
            // 2026-12-24 결정2 — 캡틴 아메리카의 헬멧(03008)과 Git Gud(44028)이
            //   둘 다 있으면 헬멧을 먼저 제시하고, 거절하면 그 뒤에 Git Gud을 제시한다.
            //   Git Gud이 없을 때 헬멧의 체인 내 위치는 종전 그대로 둔다(다른 카드와의
            //   우선순위는 건드리지 않는다).
            bool gitGudPresent = Players.Any(q => q != null && !q.Defeated &&
                q.Play.Any(c => c.Def != null && c.Def.Code == "44028" && !IsTextBlanked(c)));
            if (gitGudPresent && TryCaptainHelmet()) return true;
            if (W74TrySurviveDefeat()) return true;   // 데드풀 · Git Gud(44028) — 패배 대신 체력 1 · 일상
            if (W64TryIGotBetter()) return true;      // 이제 나았어(35006) — 적의 공격으로 패배할 때만
            if (W63TryRiseFromTheAshes()) return true;   // 잿더미에서의 부활(34006)
            if (W116TryResurrectionAltar()) return true; // 부활 제단(63010)
            if (Wave3DraxClingToLife()) return true;     // 죽기엔 너무 고집스러워(19011)
            if (!gitGudPresent && TryCaptainHelmet()) return true;   // 캡틴 아메리카의 헬멧(03008)
            if (W99IdentityDefeatIntercept(owner)) return true;   // 장난과 소동 강제 난입
            if (W105WhatAreYouIntercept(owner)) return true;      // "넌 뭐야?"(58011)
            return false;
        }

        private bool _checkingMaxHpDefeats;

        /// <summary>
        /// 잔존 근사 11 — 최대 체력이 줄어(장착물 이탈·본문 무효·음모 격파 등)
        /// 누적 피해가 유효 최대 체력 이상이 된 적 하나를 격파한다.
        /// 격파자는 플레이어로 친다(결정 2026-12-26, WithMaxHpDefeatCredit).
        /// </summary>
        public void CheckEnemyMaxHpDefeat(Card enemy)
        {
            if (GameEnded || enemy == null || enemy.NoHitPoints) return;
            if (enemy.MaxHp <= 0 || enemy.Damage < enemy.MaxHp) return;
            if (_checkingMaxHpDefeats) return;
            _checkingMaxHpDefeats = true;
            try
            {
                Say($"{enemy.Name}의 최대 체력이 줄어 격파됩니다. (피해 {enemy.Damage}/{enemy.MaxHp})");
                if (Minions.Contains(enemy))
                    WithMaxHpDefeatCredit(() => DefeatMinion(enemy));
                else if (IsTowerDefense && IsCrewVillain(enemy))
                    WithMaxHpDefeatCredit(() => TdVillainDefeated(enemy));
                else if (enemy == Villain && !GmwInfiniteVillainHp)
                    WithMaxHpDefeatCredit(() => VillainDefeated());
                else if (IsWreckingCrew && IsCrewVillain(enemy))
                    WithMaxHpDefeatCredit(() => CrewVillainDefeated(enemy));
                else if (IsSinisterSix && IsCrewVillain(enemy))
                    WithMaxHpDefeatCredit(() => SmSinisterSixDefeated(enemy));
                else if (IsFourHorsemen && IsCrewVillain(enemy))
                {
                    if (W83HorsemanProtected(enemy)) W83CapHorsemanDamage(enemy);
                    else WithMaxHpDefeatCredit(() => W83HorsemanDefeated(enemy));
                }
            }
            finally { _checkingMaxHpDefeats = false; }
        }

        /// <summary>플레이 영역의 모든 적에 대해 최대 체력 감소 격파를 검사한다.</summary>
        public void CheckEnemyMaxHpDefeats()
        {
            foreach (Card enemy in Enemies.ToList())
            {
                if (GameEnded) return;
                CheckEnemyMaxHpDefeat(enemy);
            }
        }

        /// <summary>
        /// 본문 무효로 최대 체력 보정이 꺼진 적만 골라 격파 검사한다.
        /// RecalcIdentity에서 불러도 피해로 이미 치명적인 적의 격파 순서·격파자를
        /// 앞당기지 않는다(무효인 체력 장착물·01127 음모가 있을 때만 본다).
        /// </summary>
        public void CheckBlankedMaxHpDefeats()
        {
            if (GameEnded || _checkingMaxHpDefeats) return;
            // 음모 상시 보정(54029·60174)이 무효가 된 경우도 재계산으로 반영한다.
            if (SideSchemes.Any(s => s != null && s.Def != null
                    && (s.Def.Code == "54029" || s.Def.Code == "60174") && IsTextBlanked(s)))
                W5FRefreshEnemyHp();
            foreach (Card enemy in Enemies.ToList())
            {
                if (GameEnded) return;
                if (enemy == null || enemy.MaxHp <= 0 || enemy.Damage < enemy.MaxHp) continue;
                bool blankedBonus = enemy.Attachments.Any(a => a != null && a.Def != null && !a.FaceDown
                    && IsTextBlanked(a)
                    && (a.Def.Hp > 0 || MaxHpBonusAttachmentCodes.Contains(a.Def.Code)));
                bool blankedKlawScheme = enemy.Def != null && enemy.Def.En == "Klaw"
                    && SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "01127" && IsTextBlanked(s));
                if (blankedBonus || blankedKlawScheme) CheckEnemyMaxHpDefeat(enemy);
            }
        }

        /// <summary>MaxHp 게터가 동적 보정으로 더하는 장착물 코드(잔존 근사 11 포함).</summary>
        internal static readonly HashSet<string> MaxHpBonusAttachmentCodes = new HashSet<string>
        {
            "42032", "22035", "45015", "45176", "62037", "45066",
            "45109", "45124", "45145", "47026",
            "07035", "21189b", "32096", "40105b", "01163", "27028",
            "32077", "32115", "32170", "04117", "04118", "04119",
            "56080", "57029", "39067", "55034a", "55034b",
            "24038", "24040", "29031", "32044", "27172"
        };

        public void RecalcIdentity()
        {
            // 2026-12-24 구간5 — 다른 플레이어 아이덴티티에 장착한 명예 어벤져(03025) 등의
            // 체력 +1이 그 플레이어 차례까지 미뤄지지 않도록 전 플레이어를 다시 계산한다.
            var fallen = new List<PlayerState>();
            if (Players == null || Players.Count <= 1)
            {
                if (RecalcIdentityHp()) fallen.Add(Active);
            }
            else
            {
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl == null || pl.Defeated) continue;
                    using (As(pl)) { if (RecalcIdentityHp()) fallen.Add(pl); }
                }
            }
            RefreshGrantedTraits();
            // 잔존 근사 11 — 본문 무효로 최대 체력 보정이 꺼져 누적 피해가
            // 유효 최대 체력 이상이 된 적은 그 자리에서 격파된다.
            CheckBlankedMaxHpDefeats();
            if (Minions.Any(m => m.Def != null && m.Def.Code == "29037")) W5FRefreshEnemyHp();   // 구간28 확정8 — 즈작스 동적 최대 체력
            RefreshEnvironmentTraits();     // v1.9.0 — 업소빙 맨의 환경 특성은 매번 다시 붙인다
            W71CheckEvaConstant();          // v3.16 — E.V.A.(40021)는 팬토멕스가 없으면 버린다
            foreach (PlayerState owner in fallen)
            {
                if (GameEnded) break;
                // 구간5B — 최대 체력 감소로 쓰러지는 경우도 "쓰러지는 대신" 카드들
                // (캡틴 아메리카의 헬멧 03008 등)을 피해 격파와 같은 순서로 제시한다.
                bool saved = false;
                if (owner != null) { using (As(owner)) saved = TryIdentityDefeatReplacement(owner); }
                else saved = TryIdentityDefeatReplacement(Active);
                if (saved) continue;
                // v2.0 Phase 2 — 2인에서는 그 플레이어만 탈락하고 나머지로 계속한다(3.8 D-2).
                string heroName = owner != null ? owner.HeroName : HeroName;
                if (owner != null && PlayerCount > 1) DefeatPlayer(owner, $"{heroName}의 최대 체력이 줄어 쓰러졌습니다.");
                else Lose($"{heroName}의 최대 체력이 줄어 쓰러졌습니다.");
            }
        }

        /// <summary>활성 플레이어 아이덴티티 최대 체력을 다시 계산한다. 최대 체력 감소로 쓰러졌으면 true.</summary>
        private bool RecalcIdentityHp()
        {
            if (Identity == null || HeroDef == null) return false;
            SyncIdentityDef();   // v3.13.4 — 형태에 맞는 면(특성)으로
            int hp = HeroDef.Hp;
            foreach (Card c in Play)
            {
                if (c.Def.Code == "01036" && !IsTextBlanked(c)) hp += 6;
                if (c.Def.Code == "01039" && !IsTextBlanked(c)) hp += 1;
                if ((c.Def.Code == "05023" || c.Def.Code == "36026") && !IsTextBlanked(c)) hp += 3;   // 인내력 (웨이브6 검수 — 본문 무효면 없음)
                // v1.9.0 — 캠페인 조건 업그레이드(영속) 체력 보정
                if (c.Def.Code == "04159a" || c.Def.Code == "04159b") hp += 2;
                // v3.3 — S.H.I.E.L.D. 기술 충격 흡수 슈트
                if (c.Def.Code == "27183a" && !IsTextBlanked(c)) hp += 2;
                if (c.Def.Code == "27183b" && !IsTextBlanked(c)) hp += 3;
                if (c.Def.Code == "27191" && !IsTextBlanked(c)) hp += 10;   // 웨이브5 재검사 D 심비오트 슈트
                if (c.Def.Code == "04160a" || c.Def.Code == "04160b") hp += 1;
                if (c.Def.Code == "04161a" || c.Def.Code == "04161b") hp += 3;
                if (c.Def.Code == "04162a" || c.Def.Code == "04162b") hp += 4;
                // v2.7 — 로켓 라쿤 사이버네틱 골격 (웨이브3 재검사 — 본문 무효 시 보정 없음)
                if (c.Def.Code == "16035" && !IsTextBlanked(c)) hp += 3;
                if (c.Def.Code == "46004" && !IsTextBlanked(c)) hp += 3;   // Wave 8 — 파워 벨트 체력 +3
                if (c.Def.Code == "54009" && !IsTextBlanked(c)) hp += 3;   // Wave 9 — 윈터 아머 체력 +3
            }
            hp += Wave1BHeroHpBonus();
            hp += Wave4HpBonus();   // v3.1 아라고른
            hp += W5FHeroHpBonus();   // v3.4 광자 블래스터 · 추진 제트
            hp += W64HeroHpBonus();   // v3.13 아다만티움 골격 +4
            hp += W74HeroHpBonus();   // v3.16.3 아다만티움 도금 · 최전선 전문가 · 인내력(43027)
            if (Identity.Attachments.Any(a => a.Def.Code == "03025" && !IsTextBlanked(a))) hp += 1; // 구간5 재검수
            hp += Identity.Attachments.Count(a => a.Def != null && a.Def.Code == "33035" && !IsTextBlanked(a));   // v3.12 명예 엑스맨 (구간5 재검수 본문 무효)
            hp += Identity.Attachments.Count(a => a.Def != null && a.Def.Code == "54033" && !IsTextBlanked(a));   // Wave 9 — 부국장 체력 +1
            hp += W101HeroHpBonus();        // Wave 10 — 공격 단련·방어 훈련 체력 +3
            hp += W105HeroHpBonus(Active);  // Wave 10 — 영웅적 단련(58021) 체력 +3
            hp += W106HeroHpBonus();        // Wave 10 — 선물 체력 +2/+1/+1
            hp += W115HeroHpBonus(Active);  // Wave 11 구간 E — 검은 띠(62037) 아이덴티티 체력 +1
            Identity.MaxHp = hp;
            // 구간22 재검수 C A5 — 유효 최대치는 게터 보정(22035·42032·인쇄 Hp 장착물,
            // 본문 무효면 0)까지 포함한 Identity.MaxHp다. 기본값 hp만으로 판정하면
            // 장착물 보정만큼 살아 있어야 할 아이덴티티가 쓰러지고 피해도 잘렸다.
            // (62037 아이덴티티 +1은 위 W115HeroHpBonus가 기본값에 넣어 게터와 이중이 아니다.)
            int effectiveMax = Identity.MaxHp;
            // v1.8.5 — 최대 체력이 줄어 누적 피해가 최대 체력 이상이 되면 즉시 패배한다(인내력 버리기 등).
            // (예전에는 Damage 를 MaxHp 로 잘라 놓기만 해서 체력 0인데도 살아 있었다.)
            bool defeated = Identity.Damage >= effectiveMax && !GameEnded;
            if (Identity.Damage > effectiveMax) Identity.Damage = effectiveMax;
            return defeated;
        }

        private void SetupKlaw()
        {
            // 1A 준비: 방어 네트워크를 찾아 공개
            Card net = TakeFromEncounter("01125");
            Shuffle(EncounterDeck);   // v3.15.18 — 01116a 셋업 탐색(RRG p.39)
            if (net != null) PutSideScheme(net, "지하 거래 준비");

            // 1B 공개: 하수인이 나올 때까지 버리고 그 하수인을 플레이에 놓는다.
            // 시나리오 구성 전수조사 구간1 — 1B 공개는 1A 셋업(방어 네트워크 탐색) 뒤다
            // (RRG Appendix II 12a→12b). 2인은 여기서 같은 효과를 처리한다
            // (예전에는 RunScenarioSetup 첫 줄에서 먼저 처리해 방어 네트워크가
            // 덱에 있는 상태에서 탐색이 돌았다).
            if (PlayerCount > 1)
                DuoEachPlayerMainSchemeRevealed(MainScheme);
            else
            {
                Say("지하 거래 (1B) 공개: 조우 덱에서 하수인을 찾을 때까지 버립니다.");
                SetupKlaw1BMinion();
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 지하 거래(01116b) 1B — 조우 덱에서 하수인 카드가 버려질 때까지 버리고,
        /// 그 하수인을 첫 번째 플레이어와 교전 상태로 플레이에 놓는다.
        /// 원작 문구가 "Put that minion into play engaged with the first player"(공개가 아님)이므로
        /// <b>쇄도·'공개될 때' 능력은 발동하지 않는다</b> — v3.13.1(01121 무기 상인 셋업 쇄도 오발동 수정).
        /// 회귀 테스트가 직접 부를 수 있도록 public.
        /// </summary>
        public void SetupKlaw1BMinion(bool forFirstPlayer = false)
        {
            int guard = 0;
            bool found = false;
            while (guard++ < 40 && EncounterDeck.Count > 0)
            {
                Card c = TopEncounter();
                if (c == null) break;
                if (c.Def.Kind == CardType.Minion)
                {
                    // 공개가 아니라 '놓기'다 — ResolveEncounter(공개 처리)가 아니라 PutMinion.
                    // v3.15.5 — 2A(01117a) 등 "첫 번째 플레이어와 교전" 문구는 forFirstPlayer 로 처리한다.
                    if (forFirstPlayer) PutMinionForFirstPlayer(c, false);   // 구간3 — put into play, 공개 아님
                    else PutMinion(c, false);   // v3.15.8 — 공개가 아니라 '놓기'다
                    found = true;
                    break;
                }
                ToEncounterDiscard(c);
                Say($"조우 덱에서 {Josa.Eul(c.Name)} 버립니다.");
            }
            // v3.15.21 (결정 7) — 하수인을 찾기 전에 조우 덱이 비면 '…가 버려질 때까지'
            // 효과는 그 자리에서 끝나고, 일반 규칙대로 버린 더미를 재섞어 가속 토큰 1개를
            // 놓는다(RRG Encounter Deck · 01192 대계획과 같은 처리). 셋업 중에도 적용한다.
            if (!found) ResetEncounterDeckIfEmpty();
        }

        /// <summary>조우 덱(없으면 버린 더미)에서 코드로 카드를 가져온다.</summary>
        public Card TakeFromEncounter(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            return null;
        }

        /// <summary>
        /// 카드가 필드(플레이 영역·하수인·부가 음모)를 벗어날 때 상태를 완전히 되돌린다.
        /// 소진·피해·카운터·상태이상·페이즈 보정·장착물이 다음 등장까지 남지 않게 한다.
        /// </summary>
        public void ResetCard(Card c)
        {
            if (c == null) return;
            // v3.12 — 정신 지배로 동료가 된 하수인은 필드를 떠날 때 원래 하수인 카드로 돌아간다.
            if (c.OriginalDef != null) { c.Def = c.OriginalDef; c.OriginalDef = null; }
            c.Exhausted = false;
            c.Damage = 0;
            c.Counters = 0;
            c.BombCounters = 0;   // 구간31 A5
            c.BlackoutSlots = 0; c.TicTacToeSlots = 0;   // 구간42 A1/A2
            c.StunCards = 0; c.ConfuseCards = 0; c.ToughCards = 0;   // 구간31 E2 — 침착 대기 카드도 정리
            c.Status = Status.None;
            c.ConfusedByWhiteQueen = false;   // 웨이브6 검수 A
            c.TempAtk = 0;
            c.TempThw = 0;
            c.TempDef = 0;
            W5FForgetPhaseTemp(c);   // 구간5 재검수 — 단계 보정 이중 차감 방지
            W63ForgetPsychicKicker(c);   // 구간33 E6 — 추가타 소비 대기 해제
            c.GrantedTraits.Clear();     // v1.8.9 — 효과로 얻은 특성도 필드를 떠나면 사라진다
            c.Host = null;               // v1.9.1 (원칙 4) — 장착/부착 관계도 필드를 떠나면 끊긴다
            c.EngagedWith = null;        // 정리 3단계 항목14 — 교전 상대도 필드를 떠나면 끊긴다(재등장 때 새 교전으로 반응)
            c.KangZoneTag = -1;          // 구간11 재검수 C — 시간대 귀속 기록도 필드를 떠나면 지운다
            c.FaceDown = false;          // 봇 검수(2026-12-15) — 뒷면으로 숨겼던 카드도 필드를 떠나면 앞면으로 돌아간다
            c.Attachments.Clear();
            if (c.MaxHp != c.Def.Hp && c.Def.Kind != CardType.Villain) c.MaxHp = c.Def.Hp;
            if (c.Def != null && (c.Def.Code == "02048" || c.Def.Code == "55035")) SyncTiedUpLocks();   // 구간4·구간54 E7 — 벗어나면 준비 잠금 해제
        }

        /// <summary>
        /// v1.8.9 — 플레이매트를 벗어난 카드가 하나라도 낡은 상태(카운터·상태이상·피해·소진·임시 버프·장착물)를
        /// 들고 있으면 초기화한다. 모든 버리기 경로가 ResetCard 를 부르도록 고쳐 두었지만,
        /// 새 카드/새 경로가 늘어나도 이 안전망이 화면에 남은 카운터를 보이지 않게 한다.
        /// (MainWindow.Refresh 와 단위 테스트가 직접 부른다.)
        /// </summary>
        public int NormalizeOffFieldCards()
        {
            int fixedCount = 0;
            foreach (List<Card> zone in new[] { Hand, Deck, Discard, EncounterDeck, EncounterDiscard, SetAside })
            {
                foreach (Card c in zone)
                {
                    if (!NeedsReset(c)) continue;
                    ResetCard(c);
                    fixedCount++;
                }
            }
            return fixedCount;
        }

        private static bool NeedsReset(Card c)
        {
            if (c == null) return false;
            return c.Exhausted || c.Damage != 0 || c.Counters != 0 || c.BlackoutSlots != 0 || c.TicTacToeSlots != 0 || c.Status != Status.None ||
                   c.TempAtk != 0 || c.TempThw != 0 || c.TempDef != 0 ||
                   c.GrantedTraits.Count > 0 || c.Attachments.Count > 0;
        }

        /// <summary>멀리건: RRG v1.8 Appendix II 15단계 — 버린 카드는 이때 덱에 섞지 않고
        /// 버린 더미로 간다("(Do not shuffle these discarded cards back into their decks at this time.)").
        /// 버린 더미는 덱이 비었을 때 DrawCard 가 섞어 새 덱을 만든다.</summary>
        public void Mulligan(IList<Card> toReplace)
        {
            if (toReplace == null || toReplace.Count == 0)
            {
                Say("멀리건 없이 시작합니다.");
                return;
            }
            foreach (Card c in toReplace.ToList())
            {
                Hand.Remove(c);
                ResetCard(c);
                c.Zone = Zone.Discard;
                Discard.Add(c);
                Say($"멀리건: {Josa.Eul(c.Name)} 버립니다");
            }
            DrawRefill(toReplace.Count, true);
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 덱 조작

        public Card NewCard(string code)
        {
            CardDef d = CardDatabase.Get(code);
            var c = new Card(d) { Uid = NextUid(), MaxHp = d.Hp, GameRef = this };   // 구간22 재검수 C A5
            c.Counters = PrintedCounters(code);
            return c;
        }

        /// <summary>
        /// 카드가 인쇄된 기본 카운터를 가지는가 — 값은 cards.json 의 `defaultCounters` 가 정한다.
        /// v1.8.9 — 근거를 데이터로 옮겼다.
        /// v2.5 — 남아 있던 옛 폴백 8장은 모두 데이터(`defaultCounters`)가 채워져 **도달하지 않는 죽은 코드**였다
        ///        (웹슈터 01008 · 야간 간호사 09019 · 아이언 피스트 09014 · 향상된 인식 03034 · 향상된 반사신경 05024
        ///        · 에너지 배리어 05017 · 향상된 체격 06034 · 호크아이 03012). 데이터만 본다.
        /// </summary>
        public static int PrintedCounters(string code)
        {
            if (!string.IsNullOrEmpty(code) && CardDatabase.All.TryGetValue(code, out CardDef d) && d.DefaultCounters > 0)
                return d.DefaultCounters;
            return 0;
        }

        /// <summary>이 카드의 카운터 이름(데이터 counterName, 없으면 빈 문자열).</summary>
        public static string PrintedCounterName(string code)
        {
            if (!string.IsNullOrEmpty(code) && CardDatabase.All.TryGetValue(code, out CardDef d)) return d.CounterName ?? "";
            return "";
        }

        /// <summary>
        /// 카드가 플레이 영역에 들어올 때 인쇄된 기본 카운터를 채운다.
        /// (버려졌다가 덱을 돌아 다시 플레이할 때도 카운터가 0이 아닌 기본값으로 돌아온다.)
        /// </summary>
        public void InitEntryCounters(Card c)
        {
            if (c == null) return;
            int n = PrintedCounters(c.Def.Code);
            if (n <= 0) return;
            // v2.0 Phase 2 — 인쇄가 [per_hero] 인 카운터는 플레이어 수를 곱한다(3.7 H12).
            if (IsPerHeroCounters(c.Def.Code)) n *= PlayerCount;
            // v3.8 — 광신(16110): '분노 카운터 1개, 플레이어당 1개 추가' = 1 + 플레이어 수.
            if (c.Def.Code == "16110") n += PlayerCount;
            c.Counters = n;
        }

        /// <summary>인쇄 카운터가 '플레이어당 N'([per_hero]) 인 카드.</summary>
        public static bool IsPerHeroCounters(string code)
        {
            return code == "04064";   // 크로스본즈의 기관총 — 탄약 [per_hero] 2
        }

        private string NextUid() { _uid++; return "c" + _uid; }

        public void Shuffle(List<Card> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                Card t = list[i]; list[i] = list[j]; list[j] = t;
            }
        }

        public void DrawToHand(int count, bool silent = false)
        {
            for (int i = 0; i < count; i++)
            {
                if (Hand.Count >= 20) break;
                Card c = DrawCard();
                if (c == null) break;
                if (!silent) Say($"{c.Name} 드로우");
            }
        }

        /// <summary>
        /// 웨이브2 결정 29·31 — 플레이어 덱이 비었으면 버린 더미를 섞어 새 덱을 만들고
        /// 뒷면 조우 카드 1장을 받는다(RRG PLAYER DECK). 덱이 모자란 효과 전반에 쓴다.
        /// </summary>
        public bool RefillPlayerDeckIfEmpty()
        {
            if (Deck.Count > 0) return true;
            // 2026-12-24 — 이벤트 카드는 효과 처리가 끝난 뒤 버려지는 판정이다.
            // 해결 중인 이벤트가 버린 더미에 먼저 들어가 있어도 재순환에 섞지 않고
            // 버린 더미에 남긴다(리펄서 블래스트 등 덱 맨 위 버리기 이벤트가
            // 자기 자신을 다시 버리는 일 방지). 같은 효과 안에서 재순환이 또
            // 일어나도 ResolvingEventCard가 살아 있어 계속 제외된다.
            Card resolving = ResolvingEventCard != null && Discard.Contains(ResolvingEventCard)
                ? ResolvingEventCard : null;
            if (Discard.Count - (resolving != null ? 1 : 0) <= 0) return false;
            foreach (Card c in Discard)
            {
                if (c == resolving) continue;
                ResetCard(c); Deck.Add(c); c.Zone = Zone.Deck;
            }
            Discard.Clear();
            if (resolving != null) Discard.Add(resolving);
            Shuffle(Deck);
            Say("덱이 비어 버린 카드 더미를 섞어 다시 만듭니다. (뒷면 조우 카드 1장)");
            Wave3GiveFacedownEncounter(Active, "덱 재순환");
            MtsAfterDeckReset(Active);
            return Deck.Count > 0;
        }

        /// <summary>
        /// 덱 맨 위 N장을 확인·탐색하려고 떼어 낸다.
        /// 전수조사 구간7 사용자 결정 — 덱 확인(look at top N)은 있는 것까지만 확인한다.
        /// 덱이 N장보다 적어도 재셔플해서 마저 확인하지 않는다(뽑기는 재셔플 후 계속,
        /// 버리기는 재셔플 후 중단, 확인은 있는 만큼만). 옛 2026-12-15 결정은 되돌린다.
        /// 다른 플레이어 덱을 볼 때는 As(owner) 안에서 불러야 한다.
        /// </summary>
        public List<Card> TakeTopPlayerCards(int count)
        {
            var taken = new List<Card>();
            while (taken.Count < count && Deck.Count > 0)
            {
                Card c = Deck[0];
                Deck.RemoveAt(0);
                taken.Add(c);
            }
            return taken;
        }

        /// <summary>
        /// 조우 덱 맨 위 N장을 확인하려고 떼어 낸다. 플레이어 덱 확인과 같은 판정으로
        /// 있는 것까지만 확인하고 재셔플해서 마저 확인하지 않는다.
        /// </summary>
        public List<Card> TakeTopEncounterCards(int count)
        {
            var taken = new List<Card>();
            while (taken.Count < count && EncounterDeck.Count > 0)
            {
                Card c = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                taken.Add(c);
            }
            return taken;
        }

        /// <summary>
        /// 잔존 근사 17 — 손 진입 공용 진입점. 손으로 옮기는 모든 경로는
        /// Hand.Add 직접 호출 대신 여기를 탄다(드로우·탐색·되돌리기·셋업 등).
        /// "손에 들어온 뒤" 반응(겁에 질린 난민 45178·캠페인 동료 45172~45175·
        /// 속아 넘어감 38027·잠입/변신자의 기습 32082/32083)은 OnCardEnteredHand가 맡는다.
        /// 탈출한 뮤턴트(45137)는 장착물이라 손 진입 반응이 없다(감사 묶음 오류).
        /// trigger=false는 롤백·스냅샷 복원 전용이다(실제 진입이 아니므로 반응 없음).
        /// 잔존 근사 19 — 플레이 중인 동료가 손으로 들어오려 하면 플레이 이탈이라
        /// 초인 유괴(50081) 강제 난입이 먼저 끼워 넣고 손 진입은 일어나지 않는다.
        /// 이미 손에 있으면 아무 일도 하지 않는다(기존 Contains 가드 사이트와 동일).
        /// </summary>
        public bool EnterHand(PlayerState owner, Card card, bool trigger = true)
        {
            if (owner == null || card == null) return false;
            if (owner.Hand.Contains(card)) return false;
            if (trigger && card.Def != null && card.Def.Kind == CardType.Ally &&
                AllPlay.Contains(card) && W92TryAbductAlly(card))
                return false;
            card.Zone = Zone.Hand;
            owner.Hand.Add(card);
            if (trigger) OnCardEnteredHand(owner, card);
            return true;
        }

        /// <summary>잔존 근사 17 — "손에 들어온 뒤" 반응 공용 훅.</summary>
        public void OnCardEnteredHand(PlayerState owner, Card card)
        {
            if (GameEnded || owner == null || card == null || card.Def == null) return;
            if (!owner.Hand.Contains(card)) return;
            string code = card.Def.Code;
            if (code == "38027") { using (As(owner)) W65MisledEnteredHand(card); }
            else if (code == "32082" || code == "32083") W6FlushShapeshifterHandTriggers();
            else W83AfterCardEntersHand(owner, card);   // 45178·45172~45175, 그 외 무동작
        }

        public Card DrawCard()
        {
            if (Deck.Count == 0)
            {
                if (Discard.Count == 0) return null;
                foreach (Card c in Discard) { ResetCard(c); Deck.Add(c); c.Zone = Zone.Deck; }
                Discard.Clear();
                Shuffle(Deck);
                // v3.13.3 — 원작 RRG: 플레이어 덱이 비면 즉시 버린 더미를 섞어 새 덱을 만들고
                //  그 플레이어 앞에 뒷면 조우 카드 1장을 놓는다(공개 아님).
                Say("덱이 비어 버린 카드 더미를 섞어 다시 만듭니다. (뒷면 조우 카드 1장)");
                Wave3GiveFacedownEncounter(Active, "덱 재순환");
                MtsAfterDeckReset(Active);
            }
            Card card = Deck[0];
            Deck.RemoveAt(0);
            // 거울의 미로 강제 난입 — 덱에서 조우 카드를 뽑으면 대신 뒷면 조우 카드로 받고 1장 뽑는다.
            if (SmMazeOfMirrorsInterrupt(card, false)) return DrawCard();
            // v3.11 — 익스퍼트 캠페인 의무(expcamp)는 플레이어 덱에 넣어 두고, 뽑으면 손이 아니라
            //  플레이 영역에 놓는다(원작: "put that card into play … do not draw a card to replace").
            if (card.Def != null && card.Def.Kind == CardType.Obligation && card.Def.Set == "expcamp")
            {
                card.Zone = Zone.Play;
                Play.Add(card);
                Say($"익스퍼트 캠페인 의무 {Josa.QEul(card.Name)} 플레이 영역에 놓습니다.");
                Ui.Sound(SoundKind.Bad);
                return card;
            }
            Ui.Sound(SoundKind.Draw);
            EnterHand(Active, card);   // 잔존 근사 17 — 손 진입 반응 공용 훅
            return card;
        }

        /// <summary>손패 보충용 드로우 — 의무가 플레이 영역으로 빠지면 그만큼 마저 뽑아
        /// count장이 손에 들어갈 때까지 뽑는다(시작 손패·멀리건). 셋업으로 이미 손에
        /// 있는 카드는 세지 않는다.</summary>
        public void DrawRefill(int count, bool silent = false)
        {
            int drawn = 0;
            for (int guard = 0; drawn < count && guard < 100; guard++)
            {
                int handBefore = Hand.Count;
                int deckBefore = Deck.Count + Discard.Count;
                DrawToHand(1, silent);
                if (Hand.Count > handBefore) drawn++;
                else if (Deck.Count + Discard.Count >= deckBefore) return;
            }
        }

        public void DrawToMaxHand(bool silent = false)
        {
            // RRG v1.8 의무: 플레이어 덱에서 의무를 뽑으면 플레이 영역에 놓고
            // 대체 카드를 뽑지 않지만, 손패 크기까지 보충하는 중이면 그만큼 마저 뽑는다.
            // (졸라의 알고리즘 등 익스퍼트 캠페인 의무 — 플레이어 덱이 원작이다.)
            for (int guard = 0; guard < 100; guard++)
            {
                // v3.4 — 월드마인드와의 연결(28007)은 손패 크기에 포함되지 않는다.
                int counted = Hand.Count - Hand.Count(c => c.Def.Code == "28007");
                if (counted >= MaxHandSize) return;
                int before = Deck.Count + Discard.Count;
                DrawToHand(1, silent);
                if (Deck.Count + Discard.Count >= before) return;   // 덱·버린 더미 소진
            }
        }

        /// <summary>
        /// 봇 검수(2026-12-15) — 카드를 모든 구역 목록에서 뺀다. 목적지 라우팅
        /// (버린 더미·수집품·승리 영역 등)이 새 목록에 넣기 전에 불러, 옛 구역
        /// (손패·하수인·부가 음모·호스트 장착물·끼워진 목록 등)에 같은 인스턴스가
        /// 남아 복제되는 단발 라우팅 누락을 공용으로 막는다. 추적용 참조 목록
        /// (BoostCards 등)은 구역이 아니라 건드리지 않는다.
        /// </summary>
        public void RemoveCardFromAllZones(Card c)
        {
            if (c == null) return;
            // 구간26 검수 A2 — 종탑을 지켜라(27079)가 이 경로로 플레이를 떠나도
            // 본문 무효 해제 시 종탑 상시 뒤집힘을 재검사한다.
            bool bellGuardLeaving = c.Def != null && c.Def.Code == "27079" && SideSchemes.Contains(c);
            EncounterDeck.Remove(c);
            EncounterDiscard.Remove(c);
            SideSchemes.Remove(c);
            Minions.Remove(c);
            SetAside.Remove(c);
            Collection.Remove(c);
            VictoryDisplay.Remove(c);
            RemovedFromGame.Remove(c);
            CrewVillains.Remove(c);
            CrewSchemes.Remove(c);
            SmMains.Remove(c);
            TdSchemes.Remove(c);
            _sideSchemeDeck.Remove(c);
            _sideSchemeDiscard.Remove(c);
            _experimentalWeapons.Remove(c);
            MtsStoneDeck.Remove(c);
            MtsStoneDiscard.Remove(c);
            MtsLokiSetAside.Remove(c);
            W101UnderSkrullBusiness.Remove(c);
            W102SetAsidePlayerCards.Remove(c);
            W102NegativeZonePrisoners.Remove(c);
            W103SetAsidePlayerCards.Remove(c);
            W104SetAsidePlayerCards.Remove(c);
            W92SetAsideCaptives.Remove(c);
            W93HoldingDeck.Remove(c);
            W93SetAsideAdaptoidEnvs.Remove(c);
            W93SetAsideThunderbolts.Remove(c);
            W99SetAsideGazes.Remove(c);
            W113SetAsideSchemes.Remove(c);
            // 봇 전 조합(2026-12-26) — 전용 보관소에 남은 잔재가 같은 인스턴스를
            // 두 구역에 남기던 것(크루 비활성 덱·쇼 덱·감각 덱·지연 부스트 등)을
            // 공용 제거에서 전부 걷어낸다. 새 보관소를 만들면 여기도 추가할 것.
            foreach (var kv in _crewDecks) kv.Value.Remove(c);
            foreach (var kv in _crewDiscards) kv.Value.Remove(c);
            W66ShowDeck.Remove(c);
            CrewUnderVillains.Remove(c);
            W83MissionAllies.Remove(c);
            W83MissionMinions.Remove(c);
            Wave4BPhaseEndDiscard.Remove(c);
            DealtEncounterCards.Remove(c);
            foreach (var entry in _pendingAttackBoosts) entry.PreDealt.Remove(c);
            if (_preDealtBoostCards != null) _preDealtBoostCards.Remove(c);
            foreach (var kv in _w111SenseDecks) kv.Value.Remove(c);
            foreach (var kv in _w106LaborDecks) kv.Value.Remove(c);
            foreach (var kv in _w106GiftDecks) kv.Value.Remove(c);
            foreach (var kv in _w116NinjaDecks) kv.Value.Remove(c);
            foreach (var kv in _w111EchoTucked) kv.Value.Remove(c);
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                p.Deck.Remove(c);
                p.Hand.Remove(c);
                p.Discard.Remove(c);
                p.Play.Remove(c);
                p.InvocationDeck.Remove(c);
                p.InvocationDiscard.Remove(c);
                p.FacedownEncounters.Remove(c);
                p.W64WeatherDeck.Remove(c);
                p.SmIdentityBoosts.Remove(c);
                List<Card> tucked;
                if (W96Tucked.TryGetValue(p, out tucked)) tucked.Remove(c);
                if (_w111EchoTucked.TryGetValue(p, out tucked)) tucked.Remove(c);
            }
            foreach (var kv in W96ObligationTucked) kv.Value.Remove(c);
            // 호스트 장착물·뒷면 부스트 보관소 — Host 포인터가 어긋난 별칭(켈리·썬더볼츠
            // 지원대 하수인 등)까지 훑어 뺀다.
            var hosts = new List<Card>();
            if (Villain != null) hosts.Add(Villain);
            if (MainScheme != null) hosts.Add(MainScheme);
            hosts.AddRange(CrewVillains);
            hosts.AddRange(CrewSchemes);
            hosts.AddRange(SideSchemes);
            hosts.AddRange(Minions);
            hosts.AddRange(SmMains);
            hosts.AddRange(TdSchemes);
            foreach (PlayerState p in Players)
                if (p != null && p.Identity != null) hosts.Add(p.Identity);
            hosts.AddRange(AllPlay);
            if (c.Host != null) hosts.Add(c.Host);
            foreach (Card h in hosts)
            {
                if (h == null || h == c) continue;
                h.Attachments.Remove(c);
                h.FacedownBoosts.Remove(c);
            }
            c.Host = null;
            if (bellGuardLeaving) SmBellTowerConstantFlip();
        }

        /// <summary>
        /// 봇 검수(2026-12-15) — 호스트가 플레이를 떠날 때 그 부착물을 전부 버린다.
        /// ResetCard가 Attachments를 비워 버리므로, 호스트를 초기화하기 전에 불러야
        /// 부착 카드(정신 지배·동료 장착물 등)가 증발하지 않는다.
        /// </summary>
        public void DiscardAttachmentsOf(Card host, string reason = null)
        {
            if (host == null) return;
            foreach (Card a in host.Attachments.ToList())
            {
                host.Attachments.Remove(a);
                a.Host = null;
                a.FaceDown = false;
                // 강화 봇 구간 C — 동상(46002)은 영속이라 DiscardFromPlay가 거부하는데,
                // 호스트에서 이미 떼어 낸 뒤라 그대로 두면 어느 구역에도 남지 않는다.
                // 강제 반응대로 따로 빼 둔다(적이 플레이를 떠난 경우).
                if (a.Def != null && a.Def.Code == "46002")
                {
                    ResetCard(a);
                    a.Zone = Zone.SetAside;
                    if (!SetAside.Contains(a)) SetAside.Add(a);
                    Say($"동상: {Josa.Iga(host.Name)} 플레이 영역을 떠나 동상 1장을 따로 빼 둡니다.");
                    continue;
                }
                if (a.Def != null && a.Def.Faction == Faction.Encounter && !IsCampaignAllyCard(a.Def))
                    ToEncounterDiscard(a);
                else
                    DiscardFromPlay(a, reason);
                // 영속·버리기 금지 등으로 라우팅이 거부되면 호스트를 떠난 부착물이
                // 고아가 된다 — 호스트가 떠난 이상 붙어 있을 수 없으므로 소유자/조우
                // 버린 더미로 직접 보낸다.
                if (a.Zone == Zone.Play && a.Host == null && !AllPlay.Contains(a) &&
                    !EncounterDiscard.Contains(a) && !Players.Any(p => p.Discard.Contains(a)))
                {
                    // 구간15 근사 — 고아 안전망도 컬렉터 수집품을 우회하지 않는다.
                    if (GmwTryCollect(a)) continue;
                    ResetCard(a);
                    a.FaceDown = false;
                    if (a.Def != null && a.Def.Faction == Faction.Encounter && !IsCampaignAllyCard(a.Def))
                    {
                        a.Zone = Zone.EncounterDiscard;
                        EncounterDiscard.Add(a);
                    }
                    else
                    {
                        PlayerState aOwner = a.Owner != null && Players.Contains(a.Owner) ? a.Owner : Active;
                        a.Zone = Zone.Discard;
                        if (aOwner != null && !aOwner.Discard.Contains(a)) aOwner.Discard.Add(a);
                    }
                }
            }
            host.Attachments.Clear();
        }

        public void DiscardFromHand(Card c, string reason = null)
        {
            if (c == null) return;
            Hand.Remove(c);
            W6ForgetShapeshifterHand(c);   // 구간31 A2 — 다시 손에 들어오면 강제 반응 재발동
            // 웨이브4 확인 필요 12 — 조캐스타(26013)·블랙 팬서(23012)에게 장착된 이벤트를
            // 손에 있는 것처럼 플레이해 버리는 경우: 장착을 떼고 버린 더미로 보낸다.
            if (c.Host != null && c.Host.Def != null &&
                (c.Host.Def.Code == "26013" || c.Host.Def.Code == "23012" || c.Host.Def.Code == "27007"))
            {
                c.Host.Attachments.Remove(c);
                c.Host = null;
            }
            DiscardAttachmentsOf(c, reason);
            RemoveCardFromAllZones(c);   // 봇 검수 — 옛 구역 잔재 제거(복제 방지)
            ResetCard(c);            // v1.8.9 — 손을 떠나는 카드도 초기 상태로
            c.FaceDown = false;
            c.Zone = Zone.Discard;
            Discard.Add(c);
            // 효과로 손패에서 버려진 카드는 화면에 알려 준다(v1.8.3, item 21).
            if (reason != null)
                Ui.Notify("버린 카드", $"{Josa.Eul(c.Name)} 버렸습니다. ({reason})", c.Def.Code);
        }

        public void DiscardFromPlay(Card c, string reason = null)
        {
            if (GmwPowerStoneLockedToRonan(c))
            {
                Say("우월한 전술: 파워 스톤은 고발자 로난에게서 떼어낼 수 없습니다.");
                Ui.Refresh();
                return;
            }
            // Wave 11 중앙 검수 — 도주 실패(60206b) 전문가: 첫 라운드에는 장착물을 버릴 수 없다.
            if (c != null && c.Def != null && c.Def.Kind == CardType.Attachment && Round == 1 && W113Expert &&
                W113EnvInPlay("60206b") is Card getaway && !IsTextBlanked(getaway))
            {
                Say("도주 실패: 전문가 모드 첫 라운드에는 장착물을 플레이 영역에서 버릴 수 없습니다.");
                Ui.Refresh();
                return;
            }
            // Wave 11 중앙 검수 — 감각 업그레이드는 어떤 경로로 떠나든 감각 덱 맨 아래로 간다
            //   (맷 머독 강제 난입). 플레이 중(장착 포함)일 때만.
            if (c != null && W111IsSense(c) && (c.Zone == Zone.Play || c.Host != null))
            {
                W111SenseLeavesPlay(c, reason ?? "감각 업그레이드 이탈");
                Ui.Refresh();
                return;
            }
            if (W106TryDiscardLabor(c)) { Ui.Refresh(); return; }   // Wave 10 — 과업 이탈 시 과업 덱 맨 아래(FAQ)
            W95BeforeDiscardFromPlay(c);   // Wave 9 — 구원(51036) 이탈 시 하수인 복귀
            W63BeforeDiscardFromPlay(c);   // 구간33 A2 — 정신 지배(34009) 이탈 시 하수인 복귀
            W63AfterAllyLeavesPlay(c);   // v3.12 사이클롭스(동료) — 피닉스 포스 파워 카운터 -2
            // v3.14.1 — 38011 카르마가 플레이를 떠나면 조종한 동료를 하수인으로 되돌린다.
            if (c != null && c.Def != null && c.Def.Code == "38011") W65KarmaLeavesPlay();
            if (c == null) return;
            // 대기 3번 — 초인 유괴 강제 난입이 구출 동료 구금실행·오딘 패배·코스모
            // 게임 제거보다 먼저다(이탈 자체가 끼워 넣기로 대체되므로 그 효과들은 안 일어난다).
            if (AllyLeavesPlay(c, "버린 더미")) { Ui.Refresh(); return; }
            if (W93RescuedLeavesPlay(c)) return;   // v3.16.14 — 구출 동료 이탈은 구금실 덱으로
            // 스파이럴 1B 강제 난입 — [[쇼]] 환경이 버려질 상황이면 쇼 덱 맨 아래로.
            if (IsSpiralScenario && c.Def != null && W66IsShowEnvironment(c.Def.Code) &&
                MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "39015b" && W66InPlay(c))
            { W66DiscardShowEnvironment(c); Ui.Refresh(); return; }
            if (c.Zone == Zone.Play && PinpointInterrupt(c))
            {
                W92TryAbductReturnedAlly(c);   // 잔존 근사 19 — 덱에 섞여도 플레이 이탈이다
                return;
            }
            // v3.15.12 — C22: 오딘(21139a 포로·21139b 왕)이 플레이를 떠나면 패배/게임 제거.
            if (c.Def != null && (c.Def.Code == "21139a" || c.Def.Code == "21139b") && MtsOdinLeavesPlay(c, false))
            {
                Play.Remove(c);
                foreach (PlayerState pp in Players) pp.Play.Remove(c);
                Ui.Refresh();
                return;
            }
            // 웨이브4 재검사 D — 코스모(21180b)가 플레이를 떠나면 게임에서 제거한다.
            if (c.Def != null && c.Def.Code == "21180b" && c.Zone == Zone.Play && MtsCosmoLeavesPlay(c))
            {
                Play.Remove(c);
                Ui.Refresh();
                return;
            }
            // 웨이브8 검수 — 임무 팀(45171a/b)은 버릴 수 없다.
            if (c.Def != null && (c.Def.Code == "45171a" || c.Def.Code == "45171b"))
            {
                Say("임무 팀은 버릴 수 없습니다.");
                return;
            }
            // 구간38 E3 — 몰록(40079)도 카드 능력으로 플레이에서 제거할 수 없다(격파만 가능).
            if (c.Def != null && c.Def.Code == "40079" && c.Zone == Zone.Play && !IsTextBlanked(c))
            {
                Say("몰록: 카드 능력으로 플레이에서 제거할 수 없습니다.");
                return;
            }
            // v3.16.14 — 구출된 포로는 카드 능력으로 플레이에서 제거할 수 없다.
            if (c.Def != null && c.Def.Code == "50091" && c.Zone == Zone.Play)
            {
                Say("구출된 포로: 카드 능력으로 플레이에서 제거할 수 없습니다.");
                return;
            }
            // v3.16.14 — 초인 유괴: 동료가 플레이를 떠날 때 아래에 끼워 넣는다.
            if (W92TryAbductAlly(c)) { Ui.Refresh(); return; }
            // 구간46 P3 — 하수인이 효과로 버려져 플레이를 떠나도 동상은 따로 빼 둔다.
            if (c.Def != null && c.Def.Kind == CardType.Minion && Minions.Contains(c)) W81EnemyLeavesPlay(c);
            bool wasAlly = c.Def != null && c.Def.Kind == CardType.Ally && Play.Contains(c);
            bool wasMinionInPlay = c.Def != null && c.Def.Kind == CardType.Minion && Minions.Contains(c);   // 구간51 A2
            // v2.7 — 영속 카드는 플레이를 떠날 수 없다(밀라노·파워 스톤).
            // v3.7 (4-1) — GMW 밖(스펙트럼 에너지 형태·캠페인 업그레이드·영속 부여물 등)에서도 전수 보호한다.
            if (W6IsPermanentCard(c)) { Say($"{Josa.Eun(c.Name)} 영속 — 플레이를 떠날 수 없습니다."); return; }   // 구간31 P3 동적 영속 포함
            // v3.15.12 — 25030 강력한 마법: 아군 캐릭터에 장착된 장착물은 버릴 수 없다.
            if (Wave4BBlocksAttachmentDiscard(c)) return;
            // 근사 정리 항목10 — 사이오닉 방패(37034): 버리기로 플레이를 떠나려
            //   해도 대신 치료하고 방패만 버린다(떠날 수 없는 카드 검사를 지난 뒤,
            //   수집품행보다 먼저 — 이탈 자체가 취소되므로 수집도 없다).
            if (c.Zone == Zone.Play && W65PsionicShieldSave(c)) { Ui.Refresh(); return; }
            // v2.7 — 컬렉터 1: 플레이 영역의 카드는 버린 더미 대신 수집품으로.
            if (c.Zone == Zone.Play && GmwTryCollect(c)) return;
            Card formerHost = c.Host;
            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
            Play.Remove(c);
            foreach (PlayerState pp in Players) pp.Play.Remove(c);
            // 구간23 재검수 — 견고함 동기화는 카드가 플레이 영역을 실제로 떠난
            // 뒤에 해야 한다(떠나기 전이면 MtsIsSteady가 아직 그 카드를 본다).
            if (c.Def != null && (c.Def.Code == "24008" || c.Def.Code == "24063" || c.Def.Code == "24049" || c.Def.Code == "24049a" || c.Def.Code == "24049b")) MtsSyncSteadyAfterLoss();
            if (IsMojoScenario) W66MoveCharacterThreat(c);   // v3.15 — 플레이를 떠나면 위협을 메인 음모로
            // 조우 카드(빌런 장착·환경 등)는 플레이어 버린 더미가 아니라 조우 버린 더미로 간다(v1.8.3).
            if (c.Def.Faction == Faction.Encounter && !IsCampaignAllyCard(c.Def))
            {
                DiscardAttachmentsOf(c, reason);
                RemoveCardFromAllZones(c);   // 봇 검수 — 하수인/부가 음모 목록 잔재 제거
                ResetCard(c);
                c.FaceDown = false;
                c.Zone = Zone.Play;   // 승리 X 판정(ToEncounterDiscard)이 플레이 이탈을 보게
                ToEncounterDiscard(c);
                if (!string.IsNullOrEmpty(reason)) Say($"{c.Name} 버림 ({reason})");
                RecalcIdentity();
                // v1.8.5 — 강화 드론(01142)처럼 조우 카드가 드론을 강화하고 있었다면 즉시 보정한다.
                if (Drones.Count > 0) RefreshDroneStats();
                // 웨이브5 검수 A — 실험용 주사(27028): 장착이 떠나면 체력 +4와 [[생명체]]도 사라진다.
                if (c.Def.Code == "27028" && formerHost != null && Minions.Contains(formerHost))
                {
                    formerHost.GrantedTraits.Remove("Creature");
                    // 잔존 근사 11 — +4는 게터 동적 보정이라 떠나면 자동 해제
                    Say($"실험용 주사: {formerHost.Name}의 최대 체력이 {formerHost.MaxHp}로 줄어듭니다.");
                    if (!GameEnded && formerHost.Damage >= formerHost.MaxHp) WithMaxHpDefeatCredit(() => DefeatMinion(formerHost));
                }
                // 47026 전투 슈트 — 장착이 떠나면 체력 +3도 사라진다.
                if (c.Def.Code == "47026" && formerHost != null && Minions.Contains(formerHost))
                {
                    formerHost.GrantedTraits.Remove("Aerial");
                    // 구간46 A1 — 체력 +3은 게터 동적 보정이라 장착이 떠나면 자동으로 빠진다.
                    Say($"전투 슈트: {formerHost.Name}의 최대 체력이 {formerHost.MaxHp}로 줄어듭니다.");
                    if (!GameEnded && formerHost.Damage >= formerHost.MaxHp) WithMaxHpDefeatCredit(() => DefeatMinion(formerHost));
                }
                // 유전자 강화(01163) — 장착이 떠나면 "Attached minion gets +3 hit points"도 사라진다.
                if (c.Def.Code == "01163" && formerHost != null && Minions.Contains(formerHost))
                {
                    // 잔존 근사 11 — +3은 게터 동적 보정이라 떠나면 자동 해제
                    Say($"유전자 강화: {formerHost.Name}의 최대 체력이 {formerHost.MaxHp}로 줄어듭니다.");
                    if (!GameEnded && formerHost.Damage >= formerHost.MaxHp) WithMaxHpDefeatCredit(() => DefeatMinion(formerHost));
                }
                // 24038 홀로 실드(+4) · 24040 기술 건틀릿(+3) · 27172 오랜 원한(+1) — 장착이 떠나면 최대 체력을 재계산한다.
                if ((c.Def.Code == "24038" || c.Def.Code == "24040" || c.Def.Code == "27172") && formerHost != null && Minions.Contains(formerHost))
                    W5FRefreshEnemyHp();
                // 웨이브5 재검사 D — 27171 조종된 정신이 떠나면 동료로 돌아온다.
                // 47027 "잃어버린" 아이도 같다 — 장착이 떠나면 동료로 돌아온다.
                if ((c.Def.Code == "27171" || c.Def.Code == "47027" || c.Def.Code == "60100" || c.Def.Code == "21153" || c.Def.Code == "21178" || c.Def.Code == "25031" || c.Def.Code == "36038" || c.Def.Code == "44041" || c.Def.Code == "40199") && formerHost != null && formerHost.AsMinion && Minions.Contains(formerHost))   // Wave 11 — 조종(60100)이 떠나면 동료로 복귀
                {
                    Minions.Remove(formerHost);
                    formerHost.AsMinion = false;
                    formerHost.EngagedWith = null;
                    PlayerState allyOwner = formerHost.Owner != null && Players.Contains(formerHost.Owner) ? formerHost.Owner : Active;
                    formerHost.Zone = Zone.Play;
                    if (allyOwner != null && !allyOwner.Defeated)
                    {
                        if (!allyOwner.Play.Contains(formerHost)) allyOwner.Play.Add(formerHost);
                        Say($"{c.Name}: {Josa.Iga(formerHost.Name)} 동료로 돌아옵니다.");
                        if (!GameEnded && formerHost.MaxHp > 0 && formerHost.Damage >= formerHost.MaxHp)
                            using (As(allyOwner)) DefeatAlly(formerHost);
                    }
                    else
                    {
                        ResetCard(formerHost);
                        formerHost.Zone = Zone.Discard;
                        if (allyOwner != null) allyOwner.Discard.Add(formerHost);
                    }
                    RefreshGrantedTraits();
                }
                // 도발(07035) — "Piledriver gets +3 hit points"가 사라지면 체력 다이얼도
                //   3 줄어든다(RRG v1.8 Hit Points p.22). 0 이하가 되면 그 단계 격파.
                if (c.Def.Code == "07035" && formerHost != null && CrewVillains.Contains(formerHost))
                {
                    // 잔존 근사 11 — +3은 게터 동적 보정이라 떠나면 자동 해제
                    Say($"도발: {formerHost.Name}의 최대 체력이 {formerHost.MaxHp}로 줄어듭니다.");
                    if (!GameEnded && formerHost.Damage >= formerHost.MaxHp) WithMaxHpDefeatCredit(() => CrewVillainDefeated(formerHost));
                }
                // 웨이브4 재검사 D — 요르문간드(21189b)가 떠나면 로키 체력 +4[per_hero]도 사라진다.
                // 웨이브6 검수 B — 최대 체력 장착물(32077·32096·32115)이 떠나면 최대 체력을 되돌린다.
                W6OnHpAttachmentDiscarded(c, formerHost);
                // 잔존 근사 11 — 그 밖의 최대 체력 장착물(04117~04119·32170·56080·
                // 57029·39067·40105b 등)이 떠나도 같은 격파 검사를 한다.
                if (formerHost != null && MaxHpBonusAttachmentCodes.Contains(c.Def.Code)
                    && (Minions.Contains(formerHost) || CrewVillains.Contains(formerHost) || formerHost == Villain))
                    CheckEnemyMaxHpDefeat(formerHost);
                if (c.Def.Code == "32066") W6CheckKelly();
                if (c.Def.Code == "21189b" && formerHost != null && formerHost == Villain)
                {
                    // 잔존 근사 11 — +4[per_hero]는 게터 동적 보정이라 떠나면 자동 해제
                    Say($"요르문간드: {formerHost.Name}의 최대 체력이 {formerHost.MaxHp}로 줄어듭니다.");
                    if (!GameEnded && formerHost.Damage >= formerHost.MaxHp) WithMaxHpDefeatCredit(() => VillainDefeated());
                }
                // 구간51 A2 — 하수인이 버리기로 플레이를 떠나 조우 버린 더미에 가면 더 래프트 반응.
                if (wasMinionInPlay && !GameEnded) W95AfterMinionLeavesPlay(c);
                // 구간63 P6 — 인쇄를 멈춰라!(60151b): 체력 카운터 경로가 아닌 버리기로
                // [[데일리 뷰글]] 서포트가 플레이를 떠나도 패배한다.
                if (!GameEnded && HasTrait(c, "Daily Bugle") &&
                    MainScheme != null && W113Code(MainScheme, "60151b") && !IsTextBlanked(MainScheme))
                    Lose("데일리 뷰글 서포트가 플레이를 떠났습니다.");
                return;
            }
            DiscardAttachmentsOf(c, reason);
            RemoveCardFromAllZones(c);   // 봇 검수 — 플레이/호스트 등 옛 구역 잔재 제거
            ResetCard(c);
            c.FaceDown = false;
            c.Zone = Zone.Discard;
            // 플레이어 카드는 붙어 있던 대상·지금 처리 중인 플레이어가 아니라
            // 원 소유주의 버린 더미로 간다(적에게 붙은 다른 플레이어 장착물 등).
            PlayerState discardOwner = c.Owner != null && Players.Contains(c.Owner) ? c.Owner : Active;
            if (discardOwner != null && !discardOwner.Discard.Contains(c)) discardOwner.Discard.Add(c);
            if (!string.IsNullOrEmpty(reason)) Say($"{c.Name} 버림 ({reason})");
            RecalcIdentity();
            if (UltronDronesEnv == null && Drones.Count > 0) RefreshDroneStats();
            if (wasAlly) SmAfterAllyLeavesPlay(c);   // v3.3
            if (wasAlly) W113AfterAllyLeavesPlay(c);   // Wave 11 구간 C — 가게 주인(60139) 위협 4
        }

        /// <summary>v1.9.0 — 캠페인에서 구출해 덱에 넣은 [[포로]] 동료(조우 카드지만 플레이어 카드로 쓴다).</summary>
        public static bool IsCampaignAllyCard(CardDef d)
        {
            if (d == null) return false;
            return d.Code == "04097" || d.Code == "04098" || d.Code == "04099" || d.Code == "04100";
        }

        public Card TopEncounter()
        {
            if (EncounterDeck.Count == 0)
            {
                if (EncounterDiscard.Count == 0) return null;
                foreach (Card c in EncounterDiscard) { EncounterDeck.Add(c); c.Zone = Zone.EncounterDeck; }
                EncounterDiscard.Clear();
                Shuffle(EncounterDeck);
                // v3.7 — 원작 규칙: 조우 덱이 바닥나 버린 더미를 다시 섞을 때 **메인 음모에 가속 토큰 1개**를 놓는다.
                // (영구. 빌런 페이즈 1단계와 음모 진행에서 MainAccel 이 함께 더해진다.)
                PlaceAccelerationTokenOnMain("조우 덱 재섞기",
                    () => Say($"조우 덱을 다시 섞습니다. — 메인 음모에 가속 토큰 1개 (가속 {MainAccel})"));
                if (IsMojoMania) W66OnEncounterDeckReset();   // v3.15 — 장르의 수레바퀴
                if (GameEnded) return null;
            }
            Card card = EncounterDeck[0];
            EncounterDeck.RemoveAt(0);
            return card;
        }

        public void ToEncounterDiscard(Card c)
        {
            if (c == null) return;
            // 봇 전 조합(2026-12-26) — 하수인으로 취급 중이던 동료(전사한 전사 등)는
            // 조우 버린 더미가 아니라 소유자 버린 더미로 돌아간다. 조우 더미에
            // 남으면 재섞여 플레이어 카드가 조우 덱에서 공개된다.
            if (c.AsMinion || (c.Def != null && c.Def.Kind == CardType.Ally &&
                c.Def.Faction != Faction.Encounter && !IsCampaignAllyCard(c.Def)))
            {
                DiscardAttachmentsOf(c, "하수인 취급 종료");
                RemoveCardFromAllZones(c);
                ResetCard(c);
                c.AsMinion = false;
                c.FaceDown = false;
                c.Zone = Zone.Discard;
                PlayerState own = c.Owner != null && Players.Contains(c.Owner) ? c.Owner : Active;
                if (own != null && !own.Discard.Contains(c)) own.Discard.Add(c);
                Ui.Refresh();
                return;
            }
            // 구간48 E9 — 지배된 무고한 이들(50032)의 합성 하수인(code "controlled")은
            // 실제 조우 카드가 아니다. 격파·버림 라우팅이 여기로 와도 조우 버린 더미에
            // 남기지 않는다(재섞여 유령 카드로 공개되는 것 방지). 원본 카드는 소유자
            // 버린 더미로 돌려보낸다(격파 경로는 W91OnMinionDefeated가 이미 처리).
            if (c.Def != null && c.Def.Code == "controlled")
            {
                DiscardAttachmentsOf(c);
                W5FDiscardFacedownBoosts(c);
                Card origin = c.Origin;
                c.Origin = null;
                if (origin != null)
                {
                    ResetCard(origin);
                    origin.Zone = Zone.Discard;
                    var dest = origin.Owner != null && Players.Contains(origin.Owner)
                        ? origin.Owner.Discard : Discard;
                    if (!dest.Contains(origin)) dest.Add(origin);
                }
                RemoveCardFromAllZones(c);
                ResetCard(c);
                c.Zone = Zone.Removed;
                Ui.Refresh();
                return;
            }
            // 봇 시뮬레이션 검수(2026-12-15) — 이미 조우 버린 더미/승리 영역에 있는 카드를
            // 다시 넣으면 같은 인스턴스가 두 구역에 남는다(복제). 목적지는 유지하고
            // 다른 구역 잔재만 걷어낸다(부스트로 플레이에 놓였다 격파된 카드 등).
            if (EncounterDiscard.Contains(c) || VictoryDisplay.Contains(c))
            {
                bool victory = VictoryDisplay.Contains(c);
                RemoveCardFromAllZones(c);
                if (victory) { c.Zone = Zone.Victory; VictoryDisplay.Add(c); }
                else { c.Zone = Zone.EncounterDiscard; EncounterDiscard.Add(c); }
                return;
            }
            // v3.7 (4-1) — 영속 카드는 플레이를 떠날 수 없다(조우 쪽 경로 포함).
            // 단, 실제로 플레이 영역 목록에 있을 때만 거부한다 — 격파 처리처럼
            // 호출부가 이미 목록에서 뺀 뒤 라우팅하는 경우(39016 스파이럴 추적
            // 격파 등)까지 거부하면 카드가 어느 구역에도 남지 않아 증발한다.
            if (W6IsPermanentCard(c) && c.Zone == Zone.Play && IsCardInPlayArea(c))   // 구간31 P3
            {
                Say($"{Josa.Eun(c.Name)} 영속 — 플레이를 떠날 수 없습니다.");
                return;
            }
            if (IsGmw && c.Def != null && c.Def.Permanent && IsCardInPlayArea(c)) { Say($"{Josa.Eun(c.Name)} 영속 — 플레이를 떠날 수 없습니다."); return; }
            // 근사 정리 항목10 — 사이오닉 방패(37034): 조우 버림행으로 플레이를
            //   떠나려 해도 대신 치료하고 방패만 버린다. 격파 라우팅에서는 방패가
            //   이미 소모된 뒤라 다시 걸리지 않는다.
            if (c.Zone == Zone.Play && W65PsionicShieldSave(c)) { Ui.Refresh(); return; }
            // v2.7 — 컬렉터 1: 플레이 영역의 조우 카드도 수집품으로.
            if (c.Zone == Zone.Play && GmwTryCollect(c)) return;
            bool wasInPlay = c.Zone == Zone.Play;
            // 구간41 E11 — 사이버 개조(43031): 장착물 정리 전에 캡처한다(격파·비격파 버림 공통).
            bool cybermodsShuffle = wasInPlay && !c.AsMinion && c.Def != null && c.Def.Kind == CardType.Minion &&
                c.Attachments.Any(a => a.Def != null && a.Def.Code == "43031" && !IsTextBlanked(a));
            DiscardAttachmentsOf(c);
            RemoveCardFromAllZones(c);   // 봇 검수 — 하수인/음모/호스트 등 옛 구역 잔재 제거
            // 웨이브6 검수 C — 승리 X 카드는 플레이 영역에서 버려지면 승리 영역으로 간다(32170 나노 센티넬 기술 등).
            if (wasInPlay && c.Def != null && c.Def.HasVictory && c.Def.VictoryValue >= 0)
            {
                ResetCard(c);
                c.FaceDown = false;
                c.Zone = Zone.Victory;
                VictoryDisplay.Add(c);
                Say($"{Josa.QEul(c.Name)} 승리 영역에 넣습니다. (승리 {c.Def.VictoryValue})");
                Ui.Refresh();
                W93CheckCitizenVDefeatedAtZero();   // v3.16.14 — 체력 0 시티즌 V 조건 충족 시 격파
                return;
            }
            ResetCard(c);
            c.FaceDown = false;
            if (cybermodsShuffle)
            {
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                Shuffle(EncounterDeck);
                Say($"사이버 개조: {Josa.Eul(c.Name)} 버리는 대신 조우 덱에 섞습니다.");
                Ui.Refresh();
                return;
            }
            c.Zone = Zone.EncounterDiscard;
            EncounterDiscard.Add(c);
        }

        /// <summary>
        /// v1.8.9 — 조우 덱 맨 위 카드를 '버린다'. 그 카드가 [[고블린]] 하수인이면
        /// 버린 더미에 넣지 않고 **그 카드 그대로** 교전 상태로 플레이에 놓는다.
        /// (예전에는 버린 뒤 NewCard 로 복사본을 만들어, 같은 하수인이 버린 더미와 필드에 동시에 존재했다.)
        /// </summary>
        public Card DiscardTopEncounterForGoblin(string reason)
        {
            Card top = TopEncounter();
            if (top == null) return null;
            Say($"{reason}: {Josa.Eul(top.Name)} 버립니다.");
            if (top.Def.Kind == CardType.Minion && HasTrait(top, "Goblin"))
            {
                PutMinion(top, false);   // v3.15.8 — 버린 카드를 그대로 놓는다(공개 아님)
                Say($"{reason}: 버린 {Josa.Eul(top.Name)} 그대로 교전 상태로 놓습니다.");
                return top;
            }
            ToEncounterDiscard(top);
            return top;
        }

        // ────────────────────────────────────────── 피해 / 치료

        /// <summary>빌런에게 붙은 방어막(피해를 대신 받는 장착물) 목록.</summary>
        public List<Card> VillainShields
        {
            get { return Villain.Attachments.Where(a => a.Def.Code == "01098").ToList(); }
        }

        public const int RhinoSuitMax = 5;

        /// <summary>Wave 11 중앙 검수 — 직전 DealDamage에서 방지·감소를 거친 뒤 실제로 주려 한 피해량
        /// (정확 격파 판정용. 강인함·면역으로 0이 된 경로는 0으로 남는다).</summary>
        public int LastDealDamagePostPrevention;

        /// <summary>2026-12-24 — 코스믹 플라이트(01017) 이중 제시 방지 깊이.
        /// 공격 방어 창에서 이미 선택지로 제시된 피해(StrikeTarget 경유)는 DealDamage의
        /// 공용 제시를 건너뛴다. 그 외 직접·간접 피해는 DealDamage에서 제시한다.</summary>
        internal int CosmicFlightSuppressDepth;

        /// <summary>구간14 재검수 B — 마법 방패(15008) 이중 제시 방지 깊이.
        /// 적 공격 방어 창·간접 피해·HitIdentity에서 이미 제시된 피해는 DealDamage의
        /// 공용 제시를 건너뛴다. 그 외 직접 피해는 DealDamage에서 제시한다.</summary>
        internal int MagicShieldSuppressDepth;

        /// <summary>구간14 재검수 B — 지금 여는 공격 방지 창이 관통 공격인가.
        /// 강인함인 아이덴티티에게 마법 방패를 제시할지 판정하는 데 쓴다
        /// (관통이면 강인함이 벗겨져 피해가 들어가므로 제시한다).</summary>
        internal bool AttackPiercingForPrevention;

        /// <summary>정리4 묶음A 근사7 — 출처 카드를 아는 호출부는 sourceCard로 넘기면
        /// 그 카드의 효과 범위를 열어 인쇄 자원·행위자·공격 라벨 판정이 출처 기준으로
        /// 확정된다. 모르는 호출부는 종전대로 이름 폴백(SourceHasPrintedResource의
        /// 전 구역·DB 조회)이 받는다. 기본 인자라 기존 호출부 수백 곳은 무변경이다.</summary>
        public int DealDamage(Card target, int amount, bool overkill = false, string source = null,
                              bool heavy = false, Card sourceCard = null)
        {
            if (sourceCard != null && !ReferenceEquals(sourceCard, CurrentEffectSourceCard))
                using (EffectScope(sourceCard))
                    return DealDamageWithW92(target, amount, overkill, source, heavy);
            // 큰 작업 1번 — 출처 카드 인자가 없어도 이름이 실물 하나로 확정되면
            // 그 카드를 출처로 실어 하위 판정이 추정 없이 확정되게 한다.
            if (sourceCard == null && CurrentEffectSourceCard == null && ResolvingEventCard == null &&
                GmwCurrentStrikeAttacker == null && CurrentResolvedSourceCard == null)
            {
                Card resolved = ResolveSourceCardUnique(source);
                if (resolved != null)
                    using (PushResolvedSource(resolved))
                        return DealDamageWithW92(target, amount, overkill, source, heavy);
            }
            return DealDamageWithW92(target, amount, overkill, source, heavy);
        }

        /// <summary>
        /// 잔존 근사 20 — 블랙 위도우(50064~50066) 강제 난입 전 진입점 보장.
        /// 본체가 준비 지점 전에 조기 반환(피해 0·면역·전부 방지)하거나 준비 뒤
        /// 공격 뒤 효과를 남기고 조기 반환해도, 이 호출이 만든 문맥은 여기서
        /// 마무리하고 아예 발동하지 않았으면 뒤늦게라도 발동시킨다.
        /// 바깥 공격의 문맥(_w92DirectCtx가 이미 있던 중첩 호출)은 건드리지 않는다.
        /// </summary>
        private int DealDamageWithW92(Card target, int amount, bool overkill, string source, bool heavy)
        {
            W92PrepCtx ctxBefore = _w92DirectCtx;
            int dealt = DealDamageCore(target, amount, overkill, source, heavy);
            if (ctxBefore == null && !GameEnded)
            {
                if (_w92DirectCtx != null) W92AfterDirectAttack(target);
                else W92EnsureDirectPreparation(target, amount, source);
            }
            return dealt;
        }

        private int DealDamageCore(Card target, int amount, bool overkill = false, string source = null, bool heavy = false)
        {
            // 빌런 단계가 넘어간 뒤 "그 적에게 피해"가 이어지면 같은 캐릭터인 새 단계가 받는다
            // (마법 폭발 09004의 추가 피해 등). 격파된 하수인·제목이 다른 새 단계는 그대로 둔다.
            Card sameChar = EnemyAsSameCharacter(target);
            if (sameChar != null) target = sameChar;
            // Wave 11 중앙 검수 — 방지할 수 없는 피해(루크 케이지 등)는 방지·감소·대신 받기
            //   난입을 모두 건너뛴다. 면역("피해를 받을 수 없다")은 방지와 별개라 그대로 둔다.
            bool unprev = W115UnpreventableGuard;
            if (!overkill && W6CoupEventOverkill && IsBonusSource(source)) overkill = true;   // 구간32 P1
            LastDealDamagePostPrevention = 0;
            // 구간49 P3 — 인질극(50121)에 장착된 동료는 '아직 플레이에 있다'고
            // 적혀 있어 피해·격파 대상이다. 종전 피해 면역은 원문에 없어 제거했다
            // (격파 시 W93RescuedLeavesPlay가 장착을 풀고 구금실 덱으로 보낸다).
            // v3.16.14 — 인질극(50121): M.O.D.O.K.은 피해를 받을 수 없다.
            if (W93DamageImmune(target)) { Say("인질극: M.O.D.O.K.은 피해를 받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W99DamageImmune(target)) { Say("절망의 미래: 인챈트리스는 피해를 받지 않습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            // Wave 10 — 피해 불가·피해 조정(공격 피해 판정은 기존 블롭(39055) 패턴과 동일).
            // 구간56 A5 — (attack) 라벨 능력 피해도 공격 피해다(정리 2단계 라벨 판정).
            bool w10IsAttack = GmwCurrentStrikeAttacker != null || CurrentAbilityIsAttack ||
                (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack"));
            // 구간53 A1 — 얼음에 갇힌 아이덴티티는 얼음이 아닌 적을 공격할 수 없다.
            // 대상 선택은 PickEnemyCandidates가 얼음으로 한정하지만, 대상 없이 적
            // 전체에 주는 공격 피해(광역 [[공격]] 이벤트·(attack) 능력)는 여기서 막는다.
            // 기본 공격(Strike 경유)은 StrikeAndRetaliate가 이미 막으므로 제외한다.
            if (GmwCurrentStrikeAttacker == null && !InEncounterEffect && target != null &&
                Enemies.Contains(target) && Identity != null && W98EncasedCard(Identity) != null &&
                ((ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) ||
                 CurrentAbilityIsAttack))
            {
                Say($"얼음에 갇히다: {Josa.Eun(Identity.Name)} 얼음에 갇히다가 아닌 적을 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (W101CannotTakeDamage(target)) { Say("범죄 지하세계: [[범죄자]] 하수인은 피해를 입을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W102DamageImmune(target)) { Say("적 리더는 이번 단계 피해를 받지 않습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W103DamageImmune(target)) { Say("적 리더/[[아틀란티스]] 하수인은 피해를 받지 않습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W104DamageImmune(target)) { Say("적 리더는 이번 단계 피해를 받지 않습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W106LaborDamageImmune(target, source)) { Ui.Sound(SoundKind.Deny); return 0; }   // 히드라를 처치하라(59002)
            if (W111CannotTakeDamage(target)) { Say("킹핀은 지금 피해를 입을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }   // Wave 11 — 배후 조종자/킹핀의 부하/킹핀 밑에서 자람
            // Wave 11 구간 C — 킹핀 1면·접힌 탱크로리 피해 불가, 선두/근육 덩어리/차량/스팟/스틸트맨 피해 대체.
            if (W113DamageImmune(target)) { Say("지금은 피해를 받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            if (W114VillainDamageImmune(target)) { Say("끝까지 추적하기: 빌런은 지금 피해를 받을 수 없습니다."); Ui.Sound(SoundKind.Deny); return 0; }   // Wave 11 구간 D
            if (!unprev && W113TryDamageRedirect(target, amount, source)) return 0;
            if (!unprev)
            {
                int w10Before = amount;
                amount = W102AdjustEnemyDamage(target, amount, w10IsAttack);   // 마크 V 아머·디코이·코스믹 플라이트·편 가르기
                amount = W103CapAttackDamage(target, amount, w10IsAttack);     // 편 가르기 상한 2
                amount = W103ReduceLeaderAttackDamage(target, amount, w10IsAttack);   // 자체 추진 활공
                amount = W104CapAttackDamage(target, amount, w10IsAttack);     // 편 가르기 상한 2
                amount = W104ReduceDamage(target, amount);                     // 태스크마스터의 방패·비실체 -1
                if (w10Before > 0 && amount <= 0) { Ui.Refresh(); return 0; }
            }
            // v3.16.10 — 북미 방파제(45177): 플레이에 있는 동안 빌런은 피해를 받을 수 없다.
            if (target != null && W83DamageImmune(target, source))
            {
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (target != null && target == Villain && W83FindSide("45177") != null && !IsTextBlanked(W83FindSide("45177")))
            {
                Say("북미 방파제: 빌런은 피해를 받을 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            // v3.16.10 — 임무 지역의 감독관: 다른 임무 하수인이 남아 있으면 피해를 받지 않는다.
            if (target != null && W83MissionMinionImmune(target))
            {
                Say($"{target.Name}: 임무 지역에 다른 하수인이 있어 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            if (target == null) return 0;
            // v3.16.11 — 아케이드(47030): [[함정!]] 부가 음모가 있는 동안 피해를 받지 않는다.
            if (W84ArcadeImmune(target)) { Say("아케이드: [[함정!]] 부가 음모가 있어 피해를 받지 않습니다."); Ui.Sound(SoundKind.Deny); return 0; }
            // v3.16.11 — 자기 방울(49006): 매그니토가 받을 피해를 대신 받는다.
            if (!unprev && W84TryMagneticBubble(target, ref amount, source)) return 0;
            // 웨이브7 확인 필요 3 — 격파된 마고그는 다시 피해를 받지 않는다(격파 재처리 방지).
            if (W66MagogDefeated && target == Villain) return 0;
            // v3.14 — 카드 투척(갬빗): 이번 [[공격]] 이벤트의 피해를 올린다(0 피해도 올라간다).
            amount = W65ApplyThrowBonus(amount, source);
            amount += W81AttackEventDamageBonus(target);   // Wave 8 — 압박 유지(46018)
            // v3.16.14 — 닉 퓨리 돌격(슈트 위협 제거분): [[공격]] 이벤트가 적에게 주는 피해에 가산.
            if (W91AttackEventBonus > 0 && amount > 0 && target != null && Enemies.Contains(target) &&
                ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack") &&
                (source == null || !source.Contains("압살")))
                amount += W91AttackEventBonus;
            amount += W98ArmDamageBonus(target, amount, source);   // Wave 9 — 사이버네틱 팔(54002) +1
            amount += AttackEnergyDamageBonus(target, amount, source);   // 구간53 — 공격 에너지 총 +1(첫 인스턴스만)
            amount += W99SynergyAttackEventBonus(target, amount, source);   // 구간54 A5 — 위압적인 힘(공격 이벤트/능력)
            if (amount <= 0) return 0;
            // v3.16 — 과거로 되돌리기(40033)의 피해 제한.
            // 구간37 E2 — "피해를 줄 수 없다"는 방지와 별개라 방지 불가 피해에도 적용
            if (W71BlocksDamage(target, source)) { Ui.Sound(SoundKind.Deny); return 0; }
            // v3.16 — 염동 역장(40012) · 네메시스 염동 역장(40034): 아군 피해 방지.
            if (!unprev && W71TryPreventFriendlyDamage(target, ref amount)) { Ui.Refresh(); return 0; }
            if (amount <= 0) return 0;
            // 정리2 묶음1 근사5 — 진동 저항(14027)·크리 전투 갑옷(16131): "각 공격에서
            // 받는 피해 -1"이라 StrikeAndRetaliate를 타지 않는 공격 라벨 능력의 직접
            // 피해에도 -1이다. 공격 판정은 공용 라벨 판정(해결 중 [[Attack]] 이벤트 ·
            // 효과 범위에 실린 (attack) 라벨)으로 한다. Strike 경유분은 그쪽에서 이미
            // 줄였고 GmwCurrentStrikeAttacker가 서 있어 여기서 중복하지 않는다.
            // 조우 측 효과 피해는 플레이어의 공격이 아니라 제외한다.
            if (!unprev && GmwCurrentStrikeAttacker == null && target != null && amount > 0 &&
                !InEncounterEffect &&
                (CurrentEventAbilityIsAttack ||
                 CurrentAbilityIsAttack) &&
                (source == null || !source.Contains("압살")))
            {
                foreach (string armorCode in new[] { "14027", "16131" })
                {
                    if (amount <= 0) break;
                    Card armor = target.Attachments.FirstOrDefault(a => a.Def != null &&
                        a.Def.Code == armorCode && !IsTextBlanked(a));
                    if (armor == null) continue;
                    amount = Math.Max(0, amount - 1);
                    Say($"{armor.Name}: {Josa.Iga(target.Name)} 공격으로 받는 피해 -1 (피해 {amount})");
                }
                if (amount <= 0) { Ui.Refresh(); return 0; }
            }
            // 구간47 P1 — 사이클롭스(49015): "각 공격으로 받는 피해 +1"은 Strike 경로뿐 아니라
            // 공격 라벨 이벤트·능력의 후반 직접 피해(48007 밤프! 적 각각 3)에도 붙는다.
            // Strike 경유분은 그쪽에서 이미 더했고 GmwCurrentStrikeAttacker가 서 있어 중복하지 않는다.
            if (!unprev && GmwCurrentStrikeAttacker == null && target != null && amount > 0 &&
                !InEncounterEffect && Enemies.Contains(target) &&
                (CurrentEventAbilityIsAttack ||
                 CurrentAbilityIsAttack) &&
                (source == null || !source.Contains("압살")))
            {
                int cyc = W84EnemyDamageBonus(target);
                if (cyc > 0)
                {
                    amount += cyc;
                    Say($"사이클롭스: {Josa.Iga(target.Name)} 공격으로 받는 피해 +{cyc} (피해 {amount})");
                }
            }
            // 웨이브2 결정 27 — 시간 방패(11014): 기본 공격만이 아니라 모든 공격에 반응한다.
            // StrikeAndRetaliate 경유 공격은 거기서 이미 처리돼 방패가 버려진 뒤라 여기선 안 걸리고,
            // 공격 이벤트가 DealDamage로 직접 주는 피해(다중 대상 등)를 여기서 잡는다.
            // 압살 초과 피해는 캉을 공격한 것이 아니므로 제외한다.
            if (!unprev && target == Villain && Villain != null && ResolvingEventCard != null &&
                HasTrait(ResolvingEventCard, "Attack") &&
                (source == null || !source.Contains("압살")) &&
                Villain.Attachments.Any(a => a.Def.Code == "11014"))
            {
                if (V192TemporalShield(Identity, target)) return 0;
            }
            // 구간62 E19 — 위플래시(60081): StrikeAndRetaliate를 타지 않는
            // [[공격]] 이벤트·(attack) 능력의 직접 피해도 "공격받을 때"다.
            W112DirectAttacked(target, amount, source);
            // v3.16.14 — 블랙 위도우 준비(공격 이벤트 직접 피해) · 강화된 반사신경(50092) 방지.
            if (!unprev && W92DirectPreparation(target, ref amount, source)) return 0;
            if (!unprev) amount = W92ReflexesPrevent(target, amount);
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // v3.15 — 모조매니아: 독침 꼬리·잠입 모조가 피해를 대신 받는다 · 고블린 [physical] 제한.
            // 구간36 A4 — "피해를 받을 수 없다" 면역·대체는 방지와 별개라 방지 불가 피해에도 적용된다.
            if (W66TryRedirectDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }
            // v3.14 — 사이버네틱 강화(38035): 장착된 하수인은 피해를 받지 않는다.
            if (W65DamageImmune(target))
            {
                Say("사이버네틱 강화: 장착된 하수인은 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            // v3.13 — 그림자 왕(36036): [[지배됨]] 하수인이 있으면 피해를 받지 않는다.
            if (W64ShadowKingImmune(target))
            {
                Say("그림자 왕: [[지배됨]] 하수인이 플레이 영역에 있어 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            // v3.4 — "챔피언이 간다!"(29025): [[챔피언]] 캐릭터는 이번 라운드 피해를 받지 않는다.
            if (target != null && ChampionsImmuneCards.Contains(target))   // 웨이브5 재검사 — 해결 시점 캐릭터만
            {
                Say($"{Josa.QEun(target.Name)} \"챔피언이 간다!\"로 피해를 받지 않습니다.");
                return 0;
            }
            // v3.12 — 염동 방패(34007): 적의 공격 피해를 대신 이 카드가 받는다.
            if (!unprev && W63TryTelekineticShield(target, amount)) return 0;
            if (V192KangDamageImmune(target)) { Ui.Sound(SoundKind.Deny); return 0; }
            // v3.8 — 프로텍터(26014): 이 캐릭터가 피해를 받으려 할 때 [mental] 1로 피해 -1(라운드당 1회).
            if (!unprev) amount = V38ProtectorReduce(target, amount);
            if (amount <= 0) { Ui.Refresh(); return 0; }

            // v3.3 — 베놈(울림) · 네오카본 비늘 · 교묘한 신기루 · 모래 형태
            amount += SmVenomDamageBonus(target);
            // 구간27 E2 — "from each attack": 공격 피해만 -1, 본문 무효면 없음.
            if (w10IsAttack && target != null && target.Attachments.Any(a => a.Def.Code == "27150" && !IsTextBlanked(a) && (target == Villain || W97IsFixerRedirected(a))) && amount > 0)   // 구간52 P7
            {
                amount = Math.Max(0, amount - 1);
                Say("네오카본 비늘: 장착된 빌런이 공격에서 받는 피해 -1");
                if (amount <= 0) { Ui.Refresh(); return 0; }
            }
            if (!unprev && SmTryInterceptVillainDamage(target, ref amount)) { Ui.Refresh(); return 0; }

            // v3.0 — 매드 타이탄의 그림자: 타노스 갑옷·생크추어리·로키 불가침·어벤져스 타워.
            if (!unprev && MtsInterceptDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }
            // v3.1 — 야수 모드(24014): 기절·혼란 상태인 아군 캐릭터가 받는 피해 +1.
            amount = Wave4ModifyAnyDamage(amount, target, source);
            // v3.1 — 자가 실험(24033): [[투사]] 적이 받을 피해를 음모 위협 제거로 대신한다.
            if (!unprev && HoodTryRedirectBruteDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }

            // v1.9.0 — 레드 하우스가 있는 동안 레드 스컬은 피해를 받지 않는다.
            if (target == Villain && Villain != null &&
                (Villain.Def.Code == "04125" || Villain.Def.Code == "04126" || Villain.Def.Code == "04127") &&
                SideSchemes.Any(s => s.Def.Code == "04139" && !IsTextBlanked(s)))
            {
                Say("레드 하우스: 레드 스컬은 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }
            // v1.9.0 — 크로스본즈의 방어구: 피해를 대신 받는다.
            // 웨이브2 재검사 — 강인함 상태 카드는 "would take damage" 강제 난입보다 먼저 피해를 막는다
            //   (RRG 피해 우선순위: 강인함 → would-take 능력). 강인함이 있으면 아래 강인함 처리로 넘어간다.
            if (!unprev && target == Villain && Villain != null && !target.Tough)
            {
                Card armor = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "04065");
                if (armor != null)
                {
                    // 웨이브2 재검사 — 이벤트 피해 보정(커져라!)까지 포함해 방어구가 대신 받는다
                    //   (보정 적용이 방어구 블록 뒤에 있어 보정분이 사라지던 것).
                    amount = ApplyEventDamageBonus(amount, source);
                    armor.Damage += amount;
                    Say($"크로스본즈의 방어구가 피해 {amount}점을 대신 받습니다. ({armor.Damage}/5)");
                    Ui.Animate(AnimKind.Damage, Villain.Uid, amount.ToString());
                    if (armor.Damage >= 5)
                    {
                        Villain.Attachments.Remove(armor);
                        armor.Host = null;
                        ToEncounterDiscard(armor);
                        Say("크로스본즈의 방어구가 파괴되었습니다!");
                        Ui.Animate(AnimKind.Destroy, null, armor.Def.Code);
                    }
                    return 0;
                }
            }

            // 사이클롭스(49015) +1은 "공격으로 받는 피해"라 StrikeAndRetaliate에서만 더한다.
            // Wave 1 — 이벤트 피해 보정(커져라!)
            amount = ApplyEventDamageBonus(amount, source);
            // 구간53 A1 — 얼음에 갇히다(54035)를 하수인처럼 공격한 피해는 누적·
            // 초과 이동 전용 처리로 보낸다. 팔·공격 에너지·커져라! 보정은 위에서
            // 이미 더해졌다(하수인처럼 취급하므로 전부 붙는다).
            if (W98IsEncasedIce(target))
            {
                if (amount <= 0) return 0;
                return W98DealDamageToIce(target, amount, source);
            }
            // 구간32 E2 — 매그니토 상한·자기 방울은 이벤트 피해 보정(커져라! 등)까지
            //   반영된 최종 피해에 적용한다. 전에는 보정보다 먼저라 상한을 넘거나
            //   방울이 보정분을 흡수하지 못했다.
            if (IsMagnetoScenario && target == Villain)
            {
                amount = W6MagnetoDamageBefore(target, amount);
                if (amount <= 0) { Ui.Refresh(); return 0; }
            }
            // Wave 11 — 아다만티움 척추(60068a) 3점 상한 · 조립 갑옷(60117) 전부 대신 받기.
            amount = W112AdjustVillainDamage(target, amount, unprev);   // 구간62 P3 — 조립 갑옷(대신 받기)은 방지 불가 피해에도 적용, 척추(방지)는 제외
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // Wave 1 — 에디슨 계열 면역
            if (Wave1DamageImmune(target)) return 0;
            // 위험한 사업 — 노먼 오스본은 피해 대신 악명 카운터를 제거한다.
            if (!unprev && target == Villain && IsNormanSide)
            {
                amount = AbsorbDamageAsNorman(amount);
                if (amount <= 0) return 0;
                // 악명이 0이 되어 그린 고블린으로 뒤집혔으면 남은 피해는 새 빌런 카드가 받는다.
                target = Villain;
            }

            // 울트론 (III) — 드론이 플레이 영역에 있는 동안 피해를 받지 않는다.
            // v3.12.1 — "모든 적에게 피해"는 동시 처리이므로, 피해 배치 시작 시점의 드론 수로 판정한다.
            // v3.15.5 — 뒷면 드론뿐 아니라 특성이 [[드론]] 인 하수인(01143 고급 울트론 드론)도 막는다.
            if (target == Villain && Villain != null && Villain.Def.Code == "01136" &&
                (EnemyDamageBatchDrones >= 0 ? EnemyDamageBatchDrones : DroneCountInPlay()) > 0)
            {
                Say("울트론 (III): 드론이 플레이 영역에 있어 피해를 받지 않습니다.");
                Ui.Animate(AnimKind.Flash, Villain.Uid, null);
                Ui.Sound(SoundKind.Deny);
                return 0;
            }

            // 마담 하이드라 — 하이드라 군단 부가 음모가 있는 동안 피해를 받지 않는다.
            if (target != null && target.Def.Code == "01181" && !IsTextBlanked(target) && SideSchemes.Any(s => s.Def.Code == "01180"))   // 구간3 재검수 — 본문 무효면 피해 면역 없음
            {
                Say("마담 하이드라: 하이드라 군단이 플레이 영역에 있어 피해를 받지 않습니다.");
                Ui.Animate(AnimKind.Flash, target.Uid, null);
                Ui.Sound(SoundKind.Deny);
                return 0;
            }

            // 킬몽거 — [[블랙 팬서]] 업그레이드로는 피해를 받지 않는다.
            if (target != null && target.Def.Code == "01157" && IsBlackPantherUpgradeSource(source))
            {
                Say("킬몽거는 [[블랙 팬서]] 업그레이드로부터 피해를 받지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return 0;
            }

            // 생체 역학 개조(01185) — 장착된 하수인이 격파되려 하면 대신 피해를 모두 치료한다.
            // 피해가 아닌 직접 격파 효과는 DefeatMinion 진입부에서 같은 판정을 한다.
            // 결정2(2026-12-25) — 대신 효과가 겹치면(방패·로키 등) 여기서 개조가 먼저
            //   소모되지 않게 선판정을 건너뛰고, 피해를 적용한 뒤 DefeatMinionCore에서
            //   플레이어가 순서를 고른다. 격파될 수 없는 하수인(오메가 레드)도 여기서
            //   소모하지 않는다. 개조 하나뿐이면 종전 선판정 그대로다.
            if (!unprev && Minions.Contains(target) && !target.Tough
                && target.Damage + amount >= target.MaxHp
                && !MinionCannotBeDefeated(target)
                && MinionDefeatReplacementCount(target) == 1
                && TryBiomechanicalUpgrades(target))
                return 0;

            // 강화 라이노 슈트 — 피해를 대신 받는 방어막.
            // 코어 재검사 — 강인함 상태 카드는 난입보다 먼저 피해를 막는다(FAQ Appendix IV:
            // "Status cards have priority over all triggered abilities"). 슈트의 강제 난입보다
            // 강인함이 먼저라, 강인함이 있으면 아래 강인함 처리로 넘어간다.
            if (!unprev && target == Villain && !target.Tough)
            {
                Card suit = target.Attachments.FirstOrDefault(a => a.Def.Code == "01098");
                if (suit != null)
                {
                    suit.Damage += amount;
                    Say($"강화 라이노 슈트가 피해 {amount}점을 흡수합니다. (슈트 피해 {suit.Damage}/{RhinoSuitMax})");
                    Ui.Animate(AnimKind.Damage, Villain.Uid, heavy ? "!" + amount : amount.ToString());
                    if (suit.Damage >= RhinoSuitMax)
                    {
                        target.Attachments.Remove(suit);
                        ToEncounterDiscard(suit);
                        Say("강화 라이노 슈트가 파괴되었습니다!");
                        Ui.Animate(AnimKind.Banner, null, "슈트 파괴!");
                        Ui.Animate(AnimKind.Destroy, null, suit.Def.Code);
                    }
                    return 0;
                }
            }

            // 정리3 항목11(근사3) — 무한 체력(헬라 부상 면·박물관 탈출 컬렉터 B면)은
            // 격파되지 않을 뿐 피해는 줄 수 있다(원작 룰북). 종전에는 여기서 일찍
            // 반환해 아래 피해 조정·would-take 난입·피해 후 반응·공격 기록·초과
            // 피해 판정을 전부 건너뛰었다. 이제 조기 반환 없이 일반 경로를 그대로
            // 타고, 체력 여유(room) 계산만 무한으로 취급한다(아래 toughRoom·
            // roomBefore). 격파 판정 가드(!NoHitPoints)는 말미에 그대로 있다.
            // 피해 토큰은 쌓이고 뒤집으면 초기화된다(구간21 근사 A4).

            // 구간39 P1 — "피해를 받을 수 없다"(40132·40146·40153)·상수 감소(40156)는
            // 강인함보다 먼저라, 막히거나 0으로 줄면 강인함을 잃지 않는다.
            if (W72DamageImmuneOrReduce(target, ref amount, source, unprev)) { Ui.Refresh(); return 0; }
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // Wave 11 구간 G — 다보스(64027) 강제 난입: 끼워진 학의 딸을 섞고 피해 방지(강인함 처리 전).
            if (!unprev && W117DavosPreventDamage(target, amount)) return 0;
            if (target.Tough)
            {
                // 정리3 항목11 — 무한 체력은 남은 체력이 무한이라 강인함으로 막힌
                // 피해가 초과 피해가 되지 않는다(로켓 "죽였어!" 오발동 방지).
                int toughRoom = target.NoHitPoints ? int.MaxValue
                    : Math.Max(0, target.MaxHp - target.Damage);
                StripTough(target);
                Say($"{target.Name}의 강인함이 피해를 막습니다.");
                Ui.Animate(AnimKind.ToughBreak, target.Uid, amount.ToString());
                // 웨이브3 재검사 — 초과 피해는 '준' 양 기준이라 강인함으로 막혀도
                // 로켓 "죽였어!"(16029a)가 발동한다(FFG 재정).
                GmwAfterExcessDamagePrevented(target, amount, toughRoom);
                Ui.Refresh();   // 강인함 마크가 화면에서 바로 사라지게
                return 0;
            }

            // v3.16.14 — 사이오닉 역장·음파 방울·손짚고 돌기(강인함 뒤 would-take 난입)
            if (!unprev && W93InterceptDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }
            // Wave 9 — 공중 대피·비브라늄 미세 직조·작전 통제실·제트 팩(강인함 뒤 would-take 난입)
            if (!unprev) amount = W97InterceptDamage(target, amount, source);
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // Wave 9 — 스칼렛 스파이더 대신 받기(52013) · 에너지 방패 방지(52018)
            if (!unprev && W96InterceptDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // 웨이브7 검수 B — 잡동사니(40106) 가로채기 · 노출된 저거너트 +1 · 외골격 상한 2
            if (!unprev && W72AdjustEnemyDamage(target, ref amount, source)) { Ui.Refresh(); return 0; }
            if (amount <= 0) { Ui.Refresh(); return 0; }

            // 웨이브3 GMW 재검사 — 잔혹한 야망(16094)·넓은 자세(16098)는 '공격' 피해만 제한하므로
            //  StrikeAndRetaliate(공격 경로)에서 처리한다. 여기서 처리하면 공격이 아닌 피해에도 걸렸다.
            // 생체도형 상처럼 피해를 통째로 막는 카드.
            // 구간14 재검수 C — 스타호크(16012)는 아래 피해 조정 경로가 남아 있어
            // 여기서 판정하면 최종 피해가 남은 체력과 달라져도 손으로 되돌아간다.
            // 스타호크는 최종 피해량 확정 지점(아래)에서만 판정한다.
            if (!unprev && GmwTryPreventLethal(target, amount, includeStarhawk: false)) { Ui.Refresh(); return 0; }
            // 그루트 — 성장 카운터로 1점씩 방지.
            if (!unprev) GmwGrowthPreventDamage(target, ref amount);
            if (amount <= 0) { Ui.Refresh(); return 0; }

            // v3.15 — 모조매니아: 드래곤 2배 · 트롤 +1 · 블롭 상한 · 서부극 +1.
            amount = W66AdjustDamage(target, amount, source);
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // 웨이브2 결정 36 — 생체 합성 날개(13009): 모든 피해에 반응한다.
            // 적 공격 경로(StrikeTarget)의 V192PreventDamage에서는 날개를 빼고 여기서만 묻는다
            // (이중 창 방지). 강인함이 먼저 막는 경로는 위에서 이미 반환됐다.
            // 웨이브3 확인 필요 5 — 장갑판(16162): 어느 아이덴티티든, 어떤 피해든.
            if (!unprev) amount = GmwOfferArmorPlating(target, amount);
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // 구간14 재검수 B — 마법 방패(15008): "아군 캐릭터가 피해를 받으려 할 때"라
            // 공격이 아닌 직접 피해에도 제시한다. 강인함은 위에서 이미 막았고,
            // 적 공격·간접·HitIdentity 경로는 MagicShieldSuppressDepth로 이중 제시를 막는다.
            if (!unprev && amount > 0 && MagicShieldSuppressDepth == 0)
            {
                amount = V192PreventDamage(amount, target, source);
                if (amount <= 0) { Ui.Refresh(); return 0; }
            }
            // 구간1 재검수 — 코스믹 플라이트는 다른 플레이어의 캡틴 마블이 직접
            // 피해를 받을 때도 그 소유자 기준으로 제시한다(Active만 보던 구멍).
            if (!unprev && amount > 0 && CosmicFlightSuppressDepth == 0 &&
                target != null && Players.Any(q => q != null && q.Identity == target))
            {
                PlayerState cosmicOwner = PlayerOf(target);
                if (cosmicOwner != null && cosmicOwner != Active)
                {
                    using (As(cosmicOwner)) amount = ApplyCosmicFlight(amount, source);
                    if (amount <= 0) { Ui.Refresh(); return 0; }
                }
            }
            // 구간13 재검수 — 생체 합성 날개(13009)는 다른 플레이어의 타이니 와스프가
            // 직접 피해를 받을 때도 그 소유자 기준으로 제시한다(코스믹 플라이트와 같은 기준).
            if (!unprev && amount > 0 && target != null && target != Identity &&
                Players.Any(q => q != null && q.Identity == target))
            {
                PlayerState wingsOwner = PlayerOf(target);
                if (wingsOwner != null && wingsOwner != Active)
                {
                    using (As(wingsOwner))
                    {
                        amount = V192OfferWingsPrevention(amount, source);
                        // 구간13 재검수 — 사이드 스텝(14015)도 다른 플레이어 아이덴티티가
                        // 직접 피해를 받을 때 그 소유자 손패에서 제시한다. 적 공격 피해는
                        // 방어 창에서 이미 제시되므로 CosmicFlightSuppressDepth로 건너뛴다.
                        if (amount > 0 && CosmicFlightSuppressDepth == 0)
                        {
                            var box = new int[] { amount };
                            ResolveOffersViaQueue(
                                V193DamagePreventionOffers(box, target).Where(o => o.Code == "14015").ToList(),
                                "피해를 받으려 할 때", TriggerKind.Interrupt, StageLabel + " 난입!",
                                () => $"피해 {box[0]}점을 받으려 합니다. 쓸 난입 카드를 고르세요.");
                            amount = box[0];
                        }
                    }
                    if (amount <= 0) { Ui.Refresh(); return 0; }
                }
            }
            if (!unprev && target == Identity && amount > 0)
            {
                // 2026-12-24 — 코스믹 플라이트(01017): "캡틴 마블이 피해를 받으려 할 때"라
                // 공격 피해만이 아니라 직접 피해·간접 피해(1점씩 들어오는 각 점)에도 제시한다.
                // 공격 방어 창에서 이미 제시된 피해는 CosmicFlightSuppressDepth로 건너뛴다.
                if (CosmicFlightSuppressDepth == 0)
                {
                    amount = ApplyCosmicFlight(amount, source);
                    if (amount <= 0) { Ui.Refresh(); return 0; }
                }
                amount = V192OfferWingsPrevention(amount, source);
                if (amount <= 0) { Ui.Refresh(); return 0; }
                // 웨이브3 재검사 — 제트 부츠(17008): 어떤 피해든 반응한다.
                amount = Wave3OfferJetBootsPrevention(amount);
                if (amount <= 0) { Ui.Refresh(); return 0; }
            }
            if (!unprev) amount -= W99OfferFeignedRetreat(target, amount);   // Wave 9 — 위장 후퇴 난입
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // Wave 10 — 질량 증가(57049) 강제 난입: 밀집 면 비전 공격 피해 전부 방지+공격자 기절.
            {
                Card w104Attacker = GmwCurrentStrikeAttacker ??
                    ((ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack")) ? Identity : null);
                if (!unprev && w104Attacker != null && W104TryMassIncrease(w104Attacker, target)) { Ui.Refresh(); return 0; }
            }
            if (!unprev) amount = W105ReduceDamage(target, amount);   // Wave 10 — 뭉치면 강하다(58019) 난입
            amount = W115ReduceDamage(target, amount);   // Wave 11 구간 E — 메탈 브레이서(62010) 난입
            if (amount <= 0) { Ui.Refresh(); return 0; }
            // 구간14 재검수 C — 스타호크(16012): 증가·감소·방지 난입이 모두 끝난
            // 최종 피해량이 남은 체력과 정확히 같을 때만 손으로 되돌린다.
            // 조정으로 정확히 같아진 경우도 여기서 잡히고, 조정으로 달라진
            // 경우에는 되돌아가지 않는다.
            if (!unprev && GmwTryPreventLethal(target, amount, includeStatue: false)) { Ui.Refresh(); return 0; }
            // 정리3 항목11 — 무한 체력은 체력 여유가 무한이라 피해가 잘리지 않고
            // 초과 피해·압살 판정에도 걸리지 않는다.
            int roomBefore = target.NoHitPoints ? int.MaxValue
                : Math.Max(0, target.MaxHp - target.Damage);   // v3.14.3 압살 초과 피해 판정
            // 구간14 재검수 B — 오메가 레드 카보나디움·님로드 단계 상한은 남은 체력으로
            // 잘리기 전 양에 적용한다. 상한을 넘는분은 준 피해가 아니므로 초과 피해
            // (난전 속으로 16042·죽였어 16029a·압살) 계산에서도 빠져야 한다.
            int cappedAmount = roomBefore <= 0 ? 0 : amount;
            cappedAmount = W64OmegaRedDamageCap(target, cappedAmount);   // v3.13 카보나디움 합성 장치
            cappedAmount = W6NimrodDamageCap(target, cappedAmount);   // 웨이브6 검수 C — 님로드(32166) 단계마다 피해 최대 3
            LastDealDamagePostPrevention = cappedAmount;   // Wave 11 중앙 검수 — 정확 격파 판정용 방지·상한 후 피해량
            int real = Math.Min(cappedAmount, roomBefore);
            if (real < 0) real = 0;
            target.Damage += real;
            // 구간62 E12 — 초과 피해는 격파 처리(피해값 초기화) 전에 캡처한다.
            // 동료·하수인은 격파되면 Damage가 리셋돼 뒤에서 보면 초과 판정이 사라진다.
            int w113ExcessAmount = real > 0 && roomBefore > 0 && roomBefore != int.MaxValue &&
                cappedAmount > roomBefore && target.MaxHp > 0 && target.Damage >= target.MaxHp
                ? cappedAmount - roomBefore : 0;
            Card w113ExcessAttacker = CurrentAttackFrameAttacker ??
                StandTogetherIndirectAttacker ?? GmwCurrentStrikeAttacker;
            PlayerState w113ExcessOwner = w113ExcessAmount > 0 ? W113PlayAreaOwner(target) : null;
            if (real > 0) W72AfterVillainDamage(target, real);   // 웨이브7 검수 C — 정신 전이(40169)
            if (real > 0) W93AfterDamageDealt(target, real);   // v3.16.14 — 폭주하는 핵반응(50154)
            if (real > 0) W112AfterDamageDealt(target, real);  // Wave 11 — 메리 워커 강제 반응(뒷면 조우 카드+뒤집기)
            if (real > 0) W99AfterVillainDamaged(target, real);   // Wave 9 — 울릭 강제 반응
            // 야른비외른 FAQ: 공격 이벤트로 피해를 입은 적은 공격받은 것으로 친다.
            //   StrikeAndRetaliate를 거치지 않는 다중 피해 공격 이벤트도 여기서 잡힌다.
            if (real > 0 && ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack"))
                RecordAttackEventTarget(target);
            // v3.4 — 스파이더 넌센스: 스파이더햄이 피해를 받은 뒤 카툰 카운터 1개.
            if (target == Identity && real > 0) W5FAfterIdentityDamage(real);
            if (target == Identity && real > 0) W64AfterIdentityDamaged(real);   // v3.13 광전사의 광란
            if (real > 0 && Players.Any(q => q != null && q.Identity == target)) W74AfterIdentityDamage(real, target);   // 웨이브7 검수(44) — 다른 플레이어 데드풀 피해도 비자발적 시술
            if (target.Def != null && target.Def.Kind == CardType.Ally && real > 0) W74AfterAllyDamage(target, real);   // v3.16.3 허니 배저
            if (real > 0 && Players.Any(q => q != null && q.Identity == target))
                W91AfterNickDamaged(PlayerOf(target), real);   // v3.16.14 — 인피니티 포뮬러 확보(50061)
            if (real > 0) W91AfterOrionDamaged(target, real);   // v3.16.14 — 오리온(50060) 강인함
            // v1.8.1 — 초과 피해(오버킬): 실제로 깎인 양이 적어도 로그·데미지 숫자는 요청한 피해량 그대로 보여 준다.
            int shown = real < amount ? amount : real;
            // 정리3 항목11 — 무한 체력은 HP 수치 대신 종전 문구를 유지한다(MaxHp 0이라 음수 HP 방지).
            Say($"{target.Name}에게 피해 {shown}점" + (source != null ? $" ({source})" : "") +
                (target.NoHitPoints ? " (무한 체력 — 격파되지 않습니다)"
                                    : $" → HP {target.MaxHp - target.Damage}/{target.MaxHp}"));
            Ui.Animate(AnimKind.Damage, target.Uid, (heavy ? "!" : "") + shown);
            Ui.Sound(heavy || real >= 5 ? SoundKind.HitHeavy : SoundKind.HitLight);

            // 비브라늄 아머 — 빌런이 피해를 받은 뒤 강인함을 준다.
            if (target == Villain && real > 0 && Villain.Attachments.Any(a => a.Def.Code == "01152" && !IsTextBlanked(a)))   // 구간3 재검수 — 본문 무효면 강인함 없음
            {
                AddStatus(Villain, Status.Tough, "강인함");
                Say("비브라늄 아머: 빌런이 강인함 상태가 됩니다.");
            }

            if (Players.Any(q => q != null && q.Identity == target) && target.Damage >= target.MaxHp)
            {
                PlayerState owner = PlayerOf(target);
                // 구간5B — "쓰러지는 대신" 체인은 공용 헬퍼로(최대 체력 감소 경로와 공유).
                // 구간5 재검수 — 다른 플레이어 아이덴티티가 치명 피해를 받아도 그 자리에서 체인을 연다.
                bool saved = false;
                if (owner != null) { using (As(owner)) saved = TryIdentityDefeatReplacement(owner); }
                if (saved) return real;
                // v2.0 Phase 2 — 2인에서는 그 플레이어만 탈락하고 나머지로 계속한다(3.8 D-2).
                // v3.14.1 — 하수인의 공격으로 히어로가 쓰러졌다면 '캐릭터 격파'로 센다.
                if (W65AttackingMinion != null) W65AttackDefeatedCharacter = true;
                Ui.Animate(AnimKind.Defeat, target.Uid, target.Def != null ? target.Def.Code : null);
                if (owner != null && PlayerCount > 1)
                {
                    DefeatPlayer(owner, $"{Josa.Iga(owner.HeroName)} 쓰러졌습니다.");
                    return real;
                }
                Lose($"{Josa.Iga(HeroName)} 쓰러졌습니다.");
                return real;
            }
            if (target.Def.Kind == CardType.Ally && target.Damage >= target.MaxHp)
                DefeatAlly(target);
            // 결정2(2026-12-25) — 사이오닉 방패(37034) 등 격파 대신 효과는 여기서
            //   방패만 먼저 판정하지 않고 DefeatMinionCore에서 한꺼번에 본다.
            //   겹치면 플레이어가 순서를 고르고, 살아남으면 아래 피해 후 처리도
            //   로키·늑대인간 생존 경로와 같이 이어진다(종전 방패만 조기 반환했다).
            if (Minions.Contains(target) && target.Damage >= target.MaxHp)
            {
                // 변화하는 환영(27091) — 초과 피해로 격파됐는지 격파 처리 전에 기록한다.
                if (target.Def != null && target.Def.Code == "27091")
                    SmShiftingExcessDefeat = real > 0 && cappedAmount > roomBefore;
                if (target.Def != null && target.Def.Code == "31036")
                    W5FSpotExcessDefeat = real > 0 && cappedAmount > roomBefore;   // 구간29 E5
                DefeatMinion(target);
            }
            // v3.0 — 타워 디펜스: 활성 빌런이 아닌 빌런도 따로 격파 판정.
            if (IsTowerDefense && IsCrewVillain(target) && !target.NoHitPoints && target.Damage >= target.MaxHp) TdVillainDefeated(target);
            // v2.7 — 무한 체력(박물관 탈출 컬렉터 B면)은 격파되지 않는다.
            // v3.5 — 인쇄 체력이 없는 캐릭터(헬라 부상 면)도 격파되지 않는다.
            // v3.6 — 타워 디펜스 빌런은 TdVillainDefeated 가 단계 진행·격파를 맡는다(체력 0 유지 포함).
            if (target == Villain && !target.NoHitPoints && target.Damage >= target.MaxHp && !GmwInfiniteVillainHp
                && !(IsTowerDefense && IsCrewVillain(target)))
                VillainDefeated();
            else if (IsWreckingCrew && IsCrewVillain(target) && !target.NoHitPoints && target.Damage >= target.MaxHp)
                CrewVillainDefeated(target);
            else if (IsSinisterSix && IsCrewVillain(target) && !target.NoHitPoints && target.Damage >= target.MaxHp)
                SmSinisterSixDefeated(target);   // 구간26 E6 — 비활성 빌런 격파도 따로 놓기·위협 제거
            else if (IsFourHorsemen && IsCrewVillain(target) && !target.NoHitPoints && target.Damage >= target.MaxHp)
            {
                if (W83HorsemanProtected(target)) W83CapHorsemanDamage(target);
                else W83HorsemanDefeated(target);
            }
            // 타격감 — 크루/기사/타워 디펜스 빌런은 VillainDefeated 밖에서 격파될 수 있어
            // 여기서 '줄에서 빠졌는가'로 격파 연출을 확정한다(활성 빌런 경로는 UI 가 중복을 거른다).
            if (IsCrewVillain(target) && !CrewVillains.Contains(target))
                Ui.Animate(AnimKind.Defeat, target.Uid, target.Def != null ? target.Def.Code : null);
            // Wave 11 구간 C — 초과 피해 확정(도자기 가게의 황소 60135b · 맨불 60140 기록).
            if (w113ExcessAmount > 0)
            {
                W113ExcessDamageDealt(target, w113ExcessAmount, w113ExcessOwner);
                // 구간62 E12 — 적 공격의 초과 피해는 공격 프레임(직접)/간접 공격자
                // 기준으로 기록한다. 플레이어 기본 공격 변수(GmwCurrentStrikeAttacker)는
                // 적 공격에서 비어 있어 맨불이 영영 발동하지 않았다.
                if (w113ExcessAttacker != null && w113ExcessAttacker.Def != null &&
                    (w113ExcessAttacker.Def.Kind == CardType.Villain ||
                     w113ExcessAttacker.Def.Kind == CardType.Minion))
                    W113RecordAttackExcess(w113ExcessAttacker, w113ExcessAmount);
            }
            // v3.14.3 — 압살(Overkill): 하수인에게 준 피해가 남은 체력을 넘으면 초과 피해가 빌런에게 들어간다.
            //   지금까지 overkill 인자는 받기만 하고 아무 일도 하지 않아, '압살을 얻는다' 카드들이
            //   연출(heavy)만 바뀌고 실제로는 빌런에게 피해를 주지 않았다.
            if (overkill && !GameEnded && real > 0 && roomBefore > 0 && cappedAmount > roomBefore &&
                target.Def != null && target.Def.Kind == CardType.Minion && !Minions.Contains(target) &&
                Villain != null && Enemies.Contains(Villain))
            {
                Say($"압살: 초과 피해 {cappedAmount - roomBefore}점이 {Villain.Name}에게");
                Ui.Animate(AnimKind.Banner, null, "압살!");
                DealDamage(Villain, cappedAmount - roomBefore, false, (source ?? "압살") + " (압살)", true);
            }
            W92AfterDirectAttack(target);   // v3.16.14 — 준비(직접 경로) 공격 뒤 효과
            // 구간14 재검수 B — 로켓 초과 피해는 방지·상한 후 양(cappedAmount)과 남은 체력으로 판정한다.
            GmwAfterDamage(target, cappedAmount, real, source, roomBefore);   // 로켓 초과 피해 · 파워 스톤
            return real;
        }

        /// <summary>
        /// v1.8.9 — 피해 이동(Move). 공식 룰: 피해를 '이동'하는 것은 피해를 '주는' 것이 아니다.
        /// 그래서 강인함(Tough)을 무시하고, 강인함 상태도 벗기지 않으며, 방어구의 피해 흡수도 타지 않는다.
        /// (비브라늄 슈트 — 히어로가 받은 피해를 적에게 옮긴다.)
        /// </summary>
        public int MoveDamage(Card to, int amount, string source = null)
        {
            if (to == null || amount <= 0) return 0;
            // 정리3 항목11 — 무한 체력은 여유가 무한이라 피해 이동도 받는다
            // (종전에는 room 0이라 이동이 통째로 무효였다).
            int room = to.NoHitPoints ? int.MaxValue : to.MaxHp - to.Damage;
            if (room < 0) room = 0;
            // v1.9.12 — 받을 수 있는 피해가 없으면 아무 일도 일어나지 않은 이유를 남긴다.
            if (room == 0)
            {
                Say($"{to.Name}에게는 더 받을 피해가 없습니다. (피해 이동 {amount}점 무효)");
                return 0;
            }
            // v2.0.1 (21번) — 원작 공식 룰: 피해 이동은 대상의 남은 체력을 초과해도 **지정 수치 전부**를 옮긴다.
            //  옮겨진 초과 피해도 '입힌 피해'로 처리되어 적은 처치된다(예: HP 1 인 적에게 2점 → 2점 이동 + 처치).
            //  전에는 Math.Min(amount, room) 로 잘라 1점만 옮겨졌다.
            // 모조 팩 검수 — 이동된 피해도 '받을 피해'라 독침 꼬리·잠입 모조·포위망·고블린이 적용된다.
            if (W66TryRedirectDamage(to, ref amount, source)) { Ui.Refresh(); return 0; }
            bool isEnemy = to.Def != null && (to == Villain || Minions.Contains(to) || IsCrewVillain(to));
            // v3.12.1 — 이동된 피해도 '입힌 피해'로 취급한다(공식 FAQ). 적의 강인함이 이를 막고 상태 카드는 버려진다.
            if (isEnemy && to.Tough)
            {
                StripTough(to);
                Say($"{to.Name}의 강인함이 옮겨진 피해를 막습니다.");
                Ui.Animate(AnimKind.ToughBreak, to.Uid, amount.ToString());
                return 0;
            }
            // 웨이브3 재검사 — 생체도형 상(16074)은 "would take any amount of damage"라
            //  이동된 피해도 막고 방지한 만큼 위협을 놓는다.
            if (GmwTryPreventLethal(to, amount)) { Ui.Refresh(); return 0; }
            int real = isEnemy ? amount : Math.Min(amount, room);
            real = W64OmegaRedDamageCap(to, real);   // 웨이브6 검수 — 이동 피해로도 오메가 레드는 격파되지 않는다
            to.Damage += real;
            Say($"{to.Name}에게 피해 {amount}점 이동" + (source != null ? $" ({source})" : "") +
                (to.NoHitPoints ? " (무한 체력 — 격파되지 않습니다)"
                                : $" → HP {Math.Max(0, to.MaxHp - to.Damage)}/{to.MaxHp}"));
            Ui.Animate(AnimKind.Damage, to.Uid, amount.ToString());
            Ui.Sound(real >= 5 ? SoundKind.HitHeavy : SoundKind.HitLight);
            if (Minions.Contains(to) && to.Damage >= to.MaxHp)
            {
                if (to.Def != null && to.Def.Code == "31036")
                    W5FSpotExcessDefeat = amount > room;   // 구간29 E5 — 이동 피해 초과분
                DefeatMinion(to);
            }
            else if (IsTowerDefense && IsCrewVillain(to) && !to.NoHitPoints && to.Damage >= to.MaxHp) TdVillainDefeated(to);
            else if (to == Villain && !to.NoHitPoints && to.Damage >= to.MaxHp && !GmwInfiniteVillainHp) VillainDefeated();
            else if (IsWreckingCrew && IsCrewVillain(to) && !to.NoHitPoints && to.Damage >= to.MaxHp) CrewVillainDefeated(to);
            else if (IsSinisterSix && IsCrewVillain(to) && !to.NoHitPoints && to.Damage >= to.MaxHp) SmSinisterSixDefeated(to);   // 구간26 E6
            else if (IsFourHorsemen && IsCrewVillain(to) && !to.NoHitPoints && to.Damage >= to.MaxHp)
            {
                if (W83HorsemanProtected(to)) W83CapHorsemanDamage(to);
                else W83HorsemanDefeated(to);
            }
            else if (Play.Contains(to) && to.Def.Kind == CardType.Ally && to.Damage >= to.MaxHp) DefeatAlly(to);
            // 구간5B — 피해 이동으로 아이덴티티가 쓰러지는 경우도 "쓰러지는 대신" 체인을 거친다.
            else if (Players.Any(q => q != null && q.Identity == to) && to.Damage >= to.MaxHp)
            {
                PlayerState owner = PlayerOf(to);
                bool saved = false;
                if (owner != null) { using (As(owner)) saved = TryIdentityDefeatReplacement(owner); }
                if (!saved && !GameEnded)
                {
                    if (owner != null && PlayerCount > 1) DefeatPlayer(owner, $"{Josa.Iga(owner.HeroName)} 쓰러졌습니다.");
                    else Lose($"{Josa.Iga(HeroName)} 쓰러졌습니다.");
                }
            }
            if (IsCrewVillain(to) && !CrewVillains.Contains(to))
                Ui.Animate(AnimKind.Defeat, to.Uid, to.Def != null ? to.Def.Code : null);
            return real;
        }

        /// <summary>동료의 결과 피해 — 공격/저지 후 입는 피해(강인함이 대신 막음).</summary>
        public void ConsequentialDamage(Card ally, int amount, string action)
        {
            if (ally == null || amount <= 0) return;
            if (!Play.Contains(ally)) return;
            if (W111ConsequentialRedirect(ally, amount)) return;   // Wave 11 — 엘렉트라 결과 피해를 데어데블이 대신 받는다
            amount = W111ConsequentialReduce(ally, amount);        // Wave 11 — 대거 결과 피해 -1(클록 있을 때)
            if (amount <= 0) return;
            if (W105ConsumeNoConsequential(ally)) return;   // Wave 10 — 합동 공격(58020) 결과 피해 없음
            if (W105FirebirdSave(ally, amount)) return;     // Wave 10 — 파이어버드(58012) 부활
            // v3.16 — 임무 계획(40017): 이번 단계 동안 동료는 필수 피해를 받지 않는다.
            // 웨이브7 검수(40017) — 임무 계획을 쓴 플레이어가 조종하는 동료만 면제.
            if (W71NoConsequentialPlayers.Contains(ControllerOf(ally) ?? Active)) { Say("임무 계획: 이번 단계에는 동료가 결과 피해를 받지 않습니다."); return; }
            // v3.16 — 언캐니 엑스포스(40022): 부가 음모 저지 뒤에는 결과 피해 -1.
            // 웨이브7 검수(40022) — 메인 음모 저지 뒤에는 줄지 않는다(저지 대상 음모로 판정).
            if (action != null && action.Contains("저지") && W73ConseqTarget != null &&
                W71UncannyReducesSideSchemeConseq(ally, W73ConseqTarget)) amount = Math.Max(0, amount - 1);
            // v3.16.2 — 41012 캡틴 브리튼(부가 음모 저지·하수인 공격 -1) · 42020 캐논볼(손의 [[비행]] 수).
            if (ally.Def != null && W73AllyConseqReduction(ally) > 0)
            {
                int red = W73AllyConseqReduction(ally);
                amount = Math.Max(0, amount - red);
                Say($"{ally.Name}: 결과 피해 -{red}");
            }
            amount = Math.Max(0, amount - W106AllyConseqReduction(ally));   // Wave 10 — 데스크라이(59018) 결과 피해 -1
            amount = Math.Max(0, amount - W117AllyConseqReduction(ally, action));   // Wave 11 구간 G — 린 리·콜린 윙·스승 결과 피해 감소
            // v3.3 — 현장 요원(27044): [[S.H.I.E.L.D.]] 동료의 결과 피해 1 방지.
            // v3.15.12 — 결과 피해: 베놈(22013)은 메인 음모에 위협이 없으면 1 줄인다.
            if (ally.Def != null && ally.Def.Code == "22013" && Threat <= 0 && !IsTextBlanked(ally)) { amount = Math.Max(0, amount - 1); Say("베놈: 메인 음모에 위협이 없어 결과 피해 -1"); }
            SmPreventConsequential(ally, ref amount);
            if (amount <= 0) return;
            // 39066 와일드 와일드 모조 — 캐릭터가 받는 피해 +1(결과 피해도 포함).
            int westConseq = W66DamageIncrease(ally);
            if (westConseq > 0) { amount += westConseq; Say($"와일드 와일드 모조: 받는 피해 +{westConseq}."); }
            if (ally.Tough)
            {
                StripTough(ally);
                Say($"{ally.Name}의 강인함이 결과 피해를 막습니다. (결과 피해 {amount})");
                Ui.Animate(AnimKind.ToughBreak, ally.Uid, amount.ToString());
                Ui.Refresh();
                return;
            }
            // Wave 9 — 윙맨(53024): 다른 [[비행]] 동료 소진으로 결과 피해 1 방지.
            amount = W97WingmanPrevent(ally, amount);
            if (amount <= 0) { Ui.Refresh(); return; }
            // 구간37 P3 — 데드풀(40024): 결과 피해를 받아 격파되려 할 때, 격파 대신
            // 피해 3점을 치료한다(받은 결과 피해도 치료 대상에 포함, 파이어버드 58012와
            // 같은 구조). 감소·증가(서부극 +1)·강인함·윙맨 방지가 모두 끝난 최종
            // 피해량으로 판정한다.
            if (ally.Def != null && ally.Def.Code == "40024" && !IsTextBlanked(ally) &&
                amount > 0 && ally.Damage + amount >= ally.MaxHp)
            {
                ally.Damage += amount;
                ally.Damage = Math.Max(0, ally.Damage - 3);
                PlaceAccelerationTokenOnMain("데드풀 (40024)",
                    () => Say($"데드풀: 필수 피해로 격파되는 대신 피해 3점을 치료합니다. 메인 음모에 가속 카운터 1개를 놓습니다. (HP {ally.MaxHp - ally.Damage}/{ally.MaxHp})"));
                Ui.Animate(AnimKind.Banner, null, "데드풀!");
                Ui.Refresh();
                return;
            }
            // 구간14 재검수 잔여 — 스타호크(16012): 결과 피해 경로에서도
            // 감소·증가·강인함·윙맨 방지가 모두 끝난 최종 피해량이 남은
            // 체력과 정확히 같을 때 손으로 되돌리는 난입을 제시한다.
            // (DealDamage의 최종 피해량 확정 지점과 같은 기준)
            if (GmwTryPreventLethal(ally, amount, includeStatue: false)) { Ui.Refresh(); return; }
            int damageBefore = ally.Damage;
            ally.Damage += amount;
            Say($"{Josa.Iga(ally.Name)} 결과 피해 {amount}점을 받습니다 → HP {ally.MaxHp - ally.Damage}/{ally.MaxHp}");
            Ui.Animate(AnimKind.Damage, ally.Uid, amount.ToString());
            Ui.Sound(SoundKind.HitLight);
            if (ally.Damage >= ally.MaxHp)
            {
                Say($"{Josa.Iga(ally.Name)} 결과 피해로 쓰러졌습니다. (결과 피해 {amount})");
                PlayerState allyOwner = ally.Owner;
                bool controlled = W63IsControlledAlly(ally);
                // 웨이브5 재검사 — SP//dr(30021): 초과 결과 피해로 격파되면 손에 넣는다.
                bool spdrExcess = ally.Def != null && ally.Def.Code == "30021" &&
                                  damageBefore + amount > ally.MaxHp && !IsTextBlanked(ally);
                _w83ConsequentialDefeat = true;
                DefeatAlly(ally);
                _w83ConsequentialDefeat = false;
                if (spdrExcess && !controlled)
                {
                    PlayerState dest = allyOwner ?? Active;
                    if (dest.Discard.Remove(ally))
                    {
                        ResetCard(ally);
                        ally.Zone = Zone.Hand;
                        EnterHand(dest, ally);
                        Say("SP//dr: 초과 결과 피해로 격파되어 손에 넣습니다.");
                    }
                }
                // v3.14.1 — 38028 의무실: 결과 피해로 격파된 동료를 의무실 위에 놓을 수 있다.
                if (!controlled) W65OfferMedLab(ally, allyOwner);
            }
            Ui.Refresh();
        }

        /// <summary>구간30 E3 — 조우 카드 효과 회복(32071 응급 상황)은 켈리 치유 금지에 걸리지 않는다.</summary>
        public void HealByEncounterEffect(Card target, int amount)
        {
            _healByEncounterEffect = true;
            try { Heal(target, amount); }
            finally { _healByEncounterEffect = false; }
        }
        private bool _healByEncounterEffect;

        public void Heal(Card target, int amount)
        {
            if (target == null || amount <= 0) return;
            // 구간30 E3 — 의원 찾기/보호(32065a·32065b): 로버트 켈리는 플레이어 카드 효과로 회복할 수 없다.
            if (!_healByEncounterEffect && target.Def != null && target.Def.Code == "32066" &&
                IsSabretoothScenario)
            {
                Say("로버트 켈리: 플레이어 카드 효과로 회복할 수 없습니다.");
                return;
            }
            int real = Math.Min(amount, target.Damage);
            target.Damage -= real;
            Say($"{target.Name}의 피해 {real}점 치료 → HP {Math.Max(0, target.MaxHp - target.Damage)}/{target.MaxHp}");   // 구간21 재검수 — 부상 면 헬라 음수 HP 로그 방지
            Ui.Sound(SoundKind.Heal);
            W93AfterHeal(target);   // v3.16.14 — 방사선 피폭(50153) 회복한 뒤 강제 반응
            // Wave 11 중앙 검수 — 내상(62028)·단단해지기(62036)는 기본 회복만이 아니라
            //   카드 효과로 아이덴티티가 회복한 뒤에도 반응한다.
            if (real > 0 && !GameEnded)
            {
                PlayerState healOwner = Players.FirstOrDefault(p => p != null && p.Identity == target);
                if (healOwner != null)
                {
                    W115AfterRecover(healOwner);
                    // 2026-12-15 의무 감사 — 감각 과부하(60032)·매기 수녀도 카드 효과 회복에 반응.
                    if (!GameEnded) W111AfterRecover(healOwner);
                    // 정리1C 근사13 — 연민(32182·32192)도 카드 효과 회복 뒤에 제시한다
                    //   (기본 회복은 Recover 말미 명시 제시와 겹치지 않게 억제 카운터로 막는다).
                    if (!GameEnded) W6OfferCompassionAfterRecover(healOwner);
                }
            }
            Ui.Refresh();
        }

        /// <summary>구간35 P2 — 출처 무관 완강(Stalwart) 판정. 상태 차단과
        ///  로그답게·서던 크로스의 완강 보너스가 같은 기준을 쓴다.</summary>
        public bool IsStalwartAny(Card target)
        {
            if (target == null || W93LosesStalwart(target)) return false;
            bool nebulaStalwart = target.Def != null && target.Def.Code == "22001a" &&
                (ControllerOf(target) ?? PlayerOf(target)) is PlayerState nebOwner &&
                nebOwner.Form == Form.Hero &&
                nebOwner.Play.Any(c => c.Def != null && c.Def.Code == "22006" && !IsTextBlanked(c));
            return W72IsStalwart(target) || GmwIsStalwart(target) || MtsIsStalwart(target) ||
                SmIsStalwart(target) || W64IsStalwart(target) || W65IsStalwart(target) || W93IsStalwart(target) ||
                W66IsStalwart(target) || W83IsStalwart(target) || W99VillainStalwart(target) || nebulaStalwart ||
                W102IsStalwart(target) || W103IsStalwart(target) || W104IsStalwart(target) ||
                W112IsStalwart(target) || W113IsStalwart(target) ||
                (target == Identity && Wave4IsStalwart());
        }

        public void AddStatus(Card target, Status st, string name)
        {
            if (target == null) return;
            // 피해로 빌런 단계가 넘어간 뒤의 상태 부여는 같은 캐릭터인 새 단계에 건다
            // (영웅적 일격 03004 기절 등, 2026-12-23). 이미 격파된 적(하수인·제목이 다른
            // 새 단계)에게는 걸지 않는다 — 옛 카드 객체에 붙어 로그만 남던 것도 막는다.
            if (target.Def != null && (target.Def.Kind == CardType.Villain || target.Def.Kind == CardType.Minion))
            {
                Card sameChar = EnemyAsSameCharacter(target);
                if (sameChar == null) return;
                target = sameChar;
            }
            // v3.16.14 — 고체 음파 구조물(50144): 상태 카드를 얻으려 하면 대신 버린다.
            if (W93ConstructPreventsStatus(target, st)) return;
            if (W103TryContaminantImmunity(target, st)) return;   // Wave 10 — 감염 면역(56175) 강제 난입
            // v2.7 — 확고(Stalwart): 기절·혼란 상태가 될 수 없다.
            if ((st == Status.Stunned || st == Status.Confused) && W6StatusBlocked(target, st)) return;
            if (!W93LosesStalwart(target) && ((st == Status.Stunned && W66BlocksStun(target)) ||
                ((st == Status.Stunned || st == Status.Confused) && IsStalwartAny(target))))
            {
                Say($"{Josa.Eun(target.Name)} 확고라 {name} 상태가 되지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.0 — 침착(Steady): 같은 종류의 상태 카드 2장이어야 기절·혼란.
            if ((st == Status.Stunned || st == Status.Confused) && (W72IsSteady(target) || MtsIsSteady(target) || SmIsSteady(target) || W5FIsSteady(target) || W6IsSteady(target) || W63IsSteady(target) || W64IsSteady(target) || W82IsSteady(target) || W84IsSteady(target) || W83IsSteady(target) || W93IsSteady(target) || W99IsSteady(target) || W98IsSteady(target) || W102IsSteady(target) || W103IsSteady(target) || W104IsSteady(target) || W106IsSteady(target) || W113IsSteady(target)))   // Wave 11 구간 C — 킹핀 2면 침착   // Wave 9 — 윈터 아머(54009)   // v3.16.9 — 매직의 왕관   // Wave 10 — 키워드 공유·잠적·법 집행·네메아 사자 가죽 침착
            {
                // 구간39 E6 — 침착 보관 카드도 실제로 놓인 상태 카드다. 놓였으면
                // 상태 카드가 놓인 뒤 반응(시니스터·게릴라전)을 발동하고, 2장째로
                // 기절·혼란 상태가 됐을 때만 취약 계열을 본다. 이미 상태라 더
                // 놓이지 않은 경우(종류마다 최대 1장·침착 2장 결정)는 발동하지 않는다.
                int beforeCards = st == Status.Stunned ? target.StunCards : target.ConfuseCards;
                MtsAddSteadyStatus(target, st, name);
                int afterCards = st == Status.Stunned ? target.StunCards : target.ConfuseCards;
                if (afterCards > beforeCards)
                {
                    W72AfterStatusOnVillain(target, st);
                    W103AfterStatusPlaced(target);
                    if ((target.Status & st) != 0)
                    {
                        W92AfterStatusAdded(target, st);
                        W112AfterStatusAdded(target, st);
                        W93AfterStatusAdded(target, st);
                        W94VulnerableCheck(target, st);
                        W117VulnerableCheck(target, st);
                    }
                }
                return;
            }
            // v3.5 — 아르마딜로처럼 강인함 상태 카드를 원하는 만큼 가지는 적은 장수로 센다.
            // v3.9 — 콜로서스는 1장 더(최대 2장) 가질 수 있다(W6ToughMax).
            if (st == Status.Tough && W6ToughMax(target) > 1)
            {
                int max = W6ToughMax(target);
                if (target.ToughCards >= max)
                {
                    Say($"{Josa.Eun(target.Name)} 이미 강인함 상태 카드를 최대({max}장)로 가지고 있습니다.");
                    return;
                }
                target.ToughCards += 1;
                target.Status |= Status.Tough;
                Say($"{target.Name} 강인함 상태 카드를 얻습니다. (총 {target.ToughCards}장)");
                W72AfterStatusOnVillain(target, st);   // 구간39 E6 — 놓인 상태 카드 반응
                W103AfterStatusPlaced(target);
                Ui.Refresh();
                return;
            }
            if ((target.Status & st) != 0)
            {
                // 결정8-3(2026-12-24) — RRG v1.8대로 상태 카드는 종류마다 최대 1장(침착만 예외).
                // 구간15 P10의 중첩 결정은 폐기한다. 이미 있는 종류는 더 놓이지 않는다.
                Say($"{target.Name}: 이미 {name} 상태 카드가 있어 더 놓이지 않습니다.");
                Ui.Refresh();
                return;
            }
            target.Status |= st;
            if (st == Status.Stunned && target.StunCards < 1) target.StunCards = 1;
            if (st == Status.Confused && target.ConfuseCards < 1) target.ConfuseCards = 1;
            if (st == Status.Tough) target.ToughCards = 1;
            Say($"{target.Name} {name} 상태가 됩니다.");
            W72AfterStatusOnVillain(target, st);   // v3.16.1 미스터 시니스터 (I~III) 강제 반응
            W92AfterStatusAdded(target, st);      // v3.16.14 — 취약: 기절·혼란이면 버린다
            W112AfterStatusAdded(target, st);     // Wave 11 — 취약(60101~60104): 기절·혼란이면 버린다
            W93AfterStatusAdded(target, st);      // v3.16.14 — 취약(최고 과학자·모니카)
            W94VulnerableCheck(target, st);       // v3.16.14 — 취약(제모·이사 조력자)
            W117VulnerableCheck(target, st);      // Wave 11 구간 G — 취약(친절한 행인·학의 딸)
            W103AfterStatusPlaced(target);        // Wave 10 — 게릴라전(56201b) 상태 카드 뒤 위협 1
            // v1.8.3 — 기절/혼란이 새로 걸릴 때 화면 가운데 크게 알린다.
            if (st == Status.Stunned) Ui.Animate(AnimKind.Status, target.Uid, "기절!");
            else if (st == Status.Confused) Ui.Animate(AnimKind.Status, target.Uid, "혼란!");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 위협

        /// <summary>
        /// v3.8.3 — 플레이 영역에 위기 아이콘이 있는가. 있으면 메인 음모를 저지할 수 없다.
        /// 부가 음모뿐 아니라 장착 · 환경 · 의무 · 동료 · 업그레이드 · 서포트 · 빌런 · 메인 음모까지 본다.
        /// </summary>
        public bool CrisisInPlay => HasCrisisInPlay();

        /// <summary>지금 상황에서 실제로 발동 가능한 난입 카드만 골라 준다.</summary>
        /// <remarks>v2.5 — 카드별 조건은 표(`Cards/CardLookupTables.cs`)에 모았다(옛 switch 삭제).</remarks>
        public List<Card> UsableInterrupts(InterruptContext context, int amount)
        {
            var list = new List<Card>();
            foreach (Card c in Hand)
            {
                Cards.CardLookup.HandInterruptRule rule = Cards.CardLookup.HandInterruptOf(c.Def.Code);
                if (rule == null || rule.Context != context) continue;
                if (rule.RequiresHeroForm && Form != Form.Hero) continue;
                if (rule.RequiresPositiveAmount && amount <= 0) continue;
                list.Add(c);
            }
            return list;
        }

        /// <summary>
        /// v3.12.1 — 직전 PlaceThreat 로 그 음모에 실제로 놓인 위협 수(방지되거나 대체되면 0).
        /// "위협이 놓인 뒤" 강제 반응(NORAD 2B 01138b 등)의 발동 조건 판정에 쓴다.
        /// </summary>
        public int LastPlacedThreatAmount;

        /// <summary>v3.12.1 — 이번 빌런 페이즈 1단계에서 메인 음모에 위협이 실제로 놓였는가(01138b 판정).</summary>
        public bool StepOneThreatPlaced = true;

        // v3.15.23 — activationThreat: 암약 활성화가 놓는 위협이면 실제로 놓인 양을
        // 활성화 측정 프레임에 누적한다(과신 02031). 방지·대체로 안 놓이면 세지 않는다.
        /// <summary>정리4 묶음A 근사15 — 출처 카드를 아는 호출부는 sourceCard로 넘기면
        /// 효과 범위를 열어 교통 체증(60189) 출처 캐릭터·행위자 판정이 확정된다.
        /// 모르는 호출부는 코어 진입에서 ThreatSourceCharacter로 도출한다.</summary>
        public void PlaceThreat(Card scheme, int amount, string source = null, bool allowInterrupt = true,
                                bool activationThreat = false, Card sourceCharacter = null, Card sourceCard = null)
        {
            if (sourceCard != null && !ReferenceEquals(sourceCard, CurrentEffectSourceCard))
            {
                using (EffectScope(sourceCard))
                    PlaceThreatCore(scheme, amount, source, allowInterrupt, activationThreat, sourceCharacter);
                return;
            }
            if (sourceCard == null && CurrentEffectSourceCard == null && ResolvingEventCard == null &&
                CurrentResolvedSourceCard == null)
            {
                Card resolved = ResolveSourceCardUnique(source);
                if (resolved != null)
                {
                    using (PushResolvedSource(resolved))
                        PlaceThreatCore(scheme, amount, source, allowInterrupt, activationThreat, sourceCharacter);
                    return;
                }
            }
            PlaceThreatCore(scheme, amount, source, allowInterrupt, activationThreat, sourceCharacter);
        }

        private void PlaceThreatCore(Card scheme, int amount, string source = null, bool allowInterrupt = true, bool activationThreat = false, Card sourceCharacter = null)
        {
            LastPlacedThreatAmount = 0;
            if (scheme == null || amount <= 0) return;
            // 구간62 E13 계열 — 보호비 갈취에서 암약 활성화 위협은 활성화 대상
            // 플레이어(하수인이면 교전 플레이어)의 메인 음모에 놓인다.
            if (activationThreat && scheme == MainScheme && W113IsProtectionScheme(scheme))
            {
                PlayerState schemeOwner = sourceCharacter != null &&
                    Minions.Contains(sourceCharacter) && sourceCharacter.EngagedWith != null
                    ? sourceCharacter.EngagedWith : Active;
                scheme = W113MainSchemeFor(schemeOwner);
            }
            // 구간9 근사 — 렉킹 크루 빌런이 암약하면 위협은 메인 음모가 아니라
            // 그 빌런의 부가 음모에 놓인다(빌런 카드 본문). 일반 암약 경로
            // (VillainScheming·W6VillainSchemesByEffect·관찰하기 등)가 메인 음모를
            // 넘겨도 여기서 자기 부가 음모로 돌린다. 에스컬레이션 등 암약이 아닌
            // 메인 음모 위협(activationThreat 아님)은 그대로 메인 음모다.
            if (IsWreckingCrew && activationThreat && scheme == MainScheme &&
                sourceCharacter != null && CrewVillains.Contains(sourceCharacter) && !IsTextBlanked(sourceCharacter))   // 구간9 재검수 — 본문 무효 빌런은 메인 음모로
            {
                Card crewScheme = CrewSchemeOf(sourceCharacter);
                if (crewScheme != null) scheme = crewScheme;
            }
            // Wave 11 중앙 검수·정리4 묶음A 근사15 — 교통 체증(60189): 차량 장착
            // 캐릭터가 놓는 위협은 교통 체증으로. 출처 캐릭터를 안 넘긴 호출부도
            // 효과 범위·출처 이름에서 도출해 적용한다.
            if (sourceCharacter == null) sourceCharacter = ThreatSourceCharacter(source);
            if (sourceCharacter != null) scheme = W113TrafficJamRedirect(scheme, sourceCharacter);
            // v3.16.3 — 44022 내 책임 아냐: 위협을 피해로 바꾸는 난입(예약된 상태).
            if (allowInterrupt) W74OfferNotMyResponsibility(scheme, ref amount, source);   // 웨이브7 검수(44) — 손패 난입
            // v3.16.11 — 봉사와 보호(47029): 메인 음모에 놓일 위협을 방지한다.
            if (allowInterrupt && (scheme == MainScheme || W113IsProtectionScheme(scheme))) amount = W84ServeAndProtect(amount);
            // v3.16.14 — 안대 카메라(50043): 메인 음모 위협 최대 3을 슈트로 돌린다.
            if (allowInterrupt && (scheme == MainScheme || W113IsProtectionScheme(scheme))) amount = W91EyepatchRedirect(scheme, amount);
            // v3.16.14 — 지혜 대결(50174): 메인 음모 위협 방지.
            if (allowInterrupt && (scheme == MainScheme || W113IsProtectionScheme(scheme))) amount = W94BattleOfWitsPrevent(amount);
            if (allowInterrupt && (scheme == MainScheme || W113IsProtectionScheme(scheme))) amount -= W104OfferThreatPrevention(scheme, amount);   // Wave 10 — 질서를 어겼어!(57032) 위협 3 방지
            if (amount <= 0) { Ui.Refresh(); return; }
            // v3.4 — 큰 힘에는 큰 책임이 따른다(01061·재판 30015): 위협 대신 피해를 받는다.
            // "당신이" 제한이 없는 히어로 난입이라 전 플레이어 손패에서 쓸 수 있고,
            // 피해는 쓴 플레이어가 받는다. 2026-12-24 전수조사 구간2: 01061도 재판본대로
            // 전 플레이어 손패를 순회하도록 두 코드를 한 창으로 통일했다(기존 01061 전용
            // 후단 난입 루프와 HandInterrupts 표 항목은 제거 — 중복 제시 방지).
            if (allowInterrupt)
            {
                var respCandidates = new List<(PlayerState Owner, Card Card)>();
                foreach (PlayerState owner in InterruptOwnersInOrder())
                {
                    if (owner.Form != Form.Hero) continue;
                    foreach (Card c in owner.Hand)
                        if (c.Def.Code == "01061" || c.Def.Code == "30015")
                            respCandidates.Add((owner, c));
                }
                if (respCandidates.Count > 0)
                {
                    var pg = new ChoicePrompt
                    {
                        Title = "난입!",
                        PreviewCode = respCandidates[0].Card.Def.Code,
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다",
                        Amount = amount,
                        AllowMulti = true   // 같은 카드 여러 장이면 골라서 한 장만 쓴다(기존 01061 창 동작 유지)
                    };
                    foreach (var cand in respCandidates)
                        pg.Add("사용한다 — 위협 대신 피해", cand.Card);
                    int pick = Choose(pg);
                    if (pg.HasMultiPick) pick = pg.MultiPicked[0];
                    if (pick >= 0 && pick < pg.Options.Count)
                    {
                        var chosen = respCandidates[pick];
                        using (As(chosen.Owner))
                        {
                            DiscardFromHand(chosen.Card);
                            Say("큰 힘에는 큰 책임이 따른다! 위협을 대신 피해로 받습니다.");
                            Ui.Refresh();
                            HitIdentity(amount, "큰 힘에는 큰 책임이 따른다", true);
                        }
                        Ui.Refresh();
                        Ui.Pause(260);
                        return;
                    }
                }
            }

            // v1.8.0 — 방첩: 메인 음모에 놓일 위협 3을 방지
            // 웨이브4 재검사 — 타워 디펜스의 두 번째 메인 음모도 메인 음모다.
            // 구간10 판단6 — 원문에 "you" 제한이 없어 다른 플레이어 필드의 방첩도 난입할 수 있다.
            // 선 플레이어 순서로 전 플레이어를 순회해 각 소유자 범위에서 발동한다.
            if (((scheme == MainScheme || W113IsProtectionScheme(scheme)) || (IsTowerDefense && TdSchemes.Contains(scheme)) ||
                 (IsVenomGoblin && SmMains.Contains(scheme))) && amount > 0)
            {
                foreach (PlayerState ciOwner in PlayersInPlayerOrder())
                {
                    if (amount <= 0 || GameEnded) break;
                    if (ciOwner.Defeated) continue;
                    if (!ciOwner.Play.Any(c => c.Def.Code == "08017" && !IsTextBlanked(c))) continue;
                    using (As(ciOwner))
                    {
                        var pci = new ChoicePrompt
                        {
                            Title = "방첩",
                            PreviewCode = "08017",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다"
                        };
                        pci.Add("사용한다 — 위협 3 방지");
                        if (Choose(pci) == 0)
                        {
                            // 위도우메이커·합성 슈트는 방첩의 방지까지 해결한 뒤다(Errata "resolve").
                            TriggerPreparation("08017", "방첩", () =>
                            {
                                amount = Math.Max(0, amount - 3);
                                Say($"방첩: 위협 3 방지 (남은 {amount})");
                            });
                        }
                    }
                }
                if (amount <= 0) { Ui.Refresh(); return; }
            }

            // 제니퍼 월터스 — "이의 있습니다!" 난입 (라운드당 1회, 위협 1 방지) — 자동 적용하지 않고 물어본다.
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
            if (Form == Form.AlterEgo && AlterDef.Code == "01019b" && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("01019b", "object"), Identity, Active) && amount > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = AlterDef.Ko,
                    PreviewCode = AlterDef.Code,
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 위협 1 방지", "use");
                if (Choose(p) == 0)
                {
                    // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                    LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("01019b", "object"), Identity, Active);
                    ObjectUsed = true;
                    amount--;
                    Say($"이의 있습니다! 위협 1을 방지합니다. (라운드당 1회, 남은 위협 {amount})");
                    Ui.Animate(AnimKind.Banner, null, "이의 있습니다!");
                    Ui.Sound(SoundKind.Thwart);
                    if (amount <= 0) { Ui.Refresh(); return; }
                }
            }

            // 웨이브5 재검사 C — 베놈 고블린 위협도 방지 난입을 거친 뒤 글라이더 음모로 간다.
            // 웨이브5 구간 D — SmAddThreat가 PlaceThreat 경유 래퍼가 됐으므로 실제 배치는
            // SmAddThreatDirect로 맡긴다(재귀 방지). scheme이 글라이더 음모(MainScheme)든
            // 다른 메인 음모든 그 음모 자체에 놓는다. 난입 해결 중 음모가 완료돼 SmMains에서
            // 빠졌으면(idx<0) 새 글라이더 음모로 옮겨 놓지 않고 버린다.
            if (IsVenomGoblin && (scheme == MainScheme || SmMains.Contains(scheme)))
            {
                int smIdx = SmMains.IndexOf(scheme);
                if (smIdx >= 0)
                {
                    SmAddThreatDirect(smIdx, amount, string.IsNullOrEmpty(source) ? "메인 음모" : source);
                    LastPlacedThreatAmount = amount;
                    if (activationThreat) RecordActivationThreat(amount);
                }
                return;
            }

            // v3.0 — 타워 디펜스: 메인 음모 2장이 동시에 있으며, 조우 카드의 '메인 음모'는 두 장 모두다.
            // 웨이브4 재검사 — 위협 방지 난입을 거친 뒤에 배치하고, 암약 위협은 암약한 빌런의
            //   짝 음모에(비활성 빌런이 카드 효과로 암약해도), 특정 음모를 직접 넘긴 경우는
            //   그 음모에만 놓으며 완료 임계치 강제 난입도 발동시킨다.
            if (IsTowerDefense && TdSchemes.Contains(scheme))
            {
                if (!string.IsNullOrEmpty(source) && source.EndsWith("암약", StringComparison.Ordinal))
                {
                    int vi = CrewVillains.IndexOf(Villain);
                    TdAddThreat(vi >= 0 ? vi : TdActiveSchemeIndex, amount, source);
                }
                else if (scheme != MainScheme)
                    TdAddThreat(TdSchemes.IndexOf(scheme), amount, source);
                else
                    TdAddThreatBoth(amount, source);
                LastPlacedThreatAmount = amount;
                if (activationThreat) RecordActivationThreat(amount);
                return;
            }

            if (W113IsProtectionScheme(scheme))
            {
                // 구간62 E1 — 보호비 갈취 위협 정본은 각 음모 카드의 Threat다.
                // Game.Threat는 첫 음모 거울로만 맞추고(Sync), 완료(10)도 거기서 판정한다.
                // (전에는 MainScheme이면 Game.Threat만 올려 Sync가 0으로 덮어썼다.)
                scheme.Threat += amount;
                LastPlacedThreatAmount = amount;
                if (activationThreat) RecordActivationThreat(amount);
                Say($"메인 음모 '{scheme.Name}'에 위협 {amount} ({(string.IsNullOrEmpty(source) ? "" : source + ", ")}총 {scheme.Threat}/{W113ProtectionThreatCap(scheme)})");
                // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
                Ui.Animate(AnimKind.Flash, scheme.Uid, "+" + amount);
                Ui.Sound(SoundKind.Bad);
                W83AfterThreatPlaced(scheme, LastPlacedThreatAmount, source);
                if (!GameEnded) W113SyncProtectionThreat();
                Ui.Refresh();
                return;
            }
            if (scheme == MainScheme)
            {
                Threat += amount;
                LastPlacedThreatAmount = amount;
                if (activationThreat) RecordActivationThreat(amount);
                Say($"메인 음모에 위협 {amount} ({(string.IsNullOrEmpty(source) ? "" : source + ", ")}총 {Threat}/{MainSchemeMax})");
                // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
                Ui.Animate(AnimKind.Flash, MainScheme.Uid, "+" + amount);
            }
            else if (IsWreckingCrew && CrewSchemes.Contains(scheme) && !IsTextBlanked(scheme))   // 구간9 재검수 — 본문 무효면 강타자 판정 없이 위협만 놓음
            {
                // v1.9.11 — 렉킹 크루 부가 음모는 '위협이 놓아진 뒤'가 강제 반응 타이밍이므로
                //   어떤 경로(조우 카드 · 능력 · 테스트 모드)로 놓아도 강타자 판정(AddCrewThreatDirect)을 거치게 한다.
                //   (전에는 여기서 바로 더해 10 이상이 되어도 '강타자'가 발동하지 않는 구멍이 있었다.)
                LastPlacedThreatAmount = amount;
                // 웨이브1 검수 — 난입 창은 위에서 이미 거쳤으므로 실제 배치만 맡기고
                // 강타자 발동 여부를 AddCrewThreat 호출자에게 돌려줄 수 있게 기록한다.
                _crewHardHitterHit = AddCrewThreatDirect(CrewSchemeIndex(scheme), amount, source);
                return;
            }
            else
            {
                scheme.Threat += amount;
                LastPlacedThreatAmount = amount;
                Say($"{scheme.Name}에 위협 {amount} (총 {scheme.Threat}/{SideSchemeBaseThreat(scheme)})");
                // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
                Ui.Animate(AnimKind.Flash, scheme.Uid, "+" + amount);
            }
            Ui.Sound(SoundKind.Bad);

            // v3.10 — 메인 음모에 위협이 놓인 직후의 강제 반응(센티넬의 밤 1B).
            if (scheme == MainScheme)
            {
                W6AfterThreatPlaced(source);
                if (GameEnded) return;
            }
            // v3.12 — 세계를 삼키다(34030): 이곳에 위협이 12 이상이면 플레이어들이 패배한다.
            if (!GameEnded && scheme.Def != null && scheme.Def.Code == "34030" && scheme.Threat >= 12)
            {
                ConfirmSchemeCompletion(scheme, "음모 완성!");
                Lose("세계를 삼키다에 위협이 12 이상 쌓였습니다.");
                return;
            }
            W83AfterThreatPlaced(scheme, LastPlacedThreatAmount, source);   // 웨이브8 검수 — 유전자 풀·고대 의식 임계
            if (GameEnded) return;
            if (scheme == MainScheme && Threat >= MainSchemeMax)
            {
                // 마고그 1B 강제 난입 — 완료 대신 챔피언에 평점을 놓고 위협을 비운다.
                if (W66MagogMainSchemeInterrupt()) return;
                MainStageInfo stage = CurrentMainStage;
                if (stage != null && stage.Lose)
                {
                    ConfirmSchemeCompletion(MainScheme, "메인 음모 완성!");
                    Lose("메인 음모의 임계치에 도달했습니다.");
                    return;
                }
                AdvanceMainScheme();
                return;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 메인 음모가 새 인스턴스로 교체될 때 이전 단계 장착물을 정리한다.
        /// 감시 아래(06031·50053)는 새 단계로 이월하고, 그 밖의 업그레이드·
        /// 장착물은 진영에 맞는 버린 더미로 보낸다. AdvanceMainScheme 밖의
        /// 시나리오 전용 교체(캉 시간대 이동 등)도 반드시 이걸 거쳐야 한다 —
        /// 안 거치면 감시(30019) 같은 장착물이 옛 인스턴스에 남아 증발한다
        /// (봇 전 조합 잔여 이상, 스파이더햄 vs 캉 seed 26404172).
        /// 포로 동료·하수인처럼 시나리오가 보관하는 카드는 건드리지 않는다.
        /// </summary>
        public void DiscardAttachmentsOnMainSchemeAdvance(Card previousScheme, Card nextScheme)
        {
            if (previousScheme == null) return;
            foreach (Card att in previousScheme.Attachments.ToList())
            {
                if (att == null || att.Def == null) continue;
                if (att.Def.Code == "06031" || att.Def.Code == "50053")
                {
                    if (nextScheme == null) continue;
                    previousScheme.Attachments.Remove(att);
                    att.Host = nextScheme;
                    if (!nextScheme.Attachments.Contains(att)) nextScheme.Attachments.Add(att);
                    Say($"{att.Name}: 다음 메인 음모 단계({nextScheme.Name})로 함께 옮겨집니다.");
                    continue;
                }
                if (att.Def.Kind != CardType.Upgrade && att.Def.Kind != CardType.Attachment) continue;
                previousScheme.Attachments.Remove(att);
                att.Host = null;
                Say($"{att.Name}: 메인 음모가 진행되어 버립니다.");
                if (att.Def.Faction == Faction.Encounter && !IsCampaignAllyCard(att.Def))
                    ToEncounterDiscard(att);
                else
                    DiscardFromPlay(att, "메인 음모 진행");
            }
        }

        /// <summary>메인 음모 단계 완료 → 다음 음모로 넘어간다(빌런 단계는 건드리지 않는다 — v3.11.1).</summary>
        public void AdvanceMainScheme()
        {
            // v3.16.1 — 넥스트 에볼루션: 저거너트 1B 강제 난입 · 미스터 시니스터 2B 분기 · 모록 공성전 2A.
            //  (같은 인스턴스 가드보다 앞에 둔다 — 저거너트 1B는 완료될 때마다 '완료되지 않고' 반응한다.)
            if (W99MischiefCompletedInterrupt()) return;   // Wave 9 — 장난과 소동 완료 난입
            if (W93ModokMainSchemeInterrupt()) return;   // v3.16.14 — 어댑토이드 개조 1B 완료 난입
            if (W83ApocalypseMainCompleted()) return;   // v3.16.10 — 아포칼립스: 음모 완료 = 빌런 단계 상승
            if (W72JuggernautSchemeInterrupt()) return;
            if (W72SinisterSchemeCompleted()) return;
            if (IsMorlockSiege && MainScheme != null && MainScheme.Def.Code == "40077b") { W72MorlockAdvanceToMassacre(false); return; }
            // 웨이브2 확인 필요 24 — 같은 메인 음모 인스턴스는 한 번만 진행한다(텍스트대로 한 번만 공개).
            if (MainScheme != null && !_advancedMainSchemes.Add(MainScheme)) return;
            // v2.0 P5 (D-3) — 시간대 분리 중에는 그 시간대의 3B만 완료된다(캉 III로 바로 가지 않는다).
            // 구간11 재검수 B — 합류는 단계 끝에 한다.
            if (KangTimeSplit)
            {
                KangQueueSchemeCompletion();
                return;
            }
            // v3.11.1 — 캉: 지역 음모(3B) 완료는 카드 문구가 4A(캉의 분노)를 열고 캉 (III)을 부른다.
            //  11009b~11012b 인쇄: "After this stage is completed … combine your game area with another game area."
            //  + 11013a "When Revealed: Reveal Kang (III) and add him to the game area."
            //  1인은 합류할 다른 시간대가 없어 곧바로 4A로 넘어간다. — 빌런 단계 진행의 근거는 이 카드 문구다.
            string completedScheme = MainScheme != null && MainScheme.Def != null ? MainScheme.Def.Code : "";
            if (IsKang && MainStageIndex == 1 && IsKangRegionStage3(completedScheme))
            {
                // 구간11 재검수 B — 4A 진행은 단계 끝에 한다.
                KangQueueSchemeCompletion();
                return;
            }
            // v3.10 — 맨션 어택: 2B 4종을 무작위 순서로 진행하고 승리 영역 3장이면 패배.
            if (IsMansionScenario)
            {
                W6MansionMainCompleted(MainScheme != null ? MainScheme.Def.Code : "");
                return;
            }
            if (MainStageIndex + 1 >= MainStages.Count)
            {
                ConfirmSchemeCompletion(MainScheme, "메인 음모 완성!");
                Lose("메인 음모의 임계치에 도달했습니다.");
                return;
            }
            // 완료된 단계의 "완료될 때" 효과
            string completed = MainScheme != null ? MainScheme.Def.Code : "";
            // 2인에서는 DuoEachPlayerMainSchemeCompleted가 악명 배치까지 맡는다(여기서도 부르면 현재 플레이어가 두 번 버린다).
            if (completed == "02004b" && IsRiskyBusiness && PlayerCount <= 1) OnRiskyBusinessStageCompleted();
            if (completed == "02017b" && Scenario != null && Scenario.Key == "mutagen_formula" && PlayerCount <= 1) OnMutagenStageCompleted();
            // v2.0 Phase 3 — "각 플레이어" 완료 효과(2인).
            DuoEachPlayerMainSchemeCompleted(completed);
            if (GameEnded) return;
            MainStageIndex++;
            Card previousScheme = MainScheme;
            MainScheme = NewCard(MainStages[MainStageIndex].Code);
            MainScheme.Zone = Zone.Play;
            Threat = 0;
            DiscardAttachmentsOnMainSchemeAdvance(previousScheme, MainScheme);
            Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})");
            // v3.6 — 다음 단계의 시작 위협(BaseThreat).
            V36PlaceMainSchemeStartThreat();
            Wave2OnMainSchemeRevealed(MainScheme);
            DuoEachPlayerMainSchemeRevealed(MainScheme);
            // v3.15.5 — A 단계(2A·3A)의 "공개될 때" 효과도 한 번 실행한다(01117a · 01138a · 01139a).
            RevealMainSchemeAEffect(completed);
            if (GameEnded) return;
            GmwOnMainSchemeRevealed(MainScheme);   // v2.7 — 갤럭시 시나리오별 공개 효과
            MtsOnMainSchemeRevealed(MainScheme);   // v3.0 — 매드 타이탄 시나리오별 공개 효과
            W83OnMainSchemeRevealed(MainScheme);   // v3.16.10 — 엔 사바 누르 2A 공개 효과
            HoodOnMainSchemeRevealed(MainScheme);  // v3.1 — 더 후드 2B/3B 공개 효과
            Ui.Animate(AnimKind.Banner, null, "음모 진행!");
            Ui.Sound(SoundKind.Phase);
            Ui.Refresh();
            // v1.8.4 — 다음 음모(1B→2A/2B→3A)로 넘어갈 때 단계 전환 알림이 보이지 않던 문제.
            // 배너만 띄우고 바로 다음 연출(드론 등장·빌런 단계 전환)에 덮여 사라졌다 — 새 음모 카드를 직접 보여 준다.
            Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
            Ui.Refresh();
            // v3.10 — 매그니토 2A/3A 공개 효과(자석 카운터·센티넬·장착 검색).
            W6OnMainSchemeAdvance(MainScheme);
            if (GameEnded) return;
            Ui.Pause(180);
            // v3.15.5 — 울트론 2A/3A 드론은 이제 RevealMainSchemeAEffect 가 플레이어 수와 무관하게 처리한다
            //   (예전에는 1인만 대체 처리하고 2인은 드론이 아예 나오지 않았다).
            // v3.11.1 — 원작 RRG: 메인 음모 진행(1B→2B→3B)과 빌런 단계 진행(I→II→III)은 완전히 독립이다.
            //  메인 음모가 완료되어도 빌런·체력·상태는 그대로 남는다(v1.8.3~v3.11의 강제 전환이 버그).
            //  빌런 단계는 빌런이 격파될 때(VillainDefeated) 또는 카드 문구가 명시할 때만 넘어간다
            //  (예: 캉 11001 'When Defeated: Advance the main scheme to stage 2' → V192Kang·KangDuo,
            //   로키 21165 1B 'When Loki is defeated, advance to a random set-aside Loki villain').
            Ui.Refresh();
        }

        /// <summary>
        /// v3.15.5 — 2A/3A 단계의 "공개될 때" 효과.
        /// 시나리오의 main 목록에는 B 코드만 있어 A 카드(01117a·01138a·01139a)가 실제로 공개되지 않는다.
        /// 완료된 단계(completed)로 다음 A 단계를 알아내 그 효과를 한 번 실행한다.
        /// </summary>
        private void RevealMainSchemeAEffect(string completed)
        {
            if (string.IsNullOrEmpty(completed)) return;
            switch (completed)
            {
                case "01116b":   // 클로: 지하 거래 1B 완료 → 비밀 회동 2A (01117a)
                    Say("비밀 회동 (2A): 조우 덱에서 하수인이 버려질 때까지 버립니다.");
                    SetupKlaw1BMinion(true);   // "첫 번째 플레이어와 교전" — 플레이어 수와 무관하게 1장
                    break;

                case "01137b":   // 울트론: 진홍색 두건 1B 완료 → NORAD 공격 2A (01138a)
                case "01138b":   // 울트론: NORAD 공격 2B 완료 → 종말의 카운트다운 3A (01139a)
                    Say($"{MainScheme.Name} 공개: 각 플레이어는 덮 맨 위 카드를 뒷면 드론으로 놓습니다.");
                    ForEachPlayer(p => PutDroneIntoPlay(MainScheme.Name));
                    break;

                case "04112":    // v3.15.7 — 졸라: 졸라 박사의 섬 1B 완료 → 미친 박사 2A (04113b)
                    //  "공개될 때: 각 플레이어는 조우 덱과 조우 버린 카드 더미에서 하수인 1장을 찾아 공개합니다."
                    Say("미친 박사 (2A): 각 플레이어가 조우 덱·버린 더미에서 하수인을 찾아 공개합니다.");
                    ForEachPlayer(p =>
                    {
                        if (GameEnded) return;
                        using (As(p))
                        {
                            Card m = Wave2SearchEncounter("하수인 찾기", d => d.Kind == CardType.Minion);
                            if (m == null) { Say($"{p.Label}: 찾을 하수인이 없습니다."); return; }
                            Say($"{p.Label}: {Josa.QEul(m.Name)} 찾아 공개합니다.");
                            // 웨이브2 재검사 — 원문이 "reveals it"이라 공개 경로로 해결한다(쇄도·취소 난입 포함).
                            BeginRevealScope();
                            try { ResolveEncounter(m); }
                            finally { EndRevealScope(); }
                        }
                    });
                    Shuffle(EncounterDeck);
                    break;

                case "60161b":   // 구간63 E4 — 킹핀: 킹의 도박수 1B 완료 → 최종 국면 2A (60162a)
                    W113MainSchemeRevealed(NewCard("60162a"));
                    break;

                case "04128":    // v3.15.7 — 레드 스컬: 레드 스컬의 부상 1B 완료 → 새로운 세계 하이드라 2A (04129b)
                    //  "공개될 때: 부가 음모 덱 맨 위 카드를 공개해 플레이에 놓습니다."
                    if (Scenario != null && Scenario.Setup == "red_skull")
                        RevealSideSchemeFromDeck("새로운 세계 하이드라 (2A)");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// v3.8.4 — 이 위협 제거가 조우 측(조우 카드·빌런·시나리오) 효과인가.
        /// 위기 아이콘의 차단을 받지 않는 쪽을 가른다.
        /// </summary>
        public bool IsEncounterThreatRemoval(ThreatRemovalSource via)
        {
            return via == ThreatRemovalSource.Encounter || InEncounterEffect;
        }

        /// <param name="via">위협을 제거한 출처. 기본은 <see cref="ThreatRemovalSource.Direct"/>(저지 아님)이며,
        /// 히어로의 저지만 <see cref="ThreatRemovalSource.HeroThwart"/> 로 넘긴다(전세 역전 15015 반응 조건).</param>
        /// <summary>정리4 묶음A 근사15 — PlaceThreat과 같은 출처 카드 인자.</summary>
        public void RemoveThreat(Card scheme, int amount, string source = null,
                                 ThreatRemovalSource via = ThreatRemovalSource.Direct,
                                 Card sourceCharacter = null, Card sourceCard = null)
        {
            if (sourceCard != null && !ReferenceEquals(sourceCard, CurrentEffectSourceCard))
            {
                using (EffectScope(sourceCard))
                    RemoveThreatCore(scheme, amount, source, via, sourceCharacter);
                return;
            }
            if (sourceCard == null && CurrentEffectSourceCard == null && ResolvingEventCard == null &&
                CurrentResolvedSourceCard == null)
            {
                Card resolved = ResolveSourceCardUnique(source);
                if (resolved != null)
                {
                    using (PushResolvedSource(resolved))
                        RemoveThreatCore(scheme, amount, source, via, sourceCharacter);
                    return;
                }
            }
            RemoveThreatCore(scheme, amount, source, via, sourceCharacter);
        }

        private void RemoveThreatCore(Card scheme, int amount, string source = null, ThreatRemovalSource via = ThreatRemovalSource.Direct, Card sourceCharacter = null)
        {
            if (scheme == null || amount <= 0) return;
            // Wave 11 중앙 검수·정리4 묶음A 근사15 — 교통 체증(60189): 차량 장착
            // 캐릭터가 제거하는 위협은 교통 체증에서. 출처 캐릭터 미지정 호출부도 도출한다.
            if (sourceCharacter == null) sourceCharacter = ThreatSourceCharacter(source);
            if (sourceCharacter != null) scheme = W113TrafficJamRedirect(scheme, sourceCharacter);
            // Wave 11 중앙 검수 — [[저지]] 이벤트로 제거하면 출처를 히어로 저지로 본다
            //   (잠복 61014 +2 · 스파이더우먼 61016 등 via 판정 공용).
            // 정리2 묶음1 — 이벤트가 아닌 (저지) 라벨 능력(업그레이드·서포트·아이덴티티)도
            //   같은 공용 판정(CurrentAbilityIsThwart)으로 히어로 저지로 본다. 호출처가
            //   Direct로 넘겨도 순찰·저지 차단이 적용된다. 저지 라벨이 없는 직접 제거
            //   (팔콘 등)는 그대로 Direct라 순찰을 우회한다.
            if (via == ThreatRemovalSource.Direct && !InEncounterEffect &&
                (CurrentEventAbilityIsThwart ||
                 CurrentAbilityIsThwart))
                via = ThreatRemovalSource.HeroThwart;
            // 구간5B — 순찰: 저지 분류(기본 저지·저지 이벤트·저지 능력)의 메인 음모 위협 제거는
            // 후보 선택을 우회한 경로(케이블 화살 04008 등)에서도 막는다. 저지가 아닌 직접 제거는 통과.
            if ((via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                (scheme == MainScheme || W113IsProtectionScheme(scheme)) && PatrolBlocksMainAgainstActive() &&
                // 구간27 E3 — 27186b 순찰 무시는 영웅 기본 저지만(동료·저지 이벤트 제외).
                !(SmIgnorePatrol && via == ThreatRemovalSource.HeroThwart && source == "기본 저지") &&
                !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart && !(W73IgnoresGuardPatrol && via == ThreatRemovalSource.HeroThwart) &&
                !(sourceCharacter != null && sourceCharacter.Def != null &&
                  (sourceCharacter.Def.Code == "29034" || sourceCharacter.Def.Code == "32002") &&
                  !IsTextBlanked(sourceCharacter)) &&   // 와스프 동료는 순찰 무시
                !IsEncounterThreatRemoval(via))
            {
                Say("순찰: 교전 중인 하수인이 있어 메인 음모를 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // 구간5B — 바론 제모(03028): 저지 분류면 전부 막는다(기본 저지·저지 특성 이벤트·
            // 저지 분류 능력). 동료 저지(AllyThwart)와 저지가 아닌 직접 제거는 막지 않는다.
            if (via == ThreatRemovalSource.HeroThwart && ThwartBlockedByZemo &&
                !IsEncounterThreatRemoval(via))
            {
                Say("바론 제모와 교전 중이라 저지할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // Wave 10 — 위협 제거 차단(헬스키친을 지켜라·법률 실무·썬더볼츠·파토스를 구현하라).
            if (W103ThreatRemovalBlocked(scheme) || W104ThreatRemovalBlocked(scheme, via) ||
                W106BlocksThreatRemoval(scheme, via) || W111ThreatRemovalBlocked(scheme, via, sourceCharacter))   // Wave 11 — 감각 집중: 데어데블/맷 머독만 제거 가능
            {
                Say($"{scheme.Name}: 지금은 이 음모의 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.16.10 — 임무 부가 음모는 저지로 위협을 제거할 수 없다(임무 수행만 예외).
            if (W83BlocksThreatRemoval(scheme))
            {
                Say("임무 부가 음모는 저지로 위협을 제거할 수 없습니다. (임무 수행으로만)");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.16.10 — 제국의 심장·폭군의 왕좌: 프렐레이트가 플레이에 있는 동안 위협 제거 불가.
            if (scheme.Def != null && (scheme.Def.Code == "45104a" || scheme.Def.Code == "45104b" || scheme.Def.Code == "45105a") &&
                !IsTextBlanked(scheme) && W83PrelateInPlay)
            {
                Say($"{scheme.Name}: 프렐레이트 하수인이 플레이에 있는 동안 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.16.9 — 림보의 지배자(45055): 벨라스코(45054)가 플레이에 있는 동안 위협을 제거할 수 없다.
            if (scheme.Def != null && scheme.Def.Code == "45055" && !IsTextBlanked(scheme) &&
                Minions.Any(m => m != null && m.Def != null && m.Def.Code == "45054"))
            {
                Say("림보의 지배자: 벨라스코가 플레이에 있는 동안 이 음모의 위협은 제거되지 않습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 47003 쇼핑 삼매경 — 히어로·동료로는 위협을 제거할 수 없다(일상 행동으로만).
            if (scheme.Def != null && scheme.Def.Code == "47003" && !IsTextBlanked(scheme) &&
                (via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart))
            {
                Say("쇼핑 삼매경: 히어로·동료로는 이 음모의 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // v3.16 — 플레이어 부가 음모(테크노바이러스 정화) · 과거로 되돌리기(40033)의 제거 제한.
            string w71Block = W71ThreatRemovalBlock(scheme, via, source);   // 웨이브7 검수·정리4 묶음A — 출처 행위자까지 본다
            if (w71Block != null)
            {
                Say(w71Block);
                Ui.Sound(SoundKind.Deny);
                return;
            }
            // 웨이브5 확인 필요 4 — "저지할 수 없다"는 기본 저지만이 아니라 저지 능력·저지 이벤트로
            //   위협을 제거하는 것 전부다(자원봉사 27133 "You cannot thwart this scheme",
            //   실물 크기 미끼 27142 "The engaged player cannot thwart side schemes").
            //   저지가 아닌 직접 제거(Direct)와 조우 효과(Encounter)는 막지 않는다.
            //   기본 저지 쪽 사전 차단은 PlayerActions 에 그대로 있어 소진 전에 걸린다.
            if ((via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                !IsEncounterThreatRemoval(via) && scheme.Def != null)
            {
                // 웨이브6 검수 B — 가차없는 로봇들(32108): 센티넬과 교전 중 이 음모 저지 불가.
                if (W6RelentlessBlocksThwart(scheme))
                {
                    Say("가차없는 로봇들: 센티넬과 교전 중이라 이 음모를 저지할 수 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
                if (scheme.Def.Code == "27133" && !IsTextBlanked(scheme))
                {
                    Say("자원봉사: 이 음모에는 저지할 수 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
                if (SideSchemes.Contains(scheme) &&
                    Minions.Any(m => m.Def != null && m.Def.Code == "27142" && m.EngagedWith == Active && !IsTextBlanked(m)))
                {
                    Say("실물 크기 미끼: 교전 중이라 부가 음모를 저지할 수 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                    return;
                }
            }
            // v3.15 — 모조매니아: 스파이럴 [[도주]] 면의 메인 음모 · 범죄 현장 수사의 다른 음모.
            if (IsMojoMania && W66BlocksThreatRemoval(scheme)) return;
            // v3.3 — 베놈 고블린 메인 음모 3장(어느 음모든 위협을 제거한다).
            if (IsVenomGoblin && SmMains.Contains(scheme)) { SmRemoveMainThreat(scheme, amount, source, via); return; }
            // v3.0 — 타워 디펜스 메인 음모 2장(위협이 0이 되어도 단계가 완료되지 않는다).
            if (IsTowerDefense && TdSchemes.Contains(scheme)) { TdRemoveThreat(scheme, amount, source, via); return; }
            // 구간35 P8 — 요원 스킬(37013)은 기본 저지·저지 이벤트만이 아니라
            //  업그레이드·서포트·아이덴티티의 (저지) 능력에도 제시한다. 이벤트 해결 중에는
            //  결제 시점(W65AfterEventPayment)에 이미 제시했으므로 중복 제시하지 않는다.
            if (via == ThreatRemovalSource.HeroThwart && ResolvingEventCard == null &&
                source != "기본 저지" && amount > 0)
                W65OfferOperativeSkill(ref amount);
            amount = ApplyEventThreatBonus(amount, source);
            amount += W114StakeoutBonus(scheme, via);   // Wave 11 구간 D — 잠복(61014) 장착 음모 저지 +2
            // 인질(07005 등): "저지로는" 제거할 수 없다 — 저지가 아닌 직접 제거는 막지 않는다.
            if (IsWreckingCrew && CrewSchemes.Contains(scheme) &&
                (via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                scheme.Attachments.Any(a => (a.Def.Code == "07005" || a.Def.Code == "07021" || a.Def.Code == "07036" || a.Def.Code == "07050") && !IsTextBlanked(a)))   // 구간9 근사 — 본문 무효 인질은 저지를 막지 않음
            {
                Say($"인질: '{scheme.Name}'에서는 저지로 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // 구간11 재검수 A — 음모 자체의 위협 제거 차단(01139b·10027·27102/27107·
            // W5F/Mts/Gmw)은 후보 필터와 같은 공용 판정으로 막는다.
            string schemeBlock = ThreatRemovalSchemeBlockReason(scheme);
            if (schemeBlock != null)
            {
                Say(schemeBlock);
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // v3.8.4 — 원작 RRG 1.8: 위기 아이콘은 **플레이어 카드**에 의한 메인 음모 위협 제거만 막는다.
            //  "threat cannot be removed from the main scheme by player cards… Abilities on encounter cards are not affected."
            //  → 조우 카드·빌런·시나리오 효과(ThreatRemovalSource.Encounter 또는 조우 효과 범위)는 통과한다.
            // 27186 망막 디스플레이의 위기 무시는 기본 저지만이다(저지 이벤트·능력에는 적용 없음).
            bool smBasicThwartIgnoresCrisis = SmIgnoreCrisis && via == ThreatRemovalSource.HeroThwart && source == "기본 저지";
            if ((scheme == MainScheme || W113IsProtectionScheme(scheme)) && CrisisInPlay && !MtsIgnoreCrisis && !smBasicThwartIgnoresCrisis && !IsEncounterThreatRemoval(via) && !Wave4IgnoresCrisis && !W6IgnoresCrisis && !W73IgnoreCrisisThisThwart)   // 구간41 E1 — 타고난 비행·'풀' 점검   // 위상 상태 섀도우캣은 위기 무시(웨이브6 검수 A)
            {
                Say("위기 아이콘 때문에 플레이어 카드로는 메인 음모의 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            // v2.8 — 자매의 경쟁(18025)은 가모라만, 클린타르의 광란(20024)은 공생체가 있는 동안 제거 불가.
            if (Wave3BlocksThreatRemoval(scheme, via)) return;
            // v3.14.3 — 전면 파괴(10027): 어보미네이션이 플레이 영역에 있는 동안 이 음모에서 위협을 제거할 수 없다.
            // 구간18 A5 — 클린타르의 광란(20024): 공생체 적이 있으면 후보에서 제외
            if (scheme.Def != null && scheme.Def.Code == "20024" && !IsTextBlanked(scheme) &&
                (Minions.Any(m => HasTrait(m, "Symbiote")) || HasTrait(Villain, "Symbiote"))) return;
            // 전면 파괴(10027)·도발적인 위압(27102)·무력 돌격 방벽(27107)·대규모 절도(W5F)·
            // MTS·GMW 차단은 위 ThreatRemovalSchemeBlockReason 공용 판정으로 이미 막았다.
            // 구간54 A5 — 거세지는 저항은 저지 이벤트/능력에도 붙는다(차단 검사를 지난 뒤 제시).
            amount += W99SynergyThwartEventBonus(scheme, amount);
            // 웨이브5 재검사 D — 27177 나무 위의 고양이: 이 음모를 저지하는 추가 비용(간접 피해 2).
            // 기본 저지·동료 저지·저지 이벤트/능력 모두 저지 출처로 들어온다.
            if (scheme.Def != null && scheme.Def.Code == "27177" && scheme.Threat > 0 && !IsTextBlanked(scheme) &&
                (via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart))
            {
                Say("나무 위의 고양이: 저지 추가 비용으로 간접 피해 2점을 받습니다.");
                AssignDamage(2, "나무 위의 고양이");
                if (GameEnded) return;
            }
            // 구간40 E4 — 기본 저지뿐 아니라 (저지) 이벤트·능력도 "저지했다"로 센다(40173).
            if (via == ThreatRemovalSource.HeroThwart) W72NoteHeroBasic(false);
            // v1.9.4 — 이번 제거로 위협이 0이 되었는가(전세 역전 15015 반응 조건).
            bool cleared = false;
            int removedNow = 0;
            if (W113IsProtectionScheme(scheme))
            {
                // 구간62 E1 — 보호비 갈취 위협 정본은 음모 카드 Threat, Game.Threat는 거울.
                int real = Math.Min(amount, scheme.Threat);
                removedNow = real;
                scheme.Threat -= real;
                if (W113ProtectionSchemes.Count > 0) Threat = W113ProtectionSchemes[0].Threat;
                cleared = real > 0 && scheme.Threat <= 0;
                Say($"메인 음모 '{scheme.Name}'에서 위협 {real} 제거 → {scheme.Threat}/{W113ProtectionThreatCap(scheme)}" + (source != null ? $" ({source})" : ""));
                // 2026-12-26 2차 — 실제로 제거된 양을 "-N" 으로 보낸다(UI 가 푸른 별모양 배지로 띄운다).
                Ui.Animate(AnimKind.Flash, scheme.Uid, real > 0 ? "-" + real : null);
                if (cleared) W111OnLastThreatRemoved(scheme, via);
            }
            else if (scheme == MainScheme)
            {
                int real = Math.Min(amount, Threat);
                removedNow = real;
                Threat -= real;
                cleared = real > 0 && Threat <= 0;
                Say($"메인 음모에서 위협 {real} 제거 → {Threat}/{MainSchemeMax}" + (source != null ? $" ({source})" : ""));
                // 2026-12-26 2차 — 실제로 제거된 양을 "-N" 으로 보낸다(UI 가 푸른 별모양 배지로 띄운다).
                Ui.Animate(AnimKind.Flash, MainScheme.Uid, real > 0 ? "-" + real : null);
                // 구간61 E2 — 메인 음모 마지막 위협 제거도 감각 난입(60002/60003) 대상이다.
                if (cleared) W111OnLastThreatRemoved(MainScheme, via);
                // v3.16.14 — 바트록 메인 음모: 마지막 위협 제거 시 진행/구출/승리.
                if (cleared && W92HandleMainSchemeCleared()) return;
                // v3.7 (3-2) — 마지막 위협을 제거하면 진행하는 단계(사라진 밀라노 1B · 박물관에서 길을 잃다 2B).
                if (cleared && GmwHandleMainSchemeThreshold()) return;
            }
            else
            {
                int real = Math.Min(amount, scheme.Threat);
                removedNow = real;
                scheme.Threat -= real;
                // 구간11 근사6 — 음모 목록에 든 다른 시간대 3B는 그 시간대 위협과 동기화한다.
                if (KangTimeSplit) foreach (KangZoneState kz in KangZones)
                    if (kz != null && kz.Scheme == scheme) kz.Threat = scheme.Threat;
                cleared = real > 0 && scheme.Threat <= 0;
                Say($"{scheme.Name}에서 위협 {real} 제거 → {scheme.Threat}/{SideSchemeBaseThreat(scheme)}" + (source != null ? $" ({source})" : ""));
                // 2026-12-26 2차 — 실제로 제거된 양을 "-N" 으로 보낸다(UI 가 푸른 별모양 배지로 띄운다).
                Ui.Animate(AnimKind.Flash, scheme.Uid, real > 0 ? "-" + real : null);
                // 구간61 E2 — 마지막 위협 제거 난입은 반응·격파 정리보다 먼저 제시한다.
                if (cleared) W111OnLastThreatRemoved(scheme, via);
                // 구간44 E1 — 유전자 풀 위협이 9 미만으로 내려가면 병사 체력 +3 환원·격파.
                if (real > 0) W83AfterThreatRemoved(scheme, real);
            }
            Ui.Sound(SoundKind.Thwart);
            if (!GameEnded && IsMojoMania) W66AfterThreatRemoved(scheme, cleared);   // v3.15 스파이럴 추적
            // v3.4 — 감시(30019): 저지로 이 장착 음모에서 위협이 제거되면 버리고 다른 음모에서 같은 양 제거.
            // 웨이브5 재검사 — 동료 저지도 "저지로 제거"에 포함되고, 히어로 난입이라
            //   조종자가 히어로 형태일 때만, 선택 난입이라 묻고 다른 음모도 고른다.
            if ((via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                removedNow > 0 && scheme.Attachments.Any(a => a.Def.Code == "30019" && !IsTextBlanked(a)))
            {
                Card ow = scheme.Attachments.First(a => a.Def.Code == "30019" && !IsTextBlanked(a));
                PlayerState owOwner = ow.Owner ?? Active;
                var others = new List<Card>();
                if (MainScheme != null && MainScheme != scheme && Threat > 0) others.Add(MainScheme);
                others.AddRange(VisibleSideSchemes().Where(sc => sc != scheme && sc.Threat > 0)); // 구간11 재검수 B: 3B 중복 제외
                if (owOwner.Form == Form.Hero && others.Count > 0)
                {
                    var ask = new ChoicePrompt { Title = "감시", Message = $"감시를 버리고 다른 음모에서 같은 양({removedNow})의 위협을 제거할까요?", PreviewCode = "30019", Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다" };
                    ask.Add("사용한다");
                    if (Choose(ask) == 0)
                    {
                        Card other = others.Count == 1 ? others[0] : PickSchemeList("감시 — 다른 음모", others);
                        if (other != null)
                        {
                            DiscardFromPlay(ow, "감시");
                            int amt = Math.Min(removedNow, other == MainScheme ? Threat : other.Threat);
                            Say($"감시: {other.Name}에서 위협 {amt} 제거");
                            RemoveThreat(other, amt, "감시");
                        }
                    }
                }
            }
            // v3.16 — 감시(40055, 재판): 장착된 음모에서 저지로 위협이 빠지면 다른 음모에서 같은 양.
            if ((via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                removedNow > 0 && scheme.Attachments.Any(a => a.Def.Code == "40055" && !IsTextBlanked(a)))
                W71OfferOverwatch(scheme, removedNow);
            // 47014 매복 — 히어로 저지가 마지막 위협을 제거했는지 기록한다(이벤트 저지 뒤 반응 판정용).
            if (via == ThreatRemovalSource.HeroThwart && removedNow > 0 && cleared) W84HeroThwartClearedPending = true;
            // v1.9.4 — 전세 역전(15015): 당신의 히어로가 저지해 위협을 모두 제거한 순간에만 반응 창을 연다.
            // (기본 저지 · (저지) 히어로 이벤트/능력. 동료 저지·저지가 아닌 직접 제거/격파는 창이 없다.)
            // 위협이 이미 0이면 다시 묻지 않는다.
            if (cleared && via == ThreatRemovalSource.HeroThwart && source != "테스트 모드")
                V194OfferTotalDomination(scheme, source, via);
            // v3.8 — 정의 실현(22014): 히어로가 저지해 음모의 마지막 위협을 제거한 뒤 히어로 준비.
            if (!GameEnded && cleared && via == ThreatRemovalSource.HeroThwart && source != "테스트 모드")
                V38OfferJusticeServed();
            // v3.4 — 노바 포스 해방: 음모에서 마지막 위협을 제거했을 때.
            // 웨이브5 재검사(28006) — "Nova removes the last threat"라 동료 저지·조우 효과로
            //   마지막 위협이 사라진 경우는 발동하지 않는다.
            if (!GameEnded && cleared && source != "테스트 모드"
                && via != ThreatRemovalSource.AllyThwart && via != ThreatRemovalSource.Encounter)
                W5FOnVictoryTrigger(Active);
            // v3.3 — 사회봉사 27176/27178의 강제 반응.
            if (!GameEnded && removedNow > 0 && scheme.Def.Code == "27176" && via == ThreatRemovalSource.HeroThwart)
            {
                var pcs = new ChoicePrompt { Title = "골목 강도", PreviewCode = "27176", Cancelable = false };
                pcs.Add("[physical] 자원 1개를 소비한다");
                pcs.Add("손에서 무작위 카드 1장을 버린다");
                if (Choose(pcs) == 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "골목 강도",
                        Message = "[physical] 자원 1개를 소비하세요.",
                        Cost = 1,
                        RequireMix = "p",
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(BuildPaymentOptions(null));
                    PaymentResult pay = Pay(req);
                    if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) SmDiscardRandomFromHand("골목 강도");
                    else ApplyPayment(pay, 1);
                }
                else SmDiscardRandomFromHand("골목 강도");
            }
            if (!GameEnded && removedNow > 0 && scheme.Def.Code == "27178")
            {
                Say($"부하들의 강도: 위협 {removedNow}만큼 메인 음모에 위협을 놓습니다.");
                PlaceThreat(MainScheme, removedNow, "부하들의 강도");
            }
            // v3.3 — 끝의 빛(함정!) 마지막 위협 — 매복! 후 추격!으로 뒤집는다.
            if (!GameEnded && cleared && (scheme.Def.Code == "27102a" || scheme.Def.Code == "27102b"))
            {
                if (scheme.Def.Code == "27102a") SmLightAtTheEndLastThreat(scheme);
                else Win("끝의 빛에서 탈출했습니다!");
                Ui.Refresh();
                return;
            }
            // 웨이브2 재검사 — 기본 위협 0인 대혼란(04144)·깨어난 잠자는 자(04140)도
            //  위협이 0이 되면 격파된다(RRG Defeat). 04140은 CompleteSideScheme의
            //  '잠자는 자가 있는 동안 이탈 불가' 가드가 따로 막는다.
            // Wave 11 중앙 검수 — 스파이더우먼(61016): 기본 저지만이 아니라 저지 이벤트·능력으로
            //   위협을 실제로 제거한 뒤에도 팔다리 카운터를 놓는다(기본 저지 호출부는 제거).
            if (!GameEnded && removedNow > 0 &&
                (via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart))
                // 구간64 A2 — 저지한 캐릭터(동료 저지면 그 동료)를 넘긴다.
                // (저지) 라벨 능력은 RRG상 아이덴티티가 한 저지라 Identity가 맞다.
                W114AfterCharacterThwarts(sourceCharacter ?? Identity);
            if (!GameEnded && removedNow > 0) W111AfterThreatRemoved(scheme, removedNow, via, sourceCharacter);   // Wave 11 — 킹핀 밑에서 자람 반응
            if (!GameEnded && removedNow > 0) W113AfterThreatRemoved(scheme, removedNow);   // Wave 11 — 붕괴하는 다리(60180) 위협 1개 되놓기
            if (W102AfterThreatRemoved(scheme, cleared)) { Ui.Refresh(); return; }   // Wave 10 — 편 가르기(56128a) 마지막 위협 제거 뒤 뒤집기
            bool w95EmpathyDone = W95AfterThreatRemoved(scheme, removedNow);   // Wave 9 — 공감의 표시(51017)
            if (!GameEnded && !w95EmpathyDone && scheme != MainScheme && scheme.Threat <= 0 &&
                !(scheme.Def != null && scheme.Def.Kind == CardType.MainScheme) &&   // 구간11 근사6 — 목록에 든 3B는 저지로 격파되지 않는다
                (scheme.Def.BaseThreat > 0 || scheme.Def.Code == "04144" || scheme.Def.Code == "04140"))
            {
                // v3.12 — 영속(Permanent) 부가 음모(세계를 삼키다 34030)는 격파되지 않는다.
                // 웨이브6 검수 B — 무관용 작전(32104)은 센티넬의 밤(32087b)이 있으면 영속을 얻는다.
                // 구간40 E1 — 손아귀(40168a)는 영속이어도 마지막 위협 제거 시 강제 반응으로 뒤집힌다.
                // 구간62 E3 — 신뢰 구축(60113a)도 영속이지만 "격파될 때" 뒤집히는 것이
                // 시나리오 승리 경로라 격파를 막으면 토큰을 얻을 수 없다.
                if ((scheme.Def.Permanent && scheme.Def.Code != "40168a" && scheme.Def.Code != "60113a") || (scheme.Def.Code == "32104" && W6OztPermanent)) Say($"{Josa.Eun(scheme.Name)} 영속이라 격파되지 않습니다.");
                else CompleteSideScheme(scheme, via);   // 웨이브7 확인 필요 4 — 케이블 본인 격파 판정용 출처 전달
            }
            // v2.7 — 박물관 탈출 3B: 메인 음모 위협이 0이 되면 플레이어들이 승리한다.
            if (!GameEnded && scheme == MainScheme && GmwHandleMainSchemeThreshold()) return;
            // 구간62 E8 — 선두(60129a): 저지 등 어떤 경로로든 메인 음모 위협이
            // 0이 되면 나란히로 뒤집힌다(빌런 피해 대체 경로만 보던 문제).
            if (!GameEnded && scheme == MainScheme && Threat <= 0) W113CheckOutFrontFlip();
            Ui.Refresh();
        }

        private void CompleteSideScheme(Card scheme, ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            // 봇 전 조합(2026-12-26) — 이미 플레이를 떠난 부가 음모(시간의 문이
            // 조우 덱으로 돌아간 뒤 같은 위협 제거가 다시 적용되는 경우 등)는
            // 격파를 다시 실행하지 않는다. 재실행하면 목적지에 같은 인스턴스가
            // 두 번 들어가 복제된다.
            if (scheme == null || (!SideSchemes.Contains(scheme) && !TdSchemes.Contains(scheme) &&
                scheme.Zone != Zone.Play))
                return;
            // v3.15.7 — 깨어난 잠자는 자(04140): '잠자는 자'가 플레이에 있는 동안 플레이를 떠날 수 없다.
            if (scheme.Def != null && scheme.Def.Code == "04140" && !GameEnded &&
                Minions.Any(m => m != null && m.Def != null && m.Def.Code == "04130" && !IsTextBlanked(m)))
            {
                Say("깨어난 잠자는 자: '잠자는 자'가 플레이에 있는 동안 이 음모는 플레이를 떠날 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
                return;
            }
            // 전수조사 구간9 — 렉킹 크루 부가 음모는 해당 빌런이 있는 동안 이탈할 수
            // 없어 격파되지 않는다. 격파 훅(미행 등)보다 먼저 여기서 끊어야 위협 0마다
            // 격파 반응이 오발하지 않는다(공식 재정: Followed는 이 시나리오에서 무효).
            if (IsWreckingCrew && CrewSchemes.Contains(scheme) && !IsTextBlanked(scheme))   // 구간9 재검수 — 본문 무효면 이탈 가능
            {
                scheme.Threat = 0;
                Say($"{Josa.QEun(scheme.Name)} 해당 빌런이 플레이 영역에 있는 동안 격파되지 않습니다.");
                Ui.Refresh();
                return;
            }
            // 음모 격파자 추적 — 격파가 확정된 이 시점의 출처를 기록한다.
            //  핸들러(04070 등)는 LastSchemeDefeatCredit 를, 아래 장착물 반환(04107)은
            //  중첩 격파에 흔들리지 않게 지역 변수 사본을 쓴다.
            PlayerState schemeDefeatCredit = CurrentDefeatCredit();
            LastSchemeDefeatCredit = schemeDefeatCredit;
            // 큰 작업 1번 — 격파 출처 카드/캐릭터도 함께 확정한다.
            LastSchemeDefeatSourceCard = ResolvingEventCard ?? CurrentEffectSourceCard ?? CurrentResolvedSourceCard;
            LastSchemeDefeatSourceCharacter = ThreatSourceCharacter();
            // 구간13 — 와스프(13001a)용 격파 주체: 히어로 저지(기본 저지·저지 능력/이벤트)
            // 또는 해결 중인 이벤트일 때만. 동료 저지·직접 제거 서포트 효과는 제외된다.
            LastSchemeDefeatByIdentityOrEvent = schemeDefeatCredit != null &&
                (via == ThreatRemovalSource.HeroThwart || ResolvingEventCard != null);
            // v3.16.1 — 캠페인 플레이어 부가 음모(팀 결성 등)는 뒤집어 환경을 플레이에 놓는다.
            if (W72CampaignPssDefeated(scheme, schemeDefeatCredit, via)) return;
            // v3.16.1 — 스트라이프의 손아귀가 격파되면 뒤집어 '살아 있는 폭탄'을 공개한다.
            if (scheme.Def != null && scheme.Def.Code == "40168a" && IsStryfeScenario) { W72FlipGraspToBomb(); return; }
            // v3.16.10 — 제국의 심장 → 우뚝 솟은 성채 → 폭군의 왕좌 → 더는 자격이 없는(아포칼립스 시나리오).
            if (W83EmpireSchemeDefeatIntercept(scheme)) return;
            W111OnSideSchemeDefeated(scheme, schemeDefeatCredit);   // Wave 11 — 감각 업그레이드 난입·넬슨 앤 머독·은신 훈련(정리 전)
            W114AfterSideSchemeDefeated(scheme, schemeDefeatCredit, via);   // Wave 11 구간 D — 앨리어스 탐정사무소·잠복 증거(장착물 정리 전, 구간64 P1 저지 격파만)
            // v3.16 — 플레이어 부가 음모는 조우 흐름(장작 반환·조우 버린 더미)을 타지 않는다.
            if (scheme.Def != null && scheme.Def.Kind == CardType.PlayerSideScheme)
            {
                // 2026-12-16 — 기습(44051)은 플레이어 부가 음모에도 장착할 수 있어
                // 그 음모가 격파될 때도 난입을 묻는다(전에는 이 분기에서 빠져 안 떴다).
                W74AmbushOnSchemeDefeated(scheme);
                W71CompletePlayerSideScheme(scheme, schemeDefeatCredit);
                // 웨이브7 검수(40010) — 강제 기억상실은 격파 처리가 끝난 뒤의 히어로 반응이다.
                W71ForcedAmnesia(scheme);
                W71AfterSideSchemeDefeated(scheme, schemeDefeatCredit, via);
                if (schemeDefeatCredit != null) W113AfterCharacterDefeated(schemeDefeatCredit.Identity, scheme);   // Wave 11 구간 C — 피자 한 조각(60138b)
                return;
            }
            // 웨이브7 검수 — 케이블·그레이몰킨·임무 지휘관·강제 기억상실은 "격파된 뒤" 반응이라
            // 격파될 때 효과와 장착물·목적지 처리가 끝난 뒤(아래 끝부분)에 묻는다.
            W106LaborHostDefeated(scheme);   // Wave 10 — 장착된 과업을 승리 영역으로(장착물 정리 전)
            // 미행 — 장착된 음모가 격파될 때 적 하나에게 피해 4
            Card followed = scheme.Attachments.FirstOrDefault(a => a.Def.Code == "03032");
            if (followed != null)
            {
                scheme.Attachments.Remove(followed);
                followed.Host = null;
                DiscardFromPlay(followed, "미행");
                Card target = PickEnemy("미행 — 피해 4", true, true, true);   // 피해 효과는 공격이 아니다(경호 무시)
                if (target != null)
                {
                    Say($"미행: {Josa.Iga(scheme.Name)} 격파되어 {target.Name}에게 피해 4점");
                    Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
                    Ui.Pause(220);
                    DealDamage(target, 4, false, "미행", true);
                }
            }
            // v3.4 — 미행(30018): 장착된 음모가 격파될 때 적 하나에게 피해 4.
            Card followed2 = scheme.Attachments.FirstOrDefault(a => a.Def.Code == "30018");
            if (followed2 != null)
            {
                scheme.Attachments.Remove(followed2);
                followed2.Host = null;
                DiscardFromPlay(followed2, "미행");
                // 웨이브5 재검사 — 선택 난입이라 사용 여부를 묻는다.
                Card t2 = null;
                if (!IsTextBlanked(followed2))
                {
                    var askF = new ChoicePrompt { Title = "미행", Message = "장착된 음모가 격파됩니다. 적 하나에게 피해 4점을 줄까요?", PreviewCode = "30018", Mode = ChoiceMode.Interrupt, CancelLabel = "넘어간다" };
                    askF.Add("사용한다 — 피해 4");
                    if (Choose(askF) == 0) t2 = PickEnemy("미행 — 피해 4", true, true, true);
                }
                if (t2 != null)
                {
                    Say($"미행: {Josa.Iga(scheme.Name)} 격파되어 {t2.Name}에게 피해 4점");
                    Ui.Animate(AnimKind.HeroStrike, t2.Uid, "4");
                    Ui.Pause(220);
                    DealDamage(t2, 4, false, "미행", true);
                }
            }
            W74AmbushOnSchemeDefeated(scheme);   // 웨이브7 검수(44) — 44051 기습 난입
            // 구간12 근사3 — 11033 시간의 문: 격파 반응을 먼저 전부 발동시키고,
            //   버리는 대신 조우 덱에 섞는 것은 아래 목적지 처리에서 한다.
            SmWristNavigatorDefeated(scheme);   // 웨이브5 재검사 D — 27189 격파될 때 난입
            // v2.0 Phase 3 — "각 플레이어"(4.3 A) 격파 효과(2인). 처리되면 단일 플레이어 처리는 건너뛴다.
            bool duoDefeated = DuoEachPlayerSideSchemeDefeated(scheme);
            if (!duoDefeated)
            {
                OnWave1SideSchemeDefeated(scheme);
                OnWave1BSideSchemeDefeated(scheme);   // v3.5 — 09029 어둠의 차원을 열다(죽은 훅 복구)
            }
            // 전수조사 구간7 — 레드 스컬 부가 음모 버린 더미 라우팅은 2인 duo 처리
            //  (04142·04154)에서도 빠지지 않게 항상 실행한다(라우팅 전용 함수).
            OnWave2SideSchemeDefeated(scheme);
            // 봇 시뮬레이션 검수(2026-12-15) — 격파 핸들러는 위 OnWave1SideSchemeDefeated 의
            // 단일 디스패치(pack=null, 전 팩)가 전부 실행한다. 여기서 kang·gmw·CoreOnly·mojo 를
            // 다시 부르면 팩 미지정·gmw 핸들러가 두 번 실행돼 카드가 복제된다. 재호출 금지.
            // (2인 duoDefeated 인 경우도 마찬가지 — 각 플레이어 전용 처리가 핸들러를 대신한다.)
            W66BuildTheCaseInPlay();   // v3.15 사건 구성 — 부가 음모 격파마다 단서 카운터
            V192AfterSideSchemeDefeated(scheme);
            var names = new List<string>();
            // v3.8 — 우연한 만남(26034): 장착된 부가 음모가 격파되면 동료 1장을 찾아 손에 넣는다.
            V38TryChanceEncounter(scheme);
            // v2.0 Phase 3 (4.3 F) — 뒤틀린 현실(04135): 장착된 음모가 격파되면 첫 번째 플레이어에게 조우 카드 1장.
            // v3.15.7 — 1인에서도 발동한다(전에는 PlayerCount>1 조건 때문에 1인은 반응이 아예 없었다).
            // 웨이브2 재검사 — "deal the first player an encounter card"는 뒷면 지급이고
            //  (RRG DEAL), 같은 음모에 2장이 장착됐으면 장착 수만큼 각각 지급한다.
            int warped = scheme.Attachments.Count(a => a.Def.Code == "04135");
            if (warped > 0 && !GameEnded)
            {
                PlayerState first = PlayerCount > 1
                    ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))]
                    : Active;
                Say($"뒤틀린 현실: 첫 번째 플레이어에게 뒷면 조우 카드 {warped}장");
                for (int i = 0; i < warped; i++) Wave3GiveFacedownEncounter(first, "뒤틀린 현실");
            }
            foreach (Card a in scheme.Attachments.ToList())
            {
                a.Host = null;
                // v1.9.0 — '하이드라에게 붙잡히다'를 격파하면 그 아래 포로 동료를 구출로 기록한다.
                if (scheme.Def.Code == "04107" && a.Def.Kind == CardType.Ally)
                {
                    RescuedAllies.Add(a.Def.Code);
                    if (schemeDefeatCredit != null)
                        RescuedAlliesByPlayer.Add(
                            new KeyValuePair<int, string>(schemeDefeatCredit.Index, a.Def.Code));
                    Say($"구출: {a.Name} — 캠페인 기록에 남깁니다.");
                }
                // 고속도로 강도(01166) — "Return each facedown card here to its owner's hand."
                // 웨이브2 재검사 — 하이드라 감옥(04122)도 "return each ally beneath it to its
                // owner's hand"라 소유자에게 돌려준다(전에는 격파한 플레이어 손으로 전부 갔다).
                // 하이드라에게 붙잡히다(04107)는 반대로 "the player who defeated it takes
                // that ally into their hand"라 격파한 플레이어 손으로 간다(조우 효과 격파면
                // 격파자가 없어 Active 로 폴백).
                PlayerState cardOwner = (scheme.Def.Code == "01166" || scheme.Def.Code == "04122")
                    && a.Owner != null && Players.Contains(a.Owner)
                    ? a.Owner
                    : scheme.Def.Code == "04107" && a.Def.Kind == CardType.Ally
                        ? schemeDefeatCredit : null;
                // 웨이브6 검수 C — 포박!(32158)·바스티온의 계략(32169) 아래 뒷면 카드는 격파 시 손으로 돌아가지 않고 버린다.
                if ((scheme.Def.Code == "32158" || scheme.Def.Code == "32169") && a.FaceDown)
                {
                    PlayerState underOwner = a.Owner != null && Players.Contains(a.Owner) ? a.Owner : Active;
                    RemoveCardFromAllZones(a);
                    ResetCard(a);
                    a.FaceDown = false;
                    a.Zone = Zone.Discard;
                    if (!underOwner.Discard.Contains(a)) underOwner.Discard.Add(a);
                    Say($"'{scheme.Name}' 아래에 있던 카드를 버립니다.");
                    continue;
                }
                // 봇 검수(④) — 손으로 돌려주는 건 포로 문구가 있는 음모(01166·04122·
                // 04107·04028)와 뒷면으로 숨긴 카드뿐이다. 그 밖의 장착물(우연한 만남
                // 26034·뒤틀린 현실 04135·감시 등)은 호스트가 떠나면 버린다(RRG).
                // 전에는 전부 손으로 돌아가 업그레이드를 무한 재사용할 수 있었다.
                bool returnToHand = a.FaceDown
                    || scheme.Def.Code == "01166" || scheme.Def.Code == "04122"
                    || scheme.Def.Code == "04107" || scheme.Def.Code == "04028";
                if (!returnToHand)
                {
                    if (a.Def.Faction == Faction.Encounter) ToEncounterDiscard(a);
                    else DiscardFromPlay(a);
                    continue;
                }
                RemoveCardFromAllZones(a);
                ResetCard(a);
                a.FaceDown = false;
                // 코어 재검사 — 소유자가 탈락했으면 그 플레이어의 카드는 버린 더미로 간다
                // (RRG Player Elimination 4단계). 탈락한 플레이어의 손으로 되돌리지 않는다.
                if (cardOwner != null && cardOwner.Defeated)
                {
                    a.Zone = Zone.Discard;
                    if (!cardOwner.Discard.Contains(a)) cardOwner.Discard.Add(a);
                    Say($"{Josa.Eun(a.Name)} 소유자({cardOwner.Label})가 탈락해 버린 더미로 갑니다.");
                    continue;
                }
                a.Zone = Zone.Hand;
                if (cardOwner != null && cardOwner != Active)
                { if (!cardOwner.Hand.Contains(a)) EnterHand(cardOwner, a); }
                else if (!Hand.Contains(a)) EnterHand(Active, a);
                names.Add(a.Name);
                Say($"{Josa.Eul(a.Name)} {(cardOwner != null ? cardOwner.Label + "의 " : "")}손으로 되돌립니다.");
            }
            scheme.Attachments.Clear();
            SideSchemes.Remove(scheme);
            // 구간26 검수 A2 — 종탑을 지켜라(27079)가 격파돼 본문 무효가 풀리면
            // 종탑 상시 뒤집힘을 즉시 재검사한다(무효 중 카운터 0으로 울림에 머문 경우).
            if (scheme.Def != null && scheme.Def.Code == "27079") SmBellTowerConstantFlip();
            W5FRefreshEnemyHp();   // Wave 11 중앙 검수 — 조직 범죄(60174) 등 부가 음모 체력 보정 해제
            RefreshEnvironmentTraits();   // 웨이브2 재검사 — 초흡수 능력(04092) 격파 시 부여 특성을 즉시 거둔다
            // v3.0 — 매드 타이탄의 그림자: 헬라 부상 면 되돌리기 · 로키 부가 음모 효과.
            MtsAfterSideSchemeDefeated(scheme);
            // v2.7 — 승리 X 부가 음모는 승리 영역으로.
            // 웨이브6 검수 C — 격파 핸들러가 이미 승리 영역/버린 더미로 옮긴 음모(32144a·b·32145a)는 다시 넣지 않는다.
            if (!MtsTryScoreVictory(scheme) && !GmwTryScoreVictory(scheme) && !SmTryScoreVictory(scheme) &&
                !EncounterDiscard.Contains(scheme) && !VictoryDisplay.Contains(scheme) &&
                !_sideSchemeDiscard.Contains(scheme) &&
                // 구간62 E3 — 격파 핸들러가 뒤집어 캐릭터에 장착한 음모
                // (신뢰 구축 60113a→메리 워커 60113b)는 버리지 않는다.
                scheme.Host == null &&
                !SetAside.Contains(scheme))
            {
                // 구간12 근사3 — 11033은 버리는 대신 조우 덱에 섞는다(격파 반응은 위에서 이미 발동).
                if (!V311SideSchemeDefeatInterrupt(scheme)) ToEncounterDiscard(scheme);   // Wave 10 — 만인 대 만인(59041) 따로 빼 두기 유지
            }
            SmAfterSideSchemeDefeated(scheme);
            SmAfterBadPublicity();   // 웨이브5 재검사 D — 27174 부가 음모 격파 뒤에도 선택 반응
            // 구출한 동료의 음모는 게임에서 제거한다(원작). v3.15.7 — 히드라 감옥(04122)도 "게임에서 제거".
            if (scheme.Def.Code == "04107" || scheme.Def.Code == "04122")
            {
                EncounterDiscard.Remove(scheme);
                scheme.Zone = Zone.Removed;
            }
            // v1.9.0 — 노련한 수사관: 부가 음모 격파 뒤 소진 → 카드 1장.
            // 웨이브2 재검사 — "After a side scheme is defeated"라 격파한 플레이어가
            //  아니어도, 이 카드를 조종하는 각 플레이어가 반응할 수 있다(선 플레이어 순서).
            //  전에는 Active 플레이어의 것만 물었다.
            if (!GameEnded)
            {
                // 2026-12-26 — 선택 반응이라 공개 과정 중이면 강제 반응(격파될 때·
                // 동료 등장 강제 반응) 뒤로 연기한다(개량 저지와 같은 부류).
                Func<bool> skilledInvestigator = () =>
                {
                    foreach (PlayerState owner in LivingPlayersFromFirst())
                    {
                        if (GameEnded) break;
                        // 2026-12-24 전수조사 구간6: 히어로 반응이라 히어로 형태에서만 쓸 수 있다.
                        if (owner.Form != Form.Hero) continue;
                        using (As(owner))
                        {
                            Card inv = Play.FirstOrDefault(c => c.Def.Code == "04047" && !c.Exhausted && !IsTextBlanked(c));
                            if (inv == null) continue;
                            var ip = new ChoicePrompt
                            {
                                Title = "노련한 수사관",
                                Message = "부가 음모가 격파되었습니다. 노련한 수사관을 소진해 카드 1장을 뽑을까요?",
                                PreviewCode = "04047",
                                CancelLabel = "넘어간다"
                            };
                            ip.Add("뽑는다");
                            if (Choose(ip) == 0)
                            {
                                inv.Exhausted = true;
                                DrawToHand(1);
                            }
                        }
                    }
                    return true;
                };
                if (!TryDeferRevealResponse("노련한 수사관", "부가 음모가 격파된 뒤", skilledInvestigator))
                    skilledInvestigator();
            }
            // 웨이브7 검수 — "격파된 뒤" 반응(강제 기억상실·케이블·그레이몰킨·임무 지휘관).
            W71ForcedAmnesia(scheme);
            W71AfterSideSchemeDefeated(scheme, schemeDefeatCredit, via);
            W96AfterSideSchemeDefeated(scheme, schemeDefeatCredit);   // Wave 9 — 실크 센스
            if (schemeDefeatCredit != null) W113AfterCharacterDefeated(schemeDefeatCredit.Identity, scheme);   // Wave 11 구간 C — 피자 한 조각(60138b)
            Say($"부가 음모 '{scheme.Name}' 격파!");
            Ui.Animate(AnimKind.Banner, null, "부가 음모 격파!");
            Ui.Sound(SoundKind.Win);

            // "불멸의" 클로 — 격파되면 클로가 그 체력을 잃는다.
            if (scheme.Def.Code == "01127" && Villain != null)
            {
                // 잔존 근사 11 — +10은 게터 동적 보정이라 음모가 떠나면 자동 해제
                Say($"\"불멸의\" 클로 격파 — 클로의 최대 체력이 {Villain.MaxHp}로 줄어듭니다.");
                // 줄어든 최대 체력 이하로 남은 체력이 없으면 그 자리에서 격파된다
                if (!GameEnded && Villain.Damage >= Villain.MaxHp) WithMaxHpDefeatCredit(() => VillainDefeated(), schemeDefeatCredit);
            }

            if (names.Count > 0)
                Ui.Notify("카드 회수", $"{Josa.QIga(scheme.Name)} 격파되어 " + Josa.Eul(string.Join(", ", names)) + " 손으로 되돌려받았습니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 격파

        public void DefeatAlly(Card ally)
        {
            if (ally == null) return;
            // 구간10 판단5 — 신속 대응(08031) 판정용으로 격파 직전 조종자를 캡처한다.
            PlayerState allyController = Players.FirstOrDefault(pl => pl.Play.Contains(ally));
            // 봇 검수 — 이미 플레이를 떠난 동료를 다시 격파하지 않는다(이중 격파 방지).
            if (!AllPlay.Contains(ally) && !Minions.Contains(ally) &&
                (ally.Zone == Zone.Discard || ally.Zone == Zone.Victory ||
                 ally.Zone == Zone.EncounterDiscard || ally.Zone == Zone.Removed)) return;
            if (W115ValkyrieSave(ally)) return;   // Wave 11 구간 E — 발키리(62014) 격파 대체 난입
            // 구간60 E11 — "내 복수를 해줘!"(59024)·만인 대 만인(59041)은 격파 확정 뒤에만.
            int w106AvengeCount = ally.Attachments.Count(a => a.Def != null &&
                a.Def.Code == "59024" && !IsTextBlanked(a));
            // v3.16.14 — 경계 수준 강제 반응(결과 피해 제외)은 종전대로 먼저.
            if (!_w83ConsequentialDefeat && ally != null) W92OnCharacterDefeated(ally.Name);
            // 대기 3번 — 격파 경로에서도 초인 유괴가 구출 동료 구금실행보다 먼저다.
            if (AllyLeavesPlay(ally, "격파")) { _w83ConsequentialDefeat = false; Ui.Refresh(); return; }
            if (W93RescuedLeavesPlay(ally)) return;   // v3.16.14 — 구출 동료는 구금실 덱 맨 아래로
            if (ally != null && ally.Def != null && ally.Def.Code == "50091")
            {
                // 구출된 포로 — 승리 -1이라 격파되면 승리 영역으로 간다.
                DiscardAttachmentsOf(ally, "격파");
                RemoveCardFromAllZones(ally);
                ResetCard(ally);
                ally.FaceDown = false;
                ally.Zone = Zone.Victory;
                if (!VictoryDisplay.Contains(ally)) VictoryDisplay.Add(ally);
                Say("구출된 포로가 격파되었습니다 — 승리 영역으로 갑니다. (승리 -1)");
                W106AfterAllyDefeatedConfirmed(ally, allyController, w106AvengeCount);
                _w83ConsequentialDefeat = false;
                W92CheckCaptives();
                Ui.Refresh();
                return;
            }
            W83OnAllyDefeated(ally, _w83ConsequentialDefeat);   // v3.16.10 — 유전자 풀(결과 피해 제외)
            _w83ConsequentialDefeat = false;
            W74AllyDefeated(ally);   // 웨이브7 검수(44) — 도그풀·레이디 데드풀 격파 효과
            // v3.16.9 — 트레버 피츠로이(45026) · 위치파이어(45057): 공격해 동료를 격파한 뒤.
            W82AfterAllyDefeated(ally);
            if (ally != null) W66MoveCharacterThreat(ally);   // 39025b — 플레이를 떠나면 위협을 메인 음모로
            // v3.16.1 — 몰록 동료(40079)는 '승리 -1' — 격파되면 승리 영역으로 간다.
            if (ally != null && ally.Def != null && ally.Def.Code == "40079")
            {
                DiscardAttachmentsOf(ally, "격파");
                RemoveCardFromAllZones(ally);
                ResetCard(ally);
                ally.FaceDown = false;
                ally.Zone = Zone.Victory;
                if (!VictoryDisplay.Contains(ally)) VictoryDisplay.Add(ally);
                Say("몰록 동료가 격파되었습니다 — 승리 영역으로 갑니다. (승리 -1)");
                W106AfterAllyDefeatedConfirmed(ally, allyController, w106AvengeCount);
                W72CheckMorlocks();
                Ui.Refresh();
                return;
            }
            // 웨이브9 검수 — 승리 0 연결 동료(55063~55066)는 격파되면 승리 영역으로 간다.
            if (ally != null && ally.Def != null && ally.Def.HasVictory && ally.Def.VictoryValue == 0)
            {
                foreach (PlayerState pp in Players) pp.Play.Remove(ally);
                Play.Remove(ally);
                foreach (Card a in ally.Attachments.ToList()) DiscardFromPlay(a);
                ally.Attachments.Clear();
                ResetCard(ally);
                ally.Zone = Zone.Victory;
                if (!VictoryDisplay.Contains(ally)) VictoryDisplay.Add(ally);
                Say($"{Josa.Iga(ally.Name)} 격파되었습니다 — 승리 영역으로 갑니다. (승리 0)");
                Ui.Refresh();
                return;
            }
            W72CheckHope();          // v3.16.1 — 호프 서머스가 플레이를 떠나면 패배
            W72CheckMorlocks();      // v3.16.1 — 모록 공성전 2B: 몰록 동료가 없으면 패배
            W63AfterAllyLeavesPlay(ally);   // v3.12 사이클롭스(동료) — 피닉스 포스 파워 카운터 -2
            // v3.15.12 — MTS ★부스트(21109·21123·21149)가 보는 '이번 활성화에 격파된 아군 동료' 표시.
            if (ally != null && MtsInEnemyAttackStrike) MtsAllyDefeatedThisActivation = true;   // 구간20 P3 — 공격 피해 격파만
            // v3.15.12 — C22: 오딘(포로)이 격파되면 플레이어측 패배, 왕 면은 게임에서 제거.
            if (ally != null && (ally.Def.Code == "21139a" || ally.Def.Code == "21139b") && MtsOdinLeavesPlay(ally, true))
            {
                Play.Remove(ally);
                Ui.Refresh();
                return;
            }
            // 웨이브4 재검사 D — 코스모(21180b) 격파 시 게임에서 제거한다.
            if (ally != null && ally.Def.Code == "21180b" && MtsCosmoLeavesPlay(ally))
            {
                Play.Remove(ally);
                Ui.Refresh();
                return;
            }
            // v3.14.1 — 하수인의 공격으로 캐릭터가 격파되었는가(37026 · 37027 · 37028 판정).
            if (W65AttackingMinion != null) { W65AttackDefeatedCharacter = true; W65AttackDefeatedAlly = true; }   // 구간45 E5
            // v3.14.1 — 38011 카르마가 격파되면 조종한 동료를 하수인으로 되돌린다.
            if (ally != null && ally.Def != null && ally.Def.Code == "38011") W65KarmaLeavesPlay();
            // Wave 9 — 구원(51036) 동료 격파: 구원은 승리 영역, 하수인은 조우 버린 더미로.
            if (ally != null && W95RedeemedDefeated(ally)) { Ui.Refresh(); return; }
            // v3.12 — 정신 지배로 조종하는 하수인은 격파되면 조우 버린 카드 더미로 간다.
            if (ally != null && W63IsControlledAlly(ally))
            {
                Say($"{Josa.Iga(ally.Name)} 격파되었습니다.");
                W63DiscardControlledAlly(ally);
                Ui.Refresh();
                return;
            }
            // v3.10 — 프로젝트 와이드어웨이크: 적의 공격으로 동료가 격파되면 '무관용 작전' 아래에 뒷면으로.
            if (ally != null && W6InEnemyAttack && IsWideawakeScenario && AllPlay.Contains(ally)
                && W6AllyDefeatedByEnemy(ally))
            {
                Say($"{Josa.Iga(ally.Name)} 격파되었습니다.");
                Ui.Refresh();
                return;
            }
            if (ally != null && ally.Def.Code == "05002" && Play.Contains(ally) && OfferRedDaggerSave(ally)) return;
            W106AfterAllyDefeatedConfirmed(ally, allyController, w106AvengeCount);   // 구간60 E11
            // 타격감 — 여기부터는 격파 확정(목적지만 갈린다). 부서짐 연출을 이 시점에 낸다.
            if (ally != null) Ui.Animate(AnimKind.Defeat, ally.Uid, ally.Def != null ? ally.Def.Code : null);
            // v3.0 — 메이저 빅토리(21053): 격파될 때 아군 [[가디언]] 캐릭터 하나를 준비시킨다.
            // 웨이브4 재검사 — 히어로·다른 플레이어의 캐릭터도 대상이고, 선택 난입이라 묻는다.
            if (ally != null && ally.Def.Code == "21053" && Play.Contains(ally) && !GameEnded && !IsTextBlanked(ally))
            {
                var guards = new List<Card>();
                foreach (PlayerState pl in PlayersInPlayerOrder())
                {
                    if (pl.Defeated || pl.Identity == null) continue;
                    // 확인 필요 1 — 준비시키는 쪽(메이저 빅토리 조종자=Active)이 비용을 낼 수 있어야 한다.
                    if (pl.Identity.Exhausted && HasTrait(pl.Identity, "Guardian") && ReadyOptionAllowed(pl.Identity, Active)) guards.Add(pl.Identity);
                    guards.AddRange(pl.Play.Where(c => c != ally && c.Def.Kind == CardType.Ally &&
                        HasTrait(c, "Guardian") && c.Exhausted && ReadyOptionAllowed(c, Active)));
                }
                if (guards.Count > 0 && MtsOfferOptional("메이저 빅토리", "21053",
                    "메이저 빅토리가 격파됩니다. 아군 [[가디언]] 캐릭터 하나를 준비시킬까요?"))
                {
                    Card pick = guards.Count == 1 ? guards[0] : PickCharacter("메이저 빅토리 — 준비시킬 가디언", guards);
                    if (pick != null)
                    {
                        TryReady(pick, "메이저 빅토리", Active);
                        Say($"메이저 빅토리: {Josa.Eul(pick.Name)} 준비시킵니다.");
                    }
                }
            }
            // v3.0 — 유혹(21179): 아이덴티티가 기본 공격을 할 수 없다(공격 이벤트 별도).
            // 여기는 동료 격파 처리만 한다.
            // 구간28 확정7 — 핀포인트(29035): 격파돼 버린 더미로 가려는 동료도 난입 대상이다.
            //   덱에 섞여도 격파 뒤 반응·이탈 훅은 아래에서 그대로 실행된다.
            bool pinpointSaved = ally != null && AllPlay.Contains(ally) && PinpointInterrupt(ally);
            // 웨이브3 재검사 — 컬렉터 1: 격파된 동료도 플레이에서 버린 더미로 가려 하므로
            //  수집품으로 간다(전에는 이 경로만 수집품을 우회했다. 장착물도 함께 수집품행).
            if (!pinpointSaved && !GmwTryCollect(ally))
            {
                DiscardAttachmentsOf(ally, "격파");
                // 봇 검수 — 다른 플레이어 플레이 영역·하수인 목록·버린 더미 잔재 제거.
                RemoveCardFromAllZones(ally);
                ResetCard(ally);
                ally.FaceDown = false;
                // 39071 롱샷은 조우 카드라 격파되면 조우 버린 더미로 간다.
                if (ally.Def != null && ally.Def.Code == "39071")
                {
                    ally.Zone = Zone.EncounterDiscard;
                    if (!EncounterDiscard.Contains(ally)) EncounterDiscard.Add(ally);
                }
                // 웨이브6 검수 D — 매그니토(32172b)는 승리 1이라 격파되면 승리 영역으로 간다.
                else if (ally.Def != null && ally.Def.Code == "32172b")
                {
                    ally.Zone = Zone.Victory;
                    if (!VictoryDisplay.Contains(ally)) VictoryDisplay.Add(ally);
                    Say("'매그니토'를 승리 영역에 넣습니다. (승리 1)");
                }
                // 웨이브11 외부감사 §1-5 — 승리 음수 동료 공용 분기(60210a/b 타이포이드 메리).
                // 구출된 포로(50091)·몰록(40079)은 위 하드코딩 분기에서 이미 반환하므로 여기
                // 닿지 않는다(중복 없음). 목적지만 승리 영역으로 바꾸고 격파 뒤 훅은 그대로
                // 태우려고 버린 더미 분기 옆(말미)에 둔다. 캠페인 기록
                // (W113RecordCampaignVictory)이 VictoryDisplay의 60210a/b를 보므로 이걸로 참이 된다.
                else if (ally.Def != null && ally.Def.HasVictory && ally.Def.VictoryValue < 0)
                {
                    foreach (PlayerState pp in Players) pp.Play.Remove(ally);
                    ally.Zone = Zone.Victory;
                    if (!VictoryDisplay.Contains(ally)) VictoryDisplay.Add(ally);
                    Say($"{Josa.QEul(ally.Name)} 승리 영역에 넣습니다. (승리 {ally.Def.VictoryValue})");
                }
                else
                {
                ally.Zone = Zone.Discard;
                // v3.12.1 — 소유권: 조종권이 바뀐 동료가 자기 능력으로 플레이를 떠나면 **소유자의** 버린 더미로 돈다.
                PlayerState owner = ally.Owner;
                var dest = owner != null && !ReferenceEquals(owner, Active) && Players.Contains(owner)
                    ? owner.Discard : Discard;
                if (!dest.Contains(ally)) dest.Add(ally);
                }
            }
            Say($"{Josa.Iga(ally.Name)} 격파되었습니다.");
            if (ally != null && ally.Def != null && ally.Def.Code == "32066") W6CheckKelly();   // 웨이브6 검수 B
            SmAfterAllyLeavesPlay(ally);   // v3.3 [[웹 워리어]] 동료 퇴장 반응
            W113AfterAllyLeavesPlay(ally);   // Wave 11 구간 C — 가게 주인(60139) 위협 4
            if (GmwCurrentStrikeAttacker != null) W113AfterCharacterDefeated(GmwCurrentStrikeAttacker, ally);   // Wave 11 구간 C — 피자 한 조각(60138b)
            OfferWave1BAllyDefeat(ally, allyController);   // 신속 대응(08031) — 격파된 뒤의 히어로 반응
            W102AfterAllyDefeated(ally);   // Wave 10 — 네거티브 존 감옥 아래 뒷면으로 · 에너지 카운터
            W105AfterAllyDefeated(ally, allyController);   // Wave 10 — 그림 리퍼(58026) 강제 반응
            Ui.Refresh();
        }

        /// <summary>피해 원인이 블랙 팬서 업그레이드의 '특별' 능력인가.</summary>
        public static bool IsBlackPantherUpgradeSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            return source.StartsWith("에너지 단검") || source.StartsWith("팬서 클로") ||
                   source.StartsWith("전술 천재") || source.StartsWith("비브라늄 슈트") ||
                   source.StartsWith("와칸다 포에버");
        }

        /// <summary>
        /// 생체 역학 개조(01185) 강제 난입 — "When attached minion would be defeated,
        /// heal all damage from it instead, then discard this card."
        /// 격파가 확정된 시점(치명 피해·직접 격파 효과)에 호출한다. 발동하면 true(격파 취소).
        /// </summary>
        private bool TryBiomechanicalUpgrades(Card minion)
        {
            if (minion == null || !Minions.Contains(minion)) return false;
            Card bio = minion.Attachments.FirstOrDefault(a => a.Def != null
                && a.Def.Code == "01185" && !IsTextBlanked(a));
            if (bio == null) return false;
            minion.Attachments.Remove(bio);
            bio.Host = null;
            minion.Damage = 0;
            ToEncounterDiscard(bio);
            Say($"생체 역학 개조: {minion.Name}의 피해를 모두 치료하고 이 카드를 버립니다.");
            Ui.Animate(AnimKind.Banner, null, "생체 역학 개조!");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 결정2(2026-12-25) — 격파 자체가 성립하지 않는 하수인인가.
        /// 카보나디움 합성 장치(35029)가 플레이에 있는 동안 오메가 레드(35028)는
        /// "격파될 수 없다"(상수 능력). 격파가 임박하지 않으므로 "격파되려 할 때 /
        /// 떠나려 할 때 대신" 강제 난입도 발동하지 않는다 — 대신 효과보다 먼저 본다.
        /// </summary>
        private bool MinionCannotBeDefeated(Card minion) =>
            minion != null && minion.Def != null && minion.Def.Code == "35028" &&
            SideSchemes.Any(s => s.Def != null && s.Def.Code == "35029");

        /// <summary>
        /// 결정2(2026-12-25) — 지금 이 하수인의 격파를 대신할 수 있는 강제 난입 목록.
        /// RRG v1.8 Simultaneous Resolution: 같은 타이밍 트리거의 효과가 동시에
        /// 해결되면 선 플레이어가 순서를 정한다. Replacement Effect: 효과가
        /// 대체되면 원래 효과는 더 이상 임박하지 않아 나머지 난입은 발동하지 않는다.
        /// 그래서 겹치면 플레이어가 먼저 해결할 것을 고르고, 하나가 격파를
        /// 대신하면 나머지는 소모되지 않는다. 목록 순서는 종전 고정 순서
        /// (방패→로키→늑대인간→생체 역학 개조)라 StubUi 기본값(첫 선택지)과
        /// 봇의 무작위 선택 모두 기존 동작 범위 안에 머문다.
        /// 마지못한 적(50171)·지배된 무고한 이들·비틀(13028)은 "격파될 때"라
        /// 대신 효과가 아니므로 여기 넣지 않는다(격파가 확정된 뒤에 해결).
        /// </summary>
        private List<(string Id, string Label, string Code, Func<bool> Resolve)>
            MinionDefeatReplacements(Card minion)
        {
            var list = new List<(string, string, string, Func<bool>)>();
            if (minion == null || minion.Def == null) return list;
            // 사이오닉 방패(37034) — "떠나려 할 때, 대신 피해 전부 치료, 그런 뒤 버림"
            if (Minions.Contains(minion) && minion.Attachments.Any(a => a.Def != null
                    && a.Def.Code == "37034" && !IsTextBlanked(a)))
                list.Add(("psionicShield",
                    "사이오닉 방패 — 피해 전부 치료, 방패 버림", "37034",
                    () => W65PsionicShieldSave(minion)));
            // 로키(06028) — "격파되려 할 때, 조우 덱 맨 위를 버리고 배반이면 대신 전부 치료"
            // (배반이 아니면 살아남지 못하므로, 실패하면 남은 대신 효과를 다시 제시한다.)
            if (minion.Def.Code == "06028")
                list.Add(("loki",
                    "로키 — 조우 덱 맨 위를 버리고, 배반이면 피해 전부 치료", "06028",
                    () => Wave1BLokiSurvivesDefeat(minion)));
            // 늑대인간 무리(39052) — "격파되려 할 때, 아래 동료를 대신 버리고 전부 치료"
            if (minion.Def.Code == "39052" && minion.Attachments.Any(a => a.FaceDown
                    && a.Def != null && a.Def.Kind == CardType.Ally))
                list.Add(("werewolf",
                    "늑대인간 무리 — 아래 동료를 대신 버리고 피해 전부 치료", "39052",
                    () => W66WerewolfWouldBeDefeated(minion)));
            // 생체 역학 개조(01185) — "격파되려 할 때, 대신 전부 치료, 그런 뒤 버림"
            if (Minions.Contains(minion) && minion.Attachments.Any(a => a.Def != null
                    && a.Def.Code == "01185" && !IsTextBlanked(a)))
                list.Add(("biomechanical",
                    "생체 역학 개조 — 피해 전부 치료, 개조 버림", "01185",
                    () => TryBiomechanicalUpgrades(minion)));
            return list;
        }

        /// <summary>결정2 — 겹치는 대신 효과 수(DealDamage의 생체 역학 개조 선판정용).</summary>
        private int MinionDefeatReplacementCount(Card minion) =>
            MinionDefeatReplacements(minion).Count;

        /// <summary>
        /// 결정2(2026-12-25) — 격파 대신 강제 난입을 해결한다. 적용 가능한 것이
        /// 하나면 종전처럼 바로 해결하고, 둘 이상이면 플레이어가 순서를 고르는
        /// 선택 창을 연다. 고른 효과가 격파를 대신하면 true(나머지는 발동하지
        /// 않음). 로키처럼 실패할 수 있는 효과는 실패 뒤 남은 효과를 다시
        /// 제시한다(격파는 여전히 임박하므로).
        /// </summary>
        private bool TryMinionDefeatReplacements(Card minion)
        {
            var tried = new HashSet<string>();
            while (!GameEnded && Minions.Contains(minion))
            {
                var options = MinionDefeatReplacements(minion)
                    .Where(o => !tried.Contains(o.Id)).ToList();
                if (options.Count == 0) return false;
                int pick = 0;
                if (options.Count > 1)
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "격파 대신 효과 순서",
                        Message = $"{Josa.Iga(minion.Name)} 격파되려 합니다. 먼저 해결할 '대신' 효과를 고르세요. " +
                                  "하나가 격파를 대신하면 나머지는 발동하지 않습니다.",
                        PreviewCode = minion.Def.Code,
                        Cancelable = false, CancelLabel = null   // 강제 난입 — 반드시 하나를 고른다
                    };
                    foreach (var o in options)
                    {
                        prompt.Add(o.Label, o.Id);
                        prompt.Options[prompt.Options.Count - 1].CardCode = o.Code;
                    }
                    pick = Choose(prompt);
                    if (pick < 0 || pick >= options.Count) pick = 0;
                }
                tried.Add(options[pick].Id);
                if (options[pick].Resolve()) return true;
                // 실패(로키 비배반 등) — 격파가 여전히 임박하므로 남은 효과를 이어서 본다.
            }
            return false;
        }

        /// <summary>지금 격파 처리 중인 하수인 — 같은 하수인의 격파 재진입 차단용.</summary>
        private readonly HashSet<Card> _defeatingMinions = new HashSet<Card>();

        /// <summary>구간55 E4 — 일격 필살(56016)처럼 "그 하수인의 격파될 때 능력을
        /// 무시"하는 격파 중인 하수인. 하수인 본인의 "격파될 때"(When Defeated /
        /// 격파될 때 강제 난입) 능력만 막고, 장착물·다른 카드의 격파 반응(사냥당함
        /// 준비, 제압 사격, 영웅의 전당 등)과 "격파되려 할 때" 대체(로키 등)는
        /// 그대로 둔다.</summary>
        private readonly HashSet<Card> _ignoreWhenDefeatedMinions = new HashSet<Card>();

        public bool IsWhenDefeatedIgnored(Card minion) =>
            minion != null && _ignoreWhenDefeatedMinions.Contains(minion);

        /// <summary>하수인 본인의 격파될 때 능력을 무시하며 격파한다(56016).</summary>
        public void DefeatMinionIgnoringWhenDefeated(Card minion)
        {
            if (minion == null) return;
            bool added = _ignoreWhenDefeatedMinions.Add(minion);
            try { DefeatMinion(minion); }
            finally { if (added) _ignoreWhenDefeatedMinions.Remove(minion); }
        }

        public void DefeatMinion(Card minion)
        {
            if (minion == null) return;
            // 강화 봇 검수(우누스 스택 오버플로) — 격파 훅은 Minions.Remove 전에 도는데,
            // 그 훅이 다시 이 하수인을 격파하려 하면 무한 재귀가 된다. 예: 유전자 실험
            // (45066)이 붙은 인피니트 병사(45069)가 격파될 때 유전자 풀에 위협 2를 놓고
            // → W83RefreshInfinites가 아직 플레이에 있고 피해가 체력 이상인 같은 병사를
            // 다시 DefeatMinion → 위협 +2 반복. 이미 격파 중인 하수인은 바깥 호출이
            // 마저 처리하므로 안쪽 호출은 버린다(격파 반응도 한 번만 발동).
            // 다른 하수인의 격파는 막지 않는다.
            if (!_defeatingMinions.Add(minion)) return;
            try { DefeatMinionCore(minion); }
            finally { _defeatingMinions.Remove(minion); }
        }

        private void DefeatMinionCore(Card minion)
        {
            // 봇 검수 — 이미 버린 더미/승리 영역에 있는 카드를 다시 격파하지 않는다
            // (격파 반응 중첩으로 같은 하수인이 두 번 격파되던 사례).
            if (!Minions.Contains(minion) &&
                (minion.Zone == Zone.EncounterDiscard || minion.Zone == Zone.Victory ||
                 minion.Zone == Zone.Discard || minion.Zone == Zone.Removed)) return;
            // 결정2(2026-12-25) — "격파될 수 없다"(카보나디움 합성 장치·오메가 레드)는
            //   상수 능력이라 격파 자체가 성립하지 않는다. 대신 강제 난입(방패 등)보다
            //   먼저 봐서, 격파되지도 않는데 방패가 소모되지 않게 한다.
            if (MinionCannotBeDefeated(minion))
            {
                if (minion.Damage >= minion.MaxHp) minion.Damage = Math.Max(0, minion.MaxHp - 1);
                Say("카보나디움 합성 장치: 오메가 레드는 격파될 수 없습니다.");
                Ui.Refresh();
                return;
            }
            // 결정2(2026-12-25) — 격파 대신 강제 난입(사이오닉 방패 37034·로키 06028·
            //   늑대인간 무리 39052·생체 역학 개조 01185)은 격파 반응보다 먼저 해결하고,
            //   겹치면 플레이어가 순서를 고른다(RRG 동시 해결). 살아남으면 격파로
            //   취급하지 않는다(영웅의 전당·승리 카드·격파 반응이 발동하지 않는다).
            if (TryMinionDefeatReplacements(minion)) return;
            // 마지못한 적(50171)·지배된 무고한 이들의 "격파될 때"는 대신 효과가 아니라
            // 격파가 확정된 뒤의 목적지라, 대신 효과를 지난 뒤에야 해결한다.
            if (W94ReluctantFoeDefeated(minion)) return;   // v3.16.14 — 마지못한 적(50181b~50183b)은 장착으로 남는다
            W91OnMinionDefeated(minion);   // v3.16.14 — 지배당한 무고한 자들(50062) 등
            // v3.11 — 13028 비틀: 격파될 때 자원을 쓰거나 조우 덱에 섞는다.
            // 구간13 — 섞어도 격파로 보므로 경로를 끝내지 않고 목적지만 바꾼다.
            // (살아남는 난입 뒤에 둬야 목적지 플래그가 다음 격파까지 남지 않는다.)
            if (!IsWhenDefeatedIgnored(minion)) V311MinionDefeatInterrupt(minion);   // 구간55 E4 — 비틀(13028) 격파될 때 강제 난입도 본인 능력
            // 타격감 — 로키/비틀/늑대인간 생존 판정을 지난 뒤라 격파 확정. 부서짐 연출을 낸다.
            Ui.Animate(AnimKind.Defeat, minion.Uid, minion.Def != null ? minion.Def.Code : null);
            W66MoveCharacterThreat(minion);   // 39025b — 플레이를 떠나면 위협을 메인 음모로
            // 결정 목록 14번 — 격파 출처를 여기서 확정한다. 뒤의 훅들이 Active 를 바꿔도
            // "당신이 격파한 뒤" 판정(영웅의 전당 등)은 이 값을 쓴다.
            PlayerState defeatCredit = CurrentDefeatCredit();
            LastMinionDefeatCredit = defeatCredit;
            // 구간13 — 와스프(13001a)용 격파 주체: 타격 중이면 그 공격자가 아이덴티티일 때만,
            // 타격이 아니면 해결 중인 이벤트가 있을 때만 "본인/이벤트 격파"로 본다.
            // 동료 공격(공격자=동료)·서포트 효과(둘 다 없음)는 제외된다.
            LastMinionDefeatByIdentityOrEvent = defeatCredit != null &&
                (GmwCurrentStrikeAttacker != null
                    ? GmwCurrentStrikeAttacker == defeatCredit.Identity
                    : ResolvingEventCard != null);
            SmWristNavigatorDefeated(minion);   // 웨이브5 재검사 D — 27189 격파될 때 난입
            // v3.12 — 우선 표적(33007): 장착된 적이 격파되면 그 적을 격파한 플레이어가 카드 2장.
            if (minion.Attachments.Any(a => a.Def != null && a.Def.Code == "33007" && !IsTextBlanked(a)) && !GameEnded)
            {
                // 웨이브6 검수 — 격파한 플레이어가 뽑는다(활성 플레이어 고정이 아니었다).
                Say("우선 표적: 격파한 플레이어가 카드 2장을 뽑습니다.");
                if (defeatCredit != null) { using (As(defeatCredit)) DrawToHand(2); }
                else DrawToHand(2);
            }
            // 웨이브8 검수 A — 유전자 실험(45066) 강제 난입: 장착된 하수인이 격파될 때 유전자 풀에 위협 2.
            if (minion.Attachments.Any(a => a.Def != null && a.Def.Code == "45066" && !IsTextBlanked(a)) && !GameEnded)
                W83PlaceGenePoolThreat(2, "유전자 실험");
            // 웨이브8 검수 — 임페리얼 가드 병사(45145) 강제 난입: 장착된 하수인이 격파될 때
            // [[배경]] 환경의 '특수' 능력을 해결한다(장착물 정리 전, 본문 무효면 발동하지 않음).
            // 장착 카드라 하수인 코드 디스패치(TryMinionDefeat)로는 닿지 않아 여기서 직접 연결한다.
            int imperialGuards = minion.Attachments.Count(a => a.Def != null && a.Def.Code == "45145" && !IsTextBlanked(a));
            if (imperialGuards > 0 && !GameEnded)
                W83ResolveSettingSpecial("임페리얼 가드 병사 (강제 난입)", imperialGuards);
            // 39067 생사 불문(격파될 때 강제 난입) · 39058 토드 2.0(아래 카드 반환) — 장착물 정리 전에 해결한다.
            foreach (Card a in minion.Attachments.Where(a => a.Def != null && a.Def.Code == "39067").ToList())
                W66BountyDefeat(a);
            if (minion.Def != null && minion.Def.Code == "39058" && !IsWhenDefeatedIgnored(minion)) W66ToadDefeat(minion);
            W6OnMinionDefeated(minion);   // 웨이브6 검수 A — 게이트키퍼·화이트 퀸(장착물 정리 전)
            Wave4OnEnemyDefeated(minion);   // v3.1 — 죽음의 빛(격파 뒤 장착물을 정리하기 전)
            // v3.15.12 — C9: 더 후드 조우 반응(24015 그리핀 · 24034 캘빈 자보). 정의만 되고 호출부가 없었다.
            if (!IsWhenDefeatedIgnored(minion)) HoodAfterMinionDefeated(minion);   // 구간55 E4 — 그리핀·캘빈 본인 격파될 때
            W81SuppressingFireOnMinionDefeat(minion);   // Wave 8 — 제압 사격(46014)
            W101OnMinionDefeated(minion);   // Wave 10 — 사냥당함 준비 · 제압 사격(56014) 치료
            W111OnMinionDefeated(minion);   // Wave 11 — 예민한 촉각/강화한 후각 난입(장착물 정리 전)
            if (!IsWhenDefeatedIgnored(minion)) W116MinionDefeated(minion);     // Wave 11 구간 F — 아카·핸드 검객·핸드 궁수 조우 덱에 섞기(장착물 정리 전)
            W106LaborHostDefeated(minion);  // Wave 10 — 장착된 과업을 승리 영역으로
            W106OnCharacterDefeated();      // Wave 10 — 과업 카운터 등 캐릭터 격파 반응
            W84AfterEnemyDefeated();                    // v3.16.11 — 운명의 전환(48014)
            W81EnemyLeavesPlay(minion);                 // Wave 8 — 동상 회수
            W92OnCharacterDefeated(minion.Name);        // v3.16.14 — 경계 수준 강제 반응
            Minions.Remove(minion);
            Say($"{minion.Name} 격파!");
            SmAfterBadPublicity();   // v3.3 공개적 분노 악명 카운터
            // 영웅의 전당(06017·25016) — "당신이 하수인을 격파한 뒤"라 조종자 본인이
            // 격파했을 때만 카운터가 오른다. 다른 플레이어·조우 효과 격파는 제외.
            // 웨이브4 재검사(발키리) — 선택 반응이라 쓸지 묻고, 본문이 무효면 발동하지 않는다.
            foreach (Card hoh in AllPlay.Where(c => (c.Def.Code == "06017" || c.Def.Code == "25016") && !IsTextBlanked(c)).ToList())
            {
                if (defeatCredit == null || ControllerOf(hoh) != defeatCredit) continue;
                var pHoh = new ChoicePrompt
                {
                    Title = hoh.Name,
                    Message = "하수인을 격파했습니다. 영광 카운터 1개를 놓을까요?",
                    PreviewCode = hoh.Def.Code,
                    CancelLabel = "넘어간다"
                };
                pHoh.Add("반응 사용 — 영광 카운터 +1");
                if (Choose(pHoh) != 0) continue;
                hoh.Counters++;
                Say($"{hoh.Name}: 영광 카운터 +1 (총 {hoh.Counters})");
            }

            // 뒷면 드론 — 원본 카드를 소유자의 버린 카드 더미로 돌려놓는다.
            if (minion.Def.Code == "drone")
            {
                // 강화 봇 구간 C — 드론에 붙은 장착물(숙련된 방어·게이트키퍼·법적 문제 등)과
                // 뒷면 부스트는 조기 반환 전에 정리한다. 안 그러면 ResetCard가 목록만
                // 비워 카드가 어느 구역에도 남지 않는다.
                DiscardAttachmentsOf(minion, "격파");
                W5FDiscardFacedownBoosts(minion);
                Card origin = minion.Origin;
                minion.Origin = null;
                if (origin != null)
                {
                    // 웨이브4 재검사(26) — 원본 카드는 소유자의 버린 카드 더미로 간다.
                    ResetCard(origin);
                    origin.Zone = Zone.Discard;
                    (origin.Owner != null && Players.Contains(origin.Owner) ? origin.Owner.Discard : Discard).Add(origin);
                    Say($"뒷면 드론의 원본 카드({origin.Name})를 버린 카드 더미로 놓습니다.");
                }
                ResetCard(minion);
                minion.Zone = Zone.Removed;
                Ui.Sound(SoundKind.Win);
                Ui.Refresh();
                return;
            }

            foreach (Card a in minion.Attachments.ToList())
            {
                if (a.Def.Code == "01007")
                {
                    // v1.9.3 — 기술 절도: 추적기의 본문이 무효면 위협 제거가 없다.
                    if (IsTextBlanked(a)) Say("스파이더 추적기: 기술 절도로 본문이 무효입니다.");
                    else
                    {
                        Say("스파이더 추적기: 위협 3 제거");
                        Card sch;
                        using (EffectScope(a, "장착된 하수인이 격파되어 음모에서 위협 3을 제거합니다."))
                            sch = PickSchemeForThreatRemoval(3);
                        if (sch != null) RemoveThreat(sch, 3, "스파이더 추적기");
                    }
                    // 코어 재검사 — 추적기는 플레이어 업그레이드라 소유자의 버린 더미로 간다.
                    // (전에는 장착 목록만 비워 카드가 게임에서 사라졌다.)
                    // 구간15 근사 — 컬렉터 1에서는 수집품이 우선한다.
                    if (GmwTryCollect(a)) continue;
                    RemoveCardFromAllZones(a);
                    ResetCard(a);
                    a.FaceDown = false;
                    a.Zone = Zone.Discard;
                    var dest = a.Owner != null ? a.Owner.Discard : Discard;
                    if (!dest.Contains(a)) dest.Add(a);
                }
                else if (a.Def != null && a.Def.Faction != Faction.Encounter)
                {
                    // 구간15 근사 — 컬렉터 1에서는 수집품이 우선한다.
                    if (GmwTryCollect(a)) continue;
                    // 웨이브6 검수 A — 플레이어 업그레이드(게이트키퍼·위상 상태와 혼란 등)는 소유자 버린 더미로 간다.
                    PlayerState aOwner = a.Owner ?? Active;
                    RemoveCardFromAllZones(a);
                    ResetCard(a);
                    a.FaceDown = false;
                    a.Zone = Zone.Discard;
                    if (!aOwner.Discard.Contains(a)) aOwner.Discard.Add(a);
                }
                else
                {
                    ToEncounterDiscard(a);
                }
            }
            // 웨이브5 구간 C — 솔루스(30037) 등 뒷면 부스트 카드는 격파 시 조우 버린 더미로.
            W5FDiscardFacedownBoosts(minion);
            // 웨이브7 검수(43) — 사이버 개조(43031) 강제 난입: 장착 하수인이 버려질 때 대신 조우 덱에 섞는다.
            bool cybermodsShuffle = !minion.AsMinion && minion.Attachments.Any(a => a.Def != null && a.Def.Code == "43031" && !IsTextBlanked(a));
            // 구간13 근사 — 비틀(13028): 격파 반응을 다 거친 뒤 목적지만 조우 덱으로.
            bool beetleShuffle = BeetleShuffleOnDefeat.Remove(minion);
            minion.Attachments.Clear();
            ResetCard(minion);
            // v3.0 — 매드 타이탄의 그림자 승리 카드.
            if (!MtsTryScoreVictory(minion))
            {
                // v2.7 — 승리 X 카드(바둔 현상금 사냥꾼)는 승리 영역으로.
                // 재검사 — 격파 반응이 이미 조우 덱에 섞은 카드(그리핀 24015)는
                //  버린 더미에도 넣지 않는다(같은 카드가 두 곳에 있었다).
                if (!GmwTryScoreVictory(minion) && !SmTryScoreVictory(minion) &&
                    !EncounterDeck.Contains(minion))
                {
                    if (cybermodsShuffle || beetleShuffle)
                    {
                        minion.Zone = Zone.EncounterDeck;
                        EncounterDeck.Add(minion);
                        Shuffle(EncounterDeck);
                        Say(beetleShuffle
                            ? $"비틀: {Josa.Eul(minion.Name)} 버리는 대신 조우 덱에 섞습니다."
                            : $"사이버 개조: {Josa.Eul(minion.Name)} 버리는 대신 조우 덱에 섞습니다.");
                    }
                    else ToEncounterDiscard(minion);
                }
            }
            SmAfterMinionDefeat(minion);   // v3.3 모래 분신
            W112AfterMinionDefeated(minion);   // Wave 11 — 권력 공고화(60094): 격파된 하수인을 빌런 뒷면 부스트로
            W101AfterMinionDefeated56091(minion);   // 웨이브10 검수 — 위험한 신병들(56091) 강제 난입
            W113AfterMinionDefeated(minion);   // Wave 11 구간 C — 래프트 탈옥 위협 제거·대중의 지지 카운터
            W114AfterEnemyDefeated(minion);    // Wave 11 구간 D — 정황 증거(61010) 반응
            W113AfterCharacterDefeated(GmwCurrentStrikeAttacker ?? (defeatCredit != null ? defeatCredit.Identity : null), minion);   // Wave 11 구간 C — 피자 한 조각(60138b)
            W5FOnVictoryTrigger(defeatCredit);   // 구간28 판단3 — 격파 주체가 노바일 때만
            if (minion.AsMinion)
            {
                // v3.5 — 동료를 하수인으로 취급하던 카드(전사한 전사·매혹·조종된 정신)는 소유자의 버린 더미로 돌아간다.
                foreach (Card a in minion.Attachments.ToList())
                {
                    minion.Attachments.Remove(a);
                    a.Host = null;
                    ResetCard(a);
                    ToEncounterDiscard(a);
                }
                PlayerState own = minion.Owner ?? Active;
                minion.AsMinion = false;
                minion.EngagedWith = null;
                // 봇 검수 — 위에서 조우 버린 더미/승리 영역에 이미 들어갔을 수 있다.
                // 소유자 버린 더미로 옮기기 전에 전 구역에서 뺀다(브라더 부두·스쿼럴 걸).
                RemoveCardFromAllZones(minion);
                ResetCard(minion);
                minion.FaceDown = false;
                minion.Zone = Zone.Discard;
                if (!own.Discard.Contains(minion)) own.Discard.Add(minion);
                RecalcIdentity();
                Ui.Refresh();
                return;
            }
            Ui.Sound(SoundKind.Win);

            // 고급 울트론 드론 — "the engaged player puts the top card of their deck into play
            // facedown, engaged with them as a [[Drone]] minion." (격파한 플레이어가 아니다)
            if (minion.Def.Code == "01143" && !IsWhenDefeatedIgnored(minion))
            {
                Say("고급 울트론 드론: 격파되어 새 드론을 만듭니다.");
                PlayerState engaged = minion.EngagedWith;
                if (engaged != null && !engaged.Defeated && engaged != Active)
                {
                    using (As(engaged)) PutDroneIntoPlay("고급 울트론 드론");
                }
                else PutDroneIntoPlay("고급 울트론 드론");
            }
            // 하이드라 병사 — "When Defeated: Deal the engaged player an encounter card."
            // deal은 뒷면 지급이다(즉시 공개가 아니다). 빌런 페이즈 4단계에 공개된다.
            if (minion.Def.Code == "01182" && !IsWhenDefeatedIgnored(minion))
            {
                Say("하이드라 병사: 격파되어 교전 중인 플레이어가 조우 카드 1장을 받습니다.");
                Wave3GiveFacedownEncounter(minion.EngagedWith ?? Active, "하이드라 병사");
            }

            OnWave1MinionDefeated(minion);
            OnWave1BMinionDefeated(minion);   // v3.5 — 06028 로키(죽은 훅 복구)
            if (!IsWhenDefeatedIgnored(minion)) OnWave2MinionDefeated(minion);   // 구간55 E4 — 04153 하이드라 병사 등 본인 격파될 때
            W96AfterMinionDefeated(minion, defeatCredit);   // Wave 9 — 실크 센스
            Wave2AfterMinionDefeatByHero();
            V192AfterMinionDefeated(minion);

            // 뮤타젠 구름 (2B) — [[고블린]] 적이 줄면 동적 임계치가 내려가 완료될 수 있다.
            if (MainSchemeDynamic && !GameEnded) CheckMainSchemeThreshold();
            if (GameEnded) { Ui.Refresh(); return; }

            // 심문실(코어 01063 · 블랙 위도우 팩 재판 08015) — "After you defeat a minion":
            // 격파한 플레이어(defeatCredit)가 조종하는 심문실만 반응한다. 다른 플레이어·
            // 조우 효과(credit null) 격파에서는 발동하지 않는다(04048 심문실과 동일 판정).
            if (defeatCredit != null && !defeatCredit.Defeated)
            {
                using (As(defeatCredit))
                {
                    Card room = Play.FirstOrDefault(c => (c.Def.Code == "01063" || c.Def.Code == "08015")
                        && !c.Exhausted && !IsTextBlanked(c));
                    if (room != null)
                    {
                        ChoicePrompt p = new ChoicePrompt
                        {
                            Title = "반응",
                            Message = "하수인을 격파했습니다.\n심문실을 소진해 위협 1을 제거할까요?",
                            PreviewCode = room.Def.Code
                        };
                        p.Add("심문실 사용 (위협 -1)");
                        p.Add("넘어간다");
                        if (Choose(p) == 0)
                        {
                            room.Exhausted = true;
                            Card sch;
                            using (EffectScope(room, "심문실을 소진해 음모에서 위협 1을 제거합니다."))
                                sch = PickSchemeForThreatRemoval(1);
                            if (sch != null) RemoveThreat(sch, 1, "심문실");
                        }
                    }
                }
            }
            // 웨이브6 검수 D — 포로 구출(32173b): 센티넬 하수인을 격파한 플레이어의 반응.
            if (!GameEnded) W6OfferRescueCaptives(minion, defeatCredit);
            if (!GameEnded) W95AfterMinionLeavesPlay(minion);   // Wave 9 — 더 래프트(51018) 반응
            Ui.Refresh();
        }

        /// <summary>
        /// v3.12.1 — "모든 적에게 피해" 같은 동시 피해 처리 구간 표시.
        /// 이 구간에서는 울트론 (III)의 면역을 시작 시점 드론 수로 판정한다(드론과 함께 격파되어도 피해 없음).
        /// </summary>
        public int EnemyDamageBatchDrones = -1;
        /// <summary>v3.15.5 — 플레이 영역의 [[드론]] 수(뒷면 드론 + 특성이 Drone 인 하수인).</summary>
        public int DroneCountInPlay()
        {
            return Minions.Count(m => m != null && m.Def != null &&
                (m.Def.Code == "drone" || HasTrait(m, "Drone")));
        }
        public void BeginEnemyDamageBatch() { EnemyDamageBatchDrones = DroneCountInPlay(); }
        public void EndEnemyDamageBatch() { EnemyDamageBatchDrones = -1; }

        public void VillainDefeated()
        {
            if (W112VillainDefeatIntercept()) return;   // Wave 11 — 타이포이드/블러디 메리 격파 대신 토큰+체력 초기화
            if (W113VillainDefeatIntercept()) return;   // Wave 11 구간 C — 선택한 [[부하]] 단계 진행/승리·킹핀 진행
            if (W99AvatarDefeatIntercept()) return;   // Wave 9 — 아바타 격파 = 환영 깨뜨리기
            if (W93VillainDefeatIntercept()) return;   // v3.16.14 — M.O.D.O.K. 격파 대체 · 시티즌 V 격파 제한
            if (W92BatrocDefeatIntercept()) return;   // v3.16.14 — 바트록 체력 리셋·위협 6 제거
            if (W94ZemoDefeatIntercept()) return;     // v3.16.14 — 바론 제모 가면 벗음 면 전환
            // v3.16.10 — 아포칼립스의 네 기사(동시 격파 조건) · 아포칼립스(더는 자격이 없는)
            if (IsFourHorsemen && IsCrewVillain(Villain))
            {
                if (W83HorsemanProtected(Villain)) { W83CapHorsemanDamage(Villain); return; }
                W83HorsemanDefeated(Villain);
                return;
            }
            if (IsApocalypseScenario && W83ApocalypseDefeatIntercept()) return;
            // 웨이브6 검수 — 우선 표적(33007): 빌런 단계가 격파돼도 격파한 플레이어가 2장 뽑는다.
            if (Villain != null && Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "33007" && !IsTextBlanked(a)) && !GameEnded)
            {
                PlayerState credit = CurrentDefeatCredit();
                Say("우선 표적: 격파한 플레이어가 카드 2장을 뽑습니다.");
                if (credit != null) { using (As(credit)) DrawToHand(2); }
                else DrawToHand(2);
            }
            // v3.15 — 마고그: 격파 대신 체력을 되돌리고 평점을 놓는다(승리는 '도전자들'로만).
            // 웨이브7 확인 필요 3 — 본문이 무효면 되돌림이 없고, 메인 음모 본문까지 무효면
            // 승리 불가 문구도 적용되지 않아 일반 격파 승리로 진행한다.
            if (IsMagogScenario && W66MagogDefeatIntercept()) return;
            // v3.16.1 — 넥스트 에볼루션: 모록 공성전 빌런 덱 · 도주 중 두 번 격파 · 스트라이프 무적.
            if (IsMorlockSiege && W72MorlockVillainDefeated()) return;
            if (IsOnTheRun && W72HopeCaptorIntercept()) return;
            // 구간40 P1 — 손아귀 강제 반응은 "스트라이프가 격파된 뒤"다. 격파를 취소하지 않고
            // 아래 단계 진행(다음 단계 공개·공개될 때 해결)을 마친 뒤 뒤집는다.
            if (W72StryfeImmune && Villain != null)
            {
                Say("살아 있는 폭탄: 스트라이프는 격파될 수 없습니다.");
                Villain.Damage = Math.Max(0, Villain.MaxHp - 1);
                Ui.Sound(SoundKind.Deny);
                Ui.Refresh();
                return;
            }
            // v3.1 — 죽음의 빛이 장착된 빌런이 격파되었을 때.
            if (Villain != null) Wave4OnEnemyDefeated(Villain);
            // v3.0 — 매드 타이탄의 그림자: 헬라 부상 면 전환 · 로키 교체 · 타워 디펜스 두 빌런.
            if (IsMts && MtsTryVillainDefeatIntercept()) return;
            // v2.7 — 박물관 탈출 컬렉터 (A→B 뒤집기·B면 무한 체력).
            if (GmwTryVillainDefeatIntercept()) return;
            // 구간61 E2 — 빌런 격파도 예민한 촉각/강화한 후각 난입 대상이다
            // (격파 대체 인터셉트를 지난 확정 지점, 단계 전환으로 장착물이 승계되기 전).
            if (Villain != null) W111SenseHostDefeated(Villain);
            // 타격감 — 생존 인터셉트를 모두 지난 격파 확정 지점. 위임 대상(크루 등)이
            // 따로 내는 경우와 겹치면 UI 가 같은 카드의 중복 격파 연출을 거른다.
            if (Villain != null) Ui.Animate(AnimKind.Defeat, Villain.Uid, Villain.Def != null ? Villain.Def.Code : null);
            if (Villain != null) W114AfterEnemyDefeated(Villain);   // Wave 11 구간 D — 정황 증거(61010) 반응
            W84AfterEnemyDefeated(CurrentDefeatCredit());   // 구간47 E5 — 운명의 전환(48014) 빌런 격파도 적 격파
            // 구간28 확정6 — 빌런 단계 격파도 "Nova defeats an enemy"다(생존 인터셉트를 지난 지점).
            W5FOnVictoryTrigger(CurrentDefeatCredit());
            if (IsWreckingCrew && IsCrewVillain(Villain))
            {
                CrewVillainDefeated(Villain);
                return;
            }
            // v3.3 — 시니스터 식스: 6명 중 한 명만 격파된다.
            if (IsSinisterSix && IsCrewVillain(Villain))
            {
                SmSinisterSixDefeated(Villain);
                return;
            }
            if (IsKang) { V192KangVillainDefeated(); return; }
            // 웨이브6 검수 C — 맨션 어택은 단계 진행이 아니라 '학교를 지켜라'(32130) 강제 반응으로 다음 빌런을 공개한다.
            if (IsMansionScenario) { W6MansionVillainDefeated(); return; }
            List<string> stages = Scenario != null ? CurrentVillainStages() : null;
            int last = stages != null ? stages.Count - 1 : 1;
            if (VillainStage < last)
            {
                AdvanceVillain("다음 단계!");
                if (!GameEnded && IsStryfeScenario && W72FindSide("40168a") != null)
                {
                    Say("스트라이프 격파 — 손아귀를 뒤집어 살아 있는 폭탄을 공개합니다.");
                    W72FlipGraspToBomb();
                }
                return;
            }
            if (IsStryfeScenario && W72FindSide("40168a") != null)
            {
                Say("스트라이프 격파 — 손아귀를 뒤집어 살아 있는 폭탄을 공개합니다.");
                W72FlipGraspToBomb();
                if (GameEnded) return;
            }
            Win($"{Josa.Eul(Villain.Def.Ko.Replace(" (I)", "").Replace(" (II)", "").Replace(" (III)", ""))} 쓰러뜨렸습니다!");
        }

        /// <summary>RRG v1.8 Villain Defeat p.47 — 두 빌런 단계의 제목이 같은가.
        /// En은 단계 표기가 없는 깨끗한 제목이다(라이노·클로·노먼 오스본/그린 고블린).
        /// 괄호 안은 부제·단계 표기이므로 떼어내고 비교한다 — 캉 (The Conqueror)/(Immortus) 등은
        /// 제목 'Kang'이 같다고 본다(카드 해부: 제목과 부제는 별개 필드).
        /// 비교가 불가능하면(Def 없음) 기존 동작(승계)을 유지한다.</summary>
        private static bool VillainTitlesMatch(Card oldStage, Card nextStage)
        {
            if (oldStage == null || nextStage == null || oldStage.Def == null || nextStage.Def == null) return true;
            string a = VillainTitle(oldStage.Def);
            string b = VillainTitle(nextStage.Def);
            return !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 피해 뒤 이어지는 효과("그 적을 기절시킨다" 등)의 대상이 지금도 플레이에 있는가.
        /// 빌런 단계가 넘어갔으면 옛 단계 카드는 Enemies에 없지만, RRG v1.8 Villain Defeat
        /// p.47 — 새 단계와 제목이 같으면 같은 캐릭터로 취급하므로 새 단계 카드를 돌려준다
        /// (영웅적 일격 03004로 단계를 넘기면 기절이 새 단계에 걸린다, 2026-12-23 보고).
        /// 하수인이 격파됐거나 제목이 다른 새 단계면 null — 후속 효과는 적용되지 않는다.
        /// </summary>
        public Card EnemyAsSameCharacter(Card target)
        {
            if (target == null) return null;
            if (Enemies.Contains(target)) return target;
            if (target.Def != null && target.Def.Kind == CardType.Villain
                && Villain != null && Villain != target && Enemies.Contains(Villain)
                && VillainTitlesMatch(target, Villain))
                return Villain;
            return null;
        }

        private static string VillainTitle(CardDef def)
        {
            string t = !string.IsNullOrEmpty(def.En) ? def.En : def.Ko;
            if (string.IsNullOrEmpty(t)) return "";
            var sb = new System.Text.StringBuilder();
            int depth = 0;
            foreach (char ch in t)
            {
                if (ch == '(' || ch == '（') { depth++; continue; }
                if (ch == ')' || ch == '）') { if (depth > 0) depth--; continue; }
                if (depth == 0) sb.Append(ch);
            }
            string s = sb.ToString();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Trim();
        }

        public void AdvanceVillain(string caption = null)
        {
            List<string> stages = CurrentVillainStages();
            if (VillainStage + 1 >= stages.Count)
            {
                Win($"{Josa.Eul(Scenario.Ko)} 쓰러뜨렸습니다!");
                return;
            }
            Say($"{Josa.Iga(Villain.Name)} 쓰러졌습니다! 다음 단계로 전환합니다.");
            Ui.Animate(AnimKind.BigBanner, null, "2페이즈!");
            Ui.Sound(SoundKind.Phase);

            // v3.11 — 위험한 사업: 격파된 단계와 같은 면(노먼/고블린)으로 다음 단계가 등장한다.
            string nextStageCode = V311NextVillainStageCode(stages[VillainStage + 1]);
            Card old = Villain;
            Card next = NewCard(nextStageCode);
            next.Zone = Zone.Play;
            next.MaxHp = next.Def.Hp * PlayerCount;   // v2.0 Phase 2 — 단계 전환 체력도 ×플레이어 수 (H2)
            // v3.12.1 — "불멸의" 클로(01127)가 플레이 영역에 있으면 다음 단계도 +10 체력을 유지한다(개발자 재정).
            // 잔존 근사 11 — +10은 MaxHp 게터 동적 보정이라 직접 더하지 않는다.
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "01127" && !IsTextBlanked(x)))
                Say("\"불멸의\" 클로: 다음 단계도 최대 체력 +10을 받습니다.");
            // RRG v1.8 Villain Defeat p.47 — 새 단계와 제목이 같을 때만 상태 카드·부착물을 승계한다.
            //  제목이 다르면 승계하지 않는다(활성화 중 격파됐으면 그 활성화도 종료 — 별도 처리 없음).
            //  v3.15.10 — 승계를 **먼저** 하고, 그 뒤에 새 단계의 인쇄 강인함을 더한다.
            //  (전에는 인쇄 강인함을 먼저 넣고 old.Status 로 통째로 덮어써서, 강인함을 벗긴 뒤 격파하면
            //   다음 단계가 인쇄된 강인함 없이 등장했다 — 캉 (I)→(II)→(III) 등.)
            //  단, 새 단계의 인쇄 강인함(ToughOnEntry)은 제목과 무관하게 그 단계 자체의 진입 효과이므로 항상 준다.
            bool sameTitle = VillainTitlesMatch(old, next) && !IsKang; // 구간11 캉 삽입물: 상태·장착 승계 금지
            if (sameTitle)
            {
                next.Status = old.Status;
                // 구간39 E4 — RRG Villain Defeat: 카운터도 새 단계로 승계한다
                // (저거너트 모멘텀 등). 상태 카드 장수(침착 보관 포함)도 함께 옮긴다.
                next.Counters = old.Counters;
                next.StunCards = old.StunCards;
                next.ConfuseCards = old.ConfuseCards;
                next.ToughCards = old.ToughCards;
                // 웨이브6 검수 C — 뒷면 부스트 카드도 같은 빌런의 다음 단계로 승계한다(매그니토 등).
                next.FacedownBoosts.AddRange(old.FacedownBoosts);
                old.FacedownBoosts.Clear();
                foreach (Card a in old.Attachments.ToList())
                {
                    old.Attachments.Remove(a);
                    next.Attachments.Add(a);
                    a.Host = next;
                }
            }
            else
            {
                W81EnemyLeavesPlay(old);   // Wave 8 — 동상은 조우 버린 더미가 아니라 따로 빼 둔다
                // 다른 제목 — 옛 단계 부착물은 승계하지 않는다. 플레이어 장착물(감시 등)은
                // 소유자 버린 더미로, 조우 장착물은 조우 버린 더미로 라우팅한다.
                DiscardAttachmentsOf(old, "빌런 단계 전환");
                if (IsKang) KangDiscardFacedownBoosts(old);   // 구간11 재검수 B — 뒷면 부스트 승계 금지
                Say($"{Josa.Eun(next.Name)} {Josa.Wa(old.Name)} 제목이 달라 상태 카드·부착물을 승계하지 않습니다.");
            }
            // 구간11 판단7 — 캉 I/II는 격파 시 "게임에서 제거"된다(SetAside 아님).
            if (IsKang && old != null) MoveToRemovedArea(old, "단계 전환");
            if (next.Def.ToughOnEntry) next.Status |= Status.Tough;   // v3.3
            // 잔존 근사 11 — 승계된 적응형 장갑(32096) +8은 MaxHp 게터 동적 보정.
            Villain = next;
            VillainStage++;
            RefreshEnvironmentTraits();   // 웨이브2 재검사 — 업소빙 맨 새 단계도 환경·초흡수 능력 특성을 얻는다
            GmwApplyVillainEntryStatus(Villain);   // v2.7 — 로난 단계별 강인함
            Say($"{next.Name} 등장 — HP {next.MaxHp}, 공격 {next.Def.Atk}, 암약 {next.Def.Sch}");

            var extras = new List<string>();
            extras.AddRange(OnVillainRevealed(old));
            HoodOnVillainRevealed(Villain, extras);  // v3.1 — 더 후드 (II)/(III): 모듈러 세트 섞기
            if (!string.IsNullOrEmpty(caption)) { }
            Ui.Refresh();
            Ui.ShowPhaseChange(next, extras, string.IsNullOrEmpty(caption) ? "2페이즈!" : caption);
            Ui.Refresh();
        }

        /// <summary>새 빌런 단계의 "공개될 때" 효과. 함께 공개되는 카드 코드를 돌려준다.</summary>
        private string _duoVillainRevealUid;
        public List<string> OnVillainRevealed(Card oldVillain)
        {
            var extras = new List<string>();
            W66ApplyVillainIncite();   // 구간36 E3 — 39035 선동 1(빌런 공개)
            // v2.0 Phase 3 — "각 플레이어"(4.3 A) 빌런 공개 효과는 한 번만, 플레이어 순서로 처리한다.
            if (PlayerCount > 1 && DuoEachPlayerVillainCodes.Contains(Villain.Def.Code))
            {
                if (_duoVillainRevealUid != Villain.Uid)
                {
                    _duoVillainRevealUid = Villain.Uid;
                    DuoEachPlayerVillainReveal(Villain);
                }
                GmwOnVillainRevealed(Villain, extras);
                return extras;
            }
            // v2.4 — 빌런 '공개될 때'는 새 카드 등록 시스템이 맡는다(코어 · Wave 1 · Wave 2 전부).
            //   함께 공개되는 카드 코드(extras)는 Ui.ShowPhaseChange 로 넘어간다.
            List<string> fromCards = Cards.CardSystem.TryVillainReveal(this, Villain);
            if (fromCards != null) extras.AddRange(fromCards);
            // 웨이브3 재검사 — GMW 빌런(드랭 II·III, 컬렉터 II·III, 로난 II·III)의 공개 효과는
            //  GmwOnVillainRevealed 에만 있는데 위 분기에서 돌아가 한 번도 불리지 않았다.
            GmwOnVillainRevealed(Villain, extras);
            // 시나리오 구성 전수조사 구간4 — MTS 빌런(에보니 모 II·III, 타노스 II·III)의
            // 공개 효과도 같은 구조라 단계 진행 때만 불리고 전문가 시작 단계에서는
            // 사라졌다. 공용 경로에서 1회만 해결한다(중복 가드는 MtsOnVillainRevealed).
            MtsOnVillainRevealed(Villain, extras);
            W83DarkBeastRevealed(Villain);   // v3.16.10 — 다크 비스트: 환경 세트를 무작위로 꺼낸다
            return extras;
        }

        // ────────────────────────────────────────── 승패

        public void Win(string reason)
        {
            if (Abandoned || GameEnded) return;   // 버린 판의 잔여 실행이 진행도를 기록하지 않게
            GameEnded = true; PlayerWon = true; EndReason = reason; Phase = Phase.Ended;
            DiscardAllPendingAttackBoosts();
            Say("★ 승리! " + reason);
            Ui.Sound(SoundKind.Win);
            RecordLastGameResult(true);   // 잔존 근사 14 — Git Gud(44028) 직전 승패
            RecordVictory();
            Ui.GameOver(true, reason);
        }

        /// <summary>
        /// 이 카드가 부스트 카드로 공개될 때 ★ 효과가 실제로 적용되는 카드인가(v1.8.1).
        /// 장착·업그레이드·동료의 ★는 필드에 있을 때의 능력이라 부스트 창에는 보여 주지 않는다(예: 돌진).
        /// </summary>
        public static bool HasBoostStarEffect(CardDef d)
        {
            if (d == null) return false;
            // v3.15.7 — 장착물이라도 ★부스트 능력이 실제로 있는 카드는 부스트 창에 보여 준다
            //  (쇠사슬 추 04084 '이 카드를 공개' · 레드 스컬의 루거 04132 '레드 스컬에게 장착').
            if (d.Code == "04084" || d.Code == "04132") return !string.IsNullOrEmpty(d.BoostText);
            // 웨이브10 검수 — 장착물이라도 ★부스트 문구가 분리돼 있으면 실제 부스트 능력이므로 보여 준다
            //  (웨이브10 장착 15장 등). 업그레이드·동료의 ★는 필드 능력이라 기존대로 제외.
            if (d.Kind == CardType.Attachment && !string.IsNullOrEmpty(d.BoostText)) return true;
            switch (d.Kind)
            {
                case CardType.Attachment:
                case CardType.Upgrade:
                case CardType.Ally:
                case CardType.Hero:
                case CardType.AlterEgo:
                case CardType.Support:
                    return false;
            }
            return !string.IsNullOrEmpty(d.BoostText);
        }

        /// <summary>승리를 진행도(progress.json)에 반영하고 새 해금을 알린다.</summary>
        private void RecordVictory()
        {
            if (Progress == null || Setup == null || Scenario == null) return;
            try
            {
                // v3.7 (1-2) — 듀오로 익스를 깨면 **플레이한 두 영웅 모두** 익스 클리어로 기록한다.
                //  (영웅 팩 보상은 기록된 익스 클리어 수로 지급되므로, 1P 기록 전에 먼저 남겨야
                //   이번 판에서 두 영웅 몫으로 보상이 계산된다.)
                for (int i = 1; i < PlayerCount; i++)
                {
                    PlayerState q = Players[i];
                    if (q == null || q.HeroDeck == null) continue;
                    Progress.RecordClearOnly(q.HeroDeck.Key, Scenario.Key, Setup.Difficulty, Round);
                }
                VictoryReport rep = Progress.ApplyVictory(Setup.HeroKey, Scenario.Key, Setup.Difficulty, Round);
                LastVictory = rep;
                if (Setup.Difficulty == Difficulty.Extreme)
                    Say($"익스트림 클리어 — 클리어 기록에는 남기지 않습니다. ({Round}턴)");
                else
                    Say($"기록: {rep.HeroKo} × {rep.ScenarioKo} ({rep.DifficultyName}) {Round}턴" +
                        (string.IsNullOrEmpty(rep.RecordText) ? "" : " — 최단 " + rep.RecordText));
                if (rep.HasUnlock) Say("🔓 " + rep.UnlockText);
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); }
                    catch (Exception ex) { Say("진행도 저장 실패: " + ex.Message); }
                }
                if (rep.Any) Ui.ShowVictoryProgress(rep);
                // v1.9.0 — 레드 스컬 캠페인 진행·보상.
                RecordCampaignVictory();
                // v2.7 — 갤럭시의 수배자들 캠페인(유닛·마켓).
                GmwRecordCampaignVictory();
                // v3.0 — 매드 타이탄의 그림자 캠페인.
                MtsRecordCampaignVictory();
                // v3.3 — 사악한 동기 캠페인(평판·사회봉사·악몽).
                SmRecordCampaignVictory();
                // v3.10 — 뮤턴트 제네시스 캠페인(역할·미래의 과거·포로).
                W6RecordCampaignVictory();
                W72RecordCampaignVictory();   // v3.16.1 — 넥스트 에볼루션 캠페인 로그
                W83RecordCampaignVictory();   // v3.16.10 — 에이지 오브 아포칼립스 캠페인 로그
                W94RecordCampaignVictory();   // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인 로그
                W113RecordCampaignVictory();   // Wave 11 구간 C — Fear No Evil 캠페인 로그
                W66RecordCampaignVictory();    // 모조매니아 미니 캠페인 로그
                // 2026-12-26 — 캠페인을 끝까지 깨면 진행 슬롯을 저절로 초기화한다.
                //  보상 선택·마켓 등 캠페인별 승리 처리가 모두 끝난 뒤에 지우므로
                //  완료 배너·보상은 그대로이고, 클리어 기록(스탠/익스·턴수)은 남는다.
                //  그래야 시나리오 선택에서 1단계부터 다시 고를 수 있다(덱·난이도 변경 포함).
                if (Scenario.IsCampaign &&
                    Progress.ResetCompletedCampaigns(Setup.HeroKey, Scenario.CampaignKey) > 0)
                {
                    Say("캠페인을 완료해 진행을 초기화했습니다. 처음부터 다시 시작할 수 있습니다.");
                    if (Progress.AutoSave)
                    {
                        try { ProgressStore.Save(Progress); }
                        catch (Exception ex) { Say("진행도 저장 실패: " + ex.Message); }
                    }
                }
            }
            catch (Exception ex)
            {
                Say("진행도 기록 실패: " + ex.Message);
            }
        }

        /// <summary>
        /// 음모 완성 효과 확인 창(2026-12-19) — 음모가 꽉 차 효과가 발동하기 전에
        /// 그 음모 카드를 크게 보여 주고 탭(클릭)할 때까지 멈춘다. 전에는 로그와
        /// 배너만 남기고 효과가 바로 적용돼, 피해로 쓰러지면 뭐 때문에 죽었는지
        /// 패배 화면만 보고는 알 수 없었다(렉킹 크루 빌런별 음모 강타자 보고).
        /// ShowBigCard는 모바일·PC 모두 확인을 기다리는 경로다.
        /// </summary>
        public void ConfirmSchemeCompletion(Card scheme, string caption)
        {
            if (GameEnded || Abandoned || scheme == null || scheme.Def == null) return;
            Ui.Refresh();
            Ui.ShowBigCard(scheme, caption);
            Ui.Refresh();
        }

        public void Lose(string reason)
        {
            if (Abandoned || GameEnded) return;   // 버린 판의 잔여 실행이 캠페인 패배를 기록하지 않게
            GameEnded = true; PlayerWon = false; EndReason = reason; Phase = Phase.Ended;
            DiscardAllPendingAttackBoosts();
            Say("☠ 패배... " + reason);
            // v3.11 — 익스퍼트 캠페인 마지막 시나리오 패배 = 캠페인 패배(원작).
            V311OnCampaignDefeat(reason);
            W72OnCampaignDefeat();   // v3.16.1 — 넥스트 에볼루션 익스퍼트 캠페인
            W83OnCampaignDefeat();   // v3.16.10 — 에이지 오브 아포칼립스 익스퍼트 캠페인
            W94OnCampaignDefeat();   // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인
            W113OnCampaignDefeat();   // Wave 11 구간 C — Fear No Evil 캠페인
            // v1.8.3 — 체력 0 등으로 쓰러질 때도 묵직한 '콰앙' 타격음을 함께 낸다.
            Ui.Sound(SoundKind.Impact);
            Ui.Sound(SoundKind.Lose);
            RecordLastGameResult(false);   // 잔존 근사 14 — Git Gud(44028) 직전 승패
            Ui.GameOver(false, reason);
        }

        /// <summary>
        /// 잔존 근사 14(2026-12-26) — 게임 종료 시 승패를 진행도에 저장한다.
        /// 다음 게임에서 Git Gud(44028)이 "지난번 게임에서 이기지 못했다면
        /// 비용 -2"를 이 기록으로 판정한다. 승리 기록(RecordVictory)보다 먼저
        /// 적어 같은 저장에 실리고, 패배는 여기서 바로 저장한다.
        /// </summary>
        public void RecordLastGameResult(bool won)
        {
            if (Progress == null) return;
            Progress.Data.LastGameWon = won;
            if (Progress.AutoSave)
            {
                try { ProgressStore.Save(Progress); }
                catch (Exception ex) { Say("직전 게임 결과 저장 실패: " + ex.Message); }
            }
        }

        // ────────────────────────────────────────── 유틸

        public void Say(string text) => Say(text, null);

        /// <summary>실제로 쓰인 카드를 명시해서 남기는 로그 — 이름 자리에 그 카드 참조가 붙는다.</summary>
        public void Say(string text, params Card[] cards)
        {
            // '처음부터'로 버린 판의 엔진 스택이 Pump 해제 뒤에도 계속 돌며
            // 새 판 화면·공유 진행도를 건드리지 않게 여기서 즉시 끊는다.
            // (Choose 에서만 검사하던 때는 다음 선택 전까지 조우 공개·피해 연출이 새 판에 얹혔다.)
            if (Abandoned) throw new GameAbandonedException();
            string line = Ko(text);
            // 문구를 만들며 읽힌 실제 카드 기록을 이 줄의 참조로 확정한다.
            var refs = LogNameTracker.Consume(line, cards, AmbientLogCards());
            // Log.Clear()·되감기·외부 직접 Add 뒤에도 두 목록의 순서를 맞춘다.
            while (LogRefs.Count > Log.Count) LogRefs.RemoveAt(LogRefs.Count - 1);
            while (LogRefs.Count < Log.Count) LogRefs.Add(new List<LogCardRef>());
            Log.Add(line);
            LogRefs.Add(refs);
            if (Log.Count > 400) { Log.RemoveAt(0); LogRefs.RemoveAt(0); }
        }

        /// <summary>
        /// 지금 판에 실제로 있는 카드들 — 하드코딩 이름 로그의 최하위 후보.
        /// 보간 기록·실행 범위가 없을 때만 쓰인다(LogNameTracker).
        /// </summary>
        private List<Card> AmbientLogCards()
        {
            var list = new List<Card>();
            void Add(Card c)
            {
                if (c == null) return;
                list.Add(c);
                foreach (Card a in c.Attachments) list.Add(a);
            }
            Add(Villain);
            Add(MainScheme);
            foreach (Card c in SideSchemes) Add(c);
            foreach (Card c in Minions) Add(c);
            foreach (PlayerState p in Players)
            {
                Add(p.Identity);
                foreach (Card c in p.Play) Add(c);
                foreach (Card c in p.Hand) Add(c);
            }
            return list;
        }

        /// <summary>로그 i번째 줄의 카드 참조(없으면 빈 목록).</summary>
        public IReadOnlyList<LogCardRef> LogRefsAt(int i)
        {
            if (i < 0 || i >= LogRefs.Count || LogRefs[i] == null) return Array.Empty<LogCardRef>();
            return LogRefs[i];
        }

        /// <summary>단계 전환 로그 한 줄(2026-12-17) — 단계 이름은 StageLabel 과 같은 표기를 쓴다.
        /// UI(PC·모바일)는 '── … 단계 ──' 줄을 크게·색으로 그린다(플레이어 단계 초록, 그 외 빨강).</summary>
        public void SayStage(string label) => Say($"── {label} ──");

        /// <summary>영문 자원 태그([mental] 등)를 로그·안내 문구에서 한국어로 바꾼다(v1.8.3).</summary>
        public static string Ko(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string t = s;
            t = t.Replace("[mental]", "정신").Replace("[metal]", "정신")
                 .Replace("[physical]", "육체").Replace("[energy]", "에너지")
                 .Replace("[wild]", "만능").Replace("[per_hero]", "인당").Replace("[star]", "★");
            return t;
        }

        /// <summary>직전 선택이 취소(Esc·우클릭)로 끝났는가 — 카드 사용 롤백 판단용.</summary>
        public bool LastChoiceCancelled { get; private set; }

        /// <summary>
        /// 선택 창에 효과 출처(카드 이름·요약)를 실어 준다(2026-12-17).
        /// 우선순위: 프롬프트에 직접 적힌 값 → 제목과 같은 PreviewCode 카드
        /// → 지금 해결 중인 효과 범위(EffectScope) → PreviewCode 카드.
        /// 반응/난입 창(Mode=Interrupt)은 그 카드 자체가 창에 크게 나오고,
        /// 조우 공개·방어 창도 출처가 이미 표시되므로 바깥 효과 범위를 덧씌우지 않는다.
        /// 제목이 미리보기 카드 이름으로 시작하면 그 카드 자신의 반응 창이다
        /// (예: 메이크 더 콜로 들어온 모킹버드의 반응 — 바깥 이벤트가 출처가 아니다).
        /// </summary>
        private void FillEffectSource(ChoicePrompt p)
        {
            if (p == null) return;
            if (p.Mode == ChoiceMode.Interrupt || p.Mode == ChoiceMode.EncounterReveal ||
                p.Mode == ChoiceMode.Defense) return;
            if (string.IsNullOrEmpty(p.EffectSource) && !string.IsNullOrEmpty(p.PreviewCode)
                && !string.IsNullOrEmpty(p.Title))
            {
                try
                {
                    CardDef def = CardDatabase.Get(p.PreviewCode);
                    string ko = def != null ? (def.Ko ?? "") : "";
                    string title = p.Title.Trim();
                    if (ko.Length > 0 && (title == ko || title.StartsWith(ko + " ") || title.StartsWith(ko + "—")))
                    {
                        p.EffectSource = ko;
                        if (string.IsNullOrEmpty(p.EffectSourceCode)) p.EffectSourceCode = def.Code ?? "";
                        return;
                    }
                }
                catch { }
            }
            var cur = CurrentEffect;
            if (string.IsNullOrEmpty(p.EffectSource) && !string.IsNullOrEmpty(cur.Name))
            {
                p.EffectSource = cur.Name;
                if (string.IsNullOrEmpty(p.EffectSourceCode)) p.EffectSourceCode = cur.Code;
                if (string.IsNullOrEmpty(p.EffectSummary)) p.EffectSummary = cur.Summary;
            }
            if (string.IsNullOrEmpty(p.EffectSource) && !string.IsNullOrEmpty(p.PreviewCode))
            {
                try
                {
                    CardDef def = CardDatabase.Get(p.PreviewCode);
                    if (def != null)
                    {
                        p.EffectSource = def.Ko ?? "";
                        if (string.IsNullOrEmpty(p.EffectSourceCode)) p.EffectSourceCode = def.Code ?? "";
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(p.EffectSource) && !string.IsNullOrEmpty(p.SourceName))
                p.EffectSource = p.SourceName;
        }

        /// <summary>멀티 0단계 — 결제 공용 경로. 결제자 기본값을 채우고 입력 로그에 남긴다.</summary>
        public PaymentResult Pay(PaymentRequest req)
        {
            if (req.PlayerIndex < 0) req.PlayerIndex = ActiveIndex;
            // 멀티 M-7 — 대납 선택지가 실제로 실린 결제만 [요청하기] 대상이다.
            if (!req.HelpRequestAllowed && req.Options.Any(o => o != null && o.Source == "help" && o.Value > 0))
                req.HelpRequestAllowed = true;
            PaymentResult r = Ui.Pay(req);
            string used = r == null || r.Cancelled ? "" :
                " used[" + string.Join(",", r.Used.Where(o => o != null).Select(o =>
                    (o.Card != null ? o.Card.Uid + ":" + (o.Card.Def != null ? o.Card.Def.Code : "?") : o.Id) +
                    "/" + o.Source + "/" + o.Type + "x" + o.Value)) + "]";
            InputLog.Add($"pay p{req.PlayerIndex} '{req.Title}' cost{req.Cost} -> {(r == null || r.Cancelled ? "cancel" : r.Total.ToString())}{used}");
            return r;
        }

        /// <summary>멀티 M-6 — 행동 명령 기록. 리플레이가 같은 순서로 재실행할 핵심 명령만 남긴다.</summary>
        public void LogAction(string action, Card card = null, Card target = null)
        {
            string c = card == null ? "" : " " + card.Uid + ":" + (card.Def != null ? card.Def.Code : "?");
            string t = target == null ? "" : " -> " + target.Uid + ":" + (target.Def != null ? target.Def.Code : "?");
            InputLog.Add($"act p{ActiveIndex} {action}{c}{t}");
        }

        public int Choose(ChoicePrompt p)
        {
            if (Abandoned) throw new GameAbandonedException();
            W6FlushShapeshifterHandTriggers();   // 구간31 A2 — 드로우 아닌 경로로 손에 들어온 잠입·변신자의 기습
            if (Abandoned) throw new GameAbandonedException();
            FillEffectSource(p);
            if (p.PlayerIndex < 0) p.PlayerIndex = ActiveIndex; // 멀티 0단계 — 창 주인 기본값은 활성 플레이어
            if (GameEnded && p.Title != "게임 종료" && !p.AfterGame) return p.Options.Count > 0 ? p.Options.Count - 1 : -1;
            // v3.5 — 21185 시스템 충격: 손에 있는 동안 플레이어가 골라 버릴 수 없다.
            //  (다른 선택지가 하나도 없으면 막을 수가 없으니 그때는 그대로 둔다.)
            if (p.Options.Any(o => o.Enabled && o.Tag is Card cc && cc.Def != null && cc.Def.Code == "21185" && Hand.Contains(cc)))
            {
                bool other = p.Options.Any(o => o.Enabled && !(o.Tag is Card c2 && c2.Def != null && c2.Def.Code == "21185"));
                if (other)
                {
                    foreach (Choice o in p.Options)
                        if (o.Tag is Card card && card.Def != null && card.Def.Code == "21185" && Hand.Contains(card))
                            o.Enabled = false;
                }
            }
            int r = Ui.Choose(p);
            if (Abandoned) throw new GameAbandonedException();
            // 멀티 M-6 — 다중 선택은 고른 순서 그대로, 빈 확정도 multi[]로 남긴다.
            // 단일 선택 폴백(MultiAnswered=false, MultiPicked 비어 있음)은 기존 형식 그대로다.
            string multi = (p.MultiAnswered || p.HasMultiPick)
                ? " multi[" + string.Join(",", p.MultiPicked) + "]" : "";
            InputLog.Add($"choose p{p.PlayerIndex} '{p.Title}' -> {r}{multi}");
            LastChoiceCancelled = r < 0;
            return r;
        }

        /// <summary>
        /// 2026-12-24 — 위협 제거가 막힌 음모인가(후보 선택 제외용 공용 판정).
        /// RemoveThreat의 차단 판정과 같은 목록을 후보 단계에서도 적용해,
        /// 막힌 음모는 아예 선택할 수 없게 한다.
        /// </summary>
        /// <summary>
        /// 구간11 재검수 A — 출처(via)와 무관하게 이 음모의 위협 제거 자체가 막힌 사유.
        /// RemoveThreat의 실제 차단과 후보 필터(ThreatRemovalBlockedForCandidate)가
        /// 이 판정 하나를 공유해, 후보에 떠서 골랐는데 이벤트만 낭비되는 일이 없게 한다.
        /// 막히지 않으면 null. 본문이 무효인 카드는 차단을 만들지 않는다.
        /// </summary>
        internal string ThreatRemovalSchemeBlockReason(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return null;
            string code = scheme.Def.Code;
            if (scheme == MainScheme && code == "01139b" && !IsTextBlanked(scheme))
                return "종말의 카운트다운 (3B)에서는 위협을 제거할 수 없습니다.";
            // 전면 파괴(10027): 어보미네이션이 플레이 영역에 있는 동안 제거 불가(본문 무효면 통과).
            if (code == "10027" && !IsTextBlanked(scheme) &&
                Minions.Any(m => m != null && m.Def != null && m.Def.Code == "10026" &&
                    (!KangTimeSplit || m.EngagedWith == null || KangSameZone(m.EngagedWith, Active))))
                return "전면 파괴: 어보미네이션이 플레이 영역에 있어 이 음모에서는 위협을 제거할 수 없습니다.";
            // 도발적인 위압(27104): 끝의 빛(27102)에서는 위협을 제거할 수 없다.
            if (IsSinisterSix && (code == "27102a" || code == "27102b") &&
                CrewVillains.Any(v => v.Attachments.Any(a => a.Def != null && a.Def.Code == "27104" && !IsTextBlanked(a))))
                return "도발적인 위압: 끝의 빛에서는 위협을 제거할 수 없습니다.";
            // 무력 돌격 방벽(27107): 다른 부가 음모의 위협을 제거할 수 없다.
            if (IsSinisterSix && scheme != MainScheme && code != "27107" &&
                SideSchemes.Any(s => s.Def != null && s.Def.Code == "27107" && !IsTextBlanked(s)))
                return "무력 돌격 방벽: 다른 부가 음모에서는 위협을 제거할 수 없습니다.";
            // 대규모 절도(31030): [[범죄자]] 하수인이 있으면 제거 불가(W5F).
            if (!(code == "31030" && IsTextBlanked(scheme)) && W5FBlocksThreatRemoval(scheme))
                return "대규모 절도: [[범죄자]] 하수인이 플레이 영역에 있는 동안 이 음모에서는 위협을 제거할 수 없습니다.";
            // 매드 타이탄의 그림자: 블랙 오더 · 헬라 · 캠페인 음모의 제거 조건(Mts).
            if (MtsBlocksThreatRemoval(scheme))
                return $"{scheme.Name}에서는 지금 위협을 제거할 수 없습니다.";
            // 로난이 파워 스톤을 조종하는 동안 메인 음모(16107b)에서는 제거 불가(Gmw).
            if (scheme == MainScheme && GmwBlocksMainSchemeThwart())
                return "파워 스톤이 로난에게 있는 동안 이 음모에서는 위협을 제거할 수 없습니다.";
            return null;
        }

        public bool ThreatRemovalBlockedForCandidate(Card scheme, ThreatRemovalSource via)
        {
            if (scheme == null) return true;
            // 구간11 재검수 A — RemoveThreat 전용이던 차단도 후보에서 뺀다(같은 공용 판정).
            if (ThreatRemovalSchemeBlockReason(scheme) != null) return true;
            // 자매의 경쟁(18025)은 가모라만 제거할 수 있다(Wave3BlocksThreatRemoval과 동일 판정, 안내 없이 제외만).
            if (scheme.Def != null && scheme.Def.Code == "18025" && !IsGamora &&
                !IsTextBlanked(scheme) && !IsEncounterThreatRemoval(via)) return true;
            if (W71ThreatRemovalBlock(scheme, via) != null) return true;
            if (W103ThreatRemovalBlocked(scheme) || W104ThreatRemovalBlocked(scheme, via) ||
                W106BlocksThreatRemoval(scheme, via) || W111ThreatRemovalBlocked(scheme, via)) return true;
            if (W83BlocksThreatRemoval(scheme)) return true;
            if (scheme.Def != null && (scheme.Def.Code == "45104a" || scheme.Def.Code == "45104b" ||
                scheme.Def.Code == "45105a") && !IsTextBlanked(scheme) && W83PrelateInPlay) return true;
            if (scheme.Def != null && scheme.Def.Code == "45055" && !IsTextBlanked(scheme) &&
                Minions.Any(m => m.Def != null && m.Def.Code == "45054")) return true;
            if (scheme.Def != null && scheme.Def.Code == "47003" && !IsTextBlanked(scheme) &&
                (via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart)) return true;
            // 전면 파괴(10027)는 위 공용 판정(ThreatRemovalSchemeBlockReason)으로 이미 제외된다.
            // 구간18 A5 — 클린타르의 광란(20024): 공생체 적이 있으면 후보에서 제외
            // (RemoveThreat의 차단과 동일 판정, 후보 단계에서는 안내 없이 제외만 한다).
            if (scheme.Def != null && scheme.Def.Code == "20024" && !IsTextBlanked(scheme) &&
                (Minions.Any(m => m != null && HasTrait(m, "Symbiote")) || HasTrait(Villain, "Symbiote"))) return true;
            // 구간5 재검수 — 중앙 RemoveThreat에서만 막히던 차단도 후보에서 뺀다(골랐는데 낭비 방지).
            if (IsMojoMania && W66BlocksThreatRemoval(scheme)) return true;
            // 구간11 재검수 A — RemoveThreat는 동료 저지(AllyThwart)도 같은 차단을 받으므로 후보도 맞춘다.
            if ((via == ThreatRemovalSource.HeroThwart || via == ThreatRemovalSource.AllyThwart) &&
                !IsEncounterThreatRemoval(via))
            {
                if (W6RelentlessBlocksThwart(scheme)) return true;   // 가차없는 로봇들 32108
                if (scheme.Def != null && scheme.Def.Code == "27133" && !IsTextBlanked(scheme)) return true;   // 자원봉사
                if (SideSchemes.Contains(scheme) &&
                    Minions.Any(m => m.Def != null && m.Def.Code == "27142" && m.EngagedWith == Active && !IsTextBlanked(m))) return true;   // 실물 크기 미끼
                if (IsWreckingCrew && CrewSchemes.Contains(scheme) &&
                    scheme.Attachments.Any(a => (a.Def.Code == "07005" || a.Def.Code == "07021" || a.Def.Code == "07036" || a.Def.Code == "07050") && !IsTextBlanked(a))) return true;   // 인질
            }
            return false;
        }

        /// <summary>
        /// 구간11 재검수 A — 지금 위협을 제거할 수 있는 음모 후보 목록(순찰·위기·차단 필터 포함).
        /// PickSchemeForThreatRemoval의 후보 목록이다. 안내·선택 없이 목록만 돌려준다.
        /// (결정7 — "그 값 치를 거야!" 10016은 후보가 없어도 제시하므로 제시 전 검사는 없다.)
        /// </summary>
        internal List<Card> ThreatRemovalCandidates(bool thwart, bool heroBasicThwart = false)
        {
            // 구간5B — 저지 특성 이벤트 해결 중이면 호출처가 thwart를 안 넘겨도 저지 분류다
            // (순찰·위협 제거 차단 필터가 후보 단계부터 적용되게 한다).
            // 정리2 묶음1 — (저지) 라벨 능력 범위 안에서도 같은 공용 판정을 쓴다
            //   (텔레파시처럼 기본값으로 고르는 저지 능력이 순찰 중 메인 음모를
            //   후보로 보여 주고 제거 단계에서 낭비되던 구멍).
            if (!thwart && !InEncounterEffect &&
                (CurrentEventAbilityIsThwart ||
                 CurrentAbilityIsThwart))
                thwart = true;
            var schemes = new List<Card>();
            bool patrolBlocks = thwart && PatrolBlocksMainAgainstActive() &&
                !(heroBasicThwart && SmIgnorePatrol) && !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart && !W73IgnoresGuardPatrol;
            // v3.8.4 — 위기 아이콘은 플레이어 카드만 막는다. 조우 측 효과가 고르는 창에서는 메인 음모도 고를 수 있다.
            if (!patrolBlocks && !ThreatRemovalBlockedForCandidate(MainScheme,
                    thwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct) &&
                (!(CrisisInPlay) || InEncounterEffect || (heroBasicThwart && SmIgnoreCrisis) || MtsIgnoreCrisis || Wave4IgnoresCrisis || W6IgnoresCrisis || W73IgnoreCrisisThisThwart) && Threat > 0) schemes.Add(MainScheme);   // 회피 기동·위상 상태 섀도우캣·케이블 화살은 위기 무시
            // v3.0 — 타워 디펜스: 메인 음모가 두 장이라 저지할 때 하나를 고른다.
            if (IsTowerDefense && !patrolBlocks && (!(CrisisInPlay) || InEncounterEffect || (heroBasicThwart && SmIgnoreCrisis) || MtsIgnoreCrisis || Wave4IgnoresCrisis || W6IgnoresCrisis || W73IgnoreCrisisThisThwart))
                foreach (Card m in TdSchemes) if (m != MainScheme && m.Threat > 0 &&
                    !ThreatRemovalBlockedForCandidate(m, thwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct)) schemes.Add(m);
            // v3.3 — 베놈 고블린: 메인 음모 3장 중 아무 곳이나 저지할 수 있다.
            if (IsVenomGoblin && !patrolBlocks && (!(CrisisInPlay) || InEncounterEffect || (heroBasicThwart && SmIgnoreCrisis) || MtsIgnoreCrisis || Wave4IgnoresCrisis || W6IgnoresCrisis || W73IgnoreCrisisThisThwart))
                foreach (Card m in SmMains) if (m != MainScheme && m.Threat > 0 &&
                    !ThreatRemovalBlockedForCandidate(m, thwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct)) schemes.Add(m);
            // 구간62 E1 — 보호비 갈취: 플레이어별 메인 음모 전부가 저지 후보이며
            // 위협 판정은 각 음모 카드 Threat 기준이다(MainScheme=첫 음모는 위에서
            // Game.Threat 거울로 이미 들어갔을 수 있어 중복을 피한다).
            if (IsW113ProtectionScenario && !patrolBlocks && (!(CrisisInPlay) || InEncounterEffect || (heroBasicThwart && SmIgnoreCrisis) || MtsIgnoreCrisis || Wave4IgnoresCrisis || W6IgnoresCrisis || W73IgnoreCrisisThisThwart))
                foreach (Card m in W113ProtectionSchemes) if (!schemes.Contains(m) && m.Threat > 0 &&
                    !ThreatRemovalBlockedForCandidate(m, thwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct)) schemes.Add(m);
            schemes.AddRange(SideSchemes.Where(s => s != MainScheme && s.Threat > 0 && !(KangTimeSplit && s.Owner != null && !KangSameZone(s.Owner, Active)) && !(s.Def != null && s.Def.Code == "18025" && !IsGamora) &&
                !ThreatRemovalBlockedForCandidate(s,
                    thwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct)));   // 제거가 막힌 음모는 후보 제외
            return schemes;
        }

        public Card PickSchemeForThreatRemoval(int amount)
        {
            return PickSchemeForThreatRemoval(amount, false);
        }

        /// <summary>
        /// 반복 선택 진행도 표시용. <paramref name="progress"/>가 "1/2" 같은
        /// 순번이면 "위협 1/2를 제거할 음모…"로, 그 외 문구(예: "남은 제거량 2/3")면
        /// 뒤에 괄호로 붙여 전체 중 어디까지 왔는지 보여 준다(2026-12-18 팔콘 보고).
        /// </summary>
        public Card PickSchemeForThreatRemoval(int amount, string progress)
        {
            return PickSchemeForThreatRemoval(amount, false, progress);
        }

        /// <summary>
        /// 2026-12-21 — 나눠 제거(눈에 띄지 않기 등)의 두 번째부터는
        /// <paramref name="mandatory"/>로 부른다. 첫 음모를 격파해 격파될 때
        /// 선택지(마법 찻주전자 치료 등)가 끼어든 뒤 남은 제거량을 고르는
        /// 창까지 취소 가능하면, 그 선택지를 고른 클릭/탭이 빈 공간 취소로
        /// 새거나 취소 버튼을 눌러 남은 제거량이 통째로 지나가 버린다.
        /// 이미 일부가 적용된 뒤라 전체 롤백도 맞지 않으므로 반드시 고르게 한다.
        /// </summary>
        public Card PickSchemeForThreatRemoval(int amount, string progress, bool mandatory)
        {
            return PickSchemeForThreatRemoval(amount, false, progress, mandatory);
        }

        /// <summary>
        /// 웨이브7 검수 — <paramref name="thwart"/>면 저지 능력이라 순찰(메인 음모)과
        /// 위협 제거 제한(테크노바이러스 정화·과거로 되돌리기) 음모를 후보에서 뺀다.
        /// 전에는 막힌 음모를 골라 이벤트가 그대로 낭비됐다.
        /// </summary>
        public Card PickSchemeForThreatRemoval(int amount, bool thwart, string progress = null, bool mandatory = false, bool heroBasicThwart = false)
        {
            var schemes = ThreatRemovalCandidates(thwart, heroBasicThwart);
            if (schemes.Count == 0)
            {
                Say("위협을 제거할 음모가 없습니다.");
                return null;
            }
            // 반복 선택이면 진행도를 함께 보여 준다. 한 번에 1씩 제거하는 반복은
            // "위협 1/2 → 2/2" 순번으로, 나눠 제거는 남은 제거량 문구를 괄호로 붙인다.
            string message = $"위협 {Josa.Eul(amount)} 제거할 음모를 고르세요.";
            if (!string.IsNullOrEmpty(progress))
            {
                bool ordinal = amount == 1 && progress.Length > 0 && char.IsDigit(progress[0]) && progress.Contains("/");
                message = ordinal
                    ? $"위협 {Josa.Eul(progress)} 제거할 음모를 고르세요."
                    : $"위협 {Josa.Eul(amount)} 제거할 음모를 고르세요. ({progress})";
            }
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "음모 선택",
                Message = message,
                Mode = ChoiceMode.TargetScheme,
                // 위협 제거가 확정된 뒤의 선택이라 취소로 피할 수 없다.
                // 플레이/발동 트랜잭션 안에서는 취소가 전체 롤백이라 허용하되,
                // 나눠 제거의 두 번째부터(mandatory)는 이미 일부가 적용된 뒤라
                // 취소 자체를 막는다(남은 제거량이 지나가 버리는 제보, 2026-12-21).
                // 2026-12-24 — 사전 선택을 수락한 선택 반응(SuppressPlayCancelDepth)은
                // 트랜잭션 밖에서도 대상 취소가 효과만 취소하므로 취소 버튼을 둔다.
                Cancelable = !mandatory && (_playTxn != null || SuppressPlayCancelDepth > 0)
            };
            foreach (Card s in schemes)
            {
                string label = W113IsProtectionScheme(s)
                    ? $"메인 음모 '{s.Name}' ({s.Threat}/{W113ProtectionThreatCap(s)})"
                    : s == MainScheme ? $"메인 음모 ({Threat}/{MainSchemeMax})" : $"{s.Name} ({s.Threat}/{SideSchemeBaseThreat(s)})";
                if (IsTowerDefense && TdSchemes.Contains(s))
                {
                    int cap = 6 * PlayerCount;
                    label = s == MainScheme
                        ? $"[프록시마] {s.Name} ({Threat}/{cap})"
                        : $"[코버스] {s.Name} ({s.Threat}/{cap})";
                }
                // v1.9.11 — 렉킹 크루 부가 음모는 '10 이상에서 강타자 발동'이므로 최대값을 10으로 보여 준다.
                if (s != MainScheme && IsWreckingCrew && CrewSchemes.Contains(s))
                    label = $"{s.Name} ({s.Threat}/{CrewHardHitterThreshold})";
                // v3.3 — 베놈 고블린 메인 음모 3장.
                if (IsVenomGoblin && SmMains.Contains(s))
                {
                    int vi = SmMains.IndexOf(s);
                    int now = s == MainScheme ? Threat : s.Threat;
                    label = $"[{s.Name}] ({now}/{SmSchemeCap(vi)})" + (vi == SmGliderIndex ? " · 글라이더" : "");
                }
                p.Add(label, s, s == MainScheme || W113IsProtectionScheme(s) ? "임계치 도달 시 패배" : "부가 음모");
            }
            int i = Choose(p);
            // mandatory인데 취소가 돌아오면(UI 누수 등) 롤백하지 않고 첫 후보로
            // 남은 제거량을 마저 적용한다 — 이미 적용된 앞부분까지 되돌리면 안 된다.
            // 사전 선택 수락 후 취소(SuppressPlayCancelDepth)는 효과만 취소한다 —
            // 첫 음모를 대신 고르지 않고 null을 돌려준다(2026-12-24).
            if (!mandatory) AbortPlayIfCanceled(i);
            if (i < 0) return SuppressPlayCancelDepth > 0 ? null : schemes[0];
            return (Card)p.Options[i].Tag;
        }

        /// <summary><paramref name="mandatory"/>면 취소 자체가 없다(2026-12-24 — 취소하면
        /// 호출처가 첫 후보를 대신 고르는 강제 선택용). UI 누수로 취소가 돌아오면 첫 후보.</summary>
        public Card PickEnemy(string title, bool allowVillain = true, bool allowMinions = true, bool ignoreGuard = false,
                             IList<Card> exclude = null, bool mandatory = false, bool includeEncasedIce = false)
        {
            var enemies = PickEnemyCandidates(allowVillain, allowMinions, ignoreGuard, exclude, out bool guard,
                                              includeEncasedIce);
            if (enemies.Count == 0)
            {
                if (allowVillain && guard)
                {
                    Say("경호 하수인이 있어 빌런을 공격할 수 없습니다.");
                    Ui.Sound(SoundKind.Bad);
                }
                return null;
            }
            ChoicePrompt p = new ChoicePrompt
            {
                Title = title, Mode = ChoiceMode.TargetEnemy,
                Cancelable = !mandatory, CancelLabel = mandatory ? null : "취소"
            };
            foreach (Card e in enemies)
            {
                bool isVillain = e == Villain || IsCrewVillain(e);
                // 구간53 A1 — 얼음에 갇히다는 체력·공격력이 아니라 누적 피해/3으로 표시한다.
                bool isIce = W98IsEncasedIce(e);
                string label = isIce
                    ? $"{e.Name} (피해 {e.Damage}/3, {e.Host.Name}에게 장착)"
                    : isVillain
                    ? $"{e.Name} ({e.MaxHp - e.Damage}/{e.MaxHp})" + ((IsWreckingCrew || IsTowerDefense || IsSinisterSix || IsFourHorsemen) && e == ActiveCrewVillain ? " ★활성" : "")
                    : $"{e.Name} ({e.MaxHp - e.Damage}/{e.MaxHp}, 공격 {e.Def.Atk})";
                p.Add(label, e, isIce ? "장착물" : isVillain ? "빌런" : "하수인", true);
            }
            int i = Choose(p);
            if (!mandatory) AbortPlayIfCanceled(i);
            if (i < 0 || i >= p.Options.Count) return mandatory ? enemies[0] : null;
            return (Card)p.Options[i].Tag;
        }

        /// <summary>PickEnemy 후보 목록 — 비용을 내기 전 대상 존재 검사(전세 역전 등)도 같은 판정을 쓴다.</summary>
        internal List<Card> PickEnemyCandidates(bool allowVillain = true, bool allowMinions = true,
                                                bool ignoreGuard = false, IList<Card> exclude = null)
        {
            return PickEnemyCandidates(allowVillain, allowMinions, ignoreGuard, exclude, out _);
        }

        private List<Card> PickEnemyCandidates(bool allowVillain, bool allowMinions, bool ignoreGuard,
                                               IList<Card> exclude, out bool guard,
                                               bool includeEncasedIce = false)
        {
            var enemies = new List<Card>();
            guard = GuardMinionInPlay && !ignoreGuard && !Wave4IgnoresGuard;   // 웨이브4 재검사 — 회피 기동(22005)은 경호 무시
            // 웨이브2 결정 28 — 캉에 대한 두려움(11049): 히어로 공격 이벤트로 캉을
            // 대상으로 고르는 것도 막는다. 경호를 적용받는 선택(ignoreGuard=false)은
            // 공격 대상 선택으로 보고, 피해 효과 등 경호 무시 선택은 그대로 허용한다.
            if (!ignoreGuard && Villain != null && Play.Any(c => c.Def.Code == "11049"))
                allowVillain = false;
            // 웨이브6 검수 B — 미스티크(32080)가 플레이에 있으면 공격 이벤트로도 빌런을 공격할 수 없다.
            if (!ignoreGuard && W6MystiqueBlocksVillain) allowVillain = false;
            // 구간14 재검수 B — 과거와 대면(49022)을 쓴 플레이어는 이번 단계 빌런을
            //   공격할 수 없다. 비용을 낸 뒤 StrikeAndRetaliate에서 무효가 되지 않게
            //   공격 대상 선택(ignoreGuard=false)에서 빌런 후보를 뺀다.
            if (!ignoreGuard && W84CannotAttackVillain(Active)) allowVillain = false;
            if (allowVillain && !guard)
            {
                // 네 기사도 활성 기사만이 아니라 전원이 공격·피해 대상이다(구간44 UI 격차와 같은 누락).
                if (IsWreckingCrew || IsTowerDefense || IsSinisterSix || IsFourHorsemen)
                {
                    foreach (Card v in CrewVillains)
                    {
                        if ((IsWreckingCrew || IsSinisterSix) && CrewAttackBlocked(v, true)) continue;
                        enemies.Add(v);
                    }
                }
                else if (Villain != null) enemies.Add(Villain);   // v1.9.12 — 빌런이 없는 예외 상태에서도 터지지 않게
            }
            // 구간11 시간대 + 재검수 C — 교전 상대 없는 하수인도 진입 기록으로 귀속을 가린다.
            if (allowMinions) enemies.AddRange(Minions.Where(m => KangCardInActiveZone(m)));
            // Wave 11 중앙 검수 — 독기 어린 속삭임(62030): [[서펜트 소사이어티]] 하수인은
            //   공격 이벤트 대상으로도 고를 수 없다(경호를 적용받는 선택 = 공격 대상 선택).
            if (!ignoreGuard) enemies.RemoveAll(e => W115CannotBeAttacked(e));
            // 구간53 A1 — 얼음에 갇히다(54035)는 하수인처럼 공격할 수 있어 공격
            //   대상 선택(경호 적용)에 후보로 들어간다. 비공격 피해 선택
            //   (ignoreGuard=true)에는 넣지 않는다. 갇힌 플레이어 본인의 공격
            //   대상은 이 카드뿐이다("이 카드가 아닌 적을 공격할 수 없다").
            if (!ignoreGuard && allowMinions)
            {
                Card myIce = Identity != null ? W98EncasedCard(Identity) : null;
                if (myIce != null) enemies = new List<Card> { myIce };
                else enemies.AddRange(W98EncasedIceCards());
            }
            // 항목22 — S.H.I.E.L.D. 보조 무기(54020)처럼 얼음 자체에게도 피해를
            // 줄 수 있는 효과는 비공격 피해 선택(ignoreGuard=true)에서도 얼음을
            // 후보에 넣는다. 다른 비공격 피해 선택은 종전대로 얼음을 뺀다.
            else if (includeEncasedIce && allowMinions)
            {
                foreach (Card ice in W98EncasedIceCards())
                    if (!enemies.Contains(ice)) enemies.Add(ice);
            }
            // v1.9.1 (원칙 3) — '서로 다른 적'은 이미 고른 대상을 다시 고를 수 없다.
            if (exclude != null) enemies.RemoveAll(e => exclude.Any(x => ReferenceEquals(x, e)));
            return enemies;
        }

        /// <summary>
        /// v3.7 (0-16) — '빌런에게 피해' 카드가 다중 빌런 전투(타워 디펜스 · 렉킹 크루 · 시니스터 식스 · 네 기사)에서
        /// 빌런 하나를 플레이어가 고르게 한다. 빌런이 1명이면 그대로 돌려준다.
        /// </summary>
        public Card PickVillainForEffect(string title)
        {
            if (IsWreckingCrew || IsTowerDefense || IsSinisterSix || IsFourHorsemen)
            {
                var villains = CrewVillains.Where(v => v != null && v.Damage < v.MaxHp).ToList();
                if (villains.Count == 0) return Villain;
                if (villains.Count == 1) return villains[0];
                return PickEnemy(title, true, false);
            }
            return Villain;
        }

        public Card PickAlly(string title, bool requireReady = true, bool forceChoice = true, Func<Card, bool> filter = null,
                             bool allPlayers = false)
        {
            // 사용자 결정(2026-12-12) — 장착 업그레이드는 원문에 "your ally" 같은 제한이 없으면
            // 다른 플레이어의 동료에게도 장착할 수 있다. allPlayers 면 전 플레이어 영역에서 고른다.
            var pool = allPlayers ? AllPlay : Play;
            // 구간11 재검수 C — allPlayers여도 다른 시간대 동료는 후보에서 뺀다.
            var allies = pool.Where(c => c.Def.Kind == CardType.Ally && (!requireReady || !c.Exhausted)
                                         && KangCardInActiveZone(c)
                                         && (filter == null || filter(c))).ToList();
            if (allies.Count == 0) return null;
            ChoicePrompt p = new ChoicePrompt { Title = title, Mode = ChoiceMode.TargetCharacter };
            foreach (Card a in allies)
            {
                string owner = "";
                if (allPlayers && PlayerCount > 1)
                {
                    PlayerState ctl = ControllerOf(a);
                    if (ctl != null && ctl.Identity != null) owner = $" [{ctl.Identity.Name}의 동료]";
                }
                p.Add($"{a.Name}{owner} (공격 {a.Def.Atk} / 저지 {a.Def.Thw} / HP {a.MaxHp - a.Damage}/{a.MaxHp})", a);
            }
            int i = Choose(p);
            AbortPlayIfCanceled(i);
            if (i < 0) return null;
            return (Card)p.Options[i].Tag;
        }
    }

    /// <summary>버려진 판의 엔진 루프를 즉시 빠져나오기 위한 예외(v1.8.3).</summary>
    public sealed class GameAbandonedException : Exception
    {
        // 난독화 빌드에서 타입명이 'A.k'처럼 보여도 메시지로 정체를 알 수 있게 한다.
        public GameAbandonedException() : base("버려진 판의 실행을 중단했습니다.") { }
    }

    /// <summary>난입 카드를 쓸 수 있는 상황.</summary>
    public enum InterruptContext { Threat, Scheme, Defense }
}
