using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.6 — 카드 밖에서 처리하는 규칙.
    ///  · 메인 음모의 시작 위협(BaseThreat) — 시작·진행 시 인쇄 시작 위협 × 인원 (캉 3B 3종은 고정값)
    ///  · 타워 디펜스: 두 빌런은 상대가 체력을 가진 동안 격파되지 않는다(체력 0 유지 → 함께 격파)
    ///  · 2인 대납: 다른 플레이어의 자원 카드로 비용을 낼 수 있다(위험(Peril) 해결 중에는 불가)
    ///  · 2인: 다른 플레이어의 [행동] 카드(서포트·업그레이드)를 내 턴에 쓸 수 있다
    ///  · 24027 미스터 피어: 추가 비용을 낼 수 없으면 준비 선택 자체를 할 수 없다
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 메인 음모 시작 위협

        /// <summary>v3.6 — 이 메인 음모가 시작할 때 놓는 위협(인쇄 시작 위협 × 인원). 고정값 카드는 ×1.</summary>
        public int MainSchemeStartThreat(CardDef def)
        {
            if (def == null || def.BaseThreat <= 0) return 0;
            int scale = def.BaseThreatFixed ? 1 : KangSchemeScale;
            return def.BaseThreat * scale;
        }

        public int MainSchemeStartThreat(string code)
        {
            return MainSchemeStartThreat(CardDatabase.Get(code));
        }

        /// <summary>
        /// v3.6 — 게임 시작·음모 진행 때 메인 음모에 시작 위협을 놓는다.
        /// (원작: 1A 준비 → 1B 공개 효과 → 메인 음모에 시작 위협 → 빌런 준비 순서.)
        /// </summary>
        public void V36PlaceMainSchemeStartThreat()
        {
            if (GameEnded || MainScheme == null || MainScheme.Def == null) return;
            // 베놈 고블린(메인 음모 3장)·타워 디펜스(2장)는 각자 셋업에서 처리한다.
            if (IsVenomGoblin || IsTowerDefense) return;
            int t = MainSchemeStartThreat(MainScheme.Def);
            if (t <= 0) return;
            MainScheme.Threat = t;
            if (MainScheme != null) Threat = t;
            Say($"{MainScheme.Name}: 시작 위협 {t}" + (MainScheme.Def.BaseThreatFixed
                ? $" (인쇄값 {MainScheme.Def.BaseThreat} 고정)"
                : $" (인쇄값 {MainScheme.Def.BaseThreat} × 플레이어 {KangSchemeScale})"));
        }

        // ══════════════════════════════════════════════ 2인 대납

        /// <summary>지금 다른 플레이어의 대납을 받을 수 있는가 — 2인이고, 위험(Peril) 해결 중이 아니어야 한다.</summary>
        public bool HelpAvailable
        {
            get
            {
                if (PlayerCount <= 1 || GameEnded) return false;
                if (PerilResolving) return false;   // v3.6 — 위험 해결 중에는 자원·행동 도움까지 차단
                return Players.Count(p => !p.Defeated) > 1;
            }
        }

        /// <summary>대납에 쓸 수 있는 다른 플레이어(탈락하지 않은, 나를 뺀 모두).</summary>
        public IEnumerable<PlayerState> HelpPartners
        {
            get
            {
                if (!HelpAvailable) yield break;
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == Active || p.Defeated) continue;
                    yield return p;
                }
            }
        }

        /// <summary>v3.6 — 다른 플레이어의 손패 카드를 대납 자원 선택지로 추가한다.</summary>
        public void AddHelpPaymentOptions(List<ResourceOption> opts, Card playing = null)
        {
            // 구간60 P2 — 합동 작전(58032)이 장착된 조우 카드의 비용은 위험 중에도 도울 수 있다.
            IEnumerable<PlayerState> partners = HelpPartners;
            if (!HelpAvailable && PlayerCount > 1 && !GameEnded &&
                W105CoordinatedHelpAllows(playing))
                partners = PlayersInPlayerOrder().Where(p => p != Active && !p.Defeated);
            foreach (PlayerState p in partners)
            {
                foreach (Card c in p.Hand)
                {
                    if (c.Def == null) continue;
                    string pn = "P" + (p.Index + 1);
                    // Wave 11 구간 G — 디펜더스(64033): 아이덴티티가 [[디펜더]]인 다른 플레이어를 위해
                    //  소비할 수 있고, 값은 소비하는 플레이어가 조종하는 [[디펜더]] 캐릭터 수다(최대 4).
                    if (c.Def.Code == "64033")
                    {
                        int defendersValue = W117DefendersValue(p);
                        if (defendersValue > 0 && W117DefendersCanSpendFor(Active) &&
                            W117IdentityHasTrait(Active, "Defender"))
                            opts.Add(new ResourceOption
                            {
                                Id = "help:" + c.Uid + ":defenders",
                                Label = c.Name + " (" + CardText.IconsKo("physical", defendersValue) + ") — " + pn + " 대납",
                                Type = "physical",
                                Value = defendersValue,
                                Card = c,
                                Source = "help",
                                HelpFrom = p,
                                HelpFromIndex = p.Index
                            });
                        continue;
                    }
                    // 웨이브4 재검사 — 단결(21018): 대납하는 플레이어가 조종하는 동료 수만큼 만능.
                    if (c.Def.Code == "21018")
                    {
                        int value = Math.Min(3, p.Play.Count(x => x.Def.Kind == CardType.Ally));
                        opts.Add(new ResourceOption
                        {
                            Id = "help:" + c.Uid + ":wild",
                            Label = c.Name + " (" + CardText.IconsKo("wild", value) + ") — " + pn + " 대납",
                            Type = "wild",
                            Value = value,
                            Card = c,
                            Source = "help",
                            HelpFrom = p,
                            HelpFromIndex = p.Index
                        });
                        continue;
                    }
                    if (c.Def.Res.Count == 0)
                    {
                        opts.Add(new ResourceOption
                        {
                            Id = "help:" + c.Uid,
                            Label = c.Name + " (자원 없음) — " + pn + " 대납",
                            Type = "none",
                            Value = 0,
                            Card = c,
                            Source = "help",
                            HelpFrom = p,
                            HelpFromIndex = p.Index
                        });
                        continue;
                    }
                    var byType = new Dictionary<string, int>();
                    foreach (string r in c.Def.Res)
                    {
                        if (!byType.ContainsKey(r)) byType[r] = 0;
                        byType[r]++;
                    }
                    foreach (KeyValuePair<string, int> kv in byType)
                    {
                        // 웨이브4 재검사(발키리) — 대납으로 낸 '○○의 힘'(25022 등)도
                        // 같은 성향 카드 비용을 낼 때는 자원이 2배가 된다.
                        bool doubled = IsPowerResource(c.Def) && playing != null && playing.Def != null &&
                                       playing.Def.Faction == c.Def.Faction && kv.Key == "wild";
                        opts.Add(new ResourceOption
                        {
                            Id = "help:" + c.Uid + ":" + kv.Key,
                            Label = c.Name + " (" + CardText.IconsKo(kv.Key, doubled ? kv.Value * 2 : kv.Value) + ") — " + pn + " 대납",
                            Type = kv.Key,
                            Value = doubled ? kv.Value * 2 : kv.Value,
                            Card = c,
                            Source = "help",
                            HelpFrom = p,
                            HelpFromIndex = p.Index
                        });
                    }
                }
            }
        }


        // ══════════════════════════════════════════════ 멀티 M-7 요청형 대납

        /// <summary>
        /// 멀티 M-7 — [요청하기]를 눌렀을 때 지원자에게 넘길 부분 결제 요청을 만든다.
        /// 지원자 본인 자원(대납 선택지)만 담고, 전부/일부/0(그대로 반환)을 모두 허용한다.
        /// 엔진 상태를 바꾸지 않는 순수 변환이다 — 실제 소비는 요청자가 최종 확정한 뒤
        /// ApplyPayment 한 번으로만 일어난다. 그래서 지원 뒤 요청자가 취소하면
        /// 지원자 자원은 아직 소비된 적이 없어 원자적으로 전체 취소가 성립한다
        /// (카드 플레이는 PlayCard의 SnapshotPlay/RestorePlay가 추가로 전체를 되돌린다).
        /// </summary>
        public PaymentRequest MakeHelpSubRequest(PaymentRequest req, int helperIndex)
        {
            if (req == null) return null;
            PlayerState helper = Players.FirstOrDefault(p => p.Index == helperIndex);
            if (helper == null || helper.Defeated || helperIndex == req.PlayerIndex) return null;
            var sub = new PaymentRequest
            {
                Title = req.Title + " — 지원",
                Message = "팀원의 비용을 대신 내줄 만큼 고르세요. 안 내고 그대로 반환할 수도 있습니다.",
                CardKo = req.CardKo,
                Card = req.Card,
                PlayingCard = req.PlayingCard,
                Cost = req.Cost,
                OpenAmount = true,
                MinAmount = 0,
                RequireMix = req.RequireMix ?? "",
                RequirePhysical = req.RequirePhysical,
                PhysicalNeeded = req.PhysicalNeeded,
                RequireEnergy = req.RequireEnergy,
                EnergyNeeded = req.EnergyNeeded,
                CancelLabel = "그대로 반환",
                ConfirmLabel = "지원",
                PlayerIndex = helperIndex,
                HelpRequestAllowed = false
            };
            sub.Options.AddRange(req.Options.Where(o => o != null && o.Source == "help" &&
                                                        o.HelpFromIndex == helperIndex && o.Value > 0));
            return sub.Options.Count > 0 ? sub : null;
        }

        /// <summary>
        /// 멀티 M-7 — 지원자가 낸 몫을 빼고 요청자가 이어서 낼 남은 결제 요청.
        /// 지원 몫이 전부면 Cost 0 요청이 되고, 요청자는 확정만 하면 된다.
        /// 남은 요청에는 대납 선택지를 다시 넣지 않는다(요청은 한 번의 제어권 이전으로 끝난다).
        /// </summary>
        public PaymentRequest RemainingRequestAfterHelp(PaymentRequest req, PaymentResult help)
        {
            if (req == null) return null;
            int helped = help == null || help.Cancelled ? 0 : help.HelpTotal;
            var usedCards = new HashSet<Card>(
                (help?.Used ?? new List<ResourceOption>()).Where(o => o?.Card != null).Select(o => o.Card));
            var rest = new PaymentRequest
            {
                Title = req.Title,
                Message = req.Message,
                CardKo = req.CardKo,
                Card = req.Card,
                PlayingCard = req.PlayingCard,
                Cost = Math.Max(0, req.Cost - helped),
                DiscountInfo = req.DiscountInfo,
                RequireMix = RemainingMixAfterHelp(req.RequireMix, help),
                RequirePhysical = req.RequirePhysical,
                PhysicalNeeded = Math.Max(0, req.PhysicalNeeded -
                    (help?.Used.Where(o => o.Type == "physical" || o.Type == "wild").Sum(o => o.Value) ?? 0)),
                RequireEnergy = req.RequireEnergy,
                EnergyNeeded = Math.Max(0, req.EnergyNeeded -
                    (help?.Used.Where(o => o.Type == "energy" || o.Type == "wild").Sum(o => o.Value) ?? 0)),
                CancelLabel = req.CancelLabel,
                ConfirmLabel = req.ConfirmLabel,
                DiscountAllowed = req.DiscountAllowed,
                PlayerIndex = req.PlayerIndex,
                HelpRequestAllowed = false
            };
            rest.Options.AddRange(req.Options.Where(o => o != null && o.Source != "help" &&
                                                         (o.Card == null || !usedCards.Contains(o.Card))));
            return rest;
        }

        /// <summary>지원 몫으로 채워진 요구 칸을 뺀 나머지 혼합 조건(PaymentRules.Score와 같은 배분).</summary>
        private static string RemainingMixAfterHelp(string mix, PaymentResult help)
        {
            if (string.IsNullOrEmpty(mix)) return "";
            int e = 0, m = 0, p = 0, w = 0;
            if (help != null && !help.Cancelled)
                foreach (ResourceOption o in help.Used)
                {
                    if (o == null) continue;
                    if (o.Type == "energy") e += o.Value;
                    else if (o.Type == "mental" || o.Type == "metal") m += o.Value;
                    else if (o.Type == "physical") p += o.Value;
                    else if (o.Type == "wild") w += o.Value;
                }
            var left = new List<char>();
            foreach (char ch in mix)
            {
                bool filled = false;
                if (ch == 'e') { if (e > 0) { e--; filled = true; } }
                else if (ch == 'm') { if (m > 0) { m--; filled = true; } }
                else if (ch == 'p') { if (p > 0) { p--; filled = true; } }
                if (!filled && ch != 'a' && ch != 'w' && w > 0) { w--; filled = true; }
                if (!filled) left.Add(ch);
            }
            // 종류 무관/만능 칸은 남은 자원으로 채운다.
            var rest = new List<char>();
            foreach (char ch in left)
            {
                bool filled = false;
                if (ch == 'a')
                {
                    if (e > 0) { e--; filled = true; }
                    else if (m > 0) { m--; filled = true; }
                    else if (p > 0) { p--; filled = true; }
                    else if (w > 0) { w--; filled = true; }
                }
                else if (ch == 'w' && w > 0) { w--; filled = true; }
                if (!filled) rest.Add(ch);
            }
            return new string(rest.ToArray());
        }

        /// <summary>v3.6 — 대납으로 낸 카드를 그 플레이어의 손패에서 버린다.</summary>
        public void ApplyHelpPayment(ResourceOption o)
        {
            if (o == null || o.Card == null || o.HelpFrom == null) return;
            PlayerState owner = o.HelpFrom;
            Card c = o.Card;
            if (!owner.Hand.Contains(c)) return;
            owner.Hand.Remove(c);
            ResetCard(c);
            c.Zone = Zone.Discard;
            owner.Discard.Add(c);
            Say($"{owner.Label} 대납: {Josa.Eul(c.Name)} 자원으로 사용 (버린 더미)");
        }

        /// <summary>
        /// 결정11(2026-12-24) — 자원 요청 결제(공용). 지불할 플레이어(payer)가
        /// 자기 자원으로 낼지, 다른 플레이어에게 요청할지 고른다. 요청받은
        /// 플레이어는 확인 창에서 수락해야 자기 손패 자원 카드로 대신 낸다
        /// (확인 없이 남의 손패를 쓰는 대납과 다르다). 거절하거나 결제를
        /// 취소하면 payer의 선택으로 돌아간다(거절한 플레이어에게는 같은
        /// 결제에서 다시 요청하지 않는다). payer가 취소(declineLabel)를
        /// 고르면 false를 돌려줘 호출부가 대체 효과(조우 덱에 섞기 등)로 간다.
        /// 낼 수 있는 자원이 아무에게도 없으면 창 없이 false다.
        /// 위험(Peril) 해결 중에는 요청할 수 없다(대납과 같은 제한).
        /// </summary>
        public bool TryPayResourceWithRequest(PlayerState payer, string title, string message,
            string previewCode, CardDef cardDef, int cost, string requireMix,
            Func<ResourceOption, bool> eligible, string declineLabel,
            string ownLabel = "내 자원으로 지불한다", string payMessage = null)
        {
            if (payer == null || GameEnded || eligible == null) return false;
            var declined = new HashSet<PlayerState>();

            List<ResourceOption> OwnOptions()
            {
                using (As(payer))
                    return BuildPaymentOptions(null)
                        .Where(o => o.Source != "help" && o.Value > 0 && eligible(o)).ToList();
            }
            List<ResourceOption> PartnerHandOptions(PlayerState partner)
            {
                using (As(partner))
                    return BuildPaymentOptions(null)
                        .Where(o => o.Source == "hand" && o.Value > 0 && eligible(o)).ToList();
            }
            List<PlayerState> RequestablePartners()
            {
                if (PlayerCount <= 1 || PerilResolving) return new List<PlayerState>();
                return PlayersInPlayerOrder()
                    .Where(p => p != null && p != payer && !p.Defeated && !declined.Contains(p) &&
                                PartnerHandOptions(p).Count > 0)
                    .ToList();
            }

            while (!GameEnded)
            {
                List<ResourceOption> own = OwnOptions();
                List<PlayerState> partners = RequestablePartners();
                if (own.Count == 0 && partners.Count == 0) return false;

                var prompt = new ChoicePrompt
                {
                    Title = title,
                    Message = message,
                    PreviewCode = previewCode,
                    PlayerIndex = payer.Index,
                    PlayerLabel = payer.Label,
                    CancelLabel = declineLabel
                };
                if (own.Count > 0) prompt.Add(ownLabel, "own");
                foreach (PlayerState partner in partners)
                    prompt.Add(partner.Label + "에게 자원 요청", partner);
                int pick;
                using (As(payer)) pick = Choose(prompt);
                if (pick < 0 || pick >= prompt.Options.Count) return false;
                object tag = prompt.Options[pick].Tag;

                if (tag is string)
                {
                    // 자기 자원으로 지불 — 취소하면 선택으로 돌아간다.
                    var req = new PaymentRequest
                    {
                        Title = title, Message = payMessage ?? message,
                        Card = cardDef, Cost = cost, RequireMix = requireMix ?? "",
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(own);
                    PaymentResult pay;
                    using (As(payer)) pay = Pay(req);
                    if (pay != null && !pay.Cancelled && PaymentMeets(req, pay))
                    {
                        using (As(payer)) ApplyPayment(pay, cost);
                        return true;
                    }
                    continue;
                }

                if (tag is PlayerState requested)
                {
                    var confirm = new ChoicePrompt
                    {
                        Title = title + " — 자원 요청",
                        Message = Josa.Iga(payer.Label) + " 자원 지불을 요청합니다. " + message +
                                  " 자기 손패 자원 카드로 대신 지불할까요?",
                        PreviewCode = previewCode,
                        PlayerIndex = requested.Index,
                        PlayerLabel = requested.Label,
                        CancelLabel = "거절한다"
                    };
                    confirm.Add("지불한다", "confirm");
                    int answer;
                    using (As(requested)) answer = Choose(confirm);
                    if (answer != 0)
                    {
                        declined.Add(requested);
                        Say($"{Josa.Iga(requested.Label)} 자원 요청을 거절합니다.");
                        continue;
                    }
                    var req = new PaymentRequest
                    {
                        Title = title, Message = payMessage ?? message,
                        Card = cardDef, Cost = cost, RequireMix = requireMix ?? "",
                        CancelLabel = "취소"
                    };
                    req.Options.AddRange(PartnerHandOptions(requested));
                    PaymentResult pay;
                    using (As(requested)) pay = Pay(req);
                    if (pay != null && !pay.Cancelled && PaymentMeets(req, pay))
                    {
                        using (As(requested)) ApplyPayment(pay, cost);
                        Say($"{Josa.Iga(requested.Label)} 자원 요청을 받아 대신 지불합니다.");
                        return true;
                    }
                    // 수락 뒤 결제 취소도 거절로 보고 payer 선택으로 돌아간다.
                    declined.Add(requested);
                    Say($"{Josa.Iga(requested.Label)} 자원 지불을 취소합니다.");
                    continue;
                }

                return false;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 다른 플레이어의 [행동] 카드

        /// <summary>
        /// v3.6 — 다른 플레이어의 플레이 영역 카드를 내 턴에 발동할 수 있는가.
        /// 원작: 플레이 영역에 있는 카드의 [행동](Action)은 어느 플레이어든 자기 턴에 발동할 수 있다.
        /// 폼 제한(히어로 행동·일상 행동)이 걸린 카드는 소유자의 폼을 따르므로 여기서는 일반 [행동]만 허용한다.
        /// </summary>
        public bool CanHelpActivate(Card c)
        {
            if (c == null || c.Def == null || !HelpAvailable) return false;
            if (c.Zone != Zone.Play) return false;
            PlayerState owner = ControllerOf(c);
            if (owner == null || owner == Active) return false;
            if (owner.Defeated) return false;
            if (!(ActivatableCodes.Contains(c.Def.Code) || MtsIsActivatable(c.Def.Code) ||
                  Wave4IsActivatable(c.Def.Code) || SmIsActivatable(c.Def.Code) || W5FIsActivatable(c.Def.Code)))
                return false;
            string text = c.Def.Text ?? "";
            if (text.IndexOf("<b>히어로 행동</b>", StringComparison.Ordinal) >= 0 &&
                text.IndexOf("<b>행동</b>", StringComparison.Ordinal) < 0) return false;
            if (text.IndexOf("<b>일상 행동</b>", StringComparison.Ordinal) >= 0 &&
                text.IndexOf("<b>행동</b>", StringComparison.Ordinal) < 0) return false;
            return true;
        }

        /// <summary>v3.6 — 다른 플레이어의 카드를 발동한다(소유자 기준으로 소진·카운터 처리).</summary>
        public void ActivateHelpCard(Card c)
        {
            if (c == null) return;
            if (!CanHelpActivate(c))
            {
                Say($"{Josa.Eun(c.Name)} 지금 다른 플레이어의 도움으로 발동할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            PlayerState owner = ControllerOf(c);
            Say($"{owner.Label}의 {Josa.Eul(c.Name)} 내 턴에 발동합니다.");
            // 멀티 M-6 — 도움 활성화는 일반 활성화와 구분해 한 번만 기록한다.
            LogAction("activate-help", c);
            SuppressActivateLog++;
            try { ActivateCard(c); }
            finally { SuppressActivateLog--; }
        }


        // ══════════════════════════════════════════════ 24027 미스터 피어 — 준비 선택 자체를 막는다

        /// <summary>
        /// v3.6 — 지금 준비에 추가 비용(24027)이 붙는가. 미스터 피어가 내 교전 상태이고
        /// 대상이 히어로·동료면 참.
        /// </summary>
        public bool ReadyExtraCostApplies(Card c, PlayerState payer = null)
        {
            if (c == null) return false;
            // 확인 필요 1 — 대상은 어느 플레이어의 히어로·동료든, 비용은 준비시키는
            // 플레이어(payer, 기본 Active)가 미스터 피어와 교전 중일 때 그 플레이어가 낸다.
            bool isHero = Players.Any(p => p != null && p.Identity == c);
            if (!isHero && (c.Def == null || c.Def.Kind != CardType.Ally)) return false;
            PlayerState who = payer ?? Active;
            return Minions.Any(m => m.Def != null && m.Def.Code == "24027" && !IsTextBlanked(m) && (m.EngagedWith ?? who) == who);
        }

        /// <summary>v3.6 — 준비에 붙는 추가 비용을 지금 낼 수 있는가(24027 은 [mental] 1개).</summary>
        public bool CanPayReadyExtraCost(Card c, PlayerState payer = null)
        {
            if (!ReadyExtraCostApplies(c, payer)) return true;
            using (As(payer ?? Active))
                return BuildPaymentOptions(null).Any(o => o.Value > 0 && (o.Type == "mental" || o.Type == "wild"));
        }

        /// <summary>
        /// v3.6 — 이 카드를 준비시키는 선택지를 지금 보여 줄 수 있는가.
        /// 추가 비용을 낼 수 없으면 원작대로 '준비' 선택 자체를 할 수 없다.
        /// </summary>
        public bool ReadyOptionAllowed(Card c, PlayerState payer = null)
        {
            return !ReadyExtraCostApplies(c, payer) || CanPayReadyExtraCost(c, payer);
        }
    }
}
