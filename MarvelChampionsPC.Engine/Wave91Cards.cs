using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 구간(a) — 마리아 힐 · 닉 퓨리 카드별 효과.
    /// 공용 상태·훅은 Wave91.cs, 등록은 Cards/Handlers/Wave91Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 공용 보조

        /// <summary>특정 자원 1개를 소비한다(선택 창). 소비했으면 true.</summary>
        public bool W91SpendResource(string type, string title, string message, CardDef preview)
        {
            var opts = BuildPaymentOptions(null)
                .Where(o => o.Type == type || o.Type == "wild").ToList();
            if (opts.Count == 0) return false;
            var req = new PaymentRequest
            {
                Title = title,
                Message = message,
                Card = preview,
                Cost = 1,
                RequireMix = type == "energy" ? "e" : type == "mental" ? "m" : "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return false;
            ApplyPayment(pay, 1);
            return true;
        }

        public bool W91CanSpendResource(string type)
        {
            return BuildPaymentOptions(null).Any(o => o.Type == type || o.Type == "wild");
        }

        /// <summary>인쇄 비용 합계 6 이하로 서포트 부분집합을 고르게 한다(즉시 출동·증원군).</summary>
        public List<Card> W91PickSupportsUpToCost(string title, List<Card> cands, int limit)
        {
            var chosen = new List<Card>();
            int total = 0;
            while (true)
            {
                var rest = cands.Where(c => !chosen.Contains(c) &&
                                            total + Math.Max(0, c.Def.Cost) <= limit).ToList();
                if (rest.Count == 0) break;
                var p = new ChoicePrompt
                {
                    Title = title,
                    Message = $"인쇄 비용 합계 {limit} 이하로 서포트를 정하세요. (현재 합계 {total})",
                    CancelLabel = chosen.Count == 0 ? "정하지 않음" : "이대로 확정"
                };
                foreach (Card c in rest) p.Add($"{c.Name} (비용 {Math.Max(0, c.Def.Cost)})", c, "서포트 선택");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) break;
                Card pick = (Card)p.Options[i].Tag;
                chosen.Add(pick);
                total += Math.Max(0, pick.Def.Cost);
            }
            return chosen;
        }

        /// <summary>플레이어 선택(2인). 1인이면 본인.</summary>
        public PlayerState W91PickPlayer(string title)
        {
            var alive = Players.Where(p => p != null && !p.Defeated).ToList();
            if (alive.Count <= 1) return Active;
            return ChooseOnePlayer(title, "플레이어 1명을 정하세요.") ?? Active;
        }

        // ══════════════════════════════════════════════ 마리아 힐 이벤트

        /// <summary>50003 전 요원 긴급 수배령 — 조종 [[S.H.I.E.L.D.]] 서포트마다 위협 1 제거/피해 1 선택.</summary>
        public void W91AllPointsBulletin()
        {
            int n = W91ShieldSupports(Active).Count;
            if (n == 0) { Say("전 요원 긴급 수배령: 조종하는 [[S.H.I.E.L.D.]] 서포트가 없습니다."); Ui.Refresh(); return; }
            for (int i = 0; i < n && !GameEnded; i++)
            {
                var p = new ChoicePrompt
                {
                    Title = "전 요원 긴급 수배령",
                    Message = $"[[S.H.I.E.L.D.]] 서포트 {n}장 중 {i + 1}번째 효과를 선택하세요.",
                    PreviewCode = "50003",
                    CancelLabel = "건너뜀"
                };
                p.Add("음모에서 위협 1 제거", "threat", "히어로 행동");
                p.Add("적에게 피해 1점", "damage", "히어로 행동");
                int idx = Choose(p);
                if (idx < 0 || idx >= p.Options.Count) continue;
                if ((string)p.Options[idx].Tag == "threat")
                {
                    Card scheme = PickSchemeForThreatRemoval(1);
                    // 결정8-2 — (thwart) 표기 없는 위협 제거는 비저지다.
                    if (scheme != null) RemoveThreat(scheme, 1, "전 요원 긴급 수배령", ThreatRemovalSource.Direct);
                }
                else
                {
                    Card target = PickEnemy("전 요원 긴급 수배령 — 피해 1점을 줄 적");
                    if (target != null) DealDamage(target, 1, false, "전 요원 긴급 수배령");
                }
            }
            Ui.Refresh();
        }

        /// <summary>50004 즉시 출동 — 비용 합계 6 이하 [[S.H.I.E.L.D.]] 서포트 원하는 만큼 준비.</summary>
        public void W91OnTheDouble()
        {
            var cands = W91ShieldSupports(Active).Where(c => c.Exhausted).ToList();
            if (cands.Count == 0) { Say("즉시 출동: 준비시킬 [[S.H.I.E.L.D.]] 서포트가 없습니다."); Ui.Refresh(); return; }
            foreach (Card c in W91PickSupportsUpToCost("즉시 출동", cands, 6))
            {
                TryReady(c, "즉시 출동", Active);
                Say($"즉시 출동: {Josa.Eul(c.Name)} 준비시킵니다.");
            }
            Ui.Refresh();
        }

        /// <summary>50005 증원군 — 비용 합계 6 이하 [[S.H.I.E.L.D.]] 서포트 각각에 다목적 카운터 1.</summary>
        public void W91Reinforcements()
        {
            var cands = W91ShieldSupports(Active);
            if (cands.Count == 0) { Say("증원군: 조종하는 [[S.H.I.E.L.D.]] 서포트가 없습니다."); Ui.Refresh(); return; }
            foreach (Card c in W91PickSupportsUpToCost("증원군", cands, 6))
                W91PlaceAllPurpose(c, 1, "증원군");
            Ui.Refresh();
        }

        /// <summary>50006 어려운 결단 — [[S.H.I.E.L.D.]] 서포트 버리고 각 적에게 인쇄 비용만큼 피해.</summary>
        public void W91HardCall()
        {
            var cands = W91ShieldSupports(Active).Where(c => !c.Def.Permanent).ToList(); // 영속 제외
            if (cands.Count == 0) { Say("어려운 결단: 버릴 [[S.H.I.E.L.D.]] 서포트가 없습니다."); Ui.Refresh(); return; }
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("어려운 결단 — 버릴 [[S.H.I.E.L.D.]] 서포트", cands);
            if (pick == null) return;
            int x = Math.Max(0, pick.Def.Cost);
            W91AllPurpose.Remove(pick);
            DiscardPlayerCard(pick);
            Say($"어려운 결단: {pick.Name}(비용 {x}){Josa.EulP(pick.Name)} 버려 각 적에게 피해 {x}점을 줍니다.");
            foreach (Card e in Enemies.ToList())
            {
                if (GameEnded) break;
                DealDamage(e, x, false, "어려운 결단");
            }
            Ui.Refresh();
        }

        /// <summary>50024 슈퍼 스파이들 — 다목적 카운터/슈트 위협 총 3개 배치.</summary>
        public void W91SuperSpies()
        {
            for (int i = 0; i < 3 && !GameEnded; i++)
            {
                var supports = W91AllSupports().Where(c => HasTrait(c, "S.H.I.E.L.D.")).ToList();
                PlayerState nick = W91NickPlayer();
                bool suitAvailable = nick != null && W91SuitOf(nick) != null;
                if (supports.Count == 0 && !suitAvailable) break;
                var p = new ChoicePrompt
                {
                    Title = "슈퍼 스파이들",
                    Message = $"다목적 카운터/위협 토큰 {i + 1}/3번째를 놓을 곳을 정하세요.",
                    PreviewCode = "50024",
                    CancelLabel = "놓지 않음"
                };
                foreach (Card c in supports) p.Add($"{c.Name}에 다목적 카운터 1개", c, "서포트");
                if (suitAvailable) p.Add("슈트 형태 업그레이드에 위협 1", "suit", "슈트 형태");
                int idx = Choose(p);
                if (idx < 0 || idx >= p.Options.Count) continue;
                object tag = p.Options[idx].Tag;
                if (tag is string) W91PlaceSuitThreat(nick, 1, "슈퍼 스파이들");
                else W91PlaceAllPurpose((Card)tag, 1, "슈퍼 스파이들");
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 서포트 활성화

        /// <summary>
        /// 카운터 서포트 공통 활성화 — 소진+카운터 1 제거 비용을 먼저 확인한다.
        /// 비용을 냈으면 true. 카운터가 다 떨어지면 버린다(Uses 규칙).
        /// </summary>
        public bool W91PaySupportCost(Card card)
        {
            if (card == null || GameEnded) return false;
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return false; }
            if (card.Exhausted) { Say($"{Josa.Iga(card.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return false; }
            if (W91UsableCounters(card) <= 0)
            {
                Say($"{card.Name}: 제거할 카운터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            card.Exhausted = true;
            W91SpendCounter(card);
            return true;
        }

        public void W91AfterSupportUsed(Card card)
        {
            if (card != null && W91UsableCounters(card) <= 0 &&
                Players.Any(p => p != null && p.Play.Contains(card)))
            {
                DiscardPlayerCard(card);
                Say($"{card.Name}: 카운터를 모두 써서 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>50009 일리아드 — 피해 5 / 위협 4 제거 / 아이덴티티 치료 3 중 선택.</summary>
        public void W91Iliad(Card card)
        {
            var p = new ChoicePrompt
            {
                Title = "일리아드",
                Message = "효과를 선택하세요. (소진 + 임무 카운터 1개 제거)",
                PreviewCode = "50009",
                CancelLabel = "취소"
            };
            p.Add("적에게 피해 5점", "damage", "행동");
            p.Add("음모에서 위협 4 제거", "threat", "행동");
            p.Add("아이덴티티 피해 3점 치료", "heal", "행동");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            string mode = (string)p.Options[i].Tag;
            // 대상을 먼저 정해 취소 시 비용을 내지 않는다.
            Card enemy = null, scheme = null, identity = null;
            if (mode == "damage") { enemy = PickEnemy("일리아드 — 피해 5점을 줄 적"); if (enemy == null) return; }
            if (mode == "threat") { scheme = PickSchemeForThreatRemoval(4); if (scheme == null) return; }
            if (mode == "heal")
            {
                var ids = Players.Where(x => x != null && !x.Defeated && x.Identity != null)
                                 .Select(x => x.Identity).ToList();
                identity = ids.Count == 1 ? ids[0] : PickCharacter("일리아드 — 치료할 아이덴티티", ids);
                if (identity == null) return;
            }
            if (!W91PaySupportCost(card)) return;
            if (enemy != null) DealDamage(enemy, 5, false, "일리아드");
            if (scheme != null) RemoveThreat(scheme, 4, "일리아드");
            if (identity != null) { Heal(identity, 3); Say($"일리아드: {identity.Name}의 피해 3점을 치료합니다."); }
            W91AfterSupportUsed(card);
        }

        /// <summary>50011 S.H.I.E.L.D. 국장 — 소진 → [[S.H.I.E.L.D.]] 서포트에 다목적 카운터 1.</summary>
        public void W91ShieldDirector(Card card)
        {
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("S.H.I.E.L.D. 국장이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = W91PickShieldSupport("S.H.I.E.L.D. 국장 — 다목적 카운터를 놓을 서포트", null);
            if (target == null) { Say("S.H.I.E.L.D. 국장: [[S.H.I.E.L.D.]] 서포트가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            W91PlaceAllPurpose(target, 1, "S.H.I.E.L.D. 국장");
            Ui.Refresh();
        }

        /// <summary>지휘 팀(23016·50016) — 소진+지휘 카운터 1 → 동료 준비(타 플레이어 동료 포함).
        /// 정리1A C6 — 두 재판 공용 처리: 준비 금지·추가 비용을 낼 수 없는 동료는 유효 대상이
        /// 아니고, 카운터는 인쇄+다목적 총량으로 세며 총량 0에서 버린다(W91PaySupportCost·
        /// W91AfterSupportUsed). 추가 비용은 서포트 비용을 내기 전에 먼저 해결해, 거절했을 때
        /// 지휘 카운터만 사라지지 않게 한다.</summary>
        public void W91CommandTeam(Card card)
        {
            if (card == null || GameEnded) return;
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("지휘 팀은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (W91UsableCounters(card) <= 0) { Say("지휘 팀: 지휘 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var allies = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (p != null && !p.Defeated)
                    allies.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Exhausted && !c.FaceDown && CanBeReadied(c)));
            if (allies.Count == 0) { Say("지휘 팀: 준비시킬 동료가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card ally = allies.Count == 1 ? allies[0] : PickCharacter("지휘 팀 — 준비시킬 동료", allies);
            if (ally == null) return;
            if (!ReadyExtraCost(ally, "지휘 팀")) return;
            if (!W91PaySupportCost(card)) return;
            if (TryReady(ally, "지휘 팀", Active, extraCostAlreadyPaid: true))
                Say($"지휘 팀: {Josa.Eul(ally.Name)} 준비시킵니다.");
            W91AfterSupportUsed(card);
        }

        /// <summary>50017 키르케 — 플레이어 1명이 손에서 동료를 플레이 영역에 놓는다.</summary>
        public void W91Circe(Card card)
        {
            PlayerState chosen = W91PickPlayer("키르케 — 동료를 놓을 플레이어");
            var allies = chosen.Hand.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
            if (allies.Count == 0)
            {
                Say($"키르케: {chosen.Label}의 손에 동료가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card ally;
            using (As(chosen))
            {
                ally = allies.Count == 1 ? allies[0]
                    : PickCharacter("키르케 — 플레이 영역에 놓을 동료", allies);
            }
            if (ally == null) return;
            if (!W91PaySupportCost(card)) return;
            W91PutAllyIntoPlay(ally, chosen, "키르케");
            W91AfterSupportUsed(card);
        }

        /// <summary>동료를 손에서 플레이 영역에 놓는다(등장 반응 포함).</summary>
        public void W91PutAllyIntoPlay(Card ally, PlayerState controller, string source)
        {
            if (ally == null || controller == null) return;
            foreach (PlayerState p in Players) { p.Hand.Remove(ally); p.Deck.Remove(ally); p.Discard.Remove(ally); }
            ResetCard(ally);
            if (ally.Owner == null) ally.Owner = controller;   // 큰 변경 — 소유자는 조종자로 덮지 않음
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            controller.Play.Add(ally);
            Say($"{source}: {Josa.Eul(ally.Name)} {controller.Label}의 조종으로 플레이 영역에 놓습니다.");
            RefreshGrantedTraits();
            using (As(controller)) { OnAllyEnter(ally); }
            Ui.Refresh();
        }

        /// <summary>50018 벨레로폰 — 강인함 버리고 빌런+교전 하수인에게 피해 3.</summary>
        public void W91Bellerophon(Card card)
        {
            PlayerState chosen = W91PickPlayer("벨레로폰 — 교전 하수인을 정할 플레이어");
            if (!W91PaySupportCost(card)) return;
            var targets = new List<Card>();
            if (Villain != null) targets.Add(Villain);
            targets.AddRange(Minions.Where(m => m.EngagedWith == chosen));
            foreach (Card e in targets)
            {
                // 구간48 E7 — "discarding ALL tough status cards": 1장이 아니라 전부 버린다.
                if (e.Tough) StripAllTough(e, "벨레로폰");
            }
            foreach (Card e in targets.ToList())
            {
                if (GameEnded) break;
                DealDamage(e, 3, false, "벨레로폰");
            }
            W91AfterSupportUsed(card);
        }

        /// <summary>50019 더글러스 — 위기 무시하고 각 음모 위협 2 제거.</summary>
        public void W91Douglass(Card card)
        {
            if (!W91PaySupportCost(card)) return;
            var schemes = new List<Card>();
            if (MainScheme != null) schemes.Add(MainScheme);
            schemes.AddRange(VisibleSideSchemes()); // 구간11 재검수 B: 각 음모(3B 중복 제외)
            // 구간48 E8 — 위기 아이콘 무시는 공용 위기 무시 플래그로 RemoveThreat를
            // 통과시킨다. 메인 음모 위협은 Card.Threat가 아니라 Game.Threat에 있어
            // 직접 줄이는 폴백은 실제 위협을 줄이지 못했다.
            bool prevIgnoreCrisis = MtsIgnoreCrisis;
            MtsIgnoreCrisis = true;
            try
            {
                foreach (Card s in schemes)
                {
                    if (GameEnded) break;
                    int before = SchemeThreatOf(s);
                    if (before <= 0) continue;
                    RemoveThreat(s, Math.Min(2, before), "더글러스");
                }
            }
            finally { MtsIgnoreCrisis = prevIgnoreCrisis; }
            W91AfterSupportUsed(card);
        }

        /// <summary>50020 페리클레스 — 히어로/빌런 + 동료/하수인에게 원하는 상태 카드.</summary>
        public void W91Pericles(Card card)
        {
            if (!W91PaySupportCost(card)) return;
            var first = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (p != null && !p.Defeated && p.Form == Form.Hero && p.Identity != null) first.Add(p.Identity);
            if (Villain != null) first.Add(Villain);
            if (first.Count > 0)
            {
                Card t = first.Count == 1 ? first[0] : PickCharacter("페리클레스 — 상태 카드를 줄 히어로/빌런", first);
                if (t != null) W91GiveChosenStatus(t, "페리클레스");
            }
            var second = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (p != null && !p.Defeated)
                    second.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            second.AddRange(Minions.ToList());
            if (second.Count > 0 && !GameEnded)
            {
                Card t = second.Count == 1 ? second[0] : PickCharacter("페리클레스 — 상태 카드를 줄 동료/하수인", second);
                if (t != null) W91GiveChosenStatus(t, "페리클레스");
            }
            W91AfterSupportUsed(card);
        }

        public void W91GiveChosenStatus(Card target, string source)
        {
            var p = new ChoicePrompt
            {
                Title = source,
                Message = $"{target.Name}에게 줄 상태 카드를 정하세요.",
                PreviewCode = "50020",
                CancelLabel = "주지 않음"
            };
            p.Add("기절", Status.Stunned, "상태 카드");
            p.Add("혼란", Status.Confused, "상태 카드");
            p.Add("강인함", Status.Tough, "상태 카드");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Status st = (Status)p.Options[i].Tag;
            AddStatus(target, st, st == Status.Stunned ? "기절" : st == Status.Confused ? "혼란" : "강인함");
            Say($"{source}: {target.Name}에게 상태 카드를 줍니다.");
            Ui.Refresh();
        }

        /// <summary>50015 S.H.I.E.L.D. 요원들 — 팀 제한 검사(플레이어당 팀 1장).</summary>
        public string W91AgentsPlayBlock(Card card)
        {
            // 구간48 E11 — "Play under any player's control. Max 1 [[Team]] card per
            // player." 활성 플레이어가 이미 팀 카드를 조종해도, 팀 카드가 없는 다른
            // 플레이어의 조종으로는 낼 수 있다(조종자 선택에서 그 플레이어는 제외된다).
            bool anyWithoutTeam = Players.Any(p => p != null && !p.Defeated &&
                !p.Play.Any(c => c.Def != null && IsTeamCard(c.Def)));
            return anyWithoutTeam ? null
                : "플레이어당 [[팀]] 카드는 최대 1장까지만 조종할 수 있습니다.";
        }

        /// <summary>
        /// 50015 난입 — 각 캐릭터가 [[S.H.I.E.L.D.]]이면 소진해 조우 공개를 취소하고 다시 공개.
        /// 스텝퍼드 쿠쿠스(45049)와 같은 취소 패턴(W91AgentsSuppressed).
        /// </summary>
        public Card W91AgentsSuppressed;
        public bool W91OfferAgentsCancel(Card revealed, PlayerState revealer = null)
        {
            if (revealed == null || revealed.Def == null || GameEnded) return false;
            // 구간48 P2 — "When you reveal"이라 공개한 플레이어의 카드만 발동한다.
            foreach (PlayerState p in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated &&
                        (revealer == null || q == revealer)).ToList())
            {
                Card team = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50015" &&
                                                       !c.Exhausted && !IsTextBlanked(c));
                if (team == null) continue;
                // 각 캐릭터(아이덴티티+동료)가 [[S.H.I.E.L.D.]] 특성을 가져야 한다.
                var chars = new List<Card>();
                if (p.Identity != null) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                if (chars.Count == 0 || chars.Any(c => !HasTrait(c, "S.H.I.E.L.D."))) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "S.H.I.E.L.D. 요원들",
                        Message = $"'{revealed.Name}'의 효과를 취소하고 버린 뒤 조우 덱에서 다른 카드를 공개하시겠습니까?",
                        PreviewCode = "50015",
                        CancelLabel = "넘어간다"
                    };
                    prompt.Add("소진하고 취소", team, "난입");
                    if (Choose(prompt) != 0) continue;
                    team.Exhausted = true;
                    W91AgentsSuppressed = revealed;
                    Say($"S.H.I.E.L.D. 요원들: '{revealed.Name}'의 효과를 취소하고 버립니다.");
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>50028 위장 조직 — 조우 효과로 버려질 카드 대신 버린다.</summary>
        public bool W91FrontOrganizationRedirect(Card wouldDiscard)
        {
            if (wouldDiscard == null || GameEnded) return false;
            PlayerState owner = ControllerOf(wouldDiscard) ?? Active;
            Card org = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50028" &&
                                                      c != wouldDiscard && !IsTextBlanked(c));
            if (org == null) return false;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "위장 조직",
                    Message = $"'{wouldDiscard.Name}' 대신 위장 조직을 버리시겠습니까?",
                    PreviewCode = "50028",
                    CancelLabel = "대신 버리지 않음"
                };
                p.Add("위장 조직을 대신 버리기", org, "난입");
                if (Choose(p) != 0) return false;
                DiscardPlayerCard(org);
                Say($"위장 조직: '{wouldDiscard.Name}' 대신 위장 조직을 버립니다.");
                Ui.Refresh();
                return true;
            }
        }

        // ══════════════════════════════════════════════ 동료 등장/행동

        /// <summary>50012 빅토리아 핸드 — 등장 뒤 [[S.H.I.E.L.D.]] 서포트 준비.</summary>
        public void W91VictoriaHandEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            var cands = W91AllSupports().Where(c => HasTrait(c, "S.H.I.E.L.D.") && c.Exhausted).ToList();
            if (cands.Count == 0) return;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "빅토리아 핸드",
                    Message = "[[S.H.I.E.L.D.]] 서포트 하나를 준비시키시겠습니까?",
                    PreviewCode = "50012",
                    CancelLabel = "준비시키지 않음"
                };
                p.Add("서포트 준비", ally, "반응");
                if (Choose(p) != 0) return;
                Card target = cands.Count == 1 ? cands[0]
                    : PickCharacter("빅토리아 핸드 — 준비시킬 서포트", cands);
                if (target != null)
                {
                    TryReady(target, "빅토리아 핸드", owner);
                    Say($"빅토리아 핸드: {Josa.Eul(target.Name)} 준비시킵니다.");
                }
                Ui.Refresh();
            }
        }

        /// <summary>50013 슬링샷 행동 — [energy] 소비해 손에서 아무 플레이어 조종으로 놓는다.</summary>
        public void W91SlingshotAction(Card card)
        {
            PlayerState owner = Active;
            if (card == null || !owner.Hand.Contains(card))
            {
                Say("슬링샷: 손에 있을 때만 행동으로 놓을 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (!W91CanSpendResource("energy"))
            {
                Say("슬링샷: [energy] 자원이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            PlayerState controller = W91PickPlayer("슬링샷 — 조종할 플레이어");
            if (!W91SpendResource("energy", "슬링샷", "[energy] 자원 1개를 소비해 슬링샷을 플레이 영역에 놓습니다.", card.Def))
                return;
            if (card.Owner == null) card.Owner = owner;   // 비어 있으면 낸 플레이어가 소유자
            W91PutAllyIntoPlay(card, controller, "슬링샷");
            // 소유자는 낸 플레이어(owner) 유지 — 놓기 일반 동작이 덮지 않는다.
            W91SlingshotReturn.Add(card);
            Ui.Refresh();
        }

        /// <summary>
        /// 슬링샷 플레이 진입 — 행동([energy] 소비)으로 놓을지, 비용 3으로 정상 플레이할지 묻는다.
        /// 행동으로 처리했으면 true(호출 쪽은 정상 플레이를 건너뛴다).
        /// </summary>
        public bool W91TrySlingshotPlay(Card card)
        {
            if (card == null || card.Def == null || card.Def.Code != "50013") return false;
            if (!Hand.Contains(card) || Phase != Phase.Player) return false;
            if (!W91CanSpendResource("energy")) return false;
            var p = new ChoicePrompt
            {
                Title = "슬링샷",
                Message = "행동으로 [energy] 자원 1개를 소비해 아무 플레이어의 조종으로 놓고 단계 끝에 손으로 되돌리시겠습니까? (취소하면 비용 3으로 정상 플레이)",
                PreviewCode = "50013",
                CancelLabel = "비용 3으로 정상 플레이"
            };
            p.Add("행동으로 놓기 ([energy] 1)", card, "행동");
            if (Choose(p) != 0) return false;
            W91SlingshotAction(card);
            return true;
        }

        /// <summary>
        /// 에이전트 콜슨(08011·50047) 공용 진입 반응 — 정리 3단계 항목8 B1 통일.
        /// "search your deck and discard pile"의 your는 조종자다(활성 플레이어도
        /// 소유자도 아님). 선택 반응이라 먼저 묻고, 거절하면 탐색도 셔플도 없다
        /// (종전 08011은 무조건 탐색·셔플, 50047은 묻기 전에 셔플했다).
        /// 수락해 탐색했으면 찾지 못하거나 고르지 않아도 덱을 섞는다(RRG SEARCH).
        /// 공개 과정 연기는 디스패치 공용 큐가 맡는다.
        /// </summary>
        public void W91CoulsonEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            PlayerState controller = ControllerOf(ally) ?? Active;
            using (As(controller))
            {
                var p = new ChoicePrompt
                {
                    Title = "에이전트 콜슨",
                    Message = "덱과 버린 더미에서 [[준비]] 카드 1장을 찾아 손에 넣으시겠습니까?",
                    PreviewCode = ally.Def.Code,
                    CancelLabel = "찾지 않음"
                };
                p.Add("[[준비]] 카드 찾기", ally, "반응");
                if (Choose(p) != 0) return;
                var cands = Deck.Concat(Discard)
                    .Where(c => c.Def != null && HasTrait(c, "Preparation")).ToList();
                if (cands.Count == 0)
                {
                    Say("에이전트 콜슨: 덱과 버린 더미에 [[준비]] 카드가 없습니다.");
                    Shuffle(Deck);
                    return;
                }
                Card pick = cands.Count == 1 ? cands[0]
                    : PickCharacter("에이전트 콜슨 — 가져올 [[준비]] 카드", cands);
                if (pick == null)
                {
                    Say("에이전트 콜슨: 카드를 고르지 않아 찾지 않았습니다.");
                    Shuffle(Deck);
                    return;
                }
                Deck.Remove(pick);
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                EnterHand(Active, pick);
                Shuffle(Deck);
                Say($"에이전트 콜슨: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 50054 닉 퓨리 시니어 — 등장 강제 반응(선택지 3개 중 하나).
        /// 구간53 같은 패턴 — 54021과 같은 원문이라 같은 처리로 통일한다.
        /// 수행할 수 없는 선택지(제거할 위협 없음·[[S.H.I.E.L.D.]] 캐릭터 없음)는
        /// 목록에서 빼고, 유효하지 않은 응답이나 그 사이 불가능해진 효과를
        /// 카드 뽑기로 자동 대체하지 않는다. 강제 반응이라 취소 불가다.
        /// </summary>
        public void W91NickFurySrEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "닉 퓨리 시니어",
                    Message = "하나를 선택하세요. (라운드 끝까지 남아 있으면 버립니다)",
                    PreviewCode = "50054",
                    Cancelable = false
                };
                if (ThreatRemovalCandidates(false).Count > 0)
                    p.Add("음모에서 위협 3 제거", "threat", "강제 반응");
                p.Add("카드 2장 뽑기", "draw", "강제 반응");
                if (W98ShieldCharacters().Count > 0)
                    p.Add("[[S.H.I.E.L.D.]] 캐릭터에게 강인함", "tough", "강제 반응");
                string mode = null;
                for (int attempt = 0; attempt < 100 && mode == null; attempt++)
                {
                    int i = Choose(p);
                    if (i >= 0 && i < p.Options.Count) mode = (string)p.Options[i].Tag;
                    // 취소 누수는 대체하지 않고 다시 묻는다(구간53 결정) — 강제
                    // 반응이 사라지지 않는 가드는 이 재질문 루프다.
                }
                if (mode == null) { Ui.Refresh(); return; }
                if (mode == "threat")
                {
                    Card scheme = PickSchemeForThreatRemoval(3, null, true);   // 강제 반응이라 취소 불가
                    if (scheme != null) RemoveThreat(scheme, 3, "닉 퓨리 시니어");
                }
                else if (mode == "tough")
                {
                    var chars = W98ShieldCharacters();
                    if (chars.Count > 0)
                    {
                        Card t = chars.Count == 1 ? chars[0]
                            : PickCharacter("닉 퓨리 시니어 — 강인함을 줄 캐릭터", chars, true);
                        if (t != null)
                        {
                            AddStatus(t, Status.Tough, "강인함");
                            Say($"닉 퓨리 시니어: {t.Name}에게 강인함 상태 카드를 줍니다.");
                        }
                    }
                }
                else DrawToHand(2);
                Ui.Refresh();
            }
        }

        /// <summary>50056 레오 피츠 — 일상 행동: 소진 → 덱에서 [[테크]] 카드 탐색.</summary>
        public void W91LeoFitz(Card card)
        {
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say("레오 피츠의 일상 행동은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("레오 피츠가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            var cands = Deck.Where(c => c.Def != null && HasTrait(c, "Tech")).ToList();
            card.Exhausted = true;
            if (cands.Count == 0)
            {
                Shuffle(Deck);
                Say("레오 피츠: 덱에 [[테크]] 카드가 없습니다.");
                Ui.Refresh();
                return;
            }
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("레오 피츠 — 손에 넣을 [[테크]] 카드", cands);
            if (pick != null)
            {
                Deck.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                EnterHand(Active, pick);
                Say($"레오 피츠: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다.");
            }
            Shuffle(Deck);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 닉 퓨리 이벤트

        /// <summary>50037 집중 사격 — 피해 4(원거리), 격파 시 슈트 위협/은신 전환 선택.</summary>
        public void W91ConcentratedFire()
        {
            int bonus = W91BeforeNickAttack(Active);
            Card target = PickEnemy("집중 사격 — 피해 4점을 줄 적");
            if (target == null) return;
            int sch = target.Def != null ? target.Def.Sch : 0;
            bool wasEnemy = Enemies.Contains(target);
            StrikeAndRetaliate(Identity, target, 4 + bonus, "집중 사격", false, false, false, true);
            if (GameEnded || !wasEnemy || Enemies.Contains(target)) { Ui.Refresh(); return; }
            var p = new ChoicePrompt
            {
                Title = "집중 사격",
                Message = "적을 격파했습니다. 하나를 선택하세요.",
                PreviewCode = "50037",
                CancelLabel = "선택하지 않음"
            };
            p.Add($"슈트에 위협 {sch} 놓기 (격파한 적의 인쇄 암약)", "threat", "격파 시");
            p.Add("은신 슈트 형태로 바꾸기", "stealth", "격파 시");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) { Ui.Refresh(); return; }
            if ((string)p.Options[i].Tag == "threat") W91PlaceSuitThreat(Active, sch, "집중 사격");
            else W91ChangeSuit(Active, false, "집중 사격");
            Ui.Refresh();
        }

        /// <summary>50038 비밀 감시 — 위협 2 제거, 은신이면 슈트에 놓기/아니면 은신 전환(선택).</summary>
        public void W91CovertSurveillance()
        {
            Card scheme = PickSchemeForThreatRemoval(2, true);
            int removed = 0;
            if (scheme != null)
            {
                int before = SchemeThreatOf(scheme);
                RemoveThreat(scheme, 2, "비밀 감시", ThreatRemovalSource.HeroThwart);
                removed = Math.Max(0, before - SchemeThreatOf(scheme));
            }
            if (GameEnded) return;
            if (W91InStealth(Active))
            {
                if (removed > 0)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "비밀 감시",
                        Message = $"제거한 위협 {Josa.Eul(removed)} 슈트 형태 업그레이드에 놓으시겠습니까?",
                        PreviewCode = "50038",
                        CancelLabel = "놓지 않음"
                    };
                    p.Add("슈트에 위협 놓기", Identity, "히어로 행동 (저지)");
                    if (Choose(p) == 0) W91PlaceSuitThreat(Active, removed, "비밀 감시");
                }
            }
            else if (W91SuitOf(Active) != null)
            {
                var p = new ChoicePrompt
                {
                    Title = "비밀 감시",
                    Message = "은신 슈트 형태로 바꾸시겠습니까?",
                    PreviewCode = "50038",
                    CancelLabel = "바꾸지 않음"
                };
                p.Add("은신 슈트 형태로 바꾸기", Identity, "히어로 행동 (저지)");
                if (Choose(p) == 0) W91ChangeSuit(Active, false, "비밀 감시");
            }
            Ui.Refresh();
        }

        /// <summary>50039 난사 — 플레이어 지정, 빌런+교전 하수인 피해 3(원거리).</summary>
        public void W91SprayFire()
        {
            int bonus = W91BeforeNickAttack(Active);
            PlayerState chosen = W91PickPlayer("난사 — 교전 하수인을 정할 플레이어");
            var targets = new List<Card>();
            if (Villain != null) targets.Add(Villain);
            targets.AddRange(Minions.Where(m => m.EngagedWith == chosen));
            foreach (Card e in targets.ToList())
            {
                if (GameEnded) break;
                // 사용자 결정 2026-12-13 — 돌격 추가 피해는 대상마다 더한다.
                int amount = 3 + bonus;
                StrikeAndRetaliate(Identity, e, amount, "난사", false, false, false, true);
            }
            Ui.Refresh();
        }

        /// <summary>50040 퓨리의 비행차 — 소진+슈트 위협 1 제거 → 닉 퓨리 준비+비행(라운드 끝).</summary>
        public void W91FlyingCar(Card card)
        {
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.Hero) { Say("퓨리의 비행차는 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("퓨리의 비행차가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card suit = W91SuitOf(Active);
            if (suit == null || suit.Threat <= 0)
            {
                Say("퓨리의 비행차: 제거할 슈트 위협이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            card.Exhausted = true;
            W91RemoveSuitThreat(Active, 1);
            TryReady(Identity, "퓨리의 비행차", Active);
            if (Identity != null && !Identity.GrantedTraits.Contains("Aerial"))
                Identity.GrantedTraits.Add("Aerial");
            W91AerialUntilRound[Active] = Round;
            Say("퓨리의 비행차: 닉 퓨리를 준비시키고 라운드가 끝날 때까지 [[비행]] 특성을 줍니다.");
            Ui.Refresh();
        }

        public readonly Dictionary<PlayerState, int> W91AerialUntilRound = new Dictionary<PlayerState, int>();

        /// <summary>구간33 E7 — 퓨리의 비행차로 이번 라운드 [[비행]]을 얻은 플레이어인가.</summary>
        public bool W91AerialActive(PlayerState p)
        {
            int r;
            return p != null && W91AerialUntilRound.TryGetValue(p, out r) && r == Round;
        }

        /// <summary>50041 제221 안전가옥 — 일상 행동: 치료 2 / 슈트 위협 1 선택.</summary>
        public void W91SafeHouse(Card card)
        {
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo) { Say("제221 안전가옥은 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("제221 안전가옥이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt
            {
                Title = "제221 안전가옥",
                Message = "효과를 선택하세요. (소진 비용)",
                PreviewCode = "50041",
                CancelLabel = "취소"
            };
            p.Add("닉 퓨리 피해 2점 치료", "heal", "일상 행동");
            p.Add("슈트에 위협 1 놓기", "threat", "일상 행동");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            card.Exhausted = true;
            if ((string)p.Options[i].Tag == "heal")
            {
                Heal(Identity, 2);
                Say("제221 안전가옥: 닉 퓨리의 피해 2점을 치료합니다.");
            }
            else W91PlaceSuitThreat(Active, 1, "제221 안전가옥");
            Ui.Refresh();
        }

        /// <summary>50049 전 세계 물류(재판 27043) — [[S.H.I.E.L.D.]] 소진 → 덱 맨 위 4장 정리.</summary>
        public void W91GlobalLogistics()
        {
            var shields = new List<Card>();
            if (Identity != null && !Identity.Exhausted && HasTrait(Identity, "S.H.I.E.L.D."))
                shields.Add(Identity);
            shields.AddRange(Play.Where(c => HasTrait(c, "S.H.I.E.L.D.") && !c.Exhausted));
            if (shields.Count == 0) { Say("전 세계 물류: 소진할 [[S.H.I.E.L.D.]] 카드가 없습니다."); Ui.Refresh(); return; }
            Card pick = shields.Count == 1 ? shields[0]
                : PickCharacter("전 세계 물류 — 소진할 [[S.H.I.E.L.D.]] 카드", shields);
            if (pick == null) return;
            var prompt = new ChoicePrompt { Title = "전 세계 물류", PreviewCode = "50049", Cancelable = false };
            foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
                prompt.Add(pl.Label + "의 덱 맨 위 4장", pl, "덱 선택");
            prompt.Add("조우 덱 맨 위 4장", "encounter", "덱 선택");
            int which = Choose(prompt);
            if (which < 0 || which >= prompt.Options.Count) return;
            bool isEncounter = (prompt.Options[which].Tag as string) == "encounter";
            PlayerState deckOwner = isEncounter ? null : (PlayerState)prompt.Options[which].Tag;
            var list = isEncounter ? EncounterDeck : deckOwner.Deck;
            pick.Exhausted = true;
            // 정리1C 근사16 — 보기(look)는 모자라도 재섞어 마저 보지 않는다(있는 만큼만).
            List<Card> top;
            if (isEncounter) top = TakeTopEncounterCards(4);
            else using (As(deckOwner)) top = TakeTopPlayerCards(4);
            // 구간48 A3 — 재판 27043과 같이 본 카드 이름을 전체 로그에 찍지 않는다.
            Say($"전 세계 물류: 덱 맨 위 {top.Count}장을 확인합니다.");
            var toTop = new List<Card>();
            var toBottom = new List<Card>();
            foreach (Card c in top)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — " + c.Name, PreviewCode = "50049", Cancelable = false };
                q.Add("버린다");
                q.Add("덱 맨 위에 놓는다");
                q.Add("덱 맨 아래에 놓는다");
                int a = Choose(q);
                if (a == 1) toTop.Add(c);
                else if (a == 2) toBottom.Add(c);
                else if (isEncounter) ToEncounterDiscard(c);
                // 덱에서 버리는 카드 — 거울의 미로 강제 난입 공용 경로를 거친다.
                else DiscardFromPlayerDeck(deckOwner, c);
            }
            var orderedTop = new List<Card>();
            while (toTop.Count > 1)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — 맨 위 순서", PreviewCode = "50049", Cancelable = false };
                foreach (Card c in toTop) q.Add(Josa.Eul(c.Name) + " 다음으로 위에", c, "순서");
                int a = Choose(q);
                Card c2 = a >= 0 && a < q.Options.Count ? (Card)q.Options[a].Tag : toTop[0];
                toTop.Remove(c2);
                orderedTop.Add(c2);
            }
            orderedTop.AddRange(toTop);
            // 구간48 A3 — 맨 아래 순서도 플레이어가 정한다(먼저 고른 카드가 맨 아래,
            // 재판 27043과 같은 방식이라 뒤집어 붙인다).
            var orderedBottom = new List<Card>();
            while (toBottom.Count > 1)
            {
                var q = new ChoicePrompt { Title = "전 세계 물류 — 맨 아래 순서", PreviewCode = "50049", Cancelable = false };
                foreach (Card c in toBottom) q.Add(Josa.Eul(c.Name) + " 다음으로 아래에", c, "순서");
                int a = Choose(q);
                Card c2 = a >= 0 && a < q.Options.Count ? (Card)q.Options[a].Tag : toBottom[0];
                toBottom.Remove(c2);
                orderedBottom.Add(c2);
            }
            orderedBottom.AddRange(toBottom);
            toBottom = orderedBottom;
            foreach (Card c in orderedTop) c.Zone = isEncounter ? Zone.EncounterDeck : Zone.Deck;
            list.InsertRange(0, orderedTop);
            foreach (Card c in Enumerable.Reverse(toBottom))
            {
                c.Zone = isEncounter ? Zone.EncounterDeck : Zone.Deck;
                list.Add(c);
            }
            if (isEncounter) ResetEncounterDeckIfEmpty();
            else if (deckOwner.Deck.Count == 0) using (As(deckOwner)) RefillPlayerDeckIfEmpty();
            Say($"전 세계 물류: {orderedTop.Count + toBottom.Count}장을 덱에 돌려놓습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 난입/반응 훅 (준비 카드 등)

        /// <summary>
        /// 공격 피해 방지 난입 — 라이프 모델 디코이(50010: 적 공격 피해 전부) ·
        /// 전자기 방패(50042: 공격 피해 전부). 방지 뒤 남은 피해를 돌려준다.
        /// </summary>
        public int W91PreventAttackDamage(PlayerState player, Card attacker, int amount)
        {
            if (player == null || amount <= 0 || GameEnded) return amount;
            foreach (string code in new[] { "50010", "50042" })
            {
                Card prep = player.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == code &&
                                                            !IsTextBlanked(c));
                if (prep == null) continue;
                using (As(player))
                {
                    var p = new ChoicePrompt
                    {
                        Title = prep.Name,
                        Message = $"{attacker?.Name}의 공격 피해 {amount}점을 전부 방지하기 위해 {Josa.Eul(prep.Name)} 버리시겠습니까?",
                        PreviewCode = code,
                        CancelLabel = "방지하지 않음"
                    };
                    p.Add(prep.Name + " 버리고 전부 방지", prep, "난입");
                    if (Choose(p) != 0) continue;
                    Say($"{prep.Name}: 공격 피해 {amount}점을 전부 방지합니다.");
                    W91DiscardPreparation(prep, player);
                    // 결정5 — 전자기 방패(50042)만 (방어) 라벨이다.
                    // 라이프 모델 디코이(50010)는 라벨이 없어 기록하지 않는다.
                    if (code == "50042") MarkDefenseLabelDefended(player, attacker);
                    return 0;
                }
            }
            return amount;
        }

        /// <summary>50043 안대 카메라 — 메인 음모 위협 최대 3을 슈트로 돌린다.</summary>
        public int W91EyepatchRedirect(Card scheme, int amount)
        {
            if (scheme == null || MainScheme == null || scheme != MainScheme || amount <= 0 || GameEnded)
                return amount;
            PlayerState nick = W91NickPlayer();
            if (nick == null || nick.Form != Form.Hero) return amount;
            Card prep = nick.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50043" &&
                                                      !IsTextBlanked(c));
            if (prep == null || W91SuitOf(nick) == null) return amount;
            using (As(nick))
            {
                var p = new ChoicePrompt
                {
                    Title = "안대 카메라",
                    Message = $"메인 음모에 위협 {Josa.Iga(amount)} 놓입니다. 안대 카메라를 버려 그중 최대 3을 슈트 형태에 대신 놓으시겠습니까?",
                    PreviewCode = "50043",
                    CancelLabel = "돌리지 않음"
                };
                for (int n = 1; n <= Math.Min(3, amount); n++)
                    p.Add($"위협 {Josa.Eul(n)} 슈트에 대신 놓기", n, "히어로 난입");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return amount;
                int moved = (int)p.Options[i].Tag;
                W91PlaceSuitThreat(nick, moved, "안대 카메라");
                W91DiscardPreparation(prep, nick);
                return amount - moved;
            }
        }

        /// <summary>
        /// 배반 공개 뒤 — 그랜트 워드(50022) 강제 반응 · 첩보 분석(50045) 취소 난입은
        /// 공개 해결 전 훅이 필요해 W91OfferIntelligenceAnalysisCancel로 분리한다.
        /// </summary>
        public void W91AfterTreacheryRevealed(Card treachery, PlayerState revealer)
        {
            if (treachery == null || GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card ward = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50022" &&
                                                       c.Def.Kind == CardType.Ally && !IsTextBlanked(c));
                if (ward == null) continue;
                // "당신이 배반을 공개한 뒤" — 공개한 플레이어의 그랜트 워드만.
                if (revealer != null && revealer != p) continue;
                using (As(p))
                {
                    bool canPay = W91CanSpendResource("mental");
                    var prompt = new ChoicePrompt
                    {
                        Title = "그랜트 워드",
                        Message = canPay
                            ? "[mental] 자원 1개를 소비하시겠습니까? 그러지 않으면 그랜트 워드의 공격(2)만큼 피해를 받고 그랜트 워드를 게임에서 제거합니다."
                            : "[mental] 자원이 없어 그랜트 워드의 공격(2)만큼 피해를 받고 그랜트 워드를 게임에서 제거합니다.",
                        PreviewCode = "50022",
                        Cancelable = false
                    };
                    if (canPay) prompt.Add("[mental] 자원 소비", "pay", "강제 반응");
                    prompt.Add("소비하지 않음", "skip", "강제 반응");
                    int i = Choose(prompt);
                    bool paid = canPay && i >= 0 && i < prompt.Options.Count &&
                                (string)prompt.Options[i].Tag == "pay" &&
                                W91SpendResource("mental", "그랜트 워드",
                                    "[mental] 자원 1개를 소비합니다.", ward.Def);
                    if (paid)
                    {
                        Say("그랜트 워드: [mental] 자원을 소비합니다.");
                        Ui.Refresh();
                        continue;
                    }
                    int atk = AllyAtk(ward);
                    if (!AllyLeavesPlay(ward, "게임에서 제거"))
                    {
                        p.Play.Remove(ward);
                        ResetCard(ward);
                        ward.Zone = Zone.Removed;
                    }
                    Say($"그랜트 워드: 피해 {atk}점을 받고 그랜트 워드를 게임에서 제거합니다.");
                    DealDamage(p.Identity, atk, false, "그랜트 워드");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>50045 첩보 분석 — 배반 공개 취소(슈트 위협 1 제거 비용). 취소했으면 true.</summary>
        public bool W91OfferIntelligenceAnalysisCancel(Card treachery, PlayerState revealer)
        {
            if (treachery == null || treachery.Def == null ||
                treachery.Def.Kind != CardType.Treachery || GameEnded) return false;
            // 구간48 P2 — "When you reveal"이라 공개한 플레이어의 카드만 발동한다.
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated &&
                        (revealer == null || x == revealer)).ToList())
            {
                Card prep = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50045" &&
                                                       !IsTextBlanked(c));
                if (prep == null) continue;
                Card suit = W91SuitOf(p);
                if (suit == null || suit.Threat <= 0) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "첩보 분석",
                        Message = $"첩보 분석을 버리고 슈트 위협 1을 제거해 '{treachery.Name}'의 효과를 취소하고 버리시겠습니까?",
                        PreviewCode = "50045",
                        CancelLabel = "취소하지 않음"
                    };
                    prompt.Add("버리고 취소", prep, "난입");
                    if (Choose(prompt) != 0) continue;
                    W91RemoveSuitThreat(p, 1);
                    Say($"첩보 분석: '{treachery.Name}'의 효과를 취소하고 버립니다.");
                    W91DiscardPreparation(prep, p);
                    return true;
                }
            }
            return false;
        }

        /// <summary>50051 정보 — 조우 카드 나눠준 뒤 각 카드와 덱 맨 위를 보고 교환.</summary>
        public void W91AfterEncounterDealt(PlayerState dealtTo)
        {
            if (GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card prep = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50051" &&
                                                       !IsTextBlanked(c));
                if (prep == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "정보",
                        Message = "조우 카드가 나눠졌습니다. 첩보 카드를 버려 각 플레이어에게 나눠진 조우 카드와 조우 덱 맨 위 카드를 보고 원하는 만큼 서로 바꾸시겠습니까?",
                        PreviewCode = "50051",
                        CancelLabel = "바꾸지 않음"
                    };
                    prompt.Add("정보 버리고 확인/교환", prep, "반응");
                    if (Choose(prompt) != 0) continue;
                    // 나눠진 뒷면 조우 카드 목록(플레이어별)과 덱 맨 위를 한 풀로 보고 재배치한다.
                    var pool = new List<Card>();
                    foreach (PlayerState q in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
                        pool.AddRange(q.FacedownEncounters);
                    Card top = EncounterDeck.Count > 0 ? EncounterDeck[0] : null;
                    Say("정보: 나눠진 조우 카드 — " +
                        string.Join(", ", Players.Where(x => x != null && !x.Defeated)
                            .Select(q => q.Label + ": " +
                                (q.FacedownEncounters.Count == 0 ? "없음"
                                    : string.Join("/", q.FacedownEncounters.Select(c => c.Name))))) +
                        (top != null ? $" · 조우 덱 맨 위: {top.Name}" : ""));
                    // 교환: 플레이어 A의 카드와 B의 카드(또는 덱 맨 위)를 맞바꾸는 선택을 반복 제시.
                    while (pool.Count >= 2 || (pool.Count >= 1 && top != null))
                    {
                        var swap = new ChoicePrompt
                        {
                            Title = "정보 — 교환",
                            Message = "서로 바꿀 카드 두 장을 차례로 정하세요.",
                            PreviewCode = "50051",
                            CancelLabel = "교환 종료"
                        };
                        foreach (Card c in pool) swap.Add(c.Name, c, "나눠진 카드");
                        if (top != null) swap.Add("조우 덱 맨 위: " + top.Name, top, "덱 맨 위");
                        int i1 = Choose(swap);
                        if (i1 < 0 || i1 >= swap.Options.Count) break;
                        Card first = (Card)swap.Options[i1].Tag;
                        var swap2 = new ChoicePrompt
                        {
                            Title = "정보 — 교환 상대",
                            Message = $"{Josa.QWa(first.Name)} 바꿀 카드를 정하세요.",
                            PreviewCode = "50051",
                            CancelLabel = "취소"
                        };
                        foreach (Card c in pool.Where(c => c != first)) swap2.Add(c.Name, c, "나눠진 카드");
                        if (top != null && top != first) swap2.Add("조우 덱 맨 위: " + top.Name, top, "덱 맨 위");
                        int i2 = Choose(swap2);
                        if (i2 < 0 || i2 >= swap2.Options.Count) break;
                        Card second = (Card)swap2.Options[i2].Tag;
                        W91SwapEncounterCards(first, second, ref top);
                        Say($"정보: {Josa.QWa(first.Name)} {Josa.QEul(second.Name)} 서로 바꿉니다.");
                        pool = new List<Card>();
                        foreach (PlayerState q in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
                            pool.AddRange(q.FacedownEncounters);
                    }
                    W91DiscardPreparation(prep, p);
                    Ui.Refresh();
                }
            }
        }

        private void W91SwapEncounterCards(Card a, Card b, ref Card top)
        {
            PlayerState pa = Players.FirstOrDefault(q => q != null && q.FacedownEncounters.Contains(a));
            PlayerState pb = Players.FirstOrDefault(q => q != null && q.FacedownEncounters.Contains(b));
            if (pa != null && pb != null)
            {
                pa.FacedownEncounters.Remove(a);
                pb.FacedownEncounters.Remove(b);
                pa.FacedownEncounters.Add(b);
                pb.FacedownEncounters.Add(a);
            }
            else if (pa != null && b == top)
            {
                pa.FacedownEncounters.Remove(a);
                pa.FacedownEncounters.Add(b);
                if (EncounterDeck.Count > 0) EncounterDeck[0] = a;
                top = a;
            }
            else if (pb != null && a == top)
            {
                pb.FacedownEncounters.Remove(b);
                pb.FacedownEncounters.Add(a);
                if (EncounterDeck.Count > 0) EncounterDeck[0] = b;
                top = b;
            }
        }

        /// <summary>하수인 등장 뒤 — 프리즘 가루(50052) 히어로 반응.</summary>
        public void W91OnMinionEntered(Card minion, bool isRevealed)
        {
            if (minion == null || GameEnded) return;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated &&
                                                          x.Form == Form.Hero).ToList())
            {
                Card prep = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50052" &&
                                                       !IsTextBlanked(c));
                if (prep == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "프리즘 가루",
                        Message = $"{Josa.Iga(minion.Name)} 플레이 영역에 들어왔습니다. 프리즘 가루를 버려 그 하수인을 혼란 상태로 만들고 피해 2점을 주시겠습니까?",
                        PreviewCode = "50052",
                        CancelLabel = "주지 않음"
                    };
                    prompt.Add("버리고 혼란 + 피해 2점", prep, "히어로 반응 (공격)");
                    if (Choose(prompt) != 0) continue;
                    AddStatus(minion, Status.Confused, "혼란");
                    DealDamage(minion, 2, false, "프리즘 가루");
                    W91DiscardPreparation(prep, p);
                    Ui.Refresh();
                    if (GameEnded) return;
                }
            }
        }

        /// <summary>
        /// 하수인 암약 뒤 — 레비아탄 병사(50062) 강제 반응 ·
        /// 정보원(50050)은 암약 위협 배치 전 난입이라 W91InformantRedirect로 분리.
        /// </summary>
        public void W91AfterMinionSchemes(Card minion)
        {
            if (minion == null || GameEnded) return;
            // 50062 레비아탄 병사 강제 반응
            if (minion.Def != null && minion.Def.Code == "50062" && !IsTextBlanked(minion))
            {
                PlayerState engaged = minion.EngagedWith ?? Active;
                Say("레비아탄 병사: 암약해 교전 중인 플레이어의 아이덴티티에게 피해 1점을 줍니다.");
                DealDamage(engaged.Identity, 1, false, "레비아탄 병사");
                if (GameEnded) return;
            }
            // 정리1A A8 — 퀘이크(50048)는 OfferQuakeAfterMinionSchemes 공용 처리로 이동했다
            //   (암약 활성화 종료 뒤 시점, 08012와 통일).
        }

        /// <summary>
        /// 50050 정보원 — 하수인 암약 활성화가 위협을 놓는 대신 제거하게 한다.
        /// 암약 위협량을 받아 실제 메인 음모 변화량을 돌려준다(음수=제거).
        /// </summary>
        public int W91InformantRedirect(Card minion, int threatAmount)
        {
            if (minion == null || threatAmount <= 0 || GameEnded) return threatAmount;
            foreach (PlayerState p in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                Card prep = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "50050" &&
                                                       !IsTextBlanked(c));
                if (prep == null) continue;
                using (As(p))
                {
                    var prompt = new ChoicePrompt
                    {
                        Title = "정보원",
                        Message = $"{Josa.Iga(minion.Name)} 암약합니다. 정보원을 버려 이 활성화가 위협을 놓는 대신 제거하게 하시겠습니까? (위협 {threatAmount})",
                        PreviewCode = "50050",
                        CancelLabel = "그대로 둠"
                    };
                    prompt.Add("정보원 버리고 위협 제거로 전환", prep, "난입");
                    if (Choose(prompt) != 0) continue;
                    Say($"정보원: {minion.Name}의 암약이 위협 {Josa.Eul(threatAmount)} 놓는 대신 제거합니다.");
                    W91DiscardPreparation(prep, p);
                    return -threatAmount;
                }
            }
            return threatAmount;
        }

        // ══════════════════════════════════════════════ 의무

        /// <summary>
        /// 의무 해결 — 기자 회견(50029: 플레이 영역에 남음, 일상 행동으로 버림) ·
        /// 정체 발각(50059: 공개될 때 즉시 해결). 처리했으면 true.
        /// </summary>
        public bool W91ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "50029")
            {
                PlayerState maria = W91MariaPlayer() ?? Active;
                c.Owner = maria;
                c.Zone = Zone.Play;
                if (!maria.Play.Contains(c)) maria.Play.Add(c);
                Say("기자 회견: 마리아 힐 플레이어에게 줍니다. 플레이어 단계가 끝날 때마다 조종하는 각 서포트에서 다목적 카운터 1개를 제거합니다. 일상 행동으로 아이덴티티를 소진해 버릴 수 있습니다.");
                Ui.Refresh();
                return true;
            }
            if (c.Def.Code == "50059")
            {
                PlayerState nick = W91NickPlayer() ?? Active;
                using (As(nick))
                {
                    W91ChangeSuit(nick, true, "정체 발각");
                    Card suit = W91SuitOf(nick);
                    int threat = suit != null ? suit.Threat : 0;
                    if (threat <= 0)
                    {
                        Say("정체 발각: 슈트 형태에 위협이 없어 쇄도를 얻습니다.");
                        Surge("정체 발각");
                    }
                    else
                    {
                        var p = new ChoicePrompt
                        {
                            Title = "정체 발각",
                            Message = $"슈트 형태에 위협이 {threat}개 있습니다. 하나를 선택하세요.",
                            PreviewCode = "50059",
                            Cancelable = false
                        };
                        p.Add($"피해 {threat}점 받기", "damage", "공개될 때");
                        p.Add("슈트 위협 전부 제거", "remove", "공개될 때");
                        int i = Choose(p);
                        string mode = i >= 0 && i < p.Options.Count ? (string)p.Options[i].Tag : "remove";
                        if (mode == "damage")
                        {
                            Say($"정체 발각: 피해 {threat}점을 받습니다.");
                            DealDamage(nick.Identity, threat, false, "정체 발각");
                        }
                        else
                        {
                            W91RemoveSuitThreat(nick, threat);
                            Say("정체 발각: 슈트 형태의 위협을 전부 제거합니다.");
                        }
                    }
                    ToEncounterDiscard(c);
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>기자 회견 일상 행동 — 아이덴티티 소진 → 버리기(클릭 활성화).</summary>
        public void W91PressConferenceAction(Card card)
        {
            PlayerState owner = card.Owner ?? ControllerOf(card) ?? Active;
            using (As(owner))
            {
                if (Form != Form.AlterEgo)
                {
                    Say("기자 회견은 일상 행동으로만 버릴 수 있습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                if (Identity == null || Identity.Exhausted)
                {
                    Say("아이덴티티가 이미 소진되어 기자 회견을 버릴 수 없습니다.");
                    Ui.Sound(SoundKind.Deny);
                    return;
                }
                Identity.Exhausted = true;
                DiscardPlayerCard(card);
                Say("기자 회견: 아이덴티티를 소진해 의무 카드를 버립니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 마리아 힐 네메시스

        /// <summary>지배된 무고한 이들(50032)이 플레이 영역에 있는가.</summary>
        public bool W91ControlledInnocentsInPlay()
        {
            return AllPlay.Any(c => c != null && c.Def != null && c.Def.Code == "50032" &&
                                    !IsTextBlanked(c));
        }

        /// <summary>뒷면 [[지배됨]] 하수인 런타임 정의(암약 1·공격 1·체력 1).</summary>
        public static CardDef W91ControlledDef()
        {
            return new CardDef
            {
                Code = "controlled",
                Ko = "조종당한 하수인",
                En = "Controlled Minion",
                Kind = CardType.Minion,
                Set = "maria_hill_nemesis",
                Faction = Faction.Encounter,
                Cost = -1,
                Atk = 1,
                Sch = 1,
                Hp = 1,
                Traits = "Controlled.",
                Text = "기본 암약 1, 기본 공격 1, 기본 체력 1.",
                TextEn = "Base SCH 1, base ATK 1, base hit points 1."
            };
        }

        /// <summary>덱 맨 위 카드를 뒷면 [[지배됨]] 하수인으로 놓는다(컨트롤러·악마의 원반).</summary>
        public void W91PutControlledMinion(PlayerState player, string source)
        {
            if (player == null || GameEnded) return;
            using (As(player))
            {
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                if (Deck.Count == 0) { Say(source + ": 덱이 비어 조종당한 하수인을 놓을 수 없습니다."); return; }
                Card top = Deck[0];
                Deck.RemoveAt(0);
                var minion = new Card(W91ControlledDef())
                {
                    Zone = Zone.Play,
                    MaxHp = 1,
                    Origin = top,
                    Owner = player,
                    EngagedWith = player,
                    FaceDown = true
                };
                minion.GrantedTraits.Add("Controlled");
                Minions.Add(minion);
                Say($"{source}: 덱 맨 위 카드를 뒷면 [[지배됨]] 하수인으로 {Josa.Wa(player.Label)} 교전하게 놓습니다. (암약 1·공격 1·체력 1)");
                Ui.Refresh();
            }
        }

        /// <summary>서포트 하나에서 다목적 카운터 1개 제거(컨트롤러·악마의 원반 공통).</summary>
        public void W91RemoveOneAllPurpose(string source)
        {
            var cands = W91AllSupports().Where(c => W91AllPurposeCount(c) > 0).ToList();
            if (cands.Count == 0)
            {
                Say(source + ": 다목적 카운터가 있는 서포트가 없습니다.");
                return;
            }
            Card target = cands.Count == 1 ? cands[0]
                : PickCharacter(source + " — 다목적 카운터를 제거할 서포트", cands, true);
            if (target == null) target = cands[0];
            W91RemoveAllPurpose(target, 1);
            Say($"{source}: {target.Name}에서 다목적 카운터 1개를 제거합니다.");
            Ui.Refresh();
        }

        /// <summary>50030 컨트롤러 활성화 뒤 강제 반응.</summary>
        public void W91ControllerActivated(Card controller, PlayerState target)
        {
            if (controller == null || controller.Def == null || controller.Def.Code != "50030") return;
            if (IsTextBlanked(controller) || GameEnded) return;
            PlayerState p = target ?? controller.EngagedWith ?? Active;
            W91RemoveOneAllPurpose("컨트롤러");
            if (!GameEnded && W91ControlledInnocentsInPlay())
                W91PutControlledMinion(p, "컨트롤러");
        }

        /// <summary>50031 지배된 자들의 군단 공개 — 환경 카드를 찾아 놓는다.</summary>
        public void W91ArmyRevealed(Card scheme)
        {
            if (W91ControlledInnocentsInPlay()) return;
            Card env = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "50032")
                       ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "50032")
                       ?? SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "50032");
            if (env == null)
            {
                Say("지배된 자들의 군단: 지배된 무고한 이들을 찾지 못했습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(env);
            EncounterDiscard.Remove(env);
            SetAside.Remove(env);
            Shuffle(EncounterDeck);
            Say("지배된 자들의 군단: 지배된 무고한 이들을 찾아 플레이 영역에 놓습니다.");
            PutEnvironment(env);
            Ui.Refresh();
        }

        /// <summary>50031 격파 — [[지배됨]] 하수인 전부 버리고 그 수만큼 다목적 카운터 배치.</summary>
        public void W91ArmyDefeated(Card scheme)
        {
            var controlled = Minions.Where(m => m.Def != null &&
                (m.Def.Code == "controlled" || HasTrait(m, "Controlled"))).ToList();
            foreach (Card m in controlled) W91DiscardControlled(m);
            if (controlled.Count == 0)
            {
                Say("지배된 자들의 군단: 버릴 [[지배됨]] 하수인이 없습니다.");
                Ui.Refresh();
                return;
            }
            Say($"지배된 자들의 군단: [[지배됨]] 하수인 {controlled.Count}명을 버립니다.");
            for (int i = 0; i < controlled.Count && !GameEnded; i++)
            {
                // 원문은 "서포트 하나" — [[S.H.I.E.L.D.]] 제한이 없다.
                var any = W91AllSupports();
                if (any.Count == 0) break;
                Card target = any.Count == 1 ? any[0]
                    : PickCharacter($"지배된 자들의 군단 — 다목적 카운터 {i + 1}/{controlled.Count}개를 놓을 서포트", any, true);
                if (target == null) break;
                W91PlaceAllPurpose(target, 1, "지배된 자들의 군단");
            }
            Ui.Refresh();
        }

        /// <summary>[[지배됨]] 하수인을 버린다(격파 아님 — 메인 음모 위협 없음).</summary>
        public void W91DiscardControlled(Card minion)
        {
            if (minion == null) return;
            if (Minions.Contains(minion) && W65PsionicShieldSave(minion)) return;   // 항목10 — 버림 대신 치료
            DiscardAttachmentsOf(minion, "지배됨 하수인 버림"); // 봇 전 조합 — 장착물(다용도 밴) 유실 방지
            W5FDiscardFacedownBoosts(minion);
            Minions.Remove(minion);
            Card origin = minion.Origin;
            PlayerState owner = minion.Owner ?? Active;
            minion.Origin = null;
            minion.Zone = Zone.Removed;
            if (origin != null)
            {
                ResetCard(origin);
                origin.Zone = Zone.Discard;
                if (!owner.Discard.Contains(origin)) owner.Discard.Add(origin);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 하수인 격파 훅 — [[지배됨]] 하수인(50032: 소유자 버린 더미 + 메인 음모 위협 1) ·
        /// 오리온/무한 공식은 피해 훅(W91AfterNickDamaged)에서 처리한다.
        /// </summary>
        public void W91OnMinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null) return;
            if (minion.Def.Code != "controlled") return;
            PlayerState owner = minion.Owner ?? Active;
            Card origin = minion.Origin;
            if (origin != null)
            {
                ResetCard(origin);
                origin.Zone = Zone.Discard;
                if (!owner.Discard.Contains(origin)) owner.Discard.Add(origin);
                minion.Origin = null;
            }
            if (W91ControlledInnocentsInPlay() && !GameEnded)
            {
                Say("지배된 무고한 이들: 격파된 하수인을 소유자의 버린 더미에 놓고 메인 음모에 위협 1을 놓습니다.");
                PlaceThreat(MainScheme, 1, "지배된 무고한 이들");
            }
            Ui.Refresh();
        }

        /// <summary>50033 악마의 원반 공개.</summary>
        public void W91DiabolicalDiscs()
        {
            W91RemoveOneAllPurpose("악마의 원반");
            if (!GameEnded && W91ControlledInnocentsInPlay())
                W91PutControlledMinion(Active, "악마의 원반");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 닉 퓨리 네메시스

        /// <summary>오리온에게 강인함을 준다(원하는 만큼 가질 수 있음).</summary>
        public void W91GiveOrionTough(string source)
        {
            Card orion = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "50060");
            if (orion == null) return;
            orion.ToughCards = Math.Max(orion.ToughCards, 1) + (orion.Tough ? 1 : 0);
            orion.Status |= Status.Tough;
            Say($"{source}: 오리온에게 강인함 상태 카드를 줍니다. (강인함 {orion.ToughCards}장)");
            Ui.Refresh();
        }

        /// <summary>
        /// 닉 퓨리가 피해를 받은 뒤 — 인피니티 포뮬러 확보(50061) 강제 반응:
        /// 오리온에게 강인함, 없으면 찾아서 교전 상태로 놓는다.
        /// </summary>
        public void W91AfterNickDamaged(PlayerState nick, int amount)
        {
            if (nick == null || amount <= 0 || GameEnded || !W91IsNick(nick)) return;
            Card scheme = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "50061" &&
                                                           !IsTextBlanked(s));
            if (scheme == null) return;
            Card orion = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "50060");
            if (orion != null)
            {
                W91GiveOrionTough("인피니티 포뮬러 확보");
                return;
            }
            Card found = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "50060")
                         ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "50060")
                         ?? SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "50060");
            if (found == null)
            {
                Say("인피니티 포뮬러 확보: 오리온을 찾지 못했습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(found);
            EncounterDiscard.Remove(found);
            SetAside.Remove(found);
            Shuffle(EncounterDeck);
            found.EngagedWith = nick;
            Say("인피니티 포뮬러 확보: 오리온을 찾아 닉 퓨리 플레이어와 교전 중인 상태로 플레이 영역에 놓습니다.");
            PutMinion(found);
            Ui.Refresh();
        }

        /// <summary>오리온이 피해를 받은 뒤 강제 반응 — 강인함 부여.</summary>
        public void W91AfterOrionDamaged(Card orion, int amount)
        {
            if (orion == null || orion.Def == null || orion.Def.Code != "50060") return;
            if (amount <= 0 || IsTextBlanked(orion) || GameEnded) return;
            if (!Minions.Contains(orion)) return;
            W91GiveOrionTough("오리온");
        }

        /// <summary>50063 냉동 창고 공개 — [[레비아탄]] 하수인 탐색/피해 2.</summary>
        public void W91ColdStorage()
        {
            var cands = EncounterDeck.Concat(EncounterDiscard)
                .Where(c => c.Def != null && c.Def.Kind == CardType.Minion &&
                            HasTrait(c, "Leviathan")).ToList();
            if (cands.Count == 0)
            {
                Shuffle(EncounterDeck);
                Say("냉동 창고: [[레비아탄]] 하수인이 없어 피해 2점을 받습니다.");
                DealDamage(Identity, 2, false, "냉동 창고");
                Ui.Refresh();
                return;
            }
            Card pick = cands.Count == 1 ? cands[0]
                : PickCharacter("냉동 창고 — 플레이 영역에 놓을 [[레비아탄]] 하수인", cands, true);
            if (pick == null) pick = cands[0];
            EncounterDeck.Remove(pick);
            EncounterDiscard.Remove(pick);
            Shuffle(EncounterDeck);
            pick.EngagedWith = Active;
            Say($"냉동 창고: {Josa.Eul(pick.Name)} 찾아 당신과 교전 중인 상태로 플레이 영역에 놓습니다.");
            PutMinion(pick);
            Ui.Refresh();
        }

        /// <summary>50063 부스트 ★ — 피해 1.</summary>
        public void W91ColdStorageBoost()
        {
            Say("냉동 창고 부스트: 피해 1점을 받습니다.");
            DealDamage(Identity, 1, false, "냉동 창고 부스트");
            Ui.Refresh();
        }
    }
}
