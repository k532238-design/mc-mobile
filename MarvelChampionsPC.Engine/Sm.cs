using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.3 (Wave 5 2/3) — 사악한 동기(`sm`) 박스의 인쇄 키워드.
    /// 지금까지 본문에만 있던 침착 · 완강 · 순찰 · 악당 · 강인함(등장) · 방해 X[per_hero] · 승리 X 를
    /// 엔진이 읽는 플래그로 옮긴다. Wave 5 카드(접두 27)만 대상으로 삼아 기존 카드의 동작은 건드리지 않는다.
    /// </summary>
    public static class Wave5Keywords
    {
        public static void Apply(CardDef d)
        {
            if (d == null || string.IsNullOrEmpty(d.Code)) return;
            bool wave5 = d.Code.StartsWith("27", StringComparison.Ordinal) || d.Code.StartsWith("28", StringComparison.Ordinal) ||
                         d.Code.StartsWith("29", StringComparison.Ordinal) || d.Code.StartsWith("30", StringComparison.Ordinal) ||
                         d.Code.StartsWith("31", StringComparison.Ordinal);
            // v3.7 (0-12) — 조우 쪽 카드는 Wave 5 밖에서도 첫 줄의 인쇄 키워드를 읽는다.
            //  (바둔의 맹공처럼 본문에 '방해·승리'가 있는 음모 카드의 아이콘·효과를 데이터로 살린다.)
            bool encounterSide = d.Kind == CardType.Villain || d.Kind == CardType.MainScheme ||
                                 d.Kind == CardType.SideScheme || d.Kind == CardType.Minion ||
                                 d.Kind == CardType.Attachment || d.Kind == CardType.Environment ||
                                 d.Kind == CardType.Treachery;
            // v3.8 — 동료 카드도 인쇄 키워드를 읽는다(01076 루크 케이지·04020 워 머신·25013 토르의 '강인함').
            //  업그레이드·서포트의 '영속'은 데이터 플래그가 맡는다(형태 전환 카드의 동작을 건드리지 않게).
            bool ally = d.Kind == CardType.Ally;
            // 구간36 — 39031 위기 · 39036 가속은 cards.json 데이터로 옮겼다(코드 보정 제거).
            // 웨이브6 검수 A — 39041 모조 게임 증폭 아이콘 1 · 39064 이별 에피소드 수렁 아이콘 1도
            // 인쇄돼 있으나 cards.json에 없다(39041 amplify 키 없음 · 39064 hazard 0). 실물 이미지 확인.
            // cards.json이 중앙에서 고쳐져도 Math.Max라 이중으로 세지 않는다.
            if (d.Code == "39041") d.Amplify = Math.Max(d.Amplify, 1);
            if (d.Code == "39064") d.Hazard = Math.Max(d.Hazard, 1);
            // 웨이브9 검수 — 의무 카드의 승리 X(53029 승리 0)도 읽는다(다른 키워드는 건드리지 않음).
            if ((d.Kind == CardType.Obligation || d.Kind == CardType.PlayerSideScheme) && !string.IsNullOrEmpty(d.Text))   // 구간46 P4 — 플레이어 부가 음모 승리 0
            {
                var vm = System.Text.RegularExpressions.Regex.Match(d.Text, @"승리\s*(-?\d+)");
                if (vm.Success) { d.VictoryValue = int.Parse(vm.Groups[1].Value); d.HasVictory = true; }
                // 구간64 E1 — 플레이어 부가 음모의 방해 X[per_hero]도 읽는다
                // (우리 도시를 지켜라 61029: 고정 3 + 방해 1[per_hero]. 아래 본문
                //  키워드 파서는 조우 쪽·동료만 처리해 PSS 방해가 0으로 남았다.
                //  RRG Hinder X: 들어올 때 위협 X를 추가로 놓는다 — PSS도 같다.)
                if (d.Kind == CardType.PlayerSideScheme)
                {
                    var hm = System.Text.RegularExpressions.Regex.Match(d.Text, @"방해\s*(\d+)\[per_hero\]");
                    if (hm.Success) d.HinderPerHero = int.Parse(hm.Groups[1].Value);
                }
            }
            if (!wave5 && !encounterSide && !ally) return;
            // 웨이브5 구간B 재검사 — 27068 흙 함정 · 27105 팀 리더 위기 아이콘(MarvelCDB scheme_crisis=1) 보정.
            if (d.Code == "27068" || d.Code == "27105") d.Crisis = true;
            string text = d.Text ?? "";
            if (text.Length == 0) return;
            // v3.8 — 인쇄 키워드는 본문 맨 앞 문단에 여러 줄로 인쇄된다(예: '경호.' 줄 + '강인함.' 줄).
            //  예전에는 첫 줄만 보고 태그를 벗기지 않아, <b>쇄도.</b> · '확고.'(완강) · 둘째 줄 키워드를 놓쳤다.
            //  규칙 설명(<i>…</i>)은 키워드가 아니므로 지우고, 남은 본문의 토큰을 키워드와 정확히 비교한다
            //  ("…침착을 얻습니다" 같은 부여 문구는 토큰 전체가 키워드와 같지 않으므로 걸리지 않는다).
            foreach (string t in PrintedKeywordTokens(text))
            {
                switch (t)
                {
                    case "침착": d.Steady = true; break;
                    case "완강": d.StalwartKeyword = true; break;
                    case "확고": d.StalwartKeyword = true; break;   // v3.8 — 타노스·로키·크리 중위 한글 표기
                    case "순찰": d.PatrolKeyword = true; break;
                    case "악당": d.Villainous = true; break;
                    case "경호": d.Guard = true; break;
                    case "신속": d.Quickstrike = true; break;
                    case "관통": d.Piercing = true; break;
                    case "원거리": d.Ranged = true; break;
                    case "영속": d.Permanent = true; break;
                    case "쇄도": d.Surge = true; break;
                    case "위기": d.Crisis = true; break;
                    case "강인함": d.ToughOnEntry = true; break;
                    // 웨이브6 검수 C — 인쇄 '보복 N'(32162 델가도 등)은 데이터 retaliate 필드가 없어 본문에서 읽는다.
                    default:
                        var rm = System.Text.RegularExpressions.Regex.Match(t, @"^보복\s+(\d+)$");
                        if (rm.Success) d.Retaliate = Math.Max(d.Retaliate, int.Parse(rm.Groups[1].Value));
                        break;
                }
            }
            // 방해 X[per_hero] — 인쇄값을 그대로 읽는다. 꼭두각시 조종자(55061)처럼 전문가 모드
            //  전용인 방해의 가산 여부는 Encounter.cs SideSchemeHinderPerHero 가 난이도로 가린다.
            if (text.Contains("[per_hero]") || text.Contains("[per hero]"))
            {
                int idx = text.IndexOf("방해", StringComparison.Ordinal);
                if (idx < 0) idx = text.IndexOf("Hinder", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    int i = idx + 2;
                    while (i < text.Length && text[i] == ' ') i++;
                    int start = i;
                    while (i < text.Length && char.IsDigit(text[i])) i++;
                    if (i > start && int.TryParse(text.Substring(start, i - start), out int n))
                        d.HinderPerHero = n;
                }
            }
            // 승리 X / 승리 -X
            int v = text.IndexOf("승리", StringComparison.Ordinal);
            if (v >= 0)
            {
                int i = v + 2;
                while (i < text.Length && text[i] == ' ') i++;
                bool minus = i < text.Length && text[i] == '-';
                if (minus) i++;
                int start = i;
                while (i < text.Length && char.IsDigit(text[i])) i++;
                if (i > start && int.TryParse(text.Substring(start, i - start), out int vn))
                    { d.VictoryValue = minus ? -vn : vn; d.HasVictory = true; }
            }
        }

        /// <summary>
        /// v3.8 — 인쇄 키워드 후보 토큰. 규칙 설명(<c>&lt;i&gt;…&lt;/i&gt;</c>)을 지우고 <c>&lt;br&gt;</c> 를 줄바꿈으로 바꾼 뒤,
        /// 남은 태그를 벗기고 <c>'.' ','</c> 과 줄바꿈으로 나눈다. 감사기(tools/audit_card_rules.py)가 같은 규칙을 흉내 낸다.
        /// </summary>
        public static IEnumerable<string> PrintedKeywordTokens(string text)
        {
            string t = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<i>.*?</i>", " ",
                System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            t = System.Text.RegularExpressions.Regex.Replace(t, "<br\\s*/?>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (string raw in System.Text.RegularExpressions.Regex.Split(t, "[.,\n]"))
            {
                string tok = System.Text.RegularExpressions.Regex.Replace(raw, "<[^>]*>", "").Trim().Trim('.').Trim();
                if (tok.Length > 0) yield return tok;
            }
        }
    }

    /// <summary>
    /// v3.3 — 사악한 동기 박스 엔진.
    ///  · 고스트 스파이더(어지러운 반사신경·조지 스테이시) · 스파이더맨(마일즈: 베놈 블라스트/스파이더 위장)
    ///  · 시나리오 5종의 카드 밖 규칙(SmScenarios.cs) · 캠페인 평판·S.H.I.E.L.D. 기술(SmCampaign.cs)
    /// 카드 효과는 Cards/Handlers/Wave5Sm*Handlers.cs 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 시나리오 판정

        public bool IsSm => Scenario != null && Scenario.Pack == "sm";
        public string SmKey => Scenario != null ? Scenario.Key : "";
        public bool IsSmCampaign => Scenario != null && Scenario.CampaignKey == "sm";
        public bool IsSandmanScenario => IsSm && SmKey == "sandman";
        public bool IsVenomScenario => IsSm && SmKey == "venom";
        public bool IsMysterioScenario => IsSm && SmKey == "mysterio";
        public bool IsSinisterSix => IsSm && SmKey == "sinister_six";
        public bool SmIsExpert => Setup != null && Setup.Difficulty == Difficulty.Expert;
        /// <summary>전문가 모드에서 취소 불가인 카드(27108~27110 선동 · 27112 쇄도).</summary>
        public bool SmExpertCannotCancel(Card c)
        {
            if (!SmIsExpert || c == null || c.Def == null) return false;
            string code = c.Def.Code;
            return code == "27108" || code == "27109" || code == "27110" || code == "27112";
        }
        public bool IsVenomGoblin => IsSm && SmKey == "venom_goblin";

        /// <summary>플레이 영역 전체(부가 음모·하수인·장착 포함)에서 코드로 카드를 찾는다.
        /// 웨이브5 재검사 C — 전에는 플레이어 Play만 봐서 부가 음모(27127·27143~27145·27155 등)를
        /// 찾지 못해 그 정적 효과가 전부 죽어 있었다.</summary>
        public Card SmFindInPlay(string code)
        {
            foreach (Card c in CardsInPlay())
                if (c != null && c.Def != null && c.Def.Code == code) return c;
            return null;
        }

        /// <summary>구간27 A5 — 본문이 무효가 아닌 상태로 플레이 영역에 있는 카드.</summary>
        public Card SmFindInPlayActive(string code)
        {
            foreach (Card c in CardsInPlay())
                if (c != null && c.Def != null && c.Def.Code == code && !IsTextBlanked(c)) return c;
            return null;
        }

        public int SmCountInPlay(string code)
        {
            return CardsInPlay().Count(c => c != null && c.Def != null && c.Def.Code == code);
        }

        /// <summary>플레이 영역에서 훑어보는 발동 가능 카드(환경 · SHIELD 기술 · 무기 등).</summary>
        public static bool SmIsActivatable(string code)
        {
            switch (code)
            {
                case "27065":   // 도시의 거리
                case "27077a":  // 종탑 (고요)
                case "27077b":  // 종탑 (울림)
                case "27007":   // 조지 스테이시
                case "27008":   // 멀티버스행 티켓
                case "27009":   // 웹 브레이슬릿
                case "27024":   // 플랜 B
                case "27035":   // 갱크 리
                case "27036":   // 제퍼슨 데이비스
                case "27039":   // 웹슈터
                case "27045":   // 감시팀
                case "27054":   // 정부 연락관
                case "27055":   // 스카이 디스트로이어
                case "27182a": case "27182b":   // 소형 다트
                case "27185a": case "27185b":   // 추진 건틀릿
                case "27186a": case "27186b":   // 망막 디스플레이
                case "27189a": case "27189b":   // 손목 항법 장치
                case "27136":   // 고급 글라이더
                case "27147": case "27148": case "27149": case "27150": case "27151": case "27152":
                case "27164":   // 급조 무기
                case "27170":   // 공모의 망상
                case "27171":   // 조종된 정신
                case "27181":   // 밀고자는 맞는다
                case "27025":   // 걱정하는 아버지 (일상 행동으로 해제)
                case "27056":   // 비밀 지키기 (해제)
                case "27132":   // 친구와 가족 (해제)
                case "27133":   // 자원봉사 (일상 행동)
                case "27153":   // 유도된 공황 (일상 행동 해제)
                case "27120":   // 우리는 하나
                case "27089":   // 거대한 환각
                    return true;
                default: return false;
            }
        }

        /// <summary>플레이어에게 뒷면 조우 카드 1장.</summary>
        public void SmGiveFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || p.Defeated) return;
            if (W97OfferReconPrevent(p)) return;   // 구간52 A2
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            p.FacedownEncounters.Add(c);
            Say($"{p.Label}: 뒷면 조우 카드 1장 ({reason})");
            W113OfferRobbieResponse(p, c);   // 구간63 E13
            Ui.Refresh();
        }

        /// <summary>
        /// 빌런이 피해를 받기 전에 대신하는 카드 — 교묘한 신기루(27090) · 모래 형태(27066).
        /// </summary>
        public bool SmTryInterceptVillainDamage(Card target, ref int amount)
        {
            if (!IsSm || target == null || target != Villain || Villain == null || amount <= 0) return false;
            // 강인함이 would-take 강제 난입보다 먼저 피해를 막는다(크로스본즈 방어구·종탑과 같은 순서).
            if (Villain.Tough) return false;
            Card mirage = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "27090");
            if (mirage != null)
            {
                Say("교묘한 신기루: 미스테리오에게 줄 피해 대신 덱 맨 위에서 카드 4장을 버리고 이 카드를 버립니다.");
                Villain.Attachments.Remove(mirage);
                mirage.Host = null;
                ToEncounterDiscard(mirage);
                DiscardTopCards(4, "교묘한 신기루");
                Ui.Refresh();
                return true;
            }
            Card sand = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "27066");
            if (sand != null && IsSandmanScenario)
            {
                Villain.Attachments.Remove(sand);
                sand.Host = null;
                ToEncounterDiscard(sand);
                Say("모래 형태: 샌드맨에게 줄 피해 대신 이 카드를 버리고 밀려드는 모래를 해결합니다.");
                SmSurgingSands("모래 형태");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>지금 조종 중인 [[웹 워리어]] 카드 수(아이덴티티 포함).</summary>
        public int SmWebWarriorCount()
        {
            int n = 0;
            if (HasTrait(Identity, "Web-Warrior")) n++;
            foreach (Card c in Play)
                if (c.Def.Kind != CardType.Hero && c.Def.Kind != CardType.AlterEgo && HasTrait(c, "Web-Warrior")) n++;
            return n;
        }

        /// <summary>지금 아이덴티티가 [[웹 워리어]]인가.</summary>
        public bool SmIsWebWarriorIdentity => HasTrait(Identity, "Web-Warrior");

        // ══════════════════════════════════════════════════════ 인쇄 키워드

        public bool IsGhostSpider => HeroDef != null && HeroDef.Code == "27001a";
        public bool IsMiles => HeroDef != null && HeroDef.Code == "27030a";

        /// <summary>[[심비오트]] 환경(플레이 영역).
        /// 웨이브5 재검사 C — 고름 덩어리(27124)는 다른 [[심비오트]] 환경이 없을 때만
        /// [[심비오트]] 환경으로 취급된다(전에는 특성 검사를 통과하지 못해 아예 세지 않았다).</summary>
        public List<Card> SmSymbioteEnvironments()
        {
            var list = new List<Card>();
            foreach (Card c in AllPlay)
            {
                if (c == null || c.Def == null) continue;
                if (c.Def.Kind == CardType.Environment && HasTrait(c, "Symbiote")) list.Add(c);
            }
            if (list.Count == 0)
            {
                Card mass = SideSchemes.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == "27124");
                if (mass != null) list.Add(mass);
            }
            return list;
        }

        /// <summary>순찰 — 이 하수인과 교전하는 동안 메인 음모를 저지할 수 없다.</summary>
        public bool SmPatrolBlocksMain =>
            Minions.Any(m => m != null && m.Def != null &&
                             ((m.Def.PatrolKeyword && !IsTextBlanked(m)) ||   // 구간21 근사 A2
                              W5FGrantPatrol(m) ||
                              m.Attachments.Any(a => a.Def != null && a.Def.Code == "32044") ||   // v3.9 게이트키퍼
                              (m.Def.Code == "27123" && SmSymbioteEnvironments().Count > 0)));

        /// <summary>완강 — 기절·혼란 상태가 될 수 없다.</summary>
        public bool SmIsStalwart(Card c)
        {
            if (c == null || c.Def == null) return false;
            if ((c.Def.StalwartKeyword && !IsTextBlanked(c)) || W5FGrantStalwart(c)) return true;   // 구간21 근사 A2
            PlayerState owner = ControllerOf(c);
            if (owner != null && c == owner.Identity && owner.Play.Any(x => x.Def.Code == "27188b" && !IsTextBlanked(x))) return true;
            return false;
        }

        /// <summary>침착 — 같은 종류의 상태 카드 2장이 있어야 기절·혼란.</summary>
        public bool SmIsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Steady && !IsTextBlanked(c)) return true;   // 구간21 재검수
            PlayerState owner = ControllerOf(c);
            if (owner != null && c == owner.Identity && owner.Play.Any(x => x.Def.Code == "27188a" && !IsTextBlanked(x))) return true;
            return false;
        }

        /// <summary>부가 음모의 '방해 X[per_hero]' — 없으면 -1.</summary>
        public int SmHinderPerHero(string code)
        {
            if (string.IsNullOrEmpty(code)) return -1;
            if (CardDatabase.All.TryGetValue(code, out CardDef d) && d.HinderPerHero > 0) return d.HinderPerHero;
            return -1;
        }

        /// <summary>
        /// v3.15.9 — Hinder는 시작 위협에 **더한다**(전에는 fallback을 덮어썼다).
        ///  실제 계산은 `PutSideScheme` 이 `SideSchemeHinderThreat` 로 한 곳에서 한다.
        /// </summary>
        public int SmSideSchemeThreat(Card c, int fallback)
        {
            if (!IsSm || c == null) return fallback;
            int per = SmHinderPerHero(c.Def.Code);
            return per > 0 ? fallback + per * PlayerCount : fallback;
        }

        /// <summary>승리 X — Wave 5 카드의 인쇄 승리 값(없으면 0).</summary>
        public static int SmVictoryValue(string code)
        {
            if (!string.IsNullOrEmpty(code) && CardDatabase.All.TryGetValue(code, out CardDef d))
                return d.VictoryValue;
            return 0;
        }

        /// <summary>격파된 카드를 승리 영역에 넣는다(승리 X / 승리 -1 포함).</summary>
        public bool SmTryScoreVictory(Card c)
        {
            if (c == null || c.Def == null) return false;
            int v = SmVictoryValue(c.Def.Code);
            if (v == 0) return false;
            // 봇 전 조합(2026-12-26) — 이미 승리 영역에 있어도 다른 구역 잔재를 걷어낸다(아래 RemoveCardFromAllZones).
            // 봇 전 조합(2026-12-26) — 부가 음모 버린 더미·조우 덱 등 다른 구역에
            // 남은 같은 인스턴스가 승리 영역과 겹치지 않게 전 구역에서 뺀다.
            RemoveCardFromAllZones(c);
            ResetCard(c);
            c.Zone = Zone.Victory;
            VictoryDisplay.Add(c);
            Say($"{Josa.QEul(c.Name)} 승리 영역에 넣습니다. (승리 {v})");
            Ui.Animate(AnimKind.Banner, null, "승리 " + v);
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 플레이어 부가 상태

        /// <summary>이번 페이즈에 어지러운 반사신경을 썼는가.</summary>
        public bool GhostSpiderReadyUsed => Active.GhostSpiderReadyUsedThisPhase;
        /// <summary>조지 스테이시(고스트 스파이더 전용 서포트).</summary>
        public Card GeorgeStacy => Play.FirstOrDefault(c => c.Def.Code == "27007");
        /// <summary>이번 라운드에 이중 생활(27032)을 썼는가.</summary>
        public bool SmSecondLifeUsed => Active.SmSecondLifeUsedThisRound;
        /// <summary>냉혈하게(27029)으로 이벤트를 쓸 수 없는가.</summary>
        public bool SmEventLocked => Active.SmEventLocked;

        /// <summary>
        /// 어지러운 반사신경 — 이벤트의 난입/반응 능력을 해결한 뒤 고스트 스파이더를 준비(페이즈당 1회).
        /// 웹 브레이슬릿(27009)이 있으면 함께 물어 카드 1장을 뽑는다.
        /// </summary>
        /// <summary>기본 능력 사용 뒤 반응 창에서 27002·27004를 내는 중인가(PlayBlockReason 우회).</summary>
        public bool SmBasicResponsePlay;
        // 2026-12-16 — 되치기(28012)·요 앤 롤(28026) 반응 창에서 PlayCard로 낼 때 InterruptOnly 차단을 통과시키는 플래그
        public bool HeroResponseWindowPlay;

        public void SmAfterEventPlayed(Card ev)
        {
            if (GameEnded || ev == null || ev.Def == null) return;
            if (!IsGhostSpider) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153
            // 웨이브5 검수 A — 능력 머리말 기준 판정(본문에서 난입/반응을 언급만 한 카드는 제외).
            string textEn = ev.Def.TextEn ?? "";
            bool hasInterruptOrResponse = textEn.Contains("Interrupt</b>") || textEn.Contains("Response</b>");
            if (!hasInterruptOrResponse) return;
            if (Form != Form.Hero || Identity == null) return;
            // 어지러운 반사신경(27001a) — 선택 반응이라 사용 여부를 묻는다.
            //   준비 상태일 때는 능력을 쓰지 않은 것으로 둔다(페이즈당 1회 소모 방지).
            if (!IsTextBlanked(Identity) && Identity.Exhausted &&
                LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("27001a", "dizzying-reflexes"), Identity, Active))
            {
                var dp = new ChoicePrompt
                {
                    Title = "어지러운 반사신경",
                    Message = "이벤트의 난입/반응 능력을 해결했습니다. 고스트 스파이더를 준비시킬까요? (페이즈당 1회)",
                    PreviewCode = "27001a",
                    CancelLabel = "넘어간다"
                };
                dp.Add("준비시킨다");
                if (Choose(dp) == 0)
                {
                    // 구간25 재검수 — 준비 금지(21158·21159·27170 등)로 막히면
                    // 페이즈당 1회 제한을 소모하지 않고 성공 로그도 남기지 않는다.
                    // 11016 시간 속에 얼어붙다 대체(버리기)가 실제로 일어났으면 쓴 것으로 본다.
                    Card frozen = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "11016");
                    bool readied = TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    bool replaced = frozen != null && !Identity.Attachments.Contains(frozen);
                    if (readied || replaced)
                    {
                        LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("27001a", "dizzying-reflexes"), Identity, Active);
                        Active.GhostSpiderReadyUsedThisPhase = true;
                        if (readied)
                        {
                            Say("어지러운 반사신경: 고스트 스파이더를 준비시킵니다.");
                            Ui.Animate(AnimKind.Status, Identity.Uid, "준비!");
                        }
                    }
                }
            }
            // 웹 브레이슬릿(27009) — 구간25 P2: (Max 1 per event) 이벤트당 전체 1회, 소진 → 카드 1장.
            foreach (Card bracelet in Play.Where(c => c.Def.Code == "27009" && !c.Exhausted && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded) break;
                var p = new ChoicePrompt { Title = "웹 브레이슬릿", PreviewCode = "27009", CancelLabel = "넘어간다" };
                p.Add("소진하고 카드 1장을 뽑는다");
                if (Choose(p) == 0)
                {
                    bracelet.Exhausted = true;
                    Say("웹 브레이슬릿: 소진하고 카드 1장을 뽑습니다.");
                    DrawToHand(1);
                    Ui.Refresh();
                    break;   // 구간25 P2 — 이벤트당 1회
                }
            }
        }

        /// <summary>
        /// 웨이브5 검수 A — 기본 능력(공격·저지·방어) 사용 뒤 반응.
        /// 고스트 스파이더: 고스트 킥(27002)·환상적인 공중제비(27004) 둘 다 어느 기본 능력 뒤에도
        ///   각각 최대 1장(조지 스테이시 장착본 포함).
        /// 마일즈: 내면의 힘(27037)·방어 메커니즘(27038)를 버리고 특수 능력 해결.
        /// </summary>
        public void SmOfferBasicPowerResponse(string kind)
        {
            if (GameEnded || Form != Form.Hero || HeroTriggersBlocked) return;
            if (IsGhostSpider && !Active.SmEventLocked)
            {
                foreach (string code in new[] { "27002", "27004" })
                {
                    if (GameEnded) return;
                    Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == code);
                    if (ev == null) continue;
                    int cost = ComputeCost(ev.Def);
                    if (!CanAfford(cost)) continue;
                    var p = new ChoicePrompt
                    {
                        Title = ev.Name,
                        Message = code == "27002"
                            ? "기본 능력을 사용했습니다. 카드를 내어 적 하나에게 피해 6을 줄까요?"
                            : "기본 능력을 사용했습니다. 카드를 내어 음모 하나에서 위협 5를 제거할까요?",
                        PreviewCode = code,
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add(ev.Name + $" — {(code == "27002" ? "피해 6" : "위협 5")} (비용 {cost})", ev);
                    if (Choose(p) != 0) continue;
                    if (!IsHandLike(ev)) continue;
                    Card george = GeorgeStacy;
                    bool fromGeorge = george != null && george.Attachments.Contains(ev);
                    if (fromGeorge)
                    {
                        george.Attachments.Remove(ev);
                        ev.Host = null;
                        ev.FaceDown = false;
                        ev.Zone = Zone.Hand;
                        EnterHand(Active, ev);
                    }
                    SmBasicResponsePlay = true;
                    bool played;
                    try { played = PlayCard(ev); }
                    finally { SmBasicResponsePlay = false; }
                    // 구간25 재검수 — 성공해 효과로 손에 돌아온 경우는 그대로 두고,
                    // 결제 취소 등 실패로 손에 남았을 때만 조지에게 다시 장착한다.
                    if (fromGeorge && !played && Hand.Contains(ev) && george != null && Play.Contains(george) && george.Attachments.Count < 3)
                    {
                        Hand.Remove(ev);
                        ev.Zone = Zone.Play;
                        ev.FaceDown = true;
                        ev.Host = george;
                        george.Attachments.Add(ev);
                    }
                    else if (fromGeorge && !played && Hand.Contains(ev))
                    {
                        // 그 사이 조지가 떠났으면 손에 챙기지 못하고 버린다.
                        Hand.Remove(ev);
                        ev.Host = null;
                        ev.FaceDown = false;
                        DiscardFromHand(ev);
                    }
                    Ui.Refresh();
                }
            }
            if (IsMiles)
            {
                foreach (string code in new[] { "27037", "27038" })
                {
                    // 구간25 재검수 — 사본마다 각자 히어로 반응이라 소진되지 않은 사본을 전부 묻는다.
                    foreach (Card up in Play.Where(c => c.Def.Code == code && !IsTextBlanked(c)).ToList())
                    {
                    if (GameEnded) return;
                    if (!Play.Contains(up)) continue;
                    var p = new ChoicePrompt
                    {
                        Title = up.Name,
                        Message = code == "27037"
                            ? "기본 능력을 사용했습니다. 내면의 힘을 버리고 베놈 블라스트를 해결할까요?"
                            : "기본 능력을 사용했습니다. 방어 메커니즘를 버리고 스파이더 위장을 해결할까요?",
                        PreviewCode = code,
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add(code == "27037" ? "버리고 베놈 블라스트" : "버리고 스파이더 위장", up);
                    if (Choose(p) != 0) continue;
                    if (!Play.Contains(up)) continue;
                    DiscardFromPlay(up, up.Name);
                    if (code == "27037") SmMilesVenomBlast("내면의 힘");
                    else SmMilesCamouflage("방어 메커니즘");
                    Ui.Refresh();
                    }
                }
            }
        }

        /// <summary>그웬 스테이시(일상) — 버린 더미의 멀티버스행 티켓을 덱에 섞거나 조지 스테이시를 준비.</summary>
        public void SmGhostSpiderAlterAbility()
        {
            if (!IsGhostSpider || Form != Form.AlterEgo || IsTextBlanked(Identity)) return;
            // v3.15.18 — 원문 "(Limit once per round.)" 인데 기존 강제 코드가 없었다. 공용 게이트로 새로 강제한다(RRG p.26-27).
            //   차감은 실제로 효과를 적용한 경우에만 한다(대상이 없어 헛걸음이면 소진하지 않는다 — 기존 동작 유지).
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("27001b", "action"), Identity, Active))
            {
                Say("그웬 스테이시의 행동은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            bool canTicket = Discard.Any(c => c.Def.Code == "27008");
            bool canReady = GeorgeStacy != null && GeorgeStacy.Exhausted;
            if (!canTicket && !canReady)
            {
                Say("그웬 스테이시: 버린 더미에 멀티버스행 티켓이 없고, 준비시킬 조지 스테이시도 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "그웬 스테이시",
                PreviewCode = "27001b",
                Message = "버린 카드 더미의 멀티버스행 티켓을 덱에 섞어 넣거나, 조지 스테이시를 준비시킵니다. (라운드당 1회)",
                CancelLabel = "넘어간다"
            };
            if (canTicket) p.Add("멀티버스행 티켓을 덱에 섞어 넣는다", "ticket");
            if (canReady) p.Add("조지 스테이시를 준비시킨다", "ready");
            int pick = Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return;
            bool applied = false;
            if ((string)p.Options[pick].Tag == "ticket")
            {
                Card ticket = Discard.FirstOrDefault(c => c.Def.Code == "27008");
                if (ticket == null) { Say("그웬 스테이시: 버린 카드 더미에 멀티버스행 티켓이 없습니다."); return; }
                Discard.Remove(ticket);
                ResetCard(ticket);
                ticket.Zone = Zone.Deck;
                Deck.Add(ticket);
                Shuffle(Deck);
                Say("그웬 스테이시: 멀티버스행 티켓을 덱에 섞어 넣습니다.");
                applied = true;
            }
            else
            {
                Card gs = GeorgeStacy;
                if (gs == null) { Say("그웬 스테이시: 조지 스테이시가 플레이 영역에 없습니다."); return; }
                // 구간25 E10 — 27170 등 준비 금지를 TryReady로 적용하고, 막히면 한도를 쓰지 않는다.
                if (!TryReady(gs, "그웬 스테이시")) { Say("그웬 스테이시: 조지 스테이시를 준비시킬 수 없습니다."); return; }
                Say("그웬 스테이시: 조지 스테이시를 준비시킵니다.");
                applied = true;
            }
            if (applied)
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("27001b", "action"), Identity, Active);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 스파이더맨(마일즈) 특수

        /// <summary>
        /// 웨이브5 검수 A — 마일스 모랄레스(27030b) 반응: 일상 형태로 전환한 뒤
        /// 버린 카드 더미의 스파이더맨 카드(아이덴티티 전용) 1장을 덱에 섞어 넣을 수 있다.
        /// </summary>
        public void SmMilesAlterResponse()
        {
            if (GameEnded || !IsMiles || Form != Form.AlterEgo || IsTextBlanked(Identity)) return;
            var cards = Discard.Where(c => c.Def != null && c.Def.Set == "spider_man_morales" &&
                                           c.Def.Faction == Faction.Hero).ToList();
            if (cards.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "마일스 모랄레스",
                Message = "일상 형태로 전환했습니다. 버린 카드 더미의 스파이더맨 카드 1장을 덱에 섞어 넣을까요?",
                PreviewCode = "27030b",
                CancelLabel = "넘어간다"
            };
            foreach (Card c in cards) p.Add(c.Name, c);
            int pick = Choose(p);
            if (pick < 0 || pick >= p.Options.Count) return;
            Card chosen = (Card)p.Options[pick].Tag;
            if (!Discard.Contains(chosen)) return;
            Discard.Remove(chosen);
            ResetCard(chosen);
            chosen.Zone = Zone.Deck;
            Deck.Add(chosen);
            Shuffle(Deck);
            Say($"마일스 모랄레스: {Josa.QEul(chosen.Name)} 덱에 섞어 넣습니다.");
            Ui.Refresh();
        }

        /// <summary>베놈 블라스트 — 적 하나에게 피해 2점, 그 적을 기절.</summary>
        public void SmMilesVenomBlast(string reason = "베놈 블라스트")
        {
            if (GameEnded) return;
            Card target = PickEnemy(reason + " — 피해 2 · 기절", true, true, true);
            if (target == null) { Say(reason + ": 대상이 없습니다."); return; }
            Say($"{reason}: {target.Name}에게 피해 2점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
            Ui.Pause(200);
            DealDamage(target, 2, false, reason, true);
            if (EnemyAsSameCharacter(target) != null) AddStatus(target, Status.Stunned, "기절");
            Ui.Refresh();
        }

        /// <summary>스파이더 위장 — 스파이더맨에게 강인함, 적 하나를 혼란.</summary>
        public void SmMilesCamouflage(string reason = "스파이더 위장")
        {
            if (GameEnded) return;
            AddStatus(Identity, Status.Tough, "강인함");
            Say($"{reason}: 스파이더맨이 강인함 상태가 됩니다.");
            Card target = PickEnemy(reason + " — 혼란", true, true, true);
            if (target == null) { Say(reason + ": 혼란시킬 대상이 없습니다."); return; }
            AddStatus(target, Status.Confused, "혼란");
            Ui.Refresh();
        }

        public bool SmHeroSpecial()
        {
            if (!IsMiles) return false;
            var p = new ChoicePrompt { Title = HeroName, PreviewCode = "27030a", CancelLabel = "넘어간다" };
            p.Add("베놈 블라스트 — 피해 2 · 기절");
            p.Add("스파이더 위장 — 강인함 · 혼란");
            int pick = Choose(p);
            if (pick == 0) SmMilesVenomBlast();
            else if (pick == 1) SmMilesCamouflage();
            return true;
        }

        // ══════════════════════════════════════════════════════ 샌드맨 — 도시의 거리

        public Card SmCityStreets { get; private set; }
        public int SmSandCounters => SmCityStreets != null ? SmCityStreets.Counters : 0;

        /// <summary>도시의 거리 환경을 놓는다(다른 환경을 버리지 않는다).</summary>
        public Card SmPutEnvironment(string code, string reason, int counters = 0)
        {
            Card c = SmFindInPlay(code);
            if (c == null && CardDatabase.All.ContainsKey(code)) c = NewCard(code);
            if (c == null) return null;
            if (c.Zone != Zone.Play)
            {
                if (c.Zone == Zone.EncounterDeck) EncounterDeck.Remove(c);
                if (c.Zone == Zone.EncounterDiscard) EncounterDiscard.Remove(c);
                if (c.Zone == Zone.SetAside) SetAside.Remove(c);
                ResetCard(c);
                c.Zone = Zone.Play;
                c.FaceDown = false;
                FirstPlayer.Play.Add(c);
            }
            if (counters > 0) c.Counters = counters;
            if (!string.IsNullOrEmpty(reason)) Say($"{reason}: 환경 {Josa.QIga(c.Name)} 플레이 영역에 있습니다.");
            return c;
        }

        /// <summary>도시의 거리 — '밀려드는 모래': 모래 카운터 1개, 그 수만큼 조우 덱 위를 버린다.</summary>
        public int SmSurgingSands(string reason)
        {
            if (SmCityStreets == null) return 0;
            SmCityStreets.Counters++;
            int n = SmCityStreets.Counters;
            Say($"{reason} — 밀려드는 모래: 모래 카운터 +1 (총 {n}) · 조우 덱 위에서 {n}장을 버립니다.");
            Ui.Animate(AnimKind.Flash, SmCityStreets.Uid, "+1");
            int sandmanCards = 0;
            for (int i = 0; i < n; i++)
            {
                Card top = TopEncounter();
                if (top == null) break;
                if (top.Def.Set != null && top.Def.Set.StartsWith("sandman", StringComparison.Ordinal)) sandmanCards++;
                Say($"  버림: {top.Name}");
                ToEncounterDiscard(top);
            }
            Ui.Refresh();
            return sandmanCards;
        }

        /// <summary>도시의 거리 히어로 행동 — 캐릭터 소진 → 공격 수치만큼 모래 카운터 제거.</summary>
        public void SmCityStreetsAction()
        {
            if (SmCityStreets == null) return;
            if (Form != Form.Hero) { Say("도시의 거리: 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            PlayerState p = Active;
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). "(Limit once per round per player.)" —
            //   공유 환경이라 플레이어별로 센다(PerPlayer). SmCityStreetsUsedThisRound 쓰기는 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("27065", "action"), SmCityStreets, p))
            {
                Say("도시의 거리: 이번 라운드에는 이미 사용했습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var candidates = new List<Card>();
            if (Identity != null && !Identity.Exhausted && Form == Form.Hero) candidates.Add(Identity);
            candidates.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted));
            if (candidates.Count == 0) { Say("도시의 거리: 소진할 캐릭터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card pick = candidates.Count == 1 ? candidates[0] : PickCharacter("도시의 거리", candidates);
            if (pick == null) return;
            int atk = pick == Identity ? HeroAtk : AllyAtk(pick);
            pick.Exhausted = true;
            int before = SmCityStreets.Counters;
            int real = Math.Min(Math.Max(0, atk), before);
            SmCityStreets.Counters = Math.Max(0, before - real);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("27065", "action"), SmCityStreets, p);
            p.SmCityStreetsUsedThisRound = true;
            Say($"도시의 거리: {pick.Name} 소진 → 모래 카운터 {real}개 제거 ({before} → {SmCityStreets.Counters})");
            Ui.Animate(AnimKind.Status, SmCityStreets.Uid, "-" + real);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 베놈 — 종탑

        public Card SmBellTower { get; private set; }
        public bool SmBellRinging => SmBellTower != null && SmBellTower.Def.Code == "27077b";
        /// <summary>종탑을 지켜라(27079)가 플레이 영역에 있으면 종탑 본문이 무효다(부가 음모라 장착물이 아니다).</summary>
        public bool SmBellTextBlanked => SideSchemes.Any(x => x.Def != null && x.Def.Code == "27079");
        public int SmBellLimit => 3 * PlayerCount;

        /// <summary>
        /// 구간26 판단 P1·근사 A2 — 종탑 상시 능력 뒤집힘: 고요 면에서 카운터가
        /// 한도(3[per_hero]) 이상이거나 울림 면에서 카운터가 0이 되면 그 즉시 뒤집는다.
        /// 상시 능력은 종탑 본문이므로 종탑을 지켜라(27079)로 본문이 무효인 동안에는
        /// 뒤집지 않는다(27079 자신의 공개 효과로 뒤집는 것은 SmFlipBellTower 직접 호출).
        /// </summary>
        public bool SmBellTowerConstantFlip()
        {
            if (SmBellTower == null || SmBellTextBlanked) return false;
            if (!SmBellRinging && SmBellTower.Counters >= SmBellLimit)
            {
                SmFlipBellTower("종소리 카운터 3[per_hero] 도달");
                return true;
            }
            if (SmBellRinging && SmBellTower.Counters <= 0)
            {
                SmFlipBellTower("종소리 카운터 없음");
                return true;
            }
            return false;
        }

        /// <summary>종탑이 카드를 뒤집는다 — 고요 ↔ 울림.</summary>
        public void SmFlipBellTower(string reason)
        {
            if (SmBellTower == null) return;
            bool ringing = SmBellRinging;
            string next = ringing ? "27077a" : "27077b";
            if (!CardDatabase.All.ContainsKey(next)) return;
            SmBellTower.Host = null;
            if (!CardDatabase.All.ContainsKey(next)) return;
            var old = SmBellTower;
            Card flipped = NewCard(next);
            flipped.Zone = Zone.Play;
            flipped.Counters = ringing ? 0 : old.Counters;
            SmRemoveFromPlay(old);
            PreserveReplacedFace(old);
            FirstPlayer.Play.Add(flipped);
            SmBellTower = flipped;
            Say($"{reason}: 종탑이 [{(!ringing ? "울림" : "고요")}] 면으로 뒤집힙니다." +
                (ringing ? " (종소리 카운터 모두 제거)" : ""));
            Ui.Animate(AnimKind.Banner, null, !ringing ? "종탑 울림!" : "종탑 고요");
            Ui.Refresh();
        }

        /// <summary>종탑 난입 — 공격으로 베놈에게 줄 피해를 대신 종소리 카운터로.</summary>
        public bool SmBellTowerIntercept(Card target, ref int amount)
        {
            // 구간26 E2 — 종탑 난입은 베놈에게 줄 공격 피해만(하수인 피해는 가로채지 않는다).
            if (!IsVenomScenario || target == null || target != Villain || SmBellTower == null || SmBellRinging || amount <= 0) return false;
            if (SmBellTextBlanked) return false;   // 종탑을 지켜라 — 본문 무효
            // v3.7 (5-2) — 베놈이 강인함 상태면 그 피해는 강인함이 먼저 막는다.
            //  (전에는 강인함을 남겨 둔 채 종소리 카운터로 바꾸어 버렸다.)
            if (Villain != null && Villain.Tough)
            {
                Say("종탑: 베놈이 강인함 상태라 피해를 종소리 카운터로 바꿀 수 없습니다.");
                return false;
            }
            var p = new ChoicePrompt
            {
                Title = "종탑",
                PreviewCode = "27077a",
                Message = $"베놈에게 줄 피해 {amount}점을 대신 종소리 카운터로 놓을까요? (현재 {SmBellTower.Counters}/{SmBellLimit})",
                CancelLabel = "넘어간다"
            };
            p.Add("종소리 카운터로 놓는다");
            if (Choose(p) != 0) return false;
            SmBellTower.Counters += amount;
            Say($"종탑: 피해 {amount}점을 종소리 카운터로 놓습니다. ({SmBellTower.Counters}/{SmBellLimit})");
            Ui.Animate(AnimKind.Flash, SmBellTower.Uid, "+" + amount);
            SmBellTowerConstantFlip();   // 구간26 P1·A2 — 상시 능력(본문 무효 중 차단)
            Ui.Refresh();
            return true;
        }

        /// <summary>울림 면 — 베놈이 받는 모든 피해 +1.</summary>
        public int SmVenomDamageBonus(Card target)
        {
            if (!IsVenomScenario || target == null || !SmBellRinging || SmBellTextBlanked) return 0;
            if (target != Villain) return 0;
            return 1;
        }

        /// <summary>울림 면 강제 난입 — 베놈의 공격 피해를 종소리 카운터로 1점씩 방지.</summary>
        public int SmBellTowerPreventAttackDamage(int amount)
        {
            if (!IsVenomScenario || !SmBellRinging || SmBellTower == null || amount <= 0) return amount;
            if (SmBellTextBlanked) return amount;
            int take = Math.Min(amount, SmBellTower.Counters);
            int prevent = SmBellTower.Counters >= amount ? amount : SmBellTower.Counters;
            SmBellTower.Counters -= take;
            if (prevent > 0)
            {
                Say($"종탑(울림): 종소리 카운터 {prevent}개를 제거해 피해 {prevent}점을 방지합니다. (남은 {SmBellTower.Counters})");
                Ui.Animate(AnimKind.Flash, SmBellTower.Uid, "-" + prevent);
            }
            SmBellTowerConstantFlip();   // 구간26 P1·A2 — 상시 능력(본문 무효 중 차단)
            return Math.Max(0, amount - prevent);
        }

        /// <summary>신랄한 응수(27082) — 이번 활성화에 앞면이 되는 부스트 카드마다 아이콘 +1.</summary>
        public int SmBoostIconBonusPerCard;

        /// <summary>아이덴티티에 뒷면 부스트 카드 1장을 놓는다(베놈 '복수').</summary>
        public void SmPlaceBoostOnIdentity(string reason) { SmPlaceBoostOnIdentityFor(Active, reason); }

        public void SmPlaceBoostOnIdentityFor(PlayerState who, string reason)
        {
            if (who == null || who.Defeated) return;
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            who.SmIdentityBoosts.Add(c);
            Say($"{reason}: {who.Label}의 아이덴티티에 뒷면 부스트 카드 1장 (총 {who.SmIdentityBoosts.Count}장)");
            Ui.Refresh();
        }

        /// <summary>베놈이 활성화할 때 아이덴티티의 뒷면 부스트 카드를 옮긴다 — 부스트 아이콘으로 더한다.</summary>
        public int SmMoveIdentityBoostsToVenom()
        {
            if (!IsVenomScenario || Active == null || Active.SmIdentityBoosts.Count == 0) return 0;
            int icons = 0;
            var moved = new List<Card>();
            foreach (Card c in Active.SmIdentityBoosts.ToList())
            {
                Active.SmIdentityBoosts.Remove(c);
                c.FaceDown = false;
                BoostCards.Add(c);
                // 정리 3단계 항목12 — 베놈에게 옮겨 주어진 부스트에도 하늘 높이 제시
                // (암약 활성화면 LastBoostKind가 걸러 낸다). 아이콘은 교환 후 카드로 센다.
                Card current = W97OfferUpUpAway(LastBoostKind, c, BoostCards, Villain);
                moved.Add(current);
                icons += current.Def.Boost + SmBoostIconBonusPerCard;
                Say($"우리 좀 내버려 둬!: 아이덴티티의 뒷면 부스트 카드 '{current.Name}' (아이콘 +{current.Def.Boost + SmBoostIconBonusPerCard})을 베놈에게 옮깁니다.");
            }
            Ui.Refresh();
            // 구간41 E2 — 공중 민첩성으로 부스트를 무시하면 옮긴 카드 아이콘도 0이다.
            if (CancelBoostAbility) return 0;
            // 구간14 재검수 A — 옮긴 카드 아이콘 세기도 보정 경유(카드당 보너스는 고정분).
            return moved.Count == 0 ? 0 : CountBoostIcons(icons, moved);
        }

        // 베놈 (III) '응보' — 이번 턴 첫 공격인지 추적(플레이어·라운드별 공격 횟수).
        private readonly Dictionary<string, int> _smPlayerAttackCount = new Dictionary<string, int>();
        private int _smCurrentAttackOrdinal;

        /// <summary>플레이어 캐릭터의 공격 개시 기록(StrikeAndRetaliate에서 부른다).</summary>
        public void SmNotePlayerAttack(Card attacker)
        {
            _smCurrentAttackOrdinal = 0;
            if (!IsVenomScenario || Villain == null || Villain.Def.Code != "27075") return;
            if (attacker == null || !(attacker == Identity || Play.Contains(attacker))) return;
            string key = Round + ":" + (Active != null ? Active.Index : 0);
            int n;
            _smPlayerAttackCount.TryGetValue(key, out n);
            _smPlayerAttackCount[key] = n + 1;
            _smCurrentAttackOrdinal = n + 1;
        }

        /// <summary>베놈의 '복수/응보' — 당신이나 동료가 베놈을 공격해 피해를 준 뒤.</summary>
        public void SmVenomVengeance(Card attacker, Card target, int amount)
        {
            if (!IsVenomScenario || target == null || target != Villain || amount <= 0) return;
            if (attacker == null) return;
            bool playerChar = attacker == Identity || Play.Contains(attacker);
            if (!playerChar) return;
            int n = 1;
            if (Villain.Def.Code == "27075")
            {
                // (III) 응보: 이번 턴 첫 공격이면 2장. 공격 기록이 없는 직접 피해 공격은
                //  그 라운드 첫 기록으로 보아 2장(근사 — Strike 경로가 대부분을 잡는다).
                string key = Round + ":" + (Active != null ? Active.Index : 0);
                int cnt;
                _smPlayerAttackCount.TryGetValue(key, out cnt);
                if (_smCurrentAttackOrdinal == 1 || (_smCurrentAttackOrdinal == 0 && cnt == 0)) n = 2;
                if (cnt == 0) _smPlayerAttackCount[key] = 1;
            }
            for (int i = 0; i < n; i++) SmPlaceBoostOnIdentity(n > 1 ? "응보 (이번 턴 첫 공격)" : "복수");
        }

        // ══════════════════════════════════════════════════════ 미스테리오 — 환영

        /// <summary>
        /// 구간26 근사 A1 — 미스테리오의 활성화로 뽑힌 부스트 카드 집합. 환영 부스트의
        /// 목적지 이동은 "미스테리오의 활성화 중 부스트 카드를 해결한 뒤"에만 적용되므로,
        /// 악당 하수인 활성화 등 다른 활성화의 부스트 정리에서는 환영 카드도 조우 버린
        /// 더미로 간다. 뽑는 시점에 활성화 주체를 기록해 정리 시점의 상태 변화와 무관하게 판정한다.
        /// </summary>
        internal readonly HashSet<Card> SmMysterioBoostCards = new HashSet<Card>();

        /// <summary>DrawBoostCards가 뽑은 부스트를 기록한다 — 활성화 주체가 미스테리오(빌런)일 때만.</summary>
        public void SmNoteBoostCardsDrawn(IEnumerable<Card> cards, Card activatingEnemy)
        {
            if (!IsMysterioScenario || cards == null) return;
            if (activatingEnemy != null && activatingEnemy != Villain)
            {
                // 하수인 활성화 부스트는 제외 — 같은 카드의 낡은 기록도 지운다.
                foreach (Card c in cards) if (c != null) SmMysterioBoostCards.Remove(c);
                return;
            }
            foreach (Card c in cards) if (c != null) SmMysterioBoostCards.Add(c);
        }

        /// <summary>
        /// 구간26 근사 A1 — 부스트 해결 직후(피해·위협 계산 전) 환영 부스트를 목적지로 옮긴다.
        /// 활성화 종료의 부스트 정리(DiscardBoostCards)까지 미루지 않는다.
        /// </summary>
        public void SmRouteMysterioIllusionBoosts()
        {
            if (!IsMysterioScenario) return;
            foreach (Card boost in BoostCards.ToList())
                SmMysterioIllusionBoost(boost, "미스테리오");
        }

        /// <summary>
        /// [[환영]] 부스트 카드 처리 — 미스테리오 단계에 따라 <b>당신의</b> 버린 더미(I)/
        /// 덱 맨 아래(II)/덱 맨 위(III)에 놓는다. 처리했으면 true(부스트 정리에서 제외).
        /// 구간26 A1 — 미스테리오의 활성화로 뽑힌 부스트 카드만 대상이다.
        /// </summary>
        public bool SmMysterioIllusionBoost(Card boost, string reason)
        {
            if (!IsMysterioScenario || boost == null || boost.Def == null) return false;
            if (!SmMysterioBoostCards.Contains(boost)) return false;
            if (!HasTrait(boost, "Illusion")) return false;
            SmMysterioBoostCards.Remove(boost);
            string code = Villain != null ? Villain.Def.Code : "";
            int mode = code == "27084" ? 0 : code == "27085" ? 1 : 2;
            string label = mode == 0 ? "당신의 버린 카드 더미" : mode == 1 ? "당신의 덱 맨 아래" : "당신의 덱 맨 위";
            Say($"{reason}: [[환영]] 부스트 {Josa.QEul(boost.Name)} {label}에 놓습니다.");
            EncounterDeck.Remove(boost);
            EncounterDiscard.Remove(boost);
            SetAside.Remove(boost);
            ResetCard(boost);
            if (mode == 0)
            {
                boost.Zone = Zone.Discard;
                boost.FaceDown = false;
                Discard.Add(boost);
            }
            else
            {
                boost.Zone = Zone.Deck;
                boost.FaceDown = true;
                if (mode == 1) Deck.Add(boost);
                else Deck.Insert(0, boost);
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>변화하는 환영(27091)이 초과 피해로 격파됐는지(DealDamage가 기록).</summary>
        public bool SmShiftingExcessDefeat;

        /// <summary>거울의 미로(27087)/현실의 끝(27088) 강제 난입이 지금 적용되는가.</summary>
        public bool SmMazeApplies(Card c)
        {
            if (!IsMysterioScenario || c == null || c.Def == null) return false;
            string scheme = MainScheme != null ? MainScheme.Def.Code : "";
            if (scheme != "27087" && scheme != "27088") return false;
            return c.Def.Faction == Faction.Encounter && !IsCampaignAllyCard(c.Def);
        }

        /// <summary>
        /// 거울의 미로 강제 난입 — <b>당신의 덱에서</b> 조우 카드를 뽑거나 버리려 할 때
        /// (덱에 섞어 넣을 때가 아니다) 대신 뒷면 조우 카드로 받고 카드 1장을 뽑는다.
        /// 호출부는 이미 덱에서 카드를 뺀 상태다. 적용됐으면 true.
        /// </summary>
        public bool SmMazeOfMirrorsInterrupt(Card c, bool drawReplacement = true)
        {
            return SmMazeOfMirrorsInterrupt(Active, c, drawReplacement);
        }

        /// <summary>
        /// 거울의 미로 강제 난입(덱 주인 지정) — 전 세계 물류처럼 남의 덱에서 버리는
        /// 경우에도 뒷면 조우 카드와 대체 드로우는 덱 주인("당신")이 받는다.
        /// </summary>
        public bool SmMazeOfMirrorsInterrupt(PlayerState owner, Card c, bool drawReplacement = true)
        {
            if (owner == null || !SmMazeApplies(c)) return false;
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            W97DealFacedownEncounter(owner, c);   // 구간52 A2
            Say($"거울의 미로: 덱의 조우 카드를 뒷면 조우 카드로 받습니다. (뒷면 조우 {owner.FacedownEncounters.Count}장) · 카드 1장 드로우");
            if (drawReplacement) using (As(owner)) DrawToHand(1);
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 플레이어 덱에서 이미 꺼낸 카드를 버리는 공용 경로 — 거울의 미로 강제 난입을
        /// 먼저 거친다. 덱 맨 위 N장을 보고 나머지를 버리는 효과(전 세계 물류·퓨처리스트)가
        /// 버린 더미에 직접 넣어 미로를 우회하던 것을 막는다(봇 검수 2026-12-15).
        /// 미로로 전환됐으면 true.
        /// </summary>
        public bool DiscardFromPlayerDeck(PlayerState owner, Card c)
        {
            if (owner == null || c == null) return false;
            if (SmMazeOfMirrorsInterrupt(owner, c)) return true;
            ResetCard(c);
            c.Zone = Zone.Discard;
            owner.Discard.Add(c);
            return false;
        }

        // ══════════════════════════════════════════════════════ 시니스터 식스 — 활성 카운터

        /// <summary>빌런의 활성화 순서(특성 "Activation Order X"). 없으면 99.</summary>
        public static int SmActivationOrder(Card villain)
        {
            if (villain == null || villain.Def == null || string.IsNullOrEmpty(villain.Def.Traits)) return 99;
            string tr = villain.Def.Traits;
            int idx = tr.IndexOf("Activation Order", StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return 99;
            int i = idx + "Activation Order".Length;
            while (i < tr.Length && tr[i] == ' ') i++;
            int start = i;
            while (i < tr.Length && char.IsDigit(tr[i])) i++;
            if (i > start && int.TryParse(tr.Substring(start, i - start), out int n)) return n;
            return 99;
        }

        /// <summary>같은 이름의 하수인(시니스터 어설트)이 이미 있는가 — 빌런과 하수인은 같은 이름 금지.</summary>
        public bool SmNameInPlay(string name)
        {
            foreach (Card v in CrewVillains) if (v.Def.Ko.StartsWith(name, StringComparison.Ordinal)) return true;
            foreach (Card m in Minions) if (m.Def.Ko == name) return true;
            return false;
        }

        /// <summary>활성 카운터를 다음 빌런(활성화 순서)으로 옮긴다.</summary>
        public void SmMoveActiveCounter(string reason)
        {
            if (!IsSinisterSix || CrewVillains.Count == 0) return;
            Card cur = ActiveCrewVillain;
            int curOrder = SmActivationOrder(cur);
            Card next = null;
            foreach (Card v in CrewVillains)
            {
                if (v == cur) continue;
                int o = SmActivationOrder(v);
                if (o > curOrder && (next == null || o < SmActivationOrder(next))) next = v;
            }
            if (next == null)
            {
                foreach (Card v in CrewVillains)
                {
                    if (v == cur) continue;
                    int o = SmActivationOrder(v);
                    if (next == null || o < SmActivationOrder(next)) next = v;
                }
            }
            if (next == null)
            {
                Say($"{reason}: 다른 빌런이 없어 활성 카운터가 그대로입니다.");
                return;
            }
            ActiveCrewIndex = CrewVillains.IndexOf(next);
            Villain = next;
            Say($"{reason}: 활성 카운터 → {next.Name} (활성화 순서 {SmActivationOrder(next)})");
            Ui.Refresh();
        }

        /// <summary>매복! — 따로 놓인 빌런 하나를 무작위로 골라 놓고 활성 카운터를 놓는다.</summary>
        public Card SmAmbush(string reason)
        {
            if (!IsSinisterSix) return null;
            var aside = SetAside.Where(c => c.Def.Kind == CardType.Villain).ToList();
            Card placed = null;
            if (aside.Count > 0)
            {
                Card v = aside[Rng.Next(aside.Count)];
                SetAside.Remove(v);
                ResetCard(v);
                v.Zone = Zone.Play;
                v.MaxHp = v.Def.Hp * PlayerCount;
                if (v.Def.ToughOnEntry) v.Status |= Status.Tough;
                CrewVillains.Add(v);
                ActiveCrewIndex = CrewVillains.Count - 1;
                Villain = v;
                Say($"{reason}: 매복! — 따로 놓인 빌런 {Josa.Iga(v.Name)} 등장하고 활성 카운터를 받습니다.");
                Ui.Animate(AnimKind.BigBanner, null, v.Def.Ko + " 매복!");
                Ui.Sound(SoundKind.Bad);
                Ui.Refresh();
                placed = v;
            }
            else Say($"{reason}: 매복! — 따로 놓인 빌런이 없습니다.");
            // 결정 사안 9 — 전문가 매복 위협 2는 빌런이 실제로 배치된 경우에만 놓는다.
            if (SmIsExpert && placed != null)
            {
                Card light = SmFindInPlay("27102a") ?? SmFindInPlay("27102b");
                // 웨이브5 구간 D — 직접 대입 우회 수정: 위협 방지 난입 창을 거친다.
                if (light != null) PlaceThreat(light, 2, "매복! (전문가)");
            }
            return placed;
        }

        /// <summary>시니스터 식스 빌런 격파 — 위협 제거(4/7) 후 따로 놓는다.</summary>
        public void SmSinisterSixDefeated(Card villain)
        {
            int idx = CrewVillains.IndexOf(villain);
            if (idx < 0) return;
            Say($"{villain.Name} 격파!");
            Ui.Animate(AnimKind.BigBanner, null, villain.Def.Ko + " 격파!");
            Ui.Sound(SoundKind.Win);
            foreach (Card a in villain.Attachments.ToList())
            {
                villain.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
            }
            bool wasActive = villain == Villain;
            Card previousActive = Villain;
            CrewVillains.RemoveAt(idx);
            bool others = CrewVillains.Count > 0;
            int deadOrder = SmActivationOrder(villain);
            int remove = others ? 4 : 7;
            Card scheme = null;
            // 위협 제거가 막힌 부가 음모(무력 돌격 방벽의 다른 음모 · 도발적인 위압의 끝의 빛)는
            //  후보에서 빼서 선택이 헛되지 않게 한다.
            var choices = SideSchemes.Where(s => s.Threat > 0
                && !(s.Def.Code != "27107" && SideSchemes.Any(x => x.Def.Code == "27107"))
                && !((s.Def.Code == "27102a" || s.Def.Code == "27102b")
                     && CrewVillains.Any(v => v.Attachments.Any(a => a.Def.Code == "27104")))).ToList();
            if (choices.Count == 1) scheme = choices[0];
            else if (choices.Count > 1) scheme = PickSchemeList("격파될 때 — 위협 제거", choices);
            if (scheme != null)
            {
                Say($"격파될 때: {scheme.Name}에서 위협 {remove} 제거");
                RemoveThreat(scheme, remove, villain.Def.Ko + " 격파", ThreatRemovalSource.Encounter);
            }
            else Say($"격파될 때: 위협을 제거할 부가 음모가 없습니다.");
            ResetCard(villain);
            villain.Damage = 0;
            villain.Zone = Zone.SetAside;
            SetAside.Add(villain);
            Say($"{Josa.Eul(villain.Name)} 따로 놓습니다.");
            if (!others)
            {
                // 탈출하지 않는 한 승리할 수 없다 — 빌런이 없어도 게임은 계속된다(끝의 빛을 해결해야 승리).
                Say("빌런이 모두 쓰러졌습니다. 끝의 빛에서 탈출해야 승리할 수 있습니다.");
                ActiveCrewIndex = 0;
                Villain = null;
                Ui.Refresh();
                return;
            }
            if (!wasActive && previousActive != null && CrewVillains.Contains(previousActive))
            {
                // 비활성 빌런 격파는 활성 카운터를 옮기지 않는다(룰북: 활성 빌런 격파 때만 이동).
                ActiveCrewIndex = CrewVillains.IndexOf(previousActive);
                Villain = previousActive;
                Say($"남은 빌런 {CrewVillains.Count}명 · 활성 빌런: {Villain.Name}");
                Ui.Refresh();
                return;
            }
            // 격파된 빌런의 활성화 순서 다음 빌런에게 활성 카운터.
            Card next = null;
            foreach (Card v in CrewVillains)
            {
                int o = SmActivationOrder(v);
                if (o > deadOrder && (next == null || o < SmActivationOrder(next))) next = v;
            }
            if (next == null)
                foreach (Card v in CrewVillains)
                    if (next == null || SmActivationOrder(v) < SmActivationOrder(next)) next = v;
            ActiveCrewIndex = next != null ? CrewVillains.IndexOf(next) : 0;
            Villain = next ?? CrewVillains[0];
            Say($"남은 빌런 {CrewVillains.Count}명 · 활성 빌런: {Villain.Name}");
            Ui.Refresh();
        }

        /// <summary>'끝의 빛'이 추격! 면으로 뒤집혀 탈출했는가.</summary>
        public bool LightAtTheEndEscaped { get; set; }

        // ══════════════════════════════════════════════════════ 베놈 고블린 — 메인 음모 3장 · 글라이더

        public readonly List<Card> SmMains = new List<Card>();
        public int SmGliderIndex = 1;
        public Card SmGliderScheme => SmGliderIndex >= 0 && SmGliderIndex < SmMains.Count ? SmMains[SmGliderIndex] : MainScheme;

        /// <summary>글라이더 카운터를 다른 메인 음모로 옮긴다 — MainScheme/Threat 를 그 음모로 맞춘다.</summary>
        public void SmMoveGlider(int index, string reason)
        {
            if (!IsVenomGoblin || SmMains.Count == 0) return;
            if (index < 0 || index >= SmMains.Count) return;
            if (index == SmGliderIndex) return;
            // 지금 메인 음모의 위협을 카드에 저장하고, 새 음모의 위협을 읽어 온다.
            if (MainScheme != null && SmMains.Contains(MainScheme))
                MainScheme.Threat = Threat;
            SmGliderIndex = index;
            MainScheme = SmMains[index];
            Threat = MainScheme.Threat;
            MainStageIndex = SmMainStageIndexOf(MainScheme);
            Say($"{reason}: 글라이더 카운터 → {MainScheme.Name} (위협 {Threat}/{SmSchemeCap(index)})");
            Ui.Refresh();
        }

        /// <summary>메인 음모 카드의 원래 단계 위치(로어 0 · 미드타운 1 · 어퍼 2).
        /// 웨이브5 재검사 C — 음모가 뒤집혀 SmMains에서 빠지면 인덱스가 밀리므로
        /// 임계치·에스컬레이션·특수는 위치가 아니라 카드 코드로 판정한다.</summary>
        public static int SmMainStageIndexOf(Card scheme)
        {
            string code = scheme != null && scheme.Def != null ? scheme.Def.Code : "";
            return code == "27117a" ? 0 : code == "27118a" ? 1 : code == "27119a" ? 2 : 0;
        }

        /// <summary>지금 그 메인 음모의 위협(글라이더 음모는 게임 Threat가 정본).</summary>
        public int SmMainThreatAt(int index)
        {
            if (index < 0 || index >= SmMains.Count) return 0;
            return index == SmGliderIndex ? Threat : SmMains[index].Threat;
        }

        public int SmSchemeCap(int index)
        {
            if (index < 0 || index >= SmMains.Count) return 10;
            int stage = SmMainStageIndexOf(SmMains[index]);
            int printed = MainStages.Count > stage ? MainStages[stage].Threat : SmMains[index].Def.Threat;
            // 인쇄 임계치는 [per_hero]다(11/12/10 × 플레이어 수).
            return printed * PlayerCount;
        }

        /// <summary>메인 음모의 '특수' 능력.</summary>
        public void SmSchemeSpecial(int index, string reason)
        {
            if (!IsVenomGoblin || index < 0 || index >= SmMains.Count) return;
            bool sym = SmSymbioteEnvironments().Count > 0;
            Card scheme = SmMains[index];
            switch (SmMainStageIndexOf(scheme))
            {
                case 0:   // 로어 맨해튼 — 음모 각각(메인+부가)에 위협 1, 심비오트 환경이면 이 음모에 1 추가
                    Say($"{reason}: 로어 맨해튼 특수 — 음모 각각에 위협 1");
                    foreach (Card m in SmMains.ToList())
                    {
                        if (GameEnded) break;
                        int i = SmMains.IndexOf(m);
                        if (i >= 0) SmAddThreat(i, 1, reason + " (특수)");
                    }
                    foreach (Card side in SideSchemes.ToList())
                    {
                        if (GameEnded) break;
                        PlaceThreat(side, 1, reason + " (특수)");
                    }
                    if (sym && !GameEnded)
                    {
                        int i = SmMains.IndexOf(scheme);
                        if (i >= 0) SmAddThreat(i, 1, reason + " (심비오트)");
                    }
                    break;
                case 1:   // 미드타운 — 간접 피해 2 (+1)
                    {
                        int dmg = sym ? 3 : 2;
                        Say($"{reason}: 미드타운 맨해튼 특수 — 간접 피해 {dmg}");
                        AssignDamage(dmg, reason + " (특수)");
                    }
                    break;
                case 2:   // 어퍼 맨해튼 — 손에서 카드 1장, 심비오트면 덱 위 4장
                    Say($"{reason}: 어퍼 맨해튼 특수 — 손에서 카드 1장을 버립니다.");
                    if (Hand.Count > 0)
                    {
                        // "Discard 1 card from your hand" — 버릴 카드는 플레이어가 고른다(무작위 아님).
                        Card discard = Hand.Count == 1 ? Hand[0]
                            : PickCharacter("어퍼 맨해튼 — 버릴 카드", new List<Card>(Hand), true);
                        if (discard != null) DiscardFromHand(discard, reason + " (특수)");
                    }
                    if (sym) DiscardTopCards(4, reason + " (심비오트)");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브5 구간 D — 베놈 고블린 메인 음모 위협 배치의 공용 진입점.
        /// 전에는 직접 더해 위협 방지 난입 창(쉬헐크 '이의 있습니다!'·큰 힘에는 큰 책임이
        /// 따른다 01061/30015·내 책임 아냐 44022·방첩 등 PlaceThreat 경유 창)을 전부
        /// 건너뛰었다(빌런 페이즈 1단계 포함). PlaceThreat를 거치면 난입 창을 지난 뒤
        /// Game.PlaceThreat의 베놈 고블린 분기가 SmAddThreatDirect로 실제 배치를 맡긴다.
        /// 셋업 시작 위협은 이 경로를 타지 않는다(카드 Threat 직접 대입이라 창이 열리지 않음 — 원작대로).
        /// </summary>
        public void SmAddThreat(int index, int amount, string source)
        {
            if (index < 0 || index >= SmMains.Count || amount <= 0) return;
            PlaceThreat(SmMains[index], amount, source);
        }

        /// <summary>난입 창을 이미 거친 뒤의 실제 배치 전용 — 직접 부르지 말 것(SmAddThreat/PlaceThreat 경유).</summary>
        public void SmAddThreatDirect(int index, int amount, string source)
        {
            if (index < 0 || index >= SmMains.Count || amount <= 0) return;
            Card s = SmMains[index];
            int before = index == SmGliderIndex ? Threat : s.Threat;
            int after = before + amount;
            if (index == SmGliderIndex) Threat = after; else s.Threat = after;
            Say($"{s.Name}에 위협 {amount} ({source}) → {after}/{SmSchemeCap(index)}");
            // 2026-12-26 2차 — 위협 상승 수치(+N)를 UI 가 푸른 별모양 배지로 띄운다.
            Ui.Animate(AnimKind.Flash, s.Uid, "+" + amount);
            if (after >= SmSchemeCap(index)) SmCompleteMainScheme(index, source);
            Ui.Refresh();
        }

        /// <summary>메인 음모 완료 — 환경 면으로 뒤집는다(모두 뒤집히면 패배).</summary>
        public void SmCompleteMainScheme(int index, string source)
        {
            if (!IsVenomGoblin || index < 0 || index >= SmMains.Count) return;
            Card s = SmMains[index];
            if (s.Def.Kind == CardType.Environment) return;
            string flip = s.Def.Code == "27117a" ? "27117b" : s.Def.Code == "27118a" ? "27118b" : "27119b";
            Say($"메인 음모 '{s.Name}' 완료 — 환경 면으로 뒤집습니다. ({source})");
            ConfirmSchemeCompletion(s, "메인 음모 완성!");   // 뒤집기·패배 전에 원인 확인
            Card env = NewCard(flip);
            env.Zone = Zone.Play;
            FirstPlayer.Play.Add(env);
            int glider = index == SmGliderIndex ? 1 : 0;
            int accel = s.Counters;
            // 글라이더가 다른 음모에 있었다면 그 음모의 위협 정본(Threat)을 카드에 먼저 저장한다.
            if (glider == 0 && MainScheme != null && SmMains.Contains(MainScheme))
                MainScheme.Threat = Threat;
            Card gliderScheme = glider == 0 ? MainScheme : null;
            // 봇 전 조합(2026-12-26) — 뒤집힌 음모의 장착물(아직 안 끝났어... 44011·감시 등)은
            // 음모와 함께 증발하지 않고 버린다(메인 음모 진행 시 장착물 정리와 동일).
            DiscardAttachmentsOf(s, "메인 음모 뒤집힘");
            SmRemoveFromPlay(s);
            SmMains.RemoveAt(index);
            if (SmMains.Count > 0)
            {
                // 환경 면 공개될 때: 이 카드에 있던 글라이더·가속 카운터를 위협이 가장 적은 메인 음모로.
                int least = 0;
                for (int i = 1; i < SmMains.Count; i++)
                    if (SmMains[i].Threat < SmMains[least].Threat) least = i;
                if (accel > 0)
                {
                    SmMains[least].Counters += accel;
                    Say($"환경 공개: 가속 카운터 {accel}개 → {SmMains[least].Name}");
                }
                if (glider > 0)
                {
                    SmGliderIndex = least;
                    Say($"환경 공개: 글라이더 카운터 → {SmMains[least].Name}");
                }
                else SmGliderIndex = Math.Max(0, SmMains.IndexOf(gliderScheme));
                MainScheme = SmMains[SmGliderIndex];
                Threat = MainScheme.Threat;
                MainStageIndex = SmMainStageIndexOf(MainScheme);
            }
            W5FRefreshEnemyHp();   // 심비오트 환경이 새로 생겨 27122 체력 보정이 바뀔 수 있다
            Ui.Animate(AnimKind.Banner, null, s.Name + " 함락!");
            Ui.Sound(SoundKind.Bad);
            if (SmSymbioteEnvironments().Count >= 2)
            {
                Lose("[[심비오트]] 환경이 2장 이상 있어 플레이어들이 패배합니다.");
                return;
            }
            Ui.Refresh();
        }

        /// <summary>빌런 활성화 뒤 — 도시 감염(글라이더 이동 + 위협 2 또는 특수).</summary>
        public void SmVenomGoblinAfterActivation()
        {
            if (!IsVenomGoblin || GameEnded || Villain == null) return;
            string code = Villain.Def.Code;
            if (code != "27113" && code != "27114" && code != "27115") return;
            if (SmMains.Count == 0) return;
            int least = 0;
            for (int i = 1; i < SmMains.Count; i++)
                if (SmMainThreatAt(i) < SmMainThreatAt(least)) least = i;
            if (least != SmGliderIndex) SmMoveGlider(least, "도시 감염");
            int idx = SmGliderIndex;
            if (code == "27113")
            {
                var p = new ChoicePrompt { Title = "도시 감염", PreviewCode = code, Cancelable = false };
                p.Add($"{MainScheme.Name}에 위협 2를 놓는다");
                p.Add($"{MainScheme.Name}의 특수 능력을 해결한다");
                int pick = Choose(p);
                if (pick == 1) SmSchemeSpecial(idx, "도시 감염");
                else SmAddThreat(idx, 2, "도시 감염");
            }
            else if (code == "27114")
            {
                SmSchemeSpecial(idx, "왕좌를 차지하다");
            }
            else
            {
                Card target = idx >= 0 && idx < SmMains.Count ? SmMains[idx] : null;
                SmAddThreat(idx, 1, "공포의 통치");
                int now = target != null ? SmMains.IndexOf(target) : -1;
                if (now >= 0 && !GameEnded) SmSchemeSpecial(now, "공포의 통치");
            }
            Ui.Refresh();
        }

        /// <summary>빌런 페이즈 1단계 — 각 메인 음모가 자기 가속만큼 위협(뉴욕의 하늘).</summary>
        public void SmVenomGoblinAccelStep()
        {
            if (!IsVenomGoblin) return;
            // 웨이브5 재검사 C — 에스컬레이션은 [per_hero]라 인원을 곱하고, 가속 아이콘·토큰
            // (AccelTotal)은 조우 측 효과라 글라이더 음모에만 더한다(뉴욕의 하늘).
            int iconAccel = AccelTotal();
            foreach (Card s in SmMains.ToList())
            {
                if (GameEnded) return;
                int i = SmMains.IndexOf(s);
                if (i < 0 || s.Def.Kind == CardType.Environment) continue;
                int stage = SmMainStageIndexOf(s);
                int esc = (MainStages.Count > stage ? MainStages[stage].Esc : 1) * PlayerCount;
                int accel = s.Counters + (i == SmGliderIndex ? iconAccel : 0);
                int amount = esc + accel;
                Say($"뉴욕의 하늘: {s.Name} — 위험 증가 {esc}" + (accel > 0 ? $" + 가속 {accel}" : "") + $" = 위협 {amount}");
                SmAddThreat(i, amount, "빌런 페이즈");
                if (GameEnded) return;
            }
        }

        /// <summary>가속 카운터를 지금 글라이더가 있는 음모에 놓는다(뉴욕의 하늘).</summary>
        public void SmAddAccelToGlider(string reason)
        {
            if (!IsVenomGoblin || SmMains.Count == 0) return;
            Card s = SmMains[SmGliderIndex];
            s.Counters++;
            Say($"{reason}: {s.Name}에 가속 카운터 1개 (총 {s.Counters})");
            Ui.Refresh();
        }


        // ══════════════════════════════════════════════════════ ★부스트 (웨이브5 재검사 C 구간)

        /// <summary>27122 ★부스트 — 이번 활성화가 공격이면 그 공격은 간접 피해.</summary>
        public bool SmBoostIndirectAttack;

        /// <summary>
        /// 웨이브5 재검사 C — 구간 카드 ★부스트 11장. 전에는 SM 팩 부스트 해결기가 없어
        /// 아이콘만 더해지고 문장이 전부 무시됐다. 피해·위협 계산 전(PreDamage)에 해결한다.
        /// </summary>
        public bool ResolveSmBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            switch (boost.Def.Code)
            {
                case "27121":   // 글라이더를 위협이 가장 많은 메인 음모로, 그 음모에 위협 1
                    if (IsVenomGoblin && SmMains.Count > 0)
                    {
                        int most = 0;
                        for (int i = 1; i < SmMains.Count; i++)
                            if (SmMainThreatAt(i) > SmMainThreatAt(most)) most = i;
                        SmMoveGlider(most, "심비오트 광전사 (부스트)");
                        SmAddThreat(SmGliderIndex, 1, "심비오트 광전사 (부스트)");
                    }
                    return true;
                case "27122":   // 이번 활성화가 공격이면 간접 피해
                    if (LastBoostKind == BoostKind.Attack)
                    {
                        SmBoostIndirectAttack = true;
                        Say("심비오트 괴수 (부스트): 이번 공격은 간접 피해를 줍니다.");
                    }
                    return true;
                case "27123":   // 글라이더가 없는 메인 음모 각각에 위협 1
                    if (IsVenomGoblin)
                        foreach (Card m in SmMains.ToList())
                        {
                            if (GameEnded) break;
                            int i = SmMains.IndexOf(m);
                            if (i >= 0 && i != SmGliderIndex) SmAddThreat(i, 1, "심비오트 노예 (부스트)");
                        }
                    return true;
                case "27124":   // 이 카드를 공개한다
                    Say("고름 덩어리 (부스트): 이 카드를 공개합니다.");
                    PutSideScheme(boost, "고름 덩어리 (부스트)", true);
                    W5FRefreshEnemyHp();
                    return true;
                case "27126":   // 글라이더 음모의 특수
                    if (IsVenomGoblin && SmMains.Count > 0)
                        SmSchemeSpecial(SmGliderIndex, "번지는 공포 (부스트)");
                    return true;
                case "27141":   // 부스트 카드 2장 추가 — DrawBoostCards의 ExtraBoostCount에서 처리
                    return true;
                case "27142":   // 이 하수인을 당신과 교전하는 상태로 놓는다
                    Say("실물 크기 미끼 (부스트): 당신과 교전하는 상태로 플레이 영역에 놓습니다.");
                    PutMinion(boost, false);
                    if (Minions.Contains(boost)) boost.EngagedWith = Active;
                    return true;
                case "27143":   // 음모 각각에 위협 1 (전문가: 메인 음모에 1 추가)
                    if (IsVenomGoblin)
                    {
                        foreach (Card m in SmMains.ToList())
                        {
                            if (GameEnded) break;
                            int i = SmMains.IndexOf(m);
                            if (i >= 0) SmAddThreat(i, 1, "합동 작전 (부스트)");
                        }
                    }
                    else if (MainScheme != null) PlaceThreat(MainScheme, 1, "합동 작전 (부스트)");
                    foreach (Card side in SideSchemes.ToList())
                    {
                        if (GameEnded) break;
                        PlaceThreat(side, 1, "합동 작전 (부스트)");
                    }
                    if (!GameEnded && Setup != null && Setup.Difficulty == Difficulty.Expert)
                        PlaceThreat(SmMainForThreat, 1, "합동 작전 (부스트, 전문가)");
                    return true;
                case "27144":   // 각 플레이어에게 간접 피해 1 (전문가: 첫 플레이어에게 1 추가)
                    foreach (PlayerState pl in PlayersInPlayerOrder())
                    {
                        if (GameEnded) break;
                        if (pl.Defeated) continue;
                        using (As(pl)) AssignDamage(1, "그림자 속에 숨어 (부스트)");
                    }
                    if (!GameEnded && Setup != null && Setup.Difficulty == Difficulty.Expert)
                    {
                        PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                        if (!first.Defeated) using (As(first)) AssignDamage(1, "그림자 속에 숨어 (부스트, 전문가)");
                    }
                    return true;
                case "27145":   // 전문가: 이번 활성화 부스트 아이콘 +2 — DrawBoostCards에서 처리
                    return true;
                case "27154":   // 카드 3장 뽑고 손에서 무작위 3장 버리기
                    DrawToHand(3);
                    for (int i = 0; i < 3 && Hand.Count > 0 && !GameEnded; i++)
                        SmDiscardRandomFromHand("사악한 도플갱어 (부스트)");
                    return true;
                // ── 웨이브5 구간B (27061~27112) ★부스트 — 피해·위협 계산 전에 해결한다.
                case "27066":   // 모래 형태 — 이 카드를 공개한다
                case "27078":   // 이제 화났어! — 이 카드를 공개한다
                case "27092":   // 데자뷰 — 이 카드를 공개한다
                    Say($"{boost.Name} (부스트): 이 카드를 공개합니다.");
                    RevealDealtEncounterCard(boost, boost.Name + " (부스트)", null);
                    return true;
                case "27070":   // 모래 산사태 — 공개될 때 능력 해결
                case "27083":   // 누구를 위해 종은 울리나 — 공개될 때 능력 해결
                    Say($"{boost.Name} (부스트): 공개될 때 능력을 해결합니다.");
                    Cards.CardSystem.TryTreachery(this, boost);
                    return true;
                case "27080":   // 마구 휘두르기 — 이번 활성화가 공격이면 간접 피해 2
                    if (LastBoostKind == BoostKind.Attack)
                    {
                        Say("마구 휘두르기 (부스트): 간접 피해 2점");
                        AssignDamage(2, "마구 휘두르기 (부스트)");
                    }
                    return true;
                case "27081":   // 이빨과 손톱 — 이번 활성화가 공격이면 관통 (AttackHasPiercing이 본다)
                    if (LastBoostKind == BoostKind.Attack)
                        Say("이빨과 손톱 (부스트): 이번 공격은 관통을 얻습니다.");
                    return true;
                case "27082":   // 신랄한 응수 — 종탑 종소리 카운터 1 제거
                    if (SmBellTower != null && SmBellTower.Counters > 0)
                    {
                        SmBellTower.Counters--;
                        Say($"신랄한 응수 (부스트): 종소리 카운터 1개 제거 (남은 {SmBellTower.Counters})");
                        SmBellTowerConstantFlip();   // 구간26 A2 — 본문 무효(27079) 중에는 뒤집지 않는다
                    }
                    return true;
                case "27090":   // 교묘한 신기루 — 부스트 카드 1장 추가 (ExtraBoostCount에서 처리)
                case "27107":   // 무력 돌격 방벽 — 부스트 카드 1장 추가 (ExtraBoostCount에서 처리)
                    Say($"{boost.Name} (부스트): 이번 활성화에서 빌런에게 부스트 카드 1장을 추가로 줍니다.");
                    return true;
                case "27093":   // 공포 조장자 — [mental][mental] 소비 또는 뒷면 조우 카드로 받기
                    {
                        var mental = BuildPaymentOptions(null)
                            .Where(o => o.Type == "mental" || o.Type == "wild").ToList();
                        bool canPay = mental.Sum(o => o.Value) >= 2;
                        bool paid = false;
                        if (canPay && !GameEnded)
                        {
                            var prompt = new ChoicePrompt
                            {
                                Title = "공포 조장자 (부스트)",
                                PreviewCode = "27093",
                                Message = "[mental] 자원 2개를 소비하거나, 이 카드를 뒷면 조우 카드로 받습니다.",
                                CancelLabel = "뒷면 조우 카드로 받는다"
                            };
                            prompt.Add("[mental] 자원 2개를 소비한다");
                            if (Choose(prompt) == 0)
                            {
                                var req = new PaymentRequest
                                {
                                    Title = "공포 조장자 (부스트)",
                                    Message = "[mental] 자원 2개를 소비합니다.",
                                    Card = boost.Def,
                                    Cost = 2,
                                    RequireMix = "mm",
                                    CancelLabel = "취소"
                                };
                                req.Options.AddRange(mental);
                                PaymentResult pay = Ui.Pay(req);
                                if (pay != null && !pay.Cancelled
                                    && pay.Used.Where(o => o.Type == "mental" || o.Type == "wild").Sum(o => o.Value) >= 2)
                                {
                                    ApplyPayment(pay, 2);
                                    paid = true;
                                    Say("공포 조장자 (부스트): [mental] 자원 2개를 소비했습니다.");
                                }
                            }
                        }
                        if (!paid)
                        {
                            boost.Zone = Zone.SetAside;
                            boost.FaceDown = true;
                            W97DealFacedownEncounter(Active, boost);   // 구간52 A2
                            Say($"공포 조장자 (부스트): 이 카드를 뒷면 조우 카드로 받습니다. (뒷면 조우 {Active.FacedownEncounters.Count}장)");
                            Ui.Refresh();
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        // ══════════════════════════════════════════════════════ 공용 훅

        /// <summary>빌런 활성화 직전(시나리오별 강제 난입).</summary>
        public void SmBeforeVillainActivation(Card attacker, PlayerState target)
        {
            if (!IsSm || attacker == null) return;
            // 베놈: 아이덴티티의 뒷면 부스트 카드는 활성화 중 옮겨진다(SmBoostIconsAfterDraw).
        }

        /// <summary>부스트 카드를 뽑은 뒤 추가 아이콘(베놈: 아이덴티티의 뒷면 부스트).</summary>
        public int SmBoostIconsAfterDraw(string reason)
        {
            if (!IsVenomScenario) return 0;
            return SmMoveIdentityBoostsToVenom();
        }

        /// <summary>이번 빌런 공격에 붙는 임시 공격 보정.</summary>
        public int SmNextVillainAttackBonus;

        public int SmTakeAttackBonus()
        {
            int v = SmNextVillainAttackBonus;
            SmNextVillainAttackBonus = 0;
            return v;
        }

        /// <summary>공격이 피해를 준 뒤(StrikeAndRetaliate) — 시나리오 반응.</summary>
        public void SmAfterAttackDamage(Card attacker, Card target, int amount)
        {
            if (GameEnded || target == null) return;
            // 웨이브5 재검사 D — 27165는 모듈러라 다른 시나리오에 넣어도 작동한다.
            // amount는 실제로 입은 피해다(강인함·방지로 0이면 발동하지 않는다).
            if (amount > 0 && target == Villain && Villain != null)
            {
                Card violent = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "27165" && !IsTextBlanked(a));
                if (violent != null)
                {
                    if (amount >= 3)
                    {
                        Villain.Attachments.Remove(violent);
                        violent.Host = null;
                        ToEncounterDiscard(violent);
                        Say("폭력적 성향: 공격이 3점 이상의 피해를 주어 이 카드를 버립니다.");
                    }
                    else
                    {
                        SmPlaceBoostOnVillain("폭력적 성향");
                    }
                }
            }
            if (!IsSm) return;
            SmVenomVengeance(attacker, target, amount);
            SmAfterVenomDamaged(target, amount);   // v3.3 이제 화났어!
            // 베놈 — 마구 휘두르기(27080)/이빨과 손톱(27081): "After Venom takes any amount
            // of damage from an attack" — 웨이브5 구간 D: 대상 검사가 없어 하수인을 때려도
            // 위협을 제거할 수 있던 버그 수정(베놈 본인이 공격 피해를 받았을 때만).
            if (IsVenomScenario && amount > 0 && target == Villain && Villain != null
                && attacker != null && (attacker == Identity || Play.Contains(attacker)))
            {
                foreach (Card s in SideSchemes.Where(x => x.Def.Code == "27080" || x.Def.Code == "27081").ToList())
                {
                    int real = Math.Min(amount, s.Threat);
                    if (real <= 0) continue;
                    // 일반 Response — 강제 반응이 아니므로 사용할지 묻는다.
                    var prompt = new ChoicePrompt
                    {
                        Title = s.Name,
                        PreviewCode = s.Def.Code,
                        Message = $"베놈이 공격으로 피해 {amount}점을 받았습니다. {s.Name}에서 위협 {real}을 제거할까요?",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add($"위협 {real} 제거");
                    if (Choose(prompt) != 0) continue;
                    // 웨이브5 구간 D — 직접 감산 우회 수정: RemoveThreat를 거쳐 위협 제거
                    // 반응·27107 제한·완료 임계치 훅을 탄다. 격파(CompleteSideScheme)는
                    // RemoveThreat가 위협 0일 때 처리하므로 여기서 다시 부르지 않는다.
                    // 웨이브7 확인 필요 4 — 동료 공격으로 격파된 것은 케이블 본인 격파가 아니다.
                    RemoveThreat(s, real, s.Name, attacker == Identity
                        ? ThreatRemovalSource.Direct : ThreatRemovalSource.AllyThwart);
                }
            }
        }

        /// <summary>하수인이 등장한 뒤 — 시나리오/모듈러 강제 반응.</summary>
        public void SmAfterMinionEnter(Card m)
        {
            if (m == null || m.Def == null) return;
            if (m.Def.ToughOnEntry) m.Status |= Status.Tough;
            // 웨이브5 재검사 C — 27142 실물 크기 미끼: 전문가 모드에서는 강인함.
            if (m.Def.Code == "27142" && Setup != null && Setup.Difficulty == Difficulty.Expert)
                m.Status |= Status.Tough;
            // 27122 체력 +3은 W5FEnemyHpBonus(동적 재계산), 27121 신속은 ResolveQuickstrike에서
            // 심비오트 환경 유무로 판정한다(공유 Def를 영구히 바꾸지 않는다).
            // 모래 분신 — 공격 수치 = 모래 카운터 수(SmMinionAtkBonus)
            if (m.Def.Code == "27067")
                Say($"모래 분신: 공격 {SmSandCounters} (도시의 거리 모래 카운터)");
        }

        /// <summary>하수인 공격력 보정 — 모래 분신(X = 모래 카운터), 그 외 0.</summary>
        public int SmMinionAtkBonus(Card minion)
        {
            if (!IsSm || minion == null || minion.Def == null) return 0;
            if (minion.Def.Code == "27067") return SmSandCounters - Math.Max(0, minion.Def.Atk);
            return 0;
        }

        /// <summary>플레이 영역(모든 플레이어)에서 카드를 뺀다.</summary>
        public void SmRemoveFromPlay(Card c)
        {
            if (c == null) return;
            foreach (PlayerState p in Players) p.Play.Remove(c);
        }

        /// <summary>하수인 격파 뒤 반응(모래 분신 등).</summary>
        public void SmAfterMinionDefeat(Card m)
        {
            if (!IsSm || m == null) return;
            if (m.Def.Code == "27067") SmSurgingSands("모래 분신 격파");
        }

        /// <summary>악당(Villainous) 하수인의 활성화 — 부스트 카드 1장.</summary>
        public bool SmIsVillainous(Card m)
        {
            return m != null && m.Def != null && ((m.Def.Villainous && !IsTextBlanked(m)) || W5FGrantVillainous(m));   // 구간21 근사 A2
        }

        /// <summary>빌런에게 뒷면 부스트 카드 1장(폭력적 성향 등).</summary>
        public void SmPlaceBoostOnVillain(string reason)
        {
            if (Villain == null) return;
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            Villain.FacedownBoosts.Add(c);
            Say($"{reason}: {Villain.Name}에게 뒷면 부스트 카드 1장");
        }

        /// <summary>방해 없는 플레이어 카드 효과로 메인 음모에 위협을 놓을 때(베놈 고블린은 글라이더 음모로).</summary>
        public Card SmMainForThreat => IsVenomGoblin ? SmGliderScheme : MainScheme;

        // ══════════════════════════════════════════════════════ 공용 카드 효과 도우미

        /// <summary>플레이어들 사이에 간접 피해를 나누어 준다(2인은 반씩).</summary>
        public void SmDealIndirectToPlayers(int total, string source)
        {
            if (total <= 0) return;
            var alive = Players.Where(p => !p.Defeated).ToList();
            if (alive.Count <= 1)
            {
                AssignDamage(total, source);
                return;
            }
            // 구간26 근사 A4 — "플레이어들이 원하는 대로 나눈다": 1점마다 창을 띄우지 않고
            // 가능한 분배를 한 창에서 고른다(2인 기준 분배안 total+1개).
            var shares = new Dictionary<PlayerState, int>();
            if (alive.Count == 2)
            {
                var prompt = new ChoicePrompt
                {
                    Title = source,
                    Message = $"간접 피해 {total}점을 플레이어들 사이에 나눕니다. 분배를 고르세요.",
                    Cancelable = false, CancelLabel = null   // 2026-12-24 — 피해 분배는 반드시 고른다
                };
                for (int i = 0; i <= total; i++)
                    prompt.Add($"{alive[0].Label} {i}점 · {alive[1].Label} {total - i}점");
                int pick = Choose(prompt);
                if (pick < 0 || pick > total) pick = 0;
                shares[alive[0]] = pick;
                shares[alive[1]] = total - pick;
            }
            else
            {
                // 3인 이상(현행 엔진에서는 도달하지 않음) — 종전대로 1점씩 고른다.
                for (int i = 0; i < total; i++)
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = source,
                        Message = $"간접 피해 {total}점을 나눕니다. 남은 {total - i}점 중 1점을 받을 플레이어를 고르세요.",
                        Cancelable = false, CancelLabel = null
                    };
                    foreach (PlayerState pl in alive)
                    {
                        int cur;
                        shares.TryGetValue(pl, out cur);
                        prompt.Add($"{pl.Label} (지금까지 {cur}점)");
                    }
                    int pick = Choose(prompt);
                    if (pick < 0 || pick >= alive.Count) pick = 0;
                    int n;
                    shares.TryGetValue(alive[pick], out n);
                    shares[alive[pick]] = n + 1;
                }
            }
            foreach (PlayerState pl in alive)
            {
                if (GameEnded) return;
                int share;
                if (!shares.TryGetValue(pl, out share) || share <= 0) continue;
                using (As(pl))
                {
                    Say($"{source}: {pl.Label}에게 간접 피해 {share}점");
                    AssignDamage(share, source);
                }
            }
        }

        /// <summary>손에서 카드 1장을 무작위로 버린다.</summary>
        public Card SmDiscardRandomFromHand(string source)
        {
            if (Hand.Count == 0) { Say($"{source}: 손이 비어 있습니다."); return null; }
            Card lost = Hand[Rng.Next(Hand.Count)];
            DiscardFromHand(lost, source);
            Say($"{source}: 손에서 {Josa.QEul(lost.Name)} 무작위로 버립니다.");
            return lost;
        }

        /// <summary>내가 조종하는 캐릭터 하나를 고른다(히어로 + 동료).</summary>
        public Card SmPickFriendlyCharacter(string title)
        {
            var chars = new List<Card>();
            if (Identity != null) chars.Add(Identity);
            chars.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally));
            if (chars.Count == 0) return null;
            if (chars.Count == 1) return chars[0];
            return PickCharacter(title, chars, true);
        }

        /// <summary>
        /// 고급 패션(27109) — 내가 조종하는 카드 중 비용이 가장 높은/낮은 카드를 버린다.
        /// 동률이면 플레이어가 고른다.
        /// </summary>
        public void SmDiscardControlledByCost(bool highest, string source)
        {
            // 구간26 근사 A3 — 장착된 업그레이드(아이덴티티·동료 호스트)도 후보에 포함한다.
            var pool = HoodControlledCards(CardType.Ally, CardType.Upgrade, CardType.Support)
                .Where(c => !c.Def.Permanent).ToList(); // 영속 제외
            if (pool.Count == 0) { Say($"{source}: 버릴 카드가 없습니다."); return; }
            int cost = highest ? pool.Max(c => c.Def.Cost) : pool.Min(c => c.Def.Cost);
            var tied = pool.Where(c => c.Def.Cost == cost).ToList();
            Card pick = tied.Count == 1 ? tied[0]
                : PickCharacter(source + (highest ? " — 비용이 가장 높은 카드" : " — 비용이 가장 낮은 카드"), tied, true);
            if (pick == null) pick = tied[0];
            Say($"{source}: '{pick.Name}'(비용 {pick.Def.Cost}){Josa.EulP(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
        }

        /// <summary>따로 놓인 빌런을 이름으로 찾아 플레이 영역에 놓는다(시니스터 식스).</summary>
        public Card SmPutSetAsideVillain(string namePrefix, string reason)
        {
            Card v = SetAside.FirstOrDefault(c => c.Def.Kind == CardType.Villain &&
                                                  c.Def.Ko.StartsWith(namePrefix, StringComparison.Ordinal));
            if (v == null) return null;
            SetAside.Remove(v);
            ResetCard(v);
            v.Zone = Zone.Play;
            v.MaxHp = v.Def.Hp * PlayerCount;
            if (v.Def.ToughOnEntry) v.Status |= Status.Tough;
            CrewVillains.Add(v);
            if (ActiveCrewVillain == null) { ActiveCrewIndex = CrewVillains.Count - 1; Villain = v; }
            Say($"{reason}: 따로 놓인 빌런 {Josa.Iga(v.Name)} 플레이 영역에 들어옵니다.");
            Ui.Animate(AnimKind.Banner, null, v.Def.Ko + " 등장!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
            return v;
        }

        /// <summary>이름이 겹치는 빌런이 이미 플레이 영역에 있는가.</summary>
        public bool SmVillainInPlay(string namePrefix)
        {
            return CrewVillains.Any(v => v.Def.Ko.StartsWith(namePrefix, StringComparison.Ordinal));
        }

        /// <summary>27147 팔 대포 — 내가 조종하는 비용이 가장 높은 업그레이드를 버린다(없으면 false).
        /// 웨이브5 재검사 C — 전에는 서포트·동료까지 후보였고, 없어도 팔 대포가 공짜로 버려졌다.</summary>
        public bool SmDiscardHighestUpgrade(string reason)
        {
            var pool = Play.Where(c => c.Def.Kind == CardType.Upgrade && !c.Def.Permanent).ToList(); // 영속 제외
            if (pool.Count == 0) { Say($"{reason}: 버릴 업그레이드가 없습니다."); return false; }
            int max = pool.Max(c => c.Def.Cost);
            var top = pool.Where(c => c.Def.Cost == max).ToList();
            Card pick = top.Count == 1 ? top[0] : PickCharacter(reason + " — 버릴 업그레이드", top);
            if (pick == null) return false;
            Say($"{reason}: {Josa.QEul(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, reason);
            return true;
        }

        /// <summary>빌런 하나의 공격 수치(다른 빌런은 활성 빌런이 아니어도 계산한다).</summary>
        public int VillainAtkOfSm(Card v)
        {
            if (v == null || v.Def == null) return 0;
            int atk = v.Def.Atk + v.TempAtk;
            foreach (Card a in v.Attachments) if (a.Def.Kind == CardType.Attachment) atk += a.Def.Atk;
            if (SmFindInPlay("27145") != null) atk += 1;
            foreach (Card a in v.Attachments) if (a.Def.Code == "27103") atk += CrewVillains.Count;
            return Math.Max(0, atk);
        }

        /// <summary>다음 당신의 턴 동안 형태를 바꿀 수 없다(27134).</summary>
        public bool SmFormLocked => Active != null && Active.SmFormLockedNextTurn;

        /// <summary>빌런 활성화 순서가 가장 높은/낮은 빌런.</summary>
        public Card SmVillainByOrder(bool highest)
        {
            Card pick = null;
            foreach (Card v in CrewVillains)
            {
                if (pick == null) { pick = v; continue; }
                int a = SmActivationOrder(v);
                int b = SmActivationOrder(pick);
                if (highest ? a > b : a < b) pick = v;
            }
            return pick;
        }

        /// <summary>남은 체력이 가장 많은/적은 빌런.</summary>
        public Card SmVillainByHp(bool most)
        {
            Card pick = null;
            foreach (Card v in CrewVillains)
            {
                if (pick == null) { pick = v; continue; }
                int a = v.MaxHp - v.Damage;
                int b = pick.MaxHp - pick.Damage;
                if (most ? a > b : a < b) pick = v;
            }
            return pick;
        }

        /// <summary>빌런 하나의 암약 수치(장착물·팀워크 포함).</summary>
        public int VillainSchOfSm(Card v)
        {
            if (v == null || v.Def == null) return 0;
            int sch = v.Def.Sch;
            foreach (Card a in v.Attachments) if (a.Def != null) sch += a.Def.Sch;
            if (SmFindInPlay("27145") != null) sch += 1;
            return Math.Max(0, sch);
        }

        /// <summary>
        /// 고통의 동업(27111) — 지정 빌런이 다른 빌런들의 수치 합만큼 보정받아 공격/암약한다.
        /// 활성 카운터는 그 빌런이 공격해 피해를 줘 강제 반응으로 옮겨질 때만 움직이고,
        /// 그 외에는 원래 활성 빌런으로 돌아온다.
        /// </summary>
        public void SmVillainAttackWithSum(Card villain, bool scheme)
        {
            if (villain == null) return;
            int sum = 0;
            foreach (Card v in CrewVillains)
                if (v != villain) sum += scheme ? VillainSchOfSm(v) : VillainAtkOfSm(v);
            Card previousActive = Villain;
            int previousIndex = ActiveCrewIndex;
            Villain = villain;
            ActiveCrewIndex = CrewVillains.IndexOf(villain);
            if (scheme)
            {
                Say($"{villain.Name}: 암약 +{sum} (다른 빌런들의 암약 합)");
                VillainScheming("고통의 동업", sum);
            }
            else
            {
                Say($"{villain.Name}: 공격 +{sum} (다른 빌런들의 공격 합)");
                VillainAttacks("고통의 동업", false, sum);
            }
            if (!GameEnded && Villain == villain && previousActive != null && previousActive != villain
                && CrewVillains.Contains(previousActive))
            {
                // 피해를 주지 못해 활성 카운터가 옮겨지지 않았으면 원래 활성 빌런으로 복원.
                Villain = previousActive;
                ActiveCrewIndex = previousIndex >= 0 && previousIndex < CrewVillains.Count
                    && CrewVillains[previousIndex] == previousActive
                    ? previousIndex : CrewVillains.IndexOf(previousActive);
                Say($"활성 카운터는 {previousActive.Name}에게 그대로입니다.");
                Ui.Refresh();
            }
        }
    }
}
