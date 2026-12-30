using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    public sealed partial class Game
    {
        /// <summary>
        /// 구간16 P6 — 독(16125) 강제 난입: 그 플레이어의 턴이 시작될 때 독 카운터
        /// 1개를 놓고 카운터 수만큼 피해를 받는다. 전에는 빌런 페이즈 끝 정리에서
        /// 모든 플레이어에게 한 번에 적용돼 두 번째 플레이어의 독이 자기 턴보다
        /// 먼저 적용됐다.
        /// </summary>
        public void GmwPoisonTurnBegin(PlayerState p)
        {
            if (p == null || p.Defeated || p.Identity == null || GameEnded) return;
            // 구간16 재검수 — 독이 여러 장 붙어 있으면 장마다 강제 난입이 발동한다.
            foreach (Card poison in p.Identity.Attachments.Where(a => a.Def != null && a.Def.Code == "16125").ToList())
            {
                if (GameEnded || p.Defeated) return;
                if (IsTextBlanked(poison)) continue;
                using (As(p))
                {
                    poison.Counters++;
                    Say($"독: 독 카운터 +1 (총 {poison.Counters}) → 피해 {poison.Counters}");
                    DealDamage(p.Identity, poison.Counters, false, "독");
                }
            }
        }

        /// <summary>
        /// 구간22 재검수 P4 — "당신의 턴이 시작될 때" 효과는 라운드 시작 일괄이 아니라
        /// 소유자 자기 턴 시작에 처리한다(네뷸라·독 선례). 퀸젯(03019) 시간 카운터 ·
        /// 울버린 동료(32041) 치료 · 고도 우위(28027) 강제 버림 · 다가오는 것(45080).
        /// 첫 턴 소유자는 EndOfVillainPhase에서, 나머지는 EndPlayerPhase에서 부른다.
        /// </summary>
        public void PlayerTurnBeginEffects(PlayerState p)
        {
            if (p == null || p.Defeated || GameEnded) return;
            using (As(p))
            {
                foreach (Card q in Play.Where(c => c.Def != null && c.Def.Code == "03019").ToList())
                {
                    q.Counters++;
                    Say($"퀸젯: 시간 카운터 +1 (총 {q.Counters})");
                }
                W6OnTurnStart();    // 32041 울버린 동료 치료(+화이트 퀸 혼란 유지)
                W5FOnTurnStart();   // 28027 고도 우위 강제 버림
                W83OnTurnStart();   // 45080 다가오는 것
            }
        }

        /// <summary>플레이어 페이즈 종료 → 모든 카드 준비 + 손패 상한까지 드로우 → 빌런 페이즈.</summary>
        public void EndPlayerPhase()
        {
            LogAction("end-turn", Identity);
            if (GameEnded || Phase != Phase.Player) return;
            // v2.0 Phase 2 — 2인에서는 '지금 플레이어의 턴 종료'다(3.3).
            // 모두 끝났을 때만 페이즈를 닫고 빌런 페이즈로 넘어간다. 1인 경로는 예전과 같다.
            if (PlayerCount > 1)
            {
                PlayerState done = Active;
                done.TurnDoneThisRound = true;
                W84EndOfTurn(done);   // v3.16.11 — 능숙한 집중(49023)은 "이번 턴"까지
                // 웨이브3 재검사 — 반응로 코어(16165) 할인은 그 플레이어 턴이 끝나면 만료된다.
                if (done.Index >= 0 && done.Index < GmwNextEventDiscountByPlayer.Length)
                { GmwNextEventDiscount = Math.Max(0, GmwNextEventDiscount - GmwNextEventDiscountByPlayer[done.Index]); GmwNextEventDiscountByPlayer[done.Index] = 0; }
                if (GmwNextEventDiscount == 0) GmwNextEventDiscountOwner = -1;
                // 정리2 묶음2 C12 — 능숙한 집중(16024·49023)은 플레이어별 저장이라
                // 턴이 끝난 플레이어 것만 만료한다(W84EndOfTurn이 이미 처리). 쾌재는 아래.
                ExpireDeftFocusDiscount(done);
                if (GmwRocketPlayer == done) GmwSchadenfreude = false;
                Say($"{done.Label}의 턴 종료.");
                using (As(done)) W64DeathFactorTurnEnd();   // 구간34 P2 — "당신의 턴이 끝난 뒤"는 자기 턴 종료 직후
                W74TurnEndEffects();   // v3.16.3 — 치명상(43032) · 이 카드는 최고다(44012)
                W6WarnTheOthersAfterTurn(done);   // 웨이브6 검수 B — 동료들에게 경고하다(32099) 강제 반응
                W114CheckSuggestionForced(done);  // Wave 11 구간 D — 암시(61033) 강제 행동 미사용 확인
                W112CheckCommandForced(done);     // 2026-12-15 의무 감사 — 명령 의무(60105~60107) 강제 행동 미사용 확인
                // 웨이브2 재검사 — 14024 금지는 "다음 턴이 끝날 때까지"라 본인 턴 종료에 푼다
                // (선 플레이어면 다른 플레이어 턴 중 준비 효과는 다시 가능하다).
                if (done.V192CannotReadyNextTurn && done.V192CannotReadyUntilRound == Round)
                {
                    done.V192CannotReadyNextTurn = false;
                    done.V192CannotReadyUntilRound = 0;
                    if (done.Identity != null) done.Identity.CannotReady = false;
                }
                PlayerState next = null;
                for (int k = 1; k <= Players.Count; k++)
                {
                    PlayerState q = Players[(done.Index + k) % Players.Count];
                    if (!q.Defeated && !q.TurnDoneThisRound) { next = q; break; }
                }
                // 구간11 재검수 A — 헐크 격노는 자기 턴 종료 즉시(마지막 플레이어도 마찬가지).
                // 페이즈 끝 루프(EndOfPlayerPhase)에서는 턴을 끝낸 플레이어를 다시 버리지 않는다.
                using (As(done)) Wave1BEndOfPlayerPhase();
                if (next != null)
                {
                    ActiveIndex = next.Index;
                    // 구간17 재검수 P9 — "이번 턴" 플래그는 자기 턴 시작에 비운다(다른 턴 난입분 제외).
                    next.AttackEventPlayedThisTurn = false; next.ThwartEventPlayedThisTurn = false;
                    Say($"{next.Label}의 턴입니다.");
                    PlayerTurnBeginEffects(next);   // 구간22 재검수 P4 — 퀸젯·울버린·고도 우위·다가오는 것
                    if (GameEnded) return;
                    GmwPoisonTurnBegin(next);   // 구간16 P6 — 독은 그 플레이어 턴이 시작될 때
                    NebulaTurnBegin(next);     // 구간22 P4 — 전투 프로토콜도 그 플레이어 턴 시작에
                    Ui.Refresh();
                    return;
                }
            }
            EndOfPlayerPhase();
            if (GameEnded) return;
            RunVillainPhase();
        }

        /// <summary>
        /// 2026-12-24 결정3 — "이번 단계가 끝날 때까지" 보정은 페이즈 종료 효과보다
        /// 먼저 만료한다(단계가 먼저 끝난다). 단계 보정 트래커(W5FAddPhaseTemp)와
        /// 같은 성격의 별도 필드(선두 지휘 저지·비행 특성·퀵실버 +1)를 함께 지운다.
        /// 손패 +1(V192HandBonus)은 단계 끝 버림·드로우 절차에 적용되는 값이라
        /// 종전 위치(드로우 뒤)에서 만료한다.
        /// </summary>
        private void ExpirePhaseLimitedModifiers()
        {
            W5FClearPhaseTemp();
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                p.AerialTemp = false;
                p.LeadFromTheFront = 0;
                p.V192TurnAtk = 0;
                p.V192TurnThw = 0;
            }
        }

        /// <summary>공식 룰: 플레이어 페이즈가 끝나면 모든 카드를 준비시키고 손패를 상한까지 뽑는다.</summary>
        public void EndOfPlayerPhase()
        {
            ExpirePhaseLimitedModifiers();   // 결정3 — 단계 보정은 종료 효과보다 먼저 만료
            KangProcessPendingPhaseEnd(); // 구간11
            if (PlayerCount <= 1) W114CheckSuggestionForced(Active);   // Wave 11 구간 D — 암시(61033) 강제 행동(1인은 턴=단계)
            if (PlayerCount <= 1) W112CheckCommandForced(Active);      // 명령 의무(60105~60107) 강제 행동
            W115EndOfPlayerPhase();   // Wave 11 구간 E — 내상(62028) 강제 반응
            W116EndOfPlayerPhase();   // Wave 11 구간 F — 핸드의 세뇌(63028) 강제 반응
            W117EndOfPlayerPhase();   // Wave 11 구간 G — 기 카운터 4개만 남기고 제거분만큼 치료
            W99ResolveForcedActions();   // Wave 9 — 강제 행동을 모두 수행해야 페이즈 종료 가능
            if (GameEnded) return;
            // 웨이브6 검수 B — 마지막 플레이어(또는 1인) 턴 종료 강제 반응 + 붐붐 폭탄(32090).
            W6WarnTheOthersAfterTurn(Active);
            W74TurnEndEffects();   // v3.16.3 — 마지막 플레이어의 턴 종료 처리
            W81PhaseReset();       // Wave 8 — 압박 유지(46018) 단계 종료
            W84EndOfPhase();       // v3.16.11 — 사이클롭스 표적·쇼 재공격 금지·과거와 대면·능숙한 집중 만료
            W74EndOfPlayerPhase(); // v3.16.3 — 입담 좋은 용병(44032)
            W6BoomBoomEndOfPlayerPhase();
            if (GameEnded) return;
            Say("플레이어 페이즈 종료 — 모든 카드를 준비하고 손패를 채웁니다.");
            // v3.14.3 — '페이즈당 1회' 능력(토르 06001a · 스티븐 09001b)은 새 페이즈에서 다시 쓸 수 있다.
            //   지금까지는 라운드가 끝날 때만 초기화해, 플레이어 페이즈에 쓴 능력이 빌런 페이즈에 막혔다.
            foreach (PlayerState fp in Players) fp.Wave1BPhaseUsed = false;
            // v3.15.16 — '페이즈당 1회' Limit 공용 사용량도 새 페이즈에서 비운다(19030 '덤벼!'처럼
            //   단계 한도가 라운드 끝 Clear 때문에 사실상 라운드 한도로 굳던 문제 — LimitUsage 는
            //   키에 페이즈를 넣어 비우지 않아도 동작이 맞지만, 경계를 명시하고 메모리를 정리한다).
            LimitUsage.ResetPhaseCounts();
            W74X23ReadyUsedThisPhase = false;   // 웨이브7 검수(43) — X-23 단계당 1회는 빌런 단계에서 새로 센다
            // 웨이브3 재검사 — "어서 타"(20027)는 이번 페이즈 다음 동료까지만 할인한다.
            foreach (PlayerState fp in Players) fp.NextAllyDiscount = 0;
            W83ClearMissionDiscounts();   // 웨이브8 검수 — 임무 팀 할인도 이번 페이즈까지
            // 웨이브3 재검사 — 확실한 승부수(16169)는 '이번 단계'까지만, 반응로 코어(16165)는 '이번 턴'까지만.
            GmwNextCardDiscount = 0;
            GmwNextEventDiscount = 0;
            GmwNextEventDiscountOwner = -1;
            Array.Clear(GmwNextEventDiscountByPlayer, 0, GmwNextEventDiscountByPlayer.Length);
            // 정리2 묶음2 C12 — 능숙한 집중(16024·49023)·쾌재(16032)는 "이번 턴"까지라 빌런 단계로 넘어가지 않는다.
            ClearDeftFocusDiscounts();
            GmwSchadenfreude = false;
            // v3.15.16 — 해결 장부도 페이즈 경계에서 정리한다(셋업 페이즈에 남은 기록 등).
            ResolveLedger.PrunePhaseEntries();
            // v3.15.12 — 아담 워록 '전투 마법사'의 "단계당 1회"가 게임 전체 1회로 굳지 않게 새 페이즈에서 되돌린다.
            foreach (PlayerState fp in PlayersInPlayerOrder()) fp.BattleMageUsed = false;
            // v3.15.12 — 23017 기습처럼 '이번 단계가 끝나면 버린다' 동료를 정리한다.
            Wave4BEndOfPhaseDiscards();
            // v3.15.12 — 방어 프로토콜(21184b): 플레이어 단계가 끝날 때 충돌 카운터 1개.
            MtsPlayerPhaseEndCrashCounters();
            // v3.0 — 타워 디펜스: 집중 방어를 다른 메인 음모로 옮겨 활성 빌런을 바꿉니다.
            MtsOnPlayerPhaseEnd();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    // v3.15.10 — 11016 시간 속에 얼어붙다(강제 난입): 준비하려 할 때 대신 이 카드를 버린다.
                    //  (전에는 준비시킨 **뒤**에 불러 가드에 걸려 즉시 반환했다 — 카드가 영구 부착됐다.)
                    if (V192FrozenInTime())
                    {
                        // 카드를 버렸으니 이번 준비는 일어나지 않는다.
                    }
                    // 웨이브2 재검사 — 14024 금지는 다음 턴이 끝날 때까지라, 그 턴이 끝나는
                    // 이 자연 준비는 허용한다(금지 도중 맞는 페이즈 종료 준비만 막는다).
                    else if (V192CannotReadyBlocksNaturalReady()) Say($"{p.Label}: 이번 턴에는 아이덴티티를 준비할 수 없습니다.");
                    // 구간23 E1 — 플레이어 페이즈 끝 자연 준비에도 미스터 피어(24027)
                    // 추가 비용이 붙는다(FFG 재정 2025-04-08: 안 내고 준비하지 않을 수 있다).
                    // 구간54 E7 — 사슬에 묶이다(55035) 잠금(CannotReadyLocked)도 자연 준비를 막는다.
                    else if (!TiedUpInPlay && !Identity.CannotReadyLocked && !MtsCannotReady(Identity))
                    {
                        Identity.CannotReady = false;   // 만료 턴 종료의 자연 준비는 허용(확인 필요 46)
                        if (!Identity.Exhausted || ReadyExtraCost(Identity, $"{Identity.Name} 준비"))
                            Identity.Exhausted = false;
                        else
                            Say($"{Josa.Eun(Identity.Name)} 추가 비용을 내지 않아 준비되지 않습니다.");
                    }
                    else
                    {
                        // 구간21 근사 A5 — 실제 차단 카드 이름을 찍는다(얼어붙음·속박·꽁꽁 묶인).
                        string cause = Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "55035" && !IsTextBlanked(a)) ? "사슬에 묶이다"
                            : Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "21158" && !IsTextBlanked(a)) ? "얼어붙음"
                            : Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "21083" && !IsTextBlanked(a)) ? "속박" : "꽁꽁 묶인";
                        Say(PlayerCount > 1
                            ? $"{p.Label}: {cause} — 아이덴티티는 준비되지 않습니다."
                            : $"{cause}: 아이덴티티는 준비되지 않습니다.");
                    }
                }
            }
            if (Villain != null) Villain.Exhausted = false;
            KangReadyZoneVillains();   // v2.0 P5 — 시간대 분리 중에는 각 시간대의 캉 (II)도 준비시킨다
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                // 구간23 E1 — 자연 준비에도 추가 비용이 붙는다: 동료는 미스터 피어(24027)
                // [mental] 1개, 서포트는 지원 기반 약화(50174) 자원 1개. 안 내면 소진 유지.
                using (As(p))
                {
                    // 구간23 재검수 — 장착된 업그레이드(무기 등)는 Play 목록에
                    // 없어 자연 준비에서 빠져 있었다. 내가 조종하는 장착 카드도
                    // 함께 준비한다(다른 플레이어 캐릭터·적에게 붙은 내 카드 포함).
                    var readyPool = Play.ToList();
                    var hosts = new List<Card>();
                    foreach (PlayerState pl in Players)
                    {
                        if (pl == null) continue;
                        if (pl.Identity != null) hosts.Add(pl.Identity);
                        hosts.AddRange(pl.Play);
                    }
                    if (Villain != null) hosts.Add(Villain);
                    hosts.AddRange(Minions);
                    if (MainScheme != null) hosts.Add(MainScheme);
                    hosts.AddRange(SideSchemes);
                    foreach (Card host in hosts.Distinct().ToList())
                        readyPool.AddRange(host.Attachments.Where(a => a != null && a.Def != null
                            && a.Zone == Zone.Play && (a.Owner == p
                                || (a.Owner == null && (host == p.Identity || p.Play.Contains(host))))));
                    foreach (Card c in readyPool.Distinct().ToList())
                    {
                        if (MtsCannotReady(c) || SmCannotReady(c) || W5FCannotReady(c) || W72CannotReady(c)
                            || !W112UpgradeReadyAllowed(c) || W113SupportCannotReady(c)) continue;
                        if (c.Exhausted && !ReadyExtraCost(c, $"{c.Name} 준비"))
                        {
                            Say($"{Josa.Eun(c.Name)} 추가 비용을 내지 않아 준비되지 않습니다.");
                            continue;
                        }
                        c.Exhausted = false;
                    }
                }   // Wave 11 — 전력 고갈(60080) 업그레이드 준비 강제 난입 · 구간 C 단독 인터뷰(60157) 준비 불가
            }
            foreach (Card m in Minions.ToList()) m.Exhausted = false;
            // '턴이 끝날 때' 강제 효과(헐크의 격노)는 손패를 채우기 전에 처리한다. — 플레이어별
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    // 구간11 재검수 A — 2인에서 자기 턴 종료에 이미 버린 헐크는 여기서 또 버리지 않는다
                    // (턴 종료 뒤 얻은 카드는 남는다). EndPlayerPhase를 거치지 않은 직접 호출이면 그대로 버린다.
                    if (!(PlayerCount > 1 && p.TurnDoneThisRound)) Wave1BEndOfPlayerPhase();
                    Wave2EndOfPlayerPhase();
                    if (!(PlayerCount > 1 && p.TurnDoneThisRound)) W64DeathFactorTurnEnd();   // 구간34 P2 — 2인은 자기 턴 종료 때 이미 처리
                    W64EndOfPhaseToMeXMen();      // v3.13 내게로, 나의 엑스맨! — 동료를 손으로
                    W66MojoAfterPlayerTurn(p);     // v3.15 모조 (I·II·III) 강제 반응
                    W66PaparazziEndOfTurn(p);      // v3.15 파파라치
                    // v3.15.12 — 동력 흡수(21029): "당신의 턴이 끝난 뒤, 피해 1점" (장착된 장수마다).
                    if (!GameEnded && Identity != null)
                    {
                        int sap = Identity.Attachments.Count(a => a.Def != null && a.Def.Code == "21029" && !IsTextBlanked(a));
                        for (int i = 0; i < sap && !GameEnded; i++)
                        {
                            Say("동력 흡수: 턴이 끝나 피해 1점을 받습니다.");
                            DealDamage(Identity, 1, false, "동력 흡수");
                        }
                    }
                }
            }
            W64ClearPhaseEffects();   // v3.13 주빌리 표적 해제
            // RRG End of Player Phase 1단계: 각 플레이어가 원하는 만큼 버리고, 초과분은 반드시 버린다.
            //   RRG 순서(버림 → 드로우)에 맞춰 DrawToMaxHand 전에, 선 플레이어부터 플레이어 순서대로 처리한다.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (p.Defeated) continue;
                using (As(p)) DiscardDownToHandSize();
            }
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    DrawToMaxHand();
                    p.SmFormLockedNextTurn = false;   // v3.3 27134 잠금은 다음 턴까지만
                    // 2026-12-15 의무 감사 — 12025 잠금은 다음 턴이 끝날 때만 푼다.
                    if (p.V192FormLockedUntilRound <= Round)
                    {
                        p.V192FormLockedNextTurn = false;
                        p.V192FormLockedUntilRound = 0;
                    }
                    // 웨이브2 재검사 — 14024 금지는 만료 라운드(다음 턴) 페이즈 종료에만 푼다.
                    if (p.V192CannotReadyUntilRound <= Round)
                    {
                        p.V192CannotReadyNextTurn = false;
                        p.V192CannotReadyUntilRound = 0;
                        if (p.Identity != null) p.Identity.CannotReady = false;
                    }
                }
            }
            // 코어 재검사 — "페이즈가 끝날 때까지" 효과는 플레이어 페이즈가 끝날 때 만료된다.
            // (전에는 라운드 끝까지 남아 로켓 부츠 비행이 빌런 페이즈 방어력까지 올렸다.)
            // 01039 로켓 부츠 비행 · 01070 선두 지휘 · 01092 헬리캐리어 할인 · 01068 비전 +2.
            Wave3EndOfPhaseFlame();   // 구간17 E3 영광의 불꽃(17015) 페이즈 끝 피해는 플레이어 페이즈 끝
            foreach (PlayerState fp in Players) { fp.AttackEventPlayedThisTurn = false; fp.ThwartEventPlayedThisTurn = false; } // 구간17 P9 이번 턴 플래그
            // 결정3 — 단계 한정 보정(W5FClearPhaseTemp·선두 지휘·비행·퀵실버 +1)은
            //   EndOfPlayerPhase 시작에서 이미 만료했다(ExpirePhaseLimitedModifiers).
            // 웨이브6 검수 D — 집단 돌격(32183)·구조 작전(32193)은 "이번 단계가 끝날 때까지"다.
            // 전에는 플래그를 지우는 곳이 없어 게임 끝까지 동료 결과 피해가 막혔다.
            W6PreventAllyConsequential = false;
            W6PreventAllyThwartConsequential = false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                p.HelicarrierBonus = 0;
                // 구간12 판단20 — 상황 파악(12033·56053) "이번 단계가 끝날 때까지"
                // 손패 +1도 여기서 만료된다. 위의 손패 버림·드로우(DrawToMaxHand)에는
                // 보너스가 적용된 뒤라, 단계 끝 드로우 혜택은 그대로 받는다.
                p.V192HandBonus = 0;
            }
            // v3.15.20 — 어벤져스 타워(03024 등) "이번 단계에 다음 [[어벤져]] 동료" 할인도
            //  단계가 끝나면 만료된다. (전에는 라운드 끝까지 남아 빌런 단계에도 유효했다.)
            //  2026-12-24 구간5 — 할인은 게임 전역이라 한 번만 지운다.
            AvengerAllyDiscount = 0;
            Wave1ClearBlankedThisPhase();   // 구간8 — 에디슨의 거대 로봇 본문 무효는 단계 끝까지
            W91EndOfPlayerPhase();   // v3.16.14 — 기자 회견(50029) 강제 반응
            W91EndOfPhase();         // v3.16.14 — 슬링샷(50013) 손 반환
            W95EndOfPhase();         // Wave 9 — 오코예 보정·표적 관측수 금지 만료
            W97EndOfPhase();         // Wave 9 — 급식소 할인 소멸
            W102EndOfPhase();        // Wave 10 — 리더 피해 불가 해제·지원 차단 제한 초기화
            W103EndOfPhase();        // Wave 10 — 리더 피해 불가 해제·공개반란 제한 초기화
            W104EndOfPhase();        // Wave 10 — 리더 피해 불가 해제
            W105EndOfPhase();        // Wave 10 — 자비스 회복 보정·무력화 방어 정리
            W111EndOfPhase();        // Wave 11 — 할인 만료·청각 보정 정리
            W112EndOfPhase();        // Wave 11 — 전기 충전 압살·추격 대상 플래그 정리(안전망)
            W113EndOfPhase();        // Wave 11 구간 C — 보데가 제한·활성화 보정 정리
            W114EndOfPhase();        // Wave 11 구간 D — 잠행 모드·헬캣·팀업 할인 해제
            W115EndOfPhase();        // Wave 11 구간 E — 맞서다 보정·단계당 1회 제한 초기화
            W117EndOfPhase();        // Wave 11 구간 G — 공격 추적·결과 피해 플래그 정리
            W94AfterPlayerPhase();   // v3.16.14 — 제모의 조종(50167b) 증거·고발
            Ui.Refresh();
            Ui.Pause(200);
        }

        /// <summary>
        /// RRG End of Player Phase 1단계 — 플레이어 순서대로 각 플레이어는 손패에서
        /// 원하는 만큼 버릴 수 있고(may discard any number), 손 크기(MaxHandSize)를
        /// 초과하면 초과분은 반드시 버린다. 버린 뒤 2단계에서 손 크기까지 뽑는다.
        /// 2026-12-16 — 전에는 초과분 강제 버림만 있어 원하는 카드를 갈아낼 수 없었다.
        /// 한 창에서 버릴 카드를 토글해 고르고 [버린다]로 확정한다. 아무것도 고르지 않으면
        /// 버튼이 [넘기기]가 된다. 초과 상태에서는 초과분만큼 골라야 확정할 수 있다.
        /// (손패 수 세기는 DrawToMaxHand와 같은 기준 — 노바 28007 월드마인드와의 연결은 제외.)
        /// </summary>
        public void DiscardDownToHandSize()
        {
            if (GameEnded || Hand.Count == 0) return;
            int guard = 0;
            while (!GameEnded && Hand.Count > 0 && guard++ < 50)
            {
                int counted = Hand.Count;
                counted -= Hand.Count(c => c.Def.Code == "28007");   // 웨이브5 재검사 — 소지자와 무관하게 손패 크기에 안 들어간다
                int max = MaxHandSize;
                int excess = counted - max;
                bool must = excess > 0;
                var p = new ChoicePrompt
                {
                    Title = must ? "손패 초과 버림" : "손패 버림",
                    // 선택 버림은 안내문 없이 제목·카드·버튼만. 초과일 때만 몇 장을
                    // 버려야 하는지 알려 준다(안 그러면 확정 버튼이 왜 안 눌리는지 모른다).
                    Message = must
                        ? $"손패가 손 크기({max}장)를 {excess}장 초과했습니다. 버릴 카드를 고르세요. (남은 초과 {excess}장)"
                        : "",
                    Cancelable = !must,
                    CancelLabel = "넘기기",
                    AllowMulti = true,          // 토글해 고르고 한 번에 버린다
                    ConfirmLabel = "버린다",    // 고른 카드가 있을 때
                    EmptyConfirmLabel = "넘기기", // 아무것도 고르지 않았을 때
                    MultiMinPick = must ? excess : 0,
                    HandCards = true,   // 손패 카드 모양 그대로(동료·기타 카드 크기 통일)
                    PlayerIndex = ActiveIndex
                };
                foreach (Card c in Hand.ToList())
                    p.Add(c.Name, c, c.Def.TypeName);
                int i = Choose(p);
                // 다중 선택이 기본, 단일 선택만 돌아오는 UI(테스트 스텁 등)는 그 한 장으로 본다.
                var picks = new List<int>();
                if (p.HasMultiPick) picks.AddRange(p.MultiPicked);
                else if (i >= 0) picks.Add(i);
                var drops = new List<Card>();
                foreach (int k in picks)
                {
                    if (k < 0 || k >= p.Options.Count) continue;
                    if (p.Options[k].Tag is Card drop && Hand.Contains(drop) && !drops.Contains(drop))
                        drops.Add(drop);
                }
                if (drops.Count == 0)
                {
                    if (!must) return;   // 넘기기 — 안 버리기로 함
                    // 초과분만큼 골라야 확정되는 창이라 정상 경로에서는 올 수 없다.
                    // 무효 선택이 돌아오면 무한 루프를 막기 위해 중단하고 로그만 남긴다.
                    Say("손패 초과 버림: 버릴 카드를 고르지 않아 중단합니다.");
                    return;
                }
                foreach (Card drop in drops)
                    DiscardFromHand(drop, must ? "손패 초과" : "손패 버림");
                if (!must) return;   // 선택 버림은 한 창에서 끝난다(다시 묻지 않는다)
            }
            if (Hand.Count > MaxHandSize) Say("손패 초과 버림: 반복 상한에 걸려 일부가 남았습니다.");
        }

        public void RunVillainPhase()
        {
            // Wave 11 구간 D — 끝까지 추적하기(61020): 다음 빌런 단계를 건너뛴다(라운드 정리만 수행).
            if (W114VillainPhaseStart()) { Phase = Phase.Villain; StageLabel = "플레이어 단계"; EndOfVillainPhase(); return; }
            if (IsWreckingCrew) { RunWreckingCrewVillainPhase(); return; }
            if (IsTowerDefense) { RunTowerDefenseVillainPhase(); return; }
            Phase = Phase.Villain;
            W71NoConsequentialPlayers.Clear();   // v3.16 — 임무 계획은 단계가 끝날 때까지
            // v3.15.16 — 페이즈가 바뀌었으니 플레이어 페이즈 해결 기록을 비운다
            //   ("이번 페이즈" 조회는 어차피 현재 페이즈만 보므로 메모리 정리다).
            ResolveLedger.PrunePhaseEntries();
            // v2.9 — 미스터 나이프(17026)의 '이번 빌런 페이즈 1회' 플래그를 비운다.
            foreach (PlayerState p in PlayersInPlayerOrder()) p.MisterKnifeTreacherySurgedThisPhase = false;
            // v2.7 — 갤럭시 시나리오의 빌런 페이즈 시작 효과(네뷸라의 함선·박물관 함선).
            GmwVillainPhaseStart();
            if (GameEnded) return;
            Wave3VillainPhaseStart();   // v2.8 자매의 경쟁(18025)
            SmVillainPhaseStart();      // v3.3 재생 연구·리저드·탈선
            V311VillainPhaseStart();    // v3.11 맹렬한 화염(16026)
            W5FVillainPhaseStart();     // v3.4 거미 토템 사냥 · 공중 정전기
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p)) SmCdSuitPhaseStart();   // v3.3 충격 흡수 슈트(기본)
            }
            W97VillainPhaseBegin();     // Wave 9 — 적의 사격 유도(53011) 반응 · 급식소 할인 초기화
            W113VillainPhaseBegin();    // Wave 11 구간 C — 대중의 지지(60163a) 뒤집기
            W113HitListVillainPhase();  // Wave 11 — 암살 명단(60199) 빌런 단계 시작 강제 반응
            W83VillainPhaseBegin();     // v3.16.10 — 역병(45083) 본문 무효 해제
            W82VillainPhaseBegin();     // v3.16.9 — 림보(45032) 반응
            // v3.16.10 — 아포칼립스의 네 기사: 활성 카운터가 놓인 빌런만 행동한다.
            if (IsFourHorsemen && W83ActiveHorseman != null) Villain = W83ActiveHorseman;
            if (GameEnded) return;
            HoodVillainPhaseBegin();    // v3.1 억제되지 않은 야망(24011)
            // v2.0 Phase 2 — 빌런 페이즈는 공유 단계다. 선 플레이어 기준으로 시작한다(3.4).
            if (PlayerCount > 1 && !Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))].Defeated)
                ActiveIndex = FirstPlayerIndex;
            Say($"── 빌런 페이즈 (라운드 {Round}) ──");
            // v1.9.10 — 플레이어 단계 → 빌런 단계 전환: 화면 가운데 '단계전환!' 을 약 1초.
            PhaseTransitionBanner();
            // v1.8.9 — 단계 전환 배너(TODO-14): 적군 턴! → 위험 단계 → 빌런 단계 → 조우 단계 → 플레이어 턴!
            // 각 배너는 0.5초 보여 주고 진행한다(테스트 StubUi.Pause 는 즉시 통과).
            PhaseBanner("적군 턴!", true);

            // 1) 메인 음모에 위협
            PhaseBanner("위험 단계");
            StageLabel = "위험 증가 단계";
            SayStage(StageLabel);
            int esc = CurrentEscalation;
            // v2.0 Phase 2 — 에스컬레이션은 플레이어 수를 곱한다(3.7 H6). 가속은 그대로(비례 없음).
            // v2.0 P5 — 시간대 분리 중에는 시간대마다 1인 스케일로 돈다(각 시간대에 플레이어 1명).
            int escBase = esc;
            bool kangSplit = KangTimeSplit;
            esc = CurrentEscalationTotal;   // 구간4 — 02018b '+X'는 고정 총량
            int accel = AccelTotal();   // v3.8.3 — 플레이 영역 전체의 가속 아이콘(+ v3.3 진짜 가속 / v3.5 보라·무력 통치)
            int amount = VillainPhaseStepOneAmount();
            Say($"1) 메인 음모에 위협 {amount}" + (accel > 0 ? $" (위험 증가 {esc} + 가속 {accel})" : $" (위험 증가 {esc})"));
            if (PlayerCount > 1 && !kangSplit && esc != escBase) Say($"   — 위험 증가 {escBase} × 플레이어 {PlayerCount}");
            // v3.3 — 베놈 고블린: 메인 음모 각각이 자기 가속만큼 위협을 쌓는다(뉴욕의 하늘).
            if (IsVenomGoblin)
            {
                SmVenomGoblinAccelStep();
                if (GameEnded) return;
            }
            else if (kangSplit)
            {
                Say("   — 시간대마다 자기 음모에 위협");
                // 구간11 재검수 C — 가속 아이콘은 시간대마다 다르므로 양을 시간대별로 다시 계산한다.
                KangPlaceThreatPerZone(() => VillainPhaseStepOneAmount(), "빌런 페이즈");
            }
            else if (IsW113ProtectionScenario && W113ProtectionSchemes.Count > 0)
            {
                // 구간62 E14 — 보호비 갈취: 에스컬레이션(인원 곱 없음)과 가속 토큰이
                // 각 메인 음모마다 적용된다(룰북 Separate Main Schemes).
                int perScheme = escBase + accel;
                Say($"   — 보호비 갈취: 각 메인 음모에 위협 {perScheme} (위험 증가 {escBase} + 가속 {accel})");
                foreach (Card s in W113ProtectionSchemes.ToList())
                {
                    if (GameEnded) break;
                    PlaceThreat(s, perScheme, "빌런 페이즈");
                }
            }
            else PlaceThreat(MainScheme, amount, "빌런 페이즈");
            // v3.12.1 — 1단계 위협이 방지되었는지 기억한다(NORAD 2B 강제 반응 판정).
            StepOneThreatPlaced = IsVenomGoblin || kangSplit || LastPlacedThreatAmount > 0;
            if (GameEnded) return;
            // 울트론 2B — 1단계에서 위협을 놓은 뒤: 위협 2 또는 드론 (2인은 각자 고른다 — DuoVillainPhaseStepOne)
            // v3.12.1 — 재정: 1단계 위협이 방지되어 실제로 놓이지 않았다면 이 강제 반응은 발동하지 않는다.
            if (Scenario != null && Scenario.Setup == "ultron" && MainScheme != null && MainScheme.Def.Code == "01138b"
                && PlayerCount <= 1 && LastPlacedThreatAmount > 0)
            {
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = "NORAD 공격 (2B)",
                    Message = "강제 반응: 이곳에 위협 2를 놓거나, 덱 맨 위 카드를 뒷면 드론으로 놓습니다.",
                    PreviewCode = "01138b",
                    Cancelable = false      // v1.8.5 — 반드시 하나를 골라야 한다
                };
                p.Add("이 음모에 위협 2를 놓는다");
                p.Add("덱 맨 위 카드를 뒷면 드론으로 놓는다");
                if (Choose(p) == 0) PlaceThreat(MainScheme, 2, "NORAD 공격 (2B)");
                else PutDroneIntoPlay("NORAD 공격 (2B)");
                if (GameEnded) return;
            }
            // v1.9.0 — 레드 스컬의 부상: 지연/실험 카운터 · 부가 음모 공개 · 태스크마스터 강제 반응
            Wave2AfterVillainPhaseStepOne();
            // v3.10 — 세이버투스 1B: 빌런 페이즈 1단계를 해결한 뒤 로버트 켈리에게 피해.
            W6AfterVillainPhaseStepOne();
            W72AfterVillainPhaseStepOne();   // v3.16.1 — 노크 카운터 · 걷잡을 수 없는 힘
            W83AfterVillainPhaseStepOne();   // v3.16.10 — 우누스 1B · 엔 사바 누르 권능 카운터
            W102AfterVillainPhaseStep1();   // Wave 10 — 대중의 분노(56122b)
            W103AfterVillainPhaseStep1();   // Wave 10 — 탈옥 작전(56202b)
            W104AfterVillainPhaseStep1();   // Wave 10 — 비전 질량 형태·비밀 신원 보호(57044b)
            if (GameEnded) return;
            if (GameEnded) return;
            // v2.7 — 바둔 함선의 '충전'(빌런 페이즈 1단계 뒤).
            GmwAfterVillainPhaseStepOne();
            if (GameEnded) return;
            // v2.0 Phase 3 — "각 플레이어" 강제 반응(04096 히어로 사냥 · 04112 졸라 · 07001 탈옥 · 01138b).
            DuoVillainPhaseStepOne();
            HoodAfterVillainPhaseStepOne();   // v3.1 범죄 국가(3B) 강제 반응
            if (GameEnded) return;
            Ui.Pause(260);

            // 2) 적 활성화 — 원작 RRG Villain Phase 2단계: 선 플레이어부터 각 플레이어가
            //    a. 빌런 활성화 → b. 자기와 교전 중인 하수인 활성화를 해결한다.
            //    (전에는 빌런 전원 → 하수인 전원 순서라 1P 하수인이 2P 빌런 공격보다 늦게 나왔다.)
            //    · 하수인 순서는 원작상 그 플레이어가 고르나, 선택 UI가 없어 기존 Minions 순서 유지.
            PhaseBanner("빌런 단계");
            StageLabel = "빌런 단계";
            SayStage(StageLabel);
            var activatedMinions = new HashSet<Card>();
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                // v2.0.1 — 부스트 카드를 뽑기 **전에** 그 플레이어의 매트로 화면을 옮긴다(2인).
                // (전에는 부스트 공개 → 방어 창에서야 화면이 넘어가, 부스트가 남의 매트 위에서 열렸다.)
                if (PlayerCount > 1) Ui.FocusPlayer(p.Index);
                using (As(p))
                {
                    // 활성화 단위로 부스트 상태를 비운다 — 앞 사람의 부스트가 다음 방어 창으로 새지 않게.
                    if (PlayerCount > 1) ClearBoostState();
                    W93InVillainPhaseStep2 = true;   // v3.16.14 — 시티즌 V 활성화 난입은 2단계에서만
                    VillainActivation();
                    W93InVillainPhaseStep2 = false;
                    // 웨이브8 검수 A — 아포칼립스의 네 기사 활성 카운터 이동(메인 음모 1B)은
                    //   공격/암약 뒤 훅(W83AfterVillainAttack·W83AfterVillainSchemeHook)이 맡는다.
                    //   카드 효과로 활성화한 경우에도 같은 훅을 타므로 여기서 또 옮기지 않는다.
                }
                if (GameEnded) break;
                // b) 이 플레이어와 교전 중인 하수인 — 빌런 활성화 중에 새로 교전한 하수인도 포함한다
                //    (RRG MINION: 활성화 도중 교전한 하수인도 활성화한다).
                if (p.Defeated) continue;
                ActivateEngagedMinionsFor(p, activatedMinions);
            }
            if (GameEnded) return;
            Ui.Pause(220);

            // 안전망: 교전 상대가 탈락했거나 지정되지 않아 위 루프에서 돌지 않은 하수인,
            //   또는 이미 차례가 지난 플레이어와 뒤늦게 교전한 하수인은 여기서 활성화한다.
            ActivateRemainingMinions(activatedMinions);
            if (GameEnded) return;

            // 3) 조우 카드 — v2.0 Phase 2 / v3.8.4 원작 RRG: 기본 1장씩 + 수렁 1개마다 선 플레이어부터 한 명에게 1장
            PhaseBanner("조우 단계");
            StageLabel = "조우 단계";
            SayStage(StageLabel);
            W66WheelStoppedInterrupt();   // v3.15 장르의 수레바퀴(멈춤) 강제 난입
            if (GameEnded) return;
            DealEncounterCards();
            if (GameEnded) return;

            // 4) 정리
            StageLabel = "플레이어 단계";
            PhaseBanner("플레이어 턴!");
            EndOfVillainPhase();
        }

        /// <summary>
        /// 빌런 페이즈 2단계 b — 이 플레이어와 교전 중인 하수인을 차례로 활성화한다.
        /// 대상 목록을 미리 고정하지 않고 매번 다시 찾으므로, 빌런 부스트나 악당(Villainous)
        /// 하수인의 부스트 ★능력으로 활성화 도중 새로 교전 상태가 된 하수인도
        /// 이 플레이어의 차례 안에서 활성화한다(RRG MINION).
        /// <paramref name="activated"/>에 활성화 전에 기록해, 이미 활성화한 하수인은
        /// 교전 상대가 바뀌어도 다시 활성화하지 않는다.
        /// </summary>
        public void ActivateEngagedMinionsFor(PlayerState p, HashSet<Card> activated)
        {
            while (!GameEnded && !p.Defeated)
            {
                Card next = Minions.FirstOrDefault(m => m.EngagedWith == p
                    && !activated.Contains(m)
                    && !W93IsSupportMinion(m));   // v3.16.14 — 지원대 하수인은 활성화하지 않는다
                if (next == null) break;
                activated.Add(next);
                if (PlayerCount > 1) Ui.FocusPlayer(p.Index);
                using (As(p)) MinionActivation(next, basicActivation: true);
            }
        }

        /// <summary>
        /// 아직 활성화하지 않은 하수인을 교전 플레이어 기준으로 활성화한다.
        /// 활성화 도중 새로 교전 상태가 된 하수인(악당 하수인의 부스트 등)도
        /// 목록을 다시 찾아 같은 단계에서 활성화한다.
        /// 렉킹 크루·타워 디펜스처럼 빌런 전원 뒤에 하수인을 도는 전용 루프도 이걸 쓴다.
        /// </summary>
        public void ActivateRemainingMinions(HashSet<Card> activated)
        {
            while (!GameEnded)
            {
                Card next = Minions.FirstOrDefault(m => !activated.Contains(m)
                    && !W93IsSupportMinion(m));   // v3.16.14 — 지원대 하수인은 활성화하지 않는다
                if (next == null) break;
                activated.Add(next);
                PlayerState owner = next.EngagedWith ?? Players[0];
                if (owner.Defeated) continue;
                if (PlayerCount > 1) Ui.FocusPlayer(owner.Index);   // v2.0.1 — 하수인 활성화도 그 플레이어 매트에서
                using (As(owner)) MinionActivation(next, basicActivation: true);
            }
        }

        /// <summary>
        /// v2.0 Phase 2 — 조우 카드 배분·공개(3.5).
        /// 1인은 예전과 같은 경로(한 장씩 뽑아 바로 공개)를 탄다.
        /// 2인은 선 플레이어부터 플레이어 순서로 기본 1장씩 받은 뒤, 수렁 아이콘 1개마다
        /// 플레이어 한 명에게 1장씩 더 받고(순환), 받은 순서대로 공개·해결한다.
        ///
        /// v3.8.4 — 원작 RRG 1.8 로 수정:
        ///   "for each hazard icon on cards in play, deal one player one additional card
        ///    (not one card per player). Additional cards are dealt in player order."
        ///   · 예) 2인 · 수렁 1 → 선 플레이어 2장, 두 번째 플레이어 1장
        ///   · 예) 2인 · 수렁 2 → 둘 다 2장 / 수렁 3 → 선 플레이어 3장, 두 번째 2장
        ///   (v3.8.3 까지는 수렁 수만큼 **모든 플레이어에게 각자** 더 줬다.)
        /// </summary>
        /// <summary>봇 전 조합(2026-12-26) — 배분됐지만 아직 공개 안 된 조우 카드 보관소.
        /// 공개 도중 게임이 끝나면 지역 목록에만 있던 나머지가 어느 구역에도 남지 않았다.</summary>
        public readonly List<Card> DealtEncounterCards = new List<Card>();

        public void DealEncounterCards()
        {
            // 공개 멘트 세션 — 기존 뒷면 + 기본 + 수렁을 전체 장수로 잡고,
            // 쇄도로 늘어나는 장수는 NoteFacedownEncounterGiven이 더한다.
            BeginEncounterRevealSession();
            try { DealEncounterCardsInner(); }
            finally { EndEncounterRevealSession(); }
        }

        private void DealEncounterCardsInner()
        {
            // v2.8 — 스타로드가 앞에 받아 둔 뒷면 조우 카드를 먼저 공개한다.
            Wave3RevealFacedownEncounters();
            if (GameEnded) return;
            int hazard = HazardTotal();   // 플레이 영역 전체의 수렁 아이콘 합계(+ 27144 그림자 속에 숨어 / 29029 무력 통치)
            if (PlayerCount <= 1)
            {
                int per = 1 + hazard;
                // 기존 뒷면 공개 도중에 수렁 수가 바뀌었으면 전체 장수를 실제 몫에 맞춘다.
                SyncEncounterRevealShare(Active, per);
                // v3.16.14 — 정보(50051): 나눠진 조우 카드와 덱 맨 위를 보고 교환할 수 있어
                //  먼저 뒷면으로 배분한 뒤 공개한다.
                bool w91Info = Players.Any(pl => pl != null && !pl.Defeated &&
                    pl.Play.Any(c => c.Def != null && c.Def.Code == "50051" && !IsTextBlanked(c)));
                var w91Dealt = new List<Card>();
                if (w91Info)
                {
                    int startIdx = Active.FacedownEncounters.Count;
                    for (int i = 0; i < per; i++)
                    {
                        Card dc = TopEncounter();
                        if (dc == null) break;
                        Active.FacedownEncounters.Add(dc);
                    }
                    int dealtCount = Active.FacedownEncounters.Count - startIdx;
                    W91AfterEncounterDealt(Active);
                    // 덱 맨 위와 교환한 카드도 배분분이다 — 위치(개수)로 회수한다.
                    w91Dealt = Active.FacedownEncounters.Skip(startIdx).Take(dealtCount).ToList();
                    foreach (Card dc in w91Dealt) Active.FacedownEncounters.Remove(dc);
                    // 구간63 E13 — 배분 직후 로비 반응(교체분 반영).
                    for (int di = 0; di < w91Dealt.Count; di++)
                    {
                        Active.FacedownEncounters.Add(w91Dealt[di]);
                        Card result = W113OfferRobbieResponse(Active, w91Dealt[di]);
                        if (result != null) Active.FacedownEncounters.Remove(result);
                        w91Dealt[di] = result;
                    }
                    w91Dealt = w91Dealt.Where(c => c != null).ToList();
                    DealtEncounterCards.AddRange(w91Dealt);
                }
                for (int i = 0; i < per && !GameEnded; i++)
                {
                    // Wave 9 — 공중 정찰(53009) 난입: 정찰 카운터로 조우 카드 수령 방지.
                    if (W97OfferReconPrevent(Active))
                    {
                        AdjustEncounterRevealPlanned(Active, -1);
                        if (w91Info && i < w91Dealt.Count) { DealtEncounterCards.Remove(w91Dealt[i]); EncounterDeck.Insert(0, w91Dealt[i]); }
                        continue;
                    }
                    // 공개 멘트 사유 — 첫 장은 기본, 나머지는 수렁 때문에 추가된 카드다.
                    SetPendingRevealReason(i == 0 ? "" : "수렁");
                    if (w91Info && i < w91Dealt.Count)
                    {
                        DealtEncounterCards.Remove(w91Dealt[i]);
                        RevealDealtEncounterCard(w91Dealt[i], i == 0 ? "조우 카드" : "추가 조우 카드(수렁)", Active);
                    }
                    else if (W113RobbieAvailable())
                    {
                        // 구간63 E13 — 공개 직전 뒷면으로 나눠 로비 반응 창을 연다.
                        Card dc = TopEncounter();
                        if (dc == null) { NoticeNoEncounterDeck(); break; }
                        Active.FacedownEncounters.Add(dc);
                        Card result = W113OfferRobbieResponse(Active, dc);
                        // 봇 전 조합(2026-12-26) — 로비 반응 도중 게임이 끝나면
                        // 카드는 뒷면 조우 목록에 그대로 남긴다(빼서 공개를 시도하면
                        // RevealDealtEncounterCard 가 종료 상태라 카드를 놓칠 수 있다).
                        if (result != null && !GameEnded)
                        {
                            Active.FacedownEncounters.Remove(result);
                            RevealDealtEncounterCard(result, i == 0 ? "조우 카드" : "추가 조우 카드(수렁)", Active);
                        }
                    }
                    else
                        RevealEncounterCard(i == 0 ? "조우 카드" : "추가 조우 카드(수렁)");
                }
                // v3.15.13 — RRG 1.8 Surge: 공개 도중에 서지로 뒷면으로 받은 카드가 있으면,
                // 기본 조우 카드를 다 공개한 뒤 받은 순서대로 공개한다.
                RevealQueuedFacedownEncounters();
                return;
            }

            // ① 장수 — 기본 1장은 모두, 수렁 1개마다 선 플레이어부터 한 명씩(순환)
            List<PlayerState> order = LivingPlayersFromFirst();
            if (order.Count == 0) return;
            var counts = new Dictionary<PlayerState, int>();
            // 구간11 재검수 C — 분리 중 수렁 몫은 시간대별로 나눈다(HazardShares).
            var hazardShares = HazardShares(order);
            foreach (PlayerState p in order) counts[p] = 1 + hazardShares[p];
            foreach (PlayerState p in order) SyncEncounterRevealShare(p, counts[p]);

            // ② 배분 — 플레이어 순서로 각자 받은 장수만큼
            var dealt = new List<KeyValuePair<PlayerState, Card>>();
            var dealtReasons = new Dictionary<Card, string>();   // 공개 멘트 사유(기본/수렁)
            foreach (PlayerState p in order)
            {
                for (int i = 0; i < counts[p]; i++)
                {
                    // Wave 9 — 공중 정찰(53009) 난입: 정찰 카운터로 조우 카드 수령 방지.
                    if (W97OfferReconPrevent(p)) { AdjustEncounterRevealPlanned(p, -1); continue; }
                    Card c = TopEncounter();
                    if (c == null)
                    {
                        AdjustEncounterRevealPlanned(p, -(counts[p] - i));
                        NoticeNoEncounterDeck();
                        break;
                    }
                    dealt.Add(new KeyValuePair<PlayerState, Card>(p, c));
                    dealtReasons[c] = i == 0 ? "" : "수렁";
                }
            }
            // v3.16.14 — 정보(50051): 공개 전에 나눠진 카드와 덱 맨 위를 보고 교환한다.
            if (Players.Any(pl => pl != null && !pl.Defeated &&
                    pl.Play.Any(c => c.Def != null && c.Def.Code == "50051" && !IsTextBlanked(c))))
            {
                var startIdx = new Dictionary<PlayerState, int>();
                foreach (PlayerState p in order) startIdx[p] = p.FacedownEncounters.Count;
                foreach (KeyValuePair<PlayerState, Card> kv in dealt) kv.Key.FacedownEncounters.Add(kv.Value);
                W91AfterEncounterDealt(null);
                var rebuilt = new List<KeyValuePair<PlayerState, Card>>();
                foreach (PlayerState p in order)
                {
                    // 덱 맨 위와 교환한 카드도 배분분이다 — 위치(개수)로 회수한다.
                    int take = dealt.Count(kv => kv.Key == p);
                    foreach (Card c in p.FacedownEncounters.Skip(startIdx[p]).Take(take).ToList())
                    {
                        rebuilt.Add(new KeyValuePair<PlayerState, Card>(p, c));
                        p.FacedownEncounters.Remove(c);
                    }
                }
                // 교환으로 카드가 바뀌어도 사유(기본/수렁)는 배분 위치를 따라간다.
                var reasonQueues = new Dictionary<PlayerState, Queue<string>>();
                foreach (KeyValuePair<PlayerState, Card> kv in dealt)
                {
                    if (!reasonQueues.ContainsKey(kv.Key)) reasonQueues[kv.Key] = new Queue<string>();
                    string r;
                    reasonQueues[kv.Key].Enqueue(dealtReasons.TryGetValue(kv.Value, out r) ? r : "");
                }
                dealtReasons.Clear();
                foreach (KeyValuePair<PlayerState, Card> kv in rebuilt)
                    dealtReasons[kv.Value] = reasonQueues[kv.Key].Count > 0 ? reasonQueues[kv.Key].Dequeue() : "";
                dealt = rebuilt;
            }

            // 구간63 E13 — 배분 직후, 공개 전에 로비 로버트슨 반응을 제시한다.
            if (W113RobbieAvailable())
            {
                var robbieDealt = new List<KeyValuePair<PlayerState, Card>>();
                foreach (KeyValuePair<PlayerState, Card> kv in dealt)
                {
                    kv.Key.FacedownEncounters.Add(kv.Value);
                    Card result = W113OfferRobbieResponse(kv.Key, kv.Value);
                    if (result != null)
                    {
                        kv.Key.FacedownEncounters.Remove(result);
                        robbieDealt.Add(new KeyValuePair<PlayerState, Card>(kv.Key, result));
                        if (result != kv.Value && dealtReasons.TryGetValue(kv.Value, out string rr))
                            dealtReasons[result] = rr;
                    }
                    else AdjustEncounterRevealPlanned(kv.Key, -1);
                }
                dealt = robbieDealt;
            }
            foreach (KeyValuePair<PlayerState, Card> kv in dealt) DealtEncounterCards.Add(kv.Value);
            // ③ 공개·해결 — 플레이어 순서로, 그 플레이어가 받은 카드를 받은 순서대로
            foreach (PlayerState p in order)
            {
                if (GameEnded) break;
                if (p.Defeated) continue;
                int have = dealt.Count(kv => kv.Key == p);
                if (have <= 0) continue;
                int nth = 0;
                foreach (KeyValuePair<PlayerState, Card> kv in dealt)
                {
                    if (kv.Key != p || GameEnded) continue;
                    nth++;
                    // 공개 멘트 사유 — 배분 때 기록한 기본/수렁 구분을 쓴다.
                    string dealtReason;
                    if (!dealtReasons.TryGetValue(kv.Value, out dealtReason)) dealtReason = nth == 1 ? "" : "수렁";
                    SetPendingRevealReason(dealtReason);
                    DealtEncounterCards.Remove(kv.Value);
                    RevealDealtEncounterCard(kv.Value, dealtReason == "수렁" ? "추가 조우 카드(수렁)" : "조우 카드", p);
                }
                // v3.15.14 — RRG 1.8: 서지로 이 플레이어에게 뒷면으로 들어온 카드는
                // 다음 플레이어로 넘어가기 전에 이 플레이어 차례 안에서 공개한다
                // (REVEAL: 각 플레이어가 자기 뒷면 카드를 받은 순서대로 전부 공개).
                // 연쇄 서지도 같은 플레이어 차례 안에서 처리된다.
                RevealFacedownEncountersForPlayer(p);
            }
            // v3.15.14 — 플레이어별 공개가 끝난 뒤 남은 뒷면 카드가 있으면 안전망으로 공개한다.
            // 정상 시에는 위 per-player drain이 이미 모두 비웠으므로 아무 일도 하지 않는다.
            RevealQueuedFacedownEncounters();
        }

        /// <summary>
        /// v3.15.14 — 한 플레이어의 뒷면 조우 카드 줄을 완전히 비울 때까지 한 장씩 공개한다.
        /// 공개 중 Surge로 같은 플레이어에게 들어온 카드도 그 플레이어 차례 안에서 바로
        /// 다음에 공개된다. (RRG 1.8 REVEAL: 각 플레이어가 자기 뒷면 카드를 받은 순서대로 전부 공개.)
        /// 한 플레이어당 50장 상한이 있다(Wave3RevealFacedownEncounters와 같은 이유).
        /// 상한에 걸린 나머지는 큐에 남아 RevealQueuedFacedownEncounters() 안전망이
        /// 이어서 공개하거나 다음 빌런 페이즈 시작 시 공개한다.
        /// </summary>
        private void RevealFacedownEncountersForPlayer(PlayerState p)
        {
            if (p == null) return;
            int shown = 0;
            while (!GameEnded && !p.Defeated && p.FacedownEncounters.Count > 0 && shown < 50)
            {
                // v3.15.16 — When Revealed는 동시 타이밍 3단계(RRG p.5): 뒷면 줄의 공개를
                //   공용 큐에 담아 받은 순서대로(FIFO) 해결한다. 공개 중 Surge로 같은 플레이어에게
                //   들어온 카드는 줄(live list)에 붙으므로 다음 바퀴에서 큐에 담겨 같은 차례
                //   안에서 이어진다 — 일괄 스냅샷으로 담으면 연쇄 서지가 다음 차례로 밀린다.
                Card c = p.FacedownEncounters[0];
                p.FacedownEncounters.RemoveAt(0);
                Card captured = c;
                var queue = new TriggerQueue();
                queue.Enqueue(TriggeredAbility.WhenRevealed("뒷면 조우 카드", "조우 카드 공개",
                    () => { RevealDealtEncounterCard(captured, "뒷면 조우 카드", p); return true; }));
                ResolveTriggerQueue(queue);
                shown++;
            }
        }

        /// <summary>
        /// v3.15.13 — RRG 1.8: 빌런 페이즈 4단계(조우 카드 공개)는 뒷면 조우 카드가
        /// 모두 해결될 때까지 끝나지 않는다. 서지 등으로 공개 도중에 뒷면으로 받은 카드가
        /// 있으면 받은 순서대로 공개한다. 시작 시점에 있던 뒷면 카드는 위
        /// Wave3RevealFacedownEncounters()가 이미 처리했으므로, 여기서는 그 뒤에 새로
        /// 들어온 카드만 남는다. 연쇄 서지도 처리하되, 안전 상한(50회)을 넘기면 나머지는
        /// 다음 빌런 페이즈 시작 시 Wave3RevealFacedownEncounters()가 공개한다.
        /// (Wave3RevealFacedownEncounters를 재사용하므로, 공개 라벨·플레이어별 처리·
        ///  탈락 플레이어 처리는 기존 뒷면 카드 공개와 같다.)
        /// </summary>
        private void RevealQueuedFacedownEncounters()
        {
            for (int guard = 0; guard < 50 && !GameEnded; guard++)
            {
                bool any = false;
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (!p.Defeated && p.FacedownEncounters.Count > 0) { any = true; break; }
                }
                if (!any) return;
                Wave3RevealFacedownEncounters();
            }
            Say("뒷면 조우 카드가 너무 많아 나머지는 다음 빌런 페이즈에 공개합니다.");
        }

        /// <summary>
        /// v1.8.9 — 단계 전환 배너. 배너를 띄우고 0.5초 뒤 다음 단계로 넘어간다.
        /// (테스트 UI 의 Pause 는 아무 것도 하지 않으므로 단위 테스트는 그대로 빠르게 돈다.)
        /// </summary>
        private void PhaseBanner(string text, bool big = false)
        {
            Ui.Animate(big ? AnimKind.BigBanner : AnimKind.Banner, null, text);
            Ui.Sound(SoundKind.Phase);
            Ui.Refresh();
            Ui.Pause(500);
        }

        /// <summary>
        /// v1.9.10 — 단계(플레이어 ↔ 빌런)가 넘어갈 때 화면 가운데에 '단계전환!' 을 약 1초 크게 띄운다.
        /// (테스트 UI 의 Pause 는 아무 것도 하지 않으므로 단위 테스트는 그대로 빠르게 돈다.)
        /// </summary>
        private void PhaseTransitionBanner()
        {
            Ui.Animate(AnimKind.PhaseChange, null, "단계전환!");
            Ui.Sound(SoundKind.Phase);
            Ui.Refresh();
            Ui.Pause(1000);
        }

        /// <summary>클로는 공격할 때 부스트 카드를 1장 더 받는다.</summary>
        private int ExtraBoostCards()
        {
            if (Villain == null) return 0;
            return Villain.Def.Code == "01113" || Villain.Def.Code == "01114" || Villain.Def.Code == "01115" ? 1 : 0;
        }

        /// <summary>부스트 카드 중 '이번 활성화에 부스트 N장 추가'를 주는 카드가 있으면 그만큼 더 뽑는다.</summary>
        /// <summary>
        /// 결정(2026-12-26) — 이번 활성화에 부스트 카드를 새로 주는 것이 전부 금지됐는가.
        /// "Do not give … a boost card"(단수) 문구도 기본 1장만이 아니라 추가분까지
        /// 전부 금지로 통일한다(하이드라 제트 병사의 "any boost cards"와 동일).
        /// 이미 주어진 뒷면 부스트의 공개는 이전 결정대로 그대로 일어난다 —
        /// 금지는 새로 주는 단계만 막는다.
        /// </summary>
        public bool BoostGiveForbidden;

        private int ExtraBoostCount(Card boost)   // 웨이브6 검수 C — 빌런 조건부 추가 부스트(32132~32135) 판정 때문에 인스턴스 메서드
        {
            if (BoostGiveForbidden) return 0;   // 결정(2026-12-26) — ★추가 부스트도 전부 금지
            if (boost == null || boost.Def == null) return 0;
            if (BoostAbilityCanceled(boost)) return 0;   // 구간10 — 취소된 카드의 ★추가 부스트도 없다
            switch (boost.Def.Code)
            {
                case "01164":   // 타이타니아의 분노
                case "02035":   // 위협 (v3.15.6 — "이번 활성화" 부스트 +1장)
                case "04131":   // v3.15.7 하이드라 엑소 병사 — "부스트 카드 1장을 더 준다"
                case "16116":   // v3.15.11 "너는 고발당했다!" — 이번 활성화 부스트 +1장
                case "16138":   // v3.15.11 해적 사령관
                case "16139":   // v3.15.11 해적 졸개
                case "16184":   // v3.15.11 추격 중
                case "16185":   // v3.15.11 방심한 사이
                case "11040":   // 아포크리푸스 (v3.5)
                case "11041":   // 데스헌트 9000 (v3.5)
                case "11042":   // 라스턴 경 (v3.5)
                case "11044":   // 와일드런 (v3.5)
                case "21127":   // v3.15.12 에보니 모(하수인 부스트) — 부스트 1장 추가
                case "21176":   // v3.15.12 책략가 — 부스트 1장 추가
                // 구간23 P3 결정 — "빌런에게 이번 활성화 부스트 1장 추가"는 지금 활성화 중인
                // 적(악당 하수인 포함)에게 붙는다. DrawBoostCards가 그 적의 활성화에 더 뽑는다.
                case "24050":   // v3.15.12 어두운 거래 — 부스트 1장 추가
                case "24052":   // v3.15.12 압도적인 힘
                case "24032":   // v3.15.12 결판내기
                case "27090":   // 교묘한 신기루 — 미스테리오에게 부스트 1장 추가
                case "27107":   // 무력 돌격 방벽 — 빌런에게 부스트 1장 추가
                case "40080":   // 웨이브7 검수 B — 숨어! ★: 이번 활성화 부스트 1장 추가
                case "40202":   // 웨이브7 검수 — 압박 ★: 이번 활성화 동안 빌런에게 부스트 1장 추가
                case "45164":   // 웨이브8 검수 — 아포칼립스의 요원 ★: 추가 부스트 1장
                case "45165":   // 웨이브8 검수 — 세계적 위기 ★: 추가 부스트 1장
                case "50122":   // v3.16.14 — 사이오닉 강화 ★: 추가 부스트 1장
                case "56163":   // 구간57 E4 — 임페리우스 렉스! ★: 이번 활성화 부스트 1장 추가
                    // 구간23 P3 — 위 카드들은 무조건 1장 추가다. 전에는 아래 51042의
                    // 선택형 처리로 흘러가 극한의 위험 창이 뜨고 거절하면 추가가 없었다.
                    return 1;
                case "51042": return W95ExtremeRiskBoost();   // Wave 9 — 극한의 위험 ★: 선택 추가 부스트 + 드로우
                case "60074": case "60120": return W112ExtraBoostCount(boost);   // Wave 11 — 모든 것이 무기다·핸드의 감시자 ★ 추가 부스트
                case "57025":   // 구간58 E1 — 모방 ★: 이번 활성화 부스트 1장 추가
                case "50147":   // v3.16.14 — 고체 음파 ★: 추가 부스트 1장
                    return 1;
                case "53032":   // Wave 9 — 서펜트 병사 ★: 추가 부스트 1장
                    return 1;
                case "50140":   // v3.16.14 — 하늘의 지배자 ★: 활성화한 적이 비행이면 추가 부스트
                    return BoostActivatingEnemy != null && HasTrait(BoostActivatingEnemy, "Aerial") ? 1 : 0;
                case "50145":   // v3.16.14 — 단단한 음파 속박 ★: 이미 기절이면 추가 부스트
                    return Identity != null && Identity.Stunned ? 1 : 0;
                // 웨이브6 검수 C — 땅울림·꿈쩍도 않아·방화광·펄쩍 뛸 만큼 화났다(32132~32135) ★:
                //   빌런이 해당 형제단일 때만 이번 활성화에 부스트 카드 1장 추가.
                case "32132": return Villain != null && Villain.Def.Ko == "아발란체" ? 1 : 0;
                case "32133": return Villain != null && Villain.Def.Ko == "블롭" ? 1 : 0;
                case "32134": return Villain != null && Villain.Def.Ko == "파이로" ? 1 : 0;
                case "32135": return Villain != null && Villain.Def.Ko == "토드" ? 1 : 0;
                case "11043":   // 터미네이트릭스 — 2장 (v3.5)
                case "27141":   // 웨이브5 재검사 C — 원격 조종 항법 ★: 부스트 카드 2장 추가
                    return 2;
                default: return 0;
            }
        }

        /// <summary>
        /// 부스트 카드들을 활성화 뒤 목적지로 보낸다. 원칙은 조우 버린 더미이며,
        /// 효과로 이미 다른 구역에 실제로 놓인 카드(플레이 영역·조우 덱·플레이어
        /// 덱/버린 더미·뒷면 조우 등)만 그대로 둔다. ResolveBoostEffects 의 정리와
        /// ClearBoostState·다음 DrawBoostCards 같은 우회 경로가 이 판정을 공유한다 —
        /// 목록만 비우면 부스트 카드가 어느 구역에도 남지 않아 증발한다(봇 검수).
        /// </summary>
        private void DiscardBoostCards(IEnumerable<Card> cards)
        {
            if (cards == null) return;
            foreach (Card boost in cards.Where(c => c != null).Distinct().ToList())
            {
                if (boost.Zone == Zone.Removed) continue;   // 게임에서 제거된 카드는 되살리지 않는다
                // Zone=Play 표식만으로 건너뛰면, 플레이에 놓였다가 같은 활성화
                // 도중에 목록에서 빠진 카드(격파·버리기 등)가 어느 구역에도
                // 남지 않아 증발한다. 실제로 어느 구역 목록에 있을 때만 둔다.
                if (boost.Zone == Zone.Play && IsCardInAnyZone(boost)) continue;
                // Zone 값만으로 판단하면 안 된다. 코스믹 존재 이벤트(21042 등)는
                // 조우 덱에 섞일 때 Zone=EncounterDeck 가 찍힌 채 부스트로 뽑혀 오므로,
                // 실제로 조우 덱 목록에 돌아가 있는 경우에만 건너뛴다.
                if (boost.Zone == Zone.EncounterDeck && EncounterDeck.Contains(boost)) continue;
                // 데자뷰 공개로 플레이어 덱에 섞였거나 뒷면 조우 카드로 받은 경우도
                // 그대로 둔다 — 단, 실제로 그 목록에 들어 있을 때만(낡은 Zone 표식만
                // 남은 카드는 조우 버린 더미로 보내 증발을 막는다).
                if (boost.Zone == Zone.Deck && Players.Any(p => p.Deck.Contains(boost))) continue;
                if (boost.Zone == Zone.Discard && Players.Any(p => p.Discard.Contains(boost))) continue;
                if (boost.Zone == Zone.SetAside &&
                    (SetAside.Contains(boost) || Players.Any(p => p.FacedownEncounters.Contains(boost))))
                    continue;
                // 미스테리오 [[환영]] 부스트는 단계에 따라 당신의 버린 더미/덱 아래/덱 위로 간다.
                // 구간26 A1 — 미스테리오의 활성화로 뽑힌 카드만(다른 활성화 정리는 조우 버린 더미).
                if (SmMysterioIllusionBoost(boost, "미스테리오")) continue;
                SmMysterioBoostCards.Remove(boost);   // 이미 다른 구역에 놓였거나 조우 버린 더미행 — 낡은 기록 제거
                // 승리 영역/수집품 표식만 남은 고아는 그 목록으로, 나머지는 조우 버린 더미로.
                RouteOrphanEncounterCard(boost);
            }
        }

        /// <summary>
        /// 부스트 상태를 비운다 — 부스트가 없는 활성화(하수인 공격 등) 앞에서 부른다(v1.8.4).
        /// 비우지 않으면 앞선 빌런 공격의 부스트 수치가 다음 방어 창으로 새어 나간다.
        /// 아직 정리되지 않은 부스트 카드(중첩 활성화로 쌓아 둔 바깥 카드 포함)는
        /// 목록만 비우지 않고 조우 버린 더미 등 목적지로 먼저 보낸다.
        /// </summary>
        public void ClearBoostState()
        {
            DiscardBoostCards(BoostCards.Concat(_boostStateStack.SelectMany(s => s.Cards)));
            BoostCards.Clear();
            BoostCard = null;
            BoostIcons = 0;
            BoostMathBase = 0;
            ClearBoostFocus();
            // v3.15.21 (결정 9) — 중첩 활성화용 부스트 상태 스택도 함께 비운다.
            _boostStateStack.Clear();
            _boostFramesResolved.Clear();
            _boostResolutionPending = false;
            BoostGiveForbidden = false;   // 결정(2026-12-26) — 부스트 전부 금지도 활성화와 함께 거둔다
            ClearBoostCancelState();   // 구간22 재검수 E6/P1 — 취소 상태도 활성화와 함께 거둔다
            // 구간5B — 지연 부스트는 여기서 비우지 않는다. 하수인 공격 진입부의
            // ClearBoostState가 바깥 빌런 공격의 아직 공개 전인 부스트를 지우면 안 된다.
            _attackBecameIndirect = false;
        }

        // ────────────────────────────────────────── 구간5B — 공격 부스트 지연 공개
        // RRG 공격 순서: 공격 개시(부스트 카드 뒷면으로 받음) → 방어자 선언 →
        // 부스트 공개·★ 해결 → 피해 계산. 전문 방어(03033) 등 "방어할 때" 결정은
        // 부스트 공개 전에 해야 하므로, 공격 부스트는 뽑는 대신 여기에 등록해 두고
        // 방어자 선언과 방어 보정 결정이 끝난 뒤(각 방어 분기에서) 공개한다.
        private readonly Stack<(Card Attacker, Func<int> Draw, List<Card> PreDealt, bool Forbidden)> _pendingAttackBoosts =
            new Stack<(Card, Func<int>, List<Card>, bool)>();
        /// <summary>다음 DrawBoostCards가 조우 덱 맨 위 대신 쓸, 개시 시점에 뒷면으로 나눠 둔 부스트 카드.</summary>
        private List<Card> _preDealtBoostCards;
        /// <summary>★부스트(27122)로 이번 공격이 간접 피해가 됐는가 — StrikeTarget 인터셉트에서 남은 피해만 배정한다.</summary>
        private bool _attackBecameIndirect;
        private int _indirectAttackAmount;
        /// <summary>2026-12-29 — 간접 피해를 주는 공격의 방어 흐름.
        /// 하수인(스타샤크 16137 · 화염방사기 24037 · 라피도 50099 · 신드르 55019 등), 빌런(샌드맨 I/II
        /// '모래 폭격'), 파이로(46025), 그리고 ★부스트 27122로 간접이 된 공격까지 —
        /// 방어 선언·부스트 공개·방어력 차감은 일반 적 공격(AttackPlayerCore)을 그대로 쓰고,
        /// StrikeTarget에서 남은 피해를 방어자/아이덴티티에게 직접 주지 않고 간접 피해로 배정한다
        /// (RRG Indirect Damage — 간접 피해는 활성화 4단계, 방어 기회 뒤에 해결된다).
        /// AttackPlayer 진입/종료에서 저장·복원하므로 이 공격 밖으로 새지 않는다.</summary>
        private bool _indirectAttackToAssign;
        private Card _indirectAttackAssigner;
        /// <summary>2026-12-26 — 부스트 결과창 표시 기준 override. 지연 부스트 등록 시점의
        /// 기본 공격력으로 표시하면, 방어 선언 전에 에너지 배리어 등으로 방지·감소된
        /// 피해가 결과창에 차감 전 숫자로 뜬다. 공개 시점의 실제 부스트 전 총량을 쓴다.</summary>
        private int? _boostMathBaseOverride;
        /// <summary>구간48 E2 — 공격자별 마지막으로 공개된 공격 부스트 아이콘 합(취소 차감 후).
        /// 직접 공격 경로는 부스트가 방어 해결 중 공개돼 지역 atk에 반영되지 않으므로,
        /// 엑소더스(49028) "총 공격력"처럼 공격 뒤 총량이 필요한 곳이 여기서 가져가 소비한다.</summary>
        private readonly Dictionary<Card, int> _lastRevealedAttackBoostIcons = new Dictionary<Card, int>();

        /// <summary>구간48 E2 — 이 공격자의 마지막 공개 부스트 아이콘 합을 가져가며 기록을 지운다.</summary>
        public int TakeLastRevealedAttackBoostIcons(Card attacker)
        {
            if (attacker == null) return 0;
            int icons = _lastRevealedAttackBoostIcons.TryGetValue(attacker, out int v) ? v : 0;
            _lastRevealedAttackBoostIcons.Remove(attacker);
            return icons;
        }

        public bool HasPendingAttackBoost => _pendingAttackBoosts.Count > 0;

        /// <summary>이 공격자에게 뒷면으로 주어진 지연 부스트 카드 장수.</summary>
        public int PendingAttackBoostCount(Card attacker) =>
            HasPendingAttackBoostFor(attacker) ? _pendingAttackBoosts.Peek().PreDealt.Count : 0;

        // 봇 전 조합(2026-12-26) — 카드 사용 취소 롤백이 지연 부스트 스택을
        // 되돌리지 않으면, 덱으로 복원된 카드가 지연 목록에도 남아 중복되거나
        // 목록에서만 사라져 유실된다. 스냅샷/복원을 제공한다.
        public List<(Card Attacker, Func<int> Draw, List<Card> PreDealt, bool Forbidden)>
            SnapshotPendingAttackBoosts() =>
            _pendingAttackBoosts.Reverse()
                .Select(e => (e.Attacker, e.Draw, new List<Card>(e.PreDealt), e.Forbidden)).ToList();

        public void RestorePendingAttackBoosts(
            List<(Card Attacker, Func<int> Draw, List<Card> PreDealt, bool Forbidden)> snap)
        {
            _pendingAttackBoosts.Clear();
            if (snap == null) return;
            foreach (var e in snap)
                _pendingAttackBoosts.Push((e.Attacker, e.Draw, new List<Card>(e.PreDealt), e.Forbidden));
        }

        /// <summary>공격 부스트 뽑기를 방어자 선언 뒤로 미룬다. draw는 아이콘 합을 돌려준다.
        /// attacker를 함께 기록해 중첩 공격의 부스트와 섞이지 않게 한다.</summary>
        public void DeferAttackBoost(Card attacker, int count, Func<int> draw, bool boostForbidden = false)
        {
            if (draw == null) return;
            // 결정(2026-12-26) — 부스트 전부 금지면 개시 시점에 나눠 주는 장수도 0이다.
            if (boostForbidden) count = 0;
            // 같은 공격자의 낡은 지연분이 남아 있으면(취소 경로 누수) 새 공격 것으로 교체한다.
            if (_pendingAttackBoosts.Count > 0 && _pendingAttackBoosts.Peek().Attacker == attacker)
                DiscardPendingAttackBoost(attacker);
            // 부스트 카드는 공격 개시 시점에 뒷면으로 나눠 둔다 — 기관총(04064)처럼
            // 공격할 때 조우 덱 맨 위를 버리는 효과가 부스트 카드를 가로채지 않게 한다.
            var preDealt = new List<Card>();
            for (int i = 0; i < count; i++)
            {
                // 구간63 E5 — 대중의 지지(60163b): 뒷면 부스트를 받는 시점에 대체를 제시한다.
                if (!boostForbidden && attacker != null && W113TryPublicSupportReplace(attacker))
                {
                    W113PublicSupportReplaced[attacker] =
                        (W113PublicSupportReplaced.TryGetValue(attacker, out int done) ? done : 0) + 1;
                    continue;
                }
                Card c = TopEncounter();
                if (c == null) break;
                preDealt.Add(c);
            }
            // 근사 구조 개선 — 하늘 높이(53005)는 부스트 카드가 주어진 직후의 반응이라
            // 방어자 선언 뒤 공개 시점이 아니라 나눠 준 지금 제시한다.
            foreach (Card given in preDealt.ToList())
                W97OfferUpUpAway(BoostKind.Attack, given, preDealt, attacker);
            _pendingAttackBoosts.Push((attacker, draw, preDealt, boostForbidden));
        }

        /// <summary>구간38 E8 — 지연 공개 중인 공격에 부스트 카드 1장을 더 준다(하푼).
        /// 뒷면으로 나눠 둔 목록에 넣어 공개 창·취소·★ 해결을 정상으로 탄다.</summary>
        public bool GiveAdditionalPendingBoost(Card attacker)
        {
            if (!HasPendingAttackBoostFor(attacker)) return false;
            // 결정(2026-12-26) — 부스트 전부 금지 활성화에는 하푼 등 추가 지급도 없다.
            if (_pendingAttackBoosts.Peek().Forbidden) return false;
            // 구간63 E5 — 추가 지급도 대중의 지지 대체 대상이다.
            if (attacker != null && W113TryPublicSupportReplace(attacker))
            {
                W113PublicSupportReplaced[attacker] =
                    (W113PublicSupportReplaced.TryGetValue(attacker, out int done) ? done : 0) + 1;
                return true;
            }
            Card extra = TopEncounter();
            if (extra == null) return false;
            List<Card> preDealt = _pendingAttackBoosts.Peek().PreDealt;
            preDealt.Add(extra);
            Say($"부스트 카드 1장을 더 받습니다. (뒷면으로 {preDealt.Count}장)");
            // 정리 3단계 항목12 — 나중 추가 부스트(하푼 등)에도 하늘 높이(53005) 제시.
            // 아직 BoostCards가 아니라 지연 공개 목록에 있으므로 그 목록 안에서
            // 교환해, 방어자 선언 뒤 공개·아이콘 합산이 교체된 카드를 보게 한다.
            W97OfferUpUpAway(BoostKind.Attack, extra, preDealt, attacker);
            return true;
        }

        /// <summary>이 공격자의 지연 부스트가 맨 위에 있는가.</summary>
        public bool HasPendingAttackBoostFor(Card attacker)
        {
            return _pendingAttackBoosts.Count > 0 &&
                (_pendingAttackBoosts.Peek().Attacker == null || _pendingAttackBoosts.Peek().Attacker == attacker);
        }

        /// <summary>공격이 취소될 때(거미줄 포획·휘감는 촉수 등) 부스트를 뽑지 않고 버린다.
        /// 모킹버드(04004)는 공격 취소가 아니라 피해 방지라 여기 해당하지 않는다(2026-12-24 정정).</summary>
        public void DiscardPendingAttackBoost(Card attacker)
        {
            if (!HasPendingAttackBoostFor(attacker)) return;
            if (attacker != null) _lastRevealedAttackBoostIcons.Remove(attacker);   // 구간48 E2 — 취소된 공격의 낡은 기록 제거
            if (attacker != null) W113PublicSupportReplaced.Remove(attacker);   // 구간63 E5
            var entry = _pendingAttackBoosts.Pop();
            // 나눠 뒀던 부스트 카드는 공개하지 않고 조우 버린 더미로 보낸다.
            foreach (Card c in entry.PreDealt.ToList()) ToEncounterDiscard(c); // 봇 전 조합 — ToEncounterDiscard가 목록을 건드릴 수 있다
        }

        /// <summary>게임 종료 시 남은 지연 부스트를 전부 조우 버린 더미로 정리한다
        /// (봇 전 조합 2026-12-26 — 활성화 도중 패배하면 뒷면 부스트가 어느 구역에도
        /// 남지 않거나 크루 비활성 덱 저장본과 겹쳐 보였다).</summary>
        public void DiscardAllPendingAttackBoosts()
        {
            while (_pendingAttackBoosts.Count > 0)
            {
                var entry = _pendingAttackBoosts.Pop();
                foreach (Card c in entry.PreDealt.ToList()) ToEncounterDiscard(c);
            }
            if (_preDealtBoostCards != null)
            {
                foreach (Card c in _preDealtBoostCards.ToList()) ToEncounterDiscard(c);
                _preDealtBoostCards = null;
            }
        }

        /// <summary>
        /// 지연된 공격 부스트를 지금 공개한다 — 아이콘을 amount에 더하고, ★부스트를
        /// 피해 전에 해결하고, 부스트로 바뀐 빌런 공격력·압살을 반영한다.
        /// </summary>
        public void RevealPendingAttackBoost(ref int amount, ref bool overkill, Card src,
            bool allowIndirectConvert = true, int? mathBaseOverride = null)
        {
            if (!HasPendingAttackBoostFor(src)) return;
            // 큰 변경 — 부스트 공개가 시작되면 방어 소모 기록을 닫는다. ★ 해결 중
            // 결제·소모는 방어 결정이 아니라 되돌릴 대상이 아니다.
            DefenseCommitment revealEntry = _defenseCommitments.FirstOrDefault(e => e.Attacker == src)
                ?? (_defenseCommitments.Count > 0 ? _defenseCommitments.Peek() : null);
            if (revealEntry != null) revealEntry.Recording = false;
            var entry = _pendingAttackBoosts.Pop();
            Func<int> draw = entry.Draw;
            _preDealtBoostCards = entry.PreDealt;
            int atkBefore = src != null && src == Villain ? VillainAtk : 0;
            Card villainBefore = Villain;
            int icons;
            // 표시 기준은 공개 시점의 부스트 전 총량(amount)이다 — 방어 선언 전
            // 방지·감소(에너지 배리어·고도 우위 등)와 개시 뒤 공격 보정이 모두 반영된 값.
            _boostMathBaseOverride = Math.Max(0, mathBaseOverride ?? amount);
            try { icons = draw(); }
            finally { _preDealtBoostCards = null; _boostMathBaseOverride = null; }
            if (src != null) _lastRevealedAttackBoostIcons[src] = icons;   // 구간48 E2 — 총 공격력 계산용
            amount = Math.Max(0, amount + icons);
            // 구간35 E3 — 선제 공격(05014·38015)은 부스트 카드가 공개될 때의 난입이라
            //  공개 직후(★ 해결 전) 여기서 제시한다. 종전 피해 계산 줄 호출은 부스트가
            //  지연 공개라 BoostIcons=0이어서 절대 뜨지 않았다.
            if (icons > 0 && src != null && src.Def != null && src.Def.Kind == CardType.Villain)
                amount = ApplyPreemptiveStrike(amount);
            if (GmwBoostAttackKeyword(src, "16117", "16134", "27169")) overkill = true;
            if (EnemyAttackHasOverkill(src)) overkill = true;
            // 근사 구조 개선 — 소드맨(58022)은 부스트 카드가 뒤집힌 뒤의 히어로 반응이라
            // ★능력 해결 전에 제시한다. 방어 흐름이 무장한 경우에만(방어되지 않은 공격).
            if (W105SwordsmanWindowAttacker != null && W105SwordsmanWindowAttacker == src &&
                BoostCards.Count > 0)
            {
                W105SwordsmanWindowAttacker = null;
                W105SwordsmanDeclared = W105OfferSwordsmanDefender(src);
                if (W105SwordsmanDeclared != null)
                {
                    LastDefender = W105SwordsmanDeclared;
                    LastDefendingCharacter = W105SwordsmanDeclared;
                    LastAttackUndefended = false;
                }
            }
            // 부스트 ★능력을 공격 피해 전에 해결한다(방어자 선언 뒤 · 피해 계산 전).
            if (!BoostPreResolved) ResolveBoostEffectsPreDamage();
            if (IsRiskyBusiness && villainBefore != null && Villain != villainBefore &&
                IsNormanSide && src == villainBefore)
            {
                int delta = atkBefore - VillainAtk;
                if (delta != 0)
                {
                    amount = Math.Max(0, amount - delta);
                    Say($"노먼 오스본으로 뒤집혀 공격 피해를 다시 계산합니다. (공격 {amount})");
                }
            }
            else if (src != null && src == Villain && villainBefore == Villain && VillainAtk != atkBefore)
            {
                amount = Math.Max(0, amount + (VillainAtk - atkBefore));
                Say($"부스트 효과로 공격력이 바뀌어 공격 피해를 다시 계산합니다. (공격 {amount})");
            }
            if (EnemyAttackHasOverkill(src)) overkill = true;
            // 구간41 E4 — 공중 개입(42014) 예약 방지: 부스트·★까지 붙은 최종 공격 피해에서 막는다.
            int aerialPrevent = ConsumeAerialInterventionForCurrentAttack(src);
            if (aerialPrevent > 0 && amount > 0)
            {
                int realPrevent = Math.Min(aerialPrevent, amount);
                amount -= realPrevent;
                Say($"공중 개입: 피해 {realPrevent}점 방지 (남은 {amount})");
            }
            // 구간42 E2 — 긁힌 것도 아님(44017) 예약 방지: 부스트·★까지 붙은 최종 공격 피해에서 막는다.
            int barelyPrevent = ConsumeBarelyScratchForCurrentAttack(src);
            if (barelyPrevent > 0 && amount > 0)
            {
                int realPrevent = Math.Min(barelyPrevent, amount);
                amount -= realPrevent;
                Say($"긁힌 것도 아님: 피해 {realPrevent}점 방지 (남은 {amount})");
            }
            // 구간43 E1 — 마법 장벽(45040) 예약 방지: 부스트·★까지 붙은 최종 공격 피해에서 막는다.
            int barrierPrevent = ConsumeMagicBarrierForCurrentAttack(src);
            if (barrierPrevent > 0 && amount > 0)
            {
                int realPrevent = Math.Min(barrierPrevent, amount);
                amount -= realPrevent;
                Say($"마법 장벽: 피해 {realPrevent}점 방지 (남은 {amount})");
            }
            // 27122 ★부스트 — 이 공격은 간접 피해를 준다(방어 선언 뒤 공개라 여기서 전환).
            if (SmBoostIndirectAttack)
            {
                SmBoostIndirectAttack = false;
                if (allowIndirectConvert)
                {
                    _attackBecameIndirect = true;
                    _indirectAttackAmount = amount;
                    // 2026-12-29 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the
                    // indirect damage is dealt during step four of the enemy activation (after players have
                    // the opportunity to defend against the attack)." 부스트는 방어 선언·방어 보정 결정 뒤에
                    // 공개되므로 이미 선언된 방어(또는 방어 기회)는 그대로 유효하다 — 되돌리지 않는다.
                    // 기본 방어(DEF)·방지로 줄어든 뒤 남은 피해만 StrikeTarget 인터셉트가 간접 피해로 배정한다.
                    _indirectAttackToAssign = true;
                    _indirectAttackAssigner = src;
                    Say($"{(src != null ? src.Name : "적")}: 공격이 간접 피해 {amount}점을 줍니다. (심비오트 괴수 부스트)");
                }
            }
        }

        /// <summary>간접 공격 등 방어 선언이 없는 경로에서 지연 부스트를 공개해 아이콘 합을 받는다.
        /// preBoostTotal은 호출 쪽이 아이콘을 더할 부스트 전 총량 — 결과창 표시 기준으로 쓴다.</summary>
        public int RevealPendingAttackBoostAmount(Card src, int preBoostTotal)
        {
            int amount = 0;
            bool overkill = false;
            RevealPendingAttackBoost(ref amount, ref overkill, src, allowIndirectConvert: false,
                mathBaseOverride: preBoostTotal);
            return amount;
        }

        // ────────────────────────────────────────── 정리3 항목13 — 간접 전환 방어 되돌리기
        // 부스트는 방어자 선언·전문 방어(03033) 결정 뒤에 공개되므로, ★부스트
        // 27122가 공격을 간접 피해로 바꾸면 방어력 보정이 통째로 무의미해진다.
        // 방어 창 전에 뒷면 부스트를 엿봐 예고하는 방식은 숨은 정보를 누설하고
        // (취소·교환·추가 부스트로 예측도 빗나간다) 쓰지 않는다. 대신 방어 선택
        // 직전 상태를 장부에 적어 두고, 전환이 확정된 순간 이 공격에 소모된
        // 것만 되돌린다: 방어자 소진(선언 전 준비 상태였을 때만)과 전문 방어
        // 카드(비용 0이라 결제 되돌리기가 없다). 방어 선언에 딸린 반응 연쇄
        // (방어한 뒤 반응·형태 유전 등 이미 해결된 효과)는 되돌리지 않는다 —
        // 방어 선언 자체는 실제로 일어났고, 되돌리는 것은 간접 피해 앞에서
        // 아무 효과도 내지 못한 소모뿐이다. 필사의 방어·물러서지 않는다처럼
        // 부수 효과(준비·기절)가 따로 발동하는 카드는 소모가 헛되지 않아
        // 되돌리지 않는다.
        private sealed class DefenseCommitment
        {
            public Card Attacker;
            /// <summary>방어 선택 직전 아군 캐릭터들의 소진 상태.</summary>
            public Dictionary<Card, bool> ExhaustedBefore = new Dictionary<Card, bool>();
            /// <summary>이 공격의 방어 보정 창에서 쓴 전문 방어(소유자, 카드).</summary>
            public List<(PlayerState Owner, Card Card)> ExpertDefenses =
                new List<(PlayerState, Card)>();
            /// <summary>큰 변경 — 전문 방어 외 방어 보정·방어 모드 카드 소모의 복원 동작.
            /// 순수 방어 소모(소진·카운터·결제·카드 자체)만 기록하고, 부수 효과가
            /// 이미 해결된 카드(필사의 방어 준비·물러서지 않는다 기절·되받아치기
            /// 반격·펄서 실드 변신/준비)는 이중 이득이라 기록하지 않는다.</summary>
            public List<(string Label, Action Restore)> Restores =
                new List<(string, Action)>();
            /// <summary>방어 결정 구간에서만 소모를 기록한다(부스트 공개 시작 시 닫힘).</summary>
            public bool Recording = true;
            public bool RolledBack;
        }

        private readonly Stack<DefenseCommitment> _defenseCommitments =
            new Stack<DefenseCommitment>();

        /// <summary>방어 선택 직전에 장부를 연다. 중첩 공격은 각자 장부를 쌓는다.</summary>
        private DefenseCommitment BeginDefenseCommitment(Card attacker)
        {
            var entry = new DefenseCommitment { Attacker = attacker };
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                if (p.Identity != null) entry.ExhaustedBefore[p.Identity] = p.Identity.Exhausted;
                foreach (Card c in p.Play)
                    if (c != null && c.Def != null && c.Def.Kind == CardType.Ally)
                        entry.ExhaustedBefore[c] = c.Exhausted;
            }
            _defenseCommitments.Push(entry);
            return entry;
        }

        /// <summary>공격 코어가 끝나면 자기 장부만 거둔다(중첩 공격 장부는 남긴다).</summary>
        private void EndDefenseCommitment(DefenseCommitment entry)
        {
            if (entry == null || _defenseCommitments.Count == 0) return;
            if (_defenseCommitments.Peek() == entry) { _defenseCommitments.Pop(); return; }
            // 비정상 종료로 순서가 어긋난 경우에도 자기 장부만 빼낸다.
            var rest = _defenseCommitments.Where(e => e != entry).Reverse().ToList();
            _defenseCommitments.Clear();
            foreach (DefenseCommitment e in rest) _defenseCommitments.Push(e);
        }

        /// <summary>방어 보정 창에서 전문 방어를 쓰면 현재 공격 장부에 기록한다.</summary>
        internal void RecordExpertDefenseUse(Card card)
        {
            if (card == null || _defenseCommitments.Count == 0) return;
            _defenseCommitments.Peek().ExpertDefenses.Add((Active, card));
        }

        /// <summary>큰 변경 — 방어 보정·방어 모드 소모의 복원 동작을 현재 공격
        /// 장부에 기록한다. 기록 구간(방어 선택~부스트 공개 전)이 아니면 무시한다.</summary>
        internal void RecordDefenseRestore(string label, Action restore)
        {
            if (restore == null || _defenseCommitments.Count == 0) return;
            DefenseCommitment entry = _defenseCommitments.Peek();
            if (!entry.Recording || entry.RolledBack) return;
            entry.Restores.Add((label ?? "방어 소모", restore));
        }

        /// <summary>큰 변경 — 이 공격이 간접 전환으로 방어 소모가 되돌려졌는가.
        /// 뻔뻔한 방어 반격처럼 전환 뒤에 해결되는 부수 효과를 건너뛰는 데 쓴다.</summary>
        internal bool DefenseRollbackHappened(Card attacker)
        {
            DefenseCommitment entry = _defenseCommitments.FirstOrDefault(e => e.Attacker == attacker);
            return entry != null && entry.RolledBack;
        }

        // 큰 변경 — 방어 카드 결제 복원. 결제 헬퍼(PayThenDiscard·MtsPayAndDiscard·
        // V38PayAndDiscard·W6PayMix)는 평소 결제까지 기록하지 않고, 방어 소모
        // 호출처가 RecordDefensePaymentAs로 감싼 경우에만 결제 직전/직후 상태를
        // 비교해 역동작(결제 카드·플레이한 카드 손패 복귀, 생성기 소진 해제,
        // 카운터·피해 복원)을 장부에 남긴다. 한도 소모(LimitUsage)는 복원
        // 대상에서 빠지고, 일회성 할인 소모는 잔존 근사 29로
        // ConsumeOneShotDiscounts가 소모 전 스냅샷을 장부에 남겨 복원된다.
        private readonly List<string> _defensePaymentLabels = new List<string>();

        internal DefensePaymentLabelScope RecordDefensePaymentAs(string label)
        {
            _defensePaymentLabels.Add(label ?? "방어 카드");
            return new DefensePaymentLabelScope(this);
        }

        internal struct DefensePaymentLabelScope : IDisposable
        {
            private readonly Game _g;
            internal DefensePaymentLabelScope(Game g) { _g = g; }
            public void Dispose()
            {
                if (_g != null && _g._defensePaymentLabels.Count > 0)
                    _g._defensePaymentLabels.RemoveAt(_g._defensePaymentLabels.Count - 1);
            }
        }

        internal sealed class DefensePaymentSnapshot
        {
            public string Label;
            public Dictionary<PlayerState, HashSet<Card>> Hand = new Dictionary<PlayerState, HashSet<Card>>();
            public Dictionary<PlayerState, HashSet<Card>> Discard = new Dictionary<PlayerState, HashSet<Card>>();
            public Dictionary<PlayerState, HashSet<Card>> Play = new Dictionary<PlayerState, HashSet<Card>>();
            public Dictionary<Card, Card> AttachmentHost = new Dictionary<Card, Card>();
            public Dictionary<Card, (bool Exhausted, int Counters, int Damage)> State =
                new Dictionary<Card, (bool, int, int)>();
        }

        /// <summary>방어 결제 기록 구간이면 결제 직전 상태를 찍는다(아니면 null).</summary>
        internal DefensePaymentSnapshot BeginDefensePaymentSnapshot()
        {
            if (_defensePaymentLabels.Count == 0 || _defenseCommitments.Count == 0 ||
                !_defenseCommitments.Peek().Recording)
                return null;
            var snap = new DefensePaymentSnapshot
            {
                Label = _defensePaymentLabels[_defensePaymentLabels.Count - 1]
            };
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                snap.Hand[p] = new HashSet<Card>(p.Hand);
                snap.Discard[p] = new HashSet<Card>(p.Discard);
                snap.Play[p] = new HashSet<Card>(p.Play);
                var cards = new List<Card>();
                if (p.Identity != null) cards.Add(p.Identity);
                cards.AddRange(p.Play);
                foreach (Card c in cards.ToList())
                {
                    if (c == null) continue;
                    snap.State[c] = (c.Exhausted, c.Counters, c.Damage);
                    if (c.Attachments == null) continue;
                    foreach (Card a in c.Attachments)
                    {
                        if (a == null) continue;
                        snap.AttachmentHost[a] = c;
                        snap.State[a] = (a.Exhausted, a.Counters, a.Damage);
                    }
                }
            }
            return snap;
        }

        /// <summary>결제 직후 상태와 비교해 역동작을 장부에 기록한다.</summary>
        internal void EndDefensePaymentSnapshot(DefensePaymentSnapshot snap)
        {
            if (snap == null) return;
            var ops = new List<Action>();
            foreach (PlayerState p in Players)
            {
                if (p == null || !snap.Hand.ContainsKey(p)) continue;
                PlayerState owner = p;
                foreach (Card c in snap.Hand[p])
                {
                    if (c == null || owner.Hand.Contains(c)) continue;
                    Card card = c;
                    if (owner.Discard.Contains(card))
                        ops.Add(() =>
                        {
                            if (!owner.Discard.Remove(card)) return;
                            card.Zone = Zone.Hand;
                            EnterHand(owner, card, false);   // 잔존 근사 17 — 방어 결제 복원은 진입이 아니다
                        });
                }
                foreach (Card c in snap.Play[p])
                {
                    if (c == null || owner.Play.Contains(c)) continue;
                    Card card = c;
                    if (owner.Discard.Contains(card))
                        ops.Add(() =>
                        {
                            if (!owner.Discard.Remove(card)) return;
                            card.Zone = Zone.Play;
                            owner.Play.Add(card);
                        });
                }
            }
            foreach (KeyValuePair<Card, Card> kv in snap.AttachmentHost)
            {
                Card card = kv.Key, host = kv.Value;
                if (host.Attachments != null && host.Attachments.Contains(card)) continue;
                PlayerState owner = Players.FirstOrDefault(p => p != null && p.Discard.Contains(card));
                if (owner == null) continue;
                ops.Add(() =>
                {
                    if (!owner.Discard.Remove(card)) return;
                    card.Host = host;
                    card.Zone = Zone.Play;
                    if (host.Attachments != null && !host.Attachments.Contains(card))
                        host.Attachments.Add(card);
                });
            }
            foreach (KeyValuePair<Card, (bool Exhausted, int Counters, int Damage)> kv in snap.State)
            {
                Card card = kv.Key;
                (bool wasExhausted, int counters, int damage) = kv.Value;
                bool exhaustedNow = card.Exhausted, countersChanged = card.Counters < counters,
                     damageChanged = card.Damage > damage;
                if ((!wasExhausted && exhaustedNow) || countersChanged || damageChanged)
                    ops.Add(() =>
                    {
                        if (!wasExhausted) card.Exhausted = false;
                        if (card.Counters < counters) card.Counters = counters;
                        if (card.Damage > damage) card.Damage = damage;
                    });
            }
            if (ops.Count == 0) return;
            RecordDefenseRestore(snap.Label, () =>
            {
                foreach (Action op in ops) op();
            });
        }

        /// <summary>
        /// 간접 전환 확정 시 이 공격의 방어 소모를 되돌린다. 방어자는 선언 전
        /// 준비 상태였고 지금 소진돼 있을 때만 준비시키고(부스트 효과로 소진된
        /// 경우와 구분할 수 없어 방어자 본인만 대상으로 한다), 전문 방어는
        /// 버린 더미에 그대로 있을 때만 손으로 돌려준다. 방어자 기록도 지워
        /// 보복·방어한 뒤 라벨 반응이 간접 공격에 붙지 않게 한다.
        /// 2026-12-29 RRG 정정 — 27122 전환도 방어 선언을 유지하므로 이 메서드는 더 이상
        /// 호출하지 않는다(전환 뒤에는 DEF·방지로 줄고 남은 피해만 StrikeTarget이 간접으로 배정).
        /// </summary>
        private void RollbackDefenseCommitment(Card attacker)
        {
            DefenseCommitment entry = _defenseCommitments.FirstOrDefault(e => e.Attacker == attacker)
                ?? (_defenseCommitments.Count > 0 ? _defenseCommitments.Peek() : null);
            Card defender = LastDefendingCharacter ?? LastDefender;
            if (entry != null && !entry.RolledBack)
            {
                entry.RolledBack = true;
                if (defender != null && defender.Exhausted &&
                    entry.ExhaustedBefore.TryGetValue(defender, out bool wasExhausted) && !wasExhausted &&
                    Players.Any(p => p != null && (p.Identity == defender || p.Play.Contains(defender))))
                {
                    defender.Exhausted = false;
                    Say($"{defender.Name}: 간접 피해로 바뀌어 방어 소진이 되돌려집니다. (준비 상태)");
                }
                foreach ((PlayerState owner, Card card) in entry.ExpertDefenses)
                {
                    PlayerState holder = owner != null && owner.Discard.Contains(card) ? owner
                        : Players.FirstOrDefault(p => p != null && p.Discard.Contains(card));
                    if (holder == null) continue;
                    holder.Discard.Remove(card);
                    card.Zone = Zone.Hand;
                    EnterHand(holder, card, false);   // 잔존 근사 17 — 간접 전환 롤백은 진입이 아니다
                    Say($"전문 방어: 간접 피해로 바뀌어 손으로 돌아옵니다.");
                }
                entry.ExpertDefenses.Clear();
                // 큰 변경 — 전문 방어 외 방어 보정·방어 모드 소모 복원(기록 역순).
                for (int i = entry.Restores.Count - 1; i >= 0; i--)
                {
                    (string label, Action restore) = entry.Restores[i];
                    restore();
                    Say($"{label}: 간접 피해로 바뀌어 방어 소모가 복원됩니다.");
                }
                entry.Restores.Clear();
            }
            LastDefender = null;
            LastDefendingCharacter = null;
            LastAttackUndefended = true;
            _defenseLabelDefenders.Clear();
            Ui.Refresh();
        }

        /// <summary>
        /// StrikeTarget을 거치지 않고 끝나는 방어 분기(전량 방지·재집결 등)에서 간접 전환
        /// 표시를 정리하고 소모한다. 2026-12-29 — RRG: 방어·방지로 남은 피해가 0인 분기는
        /// assignAmount=0으로 불러 아무것도 배정하지 않는다(방어는 되돌리지 않는다).
        /// 재집결처럼 공격이 계속되는 분기만 남은 피해(assignAmount)를 간접으로 배정한다.
        /// 반환값은 ★부스트 27122 전환이 이 공격에 있었는가(구간16 준 피해 기록 생략 판정).
        /// </summary>
        private bool ConsumeIndirectConversion(string source, Card attacker, int assignAmount = 0)
        {
            bool converted = _attackBecameIndirect;
            bool indirectAttack = _indirectAttackToAssign && ReferenceEquals(attacker, _indirectAttackAssigner);
            if (!converted && !indirectAttack) return false;
            _attackBecameIndirect = false;
            _indirectAttackAmount = 0;
            if (indirectAttack)
            {
                _indirectAttackToAssign = false;
                _indirectAttackAssigner = null;
            }
            if (assignAmount > 0)
            {
                RecordGmwAttackStrike(null, 0);   // 구간16 — 간접 피해 배정은 단일 공격 피해가 아니다
                AssignIndirectAttackDamage(assignAmount, source, attacker);
            }
            Ui.Refresh();
            return converted;
        }

        // ────────────────────────────────────────── 중첩 활성화 부스트 상태 스택 (v3.15.21 결정 9)
        // 기다리고 있었어!(07014 등) ★부스트처럼 부스트 해결 중에 다른 빌런의 암약·공격
        // 활성화가 중첩되면, 안쪽 DrawBoostCards 가 바깥 활성화의 부스트 상태
        // (BoostCards·아이콘·사전 해결 기록·해결 장부 등)를 리셋해 버렸다. 그래서
        // DrawBoostCards 가 시작할 때 바깥 상태를 스택에 쌓아 두고, 안쪽 활성화의
        // ResolveBoostEffects 가 끝날 때 되돌린다.

        /// <summary>활성화 한 겹의 부스트 상태 스냅샷.</summary>
        private sealed class BoostStateSnapshot
        {
            public int Frame;
            public List<Card> Cards;
            public Card BoostCard;
            public int BoostIcons;
            public int BoostMathBase;
            public BoostKind LastBoostKind;
            public bool BoostPreResolved;
            public HashSet<Card> PreResolved;
            public HashSet<string> LedgerKeys;
            public Card Focus;
            public Card BoostActivatingEnemy;
            // 구간22 재검수 E6/P1 — 취소 상태는 게임/활성화 단위라 소유 플레이어가 없다.
            public bool CancelBoostAbility;
            public HashSet<Card> CanceledBoostCards;   // 구간10 — 카드별 부스트 취소 집합
            public Dictionary<Card, int> BoostIconsCanceledByCard;
            public Dictionary<Card, int> BoostStarIconBonus;
            public Card LastAttackDamagedCharacter;
            public List<Card> LastAttackDamagedCharacters;
            public bool LastAttackFromVillain;
            public bool MtsAllyDefeatedThisActivation;
            public bool BoostGiveForbidden;   // 결정(2026-12-26) — 바깥 활성화의 부스트 전부 금지
        }

        private readonly Stack<BoostStateSnapshot> _boostStateStack = new Stack<BoostStateSnapshot>();
        /// <summary>지금 부스트 상태를 소유한 활성화 프레임 번호.</summary>
        private int _boostFrame;
        private int _boostFrameSeq;
        /// <summary>뽑은 부스트가 아직 ResolveBoostEffects 로 정리되지 않았는가.</summary>
        private bool _boostResolutionPending;
        /// <summary>이미 ResolveBoostEffects 를 마친 프레임(같은 활성화의 재호출이 스택을 또 빼지 않게).</summary>
        private readonly HashSet<int> _boostFramesResolved = new HashSet<int>();

        /// <summary>바깥 활성화의 부스트가 미해결인 채 새 부스트를 뽑으면 바깥 상태를 쌓아 둔다.</summary>
        private void PushBoostStateIfNested()
        {
            if (!_boostResolutionPending) { _boostFrame = ++_boostFrameSeq; return; }
            _boostStateStack.Push(new BoostStateSnapshot
            {
                Frame = _boostFrame,
                Cards = new List<Card>(BoostCards),
                BoostCard = BoostCard,
                BoostIcons = BoostIcons,
                BoostMathBase = BoostMathBase,
                LastBoostKind = LastBoostKind,
                BoostPreResolved = BoostPreResolved,
                PreResolved = new HashSet<Card>(_boostPreResolved),
                LedgerKeys = new HashSet<string>(
                    _resolveLedger.Where(k => k.StartsWith("boost:", StringComparison.Ordinal))),
                Focus = _boostFocus,
                BoostActivatingEnemy = BoostActivatingEnemy,
                CancelBoostAbility = _cancelBoostAbilityAll,
                CanceledBoostCards = new HashSet<Card>(_canceledBoostCards),
                BoostIconsCanceledByCard = new Dictionary<Card, int>(_boostIconsCanceledByCard),
                BoostStarIconBonus = new Dictionary<Card, int>(_boostStarIconBonus),
                LastAttackDamagedCharacter = LastAttackDamagedCharacter,
                LastAttackDamagedCharacters = new List<Card>(LastAttackDamagedCharacters),
                LastAttackFromVillain = LastAttackFromVillain,
                MtsAllyDefeatedThisActivation = MtsAllyDefeatedThisActivation,
                BoostGiveForbidden = BoostGiveForbidden
            });
            _boostFrame = ++_boostFrameSeq;
        }

        /// <summary>안쪽 활성화의 부스트 해결이 끝나면 쌓아 둔 바깥 상태를 되돌린다.</summary>
        private void PopBoostStateIfNested(int frame)
        {
            if (_boostFramesResolved.Contains(frame)) return;
            _boostFramesResolved.Add(frame);
            if (_boostStateStack.Count == 0) { _boostResolutionPending = false; return; }
            BoostStateSnapshot s = _boostStateStack.Pop();
            _boostFrame = s.Frame;
            // 안쪽 활성화의 부스트가 해결 경로를 타지 않고 남았으면, 바깥 상태로
            // 되돌리기 전에 목적지로 보낸다(목록 교체만 하면 증발한다).
            DiscardBoostCards(BoostCards.Where(c => !s.Cards.Contains(c)));
            BoostCards.Clear();
            BoostCards.AddRange(s.Cards);
            BoostCard = s.BoostCard;
            BoostIcons = s.BoostIcons;
            BoostMathBase = s.BoostMathBase;
            LastBoostKind = s.LastBoostKind;
            BoostPreResolved = s.BoostPreResolved;
            _boostPreResolved.Clear();
            foreach (Card c in s.PreResolved) _boostPreResolved.Add(c);
            ClearResolveLedger("boost");
            foreach (string k in s.LedgerKeys) _resolveLedger.Add(k);
            _boostFocus = s.Focus;
            BoostActivatingEnemy = s.BoostActivatingEnemy;
            // 구간22 재검수 E6/P1 — 바깥 활성화의 취소 상태를 그대로 되돌린다(Active 무관).
            _cancelBoostAbilityAll = s.CancelBoostAbility;
            _canceledBoostCards.Clear();
            if (s.CanceledBoostCards != null)
                foreach (Card cb in s.CanceledBoostCards) _canceledBoostCards.Add(cb);
            _boostIconsCanceledByCard.Clear();
            if (s.BoostIconsCanceledByCard != null)
                foreach (var kv in s.BoostIconsCanceledByCard) _boostIconsCanceledByCard[kv.Key] = kv.Value;
            _boostStarIconBonus.Clear();
            if (s.BoostStarIconBonus != null)
                foreach (var kv in s.BoostStarIconBonus) _boostStarIconBonus[kv.Key] = kv.Value;
            LastAttackDamagedCharacter = s.LastAttackDamagedCharacter;
            LastAttackDamagedCharacters = s.LastAttackDamagedCharacters != null
                ? new List<Card>(s.LastAttackDamagedCharacters) : new List<Card>();
            LastAttackFromVillain = s.LastAttackFromVillain;
            MtsAllyDefeatedThisActivation = s.MtsAllyDefeatedThisActivation;
            BoostGiveForbidden = s.BoostGiveForbidden;
            _boostResolutionPending = true;
        }

        /// <summary>필드에 남긴 부스트 카드 표시를 닫는다(누수 방지).</summary>
        private void ClearBoostFocus()
        {
            if (_boostFocus == null) return;
            PopFocus(_boostFocus);
            _boostFocus = null;
        }

        /// <summary>구간16 근사 — ★부스트 공격 키워드는 그 부스트를 받은 활성화의 공격에만 붙는다.</summary>
        public bool GmwBoostAttackKeyword(Card attacker, params string[] codes)
        {
            if (LastBoostKind != BoostKind.Attack || attacker == null) return false;
            Card owner = BoostActivatingEnemy ?? Villain;
            if (owner != attacker) return false;
            return BoostCards.Any(b => b != null && b.Def != null && codes.Contains(b.Def.Code) && !BoostAbilityCanceled(b));
        }

        /// <summary>
        /// 구간22 재검수 P1 — 새로 공개된 부스트 카드 묶음마다 레이스·목표 확보·아이콘
        /// 취소 난입 창을 열고, 그 묶음의 ★추가 부스트로 뽑힌 카드에도 같은 창을 연다.
        /// 전에는 최초 묶음에만 창이 열려 ★로 추가된 카드와 베티 교체 카드는 취소할
        /// 기회가 없었고, 교체 카드가 추가 부스트 ★여도 더 뽑지 않았다.
        /// 인쇄 아이콘은 레이스·목표 확보로 취소되지 않는다(P1 결정 유지) — 창이
        /// 돌려주는 값은 아이콘 취소분(노스타·공중 곡예·무산!·위기일발)뿐이다.
        /// </summary>
        /// <param name="drawnExtra">추가로 뽑힌 카드들을 모아 돌려준다(운도 실력처럼
        /// 아이콘 합산 뒤에 부르는 경로가 그 인쇄 아이콘을 더할 때 쓴다).</param>
        /// <returns>이 묶음과 그 추가분에서 취소된 인쇄 아이콘 총수.</returns>
        public int OfferBoostRevealBatches(List<Card> firstBatch, BoostKind kind, List<Card> drawnExtra = null)
        {
            int canceled = 0;
            var batch = (firstBatch ?? new List<Card>())
                .Where(b => b != null && b.Def != null && BoostCards.Contains(b)).ToList();
            while (batch.Count > 0 && !GameEnded)
            {
                int printed = batch.Sum(c => Math.Max(0, c.Def.Boost));
                // 나이트크롤러 검수 — 노스타(48013)는 공격 중 부스트에만 난입한다(암약 부스트 제외).
                int north = kind == BoostKind.Attack ? W84OfferNorthstar(batch) : 0;
                int box = Math.Max(0, printed - north);
                int after = OfferWave1BBoostInterrupt(box, batch[0], kind == BoostKind.Scheme, batch);
                canceled += north + Math.Max(0, box - after);
                // 이 묶음의 ★추가 부스트(취소됐으면 ExtraBoostCount가 0)만큼 더 뽑고,
                // 새로 공개된 카드에도 같은 창을 연다.
                int wanted = batch.Where(b => BoostCards.Contains(b)).Sum(ExtraBoostCount);
                var next = new List<Card>();
                for (int i = 0; i < wanted; i++)
                {
                    // 구간63 E5 — ★추가 부스트 지급도 대중의 지지 대체 대상이다.
                    if (!BoostGiveForbidden && W113TryPublicSupportReplace(BoostActivatingEnemy ?? Villain))
                        continue;
                    Card extra = TopEncounter();
                    if (extra == null) break;
                    BoostCards.Add(extra);
                    // 정리 3단계 항목12 — ★추가 부스트도 뒷면으로 주어진 카드라
                    // 공개·취소 창 전에 하늘 높이(53005)를 제시한다. 교환되면
                    // 다음 묶음·호출부 목록도 교체된 카드를 본다.
                    extra = W97OfferUpUpAway(kind, extra, BoostCards, BoostActivatingEnemy);
                    next.Add(extra);
                    if (drawnExtra != null) drawnExtra.Add(extra);
                    Say($"{extra.Name} — 부스트 카드 1장을 추가로 공개합니다.");
                }
                batch = next;
            }
            return canceled;
        }

        /// <summary>부스트 카드를 뽑아 공개하고 아이콘 합을 돌려준다.</summary>
        /// <remarks>총 결과(=기본값+부스트 합)를 함께 보여 주기 위해 전부 뽑은 뒤 한 장씩 공개한다.</remarks>
        public int DrawBoostCards(int count, string label, BoostKind kind = BoostKind.Attack, int baseValue = 0, Card activatingEnemy = null, bool activation = true, bool boostForbidden = false)        {   // 구간51 E5 — 목숨을 건 승부는 활성화일 때만
            // 2026-12-26 — 지연 공개면 등록 시점 기본값 대신 공개 시점 총량으로 표시한다.
            // 중첩 DrawBoostCards가 가로채지 않게 첫 호출에서 소비한다.
            int displayBase = _boostMathBaseOverride ?? baseValue;
            _boostMathBaseOverride = null;
            BoostActivatingEnemy = activatingEnemy;   // 웨이브2 재검사 — ★부스트 "this enemy" 판정용
            // 구간62 E12 — 간접 공격처럼 AttackPlayer를 거치지 않는 활성화도
            // 부스트 뽑기 시점에 초과 피해 기록을 비운다(피해 적용 전이다).
            if (kind == BoostKind.Attack) W113BeginAttackExcessRecord();
            // v3.15.21 (결정 9) — 중첩 활성화면 바깥 부스트 상태를 스택에 쌓아 둔다.
            // 중첩이 아닌데 앞선 부스트가 정리되지 않고 남았으면, 목록만 비우지 않고
            // 조우 버린 더미 등 목적지로 먼저 보낸다(증발 방지).
            bool nestedBoost = _boostResolutionPending;
            // 구간41 E2 — 공중 민첩성(42004) 예약은 취소 상태 초기화 뒤에도 유지한다.
            bool ignoreBoost = kind == BoostKind.Attack && CurrentAttackIgnoresBoost(activatingEnemy ?? Villain);
            PushBoostStateIfNested();
            // 결정(2026-12-26) — 부스트 전부 금지: 새로 주는 장수는 0으로 강제하고,
            // ★추가 부스트·클로/목숨을 건 승부 추가분·베티 교체 지급도 이 플래그가 막는다.
            // 이미 주어진 뒷면 부스트 공개(아래 W5FTakeFacedownBoosts)는 그대로다.
            BoostGiveForbidden = boostForbidden;
            if (boostForbidden) count = 0;
            // 구간63 E5 — 개시 시점에 대중의 지지로 대체된 장수는 새로 뽑지 않는다.
            // 지연 공개가 아닌 직접 뽑기(암약 등)는 여기서 장수마다 대체를 제시한다.
            if (!boostForbidden)
            {
                Card boostEnemy = activatingEnemy ?? Villain;
                count = Math.Max(0, count - W113TakePublicSupportReplaced(boostEnemy));
                if (_preDealtBoostCards == null)
                    while (count > 0 && W113TryPublicSupportReplace(boostEnemy)) count--;
            }
            // 구간61 P6 — 레이디 불스아이(60072) 강제 난입: 부스트 카드를 해결할 때
            // 방어되지 않은 공격이면 추가 부스트 1장을 받는다. 이 지점은 방어자 선언
            // 뒤 지연 공개라 방어 여부가 확정돼 있고, 추가분도 취소 창·★·증폭·아이콘
            // 보정을 정상으로 탄다. 부스트 전부 금지면 추가분도 받지 않는다.
            if (!boostForbidden && kind == BoostKind.Attack && activatingEnemy != null &&
                activatingEnemy.Def != null && activatingEnemy.Def.Code == "60072" &&
                !IsTextBlanked(activatingEnemy) && LastAttackUndefended)
            {
                // 구간63 E5 — 이 추가분도 대중의 지지 대체 대상이다.
                if (W113TryPublicSupportReplace(activatingEnemy))
                    Say("레이디 불스아이: 추가 부스트가 대중의 지지로 대체됩니다.");
                else
                {
                    count += 1;
                    Say("레이디 불스아이: 방어되지 않은 공격이라 추가 부스트 카드 1장을 받습니다.");
                }
            }
            // 구간10 — 취소는 그 활성화의 그 카드에만 적용된다. 새 부스트를 뽑을 때
            // 전역 무시·카드별 취소 집합을 비운다(중첩이면 바깥 상태는 스냅샷이 복원한다).
            ClearBoostCancelState();   // 구간22 재검수 E6/P1 — 게임/활성화 단위 취소 상태 정리
            if (ignoreBoost) CancelBoostAbility = true;   // 구간41 E2
            if (!nestedBoost) DiscardBoostCards(BoostCards);
            _boostResolutionPending = true;
            BoostCards.Clear();
            LastBoostKind = kind;   // v3.15.11 — ★부스트가 '이번 활성화가 공격인가'를 판단하는 자리
            // v3.12.1 — 새 활성화: 부스트 ★능력의 피해 전 해결 상태를 초기화한다.
            BoostPreResolved = false;
            _boostPreResolved.Clear();
            // v3.15.16 — 해결 기록 장부(항목 4): 이번 활성화의 부스트 해결 기록도 비운다.
            ClearResolveLedger("boost");
            // v3.15.12 — 21109·21123·21149 판정용: 이번 활성화에서 격파된 아군 동료.
            MtsAllyDefeatedThisActivation = false;
            // v3.15.12 — 빌런 위에 쌓인 '뒷면 부스트 카드'를 이번 활성화의 부스트로 쓴다(C3).
            // 웨이브5 구간 C — 활성화하는 적 기준으로 일반화(솔루스 30037 하수인 뒷면 부스트 포함).
            // 하수인 활성화가 빌런의 뒷면 부스트를 가로채지 않는다. activatingEnemy가 없으면 빌런.
            // 결정1(2026-12-25) — count가 0인 부스트 금지 활성화에서도 이미 주어진
            //   뒷면 부스트는 여기서 공개된다. RRG v1.8: 금지는 공격 해결 1단계
            //   "Give boost card"(새로 주는 단계)만 막고, 3단계 "Flip boost cards"는
            //   그 적의 부스트 카드를 주어진 순서대로 뒤집는다. 활성화 밖에서 받은
            //   부스트는 그 적이 활성화할 때까지 뒷면으로 남아 있다(Boost 항목).
            W5FTakeFacedownBoosts(activatingEnemy ?? Villain, BoostCards);
            // v3.14.3 — 이번 활성화의 피해 대상 기록(06029 서리 거인 ★부스트)도 초기화한다.
            LastAttackDamagedCharacter = null;
            LastAttackDamagedCharacters.Clear();
            LastAttackFromVillain = false;
            ClearBoostFocus();
            for (int i = 0; i < count; i++)
            {
                // 구간5B — 개시 시점에 뒷면으로 나눠 둔 부스트 카드를 먼저 쓴다.
                Card boost = _preDealtBoostCards != null && _preDealtBoostCards.Count > 0
                    ? _preDealtBoostCards[0] : TopEncounter();
                if (_preDealtBoostCards != null && _preDealtBoostCards.Count > 0)
                    _preDealtBoostCards.RemoveAt(0);
                if (boost == null) break;
                BoostCards.Add(boost);
            }
            // 구간38 E8 — 개시 뒤 추가로 받은 부스트(하푼)도 나눠 둔 목록에 있어 함께 공개한다.
            // 결정(2026-12-26) — 전부 금지 활성화에서는 추가 지급 자체가 막혀 있어
            // (GiveAdditionalPendingBoost) 남는 카드가 없어야 하지만, 남아 있으면 주지 않고 버린다.
            if (_preDealtBoostCards != null)
                while (_preDealtBoostCards.Count > 0)
                {
                    Card extra = _preDealtBoostCards[0];
                    _preDealtBoostCards.RemoveAt(0);
                    if (boostForbidden) ToEncounterDiscard(extra);
                    else BoostCards.Add(extra);
                }
            W95DrawExtraBoostCards(count, kind, activatingEnemy, activation);   // Wave 9 — 클로·조이스틱·목숨을 건 승부
            // v3.15.12 — 뒷면 부스트 카드는 위에서 이미 더했다(뽑은 장수만큼 조우 덱에서 꺼냈다).
            BoostMathBase = displayBase;
            // Wave 9 — 하늘 높이(53005): 부스트 카드가 주어진 직후, 아이콘 계산 전에 교환 제시.
            // 정리 3단계 항목12 — 초기·추가(W95)·뒷면 부스트를 포함해 주어진 카드마다 제시하고
            // 교환 대상도 그 카드로 특정한다(종전에는 첫 장에만 제시·교환).
            foreach (Card given in BoostCards.ToList())
                W97OfferUpUpAway(kind, given, BoostCards, activatingEnemy);
            // v1.8.0 — 공중 곡예 · 목표 확보 · 무산! (부스트 아이콘/능력 취소)
            // 구간22 재검수 P1 — ★추가 부스트로 뽑힌 카드에도 묶음마다 창을 연다.
            int canceledBoost = ignoreBoost ? 0 : OfferBoostRevealBatches(BoostCards.ToList(), kind);   // 구간41 E2 — 전부 무시라 취소 창 생략
            if (canceledBoost > 0) Say($"부스트 아이콘 {canceledBoost}개를 취소합니다.");
            // Wave 11 중앙 검수 — 베티 브랜트(60154) 난입: 부스트 카드가 뒤집힌 뒤
            //   아이콘 합산·★ 해결 전에 취소하고 교체 카드를 받는다.
            // 구간22 재검수 P1 — 교체 카드에도 같은 창을 열고, 교체 카드가 추가
            //   부스트 ★면 그만큼 더 뽑아 그 카드들에도 창을 연다.
            // 결정(2026-12-26) — 전부 금지 활성화에서는 교체 카드 지급도 없다.
            Card bettyReplacement = ignoreBoost || boostForbidden ? null : W113OfferBettyBoost();   // 구간41 E2
            if (bettyReplacement != null)
            {
                int bettyCanceled = OfferBoostRevealBatches(new List<Card> { bettyReplacement }, kind);
                if (bettyCanceled > 0)
                {
                    canceledBoost += bettyCanceled;
                    Say($"부스트 아이콘 {bettyCanceled}개를 취소합니다.");
                }
            }
            // 2026-12-30 — 순차 누적 공개 표시용: ★부스트로 이번 활성화의 공격력·암약력이 오른 몫(카드별).
            //  게임 계산에는 쓰지 않고 공개 창의 식(그 카드 공개 시점)에만 쓴다.
            var boostStarPower = new Dictionary<Card, (int Atk, int Sch)>();
            // v3.13.3 — 태스크마스터(08026) ★부스트: "이번 활성화 동안 빌런은 당신이 조종하는
            //  업그레이드 1장당 암약력 +1, 공격력 +1." 부스트는 피해/위협 계산 전에 공개되므로
            //  여기서 바로 이번 활성화 보정을 걸어 둔다(계산 뒤 ResolveBoostEffects 로는 늦다).
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || b.Def.Code != "08026" || _boostPreResolved.Contains(b)) continue;
                int ups = UpgradesControlledBy(Active);
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);   // v3.15.16 — 뽑을 때 해결한 ★도 장부에 기록한다
                if (BoostAbilityCanceled(b))   // 목표 확보(08024)가 이 카드의 부스트 능력을 취소했다
                {
                    Say("태스크마스터(부스트): 부스트 능력이 취소되어 보정이 없습니다.");
                    continue;
                }
                VillainTempAtkBonus += ups;
                VillainTempSchBonus += ups;
                boostStarPower[b] = (ups, ups);
                Say($"태스크마스터(부스트): 이번 활성화 동안 빌런의 암약력·공격력 +{ups} (업그레이드 {ups}장)");
            }
            // 웨이브7 검수 C — 시니스터 병사(40145) ★부스트: 초능력 장착마다 이번 활성화 암약/공격 +1.
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || b.Def.Code != "40145" || _boostPreResolved.Contains(b)) continue;
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);
                if (BoostAbilityCanceled(b)) continue;
                int n = W72SuperpowerCount;
                VillainTempAtkBonus += n;
                VillainTempSchBonus += n;
                boostStarPower[b] = (n, n);
                Say($"시니스터 병사(부스트): 초능력 장착 {n}장 — 이번 활성화 동안 미스터 시니스터 암약·공격 +{n}");
            }
            // v3.15.7 — 광폭 돌연변이(04116) ★부스트: "실험 카운터 1개를 놓습니다. 메인 음모의 실험 카운터
            //  1개당 이번 활성화에 졸라가 암약 +1과 공격 +1을 받습니다." — 값 계산(공격 피해·암약 위협)이
            //  끝난 뒤에는 늦으므로 태스크마스터 ★부스트(08026)와 같은 자리에서 적용한다.
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || b.Def.Code != "04116" || _boostPreResolved.Contains(b)) continue;
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);   // v3.15.16 — 뽑을 때 해결한 ★도 장부에 기록한다
                // 웨이브2 재검사 — 부스트 능력이 취소됐으면(목표 확보 등) 카운터·보정도 없다(08026과 동일).
                if (BoostAbilityCanceled(b))
                {
                    Say("광폭 돌연변이(부스트): 부스트 능력이 취소되어 효과가 없습니다.");
                    continue;
                }
                if (MainScheme != null) MainScheme.Counters++;
                int tests = MainScheme != null ? MainScheme.Counters : 0;
                VillainTempAtkBonus += tests;
                VillainTempSchBonus += tests;
                boostStarPower[b] = (tests, tests);
                Say($"광폭 돌연변이(부스트): 실험 카운터 +1 (총 {tests}) → 이번 활성화에 졸라 공격·암약 +{tests}");
            }
            // v3.15.17 — 21106/21107 ★부스트(타워 디펜스): "이번 활성화에 다른 빌런의 암약·공격을
            //  이 빌런의 값에 더한다." — 값 계산(공격 피해·암약 위협)이 끝난 뒤 ResolveBoostEffects로
            //  해결하면 늦다(공격 피해는 AttackPlayer 전에 이미 계산되고, 암약 위협도 마찬가지다).
            //  태스크마스터 ★부스트(08026)·광폭 돌연변이(04116)와 같은 자리에서 미리 적용하고,
            //  ResolveBoostEffects는 _boostPreResolved/장부 검사로 이 카드를 건너뛰어 중복을 막는다.
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || (b.Def.Code != "21106" && b.Def.Code != "21107") || _boostPreResolved.Contains(b)) continue;
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);   // v3.15.16 — 뽑을 때 해결한 ★도 장부에 기록한다
                // 웨이브4 재검사 — 부스트 능력이 취소됐으면 보정도 없고, 다른 빌런의 값은
                //   장착물 보정(프록시마의 창 +1·직접 공격 +2 등)까지 포함한 실제 값이다.
                if (BoostAbilityCanceled(b))
                {
                    Say($"{b.Name}(부스트): 부스트 능력이 취소되어 보정이 없습니다.");
                    continue;
                }
                if (!IsTowerDefense || Villain == null || CrewVillains.Count < 2) continue;
                int atk = 0, sch = 0;
                foreach (Card v in CrewVillains)
                {
                    if (v == null || v == Villain || v.Def == null) continue;
                    atk += Math.Max(0, CrewAtk(v) + v.TempAtk);
                    sch += Math.Max(0, CrewSch(v));
                }
                if (atk == 0 && sch == 0) continue;
                VillainTempAtkBonus += atk;
                VillainTempSchBonus += sch;
                boostStarPower[b] = (atk, sch);
                Say($"{b.Name}(부스트): 이번 활성화에 다른 빌런의 암약 +{sch} · 공격 +{atk}");
            }

            // 신비한 연결(07015) ★부스트: 레커의 부가 음모에 위협 2를 놓지 않으면 이번 활성화 공격력 +3.
            // 공격 활성화에서만 의미가 있고, 값 계산 전에 골라야 하므로 여기서 묻는다.
            int mysticalIcons = 0;
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || b.Def.Code != "07015" || _boostPreResolved.Contains(b)) continue;
                _boostPreResolved.Add(b);
                TryMarkResolved("boost:" + b.Uid);
                if (kind != BoostKind.Attack) continue;
                if (BoostAbilityCanceled(b)) continue;   // 구간10 — 이 카드의 ★능력이 취소됐으면 선택도 없다
                int wrecker = CrewVillains.FindIndex(v => v.Def.Set == "wrecker");
                var mp = new ChoicePrompt
                {
                    Title = "신비한 연결 (부스트)",
                    Message = "레커의 부가 음모에 위협 2를 놓지 않으면 이번 활성화 동안 레커가 공격력 +3을 얻습니다.",
                    PreviewCode = "07015",
                    Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
                };
                mp.Add("레커의 부가 음모에 위협 2를 놓는다");
                mp.Add("레커 공격력 +3");
                if (Choose(mp) == 0 && wrecker >= 0) AddCrewThreat(wrecker, 2, "신비한 연결(부스트)");
                else { mysticalIcons += 3; RecordBoostStarIcons(b, 3); Say("신비한 연결(부스트): 레커 공격력 +3"); }
            }
            // v3.15.12 — 26018 반항: 부스트 카드가 앞면이 되려 할 때 대신 버린다(아이콘 계산 전).
            Wave4BOfferDefiance();
            W117OfferDefiance();   // Wave 11 구간 G — 반항(64015) 부스트 카드 대신 버리기
            int w83BoostIcons = W83DrawBoostPreResolve(kind);   // 웨이브8 검수 — 선택/장착/아이콘 ★를 값 계산 전에
            w83BoostIcons += W92DrawBoostPreResolve();          // v3.16.14 — 용병들(50102) ★ 선택
            w83BoostIcons += W93DrawBoostPreResolve();          // v3.16.14 — 외교 제재(50128) ★ 아이콘
            int icons = 0;
            foreach (Card boost in BoostCards) icons += boost.Def.Boost;
            // Wave 10 — 행정 명령(56085) +3 · 정밀 타격(56127) 플레이어마다 +1 (★부스트 아이콘 보정)
            // 구간10 — 카드별 취소: 취소된 카드의 아이콘 보정만 빠지고 다른 카드는 그대로 더한다.
            foreach (Card boost in BoostCards)
                if (!BoostAbilityCanceled(boost))
                {
                    int bonus102 = W102BoostIconBonus(boost);
                    icons += bonus102;
                    RecordBoostStarIcons(boost, bonus102);   // 구간22 재검수 P1
                }
            // 웨이브10 검수 — W103/W104 ★부스트 아이콘 보정(56150~56152·56178·56205·57038·57080) 배선.
            foreach (Card boost in BoostCards)
                if (!BoostAbilityCanceled(boost))
                {
                    int bonus103 = W103ExtraBoostIcons(boost) + W104ExtraBoostIcons(boost);
                    icons += bonus103;
                    RecordBoostStarIcons(boost, bonus103);   // 구간22 재검수 P1
                }
            // 웨이브10 검수 — 56027 마담 마스크: 범죄 지하세계(56025)가 없으면 [boost][boost].
            //  핸들러 해결 시점 가산은 피해 확정 뒤라 반영되지 않으므로 합산 지점에서 센다.
            if (BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "56027" && !BoostAbilityCanceled(b))
                && !SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "56025" && s.Zone == Zone.Play))
            {
                icons += 2;
                RecordBoostStarIcons(BoostCards.First(b => b != null && b.Def != null && b.Def.Code == "56027" && !BoostAbilityCanceled(b)), 2);
            }
            // Wave 11 — 불스아이 활성화 시 부스트 카드마다 아이콘 +1.
            // (빌런 능력이라 부스트 능력 취소와 무관하다 — 구간10에서 전역 플래그 검사를 뺐다.)
            icons += W112BoostIconBonus(activatingEnemy ?? Villain);
            icons = Math.Max(0, icons - canceledBoost) + mysticalIcons + w83BoostIcons;
            // v3.15.11 — GMW ★부스트: 이번 활성화 동안 부스트 아이콘 +N(16119·16120·16121·16133).
            //  아이콘 합계를 내기 전에 적용해야 한다(값이 이미 끝난 뒤로는 늦다).
            foreach (Card b in BoostCards)
            {
                if (b == null || b.Def == null || _boostPreResolved.Contains(b)) continue;
                if (BoostAbilityCanceled(b)) continue;   // 구간10 — 이 카드의 ★능력이 취소됐다
                int gmwAdd = 0;
                switch (b.Def.Code)
                {
                    case "16119":   // 바둔 중위 — 이번 활성화가 암약이면 +2
                        if (kind == BoostKind.Scheme) gmwAdd = 2;
                        break;
                    case "16120":   // 바둔 보초 — 빌런에게 강인함, 이미 강인함이면 +2
                        if (Villain != null && !Villain.Tough)
                        {
                            AddStatus(Villain, Status.Tough, "강인함");
                            Say("바둔 보초(부스트): 빌런에게 강인함을 줍니다.");
                            _boostPreResolved.Add(b);
                            continue;
                        }
                        gmwAdd = 2;
                        Say("바둔 보초(부스트): 빌런이 이미 강인함 → 이번 활성화 부스트 아이콘 +2");
                        break;
                    case "16121":   // 바둔 장군 — 이번 활성화가 공격이면 +2
                        if (kind == BoostKind.Attack) gmwAdd = 2;
                        break;
                    case "16133":   // 크리 중위 — 이번 활성화가 공격이면 +3
                        if (kind == BoostKind.Attack) gmwAdd = 3;
                        break;
                }
                if (gmwAdd > 0)
                {
                    icons += gmwAdd;
                    RecordBoostStarIcons(b, gmwAdd);   // 구간22 재검수 P1 — GMW +2/+3
                    _boostPreResolved.Add(b);
                    Say($"{b.Name}(부스트): 이번 활성화 동안 부스트 아이콘 +{gmwAdd}");
                }
            }
            // 웨이브4 검수 B — 부스트 능력이 취소됐으면(목표 확보 등) 아이콘도, 스톤 덱 맨 위 버리기도 없다(40082·46028 패턴).
            // 구간10 — 카드별 취소로 바꿔, 취소된 카드만 건너뛴다.
            {
                // v3.15.12 — MTS ★부스트: 아이콘 합계를 내기 전에 적용해야 하는 두 종류(C1).
                foreach (Card b in BoostCards)
                {
                    if (b == null || b.Def == null || _boostPreResolved.Contains(b)) continue;
                    if (BoostAbilityCanceled(b)) continue;
                    if (b.Def.Code == "21151")
                    {
                        int n = VictoryDisplay.Count(c => c != null && c.Def != null && c.Def.Kind == CardType.SideScheme);
                        if (n > 0)
                        {
                            icons += n;
                            RecordBoostStarIcons(b, n);   // 구간22 재검수 P1
                            _boostPreResolved.Add(b);
                            Say($"니플헤임의 황야(부스트): 승리 영역의 부가 음모 {n}장 → 부스트 아이콘 +{n}");
                        }
                        continue;
                    }
                    if (b.Def.Code == "21122" || b.Def.Code == "21175")
                    {
                        _boostPreResolved.Add(b);
                        Card stone = null;
                        // 웨이브4 재검사 D — 스톤 덱이 비면 버린 더미를 섞어 다시 만든다
                        // (인피니티 건틀렛 규칙. 전에는 아이콘 없이 끝났다).
                        if (MtsStoneDeck.Count == 0 && MtsStoneDiscard.Count > 0)
                            MtsReshuffleStones(b.Name + " (부스트)");
                        if (MtsStoneDeck.Count > 0)
                        {
                            stone = MtsStoneDeck[0];
                            MtsStoneDeck.RemoveAt(0);
                        }
                        if (stone == null) { Say($"{b.Name}(부스트): 인피니티 스톤 덱이 비어 있습니다."); continue; }
                        int add = stone.Def != null ? stone.Def.Boost : 0;
                        if (add > 0) { icons += add; RecordBoostStarIcons(b, add); }   // 구간22 재검수 P1
                        MtsDiscardStone(stone);
                        Say($"{b.Name}(부스트): 인피니티 스톤 '{stone.Name}' (부스트 아이콘 +{add})");
                        // 웨이브4 재검사 C — 이 버림으로 스톤 덱이 바닥나면 타노스 강제 반응.
                        MtsAfterStoneDeckEmpty();
                    }
                }
            }
            // v3.8.2 — 증폭(Amplify): 플레이 영역에 있는 증폭 아이콘 1개마다 부스트 아이콘 +1.
            // 웨이브4 검수 B — 부스트 능력이 취소됐으면 정예 하수인 수만큼의 아이콘도 없다(40082·46028 패턴).
            {
                // v3.15.12 — 24069 합동 작전: 플레이 영역의 [[정예]] 하수인 1명당 부스트 아이콘 +1.
                foreach (Card b in BoostCards)
                {
                    if (b == null || b.Def == null || _boostPreResolved.Contains(b) || !Wave4BBoostIconsByElite(b)) continue;
                    if (BoostAbilityCanceled(b)) continue;   // 구간10
                    int elite = Minions.Count(m => m != null && m.Def != null && IsHoodElite(m));
                    if (elite <= 0) continue;
                    icons += elite;
                    RecordBoostStarIcons(b, elite);   // 구간22 재검수 P1
                    _boostPreResolved.Add(b);
                    Say($"합동 작전(부스트): [[정예]] 하수인 {elite}명 → 부스트 아이콘 +{elite}");
                }
            }
            //  (원작 RRG — "부스트 카드가 공개될 때, 플레이 영역의 증폭 아이콘 1개마다 부스트 아이콘 +1")
            //  취소 효과로 줄인 뒤에 더한다. 카드가 없으면(부스트 없는 활성화) 적용하지 않는다.
            // 웨이브7 검수 B — 분노로 벼려진(40082) ★: '패주' 아래 빌런 수만큼 부스트 아이콘 +X.
            foreach (Card b in BoostCards)
                    if (b != null && b.Def != null && b.Def.Code == "40082" && !_boostPreResolved.Contains(b) && !BoostAbilityCanceled(b))
                    {
                        int x = W72VillainsUnderRouted;
                        if (x > 0) { icons += x; RecordBoostStarIcons(b, x); Say($"분노로 벼려진(부스트): '패주' 아래 빌런 {x}명 → 부스트 아이콘 +{x}"); }
                        _boostPreResolved.Add(b);
                        TryMarkResolved("boost:" + b.Uid);
                    }
            // Wave 8 — 불타라!(46028) ★부스트: 덱 위 1장을 버리고 자원 아이콘마다 부스트 +1.
            foreach (Card b in BoostCards)
                    if (b != null && b.Def != null && b.Def.Code == "46028" && !_boostPreResolved.Contains(b) && !BoostAbilityCanceled(b))
                    {
                        int burn = W81BurnBoost();
                        icons += burn;
                        RecordBoostStarIcons(b, burn);   // 구간22 재검수 P1
                        _boostPreResolved.Add(b);
                        TryMarkResolved("boost:" + b.Uid);
                    }
            int amplify = BoostCards.Count > 0 ? AmplifyIconsInPlay() : 0;
            if (amplify > 0)
            {
                // Wave 11 중앙 검수 — 증폭은 공개된 부스트 카드마다 적용된다(RRG Amplify).
                icons += amplify * BoostCards.Count;
                Say($"증폭 아이콘 {amplify}개 × 부스트 카드 {BoostCards.Count}장 — 부스트 아이콘 +{amplify * BoostCards.Count}");
            }
            // 웨이브5 재검사 C — 27145 ★: 전문가 모드에서는 이번 활성화 부스트 아이콘 +2.
            if (Setup != null && Setup.Difficulty == Difficulty.Expert)
                foreach (Card b in BoostCards)
                    if (b != null && b.Def != null && b.Def.Code == "27145" && !_boostPreResolved.Contains(b) && !BoostAbilityCanceled(b))
                    {
                        icons += 2;
                        RecordBoostStarIcons(b, 2);   // 구간22 재검수 P1
                        _boostPreResolved.Add(b);
                        TryMarkResolved("boost:" + b.Uid);
                        Say("팀워크가 꿈을 이뤄 (부스트): 전문가 모드라 부스트 아이콘 +2");
                    }
            // 웨이브5 재검사 C — 27122 ★: 이번 활성화가 공격이면 간접 피해(방어 선언 전에 확정).
            SmBoostIndirectAttack = kind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "27122" && !BoostAbilityCanceled(b));
            icons = V192BoostCounting(icons, BoostCards);   // v1.9.2 — 혼돈 통제·문장·다음 진화
            // v3.15.6 — 네가 보인다(02030) ★부스트: "당신과 교전 중인 [[고블린]] 하수인이 하나 이상 있으면 부스트 아이콘 +1".
            //  (전에는 로그만 남고 실제 합산에 빠져 있었다. 조건도 '플레이 영역의 아무 고블린'이 아니라 '교전 중'이다.)
            if (BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "02030" && !BoostAbilityCanceled(b)))
            {
                bool goblinEngaged = Minions.Any(m => m != null && m.Def != null && m.EngagedWith == Active && HasTrait(m, "Goblin"));
                if (goblinEngaged)
                {
                    icons += 1;
                    RecordBoostStarIcons(BoostCards.First(b => b != null && b.Def != null && b.Def.Code == "02030" && !BoostAbilityCanceled(b)), 1);
                    Say("네가 보인다(부스트): 당신과 교전 중인 [[고블린]] 하수인이 있어 부스트 아이콘 +1");
                }
            }

            // 웨이브5 재검사 D — 27169 불안정한 지성 ★: 공격 활성화면 이 카드가 부스트 아이콘 +2.
            if (kind == BoostKind.Attack)
                foreach (Card b in BoostCards)
                    if (b != null && b.Def != null && b.Def.Code == "27169" && !BoostAbilityCanceled(b))
                    {
                        icons += 2;
                        RecordBoostStarIcons(b, 2);   // 구간22 재검수 P1
                        Say("불안정한 지성(부스트): 이번 공격 동안 부스트 아이콘 +2, 압살을 얻습니다.");
                    }
            // 신랄한 응수(27082) — 이번 활성화에 앞면이 되는 부스트 카드마다 아이콘 +1.
            if (SmBoostIconBonusPerCard > 0 && BoostCards.Count > 0)
            {
                icons += SmBoostIconBonusPerCard * BoostCards.Count;
                Say($"신랄한 응수: 부스트 카드 {BoostCards.Count}장 × 아이콘 +{SmBoostIconBonusPerCard}");
            }
            if (ignoreBoost) icons = 0;   // 구간41 E2 — 인쇄·증폭·보정 아이콘 전부 무시
            foreach (Card boost in BoostCards)
                Say(ignoreBoost
                    ? $"부스트 카드 공개: {boost.Name} (공중 민첩성으로 부스트 아이콘·능력 무시)"
                    : $"부스트 카드 공개: {boost.Name} (부스트 아이콘 +{boost.Def.Boost})");

            if (!ignoreBoost) icons = W71OfferLuckyAndGood(icons, kind);   // v3.16 운도 실력(40047) — 공격 활성화에서만
            // 2026-12-30 — 부스트·암약 공개는 한 장씩 순차 누적 합계로 보여 준다(PC·모바일 공통).
            //  첫 장 "직전 누적 + 이번 부스트 = 새 누적" — 기본값에서 시작해 카드가 공개될 때마다
            //  그 카드 몫만 더한다. ★부스트로 바뀐 아이콘·공격력·암약력은 그 카드 몫에만 들어간다.
            int[] revealSteps = SequentialBoostSteps(BoostCards, icons, ignoreBoost, boostStarPower, kind);
            int revealRunning = displayBase;
            for (int ri = 0; ri < BoostCards.Count; ri++)
            {
                Card boost = BoostCards[ri];
                int step = revealSteps[ri];
                Ui.ShowBoost(boost, step, kind, revealRunning, step);
                revealRunning += step;
                Ui.Pause(380);
            }

            BoostCard = BoostCards.Count > 0 ? BoostCards[0] : null;
            BoostIcons = icons;
            SmNoteBoostCardsDrawn(BoostCards, activatingEnemy);   // 구간26 A1 — 환영 부스트 대상 기록
            // v1.8.9 — 부스트 창을 닫은 뒤 ★ 효과를 해결하는 동안 그 카드를 필드에 남긴다(TODO-4).
            if (BoostCard != null)
            {
                _boostFocus = BoostCard;
                PushFocus(_boostFocus);
            }
            return icons;
        }

        /// <summary>
        /// 2026-12-30 — 부스트 카드를 한 장씩 순차 공개할 때 각 카드가 더하는 몫(공개 창 표시 전용).
        ///  · 인쇄 아이콘에서 그 카드에 취소된 몫을 뺀 것 + 그 카드의 ★ 아이콘 보정
        ///    + 그 카드의 ★로 늘어난 이번 활성화 공격력(공격)/암약력(암약).
        ///  · 카드 하나에 붙지 않는 합산 몫(증폭 × 카드 수, 불스아이·다음 진화 +1 등)은
        ///    남은 차액으로 계산해 공개된 카드에 고르게 나눠 붙인다.
        ///  · 합은 icons + ★ 공격력·암약력 몫과 같아 마지막 누적이 최종 결과와 만난다.
        ///  · 게임 계산에는 쓰지 않는다.
        /// </summary>
        private int[] SequentialBoostSteps(List<Card> cards, int totalIcons, bool ignoreBoost,
            Dictionary<Card, (int Atk, int Sch)> starPower, BoostKind kind)
        {
            int n = cards.Count;
            var steps = new int[n];
            if (n == 0 || ignoreBoost) return steps;
            int iconsUsed = 0;
            for (int i = 0; i < n; i++)
            {
                Card b = cards[i];
                int printed = b != null && b.Def != null ? Math.Max(0, b.Def.Boost) : 0;
                int canceled = Math.Min(printed, BoostIconsCanceledOf(b));
                int part = Math.Max(0, printed - canceled);
                if (!BoostAbilityCanceled(b)) part += Math.Max(0, BoostStarIconsOf(b));
                steps[i] = part;
                iconsUsed += part;
            }
            int rem = totalIcons - iconsUsed;
            if (rem > 0)
            {
                var targets = new List<int>();
                for (int i = 0; i < n; i++)
                    if (!BoostAbilityCanceled(cards[i])) targets.Add(i);
                if (targets.Count == 0)
                    for (int i = 0; i < n; i++) targets.Add(i);
                int q = rem / targets.Count, r = rem % targets.Count;
                for (int k = 0; k < targets.Count; k++) steps[targets[k]] += q + (k < r ? 1 : 0);
            }
            else if (rem < 0)
            {
                // 스칼렛 위치 문장 등으로 합계가 깎인 드문 경우 — 뒤 카드부터 깎아 합을 맞춘다.
                int over = -rem;
                for (int i = n - 1; i >= 0 && over > 0; i--)
                {
                    int take = Math.Min(steps[i], over);
                    steps[i] -= take;
                    over -= take;
                }
            }
            if (starPower != null)
                for (int i = 0; i < n; i++)
                {
                    Card b = cards[i];
                    if (b == null || BoostAbilityCanceled(b)) continue;
                    (int Atk, int Sch) p;
                    if (starPower.TryGetValue(b, out p))
                        steps[i] += Math.Max(0, kind == BoostKind.Attack ? p.Atk : p.Sch);
                }
            return steps;
        }

        /// <summary>
        /// v3.8.3 — 플레이 영역(In Play)에 **앞면으로** 놓인 카드 전부.
        /// 원작 RRG 는 수렁·위기·가속·증폭 아이콘을 "플레이 영역의 카드"에서 센다 —
        /// 부가 음모 · 환경 · 의무 · 하수인 · 빌런 · 메인 음모는 물론이고, 그 카드에 붙은 장착 카드와
        /// 플레이어의 동료 · 업그레이드 · 서포트 · 아이덴티티까지 포함한다.
        /// </summary>
        /// <remarks>
        ///  · 뒷면 조우 카드(<see cref="Card.FaceDown"/>)는 앞면 카드가 아니므로 뺀다.
        ///  · 같은 카드가 두 목록에 들어 있어도(예: 렉킹 크루 부가 음모 = CrewSchemes + SideSchemes)
        ///    Uid 로 한 번만 넣는다.
        ///  · 다중 음모 시나리오(캉 시간대 · 베놈 고블린 3장 · 타워 디펜스 2장)도 빠짐없이 넣는다.
        /// </remarks>
        public List<Card> CardsInPlay()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<Card>();

            bool Take(Card c)
            {
                if (c == null || c.Def == null) return false;
                if (c.FaceDown) return false;   // 뒷면 조우 카드는 플레이 영역의 앞면 카드가 아니다
                string key = string.IsNullOrEmpty(c.Uid) ? "def:" + c.Def.Code : c.Uid;
                if (!seen.Add(key)) return false;
                list.Add(c);
                return true;
            }

            Take(MainScheme);
            if (Kang2BInPlay) Take(Kang2BCard);                // 결정8 — 캉 2B 중앙 영역 메인 음모
            foreach (Card s in SmMains) Take(s);               // v3.3 베놈 고블린 — 메인 음모 3장
            foreach (Card s in TdSchemes) Take(s);             // v3.0 타워 디펜스 — 메인 음모 2장
            if (KangTimeSplit && KangZones != null)            // v2.0 캉 — 시간대별 빌런 · 지역 음모
                foreach (KangZoneState z in KangZones)
                    if (z != null) { Take(z.Villain); Take(z.Scheme); }
            foreach (Card e in Enemies) Take(e);               // 빌런(렉킹 크루 · 타워 디펜스 · 시니스터 식스 포함) + 하수인
            foreach (Card s in SideSchemes) Take(s);
            foreach (Card c in AllPlay) Take(c);               // 플레이어의 동료 · 업그레이드 · 서포트 · 환경 · 의무
            foreach (PlayerState p in Players)
                if (p.Identity != null) Take(p.Identity);

            // 장착 카드는 주인 카드에 이어서 — 장착 위에 또 장착된 경우까지 따라간다.
            var queue = new Queue<Card>(list);
            while (queue.Count > 0)
            {
                Card host = queue.Dequeue();
                foreach (Card a in host.Attachments)
                    if (Take(a)) queue.Enqueue(a);
            }
            return list;
        }

        /// <summary>
        /// 플레이 영역의 카드에서 아이콘 하나를 세는 공통 계산.
        /// 구간11 재검수 C — 캉 시간대 분리 중에는 지금 처리 중인 플레이어(Active)의
        /// 시간대 카드만 센다. 다른 시간대 카드의 위기/가속/증폭/수렁 아이콘은
        /// 이 시간대에 영향을 주지 않는다.
        /// </summary>
        private int IconsInPlay(Func<CardDef, int> pick)
        {
            return IconsInPlay(pick, KangTimeSplit ? KangZoneOf(ActiveIndex) : -1);
        }

        /// <summary>지정 시간대의 카드만 세는 아이콘 계산(zone -1이면 전역).</summary>
        private int IconsInPlay(Func<CardDef, int> pick, int zone)
        {
            int n = 0;
            foreach (Card c in CardsInPlay())
            {
                if (zone >= 0 && !KangCardInZone(c, zone)) continue;
                if (W81SchemeIconsLost(c)) continue;   // Wave 8 — 섀도우캣(46019)
                if (W114LosesIcons(c)) continue;       // Wave 11 구간 D — 완화된 위협(61040) 아이콘 상실
                n += Math.Max(0, pick(c.Def));
            }
            return n;
        }

        /// <summary>
        /// v3.8.2 — 플레이 영역에 있는 증폭(Amplify) 아이콘 수.
        /// 원작: 부스트 카드가 공개될 때 증폭 아이콘 1개마다 부스트 아이콘 +1.
        /// 부가 음모뿐 아니라 장착·환경·하수인 등 아이콘이 인쇄된 카드가 플레이에 있으면 센다.
        /// </summary>
        public int AmplifyIconsInPlay()
        {
            int n = IconsInPlay(d => d.Amplify);
            n += W72SchemeAmplifyDataFix() + W72PurePowerAmplify();   // 웨이브7 검수 B — 데이터 누락·조건부 증폭
            // 웨이브8 검수 A — 우누스: 유전자 풀 위협 9 이상이면 증폭 아이콘 1(본문 무효면 해제).
            n += W83AmplifyBonus(Villain);
            // v3.12 — 세계를 삼키다(34030): 이곳에 위협이 없으면 증폭 아이콘을 잃는다.
            // 구간11 재검수 C — 다른 시간대의 34030은 이 시간대 증폭을 깎지 않는다.
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "34030" && x.Threat <= 0 && KangCardInActiveZone(x))) n -= 1;
            return Math.Max(0, n);
        }

        /// <summary>
        /// v3.8.3 — 플레이 영역에 있는 수렁(Hazard) 아이콘 수.
        /// 원작: 빌런 페이즈 3단계에 수렁 아이콘 1개마다 플레이어마다 조우 카드 +1장.
        /// 부가 음모만이 아니라 환경 · 의무 · 장착 · 동료 · 업그레이드 · 서포트 · 빌런 · 메인 음모까지 센다.
        /// </summary>
        public int HazardIconsInPlay() { return IconsInPlay(d => d.Hazard); }

        /// <summary>
        /// v3.8.3 — 플레이 영역에 있는 가속(Acceleration) 아이콘 수.
        /// 원작: 빌런 페이즈 1단계에 가속 아이콘 1개마다 메인 음모에 위협 +1.
        /// </summary>
        public int AccelIconsInPlay()
        {
            int n = IconsInPlay(d => d.Accel);
            // Wave 11 — 클록(60020)의 가속 1은 대거(60021)가 있으면 제외한다.
            // 구간11 재검수 C — 보정 루프도 Active 시간대 카드만 본다.
            foreach (Card c in CardsInPlay())
                if (KangCardInActiveZone(c) && W111AccelExcluded(c) && !W114LosesIcons(c)) n -= Math.Max(0, c.Def.Accel);
            // 구간36 — 39008 가속 2는 cards.json accel 데이터로 옮겼다(코드 보정 제거).
            return n;
        }

        /// <summary>
        /// v3.8.3 — 플레이 영역에 위기(Crisis) 아이콘이 있는가. 있는 동안 메인 음모는 저지할 수 없다(여러 개여도 한 번).
        /// 01108 군중 통제는 데이터에 위기가 있지만 예전부터 코드로도 잡아 두었으므로 함께 본다.
        /// </summary>
        public bool HasCrisisInPlay()
        {
            // 구간11 재검수 C — 다른 시간대의 위기 아이콘은 이 시간대 메인 음모 저지를 막지 않는다.
            foreach (Card c in CardsInPlay())
                if (KangCardInActiveZone(c) && !W81SchemeIconsLost(c) && !W114LosesIcons(c) && (c.Def.Crisis || c.Def.Code == "01108" || W72SchemeCrisisDataFix(c))) return true;
            return W72PurePowerCrisis();   // 웨이브7 검수 B — 순수한 힘 조건부 위기
        }

        /// <summary>v3.8.3 — 빌런 페이즈 1단계의 가속 합계(아이콘 + 가속 토큰 + 시나리오 보정).</summary>
        public int AccelTotal()
        {
            // 구간11: 캉 2B가 있으면 다른 음모에 놓일 가속 토큰은 2B로 가고 3B/4B 위협에 더해지지 않는다.
            // 타워 디펜스 가속 토큰은 음모별로 따로 더하므로 공통 합계에서 뺀다.
            return AccelIconsInPlay() + (Kang2BInPlay || IsTowerDefense ? 0 : MainAccel) + HoodExtraAccel() + SmExtraAccel() + W5FExtraAccel()
                 + W92AccelBonus()   // v3.16.14 — 매드 사이언스 부여·부가 음모 가속 토큰
                 + W93AccelBonus()   // v3.16.14 — 외교 면책 가속 토큰
                 + W103AccelTokenThreat()   // Wave 10 — 아틀란티스의 공격(56167) 가속 토큰
                 + W66ObligationAccel();   // v3.15 모조는 못말림(시트콤 — 의무마다 가속 1)
        }

        /// <summary>
        /// v3.8.3 — 빌런 페이즈 1단계에서 메인 음모에 놓는 위협(에스컬레이션 × 인원 + 가속).
        /// (캉 시간대 분리 중에는 시간대마다 1인 스케일 — <see cref="KangSchemeScale"/>)</summary>
        public int VillainPhaseStepOneAmount()
        {
            return CurrentEscalationTotal + AccelTotal();   // 구간4 — 02018b 고정 총량
        }

        /// <summary>
        /// v3.8.4 — 빌런 페이즈 3단계의 **추가** 조우 카드 총수 = 플레이 영역의 수렁 아이콘 합계.
        /// (시나리오 보정 27144 그림자 속에 숨어 · 29029 무력 통치 포함)
        /// 원작 RRG: 수렁 아이콘 1개마다 플레이어 **한 명**에게 1장이며, 이 총수를 플레이어 순서로 나눈다.
        /// </summary>
        public int HazardTotal()
        {
            return HazardIconsInPlay() + SmExtraHazard() + W5FExtraHazard();
        }

        /// <summary>
        /// 구간11 재검수 C — 수렁 추가 장수의 플레이어별 몫. 분리 중에는 시간대마다
        /// 그 시간대 수렁 아이콘만 세어 그 시간대 플레이어 순서로 나눈다(다른 시간대
        /// 수렁이 이쪽 플레이어에게 조우 카드를 더 주지 않는다). 분리 전에는 기존처럼
        /// 전역 합을 플레이어 순서로 순환 배분한다.
        /// </summary>
        public Dictionary<PlayerState, int> HazardShares(List<PlayerState> order)
        {
            var shares = new Dictionary<PlayerState, int>();
            if (order == null) return shares;
            foreach (PlayerState p in order) shares[p] = 0;
            if (!KangTimeSplit)
            {
                int hazard = HazardTotal();
                for (int i = 0; i < hazard && order.Count > 0; i++) shares[order[i % order.Count]]++;
                return shares;
            }
            foreach (var group in order.GroupBy(p => KangZoneOf(p.Index)))
            {
                var members = group.ToList();
                int hazard = IconsInPlay(d => d.Hazard, group.Key);
                for (int i = 0; i < hazard; i++) shares[members[i % members.Count]]++;
            }
            return shares;
        }

        /// <summary>
        /// v3.8.4 — 호환용: 지금 Active 플레이어가 받는 조우 카드 장수.
        /// (1인 게임에서는 1 + 수렁 합계 — 예전과 같은 값. 2인은 <see cref="EncounterCardsForPlayer"/> 로 본다.)
        /// </summary>
        public int EncounterCardsPerPlayer()
        {
            return EncounterCardsForPlayer(Active);
        }

        /// <summary>
        /// v3.8.4 — 한 플레이어가 받는 조우 카드 장수(표시·검증용) = 기본 1장 + 수렁 순환 배분 몫.
        /// 선 플레이어부터 1장씩 돌므로 앞 순서일수록 1장 더 받는다(2인 · 수렁 1 → 선 2장 / 다음 1장).
        /// </summary>
        public int EncounterCardsForPlayer(PlayerState p)
        {
            List<PlayerState> order = LivingPlayersFromFirst();
            if (p == null || order.Count == 0) return 0;
            if (!order.Contains(p)) return 0;
            // 구간11 재검수 C — 분리 중에는 자기 시간대 수렁 몫만 받는다.
            return 1 + HazardShares(order)[p];
        }

        /// <summary>
        /// v3.12.1 — 부스트 ★능력 중 "방어자 선언 뒤·공격 피해 전"에 해결하는 것들을 처리했는지.
        /// DrawBoostCards 가 활성화마다 초기화하고, AttackPlayerCore 가 방어자 선언 뒤에 부른다.
        /// </summary>
        public bool BoostPreResolved;
        /// <summary>v3.14.3 — 이번 활성화에서 실제로 피해를 받은 캐릭터(아이덴티티 또는 방어 동료).</summary>
        public Card LastAttackDamagedCharacter;
        /// <summary>이번 공격 중 크로스본즈의 기관총(04064) 간접 피해로 아이덴티티가
        ///   실제로 받은 피해 — 기관총 피해는 공격 피해가 아니므로 동력 건틀릿(04074)
        ///   "공격해 피해를 준 뒤" 판정에서 제외한다.</summary>
        public int MachineGunDamageToIdentityThisAttack;
        /// <summary>웨이브6 확인 필요 2 — 이번 공격으로 피해를 받은 아군 캐릭터 전부
        /// (압살 초과 피해·간접 피해로 여럿이 맞은 경우 포함, 블롭 강제 반응용).</summary>
        public List<Card> LastAttackDamagedCharacters = new List<Card>();

        /// <summary>공격 전 아군 캐릭터(아이덴티티·동료) 누적 피해 스냅샷.</summary>
        internal Dictionary<Card, int> SnapshotFriendlyCharacterDamage()
        {
            var snapshot = new Dictionary<Card, int>();
            foreach (PlayerState p in Players)
            {
                if (p.Identity != null) snapshot[p.Identity] = p.Identity.Damage;
                foreach (Card c in p.Play)
                    if (c != null && c.Def != null && c.Def.Kind == CardType.Ally) snapshot[c] = c.Damage;
            }
            return snapshot;
        }

        /// <summary>스냅샷 뒤 누적 피해가 늘어난, 아직 플레이에 있는 아군 캐릭터를 기록한다.</summary>
        internal void RecordAttackDamagedCharacters(Dictionary<Card, int> snapshot)
        {
            if (snapshot == null) return;
            foreach (KeyValuePair<Card, int> kv in snapshot)
            {
                Card c = kv.Key;
                if (c == null || c.Damage <= kv.Value) continue;
                bool inPlay = Players.Any(p => p.Identity == c) || AllPlay.Contains(c);
                if (inPlay && !LastAttackDamagedCharacters.Contains(c)) LastAttackDamagedCharacters.Add(c);
            }
        }
        /// <summary>v3.14.3 — 이번 공격이 빌런의 공격인가(하수인 공격과 구분).</summary>
        public bool LastAttackFromVillain;
        /// <summary>v3.15.11 — 이번 활성화의 부스트 종류(공격/암약). ★부스트의 조건 판정에 쓴다.</summary>
        public BoostKind LastBoostKind = BoostKind.Attack;
        /// <summary>웨이브2 재검사 — 이번 부스트를 뽑은 활성화 적(악당 하수인). null이면 빌런.</summary>
        public Card BoostActivatingEnemy;
        /// <summary>직전 공격이 방어되지 않았는가(방어자 선언 없음 — 방어 이벤트로 막아도 방어되지 않은 공격이다).</summary>
        public bool LastAttackUndefended;
        /// <summary>직전 공격의 방어자로 선언된 캐릭터(히어로 또는 동료). 없으면 null.</summary>
        public Card LastDefendingCharacter;
        internal int AfterHeroDefendedCount;
        // 구간11 재검수 A — (defense) 라벨 사용 기록은 공격 단위로 열고 닫는다.
        // 결정5(2026-12-24) — 기록을 플레이어별로 넓힌다. 수동 방어 라벨
        // (예민한 청각 60004·마지못한 비행 61013·반항 64015·하늘 높이 53005·
        // 전자기 방패 50042)은 소유자가 공격 대상(Active)과 다를 수 있어
        // (팔콘·데어데블 등), bool 하나로는 정전기 갑옷(10031) 제시 스코프가
        // 대상 플레이어로 잘못 잡혔다. 누가 방어했는지를 플레이어별로 남겨
        // 그 플레이어 스코프로 "방어한 뒤" 반응을 연다.
        // 공격 밖(비공격 피해 HitIdentity 등)에서 쓴 방어 라벨은 기록되지 않아
        // 다음 공격으로 새지 않는다. 단, 공격 선언·부스트 공개처럼 AttackPlayer
        // 진입 전에 쓰는 라벨은 공격자를 달아 예약해 두고, 그 공격자가 실제로
        // 공격을 시작할 때(AttackPlayer 진입) 이 공격의 기록으로 이어받는다.
        private int _defenseLabelAttackDepth;
        /// <summary>이번 AttackPlayer 프레임에서 (defense) 라벨을 쓴 플레이어들.</summary>
        private HashSet<PlayerState> _defenseLabelDefenders = new HashSet<PlayerState>();
        /// <summary>이번 공격에서 이미 "방어한 뒤" 반응을 연 플레이어들(중복 제시 방지).</summary>
        private HashSet<PlayerState> _afterHeroDefendedPlayers = new HashSet<PlayerState>();
        /// <summary>AttackPlayer 진입 전에 쓴 방어 라벨 예약 — 플레이어 → 공격자.</summary>
        private readonly Dictionary<PlayerState, Card> _pendingDefenseLabelPreAttack =
            new Dictionary<PlayerState, Card>();

        /// <summary>(defense) 라벨 사용 시점 분류.</summary>
        internal enum DefenseLabelTiming
        {
            /// <summary>지금 진행 중인 공격 안에서 썼다. 공격 밖이면 기록하지 않는다.</summary>
            CurrentAttack,
            /// <summary>곧 시작될 공격을 향해 썼다(공격 선언 난입). 그 공격이 시작될 때 이어받는다.</summary>
            UpcomingAttack,
            /// <summary>부스트 공개처럼 공격 안(지연 공개)일 수도, 공격 전일 수도 있다.</summary>
            CurrentOrUpcomingAttack
        }

        internal void MarkDefenseLabelDefended(PlayerState owner = null, Card attacker = null,
            DefenseLabelTiming timing = DefenseLabelTiming.CurrentAttack)
        {
            PlayerState who = owner ?? Active;
            if (who == null) return;
            if (timing == DefenseLabelTiming.UpcomingAttack)
            {
                _pendingDefenseLabelPreAttack[who] = attacker;
                return;
            }
            if (_defenseLabelAttackDepth > 0)
            {
                _defenseLabelDefenders.Add(who);
                return;
            }
            if (timing == DefenseLabelTiming.CurrentOrUpcomingAttack)
                _pendingDefenseLabelPreAttack[who] = attacker;
            // CurrentAttack인데 공격 밖이면 비공격 피해의 라벨이라 기록하지 않는다.
        }

        /// <summary>결정5 — 예약된 방어 라벨이 향하던 공격이 취소·간접 공격으로
        /// 끝나 AttackPlayer에 닿지 않으면 예약을 지운다(다음 공격으로 새지 않게).</summary>
        internal void ClearPendingDefenseLabelPreAttack(Card attacker)
        {
            if (attacker == null) return;
            foreach (PlayerState who in _pendingDefenseLabelPreAttack
                         .Where(kv => kv.Value == attacker).Select(kv => kv.Key).ToList())
                _pendingDefenseLabelPreAttack.Remove(who);
        }
        private readonly HashSet<Card> _boostPreResolved = new HashSet<Card>();
        /// <summary>v3.12.1 — 울트론 (II) 공격 시작 시의 드론 수(공격 중 증가분 재계산용).</summary>
        public int AttackDroneBonusBase = -1;
        /// <summary>울트론 (II) 공격 대상 플레이어(교전 드론 수 재계산 기준).</summary>
        public PlayerState AttackDroneBonusPlayer;

        /// <summary>
        /// v3.12.1 — 부스트 ★능력은 방어자 선언 뒤, 공격 피해 전에 해결된다(원작 순서).
        /// 여기서는 방어 동료 격파 · 드론 추가 · 광기 카운터처럼 피해 전에 결과가 갈리는 것들만 미리 처리하고,
        /// 나머지("이번 활성화가 당신에게 피해를 준다면" 조건부)는 공격 뒤 기존 경로에서 처리한다.
        /// </summary>
        public void ResolveBoostEffectsPreDamage()
        {
            if (BoostPreResolved) return;
            BoostPreResolved = true;
            if (BoostCards.Count == 0) return;
            foreach (Card boost in BoostCards.ToList())
            {
                if (GameEnded) break;
                if (boost == null || boost.Def == null) continue;
                if (BoostAbilityCanceled(boost)) continue;   // 구간10 — 취소된 카드만 건너뛴다
                if (_boostPreResolved.Contains(boost)) continue;   // 웨이브7 검수(40047) — 운도 실력으로 취소된 카드
                if (!PreDamageBoostCodes.Contains(boost.Def.Code)) continue;
                _boostPreResolved.Add(boost);
                TryMarkResolved("boost:" + boost.Uid);   // v3.15.16 — 피해 전 해결분도 장부에 기록한다
                switch (boost.Def.Code)
                {
                    case "01154":   // 충격 폭발 — 당신이 조종하는 각 캐릭터에게 피해 1
                        foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                        {
                            if (GameEnded) break;
                            DealDamage(a, 1, false, "충격 폭발 (부스트)");
                        }
                        if (!GameEnded) DealDamage(Identity, 1, false, "충격 폭발 (부스트)");
                        break;
                    case "01121":   // 무기 상인 — 이 카드를 교전 상태로 놓는다
                        PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
                        break;
                    case "01131":   // 타이거 샤크
                    case "01158":   // 심장 모양 약초
                        if (Villain != null) AddStatus(Villain, Status.Tough, "강인함");
                        break;
                    case "01132":   // 멜터 — 동료들이 모두 소진
                        foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList()) a.Exhausted = true;
                        Say("멜터(부스트): 동료들이 모두 소진됩니다.");
                        break;
                    // 구간4 — 고블린 기사(02022)는 "활성화가 끝난 뒤" 섞으므로 피해 전 목록에서 뺐다.
                    // 활성화 뒤 ResolveBoostEffects의 핸들러가 섞는다.
                    case "02027":   // 고블린 네이션 — 이번 공격 피해 계산 전에 놓여야 +1 ATK가 반영된다
                    case "02036":   // 재생 치료 — 빌런 치료 2는 공격 피해 전에 해결
                    case "02040":   // 꼬리 휘두르기 — 당신은 기절 (피해 전 해결)
                        Cards.CardSystem.TryBoost(this, boost, false);
                        break;
                    case "02023":   // 고블린 병사
                    case "02024":   // 고블린 노예
                        PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
                        break;
                    case "28024":   // 전쟁을 배달하다 — 메인 음모 위협(피해/위협 계산 전)
                        Cards.CardSystem.TryBoost(this, boost, false, "nova");
                        break;
                    case "29031":   // 사이보그 기술 — 뒷면 조우 카드로 부여
                    case "29037":   // 즈작스 — 교전 상태로 플레이 영역에
                        Cards.CardSystem.TryBoost(this, boost, false, "zzzax");
                        break;
                    case "02007":   // 악명/광기 1 이동(부스트)
                    case "02008":
                    case "02009":
                    case "02011":
                    case "02012":
                        if (!AddInfamy(1)) RemoveMadness(1);
                        break;
                    // 렉킹 크루 ★부스트 — RRG v1.8 p.8-9
                    // 공격 3단계(방어자 선언 뒤·피해 계산 전)·p.39 암약 2단계(위협 배치 전)에 해결한다.
                    // 07009 탈옥수("이 공격 뒤에 공격")만 본문상 활성화 뒤에 해결한다.
                    // 전수조사 구간9 — 07014 기다리고 있었어!도 피해 계산 전에 해결한다
                    // (사용자 결정 2026-12-24). 중첩 암약이 바깥 부스트 상태를 리셋하지
                    // 않도록 부스트 상태는 스택으로 쌓아 둔다(v3.15.21 결정 9).
                    // 07015는 DrawBoostCards에서 이미 해결했다.
                    case "07010":
                    case "07011":
                    case "07014":
                    case "07029":
                    case "07041":
                    case "07025":
                    case "07026":
                    case "07027":
                    case "07039":
                    case "07042":
                    case "07043":
                    case "07045":
                    case "07054":
                    case "07056":
                        ResolveCrewBoost(boost, false);
                        break;
                    // 웨이브2 재검사 — 크로스본즈·업소빙 맨 ★부스트(04068·04080~04085·04088·04090·04092)는
                    //   RRG 공격 3단계/암약 2단계대로 피해·위협 계산 전에 해결한다(환경·쇠사슬 추·초흡수 능력 진입,
                    //   강인함·기절·간접 피해가 이번 활성화에 반영되어야 한다).
                    case "04068":
                    case "04080":
                    case "04081":
                    case "04082":
                    case "04083":
                    case "04084":
                    case "04085":
                    case "04088":
                    case "04090":
                    case "04092":
                        ResolveWave2Boost(boost, false);
                        break;
                    // 결정 16 — 레드 스컬 ★부스트도 피해/위협 계산 전에 해결한다.
                    //   루거(04132)는 이 공격이 관통·원거리를 가져야 하고, 화염 병사(04145)는
                    //   방어자 선언 뒤라 방어되지 않은 공격인지 확정된 상태다.
                    case "04131":
                    case "04132":
                    case "04136":
                    case "04137":
                        ResolveWave2Boost(boost, false);
                        break;
                    case "04145":
                        // 전수조사 구간7 — 암약 등 비공격 활성화에서는 이전 공격의
                        //  방어 여부 값이 남아 오발동하므로 공격 활성화일 때만 판정한다.
                        V311BoostEffect(boost, false,
                            LastBoostKind == BoostKind.Attack && LastAttackUndefended);
                        break;
                    // 웨이브4 재검사 — MTS ★부스트도 피해/위협 계산 전에 해결한다.
                    //   21089 강인함·21108 치료+강인함은 이번 공격의 보복/방어 피해에,
                    //   21090 손 버리기는 방어 선택 이후 손패에 반영되어야 한다.
                    //   21109(동료 격파 조건)는 공격 뒤 해결이 맞다.
                    case "21089":
                    case "21090":
                    case "21108":
                        ResolveMtsBoost(boost, false);
                        break;
                    // 웨이브5 재검사 C — 구간 ★부스트는 피해·위협 계산 전에 해결한다.
                    case "27121": case "27122": case "27123": case "27124": case "27126":
                    case "27141": case "27142": case "27143": case "27144": case "27145":
                    case "27154":
                    // 웨이브5 구간B — 공개·장착·간접 피해·종소리·자원 소비도 피해/위협 전이다.
                    case "27066": case "27070": case "27078": case "27080": case "27081":
                    case "27082": case "27083": case "27090": case "27092": case "27093":
                    case "27107":
                        ResolveSmBoost(boost, false);
                        break;
                    // 웨이브6 검수 — 촉수 강타·베고 가르기 ★부스트도 피해/위협 계산 전에 해결한다.
                    //   (전에는 해결 경로가 없어 ★부스트가 아예 발동하지 않았다.)
                    // 웨이브6 검수 B — 구간 ★부스트(장착·소진·버리기·강인함·기절·뒷면 지급)도 피해/위협 계산 전에 해결한다.
                    //   32069(동료 격파 조건)만 공격 뒤 해결이 맞다.
                    case "32067": case "32068": case "32073": case "32076": case "32077":
                    case "32093": case "32094": case "32095": case "32096": case "32097":
                    case "32102": case "32106": case "32115": case "32118":
                        ResolveWave1Boost(boost, false);
                        break;
                    case "35031":
                        W64TentacleStrike();
                        break;
                    case "35037":
                        W64HackAndSlash();
                        break;
                    case "43033":   // 웨이브7 감사 B — 베고 가르기 재판 ★부스트(35037과 동일)
                        W74HackAndSlash("베고 가르기 (부스트)");
                        break;
                    case "40080": case "40088": case "40112": case "40115":
                    case "40126": case "40127": case "40128":
                        ResolveWave1Boost(boost, false);   // 웨이브7 검수 B — 피해 전 해결
                        break;
                    case "40133": case "40148": case "40149": case "40150":
                    case "40154": case "40162": case "40178": case "40179":
                        Cards.CardSystem.TryBoost(this, boost, false);   // 웨이브7 검수 C — 피해 전 해결
                        break;
                    case "45070": case "45073": case "45110": case "45115": case "45116":
                    case "45161": case "45164": case "45165":
                        Cards.CardSystem.TryBoost(this, boost, false);   // 웨이브8 검수 — 피해/위협 전 해결
                        break;
                    case "50184a": case "50184b": case "50184c":
                        Cards.CardSystem.TryBoost(this, boost, false);   // v3.16.14 — A.I.M. 방해 피해/위협 전 해결
                        break;
                    case "60074": case "60075": case "60090":
                    case "60114": case "60115": case "60116": case "60117":
                    case "60118": case "60119": case "60120":
                        Cards.CardSystem.TryBoost(this, boost, false);   // Wave 11 — 부하 빌런 ★부스트 피해/위협 전 해결
                        break;
                    case "60126": case "60141": case "60149": case "60150":
                    case "60158": case "60165": case "60166": case "60168": case "60170":
                    case "60175": case "60176": case "60181": case "60183": case "60193":
                    case "60198":
                        Cards.CardSystem.TryBoost(this, boost, false);   // Wave 11 구간 C — ★부스트 피해/위협 전 해결
                        break;
                    // Wave 11 중앙 검수 — 닌자 덱·아카·기습·주의 돌리기·사보타주 ★부스트도
                    //   피해/위협 계산 전에 해결한다(기절·혼란·뒷면 지급이 이번 활성화에 반영).
                    case "63002": case "63003": case "63004": case "63029":
                    case "63035": case "63036": case "63037":
                        Cards.CardSystem.TryBoost(this, boost, false);
                        break;
                    // Wave 11 중앙 검수 검사기 적발 — 집합에는 있으나 케이스가 없어
                    // ★부스트가 해결되지 않던 기존 누락분(41029·50117 등)도 같은 경로로 해결한다.
                    case "57007": case "57008": case "57010": case "57014":
                    case "57017": case "57018": case "57019": case "57029":
                    case "57030": case "57038": case "57080":
                    case "57047": case "57048": case "57062": case "57067":
                        Cards.CardSystem.TryBoost(this, boost, false);   // 구간58 A8 — ★부스트 피해/위협 전 해결
                        break;
                    case "41029":
                    case "50117": case "50118": case "50141": case "50145":
                    case "50151": case "50155": case "50160": case "50163":
                        Cards.CardSystem.TryBoost(this, boost, false);
                        break;
                }
            }
            // 구간26 근사 A1 — 부스트 카드를 해결한 직후 환영 부스트를 목적지로 옮긴다
            // (활성화 종료의 부스트 정리까지 미루지 않는다. 미스테리오 활성화분만 대상).
            SmRouteMysterioIllusionBoosts();
        }

        private static readonly HashSet<string> PreDamageBoostCodes = new HashSet<string>
        {
            "01154", "01121", "01131", "01158", "01132", "02023", "02024", "02027", "02036", "02040",   // 구간4 — 02022는 활성화 종료 뒤라 제외
            "02007", "02008", "02009", "02011", "02012",
            "07010", "07011", "07014", "07025", "07026", "07027", "07029", "07039", "07041", "07042", "07043",
            "07045", "07054", "07056",
            "04068", "04080", "04081", "04082", "04083", "04084", "04085", "04088", "04090", "04092",
            "04131", "04132", "04136", "04137", "04145",
            "21089", "21090", "21108",
            "27121", "27122", "27123", "27124", "27126", "27141", "27142", "27143", "27144", "27145", "27154",
            "27066", "27070", "27078", "27080", "27081", "27082", "27083", "27090", "27092", "27093", "27107",
            "35031", "35037", "43033",   // 웨이브7 감사 B — 43033 ★부스트 피해 전 해결
            "32067", "32068", "32073", "32076", "32077", "32093", "32094", "32095",
            "32096", "32097", "32102", "32106", "32115", "32118",
            "41029",   // 웨이브7 검수 — 염동 용 부스트 ★는 피해 계산 전에 해결한다
            // 웨이브7 검수 B — 소진·기절·강인함·간접 피해 ★는 피해 계산 전에 해결한다
            "40080", "40088", "40112", "40115", "40126", "40127", "40128",
            // 웨이브7 검수 C — 기절·혼란·강인함·버리고 뽑기·위협 ★는 피해/위협 계산 전에 해결한다
            "40133", "40148", "40149", "40150", "40154", "40162", "40178", "40179",
            // 웨이브8 검수 — 기절·혼란·강인함·위협·임무 피해 ★는 피해/위협 계산 전에 해결한다
            "45070", "45073", "45110", "45115", "45116", "45161", "45164", "45165",
            // v3.16.14 — 장착·관통·소진·기절·혼란·간접 피해·압살·버리기 ★는 피해 계산 전에 해결한다
            "50117", "50118", "50141", "50145", "50151", "50155", "50160", "50163",
            // v3.16.14 — A.I.M. 방해 ★부스트(비밀 카운터)는 피해/위협 계산 전에 해결한다
            "50184a", "50184b", "50184c",
            // Wave 11 — 부하 빌런 ★부스트는 피해/위협 계산 전에 해결한다(60073·퍼플맨 세트는 "이 활성화 뒤"라 제외).
            "60074", "60075", "60090", "60114", "60115", "60116", "60117", "60118", "60119", "60120",
            // Wave 11 구간 C — ★부스트는 피해/위협 계산 전에 해결한다.
            // 구간62 E12 — 맨불(60140)은 초과 피해가 정해진 뒤라 피해 전 해결에서 제외.
            "60126", "60141", "60149", "60150", "60158", "60165", "60166",
            "60168", "60170", "60175", "60176", "60181", "60183", "60193", "60198",
            // Wave 11 중앙 검수 — 엘렉트라 구간 ★부스트 피해/위협 전 해결.
            "63002", "63003", "63004", "63029", "63035", "63036", "63037",
            // 구간28 확정5·근사4 — 사이보그 기술·즈작스·전쟁을 배달하다 ★부스트는 피해/위협 계산 전에 해결한다.
            "28024", "29031", "29037",
            // 구간58 A8 — 신서조이드 ★부스트는 피해/위협 계산 전에 해결한다(57025는 ExtraBoostCount).
            "57007", "57008", "57010", "57014", "57017", "57018", "57019",
            "57029", "57030", "57038", "57080",
            // 구간59 A8 — 태양 보석·비전의 망토·슈퍼스피드·콘슈의 주먹 ★도 피해/위협 전 해결.
            "57047", "57048", "57062", "57067"
        };

        /// <summary>부스트 카드의 ★ 효과 처리(이번 활성화에 적용). v1.9.1 — 카드 복사 금지(원칙 5) 검증용으로 공개.
        /// v3.15.21 (결정 9) — 해결이 끝나면 중첩 활성화로 쌓아 둔 바깥 부스트 상태를 되돌린다.</summary>
        public void ResolveBoostEffects(bool attackDealtDamage)
        {
            int frame = _boostFrame;
            ResolveBoostEffectsCore(attackDealtDamage);
            PopBoostStateIfNested(frame);
        }

        private void ResolveBoostEffectsCore(bool attackDealtDamage)
        {
            // 목표 확보(08024) 등이 부스트 능력을 취소했으면 어느 팩 처리기든 해결하지 않는다.
            // (예전에는 1차 루프만 막고 2차 루프에서 그대로 해결됐다.)
            // 단, 취소돼도 부스트 카드 자체는 활성화 뒤 조우 버린 더미로 가야 한다 —
            // 여기서 바로 return 하면 부스트 카드가 어느 구역에도 남지 않는다(봇 검수).
            if (BoostCards.Count > 0)
            {
                foreach (Card b in BoostCards.ToList())
                {
                    if (BoostAbilityCanceled(b)) continue;   // 구간10 — 취소된 카드만 건너뛴다
                    if (_boostPreResolved.Contains(b)) continue;
                    // v3.15.16 — 해결 기록 장부(항목 4): 1차 루프에서 해결한 카드는 2차 루프에서
                    //   또 해결하지 않는다(두 루프가 시도하는 핸들러 집합이 달라 같은 카드가
                    //   두 번 해결될 여지가 있었다). 장부 키는 이번 활성화 범위("boost:")다.
                    if (IsResolved("boost:" + b.Uid)) continue;
                    if (SmBoostEffect(b, attackDealtDamage)) { TryMarkResolved("boost:" + b.Uid); continue; }   // 웨이브5 재검사 D
                if (ResolveWave1BBoost(b, attackDealtDamage)) { TryMarkResolved("boost:" + b.Uid); continue; }
                    if (ResolveCrewBoost(b, attackDealtDamage)) { TryMarkResolved("boost:" + b.Uid); continue; }
                }
            }
            foreach (Card boost in BoostCards.ToList())
            {
                if (BoostAbilityCanceled(boost)) continue;   // 구간10 — 취소된 카드는 2차 루프에서도 해결하지 않는다
                if (_boostPreResolved.Contains(boost)) continue;
                if (IsResolved("boost:" + boost.Uid)) continue;   // v3.15.16 — 1차 루프 해결분은 건너뛴다
                if (ResolveWave1Boost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }
                if (W66BoostEffect(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.15 모조매니아 ★부스트
                if (V311BoostEffect(boost, attackDealtDamage, V311UndefendedThisAttack)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.11 화염 병사
                if (ResolveWave2Boost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.15.7 레드 스컬의 부상 ★부스트 21장
                if (ResolveGmwBoost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.15.11 은하의 수배자들 ★부스트 30장
                if (ResolveMtsBoost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.15.12 매드 타이탄의 그림자 ★부스트 25장
                if (ResolveWave4BBoost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.15.12 네뷸라~비전·더 후드 ★부스트 20장
                if (ResolveSmBoost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // 웨이브5 재검사 C 구간 ★부스트
                if (ResolveNovaBoost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // 웨이브5 재검사 — 전쟁을 배달하다(28024) ★부스트
                if (ResolveV192Boost(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.5 — 캉 ★부스트 10장
                if (W74BoostEffect(boost, attackDealtDamage)) { TryMarkResolved("boost:" + boost.Uid); continue; }   // v3.16.3 — 자기 고립·입담 좋은 용병·버틀러·타불라 라사
                switch (boost.Def.Code)
                {
                    case "01121":   // 무기 상인 — ★: 이 카드를 당신과 교전 상태로 플레이에 놓는다.
                        {
                            // v1.9.1 (원칙 5) — 부스트로 공개된 그 카드 자체를 플레이에 놓는다.
                            // (예전에는 NewCard 복사본을 만들어, 진짜 카드는 버린 더미로 가고 같은 하수인이 둘로 늘었다.)
                            PutMinion(boost, false);   // v3.15.8 — ★부스트: put into play
                            break;
                        }
                    case "01123":   // 음파 폭발 — "If this activation deals damage to you"
                        if (LastAttackDamagedCharacter != null && LastAttackDamagedCharacter == Identity)
                        {
                            Identity.Exhausted = true;
                            Say("음파 폭발(부스트): 히어로가 소진됩니다.");
                        }
                        break;
                    case "01129":   // 라디오액티브 맨
                        if (Hand.Count > 0)
                        {
                            Card lost = Hand[Rng.Next(Hand.Count)];
                            DiscardFromHand(lost, "라디오액티브 맨 (부스트)");
                            Say($"라디오액티브 맨(부스트): 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
                        }
                        break;
                    case "01130":   // 휠윈드
                        DuoHitEachHero(1, "휠윈드 (부스트)");
                        break;
                    case "01131":   // 타이거 샤크
                        AddStatus(Villain, Status.Tough, "강인함");
                        break;
                    case "01132":   // 멜터
                        foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList()) a.Exhausted = true;
                        Say("멜터(부스트): 동료들이 모두 소진됩니다.");
                        break;

                    // ── 울트론 · 모듈 · 네메시스 세트
                    case "01144a":
                    case "01144b":
                    case "01144c":
                    {
                        string type = boost.Def.Code == "01144a" ? "energy" : boost.Def.Code == "01144b" ? "mental" : "physical";
                        string typeKo = type == "energy" ? "에너지" : type == "mental" ? "정신" : "육체";
                        var res = BuildPaymentOptions(null).Where(o => o.Type == type || o.Type == "wild").ToList();
                        bool paid = false;
                        if (res.Count > 0 && !GameEnded)
                        {
                            // v1.8.4 — 제목·본문의 '(부스트)' 표기를 빼고, [mental] 같은 영문 자원 태그는 한국어로 쓴다.
                            var p = new ChoicePrompt
                            {
                                Title = "안드로이드의 효율성",
                                Message = $"{typeKo} 자원을 소모하거나, 덱 맨 위 카드를 뒷면 드론으로 놓습니다.",
                                PreviewCode = boost.Def.Code,
                                CancelLabel = "자원을 쓰지 않는다"
                            };
                            p.Add($"{typeKo} 자원을 소모한다");
                            p.Add("덱 맨 위 카드를 뒷면 드론으로 놓는다");
                            if (Choose(p) == 0)
                            {
                                var req = new PaymentRequest
                                {
                                    Title = "안드로이드의 효율성",
                                    Message = $"{typeKo} 자원 1개를 소모합니다.",
                                    Card = boost.Def,
                                    Cost = 1,
                                    RequireMix = type == "energy" ? "e" : type == "mental" ? "m" : "p",
                                    CancelLabel = "취소"
                                };
                                req.Options.AddRange(res);
                                PaymentResult pay = Pay(req);
                                if (pay != null && !pay.Cancelled && PaymentMeets(req, pay))
                                {
                                    ApplyPayment(pay, 1);
                                    paid = true;
                                    Say("안드로이드의 효율성: 자원을 소모해 막아냅니다.");
                                }
                            }
                        }
                        if (!paid && !GameEnded) PutDroneIntoPlay("안드로이드의 효율성");
                        break;
                    }
                    case "01146":   // 수리 절차 — 교전 중인 [[드론]] 하수인 1명마다 1 치료
                    {
                        int drones = Minions.Count(m => m.EngagedWith == Active && HasTrait(m, "Drone"));
                        if (drones > 0) Heal(Villain, drones);
                        break;
                    }
                    case "01154":   // 충격 폭발
                        foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                        {
                            if (GameEnded) break;
                            DealDamage(a, 1, false, "충격 폭발 (부스트)");
                        }
                        if (!GameEnded) DealDamage(Identity, 1, false, "충격 폭발 (부스트)");
                        break;
                    case "01158":   // 심장 모양 약초
                        AddStatus(Villain, Status.Tough, "강인함");
                        break;
                    case "01164":   // 타이타니아의 분노 — 부스트 카드 1장 추가는 뽑을 때 처리
                        break;
                    case "01168":   // 급강하 습격 — 피해를 입은 아군 캐릭터를 기절시킨다(동료 방어 포함)
                        // 구간3 재검수 — 피해를 입은 아군 캐릭터가 다른 플레이어의
                        // 아이덴티티·동료여도 기절시킨다(활성 플레이어 영역만 보면 빠진다).
                        if (LastAttackDamagedCharacter != null &&
                            Players.Any(pl => pl != null && (pl.Identity == LastAttackDamagedCharacter || pl.Play.Contains(LastAttackDamagedCharacter))))
                            AddStatus(LastAttackDamagedCharacter, Status.Stunned, "기절");
                        break;
                    case "01173":   // 전기 채찍 공격 — "If the villain is making an undefended attack"
                        if (LastBoostKind == BoostKind.Attack && LastAttackFromVillain && LastAttackUndefended)
                        {
                            // 구간3 — 동료 장착 업그레이드 포함, 강제 버리기라 취소로 건너뛸 수 없다.
                            var ups = HoodControlledCards(CardType.Upgrade).Where(c => !c.Def.Permanent).ToList();
                            if (ups.Count > 0)
                            {
                                Card drop = PickCharacter("버릴 업그레이드", ups, true) ?? ups[0];
                                DiscardFromPlay(drop);
                            }
                        }
                        break;
                    case "31031":   // 웨이브5 재검사 — 폭탄 ★: 각 플레이어 간접 피해 1, 피해받은 캐릭터 소진
                        foreach (PlayerState bp in PlayersInPlayerOrder())
                        {
                            if (bp == null || bp.Defeated || GameEnded) continue;
                            var dmgBefore = new Dictionary<Card, int>();
                            using (As(bp))
                            {
                                dmgBefore[Identity] = Identity.Damage;
                                foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally)) dmgBefore[a] = a.Damage;
                                AssignDamage(1, "폭탄 (부스트)");
                                foreach (KeyValuePair<Card, int> kv in dmgBefore)
                                    if (kv.Key.Damage > kv.Value && (kv.Key == Identity || Play.Contains(kv.Key)))
                                        kv.Key.Exhausted = true;
                            }
                        }
                        break;
                    case "31035":   // 웨이브5 재검사 — 샌드맨 ★: 조우 덱 위 7장 버리기
                        W5FSandmanDiscard();
                        break;
                    case "31036":   // 웨이브5 재검사 — 스팟 ★: 당신과 교전 상태로 놓는다
                        PutMinion(boost, false);
                        break;
                    case "21151":   // v3.15.12 니플헤임의 황야 — 승리 영역 부가 음모 수만큼 아이콘(위에서 처리)
                    break;
                case "21122":   // v3.15.12 "나는 불가피하다" — 스톤 덱 맨 위를 부스트처럼(위에서 처리)
                case "21175":   // v3.15.12 무한한 장난
                    break;
                case "24069":   // v3.15.12 합동 작전 — 정예 하수인 수만큼 아이콘(위에서 처리)
                    break;
                case "01178":   // 크리 조종자 — "If the villain is making an undefended attack"
                        if (LastBoostKind == BoostKind.Attack && LastAttackFromVillain && LastAttackUndefended)
                            PlaceThreat(MainScheme, 1, "크리 조종자 (부스트)");
                        break;
                }
                // v3.15.16 — 2차 루프까지 거친 카드는 이번 활성화 해결 완료로 기록한다(인라인
                //   switch 포함). 같은 활성화에서 ResolveBoostEffects를 또 불러도 다시 해결하지 않는다.
                TryMarkResolved("boost:" + boost.Uid);
            }
            // v1.8.9 — 부스트 카드 자신이 플레이 영역이나 조우 덱으로 옮겨진 경우(괴물·고블린 병사 등)는
            // 버리지 않는다. 목적지 판정은 DiscardBoostCards 공용 헬퍼가 맡는다.
            DiscardBoostCards(BoostCards);
            BoostCards.Clear();
            // 구간10 — 취소 상태는 이 활성화까지만. 다음 활성화로 새지 않게 거둔다.
            ClearBoostCancelState();   // 구간22 재검수 E6/P1 — 게임/활성화 단위 취소 상태 정리
            if (_boostFocus != null)
            {
                PopFocus(_boostFocus);
                _boostFocus = null;
                Ui.Refresh();
            }
            // v3.15.12 — 야전 모집(24012) · 그림 형제(24018) ★부스트처럼 '이 활성화가 끝난 뒤'의 지연 효과.
            Wave4BResolvePendingAfterActivation();
            // v3.15.7 — 하이드라 제트 병사(04146) ★부스트: "당신이 히어로 형태라면 이번 활성화 뒤에
            //  빌런이 당신을 공격합니다. 그 공격에는 부스트 카드를 주지 않습니다."
            //  부스트 카드 정리를 끝낸 뒤에 실행해 재진입으로 카드가 남지 않게 한다.
            if (Wave2PendingJetAttacks > 0)
            {
                // 웨이브2 확인 필요 18 — 나온 장수만큼 각각 추가 공격 1회. 횟수를 먼저
                // 비워 중첩 ResolveBoostEffects가 남은 횟수를 가로채지 않게 한다.
                int jetAttacks = Wave2PendingJetAttacks;
                Wave2PendingJetAttacks = 0;
                for (int i = 0; i < jetAttacks; i++)
                {
                    if (GameEnded || Villain == null || Form != Form.Hero) break;
                    Say("하이드라 제트 병사(부스트): 이번 활성화 뒤 빌런이 공격합니다. (부스트 카드 없음)");
                    Wave2SkipBoostForAttack = true;
                    VillainAttacks("하이드라 제트 병사 (부스트)");
                }
            }
            // v3.16.11 — 권력과 퇴폐(49042) ★부스트: 활성화가 끝난 뒤 부스트 없이 재활성화.
            W84ResolvePowerDecadence();
            // 근사 구조 개선 — 죽음은 죽지 않는다(58029) ★부스트: 이번 활성화 뒤 그림 리퍼 활성화.
            W105ResolvePendingGrimReaperBoosts();
        }
        /// <summary>필드에 남겨 둔 부스트 카드(효과 해결이 끝나면 비운다).</summary>
        private Card _boostFocus;

        public void VillainActivation()
        {
            // 모킹버드(04004) 피해 방지 예약은 이 활성화 공격 안에서만 유효하다.
            // 중첩 활성화가 바깥 예약·제시 기록을 덮거나, 이 공격의 예약이
            // 다음 공격으로 새지 않게 스냅샷을 되돌린다.
            var mockingbirdSnap = MockingbirdPreventSnapshot();
            try { VillainActivationCore(); }
            finally { MockingbirdPreventRestore(mockingbirdSnap); }
        }

        private void VillainActivationCore()
        {
            if (W112VillainCannotActivate()) return;   // Wave 11 — 메리 워커(60113b) 장착 빌런은 활성화할 수 없다
            // v3.3 — 시니스터 식스: 빌런이 모두 격파돼 Villain이 null이어도 메인 음모의
            //  매복! 강제 난입은 활성화하려 할 때 발동한다(조기 반환보다 먼저 검사).
            if (IsSinisterSix) SmSinisterSixBeforeVillainActivation();
            if (Villain == null) return;
            // 웨이브7 확인 필요 3 — 격파된 마고그는 활성화하지 않는다(관중 승리만 남음).
            // 그사이 메인 음모 본문이 무효가 됐으면 승리 불가 문구가 사라져 승리한다.
            W66CheckMagogDefeatedWin();
            if (W66MagogDefeated) return;
            string vname = Villain.Def.Ko;
            VillainTempAtkBonus = 0;   // v3.13.3 — 활성화 한정 보정은 활성화마다 초기화한다
            VillainTempSchBonus = 0;
            // v3.9 — 콜로서스 아머 업: 빌런이 활성화하려 할 때 히어로로 전환한다.
            if (W6OfferArmorUp()) vname = Villain.Def.Ko;
            if (GameEnded || Villain == null) return;
            // v3.3 — 거미줄 결박(27006): 적이 활성화하려 할 때 취소.
            bool webCancelled = false;
            if (SmOfferWebBinding(Villain, out webCancelled) && webCancelled) return;
            if (W81FrozenSolidCancelsActivation(Villain)) { Ui.Refresh(); return; }   // Wave 8 — 완전 동결
            if (W93CitizenVActivationIntercept()) { Ui.Refresh(); return; }   // v3.16.14 — 시티즌 V
            Say($"2) {vname} 활성화", Villain);
            // v2.7 — 네뷸라의 [[기법]] '특수'는 활성화를 시작할 때 먼저 처리한다.
            GmwBeforeVillainActivation(Villain, Active);
            // v3.0 — 에보니 모: 활성화할 때 내 플레이 영역의 [[주문]] 카드에서 주문 카운터를 하나씩 제거한다(난입).
            MtsBeforeVillainActivation(Villain, Active);
            if (GameEnded || Villain == null) return;

            // 위험한 사업 — 노먼 오스본 / 그린 고블린 양면 규칙
            if (IsRiskyBusiness && RiskyBusinessActivation()) return;

            bool heroForm = Form == Form.Hero;
            // 스파이럴 [[도주]] 면 강제 난입 — 공격하려 할 때 대신 암약한다(정규 암약 절차를 탄다).
            // 기절 상태면 공격 활성화 자체가 기절 제거로 대체되므로 암약으로 바꾸지 않는다.
            if (heroForm && W66SpiralSchemesInsteadOfAttacking && !Villain.Stunned)
            {
                Say($"{vname}: [[도주]] 면이라 공격 대신 암약합니다.");
                heroForm = false;
            }
            // v3.16.1 — '호프를 붙잡은 자': 약탈자 하수인과 교전 중이면 공격 대신 암약한다.
            if (heroForm && W72VillainMustSchemeInstead())
            {
                Say($"{vname}: 공격하려 할 때 대신 암약합니다.");
                heroForm = false;
            }
            // v3.16.14 — 은신 슈트(50035b): 적이 닉 퓨리를 공격하려 하면 대신 암약한다.
            if (heroForm && !Villain.Stunned && W91StealthSchemesInstead(Villain))
                heroForm = false;
            // Wave 9 — 투명 장비(51019): 빌런이 공격하려 할 때 버리면 대신 암약한다.
            if (heroForm && !Villain.Stunned && W95InvisibilitySchemesInstead(Villain))
                heroForm = false;
            // Wave 10 — 모방 형태(56035): 빌런이 공격하려 할 때 대신 암약한다.
            if (heroForm && !Villain.Stunned && W101ImitationSchemesInstead(Villain, Active)) heroForm = false;
            // Wave 11 — 킹핀(60061): 마야 로페즈 플레이어를 공격하려 하면 대신 암약한다.
            if (heroForm && !Villain.Stunned && W111KingpinSchemesInstead(Villain, Active)) heroForm = false;
            // Wave 11 구간 C — 킹핀 1면(60159a·60160a)은 공격 대신 암약한다.
            if (heroForm && !Villain.Stunned && W113KingpinSide1(Villain) && !IsTextBlanked(Villain)) heroForm = false;

            // ── 일상 형태 = 암약.
            // 공식 룰: 기절은 '공격'만 취소한다. 일상 형태의 암약은 기절과 무관하게 그대로 진행한다(기절도 유지).
            if (!heroForm)
            {
                // v3.16.9 — 템퍼스(45042): 빌런이 암약하려 할 때 버려 활성화를 취소한다.
                if (W82TempusCancelsVillainScheme()) { Ui.Refresh(); return; }
                // Wave 9 — 싸울 준비 완료(52019)·탐사 보도(52024): 혼란 대체보다 먼저.
                if (W96OfferSchemeInterrupt(Villain)) { Ui.Refresh(); return; }
                // 혼란 — 일상 형태에서 암약하려 할 때는 암약 자체를 취소하고 혼란을 제거한다(부스트·위협 없음).
                if (Villain.Confused)
                {
                    Villain.Status &= ~Status.Confused;
                    Say($"{Josa.Iga(vname)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                    Ui.Animate(AnimKind.Status, Villain.Uid, "혼란!");
                    Ui.Animate(AnimKind.Banner, null, "혼란!");
                    Ui.Sound(SoundKind.Thwart);
                    Ui.Refresh();
                    Ui.Pause(360);
                    return;
                }

                W103HornOfProteusSchemes(Villain);   // 구간57 E2 — 프로테우스의 뿔피리(56162) 강제 난입
                W104BeforeVisionActivation(false);   // Wave 10 — 밀도 제어(57050): 암약 전 비실체로
                // 히스테리 — 그린 고블린이 암약하거나 공격할 때 부스트 카드를 1장 더 받는다.
                // v3.10 — 마스터 몰드: 암약할 때 센티넬을 소환하고 이번 활성화의 부스트를 없앤다.
                W94ZemoActivationInterrupt();   // v3.16.14 — 가면 벗음 제모 ★ 강제 난입(부스트 계산 앞)
                W6BeforeVillainScheme();
                int w6SchemeBoost = (W6SkipBoostThisActivation ? 1 : 0);
                W6SkipBoostThisActivation = false;
                // v3.13.2 — 클로(01113~01115)의 추가 부스트는 '공격할 때'만이다. 암약 분기에서는 뺐다.
                // 재검사 — 뒷면 부스트 카드(잔혹한 의도 24029 등)는 다음 활성화가
                //  암약이어도 그 활성화에 공개된다. 전에는 공격 분기에서만 소비됐다.
                int w113Sch = W113BeforeEnemySchemes(Villain);   // Wave 11 구간 C — 킹핀 추가 부스트(부스트 계산 앞)
                // 결정(2026-12-26) — 단수 금지 문구도 전부 금지: 마스터 몰드(w6SchemeBoost)도
                // 기본 1장 차감이 아니라 추가분까지 전부 막는다.
                bool schemeBoostForbidden = W84SkipVillainSchemeBoost || W83SkipBoostNextActivation || w6SchemeBoost > 0;
                int w84SchemeBoostCount = schemeBoostForbidden ? 0 : Math.Max(0, 1 + Wave1ExtraBoostCards() + VillainExtraBoostCards + GmwExtraBoostFor(Villain, Active) + V311VillainExtraBoost(Villain));
                W84SkipVillainSchemeBoost = false;
                W83BeforeVillainScheme(Villain);   // 웨이브8 검수 — 셀레스티얼 갑옷 강제 난입
                int iconsS = DrawBoostCards(w84SchemeBoostCount, vname + " 활성화", BoostKind.Scheme, VillainScheme, boostForbidden: schemeBoostForbidden);
                VillainExtraBoostCards = 0;
                iconsS += SmBoostIconsAfterDraw(vname + " 활성화");   // 베놈: 아이덴티티의 뒷면 부스트도 암약 활성화에 옮긴다
                // v3.15.15 — RRG Scheme 2단계: ★능력은 위협을 놓기(3단계) 전에 해결한다.
                //   (전에는 위협을 놓은 뒤 ResolveBoostEffects로 해결했다. 피해 조건부 ★는
                //    ResolveBoostEffects(false)에서 그대로 처리된다 — 암약은 피해를 주지 않으므로 조건이 안 맞는다.)
                ResolveBoostEffectsPreDamage();
                int threat = Math.Max(0, VillainScheme + iconsS + W99WretchActivationBonus(Villain) + W111EnemySchDelta(Villain) + w113Sch);   // Wave 9 — 비참한 로키 · Wave 11 — 법적 문제 암약 -2 · 구간 C 암약 보정
                threat = OfferEmergencyInterrupt(threat, vname);
                // v3.12 — 사이킥 조작(34017): 이번 활성화는 위협을 놓는 대신 제거한다.
                threat = W63OfferPsychicManipulation(threat, vname + " 암약");
                threat = W91StealthThreatRedirect(Villain, threat);   // v3.16.14 — 은신: 위협 1을 슈트로
                Say($"{vname} 암약 (암약 {VillainScheme} + 부스트 {iconsS} = 위협 {threat})");
                Ui.Animate(AnimKind.Flash, MainScheme.Uid, null);
                Ui.Pause(360);
                PlaceThreat(MainScheme, threat, vname + " 암약", activationThreat: true, sourceCharacter: Villain);   // Wave 11 중앙 검수 — 교통 체증(60189)
                // 2026-12-26 2차 — 빌런 암약의 위협 상승(+N)을 잠깐 보여 준 뒤 하수인 차례로 넘긴다
                // (전에는 바로 다음 하수인의 위협과 같은 순간에 겹쳐 한 덩어리로 올랐다).
                if (!GameEnded) Ui.Pause(460);
                int w10PlacedThreat = LastPlacedThreatAmount;   // Wave 10 — 다크포스(56196) 판정용
                GmwAfterVillainSchemed();   // v2.7 — 드랭 (I·II)이 암약하면 바둔 함선 충전
                GmwAfterVillainActivated(); // 웨이브3 재검사 — 드랭 (III)은 암약 활성화 뒤에도 충전(전에는 공격만)
                MtsAfterVillainSchemed(Villain);   // v3.0 헬라의 왕관
                W113AfterEnemySchemes(Villain);   // Wave 11 구간 C — 마스터 키·얼음처럼 차가운(부스트 카드 정리 전)
                // 구간54 E1 — ResolveBoostEffects가 부스트 목록을 비우므로 개구쟁이 로키
                // 강제 반응용으로 해결 전 목록을 찍어 둔다.
                var w99RascalBoosts = BoostCards.ToList();
                ResolveBoostEffects(false);
                W112AfterVillainSchemes();   // Wave 11 — 일렉트로 충전 카운터·손상된 척추 피해 제거/뒤집기
                V192AfterEnemyActivation(Villain);
                AfterVillainSchemed();
                W99AfterVillainSchemes();   // Wave 9 — 왕관 강제 반응
                W103AfterLeaderSchemes(w10PlacedThreat);   // Wave 10 — 다크포스(56196)
                W114AfterVillainSchemes(w10PlacedThreat);  // Wave 11 구간 D — 함정 수사(61024) 일상 반응
                W104AfterLeaderSchemes();   // Wave 10 — 집중된 분노(57008) 버리기
                W99RascalBoostCheck(w99RascalBoosts);   // 구간54 E1~E3 — 개구쟁이 로키
                W72AfterVillainSchemed();   // 웨이브7 검수 B — 노출된 저거너트 강제 반응
                W83AfterVillainSchemeHook(Villain);   // 웨이브8 검수 — 프렐레이트 갑옷·사이버패스·기사 카운터
                W6SabretoothAfterActivation(Villain);   // v3.10 세이버투스 — 활성화 뒤 회복
                // v3.7 (4-3) — 인피니티 건틀렛: 빌런이 암약으로 활성화한 뒤에도 스톤의 '특수'를 처리한다.
                if (!GameEnded) MtsResolveGauntlet();
                HoodAfterVillainActivated(Villain);   // v3.1 확립된 지배력(24007)
                HoodVillainSpecialFoulPlay("더 후드 (특수)");   // v3.5 반칙 — 빌런 활성화
                HoodAfterEnemyActivated(Villain, false);   // v3.1 그림 형제 계열 장착
                V311AfterVillainAttack(Villain, false);   // v3.11 최고 전략가 정리
                // 웨이브2 재검사 — 업소빙 맨 (III) 강제 반응은 "활성화한 뒤"라 암약 활성화 뒤에도 발동한다
                //   (전에는 공격 분기에서만 불려 일상 형태에서는 빠졌다).
                Wave2AfterVillainActivation();
                MtsAfterVillainActivationEnd();   // v3.15.12 스톤의 지배자(21119) 정리
                // 웨이브5 재검사 C — 베놈 고블린·고급 글라이더는 암약 활성화 뒤에도 발동한다.
                if (!GameEnded) SmVenomGoblinAfterActivation();
                if (!GameEnded) SmAfterVillainActivatedScheme(vname);
                W66SpiralAfterActivation();   // 스파이럴 [[궁지]] 면 — 활성화 뒤 순간이동 카운터
                W81AfterEnemyActivation(Villain);   // Wave 8 — 동상 회수
                W93AfterVillainActivation();   // v3.16.14 — 나노봇(50116)
                W114AfterVillainActivates(Active);   // Wave 11 구간 D — "이제 열받았어!"(61012) 강제 반응
                Ui.Refresh();
                return;
            }

            // ── 히어로 형태 = 공격. 기절은 공격만 취소한다.
            // 27181 밀고자는 맞는다 — AttackPlayer 진입부에서 가로챈다(부스트·기절·거미줄 포획 뒤).
            if (Villain.Stunned)
            {
                Villain.Status &= ~Status.Stunned;
                Say($"{Josa.Iga(vname)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "기절!");
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }

            Card web = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "01009");
            if (web != null)
            {
                TryWebTrap(Villain);
                return;
            }
            W104BeforeVisionActivation(true);   // Wave 10 — 밀도 제어(57050): 공격 전 고밀도로
            W94ZemoActivationInterrupt();   // v3.16.14 — 가면 벗음 제모 ★ 강제 난입(부스트 계산 앞)

            int w113Atk = W113BeforeEnemyAttack(Villain);   // Wave 11 구간 C — 킹핀 추가 부스트/압살·선두 원거리(부스트 계산 앞)
            // 웨이브8 검수 A — 기사 배반 부스트: 그 활성화에는 부스트 카드를 주지 않는다.
            bool villainAttackBoostForbidden = W83SkipBoostNextActivation;   // 결정(2026-12-26) 전부 금지
            int boostCount = villainAttackBoostForbidden ? 0
                : 1 + ExtraBoostCards() + Wave1ExtraBoostCards() + VillainExtraBoostCards + GmwExtraBoostFor(Villain, Active) + V311VillainExtraBoost(Villain) + W112VillainAttackExtraBoost();   // Wave 11 — 판돈 올리기·전기 충전 추가 부스트
            VillainExtraBoostCards = 0;

            // v3.9 — 위상 상태와 혼란(32036): 장착된 적이 공격하려 하면 이 카드를 버리고 혼란시킨다.
            if (W6PhasedAndConfusedCancels(Villain)) { Ui.Refresh(); return; }

            // 코어 확인 필요 정리 — 스파이더센스는 부스트 카드를 받기 전에 해결한다(위 헬퍼 주석).
            if (OfferSpiderSenseInterrupt()) { Ui.Refresh(); return; }   // 휘감는 촉수 — 공격 취소
            if (GameEnded) return;
            // 구간5 재검수 — 모킹버드도 개시 시점에 제시한다(울트론 드론 배치·캉 선택·
            // 약탈자 난입·선제타·샌드맨 간접 공격보다 먼저).
            // 2026-12-24 사용자 정정 — 모킹버드는 공격 취소가 아니라 이 공격의 모든
            // 피해 방지다. 사용해도 공격은 그대로 진행된다: 부스트 공개·해결, 방어자
            // 선언, 방어되지 않은 공격 판정, 공격 뒤 반응, 활성화 뒤 정리(인피니티
            // 건틀렛·동상 회수·확립된 지배력 등) 전부 정상 처리하고 피해만 0이 된다.
            // 옛 구간21·23 재검수(건틀렛·확립된 지배력 미처리)는 이 정정으로 폐기됐다.
            if (!W72VillainAttackHitsHope())
                OfferMockingbirdAtInitiation(Villain);

            // 울트론 (II) — 공격할 때 덱 맨 위 카드를 드론으로 놓고, 교전 중인 드론 1명당 공격력 +1
            int droneAtkBonus = UltronPreAttackDroneBonus(vname);

            W83BeforeVillainAttack(Villain);   // 웨이브8 검수 — 다크 비스트 특수·셀레스티얼 무기·어마어마한 힘
            Card w111VillainAttacker = Villain;
            PlayerState w111Redirected = W111OfferEnemyAttackInterrupts(Villain, Active);   // Wave 11 — 주목 끌기·강력한 펀치·홀로 맞서기·예민한 청각(부스트 공개 전)
            if (GameEnded || Villain == null) { ClearPendingDefenseLabelPreAttack(w111VillainAttacker); W111RestoreHearingRedirect(w111VillainAttacker); return; }
            // 구간5B — 부스트는 방어자 선언·전문 방어 결정 뒤에 공개한다(지연 등록).
            int boostCountDeferred = boostCount;
            int droneBonusDeferred = droneAtkBonus;
            DeferAttackBoost(Villain, boostCountDeferred, () => DrawBoostCards(boostCountDeferred, vname + " 활성화", BoostKind.Attack, VillainAtk + droneBonusDeferred, boostForbidden: villainAttackBoostForbidden)
                + SmBoostIconsAfterDraw(vname + " 활성화"), villainAttackBoostForbidden);   // 베놈: 아이덴티티의 뒷면 부스트 카드

            // v3.15.15 — 유전자 치료의 관통 강인함 벗기기는 StrikeTarget에서 최종 피해 확정 뒤에 한다
            //   (RRG Piercing: 0피해면 벗기지 않는다. EnemyAttackHasPiercing 참조).
            bool overkill = W63HasGeneTherapy(Villain) || Villain.Attachments.Any(a => a.Def.Code == "01099") ||
                            Villain.Attachments.Any(a => a.Def.Code == "16110" && a.Counters > 0 && !IsTextBlanked(a)) ||   // v2.7 광신
                            Villain.Attachments.Any(a => a.Def.Code == "21103" && !IsTextBlanked(a)) ||   // v3.0 프록시마의 창
                            W6HasUnstoppable(Villain) ||                              // v3.9 멈출 수 없는 힘
                            V311VillainAttackOverkill(Villain) ||                      // v3.11 미래 무기(11015)
                            W6BoostGrantsOverkill() ||                                // v3.9 저거너트 ★부스트
                            W66EnemyAttacksOverkill ||                                 // v3.15 와일드 와일드 모조(서부극)
                            Wave4BBoostGrantsOverkill() ||                                // v3.15.12 전면 분쇄(24054) ★부스트
                            Villain.Attachments.Any(a => a.Def.Code == "27147" && !IsTextBlanked(a)) ||         // 웨이브5 재검사 C — 팔 대포 압살
                            Villain.Attachments.Any(a => a.Def.Code == "27078" && a.Counters > 0) ||  // 이제 화났어! 압살
                            (IsSandmanScenario && Villain.Def.Code == "27063");            // 샌드맨 (III) 모래 파도 압살
            if (overkill) Say("★ 돌진: 이번 공격은 압살을 얻습니다.");
            // v3.15.15 — 저거너트 ★부스트의 관통 벗기기도 StrikeTarget에서 한다(위와 같은 이유).

            bool attacked = true;
            // v3.15.10 — 캉 (I)·(III) 강제 난입: "캉이 당신을 공격할 때, 메인 음모에 위협 1을 놓거나
            //  이번 공격에 공격 +2를 받는다." (기절이면 위 기절 검사에서 이미 돌아간다.)
            int kangAtk = (Villain != null && Villain.Def != null && IsKang) ? V192KangAttackChoice() : 0;
            // 웨이브7 검수 B — 약탈자 빌런 강제 난입이 빌런 단계 활성화에서는 빠져 있었다.
            int w72MarauderAtk = W72MarauderAttackInterrupt(Villain, vname + " 활성화");
            overkill = overkill || EnemyAttackHasOverkill(Villain);
            int dmg = Math.Max(0, VillainAtk + droneAtkBonus + SmTakeAttackBonus() + kangAtk + w72MarauderAtk + W99WretchActivationBonus(Villain) + W111EnemyAtkDelta(Villain) + w113Atk);   // 구간5B — 부스트 아이콘은 공개 시점에 더한다
            dmg = Wave3OfferVillainAttackInterrupts(dmg, Villain);   // v3.15.11 제압(19018) — 적이 공격을 개시할 때
            // 구간35 E3 — 선제 공격은 부스트 공개 지점(RevealPendingAttackBoost)에서 제시한다.
            // 스파이더센스(01001a·20009)는 위에서 부스트 전에 이미 해결했다.
            int before = Identity.Damage;
            MachineGunDamageToIdentityThisAttack = 0;
            var w66VillainAttackSnapshot = SnapshotFriendlyCharacterDamage();   // 39027 메이저 도모 피해량
            // 모킹버드 예약은 이 공격의 피해 분기 안에서만 이어받을 수 있다.
            BeginMockingbirdClaimScope();
            try
            {
            // 2026-12-29 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the indirect
            //   damage is dealt during step four of the enemy activation (after players have the opportunity
            //   to defend against the attack)." 샌드맨 (I)(II) '모래 폭격'(27061·27062) 같은 빌런 간접 공격과
            //   ★부스트 27122 전환도 방어 선언을 건너뛰거나 방어를 되돌리지 않는다. 일반 빌런 공격과 같은
            //   방어 흐름(방어 선택 → 부스트 공개 → 기본 방어면 DEF 차감 → 남은 피해만 간접 배정)을 타고,
            //   AttackPlayerCore가 공격자의 규칙을 보고 _indirectAttackToAssign을 세운다.
            //   (III) '모래 파도'는 간접이 아니라 압살이다(위 overkill 판정).
            // 웨이브4 재검사 C — 건틀렛(21129)은 활성화 뒤 강제 반응이라 부스트 ★ 해결 뒤에
            //   처리한다(매드 타이탄 부스트로 놓인 스톤도 그때 함께 해결돼야 한다).
            MtsDeferGauntlet = true;
            // 웨이브7 검수 C — 시니스터의 최후 (3B): 활성화 공격도 호프를 향한다(방어 가능).
            Card w72Target = w111Redirected == null && W72VillainAttackHitsHope() ? W72Hope : null;   // 잔존 근사 23 — 청각 전환이 호프 대상보다 우선
            if (w72Target != null) Say($"{Josa.Iga(vname)} 호프 서머스를 공격합니다.");
            // 웨이브5 재검사 C — 27122 ★부스트 전환은 부스트 공개 지점(RevealPendingAttackBoost)에서 판정한다.
            //   여기까지 남아 있는 값은 부스트가 이미 공개된 레거시 경로일 때만 쓰인다 — 이번 공격만의 표시로 소비하고
            //   공격이 끝나면 되돌린다.
            bool preConvertedIndirect = SmBoostIndirectAttack;
            SmBoostIndirectAttack = false;
            bool prevIndirectAssign = _indirectAttackToAssign;
            Card prevIndirectAssigner = _indirectAttackAssigner;
            if (preConvertedIndirect) { _indirectAttackToAssign = true; _indirectAttackAssigner = Villain; }
            try { AttackPlayer(dmg, overkill, false, vname, true, Villain, w72Target); }
            finally
            {
                MtsDeferGauntlet = false;
                _indirectAttackToAssign = prevIndirectAssign;
                _indirectAttackAssigner = prevIndirectAssigner;
            }
            if (w72Target != null) W72CheckHope();
            }
            finally { EndMockingbirdClaimScope(); }
            // 샌드맨 (I)(II) '모래 폭격': 아이덴티티가 이 공격으로 피해를 받았으면 밀려드는 모래.
            // 모킹버드·방어·간접 배정으로 아이덴티티가 피해를 받지 않았으면 발동하지 않는다.
            if (IsSandmanScenario && Villain != null &&
                (Villain.Def.Code == "27061" || Villain.Def.Code == "27062") &&
                Identity != null && Identity.Damage > before && !GameEnded)
                SmSurgingSands("모래 폭격");
            // 샌드맨 (III): 아이덴티티가 이 공격으로 피해를 받았으면 밀려드는 모래.
            // 모킹버드로 피해가 방지됐으면 피해를 받지 않았으므로 발동하지 않는다.
            if (IsSandmanScenario && Villain != null && Villain.Def.Code == "27063"
                && Identity != null && Identity.Damage > before && !GameEnded)
                SmSurgingSands("모래 파도");
            W6AfterEnemyAttack(Villain);   // v3.9 — 멈출 수 없는 힘은 공격이 끝나면 버린다.
            W63AfterEnemyAttackGeneTherapy(Villain);   // v3.12 유전자 치료
            bool dealt = Identity != null && Identity.Damage > before;
            int w66AttackDamage = W66SnapshotDamageDealt(w66VillainAttackSnapshot);   // 부스트 ★ 해결 전
            V311UndefendedThisAttack = LastDefender == null;
            // 구간54 E1 — ResolveBoostEffects가 부스트 목록을 비우므로 개구쟁이 로키
            // 강제 반응용으로 해결 전 목록을 찍어 둔다.
            var w99RascalAttackBoosts = BoostCards.ToList();
            ResolveBoostEffects(dealt);
            W112AfterVillainAttack();   // Wave 11 — 판돈 올리기 정리·에너지 개틀링건 재공격·해머헤드 기절
            W111AfterEnemyAttack(Villain);   // Wave 11 — 청각 보정 해제(간접 경로 포함)
            W99RascalBoostCheck(w99RascalAttackBoosts);   // 구간54 E1~E3 — 개구쟁이 로키
            W72AfterVillainAttack();   // 웨이브7 검수 C — 던져진 물체(40157)
            if (!GameEnded) MtsResolveGauntlet();   // 웨이브4 재검사 C — 부스트 해결 뒤
            // 동력 건틀릿(04074)은 공격 피해 기준 — 기관총(04064) 간접 피해만 받았으면 발동하지 않는다.
            Wave2AfterVillainAttack(Identity != null && Identity.Damage - before > MachineGunDamageToIdentityThisAttack);
            W83AfterVillainAttack(Villain);   // v3.16.10 — 아포칼립스의 네 기사 강제 반응 · 다크 비스트 배경 특수 · 셀레스티얼
            V311AfterVillainAttack(Villain, dealt);   // v3.11 미래 무기 · 최고 전략가
            V192AfterEnemyActivation(Villain);
            AfterVillainAttackWave1(dealt, vname);
            MtsAfterVillainActivationEnd();   // v3.15.12 스톤의 지배자(21119) 정리
            // 앙갚음(19007)은 AttackPlayer 안에서 모든 빌런 공격 뒤에 제시된다.
            MtsAfterVillainActivatedAttack(Villain);
            SmSinisterSixAfterAttack(Villain, dealt);   // v3.3 활성 카운터 이동
            W6AfterVillainAttackedResponse(Villain, dealt);   // v3.10 매그니토 자석 카운터 · 맨션 어택 반응
            if (!GameEnded && LastAttackTargetedYou) W65OfferBishop();   // 구간35 P4 — 실제로 당신을 공격한 경우만. 웨이브6 검수 — 비숍(37011) 에너지 카운터
            W66AfterVillainAttack(dealt, w66AttackDamage);   // v3.15 마고그 · 메이저 도모
            W66SpiralAfterActivation();   // 스파이럴 [[궁지]] 면 — 활성화 뒤 순간이동 카운터
            W81AfterEnemyActivation(Villain);   // Wave 8 — 동상 회수
            W93AfterVillainActivation();   // v3.16.14 — 나노봇(50116)
            W6SabretoothAfterActivation(Villain);             // v3.10 세이버투스 — 활성화 뒤 회복
            if (GameEnded) { W111RestoreHearingRedirect(Villain); return; }   // 잔존 근사 23
            SmVenomGoblinAfterActivation();             // v3.3 도시 감염
            SmAfterVillainAttackedPlayer(dealt, vname); // v3.3 폭탄·고급 글라이더·이제 화났어!
            HoodAfterVillainActivated(Villain);   // v3.1 확립된 지배력(24007)
            HoodVillainSpecialFoulPlay("더 후드 (특수)");   // v3.5 반칙 — 빌런 활성화
            HoodAfterEnemyActivated(Villain, dealt, true);   // v3.1 그림 형제 계열 장착

            // 울트론 (I) — 공격한 뒤: 메인 음모에 위협 1 또는 드론
            UltronAfterAttackResponse();

            // v1.9.0 — 업소빙 맨 (III) 등 활성화 뒤 강제 반응
            Wave2AfterVillainActivation();
            GmwAfterVillainActivated();   // v3.15.11 — 드랭 (III): 활성화한 뒤 바둔 함선 충전

            // 돌진은 실제로 공격이 일어났을 때만, 그 공격이 끝난 뒤 버린다.
            if (attacked && Villain != null && Villain.Attachments.Any(a => a.Def.Code == "01099"))
            {
                Card charge = Villain.Attachments.First(a => a.Def.Code == "01099");
                Villain.Attachments.Remove(charge);
                ToEncounterDiscard(charge);
                Say("돌진을 버립니다.");
            }
            Ui.Refresh();
            // v2.7 — 광신(16110): 공격이 끝날 때 분노 카운터 1개 제거.
            if (Villain != null)
            {
                Card fan = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "16110" && a.Counters > 0 && !IsTextBlanked(a));
                if (fan != null)
                {
                    fan.Counters--;
                    Say($"광신: 분노 카운터 1개 제거 (남은 {fan.Counters})");
                    // 구간15 E6 — Uses: 마지막 카운터를 제거하면 버린다.
                    if (fan.Counters <= 0) DiscardFromPlay(fan, "광신 분노 소진");
                }
            }
            W114AfterVillainActivates(Active);   // Wave 11 구간 D — "이제 열받았어!"(61012) 강제 반응
            W111RestoreHearingRedirect(Villain);   // 잔존 근사 23 — 청각 대상 전환 복원
        }

        /// <summary>
        /// v3.15.5 — 울트론 (II) 강제 난입: 공격 직전 덱 맨 위 카드를 뒷면 드론으로 놓고,
        /// 그 드론 수만큼 이번 공격 공격력 +1 을 돌려준다.
        /// 활성화 공격과 카드 효과 공격(습격·협공 등) 모두 같은 절차를 쓴다.
        /// </summary>
        /// <summary>특정 플레이어와 교전 중인 [[드론]] 하수인 수(뒷면 드론 + 고급 울트론 드론).</summary>
        public int EngagedDroneCount(PlayerState p)
        {
            return Minions.Count(m => m.EngagedWith == p && HasTrait(m, "Drone"));
        }

        private int UltronPreAttackDroneBonus(string vname)
        {
            AttackDroneBonusBase = -1;   // v3.12.1 — 울트론 (II) 가 아니면 재계산하지 않는다
            AttackDroneBonusPlayer = null;
            if (Villain == null || Villain.Def == null || Villain.Def.Code != "01135") return 0;
            PutDroneIntoPlay("울트론 (II)");
            // 원문 "+1 ATK for each [[Drone]] minion engaged with you" — 다른 플레이어의 드론은 세지 않는다.
            int n = EngagedDroneCount(Active);
            AttackDroneBonusBase = n;   // v3.12.1 — 공격 중 드론 수 변화 재계산 기준
            AttackDroneBonusPlayer = Active;
            Say($"울트론 (II): 교전 중인 드론 {n}명 → 이번 공격 공격력 +{n}");
            return n;
        }

        /// <summary>
        /// v3.15.5 — 울트론 (I) 강제 반응: 울트론이 공격한 뒤 메인 음모에 위협 1 또는 뒷면 드론.
        /// 활성화 공격 분기에만 있던 것을 빼내, 조우 카드가 일으킨 공격(습격·협공 등)에서도 발동한다.
        /// </summary>
        public void UltronAfterAttackResponse()
        {
            if (GameEnded || Villain == null || Villain.Def == null || Villain.Def.Code != "01134") return;
            ChoicePrompt p = new ChoicePrompt
            {
                Title = "울트론 (I)",
                Message = "강제 반응: 메인 음모에 위협 1을 놓거나, 덱 맨 위 카드를 뒷면 드론으로 놓습니다.",
                PreviewCode = "01134",
                Cancelable = false   // 코어 검수 A — 강제 반응이라 취소로 회피할 수 없다
            };
            p.Add("메인 음모에 위협 1을 놓는다");
            p.Add("덱 맨 위 카드를 뒷면 드론으로 놓는다");
            if (Choose(p) == 0) PlaceThreat(MainScheme, 1, "울트론 (I)");
            else PutDroneIntoPlay("울트론 (I)");
        }

        /// <summary>빌런이 암약할 때 비상사태(난입)를 제안한다.</summary>
        public int OfferEmergencyInterrupt(int threat, string vname)
        {
            // 같은 타이밍에 쓸 수 있는 난입 카드가 남아 있으면 이어서 계속 묻는다(v1.8.2).
            int guard = 0;
            while (threat > 0 && guard++ < 8)
            {
                List<Card> emergencies = UsableInterrupts(InterruptContext.Scheme, threat);
                if (emergencies.Count == 0) break;
                ChoicePrompt p = new ChoicePrompt
                {
                    Title = "난입!",
                    PreviewCode = "01085",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다",
                    // v1.9.9 — 한 장씩 묻지 않고, 쓸 수 있는 난입 카드를 한 창에 모아
                    //   클릭으로 여러 장을 고른 뒤 [사용] 한 번으로 쓴다.
                    AllowMulti = true
                };
                foreach (Card ev in emergencies)
                    p.Add("사용한다", ev);
                int pick = Choose(p);

                // 고른 카드들 — 여러 장이면 그 수만큼 위협 1씩 줄인다.
                var chosen = new List<Card>();
                if (p.HasMultiPick)
                {
                    foreach (int idx in p.MultiPicked)
                    {
                        if (idx < 0 || idx >= p.Options.Count) continue;
                        Card c = p.Options[idx].Tag as Card;
                        if (c != null && Hand.Contains(c) && !chosen.Contains(c)) chosen.Add(c);
                    }
                }
                else if (pick >= 0 && pick < p.Options.Count)
                {
                    Card c = p.Options[pick].Tag as Card;
                    if (c != null && Hand.Contains(c)) chosen.Add(c);
                }
                if (chosen.Count == 0)
                {
                    // 화면에서 카드를 찾지 못한 경우(예전 경로) — 첫 장으로 진행한다.
                    if (pick < 0) break;
                    chosen.Add(emergencies[0]);
                }

                int used = 0;
                foreach (Card usedCard in chosen)
                {
                    if (threat <= 0) break;
                    if (Hand.Contains(usedCard)) DiscardFromHand(usedCard);
                    // 코어 재검사 — 비상사태는 Interrupt (thwart)라 혼란 상태면
                    // 첫 장은 혼란 제거로 대체되고 위협은 줄지 않는다.
                    if (Identity != null && Identity.Confused)
                    {
                        Identity.Status &= ~Status.Confused;
                        Say("비상사태: 혼란 상태라 위협을 줄이지 못하고 혼란만 제거합니다.");
                        Ui.Animate(AnimKind.Status, Identity.Uid, "혼란!");
                        continue;
                    }
                    threat = Math.Max(0, threat - 1);
                    used++;
                }
                Say($"비상사태! 위협 {used} 감소 (남은 {threat})");
                Ui.Refresh();
                Ui.Pause(200);
            }
            return threat;
        }

        /// <summary>프로그램 송신기 — 울트론이 암약한 뒤 각 부가 음모에 위협 1.</summary>
        private void AfterVillainSchemed()
        {
            if (GameEnded || Villain == null) return;
            Card pt = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "01141");
            if (pt == null) return;
            // 코어 검수 B — 음모마다 별도 배치라 PlaceThreat 를 음모별로 한 번씩만 거친다
            // (같은 배치에 난입 창이 겹쳐 열리지 않게; 이의 있습니다는 라운드당 1회 제한이 막는다).
            foreach (Card s in VisibleSideSchemes()) // 구간11 재검수 B: 각 부가 음모(3B 제외)
            {
                if (GameEnded) break;
                if (!SideSchemes.Contains(s)) continue;
                Say($"프로그램 송신기: {s.Name}에 위협 1");
                PlaceThreat(s, 1, "프로그램 송신기");
            }
        }

        /// <summary>조우 카드로 인한 빌런 암약(전진 등) — 정식 암약과 같은 절차를 탄다.
        /// v3.15.23 — 활성화 측정 프레임(과신 02031)을 열고 닫는다.</summary>
        public void VillainScheming(string source, int schBonus = 0)
        {
            BeginActivationMeasure();
            try { VillainSchemingCore(source, schBonus); }
            finally { EndActivationMeasure(); }
        }

        private void VillainSchemingCore(string source, int schBonus = 0)
        {
            // 정리 2단계 묶음3 B13 — "이 활성화에는 부스트 카드를 주지 않는다"는
            // 공격·암약 모두에 걸린다. 진입에서 소비해 혼란 취소 시에도 새지 않게 한다.
            bool skipBoost = SkipBoostForScheme;
            SkipBoostForScheme = false;
            LastVillainSchemeMade = false;
            if (GameEnded || Villain == null) return;
            if (W112VillainCannotActivate()) return;   // Wave 11 — 메리 워커(60113b) 장착 빌런은 활성화할 수 없다
            // 구간25 재검수 — 카드 효과 암약도 활성화다: 거미줄 결박(27006)·완전 동결(46007) 창을 연다.
            bool webCancelledScheme = false;
            if (SmOfferWebBinding(Villain, out webCancelledScheme) && webCancelledScheme) return;
            if (W81FrozenSolidCancelsActivation(Villain)) { Ui.Refresh(); return; }
            // 웨이브3 GMW 재검사 — 네뷸라 기법 '특수'는 카드 효과 암약에서도 처리한다(혼란 판정보다 먼저).
            GmwBeforeVillainActivation(Villain, Active, 2);
            if (GameEnded || Villain == null) return;
            // 구간43 근사 A1 — 템퍼스(45042): 카드 효과로 빌런이 암약하려 할 때도 취소 창을 연다.
            if (W82TempusCancelsVillainScheme()) { Ui.Refresh(); return; }
            // Wave 9 — 싸울 준비 완료(52019)·탐사 보도(52024): 카드 효과 암약에도 난입한다.
            if (W96OfferSchemeInterrupt(Villain)) { Ui.Refresh(); return; }
            // 혼란을 가장 먼저 확인한다 — 암약을 통째로 취소하고 혼란을 제거한다(부스트·위협 없음).
            // v3.13.3 — 위험한 사업의 "would scheme … instead"(광기 카운터 제거)보다 혼란이 먼저다.
            if (Villain.Confused)
            {
                Villain.Status &= ~Status.Confused;
                Say($"{Josa.Iga(Villain.Name)} 혼란 상태라 암약하지 못합니다. ({source}, 혼란 제거)");
                Ui.Animate(AnimKind.Banner, null, "혼란!");
                Ui.Sound(SoundKind.Thwart);
                Ui.Refresh();
                Ui.Pause(300);
                return;
            }
            LastVillainSchemeMade = true;   // 혼란 취소를 지나 활성화가 성립했다
            // 구간59 E2 — 카드 효과 암약도 활성화다(RRG ACTIVATION): 밀도 제어(57050) 강제 난입.
            W104BeforeVisionActivation(false);
            W103HornOfProteusSchemes(Villain);   // 구간57 E2 — 프로테우스의 뿔피리(56162) 강제 난입
            // 위험한 사업 — 그린 고블린은 암약하는 대신 광기를 제거한다.
            if (IsGoblinSide)
            {
                int n = Villain.Def.Code == "02003b" ? 2 : 1;
                Say($"{source}: 그린 고블린은 암약하는 대신 광기 카운터 {n}개를 제거합니다.");
                RemoveMadness(n);
                Ui.Refresh();
                return;
            }
            if (Villain.Stunned)
            {
                Say($"{Josa.Eun(Villain.Name)} 기절 상태지만 암약은 기절과 무관하게 진행됩니다.");
            }
            // 웨이브4 재검사 C — 카드 효과 암약도 활성화다: 스톤의 지배자(21119) 격발.
            MtsBeforeVillainActivation(Villain, Active, 2);
            if (GameEnded || Villain == null) return;
            // 히스테리(02020)·뒷면 부스트 카드(청부업자·위협)도 암약 활성화에 적용된다.
            // 웨이브2 재검사 — 최고 전략가(04134)도 카드 효과 암약 활성화에 적용된다.
            // 웨이브3 GMW 재검사 — 로난 추가 부스트도 카드 효과 암약에 붙는다.
            W94ZemoActivationInterrupt();   // v3.16.14 — 가면 벗음 제모 ★ 강제 난입(부스트 계산 앞)
            W83BeforeVillainScheme(Villain);   // 웨이브8 검수 — 카드 효과 암약도 강제 난입
            int w113Sch = W113BeforeEnemySchemes(Villain);   // Wave 11 구간 C — 킹핀 추가 부스트(부스트 계산 앞)
            int icons = DrawBoostCards(skipBoost ? 0 : 1 + Wave1ExtraBoostCards() + VillainExtraBoostCards + V311VillainExtraBoost(Villain) + GmwExtraBoostFor(Villain, Active), source, BoostKind.Scheme, VillainScheme + schBonus, boostForbidden: skipBoost);
            VillainExtraBoostCards = 0;
            if (skipBoost) Say("이번 활성화에는 부스트 카드를 주지 않습니다.");
            icons += SmBoostIconsAfterDraw(source);   // 베놈: 아이덴티티의 뒷면 부스트도 암약 활성화에 옮긴다
            // v3.15.15 — RRG Scheme 2단계: ★능력은 위협을 놓기 전에 해결한다(위 VillainActivation 암약 분기와 같은 이유).
            ResolveBoostEffectsPreDamage();
            int threat = Math.Max(0, VillainScheme + schBonus + icons + W99WretchActivationBonus(Villain) + W111EnemySchDelta(Villain) + w113Sch);   // Wave 9 — 비참한 로키 · Wave 11 — 법적 문제 암약 -2 · 구간 C 암약 보정
            threat = OfferEmergencyInterrupt(threat, Villain.Def.Ko);
            threat = W63OfferPsychicManipulation(threat, source);   // v3.12 사이킥 조작
            threat = W91StealthThreatRedirect(Villain, threat);   // v3.16.14 — 은신: 위협 1을 슈트로
            Say($"{source}: {Villain.Name} 암약 (암약 {VillainScheme + schBonus} + 부스트 {icons} = 위협 {threat})");
            PlaceThreat(MainScheme, threat, source, activationThreat: true, sourceCharacter: Villain);   // Wave 11 중앙 검수 — 교통 체증(60189)
            if (!GameEnded) Ui.Pause(420);   // 2026-12-26 2차 — 위협 상승(+N) 배지가 보이도록 잠깐 멈춘다
            int w10PlacedThreat = LastPlacedThreatAmount;   // Wave 10 — 다크포스(56196) 판정용
            // 웨이브4 재검사 D — 헬라의 왕관(21147)은 카드 효과 암약 뒤에도 발동한다.
            MtsAfterVillainSchemed(Villain);
            // 웨이브3 재검사 — 카드 효과 암약(전진 등)도 드랭의 강제 반응을 일으킨다.
            GmwAfterVillainSchemed();
            GmwAfterVillainActivated();
            W113AfterEnemySchemes(Villain);   // Wave 11 구간 C — 마스터 키·얼음처럼 차가운(부스트 카드 정리 전)
            ResolveBoostEffects(false);
            W112AfterVillainSchemes();   // Wave 11 — 일렉트로 충전 카운터·손상된 척추 피해 제거/뒤집기
            AfterVillainSchemed();
            W99AfterVillainSchemes();   // Wave 9 — 왕관 강제 반응
            W103AfterLeaderSchemes(w10PlacedThreat);   // Wave 10 — 다크포스(56196)
            W114AfterVillainSchemes(w10PlacedThreat);  // Wave 11 구간 D — 함정 수사(61024) 일상 반응
            W104AfterLeaderSchemes();   // Wave 10 — 집중된 분노(57008) 버리기
            W72AfterVillainSchemed();   // 구간39 E3 — 노출된 저거너트 강제 반응(카드 효과 암약도)
            W83AfterVillainSchemeHook(Villain);   // 웨이브8 검수 — 카드 효과 암약 뒤 강제 반응·기사 카운터
            DiscardMasterStrategist(Villain);   // 웨이브2 재검사 — 최고 전략가(04134) 활성화 뒤 버림
            // 웨이브4 재검사 C — 건틀렛 강제 반응 + 스톤의 지배자 버림(활성화 끝).
            if (!GameEnded) MtsResolveGauntlet();
            MtsAfterVillainActivationEnd();
            Wave2AfterVillainActivation();   // 웨이브2 재검사 — 카드 효과 암약도 활성화다(업소빙 맨 III)
            // 구간23 E8 — 카드 효과로 인한 빌런 암약도 활성화라 확립된 지배력(24007)이 발동한다.
            if (!GameEnded && Villain != null) HoodAfterVillainActivated(Villain);
            HoodAfterEnemyActivated(Villain, false);   // 재검사 — 그림 형제 계열 장착(24019~24022)
            W66SpiralAfterActivation();   // 스파이럴 [[궁지]] 면 — 카드 효과 암약도 활성화다
            if (!GameEnded) W114AfterVillainActivates(Active);   // Wave 11 중앙 검수 — "이제 열받았어!"(61012) 카드 효과 암약 활성화 뒤에도
            // 전수조사 구간12 — 카드 효과 암약도 활성화다(크기 증가·동상 회수).
            if (Villain != null)
            {
                V192AfterEnemyActivation(Villain);
                W81AfterEnemyActivation(Villain);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 직전 공격에서 실제로 피해를 받은(또는 막은) 플레이어 — v2.0 Phase 2.
        /// 교차 방어(D-8)로 다른 플레이어가 막았으면 그 플레이어다. null 이면 Active 였다.
        /// </summary>
        public PlayerState LastDefenderPlayer;
        // 구간16 E4·P10 — 파워 스톤(16149) 판정용: 이번 적 공격이 실제로 준 피해와
        // 그 피해를 준 상대(방어자·교차 방어자·동료 방어자 포함). 방어력(DEF)으로
        // 줄어든 뒤의 양이 "준 피해"이고, 방지(prevention)는 준 피해를 줄이지 않는다
        // (RRG Damage). StrikeTarget 진입값이 DEF 차감 뒤·방지 전이라 그 값을 기록하고,
        // 방지 분기(공중제비·코스믹 플라이트 등)는 방지 전 양으로 덮어쓴다.
        public Card GmwLastAttackStrikeTarget;
        public int GmwLastAttackStrikeDealt;
        private bool _gmwStrikeRecordLocked;
        private void RecordGmwAttackStrike(Card target, int dealt, bool locked = false)
        {
            GmwLastAttackStrikeTarget = target;
            GmwLastAttackStrikeDealt = Math.Max(0, dealt);
            _gmwStrikeRecordLocked = locked;
        }
        /// <summary>구간4 — 직전 AttackPlayer에서 실제 공격이 이루어졌는가(기절·거미줄·취소면 false).</summary>
        public bool LastAttackPlayerMade;

        /// <summary>플레이어를 향한 공격. 방어 선택을 처리한다(보드에서 직접 클릭).</summary>
        /// <summary>
        /// v3.12.1 — 공격자 쪽 기절 확인(원작: 기절한 적은 공격 대신 기절 상태 카드만 제거한다).
        /// 빌런 활성화·하수인 활성화는 각자 처리하지만, 카드 효과로 적이 "공격"하는 경로
        /// (정면 승부 10015 등)는 이곳을 지나므로 여기서 한 번 더 막는다.
        /// </summary>
        private bool ConsumeStunnedAttacker(Card src, string source)
        {
            if (src == null || !src.Stunned) return false;
            src.Status &= ~Status.Stunned;
            Say($"{Josa.Eun(src.Name)} 기절 상태라 {source} 공격을 하지 못합니다. (기절 제거)");
            Ui.Animate(AnimKind.Status, src.Uid, "기절!");
            Ui.Refresh();
            Ui.Pause(320);
            return true;
        }

        public void AttackPlayer(int amount, bool overkill, bool stunOnDamage, string source, bool allowBackflip = true, Card attacker = null, Card targetedAlly = null)
        {
            W113BeginAttackExcessRecord();   // 구간62 E12 — 맨불 초과 피해 기록 초기화
            // 구간11 재검수 A — (defense) 라벨 기록을 이 공격 단위로 열고 닫는다.
            // 중첩 공격이 바깥 공격의 기록을 덮거나, 취소로 끝난 공격의 기록이
            // 다음 공격으로 새지 않게 이전 값을 쌓아 두고 복원한다.
            // 결정5 — 진입 전에 예약된 라벨 중 이 공격자 몫만 이어받고 예약에서
            // 지운다(취소로 끝나도 예약이 다음 공격으로 새지 않는다). 다른
            // 공격자 몫 예약은 그 공격이 올 때까지 남긴다.
            HashSet<PlayerState> prevDefenseLabelDefenders = _defenseLabelDefenders;
            HashSet<PlayerState> prevAfterHeroDefendedPlayers = _afterHeroDefendedPlayers;
            _defenseLabelDefenders = new HashSet<PlayerState>();
            _afterHeroDefendedPlayers = new HashSet<PlayerState>();
            Card claimAttacker = attacker ?? Villain;
            foreach (PlayerState who in _pendingDefenseLabelPreAttack
                         .Where(kv => kv.Value == null || kv.Value == claimAttacker)
                         .Select(kv => kv.Key).ToList())
            {
                _pendingDefenseLabelPreAttack.Remove(who);
                _defenseLabelDefenders.Add(who);
            }
            _defenseLabelAttackDepth++;
            int attackFrameDepth = _defenseLabelAttackDepth;
            int standFrame = BeginStandTogetherAttack();   // 구간22 재검수 E7 — 한 공격 한 번 기회
            // 모킹버드(04004) 피해 방지 프레임 — 이 공격의 피해만 막고, 중첩 공격은
            // 자기 프레임을 위에 쌓아 바깥 공격의 방지를 이어받지 않는다.
            var mockingbirdSnap = MockingbirdPreventSnapshot();
            // 2026-12-29 — 공격 중 세워지는 간접 공격 표시(샌드맨·파이로·★부스트 27122 전환 등)는
            // 이 공격이 끝나면 돌려놓는다(중첩 공격은 바깥 공격의 표시를 그대로 들고 간다).
            bool prevIndirectToAssign = _indirectAttackToAssign;
            Card prevIndirectAssigner = _indirectAttackAssigner;
            AttackDamageFrame damageFrame = PushAttackDamageFrame(attacker);
            MarkAntiRegenTarget(targetedAlly ?? Identity);   // 구간42 E5
            try { AttackPlayerInner(amount, overkill, stunOnDamage, source, allowBackflip, attacker, targetedAlly); }
            finally
            {
                _indirectAttackToAssign = prevIndirectToAssign;
                _indirectAttackAssigner = prevIndirectAssigner;
                PopAttackDamageFrame(damageFrame);
                // 개시 시점 예약을 이 공격이 이어받았으면 예약은 소진된 것이고,
                // 아니면 바깥 공격의 예약을 그대로 되돌린다(중첩 공격의 가로채기 방지).
                MockingbirdPreventRestore(damageFrame.ClaimedPending
                    ? (null, mockingbirdSnap.Claimable, MockingbirdOfferedThisAttack)
                    : (mockingbirdSnap.Pending, mockingbirdSnap.Claimable, MockingbirdOfferedThisAttack));
                EndStandTogetherAttack(standFrame);
                W101ResolveArmoredDefenseTough(attackFrameDepth);   // 구간55 E7 — 중장갑 방어 강인함은 공격 뒤
                _defenseLabelAttackDepth--;
                _defenseLabelDefenders = prevDefenseLabelDefenders;
                _afterHeroDefendedPlayers = prevAfterHeroDefendedPlayers;
            }
        }

        private void AttackPlayerInner(int amount, bool overkill, bool stunOnDamage, string source, bool allowBackflip = true, Card attacker = null, Card targetedAlly = null)
        {
            // 모킹버드(04004) 개시 시점 예약은 이 공격이 시작되는 즉시 이어받는다.
            // 부스트 공개 등으로 끼어드는 중첩 공격이 예약을 가로채지 않게 하기 위해서다.
            bool mockingbirdClaimed = attacker != null && attacker.Def != null
                && attacker.Def.Kind == CardType.Villain && ClaimMockingbirdPending(attacker);
            LastAttackPlayerMade = false;   // 구간4
            LastAttackTargetedYou = false;   // 구간11 판단2
            LastAttackDamagedCharacters.Clear();
            MachineGunDamageToIdentityThisAttack = 0;
            // 2026-12-24 사용자 결정 — 소진은 기본 활성화만 막고 카드 효과 공격은 막지 않는다.
            // MinionAttack을 거치지 않는 직접 AttackPlayer 경로(타이탄들의 충돌 동료 대상 등)도 마찬가지다.
            // v3.12.1 — 기절한 공격자는 공격하지 않고 기절만 제거한다(정면 승부 10015 재정).
            if (attacker != null && ConsumeStunnedAttacker(attacker, source)) { DiscardPendingAttackBoost(attacker); return; }
            // 2026-12-24 — 거미줄 포획(01009): 활성화 공격만이 아니라 카드 효과로 직접
            // AttackPlayer에 들어오는 공격(동료 대상 포함)도 전부 막는다. 기존 호출처
            // (빌런/하수인 활성화 등)에서 이미 처리됐으면 장착이 없어 여기서 걸리지 않는다.
            if (attacker != null && TryWebTrap(attacker)) { DiscardPendingAttackBoost(attacker); Ui.Refresh(); return; }
            // 구간63 P5 — 킹핀 1면(60159a·60160a): VillainAttacks를 거치지 않는 직접
            // AttackPlayer 공격도 "당신을 공격할 때"라 암약으로 대체한다(동료 대상 제외).
            if (attacker != null && attacker == Villain && targetedAlly == null &&
                W113KingpinSide1(attacker) && !IsTextBlanked(attacker))
            {
                DiscardPendingAttackBoost(attacker);
                Say($"{attacker.Name}: 뒤에서 조종하는 면이라 공격 대신 암약합니다. ({source})");
                VillainScheming(source);
                Ui.Refresh();
                return;
            }
            // 구간12 재검수 — 치타우리 병사(11031) 강제 난입은 MinionAttack을 거치지 않는
            // 직접 AttackPlayer 공격(타이탄들의 충돌 동료 대상 등)에서도 발동한다.
            // 활성화 경로에서 이미 발동했으면 표시를 소비하고 다시 발동하지 않는다.
            if (attacker != null && attacker.Def != null && attacker.Def.Code == "11031" &&
                Minions.Contains(attacker) && !IsTextBlanked(attacker) && !GameEnded)
            {
                if (_chitauriInterruptDone.Remove(attacker)) { /* 이미 발동함 */ }
                else
                {
                    Card chTop;
                    int chIcons = V192DiscardTopBoost(out chTop);
                    if (chTop != null)
                    {
                        Say($"치타우리 병사 — 강제 난입: {Josa.QEul(chTop.Name)} 버립니다. 부스트 아이콘 {chIcons}개 → 간접 피해 {chIcons}");
                        if (chIcons > 0) AssignDamage(chIcons, "치타우리 병사");
                        if (GameEnded || !Minions.Contains(attacker)) return;
                    }
                }
            }
            // Wave 10 — 스파이더우먼 리더 기술 카운터 제거(공격력 +카운터 수, 키워드 판정 상태 확정)
            amount += W103BeforeLeaderAttack(attacker);
            // 구간5 재검수 — 모킹버드(04004)는 원래 "당신"을 향한 공격 개시 시점에 제시한다.
            // 동료로 돌리는 리다이렉트보다 먼저 묻고, 대표 빌런이 아닌 빌런(렉킹 크루 등)의
            // 공격에도 제시한다. 개시 시점에 이미 제시했으면 다시 묻지 않는다.
            // 2026-12-24 사용자 정정 — 사용해도 공격은 취소되지 않는다. 개시 시점에
            // 예약해 둔 피해 방지를 이 공격 프레임으로 이어받거나(활성화·카드 효과
            // 공격 경로), 여기서 직접 제시해 사용한 경우 이 프레임의 피해를 전부
            // 방지한다. 부스트 공개·해결, 방어자 선언, 방어되지 않은 공격 판정,
            // 공격 뒤 반응은 전부 정상 진행되고 피해만 0이 된다.
            bool mockingbirdPreOffered = MockingbirdOfferedThisAttack;
            MockingbirdOfferedThisAttack = false;
            if (!mockingbirdClaimed && !mockingbirdPreOffered
                && attacker != null && attacker.Def != null
                && attacker.Def.Kind == CardType.Villain && targetedAlly == null
                && OfferMockingbird())
                PreventCurrentAttackDamage(attacker);
            // Wave 10 — 도발 대응(56133)·아니, 네가 비켜!(56207): 적 리더 공격을 아군 리더로 돌려 취소
            if (W102TryProvokedResponse(attacker)) { DiscardPendingAttackBoost(attacker); Ui.Refresh(); return; }
            if (W103TryNoYouMove(attacker)) { DiscardPendingAttackBoost(attacker); Ui.Refresh(); return; }
            // Wave 10 — 인류를 보호하라(59004): 빌런 공격을 동료로 돌린다
            targetedAlly = W106RedirectVillainAttack(attacker, targetedAlly);
            // Wave 11 — 끈질긴 추격(60071): 빌런 공격을 동료로 돌리고 압살을 얻는다.
            targetedAlly = W112RedirectVillainAttack(attacker, targetedAlly);
            overkill = overkill || W112PursuitOverkill(attacker, targetedAlly);
            // Wave 10 — 케이프 킬러(56105): [[미등록]] 아이덴티티 공격 시 +2 (동료 대상이면 없음)
            amount += W102EnemyAtkBonus(attacker, targetedAlly == null ? Identity : null);
            // v3.16.14 — 포로 구출(3B) 강제 난입: 적이 대신 구출된 포로를 공격한다.
            targetedAlly = W92RedirectEnemyAttack(attacker, targetedAlly);
            // 웨이브3 확인 필요 2 — VillainAttacks/활성화를 거치지 않고 AttackPlayer로 직접
            // 들어오는 빌런 공격(배반·카드 효과)도 "공격을 개시할 때"라 스파이더센스·
            // 휘감는 촉수(20003)를 제시한다. 이미 제시한 공격은 중복 제시하지 않는다.
            bool initiationOffered = _attackInitiationOffered;
            _attackInitiationOffered = false;
            if (!initiationOffered && attacker != null && attacker == Villain && targetedAlly == null)
            {
                if (OfferSpiderSenseInterrupt()) { _attackInitiationOffered = false; DiscardPendingAttackBoost(attacker); Ui.Refresh(); return; }
                _attackInitiationOffered = false;
                if (GameEnded) return;
            }
            // 구간18 A1 — 카드 효과 공격에도 제압(19018) 제시 (활성화 경유분은 플래그로 중복 방지)
            if (!Wave3SubdueOffered && attacker != null && (attacker == Villain || Minions.Contains(attacker)) && amount > 0)
                amount = Wave3OfferVillainAttackInterrupts(amount, attacker);
            Wave3SubdueOffered = false;
            // 구간5B/재검수 — 모킹버드 제시는 위 개시 시점(리다이렉트 전)으로 옮겼다.
            // 웨이브5 재검사 D — 27181: 빌런 공격은 베놈을 향한다(카드 효과 공격 포함).
            if (targetedAlly == null && SmSnitchesRedirectAttack(attacker, amount, overkill, stunOnDamage, source, allowBackflip)) return;
            // 24047 화이트 래빗 강제 난입 — 공격이 해결되기 전에 손패를 버린다.
            if (targetedAlly == null) HoodBeforeMinionAttackedYou(attacker);
            if (GameEnded) return;
            // 24066 불도저 · 24040 기술 건틀릿 — 배반이 일으킨 공격도 압살을 얻는다.
            if (HoodAttackHasOverkill(attacker)) overkill = true;
            int identityDamageBefore = Identity != null ? Identity.Damage : 0;
            var attackDamageSnapshot = SnapshotFriendlyCharacterDamage();
            // 구간11 재검수 A — 간접 공격이어도 아마데우스 조(59008)·친절한 행인(64013)
            // 강제 난입이 대상을 바꾸면 간접 배정이 아니라 그 동료를 공격한다.
            if (targetedAlly == null && attacker != null &&
                (HoodAttackIsIndirect(attacker) || W73BruteAttackIndirect(attacker) || W92AttackIsIndirect(attacker) || W99AttackIsIndirect(attacker)))
            {
                if (Minions.Contains(attacker)) targetedAlly = W106RedirectMinionAttack(attacker, null);
                if (targetedAlly == null)
                {
                    Card bystander = W117BystanderFor(Active);
                    if (bystander != null)
                    {
                        targetedAlly = bystander;
                        overkill = true;
                        Say($"친절한 행인: {Josa.Iga(attacker.Name)} 대신 친절한 행인을 공격합니다. (압살)");
                    }
                }
            }
            // 24037 화염방사기 — 장착된 하수인의 공격은 간접 피해라 방어 선언이 없다.
            // (활성화 공격은 MinionAttack에서 이미 간접으로 처리하고 돌아오므로 여기 닿지 않는다.)
            // 2026-12-29 — MinionAttackCore 간접 피해 경로(_indirectAttackToAssign)는 방어 선언·DEF 차감을
            //   거쳐 StrikeTarget에서 간접 피해로 배정하므로 이 조기 종료를 건너뛴다.
            if (!_indirectAttackToAssign && targetedAlly == null && (HoodAttackIsIndirect(attacker) || W73BruteAttackIndirect(attacker) || W92AttackIsIndirect(attacker) || W99AttackIsIndirect(attacker)))
            {
                LastDefender = null;
                LastDefenderPlayer = Active;
                LastAttackUndefended = true;
                amount += RevealPendingAttackBoostAmount(attacker, amount);   // 구간5B — 간접 공격은 방어 선언이 없어 여기서 공개
                Say($"{attacker.Name}: 공격이 간접 피해 {amount}점을 줍니다.");
                LastAttackPlayerMade = true;   // 구간4
                LastAttackTargetedYou = true;   // 구간11 판단2 — 간접도 당신을 공격한 것
                AssignIndirectAttackDamage(amount, source, attacker);   // 구간22 재검수 E7
                RecordAttackDamagedCharacters(attackDamageSnapshot);
                // 구간55 A7 — 더 후드·직소 강제 반응은 공격 경로(활성화·카드 효과
                // 직접 AttackPlayer·간접)를 가리지 않고 공격이 끝난 자리에서 낸다.
                if (!GameEnded) W101AfterMinionAttack(attacker, LastAttackDamagedCharacter);
                W113AfterEnemyAttack(attacker);   // Wave 11 구간 C — 간접 공격 뒤 강제 반응
                if (!GameEnded && (attacker == Villain || Minions.Contains(attacker)))
                    W113AfterUndefendedAttack(attacker);   // Wave 11 중앙 검수 — 간접 공격도 방어되지 않은 공격
                if (!GameEnded && Minions.Contains(attacker)) W115AfterMinionAttack(attacker);   // Wave 11 중앙 검수 — 코튼마우스 간접 공격 뒤에도
                if (!GameEnded) W73AfterHarpoonAttackedYou(attacker);   // 코드42 검수 — 간접 공격 경로도
                if (!GameEnded)
                    HoodAfterMinionAttackedYou(attacker, Identity != null && Identity.Damage > identityDamageBefore);
                Ui.Refresh();
                return;
            }
            LastDefender = null;
            LastDefenderPlayer = Active;
            LastAttackUndefended = false;
            LastAttackPlayerMade = true;   // 구간4 — 취소 지점을 모두 지난 실제 공격
            LastAttackTargetedYou = targetedAlly == null;   // 구간11 판단2
            // 구간16 E4·P10 — 중첩 공격이 기록을 덮지 않게 바깥 기록을 쌓아 둔다.
            Card prevStrikeTarget = GmwLastAttackStrikeTarget;
            int prevStrikeDealt = GmwLastAttackStrikeDealt;
            bool prevStrikeLocked = _gmwStrikeRecordLocked;
            RecordGmwAttackStrike(targetedAlly ?? Identity, amount);
            AttackPlayerCore(amount, overkill, stunOnDamage, source, allowBackflip, attacker, targetedAlly);
            Card strikeTarget = GmwLastAttackStrikeTarget;
            int strikeDealt = GmwLastAttackStrikeDealt;
            GmwLastAttackStrikeTarget = prevStrikeTarget;
            GmwLastAttackStrikeDealt = prevStrikeDealt;
            _gmwStrikeRecordLocked = prevStrikeLocked;
            // 구간11: 사이드 스텝 등 (defense) 난입을 썼으면 그 플레이어가 방어자다.
            // 구간11 재검수 A — 동료·교차 방어자가 선언됐으면 라벨 사용자가 방어한
            // 것이 아니므로 방어한 뒤 반응을 열지 않는다(사이드 스텝 뒤 동료 방어 등).
            // 결정5 — 기록된 플레이어별로, 그 플레이어 스코프로 반응을 연다
            // (정전기 갑옷 10031 등 소유자 기준 제시). 동료가 대상인 공격에서
            // 라벨을 쓴 경우(하늘 높이 53005 등)도 방어한 것이므로 대상 종류로
            // 막지 않는다. 이미 반응을 연 플레이어는 다시 열지 않는다.
            if (_defenseLabelDefenders.Count > 0 && LastDefendingCharacter == null && !GameEnded)
            {
                var labelDefenders = PlayersInPlayerOrder()
                    .Where(p => _defenseLabelDefenders.Contains(p) &&
                                !_afterHeroDefendedPlayers.Contains(p)).ToList();
                if (labelDefenders.Count > 0)
                {
                    LastAttackUndefended = false;
                    foreach (PlayerState defender in labelDefenders)
                    {
                        if (GameEnded) break;
                        // 구간41 P3 — 라벨 방어자가 실제 대상이었으면 그 피해량, 아니면 0으로 봉쇄 전략 판정.
                        int labelDamage = defender.Identity != null && ReferenceEquals(strikeTarget, defender.Identity) ? strikeDealt : 0;
                        using (As(defender)) AfterHeroDefended(attacker ?? Villain, source, labelDamage);
                    }
                }
            }
            RecordAttackDamagedCharacters(attackDamageSnapshot);
            if (GameEnded) return;
            Card src = attacker ?? Villain;
            if (src == null) return;
            // 웨이브2 재검사 — 업소빙 맨 환경(04080~04083) 강제 반응은 "방어되지 않은 공격 뒤"다.
            //   방어 이벤트(공중제비 등)로 막아도 방어자가 선언되지 않았으면 방어되지 않은 공격이고,
            //   동료가 직접 대상인 방어되지 않은 공격도 마찬가지라, 아이덴티티가 그대로 맞는 경로뿐 아니라
            //   공격이 끝난 이 자리에서 한 번만 처리한다(옛 코어 내부 호출은 제거).
            if (src == Villain && LastAttackUndefended) Wave2AfterUndefendedAttack();
            if (LastAttackUndefended && !GameEnded && (src == Villain || Minions.Contains(src))) W113AfterUndefendedAttack(src);   // Wave 11 중앙 검수 — 하수인 방어되지 않은 공격도 미술관 강도·인쇄를 멈춰라!
            if (GameEnded) return;
            // 웨이브4 재검사 — 코버스 강제 반응은 "방어되지 않은 공격을 한 뒤"다.
            //   방어 이벤트로 피해를 막아도 방어자가 선언되지 않았으면 발동하고,
            //   공격 피해가 먼저 해결된 뒤 타워 피해를 준다(옛 코어 내부 호출은 제거).
            if (IsTowerDefense && TdIsCorvus(src) && LastAttackUndefended && targetedAlly == null)
                TdCorvusUndefended(src);
            if (GameEnded) return;
            // v3.7 (3-5) — 드랙스 복수: 빌런이 나를 공격한 뒤(방어 여부와 무관) 복수 카운터 1개.
            // 기본 활성화와 조우 카드·부스트로 생긴 추가 공격이 모두 이 경로를 지난다.
            // 2026-12-16 — 다중 빌런 공격도 빌런이 공격한 것이다(앙갚음 19007 등).
            if ((src == Villain || (src != null && src.Def != null && src.Def.Kind == CardType.Villain)) && targetedAlly == null)
            {
                Wave3DraxVengeanceOnVillainAttack();
                // 앙갚음(19007) Hero Response: 기본 활성화만이 아니라 추가 공격 뒤에도 제시.
                if (!GameEnded) Wave3AfterVillainAttacked(src);
                // v3.7 (4-3) — 인피니티 건틀렛: 장착된 빌런이 나를 상대로 활성화한 뒤 각 스톤의 '특수'를 처리한다.
                // 웨이브4 재검사 C — 활성화 경로가 부스트 ★ 해결 뒤로 미룬 경우 여기서는 건너뛴다.
                if (!GameEnded && !MtsDeferGauntlet) MtsResolveGauntlet();
            }
            // 구간16 E4·P10 — 파워 스톤(16149): 방어력으로 줄어든 뒤 실제로 준 피해가
            // 3점 이상이고, 그 상대(방어자·교차 방어자·동료 방어자·직접 대상 동료)가
            // 스톤 소지자일 때만 빌런에게 옮겨 장착된다. 전에는 DEF 계산 전 공격값과
            // 공격 대상 플레이어의 아이덴티티로 판정했다.
            if (!GameEnded && src == Villain)
                GmwPowerStoneAfterAttack(Villain, strikeTarget, strikeDealt);
            if (GameEnded) return;
            // v2.0 Phase 2 — 보복은 이번 공격의 대상(교차 방어했으면 방어자) 기준(3.6).
            // 웨이브7 검수 C — 공중 폭격(40152): [[비행]]이 아닌 캐릭터를 공격할 때 보복 무시.
            Card w72Defender = LastDefender ?? targetedAlly ?? Identity;
            bool w72IgnoreRetaliate = src == Villain && Villain != null &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "40152" && !IsTextBlanked(a)) &&
                !(w72Defender != null && (HasTrait(w72Defender, "Aerial") ||
                    (w72Defender == Identity && Active != null && Active.Aerial)));
            if (w72IgnoreRetaliate) Say("공중 폭격: 빌런이 보복 키워드를 무시합니다.");
            PlayerState retPlayer = LastDefenderPlayer ?? Active;
            if (!w72IgnoreRetaliate) using (As(retPlayer))
            {
                // v1.8.7 — 보복은 그 캐릭터가 '직접' 공격받았을 때만 발동한다.
                // 동료가 대신 방어했으면 공격 대상은 동료이므로 영웅의 보복은 터지지 않고,
                // 보복을 가진 동료가 방어했을 때만 그 동료의 보복이 발동한다.
                if (LastDefender == null && targetedAlly != null)
                {
                    // v3.15.22 — 동료가 직접 공격 대상이고 방어자가 선언되지 않았으면 그 동료의
                    // 보복이 발동한다(공격 뒤에도 플레이 영역에 남아 있을 때만, RRG Attacks Against Allies).
                    if (AllPlay.Contains(targetedAlly) && RetaliateOf(targetedAlly) > 0 &&
                        (src == Villain || Minions.Contains(src)) && !AttackHasRanged(src))
                    {
                        int ret = RetaliateOf(targetedAlly);
                        Say($"보복 {ret}: {Josa.Iga(targetedAlly.Name)} 공격받아 {src.Name}에게 피해 {ret}");
                        DealDamage(src, ret, false, "보복 (" + targetedAlly.Name + ")", sourceCard: targetedAlly);
                    }
                }
                else if (LastDefender == null)
                {
                    // v3.15.7 — 원거리 공격에는 영웅의 보복이 발동하지 않는다(RRG). 04072·04149·04132·04029 등.
                    if (Form == Form.Hero && HeroRetaliate > 0 && (src == Villain || Minions.Contains(src)) && !AttackHasRanged(src))
                    {
                        // v1.9.10 — 보복 전용 연출(영웅 카드가 날아가 때리는 모션)은 없앤다. 로그·피해만 처리한다.
                        Say($"보복 {HeroRetaliate}: {src.Name}에게 피해 {HeroRetaliate}점");
                        DealDamage(src, HeroRetaliate, false, "보복", sourceCard: Identity);
                    }
                }
                else if (Play.Contains(LastDefender) && RetaliateOf(LastDefender) > 0)
                {
                    int ret = RetaliateOf(LastDefender);
                    // v1.9.10 — 보복 전용 연출(동료 카드가 날아가 때리는 모션)은 없앤다.
                    Say($"보복 {ret}: {Josa.Iga(LastDefender.Name)} 방어했습니다 → {src.Name}에게 피해 {ret}");
                    DealDamage(src, ret, false, "보복 (" + LastDefender.Name + ")", sourceCard: LastDefender);
                }
            }
            // 구간39 E1 — 기세(40123) 히어로 반응: 준 피해만큼 자원 내고 버린다.
            // 부스트 ★ 해결 전, 이 공격으로 실제로 준 피해만 센다.
            if (targetedAlly == null && src == Villain && !GameEnded)
                W72OfferHeadOfSteamResponse(W66SnapshotDamageDealt(attackDamageSnapshot));
            // 나이트크롤러 검수 — 아자젤의 검(48029): 장착된 적이 당신을 공격한 뒤 반응.
            if (targetedAlly == null && !GameEnded) W84OfferAzazelSwordResponse(src, Active);
            // 코드42 검수 — 42027 하푼의 작살은 카드 효과 공격 뒤에도 발동한다.
            if (targetedAlly == null && !GameEnded) W73AfterHarpoonAttackedYou(src);
            // 24043 비틀 · 24044 부메랑 · 24068 썬더볼 — 당신을 공격한 뒤의 강제 반응.
            if (targetedAlly == null && !GameEnded)
                HoodAfterMinionAttackedYou(src, Identity != null && Identity.Damage > identityDamageBefore);
            W92AfterEnemyAttack(src);   // v3.16.14 — 바트록 ★강제 반응: 경계 수준 위협 1
            W93AfterEnemyAttack(src, targetedAlly);   // v3.16.14 — 무고한 행인들·열추적 미사일
            W99AfterEnemyAttack(src);   // Wave 9 — 매력 · 휠윈드 · 말레키스
            W102AfterEnemyAttack(src);   // Wave 10 — 팔라딘의 권총 버리기·과잉 진압 후속 공격
            W103AfterEnemyAttack(src);   // Wave 10 — 슈퍼 솔저 세럼 버리기·베놈 블라스트 정리
            W104AfterEnemyAttack(src);   // Wave 10 — 초인적 힘·초승달 다트 버리기
            W106AfterEnemyAttack(src, targetedAlly);   // Wave 10 — 인류를 보호하라 카운터·아레스의 도끼·방어 보복
            W115AfterVillainAttacksYou(src, targetedAlly);   // Wave 11 구간 E — 헐크(62020) 분노 카운터
            W111AfterEnemyAttack(src);                 // Wave 11 — 청각 보정 해제
            W112AfterEnemyAttack(src, targetedAlly);   // Wave 11 — 레이디 불스아이 추가 부스트·치명적인 사이·추격 동료 제거
            W113AfterEnemyAttack(src);   // Wave 11 구간 C — 맨불·드랭·미스테리오·킹핀 지팡이·대리석·보데가
            // 구간55 A7 — 더 후드(56024)·직소(56028) 강제 반응도 MinionAttack을
            // 거치지 않는 카드 효과 공격(AttackPlayer 직접) 뒤에 낸다. 활성화
            // 경로는 이 자리를 지나므로 MinionAttackCore의 옛 호출은 제거했다
            // (기절·거미줄로 취소된 공격에서는 여기 닿지 않아 발동하지 않는다).
            if (!GameEnded) W101AfterMinionAttack(src, LastAttackDamagedCharacter);
            // Wave 11 중앙 검수 — 코튼마우스(62029)는 MinionAttack을 거치지 않는 카드 효과
            //   공격(AttackPlayer 직접) 뒤에도 강제 반응한다(단계당 1회·추가 공격 재귀 가드 기존).
            if (!GameEnded && Minions.Contains(src)) W115AfterMinionAttack(src);
            LastAttackPlayerMade = true;   // 구간4 — 중첩 공격이 덮었어도 이 공격은 이루어졌다
            Ui.Refresh();
        }

        /// <summary>방사능 축적(07022) — 썬더볼이 입힌 초과 피해를 그의 부가 음모 위협으로 놓는다.
        /// 초과분은 방어 캐릭터가 격파됐을 때만 생긴다(강인함·방지로 살아남으면 초과 피해 없음).</summary>
        private void ApplyRadioactiveExcess(Card src, int excess)
        {
            if (excess <= 0 || src == null || GameEnded) return;
            if (!src.Attachments.Any(a => a.Def.Code == "07022" && !IsTextBlanked(a))) return;   // 구간9 근사 — 본문 무효 검사
            int thunder = CrewVillains.IndexOf(src);
            if (thunder < 0) return;
            Say($"방사능 축적: 초과 피해 {excess}점이 썬더볼의 부가 음모에 위협으로 놓입니다.");
            AddCrewThreat(thunder, excess, "방사능 축적");
        }

        public void AttackPlayerCore(int amount, bool overkill, bool stunOnDamage, string source, bool allowBackflip = true, Card attacker = null, Card targetedAlly = null)
        {
            if (GameEnded) return;
            Card src = attacker ?? Villain;
            // Wave 11 구간 G — 친절한 행인(64013) 강제 난입: 적이 대신 행인을 공격하고 압살을 얻는다.
            if (targetedAlly == null)
            {
                Card bystander = W117BystanderFor(Active);
                if (bystander != null)
                {
                    targetedAlly = bystander;
                    overkill = true;
                    // 구간11 재검수 A — 행인이 대신 공격받으면 "당신을 공격"이 아니다
                    // (어보미네이션 10026 강제 반응·방어 라벨 후속 반응이 뜨지 않는다).
                    LastAttackTargetedYou = false;
                    Say($"친절한 행인: {Josa.Iga(src.Name)} 대신 친절한 행인을 공격합니다. (압살)");
                }
            }
            W73ArchangelRetaliate = 0;   // v3.16.2 — 42004 공중 민첩성(아크엔젤)의 보복 1은 이번 공격만
            W73ArchangelRetaliateIdentity = null;
            // v3.14.3 — 이번 공격의 피해 대상·공격자 기록을 비운다(06029 서리 거인 ★부스트).
            LastAttackDamagedCharacter = null;
            LastAttackFromVillain = src != null && src == Villain;
            // v3.12.1 — 기절한 공격자는 공격하지 않는다(AttackPlayer 를 거치지 않는 직접 호출도 막는다).
            if (attacker != null && ConsumeStunnedAttacker(attacker, source)) return;
            LastDefenderPlayer = Active;   // 이 공격의 대상 플레이어(교차 방어하면 바뀐다)
            // v3.15.11 — GMW ★부스트: 이번 활성화가 공격이라면 그 공격은 압살을 얻는다(16117 바둔 암살자 · 16134 크리 병사).
            if (GmwBoostAttackKeyword(src, "16117", "16134", "27169")) overkill = true;
            // v3.13 급속 냉동 — 이번 단계 누적 -3 · 지금 공격에도 적용.
            amount = W64ApplyFrost(amount, src);
            // 웨이브6 검수 — 급속 냉동은 빌런이 "당신을" 공격할 때만이다(동료 직접 공격 제외).
            if (targetedAlly == null) W64OfferFlashFreeze(src, ref amount);
            // v1.9.0 — 크로스본즈의 기관총: 공격할 때 탄약을 쓰고 간접 피해.
            if (src == Villain && Villain != null)
            {
                Card mg = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "04064" && a.Counters > 0);
                if (mg != null)
                {
                    mg.Counters--;
                    Card top;
                    int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                    Say($"크로스본즈의 기관총: 탄약 카운터 1개 제거(남은 {mg.Counters}) → 부스트 아이콘 {icons}개만큼 간접 피해");
                    if (icons > 0)
                    {
                        int idBeforeMg = Identity != null ? Identity.Damage : 0;
                        AssignDamage(icons, "크로스본즈의 기관총");
                        if (Identity != null)
                            MachineGunDamageToIdentityThisAttack += Math.Max(0, Identity.Damage - idBeforeMg);
                    }
                    // 웨이브2 재검사 — Uses(2[per_hero] ammo): 마지막 카운터가 제거되면 효과 해결 뒤 이 카드를 버린다
                    //   (RRG Uses). 남겨 두면 탄약이 없어도 [[무기]]라 크로스본즈 공격이 계속 관통을 얻는다.
                    if (mg.Counters <= 0 && Villain != null && Villain.Attachments.Contains(mg))
                    {
                        Villain.Attachments.Remove(mg);
                        mg.Host = null;
                        ToEncounterDiscard(mg);
                        Say("크로스본즈의 기관총: 탄약이 떨어져 이 카드를 버립니다.");
                    }
                }
            }

            V38LastAttacker = src;         // v3.8 — 물처럼 흐르듯(26016)의 '공격한 적'

            // v3.0 — 타워 디펜스: 프록시마의 공격은 타워 피해 1 또는 공격 +2.
            // 웨이브4 재검사 — 강제 난입은 "공격할 때"라 현재 공격 값이 0 이하로 깎여 있어도
            //   선택 자체는 해야 하고, +2를 고르면 피해가 생길 수 있다.
            if (IsTowerDefense && TdIsProxima(src)) amount = TdProximaAttackChoice(amount);
            // Wave 10 — 저항군 전술(56142b)·마이티 어벤져스(57006b): 리더 공격 +1 (방어되지 않으면 대신 +2)
            amount += W103LeaderAttackBonus(src, false) + W104LeaderAttackBonus(src, false);
            if (amount <= 0 && !HasPendingAttackBoostFor(src))
            {
                // 방어 선언 창 없이 끝나는 공격도 방어되지 않은 공격이다(코버스 강제 반응).
                // 구간5B — 부스트가 아직 공개 전이면 아이콘이 피해를 만들 수 있어 계속한다.
                LastAttackUndefended = targetedAlly == null;
                Ui.Refresh();
                return;
            }

            // v3.15.15 — 관통 강인함 벗기기는 StrikeTarget에서 최종 피해가 확정된 뒤에 한다
            //   (RRG Piercing: 0피해면 벗기지 않는다. 방어자가 동료면 그 동료가 대상이다).

            // Wave 8 — 파이로 화염방사기(46027) 공격 +X · 생명력 흡수(46031) 강제 난입.
            amount += W81FlamethrowerBonus(src);
            W81LifeDrainOnAttack(src);
            if (GameEnded) { Ui.Refresh(); return; }
            // Wave 8 — 파이로(46025)의 공격은 간접 피해를 준다.
            // 2026-12-29 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the indirect damage is
            //   dealt during step four of the enemy activation (after players have the opportunity to defend
            //   against the attack)." 파이로(46025) · 샌드맨 (I)(II) '모래 폭격'(27061·27062)처럼 공격 자체가
            //   간접 피해를 주는 경우도 방어 선언을 건너뛰지 않는다 — 일반 공격과 같은 방어 흐름(방어 선택 →
            //   부스트 공개 → 기본 방어면 DEF 차감 → 남은 피해만 간접 배정)을 타고, StrikeTarget 인터셉트가
            //   남은 피해를 AssignIndirectAttackDamage로 배정한다(_indirectAttackToAssign).
            //   (III) '모래 파도'(27063)는 간접이 아니라 압살이다(위 overkill 판정 — 여기 해당 없음.)
            bool indirectByAttackRule = targetedAlly == null && src != null && src.Def != null &&
                ((src.Def.Code == "46025" && !IsTextBlanked(src)) ||
                 (IsSandmanScenario && src == Villain && (src.Def.Code == "27061" || src.Def.Code == "27062")));
            if (indirectByAttackRule)
            {
                _indirectAttackToAssign = true;
                _indirectAttackAssigner = src;
            }
            // 구간5B — 모킹버드(04004)는 AttackPlayer의 공격 개시 시점에서 제시하고,
            // 사용해도 공격은 진행되며 피해만 방지된다(2026-12-24 정정).

            MarkAntiRegenTarget(targetedAlly ?? Identity);   // 구간42 E5 — 리다이렉트 뒤 피격 캐릭터 갱신
            // v1.8.6 — 방패 방어 · 여유 공간 · 에너지 배리어 · 노바 · 방어 태세 · 경고를 한 반응 창에 모아 보여 준다.
            amount = OfferAttackInterrupts(amount, src, targetedAlly == null);   // 구간20 E3
            // v3.12.1 — 공격 개시 전 난입(노바 05012 등)으로 공격자가 격파되면 남은 공격은 해결되지 않는다(공식 FAQ).
            // 구간22 E2 — 옛 라이벌(22031)처럼 아군 캐릭터(히어로·동료)가 공격하는 경우도
            //   있다. 적이 아니라는 이유만으로 중단하지 않고, 플레이 영역을 떠났을 때만 중단한다.
            bool srcFriendly = src != null && (AllPlay.Contains(src) ||
                Players.Any(pl => pl != null && pl.Identity == src));
            if (src != null && !Enemies.Contains(src) && !srcFriendly)
            {
                RecordGmwAttackStrike(null, 0);   // 구간16 — 공격이 중단돼 준 피해 없음
                Say($"{Josa.Iga(src.Name)} 격파되어 공격이 중단됩니다.");
                DiscardPendingAttackBoost(src);   // 구간5B — 공격자가 사라지면 부스트는 공개하지 않는다
                Ui.Refresh();
                return;
            }
            if (amount <= 0 && !HasPendingAttackBoostFor(src)) { Ui.Refresh(); return; }
            // 웨이브5 검수 — 고도 우위(28027)는 "내가 받는 피해"만 줄인다. 동료가 직접
            // 대상이거나 동료가 방어하면 적용되지 않으므로 감소분을 기억해 뒀다가 되돌린다.
            int heightReduction = 0;
            bool heightRestored = false;
            if (targetedAlly == null)
            {
                int beforeHeight = amount;
                amount = W5FAttackDamageReduction(amount, src);
                heightReduction = beforeHeight - amount;
            }
            if (amount <= 0 && !HasPendingAttackBoostFor(src)) { Ui.Refresh(); return; }
            amount = W106OfferHelm(amount, src);   // Wave 10 — 헤라클레스의 투구(59015) 피해 -1
            if (amount <= 0 && !HasPendingAttackBoostFor(src)) { Ui.Refresh(); return; }
            // 종탑(울림) 방지는 방어 선언 전이 아니라 아이덴티티에게 줄 최종 피해에서 한다
            // (StrikeTarget). 동료가 방어하면 적용되지 않는다.
            // 27183 충격 흡수 슈트 — 히어로가 실제로 받는 피해에만 적용하므로 StrikeTarget에서 처리한다.
            Ui.Animate(AnimKind.Charge, src.Uid, amount.ToString());
            Ui.Sound(SoundKind.Reveal);
            Ui.Pause(620);

            // 멜터(01132) · 돌진 속도(07051, 불도저 장착) — 가능하면 동료로 방어해야 한다.
            bool forcedAlly = src != null && ((src.Def.Code == "01132" && !IsTextBlanked(src)) ||
                src.Attachments.Any(a => a.Def.Code == "07051" && !IsTextBlanked(a)));   // 구간9 근사 — 본문 무효 검사
            var defenders = Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted && W93BasicDefenseAllowed(src, c) && !W91CannotDefend(c) && !W99AllyCannotDefend(src, c)).ToList();   // v3.16.14 — MACH-IV 기본 방어 제한 · 그랜트 워드 방어 불가
            // v3.16.14 — 분열된 충성(50173): 자원 1개를 낼 수 없으면 동료로 방어할 수 없다.
            if (W94DividedLoyaltiesInPlay && !CanAfford(1)) defenders.Clear();

            // v1.8.4 — 방어 창의 '공격 + 부스트 = 최종'은 부스트 카드를 뽑은 활성화에서만 보여 준다.
            // 하수인 공격은 부스트가 없으므로(빌런아이너스 키워드 제외), 앞선 빌런 공격의 부스트 수치가 남아
            // "공격 0 + 부스트 1 = 1!" 처럼 보이지 않게 막는다.
            bool attackerIsMinion = src != null && src.Def.Kind == CardType.Minion;
            // 구간5B — 부스트 공개 전 방어 선언이라 방어 창에는 기본 공격력만 보여 준다.
            bool boostPending = HasPendingAttackBoostFor(src);
            int shownBoost = attackerIsMinion || boostPending ? 0 : BoostIcons;
            int shownBase = attackerIsMinion || boostPending ? amount : Math.Max(0, amount - BoostIcons);

            ChoicePrompt p = new ChoicePrompt
            {
                Title = "방어 선택",
                AttackTitle = src != null && src.Def.Kind == CardType.Minion ? "하수인 공격!"
                    : src != null && src.Def.Kind != CardType.Villain ? "공격!" : "빌런 공격!",
                Mode = ChoiceMode.Defense,
                Amount = amount,
                Defense = HeroDef_,
                SourceName = source,
                Cancelable = false,
                BaseAmount = shownBase,
                BoostIcons = shownBoost,
                BoostCardCount = PendingAttackBoostCount(src),
                AttackWord = "공격",
                AttackerCode = src != null && src.Def != null ? (src.Def.Code ?? "") : "",
                AttackerName = src != null && src.Def != null ? (src.Def.Ko ?? "") : "",
                // v2.0 Phase 4 — 듀오 UI 가 이 공격의 대상 플레이어 매트로 자동 전환한다(D-4).
                PlayerIndex = ActiveIndex,
                PlayerLabel = Active.Label
            };
            // 웨이브5 재검사 — 굴러라, 굴러!(28030): 강인함인 아르마딜로의 공격은
            // 캐릭터가 방어할 수 없다(히어로·동료·교차 방어와 방어 선언 전제 난입 차단,
            // 공중제비 등 피해 방지 난입은 허용).
            bool cannotDefend = W5FCannotDefendAgainst(src);
            // v3.16.37 — 관통 공격은 강인함을 먼저 벗기므로, 방어 창에서 미리 알린다.
            //   (크로스본즈는 [[무기]] 장착 중 관통이라 셋업 무기만으로도 강인함이 막아 주지 않는다.
            //    전에는 선택 뒤 로그에만 "관통: 강인함 버림"이 떠서 그냥 맞기를 눌렀다 죽는 제보가 있었다.)
            // v3.16.38 — 긴 문장 대신 공격 키워드만 간단히 나열한다(관통 · 원거리 · 압살 등).
            bool piercingAttack = EnemyAttackHasPiercing(src);
            var attackKeywords = new List<string>();
            if (piercingAttack) attackKeywords.Add("관통");
            if (AttackHasRanged(src)) attackKeywords.Add("원거리");
            if (overkill || EnemyAttackHasOverkill(src)) attackKeywords.Add("압살");
            if (stunOnDamage) attackKeywords.Add("기절");
            if (cannotDefend) attackKeywords.Add("방어 불가");
            // 모킹버드(04004) — 방어 선언은 가능하지만 이 공격의 피해는 전부 방지된다.
            if (CurrentAttackDamagePrevented(src)) attackKeywords.Add("모킹버드: 이 공격의 모든 피해 방지");
            if (CurrentAttackIgnoresBoost(src)) attackKeywords.Add("공중 민첩성: 부스트 아이콘·능력 무시");   // 구간41 E2
            int aerialPreventNote = CurrentAerialInterventionPrevent(src);
            if (aerialPreventNote > 0) attackKeywords.Add($"공중 개입: 피해 최대 {aerialPreventNote} 방지 예약");   // 구간41 E4
            if (attackKeywords.Count > 0)
                p.Message = string.Join(" · ", attackKeywords);
            // 부스트 카드에 ★ 능력이 있으면 방어 창에도 그 내용을 함께 적는다.
            // 이번 공격 활성화의 부스트(LastBoostKind == Attack)가 아직 해결 전으로 남아 있을 때만 —
            // 암약 부스트나 이미 정리된 앞선 활성화의 부스트가 새어 나오지 않게 한다.
            // ★ 능력이 취소된 경우(목표 확보 등)에는 실제로 일어나지 않으므로 보여 주지 않는다.
            if (!boostPending && LastBoostKind == BoostKind.Attack)
            {
                foreach (Card boost in BoostCards)
                {
                    if (boost == null || boost.Def == null || !HasBoostStarEffect(boost.Def)) continue;
                    if (BoostAbilityCanceled(boost)) continue;   // 구간10 — 취소된 카드의 ★는 보여 주지 않는다
                    p.BoostStars.Add(new BoostStarNote { CardName = boost.Def.Ko, Text = boost.Def.BoostText });
                }
            }
            bool heroCanDefend = Form == Form.Hero && (!Identity.Exhausted || W97FalconNoExhaustDefend(Active)) && W93BasicDefenseAllowed(src, Identity) && (!forcedAlly || defenders.Count == 0)
                && !VisionCannotDefend && !W6CannotDefend && !cannotDefend && !W6WrappedInMetal;   // 웨이브6 검수 C — 금속에 휘감기다(32150) 방어 불가
            int reduced = Math.Max(0, amount - HeroDef_);
            // 멜터 — "must defend against Melter's attacks with an ally they control, if able."
            // 조종 중인 준비된 동료가 있을 때만 동료 방어가 강제된다. 동료가 없으면
            // 히어로 방어·그냥 맞기 모두 자유롭게 고를 수 있다(전에는 히어로 방어를 강제했다).
            // 코어 재검사 — 방어 이벤트 차단도 mustDefend 기준이다. 동료 방어가 불가능하면
            // ("if able"이 성립하지 않으면) 공중제비 등 방어 수단도 평소대로 쓸 수 있다.
            // v3.15.23 — 결정 목록 5번(전부 차단): mustDefend면 이 창의 동료 방어 외
            //   모든 선택지(그냥 맞기·히어로 방어·공중제비·코스믹 플라이트·역할 업그레이드
            //   난입·방어 이벤트·교차 방어)를 막는다. 동료 방어가 불가능하면 평소대로 허용.
            bool mustDefend = forcedAlly && defenders.Count > 0;
            p.Add(targetedAlly != null ? $"그냥 맞는다 ({Josa.Iga(targetedAlly.Name)} 예상 피해 {amount})" : $"그냥 맞는다 (예상 피해 {amount})", "none",
                mustDefend ? "가능한 방어 수단이 있어 그냥 맞을 수 없습니다"
                    : piercingAttack ? "관통" : null, !mustDefend);
            p.Add($"방어한다 (피해 {reduced}점)", "hero", "방어력 " + HeroDef_, heroCanDefend, ActiveIndex);
            bool noOtherDefenders = W73NoOtherDefenders;   // v3.16.2 — 42016 도발
            p.Add(cannotDefend || noOtherDefenders ? "동료가 방어 (방어 불가)" : defenders.Count > 0 ? "동료가 방어" : "동료가 방어 (가능한 동료 없음)",
                "ally", null, defenders.Count > 0 && !cannotDefend && !noOtherDefenders, ActiveIndex);
            // v3.16.9 — 콜로서스(45031): 공격받을 때 손에서 플레이해 소진하지 않고 방어자로 선언.
            if (Hand.Any(x => x.Def != null && x.Def.Code == "45031"))
            {
                bool w82Colossus = targetedAlly == null && !cannotDefend && W82CanOfferColossus();
                p.Add("콜로서스 (손에서 플레이 · 소진 없음)", "w82colossus", null, w82Colossus, ActiveIndex);
            }
            // v3.16.11 — 밤프!(48006): 장착된 적이 공격할 때 버려 소진 없이 방어자로 선언한다.
            if (targetedAlly == null && !cannotDefend && !mustDefend && W84CanOfferBamf(src))
                p.Add("밤프! (소진 없이 방어)", "w84bamf", null, true, ActiveIndex);

            // 코어 재검사 — 공중제비(01003)는 Hero Interrupt가 아니라 Interrupt (defense)라
            // 일상 형태에서 공격을 받아도 쓸 수 있다.
            bool canBackflip = allowBackflip && targetedAlly == null && !mustDefend && !W6WrappedInMetal && Hand.Any(c => c.Def.Code == "01003");   // 결정8-8
            p.Add("공중제비 (피해 0)", "backflip", null, canBackflip);

            bool hasFlight = Form == Form.Hero && !mustDefend && !W6WrappedInMetal   // 결정8-8
                && Play.Any(c => c.Def.Code == "01017" && !IsTextBlanked(c));
            p.Add("코스믹 플라이트 (피해 3 방지)", "flight", null, hasFlight);
            // v3.10 — 역할 업그레이드 난입(위세·뻔뻔한 방어·단호한 방어).
            // 웨이브6 검수 D — 위세는 기본 방어 난입이라 소진된 히어로는 쓸 수 없다.
            bool w6SwaggerAvail = Form == Form.Hero && !mustDefend && !cannotDefend && !VisionCannotDefend && !W6WrappedInMetal && !W6CannotDefend && !Identity.Exhausted &&   // 구간32 E3   // 구간24 E7 — 기본 방어 전제
                Play.Any(c => c.Def != null && (c.Def.Code == "32177" || c.Def.Code == "32186"));
            p.Add("위세 (방어 +3 · 준비)", "w6swagger", null, w6SwaggerAvail);
            bool w6BrazenAvail = Form == Form.Hero && !mustDefend && !W6WrappedInMetal &&   // 결정8-8
                Play.Any(c => c.Def != null && c.Def.Code == "32178");
            p.Add("뻔뻔한 방어 (피해 3 방지 · 반격 3)", "w6brazen", null, w6BrazenAvail);
            // 웨이브6 검수 D — 단호한 방어는 방어 선언이 전제라 소진된 히어로는 쓸 수 없다.
            bool w6DeterminedAvail = Form == Form.Hero && !mustDefend && !cannotDefend && !VisionCannotDefend && !W6WrappedInMetal && !W6CannotDefend && !Identity.Exhausted &&   // 구간32 E3   // 구간24 E7 — 방어 선언 전제
                Play.Any(c => c.Def != null && c.Def.Code == "32189") && MainScheme != null;
            p.Add("단호한 방어 (공격을 위협 제거로)", "w6determined", null, w6DeterminedAvail);

            // v3.1 — 발키리 방패 여전사(25011) · 비전 질량 증가(26012)
            bool canShieldMaiden = IsValkyrie && Form == Form.Hero && !mustDefend && !cannotDefend && !W6WrappedInMetal && src != null &&   // 결정8-8
                Hand.Any(c => c.Def.Code == "25011") &&
                src.Attachments != null && src.Attachments.Any(a => a.Def.Code == "25002") &&
                CanAfford(ComputeCost(CardDatabase.Get("25011")));
            p.Add("방패 여전사 (방어 +2 · 소진 없음)", "shieldmaiden", null, canShieldMaiden);
            // Wave 10 — "하루 종일 할 수도 있어"(56047): 소진 없이 방어자로 선언
            bool canAllDay = W101CanOfferAllDay(src) && !mustDefend && !cannotDefend && !W6WrappedInMetal;   // 결정8-8
            p.Add("\"하루 종일 할 수도 있어\" (소진 없이 방어)", "w101allday", null, canAllDay, ActiveIndex);
            bool canMassIncrease = Form == Form.Hero && !mustDefend && !cannotDefend && !W6WrappedInMetal && !Identity.Exhausted && VisionDense &&   // 결정8-8   // 웨이브4 재검사(26) — 방어 선언이라 준비 상태여야 한다
                Hand.Any(c => c.Def.Code == "26012") && CanAfford(ComputeCost(CardDatabase.Get("26012")));
            p.Add("질량 증가 (피해 모두 방지)", "massincrease", null, canMassIncrease);
            // v3.12 — 사이킥 주의 돌리기(34033): 공격 피해를 다른 적이 받는다.
            bool canMisdirect = Form == Form.Hero && !mustDefend && !W6WrappedInMetal && src != null &&   // 결정8-8
                Hand.Any(c => c.Def.Code == "34033" && !IsTextBlanked(c)) && CanAfford(ComputeCost(CardDatabase.Get("34033"))) &&   // 구간33 A3 — 본문 무효면 제시하지 않는다
                HasTrait(Identity, "Psionic") && Enemies.Any(e => e != null && e != src);
            p.Add("사이킥 주의 돌리기 (다른 적이 받는다)", "psychicmisdirection", null, canMisdirect);
            // v3.8 — 최선의 방어…(25020): 방어 값 대신 공격 값으로 방어한다.
            // 구간24 E7 — 비실체 비전은 방어할 수 없으므로 최선의 방어…도 제시하지 않는다.
            bool canBestDefense = Form == Form.Hero && !mustDefend && !cannotDefend && !W6WrappedInMetal && !VisionCannotDefend && Identity != null && !Identity.Exhausted && V38InHand("25020") != null &&   // 결정8-8
                CanAfford(ComputeCost(CardDatabase.Get("25020")));
            // 구간24 P2 — 드래곤팽 +2는 공격 중에만이라 방어 표시는 상시 +1 포함 HeroAtk만.
            p.Add($"최선의 방어… (공격력 {HeroAtk}로 방어)", "bestdefense", null, canBestDefense);

            // v2.0 Phase 2 — 교차 방어(D-8): 다른 플레이어의 준비된 영웅·동료도 방어 후보가 된다.
            // 원작: 다른 플레이어가 방어하면 그 플레이어가 이 공격의 대상이 된다(1.3 Enemy Attacks).
            // v2.0 P5 (D-3) — 시간대가 분리된 동안에는 다른 시간대 플레이어가 방어할 수 없다.
            // v3.5 — 위험(Peril): 이 카드를 해결하는 동안 다른 플레이어가 도울 수 없다.
            PlayerState attackTarget = Active;
            // 멜터(01132) — 자기 동료로 방어해야 하는 상황이면 교차 방어로 우회할 수 없다.
            if (PlayerCount > 1 && !PerilResolving && !mustDefend && !cannotDefend && !W73NoOtherDefenders)
            {
                foreach (PlayerState q in PlayersInPlayerOrder())
                {
                    if (q == Active || q.Defeated || q.Identity == null) continue;
                    if (KangCrossZoneBlocked(attackTarget, q)) continue;   // 다른 시간대 — 상호작용 차단
                    using (As(q))
                    {
                        if (Form == Form.Hero && (!Identity.Exhausted || W97FalconNoExhaustDefend(q)) && W93BasicDefenseAllowed(src, Identity) && !W6WrappedInMetal && !VisionCannotDefend && !W6CannotDefend)   // 32150·영구 위상 상태 방어 불가(교차 방어 포함) · Wave 9 적의 사격 유도
                        {
                            int qReduced = Math.Max(0, amount - HeroDef_);
                            p.Add($"{q.Label} {Josa.Iga(HeroName)} 방어 (피해 {qReduced}점)", "crosshero:" + q.Index, "방어력 " + HeroDef_, true, q.Index);
                        }
                        if (Play.Any(c => c.Def.Kind == CardType.Ally && !c.Exhausted && W93BasicDefenseAllowed(src, c) && !W91CannotDefend(c) && !W99AllyCannotDefend(src, c)) &&
                            !(W94DividedLoyaltiesInPlay && !CanAfford(1)))
                            p.Add($"{q.Label}의 동료가 방어", "crossally:" + q.Index, null, true, q.Index);
                        // 나이트크롤러 검수 — 밤프!(48006): 다른 플레이어가 공격받아도
                        // 나이트크롤러가 소진 없이 방어자로 설 수 있다.
                        if (targetedAlly == null && W84CanOfferBamfFor(q, src))
                            p.Add($"{q.Label} 밤프! (소진 없이 방어)", "crossbamf:" + q.Index, null, true, q.Index);
                        // 방패 여전사(25011)는 "공격할 때"라 다른 플레이어가 대상이어도 발키리가 끼어들 수 있다.
                        if (IsValkyrie && Form == Form.Hero && !W6WrappedInMetal && src != null &&   // 결정8-8
                            Hand.Any(c => c.Def.Code == "25011") &&
                            src.Attachments != null && src.Attachments.Any(a => a.Def.Code == "25002") &&
                            CanAfford(ComputeCost(CardDatabase.Get("25011"))))
                            p.Add($"{q.Label} 방패 여전사 (방어 +2 · 소진 없음)", "crossshield:" + q.Index, null, true, q.Index);
                        // 구간24 P4 — 교차 방어하는 영웅도 "방어할 때"라 최선의 방어…·질량 증가를 쓸 수 있다.
                        if (Form == Form.Hero && !Identity.Exhausted && !W6WrappedInMetal && !VisionCannotDefend && V38InHand("25020") != null &&   // 결정8-8
                            CanAfford(ComputeCost(CardDatabase.Get("25020"))))
                            p.Add($"{q.Label} 최선의 방어… (공격력 {HeroAtk}로 방어)", "crossbestdefense:" + q.Index, null, true, q.Index);
                        if (Form == Form.Hero && !Identity.Exhausted && !W6WrappedInMetal && VisionDense &&   // 결정8-8
                            Hand.Any(c => c.Def.Code == "26012") && CanAfford(ComputeCost(CardDatabase.Get("26012"))))
                            p.Add($"{q.Label} 질량 증가 (피해 모두 방지)", "crossmassincrease:" + q.Index, null, true, q.Index);
                        // Wave 10 — 다른 플레이어의 "하루 종일 할 수도 있어"(56047) 교차 방어
                        if (!mustDefend && !W6WrappedInMetal && W101CanOfferAllDay(src))   // 결정8-8
                            p.Add($"{q.Label} \"하루 종일 할 수도 있어\" (소진 없이 방어)", "crossallday:" + q.Index, null, true, q.Index);
                    }
                }
            }

            // 정리3 항목13 — 방어 선택 직전 상태를 장부에 연다. 2026-12-29 RRG — ★부스트 27122로 공격이
            // 간접 피해가 돼도 방어 선언은 그대로 유효하므로 방어 소모를 되돌리지 않는다(장부는 유지).
            DefenseCommitment defenseCommitment = BeginDefenseCommitment(src);
            int pick = Choose(p);
            string mode = pick >= 0 && pick < p.Options.Count ? (string)p.Options[pick].Tag : "none";

            // 교차 방어로 고른 경우 — 해결과 공격 대상을 그 플레이어 기준으로 바꾼다.
            int defIndex = ActiveIndex;
            if (mode != null && mode.StartsWith("cross", StringComparison.Ordinal))
            {
                int colon = mode.IndexOf(':');
                int ci;
                if (colon > 0 && int.TryParse(mode.Substring(colon + 1), out ci) && ci >= 0 && ci < Players.Count)
                {
                    PlayerState helper = Players[ci];
                    mode = mode.StartsWith("crossbestdefense", StringComparison.Ordinal) ? "bestdefense"
                        : mode.StartsWith("crossmassincrease", StringComparison.Ordinal) ? "massincrease"
                        : mode.StartsWith("crossshield", StringComparison.Ordinal) ? "shieldmaiden"
                        : mode.StartsWith("crossallday", StringComparison.Ordinal) ? "w101allday"
                        : mode.StartsWith("crossbamf", StringComparison.Ordinal) ? "w84bamf"
                        : mode.StartsWith("crosshero", StringComparison.Ordinal) ? "hero" : "ally";
                    ActiveIndex = helper.Index;
                    LastDefenderPlayer = helper;
                    defenders = Play.Where(c => c.Def.Kind == CardType.Ally && !c.Exhausted && W93BasicDefenseAllowed(src, c) && !W91CannotDefend(c) && !W99AllyCannotDefend(src, c)).ToList();
                    Say($"{helper.Label}의 {Josa.Iga(IdentityName)} 대신 막습니다 — 이 공격의 대상이 {helper.Label}로 바뀝니다.");
                }
                else mode = "none";
            }

            // 웨이브5 검수 — 고도 우위 감소분 조정: 동료 방어는 원래 피해로 되돌리고,
            // 교차 방어는 방어하는 플레이어의 고도 우위 기준으로 다시 계산한다.
            if (ActiveIndex != defIndex && mode != "ally")
            {
                amount += heightReduction;
                int beforeHeight = amount;
                amount = W5FAttackDamageReduction(amount, src);
                heightReduction = beforeHeight - amount;
            }
            else if (mode == "ally" && heightReduction > 0)
            {
                amount += heightReduction;
                heightRestored = ActiveIndex == defIndex;
                if (!heightRestored) heightReduction = 0;
            }

            // v3.12.1 — 방어자 선언(동료)을 먼저 확정하고, 그 뒤에 부스트 ★능력을 해결한다.
            //   원작 순서: 방어자 선언 → 부스트 공개 · ★능력 해결 → 공격 피해.
            Card preAlly = null;
            Card w105Swordsman = null;   // Wave 10 — 소드맨(58022) 소진 없는 방어자
            if (mode == "ally" && defenders.Count > 0)
            {
                preAlly = p.PickedCard != null && defenders.Contains(p.PickedCard)
                    ? p.PickedCard
                    : PickCharacter("방어할 동료", defenders);
                // v3.16.14 — 분열된 충성(50173): 동료 방어는 자원 1개 추가 비용.
                if (preAlly != null && Play.Contains(preAlly) && !W94PayDividedLoyalties(preAlly))
                {
                    mode = "none";
                    preAlly = null;
                }
                if (preAlly != null && Play.Contains(preAlly))
                {
                    LastDefender = preAlly;
                    preAlly.Exhausted = true;
                    Say($"{Josa.Iga(preAlly.Name)} 방어합니다.");
                }
                else mode = "none";
            }
            // 방어자 선언 기록을 ★부스트 해결보다 먼저 확정한다 — 감옥의 혼란(07011)·
            // 에너지 발사체(07027) ★부스트가 방어 여부/방어자를 보고, 그 해결 시점은
            // RRG v1.8 p.8-9 공격 3단계(피해 계산 전)다. 아래에서 다시 확정한다.
            LastDefendingCharacter = mode == "ally" ? preAlly
                : mode == "w105swordsman" ? w105Swordsman
                : (mode == "hero" || mode == "bestdefense" || mode == "massincrease" || mode == "shieldmaiden" || mode == "w6swagger" || mode == "w6determined" || mode == "w84bamf" || mode == "w101allday") ? Identity
                : null;
            LastAttackUndefended = LastDefendingCharacter == null;
            // 근사 구조 개선 — 소드맨(58022)은 부스트 카드가 뒤집힌 뒤에만 반응한다.
            // 방어 선언 시점에 묻지 않고 반응 창만 무장해, 부스트 공개 지점
            // (RevealPendingAttackBoost)이 뒤집힌 직후·★ 해결 전에 제시하게 한다.
            // 부스트가 없는 공격에서는 무장하지 않는다(구간60 E1).
            bool w105SwordsmanWindow = mode == "none" && targetedAlly == null && !cannotDefend &&
                (BoostCards.Count > 0 || HasPendingAttackBoostFor(src));
            if (w105SwordsmanWindow)
            {
                W105SwordsmanWindowAttacker = src;
                W105SwordsmanDeclared = null;
                if (!HasPendingAttackBoostFor(src))
                {
                    // 이미 뒤집힌 부스트 — ★ 사전 해결 전에 제시한다.
                    W105SwordsmanWindowAttacker = null;
                    w105Swordsman = W105OfferSwordsmanDefender(src);
                    if (w105Swordsman != null)
                    {
                        mode = "w105swordsman";
                        LastDefender = w105Swordsman;
                        LastDefendingCharacter = w105Swordsman;
                        LastAttackUndefended = false;
                        amount += heightReduction;   // 고도 우위는 히어로 피해만 줄인다(동료 방어와 동일)
                        Say($"소드맨: 소진하지 않고 방어자로 선언합니다.");
                    }
                }
            }
            // 위험한 사업 FAQ(RRG v1.8 Appendix IV p.58): 그린 고블린 공격 중 ★부스트로
            // 마지막 광기 카운터가 제거되면 즉시 노먼 오스본으로 뒤집히고, 공격 피해는
            // 노먼의 ATK(대시 = 0, 보정 포함) + 부스트 아이콘으로 다시 계산한다.
            // 구간5B — 지연 부스트는 각 방어 분기에서 방어 보정 결정 뒤에 공개하며,
            // ★ 사전 해결·공격력 재계산·방어 동료 격파 판정은 그 공개 지점에서 한다.
            if (!HasPendingAttackBoostFor(src))
            {
            int atkBeforeBoost = src != null && src == Villain ? VillainAtk : 0;
            Card villainBeforeBoost = Villain;
            // 부스트 ★능력을 공격 피해 전에 해결한다(01154 충격 폭발 · 울트론 드론 등).
            if (!BoostPreResolved) ResolveBoostEffectsPreDamage();
            if (IsRiskyBusiness && villainBeforeBoost != null && Villain != villainBeforeBoost &&
                IsNormanSide && src == villainBeforeBoost)
            {
                int delta = atkBeforeBoost - VillainAtk;
                if (delta != 0)
                {
                    amount = Math.Max(0, amount - delta);
                    Say($"노먼 오스본으로 뒤집혀 공격 피해를 다시 계산합니다. (공격 {amount})");
                }
            }
            else if (src != null && src == Villain && villainBeforeBoost == Villain && VillainAtk != atkBeforeBoost)
            {
                // 웨이브2 재검사 — ★부스트로 장착물이 붙어 ATK가 바뀌면(쇠사슬 추 04084 +1) RRG 공격 4단계
                //   피해 계산은 그 보정을 포함한다. amount는 부스트 해결 전 ATK로 계산돼 있어 차이만큼 고친다.
                amount = Math.Max(0, amount + (VillainAtk - atkBeforeBoost));
                Say($"부스트 효과로 공격력이 바뀌어 공격 피해를 다시 계산합니다. (공격 {amount})");
            }
            // 부스트 효과로 방어 동료가 격파되면 남은 공격은 방어되지 않은 공격으로 해결된다(재정).
            if (mode == "w105swordsman" && w105Swordsman != null &&
                !((w105Swordsman.Owner ?? Active).Play.Contains(w105Swordsman)))
            {
                Say($"소드맨이 부스트 효과로 격파되어 남은 공격은 방어되지 않은 공격으로 해결됩니다.");
                amount = Math.Max(0, amount - heightReduction);
                mode = "none";
                LastDefender = null;
            }
            if (mode == "ally" && preAlly != null && !Play.Contains(preAlly))
            {
                Say($"{Josa.Iga(preAlly.Name)} 부스트 효과로 격파되어 남은 공격은 방어되지 않은 공격으로 해결됩니다.");
                mode = "none";
                // 웨이브5 검수 — 아이덴티티가 받게 됐으므로 고도 우위 감소를 다시 적용한다.
                if (heightRestored) { amount = Math.Max(0, amount - heightReduction); heightRestored = false; }
            }
            }
            // 방어자 선언 여부 기록 — ★부스트(감옥의 혼란·에너지 발사체)와 카드 문구(번개 폭발 등)가 본다.
            // 방어 이벤트(공중제비 등)로 막아도 방어자가 선언되지 않았으면 방어되지 않은 공격이다.
            LastDefendingCharacter = mode == "ally" ? preAlly
                : mode == "w105swordsman" ? w105Swordsman
                : (mode == "hero" || mode == "bestdefense" || mode == "massincrease" || mode == "shieldmaiden" || mode == "w6swagger" || mode == "w6determined" || mode == "w84bamf" || mode == "w101allday") ? Identity
                : null;
            LastAttackUndefended = LastDefendingCharacter == null;
            // 근사 구조 개선 — 소드맨 반응 창이 무장됐으면 여기서 부스트를 공개한다.
            // 공개 지점이 뒤집힌 직후 소드맨을 제시하고, 선언되면 방어자로 확정한다.
            // 아이콘은 amount에 이미 더해지므로 뒤 분기의 재공개는 무동작이다.
            if (w105SwordsmanWindow && mode == "none" && HasPendingAttackBoostFor(src))
            {
                RevealPendingAttackBoost(ref amount, ref overkill, src);
                W105SwordsmanWindowAttacker = null;
                if (W105SwordsmanDeclared != null &&
                    (W105SwordsmanDeclared.Owner ?? Active).Play.Contains(W105SwordsmanDeclared))
                {
                    w105Swordsman = W105SwordsmanDeclared;
                    mode = "w105swordsman";
                    LastDefender = w105Swordsman;
                    LastDefendingCharacter = w105Swordsman;
                    LastAttackUndefended = false;
                    amount += heightReduction;   // 고도 우위는 히어로 피해만 줄인다(동료 방어와 동일)
                    Say($"소드맨: 소진하지 않고 방어자로 선언합니다.");
                }
                else if (W105SwordsmanDeclared != null)
                {
                    // ★ 효과로 소드맨이 격파됐으면 남은 공격은 방어되지 않은 공격이다.
                    Say($"소드맨이 부스트 효과로 격파되어 남은 공격은 방어되지 않은 공격으로 해결됩니다.");
                    LastDefender = null;
                    LastDefendingCharacter = null;
                    LastAttackUndefended = true;
                }
                W105SwordsmanDeclared = null;
            }
            // 울트론 (II) — 공격 중 드론 수가 바뀌면 공격력을 다시 계산한다(재정).
            if (src != null && src.Def != null && src.Def.Code == "01135" && AttackDroneBonusBase >= 0)
            {
                int extraDrones = EngagedDroneCount(AttackDroneBonusPlayer ?? Active) - AttackDroneBonusBase;
                if (extraDrones > 0)
                {
                    amount += extraDrones;
                    Say($"울트론 (II): 공격 중 드론 {extraDrones}명 증가 → 공격력 +{extraDrones}");
                }
            }

            try
            {
                W6InEnemyAttack = true;

            // Wave 10 — 리더 공격 보정 추가분: 방어되지 않은 공격이면 +1 더 (합계 +2)
            if (LastAttackUndefended)
                amount += (W103LeaderAttackBonus(src, true) - W103LeaderAttackBonus(src, false))
                        + (W104LeaderAttackBonus(src, true) - W104LeaderAttackBonus(src, false));

            // 웨이브7 감사 B — 공중 폭격(40152) +1 ATK를 실제 방어자/대상 기준으로 보정한다.
            {
                int w72Delta = W72AerialBombardmentDelta(src, LastDefendingCharacter ?? targetedAlly, attackTarget);
                if (w72Delta != 0)
                {
                    amount = Math.Max(0, amount + w72Delta);
                    Say($"공중 폭격: 공격 대상의 [[비행]] 여부에 따라 공격력을 {(w72Delta > 0 ? "+" : "")}{w72Delta} 보정합니다. (공격 {amount})");
                }
            }

            // 레커 — 방어되지 않은 공격은 공격력 +2
            if (mode == "none" && src != null && !IsTextBlanked(src) && (src.Def.Code == "07002" || src.Def.Code == "07003" || src.Def.Code == "24065"))   // 구간9 근사 — 본문 무효 검사
            {
                amount += 2;
                Say("레커: 방어되지 않은 공격 → 공격력 +2");   // 구간23 재검수 — 중복 삼항 정리
            }

            // v3.10 — 역할 업그레이드 난입 처리.
            int w6DefBonus = 0;
            if (mode == "w6swagger")
            {
                w6DefBonus = W6OfferSwaggerDefense();
                // 웨이브6 검수 D — 확인 창에서 취소하면 공격이 사라지면 안 된다. 무방비로 받는다.
                mode = w6DefBonus > 0 ? "hero" : "none";
            }
            if (mode == "w6brazen")
            {
                Card up = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "32178");
                bool brazenPaid;
                using (RecordDefensePaymentAs("뻔뻔한 방어"))   // 큰 변경 — 간접 전환 시 결제 복원
                    brazenPaid = up != null && W6PayAny(1, up.Name);
                // 웨이브6 검수 D — 지불을 취소하면 공격이 사라지면 안 된다. 무방비로 받는다.
                if (!brazenPaid) mode = "none";
                else
                {
                    Play.Remove(up);
                    up.Zone = Zone.Removed;   // 게임에서 제거(승리 영역 아님)
                    PlayerState brazenOwner = Active;
                    RecordDefenseRestore("뻔뻔한 방어", () =>
                    {
                        if (up.Zone == Zone.Removed && !brazenOwner.Play.Contains(up))
                        {
                            up.Zone = Zone.Play;
                            brazenOwner.Play.Add(up);
                        }
                    });
                    RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B — 방어 결정 뒤 부스트 공개
                    int tonfaBrazen = W117OfferTonfa(src);   // 구간65 P2 — 톤파는 피해 계산 때(부스트 공개 뒤)
                    int real = Math.Max(0, amount - 3 - tonfaBrazen);
                    // 큰 변경 — 간접 전환으로 카드·결제가 복원됐으면 반격 피해는 주지 않는다(이중 이득 방지).
                    bool brazenRolledBack = DefenseRollbackHappened(src);
                    Say(brazenRolledBack
                        ? "뻔뻔한 방어: 간접 피해로 바뀌어 반격 피해는 없습니다."
                        : $"뻔뻔한 방어: 피해 3점을 막고 공격한 적에게 피해 3점. (남은 피해 {real})");
                    if (!brazenRolledBack && src != null && Enemies.Contains(src)) DealDamage(src, 3, false, up.Name, true);
                    // 웨이브6 검수 D — 동료가 직접 공격 대상이면 남은 피해는 그 동료에게 간다.
                    // 방어 선언이 아니므로 "방어한 뒤" 반응(AfterHeroDefended)도 열지 않는다.
                    Card brazenTarget = targetedAlly != null && AllPlay.Contains(targetedAlly) ? targetedAlly : Identity;   // 구간39 E5
                    // Wave 11 중앙 검수 — 전량 방지(real 0)여도 강화된 턱(62031)은 발동한다.
                    if (real <= 0 && !GameEnded) W115AugmentedJaws(src, brazenTarget);
                    int actualBrazen = real > 0 && !GameEnded ? StrikeTarget(brazenTarget, real, source, stunOnDamage, false, src) : 0;
                    // 정리3 항목13 — 전량 방지여도 간접 전환분은 배정해야 한다(플래그 누수 방지).
                    bool brazenIndirect = real <= 0 && ConsumeIndirectConversion(source, src);
                    if (brazenTarget != Identity) TdDirectAssaultAllyDefeated(src, brazenTarget);
                    if (!brazenIndirect) RecordGmwAttackStrike(brazenTarget, amount - tonfaBrazen);   // 구간16 — 방지 3점은 준 피해를 줄이지 않는다
                    if (real <= 0 && !GameEnded) AnimateEnemyStrike(brazenTarget, src, 0);
                    W117AfterHeroDefended(src, -1, -1, actualBrazen);   // 톤파 보복 지급(정확 방어 아님)
                    if (brazenTarget == Identity) AfterHeroDefended(src, source, actualBrazen); // 구간11 방어 라벨
                    if (stunOnDamage && actualBrazen > 0) AddStatus(brazenTarget, Status.Stunned, "기절");
                    AfterVillainDamagedCharacter(brazenTarget, actualBrazen, src);
                    Ui.Refresh();
                    return;
                }
            }
            if (mode == "w6determined")
            {
                Card up = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "32189");
                // 웨이브6 검수 D — 지불을 취소하면 공격이 사라지면 안 된다. 무방비로 받는다.
                if (up == null || !W6PayAny(2, up.Name)) mode = "none";
                else
                {
                    // 웨이브6 검수 D — "When you defend"라 히어로가 방어자로 소진된다.
                    Identity.Exhausted = true;
                    Play.Remove(up);
                    up.Zone = Zone.Removed;   // 게임에서 제거(승리 영역 아님)
                    // 구간5 재검수 — 단호한 방어도 히어로가 방어자로 선언되므로 전문 방어 등
                    // 방어 보정 창(OfferDefenseBoosts, 펄서 실드 포함)을 부스트 공개 전에 연다.
                    int determinedDefense = OfferDefenseBoosts(HeroDef_ + ValkyrieDefenseBonus(src));
                    RevealPendingAttackBoost(ref amount, ref overkill, src, allowIndirectConvert: false);   // 구간5B
                    determinedDefense += W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                    int determinedThreat = Math.Max(0, amount - determinedDefense);
                    RecordGmwAttackStrike(Identity, 0);   // 구간16 — 피해 대신 위협 제거라 준 피해 없음
                    Say($"단호한 방어: 이 공격은 피해를 주는 대신 메인 음모에서 위협을 제거합니다. (공격 {amount} - 방어력 {determinedDefense} = 위협 {determinedThreat})");
                    if (!GameEnded && determinedThreat > 0) RemoveThreat(MainScheme, determinedThreat, up.Name, ThreatRemovalSource.Direct);
                    W115AugmentedJaws(src, Identity);   // Wave 11 중앙 검수 — 강화된 턱(62031) 전량 대체 시에도
                    W117AfterHeroDefended(src, determinedDefense, amount, 0);   // 톤파 보복·방향 전환 숙련 정확 방어
                    AfterHeroDefended(src, source, 0, determinedDefense);
                    ResolveDesperateDefenseReady(0);   // 구간10 재검수 — 단호한 방어에서도 필사의 방어 준비
                    OfferWave1BUnflappable();   // 구간10 근사2 — 방어자로 선언돼 피해 0이라 침착함 제시
                    Ui.Refresh();
                    return;
                }
            }

            if (mode == "backflip")
            {
                Card ev = Hand.First(c => c.Def.Code == "01003");
                DiscardFromHand(ev);
                Say("공중제비! 공격 피해를 모두 방지합니다.");
                OfferMorphogenetics(ev);   // 구간8 — [[방어]] 이벤트 플레이 뒤 형태 유전
                Ui.Animate(AnimKind.Banner, null, "공중제비!");
                Ui.Sound(SoundKind.Thwart);
                RevealPendingAttackBoost(ref amount, ref overkill, src, allowIndirectConvert: false);   // 구간5B — 부스트는 공개·★ 해결하되 피해는 방지
                W117OfferTonfa(src);   // 구간65 P2 — 톤파는 피해 계산 때(부스트 공개 뒤)
                RecordGmwAttackStrike(Identity, amount);   // 구간16 — 전량 방지도 준 피해는 그대로
                W115AugmentedJaws(src, Identity);   // Wave 11 중앙 검수 — 강화된 턱(62031) 전량 방지 시에도
                W117AfterHeroDefended(src, -1, -1, 0);   // 톤파 보복 지급
                AfterHeroDefended(src, source, 0); // 구간11 방어 라벨(공중제비)
                AnimateEnemyStrike(Identity, src, 0); // 전량 방지 — 피해 숫자 0으로 표시
                Ui.Refresh();
                Ui.Pause(360);
                return;
            }

            if (mode == "flight")
            {
                Card flight = Play.First(c => c.Def.Code == "01017" && !IsTextBlanked(c));
                PlayerState flightOwner = Active;
                DiscardFromPlay(flight, "코스믹 플라이트");
                // 큰 변경 — 간접 전환 시 코스믹 플라이트를 플레이 영역으로 복원.
                RecordDefenseRestore("코스믹 플라이트", () =>
                {
                    if (flightOwner.Discard.Remove(flight))
                    {
                        flight.Zone = Zone.Play;
                        flightOwner.Play.Add(flight);
                    }
                });
                RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                int tonfaFlight = W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                int real = Math.Max(0, amount - 3 - tonfaFlight);
                Say($"코스믹 플라이트! 피해 3점을 방지합니다. (남은 피해 {real})");
                Ui.Animate(AnimKind.Banner, null, "코스믹 플라이트!");
                if (real <= 0 && !GameEnded) W115AugmentedJaws(src, Identity);   // Wave 11 중앙 검수 — 강화된 턱 전량 방지 시에도
                int actualFlight = real > 0 ? StrikeTarget(Identity, real, source, stunOnDamage, false, src) : 0;
                bool flightIndirect = real <= 0 && ConsumeIndirectConversion(source, src);   // 정리3 항목13
                if (!flightIndirect) RecordGmwAttackStrike(Identity, amount - tonfaFlight);   // 구간16 — 방지 3점은 준 피해를 줄이지 않는다
                if (real <= 0) AnimateEnemyStrike(Identity, src, 0);
                W117AfterHeroDefended(src, -1, -1, actualFlight);   // 톤파 보복 지급
                AfterHeroDefended(src, source, actualFlight); // 구간11 방어 라벨(코스믹 플라이트)
                if (stunOnDamage && actualFlight > 0) AddStatus(Identity, Status.Stunned, "기절");
                AfterVillainDamagedCharacter(Identity, actualFlight, src);   // v3.15.1 — 실제 피해 기준(강인함 0피해면 반응 없음)
                Ui.Refresh();
                return;
            }
            if (mode == "w101allday")
            {
                // Wave 10 — "하루 종일 할 수도 있어"(56047): 결제 실패 시 무방비로 받는다
                if (!W101UseAllDayDefense())
                {
                    mode = "none";
                    LastDefendingCharacter = null;
                    LastAttackUndefended = true;
                }
                else
                {
                    int allDayDef = OfferDefenseBoosts(HeroDef_ + ValkyrieDefenseBonus(src));
                    RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B — 전문 방어 결정 뒤 부스트 공개
                    allDayDef += W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                    int realAllDay = Math.Max(0, amount - allDayDef);
                    int actualAllDay = StrikeTarget(Identity, realAllDay, source + " (방어)", stunOnDamage, false, src);
                    W117AfterHeroDefended(src, allDayDef, amount, actualAllDay);   // 톤파 보복·방향 전환 숙련(64018) 정확 방어
                    ResolveNeverBackDownStun(src, actualAllDay);
                    if (stunOnDamage && actualAllDay > 0) AddStatus(Identity, Status.Stunned, "기절");
                    AfterVillainDamagedCharacter(Identity, actualAllDay, src);
                    if (realAllDay > 0) AfterWave1BEnemyAttack(src, realAllDay, Form == Form.Hero, actualAllDay);
                    AfterHeroDefended(src, source, actualAllDay, allDayDef);
                    ResolveDesperateDefenseReady(actualAllDay);   // 구간10 재검수
                    if (actualAllDay <= 0) OfferWave1BUnflappable();   // 구간10 근사2
                    Ui.Refresh();
                    return;
                }
            }
            if (mode == "shieldmaiden")
            {
                Card ev = Hand.First(c => c.Def.Code == "25011");
                bool shieldPaid;
                using (RecordDefensePaymentAs("방패 여전사"))   // 큰 변경 — 간접 전환 시 결제·카드 복원
                    shieldPaid = MtsPayAndDiscard(ev, "방패 여전사");
                if (!shieldPaid)
                {
                    // 결제 취소로 공격이 사라지면 안 된다 — 원래 대상이 무방비로 받는다.
                    RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                    using (As(attackTarget))
                    {
                        int actualNone = StrikeTarget(Identity, amount, source, stunOnDamage, false, src);
                        if (stunOnDamage && actualNone > 0) AddStatus(Identity, Status.Stunned, "기절");
                        AfterVillainDamagedCharacter(Identity, actualNone, src);
                    }
                    Ui.Refresh();
                    return;
                }
                Say("방패 여전사: 발키리가 소진되지 않고 방어자로 선언됩니다. (방어 +2)");
                // 구간24 A3 — 형태 유전은 결제 헬퍼(MtsPayAndDiscard/V38PayAndDiscard)가 이미 제시한다.
                V38AfterDefenseCardPlayed(ev);   // 구간24 E5 — [[방어]] 카드 플레이 뒤 물처럼 흐르듯(26016)
                // 발키리의 창(25005)은 죽음의 빛 적 방어 시 합계 +2 — 상시 +1은 HeroDef_에,
                // 추가 +1은 ValkyrieDefenseBonus에 있어 기본 방어력과 같은 보정을 받는다.
                // 방어자로 선언됐으므로 물러서지 않는다(14014) 등 방어 난입 창도 연다.
                int shieldDef = OfferDefenseBoosts(HeroDef_ + ValkyrieDefenseBonus(src) + 2);
                RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                shieldDef += W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                int real = Math.Max(0, amount - shieldDef);
                int actualShield = StrikeTarget(Identity, real, source + " (방어)", stunOnDamage, false, src);
                W117AfterHeroDefended(src, shieldDef, amount, actualShield);   // 톤파 보복·방향 전환 숙련 정확 방어
                ResolveNeverBackDownStun(src, actualShield);
                if (stunOnDamage && actualShield > 0) AddStatus(Identity, Status.Stunned, "기절");
                AfterVillainDamagedCharacter(Identity, actualShield, src);   // v3.15.1 — 실제 피해 기준
                if (real > 0) AfterWave1BEnemyAttack(src, real, Form == Form.Hero, actualShield);
                AfterHeroDefended(src, source, actualShield, shieldDef);
                ResolveDesperateDefenseReady(actualShield);   // 구간10 재검수
                if (actualShield <= 0) OfferWave1BUnflappable();   // 구간10 근사2
                Ui.Refresh();
                return;
            }
            if (mode == "massincrease")
            {
                Card ev = Hand.First(c => c.Def.Code == "26012");
                if (!MtsPayAndDiscard(ev, "질량 증가")) { mode = "none"; LastDefendingCharacter = null; LastAttackUndefended = true; }
                else
                {
                // 웨이브4 재검사(26) — 비전이 방어자로 선언되므로 소진하고, 방어한 뒤 반응도 거친다.
                Identity.Exhausted = true;
                Say("질량 증가: 비전이 방어해 이 공격의 피해를 모두 방지합니다.");
                Ui.Animate(AnimKind.Banner, null, "질량 증가!");
                // 구간24 A3 — 형태 유전은 결제 헬퍼(MtsPayAndDiscard/V38PayAndDiscard)가 이미 제시한다.
                V38AfterDefenseCardPlayed(ev);   // [[방어]] 카드 플레이 뒤 물처럼 흐르듯
                // 구간5 재검수 — 질량 증가도 히어로가 방어자로 선언되므로 전문 방어 등
                // 방어 보정 창을 부스트 공개 전에 연다(피해 전량 방지라 방어력 수치는 쓰지 않음).
                OfferDefenseBoosts(HeroDef_ + ValkyrieDefenseBonus(src));
                RevealPendingAttackBoost(ref amount, ref overkill, src, allowIndirectConvert: false);   // 구간5B
                W117OfferTonfa(src);   // 구간65 P2 — 톤파는 피해 계산 때(부스트 공개 뒤)
                RecordGmwAttackStrike(Identity, amount - HeroDef_);   // 구간16 — 방어 선언이라 DEF 차감 뒤가 준 피해
                W115AugmentedJaws(src, Identity);   // Wave 11 중앙 검수 — 강화된 턱 전량 방지 시에도
                W117AfterHeroDefended(src, -1, -1, 0);   // 톤파 보복 지급
                AfterHeroDefended(src, source, 0, HeroDef_);
                ResolveDesperateDefenseReady(0);   // 구간10 재검수 — 질량 증가에서도 필사의 방어 준비
                OfferWave1BUnflappable();   // 구간10 재검수 — 질량 증가 방어에서도 침착함 제시
                // 구간24 P5 — 기절은 공격이 해결된 뒤에 붙인다(방어 시점 즉시 아님).
                if (src != null && Enemies.Contains(src) && !GameEnded)
                {
                    AddStatus(src, Status.Stunned, "기절");
                    Say("질량 증가: 공격이 해결된 뒤 공격한 적을 기절시킵니다.");
                }
                Ui.Refresh();
                return;
                }
            }
            if (mode == "psychicmisdirection")
            {
                Card ev = Hand.FirstOrDefault(c => c.Def.Code == "34033");
                if (ev == null || !MtsPayAndDiscard(ev, "사이킥 주의 돌리기")) { mode = "none"; LastDefendingCharacter = null; LastAttackUndefended = true; }
                else
                {
                var others = Enemies.Where(e => e != null && e != src).ToList();
                Card other = others.Count == 1 ? others[0] : PickEnemy("사이킥 주의 돌리기 — 피해를 받을 적", true, true, true, new[] { src });   // 구간33 E5 — 대체 대상 고르기는 공격이 아니라 경호가 막지 않는다
                if (other == null) other = others.FirstOrDefault();
                if (other == null) { mode = "none"; LastDefendingCharacter = null; LastAttackUndefended = true; }
                else
                {
                RevealPendingAttackBoost(ref amount, ref overkill, src, allowIndirectConvert: false);   // 구간5B
                Say($"사이킥 주의 돌리기: 이 공격의 피해 {amount}점을 {Josa.Iga(other.Name)} 대신 받습니다.");
                Ui.Animate(AnimKind.Banner, null, "사이킥 주의 돌리기!");
                // 모킹버드(04004) — 이 공격의 모든 피해 방지에는 대신 받는 적에게
                // 이전되는 피해도 포함된다. 관통 강인함 벗기기도 하지 않는다.
                bool mockingbirdPrevent = CurrentAttackDamagePrevented(src);
                // v3.15.15 — RRG Piercing: 피해를 대신 받는 적이 새 공격 대상이므로, 0피해가 아닐 때만 그 적의 강인함을 벗긴다.
                // v3.15.18 — amount > 0 가드만으로는 부족하다. DealDamage 내부 방지(방어구 흡수·면역 등)로
                //   최종 피해가 0이 되면 벗긴 강인함을 되돌린다(RRG Piercing p.32 "would deal no damage").
                //   플레이어 공격의 StrikeAndRetaliate 스냅샷·복원 패턴과 같다.
                int toughBeforeRedirect = 0;
                if (!mockingbirdPrevent && amount > 0 && EnemyAttackHasPiercing(src) && other.Tough)
                {
                    toughBeforeRedirect = SnapshotToughCards(other);
                    StripAllTough(other, "관통");
                }
                W115AugmentedJaws(src, Identity);   // Wave 11 중앙 검수 — 공격받은 캐릭터(아이덴티티) 강인함 버리기
                RecordGmwAttackStrike(other, amount);   // 구간16 — 피해를 대신 받는 적이 공격 상대
                int dealtRedirect = mockingbirdPrevent ? 0 : DealDamage(other, amount, overkill, "사이킥 주의 돌리기", true);   // 구간33 A3 — 원 공격의 압살을 그대로 넘긴다
                if (mockingbirdPrevent && amount > 0)
                    Say($"모킹버드: 이 공격의 피해 {amount}점을 전부 방지합니다.");
                if (toughBeforeRedirect > 0 && dealtRedirect <= 0) RestoreToughCards(other, toughBeforeRedirect);
                AfterHeroDefended(src, source, 0); // 구간11 방어 라벨
                Ui.Refresh();
                return;
                }
                }
            }
            // v3.8 — 최선의 방어…(25020): 방어 값 대신 공격 값으로 방어한다.
            if (mode == "bestdefense")
            {
                int defense;
                if (!V38DefendWithAtk(out defense)) { mode = "none"; LastDefendingCharacter = null; LastAttackUndefended = true; }
                else
                {
                Identity.Exhausted = true;
                Say($"{Josa.Iga(HeroName)} 최선의 방어…로 방어합니다 (공격력 {defense})");
                // 구간5 재검수 — 최선의 방어…도 히어로가 방어자로 선언되므로 전문 방어 등
                // 방어 보정 창 전체(물러서지 않는다·펄서 실드 포함)를 부스트 공개 전에 연다.
                defense = OfferDefenseBoosts(defense, defenseIsAtk: true);
                RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                defense += W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                int realBest = Math.Max(0, amount - defense);
                int actualBest = StrikeTarget(Identity, realBest, source + " (방어)", stunOnDamage, false, src);
                W117AfterHeroDefended(src, defense, amount, actualBest);   // 톤파 보복·방향 전환 숙련 정확 방어
                ResolveNeverBackDownStun(src, actualBest);
                if (stunOnDamage && actualBest > 0) AddStatus(Identity, Status.Stunned, "기절");
                AfterVillainDamagedCharacter(Identity, actualBest, src);   // v3.15.1 — 실제 피해 기준
                AfterHeroDefended(src, source, actualBest, defense);
                ResolveDesperateDefenseReady(actualBest);   // 구간10 재검수
                if (actualBest <= 0) OfferWave1BUnflappable();
                if (realBest > 0) AfterWave1BEnemyAttack(src, realBest, Form == Form.Hero, actualBest);
                Ui.Refresh();
                return;
                }
            }
            if (mode == "w84bamf")
            {
                // v3.16.11 — 밤프!: 소진 없이 방어자로 선언하고, 탤리 호! 반응까지 제안한다.
                Card bamfAttacker = src;
                if (!W84UseBamfDefense(bamfAttacker)) { mode = "none"; }
                else
                {
                    int defense = OfferDefenseBoosts(HeroDef_ + ValkyrieDefenseBonus(src));
                    RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                    defense += W117OfferTonfa(src);   // 구간65 P2 — 피해 계산 때
                    int realBamf = Math.Max(0, amount - defense);
                    int actualBamf = StrikeTarget(Identity, realBamf, source + " (방어)", stunOnDamage, false, src);
                    W117AfterHeroDefended(src, defense, amount, actualBamf);   // 톤파 보복·방향 전환 숙련 정확 방어
                    ResolveNeverBackDownStun(src, actualBamf);   // 구간13 근사 — 밤프! 방어에서도 물러서지 않는다 기절 해결
                    if (stunOnDamage && actualBamf > 0) AddStatus(Identity, Status.Stunned, "기절");
                    AfterVillainDamagedCharacter(Identity, actualBamf, src);
                    if (realBamf > 0) AfterWave1BEnemyAttack(src, realBamf, Form == Form.Hero, actualBamf);
                    AfterHeroDefended(src, source, actualBamf, defense);
                    ResolveDesperateDefenseReady(actualBamf);   // 구간10 재검수
                    if (actualBamf <= 0) OfferWave1BUnflappable();   // 구간10 근사2 — 밤프! 방어에서도 침착함 제시
                    if (!GameEnded) W84ResolveRiposte(actualBamf);
                    if (!GameEnded) W84AfterHeroDefended(src, actualBamf);
                    Ui.Refresh();
                    return;
                }
            }
            if (mode == "w82colossus")
            {
                // v3.16.9 — 손에서 콜로서스를 내고 소진 없이 방어자로 선언한다.
                Card col = W82PlayColossusAsDefender();
                if (col == null) { mode = "none"; }
                else
                {
                    LastDefender = col;
                    LastDefendingCharacter = col;
                    LastAttackUndefended = false;
                    RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                    int actualCol = StrikeTarget(col, amount, source + " (방어)", stunOnDamage, false, src);
                    TdDirectAssaultAllyDefeated(src, col);
                    if (stunOnDamage && actualCol > 0) AddStatus(col, Status.Stunned, "기절");
                    AfterVillainDamagedCharacter(col, actualCol, src);
                    W95AfterAllyDefended();   // 구간51 P5 — 동료 방어 뒤 의무 카운터
                    Ui.Refresh();
                    return;
                }
            }
            if (mode == "hero")
            {
                W116BasicDefenseInProgress = true;   // 구간65 E1 — 기본 방어 사용 중 표시
                // 구간46 E3 — 기본 방어 소진 비용을 먼저 치러야 극저온 지각 준비가 방어 뒤에도 남는다.
                // Wave 9 — 적의 사격 유도(53011): 팔콘은 방어할 때 소진되지 않는다.
                if (!W97FalconNoExhaustDefend(Active)) Identity.Exhausted = true;
                else Say("적의 사격 유도: 팔콘은 소진되지 않고 방어합니다.");
                W81OfferFreeze(src);   // Wave 8 — 아이스맨 기본 방어 난입
                W106OfferGauntlets();   // Wave 10 — 헤라클레스의 건틀릿(59013) 방어 시 보복
                // v3.16.2 — 사일록 Psi-Energy Control(기본 방어) · 곡예 비행(방어 +1).
                W73PsiEnergyControl();
                w6DefBonus += W73OfferSoaringAcrobatics(Identity, "방어", 0);
                w6DefBonus += W105OfferDisarmingDefense(src);   // Wave 10 — 무력화 방어(58033) 방어 +2
                // 웨이브2 결정 35 — 급속 성장(13005): 기본 방어(DEF) 사용 시에도 제시한다.
                // 자이언트 전환 + 이번 방어에 방어력 +2(HeroDef_ 플래그), 방어 뒤 되돌린다.
                V192OfferRapidGrowthDefense();
                // 웨이브3 재검사 — 베놈의 권총(20010)은 기본 방어(DEF) 사용에도 +1.
                int pistolDef = Wave3PistolBoost(HeroDef_);
                // v1.8.6 — 방어력 보정 난입(전문 방어 · 필사의 방어)을 한 창에 모아 보여 준다.
                int defense = OfferDefenseBoosts(pistolDef + ValkyrieDefenseBonus(src) + w6DefBonus);
                defense = Math.Max(0, defense + W111BasicPowerBonus(Identity, "방어"));   // Wave 11 중앙 검수 — 스틱(60029) 기본 방어 ±1
                defense += W84OfferSynch("방어");   // 47018 싱크 — 기본 방어 +1
                defense += W97BattlefieldBonus("방어");   // Wave 9 — 전장 파악(53010)
                defense = W71OfferProbabilityBoost(defense, "방어");   // v3.16 확률장
                bool desperate = DesperateDefenseUsed;
                RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B — 전문 방어 등 방어 보정 결정 뒤 부스트 공개
                // 구간65 E1 — 부스트 공개로 얻은 닌자 일격 +3을 이번 방어에 합산한다.
                defense += W116ConsumePendingDefenseBonus();
                W116BasicDefenseInProgress = false;
                defense += W117OfferTonfa(src);   // 구간65 P2 — 톤파는 피해 계산 때(부스트 공개 뒤)
                Say($"{Josa.Iga(HeroName)} 방어합니다 (방어력 {defense})");
                int real = Math.Max(0, amount - defense);
                // v3.9 — 위상 상태 질량 형태의 섀도우캣은 방어하는 동안 피해를 받지 않는다.
                if (real > 0 && W6PhasedDefending)
                {
                    real = 0;
                    Say("위상 상태: 섀도우캣은 방어하는 동안 피해를 받지 않습니다.");
                    Ui.Animate(AnimKind.Banner, null, "위상 상태!");
                }
                int heroHpLeft = Identity.MaxHp - Identity.Damage;
                int actualHeroDef = StrikeTarget(Identity, real, source + " (방어)", stunOnDamage, false, src);
                if (Active != null) Active.V192RapidGrowthDef = false;   // 급속 성장 방어 +2는 이번 사용만
                if (Identity.Damage >= Identity.MaxHp) ApplyRadioactiveExcess(src, Math.Max(0, real - heroHpLeft));
                if (stunOnDamage && actualHeroDef > 0) AddStatus(Identity, Status.Stunned, "기절");
                AfterVillainDamagedCharacter(Identity, actualHeroDef, src);   // v3.15.1 — 실제 피해 기준
                if (actualHeroDef > 0) Wave3OfferShedIt(Identity); // 구간18 A2 실제 피해 기준   // v2.8 털어내기(20028)
                W117AfterHeroDefended(src, defense, amount, actualHeroDef);   // Wave 11 구간 G — 톤파 보복·방향 전환 숙련 정확히 방어
                AfterHeroDefended(src, source, actualHeroDef, defense);
                W105AfterHeroDefended(src, actualHeroDef);   // Wave 10 — 무력화 방어 후속(장착물 버리기)
                if (!GameEnded) W84ResolveRiposte(actualHeroDef);   // 나이트크롤러 검수 — 되받아치기(48018)
                if (!GameEnded) W84AfterHeroDefended(src, actualHeroDef);   // v3.16.11 — 완전 제압 · 어스토니싱 엑스맨
                W73HeroDefenseTookDamage = actualHeroDef > 0;   // v3.16.2 — 봉쇄 전략(위협 1/2)
                if (!GameEnded) W74AfterHeroDefended();      // v3.16.3 — 방어 전문가
                // 웨이브5 검수 A — 기본 방어 사용 뒤 반응(고스트 킥·환상적인 공중제비·내면의 힘·방어 메커니즘).
                if (!GameEnded) SmOfferBasicPowerResponse("defense");
                if (!GameEnded) W95AfterHeroBasicPower();   // Wave 9 — 슈리 반응 · 의무 카운터
                if (!GameEnded) W114AfterBasicPower(Active);   // Wave 11 구간 D — 증거 수집(61001a, 기본 방어)
                W6AfterSwaggerDefense();   // v3.10 위세 — 방어 뒤 히어로 준비
                GmwAfterHeroDefended(actualHeroDef);   // 웨이브3 재검사 — 방지·강인함 뒤 실제 피해 기준(16017·16018·16009)
                W6OfferProtectTheSenator();   // v3.10 의원 보호 — 방어 뒤 자원 2로 준비
                // 웨이브2 재검사(퀵실버) — 14014는 "이 공격으로 피해를 받지 않았다면"이라
                // 방지·강인함 뒤 실제 피해(actualHeroDef) 기준이고, 플래그는 이번 공격에서
                // 반드시 거둔다(전에는 피해가 들어가면 남아 다음 무피해 방어에서 오발동했다).
                if (V192NoDamageStun)
                {
                    V192NoDamageStun = false;
                    if (actualHeroDef <= 0 && !GameEnded && src != null && Enemies.Contains(src))
                    {
                        AddStatus(src, Status.Stunned, "기절");
                        Say("물러서지 않는다: 피해를 받지 않아 공격한 적이 기절합니다.");
                    }
                }
                // v3.14 — 오늘은 안 돼!(38016) · 갬빗의 길드 아머(37005)
                // 웨이브6 검수 — "피해를 받지 않았다면"은 강인함·방지 뒤 실제 피해 기준이다.
                W65AfterDefenseResolved(src, actualHeroDef);
                W65AfterNoDamageDefense(src, actualHeroDef);
                // v1.8.5 — 필사의 방어: 이 공격으로 피해를 받지 않았다면 히어로를 준비시킨다.
                // 전수 재검사 — 강인함·방지로 실제 피해가 0이어도 "받지 않은" 것이다.
                if (desperate && actualHeroDef <= 0 && !GameEnded)
                {
                    TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    Say("필사의 방어: 피해를 받지 않아 히어로가 준비됩니다.");
                    Ui.Animate(AnimKind.Banner, null, "준비!");
                }
                if (actualHeroDef <= 0) OfferWave1BUnflappable();
                if (real > 0) AfterWave1BEnemyAttack(src, real, Form == Form.Hero, actualHeroDef);
                W6AfterDefended();   // v3.9 — 섀도우캣: 방어를 마치면 질량 형태를 뒤집는다.
                Ui.Refresh();
                return;
            }

            if (mode == "w105swordsman" && w105Swordsman != null)
            {
                // Wave 10 — 소드맨(58022): 소진하지 않고 방어 (조종자가 다른 플레이어일 수 있다)
                Card sw = w105Swordsman;
                PlayerState swOwner = sw.Owner ?? Active;
                RevealPendingAttackBoost(ref amount, ref overkill, src);   // 구간5B
                if (swOwner.Play.Contains(sw))
                {
                    LastDefender = sw;
                    int swHpLeft = sw.MaxHp - sw.Damage;
                    int actualSw;
                    using (As(swOwner)) actualSw = StrikeTarget(sw, amount, source + " (소드맨 방어)", stunOnDamage, false, src);
                    TdDirectAssaultAllyDefeated(src, sw);
                    if (overkill && amount > swHpLeft && !swOwner.Play.Contains(sw) && actualSw > 0)
                    {
                        Say($"압살! 초과 피해 {amount - swHpLeft}점이 {swOwner.HeroName}에게");
                        using (As(swOwner))
                            RecordActivationDamage(DealDamage(Identity, amount - swHpLeft, false, source + " (압살)", stunOnDamage));
                    }
                    AfterVillainDamagedCharacter(sw, actualSw, src);
                    if (amount > 0 && swOwner.Form == Form.Hero) AfterWave1BEnemyAttack(src, amount, true, 0);
                    if (!GameEnded) W84AfterDefended(src, actualSw, sw);
                    SmAfterAllyDefended(sw, src);
                    if (!GameEnded) W73AfterAllyDefended(sw);
                    W95AfterAllyDefended();   // 구간51 P5 — 동료 방어 뒤 의무 카운터
                    Ui.Refresh();
                    return;
                }
                mode = "none";
                LastDefender = null;
                LastDefendingCharacter = null;
                LastAttackUndefended = true;
            }
            if (mode == "ally" && defenders.Count > 0)
            {
                Card ally = preAlly;
                if (ally != null && Play.Contains(ally))
                {
                    LastDefender = ally;      // v1.8.7 — 이번 공격의 실제 대상은 이 동료다(영웅 보복 발동 금지)
                    ally.Exhausted = true;
                    Say($"{Josa.Iga(ally.Name)} 방어합니다.");
                    // 웨이브5 검수 A — 스파이더 UK(27012) 난입: 방어할 때 공격한 적에게
                    //   [[웹 워리어]] 수만큼 피해. 공격자가 격파되면 공격은 여기서 끝난다.
                    if (SmSpiderUkInterrupt(ally, src)) { DiscardPendingAttackBoost(src); W95AfterAllyDefended(); Ui.Refresh(); return; }   // 구간51 P5 — 공격이 일찍 끝나도 방어한 것이다
                    // 스칼렛 위치(14002) 동료는 기본 방어 능력이 없어 방어 시 부스트 능력이 발동하지 않는다(2026-12-27 수정).
                    // 구간5B — 방어 동료 선언 뒤 부스트 공개·★ 해결. ★로 동료가 격파되면
                    // 남은 공격은 방어되지 않은 공격으로 해결된다.
                    RevealPendingAttackBoost(ref amount, ref overkill, src);
                    if (!Play.Contains(ally))
                    {
                        Say($"{Josa.Iga(ally.Name)} 부스트 효과로 격파되어 남은 공격은 방어되지 않은 공격으로 해결됩니다.");
                        mode = "none";
                        LastDefender = null;
                        LastDefendingCharacter = null;
                        LastAttackUndefended = true;
                        if (heightRestored) { amount = Math.Max(0, amount - heightReduction); heightRestored = false; }
                        goto allyBranchDone;
                    }
                    int hpLeft = ally.MaxHp - ally.Damage;
                    // 구간16 E4·P10 — 동료 방어자는 방어력이 없어 이 양이 준 피해다.
                    // 뒤의 방지 난입은 준 피해를 줄이지 않으므로 기록을 잠근다.
                    RecordGmwAttackStrike(ally, amount, locked: true);
                    int excess = 0;   // 방지 난입 뒤 최종 amount로 다시 계산한다(아래)
                    // v3.9 — 나이트크롤러(32011): [[엑스맨]] 캐릭터가 적의 공격으로 피해를 받으려 할 때 방지.
                    if (HasTrait(ally, "X-Men"))
                    {
                        var ncBox = new int[] { amount };
                        // v3.15.17 — 항목 I: 나이트크롤러 난입을 공용 큐로 해결한다(원문 Interrupt).
                        //   ResolveTriggerQueue는 반환값이 없어, 옛 RunReactions의 "썼는가"는
                        //   offer.Use를 감싼 anyUsed 플래그로 대신 센다(Use가 true를 돌려준 경우만 참 —
                        //   RunReactions의 anyUsed와 같은 조건). box 비교가 아니라 Use 반환을 보는
                        //   이유는, Use가 성공해도 box가 그대로일 수 있는 경우를 틀리지 않기 위해서다.
                        var ncOffers = W6NightcrawlerOffers(ncBox);
                        bool ncUsed = false;
                        foreach (ReactionOffer ncOffer in ncOffers)
                        {
                            if (ncOffer == null || ncOffer.Use == null) continue;
                            Func<bool> ncOrigUse = ncOffer.Use;
                            ncOffer.Use = () =>
                            {
                                bool ok = false;
                                try { ok = ncOrigUse(); }
                                catch { ok = false; }
                                if (ok) ncUsed = true;
                                return ok;
                            };
                        }
                        ResolveOffersViaQueue(ncOffers, "피해를 받으려 할 때", TriggerKind.Interrupt,
                            StageLabel + " 난입!",
                            () => $"피해 {ncBox[0]}점을 받으려 합니다. 나이트크롤러로 방지할까요?");
                        if (ncUsed)
                        {
                            amount = ncBox[0];
                            Ui.Refresh();
                            if (amount <= 0) { ConsumeIndirectConversion(source, src); return; }   // 정리3 항목13
                        }
                    }
                    // 코드42 검수 — 42014 공중 개입은 동료가 공격 피해를 받을 때도 제시한다.
                    if (amount > 0 && src != null)
                    {
                        var aiBox = new int[] { amount };
                        var aiOffers = W73AttackInterruptOffers(aiBox, src, ally, aerialInterventionOnly: true);   // 구간41 E2 — 42004는 공격 개시 창에서만
                        if (aiOffers.Count > 0)
                        {
                            ResolveOffersViaQueue(aiOffers, "피해를 받으려 할 때", TriggerKind.Interrupt,
                                StageLabel + " 난입!",
                                () => $"피해 {aiBox[0]}점을 받으려 합니다. 공중 개입으로 방지할까요?");
                            amount = aiBox[0];
                            Ui.Refresh();
                            if (amount <= 0) { ConsumeIndirectConversion(source, src); if (!GameEnded) W73AfterAllyDefended(ally); W95AfterAllyDefended(); Ui.Refresh(); return; }
                        }
                    }
                    amount = OfferStandTogetherInterrupt(amount, src);   // 구간22 E7 — 동료가 방어해 피해를 받을 때도 함께 맞선다
                    amount = W115IronFistPrevent(ally, amount);   // Wave 11 구간 E — 아이언 피스트(62012) 방어 난입
                    amount = W116MoonKnightDefend(ally, src, amount);   // Wave 11 구간 F — 문 나이트(63039) 방어 난입
                    if (amount <= 0) { ConsumeIndirectConversion(source, src); if (!GameEnded) W73AfterAllyDefended(ally); W95AfterAllyDefended(); Ui.Refresh(); return; }   // 정리3 항목13
                    if (amount <= 0) { ConsumeIndirectConversion(source, src); if (!GameEnded) W73AfterAllyDefended(ally); W95AfterAllyDefended(); Ui.Refresh(); return; }   // 정리3 항목13
                    excess = Math.Max(0, amount - hpLeft);
                    // v2.8 — 재집결(19032): 공격으로 격파되려는 동료를 손으로 되돌린다.
                    if (amount >= hpLeft && !ally.Tough && Wave3OfferRegroup(ally)) { ConsumeIndirectConversion(source, src, amount); Ui.Refresh(); return; }   // 구간18 P4 · 정리3 항목13
                    // v1.8.2 — 남은 체력이 적어도 표시 숫자는 원래 피해량 그대로
                    int actualAlly = StrikeTarget(ally, amount, source + " (동료 방어)", stunOnDamage, false, src);
                    // v3.0 — 직접 공격(21105): 그 공격으로 동료가 격파되면 어벤져스 타워에 피해 3.
                    // 웨이브4 재검사 — 2장이 붙어 있으면 각 복사본이 강제 난입을 가지므로 장수만큼.
                    int directAssaults = IsTowerDefense && src != null && !Play.Contains(ally)
                        ? src.Attachments.Count(a => a.Def.Code == "21105" && !IsTextBlanked(a)) : 0;
                    if (directAssaults > 0)
                    {
                        Say($"직접 공격: 동료가 격파되어 어벤져스 타워에 피해 {3 * directAssaults}점");
                        TdDamageTower(3 * directAssaults, "직접 공격");
                    }
                    // v3.15.15 — RRG Overkill: 동료가 그 공격으로 **격파됐을 때만** 초과 피해를 이전한다.
                    //   강인함으로 막혀 살아남았으면(StrikeTarget이 0피해로 끝남) 초과 피해는 이전하지 않는다.
                    //   격파 판정은 Play 잔존 여부로 본다(DefeatAlly가 Play에서 빼므로, 재집결·레드 대거 구출도 포함).
                    if (overkill && excess > 0 && !Play.Contains(ally))
                    {
                        Say($"압살! 초과 피해 {excess}점이 {HeroName}에게");
                        Ui.Pause(220);
                        int bellExcess = IsVenomScenario && src == Villain ? SmBellTowerPreventAttackDamage(excess) : excess;
                        if (bellExcess > 0) RecordActivationDamage(DealDamage(Identity, bellExcess, false, source + " (압살)", stunOnDamage));
                    }
                    // 방사능 축적(07022): 썬더볼이 준 초과 피해는 그의 부가 음모에 위협으로 놓인다.
                    if (!Play.Contains(ally)) ApplyRadioactiveExcess(src, excess);
                    if (stunOnDamage && actualAlly > 0)
                    {
                        if (Play.Contains(ally)) AddStatus(ally, Status.Stunned, "기절");
                    }
                    // v3.15.1 — 음파 변환기(01118) 등 '피해를 입힌 뒤' 반응은 실제로 입힌 피해로 판정한다.
                    //  (예전엔 Math.Min(amount, hpLeft) 를 넘겨 강인함·피해 방지로 0피해여도 기절이 걸렸다.)
                    AfterVillainDamagedCharacter(ally, actualAlly, src);
                    // v3.15.11 — 털어내기(20028): 가디언 동료가 공격으로 피해를 받았을 때도 반응한다.
                    if (actualAlly > 0) Wave3OfferShedIt(ally);
                    // v2.7 — 그루트(동료 16047): 방어한 뒤 피해 2 치료.
                    // 웨이브3 확인 필요 10 — 선택 반응(Response)이라 사용 여부를 묻는다.
                    // 구간15 P1 — 회복 효과는 피해 0이어도 개시 가능(확정 판정).
                    if (ally.Def.Code == "16047" && Play.Contains(ally) && !IsTextBlanked(ally))
                    {
                        var gp = new ChoicePrompt { Title = "그루트", Message = "그루트가 방어했습니다. 피해 2점을 치료할까요?", PreviewCode = "16047", CancelLabel = "넘어간다" };
                        gp.Add("피해 2 치료");
                        gp.Add("넘어간다");
                        if (Choose(gp) == 0) Heal(ally, 2);
                    }
                    // 전수 재검사 — 동료가 방어했으면 히어로가 받은 피해는 0이다(10016).
                    if (amount > 0 && Form == Form.Hero) AfterWave1BEnemyAttack(src, amount, true, 0);
                    if (!GameEnded) W84AfterDefended(src, actualAlly, ally);   // 나이트크롤러 검수 — 어스토니싱 엑스맨(48020)
                    SmAfterAllyDefended(ally, src);   // v3.3 스파이더 UK
                    if (!GameEnded) W73AfterAllyDefended(ally);   // v3.16.2 — 워패스
                    W95AfterAllyDefended();   // 구간51 P5 — 동료 방어 뒤 의무 카운터
                    // 구간51 E1 — 동료 방어는 기본 능력 사용이 아니다(DEF 없음, FFG 재정)라 티찰라·도라 반응 없음
                    W64OfferHangarBay(ally);          // v3.13 격납고 — 방어하고 살아남은 동료 준비
                    Ui.Refresh();
                    return;
                }
            }

            allyBranchDone:
            // 구간5B — 방어자가 없거나 방어 취소로 떨어진 경우도 여기서 부스트를 공개한다.
            RevealPendingAttackBoost(ref amount, ref overkill, src);
            // 구간65 P1 — 톤파(64020)는 "당신에 대한 공격의 피해를 계산할 때"라
            // 방어자로 서지 않은 공격에서도 쓸 수 있다(방어 +1은 무방비라
            // 의미가 없고 보복 1을 노리는 선택). 동료가 직접 대상이면 제외.
            if (targetedAlly == null) W117OfferTonfa(src);
            if (forcedAlly)
            {
                Say("멜터: 방어할 동료가 없어 공격을 그대로 받습니다.");
            }
            // v3.10 — 로버트 켈리: 방어되지 않은 공격의 피해를 그가 받는다.
            if (targetedAlly == null && W72InterceptAllyForAttack() != null)
            {
                Card guard = W72InterceptAllyForAttack();
                Say($"{(guard.Def.Code == "40079" ? "몰록" : guard.Name)}: 방어되지 않은 공격의 피해를 대신 받습니다.");
                int guardHpLeft = guard.MaxHp - guard.Damage;
                StrikeTarget(guard, amount, source, stunOnDamage, false, src);
                TdDirectAssaultAllyDefeated(src, guard);
                // 웨이브7 검수 B — 압살이면 몰록 격파 초과 피해가 아이덴티티로 이전된다.
                if (overkill && amount > guardHpLeft && !Play.Contains(guard))
                {
                    Say($"압살! 초과 피해 {amount - guardHpLeft}점이 {HeroName}에게");
                    RecordActivationDamage(DealDamage(Identity, amount - guardHpLeft, false, source + " (압살)", stunOnDamage));
                }
                W72CheckMorlocks();
                W72CheckHope();
                W117AfterHeroDefended(src, -1, -1, 0);   // 구간65 P1 — 톤파 보복 지급
                Ui.Refresh();
                return;
            }
            if (targetedAlly == null && W6KellyTakesUndefended())
            {
                Say("로버트 켈리: 방어되지 않은 공격의 피해를 그가 받습니다.");
                StrikeTarget(W6RobertKelly, amount, source + " (로버트 켈리)", stunOnDamage, false, src);
                TdDirectAssaultAllyDefeated(src, W6RobertKelly);
                W6CheckKelly();
                W117AfterHeroDefended(src, -1, -1, 0);   // 구간65 P1 — 톤파 보복 지급
                Ui.Refresh();
                return;
            }
            if (targetedAlly != null && AllPlay.Contains(targetedAlly))
            {
                // v3.15.22 — 동료가 공격 대상인 방어되지 않은 공격: 피해는 그 동료에게 간다
                // (RRG Attacks Against Allies). 압살 초과 피해만 조종자 아이덴티티로 이전한다.
                // 구간39 E5 — 다른 플레이어의 동료(호프 등)가 대상이어도 그 동료가 맞는다.
                PlayerState allyController = Players.FirstOrDefault(p => p != null && p.Play.Contains(targetedAlly)) ?? Active;
                Say($"{Josa.Iga(targetedAlly.Name)} {source}의 공격을 그대로 받습니다.");
                int allyHpLeft = targetedAlly.MaxHp - targetedAlly.Damage;
                amount = OfferStandTogetherInterrupt(amount, src);   // 구간22 E7 — 동료가 직접 공격 대상일 때도 함께 맞선다
                if (amount <= 0)
                {
                    ConsumeIndirectConversion(source, src);   // 정리3 항목13
                    AfterVillainDamagedCharacter(targetedAlly, 0, src);
                    V311AfterUndefendedAttack(src, 0);
                    Ui.Refresh();
                    return;
                }
                // 구간18 P4 — 직접 대상 동료도 재집결 제시(강인함이면 격파 안 되므로 제외).
                if (amount >= allyHpLeft && !targetedAlly.Tough && Wave3OfferRegroup(targetedAlly))
                {
                    ConsumeIndirectConversion(source, src, amount);   // 정리3 항목13
                    AfterVillainDamagedCharacter(targetedAlly, 0, src);
                    V311AfterUndefendedAttack(src, amount);
                    if (amount > 0) AfterWave1BEnemyAttack(src, amount, true, 0);
                    Ui.Refresh();
                    return;
                }
                int actualAllyHit = StrikeTarget(targetedAlly, amount, source, stunOnDamage, false, src);
                // 웨이브4 재검사 — 직접 공격(21105)은 동료가 직접 공격 대상이어도,
                //   그 공격으로 격파되면 타워 피해 3(붙은 장수만큼)을 준다.
                int directAssaults2 = IsTowerDefense && src != null && !AllPlay.Contains(targetedAlly)   // 구간39 E5
                    ? src.Attachments.Count(a => a.Def.Code == "21105" && !IsTextBlanked(a)) : 0;
                if (directAssaults2 > 0)
                {
                    Say($"직접 공격: 동료가 격파되어 어벤져스 타워에 피해 {3 * directAssaults2}점");
                    TdDamageTower(3 * directAssaults2, "직접 공격");
                }
                if (!AllPlay.Contains(targetedAlly))   // 구간39 E5
                {
                    if (overkill && amount > allyHpLeft && actualAllyHit > 0)
                    {
                        int excess = amount - allyHpLeft;
                        // 구간39 E5 — 초과 피해는 동료 조종자의 아이덴티티로 이전한다.
                        Card excessTarget = allyController != null && allyController.Identity != null
                            ? allyController.Identity : Identity;
                        Say($"압살! 초과 피해 {excess}점이 {excessTarget.Name}에게");
                        Ui.Pause(220);
                        int bellExcess = IsVenomScenario && src == Villain ? SmBellTowerPreventAttackDamage(excess) : excess;
                        if (bellExcess > 0) RecordActivationDamage(DealDamage(excessTarget, bellExcess, false, source + " (압살)", stunOnDamage));
                    }
                    ApplyRadioactiveExcess(src, Math.Max(0, amount - allyHpLeft));
                }
                AfterVillainDamagedCharacter(targetedAlly, actualAllyHit, src);
                if (actualAllyHit > 0) Wave3OfferShedIt(targetedAlly); // 구간18 A2 직접 대상 동료
                V311AfterUndefendedAttack(src, amount);   // 동료 대상이어도 "attacks you"
                if (amount > 0) AfterWave1BEnemyAttack(src, amount, true, 0);
                Ui.Refresh();
                return;
            }
            Say($"{source}의 공격을 그대로 받습니다.");
            int undefendedHpLeft = Identity.MaxHp - Identity.Damage;
            int actualUndefended = StrikeTarget(Identity, amount, source, stunOnDamage, false, src);
            W117AfterHeroDefended(src, -1, -1, actualUndefended);   // 구간65 P1 — 톤파 보복 지급
            if (Identity.Damage >= Identity.MaxHp) ApplyRadioactiveExcess(src, Math.Max(0, amount - undefendedHpLeft));
            V311AfterUndefendedAttack(src, amount);   // v3.11 하이드라 화염 병사
            // 업소빙 맨 환경 강제 반응은 AttackPlayer가 공격 종료 뒤 한 번만 처리한다(웨이브2 재검사).
            if (stunOnDamage && actualUndefended > 0) AddStatus(Identity, Status.Stunned, "기절");
            AfterVillainDamagedCharacter(Identity, actualUndefended, src);   // v3.15.1 — 실제 피해 기준
            if (actualUndefended > 0) Wave3OfferShedIt(Identity); // 구간18 A2 실제 피해 기준
            if (amount > 0) AfterWave1BEnemyAttack(src, amount, Form == Form.Hero, actualUndefended);
            Ui.Refresh();
            }
            finally
            {
                W116BasicDefenseInProgress = false;   // 구간65 E1 — 기본 방어 표시 누수 방지
                W6InEnemyAttack = false;
                EndDefenseCommitment(defenseCommitment);   // 정리3 항목13
                if (ActiveIndex != defIndex) ActiveIndex = defIndex;
            }
        }

        /// <summary>히어로가 방어한 뒤의 반응 — 불굴의 정신(준비), 카운터 펀치(반격 피해).</summary>
        private void AfterHeroDefended(Card attacker, string source, int actualDamage = -1, int defense = -1)
        {
            AfterHeroDefendedCount++;
            // 결정5 — 이 플레이어는 이번 공격에서 이미 반응을 열었다.
            if (Active != null) _afterHeroDefendedPlayers.Add(Active);
            W72AfterHeroDefended(attacker);   // 웨이브7 검수 B — 애용 무기 · 기세 축적
            if (GameEnded) return;
            V192AfterHeroDefended();
            // v3.16 — 아스카니의 아들(40009): 방어한 뒤 자원을 써 위협 제거.
            W71OfferAskaniSon(attacker, source);

            var offers = new List<ReactionOffer>();
            // v3.15.11 — 카운터 펀치(19014)·진정한 투지(18031)·불굴의 정신(19019).
            offers.AddRange(Wave3AfterHeroDefendedOffers(attacker, source));
            // 정리1A C8 — 불굴의 정신(01082·16018·19019·26017) 공용 처리:
            //   방어 해결 뒤 시점(AfterHeroDefended 큐), 히어로가 이미 준비 상태여도 개시 가능,
            //   본문 무효 사본은 제시하지 않는다. 사본마다 반응할 수 있어 코드별 offer를 각각 둔다.
            foreach (string indCode in new[] { "01082", "16018", "19019", "26017" })
            {
                string code = indCode;
                offers.Add(new ReactionOffer
                {
                    Name = "불굴의 정신",
                    Label = "버리고 준비한다",
                    Detail = "불굴의 정신 (필드)",
                    Code = code,
                    Title = "불굴의 정신",
                    MessageOf = () => $"{Josa.Eul(source)} 방어했습니다. 불굴의 정신을 버리고 히어로를 준비할까요?",
                    Available = () => !GameEnded && Play.Any(c => c.Def != null && c.Def.Code == code && !IsTextBlanked(c)),
                    Use = () =>
                    {
                        Card ind = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == code && !IsTextBlanked(c));
                        if (ind == null) return false;
                        DiscardFromPlay(ind, "불굴의 정신");
                        TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                        Say("불굴의 정신: 히어로가 준비됩니다.");
                        Ui.Animate(AnimKind.Banner, null, "준비!");
                        return true;
                    }
                });
            }

            // 정리2 묶음1 C4 — 카운터 펀치(01077·21062·19014) 공용 처리.
            offers.AddRange(CounterPunchOffers(attacker));

            // v1.9.4 — 정전기 갑옷(10031): 방어한 뒤 공격한 적에게 피해 1 (기술 절도 12026 이면 무효).
            offers.Add(V194ElectrostaticArmorOffer(attacker, source));

            // v3.15.17 — 항목 I: 방어한 뒤 반응을 공용 큐로 해결한다(RRG p.5 4단계 Response —
            //   카운터 펀치 19014/21062·진정한 투지 18031·불굴의 정신 19019·불굴 26017·
            //   정전기 갑옷 10031 원문이 모두 Response). 옛 직접 RunReactions와 같은 창(반응! ·
            //   한 장씩, 1장이면 그 카드 창). V192AfterHeroDefended()는 큐 밖에서 먼저 그대로
            //   부른다(초고속·캠페인 개량 — 직접 Choose 프롬프트라 이번 항목 범위가 아니다).
            ResolveOffersViaQueue(offers, "방어한 뒤", TriggerKind.Response, StageLabel + " 반응!");
            W101AfterHeroDefended(attacker);   // Wave 10 — 엑셀시어(56045) 반응
            W114AfterHeroDefended(Active);     // Wave 11 구간 D — 가죽 재킷(61011) 증거
            W115AfterHeroDefended(attacker);   // Wave 11 구간 E — 맞서다(62015) 히어로 반응
            // 2026-12-16 히어로 반응 전수조사 — 사이 도리깨 강타(41032)·"자꾸 왜 자기를 때려!"(52016)는
            //   기본 방어(mode=="hero")에서만 제시돼 다른 방어 선언 방식에서는 안 떴다. 공통 경로로 옮긴다.
            if (actualDamage >= 0) W73HeroDefenseTookDamage = actualDamage > 0;
            if (!GameEnded) W73AfterHeroDefended(attacker);
            if (!GameEnded && actualDamage >= 0) W96AfterHeroDefended(attacker, actualDamage, defense >= 0 ? defense : HeroDef_);
            Ui.Refresh();
        }

        /// <summary>음파 변환기 — 클로가 캐릭터에게 피해를 입히면 그 캐릭터를 기절시킨다.</summary>
        private void AfterVillainDamagedCharacter(Card target, int damage, Card attacker)
        {
            W94SwordAfterAttack(target, damage, attacker);   // v3.16.14 — 바론 제모의 검(50170)
            if (damage <= 0 || target == null || Villain == null) return;
            // v3.13.3 — 음파 변환기는 '클로가 공격해서' 피해를 입혔을 때만이다.
            //  예전에는 공격자(src)를 보지 않아 하수인의 공격에도 기절시켰다.
            if (attacker == Villain && Villain.Attachments.Any(a => a.Def.Code == "01118"))
            {
                AddStatus(target, Status.Stunned, "기절");
                Say("음파 변환기: 공격에 피해를 입은 캐릭터가 기절합니다.");
            }
        }

        /// <summary>
        /// v3.15.15 — 이 적 공격에 관통이 붙는가. AttackHasPiercing(인쇄·장착·★부스트)에 더해
        /// 유전자 치료(33030)·저거너트 ★부스트(32026)·카른의 [[인헤리터]] 관통까지 본다.
        /// (전에는 각 호출부가 따로 검사해 StrikeTarget 전에 미리 벗기곤 했다.)
        /// </summary>
        public bool EnemyAttackHasPiercing(Card attacker)  // 잔존 근사 13 — 적끼리 공격(헤드풀·문드래곤)도 같은 관통 판정
        {
            if (attacker == null) return false;
            return AttackHasPiercing(attacker) || W83AttackHasPiercing(attacker) || W63HasGeneTherapy(attacker)
                || W6BoostGrantsPiercing() || W5FGrantOverkillPiercing(attacker)
                || BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "53042")   // Wave 9 — 테크노 ★부스트 관통
                || (attacker == Villain && MtsAvatarPiercingAttack);   // 웨이브4 재검사 C — 죽음의 화신(21120)
        }

        /// <summary>
        /// 공격자가 대상에게 날아가 때리는 연출 → 실제 피해.
        /// v3.15.1 — 반환값은 **실제로 입힌 피해**(강인함·피해 방지로 0이면 0).
        ///  음파 변환기(01118) 같은 "피해를 입힌 뒤" 반응은 이 값을 써야 한다.
        /// </summary>
        private void AnimateEnemyStrike(Card target, Card attacker, int damage)
        {
            if (target == null) return;
            Ui.Animate(AnimKind.Strike, target.Uid, Math.Max(0, damage).ToString(), attacker != null ? attacker.Uid : null);
            Ui.Sound(damage >= 5 ? SoundKind.HitHeavy : SoundKind.Phase);
            Ui.Pause(damage >= 5 ? 330 : 260);
        }
        private int StrikeTarget(Card target, int damage, string source, bool heavy = false, bool offerFlight = false, Card attacker = null)
        {
            if (target == null) return 0;
            // 구간16 E4·P10 — 진입 damage는 방어력 차감 뒤·방지 전이라 "준 피해"다.
            if (!_gmwStrikeRecordLocked) RecordGmwAttackStrike(target, damage);
            // 2026-12-29 — 간접 피해를 주는 공격(스타샤크 16137 등 하수인 · 샌드맨 I/II 모래 폭격 · 파이로 46025 ·
            //   ★부스트 27122 전환): 방어 선언·부스트 공개·방어력 차감까지 끝난 남은 피해를 방어자/아이덴티티에게
            //   직접 주지 않고 간접 피해로 배정한다.
            //   (RRG Indirect Damage — 간접 피해는 활성화 4단계, 방어 기회 뒤에 해결된다.)
            if (_indirectAttackToAssign && ReferenceEquals(attacker, _indirectAttackAssigner))
            {
                if (damage <= 0) { Ui.Refresh(); return 0; }
                int indirectTargetBefore = target.Damage;
                var indirectSnap = SnapshotFriendlyCharacterDamage();
                Say($"{source}: 공격이 간접 피해 {damage}점을 줍니다.");
                AssignIndirectAttackDamage(damage, source, attacker);
                RecordAttackDamagedCharacters(indirectSnap);
                Card indirectDamaged = null;
                if (target.Damage > indirectTargetBefore) indirectDamaged = target;
                else
                    foreach (KeyValuePair<Card, int> kv in indirectSnap)
                        if (kv.Key != null && kv.Key.Damage > kv.Value) { indirectDamaged = kv.Key; break; }
                if (indirectDamaged != null) LastAttackDamagedCharacter = indirectDamaged;
                Ui.Refresh();
                // 방어한 캐릭터가 실제로 받은 피해 — "피해를 받지 않았다면" 반응 판정에 쓴다.
                return Math.Max(0, target.Damage - indirectTargetBefore);
            }
            bool strikeAnimated = false;
            void AnimateOnce()
            {
                if (strikeAnimated) return;
                strikeAnimated = true;
                // 방어로 최종 피해가 0이어도 공격 모션은 재생한다.
                AnimateEnemyStrike(target, attacker, damage);
            }
            W115AugmentedJaws(attacker, target);   // Wave 11 구간 E — 강화된 턱(62031) 강제 난입
            // 모킹버드(04004) — 이 공격의 모든 피해를 방지한다(2026-12-24 정정).
            // 방어자·동료 대신 받기·교차 방어 등 대상이 누구든, 관통이 붙어 있어도
            // 피해는 0이다. 강인함은 벗기지 않고(관통은 실제로 피해를 줄 때만),
            // 압살 초과 피해도 생기지 않는다. 공격 모션과 공격 뒤 반응은 정상 진행된다.
            // 위 RecordGmwAttackStrike는 방지 전 양을 기록하므로 파워 스톤 판정은
            // 다른 방지(공중제비 등)와 같은 기준을 따른다.
            if (CurrentAttackDamagePrevented(attacker))
            {
                if (damage > 0)
                    Say($"모킹버드: 이 공격의 피해 {damage}점을 전부 방지합니다. ({target.Name})");
                AnimateOnce();
                Ui.Refresh();
                return 0;
            }
            // Wave 11 구간 D — 마지못한 비행(61013)·에코(61038): 피해 확정 직전 난입/감소
            if (damage > 0 && attacker != null && attacker.Def != null &&
                (attacker.Def.Kind == CardType.Villain || attacker.Def.Kind == CardType.Minion))
            {
                PlayerState w114Target = Players.FirstOrDefault(pl => pl != null && pl.Identity == target);
                if (w114Target != null)
                    damage = W114OfferReluctantFlier(damage, attacker, w114Target);
                else
                    damage = W114EchoReduction(target, damage);
                if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            }
            // Wave 11 구간 F — 은신 숙련(63014) 강제 난입: 공격받을 때 피해 ±3(피해 확정 직전).
            // Wave 11 중앙 검수 — 0피해 공격도 강제 난입이라 +3 선택이 가능해야 한다(게이트 제거).
            damage = W116StealthModifyEnemy(damage, target, attacker);
            if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            // 웨이브5 재검사 D — 27183: 적 공격으로 히어로가 받는 피해만 줄인다(동료 방어에는 적용 없음).
            if (target == Identity && attacker != null && attacker.Def != null &&
                (attacker.Def.Kind == CardType.Villain || attacker.Def.Kind == CardType.Minion) && damage > 0)
            {
                if (Active != null && Active.SmCdSuitActiveThisPhase)
                {
                    damage = Math.Max(0, damage - 1);
                    Say("충격 흡수 슈트: 이번 공격 피해 -1");
                }
                if (damage > 0) damage = SmPreventAttackDamage(damage);
                if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            }
            // 종탑(울림) 강제 난입 — 베놈의 공격이 아이덴티티에게 줄 피해를 종소리 카운터로 방지.
            if (target == Identity && IsVenomScenario && attacker != null && attacker == Villain && damage > 0)
            {
                damage = SmBellTowerPreventAttackDamage(damage);
                if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            }
            if (offerFlight) damage = ApplyCosmicFlight(damage, source);
            damage = V192PreventDamage(damage, target, source);
            if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            // v3.1 — 비실체·넓은 자세(피해 감소) · 야수 모드 · 컨트롤러 · 제트팩
            damage = Wave4ModifyAttackDamage(damage, target, attacker, source);
            damage = W93AerialDogfightReduce(attacker, target, damage, false);   // v3.16.14 — 공중전(50159)
            if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            damage = W82ApplyEnergyConversionCap(target, attacker, damage);   // 웨이브8 검수 — 비숍만 상한 3
            if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            // v3.16.14 — 라이프 모델 디코이(50010)·전자기 방패(50042): 적 공격 피해 전부 방지.
            if (target != null && attacker != null && attacker.Def != null &&
                (attacker.Def.Kind == CardType.Villain || attacker.Def.Kind == CardType.Minion))
            {
                PlayerState w91Owner = Players.FirstOrDefault(pl => pl != null && pl.Identity == target);
                if (w91Owner != null)
                {
                    damage = W91PreventAttackDamage(w91Owner, attacker, damage);
                    if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
                }
            }
            // 구간22 재검수 E7 — 함께 맞선다(23034): 최종 피해가 정해진 시점에 한 번만.
            // 동료 방어·직접 대상 경로는 앞에서 이미 제시했으면 프레임 가드가 막는다.
            // 몰록·로버트 켈리 대신 받기와 히어로 최종 피해는 여기서 제시된다.
            // 강인함이 막을 피해에는 제시하지 않는다(관통이면 강인함이 벗겨져 피해가 들어간다).
            if (damage > 0 && attacker != null && Enemies.Contains(attacker) &&
                (!target.Tough || EnemyAttackHasPiercing(attacker)))
            {
                damage = OfferStandTogetherInterrupt(damage, attacker);
                if (damage <= 0) { AnimateOnce(); Ui.Refresh(); return 0; }
            }
            // v3.15.15 — RRG Piercing: 관통 공격이 실제로 피해를 줄 때만(최종 피해 > 0) 대상의
            //   강인함을 버린다. 방어력·피해 감소로 0이 되면 벗기지 않는다. 방어한 동료가 대상이면
            //   그 동료의 강인함을 벗긴다(전에는 공격 전에 아이덴티티의 강인함을 미리 벗겼다).
            // v3.15.18 — damage > 0 가드만으로는 부족하다. DealDamage 내부 방지(그루트 성장 카운터·
            //   챔피언 면역·염동 방패 등)로 최종 피해가 0이 되면 벗긴 강인함을 되돌린다
            //   (RRG Piercing p.32 "would deal no damage"면 강인함을 버리지 않는다).
            //   플레이어 공격의 StrikeAndRetaliate 스냅샷·복원 패턴과 같다.
            int toughBeforeStrike = 0;
            if (damage > 0 && EnemyAttackHasPiercing(attacker) && !W103AttackLosesPiercing(target) && !W115AttackLosesPiercing(target) && target.Tough)   // Wave 10 — 캡의 방패(56143) 관통 상실
            {
                toughBeforeStrike = SnapshotToughCards(target);
                StripAllTough(target, "관통");
            }
            bool hard = heavy || damage >= 5;
            // 공격한 카드를 함께 넘겨 화면에서 그 카드가 실제로 날아가 때리게 한다(하수인 포함).
            strikeAnimated = true;
            Ui.Animate(AnimKind.Strike, target.Uid, damage.ToString(), attacker != null ? attacker.Uid : null);
            Ui.Sound(hard ? SoundKind.HitHeavy : SoundKind.Phase);
            Ui.Pause(hard ? 330 : 260);  // 돌진 시간과 맞춤 — 충돌 후 멈춤 없음
            // Wave 8 — 얼음 벽(46008) 강제 난입: 아이덴티티가 적 공격으로 받을 피해를 벽에 놓는다.
            // 사용자 결정(2026-12-13) — 강인함이 먼저 소모된다. 대상이 강인함 상태면 벽은
            // 받지 않고 아래 DealDamage의 강인함 처리가 피해를 전부 방지한다.
            // (관통으로 강인함이 먼저 벗겨진 경우엔 벽이 받되, 피해가 0이므로 벗긴 강인함은 복원한다.)
            if (damage > 0 && !target.Tough && attacker != null && attacker.Def != null &&
                (attacker.Def.Kind == CardType.Villain || attacker.Def.Kind == CardType.Minion))
            {
                PlayerState wallOwner = Players.FirstOrDefault(pl => pl != null && pl.Identity == target &&
                    pl.Play.Any(c => c.Def != null && c.Def.Code == "46008"));
                if (wallOwner == null)
                    wallOwner = Players.FirstOrDefault(pl => pl != null &&
                        pl.Play.Any(c => c.Def != null && c.Def.Code == "46008")) != null &&
                        Players.Any(pl => pl != null && pl.Identity == target)
                        ? Players.FirstOrDefault(pl => pl != null && pl.Play.Any(c => c.Def != null && c.Def.Code == "46008"))
                        : null;
                if (wallOwner != null && W81IceWallAbsorbs(wallOwner, attacker, damage))
                {
                    // 벽이 대신 받아 실제 피해가 0이므로, 관통으로 벗겼던 강인함은 되돌린다.
                    if (toughBeforeStrike > 0) RestoreToughCards(target, toughBeforeStrike);
                    Ui.Refresh();
                    return 0;
                }
            }
            // 구간20 재검수 E3 — 수호 주문(21061)은 최종 피해 확정 뒤에 제시한다.
            if (target == Identity && damage > 0)
            {
                damage = MtsOfferShieldSpell(damage, attacker);
                if (damage <= 0)
                {
                    if (toughBeforeStrike > 0) RestoreToughCards(target, toughBeforeStrike);
                    AnimateOnce(); Ui.Refresh(); return 0;
                }
            }
            int beforeStrike = target.Damage;
            Card prevW82Attacker = W82CurrentAttacker;
            W82CurrentAttacker = attacker;
            int dealt;
            // 2026-12-24 — 공격 피해는 방어 선택 창에서 코스믹 플라이트가 이미 선택지로
            // 제시됐으므로 DealDamage 공용 제시를 건너뛴다(거절 후 재제시 방지).
            CosmicFlightSuppressDepth++;
            MagicShieldSuppressDepth++;   // 구간14 재검수 B — 공격 경로에서 이미 제시한 마법 방패 이중 제시 방지
            MtsInEnemyAttackStrike = true;   // 구간20 P3
            try { dealt = DealDamage(target, damage, false, source, hard); }
            finally { MtsInEnemyAttackStrike = false; CosmicFlightSuppressDepth--; MagicShieldSuppressDepth--; W82CurrentAttacker = prevW82Attacker; }
            // v3.15.23 — 공격 활성화가 실제로 입힌 피해만 측정 프레임에 누적(과신 02031).
            // 강인함·방지로 0이 된 피해는 dealt=0이라 세지 않는다.
            RecordActivationDamage(dealt);
            if (toughBeforeStrike > 0 && dealt <= 0) RestoreToughCards(target, toughBeforeStrike);
            // v3.16.9 — 비숍 에너지 흡수(45001a): 공격으로 피해를 받은 뒤.
            if (!GameEnded) W82AfterAttackDamage(target, attacker, dealt);
            // v3.14.3 — 실제로 피해를 받은 캐릭터를 기록한다(방어한 동료 포함 — 06029 ★부스트).
            if (target.Damage > beforeStrike)
            {
                LastAttackDamagedCharacter = target;
                if (!LastAttackDamagedCharacters.Contains(target)) LastAttackDamagedCharacters.Add(target);
            }
            return dealt;
        }

        /// <summary>코스믹 플라이트 — 캡틴 마블이 피해를 받으려 할 때 버려서 그 피해 3점을 방지한다.</summary>
        public int ApplyCosmicFlight(int amount, string source)
        {
            if (amount <= 0 || Form != Form.Hero) return amount;
            Card flight = Play.FirstOrDefault(c => c.Def.Code == "01017" && !IsTextBlanked(c));
            if (flight == null) return amount;
            var p = new ChoicePrompt
            {
                Title = "코스믹 플라이트",
                Message = $"{source} — 캡틴 마블이 피해 {amount}점을 받으려 합니다.",
                PreviewCode = "01017",
                Mode = ChoiceMode.Dialog,
                CancelLabel = "그냥 받는다"
            };
            p.Add("코스믹 플라이트를 버리고 피해 3점 방지", "flight");
            p.Add("그냥 받는다 (피해 " + amount + ")", "none");
            if (Choose(p) != 0) return amount;
            DiscardFromPlay(flight, "코스믹 플라이트");
            int real = Math.Max(0, amount - 3);
            Say($"코스믹 플라이트! 피해 3점을 방지합니다. (남은 피해 {real})");
            Ui.Animate(AnimKind.Banner, null, "코스믹 플라이트!");
            Ui.Sound(SoundKind.Thwart);
            Ui.Refresh();
            return real;
        }

        /// <summary>적의 효과로 캐릭터가 피해를 받는다 — 캡틴 마블이면 코스믹 플라이트 기회를 먼저 준다.</summary>
        public void HitIdentity(int amount, string source, bool heavy = false)
        {
            if (Identity == null || amount <= 0) return;
            // 강인함 상태 카드는 피해 방지 난입보다 먼저 피해를 막는다(상태 카드 우선).
            // 강인함이 있으면 방지 창을 띄우지 않고 DealDamage의 강인함 처리가 벗긴다.
            if (Identity.Tough) { DealDamage(Identity, amount, false, source, heavy); return; }
            amount = OfferAttackInterrupts(amount, null);   // v1.8.6 — 같은 반응 목록
            if (amount <= 0) return;
            // 2026-12-24 — 코스믹 플라이트는 DealDamage 공용 경로에서 제시한다(이중 제시 방지).
            // 구간14 재검수 B — 마법 방패는 위 창에서 이미 제시했으므로 DealDamage에서는 건너뛴다.
            MagicShieldSuppressDepth++;
            try { DealDamage(Identity, amount, false, source, heavy); }
            finally { MagicShieldSuppressDepth--; }
        }

        /// <summary>하수인 활성화 — 교전 공격, 일상이면 암약 (부스트 없음).</summary>
        /// <summary>
        /// 거미줄 포획(01009) — 공격하려는 적의 장착 카드를 버리고 그 적을 기절시킨다.
        /// v1.8.5 — 빌런·하수인·그린 고블린(위험한 사업)의 공격 모두 같은 절차를 쓴다.
        /// </summary>
        /// <summary>
        /// 스파이더센스(01001a) — 빌런이 공격을 개시할 때 카드 1장 드로우(난입).
        /// 코어 확인 필요 정리 — RRG v1.8 Appendix IV(Spider-Man #1A): 공격은 게임이
        /// "공격이 이뤄진다"고 정한 순간 개시되며, 이 능력은 적 활성화 공격 절차
        /// (부스트 지급·방어 선언·부스트 공개 등, p.9)의 어느 단계보다 먼저 해결된다.
        /// 카드 효과로 인한 빌런 공격(습격 등)도 포함한다. 거미줄 포획(01009)으로
        /// 대체된 공격은 개시 자체가 일어나지 않으므로 호출부에서 먼저 걸러낸다.
        /// </summary>
        /// <returns>휘감는 촉수(20003)로 공격이 취소됐으면 true.</returns>
        // 웨이브3 확인 필요 2 — 개시 난입을 이미 제시한 공격은 AttackPlayer에서 다시 묻지 않는다.
        private bool _attackInitiationOffered;
        private readonly System.Collections.Generic.HashSet<Card> _chitauriInterruptDone = new System.Collections.Generic.HashSet<Card>();   // 구간12 재검수 — 11031 강제 난입 1회 보장
        public bool OfferSpiderSenseInterrupt()
        {
            if (GameEnded) return false;
            _attackInitiationOffered = true;
            // 코어 검수 — 스파이더센스는 선택 난입(Interrupt)이라 자동 드로우가 아니라
            // 사용 여부를 묻는다(베놈 스파이더센스 20009와 같은 형태).
            if (HeroDef.Code == "01001a" && Form == Form.Hero && !HeroTriggersBlocked)
            {
                var pSense = new ChoicePrompt
                {
                    Title = "스파이더센스",
                    Message = "빌런이 공격을 개시합니다. 카드 1장을 뽑을까요?",
                    PreviewCode = "01001a",
                    CancelLabel = "넘어간다"
                };
                pSense.Add("카드 1장을 뽑는다");
                pSense.Add("넘어간다");
                if (Choose(pSense) == 0)
                {
                    Say("스파이더센스 — 난입: 카드 1장 드로우");
                    DrawToHand(1);
                }
            }
            // 베놈 스파이더센스(20009)도 같은 타이밍이다.
            // 웨이브3 재검사 — Hero Interrupt(선택)라 사용 여부를 묻고, 본문 무효면 발동하지 않는다.
            Card sense = Play.FirstOrDefault(c => c.Def.Code == "20009" && !IsTextBlanked(c));
            if (Form == Form.Hero && sense != null)
            {
                var ps = new ChoicePrompt
                {
                    Title = "스파이더센스",
                    Message = "빌런이 공격을 개시합니다. 카드 1장을 뽑을까요?",
                    PreviewCode = "20009",
                    CancelLabel = "넘어간다"
                };
                ps.Add("카드 1장을 뽑는다");
                ps.Add("넘어간다");
                if (Choose(ps) == 0)
                {
                    Say("스파이더센스(20009) — 난입: 카드 1장 드로우");
                    DrawToHand(1);
                }
            }
            // 웨이브3 재검사 — 휘감는 촉수(20003)는 "빌런이 공격을 개시할 때" 취소한다.
            // 전에는 피해 단계에서야 제시돼 부스트·방어 선언이 이미 끝난 뒤였다.
            Card tentacle = Hand.FirstOrDefault(c => c.Def.Code == "20003");
            if (Form == Form.Hero && tentacle != null && Villain != null)
            {
                int cost = ComputeCost(tentacle.Def);
                if (CanAfford(cost, tentacle))
                {
                    var pt = new ChoicePrompt
                    {
                        Title = "휘감는 촉수",
                        Message = $"빌런의 공격을 취소할까요? (비용 {cost}, 육체 자원만으로 지불하면 빌런 기절)",
                        PreviewCode = "20003",
                        CancelLabel = "넘어간다"
                    };
                    pt.Add($"휘감는 촉수 — 공격 취소 (비용 {cost})");
                    pt.Add("넘어간다");
                    if (Choose(pt) == 0)
                    {
                        PaymentResult pay = null;
                        if (cost > 0)
                        {
                            var req = new PaymentRequest
                            {
                                Title = "휘감는 촉수",
                                CardKo = tentacle.Def.Ko,
                                Message = $"비용 {Josa.Eul(cost)} 지불하세요.",
                                Card = tentacle.Def,
                                PlayingCard = tentacle,
                                Cost = cost
                            };
                            req.Options.AddRange(BuildPaymentOptions(tentacle));
                            pay = Pay(req);
                            if (pay == null || pay.Cancelled) return false;
                            ApplyPayment(pay, cost, tentacle);
                        }
                        else ConsumeOneShotDiscounts(tentacle);
                        if (Hand.Contains(tentacle)) DiscardFromHand(tentacle);
                        Say("휘감는 촉수! 빌런의 공격을 취소합니다.");
                        Ui.Animate(AnimKind.Banner, null, "공격 취소!");
                        bool physicalOnly = pay != null && pay.Used.Count > 0 &&
                            pay.Used.All(o => o.Type == "physical" || o.Type == "wild");
                        if (physicalOnly && Villain != null)
                        {
                            AddStatus(Villain, Status.Stunned, "기절");
                            Say("휘감는 촉수: 육체 자원만으로 지불 → 빌런이 기절합니다.");
                        }
                        Ui.Refresh();
                        _attackInitiationOffered = false;   // 취소된 공격 — 다음 공격에서 다시 제시
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>구간3 — 마담 하이드라(01181): 하이드라 군단(01180)이 두 장이면 한 장을 골라 위협 2.</summary>
        public void MadameHydraLegionThreat()
        {
            var legions = SideSchemes.Where(s => s.Def != null && s.Def.Code == "01180").ToList();
            if (legions.Count == 0) return;
            Card legion = legions[0];
            if (legions.Count > 1)
            {
                var p = new ChoicePrompt { Title = "마담 하이드라", Message = "위협 2를 놓을 하이드라 군단을 고르세요.", PreviewCode = "01181", Cancelable = false };
                foreach (Card s in legions) { p.Add($"{s.Name} (위협 {s.Threat})", s); p.Options[p.Options.Count - 1].CardCode = s.Def.Code; }
                int i = Choose(p);
                if (i >= 0 && i < p.Options.Count) legion = p.Options[i].Tag as Card ?? legion;
            }
            Say("마담 하이드라: 하이드라 군단에 위협 2");
            PlaceThreat(legion, 2, "마담 하이드라");
        }

        public bool TryWebTrap(Card attacker)
        {
            if (attacker == null || GameEnded) return false;
            // 구간1 재검수 — 본문이 무효인 거미줄 포획은 강제 난입이 발동하지 않는다.
            Card web = attacker.Attachments.FirstOrDefault(a => a.Def.Code == "01009" && !IsTextBlanked(a));
            if (web == null) return false;
            // 소유자 버린 더미로 가도록 공용 이탈 경로를 쓴다(2인에서 공격받는
            // 플레이어와 거미줄 포획 소유자가 다를 수 있다).
            DiscardFromPlay(web, "거미줄 포획");
            AddStatus(attacker, Status.Stunned, "기절");
            Say($"거미줄 포획: {attacker.Name}의 공격을 취소하고 기절시킵니다!");
            Ui.Animate(AnimKind.Banner, null, "거미줄 포획!");
            Ui.Sound(SoundKind.Thwart);
            Ui.Refresh();
            Ui.Pause(420);
            return true;
        }

        /// <summary>직전 하수인 활성화가 실제로 공격/암약까지 진행됐는가(기절·혼란·취소면 false).</summary>
        public bool SmMinionActivationProceeded;
        // 구간12 — MinionActivation이 활성화 후 훅을 맡은 하수인(직접 MinionAttack과 중복 방지).
        private readonly HashSet<Card> _minionActivationHookOwned = new HashSet<Card>();

        /// <summary>
        /// 직전 <see cref="MinionAttack"/> 호출에서 하수인이 실제로 공격했는가.
        /// 거미줄 포획(01009)·위상 상태와 혼란(32036) 등으로 취소되거나, 은신/투명 장비로
        /// 암약으로 대체되면 false다(암약까지 진행돼도 공격은 아니다).
        /// "공격하지 않았다면" 분기(01164 타이타니아의 분노 등) 판정용 — LastVillainAttackMade의 하수인판.
        /// </summary>
        public bool LastMinionAttackMade;
        /// <summary>구간11 판단2 — 직전 AttackPlayer의 실제 대상이 플레이어(아이덴티티)였는가. 동료 리다이렉트면 false.</summary>
        public bool LastAttackTargetedYou;

        public void MinionActivation(Card minion, bool basicActivation = false)
        {
            if (minion == null || GameEnded) return;
            // v1.8.6 — 빌런 공격 중 반격·효과로 이미 처치된 하수인은 활성화하지 않는다(죽은 하수인의 공격 판정 제거).
            if (!Minions.Contains(minion) || minion.Damage >= minion.MaxHp)
            {
                Say($"{Josa.Eun(minion.Name)} 이미 처치되어 활성화하지 않습니다.");
                return;
            }
            // 2026-12-24 사용자 결정 — 소진은 빌런 단계 기본 활성화만 막는다.
            // 카드 효과로 활성화·공격시키는 경로는 소진 상태에서도 진행한다(소진은 그대로 유지).
            if (basicActivation && minion.Exhausted) return;
            // v3.16.3 — 44054 주의 분산: 장착된 하수인은 활성화할 수 없다.
            if (W74MinionCannotActivate(minion))
            {
                Say($"주의 분산: {Josa.Eun(minion.Name)} 활성화할 수 없습니다.");
                return;
            }
            // v3.12 — 정신 마비(34008): 장착된 하수인은 활성화할 수 없다.
            if (W63CannotActivate(minion))
            {
                Say($"{Josa.Eun(minion.Name)} 정신 마비로 활성화할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Say($"{minion.Name} 활성화");
            // v3.3 — 거미줄 결박(27006): 하수인의 활성화를 취소하면 피해 4.
            bool webCancelledM = false;
            if (SmOfferWebBinding(minion, out webCancelledM) && webCancelledM) { Ui.Refresh(); return; }
            if (W81FrozenSolidCancelsActivation(minion)) { Ui.Refresh(); return; }   // Wave 8 — 완전 동결
            if (HoodBeforeMinionActivation(minion)) return;   // v3.1 그림 형제(24018) 강제 난입
            SmMinionActivationProceeded = false;
            W94AgentActivation(minion);   // v3.16.14 — S.H.I.E.L.D. 요원(50172) ★ 강제 난입
            _minionActivationHookOwned.Add(minion);
            try { MinionAttack(minion); }
            finally { _minionActivationHookOwned.Remove(minion); }
            if (SmMinionActivationProceeded) W91ControllerActivated(minion, Active);   // v3.16.14 — 컨트롤러(50030) 강제 반응
            if (SmMinionActivationProceeded) W82BelascoAfterActivation(minion, Active);   // 웨이브8 검수 — 벨라스코 강제 반응
            if (SmMinionActivationProceeded) W81AfterEnemyActivation(minion);   // Wave 8 — 동상 회수
            if (SmMinionActivationProceeded) W93AfterMinionActivation(minion, Active);   // v3.16.14 — 문스톤·라디오액티브 맨·블랙 위도우
            if (SmMinionActivationProceeded) W97AfterMinionActivation(minion);   // Wave 9 — 바이퍼(53030) 조우 덱 맨 위 5장 버리기
            if (SmMinionActivationProceeded) W106AfterMinionActivation(minion);   // Wave 10 — 헤카테·키크노스 만인 대 만인 위협
            W72AfterMinionActivation(minion);   // 웨이브7 검수 C — 템포(40181)
            if (SmMinionActivationProceeded) SmSinisterAssaultAfterActivation(minion);   // 웨이브5 재검사 D 27158·27159·27163
            W5FAfterMinionActivated(minion);   // v3.4 아르마딜로 · 일렉트로
            // 구간19 E7 — 기절·거미줄 포획 등으로 취소된 활성화는 활성화가 아니므로
            // 라디오액티브 맨(21027)·매구스(21067) "활성화한 뒤" 강제 반응이 발동하지 않는다.
            if (SmMinionActivationProceeded) MtsAfterMinionActivated(minion);   // v3.0 방사능 인간 · 매구스
            W83AfterMinionActivated(minion);   // v3.16.10 — 어비스(45181b)
            // 구간15 E1 — 바둔 공병(16065)도 취소된 활성화에서는 충전하지 않는다.
            if (SmMinionActivationProceeded) GmwAfterMinionActivates(minion);
            // 구간14 확정11 — 퍼낙스(16027)·루미너스(15025) "활성화한 뒤" 강제 반응은
            //   기절·혼란 등으로 취소된 활성화에서는 발동하지 않는다(다른 훅과 같은 가드).
            if (SmMinionActivationProceeded) V311AfterMinionActivated(minion);  // v3.11 퍼낙스 · 루미너스
            V192AfterEnemyActivation(minion);
            // v3.16.3 — 44036 돌연변이 병사: 활성화한 뒤 이 하수인의 피해를 모두 치료한다.
            if (!GameEnded && SmMinionActivationProceeded && Minions.Contains(minion) && minion.Def != null && minion.Def.Code == "44036" && !IsTextBlanked(minion) && minion.Damage > 0)
            {
                minion.Damage = 0;
                Say("돌연변이 병사: 활성화한 뒤 피해를 모두 치료합니다.");
            }
            Ui.Refresh();
        }

        /// <summary>하수인의 공격(협공, 신속 등).</summary>
        /// <param name="activation">
        /// true = 빌런 단계의 활성화.
        /// false = 조우 카드가 일으킨 공격(01133 대혼란의 지배자들 · 01189 협공).
        /// 2026-12-24 사용자 결정 — 소진은 기본 활성화만 막고 카드 효과 공격은 막지 않는다.
        /// activation 값은 '활성화 뒤' 반응 구분용으로만 남는다.
        /// </param>
        /// <param name="bonusAtk">
        /// v3.15.10 — 카드 효과가 주는 이번 공격 한정 공격력 보정(13030 비틀 매니아 "+1로 공격").
        /// </param>
        /// <summary>적 공격이 압살을 가지는가 — 빌런은 돌진(01099) 장착 시, 하수인은 코드 목록 기준.</summary>
        public bool EnemyAttackHasOverkill(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return false;
            if (V311VillainAttackOverkill(enemy)) return true;   // 구간12 — 미래 무기(11015) 카드 효과 공격 포함
            if (W93AttackOverkill(enemy)) return true;   // v3.16.14 — 사라 가르자·블래스터·환경·★부스트
            if (W99AttackOverkill(enemy)) return true;   // Wave 9 — 타이타니아 · 트릭스터 탱고 ★부스트
            if (W102AttackOverkill(enemy)) return true;   // Wave 10 — 팔라딘의 권총·에너지 채널 반격
            if (W103AttackOverkill(enemy)) return true;   // Wave 10 — 슈퍼 솔저 세럼·베놈 블라스트
            if (W104AttackOverkill(enemy)) return true;   // Wave 10 — 초인적 힘(57007)
            if (W112AttackOverkill(enemy)) return true;   // Wave 11 — 전기 충전·"머리부터!" 압살
            if (W113AttackOverkill(enemy)) return true;   // Wave 11 구간 C — 라이노·킹핀 3단계 압살
            if (W83AttackHasOverkill(enemy)) return true;   // 웨이브8 검수 — 바이오모프·아포칼립스 IV·바이오모핑·창
            // 웨이브4 재검사 — 프록시마의 창(21103) 압살도 카드 효과 공격 경로에서 적용하고,
            //   블랙 드워프(21085) 압살은 본문이 무효면 사라진다.
            if (enemy != null && enemy.Def != null && enemy.Attachments.Any(a => a.Def != null &&
                (a.Def.Code == "40107" || a.Def.Code == "40122a" || a.Def.Code == "40151") && !IsTextBlanked(a))) return true;   // v3.16.1 애용 무기 · 저거너트의 투구 · 비행 · 구간39 A5
            // 웨이브7 검수 B — 약탈자 B면 압살 · 약한 자를 찾아라(40089) 본문/★부스트 압살
            if (W72KeywordAttacker == enemy && W72AttackOverkill) return true;
            if (enemy == Villain && W72ForceOverkillNextAttack) return true;
            // 구간38 E16 — ★부스트 압살은 공격 활성화에서, 취소되지 않았을 때만.
            if (enemy == Villain && LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "40089" && !BoostAbilityCanceled(b))) return true;
            if (enemy == Villain && LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "40162" && !BoostAbilityCanceled(b))) return true;   // 웨이브7 검수 C 한발 앞서 ★ · 구간39 E10 취소 시 없음
            if (enemy == Villain) return W63HasGeneTherapy(enemy)   // 구간33 A4 — 빌런에 붙은 유전자 치료 압살도 이 함수에서 본다
                || Villain.Attachments.Any(a => a.Def.Code == "01099" || (a.Def.Code == "27147" && !IsTextBlanked(a)) ||
                (a.Def.Code == "27078" && a.Counters > 0) ||
                (a.Def.Code == "21103" && !IsTextBlanked(a)))
                || W66EnemyAttacksOverkill   // 39066 와일드 와일드 모조 — 각 적의 공격 압살
                || (IsSandmanScenario && Villain.Def.Code == "27063");
            // 웨이브5 재검사 — 아이언 스파이더(31034) 압살 · 워브링어(28023)는 본문이 무효면 압살도 없다.
            if (enemy.Attachments.Any(a => a.Def != null && a.Def.Code == "27147" &&
                W97IsFixerRedirected(a) && !IsTextBlanked(a))) return true;   // 구간52 P7 팔 대포
            return ((enemy.Def.Code == "27128" || enemy.Def.Code == "31034" || enemy.Def.Code == "16121") && !IsTextBlanked(enemy)) || (enemy.Def.Code == "21085" && !IsTextBlanked(enemy)) || (enemy.Def.Code == "21145" && !IsTextBlanked(enemy)) || HoodAttackHasOverkill(enemy) || (enemy.Def.Code == "28023" && !IsTextBlanked(enemy)) || W5FGrantOverkillPiercing(enemy) || W6HasUnstoppable(enemy) || W63HasGeneTherapy(enemy) || W66EnemyAttacksOverkill;   // v3.1 불도저 · 기술 건틀릿 / v3.4 워브링어 · 카른 / v3.9 멈출 수 없는 힘 / v3.12 유전자 치료
        }

        public void MinionAttack(Card minion, bool stunOnDamage = false, bool activation = true, int bonusAtk = 0, bool forceAttack = false, Card targetedAlly = null)
        {
            // 전수조사 구간12 — 카드 효과로 직접 공격시키는 것도 활성화다.
            // 빌런 단계 MinionActivation 경유분은 그쪽이 훅을 맡으므로 여기서 중복하지 않는다.
            bool hookHere = minion != null && !_minionActivationHookOwned.Contains(minion);
            if (hookHere) SmMinionActivationProceeded = false;
            // 구간3 재검수 — 거미줄 결박으로 취소되면 코어에 닿지 않아 직전 공격의
            // LastMinionAttackMade가 남는다. 01133·01147 대체 분기가 오판하지 않게 먼저 지운다.
            LastMinionAttackMade = false;
            // 구간25 E11 — 카드 효과 하수인 공격도 활성화라 거미줄 결박(27006) 창을 연다.
            //   소진한 하수인도 카드 효과로는 공격하므로 창을 연다(2026-12-24 결정).
            if (hookHere && minion != null && Minions.Contains(minion) && !GameEnded)
            {
                bool webCancelled = false;
                if (SmOfferWebBinding(minion, out webCancelled) && webCancelled) { Ui.Refresh(); return; }
                // 구간25 재검수 — 완전 동결(46007)도 카드 효과 하수인 공격을 취소한다.
                if (W81FrozenSolidCancelsActivation(minion)) { Ui.Refresh(); return; }
            }
            try { MinionAttackCore(minion, stunOnDamage, activation, bonusAtk, forceAttack, targetedAlly); }
            finally
            {
                // 구간65 P4 — 강철 뱀 +3은 이번 공격만이라 표시 보정을 거둔다.
                if (W117SteelSerpentBonusTarget == minion)
                {
                    W117SteelSerpentBonusTarget = null;
                    W117SteelSerpentBonusValue = 0;
                }
            }
            if (hookHere && SmMinionActivationProceeded)
            {
                V192AfterEnemyActivation(minion);
                W81AfterEnemyActivation(minion);
            }
        }

        private void MinionAttackCore(Card minion, bool stunOnDamage = false, bool activation = true, int bonusAtk = 0, bool forceAttack = false, Card targetedAlly = null)
        {
            LastMinionAttackMade = false;
            if (minion == null || GameEnded) return;
            // v1.8.6 — 이미 처치된 하수인은 공격하지 않는다.
            if (!Minions.Contains(minion) || minion.Damage >= minion.MaxHp)
            {
                Say($"{Josa.Eun(minion.Name)} 이미 처치되어 공격하지 않습니다.");
                return;
            }
            // 2026-12-24 사용자 결정 — 소진한 하수인도 카드 효과 공격은 한다.
            // 기본 활성화 차단은 MinionActivation(basicActivation: true)이 맡고, 소진 상태는 그대로 둔다.
            // Wave 9 — 표적 관측수(51038): 단계 끝까지 활성화할 수 없다.
            if (activation && W95CannotActivate(minion))
            {
                Say($"표적 관측수: {Josa.Eun(minion.Name)} 단계 끝까지 활성화할 수 없습니다.");
                return;
            }
            // v3.16.11 — 금속에 휘감기다(49007): 장착된 하수인은 활성화할 수 없다.
            if (W84WrappedInMetal(minion))
            {
                Say($"금속에 휘감기다: {Josa.Eun(minion.Name)} 활성화할 수 없습니다.");
                return;
            }

            // 타이타니아 — 공격력은 남은 체력. X 공격(모래 분신 -1)은 기본 0에서 보정한다.
            int atk = Math.Max(0, minion.Def.Atk);
            // v3.10 — 미스티크: 공격은 빌런의 공격과 같다.
            // 구간31 E4 — VillainAtk에 이미 포함된 전역 보정(안뜰·경보·각 적·날씨 등)은
            //   아래에서 또 더하지 않는다. 미스티크에게만 붙는 보정(장착·대상 지정)은 그대로 더한다.
            bool mystiqueCopy = minion.Def.Code == "32080" && Villain != null && !IsTextBlanked(minion);
            if (mystiqueCopy) atk = VillainAtk;
            if (minion.Def.Code == "01162") atk = Math.Max(0, minion.MaxHp - minion.Damage);
            if (SideSchemes.Any(s => s.Def.Code == "02027" && !IsTextBlanked(s)) && HasTrait(minion, "Goblin")) atk += 1;
            atk += Wave1BMinionAtkBonus(minion);
            atk += Wave2MinionAtkBonus(minion);
            atk += V192MinionAtkBonus(minion);          // v1.9.2 옐로재킷
            atk += bonusAtk;                            // v3.15.10 카드 효과 보정
            if (!mystiqueCopy) atk += GmwAlarmBonus();  // v2.7 경보를 울려라 (구간31 E4)
            if (!mystiqueCopy) atk += Wave3EnemyAtkBonus();   // v3.15.11 약자를 솎아내다(19026) — '각각의 적' (구간31 E4)
            atk += Wave4BGamoraBonus(minion);          // 웨이브4 재검사 — 자기 보존(22029): 가모라 하수인도 공격 +1
            if (!mystiqueCopy) atk += HoodAtkBonus(minion);   // v3.1 뒷골목 아지트 (구간31 E4)
            atk += SmMinionAtkBonus(minion);            // v3.3 모래 분신(X = 모래 카운터)
            atk += SmMinionAtkStaticBonus(minion);      // 웨이브5 재검사 C — 27145·27154 (전에는 호출처가 없었다)
            if (!mystiqueCopy) atk += W5FEnemyAtkBonus(minion);   // v3.4 아르마딜로 등 (구간31 E4 — 빌런 쪽에 이미 반영)
            atk += W63MinionAtkBonus(minion);            // v3.12 제압(-2)
            if (!mystiqueCopy) atk += W64WeatherAtkMod(minion);   // v3.13 뇌우 +1 · 눈보라 -1 (구간31 E4)
            atk += DroneTraitBonus(minion);              // v3.15.5 울트론 (III)의 [[드론]] +1
            // 웨이브7 검수 B — "공격할 때" 난입이라 일상 형태·기절 상태에서는 발동하지 않는다.
            if ((Form == Form.Hero || forceAttack) && !minion.Stunned)
            {
                atk += W72MarauderAttackInterrupt(minion, minion.Def.Ko);   // v3.16.1 — 약탈자 하수인 강제 난입
                atk += W72NastyBoyAttackInterrupt(minion);   // 고저스 조지 소진 · 슬랩 성장
            }
            if (SideSchemes.Any(s => s.Def != null && s.Def.Code == "40117" && !IsTextBlanked(s))) atk += 1;   // 비열하게 나가자: 각 하수인 +1 · 구간39 A5
            if (!mystiqueCopy) atk += W6MansionAtkBonus(minion);   // 안뜰(32129b) — 미스티크는 VillainAtk에 포함 (구간31 E4)
            atk += W73MinionAtkBonus(minion);   // v3.16.2 — 키메라([mental] 아이콘 수) · 하푼([[비행]] 공격 +1)
            atk += W92MinionAtkBonus(minion);   // v3.16.14 — 자란(50100) 끼워진 카드 비용만큼 +X
            atk += W93MinionAtkBonus(minion);   // v3.16.14 — 어댑토이드 환경·하늘의 지배자
            atk += W96MinionAtkBonus(minion);   // Wave 9 — 몰룬(52029) 끼워 넣은 카드마다 +1
            atk += W99MinionAtkBonus(minion);   // Wave 9 — 업소빙 맨
            atk += W98MinionAtkBonus(minion);   // Wave 9 — 하이드라 암살조(54029) [[하이드라]] +1
                atk += W114MinionAtkBonus(minion);       // Wave 11 구간 D — 퍼플 맨(61031) ★공격
            atk += W116MinionStatBonus(minion);          // Wave 11 구간 F — 핸드에 맞는 주먹·핸드 검객 공격 +1
            atk += W97TechPacAtkBonus(minion);   // Wave 9 — 테크 팩(53040) 다른 [[테크]] 장착마다 +1
            atk += W72MinionAtkBonus(minion, activation);   // 웨이브7 검수 C — 시니스터 병사·드래고니스
            atk -= W74EnemyAtkPenalty(minion);   // v3.16.3 — 찔린 상처(43012): 장착된 적 공격 -1
            // v3.15.6 — 하수인에 붙은 장착물의 인쇄 공격력도 더한다(08019·02033 고블린 글라이더의 공격 +1).
            //  (전에는 빌런 공격력에만 가산되어, 글라이더가 하수인에 붙으면 효과가 없었다.)
            foreach (Card attach in minion.Attachments)
                if (attach != null && attach.Def != null && attach.Def.Kind == CardType.Attachment && !IsTextBlanked(attach))
                    atk += attach.Def.Atk;   // 웨이브8 검수 A — 본문 무효 장착물은 수치 보정 해제

            // v3.16.14 — 은신 슈트(50035b): 하수인이 닉 퓨리를 공격하려 하면 대신 암약한다.
            bool w91StealthScheme = Form == Form.Hero && !forceAttack && !minion.Stunned &&
                                    W91StealthSchemesInstead(minion);
            // Wave 9 — 투명 장비(51019): 하수인이 공격하려 할 때 버리면 대신 암약한다.
            bool w95GearScheme = (Form == Form.Hero || forceAttack) && !minion.Stunned &&
                                 W95InvisibilitySchemesInstead(minion);
            if (w95GearScheme) w91StealthScheme = true;
            // Wave 10 — 모방 형태(56035): 하수인이 공격하려 할 때 대신 암약한다
            bool w101Imitation = !minion.Stunned && W101ImitationSchemesInstead(minion, minion.EngagedWith);
            if (w101Imitation) w91StealthScheme = true;
            // Wave 11 — 킹핀(60061): 마야 로페즈 플레이어를 공격하려 하면 대신 암약한다.
            if (Form == Form.Hero && !forceAttack && !minion.Stunned &&
                W111KingpinSchemesInstead(minion, minion.EngagedWith ?? Active)) w91StealthScheme = true;
            // 웨이브5 재검사(28024) — forceAttack이면 일상 형태여도 암약이 아니라 공격한다.
            if ((Form == Form.Hero || forceAttack) && !w91StealthScheme)
            {
                // v3.4 — 폭탄(31031) · 홉고블린(31033): 공격을 다른 방식으로 처리한다.
                if (W5FMinionAttackReplaces(minion, atk, minion.Name)) { Ui.Refresh(); return; }
                // v3.4 — 카른(30035): [[인헤리터]]의 공격은 관통을 얻는다.
                // v3.15.15 — 카른 [[인헤리터]]의 관통 벗기기는 StrikeTarget에서 한다(EnemyAttackHasPiercing 참조).
                // v2.8 — 제압·선제타(하수인이 공격을 개시할 때의 난입).
                if (Wave3OfferMinionAttackInterrupts(minion)) { MinionTempAtkPenalty = 0; Ui.Refresh(); return; } // 구간18 재검수 — 격파로 공격이 없으면 제압 감소를 다음 하수인에게 넘기지 않음
                // 구간18 E2 — 제압(19018)은 이번 공격에 적용한다(난입 창 뒤에 깎는다).
                if (MinionTempAtkPenalty > 0) { atk = Math.Max(0, atk - MinionTempAtkPenalty); Say($"제압: 공격 -{MinionTempAtkPenalty} (공격력 {atk})"); MinionTempAtkPenalty = 0; }
                if (GameEnded || !Minions.Contains(minion)) return;
                // v1.8.4 — 하수인 공격에는 부스트 카드가 없다(특수 규칙이 아니면).
                // 바로 앞 빌런 공격에서 뽑은 부스트 수치가 방어 창으로 새어 "공격 0 + 부스트 1 = 1!" 처럼
                // 보이는 버그가 있었다 — 하수인 공격 전에 부스트 상태를 비운다.
                ClearBoostState();

                if (minion.Stunned)
                {
                    minion.Status &= ~Status.Stunned;
                    Say($"{Josa.Iga(minion.Name)} 기절 상태라 공격하지 못합니다. (기절 제거)");
                    Ui.Animate(AnimKind.Status, minion.Uid, "기절!");
                    // 기절로 취소된 활성화는 활성화가 아니다(24018 전례) — 39029·39049·39050 미발동.
                    W66AfterMinionActivation(minion, activationCancelled: true);
                    Ui.Refresh();
                    Ui.Pause(320);
                    return;
                }
                // v1.8.5 — 거미줄 포획은 하수인에게도 장착할 수 있다(공격 취소 + 기절).
                if (TryWebTrap(minion)) return;
                // v3.9 — 위상 상태와 혼란(32036): 공격하려 하면 이 카드를 버리고 혼란시킨다.
                if (W6PhasedAndConfusedCancels(minion)) { Ui.Refresh(); return; }
                // 구간54 E8 — 그렌델(55038) "공격할 때" 강제 난입은 공격이 실제로
                // 개시된 뒤에만(기절·일상 형태 암약·공격 취소에서는 덱을 버리지 않는다).
                atk += W99GrendellAttackBonus(minion);
                atk += W101MinionAtkBonus(minion);   // Wave 10 — 슈퍼 스크럴(56055) 강제 난입(덱 맨 위 버리기)
                // 39057 파이로 4.0 — 공격이 실제로 개시된 뒤의 강제 난입(기절·취소 시 발동하지 않는다).
                W66BeforeMinionAttack(minion);
                W72BeforeMinionAttack(minion);   // 웨이브7 검수 C — 리퍼(40187)
                if (GameEnded || !Minions.Contains(minion)) return;
                // v3.15.10 — 11031 치타우리 병사 강제 난입: 공격할 때 조우 덱 맨 위 카드를 버리고
                //  그 카드의 부스트 아이콘 수만큼 간접 피해. (전에는 핸들러가 빈 몸통이었다.)
                if (minion.Def.Code == "11031" && !IsTextBlanked(minion) && !GameEnded)
                {
                    _chitauriInterruptDone.Add(minion);   // 구간12 재검수 — AttackPlayer에서 중복 발동 방지
                    Card v192Top;
                    int v192Icons = V192DiscardTopBoost(out v192Top);
                    if (v192Top != null)
                    {
                        Say($"치타우리 병사 — 강제 난입: {Josa.QEul(v192Top.Name)} 버립니다. 부스트 아이콘 {v192Icons}개 → 간접 피해 {v192Icons}");
                        if (v192Icons > 0) AssignDamage(v192Icons, "치타우리 병사");
                        if (GameEnded || !Minions.Contains(minion)) return;
                    }
                }
                if (minion.Def.Code == "01162") Say($"타이타니아: 남은 체력 {atk} → 공격력 {atk}");
                V311BeforeMinionAttack(minion);   // v3.11 울트론(26029)
                if (!Minions.Contains(minion)) return;
                // v3.11 — 악당(Villainous): 부스트 아이콘 합산 + ★ 부스트 능력까지 해결한다.
                atk += W83BeforeMinionAttack(minion);   // 웨이브8 검수 — 벨로시랩터·미하일·슈거맨·창 강제 난입
                if (GameEnded || !Minions.Contains(minion)) return;
                atk += W113BeforeEnemyAttack(minion);   // Wave 11 구간 C — 다이아몬드백·프록시마·스틸트맨·관통/원거리/압살
                // Wave 11 — 적 공격 선언 난입(부스트 공개 전) + 예민한 청각 -3 반영.
                PlayerState w111Redirected = W111OfferEnemyAttackInterrupts(minion, minion.EngagedWith ?? Active);
                if (w111Redirected != null) targetedAlly = null;   // 잔존 근사 23 — 청각 전환이 동료 직접 대상보다 우선
                if (GameEnded || !Minions.Contains(minion)) { ClearPendingDefenseLabelPreAttack(minion); W111RestoreHearingRedirect(minion); return; }
                atk = Math.Max(0, atk + W111EnemyAtkDelta(minion));
                atk += W117SteelSerpentAtkBonus(minion);   // Wave 11 구간 G — 강철 뱀(64029) 학의 딸 버리기/격파 → 다보스 공격 +3
                bool minionBoostForbidden = W84SkipMinionBoost == minion;   // 결정(2026-12-26) 전부 금지
                bool w84VillainousAttack = V311IsVillainous(minion) && !minionBoostForbidden;
                if (minionBoostForbidden) W84SkipMinionBoost = null;   // 권력과 퇴폐 재활성화 — 부스트 없음
                // 웨이브5 구간 C — 뒷면 부스트는 악당 여부·부스트 건너뛰기와 무관하게 활성화 때 공개한다.
                // 솔루스(30037)는 악당 새 부스트 1장 + 뒷면 1장 = 총 2장, 악당이 아니면 뒷면만(새로 뽑지 않음).
                bool w5fFacedownAttack = W5FHasFacedownBoost(minion);
                // 구간51 E4·E5 — 비악당이라도 클로(공격 시)·목숨을 건 승부(활성화 시)면 부스트를 받는다.
                // 결정(2026-12-26) — 전부 금지면 그 추가분도 받지 않는다.
                bool w95ExtraAttack = !w84VillainousAttack && !minionBoostForbidden &&
                    W95ExtraBoostCount(minion, BoostKind.Attack, activation) > 0;
                // 구간5B — 악당/뒷면 부스트도 방어자 선언 뒤에 공개한다.
                if (w84VillainousAttack)
                {
                    Card m = minion; int baseAtk = atk; bool act = activation;
                    DeferAttackBoost(minion, V311MinionBoostCount(minion), () => V311DrawMinionBoost(m, true, baseAtk, act));
                }
                else if (w5fFacedownAttack || w95ExtraAttack)
                {
                    Card m = minion; int baseAtk = atk; bool act = activation; bool forb = minionBoostForbidden;
                    DeferAttackBoost(minion, 0, () => DrawBoostCards(0, m.Name + " 활성화(추가 부스트)", BoostKind.Attack, baseAtk, m, act, forb), forb);
                }
                w84VillainousAttack = w84VillainousAttack || w5fFacedownAttack || w95ExtraAttack;   // 아래 ResolveBoostEffects 게이트 공용
                // 구간11 재검수 A — 간접 공격으로 바뀌어도 아마데우스 조(59008)·친절한 행인(64013)
                // 강제 난입이 먼저 대상을 바꾼다. 돌려지면 간접 배정이 아니라 그 동료를 공격한다
                // (어보미네이션 10026 강제 반응도 "당신을 공격"이 아니라 발동하지 않는다).
                bool bystanderOverkill = false;
                bool indirectRedirected = false;
                bool indirectMinionAttack = minion.Def.Code == "16137" || HoodAttackIsIndirect(minion) || SmBoostIndirectAttack
                    || W92AttackIsIndirect(minion) || W99AttackIsIndirect(minion)
                    || W73BruteAttackIndirect(minion);
                if (indirectMinionAttack && targetedAlly == null)
                {
                    targetedAlly = W106RedirectMinionAttack(minion, null);
                    if (targetedAlly == null)
                    {
                        Card bystander = W117BystanderFor(Active);
                        if (bystander != null)
                        {
                            targetedAlly = bystander;
                            bystanderOverkill = true;
                            Say($"친절한 행인: {Josa.Iga(minion.Name)} 대신 친절한 행인을 공격합니다. (압살)");
                        }
                    }
                    if (targetedAlly != null)
                    {
                        indirectRedirected = true;
                        SmBoostIndirectAttack = false;   // 대상이 바뀌어 간접 전환은 소모된다
                    }
                }
                // v2.8 — 스타샤크(16137): 공격이 간접 피해를 준다.
                // 2026-12-29 — RRG Indirect Damage: "If an enemy's attack deals indirect damage, the indirect
                // damage is dealt during step four of the enemy activation (after players have the opportunity
                // to defend against the attack)." 일반 하수인 공격과 똑같이 방어 선언(영웅 기본 방어·동료 방어·
                // 방어 이벤트) → 부스트 공개 → 피해 계산(영웅 기본 방어면 방어자 DEF만큼 감소)을 AttackPlayerCore
                // 그대로 타고, StrikeTarget이 남은 피해를 AssignIndirectAttackDamage로 배정한다(_indirectAttackToAssign).
                if (indirectMinionAttack && !indirectRedirected)
                {
                    SmBoostIndirectAttack = false;   // 이번 하수인의 부스트는 방어 선언 뒤 RevealPendingAttackBoost가 공개·재판정한다
                    W65BeginMinionAttack(minion);   // 구간45 E5 — 간접 공격 격파도 공용 플래그에 기록
                    int indirectBefore = Identity != null ? Identity.Damage : 0;
                    bool indirectAttackedYou;
                    bool prevIndirectAssign = _indirectAttackToAssign;
                    Card prevIndirectAssigner = _indirectAttackAssigner;
                    _indirectAttackToAssign = true;
                    _indirectAttackAssigner = minion;
                    try
                    {
                        AttackPlayer(atk, EnemyAttackHasOverkill(minion) || bystanderOverkill, stunOnDamage, minion.Name, true, minion, targetedAlly);
                        indirectAttackedYou = LastAttackTargetedYou;
                    }
                    finally
                    {
                        _indirectAttackToAssign = prevIndirectAssign;
                        _indirectAttackAssigner = prevIndirectAssigner;
                    }
                    bool indirectDealt = Identity != null && Identity.Damage > indirectBefore;
                    V311UndefendedThisAttack = LastDefender == null;
                    if (w84VillainousAttack) ResolveBoostEffects(indirectDealt);
                    SmMinionActivationProceeded = true;
                    LastMinionAttackMade = true;
                    SmSinisterAssaultAfterAttack(minion, indirectDealt ? Identity : null);
                    W66AfterMinionAttack(minion, indirectDealt, activation, true);   // 39056 매그니토 · 39068 카드 도박꾼
                    W84AfterMinionAttack(minion, indirectDealt, atk + TakeLastRevealedAttackBoostIcons(minion));   // v3.16.11 — 엑소더스(총 공격력)·프렌지(간접 경로)
                    if (!GameEnded) W6AfterMinionAttackedResponse(minion, indirectDealt);
                    // 구간4 재검수 — 간접 공격 경로에서도 스콜피온·툼스톤·고블린 기사 강제 반응.
                    if (!GameEnded && minion.Def.Code == "02038" && !IsTextBlanked(minion) && LastAttackDamagedCharacter != null)
                    {
                        Card victim2 = LastAttackDamagedCharacter;
                        AddStatus(victim2, Status.Stunned, "기절");
                        Say($"스콜피온: 공격에 피해를 입은 {Josa.Iga(victim2.Name)} 기절합니다.");
                    }
                    if (!GameEnded && minion.Def.Code == "02047" && !IsTextBlanked(minion) && indirectDealt)
                    {
                        var drop2 = Hand.Where(h => h.Def.Res.Contains("mental") || h.Def.Res.Contains("physical") || h.Def.Res.Contains("wild")).ToList();
                        if (drop2.Count > 0)
                        {
                            Card card2 = PickCharacter("툼스톤 — 버릴 자원 카드", drop2, true);
                            if (card2 != null) { DiscardFromHand(card2); Say($"툼스톤: {Josa.Eul(card2.Name)} 버립니다."); }
                        }
                    }
                    if (!GameEnded && minion.Def.Code == "02022" && !IsTextBlanked(minion) && targetedAlly == null)
                        DiscardTopEncounterForGoblin("고블린 기사");
                    // 구간11 판단2 — 간접 전환(화염방사기 24037 장착 등)돼도 당신을 공격한 것이므로
                    // 어보미네이션 강제 반응은 발동한다. 동료가 원래 대상이면 발동하지 않는다.
                    if (!GameEnded && indirectAttackedYou) OnWave1BMinionAttackedYou(minion);
                    // 구간36 P5 — 39007은 위 W66AfterMinionAttack에서 이미 처리했다(중복 호출 제거).
                    // (W101AfterMinionAttack·W115AfterMinionAttack·W73AfterHarpoonAttackedYou·HoodAfterMinionAttackedYou·
                    //  W111AfterEnemyAttack·W113AfterEnemyAttack은 AttackPlayer가 이미 마쳤으므로 여기서 다시 부르지 않는다.)
                    W72AfterMinionAttack(minion, LastAttackDamagedCharacter);   // 웨이브7 검수 C
                    W83AfterMinionAttack(minion, indirectDealt);   // 웨이브8 검수 — 간접 공격 경로도 강제 반응
                    W65EndMinionAttack(minion);   // 구간45 E5 — 간접 경로 격파 반응·창 닫기
                    W98AfterMinionAttack(minion);   // Wave 9 — 크로스본즈·블리자드 강제 반응(간접 경로)
                    W111RestoreHearingRedirect(minion);   // 잔존 근사 23
                    Ui.Refresh();
                    return;
                }
                // v3.13 오메가 레드 — 공격할 때 조종 캐릭터 각각에 피해 1.
                if (minion.Def.Code == "35028") W64OmegaRedAttack();
                if (GameEnded || !Minions.Contains(minion)) { W111RestoreHearingRedirect(minion); return; }   // 잔존 근사 23
                var w64AllyDmgBefore = Play.Where(a => a.Def != null && a.Def.Kind == CardType.Ally)
                                           .ToDictionary(a => a, a => a.Damage);
                int before = Identity.Damage;
                // v2.7 — 바둔 장군(16121): 공격이 압살을 얻는다.
                bool minionOverkill = EnemyAttackHasOverkill(minion);
                // v3.15.15 — 유전자 치료의 관통 벗기기는 StrikeTarget에서 한다(위 빌런 공격 분기와 같은 이유).
                // v3.14.1 — '하수인이 공격해 캐릭터를 격파했다' 판정 창을 연다(37026 · 37027 · 37028 · 38035).
                W65BeginMinionAttack(minion);
                // 전수 재검사 — 09028 모르도 남작 강제 난입은 공격 해결 전이다.
                OnWave1BMinionAttackInterrupt(minion);
                if (GameEnded || !Minions.Contains(minion)) return;
                // 재검사 — 크로스파이어(24026)는 공격할 때 대상이 바뀐다(신속·카드 효과 공격 포함).
                bool attackedYou = false;   // 구간11 판단2 — 실제 대상 기준
                if (!HoodCrossfireAttack(minion, atk))
                {
                    // Wave 10 — 아마데우스 조(59008): 하수인 공격을 자신으로 돌린다
                    AttackPlayer(atk, minionOverkill || bystanderOverkill, stunOnDamage, minion.Name, true, minion,
                        W106RedirectMinionAttack(minion, targetedAlly));
                    attackedYou = LastAttackTargetedYou;
                }
                W6AfterEnemyAttack(minion);   // v3.9 — 멈출 수 없는 힘은 공격이 끝나면 버린다.
                W63AfterEnemyAttackGeneTherapy(minion);   // v3.12 유전자 치료
                bool dealt = Identity != null && Identity.Damage > before;
                V311UndefendedThisAttack = LastDefender == null;
                if (w84VillainousAttack) ResolveBoostEffects(dealt);
                SmMinionActivationProceeded = true;
                LastMinionAttackMade = true;
                SmSinisterAssaultAfterAttack(minion, LastAttackDamagedCharacter);   // 웨이브5 재검사 D 27160·27161·27162
                SmAfterVillainAttackedPlayer(dealt, minion.Name, minion);   // 구간52 P7 픽서 리다이렉트 장착
                W66AfterMinionAttack(minion, dealt, activation, true);   // v3.15 모조매니아 하수인 강제 반응
                V311AfterMinionAttackDamage(minion, dealt);   // v3.11 해적 졸개 · 가모라
                W6AfterMinionAttackedResponse(minion, dealt);   // v3.10 형제단·아콜라이츠 반응
                if (!GameEnded && attackedYou) W65OfferBishop();   // 구간35 P4 — 실제로 당신을 공격한 경우만   // 웨이브6 검수 — 비숍(37011)
                // v3.13 레이디 데스스트라이크 — 피해를 준 캐릭터의 소유자가 손에서 1장을 무작위로 버린다.
                if (minion.Def.Code == "35034" && !IsTextBlanked(minion))
                {
                    // 웨이브6 검수 — 실제로 피해를 입은 캐릭터와 그 소유자 기준.
                    Card victim = LastAttackDamagedCharacter;
                    if (victim != null)
                        W64DeathstrikeAfterAttack(victim, PlayerOf(victim) ?? ControllerOf(victim) ?? LastDefenderPlayer ?? Active, true);
                }
                // v3.14.3 — '공격할 때'의 강제 난입(09028 모르도 남작 · 10026 어보미네이션)은
                //   피해를 줬는지(dealt)와 무관하게 공격 뒤에 해결된다.
                if (attackedYou) OnWave1BMinionAttackedYou(minion);   // 구간11 판단2 — 동료로 돌려졌으면 "당신을 공격"이 아니다
                // 코드42 검수 — 42027 하푼의 작살은 AttackPlayer 끝에서 처리한다(카드 효과 공격 포함).
                MtsAfterMinionAttack(minion, dealt);   // v3.0 슈퍼자이언트 · 라우페이
                W83AfterMinionAttack(minion, dealt);   // v3.16.10 — 다크 라이더스·스카라브·장갑 유니바이크
                W98AfterMinionAttack(minion);   // Wave 9 — 크로스본즈·블리자드 강제 반응
                // 구간55 A7 — 더 후드·직소 강제 반응은 AttackPlayer 안에서 낸다(중복 방지).
                W115AfterMinionAttack(minion);   // Wave 11 구간 E — 코튼마우스(62029) 추가 공격
                // 구간48 E2 — 직접 경로는 부스트가 방어 해결 중 공개돼 atk(부스트 전)에 없으므로
                // 공개된 부스트 아이콘 합을 더한 총 공격력을 넘긴다(엑소더스 49028).
                W84AfterMinionAttack(minion, dealt, atk + TakeLastRevealedAttackBoostIcons(minion));   // v3.16.11 — 내니 · 엑소더스(총 공격력) · 프렌지
                HoodAfterEnemyActivated(minion, dealt, true);   // v3.1 그림 형제 계열 장착 · 그리핀
                // v3.15.6 — 스콜피온: "공격해 **피해를 입힌 캐릭터**를 기절" — 동료가 방어해 맞았으면 그 동료다.
                if (minion.Def.Code == "02038" && !IsTextBlanked(minion) && LastAttackDamagedCharacter != null)   // 구간4 재검수 — 본문 무효면 강제 반응 없음
                {
                    Card victim = LastAttackDamagedCharacter;
                    AddStatus(victim, Status.Stunned, "기절");
                    Say($"스콜피온: 공격에 피해를 입은 {Josa.Iga(victim.Name)} 기절합니다.");
                }
                if (minion.Def.Code == "02047" && !IsTextBlanked(minion) && dealt)
                {
                    var drop = Hand.Where(h => h.Def.Res.Contains("mental") || h.Def.Res.Contains("physical") || h.Def.Res.Contains("wild")).ToList();   // 구간4 — 만능 자원 포함
                    if (drop.Count > 0)
                    {
                        Card card = PickCharacter("툼스톤 — 버릴 자원 카드", drop, true);
                        if (card != null) { DiscardFromHand(card); Say($"툼스톤: {Josa.Eul(card.Name)} 버립니다."); }
                    }
                }
                // 구간4 재검수 — "After Goblin Knight attacks you": 동료로 돌려진 공격은 해당 없고,
                // 본문이 무효면 강제 반응도 없다.
                if (minion.Def.Code == "02022" && !IsTextBlanked(minion) && attackedYou)
                {
                    // v1.8.9 — 버린 고블린 하수인은 그 카드 그대로 플레이에 놓는다(복사본 금지).
                    DiscardTopEncounterForGoblin("고블린 기사");
                }
                if (minion.Def.Code == "02042")
                {
                    Card top;
                    int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                    if (top != null) Say($"일렉트로: {Josa.Eul(top.Name)} 버립니다. (부스트 {icons})");
                    if (icons > 0) AssignDamage(icons, "일렉트로");   // v1.8.9 — 간접 피해는 나누어 받는다
                }
                if (minion.Def.Code == "01129" && Hand.Count > 0)
                {
                    // 라디오액티브 맨: 공격한 뒤 손에서 카드 1장 무작위 버림
                    // v3.15.5 — 원문에 없는 "피해를 입혔을 때" 조건 제거(공격만 하면 버린다).
                    Card lost = Hand[Rng.Next(Hand.Count)];
                    DiscardFromHand(lost, minion.Name);
                    Say($"라디오액티브 맨: 손에서 {Josa.Eul(lost.Name)} 무작위로 버립니다.");
                }
                if (minion.Def.Code == "01131")
                {
                    AddStatus(minion, Status.Tough, "강인함");
                }
                // v3.15.5 — 욘 로그(01177) 강제 반응: 공격한 뒤 프시케-마그니트론에 위협 1.
                if (minion.Def.Code == "01177")
                {
                    Card mag = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "01176");
                    if (mag != null)
                    {
                        Say("욘 로그: 프시케-마그니트론에 위협 1");
                        // 코어 검수 B — 위협 방지 난입 창이 열리도록 PlaceThreat 경유.
                        PlaceThreat(mag, 1, "욘 로그");
                    }
                    else Say("욘 로그: 프시케-마그니트론이 플레이 영역에 없어 위협을 놓지 않습니다.");
                }
                // 마담 하이드라 — 공격한 뒤 하이드라 군단에 위협 2
                if (minion.Def.Code == "01181" && !IsTextBlanked(minion)) MadameHydraLegionThreat();   // 구간3 재검수 — 본문 무효면 강제 반응 없음   // 구간3 — 두 장이면 고르는 창
                // v2.0 Phase 3 (4.3 C) — 휠윈드: "당신을 공격할 때, 다른 각 히어로에게도 공격을 처리"
                if (minion.Def.Code == "01130" && !IsTextBlanked(minion) && PlayerCount > 1 && !GameEnded)   // 구간3 재검수 — 본문 무효면 강제 난입 없음
                    DuoWhirlwindExtraAttack(minion, Active, atk);
                W72AfterMinionAttack(minion, LastAttackDamagedCharacter);   // 웨이브7 검수 C — 버드나무·포어암·사무라이
                W65EndMinionAttack(minion);   // v3.14.1 — 공격 뒤 강제 반응(벨라도나·길드 암살자·암살자 길드 · 사이버네틱 강화)
                W111RestoreHearingRedirect(minion);   // 잔존 근사 23 — 청각 대상 전환 복원
                return;
            }

            // 일상 형태 — 암약. 혼란만 암약을 막는다.
            // Wave 9 — 싸울 준비 완료(52019)·탐사 보도(52024): 혼란 대체보다 먼저.
            if (W96OfferSchemeInterrupt(minion)) { Ui.Refresh(); return; }
            if (minion.Confused)
            {
                minion.Status &= ~Status.Confused;
                Say($"{Josa.Iga(minion.Name)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                Ui.Animate(AnimKind.Status, minion.Uid, "혼란!");
                // 혼란으로 취소된 활성화는 활성화가 아니다(24018 전례) — 39029·39049·39050 미발동.
                W66AfterMinionActivation(minion, activationCancelled: true);
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            W103HornOfProteusSchemes(minion);   // 구간57 E2 — 프로테우스의 뿔피리(56162) 강제 난입
            // Wave 11 구간 C — 경찰(60182)은 암약하는 대신 빌런을 공격한다.
            if (W113TryCopSchemeRedirect(minion)) { SmMinionActivationProceeded = true; Ui.Refresh(); return; }
            Say($"{Josa.Iga(minion.Name)} 암약합니다. (암약 {EnemySchemeValue(minion)})");
            int schValue = EnemySchemeValue(minion) + Wave1BMinionSchBonus(minion) + W5FEnemySchemeBonus(minion)   // 구간61 P1 — 법적 문제 -2는 EnemySchemeValue에 포함(이중 가산 제거)
                + (W113BeforeEnemySchemes(minion) - W113SchemeBonus(minion))   // Wave 11 구간 C — 급강하 [[비행]] 암약 +2(스틸트맨분은 EnemySchemeValue에 포함)
                + SmMinionSchemeBonus(minion)   // 웨이브5 재검사 C — 27145·27154 (구간41 E13: 키메라는 EnemySchemeValue 포함)
                + W72MinionSchBonus(minion, activation);   // 웨이브7 검수 C — 시니스터 병사·드래고니스
                // 핸드 암약 +1은 EnemySchemeValue에 포함된다(Wave 11 중앙 검수 — 이중 가산 방지).
            bool minionSchemeBoostForbidden = W84SkipMinionBoost == minion;   // 결정(2026-12-26) 전부 금지
            bool villainousScheme = V311IsVillainous(minion) && !minionSchemeBoostForbidden;
            if (minionSchemeBoostForbidden) W84SkipMinionBoost = null;   // 권력과 퇴폐 재활성화 — 부스트 없음
            // 웨이브5 구간 C — 암약도 공격과 같이 뒷면 부스트를 공개·합산한다(솔루스 총 2장).
            bool w5fFacedownScheme = W5FHasFacedownBoost(minion);
            // 구간51 E5 — 비악당 하수인 암약 활성화도 목숨을 건 승부로 부스트 1장(클로는 공격 전용이라 제외).
            // 결정(2026-12-26) — 전부 금지면 그 추가분도 받지 않는다.
            bool w95ExtraScheme = !villainousScheme && !minionSchemeBoostForbidden &&
                W95ExtraBoostCount(minion, BoostKind.Scheme, activation) > 0;
            if (villainousScheme) schValue += V311DrawMinionBoost(minion, false, schValue, activation);
            else if (w5fFacedownScheme || w95ExtraScheme)
                schValue += DrawBoostCards(0, minion.Name + " 활성화(추가 부스트)", BoostKind.Scheme, schValue, minion, activation, minionSchemeBoostForbidden);
            villainousScheme = villainousScheme || w5fFacedownScheme || w95ExtraScheme;   // 아래 ★ 사전 해결·ResolveBoostEffects 게이트 공용
            if (minion.Def.Code == "32080" && Villain != null && !IsTextBlanked(minion)) schValue = VillainScheme;   // v3.10 미스티크 (본문 무효면 인쇄값)
            // v3.15.15 — RRG Scheme 2단계: ★능력은 위협을 놓기 전에 해결한다(위와 같은 이유).
            if (villainousScheme) ResolveBoostEffectsPreDamage();
            // 2026-12-26 2차 — 하수인 암약 차례를 먼저 보여 준다: 하수인이 떠오르며(Charge) "OO 암약!" 배너 → 잠깐 멈춤 →
            // 실제 위협 상승(+N)이 따로 뜬다(빌런·다른 하수인의 수치와 한 덩어리로 겹치지 않게).
            Ui.Animate(AnimKind.Charge, minion.Uid, schValue.ToString());
            Ui.Animate(AnimKind.Banner, null, minion.Name + " 암약!");
            Ui.Refresh();
            Ui.Pause(380);
            if (IsWreckingCrew)
            {
                // 렉킹 크루: 하수인의 암약 위협은 활성 빌런의 부가 음모로 간다.
                AddCrewThreat(ActiveCrewIndex, EnemySchemeValue(minion) + Wave1BMinionSchBonus(minion), minion.Name);
            }
            else if (minion.Def.Code == "34029" && SideSchemes.Any(x => x.Def != null && x.Def.Code == "34030"))
            {
                // v3.12 다크 피닉스 — 암약 위협은 가능하다면 세계를 삼키다에 놓는다.
                Card ctw = SideSchemes.First(x => x.Def != null && x.Def.Code == "34030");
                Say($"다크 피닉스: 암약 위협 {Josa.Eul(schValue)} 세계를 삼키다에 놓습니다.");
                PlaceThreat(ctw, schValue, "다크 피닉스");
            }
            else if (minion.Def.Code == "44033" && !IsTextBlanked(minion) && SideSchemes.Any(x => x.Def != null && x.Def.Code == "44034"))
            {
                // v3.16.3 버틀러 — 암약 위협은 가능하다면 비자발적 시술에 놓는다.
                Card proc = SideSchemes.First(x => x.Def != null && x.Def.Code == "44034");
                Say($"버틀러: 암약 위협 {Josa.Eul(schValue)} 비자발적 시술에 놓습니다.");
                PlaceThreat(proc, schValue, "버틀러", activationThreat: true);
            }
            else if (W83MinionSchemeRedirect(minion, schValue)) { }
            else
            {
                // v3.16.14 — 정보원(50050): 암약 위협을 놓는 대신 제거한다(음수 반환).
                int w91Informant = W91InformantRedirect(minion, schValue);
                if (w91Informant < 0)
                    RemoveThreat(MainScheme, -w91Informant, "정보원");
                else
                {
                    schValue = W91StealthThreatRedirect(minion, w91Informant);   // 은신: 위협 1을 슈트로
                    PlaceThreat(MainScheme, schValue, minion.Name, activationThreat: true, sourceCharacter: minion);   // Wave 11 중앙 검수 — 교통 체증(60189)
                }
            }
            // 2026-12-26 2차 — 위협 상승(+N) 배지가 보이도록 잠깐 멈춘 뒤 다음 하수인으로 넘어간다.
            if (!GameEnded) Ui.Pause(420);
            W91AfterMinionSchemes(minion);   // v3.16.14 — 퀘이크(50048)·레비아탄 병사(50062)
            W95AfterMinionSchemes(minion);   // Wave 9 — 함정 수사(51021)
            W106AfterMinionSchemes(minion);   // Wave 10 — 아레스(59036) 뒷면 조우 카드
            W115AfterMinionSchemes(minion);   // Wave 11 구간 E — 아스프(62032) ★강제 반응
            W113AfterEnemySchemes(minion);   // Wave 11 구간 C — 이반 가속·클라운 뒷면 부스트·얼음처럼 차가운
            SmMinionActivationProceeded = true;
            if (villainousScheme) ResolveBoostEffects(false);
            if (minion.Def.Code == "01181" && !IsTextBlanked(minion)) MadameHydraLegionThreat();   // 구간3 재검수 — 본문 무효면 강제 반응 없음   // 구간3 — 두 장이면 고르는 창
            // 재검사 — 그림 형제 계열 장착(24019~24022)은 암약 활성화 뒤에도 발동한다.
            //  전에는 공격 분기에서만 불려 일상 형태에서는 빠졌다.
            HoodAfterEnemyActivated(minion, false);
            // 암약 활성화 뒤에도 발동한다. 단 신속·카드 효과 공격(activation=false)이
            // 일상 형태에서 암약으로 대체된 것은 활성화가 아니므로 39029·39049·39050 미발동.
            W66AfterMinionActivation(minion, activationCancelled: !activation);
            W84CrazyGangResponse(minion);   // v3.16.11 — 크레이지 갱(48033): 암약한 하수인을 뒷면 조우 카드로
            // 퀘이크 — 하수인이 암약한 뒤, 소진해서 그 하수인에게 피해 2 (구간10 — 전 플레이어 순회 공용 메서드)
            OfferQuakeAfterMinionSchemes(minion);
        }

        public void EndOfVillainPhase()
        {
            ExpirePhaseLimitedModifiers();   // 결정3 — 단계 보정은 종료 효과보다 먼저 만료
            KangProcessPendingPhaseEnd(); // 구간11
            W112EndOfVillainPhase();  // Wave 11 — 불안정한 정신 빌런 뒤집기·메리 워커 라운드 종료 뒤집기
            W96EndOfVillainPhase();   // Wave 9 — 아틀라스(52035) 강제 반응: 성장 카운터 +1
            W97EndOfPhase();          // Wave 9 — 적의 사격 유도 소멸
            W102EndOfPhase();         // Wave 10 — 리더 피해 불가 해제·지원 차단 제한 초기화
            W103EndOfPhase();         // Wave 10 — 리더 피해 불가 해제·공개반란 제한 초기화
            W104EndOfPhase();         // Wave 10 — 리더 피해 불가 해제
            W105EndOfPhase();         // Wave 10 — 자비스 회복 보정·무력화 방어 정리
            W111EndOfPhase();         // Wave 11 — 할인 만료·청각 보정 정리
            W112EndOfPhase();         // Wave 11 — 전기 충전 압살·추격 대상 플래그 정리(안전망)
            W113EndOfPhase();         // Wave 11 구간 C — 보데가 제한·활성화 보정 정리
            W114EndOfPhase();        // Wave 11 구간 D — 잠행 모드·헬캣·팀업 할인 해제
            W115EndOfPhase();        // Wave 11 구간 E — 맞서다 보정·단계당 1회 제한 초기화
            W117EndOfPhase();        // Wave 11 구간 G — 공격 추적·결과 피해 플래그 정리
            Say("4) 라운드 종료.");
            W84EndOfRound();   // v3.16.11 — 매그니토 갑옷·사이클롭스 표적·과거와 대면 해제

            // ══ 선 플레이어 토큰 이동 (v3.15.17 — RRG Villain Phase 5단계 → 6단계, Round Overview 9단계 → 10단계:
            //   토큰 이동이 "빌런 페이즈·라운드 종료"(6단계)보다 먼저다.
            //   v3.15.18 — 라운드 종료 효과 4개보다도 앞으로 옮겼다. 전에는
            //   Wave3EndOfPhaseFlame의 대상 판정이 Active 상대라 토큰을 먼저 옮기면
            //   대상이 바뀔 수 있어 효과 뒤에 뒀으나, 불꽃 판정을 소유자 상대로
            //   고쳐(Wave3Hero.cs) 그 제약이 사라졌다.
            //   · 아이스-테로이드 M(39059) 원문이 "라운드 끝(선 플레이어 토큰이 넘어간 뒤)에,
            //     선 플레이어가 … 자신과 교전하도록"이라, 새 선 플레이어가 하수인을 받는다.
            //   · 밀라노(16142) "첫 번째 플레이어가 조종합니다"는 상시 규칙이라 토큰과 함께 옮긴다.
            //   · ActiveIndex(다음 플레이어 페이즈 첫 턴)와 TurnDoneThisRound 초기화는
            //     토큰 이동이 아니라 라운드 정리라 효과 뒤에 그대로 둔다 — 효과 해결 중
            //     Active 가 바뀌어 Active 상대 내부 판정이 달라지는 것을 막기 위해서다.
            //   · 이미 끝난 게임으로 들어온 경우(호출부는 모두 막지만 직접 호출 대비) 토큰은 옮기지 않는다.
            if (PlayerCount > 1 && !GameEnded)
            {
                PlayerState first = Players.Count > 0 ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))] : null;
                PlayerState nextFirst = NextLivingPlayer(first) ?? first;
                if (nextFirst != null && nextFirst != first)
                {
                    FirstPlayerIndex = nextFirst.Index;
                    Say($"선 플레이어 토큰 → {nextFirst.Label}");
                }
                // v2.7 — 밀라노의 조종권은 새 선 플레이어에게.
                GmwMoveMilanoToFirstPlayer();
                // 웨이브4 재검사 D — 오딘·코스모의 조종권도 새 선 플레이어에게.
                MtsMoveFirstPlayerAllies();
                W6MoveFirstPlayerAllies();   // 웨이브6 검수 B — 켈리·쥬빌리 조종권도 새 선 플레이어에게
            }

            // ══ 라운드 종료 효과 (RRG Villain Phase 6단계 — 토큰 이동 뒤)
            W66IceTeroidEndOfRound();   // v3.15 아이스-테로이드 M — 라운드 끝에 하수인 소환
            W93EndOfRound();   // v3.16.14 — 썬더볼트 지원대 교체·치료
            W91EndOfPhase();   // v3.16.14 — 슬링샷(50013) 손 반환(빌런 단계 끝)
            W95EndOfPhase();   // Wave 9 — 오코예 보정·표적 관측수 금지 만료
            W91EndOfRound();   // v3.16.14 — 닉 퓨리 시니어(50054) 버리기
            W98EndOfRound();   // Wave 9 — 닉 퓨리 시니어(54021) 버리기
            W113EndOfRound();  // Wave 11 구간 C — 도주 속도 카운터·선두 복귀·전당포 할인 초기화
            W114EndOfRound();  // Wave 11 구간 D — 완화된 위협(61040) 강제 반응
            if (GameEnded) return;
            W5FAfterVillainPhase();   // v3.4 루시아 폰 바르다스 — 강인함 부여
            // v2.7 — 박물관 탈출: 라운드가 끝나면 컬렉터가 앞면으로 돌아간다.
            GmwRoundEnd();
            Wave3EndOfPhaseFlame();   // v2.8 영광의 불꽃(17015) — 페이즈 끝 피해 1
            W64ClearRoundEffects();   // 구간34 E2·E3 — 눈보라 본문 무효·날씨 제어 사용 표시 라운드 종료 해제

            // ══ 다음 라운드 첫 턴 정리 (토큰 이동 아님 — 위 주석 참조)
            if (PlayerCount > 1)
            {
                foreach (PlayerState p in PlayersInPlayerOrder()) p.TurnDoneThisRound = false;
                // v3.12 — 야전 사령관(33004): 그 조종자가 플레이어 페이즈의 첫 턴을 진행한다.
                ActiveIndex = W63FirstTurnIndex();
                if (Active.Defeated) ActiveIndex = (NextLivingPlayer(Active) ?? Active).Index;
            }

            // 결정3 — 빌런 단계에 부여된 단계 보정은 EndOfVillainPhase 시작에서
            //   이미 만료했다(ExpirePhaseLimitedModifiers). 아래 Temp 0 초기화는
            //   라운드 보정 정리로 그대로 둔다.

            // ══ 플레이어별 정리 (v2.0 Phase 2)
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    foreach (Card nf in Play.Where(c => c.Def.Code == "01084").ToList())
                    {
                        Say("라운드 끝: 닉 퓨리가 떠납니다.");
                        DiscardFromPlay(nf);
                    }
                    // 웨이브6 검수 A — 프로페서 X(32019): 라운드 끝에 아직 있으면 버린다.
                    // 구간 C — 재판(37017)도 같은 문구라 함께 버린다.
                    foreach (Card px in Play.Where(c => c.Def.Code == "32019" || c.Def.Code == "37017").ToList())
                    {
                        Say("라운드 끝: 프로페서 X가 떠납니다.");
                        DiscardFromPlay(px);
                    }
                    // v2.8 — 재집결(19032): 라운드가 끝날 때 버린다.
                    foreach (Card rg in Play.Where(c => c.Def.Code == "19032").ToList())
                    {
                        Say("라운드 끝: 재집결을 버립니다.");
                        DiscardFromPlay(rg);
                    }

                    // 페이즈 한정 보정 초기화
                    LeadFromTheFront = 0;
                    Wave1ClearBlankedThisPhase();   // v3.15.6 — 05028 '이번 단계 본문 무효' 표시를 지운다
                    foreach (Card c in Play.ToList())
                    {
                        c.TempAtk = 0;
                        c.TempThw = 0;
                        c.TempDef = 0;
                        if (c.Def.Code == "01068") c.Counters = 0;   // 비전 재사용 가능
                    }
                    if (Identity != null)
                    {
                        Identity.TempAtk = 0;
                        Identity.TempThw = 0;
                        Identity.TempDef = 0;
                    }
                    MtsPulsarRetaliate = false;   // v3.0 펄서 실드 — 페이즈 한정 보복
                    W63DiscardTemporary();        // v3.12 임시 — 라운드 끝에 적 장착 전술을 버린다
                }
            }

            W117DiscardTemporary();   // Wave 11 구간 G — 플레이어 임시 카드 버리기(대니 랜드 [[테크닉]] 예외)
            Round++;
            ClearBoostState();   // 남은 부스트 카드는 조우 버린 더미 등으로 보내고 비운다
            W74RoundReset();   // v3.16.3 — 라운드 한정 공격 보정·압살·발톱의 달인 한도

            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    FormChangedThisRound = false;
                    W5FRoundReset(p);   // v3.4 노바 포스 해방
                    W65RoundReset(p);   // v3.14 갬빗·로그 라운드 1회 플래그 · 얻어 온 특성
                    W74LauraUsedThisRound = false;   // v3.16.3 로라 키니 '슁크!'
                    W74WadeUsedThisRound = false;    // v3.16.3 웨이드 윌슨 '네 번째 벽'
                    W63OpticBlastUsed = false;      // v3.12 사이클롭스 옵틱 블래스트(라운드 1회)
                    W63TrainingUsed = false;        // v3.12 끊임없는 훈련(라운드 1회)
                    W63PsionicBondUsedThisPhase = false;     // v3.12 사이오닉 유대(페이즈 1회)
                    W64FrostStacks = 0;                      // v3.13 급속 냉동(페이즈 한정)
                    Wave2AspectUsedThisRound.Clear();   // v1.9.0
                    Wave2PhaseUsed = false;
                    V192PhaseUsed = false;              // v1.9.2 — 페이즈당 1회(초고속·혼돈 통제·퀵실버)
                    V192RoundUsed = false;
                    V192RoundAtk = 0; V192RoundThw = 0; V192RoundDef = 0;
                    ResetV192TurnBonuses();
                    ScientistUsed = false;
                    HeroAbilityUsed = false;
                    // v2.8 — 스타로드·가모라·베놈 1회 플래그
                    StarLordDiscountUsed = false;
                    GmwLibraryUsedThisRound = false;   // v3.7 도서관 미궁(플레이어당 라운드 1회)
                    VenomBondUsed = false;
                    GamoraTechniqueUsed = false;
                    GamoraPrecisionUsed = false;
                    CardsPlayedThisRound = 0;
                    AttackEventPlayedThisTurn = false;
                    ThwartEventPlayedThisTurn = false;
                    NextAllyDiscount = 0;
                    V193SpeedReadyUsed = false;   // v1.9.3 — 스피드(15010) 라운드당 1회
                    NebulaCyberUsed = false;      // v3.1
                    VisionDensityUsed = false;    // v3.1
                    WmAlterUsed = false;          // v3.1
                    p.GhostSpiderReadyUsedThisPhase = false;   // v3.3
                    p.SmSecondLifeUsedThisRound = false;        // v3.3
                    p.SmCityStreetsUsedThisRound = false;       // v3.3
                    p.SmEventLocked = false;                    // v3.3
                    p.SmGliderExtraUsedThisRound = false;        // v3.3
                    p.SmCompactDartsUsedThisRound = false;       // v3.3
                    p.SmCdSuitActiveThisPhase = false;           // v3.3
                    FuturistUsed = false;
                    ObjectUsed = false;
                    AerialTemp = false;
                    AerialRoundTemp = false;   // 웨이브2 재검사 — 라운드 끝까지 비행(04039) 만료
                    HelicarrierBonus = 0;
                    AllyDiscountUsed = false;
                    AvengerAllyDiscount = 0;
                    AvengersAssembleUsed = false;
                    EventDamageBonus = 0;
                    EventThreatBonus = 0;
                    AttackEnergyBonusPending = 0;
                    Wave1BEndOfRound();
                    GmwNextCardDiscount = 0;
                    ClearDeftFocusDiscounts();   // 정리2 묶음2 C12
                    GmwSchadenfreude = false;
                    p.Wave3OnceUsed.Clear();   // v3.15.11 — 라운드·단계당 1회 이벤트(17015·19030·20027)
                    LimitUsage.ResetRoundCounts();   // v3.15.16 — 라운드 한도 공용 사용량 비우기
                    LimitUsage.ResetPhaseCounts();   // v3.15.16 — 라운드 종료는 페이즈 종료이기도 하다
                    ResolveLedger.PruneRoundEntries();   // v3.15.16 — 지난 라운드 해결 기록 비우기
                    Wave4BOnceUsed.Clear();    // v3.15.12 — 라운드당 1회(22015 어느 쪽이든)
                    Wave4BNextCardDiscount = 0;   // v3.15.12 — 명상(26036) 할인은 그 턴까지
                    Wave1BPhaseUsed = false;
                    OdinsonUsed = false;
                    BannerResearchUsed = false;
                    MissionPrepUsed = false;
                    WeaponOfChoiceUsed = false;   // v3.13.3 호크아이 애착 무기(페이즈 1회)
                    WspGirlUsed = false;          // v3.13.8 와스프 G.I.R.L.(라운드 1회)
                    W2SiblingsUsed = false;       // v3.13.8 퀵실버·스칼렛 위치 초능력 남매(라운드 1회)
                    VillainTempAtkBonus = 0;       // v3.13.3 태스크마스터 ★부스트(이번 활성화 한정)
                    VillainTempSchBonus = 0;
                    EnemyAttackDamage = 0;
                }
            }

            // 구간22 재검수 P4 — 턴 시작 효과는 첫 턴 소유자만 여기서, 나머지는
            // 자기 턴으로 넘어갈 때(EndPlayerPhase) 처리한다.
            PlayerTurnBeginEffects(Active);
            if (GameEnded) return;

            Phase = Phase.Player;
            // 구간17 재검수 P9 — 빌런 단계 난입 이벤트는 "이번 턴"이 아니다.
            foreach (PlayerState fp in Players) { fp.AttackEventPlayedThisTurn = false; fp.ThwartEventPlayedThisTurn = false; }
            // 구간16 P6 — 독(16125)은 각 플레이어 턴 시작에 처리한다. 플레이어 단계가
            // 시작될 때는 첫 턴 플레이어만, 나머지는 자기 턴으로 넘어갈 때(EndPlayerPhase).
            if (!GameEnded && Active != null && !Active.Defeated) GmwPoisonTurnBegin(Active);
            if (GameEnded) return;
            NebulaTurnBegin(Active);   // 구간22 P4 — 첫 턴 플레이어가 네뷸라일 때만
            if (GameEnded) return;
            W71NoConsequentialPlayers.Clear();   // 웨이브7 검수(40017) — 단계가 끝나면 면제도 끝난다
            Say($"── 플레이어 단계 (라운드 {Round}) ──");
            // v3.13 울버린 치유 인자 — 플레이어 단계가 시작된 뒤 피해 2 치료(히어로 면).
            foreach (PlayerState hp in PlayersInPlayerOrder())
            {
                if (hp.Defeated) continue;
                using (As(hp))
                {
                    W64PlayerPhaseBegin();
                    W65PlayerPhaseBegin();   // v3.14 로그 — 접촉을 따로 빼 둔다
                    W74PlayerPhaseBegin();   // v3.16.3 — 치유 인자 · 찔린 상처 강제 반응 · X-23 단계 한도
                }
            }
            W101PlayerPhaseBegin();   // Wave 10 — 티그라 사냥 중(56001a, 플레이어 단계 시작)
            // v1.9.10 — 빌런 단계 → 플레이어 단계 전환: 화면 가운데 '단계전환!' 을 약 1초.
            PhaseTransitionBanner();
            Ui.Animate(AnimKind.Banner, null, "플레이어 페이즈");
            Ui.Sound(SoundKind.Phase);
            Ui.Refresh();
            Ui.Pause(420);
        }
    }
}
