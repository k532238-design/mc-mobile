using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.0 Phase 3 — 다인 카드 136장(DUO_SPEC 4.3 A~H)의 **2인 처리**.
    ///
    /// 이 파일은 "각 플레이어 / 각 히어로 / 첫 번째 플레이어"가 걸린 카드의 2인 분기만 담는다.
    ///  · 모든 메서드는 <c>PlayerCount &gt; 1</c> 일 때만 호출된다(1인 경로는 기존 코드가 그대로 맡는다).
    ///  · 각 플레이어 효과는 <see cref="ForEachPlayer"/> 로 플레이어 순서대로, 그 플레이어를 Active 로 두고 처리한다
    ///    (카드 본문의 "you" 가 자동으로 그 플레이어가 되는 P2 설계).
    ///  · 처리했으면 true — 호출한 쪽은 기존 단일 플레이어 처리를 건너뛴다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════════ A. 각 플레이어 — 배반 카드

        /// <summary>2인 전용 "각 플레이어" 처리가 있는 배반 카드(4.3 A).</summary>
        public static readonly HashSet<string> DuoEachPlayerTreacheryCodes = new HashSet<string>
        {
            "01144a", "01144b", "01144c", "01169", "01174",
            "03030", "04057", "04147", "04106", "11028", "11029",
        };

        /// <summary>이 배반 카드를 2인 전용 처리기가 맡는가(호출 쪽이 다른 처리기를 건너뛰는 판단용).</summary>
        public bool DuoHandlesEachPlayerTreachery(Card c)
        {
            return c != null && PlayerCount > 1 && c.Def != null && DuoEachPlayerTreacheryCodes.Contains(c.Def.Code);
        }

        /// <summary>배반 카드의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachPlayerTreachery(Card c)
        {
            if (c == null || PlayerCount <= 1 || c.Def == null) return false;
            switch (c.Def.Code)
            {
                // ── 울트론: 각 플레이어가 덱 맨 위 카드를 뒷면 드론으로
                // v3.15.5 — 부스트 없는 중복 사본 01144 는 데이터에서 삭제(a·b·c 만 남는다).
                case "01144a":
                case "01144b":
                case "01144c":
                    Say($"{c.Name}: 각 플레이어가 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
                    ForEachPlayer(p => PutDroneIntoPlay(c.Name));
                    return true;

                case "01169": // 벌처의 계획 — 각자 무작위 1장 버리고, 서로 다른 자원 종류만큼 위협
                {
                    var kinds = new HashSet<string>();
                    ForEachPlayer(p =>
                    {
                        if (Hand.Count == 0) return;
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        DiscardFromHand(lost, "무작위 버리기");
                        foreach (string r in lost.Def.Res) kinds.Add(r);
                        Say($"벌처의 계획: {p.Label}이(가) {lost.Name}을(를) 버립니다.");
                    });
                    Say($"벌처의 계획: 서로 다른 자원 {kinds.Count}종 → 위협 {kinds.Count}");
                    if (kinds.Count > 0) PlaceThreat(MainScheme, kinds.Count, c.Name);
                    return true;
                }

                case "01174": // 전자기 반동 — 각자 덱 맨 위 5장, [energy] 1개당 피해 1
                    ForEachPlayer(p =>
                    {
                        int dmg = 0;
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        for (int i = 0; i < 5 && Deck.Count > 0; i++)
                        {
                            Card top = TopDiscardCandidate();
                            if (top == null) break;
                            // 원문 "for each printed [energy] resource" — 아이콘 개수를 센다.
                            dmg += top.Def.Res.Count(r => r == "energy");
                        }
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        Say($"전자기 반동: {p.Label}의 버린 [energy] 자원 {dmg}개 → 피해 {dmg}");
                        if (dmg > 0) HitIdentity(dmg, c.Name);
                    });
                    return true;

                // ── 하이드라 만세! (03030 · 04057 · 04147)
                case "03030":
                case "04057":
                case "04147":
                {
                    var attacked = new HashSet<PlayerState>();
                    foreach (Card m in Minions.Where(x => HasTrait(x, "Hydra") || (x.Def.Traits ?? "").Contains("하이드라")).ToList())
                    {
                        if (GameEnded) break;
                        PlayerState w = m.EngagedWith ?? Active;
                        if (w.Defeated) continue;
                        using (As(w))
                        {
                            if (Form != Form.Hero) continue;
                            Say($"하이드라 만세!: {m.Name}이(가) {w.Label}을(를) 공격합니다.");
                            // v3.15.19 — 기절·소진으로 공격이 일어나지 않으면 공격받은 것이 아니다.
                            if (!m.Stunned && !m.Exhausted) attacked.Add(w);
                            MinionAttack(m);
                        }
                    }
                    ForEachPlayer(p =>
                    {
                        if (attacked.Contains(p)) return;
                        Say($"하이드라 만세!: {p.Label}은(는) 공격받지 않아 [[하이드라]] 하수인을 찾습니다.");
                        // v3.15.19 — 조우 덱·버린 더미에서 [[하이드라]] 하수인을 찾아 고른다.
                        //  (전에는 코드 3종만 고정 순서로 찾고, 없으면 하이드라 병사를 새로 만들어 냈다.)
                        var candidates = EncounterDeck.Concat(EncounterDiscard)
                            .Where(x => x.Def.Kind == CardType.Minion && HasTrait(x, "Hydra")
                                        && !DuplicateUniqueInPlay(x)).ToList();
                        Card found = candidates.Count == 0 ? null
                            : candidates.Count == 1 ? candidates[0]
                            : PickSearchCandidate("하이드라 만세! — 교전 상태로 놓을 하이드라 하수인", candidates);
                        if (found == null)
                        {
                            Say("하이드라 만세!: 조우 덱·버린 더미에 [[하이드라]] 하수인이 없습니다.");
                            return;
                        }
                        EncounterDeck.Remove(found);
                        EncounterDiscard.Remove(found);
                        found.Zone = Zone.Play;
                        PutMinion(found, false);   // v3.15.8 — puts it into play
                    });
                    Shuffle(EncounterDeck);
                    return true;
                }

                case "04106": // 하이드라에게 쫓기다 — 히어로 형태인 각 플레이어 피해 1 + 무작위 1장 버리기
                    ApplyIncite(c);   // 웨이브2 재검사 — 2인 경로에서 선동 1이 빠져 있었다(1인 핸들러는 적용)
                    ForEachPlayer(p =>
                    {
                        if (Form != Form.Hero) return;
                        HitIdentity(1, c.Name);
                        if (Hand.Count > 0) DiscardFromHand(Hand[Rng.Next(Hand.Count)], "무작위 버리기");
                    });
                    return true;

                case "11028": // 시간 여행 전술 — 각자 자기 의무 카드 1장당 간접 피해 1
                    ForEachPlayer(p =>
                    {
                        int n = Play.Count(x => x.Def.Kind == CardType.Obligation)
                              + (Identity != null ? Identity.Attachments.Count(x => x.Def.Kind == CardType.Obligation) : 0);
                        if (n > 0) AssignDamage(n, c.Name);
                    });
                    return true;

                case "11029": // 과거의 음모 — 각 플레이어가 서로 다른 의무 카드를 찾아 공개
                {
                    // 구간12 판단3 — "different obligation"은 코드가 아니라 서로 다른 실물 카드 기준.
                    var taken = new HashSet<Card>();
                    ForEachPlayer(p =>
                    {
                        // 웨이브2 재검사 — 자기 히어로 의무(셋업에서 게임에서 제거됨)가 아니라
                        //  조우 덱·버린 더미의 의무 카드 중 서로 다른 것을 각자 고른다.
                        //  PickSearchCandidate는 취소 불가(강제 탐색).
                        var cands = EncounterDeck.Concat(EncounterDiscard)
                            .Where(x => x.Def.Kind == CardType.Obligation && !taken.Contains(x)).ToList();
                        Card ob = cands.Count == 0 ? null : cands.Count == 1 ? cands[0]
                            : PickSearchCandidate("과거의 음모 — 공개할 의무 카드", cands);
                        if (ob == null) return;
                        taken.Add(ob);
                        EncounterDeck.Remove(ob); EncounterDiscard.Remove(ob);
                        Say($"과거의 음모: {p.Label}이(가) 의무 '{ob.Name}'을(를) 공개합니다.");
                        ob.Zone = Zone.EncounterDeck;
                        BeginRevealScope();
                        try { ResolveEncounter(ob); }
                        finally { EndRevealScope(); }
                    });
                    Shuffle(EncounterDeck);
                    return true;
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════════════════ A. 각 플레이어 — 부가 음모

        /// <summary>부가 음모가 플레이에 놓인 뒤의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        /// <remarks>이 switch 의 카드는 모두 '공개될 때' 문구다 — v3.15.8 부터 공개 배치가 아니면 처리하지 않는다.</remarks>
        public bool DuoEachPlayerSideScheme(Card s, bool isRevealed = true)
        {
            if (s == null || PlayerCount <= 1 || s.Def == null) return false;
            if (!isRevealed) return false;
            switch (s.Def.Code)
            {
                case "01148": // 드론 공장 — 각자 드론 1명, 플레이 영역의 드론 수만큼 위협
                    ForEachPlayer(p => PutDroneIntoPlay("드론 공장"));
                    // 원문 "for each [[Drone]] minion in play" — 고급 울트론 드론(01143)도 센다.
                    int drones = DroneCountInPlay();
                    Say($"드론 공장: 드론 {drones}명 → 위협 +{drones}");
                    // 코어 검수 B — 2인 경로도 위협 방지 난입 창이 열리도록 PlaceThreat 경유(0이면 무동작).
                    PlaceThreat(s, drones, "드론 공장");
                    return true;

                case "01149": // 침투형 AI — 각자 덱 맨 위 3장
                    ForEachPlayer(p =>
                    {
                        Say($"침투형 AI: {p.Label}의 덱 맨 위 3장을 버립니다.");
                        DiscardTopCards(3, "침투형 AI");
                    });
                    return true;

                case "01150": // 울트론의 명령 — 첫 번째 플레이어가 2장
                {
                    PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                    Say($"울트론의 명령: 첫 번째 플레이어({first.Label})가 덱 맨 위 2장을 드론으로 놓습니다.");
                    using (As(first))
                    {
                        PutDroneIntoPlay("울트론의 명령");
                        PutDroneIntoPlay("울트론의 명령");
                    }
                    return true;
                }

                case "01151": // 습격 — 각자 위협 2 또는 히어로 피해 3
                    ForEachPlayer(p =>
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = s.Name + " — " + p.Label,
                            Message = "이 음모에 위협 2를 놓거나, 당신의 히어로에게 피해 3점을 받습니다.",
                            PreviewCode = s.Def.Code,
                            Cancelable = false,
                            PlayerIndex = p.Index,
                            PlayerLabel = p.Label
                        };
                        // 코어 재검사 — 일상 형태에서는 "deal 3 damage to their hero"를 고를 수 없다.
                        bool heroForm = Form == Form.Hero;
                        prompt.Add("이 음모에 위협 2를 놓는다");
                        prompt.Add("히어로가 피해 3점을 받는다", null, heroForm ? null : "일상 형태에서는 고를 수 없습니다", heroForm);
                        int pick = Choose(prompt);
                        if (heroForm && pick == 1) HitIdentity(3, "습격");
                        // 코어 검수 B — 플레이어마다 별도 배치라 그때마다 PlaceThreat 경유(난입 창).
                        else { Say($"{p.Label}: 습격 위협 2 추가"); PlaceThreat(s, 2, "습격"); }
                    });
                    return true;

                case "01166": // 고속도로 강도 — 각자 손에서 무작위 1장을 이 음모에 뒷면으로
                    ForEachPlayer(p =>
                    {
                        if (Hand.Count == 0) return;
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        Hand.Remove(lost);
                        lost.Zone = Zone.SetAside;
                        lost.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                        lost.Host = s;
                        lost.Owner = p;   // 격파될 때 주인의 손으로 돌아간다(원문 "its owner's hand")
                        s.Attachments.Add(lost);
                        Say($"{p.Label}: 고속도로 강도 — '{lost.Name}'을(를) 뒷면으로 이 음모에 놓습니다.");
                    });
                    return true;

                case "02046": // 방해 공작 — 각자 [mental][physical] 또는 위협 2
                    ForEachPlayer(p =>
                    {
                        var req = new PaymentRequest
                        {
                            Title = "방해 공작 — " + p.Label,
                            Message = "[mental] [physical] 자원을 소비하지 않으면 이곳에 위협 2를 놓습니다.",
                            Card = s.Def,
                            Cost = 2,
                            RequireMix = "mp",
                            CancelLabel = "자원을 쓰지 않는다"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
                        {
                            Say($"{p.Label}: 방해 공작 — 위협 2 추가");
                            // 웨이브1 검수 — 2인 경로도 플레이어마다 위협 방지 난입 창이 열리도록 PlaceThreat 경유.
                            PlaceThreat(s, 2, "방해 공작");
                        }
                        else ApplyPayment(pay, 2);
                    });
                    return true;

                case "03027": // 암살조 — 플레이어 순서로 각자 조우 덱 1장 버리고 아이콘만큼 피해
                    ForEachPlayer(p =>
                    {
                        int icons = 0;
                        Card top = TopEncounter();
                        if (top != null)
                        {
                            icons = top.Def.Boost;
                            ToEncounterDiscard(top);
                            Say($"암살조: {p.Label} — 조우 덱에서 {top.Name}을(를) 버립니다. (부스트 {icons})");
                        }
                        if (icons > 0) HitIdentity(icons, "암살조");
                    });
                    return true;

                case "04091": // 눈사태! — 각자 [energy] 또는 간접 피해 2(지연 5+면 3)
                    ForEachPlayer(p =>
                    {
                        var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
                        int dmg = (MainScheme != null && MainScheme.Counters >= 5) ? 3 : 2;
                        var prompt = new ChoicePrompt
                        {
                            Title = s.Def.Ko + " — " + p.Label,
                            Message = $"[energy] 자원 1개를 소비하거나 간접 피해 {dmg}점을 받습니다.",
                            PreviewCode = s.Def.Code,
                            Cancelable = false,
                            PlayerIndex = p.Index,
                            PlayerLabel = p.Label
                        };
                        prompt.Add("자원을 소비한다", "pay", null, energy.Count > 0);
                        prompt.Add($"간접 피해 {dmg}점을 받는다", "damage");
                        int pick = Choose(prompt);
                        if (pick == 0 && energy.Count > 0)
                        {
                            var req = new PaymentRequest { Title = s.Def.Ko, Card = s.Def, Cost = 1, RequireMix = "e", CancelLabel = "취소" };
                            req.Options.AddRange(energy);
                            PaymentResult pay = Ui.Pay(req);
                            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) AssignDamage(dmg, s.Name);
                            else ApplyPayment(pay, 1);
                        }
                        else AssignDamage(dmg, s.Name);
                    });
                    return true;

                case "04122": // 하이드라 감옥 — 각자 영웅 전용 동료 1장을 아래에 뒷면으로
                    ForEachPlayer(p =>
                    {
                        // 웨이브2 재검사 — 탐색은 그 플레이어가 고른다(전에는 첫 장 고정).
                        var pool = Deck.Concat(Discard).Concat(Hand)
                            .Where(c => c.Def.Kind == CardType.Ally && DeckRules.IsHeroSpecific(c.Def)).ToList();
                        Card ally = pool.Count == 0 ? null
                            : pool.Count == 1 ? pool[0]
                            : PickSearchCandidate("하이드라 감옥 — 영웅 전용 동료", pool);
                        if (ally == null) { Shuffle(Deck); return; }   // v3.15.18 — 04122 탐색(RRG p.39)
                        Deck.Remove(ally); Discard.Remove(ally); Hand.Remove(ally);
                        ally.Zone = Zone.Play;
                        ally.FaceDown = true;   // 봇 검수(2026-12-15) — 음모 아래 뒷면 포로 동료
                        ally.Host = s;
                        ally.Owner = p;   // 웨이브2 재검사 — 격파될 때 소유자의 손으로 돌아간다
                        s.Attachments.Add(ally);
                        if (ally.Def.Cost > 0) PlaceThreat(s, ally.Def.Cost, s.Name);   // X는 총 비용 그대로(최소 1 아님)
                        Say($"{p.Label}: 하이드라 감옥 — {ally.Name}을(를) 아래에 뒷면으로 놓고 위협 {ally.Def.Cost} (총 {s.Threat})");
                        Shuffle(Deck);   // v3.15.18 — 04122 탐색(RRG p.39)
                    });
                    return true;

                case "04144": // 대혼란 — 각자 덱 맨 위 5장, 서로 다른 자원 아이콘 종류당 위협 1
                    ForEachPlayer(p =>
                    {
                        var types = new HashSet<string>();
                        // 전수조사 구간7 — 버리는 도중 덱이 비면 재순환+뒷면 조우까지 하고 중단.
                        if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        int dumped = 0;
                        for (int i = 0; i < 5 && Deck.Count > 0; i++)
                        {
                            Card c = TopDiscardCandidate();
                            if (c == null) break;
                            dumped++;
                            foreach (string r in c.Def.Res) types.Add(r);
                            Say($"{p.Label}: 대혼란 — 덱 맨 위 '{c.Name}'을(를) 버립니다.");
                        }
                        if (dumped > 0 && Deck.Count == 0) RefillPlayerDeckIfEmpty();
                        if (types.Count > 0) PlaceThreat(s, types.Count, s.Name);
                        Say($"{p.Label}: 대혼란 — 서로 다른 자원 {types.Count}종 → 위협 +{types.Count} (총 {s.Threat})");
                    });
                    // 웨이브2 재검사 — 위협이 0이면 부가 음모는 격파된다(RRG Defeat).
                    if (s.Threat <= 0) CompleteSideSchemePublic(s);
                    return true;

                case "05026": // 제너레이션 와이? — 플레이 영역의 동료·페르소나 수만큼 각자의 덱 맨 위
                {
                    int n = AllPlay.Count(c => c.Def.Kind == CardType.Ally)
                          + AllPlay.Count(c => c.Def.Kind == CardType.Support && (c.Def.Traits ?? "").Contains("Persona"));
                    ForEachPlayer(p =>
                    {
                        Say($"제너레이션 와이?: 동료·페르소나 서포트 {n}장 → {p.Label}의 덱 맨 위 {n}장을 버립니다.");
                        DiscardTopCards(n, "제너레이션 와이?");
                    });
                    return true;
                }

                case "11022": // 오염된 시간의 흐름 — 각자 무작위 1장 버리기 또는 위협 2
                    ForEachPlayer(p =>
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = s.Name + " — " + p.Label,
                            Message = "손패에서 무작위 카드 1장을 버리거나, 이 음모에 위협 2를 놓습니다.",
                            PreviewCode = s.Def.Code,
                            Cancelable = false,
                            PlayerIndex = p.Index,
                            PlayerLabel = p.Label
                        };
                        prompt.Add("무작위 카드 1장을 버린다");
                        prompt.Add("이 음모에 위협 2를 놓는다");
                        if (Choose(prompt) == 0 && Hand.Count > 0) DiscardFromHand(Hand[Rng.Next(Hand.Count)], "무작위 버리기");
                        else PlaceThreat(s, 2, s.Name);
                    });
                    return true;
            }
            return false;
        }

        /// <summary>부가 음모가 격파된 뒤의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachPlayerSideSchemeDefeated(Card s)
        {
            if (s == null || PlayerCount <= 1 || s.Def == null) return false;
            switch (s.Def.Code)
            {
                case "02028": // 압도 — 플레이어 순서로 각자 조우 덱 2장 → 고블린 하수인과 교전
                    ForEachPlayer(p =>
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            if (GameEnded) break;
                            DiscardTopEncounterForGoblin("압도");
                        }
                    });
                    return true;

                case "02041": // 전력 흡수 — 조우 2장 버리고, 아이콘 수만큼 각자 자원 카드 버리기
                {
                    int icons = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        Card top = TopEncounter();
                        if (top == null) break;
                        icons += top.Def.Boost;
                        ToEncounterDiscard(top);
                    }
                    Say($"전력 흡수: 버린 조우 카드의 부스트 아이콘 {icons}개");
                    ForEachPlayer(p =>
                    {
                        for (int i = 0; i < icons; i++)
                        {
                            var res = Hand.Where(h => h.Def.Res.Count > 0).ToList();
                            if (res.Count == 0) { Say($"전력 흡수: {p.Label}이(가) 버릴 자원 카드가 없습니다."); break; }
                            Card drop = PickCharacter("전력 흡수 — 버릴 자원 카드", res, true);
                            if (drop == null) break;
                            DiscardFromHand(drop);
                        }
                    });
                    return true;
                }

                case "04142": // 과거 말살 — 각자 버린 더미에서 최대 3장을 골라 덱에 섞는다
                    // 웨이브2 재검사 — 원문 "chooses up to 3 cards": 전에는 버린 더미
                    //  앞 3장을 선택 없이 가져갔다(1인 핸들러는 선택식이었다).
                    ForEachPlayer(p =>
                    {
                        int taken = 0;
                        while (taken < 3 && Discard.Count > 0)
                        {
                            var pool = Discard.ToList();
                            var prompt = new ChoicePrompt
                            {
                                Title = "과거 말살 — " + p.Label,
                                Message = $"덱에 섞을 카드를 고르세요. ({taken}/3)",
                                PreviewCode = s.Def.Code,
                                CancelLabel = "그만 고른다",
                                PlayerIndex = p.Index,
                                PlayerLabel = p.Label
                            };
                            foreach (Card c in pool) prompt.Add(c.Name, c);
                            int pick = Choose(prompt);
                            if (pick < 0 || pick >= pool.Count) break;
                            Card chosen = pool[pick];
                            Discard.Remove(chosen);
                            ResetCard(chosen);
                            chosen.Zone = Zone.Deck;
                            Deck.Add(chosen);
                            taken++;
                            Say($"과거 말살: {p.Label} — '{chosen.Name}'을(를) 덱에 섞습니다.");
                        }
                        Shuffle(Deck);
                        if (taken == 0) Say($"과거 말살: {p.Label} — 고른 카드가 없습니다.");
                    });
                    return true;

                case "04154": // 하이드라 순찰 — 각자 [[하이드라]] 하수인을 찾아 교전
                    // 웨이브2 재검사 — 전에는 연산자 우선순위 때문에 하수인이 아닌
                    //  [[하이드라]] 특성 카드가 뽑힐 수 있었고, 선택도 없었다.
                    //  1인 핸들러와 같은 탐색(Wave2SearchEncounter)으로 맞춘다.
                    ForEachPlayer(p =>
                    {
                        Card m = Wave2SearchEncounter("하이드라 순찰 — 하이드라 하수인",
                            d => d.Kind == CardType.Minion && TraitsContain(d.Traits, "Hydra"));
                        if (m == null) { Say($"하이드라 순찰: {p.Label}이(가) 찾을 [[하이드라]] 하수인이 없습니다."); return; }
                        PutMinion(m, false);   // v3.15.8 — puts it into play
                    });
                    Shuffle(EncounterDeck);
                    return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════════════════ A. 각 플레이어 — 빌런 공개

        /// <summary>2인 전용 "각 플레이어" 효과가 있는 빌런 공개 카드(4.3 A).</summary>
        /// <remarks>
        /// v2.5 — 11013(캉의 분노 4B)을 이 집합에서 뺐다. 11013 은 **메인 음모** 카드라 빌런 공개
        /// (`OnVillainRevealed`)로는 절대 오지 않는다(같은 본문이 아래 `DuoEachPlayerMainSchemeRevealed` 에
        /// 살아 있다) — 중복만 지운 것이고 동작은 그대로다.
        /// </remarks>
        public static readonly HashSet<string> DuoEachPlayerVillainCodes = new HashSet<string>
        {
            "02001b", "02002b", "02003b", "02015", "02016", "04077",
            "04094", "04095", "04111", "04126", "04127",
        };

        /// <summary>빌런이 공개될 때의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachPlayerVillainReveal(Card v)
        {
            if (v == null || PlayerCount <= 1 || v.Def == null) return false;
            switch (v.Def.Code)
            {
                case "02001b": // 그린 고블린 (I) — 히어로 형태인 각 플레이어에게 간접 피해 3
                    Say("그린 고블린 (I) 공개: 히어로 형태인 각 플레이어에게 간접 피해 3");
                    ForEachPlayer(p => { if (Form == Form.Hero) AssignDamage(3, v.Name); });
                    return true;
                case "02002b": // 간접 피해 3 (형태 무관)
                    Say("그린 고블린 (II) 공개: 각 플레이어에게 간접 피해 3");
                    ForEachPlayer(p => AssignDamage(3, v.Name));
                    return true;
                case "02003b": // 피해 4
                    Say("그린 고블린 (III) 공개: 각 플레이어에게 피해 4");
                    ForEachPlayer(p => HitIdentity(4, v.Name));
                    return true;

                case "02015": // 각 플레이어에게 조우 카드 2장
                case "02016": // 3장
                {
                    int n = v.Def.Code == "02016" ? 3 : 2;
                    // "Deal ... encounter cards" — 즉시 공개가 아니라 뒷면으로 받는다(RRG Deal).
                    Say($"{v.Name} 공개: 각 플레이어에게 뒷면 조우 카드 {n}장");
                    ForEachPlayer(p =>
                    {
                        for (int i = 0; i < n; i++)
                            Wave3GiveFacedownEncounter(p, v.Def.Ko);
                    });
                    return true;
                }

                case "04077": // 업소빙 맨 (II) — 초흡수 능력이 있을 때 각 플레이어에게 1장
                {
                    Card super = SideSchemes.FirstOrDefault(x => x.Def.Code == "04092");
                    if (super != null)
                    {
                        // 웨이브2 재검사 — "deal 1 encounter card to each player"는 뒷면 지급이다(즉시 공개 아님).
                        Say("업소빙 맨 (II) 공개: 각 플레이어에게 뒷면 조우 카드 1장");
                        ForEachPlayer(p => Wave3GiveFacedownEncounter(p, v.Def.Ko));
                    }
                    else
                    {
                        super = TakeFromEncounter("04092");
                        Shuffle(EncounterDeck);   // v3.15.18 — 04077 탐색(RRG p.39)
                        if (super != null) PutSideScheme(super, "업소빙 맨 (II)");
                    }
                    RefreshEnvironmentTraits();
                    return true;
                }

                case "04094": // 태스크마스터 (II)
                case "04095": // 태스크마스터 (III)
                case "04126": // 레드 스컬 (II)
                case "04127": // 레드 스컬 (III)
                    // 웨이브2 재검사 — "Deal each player an encounter card"는 뒷면 배분(RRG DEAL).
                    Say($"{v.Name} 공개: 각 플레이어에게 뒷면 조우 카드 1장");
                    ForEachPlayer(p => Wave3GiveFacedownEncounter(p, v.Def.Ko));
                    return true;

                case "04111": // 졸라 (III) — 각자 하수인 1장을 찾아 공개
                    ForEachPlayer(p =>
                    {
                        // 웨이브2 재검사 — 탐색은 각 플레이어가 고른다(전에는 첫 하수인 고정, 1인과 불일치).
                        Card m = Wave2SearchEncounter("졸라 (III) — 하수인 찾기", d => d.Kind == CardType.Minion);
                        if (m == null) { Say($"졸라 (III): {p.Label}이(가) 찾을 하수인이 없습니다."); return; }
                        m.Zone = Zone.EncounterDeck;
                        Say($"졸라 (III): {p.Label}이(가) 하수인 '{m.Name}'을(를) 찾아 공개합니다.");
                        // v3.15.18 — 공개 유사 경로(F, RRG v1.8 p.38 REVEAL): 카드 본문이 "공개"라
                        //   직접 ResolveEncounter()로 여는 공개에도 스코프를 열어, 이 공개의 반응이
                        //   공개 1~4단계가 끝날 때까지 대기하게 한다. 이미 공개 중이면 중첩돼
                        //   바깥 공개가 끝날 때 함께 플러시된다.
                        BeginRevealScope();
                        try { ResolveEncounter(m); }
                        finally { EndRevealScope(); }
                    });
                    Shuffle(EncounterDeck);
                    return true;

            }
            return false;
        }

        // ══════════════════════════════════════════════════════════ A. 각 플레이어 — 메인 음모

        /// <summary>메인 음모가 공개될 때의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachPlayerMainSchemeRevealed(Card s)
        {
            if (s == null || PlayerCount <= 1 || s.Def == null) return false;
            switch (s.Def.Code)
            {
                case "01137b": // 진홍색 두건 (1B)
                    Say("진홍색 두건 (1B): 각 플레이어가 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
                    ForEachPlayer(p => PutDroneIntoPlay(s.Name));
                    return true;

                case "01138a": // NORAD 공격 (2A)
                    Say("NORAD 공격 (2A): 각 플레이어가 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
                    ForEachPlayer(p => PutDroneIntoPlay(s.Name));
                    return true;

                case "01139a": // 종말의 카운트다운 (3A)
                    Say("종말의 카운트다운 (3A): 각 플레이어가 덱 맨 위 카드를 뒷면 드론으로 놓습니다.");
                    ForEachPlayer(p => PutDroneIntoPlay(s.Name));
                    return true;

                case "04096":  // 히어로 사냥 (1B)
                case "04096b": // 히어로 사냥 (1A)
                    Say($"{s.Name}: 빌런 단계 1단계 뒤, 히어로 형태인 각 플레이어가 위협 1 또는 피해 1을 고릅니다.");
                    return true;   // 실제 선택은 빌런 페이즈 1단계 뒤(DuoVillainPhaseStepOne)에 처리한다.

                case "11007": // 캉의 도래 (1B) — 셋업·시작 위협 뒤 뒷면 지급(V192KangRevealMainScheme1B)
                case "11007a":
                    return true;

                case "11008a": // 시간의 지배자 (2A) — 구간11 판단6: 실제 경로(V192KangVillainDefeatedNow)와 통일
                    // 부가 음모 1장마다 2B에 가속 토큰 1개를 놓고 모든 부가 음모를 버린다.
                    // 기존 메인 가속도 2B로 옮겨 3B 위협에 더해지지 않게 한다.
                    Kang2BInPlay = true;
                    Kang2BAccel += MainAccel; MainAccel = 0;
                    var kangSide = SideSchemes.Where(s => s.Def == null || s.Def.Kind != CardType.MainScheme).ToList();
                    int kangAccel = kangSide.Count;
                    foreach (Card ss in kangSide)
                    {
                        SideSchemes.Remove(ss);
                        ToEncounterDiscard(ss);
                    }
                    Kang2BAccel += kangAccel;
                    Say($"시간의 지배자 (2A): 부가 음모 {kangAccel}장을 버리고 2B에 가속 카운터 {kangAccel}개를 놓습니다. (2B 가속 합계 {Kang2BAccel})");
                    ForEachPlayer(p => Say($"시간의 지배자: {p.Label}이(가) 자기 3A를 공개합니다."));
                    return true;

                case "02004":
                case "02004b": // 적대적 인수 (1B) — 완료 시 처리(아래 Completed)
                    return false;

                case "01116b": // 지하 거래 (1B) — 하수인이 나올 때까지 버리고, 첫 번째 플레이어와 교전
                case "01117a": // 비밀 회동 (2A)
                {
                    Card m = null;
                    int guard = 0;
                    while (guard++ < 60 && EncounterDeck.Count > 0)
                    {
                        Card top = TopEncounter();
                        if (top == null) break;
                        if (top.Def.Kind == CardType.Minion) { m = top; break; }
                        ToEncounterDiscard(top);
                    }
                    if (m != null)
                    {
                        EncounterDeck.Remove(m);
                        PutMinionForFirstPlayer(m, false);   // 구간3 — 01116b/01117a put into play, 공개 아님
                    }
                    // v3.15.21 (결정 7) — 하수인을 찾기 전에 덱이 비면 재섞기 + 가속 토큰 1개.
                    else ResetEncounterDeckIfEmpty();
                    return true;
                }

                case "11013": // 캉의 분노 (4B) — 각자 자기 네메시스 하수인
                    Say("캉의 분노: 각 플레이어가 자기 네메시스 하수인을 소환합니다.");
                    ForEachPlayer(p =>
                    {
                        string code = p.HeroDeck != null ? p.HeroDeck.NemesisMinion : null;
                        if (string.IsNullOrEmpty(code)) return;
                        if (Minions.Any(m => m.Def.Code == code)) return;
                        Card m = TakeFromEncounter(code) ?? SetAside.FirstOrDefault(x => x.Def.Code == code);
                        if (m == null) return;
                        SetAside.Remove(m); EncounterDeck.Remove(m);
                        Say($"캉의 분노: {p.Label}의 네메시스 '{m.Name}' 소환.");
                        PutMinion(m, false);   // v3.15.8 — puts it into play, engaged with them
                    });
                    Shuffle(EncounterDeck);   // v3.15.18 — 11013 탐색(RRG p.39)
                    return true;
            }
            return false;
        }

        /// <summary>메인 음모 '완료될 때'의 "각 플레이어" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachPlayerMainSchemeCompleted(string completed)
        {
            if (string.IsNullOrEmpty(completed) || PlayerCount <= 1) return false;
            switch (completed)
            {
                case "02004":
                case "02004b":
                {
                    // 완료될 때: 먼저 범죄 조직에 플레이어당 악명 1개를 놓고, 그 총수만큼 각자 버린다.
                    AddInfamy(PlayerCount);
                    int infamy = Math.Max(0, Infamy);
                    Say($"적대적 인수 완료: 각 플레이어의 덱 맨 위 카드를 악명 {infamy}개만큼 버립니다.");
                    // 구간4 — DrawCard는 손패에 넣으므로 쓰면 안 된다(손패·버린 더미 중복).
                    // 1인 경로와 같은 공용 덱 위 버리기를 각 플레이어 기준으로 쓴다.
                    ForEachPlayer(p => DiscardTopCards(infamy, "적대적 인수 (1B)"));
                    return true;
                }
                case "02017":
                case "02017b": // 뮤타젠 방출 (1B) — 고블린과 교전 중이 아닌 각 플레이어
                    // v3.13.3 — 3장은 버리기만 하고, 버린 첫 [[고블린]] 하수인 1장만 그 플레이어와 교전한다.
                    ForEachPlayer(p => ResolveMutagenFormulaDiscard("뮤타젠 방출"));
                    return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════════════════ A · F. 빌런 페이즈 1단계 뒤

        /// <summary>빌런 페이즈 1단계 직후의 "각 플레이어" 강제 반응(2인) — 04096 · 04112 · 07001.</summary>
        public bool DuoVillainPhaseStepOne()
        {
            if (PlayerCount <= 1 || GameEnded || MainScheme == null) return false;
            string code = MainScheme.Def.Code;
            switch (code)
            {
                case "04096":
                case "04096b": // 히어로 사냥 — 히어로 형태인 각 플레이어가 위협 1 또는 피해 1
                    ForEachPlayer(p =>
                    {
                        if (Form != Form.Hero) return;
                        var prompt = new ChoicePrompt
                        {
                            Title = MainScheme.Name + " — " + p.Label,
                            Message = "이곳에 위협 1을 놓거나 피해 1점을 받습니다.",
                            PreviewCode = code,
                            Cancelable = false,
                            PlayerIndex = p.Index,
                            PlayerLabel = p.Label
                        };
                        prompt.Add("이곳에 위협 1을 놓는다");
                        prompt.Add("피해 1점을 받는다");
                        if (Choose(prompt) == 0) PlaceThreat(MainScheme, 1, MainScheme.Name);
                        else HitIdentity(1, MainScheme.Name);
                    });
                    return true;

                case "04112":
                case "04112b":
                case "04113":
                case "04113b": // 졸라 — 실험 카운터 1개, 3개 이상이면 첫 번째 플레이어와 교전
                {
                    MainScheme.Counters += 1;
                    Say($"{MainScheme.Name}: 실험 카운터 +1 (총 {MainScheme.Counters})");
                    if (MainScheme.Counters < 3) return true;
                    PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                    Card m = null;
                    int guard = 0;
                    while (guard++ < 40 && EncounterDeck.Count > 0)
                    {
                        Card top = TopEncounter();
                        if (top == null) break;
                        if (top.Def.Kind == CardType.Minion) { m = top; break; }
                        ToEncounterDiscard(top);
                    }
                    if (m != null)
                    {
                        // 결정 10 — 하수인을 놓을 때만 실험 카운터 3개를 제거한다.
                        MainScheme.Counters = Math.Max(0, MainScheme.Counters - 3);
                        EncounterDeck.Remove(m);
                        m.Zone = Zone.Play;
                        using (As(first)) PutMinion(m, false);   // v3.15.8 — put that minion into play
                        Say($"{MainScheme.Name}: 하수인 '{m.Name}'이(가) 첫 번째 플레이어({first.Label})와 교전합니다.");
                    }
                    else { Say($"{MainScheme.Name}: 하수인을 찾지 못해 플레이에 놓지 않습니다. (실험 카운터 유지)"); ResetEncounterDeckIfEmpty(); }
                    return true;
                }

                case "07001":
                case "07001b": // 탈옥 — 각 부가 음모에 위협 1, 활성 카운터 이동
                    if (IsWreckingCrew)
                    {
                        PlaceThreatOnEachSideScheme(1, "탈옥");   // 구간9 근사 — 각 부가 음모 전부
                        MoveActiveCrewToMostThreat("탈옥");
                        return true;
                    }
                    foreach (Card ss in SideSchemes.ToList()) PlaceThreat(ss, 1, "탈옥");
                    return true;

                case "01138b": // NORAD 공격 (2B) — 각 플레이어가 위협 2 또는 드론
                    if (!StepOneThreatPlaced) return true;   // v3.12.1 — 1단계 위협이 방지되었으면 발동하지 않는다
                    ForEachPlayer(p =>
                    {
                        var prompt = new ChoicePrompt
                        {
                            Title = "NORAD 공격 (2B) — " + p.Label,
                            Message = "이곳에 위협 2를 놓거나, 덱 맨 위 카드를 뒷면 드론으로 놓습니다.",
                            PreviewCode = "01138b",
                            Cancelable = false,
                            PlayerIndex = p.Index,
                            PlayerLabel = p.Label
                        };
                        prompt.Add("이 음모에 위협 2를 놓는다");
                        prompt.Add("덱 맨 위 카드를 뒷면 드론으로 놓는다");
                        if (Choose(prompt) == 0) PlaceThreat(MainScheme, 2, "NORAD 공격 (2B)");
                        else PutDroneIntoPlay("NORAD 공격 (2B)");
                    });
                    return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════════════════ A. 각 히어로 · 하수인

        /// <summary>하수인이 플레이에 들어온 뒤의 "각 히어로" 효과(2인). 처리했으면 true.</summary>
        public bool DuoEachHeroMinionEnter(Card m, bool isRevealed = true)
        {
            // 웨이브2 재검사 — 14026 아발란체는 "각 플레이어"라 1인에서도 발동한다.
            if (m == null || m.Def == null || (PlayerCount <= 1 && m.Def.Code != "14026")) return false;
            switch (m.Def.Code)
            {
                case "04130": // 잠자는 자 — 첫 번째 플레이어와 교전
                {
                    PlayerState first = Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))];
                    if (m.EngagedWith != first)
                    {
                        m.EngagedWith = first;
                        Say($"잠자는 자: 첫 번째 플레이어({first.Label})와(와) 교전합니다.");
                    }
                    return false;   // 나머지 공개 처리는 기존 경로가 계속한다.
                }
                case "14026": // 아발란체 — 각 플레이어가 간접 피해 2 또는 아이덴티티 소진
                    // 웨이브2 결정(47) — 텍스트 순 발동: 선동 2(키워드, OnWave2MinionEnter의
                    //   ApplyIncite)가 먼저 해결되고, 그 뒤 이 '공개될 때'가 해결된다. 현재 순서 확인.
                    if (!isRevealed) return false;   // v3.15.8 — '공개될 때' 문구다
                    Say("아발란체: 각 플레이어가 간접 피해 2를 받거나 아이덴티티를 소진합니다.");
                    // 웨이브2 재검사 — 선 플레이어부터 플레이어 순서로 해결한다.
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (GameEnded) break;
                        using (As(p))
                        {
                            bool canExhaust = Identity != null && !Identity.Exhausted;
                            var prompt = new ChoicePrompt
                            {
                                Title = "아발란체 — " + p.Label,
                                Message = "간접 피해 2를 받거나, 아이덴티티를 소진합니다.",
                                PreviewCode = "14026",
                                Cancelable = false,
                                PlayerIndex = p.Index,
                                PlayerLabel = p.Label
                            };
                            prompt.Add("간접 피해 2를 받는다");
                            // 이미 소진됐으면 소진 선택지는 아무 효과가 없어 고를 수 없다.
                            prompt.Add("아이덴티티를 소진한다", null,
                                canExhaust ? null : "이미 소진되어 고를 수 없습니다", canExhaust);
                            int pick = Choose(prompt);
                            if (pick == 1 && canExhaust) Identity.Exhausted = true;
                            else AssignDamage(2, "아발란체");
                        }
                    }
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 휠윈드(01130)의 "당신을 공격할 때 다른 각 히어로에게도" — 2인에서는 다른 플레이어 1명에게도 공격을 처리한다.
        /// (부스트 "각 히어로에게 피해 1"은 ResolveBoostEffects 가 플레이어 루프로 처리한다.)
        /// </summary>
        public void DuoWhirlwindExtraAttack(Card attacker, PlayerState defender, int atk = -1)
        {
            if (attacker == null || PlayerCount <= 1 || GameEnded) return;
            if (!Minions.Contains(attacker) || attacker.Damage >= attacker.MaxHp) return;
            PlayerState other = OtherPlayer(defender ?? Active);
            if (other == null || other == (defender ?? Active) || other.Defeated) return;
            using (As(other))
            {
                // 원문 "each other hero" — 일상 형태면 히어로가 플레이 영역에 없어 공격을 처리하지 않는다.
                if (Form != Form.Hero)
                {
                    Say($"휠윈드: {other.Label}은(는) 일상 형태라 공격을 처리하지 않습니다.");
                    return;
                }
                Say($"휠윈드: 다른 히어로 {other.Label}에게도 공격을 처리합니다.");
                // 본 공격과 같은 공격력(보정 포함)으로 처리한다.
                AttackPlayer(atk >= 0 ? atk : attacker.Def.Atk, false, false, attacker.Name, true, attacker);
            }
        }

        /// <summary>부스트 ★ "각 히어로에게 피해 N" — 2인에서 각 플레이어의 히어로에게.</summary>
        public void DuoHitEachHero(int amount, string source)
        {
            if (amount <= 0 || GameEnded) return;
            if (PlayerCount <= 1) { if (Form == Form.Hero) HitIdentity(amount, source); return; }   // 구간3 — "각 히어로"는 일상 형태 제외
            ForEachPlayer(p => { if (Form == Form.Hero) HitIdentity(amount, source); });
        }
    }
}
