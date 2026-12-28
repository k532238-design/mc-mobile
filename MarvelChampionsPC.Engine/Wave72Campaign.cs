using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>v3.16.1 — 넥스트 에볼루션 캠페인 슬롯(영웅마다 하나).</summary>
    public sealed class W72Campaign
    {
        public int Stage { get; set; }
        public bool Completed { get; set; }
        /// <summary>멀티 M-5a — 이 슬롯이 듀오 캠페인인가(구세이브는 PartyHp 2개로 추론).</summary>
        public bool Duo { get; set; }
        public bool Failed { get; set; }
        public bool? ExpertCampaign { get; set; }
        /// <summary>v3.16.40 — 캠페인 빌런 난이도 고정값(true=익스퍼트, false=스탠다드, null=아직 정하지 않음). 처음 시작 때 정해 캠페인 내내 유지한다.</summary>
        public bool? VillainExpert { get; set; }
        /// <summary>시나리오 순서(1~5) → 고른 캠페인 플레이어 부가 음모 코드.</summary>
        public Dictionary<int, string> Chosen { get; set; } = new Dictionary<int, string>();
        /// <summary>획득한 환경 카드 코드(다음 시나리오부터 플레이에 놓는다).</summary>
        public List<string> Earned { get; set; } = new List<string>();
        /// <summary>고른 부가 음모에 대응해 조우 덱에 섞는 카드 코드(캠페인 내내).</summary>
        public List<string> EncounterCards { get; set; } = new List<string>();
        /// <summary>격파한 약탈자 빌런 제목(모록 공성전).</summary>
        public List<string> MaraudersDefeated { get; set; } = new List<string>();
        /// <summary>구한 몰록 수(모록 공성전).</summary>
        public int MorlocksSaved { get; set; }
        /// <summary>시나리오 순서 → 호프 서머스가 받은 피해.</summary>
        public Dictionary<int, int> HopeDamage { get; set; } = new Dictionary<int, int>();
        /// <summary>익스퍼트 캠페인 남은 체력(플레이어 순서).</summary>
        public List<int> PartyHp { get; set; } = new List<int>();

        public W72Campaign Clone()
        {
            var c = new W72Campaign
            {
                Stage = Stage, Completed = Completed, Duo = Duo, Failed = Failed, ExpertCampaign = ExpertCampaign, VillainExpert = VillainExpert,
                MorlocksSaved = MorlocksSaved,
                Earned = new List<string>(Earned), EncounterCards = new List<string>(EncounterCards),
                MaraudersDefeated = new List<string>(MaraudersDefeated), PartyHp = new List<int>(PartyHp)
            };
            foreach (var kv in Chosen) c.Chosen[kv.Key] = kv.Value;
            foreach (var kv in HopeDamage) c.HopeDamage[kv.Key] = kv.Value;
            return c;
        }
    }

    public sealed partial class ProgressData
    {
        /// <summary>영웅 키 → 넥스트 에볼루션 캠페인.</summary>
        public Dictionary<string, W72Campaign> W72Campaigns { get; set; } =
            new Dictionary<string, W72Campaign>(StringComparer.Ordinal);
    }

    public sealed partial class Progress
    {
        public const string NeCampaignKey = "next_evol";

        public static readonly string[] NeScenarioKeys =
            { "morlock_siege", "on_the_run", "juggernaut", "mister_sinister", "stryfe" };

        /// <summary>캠페인 플레이어 부가 음모 6종(순서대로) · 대응 조우 카드 · 환경.</summary>
        public static readonly string[][] NeCampaignPairs =
        {
            new[] { "40190a", "40190b", "40199" },   // 팀 결성 — 맬리스 — 팀 결성 완료
            new[] { "40191a", "40191b", "40201" },   // 은신처 구축 — 배니셔 — 은신처 확보
            new[] { "40192a", "40192b", "40203" },   // 장비 점검 — 과부하 — 장비 완료
            new[] { "40193a", "40193b", "40200" },   // 임무 준비 — 스크램블러 — 임무 준비 완료
            new[] { "40194a", "40194b", "40198" },   // 기동 훈련 — 레이디 마스터마인드 — 기동 훈련 완료
            new[] { "40195a", "40195b", "40202" },   // 방어 준비 — 압박 — 방어 준비 완료
        };

        public W72Campaign NeOf(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) heroKey = "";
            if (!Data.W72Campaigns.TryGetValue(heroKey, out W72Campaign c) || c == null)
            {
                c = new W72Campaign();
                Data.W72Campaigns[heroKey] = c;
            }
            return c;
        }

        public W72Campaign FindNe(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return null;
            return Data.W72Campaigns.TryGetValue(heroKey, out W72Campaign c) ? c : null;
        }

        public int NeStageOf(string heroKey)
        {
            W72Campaign c = FindNe(heroKey);
            return c != null ? c.Stage : 0;
        }

        /// <summary>이 영웅이 그 캠페인 시나리오를 시작할 수 있는가 — 다음 단계 하나만.</summary>
        public bool IsNeScenarioOpen(string heroKey, ScenarioInfo s)
        {
            if (s == null) return false;
            W72Campaign c = FindNe(heroKey);
            // v3.16.11 — 패배해도 그 시나리오부터 다시 도전할 수 있다.
            if (!CampaignVisible(s)) return false;
            if (c != null && c.Completed) return false;
            return NeStageOf(heroKey) + 1 == s.CampaignOrder;
        }

        /// <summary>승리 기록 — 단계·로그·환경을 남긴다. 새 단계를 돌려준다.</summary>
        public int NeRecordVictory(string heroKey, ScenarioInfo s, int stage, List<string> earnedNow,
                                   List<string> marauders, int morlocks, int hopeDamage, List<int> partyHp)
        {
            W72Campaign c = NeOf(heroKey);
            if (earnedNow != null)
                foreach (string e in earnedNow)
                    if (!c.Earned.Contains(e)) c.Earned.Add(e);
            if (marauders != null)
                foreach (string m in marauders)
                    if (!c.MaraudersDefeated.Contains(m)) c.MaraudersDefeated.Add(m);
            if (morlocks > 0) c.MorlocksSaved = morlocks;
            if (hopeDamage >= 0 && s != null && s.CampaignOrder > 0) c.HopeDamage[s.CampaignOrder] = hopeDamage;
            if (partyHp != null && partyHp.Count > 0) c.PartyHp = new List<int>(partyHp);
            if (stage > c.Stage) c.Stage = stage;
            if (c.Stage >= 5) c.Completed = true;
            FailCheckNe(s);
            return c.Stage;
        }

        private void FailCheckNe(ScenarioInfo s)
        {
            if (s == null) return;
            if (!s.IsCampaign || s.CampaignKey != NeCampaignKey) return;
            // v3.16.11 — 사용자 요청: 패배해도 캠페인을 잠그지 않는다(같은 시나리오부터 재도전).
            //   예전에는 마지막 시나리오 패배를 Failed 로 남겨 초기화 전까지 잠갔다.
            if (!s.IsCampaign) return;
        }

        /// <summary>초기화 — 그 단계까지 되돌린다(로그·환경은 그대로 둔다).</summary>
        public bool NeRollback(string heroKey, int target)
        {
            W72Campaign c = FindNe(heroKey);
            if (c == null) return false;
            c.Stage = Math.Max(0, Math.Min(c.Stage, target - 1));
            if (c.Stage <= 0 && target <= 1)
            {
                c.ExpertCampaign = null; c.VillainExpert = null; c.Duo = false;
                ClearCampaignDuoHeroes(NeCampaignKey, heroKey);
            }
            c.Completed = false;
            c.Failed = false;
            return true;
        }

        public bool IsNeCampaignFailed(string heroKey)
        {
            W72Campaign c = FindNe(heroKey);
            return c != null && c.Failed;
        }

        public bool IsNeCampaignCompleted(string heroKey)
        {
            W72Campaign c = FindNe(heroKey);
            return c != null && c.Completed;
        }
    }

    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 캠페인 셋업

        /// <summary>이번 판에 획득한 환경(승리 기록에 쓰려고 모아 둔다).</summary>
        private readonly List<string> _w72EarnedThisGame = new List<string>();

        /// <summary>캠페인 모드인가 — 넥스트 에볼루션 캠페인 시나리오이고 진행 슬롯이 있는가.</summary>
        public bool W72InCampaign =>
            IsW72Box && Scenario != null && Scenario.IsCampaign && Scenario.CampaignKey == Progress.NeCampaignKey;

        /// <summary>원작 룰북 6~7쪽 · 9~18쪽의 캠페인 셋업 지시.</summary>
        public void W72CampaignSetup()
        {
            if (!W72InCampaign || Progress == null) return;
            W72Campaign camp = Progress.NeOf(Setup.HeroKey);
            int order = Scenario.CampaignOrder;
            // 1) 획득한 환경을 플레이에 놓는다(3번 시나리오부터 — 룰북: "수집한 환경을 플레이에 놓는다").
            if (order >= 2)
            {
                foreach (string env in camp.Earned)
                {
                    Card e = NewCard(env);
                    e.Zone = Zone.Play;
                    e.Counters = 1;
                    if (!Play.Contains(e)) Play.Add(e);
                    Say($"캠페인 환경 {Josa.QIga(e.Name)} 플레이에 있습니다.");
                }
            }
            // 2) 이전에 고른 부가 음모의 조우 카드를 조우 덱에 섞는다.
            foreach (string code in camp.EncounterCards)
            {
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                Say($"캠페인 조우 카드 {Josa.QEul(c.Name)} 조우 덱에 섞습니다.");
            }
            if (camp.EncounterCards.Count > 0) Shuffle(EncounterDeck);

            // 3) 이번 시나리오에서 쓸 캠페인 플레이어 부가 음모를 고른다(아직 안 고른 것 중).
            // 같은 시나리오를 다시 할 때(패배 후 재도전)는 그때 고른 부가 음모를 그대로 쓴다(룰북 7쪽).
            string pick = null;
            if (camp.Chosen.TryGetValue(order, out string prevPick) && !string.IsNullOrEmpty(prevPick))
            {
                var prevPair = Progress.NeCampaignPairs.FirstOrDefault(p => p[0] == prevPick);
                if (prevPair != null && !camp.Earned.Contains(prevPair[1])) pick = prevPick;
            }
            // 시나리오 구성 전수조사 구간8 — 룰북 캠페인 셋업: 이전 시나리오에서
            // 고르지 않은 캠페인 플레이어 부가 음모를 고른다. 격파하지 못한 채
            // 시나리오를 끝내면 그 부가 음모는 캠페인에서 제거돼 다시 고를 수
            // 없다(같은 시나리오 재도전 때만 위 prevPick으로 그대로 쓴다).
            var chosenBefore = new HashSet<string>(
                camp.Chosen.Where(kv => kv.Key != order).Select(kv => kv.Value));
            var pool = Progress.NeCampaignPairs
                .Where(p => !camp.Earned.Contains(p[1]) && !chosenBefore.Contains(p[0]))
                .Select(p => p[0]).ToList();
            if (pool.Count == 0) pool = Progress.NeCampaignPairs.Select(p => p[0]).ToList();
            if (string.IsNullOrEmpty(pick))
                pick = pool.Count == 1 ? pool[0] : W72ChooseCampaignPss(pool);
            if (string.IsNullOrEmpty(pick)) pick = pool[0];
            camp.Chosen[order] = pick;
            var pair = Progress.NeCampaignPairs.First(p => p[0] == pick);
            Card pss = NewCard(pick);
            pss.Zone = Zone.Play;
            pss.Owner = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            pss.Threat = pss.Def.BaseThreat * PlayerCount;   // 웨이브7 검수 — 캠페인 부가 음모 시작 위협은 인당 4(카드 이미지·MarvelCDB base_threat_fixed=false)
            SideSchemes.Add(pss);
            Say($"캠페인 부가 음모 {Josa.QEul(pss.Name)} 플레이에 놓습니다. (한도 제외 · 위협 {pss.Threat})");
            if (!camp.EncounterCards.Contains(pair[2]))
            {
                camp.EncounterCards.Add(pair[2]);
                Card enc = NewCard(pair[2]);
                enc.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(enc);
                Shuffle(EncounterDeck);
                Say($"{Josa.QEul(CardDatabase.Get(pair[2]).Ko)} 조우 덱에 섞습니다. (캠페인 내내)");
            }

            // 3-1) 익스퍼트 캠페인 — 지난 시나리오 남은 체력으로 시작하고,
            // 시나리오별 비용을 내면 최대 체력까지 회복할 수 있다(룰북 캠페인 셋업).
            // 시나리오 구성 전수조사 구간8 — 기록만 하고 적용하지 않던 것을 고쳤다.
            // 결정 사안 19 — 5번 스트라이프도 같은 방식으로 적용한다.
            if (order >= 2 && order <= 5) W72ApplyExpertCarry(camp, order);

            // 4) 시나리오별 지시.
            switch (order)
            {
                case 2:
                    // 이전에 구한 몰록 1명마다 플레이어 한 명을 골라, 그 플레이어가
                    // 자기 덱에서 카드 1장을 찾아 손에 넣고 덱을 섞는다(룰북 캠페인 셋업).
                    // 시나리오 구성 전수조사 구간8 — 전에는 순서대로 덱 맨 위를 뽑게 했다.
                    for (int i = 0; i < camp.MorlocksSaved && Players.Count > 0; i++)
                    {
                        if (GameEnded) break;
                        var alive = Players.Where(x => x != null && !x.Defeated).ToList();
                        if (alive.Count == 0) break;
                        PlayerState p = alive[0];
                        if (alive.Count > 1)
                        {
                            var askP = new ChoicePrompt
                            {
                                Title = "구한 몰록",
                                Message = "덱에서 카드 1장을 찾아 손에 넣을 플레이어를 고르세요.",
                                Cancelable = false
                            };
                            foreach (PlayerState x in alive) askP.Add(x.Label, x);
                            int pi = Choose(askP);
                            if (pi >= 0 && pi < alive.Count) p = alive[pi];
                        }
                        using (As(p))
                        {
                            if (Deck.Count == 0) continue;
                            var ask = new ChoicePrompt
                            {
                                Title = "구한 몰록",
                                Message = "덱에서 카드 1장을 찾아 손에 넣으세요.",
                                Cancelable = false
                            };
                            foreach (Card c in Deck.ToList()) ask.Add(c.Name, c);
                            int foundPick = Choose(ask);
                            Card found = foundPick >= 0 && foundPick < ask.Options.Count
                                ? (Card)ask.Options[foundPick].Tag : Deck[0];
                            Deck.Remove(found);
                            found.Zone = Zone.Hand;
                            EnterHand(p, found);
                            Shuffle(Deck);
                            Say($"구한 몰록: {Josa.Iga(p.Label)} 카드 1장을 찾아 손에 넣습니다.");
                        }
                    }
                    if (camp.Earned.Count > 0)
                    {
                        foreach (Card m in Minions.ToList()) if (!m.Tough && m.Damage < m.MaxHp) AddStatus(m, Status.Tough, "강인함");
                        if (Villain != null && !Villain.Tough && Villain.Damage < Villain.MaxHp) AddStatus(Villain, Status.Tough, "강인함");
                        Say("캠페인 환경: 각 적에게 강인함 상태 카드를 줍니다.");
                    }
                    break;
                case 3:
                    foreach (string env in camp.Earned)
                    {
                        W72AddMomentum(1, "캠페인 환경");
                    }
                    // 블랙 톰 캐시디와 기어드는 버드나무 1장을 섞어 각 플레이어에게 뒷면 조우 카드로.
                    W72DealBlackTom();
                    break;
                case 4:
                    {
                        // 시나리오 구성 전수조사 구간8(구간9 넘김) — 순간이동으로
                        // 사라짐(40146)은 조우 세트에 이미 1장 들어 있다. 새로 만들면
                        // 덱의 원본이 남아 중복되므로 덱에서 꺼내 플레이에 놓는다.
                        // 추가 위협은 캠페인 환경 1개당 1(고정) — 인원수를 곱하지 않는다.
                        Card away = EncounterDeck.FirstOrDefault(
                            x => x.Def != null && x.Def.Code == "40146");
                        if (away == null) away = NewCard("40146");
                        EncounterDeck.Remove(away);
                        PutSideScheme(away, "캠페인", false);
                        int extra = camp.Earned.Count;
                        away.Threat += extra;
                        if (extra > 0) Say($"순간이동으로 사라짐: 캠페인 환경 {camp.Earned.Count}개 → 위협 +{extra}");
                        W72HopeDamageChoice(away);
                        break;
                    }
                case 5:
                    {
                        Card grasp = W72FindSide("40168a");
                        // 시나리오 구성 전수조사 구간9 — 룰북 Campaign Setup은 환경 1개당
                        // 위협 1(고정)이다. 인원수를 곱하면 2인전에서 두 배가 된다.
                        int extra = camp.Earned.Count;
                        if (grasp != null && extra > 0)
                        {
                            grasp.Threat += extra;
                            Say($"스트라이프의 손아귀: 캠페인 환경 {camp.Earned.Count}개 → 위협 +{extra}");
                        }
                        W72HopeDamageChoice(grasp);
                        // 각 플레이어가 하수인이나 사이오닉 장착이 나올 때까지 조우 덱을 버린다.
                        foreach (PlayerState p in PlayersInPlayerOrder())
                        {
                            if (p.Defeated || GameEnded) continue;
                            using (As(p))
                            {
                                Card found = null;
                                int guard = 0;
                                while (guard++ < 40 && EncounterDeck.Count > 0)
                                {
                                    Card c = EncounterDeck[0];
                                    EncounterDeck.RemoveAt(0);
                                    EncounterDiscard.Add(c);
                                    c.Zone = Zone.EncounterDiscard;
                                    if (c.Def.Kind == CardType.Minion ||
                                        (c.Def.Kind == CardType.Attachment && HasTrait(c, "Psionic")))
                                    { found = c; break; }
                                }
                                if (found != null)
                                {
                                    EncounterDiscard.Remove(found);
                                    Say($"캠페인 셋업: {p.Label} — {Josa.QEul(found.Name)} 공개합니다.");
                                    ResolveEncounter(found);
                                }
                            }
                        }
                        // 시나리오 구성 전수조사 구간9 — 룰북: "Shuffle the encounter
                        // discard pile into the encounter deck." 버린 카드가 버린 더미에
                        // 남으면 조우 덱 장수가 그만큼 줄어든다.
                        foreach (Card c in EncounterDiscard.ToList())
                        {
                            EncounterDiscard.Remove(c);
                            c.Zone = Zone.EncounterDeck;
                            EncounterDeck.Add(c);
                        }
                        Shuffle(EncounterDeck);
                        break;
                    }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 익스퍼트 캠페인 지속 피해 — 기록된 남은 체력으로 시작한다.
        /// 회복 비용은 시나리오마다 다르다: 도주 중·미스터 시니스터는 메인 음모에
        /// 가속 토큰 1개, 저거너트·스트라이프는 뒷면 조우 카드 1장(룰북 캠페인 셋업,
        /// 스트라이프는 Scenario #5 Expert Campaign Only 지시).
        /// 지난 판에 쓰러졌던 플레이어(기록 0)는 비용을 내고 회복해 합류한다.
        /// </summary>
        private void W72ApplyExpertCarry(W72Campaign camp, int order)
        {
            if (!IsExpertCampaignMode) return;
            if (camp.PartyHp == null || camp.PartyHp.Count == 0) return;
            bool facedownCost = order == 3 || order == 5;
            string costLabel = facedownCost
                ? "뒷면 조우 카드 1장을 받고 최대 체력까지 회복한다"
                : "메인 음모에 가속 토큰 1개를 놓고 최대 체력까지 회복한다";
            for (int i = 0; i < Players.Count; i++)
            {
                PlayerState p = Players[i];
                if (p == null || p.Identity == null || p.Defeated) continue;
                if (i >= camp.PartyHp.Count) continue;
                int recorded = camp.PartyHp[i];
                using (As(p))
                {
                    int max = Identity.MaxHp;
                    if (recorded >= max) continue;
                    if (recorded <= 0)
                    {
                        // 쓰러졌던 플레이어는 비용을 내고 회복해야 합류할 수 있다.
                        Identity.Damage = 0;
                        if (facedownCost) Wave3GiveFacedownEncounter(p, "익스퍼트 캠페인 합류");
                        else PlaceAccelerationTokenOnMain("익스퍼트 캠페인 합류");
                        Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 비용을 내고 최대 체력으로 합류합니다.");
                        continue;
                    }
                    Identity.Damage = max - recorded;
                    Say($"익스퍼트 캠페인: {Josa.Iga(p.Label)} 남은 체력 {recorded}/{max} 로 시작합니다.");
                    var ask = new ChoicePrompt
                    {
                        Title = "체력 회복 선택",
                        Message = $"남은 체력 {recorded}/{max} 로 시작합니다. 비용을 내고 최대 체력까지 회복할 수 있습니다.",
                        CancelLabel = "남은 체력으로 계속한다"
                    };
                    ask.Add(costLabel);
                    if (Choose(ask) == 0)
                    {
                        Identity.Damage = 0;
                        if (facedownCost) Wave3GiveFacedownEncounter(p, "익스퍼트 캠페인 회복");
                        else PlaceAccelerationTokenOnMain("익스퍼트 캠페인 회복");
                        Say($"{p.Label}: 최대 체력까지 회복합니다.");
                    }
                }
            }
        }

        private string W72ChooseCampaignPss(List<string> pool)
        {
            var ask = new ChoicePrompt
            {
                Title = "캠페인 부가 음모",
                Message = "이번 시나리오에서 수행할 캠페인 플레이어 부가 음모를 하나 고르세요. (격파하면 환경을 얻습니다)",
                Cancelable = false
            };
            foreach (string code in pool)
            {
                CardDef d = CardDatabase.Get(code);
                ask.Add(d.Ko, null, "플레이어 부가 음모 · 캠페인", true);
                ask.Options[ask.Options.Count - 1].CardCode = code;
            }
            int idx = Choose(ask);
            return idx >= 0 && idx < pool.Count ? pool[idx] : pool[0];
        }

        private void W72DealBlackTom()
        {
            // 시나리오 구성 전수조사 구간8 — 블랙 톰 캐시디(40132)와 기어드는
            // 버드나무(40133)는 이미 조우 덱에 들어 있다. 새로 만들면 원래
            // 카드가 덱에 남아 중복되므로, 덱에서 꺼내 섞어 나눠주고 남은
            // 카드는 조우 덱으로 되돌려 섞는다(룰북 캠페인 셋업).
            var cards = new List<Card>();
            foreach (string code in new[] { "40132", "40133" })
            {
                Card c = EncounterDeck.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (c == null) c = NewCard(code);
                EncounterDeck.Remove(c);
                cards.Add(c);
            }
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                Card t = cards[i]; cards[i] = cards[j]; cards[j] = t;
            }
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (cards.Count == 0) break;
                Card c = cards[0];
                cards.RemoveAt(0);
                c.Zone = Zone.SetAside;
                W97DealFacedownEncounter(p, c);
                Say($"{p.Label}: 뒷면 조우 카드 {Josa.QEul(c.Name)} 받습니다. (블랙 톰 캐시디 셋업)");
            }
            foreach (Card c in cards)
            {
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
        }

        /// <summary>호프 피해 ↔ 위협 중 하나를 고른다(4·5번 시나리오 셋업).</summary>
        private void W72HopeDamageChoice(Card scheme)
        {
            W72Campaign camp = Progress.NeOf(Setup.HeroKey);
            if (!camp.HopeDamage.TryGetValue(Scenario.CampaignOrder - 1, out int dmg) || dmg <= 0) return;
            var ask = new ChoicePrompt
            {
                Title = "호프 서머스의 피해",
                Message = $"지난 시나리오에서 호프가 받은 피해 {dmg}점을 이번 판에 그대로 가져오거나, 그만큼 위협을 놓습니다.",
                Cancelable = false
            };
            ask.Add($"호프에게 피해 {dmg}점");
            ask.Add($"음모에 위협 {dmg}점");
            int idx = Choose(ask);
            if (idx == 0 && W72Hope != null)
            {
                DealDamage(W72Hope, dmg, false, "캠페인 로그 (호프 서머스)");
                W72CheckHope();
            }
            else if (scheme != null)
            {
                PlaceThreat(scheme, dmg, "캠페인 로그", false);
            }
        }

        /// <summary>캠페인 부가 음모 격파 — 뒤집어 환경을 플레이에 놓는다.</summary>
        public bool W72CampaignPssDefeated(Card scheme, PlayerState defeatCredit = null,
            ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            if (scheme == null || scheme.Def == null) return false;
            if (scheme.Def.Set != "next_evol_campaign" || scheme.Def.Kind != CardType.PlayerSideScheme) return false;
            var pair = Progress.NeCampaignPairs.FirstOrDefault(p => p[0] == scheme.Def.Code);
            if (pair == null) return false;
            PlayerState owner = scheme.Owner ?? Active;
            // 웨이브7 검수 — 부착 카드는 소유자/조우 버린 더미로 보내고, '부가 음모 격파 후' 반응도 일반 격파와 같이 해결한다.
            foreach (Card a in scheme.Attachments.ToList())
            {
                scheme.Attachments.Remove(a);
                a.Host = null;
                ResetCard(a);
                if (a.Def != null && a.Def.Faction != Faction.Encounter)
                {
                    a.Zone = Zone.Discard;
                    (a.Owner != null && Players.Contains(a.Owner) ? a.Owner.Discard : owner.Discard).Add(a);
                }
                else ToEncounterDiscard(a);
            }
            SideSchemes.Remove(scheme);
            ResetCard(scheme);
            scheme.Zone = Zone.Discard;
            if (owner != null) owner.Discard.Add(scheme);
            Card env = NewCard(pair[1]);
            env.Zone = Zone.Play;
            env.Counters = 1;
            if (!Play.Contains(env)) Play.Add(env);
            Say($"'{scheme.Name}' 격파 — 뒤집어 환경 {Josa.QEul(env.Name)} 플레이에 놓습니다. (다음 시나리오까지 이어집니다)");
            Ui.Animate(AnimKind.Banner, null, env.Name + " 획득!");
            if (W72InCampaign && Progress != null && !_w72EarnedThisGame.Contains(pair[1]))
                _w72EarnedThisGame.Add(pair[1]);
            W71AfterSideSchemeDefeated(scheme, defeatCredit, via);   // 케이블 준비 등 '부가 음모를 격파한 뒤' 반응
            Ui.Refresh();
            return true;
        }

        /// <summary>캠페인 환경이 플레이 영역에 있는가(환경은 공용 Play 목록에 놓인다).</summary>
        public bool W72CampaignEnvInPlay(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            if (Play.Any(c => c != null && c.Def != null && c.Def.Code == code)) return true;
            foreach (PlayerState p in Players)
                if (p.Play.Any(c => c != null && c.Def != null && c.Def.Code == code)) return true;
            return false;
        }

        /// <summary>캠페인 환경의 상시 효과 — 기동 훈련 완료(이벤트 비용 -1).</summary>
        public int W72CampaignEventDiscount(CardDef def)
        {
            if (def == null || def.Kind != CardType.Event || def.Cost < 3) return 0;
            return W72CampaignEnvInPlay("40194b") ? 1 : 0;
        }

        /// <summary>방어 준비 완료 — 각 히어로 방어 +1.</summary>
        public int W72CampaignDefBonus()
        {
            return W72CampaignEnvInPlay("40195b") ? 1 : 0;
        }

        public int W72CampaignRetaliateBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            if (!W72CampaignEnvInPlay("40195b")) return 0;
            foreach (PlayerState p in Players)
                if (c == p.Identity) return 1;
            return 0;
        }


        // ══════════════════════════════════════════════════════ 캠페인 환경 행동 (40191b·40192b·40193b·40197)
        // 웨이브7 검수 — 전에는 환경 행동과 은신처(40197) 능력이 아예 구현돼 있지 않았다.

        private readonly HashSet<string> _w72SafehouseUse = new HashSet<string>();

        /// <summary>환경 행동으로 카운터 1개를 제거할 수 있는가.</summary>
        private bool W72SpendEnvCounter(Card env)
        {
            if (env == null || env.Def == null || env.Counters <= 0)
            {
                Say("환경에 제거할 카운터가 없습니다.");
                return false;
            }
            env.Counters--;
            return true;
        }

        /// <summary>40191b 은신처 확보 — 선 플레이어가 은신처(40197)를 자기 조종으로 플레이에 놓는다.</summary>
        public bool W72ActivateSafehouseEstablished(Card env)
        {
            if (Players.Count == 0) return false;
            PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
            if (first == null || first.Defeated) { Say("선 플레이어가 없습니다."); return false; }
            if (!W72SpendEnvCounter(env)) return false;
            Card safe = NewCard("40197");
            safe.Zone = Zone.Play;
            safe.Owner = first;
            first.Play.Add(safe);
            Say($"은신처 확보: {Josa.Iga(first.Label)} 은신처를 자기 조종으로 플레이에 놓습니다.");
            Ui.Animate(AnimKind.Banner, null, "은신처 확보!");
            Ui.Refresh();
            return true;
        }

        /// <summary>40192b 장비 완료 — 각 플레이어가 파우치(40196) 1장을 자기 덱에 섞는다.</summary>
        public bool W72ActivateGearedUp(Card env)
        {
            if (!W72SpendEnvCounter(env)) return false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                Card pouch = NewCard("40196");
                pouch.Zone = Zone.Deck;
                pouch.Owner = p;
                p.Deck.Add(pouch);
                Shuffle(p.Deck);
                Say($"장비 완료: {Josa.Iga(p.Label)} 파우치 1장을 덱에 섞습니다.");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>40193b 임무 준비 완료 — 각 플레이어가 덱·버린 더미에서 비용 2 이하 업그레이드를 찾아 플레이에 놓는다(아무 플레이어나 개시 가능).</summary>
        public bool W72ActivateMissionPrepped(Card env)
        {
            if (!W72SpendEnvCounter(env)) return false;
            ForEachPlayer(p =>
            {
                if (GameEnded) return;
                W71SearchPutIntoPlay("임무 준비 완료",
                    c => c.Def.Kind == CardType.Upgrade && c.Def.Cost >= 0 && c.Def.Cost <= 2, true);
                Shuffle(Deck);   // 찾지 못해도 탐색 뒤에는 섞는다
            });
            Ui.Refresh();
            return true;
        }

        /// <summary>40197 은신처 — 일상 행동: 아이덴티티 피해 2 회복 또는 카드 1장 뽑기. 아무 플레이어나, 플레이어당 라운드 1회.</summary>
        public bool W72ActivateSafehouse(Card safe)
        {
            PlayerState p = Active;
            if (p == null || p.Defeated || p.Identity == null) return false;
            if (Form != Form.AlterEgo)
            {
                Say("은신처는 일상 형태에서만 쓸 수 있습니다. (일상 행동)");
                return false;
            }
            string key = Round + ":" + Players.IndexOf(p);
            if (_w72SafehouseUse.Contains(key))
            {
                Say("은신처는 플레이어당 라운드에 1번만 쓸 수 있습니다.");
                return false;
            }
            var ask = new ChoicePrompt
            {
                Title = "은신처",
                PreviewCode = "40197",
                Message = "일상 행동 — 하나를 고르세요.",
                CancelLabel = "넘어간다"
            };
            ask.Add("아이덴티티 피해 2 회복");
            ask.Add("카드 1장 뽑기");
            int pick = Choose(ask);
            if (pick < 0 || pick >= ask.Options.Count) return false;
            _w72SafehouseUse.Add(key);
            if (pick == 0)
            {
                Heal(p.Identity, 2);
                Say($"은신처: {p.Label}의 아이덴티티가 피해 2점을 회복합니다.");
            }
            else
            {
                DrawToHand(1);
                Say($"은신처: {Josa.Iga(p.Label)} 카드 1장을 뽑습니다.");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>익스퍼트 캠페인의 마지막 시나리오(스트라이프) 패배 = 캠페인 패배(룰북 18쪽).</summary>
        public void W72OnCampaignDefeat()
        {
            if (!W72InCampaign || Progress == null || Scenario == null) return;
            W72Campaign camp = Progress.NeOf(Setup.HeroKey);
            if (camp.ExpertCampaign == true && Scenario.CampaignOrder == 5)
            {
                Say("익스퍼트 캠페인: 스트라이프에게 패배했습니다. 같은 시나리오부터 다시 도전할 수 있습니다.");
            }
        }

        /// <summary>캠페인 승리 기록 — RecordVictory 에서 부른다.</summary>
        private void W72RecordCampaignVictory()
        {
            if (!W72InCampaign || Progress == null || Scenario == null) return;
            try
            {
                W72Campaign camp = Progress.NeOf(Setup.HeroKey);
                int stage = camp.Stage;
                var marauders = new List<string>();
                int morlocks = 0;
                if (IsMorlockSiege)
                {
                    foreach (Card v in W72RoutedVillains)
                        if (v.Def != null) marauders.Add(v.Def.En);
                    morlocks = W72BoxAllPlay.Count(c => c.Def != null && c.Def.Code == "40079" && c.Owner != null);
                }
                int hopeDamage = W72Hope != null ? W72Hope.Damage : -1;
                var party = new List<int>();
                foreach (PlayerState p in Players)
                    party.Add(p.Identity != null && !p.Defeated ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0);
                int newStage = Progress.NeRecordVictory(Setup.HeroKey, Scenario, Math.Max(stage, Scenario.CampaignOrder),
                    _w72EarnedThisGame, marauders, morlocks, hopeDamage, party);
                Say($"캠페인 진행: {newStage}/5" + (newStage >= 5 ? " — 캠페인 완료!" : "")
                    + (marauders.Count > 0 ? $" · 격파한 약탈자 {marauders.Count}명" : "")
                    + (morlocks > 0 ? $" · 구한 몰록 {morlocks}명" : "")
                    + (hopeDamage >= 0 && (IsJuggernautScenario || IsSinisterScenario) ? $" · 호프 피해 {hopeDamage}" : ""));
                if (Progress.AutoSave)
                {
                    try { ProgressStore.Save(Progress); } catch { }
                }
            }
            catch (Exception ex) { Say("캠페인 기록 실패: " + ex.Message); }
        }
    }
}
