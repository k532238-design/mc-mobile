using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.11 — 원작 룰북 전수 보완 패치(3/3): 캠페인 셋업·승리 지시(레드 스컬 · 갤럭시 · 매드 타이탄 · 사악한 동기).
    /// </summary>
    public sealed partial class Game
    {
        // 셋업 회복 비용(유닛·의무)은 승리 기록 때 캠페인 세이브에 반영한다.
        // 셋업에서 바로 차감/기록하면 치료하고 판을 껐다가 같은 시나리오를 다시
        // 켰을 때 비용만 사라져 치료 선택지가 안 뜨거나(GMW 유닛 0) 의무가
        // 한 장 더 쌓인다(레드 스컬). 버린 판·패배한 판은 비용을 내지 않고
        // 같은 시나리오 재시작에서 치료 선택을 다시 받는다.
        private readonly List<string> _pendingGmwHealUnits = new List<string>();
        private readonly Dictionary<string, string> _pendingRsHealObligations =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>GMW 셋업 회복 유닛 차감을 승리 기록에 반영한다.</summary>
        public void CommitPendingGmwHealUnits(GmwCampaign save)
        {
            if (save == null || _pendingGmwHealUnits.Count == 0) return;
            foreach (string playerKey in _pendingGmwHealUnits.Distinct())
            {
                GmwPlayerRecord rec = save.RecordFor(playerKey);
                rec.Units = Math.Max(0, rec.Units - 1);
            }
            _pendingGmwHealUnits.Clear();
            if (Setup != null) save.SyncLegacy(Setup.HeroKey);
        }

        /// <summary>레드 스컬 셋업 회복 의무 기록을 승리 기록에 반영한다.</summary>
        public void CommitPendingRsHealObligations(CampaignSave save)
        {
            if (save == null || _pendingRsHealObligations.Count == 0) return;
            foreach (KeyValuePair<string, string> kv in _pendingRsHealObligations)
            {
                CampaignPlayerRecord rec = save.RecordFor(kv.Key);
                if (!rec.Obligations.Contains(kv.Value)) rec.Obligations.Add(kv.Value);
            }
            _pendingRsHealObligations.Clear();
            if (Setup != null) save.SyncLegacy(Setup.HeroKey);
        }

        private Card V311PickPrompt(string title, string message, List<Card> cards)
        {
            if (cards == null || cards.Count == 0) return null;
            var p = new ChoicePrompt
            {
                Title = title, Message = message, CancelLabel = "넘어간다", AfterGame = true
            };
            foreach (Card c in cards) p.Add(c.Name, c);
            int i = Choose(p);
            return i >= 0 && i < cards.Count ? cards[i] : null;
        }

        // ══════════════════════════════════════════════════════════════════
        //  갤럭시의 최악의 수배자 — 익스퍼트 셋업·승리 지시
        // ══════════════════════════════════════════════════════════════════

        /// <summary>익스퍼트 셋업: 유닛 1개를 써서 인쇄 체력까지 회복(각 플레이어 선택).</summary>
        public void GmwV311OfferExpertHeal(GmwCampaign save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                // 유닛은 플레이어마다 따로 보유하므로 자기 유닛으로만 회복한다.
                GmwPlayerRecord rec = save.RecordFor(CampaignPlayerKey(p.Index));
                if (rec.Units <= 0) continue;
                if (p.Identity.Damage <= 0) continue;
                var pr = new ChoicePrompt
                {
                    Title = "체력 회복 선택",
                    // 보유 유닛을 마켓과 같은 '유닛 비용: X' 표기로 보여 준다.
                    // 엔진 선택창이라 PC·모바일 양쪽에 같은 문구가 뜬다.
                    Message = V3153CarryMessage(p,
                        $"유닛 비용: {rec.Units}\n유닛 1개를 써서 인쇄 체력까지 회복할 수 있습니다."),
                    CancelLabel = "남은 체력으로 계속한다",
                    AfterGame = true
                };
                pr.Add("유닛 1개 써서 회복한다");
                if (Choose(pr) != 0) continue;
                // 유닛 차감은 승리 기록 때 반영한다(판을 끄고 같은 시나리오를
                // 다시 켜면 치료 선택지가 다시 떠야 한다).
                string playerKey = CampaignPlayerKey(p.Index);
                if (!_pendingGmwHealUnits.Contains(playerKey)) _pendingGmwHealUnits.Add(playerKey);
                using (As(p)) V311HealToFull(p, "익스퍼트 캠페인");
            }
        }

        /// <summary>익스퍼트 승리 지시 — GMW 5종 모두 룰북 Setup 항목이라
        /// GmwExpertCampaignSetupSteps(캠페인 셋업)로 옮겼다(구간4 네뷸라·로난,
        /// 구간2·3 검수 드랭·콜렉터 1·콜렉터 2). 승리 뒤에 실행하면 효과가 사라진다.</summary>
        public void GmwV311ExpertVictorySteps(GmwCampaign save)
        {
        }

        private bool _gmwCollector1ExpertPending;

        /// <summary>콜렉터 1 익스퍼트 캠페인 셋업 지시 — 손패를 받은 뒤 해결한다.
        /// 각 플레이어: 손에서 카드 1장을 골라 수집품에 앞면으로 넣는다.</summary>
        public void GmwResolveCollector1ExpertSetup()
        {
            if (!_gmwCollector1ExpertPending) return;
            _gmwCollector1ExpertPending = false;
            if (GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    Card pick = V311PickPrompt("익스퍼트 캠페인 — 수집품",
                        "손에서 카드 1장을 골라 수집품에 앞면으로 넣습니다.", new List<Card>(Hand));
                    if (pick == null) continue;
                    Hand.Remove(pick);
                    GmwPutIntoCollection(pick);
                }
            }
        }

        private int _gmwPendingExpertThreat;

        /// <summary>
        /// 시나리오 구성 전수조사 구간4 — 네뷸라·로난 익스퍼트 캠페인 셋업 지시.
        /// 룰북 Campaign Instructions의 Setup 마지막 항목이다.
        /// </summary>
        public void GmwExpertCampaignSetupSteps()
        {
            if (!IsExpertCampaignMode || Scenario == null) return;
            if (Scenario.Key == "drang")
            {
                // 각 플레이어: 조우 덱에서 하수인이 나올 때까지 버리고 교전 상태로 놓는다.
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (GameEnded || p.Defeated) continue;
                    Card m = V311DiscardEncounterUntil(c => c.Def.Kind == CardType.Minion, "익스퍼트 캠페인");
                    if (m == null) continue;
                    Say($"익스퍼트 캠페인: 버린 하수인 {Josa.QEul(m.Name)} {Josa.Wa(p.Label)} 교전 상태로 놓습니다.");
                    using (As(p)) PutMinion(m, false);
                }
            }
            else if (Scenario.Key == "collector1")
            {
                // 손에서 골라 수집품에 넣는 지시라 시작 손패를 받은 뒤 해결한다.
                _gmwCollector1ExpertPending = true;
            }
            else if (Scenario.Key == "collector2")
            {
                // 각 플레이어: 부착물이 나올 때까지 조우 덱 위를 버리고 그 카드를 공개한다.
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p.Defeated) continue;
                    Card att = V311DiscardEncounterUntil(c => c.Def.Kind == CardType.Attachment, "익스퍼트 캠페인");
                    if (att == null) continue;
                    Say($"익스퍼트 캠페인: 부착물 {Josa.QEul(att.Name)} 공개합니다.");
                    AttachToVillain(att);
                }
            }
            else if (Scenario.Key == "nebula")
            {
                // 조우 덱에서 [[테크닉]] 장착이 나올 때까지 버리고 네뷸라에게 붙인다.
                // 공개가 아니라 버리고 붙이는 것이라 쇄도는 붙지 않는다(셋업 버리기와 같음).
                Card tech = V311DiscardEncounterUntil(
                    c => c.Def.Kind == CardType.Attachment && GmwIsTechnique(c.Def.Code),
                    "익스퍼트 캠페인");
                if (tech != null && Villain != null)
                {
                    tech.Zone = Zone.Play;
                    InitEntryCounters(tech);
                    tech.Host = Villain;
                    Villain.Attachments.Add(tech);
                    Say($"익스퍼트 캠페인: [[테크닉]] 장착 {Josa.QEul(tech.Name)} 네뷸라에게 붙입니다.");
                }
            }
            else if (Scenario.Key == "ronan")
            {
                // 메인 음모에 위협 1 추가. 시작 위협 배치(V36, 대입)가 덮어쓰므로
                // 그 뒤에 적용하도록 미룬다(GmwApplyPendingExpertThreat).
                _gmwPendingExpertThreat += 1;
            }
        }

        /// <summary>로난 익스퍼트 캠페인 셋업 위협을 시작 위협 배치 뒤에 적용한다(멱등).</summary>
        public void GmwApplyPendingExpertThreat()
        {
            if (_gmwPendingExpertThreat <= 0 || GameEnded || MainScheme == null) return;
            int n = _gmwPendingExpertThreat;
            _gmwPendingExpertThreat = 0;
            PlaceThreat(MainScheme, n, "익스퍼트 캠페인");
        }

        // ══════════════════════════════════════════════════════════════════
        //  사악한 동기 — 평판 트랙 Setup 상자 · 베놈 고블린 하수인 · 익스퍼트 회복
        // ══════════════════════════════════════════════════════════════════

        /// <summary>평판 트랙 Setup 상자(노드 5·9·17 — 13·21·25는 SmApplyReputationSetup).</summary>
        public void SmV311ReputationBoxes(SmCampaign save)
        {
            if (save == null) return;
            // 노드 5 오른쪽 — Setup: 메인 음모에 위협 1.
            // 베놈 고블린은 글라이더 음모에 바로 놓고, 그 외에는 시작 위협 배치(V36)에
            // 덮이지 않도록 지연해 NewGame 뒤 Menu 가 놓는다(SmApplyPendingSetupThreat).
            if (save.Reputation >= 5)
            {
                Say("평판 5: 메인 음모에 위협 1 (평판 트랙 Setup).");
                if (IsVenomGoblin) PlaceThreat(MainScheme, 1, "평판 트랙", allowInterrupt: false);
                else _smPendingReputationThreat += 1;
            }
            // 노드 9 왼쪽 — 기록한 성향 카드를 최대 매수까지 덱에 추가한다.
            if (save.Reputation >= 9)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (p.Defeated) continue;
                    string code = SmRecordedCode(save.AspectFavor, p.Index);
                    if (code == null || !CardDatabase.All.ContainsKey(code)) continue;
                    CardDef def = CardDatabase.Get(code);
                    int max = Math.Max(1, def.DeckLimit);
                    int have = p.Deck.Count(c => c.Def.Code == code) +
                               p.Hand.Count(c => c.Def.Code == code) +
                               p.Discard.Count(c => c.Def.Code == code) +
                               p.Play.Count(c => c.Def.Code == code);
                    int add = Math.Max(0, max - have);
                    for (int i = 0; i < add; i++)
                    {
                        Card c = NewCard(code);
                        c.Zone = Zone.Deck;
                        p.Deck.Add(c);
                    }
                    if (add > 0)
                    {
                        Shuffle(p.Deck);
                        Say($"평판 9: {p.Label}의 덱에 성향 우대 '{def.Ko}' {add}장을 추가합니다 (최대 {max}장).");
                    }
                }
            }
            // 노드 9 오른쪽 — Setup: 플레이어 순서대로 각자 조우 덱·버린 더미에서
            // 하수인 1장을 찾아 교전한다(못 찾으면 뒷면 조우 1장).
            if (save.Reputation >= 9)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (GameEnded || p.Defeated) continue;
                    var minions = EncounterDeck.Concat(EncounterDiscard)
                        .Where(c => c.Def.Kind == CardType.Minion)
                        .GroupBy(c => c.Def.Code).Select(g => g.First())
                        .OrderBy(c => c.Name).ToList();
                    if (minions.Count > 0)
                    {
                        Card m = minions[0];
                        if (minions.Count > 1)
                        {
                            var q = new ChoicePrompt
                            {
                                Title = "평판 9 — 하수인 찾기",
                                Message = $"{p.Label}: 조우 덱·버린 더미에서 찾아 교전할 하수인을 고릅니다.",
                                Cancelable = false,
                                PlayerIndex = p.Index, PlayerLabel = p.Label
                            };
                            foreach (Card c in minions) q.Add(c.Name, c.Def.Code);
                            int pick = Choose(q);
                            if (pick >= 0 && pick < minions.Count) m = minions[pick];
                        }
                        EncounterDeck.Remove(m);
                        EncounterDiscard.Remove(m);
                        Say($"평판 9: {Josa.Iga(p.Label)} 조우 덱에서 하수인 {Josa.QEul(m.Name)} 찾아 교전합니다.");
                        using (As(p)) PutMinion(m, false);   // 찾아서 놓는다(공개 아님)
                        Shuffle(EncounterDeck);
                        continue;
                    }
                    V311GiveFacedownEncounter(p, "평판 9");
                }
            }
            // 노드 17 왼쪽 — Setup: 각자 덱·버린 더미에서 기록한 Planning Ahead 카드를 찾아 손에 넣는다.
            if (save.Reputation >= 17)
            {
                foreach (PlayerState p in SmPlayersInOrder())
                {
                    if (p.Defeated) continue;
                    string code = SmRecordedCode(save.PlanningAhead, p.Index);
                    if (code == null) continue;
                    Card c = p.Deck.FirstOrDefault(x => x.Def.Code == code) ??
                             p.Discard.FirstOrDefault(x => x.Def.Code == code);
                    if (c == null)
                    {
                        CardDef d = CardDatabase.Get(code);
                        Say($"평판 17: {p.Label}의 덱·버린 더미에 Planning Ahead 기록 카드 " +
                            $"{Josa.QIga((d != null ? d.Ko : code))} 없습니다.");
                        continue;
                    }
                    p.Deck.Remove(c);
                    p.Discard.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Hand;
                    EnterHand(p, c);
                    Shuffle(p.Deck);
                    Say($"평판 17: {Josa.Iga(p.Label)} Planning Ahead로 기록한 {Josa.QEul(c.Name)} 찾아 손에 넣습니다.");
                }
            }
            // 노드 17 오른쪽 — Setup: 첫 번째 플레이어가 시나리오 고유 부가 음모를 찾아 공개하고 위협 1.
            if (save.Reputation >= 17)
            {
                PlayerState first = FirstPlayer;
                var sides = EncounterDeck.Concat(EncounterDiscard)
                    .Where(c => c.Def.Kind == CardType.SideScheme &&
                                c.Def.Set == (Scenario != null ? Scenario.Set : ""))
                    .GroupBy(c => c.Def.Code).Select(g => g.First())
                    .OrderBy(c => c.Name).ToList();
                if (sides.Count > 0 && first != null && !first.Defeated)
                {
                    Card side = sides[0];
                    if (sides.Count > 1)
                    {
                        var q = new ChoicePrompt
                        {
                            Title = "평판 17 — 부가 음모 찾기",
                            Message = $"{first.Label}: 시나리오 고유 부가 음모 중 찾아 공개할 카드를 고릅니다.",
                            Cancelable = false,
                            PlayerIndex = first.Index, PlayerLabel = first.Label
                        };
                        foreach (Card c in sides) q.Add(c.Name, c.Def.Code);
                        int pick = Choose(q);
                        if (pick >= 0 && pick < sides.Count) side = sides[pick];
                    }
                    EncounterDeck.Remove(side);
                    EncounterDiscard.Remove(side);
                    Say($"평판 17: 첫 번째 플레이어가 시나리오 고유 부가 음모 {Josa.QEul(side.Name)} 찾아 공개합니다.");
                    PutSideScheme(side, "평판 트랙");
                    if (!GameEnded && SideSchemes.Contains(side))
                        PlaceThreat(side, 1, "평판 트랙");
                    Shuffle(EncounterDeck);
                }
            }
        }

        /// <summary>베놈 고블린 셋업 — 시니스터 어설트에서 '지난 시나리오에서 살아남은 빌런'과 같은 이름의 하수인을 찾아 섞는다.</summary>
        public void SmV311VenomGoblinMinions(SmCampaign save)
        {
            if (save == null || save.LastOnesStanding.Count == 0) return;
            var codes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "닥터 옥토퍼스", "27158" }, { "일렉트로", "27159" }, { "홍고블린", "27160" },
                { "홉고블린", "27160" }, { "사냥꾼 크레이븐", "27161" }, { "스콜피온", "27162" }, { "벌처", "27163" },
            };
            foreach (string raw in save.LastOnesStanding)
            {
                string name = System.Text.RegularExpressions.Regex.Replace(raw ?? "", @"\s*\((I|II|III)\)\s*$", "").Trim();
                if (string.IsNullOrEmpty(name)) continue;
                if (!codes.TryGetValue(name, out string code)) continue;
                if (!CardDatabase.All.ContainsKey(code)) continue;
                if (EncounterDeck.Any(c => c.Def.Code == code)) continue;
                Card m = NewCard(code);
                m.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(m);
                Say($"캠페인: 지난 시나리오에서 살아남은 '{name}'과 같은 이름의 하수인을 조우 덱에 섞습니다.");
            }
            Shuffle(EncounterDeck);
        }

        /// <summary>익스퍼트 캠페인 셋업: 조우 카드를 받고 인쇄 체력까지 회복(시나리오별 1/2/2/3장).</summary>
        public void SmV311ExpertHealth(SmCampaign save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            int n = Scenario == null ? 1 : (Scenario.CampaignOrder == 2 ? 1 :
                    Scenario.CampaignOrder == 3 || Scenario.CampaignOrder == 4 ? 2 : 3);
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                if (p.Identity.Damage <= 0) continue;
                var pr = new ChoicePrompt
                {
                    Title = "체력 회복 선택",
                    Message = V3153CarryMessage(p,
                        $"뒷면 조우 카드 {n}장을 받고 인쇄 체력까지 회복할 수 있습니다."),
                    CancelLabel = "남은 체력으로 계속한다",
                    AfterGame = true
                };
                pr.Add($"조우 카드 {n}장을 받고 회복한다");
                if (Choose(pr) != 0) continue;
                for (int i = 0; i < n && !GameEnded; i++) V311GiveFacedownEncounter(p, "익스퍼트 캠페인");
                using (As(p)) V311HealToFull(p, "익스퍼트 캠페인");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  매드 타이탄의 그림자 — 익스퍼트 회복(가속 토큰) · 탈락자 복귀
        // ══════════════════════════════════════════════════════════════════

        public void MtsV311ExpertHeal(MtsCampaign save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                bool rejoin = p.Index < save.PartyHp.Count && save.PartyHp[p.Index] <= 0;
                if (p.Identity.Damage <= 0) continue;
                var pr = new ChoicePrompt
                {
                    Title = "체력 회복 선택",
                    Message = V3153CarryMessage(p, rejoin
                        ? "메인 음모에 가속 토큰 1개를 놓고 인쇄 체력까지 회복해 복귀할 수 있습니다."
                        : "메인 음모에 가속 토큰 1개를 놓고 인쇄 체력까지 회복할 수 있습니다."),
                    CancelLabel = "남은 체력으로 계속한다",
                    AfterGame = true
                };
                pr.Add("가속 토큰 1개를 놓고 회복한다");
                if (Choose(pr) != 0) continue;
                PlaceAccelerationTokenOnMain("익스퍼트 캠페인",
                    () => Say($"익스퍼트 캠페인: 메인 음모에 가속 토큰 1개 (가속 {MainAccel})"));
                using (As(p)) V311HealToFull(p, "익스퍼트 캠페인");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  레드 스컬의 부상 — 실험용 무기 · 익스퍼트 의무 · 졸라 기록
        // ══════════════════════════════════════════════════════════════════

        /// <summary>이번 판에 게임에 등장한 실험용 무기(부착물) 코드.</summary>
        public readonly List<string> V311ExperimentsEntered = new List<string>();

        /// <summary>셋업: 캠페인 로그에 기록한 실험용 무기를 조우 덱에 섞는다.</summary>
        public void RsV311ShuffleExperiments(CampaignSave save)
        {
            if (save == null || save.Experiments.Count == 0) return;
            foreach (string code in save.Experiments)
            {
                if (!CardDatabase.All.ContainsKey(code)) continue;
                if (EncounterDeck.Any(c => c.Def.Code == code)) continue;
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                Say($"캠페인: 기록된 실험용 무기 {Josa.QEul(c.Name)} 조우 덱에 섞습니다.");
            }
            Shuffle(EncounterDeck);
        }

        /// <summary>
        /// 이미 캠페인에 투입된 익스퍼트 의무 코드 전부 — 플레이어별 기록·구형식 사본·
        /// 이번 판 구역에 이미 있는 카드. 의무 4종은 실물 각 1장이라 같은 카드를
        /// 두 번 넣을 수 없다(기록된 의무를 셋업에서 덱에 다시 넣은 뒤 회복 선택에서
        /// 같은 카드를 또 넣어 졸라의 알고리즘이 2장이 되던 버그 방지).
        /// </summary>
        private HashSet<string> RsV311UsedObligations(CampaignSave save)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            if (save != null)
            {
                foreach (string code in save.Obligations) used.Add(code);
                foreach (CampaignPlayerRecord r in save.Players.Values)
                    if (r != null) foreach (string code in r.Obligations) used.Add(code);
            }
            foreach (PlayerState pl in Players)
            {
                if (pl == null) continue;
                foreach (Card c in pl.Deck.Concat(pl.Hand).Concat(pl.Play).Concat(pl.Discard))
                    if (c != null && c.Def != null && Progress.CampaignObligations.Contains(c.Def.Code))
                        used.Add(c.Def.Code);
            }
            foreach (Card c in EncounterDeck.Concat(EncounterDiscard))
                if (c != null && c.Def != null && Progress.CampaignObligations.Contains(c.Def.Code))
                    used.Add(c.Def.Code);
            return used;
        }

        /// <summary>익스퍼트 셋업: 무작위 의무 1장을 **플레이어 덱**에 넣고 인쇄 체력까지 회복(선택).</summary>
        public void RsV311ExpertObligation(CampaignSave save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated || p.Identity == null) continue;
                // 만피면 치료 선택 자체가 없다(다른 캠페인과 동일). 만피 치료로
                // 의무 4장이 소모되면 뒤 시나리오에서 선택지가 사라진다(2026-12-23).
                if (p.Identity.Damage <= 0) continue;
                // 의무는 플레이어마다 따로 기록한다(자기 덱에 들어간 것만 자기 기록에).
                // 이미 투입된 의무는 빼고 남은 것 중에서 무작위로 고른다.
                // 남은 의무가 없으면 넣을 카드가 없어 이 회복 선택 자체가 없다.
                HashSet<string> used = RsV311UsedObligations(save);
                var pool = Progress.CampaignObligations
                    .Where(code => !used.Contains(code) && CardDatabase.All.ContainsKey(code)).ToList();
                if (pool.Count == 0)
                {
                    // 의무 4장을 다 쓴 뒤에는 치료 선택 자체가 없다 — 왜 안 뜨는지 로그로 알린다.
                    Say($"익스퍼트 캠페인: {Josa.Eun(p.Label)} 남은 의무 카드가 없어 치료 선택이 없습니다.");
                    continue;
                }
                string obl = pool[Rng.Next(pool.Count)];
                var pr = new ChoicePrompt
                {
                    Title = "체력 회복 선택",
                    Message = V3153CarryMessage(p,
                        "무작위 의무 카드 1장을 덱에 넣고 인쇄 체력까지 회복할 수 있습니다."),
                    PreviewCode = obl,
                    CancelLabel = "남은 체력으로 계속한다",
                    AfterGame = true
                };
                pr.Add("의무 카드를 넣고 회복한다");
                if (Choose(pr) != 0) continue;
                // 의무 기록은 승리 기록 때 반영한다(판을 끄고 같은 시나리오를
                // 다시 켜면 의무가 한 장 더 쌓이지 않고 치료 선택부터 다시 받는다).
                _pendingRsHealObligations[CampaignPlayerKey(p.Index)] = obl;
                // 고른 의무가 이미 어느 구역에든 있으면 또 만들지 않는다(중복 투입 방지).
                if (CardDatabase.All.ContainsKey(obl) && !RsV311UsedObligations(null).Contains(obl))
                {
                    using (As(p))
                    {
                        Card c = NewCard(obl);
                        c.Zone = Zone.Deck;
                        Deck.Add(c);
                        Shuffle(Deck);
                        Say($"익스퍼트 캠페인: 의무 {Josa.QEul(c.Name)} {p.Label}의 덱에 넣습니다.");
                    }
                }
                using (As(p)) V311HealToFull(p, "익스퍼트 캠페인");
            }
        }

        /// <summary>이미 덱에 들어간 익스퍼트 의무를 다음 시나리오에 각 플레이어 덱에 다시 넣는다.</summary>
        public void RsV311AddRecordedObligations(CampaignSave save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            foreach (PlayerState p in Players.ToList())
            {
                CampaignPlayerRecord rec = save.FindRecord(CampaignPlayerKey(p.Index));
                if (rec == null || rec.Obligations.Count == 0) continue;
                using (As(p))
                {
                    bool added = false;
                    // 기록에 같은 의무가 겹쳐 있거나(구 세이브) 다른 플레이어 구역에
                    // 이미 있으면 또 만들지 않는다 — 의무 4종은 실물 각 1장이다.
                    foreach (string code in rec.Obligations.Distinct())
                    {
                        if (!CardDatabase.All.ContainsKey(code)) continue;
                        if (RsV311UsedObligations(null).Contains(code)) continue;
                        Card c = NewCard(code);
                        c.Zone = Zone.Deck;
                        Deck.Add(c);
                        added = true;
                    }
                    if (added) Shuffle(Deck);
                }
            }
        }

        /// <summary>승리 지시: 이번 판에 등장한 실험용 무기를 캠페인 로그에 남긴다.</summary>
        public void RsV311RecordExperiments(CampaignSave save)
        {
            if (save == null) return;
            foreach (string code in V311ExperimentsEntered.Distinct())
                if (!save.Experiments.Contains(code)) save.Experiments.Add(code);
            if (V311ExperimentsEntered.Count > 0)
                Say($"캠페인 기록: 실험용 무기 {V311ExperimentsEntered.Distinct().Count()}종을 캠페인 로그에 남깁니다.");
        }

        /// <summary>졸라 승리 지시 — 교전 기록과 하이드라 감옥 아래 동료 제거.</summary>
        public void RsV311ZolaRecords(CampaignSave save, out bool prisonInPlay,
                                     out List<int> engaged, out List<string> removedAllies)
        {
            prisonInPlay = false;
            engaged = new List<int>();
            removedAllies = new List<string>();
            if (save == null || Scenario == null || Scenario.Key != "zola") return;
            foreach (PlayerState p in Players)
            {
                bool eng = Minions.Any(m => m.EngagedWith == p) ||
                           (Villain != null && Villain.EngagedWith == p);
                if (eng) engaged.Add(p.Index);
            }
            Card prison = SideSchemes.FirstOrDefault(s => s.Def.Code == "04122");
            if (prison != null)
            {
                prisonInPlay = true;
                foreach (Card a in prison.Attachments)
                    if (a.Def != null && a.Def.Kind == CardType.Ally) removedAllies.Add(a.Def.Code);
                if (removedAllies.Count > 0)
                    Say($"졸라: 하이드라 감옥 아래 동료 {removedAllies.Count}명은 남은 캠페인에서 사용할 수 없습니다.");
            }
            else
            {
                Say("졸라: 하이드라 감옥이 플레이에 없습니다 — 영웅 형태의 플레이어는 기본 조건 업그레이드를 개량판으로 바꿀 수 있습니다.");
            }
        }

        /// <summary>레드 스컬 익스퍼트 승리 지시 — 교전 중이던 플레이어가 조우 카드 1장.</summary>
        public void RsV311RedSkullExpertVictory(CampaignSave save)
        {
            if (save == null || !IsExpertCampaignMode) return;   // v3.15.3 — 캠페인 저장값을 따른다
            if (Scenario == null || Scenario.Key != "red_skull") return;
            if (save.Engaged.Count == 0)
            {
                Say("레드 스컬: 교전 중이던 플레이어가 없습니다.");
                return;
            }
            foreach (int i in save.Engaged.Distinct())
            {
                if (i < 0 || i >= Players.Count) continue;
                PlayerState p = Players[i];
                if (p.Defeated) continue;
                Say($"레드 스컬: {Josa.Eun(p.Label)} 교전 중이었으므로 조우 카드 1장을 받습니다.");
                // 승리 처리 뒤라 게임은 이미 끝났다 — 뒷면 조우 카드로 받는다(원작 'deals themselves an encounter card').
                V311GiveFacedownEncounter(p, "레드 스컬 (익스퍼트 캠페인)");
            }
        }
    }
}
