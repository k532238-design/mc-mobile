using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15.12 — Wave 4B(`22`~`26` 네뷸라 · 워 머신 · 더 후드 · 발키리 · 비전) 전수조사
    /// (`build/V31511_AUDIT_WAVE4B_HEROES_HOOD.md`) C1~C11 · D1 반영분의 공용 도우미.
    /// 카드 효과는 `Cards/Handlers/Wave4BPlayerHandlers.cs`(플레이어 카드)와
    /// `Cards/Handlers/Wave4BBoostHandlers.cs`(★부스트 20장)가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ C3 — ★부스트 디스패처

        /// <summary>
        /// v3.15.12 — Wave 4B ★부스트 효과 디스패처(더 후드 19장 + 워 머신 23031).
        /// `ResolveBoostEffects` 의 팩별 갈래에 `24xxxx`/`23xxxx` 자리가 없어 아이콘만 더하고
        /// 문장은 실행되지 않았다(C3). 팩 키가 다르므로 둘을 차례로 본다.
        /// </summary>
        public bool ResolveWave4BBoost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            if (Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "hood")) return true;
            if (Cards.CardSystem.TryBoost(this, boost, attackDealtDamage, "war-machine")) return true;
            return false;
        }

        /// <summary>v3.15.12 — 24069 합동 작전: 플레이 영역의 [[정예]] 하수인 1명당 부스트 아이콘 +1.</summary>
        public bool Wave4BBoostIconsByElite(Card boost)
        {
            return boost != null && boost.Def != null && boost.Def.Code == "24069";
        }

        /// <summary>v3.15.12 — 24054 전면 분쇄: 이번 활성화가 공격이면 그 공격은 압살을 얻는다.</summary>
        public bool Wave4BBoostGrantsOverkill()
        {
            return BoostCards.Any(b => b != null && b.Def != null && b.Def.Code == "24054" && !BoostAbilityCanceled(b)) && LastBoostKind == BoostKind.Attack;   // 구간23 재검수 — 취소된 ★부스트는 압살 없음
        }

        /// <summary>v3.15.12 — 24012 야전 모집·24018 그림 형제처럼 '이 활성화가 끝난 뒤' 처리하는 효과.</summary>
        public int Wave4BPendingAfterActivation;

        /// <summary>v3.15.12 — 활성화가 끝난 뒤의 지연 효과(부스트 정리 뒤에 부른다).</summary>
        public void Wave4BResolvePendingAfterActivation()
        {
            int pending = Wave4BPendingAfterActivation;
            Wave4BPendingAfterActivation = 0;
            if (pending == 0 || GameEnded) return;
            if ((pending & 1) != 0)
            {
                Say("야전 모집(부스트): 이 활성화가 끝나 더 후드의 \"반칙\"을 처리합니다.");
                HoodFoulPlay("야전 모집 (부스트)");
            }
            if ((pending & 2) != 0 && !GameEnded)
            {
                // 부스트로 공개된 그 카드(24018)는 이 시점에 조우 버린 더미에 있다 — 거기서 찾아 놓는다.
                Card grimm = EncounterDiscard.FirstOrDefault(x => x.Def != null && x.Def.Code == "24018");
                if (grimm != null) EncounterDiscard.Remove(grimm);
                if (grimm == null) grimm = MtsDigEncounter(x => x.Def != null && x.Def.Code == "24018", "그림 형제 (부스트)");
                if (grimm != null)
                {
                    Say("그림 형제(부스트): 활성화가 끝나 첫 번째 플레이어와 교전 상태로 놓습니다.");
                    PlayerState first = FirstPlayer ?? Active;
                    using (As(first)) { PutMinion(grimm, false); if (grimm != null) grimm.EngagedWith = first; }
                }
            }
        }

        // ══════════════════════════════════════════════════════ 공용 상태

        /// <summary>v3.15.12 — 라운드당 1회 카드(22015 어느 쪽이든). 라운드 초기화에서 비운다.</summary>
        public readonly HashSet<string> Wave4BOnceUsed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>라운드 1회 카드를 쓸 수 있으면 표시하고 true, 이미 썼으면 false.</summary>
        public bool Wave4BUseOncePerRound(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            if (Wave4BOnceUsed.Contains(code)) return false;
            Wave4BOnceUsed.Add(code);
            return true;
        }

        /// <summary>v3.15.12 — "이번 단계가 끝날 때 버린다"(23017 기습) 동료 목록.</summary>
        public readonly List<Card> Wave4BPhaseEndDiscard = new List<Card>();

        /// <summary>v3.15.12 — 플레이어 페이즈가 끝날 때 버릴 동료를 정리한다.</summary>
        public void Wave4BEndOfPhaseDiscards()
        {
            foreach (Card c in Wave4BPhaseEndDiscard.ToList())
            {
                if (c == null) continue;
                Wave4BPhaseEndDiscard.Remove(c);
                if (Play.Contains(c))
                {
                    Say($"{c.Name}: 이번 단계가 끝나 버립니다.");
                    DiscardFromPlay(c, "이번 단계 종료");
                }
            }
        }

        /// <summary>v3.15.12 — 다음에 내는 카드 1장의 비용을 N 줄인다(26036 명상).</summary>
        public int Wave4BNextCardDiscount;

        // ══════════════════════════════════════════════════════ 훅

        /// <summary>v3.15.12 — 동료가 플레이 영역에 들어온 뒤(플레이)의 반응 — 22021 노웨어.</summary>
        public void Wave4BOnAllyPlayedFor(PlayerState owner, Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return;
            if (!AllyEnteringByPlay) return;   // 구간22 E8 — "plays a [[guardian]] ally": 놓기(put into play)는 플레이가 아니다
            if (!HasTrait(ally, "Guardian")) return;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                Card know = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "22021" && !c.Exhausted && !IsTextBlanked(c));
                if (know == null) continue;
                // 웨이브4 재검사 — 선택 반응이라 사용 여부를 묻는다.
                var kp = new ChoicePrompt { Title = "노웨어", Message = $"{Josa.Eul(ally.Name)} 플레이했습니다. 노웨어를 소진해 그 플레이어가 카드 1장을 뽑을까요?", PreviewCode = "22021", CancelLabel = "넘어간다" };
                kp.Add("소진한다 — 카드 1장");
                if (Choose(kp) != 0) continue;
                using (As(p))
                {
                    know.Exhausted = true;
                    if (owner != null && !owner.Defeated)
                    {
                        using (As(owner)) DrawToHand(1);
                        Say($"{p.Label}: 노웨어 — {Josa.Iga(owner.Label)} 카드 1장을 뽑습니다.");
                    }
                    else DrawToHand(1);
                }
                if (GameEnded) return;
            }
        }

        /// <summary>v3.15.12 — 자원 카드를 소비한 뒤의 Wave 4B 효과(결의·혁신·대담함·보존).</summary>
        public void Wave4BAfterResourceSpent(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            switch (card.Def.Code)
            {
                case "22016":
                    // 웨이브4 재검사 — 히어로 반응(선택)이라 사용 여부를 묻는다.
                    if (Form == Form.Hero && MainScheme != null && Threat > 0)
                    {
                        var dp = new ChoicePrompt { Title = "결의", Message = "메인 음모에서 위협 1을 제거할까요?", PreviewCode = "22016", CancelLabel = "넘어간다" };
                        dp.Add("위협 1 제거");
                        if (Choose(dp) != 0) break;
                        Say("결의: 메인 음모에서 위협 1을 제거합니다.");
                        RemoveThreat(MainScheme, 1, "결의", ThreatRemovalSource.Direct);
                    }
                    break;
                case "23021":
                    {
                        // 웨이브4 재검사(23) — 히어로 반응이라 히어로 형태에서만, 선택 반응이다.
                        if (Form != Form.Hero) break;
                        // 정리1B A9 — 동료가 없어도/피해 0이어도 제시(21058 앞군 기준).
                        var q = new ChoicePrompt { Title = "혁신", Message = "조종하는 동료 하나의 피해 1점을 치료할까요?", PreviewCode = "23021", CancelLabel = "넘어간다" };
                        q.Add("치료한다");
                        if (Choose(q) != 0) break;
                        Card a = PickAlly("혁신 — 피해 1 치료", false);
                        if (a != null) Heal(a, 1);
                        break;
                    }
                case "25021":
                    // Hero Response(선택) — 자동 발동이 아니라 쓸지 묻는다.
                    if (IsTextBlanked(card)) break;   // 구간24 A5
                    if (Form == Form.Hero && Villain != null)
                    {
                        var pAud = new ChoicePrompt
                        {
                            Title = "대담함",
                            Message = "대담함을 소비했습니다. 빌런에게 피해 1점을 줄까요?",
                            PreviewCode = "25021",
                            CancelLabel = "넘어간다"
                        };
                        pAud.Add("반응 사용 — 빌런에게 피해 1점");
                        if (Choose(pAud) == 0)
                        {
                            Say("대담함: 빌런에게 피해 1점");
                            DealDamage(Villain, 1, false, "대담함");
                        }
                    }
                    break;
                case "26021":
                    // 구간24 A1 — Hero Response(선택)이라 쓸지 묻는다. A5 본문 무효 검사.
                    if (IsTextBlanked(card)) break;
                    if (Form == Form.Hero && Identity != null)   // 정리1B B8 — 피해 0이어도 묻는다(선택 반응)
                    {
                        var pPre = new ChoicePrompt
                        {
                            Title = "보존",
                            Message = "보존을 소비했습니다. 히어로의 피해 1점을 치료할까요?",
                            PreviewCode = "26021",
                            CancelLabel = "넘어간다"
                        };
                        pPre.Add("반응 사용 — 히어로 피해 1 치료");
                        if (Choose(pPre) == 0)
                        {
                            Say("보존: 히어로의 피해 1점을 치료합니다.");
                            Heal(Identity, 1);
                        }
                    }
                    break;
            }
        }

        /// <summary>
        /// v3.15.12 — 25030 강력한 마법: 아군 캐릭터에 장착된 장착물은 버릴 수 없다.
        /// 버리려는 카드가 그런 장착물이면 true(버리지 않는다).
        /// </summary>
        public bool Wave4BBlocksAttachmentDiscard(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 웨이브4 재검사(25) — 장착 카드는 조우 장착물뿐 아니라 캐릭터에 붙은 업그레이드도 포함하고,
            //  아군 캐릭터는 활성 플레이어만이 아니라 모든 플레이어의 아이덴티티·동료다.
            //  호스트가 이미 플레이를 떠난 경우(동료 격파 정리 등)는 막지 않는다.
            if (c.Def.Kind != CardType.Attachment && c.Def.Kind != CardType.Upgrade) return false;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "25030" && !IsTextBlanked(s))) return false;
            if (c.Host == null) return false;
            bool friendlyHost = Players.Any(p => p != null && !p.Defeated && p.Identity == c.Host) ||
                (c.Host.Def != null && c.Host.Def.Kind == CardType.Ally && !c.Host.AsMinion && AllPlay.Contains(c.Host));
            if (friendlyHost)
            {
                Say("강력한 마법: 아군 캐릭터에 장착된 카드는 버릴 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            return false;
        }

        /// <summary>v3.15.12 — 25016 영웅의 전당: 하수인을 격파한 뒤 영광 카운터 1개.</summary>
        public void Wave4BGloryCounter()
        {
            foreach (Card hoh in Play.Where(c => c.Def != null && c.Def.Code == "25016" && !IsTextBlanked(c)).ToList())
            {
                hoh.Counters++;
                Say($"영웅의 전당: 영광 카운터 +1 (총 {hoh.Counters})");
            }
        }

        /// <summary>v3.15.12 — 22029 자기 보존: 네뷸라 -1/-1/-1(그 부가 음모가 플레이 영역에 있는 동안).</summary>
        internal int Wave4BNebulaPenalty(Card who)
        {
            if (who == null || who != Identity) return 0;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "22029" && !IsTextBlanked(s))) return 0;
            if (!IsNebula) return 0;
            return -1;
        }

        /// <summary>v3.15.12 — 22029 자기 보존: 가모라 공격 +1.</summary>
        internal int Wave4BGamoraBonus(Card c)
        {
            if (c == null || c.Def == null) return 0;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "22029" && !IsTextBlanked(s))) return 0;
            if (c.Def.Code == "22002" || c.Def.Code == "18001a" || c.Def.Code == "22028") return 1;
            return 0;
        }

        /// <summary>v3.15.12 — 26010 통과하기: 위기 아이콘·순찰을 무시하고 위협 3을 제거한다.</summary>
        public void Wave4BRemoveThreatIgnoringCrisis(Card scheme, int amount, string source)
        {
            bool prev = MtsIgnoreCrisis;
            bool prevPatrol = W73IgnorePatrolThisThwart;
            MtsIgnoreCrisis = true;
            W73IgnorePatrolThisThwart = true;   // 구간5B — 순찰 무시(중앙 차단 우회 방지)
            try { RemoveThreat(scheme, amount, source, ThreatRemovalSource.HeroThwart); }
            finally { MtsIgnoreCrisis = prev; W73IgnorePatrolThisThwart = prevPatrol; }
        }

        /// <summary>v3.15.12 — 22015 어느 쪽이든: 조우 덱에서 부가 음모 1장을 찾아 공개한다.</summary>
        public bool Wave4BRevealSideSchemeFromDeck(string source)
        {
            Card s = MtsDigEncounter(x => x.Def != null && x.Def.Kind == CardType.SideScheme, source);
            if (s == null) { Say($"{source}: 조우 덱에 부가 음모가 없습니다."); Shuffle(EncounterDeck); return false; }   // v3.15.18 — 탐색 실패해도 섞는다(RRG p.39)
            Say($"{source}: 부가 음모 {Josa.QEul(s.Name)} 공개합니다.");
            PutSideScheme(s, source);
            Shuffle(EncounterDeck);
            return true;
        }

        /// <summary>
        /// v3.15.12 — 26018 반항: 공격받을 때 부스트 카드가 앞면이 되려 하면, 대신 그 카드를 버린다.
        /// 부스트 카드를 다 뽑은 뒤·아이콘을 더하기 전에 묻는다.
        /// </summary>
        public void Wave4BOfferDefiance()
        {
            // 구간24 E2 — 원문은 "당신을 공격하는 적의 부스트 카드"라 암약 활성화 부스트에는 쓸 수 없다(64015 재판과 동일).
            if (GameEnded || Form != Form.Hero || LastBoostKind != BoostKind.Attack) return;
            // 웨이브4 재검사(26) — 부스트 카드가 여러 장이면 장마다 공개 시점에 반항을 쓸 수 있다.
            foreach (Card b in BoostCards.ToList())
            {
                if (GameEnded || !BoostCards.Contains(b)) continue;
                Card def = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "26018");
                if (def == null || !CanAfford(ComputeCost(def.Def))) return;
                var p = new ChoicePrompt
                {
                    Title = "반항",
                    // 구간24 E2 — 뒷면 부스트 카드의 정체는 공개 전이라 이름을 보여주지 않는다.
                    Message = "부스트 카드가 앞면으로 공개되려 합니다. 반항을 내어 대신 버릴까요?",
                    PreviewCode = "26018",
                    CancelLabel = "넘어간다"
                };
                p.Add("버린다 — 부스트 카드를 버림");
                if (Choose(p) != 0) continue;
                int cost = ComputeCost(def.Def);
                if (cost > 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "반항", CardKo = def.Def.Ko,
                        Message = $"비용 {Josa.Eul(cost)} 지불하세요.", Card = def.Def, PlayingCard = def, Cost = cost
                    };
                    req.Options.AddRange(BuildPaymentOptions(def));
                    PaymentResult pay = Ui.Pay(req);
                    if (pay == null || pay.Cancelled) continue;
                    ApplyPayment(pay, cost, def);
                }
                else ConsumeOneShotDiscounts(def);
                DiscardFromHand(def, "반항");
                OfferMorphogenetics(def);   // 구간24 A3 — [[방어]] 이벤트 플레이 뒤 형태 유전
                V38AfterDefenseCardPlayed(def);   // [[방어]] 카드 플레이 뒤 물처럼 흐르듯
                BoostCards.Remove(b);
                Say("반항: 부스트 카드를 대신 버립니다.");
                ToEncounterDiscard(b);
                Ui.Refresh();
            }
        }
    }
}
