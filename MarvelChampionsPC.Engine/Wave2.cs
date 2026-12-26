using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.0 — 레드 스컬의 부상: 캠페인·빌런 5종·영웅 2명·성향/공용 카드 처리.
    /// 엔진의 기존 스위치(Encounter/VillainPhase/PlayerActions)에서 이 파일의 처리기를 먼저 부른다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════════ 캠페인

        /// <summary>v1.9.0 — 이 판에서 구출한 [[포로]] 동료(캠페인 3번 보상).</summary>
        public readonly List<string> RescuedAllies = new List<string>();

        /// <summary>시나리오 구성 전수조사 구간2 — 구출한 플레이어 인덱스별 동료 코드.
        /// 룰북: 구출한 플레이어마다 자기 구출분 전부를 자기 덱에 넣는다.</summary>
        public readonly List<KeyValuePair<int, string>> RescuedAlliesByPlayer =
            new List<KeyValuePair<int, string>>();

        /// <summary>이 판이 레드 스컬의 부상 캠페인 시나리오인가.</summary>
        public bool IsRedSkullCampaign => Scenario != null && Scenario.CampaignKey == Progress.RedSkullCampaign;

        /// <summary>이 영웅의 캠페인 저장(없으면 null).</summary>
        public CampaignSave CampaignSlot => Progress != null && Setup != null ? Progress.FindCampaign(Setup.HeroKey) : null;

        /// <summary>캠페인 업그레이드 카드가 플레이 영역에 있는가(코드).</summary>
        public bool HasCampaignCard(string code) => Play.Any(c => c.Def.Code == code);

        /// <summary>
        /// 캠페인 셋업 — 덱에 추가된 캠페인 전용 카드를 플레이 영역에 놓고,
        /// 익스퍼트 캠페인이면 의무 카드 1장을 조우 덱에 섞는다.
        /// (NewGame 에서 조우 덱을 만든 뒤, 시나리오 준비 전에 부른다.)
        /// </summary>
        private void SetupCampaignScenario()
        {
            if (!IsRedSkullCampaign || Progress == null || Setup == null) return;
            CampaignSave save = CampaignSlot;
            if (save == null) return;

            // 캠페인 업그레이드·구출 동료는 플레이어별 기록대로 각자 영역·덱에 놓는다.
            foreach (PlayerState pl in Players.ToList())
            {
                CampaignPlayerRecord rec = save.FindRecord(CampaignPlayerKey(pl.Index));
                if (rec == null) continue;
                using (As(pl))
                {
                    foreach (string code in rec.Upgrades.Distinct().ToList())
                    {
                        if (!CardDatabase.All.ContainsKey(code)) continue;
                        Card c = NewCard(code);
                        c.Zone = Zone.Play;
                        Play.Add(c);
                        Say($"캠페인 카드: {Josa.Eul(c.Name)} {pl.Label} 플레이 영역에 놓습니다.");
                    }
                    if (Play.Count > 0) RecalcIdentity();
                    // 캠페인 3번 보상으로 구출한 동료는 데려가기로 한 플레이어 덱에 넣고 시작한다.
                    bool addedAlly = false;
                    foreach (string code in rec.Allies.Distinct().ToList())
                    {
                        // v3.11 — 졸라에서 히드라 감옥 아래 남은 동료는 캠페인에서 사용할 수 없다.
                        if (save.RemovedAllies.Contains(code)) continue;
                        if (!CardDatabase.All.ContainsKey(code)) continue;
                        Card ally = NewCard(code);
                        ally.Zone = Zone.Deck;
                        Deck.Add(ally);
                        addedAlly = true;
                        Say($"캠페인 동료: {Josa.Eul(ally.Name)} {pl.Label}의 덱에 넣습니다.");
                    }
                    if (addedAlly) Shuffle(Deck);
                }
            }

            // v3.11 — 익스퍼트 의무는 **조우 덱이 아니라 각 플레이어 덱**에 들어가고, 넣는 대신
            //  전체 회복을 고르는 선택이다(원작 p.7·10·12·15). 선택·회복은 체력 이월(ApplyCampaignHealthCarry)에서 묻는다.
            RsV311AddRecordedObligations(save);
            // v3.11 — 캠페인 로그에 기록한 실험용 무기를 조우 덱에 섞는다(시나리오 2~5 셋업).
            if (Scenario.CampaignOrder >= 2) RsV311ShuffleExperiments(save);
        }

        /// <summary>
        /// 캠페인 체력 이월 — 익스퍼트 캠페인은 직전 시나리오의 남은 체력으로 시작한다.
        /// v2.0 P5 (D-1) — 듀오 캠페인은 플레이어별 체력(PartyHp)을 각자 그대로 이월한다.
        /// </summary>
        private void ApplyCampaignHealthCarry()
        {
            if (!IsRedSkullCampaign || !IsExpertCampaignMode) return;   // v3.15.3
            CampaignSave save = CampaignSlot;
            if (save == null) return;
            for (int i = 0; i < PlayerCount; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Identity == null || p.Defeated) continue;
                int recorded = -1;
                if (PlayerCount > 1)
                {
                    if (save.PartyHp != null && i < save.PartyHp.Count) recorded = save.PartyHp[i];
                    else if (i == 0) recorded = save.Hp;
                }
                else recorded = save.Hp;
                if (recorded < 0) continue;
                using (As(p))
                {
                    int max = Identity.MaxHp;
                    int hp = Math.Max(1, Math.Min(recorded, max));
                    Identity.Damage = max - hp;
                    Say($"익스퍼트 캠페인: {p.Label} 남은 체력 {hp}/{max} 로 시작합니다.");
                }
            }
            RsV311ExpertObligation(save);   // v3.11 — 의무 1장 ↔ 전체 회복(각 플레이어 선택)
        }

        /// <summary>
        /// 캠페인 시나리오 승리 처리 — 단계·체력·지연 카운터를 저장하고 보상 선택을 띄운다.
        /// RecordVictory 에서 일반 기록 뒤에 부른다.
        /// </summary>
        private void RecordCampaignVictory()
        {
            if (!IsRedSkullCampaign || Progress == null || Scenario == null) return;
            try
            {
                CampaignSave save = CampaignSlot ?? Progress.CampaignOf(Setup.HeroKey);
                // v2.0 P5 (D-1) — 캠페인 진행은 1P(먼저 고른 영웅) 슬롯 하나에 기록한다.
                //   1P 가 쓰러졌으면 체력 0 / 듀오 파티 체력은 살아 있는 플레이어 것으로 남긴다.
                PlayerState first = Players.Count > 0 ? Players[0] : null;
                int hpLeft = first != null && first.Identity != null && !first.Defeated
                    ? Math.Max(0, first.Identity.MaxHp - first.Identity.Damage)
                    : 0;
                int delay = MainScheme != null ? MainScheme.Counters : 0;
                RsV311ZolaRecords(save, out bool prisonInPlay, out List<int> engaged, out List<string> removedAllies);
                RsV311RecordExperiments(save);
                // 셋업 회복 의무 기록은 여기서 반영한다(스냅샷에 포함되도록
                // ApplyCampaignVictory 전에). 버린 판에서는 기록되지 않아 재시작 때 다시 묻는다.
                CommitPendingRsHealObligations(save);
                // 졸라(순서 4) 개량판 교체는 히어로 형태 플레이어의 선택이다.
                List<string> improvedKeys = null;
                if (Scenario.CampaignOrder == 4 && !prisonInPlay &&
                    save.Stage + 1 == 4)
                {
                    improvedKeys = new List<string>();
                    foreach (PlayerState pl in Players.ToList())
                    {
                        if (pl.Defeated || pl.Form != Form.Hero) continue;
                        string key = CampaignPlayerKey(pl.Index);
                        CampaignPlayerRecord rec = save.FindRecord(key);
                        bool hasBasic = rec != null && rec.Upgrades.Any(c =>
                            c == "04159a" || c == "04160a" || c == "04161a" || c == "04162a");
                        if (!hasBasic) continue;
                        var q = new ChoicePrompt
                        {
                            Title = "캠페인 보상",
                            Message = $"{pl.Label}: 기본 조건 업그레이드를 개량판으로 바꿀까요?",
                            Cancelable = true,
                            CancelLabel = "바꾸지 않는다",
                            AfterGame = true,
                            PlayerIndex = pl.Index, PlayerLabel = pl.Label
                        };
                        q.Add("개량판으로 바꾼다");
                        if (Choose(q) == 0) improvedKeys.Add(key);
                    }
                }
                CampaignVictory cv = Progress.ApplyCampaignVictory(Setup.HeroKey, Scenario, hpLeft, delay,
                    prisonInPlay, V311ExperimentsEntered, engaged, removedAllies, improvedKeys);
                if (!cv.Applied) return;
                if (PlayerCount > 1)
                {
                    var party = new List<int>();
                    foreach (PlayerState p in Players)
                        party.Add(p.Identity != null && !p.Defeated ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0);
                    Progress.SetCampaignPartyHp(Setup.HeroKey, party);
                    Progress.CampaignOf(Setup.HeroKey).Duo = true;
                }
                Say($"캠페인 진행: {cv.Stage}/5 단계" + (cv.CampaignCompleted ? " — 캠페인 완료!" : ""));
                if (cv.CampaignCompleted)
                    Ui.Animate(AnimKind.BigBanner, null, "캠페인 완료!");

                if (cv.Reward != CampaignRewardKind.None && cv.RewardPool.Count > 0)
                {
                  // 캠페인 업그레이드는 플레이어마다 고르고 각자 기록에 남는다.
                  foreach (PlayerState rewardPlayer in Players.ToList())
                  {
                    string rewardKey = CampaignPlayerKey(rewardPlayer.Index);
                    CampaignPlayerRecord rewardRec = save.FindRecord(rewardKey);
                    var pool = cv.RewardPool
                        .Where(code => rewardRec == null || !rewardRec.Upgrades.Contains(code)).ToList();
                    if (pool.Count == 0) continue;
                    var p = new ChoicePrompt
                    {
                        Title = cv.Reward == CampaignRewardKind.Tech ? "캠페인 보상" : "캠페인 보상",
                        Message = cv.Reward == CampaignRewardKind.Tech
                            ? "기술 업그레이드 1장을 골라 덱에 넣습니다."
                            : "조건 업그레이드 1장을 골라 덱에 넣습니다.",
                        Cancelable = false,
                        AfterGame = true   // v3.5 — 승리 처리(Win) 뒤에 물어야 하는 보상 창
                    };
                    foreach (string code in pool)
                        p.Add(CardDatabase.Get(code).Ko, null, CardDatabase.Get(code).TypeName + " · 캠페인", true);
                    // 카드 그림이 보이는 선택 창을 위해 카드 코드를 함께 넘긴다.
                    for (int i = 0; i < p.Options.Count && i < pool.Count; i++)
                        p.Options[i].CardCode = pool[i];
                    p.PlayerIndex = rewardPlayer.Index;
                    p.PlayerLabel = rewardPlayer.Label;
                    int pick = Choose(p);
                    if (pick >= 0 && pick < pool.Count)
                    {
                        string code = pool[pick];
                        Progress.TakeCampaignUpgrade(Setup.HeroKey, code, rewardKey);
                        Say($"캠페인 보상: {Josa.Iga(rewardPlayer.Label)} {Josa.Eul(CardDatabase.Get(code).Ko)} 얻었습니다.");
                        Ui.Notify("캠페인 보상", Josa.Eul(CardDatabase.Get(code).Ko) + " 덱에 넣었습니다.", code);
                    }
                  }
                }
                // 3번(태스크마스터) 클리어 — 룰북 p.10: 구출한 플레이어마다
                // 자기 구출분 전부를 자기 덱에 넣는다(그룹 1명 선택이 아니다).
                if (cv.FirstClearOfStage && cv.Order == 3)
                {
                    foreach (PlayerState pl in Players.ToList())
                    {
                        var mine = RescuedAlliesByPlayer
                            .Where(kv => kv.Key == pl.Index).Select(kv => kv.Value)
                            .Distinct().ToList();
                        // 격파자 기록이 없는 구출분(조우 효과 격파 등)은 첫 플레이어 몫.
                        if (pl.Index == 0)
                            foreach (string code in RescuedAllies.Distinct())
                                if (!RescuedAlliesByPlayer.Any(kv => kv.Value == code) &&
                                    !mine.Contains(code))
                                    mine.Add(code);
                        foreach (string code in mine)
                        {
                            Progress.TakeCampaignAlly(Setup.HeroKey, code,
                                CampaignPlayerKey(pl.Index));
                            Say($"캠페인 보상: 구출한 {Josa.Eul(CardDatabase.Get(code).Ko)} {pl.Label}의 덱에 넣습니다.");
                            Ui.Notify("캠페인 보상", "구출한 " + Josa.Eul(CardDatabase.Get(code).Ko) + " 데려갑니다.", code);
                        }
                    }
                }
                foreach (string line in cv.Improved)
                {
                    string[] parts = line.Split(new[] { "->" }, StringSplitOptions.None);
                    if (parts.Length != 2) continue;
                    Say($"개량 업그레이드: {CardDatabase.Get(parts[0]).Ko} → {CardDatabase.Get(parts[1]).Ko}");
                }
                // v1.9.13 — 보상 선택까지 끝낸 '클리어 직후' 상태를 그 단계 스냅샷으로 남긴다.
                //   (나중에 다음 빌런에서 '초기화'하면 이 상태로 되돌아간다.)
                RsV311RedSkullExpertVictory(save);   // v3.11 — 교전 중이던 플레이어가 조우 카드 1장
                if (cv.FirstClearOfStage) Progress.CaptureCampaignSnapshot(Setup.HeroKey);
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); }
                    catch (Exception ex) { Say("캠페인 저장 실패: " + ex.Message); }
                }
            }
            catch (Exception ex)
            {
                Say("캠페인 기록 실패: " + ex.Message);
            }
        }

        // ══════════════════════════════════════════════════════════ 키워드

        /// <summary>이 공격에 관통이 붙는가(카드 인쇄 · 빌런 무기 장착 · 크로스본즈 ★).</summary>
        public bool AttackHasPiercing(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker.Def.Piercing && !IsTextBlanked(attacker)) return true;   // 구간21 근사 A2 — 본문 없는 하수인은 인쇄 관통 없음
            if (W72AttackPiercing(attacker)) return true;   // v3.16.1 애용 무기 · 램로드 ★부스트
            if (W93AttackPiercing(attacker)) return true;   // v3.16.14 — 최고 과학자·사이오닉 마체테
            if (W102AttackPiercing(attacker)) return true;   // Wave 10 — 베놈·초음속 펀치
            if (W103AttackPiercing(attacker)) return true;   // Wave 10 — 넵튠의 삼지창·베놈 블라스트
            if (W104AttackPiercing(attacker)) return true;   // Wave 10 — 태스크마스터의 검·초승달 다트·호크아이
            if (W106EnemyAttackPiercing(attacker)) return true;   // Wave 10 — 매료된 장교(59044)
            if (W111AttackPiercing(attacker)) return true;        // Wave 11 — 도난당한 사이(60035) 장착 적
            if (W112AttackPiercing(attacker)) return true;        // Wave 11 — 부하 빌런 관통
            if (W113AttackPiercing(attacker)) return true;        // Wave 11 구간 C — 아울·미스터 피시 관통
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "32028")) return true;   // v3.9 멈출 수 없는 힘
            if (W6AttackPiercing(attacker)) return true;   // 웨이브6 검수 B — 아다만티움 발톱(32067)·건틀릿 빔(32094)
            // 웨이브5 검수 A — 27059 면도날 발톱: 장착된 하수인의 공격은 관통.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "27059" && !IsTextBlanked(a))) return true;
            // 나이트크롤러 검수 — 아자젤의 검(48029): 장착된 적의 공격은 관통.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "48029" && !IsTextBlanked(a))) return true;
            // Wave 9 — 에너지 곤봉(51040): 장착된 적의 공격은 관통.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "51040" && !IsTextBlanked(a))) return true;
            // v3.15.12 — 에너지 창(22032): 장착된 가디언 동료의 공격은 관통.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "22032" && !IsTextBlanked(a))) return true;
            // v3.13 스위치블레이드(36033) · 아다만티움 개조(35036) — 장착된 공격은 관통.
            if (attacker.Attachments.Any(a => a.Def != null && (a.Def.Code == "36033" || a.Def.Code == "35036") && !IsTextBlanked(a))) return true;
            if (attacker.Def.Code == "50098" && !IsTextBlanked(attacker)) return true;   // v3.16.14 마체테 — 공격은 관통
            if (attacker.Def.Code == "04012" && !IsTextBlanked(attacker)) return true;   // 블랙 나이트 — 기본 공격 관통 (웨이브2 재검사 — 본문 무효 시 없음)
            if (attacker.Def.Code == "47002" && !IsTextBlanked(attacker)) return true;   // v3.16.11 — 울버린의 공격은 관통
            // v3.15.7 — 크로스파이어(04027) "크로스파이어의 공격은 관통을 얻습니다" · 하이드라 사냥꾼(04101)
            if ((attacker.Def.Code == "04027" || attacker.Def.Code == "04101") && !IsTextBlanked(attacker)) return true;
            // 39071 롱샷 — 공격은 관통을 얻는다(본문 무효면 없음).
            if (attacker.Def.Code == "39071" && !IsTextBlanked(attacker)) return true;
            // v3.15.12 — 프록시마(하수인 21126) · 로키(책략가 21164) · 리빙 레이저(23029): "그의 공격은 관통을 얻습니다".
            if ((attacker.Def.Code == "21126" || attacker.Def.Code == "21164" || attacker.Def.Code == "23029" || attacker.Def.Code == "32161") && !IsTextBlanked(attacker)) return true;   // 웨이브6 검수 C — 세냐카(32161) 공격 관통
            // 웨이브4 재검사 D — 스커지(21144)는 하수인이라 빌런 블록 안 판정에 닿지 못했다.
            if (attacker.Def.Code == "21144" && !IsTextBlanked(attacker)) return true;
            // 웨이브4 재검사 — 잔혹한 야망(22004): 네뷸라의 모든 공격이 관통을 얻는다(기본 공격만이 아님).
            if (NebulaRuthlessActive(attacker)) return true;
            // v3.15.12 — 자기 보존(22029): 가모라(동료·하수인·히어로)의 공격은 관통을 얻는다.
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "22029" && !IsTextBlanked(x)) &&
                (attacker.Def.Code == "22002" || attacker.Def.Code == "22028" || attacker.Def.Code == "18001a")) return true;
            // v3.15.10 — 캉 팩: 티라노사우루스 렉스(11032) · 터미네이트릭스(11043)
            //  "그의 공격은 관통을 얻습니다" — 문장형 키워드라 파서가 읽지 못해 코드 표에 넣는다.
            if ((attacker.Def.Code == "11032" || attacker.Def.Code == "11043") && !IsTextBlanked(attacker)) return true;   // 구간21 근사 A2
            // 웨이브5 재검사 C — 라이노(27128)·팔 대포(27147) 공격은 관통을 얻는다.
            if (attacker.Def.Code == "27128" && !IsTextBlanked(attacker)) return true;
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "27147" && !IsTextBlanked(a))) return true;
            if (V311AttachmentPiercing(attacker)) return true;   // v3.11 태스크마스터의 검(04102)
            // 웨이브2 재검사(퀵실버) — 레드 룸 훈련(타이니)·무력(14029) 관통은 기본 공격에만
            // 붙으므로 여기서 판정하면 공격 이벤트까지 관통이 됐다. 기본 공격 경로
            // (PlayerActions.HeroAttackTarget)가 piercingOverride로 넘긴다.
            if (attacker == Villain && V192KangPiercing()) return true;   // v1.9.2 스칼렛 센추리온
            // 웨이브4 재검사 — 직접 공격(21105)은 원거리만 주고 관통은 주지 않는다.
            if (attacker == Villain && Villain != null)
            {
                // 크로스본즈 — 무기 장착 카드가 있으면 그의 공격은 관통.
                if ((Villain.Def.Code == "04058" || Villain.Def.Code == "04059" || Villain.Def.Code == "04060") &&
                    Villain.Attachments.Any(a => HasTrait(a, "Weapon"))) return true;
                if (Villain.Attachments.Any(a => (a.Def.Code == "04148" || a.Def.Code == "04132") && !IsTextBlanked(a))) return true;
                // v2.7 — 광신(16110): 분노 카운터가 남아 있는 동안 압살·관통
                if (Villain.Attachments.Any(a => a.Def.Code == "16110" && a.Counters > 0 && !IsTextBlanked(a))) return true;
                // v3.0 — 헬라의 나이트소드(21146) · 프록시마의 창(21103) · 스커지
                if (Villain.Attachments.Any(a => (a.Def.Code == "21146" || a.Def.Code == "21103") && !IsTextBlanked(a))) return true;
                if (Villain.Def.Code == "21144" && !IsTextBlanked(Villain)) return true;   // 스커지
                // v3.15.11 — GMW ★부스트 16117 바둔 암살자 · 16132 크리 특공대원: 이번 활성화가 공격이라면 관통.
                if (GmwBoostAttackKeyword(attacker, "16117", "16132")) return true;
            }
            // 웨이브2 재검사 — 크로스파이어(04027) ★부스트: "If this card resolves during
            //  an attack, that attack gains piercing." 공격자가 빌런이 아니어도(악당 하수인
            //  활성화 등) 그 공격에 관통이 붙는다. 플레이어 공격으로 새지 않게 적 공격으로 한정한다.
            if ((attacker == Villain || Minions.Contains(attacker)) &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "04027")) return true;
            // 이빨과 손톱(27081) ★부스트: 이번 활성화가 공격이면 관통.
            if (attacker == Villain && LastBoostKind == BoostKind.Attack &&
                BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "27081")) return true;
            return false;
        }

        /// <summary>이 공격이 원거리인가(보복 무시).</summary>
        public bool AttackHasRanged(Card attacker)
        {
            if (attacker == null) return false;
            if (W63RangedOnce && attacker == Identity) return true;   // v3.12 옵틱 블래스트(바이저)
            if (attacker.Def.Ranged && !IsTextBlanked(attacker)) return true;   // 구간21 재검수
            if (attacker.Def.Code == "50099" && !IsTextBlanked(attacker)) return true;   // v3.16.14 라피도 — 공격은 원거리
            if (W93AttackRanged(attacker)) return true;   // v3.16.14 — 최고 과학자·사라 가르자·블래스터·환경
            if (W102AttackRanged(attacker)) return true;   // Wave 10 — 동력 건틀릿·팔라딘의 권총
            if (W103AttackRanged(attacker)) return true;   // Wave 10 — 베놈 블라스트
            if (W104AttackRanged(attacker)) return true;   // Wave 10 — 초승달 다트·호크아이
            if (W106EnemyAttackRanged(attacker)) return true;   // Wave 10 — 매료된 장교(59044)
            if (W112AttackRanged(attacker)) return true;        // Wave 11 — 부하 빌런 원거리
            if (W113AttackRanged(attacker)) return true;        // Wave 11 구간 C — 미스터 피시·선두 원거리
            if (W116EnemyAttackRanged(attacker)) return true;   // Wave 11 구간 F — 핸드 궁수(63033) 원거리
            if (attacker.Def.Code == "04020" && !IsTextBlanked(attacker)) return true;   // 워 머신 — 기본 공격 원거리 (웨이브2 재검사 — 본문 무효 시 없음)
            if (attacker.Def.Code == "04101" && !IsTextBlanked(attacker)) return true;   // 하이드라 사냥꾼 — 공격은 원거리
            if (attacker.Def.Code == "24026" && !IsTextBlanked(attacker)) return true;   // 재검사 — 크로스파이어 공격은 원거리를 얻는다(보복 없음)
            // v3.15.11 — 17013 욘두 · 20016 스타로드(동료): "[star] 공격은 원거리를 얻는다."
            if ((attacker.Def.Code == "17013" || attacker.Def.Code == "20016") && !IsTextBlanked(attacker)) return true;
            // v3.15.11 — GMW ★부스트 16117 바둔 암살자: 이번 활성화가 공격이라면 그 공격은 원거리.
            if (GmwBoostAttackKeyword(attacker, "16117")) return true;
            if (V311AttachmentRanged(attacker)) return true;   // v3.11 크로스파이어의 소총(04029)
            // v3.15.12 — 보조 무기(23035): 장착된 동료의 공격은 원거리.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "23035" && !IsTextBlanked(a))) return true;
            // 웨이브7 검수(40030) — 보조 무기(NeXt Evolution)도 장착된 동료 공격에 원거리를 준다.
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "40030" && !IsTextBlanked(a))) return true;
            if (attacker.Attachments.Any(a => a.Def.Code == "21105" && !IsTextBlanked(a))) return true;   // v3.0 직접 공격 — 원거리
            // v3.13.3 — 호크아이의 활(04002): "당신의 [[화살]] 공격은 원거리를 얻는다."
            //  활은 아이덴티티 장착이 아니라 플레이 영역에 놓이므로 Play 에서 확인한다.
            if (attacker == Identity && ResolvingEventCard != null && IsArrowCard(ResolvingEventCard.Def) &&
                Play.Any(c => c.Def != null && c.Def.Code == "04002" && !IsTextBlanked(c))) return true;
            if (W6AttackRanged(attacker)) return true;   // 웨이브6 검수 B — 건틀릿 빔(32094) 원거리
            // 웨이브7 검수 B — 애용 무기(40107) 원거리 · 립타이드 B면 원거리
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "40107")) return true;
            if (attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "40157" && !IsTextBlanked(a))) return true;   // 웨이브7 검수 C 던져진 물체 원거리
            if (W72KeywordAttacker == attacker && W72AttackRangedFlag) return true;
            if (attacker == Villain && Villain != null)
            {
                if (Villain.Attachments.Any(a => (a.Def.Code == "04149" || a.Def.Code == "04072" || a.Def.Code == "04132") && !IsTextBlanked(a))) return true;
            }
            return false;
        }

        /// <summary>
        /// 관통 — 피해를 주기 전에 대상의 강인함 상태 카드를 버린다.
        /// v3.9 — RRG: "discard **each** tough status card from the target" — 여러 장이면 전부 벗긴다.
        /// </summary>
        public void StripToughForPiercing(Card target, Card attacker)
        {
            if (target == null || !target.Tough) return;
            if (!AttackHasPiercing(attacker)) return;
            StripAllTough(target, "관통");
        }

        /// <summary>플레이어가 공격할 때 관통을 챙긴다 — 화살 공격 전에 쓴다.</summary>
        public void StripToughForPlayerAttack(Card target, bool piercing)
        {
            if (!piercing || target == null || !target.Tough) return;
            StripAllTough(target, "관통");
        }

        /// <summary>강인함 상태 카드를 모두 버린다(관통 · 32027 날뛰는 저거너트 등).</summary>
        public void StripAllTough(Card target, string reason)
        {
            if (target == null || !target.Tough) return;
            int n = 0;
            int guard = 0;
            while (target.Tough && guard++ < 20)
            {
                StripTough(target);
                n++;
            }
            if (n > 0)
            {
                Say($"{reason}: {target.Name}의 강인함 상태 카드 {n}장을 버립니다.");
                Ui.Animate(AnimKind.Flash, target.Uid, null);
            }
        }

        /// <summary>
        /// 스파이더우먼의 "초인적 민첩" — 성향 카드를 플레이하면 라운드 끝까지 +1/+1/+1.
        /// 성향마다 라운드 1회.
        /// </summary>
        public void Wave2OnAspectCardPlayed(Card card)
        {
            if (card == null || HeroDef == null || HeroDef.Code != "04031a") return;
            if (Form != Form.Hero || Identity == null) return;
            if (IsTextBlanked(Identity)) return;   // 구간6 재검수: 아이덴티티 본문 무효면 초인적 민첩 없음
            if (HeroTriggersBlocked) return;   // v3.5 27153
            Faction f = card.Def.Faction;
            if (f == Faction.Basic || f == Faction.Hero || f == Faction.Encounter || f == Faction.Campaign) return;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 성향마다 라운드 1회(scopeKey=성향).
            //   옛 Wave2AspectUsedThisRound 해시셋은 더 이상 읽지 않는다(필드·리셋은 VillainPhase.cs와 공유되어 있어 남김).
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("04031a", "superhuman-agility"), Identity, Active, f.ToString())) return;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("04031a", "superhuman-agility"), Identity, Active, f.ToString());
            Identity.TempAtk += 1;
            Identity.TempThw += 1;
            Identity.TempDef += 1;
            Say($"초인적 민첩: {FactionNameKo(f)} 카드 → 라운드 끝까지 저지 +1, 공격 +1, 방어 +1");
            Ui.Animate(AnimKind.Banner, null, "초인적 민첩!");
        }

        public static string FactionNameKo(Faction f)
        {
            switch (f)
            {
                case Faction.Justice: return "정의";
                case Faction.Leadership: return "지휘";
                case Faction.Aggression: return "공격";
                case Faction.Protection: return "보호";
                case Faction.Basic: return "공용";
                default: return "";
            }
        }

        /// <summary>화살 공격 — 활이 원거리를 부여해 보복을 무시한다.</summary>
        private void ArrowStrike(Card target, int amount, string source, bool piercing = false)
        {
            if (target == null) return;
            // v3.15.15 — RRG Piercing: 0피해 공격은 강인함을 벗기지 않는다.
            // v3.15.17 — DealDamage 내부 방지로 최종 피해가 0이 돼도 되돌린다(성장 카운터·방어구 흡수 등).
            int toughBefore = 0;
            if (piercing && amount > 0 && target.Tough)
            {
                toughBefore = SnapshotToughCards(target);
                StripToughForPlayerAttack(target, true);
            }
            Ui.Animate(AnimKind.HeroStrike, target.Uid, amount.ToString());
            Ui.Pause(240);
            int dealt = DealDamage(target, amount, false, source, amount >= 5);
            if (piercing && toughBefore > 0 && dealt <= 0) RestoreToughCards(target, toughBefore);
        }

        /// <summary>조우 카드의 선동 X — 공개될 때 메인 음모에 위협 X.</summary>
        public void ApplyIncite(Card c)
        {
            if (c == null) return;
            int incite = c.Def.Incite + W66InciteBonus(c) + W72InciteBonus(c) + W92InciteBonus(c);   // v3.15 M은 모조(범죄) · 웨이브7 검수 B 사이토락의 화신 전문가 선동 1 · v3.16.14 증거 인멸/대사관 순찰대
            if (incite <= 0) return;
            Say($"{c.Name} — 선동 {incite}: 메인 음모에 위협 {incite}");
            PlaceThreat(MainScheme, incite, c.Name + " (선동)");
        }

        /// <summary>환경 카드의 특성을 업소빙 맨이 얻는다(원작 ★).</summary>
        public void RefreshEnvironmentTraits()
        {
            if (Villain == null) return;
            if (Villain.Def.Code != "04076" && Villain.Def.Code != "04077" && Villain.Def.Code != "04078") return;
            var own = Villain.GrantedTraits.Where(t => !IsEnvironmentTrait(t)).ToList();
            Villain.GrantedTraits.Clear();
            foreach (string t in own) Villain.GrantedTraits.Add(t);
            // 2026-12-24 전수조사 구간6: 환경은 조종자가 없는 플레이 중 조우 카드라 2인에서도 전 영역에서 본다.
            // 구간6 재검수: 빌런 본문이 무효면 환경 특성 획득 능력도 없다.
            if (!IsTextBlanked(Villain))
            foreach (Card env in AllPlay.Where(x => x.Def.Kind == CardType.Environment))
                foreach (string t in TraitList(env.Def.Traits))
                    if (!Villain.GrantedTraits.Contains(t)) Villain.GrantedTraits.Add(t);
            string names = string.Join(", ", Villain.GrantedTraits.Select(TraitNameKo));
            if (!string.IsNullOrEmpty(names)) Say($"업소빙 맨: 환경의 특성을 얻습니다 — {names}");
            if (SideSchemes.Any(x => x.Def.Code == "04092" && !IsTextBlanked(x)))   // 구간6 재검수: 본문 무효면 4특성 부여 없음
            {
                foreach (string t in new[] { "Ice", "Metal", "Stone", "Wood" })
                    if (!Villain.GrantedTraits.Contains(t)) Villain.GrantedTraits.Add(t);
            }
        }

        private static bool IsEnvironmentTrait(string t)
        {
            return t == "Ice" || t == "Metal" || t == "Stone" || t == "Wood";
        }

        // ══════════════════════════════════════════════════════════ 빌런·시나리오

        /// <summary>크로스본즈 — 실험용 무기 덱(4장)을 따로 만들어 둔다.</summary>
        private readonly List<Card> _experimentalWeapons = new List<Card>();

        /// <summary>레드 스컬 — 부가 음모 덱.</summary>
        private readonly List<Card> _sideSchemeDeck = new List<Card>();
        private readonly List<Card> _sideSchemeDiscard = new List<Card>();

        // v3.15.17 — Wave2GoliathUsed 제거: 04013 한도는 공용 게이트(LimitUsage)로 이관했다.
        /// <summary>v3.15.7 — 하이드라 제트 병사(04146) ★부스트: 다음 빌런 공격에 부스트 카드를 주지 않는다.</summary>
        public bool Wave2SkipBoostForAttack;

        /// <summary>정리 2단계 묶음3 B13 — 다음 카드 효과 암약 활성화에 부스트 카드를 주지 않는다
        /// (번개 같은 정의 56089·57020·거리의 디펜더스 56187·56192의 일상 형태).
        /// VillainSchemingCore 진입에서 소비해 취소돼도 다음 암약으로 새지 않는다.</summary>
        public bool SkipBoostForScheme;

        /// <summary>v3.15.7 — 하이드라 제트 병사(04146): 부스트 카드 정리 뒤에 빌런 공격을 실행하기 위한 횟수.
        /// 웨이브2 확인 필요 18 — 부스트로 2장이 나오면 각각 추가 공격 1회씩이라 bool이 아니라 횟수로 센다.</summary>
        public int Wave2PendingJetAttacks;

        public int ExperimentalWeaponCount => _experimentalWeapons.Count;
        public int SideSchemeDeckCount => _sideSchemeDeck.Count;

        /// <summary>시나리오별 준비 — NewGame 의 RunScenarioSetup 안에서 부른다.</summary>
        private void RunWave2Setup()
        {
            if (Scenario == null) return;
            switch (Scenario.Setup)
            {
                case "crossbones":
                    SetupCrossbones();
                    break;
                case "absorbing_man":
                    SetupAbsorbingMan();
                    break;
                case "taskmaster":
                    SetupTaskmaster();
                    break;
                case "zola":
                    SetupZola();
                    break;
                case "red_skull":
                    SetupRedSkull();
                    break;
            }
        }

        private void SetupCrossbones()
        {
            _experimentalWeapons.Clear();
            foreach (string code in new[] { "04072", "04073", "04074", "04075" })
            {
                // 실험용 무기 카드는 따로 만든 덱에서만 쓴다(조우 덱과 중복되지 않게 조우 덱에서 뺀다).
                Card c = TakeFromEncounter(code) ?? NewCard(code);
                if (c == null) continue;
                c.Zone = Zone.SetAside;
                _experimentalWeapons.Add(c);
            }
            Shuffle(_experimentalWeapons);
            Say($"실험용 무기 덱을 만듭니다 ({_experimentalWeapons.Count}장).");
            // v3.15.7 — 1B '공개될 때: 실험용 무기 덱 맨 위 카드를 공개합니다.'
            //   (전에는 게임 시작 셋업이 메인 음모의 '공개될 때'를 거치지 않아 크로스본즈가 무기 없이 시작했다.)
            if (MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "04061")
                Wave2OnMainSchemeRevealed(MainScheme);
        }

        /// <summary>실험용 무기 덱 맨 위 카드를 빌런에게 장착한다.</summary>
        public Card RevealExperimentalWeapon(string reason)
        {
            if (_experimentalWeapons.Count == 0)
            {
                Say($"{reason}: 실험용 무기 덱이 비어 있습니다.");
                return null;
            }
            Card top = _experimentalWeapons[0];
            _experimentalWeapons.RemoveAt(0);
            if (top.Def != null && !V311ExperimentsEntered.Contains(top.Def.Code)) V311ExperimentsEntered.Add(top.Def.Code);
            Say($"{reason}: 실험용 무기 '{top.Name}' 공개!");
            Ui.Sound(SoundKind.Reveal);
            AttachToVillain(top);
            return top;
        }

        private void SetupAbsorbingMan()
        {
            // 셋업: 환경 카드가 버려질 때까지 조우 덱에서 버리고, 그 카드를 플레이에 놓는다.
            Say("아무도 지나갈 수 없다 (1A) 셋업: 환경 카드가 나올 때까지 조우 덱에서 버립니다.");
            int guard = 0;
            Card env = null;
            while (guard++ < 60 && EncounterDeck.Count > 0)
            {
                Card c = TopEncounter();
                if (c == null) break;
                if (c.Def.Kind == CardType.Environment) { env = c; break; }
                ToEncounterDiscard(c);
                Say($"조우 덱에서 {Josa.Eul(c.Name)} 버립니다.");
            }
            if (env != null)
            {
                env.Zone = Zone.Play;
                Play.Add(env);
                Say($"환경 카드 {Josa.QEul(env.Name)} 플레이에 놓습니다.");
                Ui.Animate(AnimKind.Banner, null, env.Name + "!");
            }
            Shuffle(EncounterDiscard);
            foreach (Card c in EncounterDiscard) c.Zone = Zone.EncounterDeck;
            EncounterDeck.AddRange(EncounterDiscard);
            EncounterDiscard.Clear();
            Shuffle(EncounterDeck);
            RefreshEnvironmentTraits();
        }

        private void SetupTaskmaster()
        {
            // 셋업: 포로 동료 4명을 빼두고, '하이드라 순찰'을 찾아 공개한다.
            foreach (string code in new[] { "04097", "04098", "04099", "04100" })
            {
                Card c = TakeFromEncounter(code);
                if (c != null) { c.Zone = Zone.SetAside; SetAside.Add(c); }
            }
            Shuffle(SetAside);
            Say("태스크마스터 (1A) 셋업: 포로 동료 4명을 플레이 밖에 빼둡니다.");
            Card patrol = TakeFromEncounter("04154");
            if (patrol != null) PutSideScheme(patrol, "하이드라 순찰 (셋업)", false);   // v3.15.8 — 셋업: 놓기
        }

        private void SetupZola()
        {
            Card prison = TakeFromEncounter("04122");
            // 웨이브2 재검사 — 셋업 원문이 "search ... for Hydra Prison and reveal it"이라
            // 공개 배치다. false(놓기)면 '공개될 때'(영웅 전용 동료를 아래에)가 실행되지 않았다.
            if (prison != null) PutSideScheme(prison, "졸라 박사의 섬 (1A)", true);
            // v2.0 Phase 2 — 원작 셋업: 각 플레이어가 '궁극의 생체종' 1장과 교전한 채로 시작한다.
            int n = PlayerCount > 1 ? PlayerCount : 1;
            for (int i = 0; i < n; i++)
            {
                PlayerState p = Players[Math.Min(i, Players.Count - 1)];
                using (As(p))
                {
                    Card servant = TakeFromEncounter("04114");
                    if (servant != null) PutMinion(servant, false);   // v3.15.8 — 셋업: 놓기
                }
            }
        }

        private void SetupRedSkull()
        {
            // 셋업: '레드 하우스'를 플레이에 놓고, 나머지 부가 음모를 별도 부가 음모 덱으로 만든다.
            Card house = TakeFromEncounter("04139");
            if (house != null) PutSideScheme(house, "레드 스컬의 부상 (1A)", false);   // v3.15.8 — 셋업: 놓기
            _sideSchemeDeck.Clear();
            _sideSchemeDiscard.Clear();
            foreach (Card c in EncounterDeck.Where(x => x.Def.Kind == CardType.SideScheme).ToList())
            {
                EncounterDeck.Remove(c);
                c.Zone = Zone.SetAside;
                _sideSchemeDeck.Add(c);
            }
            Shuffle(_sideSchemeDeck);
            Say($"부가 음모 덱을 만듭니다 ({_sideSchemeDeck.Count}장).");
            // '잠자는 자'는 빼둔다.
            Card sleeper = TakeFromEncounter("04130");
            if (sleeper != null) { sleeper.Zone = Zone.SetAside; SetAside.Add(sleeper); }
        }

        /// <summary>부가 음모 덱 맨 위를 공개해 플레이에 놓는다(레드 스컬 ★).</summary>
        public Card RevealSideSchemeFromDeck(string reason)
        {
            if (_sideSchemeDeck.Count == 0)
            {
                if (_sideSchemeDiscard.Count == 0) { Say($"{reason}: 부가 음모 덱이 비어 있습니다."); return null; }
                _sideSchemeDeck.AddRange(_sideSchemeDiscard);
                _sideSchemeDiscard.Clear();
                Shuffle(_sideSchemeDeck);
                Say("부가 음모 덱을 다시 섞습니다.");
            }
            Card top = _sideSchemeDeck[0];
            _sideSchemeDeck.RemoveAt(0);
            Say($"{reason}: 부가 음모 '{top.Name}' 공개!");
            // PutSideScheme 이 위협을 채운다(이미 EncounterDeck 밖).
            PutSideScheme(top, reason);
            return top;
        }

        /// <summary>격파된 부가 음모를 부가 음모 버린 더미로.</summary>
        private void ToSideSchemeDiscard(Card c)
        {
            if (c == null) return;
            // 봇 전 조합(2026-12-26) — 같은 음모가 두 번 들어가 복제되던 것 방지.
            // Zone도 함께 바꿔야 격파 재진입 가드(Zone=Play 검사)가 동작한다.
            if (!_sideSchemeDiscard.Contains(c)) _sideSchemeDiscard.Add(c);
            c.Zone = Zone.EncounterDiscard;
        }

        /// <summary>v3.15.7 — 부가 음모 버린 더미에서 뺀다(깨어난 잠자는 자 04140 — 게임에서 제거).</summary>
        private void ToSideSchemeDiscardRemove(Card c)
        {
            if (c == null) return;
            _sideSchemeDiscard.Remove(c);
        }

        /// <summary>레드 스컬 (I/II/III) — 부가 음모 1개당 공격 +1.</summary>
        public int Wave2VillainAtkBonus()
        {
            if (Villain == null) return 0;
            if (Villain.Def.Code == "04125" || Villain.Def.Code == "04126" || Villain.Def.Code == "04127")
                return VisibleSideSchemes().Count; // 구간11 재검수 B: 3B 제외
            return 0;
        }

        /// <summary>빌런 페이즈 1단계 직후의 시나리오별 강제 반응.</summary>
        public void Wave2AfterVillainPhaseStepOne()
        {
            if (GameEnded || Scenario == null) return;
            switch (Scenario.Setup)
            {
                case "absorbing_man":
                    if (MainScheme != null)
                    {
                        MainScheme.Counters++;
                        Say($"아무도 지나갈 수 없다 (1B): 지연 카운터 +1 (총 {MainScheme.Counters})");
                        Ui.Animate(AnimKind.Flash, MainScheme.Uid, null);
                    }
                    break;
                case "zola":
                    if (PlayerCount > 1) break;   // v2.0 Phase 3 — 2인은 각자의 선택을 DuoVillainPhaseStepOne 이 처리한다
                    if (MainScheme != null)
                    {
                        MainScheme.Counters++;
                        Say($"{(MainScheme.Name)}: 실험 카운터 +1 (총 {MainScheme.Counters})");
                        Ui.Animate(AnimKind.Flash, MainScheme.Uid, null);
                        if (MainScheme.Counters >= 3)
                        {
                            Card minion = null;
                            int guard = 0;
                            while (guard++ < 60 && EncounterDeck.Count > 0)
                            {
                                Card c = TopEncounter();
                                if (c == null) break;
                                if (c.Def.Kind == CardType.Minion) { minion = c; break; }
                                ToEncounterDiscard(c);
                            }
                            // 결정 10 — 하수인을 놓을 때만 실험 카운터 3개를 제거한다.
                            //   못 찾으면 놓지 않고 마무리하며 카운터는 남는다.
                            if (minion != null) { MainScheme.Counters -= 3; PutMinion(minion, false); }   // v3.15.8 — put that minion into play
                            else { Say($"{MainScheme.Name}: 하수인을 찾지 못해 플레이에 놓지 않습니다. (실험 카운터 유지)"); ResetEncounterDeckIfEmpty(); }
                        }
                    }
                    break;
                case "red_skull":
                    RevealSideSchemeFromDeck(MainScheme != null ? MainScheme.Def.Ko : "레드 스컬");
                    break;
                case "taskmaster":
                    if (PlayerCount > 1) break;   // v2.0 Phase 3 — 2인은 히어로 형태인 각 플레이어를 DuoVillainPhaseStepOne 이 처리한다
                    if (Form == Form.Hero && MainScheme != null)
                    {
                        var p = new ChoicePrompt
                        {
                            Title = MainScheme.Def.Ko,
                            Message = "강제 반응: 이곳에 위협 1을 놓거나 피해 1점을 받습니다.",
                            PreviewCode = MainScheme.Def.Code,
                            Cancelable = false
                        };
                        p.Add("위협 1을 놓는다");
                        p.Add("피해 1점을 받는다");
                        if (Choose(p) == 0) PlaceThreat(MainScheme, 1, MainScheme.Def.Ko);
                        else HitIdentity(1, MainScheme.Def.Ko);
                    }
                    break;
            }
        }

        /// <summary>빌런이 활성화한 뒤의 시나리오 강제 반응(업소빙 맨 III · 환경).</summary>
        public void Wave2AfterVillainActivation()
        {
            if (GameEnded || Villain == null) return;
            if (Villain.Def.Code == "04078")
            {
                var traits = GetTraits(Villain);
                bool delay = traits.Contains("Ice") || traits.Contains("Stone");
                bool indirect = traits.Contains("Metal") || traits.Contains("Wood");
                if (delay) PlaceThreat(MainScheme, 1, "업소빙 맨 (III)");
                if (indirect && !GameEnded) AssignDamage(1, "업소빙 맨 (III)");
            }
        }

        /// <summary>
        /// 빌런 단계에서 방어되지 않은 공격을 받은 뒤 — 환경 카드의 강제 반응(업소빙 맨).
        /// v2.4 — 카드별 본문은 핸들러(`Cards/Handlers/Wave2VillainHandlers.cs`, EnvironmentResponse)로 옮겼다.
        /// </summary>
        public void Wave2AfterUndefendedAttack()
        {
            if (GameEnded || Scenario == null || Scenario.Setup != "absorbing_man") return;
            Card env = AllPlay.FirstOrDefault(c => c.Def.Kind == CardType.Environment); // 구간6: 2인 전체 영역 조회
            if (env == null || IsTextBlanked(env)) return;   // 구간6 재검수: 환경 본문 무효면 강제 반응 없음
            Cards.CardSystem.TryEnvironmentResponse(this, env);
        }

        /// <summary>
        /// 빌런의 '공개될 때' — 빌런 단계 효과.
        /// v2.4 — 카드별 본문은 핸들러(VillainReveal)로 옮겼다. 이 메서드는 예전 호출부·테스트를 위한 진입점이다.
        /// </summary>
        public void Wave2OnVillainRevealed(Card villain)
        {
            if (villain == null) return;
            Cards.CardSystem.TryVillainReveal(this, villain);
        }

        /// <summary>하수인 공격력 보정 — 궁극의 생체종은 장착 1장당 +1.</summary>
        public int Wave2MinionAtkBonus(Card m)
        {
            if (m == null) return 0;
            if (m.Def.Code == "04114") return m.Attachments.Count;
            return 0;
        }

        /// <summary>
        /// 환경 카드를 플레이에 놓는다(업소빙 맨). 다른 환경 카드는 버린다(강제 난입).
        /// v3.15.11 — "다른 환경을 버린다"는 모조매니아(배경 교체) 전용 규칙이다. GMW(박물관 탈출의
        ///  도서관 미궁 → 박물관 함선)에서는 무법 함선(16143)이 나와도 기존 환경을 밀어내지 않는다.
        /// </summary>
        public void PutEnvironment(Card c, bool suppressWhenRevealed = false) // 구간25 A4
        {
            if (c == null) return;
            if (_revealRepeat) { RefreshEnvironmentTraits(); return; }
            // v3.15.12 — C4: MTS 에보니 모의 [[주문]] 환경은 서로를 밀어내지 않는다(여러 장이 함께 쌓인다).
            bool spellEnv = c.Def != null && c.Def.Kind == CardType.Environment && HasTrait(c, "Spell");
            // 24060~24063 약탈의 거리 [[배경]] 환경은 다른 [[배경]] 환경만 버린다.
            // (영속인 24049 강적 같은 다른 환경까지 밀어내면 안 되고, 다른 플레이어
            //  영역에 놓인 배경도 함께 버려야 배경이 둘 남지 않는다.)
            bool settingEnv = c.Def != null && c.Def.Kind == CardType.Environment && HasTrait(c, "Setting");
            if (suppressWhenRevealed) { /* 구간25 A4 — 다른 환경 버리기(공개될 때)를 하지 않는다 */ }
            else if (settingEnv)
            {
                // 구간11 재검수 C — 다른 시간대 환경은 밀어내지 않는다.
                foreach (Card other in AllPlay.Where(x => x != c && x.Def != null && KangCardInActiveZone(x) &&
                             x.Def.Kind == CardType.Environment && HasTrait(x, "Setting")).ToList())
                {
                    foreach (PlayerState p in Players) p.Play.Remove(other);
                    other.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(other);
                    Say($"환경 카드 {Josa.QEul(other.Name)} 버립니다.");
                    // 구간23 재검수 — 밀려난 환경이 견고함 원천(24063 등)이면
                    // 대기 중 기절·혼란 카드를 견고함으로 바꿔 준다.
                    if (other.Def.Code == "24063" || other.Def.Code == "24049" || other.Def.Code == "24049a" || other.Def.Code == "24049b")
                        MtsSyncSteadyAfterLoss();
                }
            }
            else if (!IsGmw && !spellEnv && !(Scenario != null && Scenario.Setup == "absorbing_man"
                     && MainScheme != null && MainScheme.Def.Code == "04079" && IsTextBlanked(MainScheme)))
            {   // 구간6 재검수: 아무도 지나갈 수 없다(04079) 본문 무효면 다른 환경 버리기 강제 난입 없음
                foreach (Card other in AllPlay.Where(x => x != c && KangCardInActiveZone(x) && x.Def.Kind == CardType.Environment && !x.Def.Permanent && !W93IsProtectedEnv(x) && !W113IsProtectedEnv(x) && !HasTrait(x, "Board Member") && x != TdTower).ToList())   // v3.16.14 — 구금실·어댑토이드 환경·지원대·이사 환경은 밀려나지 않는다 · Wave 11 구간 C 캠페인/재난/데일리 뷰글/대중의 지지 보호 · 구간6: 2인 전체 영역에서 버린다 · 타워 디펜스 어벤져스 타워(TdTower)는 시나리오 패배 조건 환경이라 다른 환경(네메시스 등)이 들어와도 밀려나지 않는다(밀려나면 TdTower 추적만 남아 뒤집힐 때 버린 더미+게임제외 중복)
                {
                    foreach (PlayerState p in Players) p.Play.Remove(other);
                    other.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(other);
                    Say($"환경 카드 {Josa.QEul(other.Name)} 버립니다.");
                    // 구간23 재검수 — 밀려난 환경이 견고함 원천(24063 등)이면
                    // 대기 중 기절·혼란 카드를 견고함으로 바꿔 준다.
                    if (other.Def.Code == "24063" || other.Def.Code == "24049" || other.Def.Code == "24049a" || other.Def.Code == "24049b")
                        MtsSyncSteadyAfterLoss();
                }
            }
            c.Zone = Zone.Play;
            InitEntryCounters(c);   // v1.9.13 — 환경 카드도 인쇄된 기본 카운터로 시작한다
            KangTagCardZone(c);   // 구간11 재검수 C — 진입 시간대 기록
            Play.Add(c);
            Say($"환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
            Ui.Animate(AnimKind.Banner, null, c.Name + "!");
            Ui.Sound(SoundKind.Bad);
            RefreshEnvironmentTraits();
        }

        /// <summary>
        /// 2B/3B 등 메인 음모가 바뀔 때의 '공개될 때'.
        /// v2.4 — 시나리오·카드별 본문은 핸들러(MainSchemeReveal)로 옮겼다.
        /// </summary>
        public void Wave2OnMainSchemeRevealed(Card scheme)
        {
            if (scheme == null || Scenario == null) return;
            Cards.CardSystem.TryMainSchemeReveal(this, scheme);
        }

        /// <summary>시나리오 5번(레드 스컬) 셋업 — 기록한 지연 카운터만큼 위협을 놓는다.</summary>
        public void Wave2PlaceRecordedDelayThreat()
        {
            if (Scenario == null || Scenario.Setup != "red_skull") return;
            CampaignSave save = CampaignSlot;
            int n = save != null ? save.DelayCounters : 0;
            if (n <= 0) return;
            // 시나리오 구성 전수조사 구간3 — 룰북 p.15: 전문가 캠페인은 X[per_hero].
            if (IsExpertCampaignMode) n *= PlayerCount;
            Say($"캠페인 기록: 지연 카운터 {save.DelayCounters}개 → 메인 음모에 위협 {n}");
            PlaceThreat(MainScheme, n, "캠페인 기록");
        }

        // ══════════════════════════════════════════════════════════ 영웅 · 성향 카드

        /// <summary>호크아이의 활이 플레이 영역에 있는가.</summary>
        public bool HawkeyeBowInPlay => Play.Any(c => c.Def.Code == "04002");

        /// <summary>화살 이벤트인가.</summary>
        public static bool IsArrowCard(CardDef d)
        {
            return d != null && (TraitsContain(d.Traits, "Arrow") ||
                   d.Code == "04005" || d.Code == "04006" || d.Code == "04007" ||
                   d.Code == "04008" || d.Code == "04009");
        }

        /// <summary>화살을 쏘기 전에 활을 소진한다(활이 없으면 그냥 진행).</summary>
        internal Card HawkeyeBowCard => Play.FirstOrDefault(c => c.Def.Code == "04002");

        public bool ConsumeHawkeyeBow(string arrow)
        {
            Card bow = HawkeyeBowCard;
            if (bow == null)
            {
                Say($"{arrow}: 호크아이의 활이 없습니다.");
                return false;
            }
            if (bow.Exhausted)
            {
                Say($"{arrow}: 호크아이의 활이 이미 소진되었습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            bow.Exhausted = true;
            return true;
        }

        /// <summary>화살 이벤트를 [[화살]] 특성에 맞게 공격/저지로 나눠 처리한다.</summary>
        public bool ResolveWave2Event(Card card, PaymentResult pay)
        {
            if (card == null) return false;
            return Cards.CardSystem.TryResolveEvent(this, card, pay, "wave2");
        }

        /// <summary>부가 음모 격파를 바깥에서 부를 수 있게 공개 래퍼(케이블 화살 등).</summary>
        public void CompleteSideSchemePublic(Card scheme,
            ThreatRemovalSource via = ThreatRemovalSource.Encounter)
        {
            if (scheme == null || !SideSchemes.Contains(scheme)) return;
            scheme.Threat = Math.Max(scheme.Threat, 0);
            // 웨이브7 확인 필요 4 — 호출부는 조우 카드 공개 시 위협 0 격파라 케이블 본인 격파가 아니다.
            RemoveThreat(scheme, scheme.Threat, "격파", via);
            if (SideSchemes.Contains(scheme))
            {
                // 위협이 0인데 격파 처리되지 않는 경우(기본 위협 0) 직접 격파한다.
                SideSchemes.Remove(scheme);
                ToEncounterDiscard(scheme);
                // 구간26 검수 A2 — 종탑을 지켜라(27079) 이탈 시 종탑 상시 뒤집힘 재검사
                if (scheme.Def != null && scheme.Def.Code == "27079") SmBellTowerConstantFlip();
            }
        }

        // ══════════════════════════════════════════════════════════ v3.15.7 — ★부스트 배선 · 검색

        /// <summary>
        /// v3.15.7 — 조우 덱과 조우 버린 더미에서 조건에 맞는 카드 1장을 찾아 고른다(검색).
        /// 꺼내기만 한다 — 섞기·공개는 호출부가 한다. 없으면 null.
        /// v3.15.17 — RRG v1.8 p.39 SEARCH: 덱의 일부라도 탐색하면 그 덱 전체를 섞는다.
        ///   찾지 못했거나 고르기를 취소해도 조우 덱은 탐색했으므로, 모든 반환 경로에서 조우 덱을
        ///   섞는다(버린 더미는 덱이 아니라 섞지 않는다). 찾은 카드를 꺼낸 뒤에 섞는다.
        /// </summary>
        public Card Wave2SearchEncounter(string title, Func<CardDef, bool> match)
        {
            var cands = EncounterDeck.Concat(EncounterDiscard)
                .Where(c => c != null && c.Def != null && match(c.Def)).ToList();
            if (cands.Count == 0) { Shuffle(EncounterDeck); return null; }
            Card pick = cands.Count == 1 ? cands[0] : PickSearchCandidate(title, cands);   // 강제 탐색 — 취소 불가(2026-12-24)
            if (pick == null) { Shuffle(EncounterDeck); return null; }
            EncounterDeck.Remove(pick);
            EncounterDiscard.Remove(pick);
            Shuffle(EncounterDeck);
            return pick;
        }

        /// <summary>
        /// v3.15.7 — 레드 스컬의 부상(04) ★부스트 효과 디스패처.
        /// 부스트 창에는 문구가 보이는데 해결되지 않던 21장을 카드 등록 시스템(`CardTrigger.Boost`)으로 배선한다.
        /// </summary>
        public bool ResolveWave2Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            return Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "wave2");
        }

        /// <summary>
        /// v3.15.7 — 04074 동력 건틀릿: 장착된 빌런이 공격해 당신에게 피해를 준 뒤, 손에서 카드 1장을 버린다.
        /// dealt는 공격 피해로 아이덴티티가 피해를 받았는가 — 크로스본즈의 기관총(04064)
        ///   강제 난입의 간접 피해는 공격 피해가 아니므로 호출처에서 제외해 넘긴다.
        /// </summary>
        public void Wave2AfterVillainAttack(bool dealt)
        {
            if (GameEnded || !dealt || Villain == null) return;
            Card gauntlet = Villain.Attachments.FirstOrDefault(a => a != null && a.Def != null && a.Def.Code == "04074");
            if (gauntlet == null || IsTextBlanked(gauntlet)) return;
            if (Hand.Count == 0) { Say("동력 건틀릿: 손에 버릴 카드가 없습니다."); return; }
            // 웨이브2 재검사 — 원문 "discard 1 card from your hand"는 플레이어가 고른다
            //  (무작위 아님). 전에는 무작위로 버렸다.
            Card lost = Hand.Count == 1 ? Hand[0]
                : PickCharacter("동력 건틀릿 — 버릴 카드", Hand.ToList(), true);
            if (lost == null) lost = Hand[0];
            DiscardFromHand(lost, "동력 건틀릿");
            Say($"동력 건틀릿: 장착된 빌런이 피해를 주었으니 손에서 {Josa.QEul(lost.Name)} 버립니다.");
        }
    }
}
