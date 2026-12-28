using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.0 Phase 2 — 듀오(2핸드 솔로) 엔진: 2인 셋업과 플레이어 탈락 처리.
    ///
    /// 이 파일은 **새 규칙만** 담는다. 1인 경로는 Game.NewGameSolo / VillainPhase 의 기존 루프가
    /// 그대로 맡고(2,059 테스트 + 골든 해시 12/12 무손상), 2인일 때만 이 파일의 코드가 돈다.
    ///
    /// 설계 원칙(DUO_SPEC 3.1):
    ///  · 플레이어별 상태는 PlayerState, 규칙은 Game.
    ///  · 지금 처리 중인 플레이어는 Active 로 흐른다 — 카드 본문의 "you" 는 언제나 Active 다.
    ///  · PlayerCount 는 Players.Count 이므로 [per_hero] 수치는 자동으로 2배가 된다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>게임에서 완전히 제거된 카드(탈락한 플레이어의 덱·손패).</summary>
        public readonly List<Card> RemovedFromGame = new List<Card>();

        /// <summary>
        /// 양면 카드 뒤집기·교체로 새 인스턴스가 옛 면을 대신할 때 옛 인스턴스를 보존한다.
        /// 그냥 버리면 어느 구역에도 남지 않아 카드 유실로 보인다(봇 불변식 검사).
        /// 플레이 영역 목록에서도 빼서 Zone=Removed 와 실제 위치를 맞춘다
        /// (뒤집기가 다른 플레이어 턴에 일어나면 옛 면이 그 플레이어 영역에 남을 수 있다).
        /// 빌런·메인 음모 단계 교체에는 쓰지 않는다 — 그쪽은 단계 진행 시 옛 단계를
        /// 게임에서 빼는 설계라 봇 검사에서도 종류로 제외한다.
        /// </summary>
        /// <summary>
        /// 구간11 근사5 — 카드를 게임에서 제거 영역으로 옮기고 연출한다.
        /// 확인 버튼/팝업은 만들지 않는다(사용자 결정): 로그 + 사라짐 연출 + 화면의
        /// 제거 영역 표시(장수)만으로 알린다.
        /// </summary>
        public void MoveToRemovedArea(Card c, string reason = null)
        {
            if (c == null) return;
            SideSchemes.Remove(c);
            c.Zone = Zone.Removed;
            if (!RemovedFromGame.Contains(c)) RemovedFromGame.Add(c);
            Say($"{c.Name}: 게임에서 제거됩니다." + (reason != null ? $" ({reason})" : ""));
            Ui.Animate(AnimKind.Destroy, c.Uid, c.Def != null ? c.Def.Code : null);
        }

        public void PreserveReplacedFace(Card old)
        {
            if (old == null) return;
            foreach (PlayerState p in Players) if (p != null) p.Play.Remove(old);
            // 옛 면이 어떤 경로로든 조우 버린 더미/덱에 이미 들어가 있으면 거기서도
            // 빼야 한다 — 게임제외 목록에만 있어야 하며, 양쪽에 남으면 같은 인스턴스가
            // 두 구역에 있는 중복이 된다(타워 디펜스 타워가 환경에 밀려 버려진 뒤
            // 손상 면으로 뒤집히던 사례).
            EncounterDiscard.Remove(old);
            EncounterDeck.Remove(old);
            old.Zone = Zone.Removed;
            if (!RemovedFromGame.Contains(old)) RemovedFromGame.Add(old);
        }

        // v2.0 P5 (D-1) — 2인 캠페인 진행 저장이 열렸다. DuoCampaignLocked 필드는 없앴다:
        //   진행 단계·스냅샷·체력·지연 카운터·캠페인 카드·의무·구출 동료·부분 초기화를
        //   모두 **1P(Players[0]) 슬롯** 하나에 담는다(8.1 D-1 확정).

        // ══════════════════════════════════════════════════════════ 플레이어 선택 · 플레이어 순서 루프 (P3 · 4.3)

        /// <summary>
        /// "아무 플레이어의 조종으로" 플레이하는 카드(4.3 D) — 2인에서 조종할 플레이어를 고른다.
        /// (01071·03016 메이크 더 콜처럼 동료를 '내 조종으로' 놓는 이벤트는 여기 없다.)
        /// </summary>
        public static readonly HashSet<string> AnyPlayerControlCodes = new HashSet<string>
        {
            "16016", // 불굴 — "Play under any player's control" (웨이브3 재검사)
            "27024", // 플랜 B — "Play under any player's control. Max 1 per player." (웨이브5 검수 A)
            "32051", // 결전 준비 — "Play under any player's control. Max 1 per player." (웨이브6 검수 A)
            "40022", // 언캐니 엑스포스 — "Play under any player's control" (웨이브7 검수 40)
            "47013", // 변장 — "Play under any player's control. Max 1 per player." (주빌리 팩 검수)
            "48014", // 운명의 전환 — "Play under any player's control. Max 1 per player." (나이트크롤러 검수)
            "49037", // 원자의 아이들 — "Play under any player's control. Max 1 per player." (매그니토 팩 검수)
            "51019", // Wave 9 — 투명 장비 "Play under any player's control. Max 1 per player."
            "56013", // Wave 10 — 공격 단련 "아무 플레이어의 조종하에 플레이. 플레이어당 최대 1장"
            "56046", // Wave 10 — 방어 훈련 "아무 플레이어의 조종하에 플레이. 플레이어당 최대 1장"
            "58021", // Wave 10 — 영웅적 단련 "아무 플레이어의 조종으로 플레이. 플레이어당 최대 1장"
            "60028", // Wave 11 — 은신 훈련 "아무 플레이어의 조종으로 플레이"
            "61035", // Wave 11 구간 D — 족치기 "아무 플레이어의 조종으로 플레이"
            "62019", // Wave 11 구간 E — 의로운 목적 "아무 플레이어의 조종으로 플레이"
            "64018", // Wave 11 구간 G — 방향 전환 숙련 "아무 플레이어의 조종으로 플레이"
            "43019", // "이제 화났어" — 아무 플레이어 조종 (웨이브7 검수 43)
            "43027", // 인내력 — 아무 플레이어 조종 (웨이브7 검수 43)
            "01057", // 격투 훈련
            "01065", // 히어로의 직감
            "01081", // 방탄조끼
            "04016", // 팀 훈련
            "45013", // v3.16.9 — 팀 훈련(에이지 오브 아포칼립스 재판)
            "04041", // 격투 훈련
            "04046", // 히어로의 직감
            "04047", // 노련한 수사관
            "05023", // 인내력
            "05033", // 휴식 시간
            "34024", // 다운 타임(재판) — 웨이브6 재검사(34)
            "06018", // 전투의 분노
            "09010", // 마법 강화
            "09020", // 침착함
            "10018", // 무술의 기예
            "10031", // 정전기 갑옷
            "13016", // 신병 훈련소
            "14016", // 방탄조끼
            "14017", // 강철 신경
            "14030", // 정의감
            "15017", // 히어로의 직감
            "18017", // 격투 훈련 (웨이브3 재검사 — 아무 플레이어의 조종으로)
            "25017", // 격투 훈련 (웨이브4 재검사 — "Play under any player's control. Max 1 per player.")
            "26016", // 구간24 E6 — 물처럼 흐르듯 "Play under any player's control. Max 1 per player." 
            "35015", // v3.13 전투의 분노(울버린 재판)
            "36018", // v3.13 언캐니 엑스맨
            "36026", // v3.13 인내력(스톰 재판)
            // 웨이브4 재검사(MTS 구간 A) — "Play under any player's control" 5장.
            "21015", // 마이티 어벤져스
            "21022", // 결전 준비
            "21045", // 격투 훈련
            "21051", // 히어로의 직감
            "21063", // 방탄 조끼
            "20021", // 구간18 E6 — 사이드 홀스터 "Play under any player's control. Max 1 per player."
            "20029", // 구간18 E6 — 승무원 숙소 "Play under any player's control. Max 1 per player."
            "22014", // 구간22 E5 — 정의 실현 "Play under any player's control. Max 1 per player."
            "22019", // 구간22 E5 — 히어로의 직감 "Play under any player's control. Max 1 per player."
            "22033", // 구간22 E5 — 가디언즈 오브 갤럭시 "Play under any player's control."
            // 구간22 재검수 E5 — 같은 문구의 재판·후속 팩 카드.
            "38013", // 침착함 "Play under any player's control. Max 1 per player."
            "41017", // 나비처럼 날아 "Play under any player's control. Max 1 per player."
            "42023", // 곡예 비행 "Play under any player's control. Max 1 per player."
            "50015", // S.H.I.E.L.D. 요원들 "Play under any player's control. Max 1 [[Team]] card per player."
            "50028", // 위장 조직 "Play under any player's control. Max 1 per player."
        };

        /// <summary>
        /// "플레이어 1명을 고릅니다" 효과의 대상. 1인에서는 프롬프트 없이 지금 플레이어다.
        /// cancelable이면 취소 시 null을 돌려준다(폭발 화살 04006처럼 선택 취소로
        /// 카드 플레이 자체를 중단해야 하는 경우). 기본값은 기존대로 취소 불가·첫 후보 대체.
        /// </summary>
        public PlayerState ChooseOnePlayer(string title, string message = null, Func<PlayerState, bool> filter = null, bool cancelable = false)
        {
            if (PlayerCount <= 1)
            {
                if (filter != null && !filter(Active)) return null;
                return Active;
            }
            var living = new List<PlayerState>();
            // 지금 플레이어를 첫 번째 선택지로 — "내 조종으로"가 기본값이 되게 한다(호출 쪽 선택기가 첫 항목을 고르는 경우).
            if (!Active.Defeated && (filter == null || filter(Active))) living.Add(Active);
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == Active) continue;
                if (p.Defeated) continue;
                // v2.0 P5 (D-3) — 시간대가 분리된 동안에는 다른 시간대 플레이어를 고를 수 없다.
                if (KangCrossZoneBlocked(Active, p)) continue;
                if (filter != null && !filter(p)) continue;
                living.Add(p);
            }
            if (living.Count == 0) return null;
            if (living.Count == 1) return living[0];
            var prompt = new ChoicePrompt
            {
                Title = title,
                Message = message ?? "플레이어를 고르세요.",
                Cancelable = cancelable
            };
            foreach (PlayerState p in living) prompt.Add(p.Label + " — " + p.HeroName, p, null, true, p.Index);
            prompt.PlayerLabel = "";   // 어느 한 명을 미리 가리키지 않는다(고른 뒤에 그 매트로 간다)
            int i = Choose(prompt);
            if (i < 0 || i >= prompt.Options.Count) return cancelable ? null : living[0];
            return prompt.Options[i].Tag as PlayerState ?? living[0];
        }

        /// <summary>
        /// <summary>하수인을 "첫 번째 플레이어와 교전" 상태로 놓는다(4.3 F).</summary>
        /// <remarks>v3.15.8 — `isRevealed` 를 그대로 넘긴다(카드 효과로 찾아서 놓는 경우 false).</remarks>
        public void PutMinionForFirstPlayer(Card m, bool isRevealed = true)
        {
            if (m == null) return;
            if (PlayerCount <= 1) { PutMinion(m, isRevealed); return; }
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            m.Zone = Zone.Play;
            using (As(first)) PutMinion(m, isRevealed);
            Say($"{Josa.Eun(m.Name)} 첫 번째 플레이어({first.Label})와(와) 교전합니다.");
        }

        /// <summary>"각 플레이어"(4.3 A) — 플레이어 순서로 한 번씩, 그 플레이어를 Active 로 두고 실행한다.
        /// 1인에서는 지금 플레이어로 한 번만 실행하므로 기존 동작과 같다.
        /// 구간11 재검수 C — 캉 시간대 분리 중에는 카드 효과가 그 시간대에서만
        /// 해결되므로, 지금 처리 중인 플레이어(Active)와 같은 시간대 플레이어에게만
        /// 닿는다. 분리 전·합류 뒤에는 전원과 같아 기존 동작 그대로다.
        /// 시간대와 무관하게 전원이 대상인 경로는 ForEachPlayerGlobal을 쓴다.
        /// </summary>
        public void ForEachPlayer(Action<PlayerState> action)
        {
            if (action == null) return;
            if (PlayerCount <= 1) { action(Active); return; }
            PlayerState origin = Active;
            // 구간4 — "플레이어 순서"는 선 플레이어부터다(고정 배열 순서 아님).
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                if (!KangSameZone(p, origin)) continue;
                using (As(p)) action(p);
            }
        }

        /// <summary>
        /// 구간11 재검수 C — 시간대 분리 중에도 전원이 대상인 "각 플레이어" 경로.
        /// 근거: 시간의 지배자(2A)는 분리 시작 전 전원이 자기 3A를 공개하는 단계이고,
        /// 캉의 분노(4B)는 분리 종료 뒤 전원이 네메시스를 소환하는 단계라, 어느
        /// 시간대에서 해결되는 카드 효과가 아니다. 각 플레이어 조우 지급처럼
        /// 단계 자체가 전역인 경로도 여기에 속한다.
        /// </summary>
        public void ForEachPlayerGlobal(Action<PlayerState> action)
        {
            if (action == null) return;
            if (PlayerCount <= 1) { action(Active); return; }
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                using (As(p)) action(p);
            }
        }

        /// <summary>지금 플레이어의 반대편(2인) 또는 자기 자신(1인).
        /// v2.0 P5 (D-3) — 시간대가 분리된 동안에는 반대편이 다른 시간대이므로 자기 자신을 돌려준다(상호작용 차단).</summary>
        public PlayerState OtherPlayer(PlayerState p)
        {
            if (Players.Count <= 1) return p;
            foreach (PlayerState q in PlayersInPlayerOrder())
            {
                if (q == p || q.Defeated) continue;
                if (KangCrossZoneBlocked(p, q)) continue;
                return q;
            }
            return p;
        }

        /// <summary>그 플레이어가 카드 n장을 뽑는다(2인 효과 · Active 를 잠시 그 플레이어로).</summary>
        public void DrawFor(PlayerState p, int n)
        {
            if (p == null || p.Defeated || GameEnded || n <= 0) return;
            using (As(p)) DrawToHand(n);
        }

        /// <summary>
        /// v2.0 Phase 4 — 그 플레이어의 멀리건. 듀오 UI 는 플레이어마다 한 번씩 이 함수로
        /// 자기 손패의 멀리건을 처리한다(1인 경로는 기존처럼 <see cref="Mulligan"/>).
        /// </summary>
        public void MulliganFor(PlayerState p, IList<Card> toReplace)
        {
            if (p == null) return;
            using (As(p))
            {
                Mulligan(toReplace);
            }
        }

        /// <summary>그 플레이어와 교전 중인 하수인(4.3 G "that player 와 교전 중인 적").</summary>
        public List<Card> MinionsEngagedWith(PlayerState p)
        {
            var list = new List<Card>();
            if (p == null) return list;
            foreach (Card m in Minions)
            {
                PlayerState w = m.EngagedWith;
                if (w == null && PlayerCount <= 1) w = Players[0];
                if (w == p) list.Add(m);
            }
            return list;
        }

        // ══════════════════════════════════════════════════════════════════
        //  v3.15.17 — 항목 J: 2인 동시 격발 순서 선택(RRG v1.8 p.5 Simultaneous Timing Priority ·
        //  p.40 Simultaneous Resolution) + 항목 K: 팀업 교체(RRG Appendix I p.50)
        //
        //  J — "If two or more effects with the same bold timing trigger would resolve
        //  simultaneously, the first player determines the order in which the effects resolve."
        //  · 기본 순서(OrderTriggeredFirstPlayerFirst): 같은 등급 안은 선 플레이어의 능력부터,
        //    그 안에서는 접수 순서. 주인은 Offer.Card가 있는 구역(손패·플레이 영역·버린 더미·
        //    아이덴티티)으로 가린다. 주인을 알 수 없는 능력(빌런·조우 측)은 뒤에 접수 순서대로 둔다.
        //  · 선택 UI(ChooseSimultaneousOrder): 2인에서 두 플레이어의 능력이 섞여 있을 때만
        //    선 플레이어에게 한 장씩 골라 순서를 정하게 한다. 기존 Choose 창을 재사용하므로
        //    MainWindow.cs를 새로 고칠 필요가 없다 — MainWindow.Choose가 Dialog 프롬프트를
        //    ShowReactionChoice(제목 + 버튼 목록, 제목은 자동 줄바꿈)로 그리고,
        //    prompt.PlayerIndex가 있으면 그 플레이어의 매트로 자동 전환한다(DUO_SPEC D-4).
        //    남은 것이 1장이면 묻지 않고 붙인다(1장짜리 창은 "사용한다" 버튼만 보여서 의미가 없다).
        //  · 연결됨(v3.15.17 항목 I): ResolveTriggerQueue(Reactions.cs)가 같은 등급 묶음을
        //    꺼낸 직후 tier = ChooseSimultaneousOrder(tier, title)를 부른다. 이 연결이 없으면
        //    큐는 예전처럼 접수 순서대로 해결된다(기본 순서는 이 파일에만 있다).
        // ══════════════════════════════════════════════════════════════════

        /// <summary>이 격발 능력이 어느 플레이어의 것인가(손패·플레이 영역·버린 더미·아이덴티티에 Offer.Card가 있으면 그 자리). 주인을 알 수 없으면 -1.</summary>
        public int OwnerIndexOfTriggered(TriggeredAbility a)
        {
            if (a == null || a.Offer == null || a.Offer.Card == null) return -1;
            string uid = a.Offer.Card.Uid;
            if (string.IsNullOrEmpty(uid)) return -1;
            for (int i = 0; i < Players.Count; i++)
            {
                PlayerState p = Players[i];
                if (p == null) continue;
                if (p.Identity != null && p.Identity.Uid == uid) return i;
                foreach (List<Card> zone in new[] { p.Hand, p.Play, p.Discard })
                    foreach (Card c in zone)
                        if (c != null && c.Uid == uid) return i;
            }
            return -1;
        }

        /// <summary>
        /// 같은 등급 묶음의 기본 순서 — 선 플레이어의 능력부터, 같은 플레이어 안은 접수 순서,
        /// 주인을 알 수 없는 능력은 맨 뒤에 접수 순서대로(안정 정렬).
        /// 1인이거나 1장 이하면 그대로 돌려준다.
        /// </summary>
        public List<TriggeredAbility> OrderTriggeredFirstPlayerFirst(IList<TriggeredAbility> tier)
        {
            var list = tier != null ? new List<TriggeredAbility>(tier) : new List<TriggeredAbility>();
            if (PlayerCount <= 1 || list.Count <= 1) return list;
            int first = Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex));
            var ordered = new List<TriggeredAbility>(list.Count);
            for (int i = 0; i < Players.Count; i++)
            {
                int pi = (first + i) % Players.Count;
                foreach (TriggeredAbility a in list)
                    if (OwnerIndexOfTriggered(a) == pi) ordered.Add(a);
            }
            foreach (TriggeredAbility a in list)
                if (OwnerIndexOfTriggered(a) < 0) ordered.Add(a);
            return ordered;
        }

        /// <summary>
        /// 2인 동시 격발 순서 선택 — 선 플레이어가 먼저 해결할 능력을 한 장씩 고른다.
        /// 1인·묶음이 1장 이하·두 플레이어의 능력이 섞여 있지 않으면 묻지 않고 기본 순서를 돌려준다.
        /// 취소·무효 선택이 나오면 남은 것은 기본 순서대로 붙인다.
        /// </summary>
        public List<TriggeredAbility> ChooseSimultaneousOrder(IList<TriggeredAbility> tier, string trigger)
        {
            List<TriggeredAbility> ordered = OrderTriggeredFirstPlayerFirst(tier);
            if (PlayerCount <= 1 || ordered.Count <= 1 || GameEnded) return ordered;
            var owners = new HashSet<int>();
            foreach (TriggeredAbility a in ordered)
            {
                int oi = OwnerIndexOfTriggered(a);
                if (oi >= 0) owners.Add(oi);
            }
            // 두 플레이어의 능력이 섞여 있지 않으면 정할 순서가 없다 — 묻지 않는다.
            if (owners.Count < 2) return ordered;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            Say("동시 격발: 선 플레이어가 해결 순서를 정합니다.");
            var picked = new List<TriggeredAbility>(ordered.Count);
            var rest = new List<TriggeredAbility>(ordered);
            int guard = 0;
            while (rest.Count > 1 && guard++ <= rest.Count + 2)
            {
                var prompt = new ChoicePrompt
                {
                    Title = $"동시 격발 순서 — 선 플레이어({first.Label})가 {picked.Count + 1}번째로 해결할 능력을 고르세요",
                    Message = string.IsNullOrEmpty(trigger) ? "" : trigger,
                    Mode = ChoiceMode.Dialog,
                    Cancelable = false,
                    CancelLabel = "기본 순서대로",
                    PlayerIndex = first.Index,
                    PlayerLabel = first.Label
                };
                foreach (TriggeredAbility a in rest)
                {
                    int oi = OwnerIndexOfTriggered(a);
                    string owner = oi >= 0 && oi < Players.Count ? Players[oi].Label : "빌런·조우";
                    string label = a.Name + " (" + owner + (a.Forced ? " · 강제" : "") + ")";
                    prompt.Add(label, a);
                    prompt.Options[prompt.Options.Count - 1].Data = a;
                }
                int pick = Choose(prompt);
                if (pick < 0 || pick >= rest.Count) break;
                picked.Add(rest[pick]);
                rest.RemoveAt(pick);
            }
            // 남은 1장(또는 취소 뒤 남은 것들)은 기본 순서대로 붙인다.
            picked.AddRange(rest);
            return picked;
        }

        // ══════════════════════════════════════════════════════════════════
        //  v3.15.17 — 항목 K: 팀업 교체(RRG v1.8 Appendix I p.50)
        //
        //  "If a player's deck includes an identity-specific card that is considered to
        //   'match' an identity chosen by another player during setup, that player may
        //   replace the matching card in their deck with a card with the Team-Up keyword
        //   that names both their own identity and the other player's identity."
        //
        //  · 셋업 시점(NewGameDuo 덱 만들기 전)에만 일어난다 — DeckDefinition은 단일 HeroKey라
        //    상대 정체성을 모르고, 덱을 섞은 뒤에는 "덱에 있는" 카드를 물을 수 없기 때문이다.
        //  · 교체는 1장씩, "바꿀지 말지"는 그 플레이어가 고른다(선택지 0번 "그대로 둔다"가 먼저라
        //    테스트 스텁·기본 선택기가 고르면 옛 동작이 그대로 유지된다).
        //  · 팀업 카드를 이미 덱에 넣은 경우(추천 덱 대부분 — 앤트맨/와스프, 퀵실버/스칼렛 위치,
        //    그루트/로켓, 콜로서스/섀도우캣, 사이클롭스/피닉스, 갬빗/로그)는 묻지 않는다
        //    (Max 1 per deck — 2장이 될 수 없다). 실제로 묻는 경우는 추천 덱에 팀업 카드가 없는
        //    가모라(네뷸라 동료 ↔ 타노스의 딸들) · 아이언맨(워 머신 동료 ↔ 둘이서 세상을 마주하다)과
        //    팀업 카드를 빼고 짠 커스텀 덱이다.
        //  · 교체 대상이 아닌 경우: 성향·공용 동료(피닉스 덱의 스톰 동료 34021, 울버린 덱의
        //    콜로서스 동료 35021)는 identity-specific이 아니라 교체할 수 없고,
        //    갬빗/로그 동료(37002/38003)는 부제가 없어 기존 고유 매칭(UniqueMatches — RRG p.45
        //    Unique Icon과 같은 기준)으로는 상대 아이덴티티와 매칭되지 않는다.
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 팀업 교체 — 이 플레이어의 덱 코드 목록에서 상대 정체성과 매칭되는 고유 카드를 찾아
        /// 팀업 카드 1장과 바꿀지 묻는다. 바꾸면 codes 목록의 그 자리만 팀업 코드로 바꾼다(장수 유지).
        /// </summary>
        public void ApplyTeamUpSwap(PlayerState p, List<string> codes)
        {
            if (p == null || codes == null || PlayerCount < 2 || p.HeroDeck == null) return;
            PlayerState other = Players.Count > 1 ? Players[p.Index == 0 ? 1 : 0] : null;
            if (other == null || other == p || other.HeroDeck == null) return;
            string target = DeckRules.FindTeamUpSwapTarget(p.HeroDeck.Key, other.HeroDeck.Key, codes);
            if (target == null) return;
            string teamUp = DeckRules.FindTeamUpCard(p.HeroDeck.Key, other.HeroDeck.Key);
            if (teamUp == null) return;
            string teamUpCanon = CardDatabase.Canonical(teamUp);
            foreach (string c in codes)
                if (!string.IsNullOrEmpty(c) && string.Equals(CardDatabase.Canonical(c), teamUpCanon, StringComparison.Ordinal))
                    return;   // 팀업 카드를 이미 덱에 넣었다 — 2장이 될 수 없으니 묻지 않는다.
            CardDef targetDef = CardDatabase.Get(target);
            CardDef teamUpDef = CardDatabase.Get(teamUp);
            string targetName = targetDef != null ? targetDef.Ko : target;
            string teamUpName = teamUpDef != null ? teamUpDef.Ko : teamUp;
            // 반응 창(ShowReactionChoice)은 Message를 그리지 않고 제목·버튼·미리보기 카드만 보여 주므로,
            // 바꾸는 카드가 무엇인지는 제목에 직접 넣는다(로그는 NewGameDuo의 Log.Clear() 뒤에 남지 않는다).
            Say($"{p.Label} 팀업 교체: 덱의 {Josa.QIga(targetName)} 상대({other.HeroName})와 같은 인물이라 팀업 카드 {Josa.QEuro(teamUpName)} 바꿀 수 있습니다.");
            var prompt = new ChoicePrompt
            {
                Title = $"팀업 교체 — {Josa.QEul(targetName)} {Josa.QEuro(teamUpName)} 바꿀까요?",
                Message = $"{p.Label}({p.HeroName}): 덱의 {Josa.QIga(targetName)} 상대({other.HeroName})와 같은 인물이라 팀업 카드 {Josa.QEuro(teamUpName)} 바꿀 수 있습니다. 바꿀까요?",
                Mode = ChoiceMode.Dialog,
                Cancelable = false,
                CancelLabel = "그대로 둔다",
                PlayerIndex = p.Index,
                PlayerLabel = p.Label,
                PreviewCode = teamUp
            };
            prompt.Add("그대로 둔다", "keep");
            prompt.Add($"교체한다 — {teamUpName}", "swap");
            int pick = Choose(prompt);
            if (pick != 1) return;
            int at = codes.IndexOf(target);
            if (at < 0) return;
            codes[at] = teamUp;
            Say($"{p.Label} 팀업 교체: '{targetName}' 대신 {Josa.QEul(teamUpName)} 덱에 넣습니다.");
        }

        // ══════════════════════════════════════════════════════════ 2인 셋업 (3.10 · 3.11)

        /// <summary>2인 셋업 — 두 영웅의 덱·손패·멀리건·네메시스·의무를 각각 준비한다.</summary>
        private void NewGameDuo(GameSetup setup)
        {
            EnsurePlayerCount(2);
            Setup = setup;
            Scenario = CardDatabase.Scenario(Setup.ScenarioKey);
            if (Scenario == null) throw new InvalidOperationException("시나리오를 찾을 수 없습니다: " + Setup.ScenarioKey);
            if (string.IsNullOrEmpty(Setup.HeroKey2))
                throw new InvalidOperationException("2인 게임에는 두 번째 영웅(HeroKey2)이 필요합니다.");

            // v2.0 P5 (D-1) — 캠페인(레드 스컬의 부상)도 1P 슬롯 하나로 진행한다.
            //   ① 시나리오 순서는 1P 기준(솔로와 같은 규칙)
            //   ② 1P 가 솔로로 그 캠페인을 진행 중이면 2인 캠페인은 시작할 수 없다
            //   ③ 2P 만 진행 중이면 시작할 수 있다(1P 슬롯은 새로 시작한다)
            bool duoCampaign = Scenario.IsCampaign;
            if (duoCampaign && Progress != null)
            {
                string key1 = Setup.HeroKeyFor(0);
                if (!Progress.IsCampaignScenarioOpen(key1, Scenario))
                    throw new InvalidOperationException(
                        $"캠페인 {Scenario.CampaignOrder}번째 시나리오입니다: {Scenario.Ko} — 1P가 앞 시나리오를 먼저 클리어해야 합니다.");
                if (!Progress.CanStartDuoCampaign(key1) ||
                    Progress.CampaignModeConflict(key1, Scenario, true))
                    throw new InvalidOperationException(
                        $"1P({CardDatabase.HeroDeck(key1)?.Ko})가 이미 솔로 캠페인을 진행 중입니다. 2인 캠페인은 다른 1P 영웅을 고르거나 그 캠페인을 새로 시작해야 합니다.");
                Progress.MarkCampaignDuo(key1);
                // 멀티 M-5a — 호스트 슬롯 하나에 진행도를 저장하되, 다음 로비에서
                // 2P 영웅을 자동 선택할 수 있게 영웅 쌍도 호스트 진행도에 남긴다.
                Progress.RecordCampaignDuoHeroes(Scenario.CampaignKey, key1, Setup.HeroKeyFor(1));
            }

            // v3.16.40 — 캠페인 빌런 난이도는 처음 정한 값으로 고정(1P 슬롯 기준, 조우 덱보다 먼저).
            ApplyCampaignVillainDifficultyLock();
            // v3.1 — 더 후드: 모듈러 세트 9종 중 7종을 골라 1종을 조우 덱에 넣는다(원작 1A 셋업).
            if (Scenario.Pack == "hood") HoodSelectModules();
            // v3.15 — 모조매니아: 모듈러 1~3세트를 고른다.
            if (Scenario.Pack == "mojo") W66SelectModules();
            if (Scenario.Key == "thunderbolts") W93SelectModules();   // v3.16.14 — 썬더볼트 모듈러 1+인원 세트
            if (string.IsNullOrEmpty(Setup.ModuleKey)) Setup.ModuleKey = Scenario.Recommend;
            NormalizeReplacementModuleChoice();   // 결정 사안 13 — 예전 모듈러 선택을 교체 토글로
            ModuleInfo module = CardDatabase.Module(Setup.ModuleKey);
            if (Scenario.Pack == "mojo" || Scenario.Key == "thunderbolts") module = null;   // 셋업이 직접 배치한다

            // ── 플레이어별 영웅 준비 + 해금 검사
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                string key = Setup.HeroKeyFor(i);
                HeroDeckInfo hd = CardDatabase.HeroDeck(key);
                if (hd == null) throw new InvalidOperationException("영웅 덱을 찾을 수 없습니다: " + key);
                if (Progress != null)
                {
                    bool scenarioOpen = Progress.IsScenarioUnlocked(Setup.ScenarioKey);
                    if (!scenarioOpen)
                        throw new InvalidOperationException(
                            $"아직 해금되지 않은 시나리오입니다: {Scenario.Ko} ({Progress.UnlockRequirementText(Setup.ScenarioKey)})");
                    // 멀티 M-18 — 게스트(2P) 해금은 게스트 본인 기준이라
                    // 호스트 진행도에 잠겨 있어도 호스트 엔진이 다시 막지 않는다.
                    if (!(setup.MultiHostSession && i == 1) && !Progress.IsHeroUnlocked(hd.Key))
                        throw new InvalidOperationException("아직 해금되지 않은 영웅입니다: " + hd.Ko);
                }
                p.HeroDeck = hd;
                p.HeroDef = CardDatabase.Get(hd.Hero);
                p.AlterDef = CardDatabase.Get(hd.Alter);
                p.Defeated = false;
                p.TurnDoneThisRound = false;

                p.Deck.Clear(); p.Hand.Clear(); p.Discard.Clear(); p.Play.Clear();
                p.InvocationDeck.Clear(); p.InvocationDiscard.Clear();
                p.Form = Form.AlterEgo;
                p.FormChangedThisRound = false;
                p.Size = HeroSize.Normal;
                using (As(p))
                {
                    SetupV192Identity();
                    ResetV192TurnBonuses();
                    p.Identity = new Card(p.HeroDef) { Uid = NextUid(), Zone = Zone.Play, MaxHp = p.HeroDef.Hp, GameRef = this };   // 구간22 재검수 C A5
                    // v3.13.4 — 셋업은 일상 형태다(그 형태의 특성·이름이 읽히게 면을 맞춘다).
                    SyncIdentityDef();
                }
            }

            // ── 공유 상태 초기화
            EncounterDeck.Clear(); EncounterDiscard.Clear();
            SideSchemes.Clear(); Minions.Clear(); SetAside.Clear();
            // v2.7 — 갤럭시의 수배자들 영역/상태 초기화.
            Collection.Clear(); VictoryDisplay.Clear();
            GmwInfiniteVillainHp = false; GmwLibraryFlipped = false;
            RemovedFromGame.Clear();
            MainStages.Clear(); MainStages.AddRange(Scenario.Main);
            ApplyCivilWarMainSchemeChoice();   // 시빌 워 메인 음모 선택(없으면 사전 구성)
            MainStageIndex = 0;
            _kangStages.Clear(); KangRegionIndex = -1;
            if (Scenario.Setup == "kang") SetupKangStages();
            Villain = null; VillainStage = 0; BoostCard = null; BoostIcons = 0; BoostCards.Clear();
            Round = 1;
            MainAccel = 0;
            TdAccel[0] = 0; TdAccel[1] = 0;
            GameEnded = false; PlayerWon = false; EndReason = "";
            _noEncounterNotified = false;
            LastVictory = null;
            Phase = Phase.Setup;
            ActiveIndex = 0;
            FirstPlayerIndex = 0;
            foreach (PlayerState p in Players) { p.TurnDoneThisRound = false; }

            // ── 덱 (플레이어마다 40~50장)
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                var codes = new List<string>();
                List<string> custom = Setup.CustomDeckFor(i);
                if (custom != null && custom.Count > 0) codes.AddRange(custom);
                else codes.AddRange(CardDatabase.DeckCards(p.HeroDeck.Deck));
                // v3.15.17 — 팀업 교체(RRG Appendix I p.50): 덱을 섞기 전에, 상대 정체성과
                //   매칭되는 내 고유 카드가 있으면 팀업 카드로 바꿀지 묻는다(항목 K).
                ApplyTeamUpSwap(p, codes);
                foreach (string code in codes)
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.Deck;
                    p.Deck.Add(c);
                }
                Shuffle(p.Deck);
            }

            // ── 조우 덱 — 두 영웅의 의무 카드 2장 포함(3.10 H11)
            var heroes = new List<HeroDeckInfo>();
            foreach (PlayerState p in Players) heroes.Add(p.HeroDeck);
            foreach (string code in CardDatabase.BuildEncounter(Scenario, module, heroes, Setup.Difficulty, Setup.StandardII, Setup.ExpertII))
            {
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            AddExtraModuleCards();   // 결정 사안 4 — 호프·롱샷 개수 밖 추가
            Shuffle(EncounterDeck);

            // ── 네메시스 세트 — 영웅별로 두 벌(3.10)
            foreach (PlayerState p in Players)
            {
                foreach (string code in CardDatabase.NemesisSet(p.HeroDeck.Key))
                {
                    Card c = NewCard(code);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                }
            }

            // v3.15.3 — 익스퍼트 캠페인 모드: 1단계(첫 빌런) 시작 때 한 번만 묻고 1P 슬롯에 저장한다.
            EnsureCampaignExpertChoice();

            // ── v1.9.0 / v2.0 P5 — 캠페인(레드 스컬의 부상): 1P 슬롯의 캠페인 카드·구출 동료·의무 카드.
            if (duoCampaign) SetupCampaignScenario();

            // ── 빌런(체력 ×플레이어 수) · 메인 음모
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
                Villain.MaxHp = Villain.Def.Hp * PlayerCount;
                if (Villain.Def.ToughOnEntry) Villain.Status |= Status.Tough; // 구간11 캉 등 인쇄 강인함
                VillainStage = 0;
            }
            foreach (PlayerState p in Players)
            {
                if (p.HeroDef == null) continue;
                if (p.HeroDef.Code == "09001a")
                {
                    using (As(p)) SetupInvocationDeck();
                }
            }

            MainScheme = NewCard(MainStages[0].Code);
            MainScheme.Zone = Zone.Play;
            Threat = 0;

            // ── 로그
            Log.Clear();
            Say("═══ 마블 챔피언스 — 듀오 ═══");
            string diff = DifficultyRules.LabelKo(Scenario.Key, Setup.Difficulty);
            Say($"{Players[0].HeroName} + {Players[1].HeroName} vs {Scenario.Ko} — {(module != null ? module.Ko : "")} ({diff})");
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                string custom = Setup.CustomDeckFor(i) != null && Setup.CustomDeckFor(i).Count > 0
                    ? $" 커스텀 덱: '{Setup.CustomDeckNameFor(i)}' ({Setup.CustomDeckFor(i).Count}장)" : "";
                Say($"{p.Label}: {p.AlterName} ({p.HeroName}) — 덱 {p.Deck.Count}장{custom}");
            }
            if (Villain != null)
                Say($"{Villain.Name} HP {Villain.MaxHp} / 메인 음모 '{MainScheme.Name}' 임계치 {MainSchemeMax}");
            else
                Say($"렉킹 크루 / 메인 음모 '{MainScheme.Name}' 임계치 {MainSchemeMax}");
            // ── 영웅별 형태 셋업 (플레이 영역에 놓는 카드 — 멀리건으로 버릴 수 없어 기존 위치 유지)
            //   v3.15.18 — 항목 C: 손에 카드를 넣는 셋업(피터 퀼·플래시 톰슨 Wave3, 콜로서스·
            //   섀도우캣 W6, 피닉스 포스 W63)은 ResolvePlayerSetupAbilities(16단계)가 플레이어
            //   루프로 처리한다. 예전에는 여기서도 불러 W6/W63이 두 번 돌았다(콜로서스는 덱에서
            //   유기 강철을 한 번 더 찾을 수 있었다) — 이제 한 번만 돈다(연기 경로에서는 멀리건 뒤).
            foreach (PlayerState p in Players)
            {
                using (As(p))
                {
                    MtsHeroSetup(p);     // v3.0 — 스펙트럼 에너지 형태 셋업
                    Wave4HeroSetup(p);   // v3.1 — 비전 밀도 형태 · 발키리 죽음의 빛 셋업
                    W5FSetup(p);         // v3.4 — SP//dr 비활성 슈트 셋업
                }
            }
            ActiveIndex = FirstPlayerIndex;
            Phase = Phase.Player;

            RunScenarioSetup();
            if (GameEnded) return;
            // v2.0 Phase 4 — 1B 메인 음모의 "각 플레이어" 공개는 RunScenarioSetup 안의
            // DuoEachPlayerMainSchemeRevealed 가 처리한다(울트론 01137b 드론 = 플레이어당 1장.
            // 클로·울트론은 1A 셋업 뒤인 각 Setup 안에서 부른다 — 구간1 검수).

            // ── 시작 손패 (RRG Appendix II 14단계 — 시나리오 셋업(12·13단계) 뒤에 각자 뽑는다.
            //   플레이어 셋업 능력(16단계)은 각자 멀리건(15단계)을 마친 뒤 Menu.cs가
            //   ResolvePlayerSetupAbilities()로 한 번에 해결한다 — 연기하지 않은 경로는
            //   RunScenarioSetup 안에서 이미 해결됐다.)
            Say("선 플레이어: 플레이어 1. 각자 자기 형태의 손패 크기만큼 뽑고 멀리건을 고르세요.");
            foreach (PlayerState p in Players)
            {
                using (As(p))
                {
                    W114StartingSetup(p);   // Wave 11 구간 D — 시작(61034·61036·61037) 손패 뽑기 전
                    int startHand = MaxHandSize;
                    Say($"{p.Label}: 손패 {startHand}장을 뽑습니다.");
                    DrawRefill(startHand, true);   // 의무가 빠지면 그만큼 마저 뽑는다
                }
            }
            GmwResolveCollector1ExpertSetup();   // 구간2·3 검수 — 손패 뒤 익스퍼트 캠페인 지시
            SayStage("플레이어 단계");
        }

        // ══════════════════════════════════════════════════════════ 탈락 (3.8 D-2)

        /// <summary>
        /// 한 플레이어가 쓰러졌다 — 그 플레이어의 카드·교전·의무를 정리하고, 남은 사람으로 계속한다.
        /// 두 명 다 쓰러지면 패배. (메인 음모 임계치 도달은 기존 경로가 공동 패배로 처리한다.)
        /// </summary>
        public void DefeatPlayer(PlayerState p, string reason)
        {
            if (p == null || p.Defeated || GameEnded) return;
            int saved = ActiveIndex;
            ActiveIndex = p.Index;
            try
            {
                p.Defeated = true;
                p.TurnDoneThisRound = true;
                // 구간36 A1 — 모조 1B: 아이덴티티가 플레이를 떠나면 그 위협을 메인 음모로 옮긴다.
                if (p.Identity != null) W66MoveCharacterThreat(p.Identity);
                Say($"☠ {p.Label}({p.HeroName}){Josa.IgaP(p.Label)} 쓰러졌습니다. — {reason}");
                W106OnCharacterDefeated();   // 구간60 E15 — 만인 대 만인(59041)
                Ui.Animate(AnimKind.BigBanner, null, p.Label + " 탈락!");
                Ui.Sound(SoundKind.Lose);
                // v2.0 P5 (D-3) — 캉 시간대 분리 중이면 그 플레이어의 시간대도 정리한다.
                KangOnPlayerDefeated(p);

                // 확인 필요 10 — 오딘(21139a/b)·코스모(21180b)는 첫 번째 플레이어가 조종하므로,
                // 선 플레이어가 탈락하면 정리 전에 새 선 플레이어에게 넘어간다(게임에서 제거되지 않음).
                {
                    PlayerState heir0 = NextLivingPlayer(p);
                    if (heir0 != null)
                    {
                        if (FirstPlayerIndex == p.Index) FirstPlayerIndex = heir0.Index;
                        MtsMoveFirstPlayerAllies();
                    }
                }

                // ① 플레이 영역(동료·업그레이드·서포트·의무) 정리
                foreach (Card c in p.Play.ToList())
                {
                    Say($"{p.Label}의 {Josa.Iga(c.Name)} 게임에서 제거됩니다.");
                    DiscardFromPlay(c, "탈락");
                    // 듀오 봇 65판 이상 — 영속 카드(발톱·피닉스 포스·고체 상태 등)는
                    // DiscardFromPlay가 "플레이를 떠날 수 없습니다"로 거부해 Zone=Play인 채
                    // 남고, 아래 p.Play.Clear() 뒤에는 어느 구역에도 없는 유실 상태가 됐다.
                    // 탈락 정리는 카드 효과로 버리는 게 아니므로 영속이어도 게임에서 제거한다.
                    // 단 조우·캠페인 카드(과거의 추격 같은 영속 환경)는 탈락한 플레이어의
                    // 카드가 아니므로 남은 플레이어 영역으로 옮겨 플레이에 남긴다.
                    if (c.Zone == Zone.Play)
                    {
                        PlayerState heirPlay = NextLivingPlayer(p);
                        if (heirPlay != null && c.Def != null &&
                            (c.Def.Faction == Faction.Encounter || c.Def.Faction == Faction.Campaign))
                        {
                            p.Play.Remove(c);
                            if (!heirPlay.Play.Contains(c)) heirPlay.Play.Add(c);
                            Say($"{Josa.Iga(c.Name)} {heirPlay.Label}의 플레이 영역에 남습니다.");
                        }
                        else
                        {
                            DiscardAttachmentsOf(c, "탈락");
                            foreach (PlayerState pp in Players) pp.Play.Remove(c);
                            if (c.Host != null) { c.Host.Attachments.Remove(c); c.Host = null; }
                            ResetCard(c);
                            c.Zone = Zone.SetAside;
                            if (!RemovedFromGame.Contains(c)) RemovedFromGame.Add(c);
                        }
                    }
                }
                p.Play.Clear();

                // ② 아이덴티티 부착물 정리
                if (p.Identity != null)
                {
                    foreach (Card a in p.Identity.Attachments.ToList())
                    {
                        p.Identity.Attachments.Remove(a);
                        a.Host = null;
                        ResetCard(a);
                        a.Zone = Zone.SetAside;
                        RemovedFromGame.Add(a);
                    }
                }

                // ③ 덱·손패·버린 더미는 게임에서 제거한다(원작 3.8).
                foreach (List<Card> zone in new[] { p.Hand, p.Deck, p.Discard })
                {
                    foreach (Card c in zone.ToList())
                    {
                        ResetCard(c);
                        c.Zone = Zone.SetAside;
                        RemovedFromGame.Add(c);
                    }
                    zone.Clear();
                }
                p.InvocationDeck.Clear();
                p.InvocationDiscard.Clear();

                // ④ 교전 중인 하수인은 남은 플레이어와 교전한다(플레이어 순서).
                // 큰 변경 1 — 승계도 새 교전이라 "교전하면" 반응이 난다. 전부
                // 옮긴 뒤 해결하게 연기 구간으로 감싼다.
                PlayerState heir = NextLivingPlayer(p);
                using (DeferEngagementHook())
                {
                    foreach (Card m in Minions.Where(x => x.EngagedWith == p).ToList())
                    {
                        m.EngagedWith = heir;
                        if (heir != null) Say($"{Josa.Iga(m.Name)} {Josa.Wa(heir.Label)} 교전합니다.");
                    }
                }

                // ⑤ 선 플레이어·Active 정리
                if (FirstPlayerIndex == p.Index)
                {
                    PlayerState nf = NextLivingPlayer(p);
                    if (nf != null) { FirstPlayerIndex = nf.Index; Say($"선 플레이어 토큰 → {nf.Label}"); }
                }
                if (LivingPlayers.Count == 0)
                {
                    Lose("모든 플레이어가 쓰러졌습니다.");
                    return;
                }
                // 구간62 E15 — 보호비 갈취 1B: 어느 플레이어든 탈락하면 패배한다.
                if (IsW113ProtectionScenario)
                {
                    Lose("보호비 갈취: 플레이어가 탈락해 게임에서 패배합니다.");
                    return;
                }
                if (Active.Defeated)
                {
                    PlayerState nf = NextLivingPlayer(p);
                    if (nf != null) ActiveIndex = nf.Index;
                }
                Say($"{Active.Label}으로 계속합니다.");
            }
            finally
            {
                if (saved < 0 || saved >= Players.Count || Players[saved].Defeated)
                    ActiveIndex = ActiveIndex >= 0 && ActiveIndex < Players.Count && !Players[ActiveIndex].Defeated ? ActiveIndex : 0;
                else ActiveIndex = saved;
            }
            Ui.Refresh();
        }
    }
}
