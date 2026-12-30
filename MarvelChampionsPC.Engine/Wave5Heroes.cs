using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.3 — 사악한 동기 영웅 2명과 박스 공용 규칙 중 카드 밖에서 처리하는 것.
    ///  · 고스트 스파이더: 조지 스테이시에 장착한 이벤트 사용 · 웹 워리어 수
    ///  · 스파이더맨(마일즈): S.H.I.E.L.D. 카드 연동 · 웹슈터 자원
    ///  · 공용: 비용·손패·플레이 제한·동료 반응·웹 바인딩/점프 플립/덤 덤/필드 요원
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 비용·손패·플레이 제한

        /// <summary>v3.3 — 사악한 동기 카드의 비용 감소.</summary>
        public int SmCostReduction(CardDef def)
        {
            if (def == null) return 0;
            int c = 0;
            // 생명과 운명의 거미줄 — 아이덴티티가 [[웹 워리어]]면 자원 비용을 무시.
            // 웨이브5 재검사 — 재판본 30023도 같은 카드라 함께 적용한다.
            if ((def.Code == "27023" || def.Code == "30023") && SmIsWebWarriorIdentity) c += Math.Max(0, def.Cost);
            // 스파이더우먼 — 혼란 상태의 적 하나마다 1.
            if (def.Code == "27041") c += Enemies.Count(e => e.Confused);
            return c;
        }

        /// <summary>v3.3 — 사악한 동기의 플레이 제한.</summary>
        public string SmPlayBlock(Card card)
        {
            if (card == null || card.Def == null) return null;
            string code = card.Def.Code;
            // [[웹 워리어]] 카드를 조종하고 있을 때만.
            if (code == "27017" || code == "27048")
            {
                bool other = Play.Any(c => HasTrait(c, "Web-Warrior")) || SmIsWebWarriorIdentity;
                if (!other) return $"{Josa.Eun(card.Def.Ko)} [[웹 워리어]] 카드를 조종하고 있을 때만 플레이할 수 있습니다.";
            }
            // 팀업(어린 사랑) — 그웬 스테이시와 마일스 모랄레스가 모두 플레이에 있어야 한다.
            // 웨이브5 검수 A — 아이덴티티는 Play에 없으므로 전 플레이어 아이덴티티와
            //   동료판(27048 고스트 스파이더 · 27011 스파이더맨)을 함께 본다.
            if (code == "27019" || code == "27050")
            {
                bool gwen = Players.Any(p => !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "27001a")
                            || AllPlay.Any(c => c.Def.Code == "27048");
                bool miles = Players.Any(p => !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "27030a")
                             || AllPlay.Any(c => c.Def.Code == "27011" || c.Def.Code == "13019");
                if (!gwen || !miles) return $"{Josa.Eun(card.Def.Ko)} 그웬 스테이시와 마일스 모랄레스가 모두 플레이 영역에 있어야 합니다.";
            }
            return null;
        }

        /// <summary>27155 바보의 낙원 — 아이덴티티 각각 손패 크기 +2.</summary>
        public int SmHandBonus()
        {
            return SmFindInPlay("27155") != null ? 2 : 0;
        }

        /// <summary>27170 공모의 망상 — 동료·[[페르소나]] 서포트를 준비시킬 수 없다.</summary>
        public bool SmCannotReady(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Kind != CardType.Ally && !(c.Def.Kind == CardType.Support && HasTrait(c, "Persona"))) return false;
            return Identity != null && Identity.Attachments.Any(a => a.Def.Code == "27170" && !IsTextBlanked(a));
        }

        /// <summary>27127 거리의 공황 — [[장소]]·[[페르소나]] 서포트의 기본 본문 무효.</summary>
        public bool SmTextBlankedSupport(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Support) return false;
            if (SmFindInPlay("27127") == null) return false;
            return HasTrait(c, "Location") || HasTrait(c, "Persona");
        }

        /// <summary>27153 유도된 공황 — 히어로 기본 본문의 유발 능력을 해결할 수 없다.</summary>
        public bool SmBlocksHeroTriggeredAbilities =>
            Identity != null && Identity.Attachments.Any(a => a.Def.Code == "27153" && !IsTextBlanked(a));

        /// <summary>원하는 종류의 자원 N개를 소비한다(성공하면 true).
        /// <paramref name="mandatory"/>면 결제 취소 자체가 없다(2026-12-24 — 이미
        /// 소비 분기를 골랐는데 취소하면 다른 강제 분기로 떨어지는 자리용).</summary>
        public bool SmPayResource(int cost, string title, bool mandatory = false)
        {
            if (cost <= 0) return true;
            var req = new PaymentRequest
            {
                Title = title,
                Message = $"자원 {cost}개를 소비하세요.",
                Cost = cost,
                CancelLabel = mandatory ? null : "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) { Say(title + ": 취소"); return false; }
            if (pay.Total < cost)
            {
                Say($"{title}: 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return false;
            }
            ApplyPayment(pay, cost);
            return true;
        }

        /// <summary>다음 카드 한 장의 비용 감소(정부 연락관 등).</summary>
        public int PendingCostReduction;

        // ══════════════════════════════════════════════════════ 공용 도우미

        /// <summary>덱·손·버린 더미·플레이 영역에서 카드 한 장을 찾아 손에 넣는다.</summary>
        public Card SmFindToHand(string code, string reason)
        {
            Card found = null;
            foreach (PlayerState p in Players)
            {
                if (found != null) break;
                if (p == Active)
                {
                    found = Hand.FirstOrDefault(c => c.Def.Code == code);
                    if (found != null) break;
                }
                found = p.Discard.FirstOrDefault(c => c.Def.Code == code);
                if (found != null) { p.Discard.Remove(found); break; }
                found = p.Deck.FirstOrDefault(c => c.Def.Code == code);
                if (found != null) { p.Deck.Remove(found); break; }
                found = p.Play.FirstOrDefault(c => c.Def.Code == code);
                if (found != null)
                {
                    DiscardFromPlay(found, reason);
                    found = null;
                    continue;
                }
            }
            Shuffle(Deck);   // v3.15.18 — 27003 탐색(RRG p.39): 찾지 못해도 섞는다
            if (found == null) return null;
            ResetCard(found);
            found.Zone = Zone.Hand;
            EnterHand(Active, found);
            Say($"{reason}: {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
            Ui.Refresh();
            return found;
        }

        /// <summary>조지 스테이시에게 이벤트를 뒷면으로 장착한다(최대 3장).</summary>
        public bool SmAttachEventToGeorgeStacy(Card ev, string reason)
        {
            Card gs = GeorgeStacy;
            if (gs == null || ev == null) return false;
            if (gs.Attachments.Count >= 3)
            {
                Say($"{reason}: 조지 스테이시에게는 이벤트를 3장까지만 장착할 수 있습니다.");
                return false;
            }
            Hand.Remove(ev);
            Discard.Remove(ev);
            ResetCard(ev);
            ev.Zone = Zone.Play;
            ev.FaceDown = true;
            ev.Host = gs;
            gs.Attachments.Add(ev);
            Say($"{reason}: {Josa.QEul(ev.Name)} 조지 스테이시에게 뒷면으로 장착합니다. ({gs.Attachments.Count}/3)");
            Ui.Refresh();
            return true;
        }

        /// <summary>조지 스테이시에게 장착된 이벤트 하나를 골라 쓴다.</summary>
        public void SmPlayEventFromGeorgeStacy()
        {
            Card gs = GeorgeStacy;
            if (gs == null || gs.Attachments.Count == 0 || IsTextBlanked(gs))
            {
                Say("조지 스테이시: 장착된 이벤트가 없거나 본문이 무효입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var p = new ChoicePrompt { Title = "조지 스테이시", PreviewCode = "27007", CancelLabel = "넘어간다" };
            foreach (Card ev in gs.Attachments.ToList()) p.Add(ev.Name + " (뒷면 이벤트)", ev);
            int pick = Choose(p);
            if (pick < 0) return;
            Card chosen = (Card)p.Options[pick].Tag;
            // 웨이브5 검수 A — 난입/반응 전용 이벤트는 시점이 맞을 때만 각 제안 창에서 쓴다.
            //   여기서 꺼내면 시점과 무관하게 플레이할 수 있어, 옮기기 전에 막는다.
            string block = PlayBlockReason(chosen);
            if (block != null) { Say(block); Ui.Sound(SoundKind.Deny); return; }
            gs.Attachments.Remove(chosen);
            chosen.Host = null;
            chosen.FaceDown = false;
            chosen.Zone = Zone.Hand;
            EnterHand(Active, chosen);
            Say($"조지 스테이시: 장착된 {Josa.QEul(chosen.Name)} 손에 있는 것처럼 사용합니다.");
            bool played = PlayCard(chosen);
            // 구간25 재검수 — 플레이에 성공해 효과로 손에 돌아온 경우는 그대로 손에 두고
            // (블랙 팬서 23012·조캐스타 26013·발키리 25001a와 같은 판정),
            // 결제·선택 취소로 실패했을 때만 조지에게 다시 장착한다(무료로 챙기기 방지).
            // 그 사이 조지가 플레이 영역을 떠났으면 손에 챙기지 못하고 버린 더미로 간다.
            if (!played && Hand.Contains(chosen))
            {
                Hand.Remove(chosen);
                if (Play.Contains(gs) && gs.Attachments.Count < 3)
                {
                    ResetCard(chosen);
                    chosen.Zone = Zone.Play;
                    chosen.FaceDown = true;
                    chosen.Host = gs;
                    gs.Attachments.Add(chosen);
                    Say($"조지 스테이시: {Josa.QEul(chosen.Name)} 다시 뒷면으로 장착합니다. ({gs.Attachments.Count}/3)");
                }
                else
                {
                    chosen.Host = null;
                    chosen.FaceDown = false;
                    DiscardFromHand(chosen);
                    Say($"조지 스테이시: {Josa.QEun(chosen.Name)} 다시 장착할 수 없어 버립니다.");
                }
                Ui.Refresh();
            }
        }

        /// <summary>조지 스테이시를 소진하고 손의 이벤트를 장착한다(행동).</summary>
        public void SmGeorgeStacyAttachAction()
        {
            Card gs = GeorgeStacy;
            if (gs == null) return;
            if (IsTextBlanked(gs)) { Say("조지 스테이시: 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (gs.Exhausted) { Say("조지 스테이시는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (gs.Attachments.Count >= 3) { Say("조지 스테이시: 이미 이벤트 3장이 장착되어 있습니다."); Ui.Sound(SoundKind.Deny); return; }
            var events = Hand.Where(c => c.Def.Kind == CardType.Event).ToList();
            if (events.Count == 0) { Say("조지 스테이시: 손에 이벤트 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "조지 스테이시", PreviewCode = "27007", CancelLabel = "넘어간다" };
            foreach (Card ev in events) p.Add(ev.Name, ev);
            int pick = Choose(p);
            if (pick < 0) return;
            gs.Exhausted = true;
            SmAttachEventToGeorgeStacy((Card)p.Options[pick].Tag, "조지 스테이시");
        }

        // ══════════════════════════════════════════════════════ 난입 · 반응

        /// <summary>선택 반응/난입 사용 여부 창(웨이브5 검수 A 공용).</summary>
        private bool SmAskUse(string title, string message, string code, string label)
        {
            var p = new ChoicePrompt { Title = title, Message = message, PreviewCode = code, CancelLabel = "넘어간다" };
            p.Add(label);
            return Choose(p) == 0;
        }

        /// <summary>27014 공중제비 — 피해 2 방지(energy로 지불했으면 메인 음모 위협 2 제거).</summary>
        public List<ReactionOffer> SmAttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || box[0] <= 0) return list;
            Card flip = HandLikeCards().FirstOrDefault(c => c.Def.Code == "27014");
            list.Add(new ReactionOffer
            {
                Name = "공중제비",
                Label = "피해 2 방지",
                Detail = "공중제비 (손패)",
                Code = "27014",
                Card = flip,
                Title = "공중제비",
                MessageOf = () => $"[energy]로 지불하면 메인 음모 위협 2도 제거합니다. 피해 2를 방지할까요? (남은 피해 {box[0]})",
                // 웨이브5 검수 A — 냉혈하게(27029) 이벤트 잠금 중에는 쓸 수 없다.
                Available = () => !GameEnded && flip != null && IsHandLike(flip) && Form == Form.Hero && !Active.SmEventLocked,
                Use = () =>
                {
                    if (flip == null || !IsHandLike(flip) || Active.SmEventLocked) return false;
                    PaymentResult pay = MtsPayAndDiscardPay(flip, "공중제비");
                    if (pay == null) return false;
                    int real = Math.Min(2, box[0]);
                    box[0] -= real;
                    Say($"공중제비: 피해 {real}점을 방지합니다. (남은 {box[0]})");
                    bool byEnergy = pay.Used.All(o => o.Type == "energy" || o.Type == "wild") && pay.Used.Count > 0;
                    if (byEnergy && MainScheme != null && Threat > 0)
                    {
                        Say("공중제비: 메인 음모에서 위협 2를 제거합니다.");
                        RemoveThreat(MainScheme, 2, "공중제비");
                    }
                    else if (!byEnergy) Say("공중제비: [energy] 자원으로 지불하지 않아 위협은 제거하지 않습니다.");
                    SmAfterEventPlayed(flip);   // 어지러운 반사신경 · 웹 브레이슬릿
                    return true;
                }
            });
            return list;
        }

        /// <summary>
        /// 27006 거미줄 결박 — 적이 활성화하려 할 때 취소(하수인이면 피해 4).
        /// 웨이브5 검수 A — "you" 제한이 없어 다른 플레이어의 적 활성화 때도
        /// 고스트 스파이더 플레이어가 자기 손패/조지 장착본으로 쓸 수 있다.
        /// </summary>
        public bool SmOfferWebBinding(Card attacker, out bool cancelled)
        {
            cancelled = false;
            if (attacker == null || GameEnded) return false;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => !p.Defeated))
            {
                if (owner.Form != Form.Hero || owner.SmEventLocked) continue;
                Card card = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "27006");
                if (card == null) continue;
                using (As(owner))
                {
                    if (!CanAfford(ComputeCost(card.Def))) continue;
                    var p = new ChoicePrompt
                    {
                        Title = "거미줄 결박",
                        PreviewCode = "27006",
                        CancelLabel = "넘어간다"
                    };
                    p.Add($"{attacker.Name}의 활성화를 취소한다" + (attacker.Def.Kind == CardType.Minion ? " (피해 4)" : ""));
                    if (Choose(p) != 0) return false;
                    if (!MtsPayAndDiscard(card, "거미줄 결박")) return false;
                    Say($"거미줄 결박: {attacker.Name}의 활성화를 취소합니다.");
                    Ui.Animate(AnimKind.Banner, null, "거미줄 결박!");
                    cancelled = true;
                    if (attacker.Def.Kind == CardType.Minion && Enemies.Contains(attacker))
                    {
                        Say($"거미줄 결박: {attacker.Name}에게 피해 4점");
                        DealDamage(attacker, 4, false, "거미줄 결박", true);
                    }
                    SmAfterEventPlayed(card);
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 27005 피루엣 앤 펀치 — 조우 카드가 공개될 때 그 카드의 "공개될 때" 효과를 취소하고
        /// 빌런에게 부스트 아이콘+1 피해. 웨이브5 검수 A: 배반만이 아니라 모든 조우 카드,
        /// 다른 플레이어가 공개한 카드에도, 조지 장착본으로도 쓸 수 있다.
        /// 취소 대상은 When Revealed라 카드 자체(하수인·부가 음모·장착물)는 남고, 쇄도는 RRG v1.8상 When Revealed와 동등해 함께 취소된다.
        /// </summary>
        public Card SmPirouetteSuppressed;
        public bool SmOfferPirouette(Card revealed)
        {
            if (revealed == null || GameEnded || Villain == null) return false;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => !p.Defeated))
            {
                if (owner.Form != Form.Hero || owner.SmEventLocked) continue;
                Card card = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "27005");
                if (card == null) continue;
                using (As(owner))
                {
                    if (!CanAfford(ComputeCost(card.Def))) continue;
                    int dmg = revealed.Def.Boost + 1;
                    var p = new ChoicePrompt
                    {
                        Title = "피루엣 앤 펀치",
                        Message = $"'{revealed.Name}'의 \"공개될 때\" 효과를 취소하고 빌런에게 피해 {dmg}점을 줄까요?",
                        PreviewCode = "27005",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add($"사용한다 — 효과 취소 + 피해 {dmg}", card);
                    if (Choose(p) != 0) return false;
                    if (!MtsPayAndDiscard(card, "피루엣 앤 펀치")) return false;
                    dmg = CountBoostIcons(Math.Max(0, revealed.Def.Boost), new List<Card> { revealed }) + 1;   // 구간14 재검수 A
                    SmPirouetteSuppressed = revealed;
                    Say($"피루엣 앤 펀치: '{revealed.Name}'의 \"공개될 때\" 효과를 취소합니다.");
                    Card target = PickVillainForEffect("피루엣 앤 펀치 — 대상 빌런");
                    if (target != null) DealDamage(target, dmg, false, "피루엣 앤 펀치", true);
                    SmAfterEventPlayed(card);
                    Ui.Refresh();
                    return true;
                }
            }
            return false;
        }

        /// <summary>27047 덤덤 듀건 — 기본 능력 사용 시 [[S.H.I.E.L.D.]] 카드 3장까지 소진해 +1씩.</summary>
        public int SmOfferDumDum(Card ally, string kind)
        {
            if (ally == null || (ally.Def.Code != "27047" && ally.Def.Code != "50021") || GameEnded || IsTextBlanked(ally)) return 0;   // v3.16.14 — 재판(50021)
            // 웨이브5 검수 A — 처음 3장만 후보로 삼지 않고, 아이덴티티가 [[S.H.I.E.L.D.]]면 포함한다.
            //   덤 덤 자신은 기본 능력 사용으로 이미 소진되므로 제외한다.
            var shields = new List<Card>();
            if (Identity != null && !Identity.Exhausted && HasTrait(Identity, "S.H.I.E.L.D.")) shields.Add(Identity);
            shields.AddRange(Play.Where(c => HasTrait(c, "S.H.I.E.L.D.") && !c.Exhausted && c != ally));
            int bonus = 0;
            while (bonus < 3 && shields.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "덤덤 듀건",
                    PreviewCode = ally.Def.Code,
                    Message = $"[[S.H.I.E.L.D.]] 카드를 소진해 이번 {kind}에 +1씩 받습니다. (지금 +{bonus}, 최대 +3)",
                    CancelLabel = "그만둔다"
                };
                foreach (Card c in shields) p.Add(c.Name + " 소진 → +1", c);
                int pick = Choose(p);
                if (pick < 0 || pick >= p.Options.Count) break;
                Card chosen = (Card)p.Options[pick].Tag;
                shields.Remove(chosen);
                chosen.Exhausted = true;
                bonus++;
            }
            if (bonus > 0) Say($"덤덤 듀건: [[S.H.I.E.L.D.]] 카드 {bonus}장 소진 → 이번 {kind} +{bonus}");
            return bonus;
        }

        /// <summary>동료가 공격·저지한 뒤의 반응 — 에이전트 13 · 스파이더맨(27049).</summary>
        public void SmAfterAllyAction(Card ally, string kind, Card target)
        {
            if (GameEnded || ally == null || IsTextBlanked(ally)) return;
            // 보복으로 격파돼도 "공격/저지한 뒤" 반응은 해결된다(사용자 결정 2026-12-12).
            if (ally.Def.Code == "27046")
            {
                // 구간25 E5 — 다른 플레이어 서포트도, 소진된 것만, TryReady 경유(27170 등 금지 적용).
                // 정리1A A1 — 준비 금지·추가 비용을 낼 수 없는 서포트는 유효 대상이 아니며,
                //   후보가 없으면 묻지 않는다(29022와 통일).
                var supports = AllPlay.Where(c => c.Def.Kind == CardType.Support && c.Exhausted && !c.FaceDown && HasTrait(c, "S.H.I.E.L.D.") && CanBeReadied(c)).ToList();
                if (supports.Count == 0) return;
                if (!SmAskUse("에이전트 13", "[[S.H.I.E.L.D.]] 서포트 하나를 골라 준비시킬까요?", "27046", "사용한다")) return;
                Card pick = supports.Count == 1 ? supports[0] : PickCharacter("에이전트 13 — 준비", supports);
                if (pick != null && TryReady(pick, "에이전트 13"))
                {
                    Say($"에이전트 13: [[S.H.I.E.L.D.]] 서포트 {Josa.QEul(pick.Name)} 준비시킵니다.");
                }
            }
            if (ally.Def.Code == "27049" || ally.Def.Code == "52022")   // Wave 9 — 실크 팩 재판
            {
                // 구간26 E3 — 다른 플레이어의 [[웹 워리어]] 아이덴티티·동료도 후보(자신 제외).
                //   E4 — 준비는 TryReady 경유(27170 등 준비 금지 존중, 구간25에서 적용).
                var chars = new List<Card>();
                foreach (PlayerState pl in Players)
                {
                    if (pl == null || pl.Defeated) continue;
                    if (pl.Identity != null && pl.Identity != ally && HasTrait(pl.Identity, "Web-Warrior"))
                        chars.Add(pl.Identity);
                    chars.AddRange(pl.Play.Where(c => c != ally && HasTrait(c, "Web-Warrior") && c.Def.Kind == CardType.Ally));
                }
                if (chars.Count == 0) return;
                if (!SmAskUse("스파이더맨", "다른 [[웹 워리어]] 캐릭터 하나를 골라 준비시킬까요?", ally.Def.Code, "사용한다")) return;
                Card pick = chars.Count == 1 ? chars[0] : PickCharacter("스파이더맨 — 준비", chars);
                if (pick != null && TryReady(pick, "스파이더맨"))
                {
                    Say($"스파이더맨: [[웹 워리어]] {Josa.QEul(pick.Name)} 준비시킵니다.");
                }
            }
        }

        /// <summary>
        /// 27012 스파이더 UK — 방어할 때의 난입. 공격 피해를 받기 전에
        /// [[웹 워리어]] 수만큼 공격한 적에게 피해를 준다. 공격자가 격파되면 true(공격 종료).
        /// </summary>
        public bool SmSpiderUkInterrupt(Card defender, Card attacker)
        {
            if (GameEnded || defender == null || attacker == null) return false;
            if (defender.Def.Code != "27012" || IsTextBlanked(defender)) return false;
            PlayerState owner = Players.FirstOrDefault(p => p.Play.Contains(defender)) ?? defender.Owner ?? Active;
            using (As(owner))
            {
                int n = SmWebWarriorCount();
                if (n <= 0) return false;
                if (!SmAskUse("스파이더 UK", $"{attacker.Name}에게 [[웹 워리어]] 카드 수만큼 피해 {n}점을 줄까요?", "27012", $"피해 {n}점"))
                    return false;
                Say($"스파이더 UK: [[웹 워리어]] 카드 {n}장 → {attacker.Name}에게 피해 {n}점");
                DealDamage(attacker, n, false, "스파이더 UK", true);
                return !Enemies.Contains(attacker);
            }
        }

        /// <summary>동료가 방어한 뒤 — 데어데블(31014) 등.</summary>
        public void SmAfterAllyDefended(Card defender, Card attacker)
        {
            if (GameEnded || defender == null || attacker == null) return;
            if (defender.Def.Code == "31014" && Play.Contains(defender) && defender.Damage > 0 &&
                !IsTextBlanked(defender) && Enemies.Contains(attacker))
            {
                var dp = new ChoicePrompt
                {
                    Title = "데어데블",
                    Message = $"데어데블에게서 피해 1점을 {attacker.Name}에게 옮길까요?",
                    PreviewCode = "31014",
                    CancelLabel = "넘어간다"
                };
                dp.Add("피해 1점 옮기기");
                dp.Add("넘어간다");
                if (Choose(dp) == 0)
                {
                    defender.Damage = Math.Max(0, defender.Damage - 1);
                    Say($"데어데블: 피해 1점을 {attacker.Name}에게 옮깁니다.");
                    DealDamage(attacker, 1, false, "데어데블");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>
        /// 27044 현장 요원 — [[S.H.I.E.L.D.]] 동료의 결과 피해 1 방지.
        /// 웨이브5 검수 A: 히어로 난입(형태 검사), 사본마다 각각 방지 가능,
        /// 마지막 지원 카운터 제거 후 버린다(Uses).
        /// </summary>
        public bool SmPreventConsequential(Card ally, ref int amount)
        {
            if (ally == null || amount <= 0) return false;
            if (!HasTrait(ally, "S.H.I.E.L.D.")) return false;
            bool used = false;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => !p.Defeated && p.Form == Form.Hero))
            {
                foreach (Card fa in owner.Play.Where(c => c.Def.Code == "27044" && !c.Exhausted && c.Counters > 0).ToList())
                {
                    if (amount <= 0 || GameEnded) return used;
                    if (IsTextBlanked(fa)) continue;
                    using (As(owner))
                    {
                        var p = new ChoicePrompt { Title = "현장 요원", PreviewCode = "27044", CancelLabel = "넘어간다" };
                        p.Add($"소진 + 지원 카운터 1 → 피해 1 방지 (남은 {fa.Counters})");
                        if (Choose(p) != 0) continue;
                        fa.Exhausted = true;
                        fa.Counters--;
                        amount = Math.Max(0, amount - 1);
                        used = true;
                        Say($"현장 요원: 결과 피해 1점을 방지합니다. (지원 카운터 {fa.Counters})");
                        if (fa.Counters <= 0)
                        {
                            Say("현장 요원: 지원 카운터가 모두 사라져 버립니다.");
                            DiscardFromPlay(fa, "현장 요원");
                        }
                        Ui.Refresh();
                    }
                }
            }
            return used;
        }

        /// <summary>[[웹 워리어]] 동료가 플레이 영역을 떠난 뒤 — 거미줄 · 호비 · 고스트 스파이더.</summary>
        public void SmAfterAllyLeavesPlay(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (!HasTrait(ally, "Web-Warrior")) return;
            foreach (Card web in AllPlay.Where(c => (c.Def.Code == "27023" || c.Def.Code == "30023") && !IsTextBlanked(c)).ToList())
            {
                var askW = new ChoicePrompt { Title = "생명과 운명의 거미줄", Message = "플레이어 1명을 정해 카드 1장을 뽑게 할까요?", PreviewCode = web.Def.Code, CancelLabel = "넘어간다" };
                askW.Add("사용한다");
                if (Choose(askW) == 0)
                {
                    if (PlayerCount > 1)
                    {
                        PlayerState pick = ChooseOnePlayer("생명과 운명의 거미줄", "카드 1장을 뽑을 플레이어를 고르세요.");
                        if (pick != null) { using (As(pick)) DrawToHand(1); }
                    }
                    else { Say("생명과 운명의 거미줄: 카드 1장을 뽑습니다."); DrawToHand(1); }
                }
            }
            // 위대한 거미줄의 전사(30029): [[웹 워리어]] 동료가 떠나면 장착된 캐릭터 공격 +1(선택, 장착물마다).
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                var hosts = new List<Card>();
                if (pl.Identity != null && pl.Identity.Attachments.Any(a => a.Def.Code == "30029" && !IsTextBlanked(a))) hosts.Add(pl.Identity);
                hosts.AddRange(pl.Play.Where(c => c.Attachments.Any(a => a.Def.Code == "30029" && !IsTextBlanked(a))));
                foreach (Card host in hosts)
                {
                    if (GameEnded) break;
                    var askV = new ChoicePrompt { Title = "위대한 거미줄의 전사", Message = $"{Josa.Iga(host.Name)} 이번 단계가 끝날 때까지 공격 +1을 얻을까요?", PreviewCode = "30029", CancelLabel = "넘어간다" };
                    askV.Add("사용한다 — 공격 +1");
                    if (Choose(askV) == 0)
                    {
                        W5FAddPhaseTemp(host, 1, 0);   // 구간5B — 이번 단계
                        Say($"위대한 거미줄의 전사: {host.Name} 공격 +1 (이번 단계)");
                    }
                }
            }
            PlayerState allyOwner = ally.Owner != null && Players.Contains(ally.Owner) ? ally.Owner : Active;
            // 호비 스파이더맨(27017) — 선택 난입: 조우 덱 위 3장을 버리고 부스트 아이콘만큼 빌런 피해.
            if (ally.Def.Code == "27017" && !IsTextBlanked(ally) && !GameEnded)
            {
                using (As(allyOwner))
                {
                    if (SmAskUse("스파이더맨", "조우 덱 맨 위 3장을 버리고, 버린 부스트 아이콘 수만큼 빌런에게 피해를 줄까요?", "27017", "사용한다"))
                    {
                        int icons = DiscardTopBoostIcons(3, "스파이더맨");   // 구간14 재검수 A
                        if (icons > 0 && Villain != null && !GameEnded)
                        {
                            Card target = PickVillainForEffect("스파이더맨 — 대상 빌런");
                            if (target != null)
                            {
                                Say($"스파이더맨: 부스트 아이콘 {icons}개 → {target.Name}에게 피해 {icons}");
                                DealDamage(target, icons, false, "스파이더맨", true);
                            }
                        }
                    }
                }
            }
            // 고스트 스파이더(27048) — 선택 난입: 소유자 덱에서 아이덴티티 전용 이벤트를 골라 손에.
            if (ally.Def.Code == "27048" && !IsTextBlanked(ally) && !GameEnded)
            {
                using (As(allyOwner))
                {
                    if (SmAskUse("고스트 스파이더", "덱에서 아이덴티티 전용 이벤트 1장을 찾아 손에 넣을까요?", "27048", "사용한다"))
                    {
                        var events = Deck.Where(c => c.Def.Kind == CardType.Event && DeckRules.IsHeroSpecific(c.Def)).ToList();
                        if (events.Count > 0)
                        {
                            var p = new ChoicePrompt { Title = "고스트 스파이더", PreviewCode = "27048", Cancelable = false };
                            foreach (Card ev in events) p.Add(ev.Name, ev);
                            int pick = Choose(p);
                            Card found = pick >= 0 && pick < p.Options.Count ? (Card)p.Options[pick].Tag : events[0];
                            Deck.Remove(found);
                            found.Zone = Zone.Hand;
                            EnterHand(Active, found);
                            Say($"고스트 스파이더: 덱에서 {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
                        }
                        else Say("고스트 스파이더: 덱에 아이덴티티 전용 이벤트가 없습니다.");
                        Shuffle(Deck);
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 정리2 묶음1 A7 — 스카이 디스트로이어(27055·50057) 공용 처리.
        /// Response: [[S.H.I.E.L.D.]] 카드를 플레이한 뒤 소진해 적 하나에게 피해 2.
        /// 공격 라벨이 없는 피해라 경호를 무시하고, 준비 상태 사본마다 각각 반응할 수
        /// 있으며, 적이 없으면 묻지 않는다. 전에는 50057만 플레이어당 첫 사본 1장·
        /// 경호 적용·적 없어도 질문이었다. 호출 지점은 이 함수 하나로 통일한다
        /// (W91AfterCardPlayed의 50057 분기는 제거 — 이중 제시 방지).
        /// 수락한 뒤 대상 선택을 취소해도 플레이한 카드가 롤백되지 않는다.
        /// </summary>
        public void SmAfterCardPlayed(Card card)
        {
            if (GameEnded || card == null || card.Def == null) return;
            if (!HasTrait(card, "S.H.I.E.L.D.")) return;
            foreach (Card sd in Play.Where(c => c.Def != null &&
                         (c.Def.Code == "27055" || c.Def.Code == "50057") &&
                         !c.Exhausted && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || Enemies.Count() == 0) return;
                if (!Play.Contains(sd) || sd.Exhausted) continue;
                if (!SmAskUse("스카이 디스트로이어", "소진하고 적 하나에게 피해 2점을 줄까요?", sd.Def.Code, "소진 → 피해 2")) continue;
                Card target;
                SuppressPlayCancelDepth++;
                try { target = PickEnemy("스카이 디스트로이어 — 피해 2", true, true, true); }
                finally { SuppressPlayCancelDepth--; }
                if (target == null) continue;
                sd.Exhausted = true;
                Say($"스카이 디스트로이어: {target.Name}에게 피해 2");
                // 공격이 아닌 피해라 효과 범위를 스카이 디스트로이어로 열어
                // 플레이한 [[Attack]] 이벤트의 라벨을 상속하지 않게 한다.
                using (EffectScope(sd)) DealDamage(target, 2, false, "스카이 디스트로이어");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════════════ 시나리오 밖 반응

        /// <summary>빌런 페이즈 시작 — 네메시스 재생(27026·27027) · 탈선(27179) 속도 카운터.</summary>
        public void SmVillainPhaseStart()
        {
            // 웨이브5 검수 A — 네메시스(27026·27027)는 사악한 동기 시나리오 밖에서도
            //   나올 수 있어 IsSm 게이트를 걸지 않는다. 재생 연구는 적 각각 1점,
            //   리저드는 자기 자신 1점이라 둘 다 있으면 리저드는 총 2점 치료받는다.
            Card research = SmFindInPlay("27026");
            var lizards = Minions.Where(m => m.Def.Code == "27027" && !IsTextBlanked(m)).ToList();
            if ((research != null && !IsTextBlanked(research)) || lizards.Count > 0)
            {
                if (research != null && !IsTextBlanked(research))
                {
                    Say("재생 연구: 빌런 페이즈 시작 — 적 각각의 피해 1점을 치료합니다.");
                    foreach (Card e in Enemies.Where(x => x != null).ToList()) Heal(e, 1);
                }
                foreach (Card lizard in lizards)
                {
                    Say("리저드: 빌런 페이즈 시작 — 리저드의 피해 1점을 치료합니다.");
                    Heal(lizard, 1);
                }
                Ui.Refresh();
            }
            if (!IsSm) return;
            foreach (Card s in SideSchemes.Where(x => x.Def.Code == "27179").ToList())
            {
                s.Counters++;
                Say($"탈선: 속도 카운터 +1 (총 {s.Counters})");
                if (s.Counters >= 2)
                {
                    Say("탈선: 속도 카운터 2개 — 이 카드를 게임에서 제거하고 각 플레이어의 덱 위 3장을 버립니다.");
                    SideSchemes.Remove(s);
                    foreach (Card a in s.Attachments.ToList()) { a.Host = null; ToEncounterDiscard(a); }
                    s.Attachments.Clear();
                    ResetCard(s);
                    s.Zone = Zone.Removed;
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated) continue;
                        using (As(p)) DiscardTopCards(3, "탈선");
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>하수인·부가 음모가 격파된 뒤 — 공개적 분노(27174) 선택 반응: 악명 카운터 1 제거.</summary>
        public void SmAfterBadPublicity()
        {
            if (!IsSm || SmBadPublicity == null || GameEnded) return;
            Card outcry = SmBadPublicity;
            if (outcry.Zone != Zone.Play || outcry.Counters <= 0 || IsTextBlanked(outcry)) return;
            var p = new ChoicePrompt
            {
                Title = "공개적 분노",
                Message = $"하수인·부가 음모가 격파되었습니다. 악명 카운터 1개를 제거할까요? (남은 {outcry.Counters})",
                PreviewCode = outcry.Def.Code,
                CancelLabel = "넘어간다"
            };
            p.Add("악명 카운터 1개를 제거한다");
            if (Choose(p) != 0) return;
            outcry.Counters--;
            Say($"공개적 분노: 악명 카운터 1개 제거 (남은 {outcry.Counters})");
            if (outcry.Counters <= 0)
            {
                // Uses 카운터가 모두 사라지면 버려지고, 승리 1이라 승리 영역으로 간다.
                foreach (PlayerState pl in Players) pl.Play.Remove(outcry);
                ResetCard(outcry);
                outcry.Zone = Zone.Victory;
                if (!VictoryDisplay.Contains(outcry)) VictoryDisplay.Add(outcry);
                SmBadPublicity = null;
                Say("공개적 분노: 악명 카운터가 모두 사라져 승리 영역에 넣습니다. (승리 1)");
            }
            Ui.Refresh();
        }

        /// <summary>조우/모듈러의 정적 능력 — 공격·암약 보정.</summary>
        public int SmVillainAtkBonus()
        {
            if (Villain == null) return 0;   // 모듈러는 다른 시나리오에서도 작동한다
            int v = 0;
            // 27103 고양된 사기 — 장착된 빌런 공격 +X(플레이 영역의 빌런 수).
            foreach (Card a in Villain.Attachments)
                if (a.Def.Code == "27103") v += CrewVillains.Count > 0 ? CrewVillains.Count : 1;
            // 27145 팀워크가 꿈을 이뤄 — 적 각각 공격 +1.
            if (SmFindInPlayActive("27145") != null) v += 1;
            return v;
        }

        public int SmVillainSchemeBonus()
        {
            if (Villain == null) return 0;
            int v = 0;
            if (SmFindInPlayActive("27145") != null) v += 1;
            return v;
        }

        public int SmMinionAtkStaticBonus(Card m)
        {
            if (m == null || m.Def == null) return 0;
            int v = 0;
            if (SmFindInPlayActive("27145") != null) v += 1;
            if (m != null && m.Def.Code == "27154" && !IsTextBlanked(m))
                v += (m.EngagedWith ?? Active).Hand.Count(c => DeckRules.IsHeroSpecific(c.Def));
            return v;
        }

        public int SmMinionSchemeBonus(Card m)
        {
            if (m == null || m.Def == null) return 0;
            int v = 0;
            if (SmFindInPlayActive("27145") != null) v += 1;
            if (m != null && m.Def.Code == "27154" && !IsTextBlanked(m))
                v += (m.EngagedWith ?? Active).Hand.Count(c => DeckRules.IsHeroSpecific(c.Def));
            return v;
        }

        /// <summary>27143 합동 작전 — 적 각각 가속 아이콘 1(적 수만큼).</summary>
        public int SmExtraAccel()
        {
            int v = SmFindInPlayActive("27143") != null ? Enemies.Count(e => e != null) : 0;
            // 웨이브5 검수 A — 27057 먹잇감 추적 위 가속 카운터도 가속 합계에 더한다
            //   (인쇄 가속 아이콘은 AccelIconsInPlay가 따로 센다).
            v += SideSchemes.Where(x => x.Def.Code == "27057").Sum(x => Math.Max(0, x.Counters));
            return v;
        }

        /// <summary>27144 그림자 속에 숨어 — 적 각각 수렁 아이콘 1(적 수만큼).</summary>
        public int SmExtraHazard()
        {
            return SmFindInPlayActive("27144") != null ? Enemies.Count(e => e != null) : 0;
        }

        // ══════════════════════════════════════════════════════ S.H.I.E.L.D. 기술 (캠페인)

        // 웨이브5 재검사 D — 기술 보정은 조종 플레이어 본인에게만 붙는다(전에는 AllPlay를 봐서
        //   상대 플레이어의 기술까지 내 수치에 더해졌다). 본문이 무효면 보정도 없다.
        public bool SmHasTech(string code) =>
            Play.Any(c => c.Def != null && c.Def.Code == code && !IsTextBlanked(c));

        /// <summary>27191 심비오트 슈트 — 기본 능력 각각 +1.</summary>
        public int SmSymbioteSuitBonus() => SmHasTech("27191") ? 1 : 0;

        public int SmTechHpBonus()
        {
            if (SmHasTech("27183a")) return 2;
            if (SmHasTech("27183b")) return 3;
            return 0;
        }

        public int SmTechAtkBonus()
        {
            int v = 0;
            if (SmHasTech("27184a")) v += 1;
            if (SmHasTech("27184b")) v += 2;
            if (SmHasTech("27187b")) v += 1;
            v += SmSymbioteSuitBonus();   // 27191
            if (SmHasTech("27188a") || SmHasTech("27188b")) v -= 1;
            return v;
        }

        public int SmTechThwBonus()
        {
            int v = 0;
            if (SmHasTech("27184a") || SmHasTech("27184b")) v -= 1;
            if (SmHasTech("27186a")) v += 1;
            if (SmHasTech("27186b")) v += 2;
            v += SmSymbioteSuitBonus();   // 27191
            return v;
        }

        public int SmTechDefBonus()
        {
            int v = SmSymbioteSuitBonus();   // 27191
            if (SmHasTech("27188b")) v += 2;
            else if (SmHasTech("27188a")) v += 1;
            return v;
        }

        public int SmTechRetaliate()
        {
            return (SmHasTech("27188a") || SmHasTech("27188b")) ? 1 : 0;
        }

        /// <summary>27184 레이저 고글 — 기본 공격이 압살(개량은 관통도).</summary>
        public bool SmBasicAttackOverkill => SmHasTech("27184a") || SmHasTech("27184b");
        public bool SmBasicAttackPiercing => SmHasTech("27184b");

        /// <summary>27186 망막 디스플레이 — 기본 저지가 위기 아이콘을 무시한다.</summary>
        public bool SmIgnoreCrisis => SmHasTech("27186a") || SmHasTech("27186b");

        /// <summary>27186 — 기본 저지는 위협이 가장 많은 음모에만.</summary>
        public bool SmBasicThwartHighestOnly => SmHasTech("27186a") || SmHasTech("27186b");

        /// <summary>27186 — 기본 저지가 순찰을 무시한다(개량).</summary>
        public bool SmIgnorePatrol => SmHasTech("27186b");

        /// <summary>이 음모가 지금 위협이 가장 많은 음모인가.</summary>
        public bool IsHighestThreatScheme(Card scheme)
        {
            if (scheme == null) return false;
            int t = scheme == MainScheme ? Threat : scheme.Threat;
            if (scheme == MainScheme && IsVenomGoblin) t = Threat;
            if (MainScheme != null && MainScheme != scheme && Threat > t) return false;
            if (IsVenomGoblin)
                foreach (Card m in SmMains)
                {
                    if (m == scheme) continue;
                    if (m.Threat > t) return false;
                }
            foreach (Card s in VisibleSideSchemes()) // 구간11 재검수 B: 타시간대 3B 위협 제외
                if (s != scheme && s.Threat > t) return false;
            return true;
        }

        /// <summary>
        /// 27182 소형 다트 — 히어로 반응: 히어로가 공격한 뒤(기본 공격만이 아니다).
        /// 공용 공격 경로(StrikeAndRetaliate)에서 공격마다 부른다.
        /// </summary>
        public void SmAfterHeroAttackDarts()
        {
            if (GameEnded || Form != Form.Hero) return;
            foreach (Card dart in Play.Where(c => (c.Def.Code == "27182a" || c.Def.Code == "27182b") && c.Counters > 0 && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || Enemies.Count() == 0) break;
                var p = new ChoicePrompt { Title = dart.Name, PreviewCode = dart.Def.Code, CancelLabel = "넘어간다" };
                p.Add(dart.Def.Code == "27182b" ? "다트 카운터 1 → 서로 다른 적 2명까지에게 피해 1씩" : "다트 카운터 1 → 적 하나에게 피해 1");
                if (Choose(p) != 0) continue;
                dart.Counters--;
                Say($"{dart.Name}: 다트 카운터 1개 제거 (남은 {dart.Counters})");
                if (dart.Def.Code == "27182b")
                {
                    var picked = new List<Card>();
                    for (int k = 0; k < 2; k++)
                    {
                        Card t = PickEnemy(dart.Name + " — 피해 1", true, true, true, picked);
                        if (t == null) break;
                        picked.Add(t);
                        DealDamage(t, 1, false, dart.Name);
                        if (GameEnded) break;
                    }
                }
                else
                {
                    Card t = PickEnemy(dart.Name + " — 피해 1", true, true, true);
                    if (t != null) DealDamage(t, 1, false, dart.Name);
                }
                Ui.Refresh();
            }
        }

        /// <summary>27187 충격 너클 — 히어로 반응: 기본 공격 뒤 선택해 조우 덱 위를 버린다.</summary>
        public void SmAfterBasicAttack(Card target)
        {
            if (GameEnded || Form != Form.Hero) return;
            foreach (Card kn in Play.Where(c => (c.Def.Code == "27187a" || c.Def.Code == "27187b") && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded) break;
                var p = new ChoicePrompt
                {
                    Title = kn.Name,
                    Message = "기본 공격 뒤입니다. 조우 덱 맨 위 카드를 버려 기절을 노릴까요?",
                    PreviewCode = kn.Def.Code,
                    CancelLabel = "넘어간다"
                };
                p.Add("조우 덱 맨 위 카드를 버린다");
                if (Choose(p) != 0) continue;
                Card top;
                int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                if (top == null) break;
                Say($"{kn.Name}: 조우 덱 위 {Josa.QEul(top.Name)} 버립니다. (부스트 {icons})");
                int limit = kn.Def.Code == "27187b" ? 1 : 0;
                if (icons <= limit && target != null && Enemies.Contains(target))
                {
                    Say($"{kn.Name}: 부스트 아이콘 {icons}개 → {Josa.Eul(target.Name)} 기절시킵니다.");
                    AddStatus(target, Status.Stunned, "기절");
                }
            }
            Ui.Refresh();
        }

        /// <summary>27183b 충격 흡수 슈트(개량) — 공격 피해 1 방지(덱 위 1장 버리기).</summary>
        public int SmPreventAttackDamage(int amount)
        {
            if (GameEnded || amount <= 0) return amount;
            Card suit = Play.FirstOrDefault(c => c.Def.Code == "27183b" && !IsTextBlanked(c));
            if (suit == null || (Deck.Count == 0 && Discard.Count == 0)) return amount;
            var p = new ChoicePrompt { Title = "충격 흡수 슈트", PreviewCode = "27183b", CancelLabel = "넘어간다" };
            p.Add("덱 맨 위 카드를 버리고 피해 1 방지");
            if (Choose(p) != 0) return amount;
            DiscardTopCards(1, "충격 흡수 슈트");
            Say("충격 흡수 슈트: 피해 1점을 방지합니다.");
            return Math.Max(0, amount - 1);
        }

        /// <summary>27183a 충격 흡수 슈트(기본) — 빌런 페이즈 시작에 자원 1로 피해 -1.</summary>
        public void SmCdSuitPhaseStart()
        {
            Active.SmCdSuitActiveThisPhase = false;
            if (Form != Form.Hero) return;   // 히어로 난입
            Card suit = Play.FirstOrDefault(c => c.Def.Code == "27183a" && !IsTextBlanked(c));
            if (suit == null) return;
            var p = new ChoicePrompt { Title = "충격 흡수 슈트", PreviewCode = "27183a", CancelLabel = "넘어간다" };
            p.Add("자원 1을 소비해 이번 페이즈 공격 피해 -1");
            if (Choose(p) != 0) return;
            if (!SmPayResource(1, "충격 흡수 슈트")) return;
            Active.SmCdSuitActiveThisPhase = true;
            Say("충격 흡수 슈트: 이번 빌런 페이즈 동안 적의 공격마다 피해 -1");
        }

        /// <summary>
        /// 27189 손목 항법 장치 — 강제 반응: 하수인·부가 음모가 플레이에 들어온 뒤 그 카드에 장착한다.
        /// 이미 다른 카드에 장착돼 있어도 새 카드로 옮긴다. 소유 플레이어 기준으로 찾는다.
        /// </summary>
        public void SmWristNavigatorEnter(Card c)
        {
            if (c == null || GameEnded) return;
            Card nav = null;
            PlayerState owner = null;
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated) continue;
                nav = pl.Play.FirstOrDefault(n => n.Def.Code == "27189a" || n.Def.Code == "27189b");
                if (nav != null) { owner = pl; break; }
            }
            if (nav == null)
            {
                var hosts = new List<Card>();
                hosts.AddRange(Minions); hosts.AddRange(SideSchemes);
                foreach (Card h in hosts)
                {
                    if (h == c) continue;
                    nav = h.Attachments.FirstOrDefault(a => a.Def.Code == "27189a" || a.Def.Code == "27189b");
                    if (nav != null) { h.Attachments.Remove(nav); owner = nav.Owner; break; }
                }
            }
            if (nav == null || IsTextBlanked(nav)) return;
            if (owner != null) owner.Play.Remove(nav);
            if (nav.Owner == null) nav.Owner = owner;
            nav.Zone = Zone.Play;
            nav.Host = c;
            if (!c.Attachments.Contains(nav)) c.Attachments.Add(nav);
            Say($"손목 항법 장치: '{c.Name}'에게 장착합니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 27189 — 난입: 장착된 카드가 격파될 때 소유자가 카드 1장(개량 2장 + 1장 버리기)을 뽑고
        /// 이 카드는 소유자의 플레이 영역으로 돌아온다. 격파 처리의 장착물 정리 전에 부른다.
        /// </summary>
        public void SmWristNavigatorDefeated(Card host)
        {
            if (host == null) return;
            var nav = host.Attachments.FirstOrDefault(a => a.Def.Code == "27189a" || a.Def.Code == "27189b");
            if (nav == null) return;
            host.Attachments.Remove(nav);
            nav.Host = null;
            PlayerState owner = nav.Owner != null && Players.Contains(nav.Owner) && !nav.Owner.Defeated
                ? nav.Owner : Active;
            bool enhanced = nav.Def.Code == "27189b";
            using (As(owner))
            {
                bool use = !GameEnded && !IsTextBlanked(nav);
                if (use)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "손목 항법 장치",
                        Message = enhanced ? "장착된 카드가 격파됩니다. 카드 2장을 뽑고 1장을 버릴까요?"
                                           : "장착된 카드가 격파됩니다. 카드 1장을 뽑을까요?",
                        PreviewCode = nav.Def.Code,
                        CancelLabel = "넘어간다"
                    };
                    p.Add(enhanced ? "카드 2장을 뽑고 1장을 버린다" : "카드 1장을 뽑는다");
                    use = Choose(p) == 0;
                }
                if (use)
                {
                    Say($"손목 항법 장치: 장착된 카드가 격파되어 카드 {(enhanced ? 2 : 1)}장을 뽑습니다.");
                    DrawToHand(enhanced ? 2 : 1);
                    if (enhanced && Hand.Count > 0 && !GameEnded)
                    {
                        Card pick = PickCharacter("손목 항법 장치 — 버릴 카드", new List<Card>(Hand), true);
                        if (pick != null) DiscardFromHand(pick, "손목 항법 장치");
                    }
                }
                nav.Zone = Zone.Play;
                if (!Play.Contains(nav)) Play.Add(nav);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 장착 카드(빌런·아이덴티티 장착물)의 히어로 행동 — ActivateCard 에서 부른다.
        /// (검증기: 장착 카드는 Activate 트리거를 쓸 수 없다.)
        /// </summary>
        public bool SmAttachmentHeroAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code == "27065") { SmCityStreetsAction(); return true; }
            if (code == "27133") return SmVolunteerWorkAction(c);
            if (code == "27153") return SmInducedPanicAction(c);
            if (code == "27025" || code == "27056" || code == "27132") return SmObligationAction(c);
            if (code == "27089" || code == "27120" || code == "27147" || code == "27148" ||
                code == "27149" || code == "27150" || code == "27151" || code == "27152" ||
                code == "27164" || code == "27181" || code == "27170" || code == "27171")
            {
                return SmAttachmentDiscardAction(c);
            }
            if (code == "27136") return SmSuperiorGliderAction(c);
            return false;
        }

        /// <summary>27133 자원봉사 — 일상 행동: 자원 2 → 일상 REC만큼 위협 제거, [[시민]]이면 1장 드로우.
        /// 웨이브5 재검사 C — 전에는 일상 행동 자체가 없어 위협을 제거할 방법이 없었다.</summary>
        private bool SmVolunteerWorkAction(Card c)
        {
            if (Form != Form.AlterEgo) { Say("자원봉사: 일상 행동입니다."); return true; }
            if (!SideSchemes.Contains(c)) { Say("자원봉사: 플레이 영역에 없습니다."); return true; }
            if (!SmPayResource(2, c.Name)) return true;
            int rec = HeroRec;
            Say($"자원봉사: 자원 2개를 소비해 위협 {rec}을 제거합니다.");
            RemoveThreat(c, rec, "자원봉사");
            if (!GameEnded && HasTrait(Identity, "Civilian"))
            {
                Say("자원봉사: [[시민]] 특성이라 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>27153 유도된 공황 — 일상 행동: 손의 아이덴티티 전용 카드 1장을 무작위로 버리고 이 카드를 버린다.</summary>
        private bool SmInducedPanicAction(Card c)
        {
            if (Form != Form.AlterEgo) { Say("유도된 공황: 일상 행동입니다."); return true; }
            var cards = Hand.Where(x => DeckRules.IsHeroSpecific(x.Def)).ToList();
            if (cards.Count == 0) { Say("유도된 공황: 버릴 아이덴티티 전용 카드가 없습니다."); return true; }
            Card lost = cards[Rng.Next(cards.Count)];
            DiscardFromHand(lost, "유도된 공황");
            c.Host?.Attachments.Remove(c);
            if (Identity != null) Identity.Attachments.Remove(c);
            c.Host = null;
            ToEncounterDiscard(c);
            Say("유도된 공황: 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>장착 카드의 '히어로 행동: … → 이 카드를 버린다' 계열.</summary>
        private bool SmAttachmentDiscardAction(Card c)
        {
            string code = c.Def.Code;
            // 웨이브5 재검사 D — 27170은 일상 행동, 27181은 형태 무관 행동이다(전에는 둘 다 히어로 행동으로 막혔다).
            if (code == "27170" && Form != Form.AlterEgo) { Say($"{Josa.Eun(c.Name)} 일상 행동입니다."); return true; }
            if (code != "27170" && code != "27181" && Form != Form.Hero) { Say($"{Josa.Eun(c.Name)} 히어로 행동입니다."); return true; }
            switch (code)
            {
                case "27089":   // 거대한 환각 — 자원 1 + 조우 덱 위 2장을 내 덱에 섞고 버린다.
                    if (!SmPayResource(1, c.Name)) return true;
                    for (int i = 0; i < 2; i++)
                    {
                        Card top = TopEncounter();
                        if (top == null) break;
                        top.Zone = Zone.Deck;
                        top.FaceDown = true;   // 구간26 E8 — 덱에 섞는 조우 카드는 뒷면
                        Deck.Add(top);
                    }
                    Shuffle(Deck);
                    Say("거대한 환각: 조우 덱 위 2장을 덱에 섞어 넣고 이 카드를 버립니다.");
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Ui.Refresh();
                    return true;
                case "27120":   // 우리는 하나 — 기본 자원 3종을 소비.
                    {
                        var req = new PaymentRequest
                        {
                            Title = c.Name,
                            Message = "[energy] [mental] [physical] 자원을 소비하세요.",
                            Cost = 3,
                            RequireMix = "emp",
                            Card = c.Def,
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return true;
                        ApplyPayment(pay, 3);
                        Say("우리는 하나: 이 카드를 버립니다.");
                        c.Host?.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Ui.Refresh();
                        return true;
                    }
                case "27147":   // 팔 대포 — 비용이 가장 높은 업그레이드를 버리고 이 카드를.
                    if (!SmDiscardHighestUpgrade("팔 대포")) return true;
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Say("팔 대포: 이 카드를 버립니다.");
                    return true;
                case "27148":   // 이온 부츠 — [energy][mental][physical] 자원 소비
                    {
                        var req = new PaymentRequest
                        {
                            Title = c.Name,
                            Message = "[energy] [mental] [physical] 자원을 소비하세요.",
                            Cost = 3,
                            RequireMix = "emp",
                            Card = c.Def,
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return true;
                        ApplyPayment(pay, 3);
                    }
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Say("이온 부츠: 이 카드를 버립니다.");
                    return true;
                case "27149":   // 운동 에너지 갑옷 — 간접 피해 3
                    AssignDamage(3, c.Name);
                    if (GameEnded) return true;
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Say("운동 에너지 갑옷: 이 카드를 버립니다.");
                    return true;
                case "27150":   // 네오카본 비늘 — 빌런(픽서 리다이렉트면 픽서)에게 강인함 + 뒷면 부스트 1
                    {
                        Card refTarget = W97VillainRefTarget(c);   // 구간52 P7
                        if (refTarget != null)
                        {
                            AddStatus(refTarget, Status.Tough, "강인함");
                            if (refTarget == Villain) SmPlaceBoostOnVillain("네오카본 비늘");
                            else
                            {
                                Card bc = TopEncounter();
                                if (bc != null)
                                {
                                    bc.Zone = Zone.SetAside; bc.FaceDown = true;
                                    refTarget.FacedownBoosts.Add(bc);
                                    Say("네오카본 비늘: " + refTarget.Name + "에게 뒷면 부스트 카드 1장");
                                }
                            }
                        }
                    }
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Say("네오카본 비늘: 이 카드를 버립니다.");
                    return true;
                case "27151":   // 스파이크 건틀릿 — 빌런이 공격, 피해를 받지 않았으면 버린다.
                    {
                        int before = Identity != null ? Identity.Damage : 0;
                        Card refTarget = W97VillainRefTarget(c);   // 구간52 P7
                        if (refTarget != null && refTarget != Villain && Minions.Contains(refTarget))
                            MinionAttack(refTarget);
                        else VillainAttacks("스파이크 건틀릿");
                        bool hurt = Identity != null && Identity.Damage > before;
                        if (!GameEnded && !hurt)
                        {
                            c.Host?.Attachments.Remove(c);
                            c.Host = null;
                            ToEncounterDiscard(c);
                            Say("스파이크 건틀릿: 피해를 받지 않아 이 카드를 버립니다.");
                        }
                        else Say("스파이크 건틀릿: 공격에 피해를 받아 이 카드는 남습니다.");
                        return true;
                    }
                case "27152":   // 추적 디스플레이 — 캐릭터 소진 + 손에서 무작위 1장, 이 카드를 버린다.
                    {
                        var ready = new List<Card>();
                        if (Identity != null && !Identity.Exhausted) ready.Add(Identity);
                        ready.AddRange(Play.Where(x => x.Def.Kind == CardType.Ally && !x.Exhausted));
                        if (ready.Count == 0) { Say("추적 디스플레이: 소진할 캐릭터가 없습니다."); return true; }
                        if (Hand.Count == 0) { Say("추적 디스플레이: 버릴 손패가 없습니다."); return true; }
                        Card ch = ready.Count == 1 ? ready[0] : PickCharacter("추적 디스플레이 — 소진", ready);
                        if (ch == null) return true;
                        ch.Exhausted = true;
                        SmDiscardRandomFromHand("추적 디스플레이");
                        c.Host?.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Say("추적 디스플레이: 이 카드를 버립니다.");
                        return true;
                    }
                case "27164":   // 급조 무기 — [mental][physical][energy] 각 1개
                    {
                        var req = new PaymentRequest
                        {
                            Title = c.Name,
                            Message = "[mental] [physical] [energy] 자원을 소비하세요.",
                            Cost = 3,
                            RequireMix = "mpe",
                            Card = c.Def,
                            CancelLabel = "취소"
                        };
                        req.Options.AddRange(BuildPaymentOptions(null));
                        PaymentResult pay = Pay(req);
                        if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return true;
                        ApplyPayment(pay, 3);
                    }
                    c.Host?.Attachments.Remove(c);
                    c.Host = null;
                    ToEncounterDiscard(c);
                    Say("급조 무기: 이 카드를 버립니다.");
                    return true;
                case "27170":   // 공모의 망상 — 동료/페르소나 서포트 1장을 버리고 이 카드를.
                    {
                        var pool = Play.Where(x => !x.Def.Permanent && (x.Def.Kind == CardType.Ally ||
                                                   (x.Def.Kind == CardType.Support && HasTrait(x, "Persona")))).ToList();
                        if (pool.Count == 0) { Say("공모의 망상: 버릴 동료·페르소나 서포트가 없습니다."); return true; }
                        Card pick = pool.Count == 1 ? pool[0] : PickCharacter("공모의 망상", pool);
                        if (pick == null) return true;
                        DiscardFromPlay(pick, "공모의 망상");
                        if (Identity != null) Identity.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Say("공모의 망상: 이 카드를 버립니다.");
                        return true;
                    }
                case "27171":   // 조종된 정신 — 본문 무효(장착 동료) — 해제 행동은 없다.
                    Say("조종된 정신: 장착된 동료는 본문 없는 하수인으로 취급됩니다.");
                    return true;
                case "27181":   // 밀고자는 맞는다 — 베놈 소진 + 같은 종류 자원 2.
                    {
                        Card venom = AllPlay.FirstOrDefault(x => x.Def.Code == "27190");
                        if (venom == null) { Say("밀고자는 맞는다: 베놈이 없습니다."); return true; }
                        if (venom.Exhausted) { Say("밀고자는 맞는다: 베놈이 이미 소진되었습니다."); return true; }
                        if (!SmPaySameType(2, "밀고자는 맞는다")) return true;
                        venom.Exhausted = true;
                        venom.Attachments.Remove(c);
                        c.Host = null;
                        ToEncounterDiscard(c);
                        Say("밀고자는 맞는다: 이 카드를 버립니다.");
                        return true;
                    }
            }
            Say($"{c.Name}: 지금 사용할 수 있는 행동이 없습니다.");
            return true;
        }

        /// <summary>같은 종류의 자원 N개를 소비한다.</summary>
        public bool SmPaySameType(int n, string title)
        {
            var opts = BuildPaymentOptions(null).ToList();
            foreach (string type in new[] { "physical", "mental", "energy", "wild" })
            {
                int have = opts.Where(o => o.Type == type || o.Type == "wild").Sum(o => o.Value);
                if (have < n && type != "wild") continue;
                if (type == "wild" && opts.Where(o => o.Type == "wild").Sum(o => o.Value) < n) continue;
                var req = new PaymentRequest
                {
                    Title = title,
                    Message = $"같은 종류의 자원 {n}개를 소비하세요.",
                    Cost = n,
                    RequireMix = new string(type == "physical" ? 'p' : type == "mental" ? 'm' : type == "energy" ? 'e' : 'w', n),   // 웨이브5 재검사 D — 같은 종류 N개 전부
                    CancelLabel = "취소"
                };
                req.Options.AddRange(opts);
                PaymentResult pay = Pay(req);
                if (pay == null || pay.Cancelled) return false;
                if (!PaymentMeets(req, pay)) continue;
                ApplyPayment(pay, n);
                return true;
            }
            Say($"{title}: 같은 종류의 자원 {n}개가 없습니다.");
            Ui.Sound(SoundKind.Bad);
            return false;
        }

        /// <summary>빌런이 당신을 상대로 활성화한 뒤 — 폭탄 3종 · 고급 글라이더 · 이제 화났어!.</summary>
        public void SmAfterVillainAttackedPlayer(bool dealt, string vname, Card attacker = null)
        {
            // 구간52 P7 — 픽서에게 리다이렉트된 장착은 픽서 공격 뒤에 같은 문구로 해결된다.
            Card host = attacker ?? Villain;
            if (GameEnded || host == null) return;   // 모듈러(goblin_gear·osborn_tech)는 다른 시나리오에서도 작동
            if (host != Villain && !host.Attachments.Any(a => W97IsFixerRedirected(a))) return;
            // 27148 이온 부츠 — 빌런이 공격해 아이덴티티에 피해를 준 뒤 메인 음모에 위협 2.
            if (dealt && host.Attachments.Any(a => a.Def.Code == "27148" && !IsTextBlanked(a) &&
                (host == Villain || W97IsFixerRedirected(a))))
            {
                Say("이온 부츠: 빌런이 공격해 피해를 주어 메인 음모에 위협 2를 놓습니다.");
                PlaceThreat(SmMainForThreat, 2, "이온 부츠");
                if (GameEnded) return;
            }
            // 이제 화났어! — 베놈이 공격에서 피해를 받았을 때는 SmAfterAttackDamage 가 처리한다.
            // 폭탄 3종 — 빌런이 공격한 뒤 카운터 1개 제거.
            foreach (Card bomb in host.Attachments.Where(a => (a.Def.Code == "27137" || a.Def.Code == "27138" || a.Def.Code == "27139") && !IsTextBlanked(a) && (host == Villain || W97IsFixerRedirected(a))).ToList())
            {
                if (bomb.Counters <= 0) continue;
                // 강제 반응 — 카운터 제거는 선택이 아니다.
                // 웨이브5 확인 필요 5 — 화살표 앞부분(카운터 제거)은 강제 해결이라
                //   뒷부분을 못 해도(소진할 카드 없음 등) 카운터는 반드시 제거된다. 현행 유지 확정.
                bomb.Counters--;
                Say($"{bomb.Name}: 폭탄 카운터 1개 제거 (남은 {bomb.Counters})");
                switch (bomb.Def.Code)
                {
                    case "27137":   // 충격 폭탄 — 업그레이드 1장과 서포트 1장 소진
                        {
                            foreach (var kind in new[] { CardType.Upgrade, CardType.Support })
                            {
                                // 구간27 A2 — 장착된 업그레이드·서포트도 "you control" 후보.
                                var pool = HoodControlledCards(kind).Where(c => !c.Exhausted).ToList();
                                if (pool.Count == 0) continue;
                                Card pick = pool.Count == 1 ? pool[0] : PickCharacter(bomb.Name + " — 소진", pool, true);
                                if (pick != null) { pick.Exhausted = true; Say($"{bomb.Name}: {Josa.Eul(pick.Name)} 소진합니다."); }
                            }
                        }
                        break;
                    case "27138":   // 소이 폭탄 — 간접 피해 2
                        Say("소이 폭탄: 간접 피해 2점");
                        AssignDamage(2, "소이 폭탄");
                        break;
                    case "27139":   // 연막 폭탄 — 손에서 비용이 가장 낮은 이벤트 1장
                        {
                            var events = Hand.Where(c => c.Def.Kind == CardType.Event).ToList();
                            if (events.Count == 0) break;
                            // 구간27 A1 — 최저 비용 동률이면 플레이어가 고른다(강제 선택).
                            int minCost = events.Min(c => c.Def.Cost);
                            var lowest = events.Where(c => c.Def.Cost == minCost).ToList();
                            Card low = lowest.Count == 1 ? lowest[0] : PickCharacter(bomb.Name + " — 버릴 이벤트", lowest, true);
                            if (low == null) low = lowest[0];
                            Say($"연막 폭탄: {Josa.QEul(low.Name)} 버립니다.");
                            DiscardFromHand(low, "연막 폭탄");
                        }
                        break;
                }
                if (bomb.Counters <= 0)
                {
                    host.Attachments.Remove(bomb);
                    bomb.Host = null;
                    ToEncounterDiscard(bomb);
                    Say($"{bomb.Name}: 카운터가 모두 사라져 버립니다.");
                }
                Ui.Refresh();
            }
            // 고급 글라이더 — 빌런이 당신을 상대로 한 번 더 활성화(플레이어당 라운드당 1회).
            Card glider = host.Attachments.FirstOrDefault(a => a.Def.Code == "27136" && !IsTextBlanked(a) &&
                (host == Villain || W97IsFixerRedirected(a)));
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). "(Limit once per round per player.)" —
            //   빌런 장착 공유 카드라 활성화 대상 플레이어별로 센다(PerPlayer). SmGliderExtraUsedThisRound 쓰기는 호환용으로만 남긴다.
            //   차감은 추가 활성화 전에 해, 그 활성화 뒤 재귀 호출이 같은 플레이어에게 또 붙지 않게 한다.
            if (glider != null && Active != null && !GameEnded &&
                LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("27136", "forced-response"), glider, Active))
            {
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("27136", "forced-response"), glider, Active);
                Active.SmGliderExtraUsedThisRound = true;
                Say("고급 글라이더: 장착된 빌런이 당신을 상대로 한 번 더 활성화합니다.");
                if (host == Villain) VillainActivation(); else MinionActivation(host);   // 구간52 P7
            }
        }

        /// <summary>27136 고급 글라이더 — 암약 활성화 뒤에도 한 번 더 활성화한다(폭탄·이온 부츠는 공격 뒤 전용).</summary>
        public void SmAfterVillainActivatedScheme(string vname)
        {
            if (GameEnded || Villain == null) return;
            Card glider = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "27136" && !IsTextBlanked(a));
            if (glider != null && Active != null &&
                LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("27136", "forced-response"), glider, Active))
            {
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("27136", "forced-response"), glider, Active);
                Active.SmGliderExtraUsedThisRound = true;
                Say("고급 글라이더: 장착된 빌런이 당신을 상대로 한 번 더 활성화합니다.");
                VillainActivation();
            }
        }

        /// <summary>빌런이 공격에서 피해를 받은 뒤 — 이제 화났어!(27078) 격노 카운터 1 제거.</summary>
        public void SmAfterVenomDamaged(Card target, int amount)
        {
            if (target == null || target != Villain || Villain == null || amount <= 0) return;
            Card rage = Villain.Attachments.FirstOrDefault(a => a.Def.Code == "27078");
            if (rage == null || rage.Counters <= 0) return;
            rage.Counters--;
            Say($"이제 화났어!: 격노 카운터 1개 제거 (남은 {rage.Counters})");
            if (rage.Counters <= 0)
            {
                Villain.Attachments.Remove(rage);
                rage.Host = null;
                ToEncounterDiscard(rage);
                Say("이제 화났어!: 카운터가 모두 사라져 버립니다.");
            }
            Ui.Refresh();
        }

        /// <summary>의무 카드 공개 처리 — 걱정하는 아버지(27025) · 비밀 지키기(27056).</summary>
        public bool SmResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "27025")
            {
                c.Zone = Zone.Play;
                Play.Add(c);
                Say("걱정하는 아버지: 덱·손·버린 더미·플레이 영역에서 조지 스테이시를 찾아 이 카드에 뒷면으로 장착합니다.");
                Card gs = GeorgeStacy;
                if (gs == null)
                {
                    gs = Deck.FirstOrDefault(x => x.Def.Code == "27007");
                    if (gs != null) Deck.Remove(gs);
                    if (gs == null) { gs = Discard.FirstOrDefault(x => x.Def.Code == "27007"); if (gs != null) Discard.Remove(gs); }
                    if (gs == null) { gs = Hand.FirstOrDefault(x => x.Def.Code == "27007"); if (gs != null) Hand.Remove(gs); }
                    if (gs != null)
                    {
                        RemoveCardFromAllZones(gs);
                        ResetCard(gs);
                        gs.Zone = Zone.SetAside;
                        gs.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                        gs.Host = c;
                        if (!c.Attachments.Contains(gs)) c.Attachments.Add(gs);
                        Say("걱정하는 아버지: 조지 스테이시를 이 카드 아래에 뒷면으로 놓습니다.");
                    }
                }
                else
                {
                    // 봇 검수 — 플레이에서 '버리는' 게 아니라 의무 아래로 옮기는 것이다.
                    // DiscardFromPlay를 타면 버린 더미/수집품에도 남아 복제된다.
                    // 장착된 이벤트만 버리고 본체는 전 구역에서 빼서 옮긴다.
                    DiscardAttachmentsOf(gs, "걱정하는 아버지");
                    RemoveCardFromAllZones(gs);
                    ResetCard(gs);
                    gs.Zone = Zone.SetAside;
                    gs.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                    gs.Host = c;
                    if (!c.Attachments.Contains(gs)) c.Attachments.Add(gs);
                    Say("걱정하는 아버지: 조지 스테이시를 이 카드 아래에 뒷면으로 놓습니다.");
                }
                Shuffle(Deck);   // v3.15.18 — 27025 탐색(RRG p.39)
                Ui.Refresh();
                return true;
            }
            if (c.Def.Code == "27056")
            {
                // 인쇄된 의무는 공개 시점에 둘 중 하나를 고르는 것이다(플레이 영역에 남겨
                // 미루거나 취소로 빠져나갈 수 없다). 두 번째 선택지는 둘 다 없어도 쇄도로
                // 부분 해결되므로 항상 고를 수 있고, 일상 전환은 선택이다. 첫 선택지는
                // 일상 형태에서 소진할 수 있을 때만 고를 수 있다.
                Say("의무 카드: 비밀 지키기 — 마일스 모랄레스에게 갑니다.");
                if (Form == Form.Hero)
                {
                    var fp = new ChoicePrompt { Title = "비밀 지키기", Message = "일상 형태로 전환할까요?", PreviewCode = "27056", Cancelable = false };
                    fp.Add("일상 형태로 전환한다");
                    fp.Add("히어로 형태를 유지한다");
                    if (Choose(fp) == 0) ChangeFormByEffect();
                }
                bool canRemove = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
                var p = new ChoicePrompt { Title = "비밀 지키기", PreviewCode = "27056", Cancelable = false };
                p.Add("마일스 모랄레스를 소진 → 이 의무를 게임에서 제거한다", "remove", null, canRemove);
                p.Add("갱크 리와 제퍼슨 데이비스를 버린다 (둘 다 없으면 쇄도)", "discard");
                int pick = Choose(p);
                if (pick == 0 && canRemove)
                {
                    Identity.Exhausted = true;
                    ResetCard(c);
                    c.Zone = Zone.Removed;
                    Say("비밀 지키기: 마일스 모랄레스를 소진하고 이 의무를 게임에서 제거합니다.");
                }
                else
                {
                    int n = 0;
                    foreach (string code in new[] { "27035", "27036" })
                    {
                        Card card = Play.FirstOrDefault(x => x.Def.Code == code);
                        if (card == null) continue;
                        DiscardFromPlay(card, "비밀 지키기");
                        n++;
                    }
                    ResetCard(c);
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Say("비밀 지키기: 이 의무를 버립니다.");
                    if (n == 0)
                    {
                        Say("비밀 지키기: 버린 카드가 없어 이 카드는 쇄도를 얻습니다.");
                        Surge("비밀 지키기");
                    }
                }
                Ui.Refresh();
                return true;
            }
            if (c.Def.Code == "27132")
            {
                c.Zone = Zone.Play;
                Play.Add(c);
                Say("친구와 가족: 히어로 형태인 동안 이벤트의 자원 비용이 1씩 늘어납니다. (일상 행동으로 아이덴티티 전용 카드를 버려 해제)");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>의무·장착물의 해제 행동(플레이 영역 카드 클릭).</summary>
        private bool SmObligationAction(Card c)
        {
            if (c.Def.Code == "27025")
            {
                if (Form != Form.AlterEgo) { Say("걱정하는 아버지: 일상 행동입니다."); return true; }
                if (Identity == null || Identity.Exhausted) { Say("걱정하는 아버지: 그웬 스테이시를 소진할 수 없습니다."); return true; }
                Identity.Exhausted = true;
                Card gs = c.Attachments.FirstOrDefault();
                if (gs != null)
                {
                    c.Attachments.Remove(gs);
                    gs.Host = null;
                    ResetCard(gs);
                    gs.Zone = Zone.Hand;
                    EnterHand(Active, gs);
                    Say("걱정하는 아버지: 조지 스테이시를 손에 넣고 이 의무를 게임에서 제거합니다.");
                }
                Play.Remove(c);
                c.Zone = Zone.Removed;
                Ui.Refresh();
                return true;
            }
            if (c.Def.Code == "27056")
            {
                // 공개 시점에 해결되는 의무라 보통 여기 오지 않는다(구 세이브 등 플레이 영역에
                // 남아 있는 경우). 그래도 취소로 미루거나 히어로 형태 소진으로 제거할 수 없다.
                bool canRemove = Form == Form.AlterEgo && Identity != null && !Identity.Exhausted;
                var p = new ChoicePrompt { Title = "비밀 지키기", PreviewCode = "27056", Cancelable = false };
                p.Add("마일스 모랄레스를 소진 → 이 의무를 게임에서 제거한다", "remove", null, canRemove);
                p.Add("갱크 리와 제퍼슨 데이비스를 버린다 (둘 다 없으면 쇄도)", "discard");
                int pick = Choose(p);
                if (pick == 0 && canRemove)
                {
                    Identity.Exhausted = true;
                    Play.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Removed;
                    Say("비밀 지키기: 마일스 모랄레스를 소진하고 이 의무를 게임에서 제거합니다.");
                    return true;
                }
                {

                    int n = 0;
                    foreach (string code in new[] { "27035", "27036" })
                    {
                        Card card = Play.FirstOrDefault(x => x.Def.Code == code);
                        if (card == null) continue;
                        DiscardFromPlay(card, "비밀 지키기");
                        n++;
                    }
                    if (n == 0)
                    {
                        Say("비밀 지키기: 버린 카드가 없어 이 카드는 쇄도를 얻습니다.");
                        Surge("비밀 지키기");
                    }
                    Play.Remove(c);
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Say("비밀 지키기: 이 의무를 버립니다.");
                    return true;
                }
                return true;
            }
            if (c.Def.Code == "27132")
            {
                if (Form != Form.AlterEgo) { Say("친구와 가족: 일상 행동입니다."); return true; }
                var cards = Hand.Where(x => x.Def != null && DeckRules.IsIdentitySpecific(x.Def)).ToList();
                if (cards.Count == 0) { Say("친구와 가족: 버릴 아이덴티티 전용 카드가 없습니다."); return true; }
                Card pick = cards.Count == 1 ? cards[0] : PickCharacter("친구와 가족", cards);
                if (pick == null) return true;
                DiscardFromHand(pick, "친구와 가족");
                Play.Remove(c);
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Say("친구와 가족: 이 의무를 버립니다.");
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 웨이브5 재검사 D (27158~27191)

        /// <summary>
        /// 27181 밀고자는 맞는다 — 강제 난입: 빌런이 공격할 때 대신 베놈(27190)을 공격한다.
        /// AttackPlayer 진입부에서 부른다(부스트·기절·거미줄 포획 판정이 끝난 뒤라 그 절차를 우회하지 않는다).
        /// 가로챘으면 true.
        /// </summary>
        public bool SmSnitchesRedirectAttack(Card attacker, int amount, bool overkill, bool stunOnDamage, string source, bool allowBackflip)
        {
            if (attacker == null || attacker.Def == null || attacker.Def.Kind != CardType.Villain) return false;
            Card venom = AllPlay.FirstOrDefault(c => c.Def.Code == "27190");
            if (venom == null) return false;
            Card snitch = venom.Attachments.FirstOrDefault(a => a.Def.Code == "27181" && !IsTextBlanked(a));
            if (snitch == null) return false;
            PlayerState owner = ControllerOf(venom) ?? venom.Owner ?? Active;
            Say($"{attacker.Name}의 공격은 베놈을 향합니다. (밀고자는 맞는다)");
            using (As(owner))
                AttackPlayer(amount, overkill, stunOnDamage, source + " → 베놈", allowBackflip, attacker, venom);
            // 그 공격으로 베놈이 격파됐으면 베놈과 이 카드를 승리 영역에 넣는다.
            // 대기 3번 — 초인 유괴 아래 끼워진 베놈은 격파된 게 아니므로 승리 영역으로 뜯어가지 않는다.
            bool venomAbducted = venom.Host != null && venom.Host.Def != null && venom.Host.Def.Code == "50081";
            if (!venomAbducted && !AllPlay.Contains(venom) && !VictoryDisplay.Contains(venom))
            {
                foreach (PlayerState pl in Players)
                {
                    pl.Play.Remove(venom); pl.Discard.Remove(venom); pl.Hand.Remove(venom); pl.Deck.Remove(venom);
                }
                EncounterDiscard.Remove(snitch);
                venom.Attachments.Remove(snitch);
                snitch.Host = null;
                ResetCard(venom); ResetCard(snitch);
                venom.Zone = Zone.Victory; snitch.Zone = Zone.Victory;
                VictoryDisplay.Add(venom); VictoryDisplay.Add(snitch);
                Say("밀고자는 맞는다: 베놈이 격파되어 베놈과 이 카드를 승리 영역에 넣습니다. (승리 -1)");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>27166 거미줄 포획 — 강제 난입: 히어로가 공격하려 할 때 대신 버리고 기절한다.</summary>
        public bool SmWebbedUpBlocksAttack()
        {
            if (Identity == null || Form != Form.Hero) return false;
            Card web = Identity.Attachments.FirstOrDefault(a => a.Def.Code == "27166" && !IsTextBlanked(a));
            if (web == null) return false;
            Identity.Attachments.Remove(web);
            web.Host = null;
            ToEncounterDiscard(web);
            Say("거미줄 포획: 공격 대신 이 카드를 버리고 기절 상태가 됩니다.");
            AddStatus(Identity, Status.Stunned, "기절");
            Ui.Refresh();
            return true;
        }

        /// <summary>27159 일렉트로 — 교전한 뒤 덱 위를 [energy]/[wild] 자원 카드까지 버린다.</summary>
        public void SmElectroDiscardUntilResource(string reason)
        {
            int cap = Deck.Count + Discard.Count;
            bool stopped = false;
            for (int i = 0; i < cap && !GameEnded; i++)
            {
                Card top = TopDiscardCandidate();
                if (top == null) break;
                Say($"일렉트로 ({reason}): 덱 위 {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)})");
                if (top.Def.Res != null && (top.Def.Res.Contains("energy") || top.Def.Res.Contains("wild")))
                {
                    // 아이콘 검사 문구 명시 — [wild]도 멈추는 조건에 포함됨을 밝힌다.
                    Say($"일렉트로 ({reason}): [energy]/[wild] 자원 카드가 나와 여기서 멈춥니다. ([wild] 포함)");
                    stopped = true;
                    break;
                }
            }
            if (!stopped && !GameEnded)
                Say($"일렉트로 ({reason}): [energy]/[wild] 자원 카드를 찾지 못하고 덱을 다 버렸습니다. ([wild] 포함)");
            Ui.Refresh();
        }

        public void SmSinisterAssaultEngage(Card minion)
        {
            if (minion == null || GameEnded || IsTextBlanked(minion)) return;
            if (minion.Def.Code == "27159") SmElectroDiscardUntilResource("교전");
        }

        /// <summary>27158·27159·27163 — 당신을 상대로 활성화한 뒤의 강제 반응.</summary>
        public void SmSinisterAssaultAfterActivation(Card minion)
        {
            if (minion == null || GameEnded || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "27158":   // 닥터 옥토퍼스 — 음모 각각에 위협 1
                    Say("닥터 옥토퍼스: 활성화 뒤 음모 각각에 위협 1");
                    SmThreatOnEachScheme(1, "닥터 옥토퍼스");
                    break;
                case "27159":   // 일렉트로
                    SmElectroDiscardUntilResource("활성화");
                    break;
                case "27163":   // 벌처 — 손에서 무작위 1장
                    if (Hand.Count > 0) SmDiscardRandomFromHand("벌처");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>27160·27161·27162 — 당신을 공격한 뒤의 강제 반응.</summary>
        public void SmSinisterAssaultAfterAttack(Card minion, Card damagedCharacter)
        {
            if (minion == null || GameEnded || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "27160":   // 홉고블린 — 간접 피해 2
                    Say("홉고블린: 공격 뒤 간접 피해 2점");
                    AssignDamage(2, "홉고블린");
                    break;
                case "27161":   // 크레이븐 — 공격해 당신이 조종하는 캐릭터에게 피해를 줬으면 업그레이드/서포트 1장 버리기
                    if (damagedCharacter != null && (damagedCharacter == Identity || Play.Contains(damagedCharacter)))
                    {
                        var pool = Play.Where(c => !c.Def.Permanent &&
                            (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList();
                        if (pool.Count == 0) { Say("사냥꾼 크레이븐: 버릴 업그레이드·서포트가 없습니다."); break; }
                        Card pick = pool.Count == 1 ? pool[0] : PickCharacter("사냥꾼 크레이븐 — 버릴 카드", pool, true);
                        if (pick != null) { Say($"사냥꾼 크레이븐: {Josa.Eul(pick.Name)} 버립니다."); DiscardFromPlay(pick, "사냥꾼 크레이븐"); }
                    }
                    break;
                case "27162":   // 스콜피온 — 공격해 피해를 준 캐릭터를 기절(이미 기절이면 피해 2)
                    if (damagedCharacter != null && (damagedCharacter == Identity || AllPlay.Contains(damagedCharacter)))
                    {
                        if (damagedCharacter.Stunned)
                        {
                            Say($"스콜피온: {Josa.Eun(damagedCharacter.Name)} 이미 기절 상태라 피해 2점");
                            DealDamage(damagedCharacter, 2, false, "스콜피온");
                        }
                        else
                        {
                            Say($"스콜피온: {Josa.Eul(damagedCharacter.Name)} 기절시킵니다.");
                            AddStatus(damagedCharacter, Status.Stunned, "기절");
                        }
                    }
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 27190 베놈(동료) — 반응: 당신이 조우 카드를 공개한 뒤 베놈에게 피해 1 → 그 카드의
        /// 부스트 영역 아이콘([star]+[boost]) 수만큼 적 하나에게 피해.
        /// </summary>
        public void SmOfferVenomAllyResponse(Card revealed)
        {
            if (revealed == null || GameEnded) return;
            Card venom = Play.FirstOrDefault(c => c.Def.Code == "27190" && !IsTextBlanked(c));
            if (venom == null || Enemies.Count() == 0) return;
            int icons = Math.Max(0, revealed.Def.Boost) + (HasStarBoostIcon(revealed.Def) ? 1 : 0);   // 구간14 재검수 A ★ 판정
            var p = new ChoicePrompt
            {
                Title = "베놈",
                Message = $"조우 카드 {Josa.QEul(revealed.Name)} 공개했습니다. 베놈에게 피해 1점을 주고 적 하나에게 피해 {icons}점을 줄까요?",
                PreviewCode = "27190",
                CancelLabel = "넘어간다"
            };
            p.Add($"베놈에게 피해 1 → 적 하나에게 피해 {icons}");
            if (Choose(p) != 0) return;
            icons = CountBoostIcons(icons, new List<Card> { revealed });   // 구간14 재검수 A
            Card target = icons > 0 ? PickEnemy("베놈 — 피해 " + icons, true, true, true) : null;
            if (icons > 0 && target == null) return;
            Say("베놈: 자신에게 피해 1점");
            DealDamage(venom, 1, false, "베놈");
            if (target != null && !GameEnded && Enemies.Contains(target))
            {
                Say($"베놈: {target.Name}에게 피해 {icons}점");
                DealDamage(target, icons, false, "베놈");
            }
            Ui.Refresh();
        }

        /// <summary>구간 D 부스트 ★ 효과(27166·27167·27169·27170·27172). 처리했으면 true.</summary>
        public bool SmBoostEffect(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null || GameEnded) return false;
            switch (boost.Def.Code)
            {
                case "27166":   // 거미줄 포획 — 기절, 이미 기절이면 피해 2
                    if (Identity != null && Identity.Stunned)
                    {
                        Say("거미줄 포획(부스트): 이미 기절 상태라 피해 2점");
                        DealDamage(Identity, 2, false, "거미줄 포획 (부스트)");
                    }
                    else if (Identity != null)
                    {
                        Say("거미줄 포획(부스트): 기절 상태가 됩니다.");
                        AddStatus(Identity, Status.Stunned, "기절");
                    }
                    return true;
                case "27167":   // 격노한 심비오트 — 교전 상태로 플레이에 놓는다
                    Say("격노한 심비오트(부스트): 당신과 교전하는 상태로 플레이 영역에 놓습니다.");
                    PutMinion(boost, false);
                    return true;
                case "27169":   // 불안정한 지성 — 아이콘 +2·압살은 뽑을 때/공격 계산에서 처리
                    return true;
                case "27170":   // 공모의 망상 — 이 공격으로 동료가 격파됐으면 그 비용만큼 간접 피해
                    {
                        Card ally = LastAttackDamagedCharacter;
                        if (LastBoostKind == BoostKind.Attack && ally != null && ally.Def.Kind == CardType.Ally &&
                            !AllPlay.Contains(ally) && ally.Def.Cost > 0)
                        {
                            Say($"공모의 망상(부스트): 격파된 동료의 비용 {ally.Def.Cost}만큼 간접 피해");
                            AssignDamage(ally.Def.Cost, "공모의 망상 (부스트)");
                        }
                    }
                    return true;
                case "27172":   // 오랜 원한 — 당신이 조종하는 캐릭터 각각에게 피해 1
                    Say("오랜 원한(부스트): 당신이 조종하는 캐릭터 각각에게 피해 1점");
                    foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally).ToList())
                    {
                        if (GameEnded) break;
                        DealDamage(a, 1, false, "오랜 원한 (부스트)");
                    }
                    if (!GameEnded && Identity != null) DealDamage(Identity, 1, false, "오랜 원한 (부스트)");
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>27136 고급 글라이더 — 손의 [[공격]] 카드를 합계 비용 3 이상 버리고 이 카드를 버린다.</summary>
        private bool SmSuperiorGliderAction(Card c)
        {
            if (Form != Form.Hero) { Say($"{Josa.Eun(c.Name)} 히어로 행동입니다."); return true; }
            var attacks = Hand.Where(h => HasTrait(h, "Attack")).ToList();
            if (attacks.Count == 0) { Say("고급 글라이더: 손에 [[공격]] 카드가 없습니다."); return true; }
            var p = new ChoicePrompt { Title = "고급 글라이더", PreviewCode = "27136", AllowMulti = true, CancelLabel = "넘어간다" };
            foreach (Card a in attacks) p.Add($"{a.Name} (비용 {a.Def.Cost})", a);
            int pick = Choose(p);
            var chosen = new List<Card>();
            if (p.HasMultiPick) foreach (int i in p.MultiPicked) if (i >= 0 && i < p.Options.Count) chosen.Add((Card)p.Options[i].Tag);
            else if (pick >= 0 && pick < p.Options.Count) chosen.Add((Card)p.Options[pick].Tag);
            int total = chosen.Sum(x => x.Def.Cost);
            if (total < 3) { Say($"고급 글라이더: 합계 비용이 3 미만({total})이라 버리지 않습니다."); return true; }
            foreach (Card a in chosen) DiscardFromHand(a, "고급 글라이더");
            c.Host?.Attachments.Remove(c);
            c.Host = null;
            ToEncounterDiscard(c);
            Say("고급 글라이더: 이 카드를 버립니다.");
            Ui.Refresh();
            return true;
        }
    }
}
