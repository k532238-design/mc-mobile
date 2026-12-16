using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v1.9.2 — 앤트맨 · 와스프 · 퀵실버 · 스칼렛 위치 카드 처리기.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 능력치 보정

        internal int V192HeroAtkBonus()
        {
            int v = V192TurnAtk + V192RoundAtk;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "13010": if (IsTiny && !IsTextBlanked(c)) v += 1; break;                          // 와스프의 헬멧 — 타이니 공격 +1
                    case "14011": if (!IsTextBlanked(c)) v += 1; break;                                      // 강화 힘줄
                    case "14029": if (!IsTextBlanked(c)) v += 1; break;                                      // 무력
                }
            }
            return v;
        }

        internal int V192HeroThwBonus()
        {
            int v = V192TurnThw + V192RoundThw;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "13010": if (IsGiant && !IsTextBlanked(c)) v += 1; break;                         // 와스프의 헬멧 — 자이언트 저지 +1
                    case "14010": if (!IsTextBlanked(c)) v += 1; break;                                      // 초감각
                    case "15017": v += 1; break;                                      // 히어로의 직감
                }
            }
            return v;
        }

        internal int V192HeroDefBonus()
        {
            int v = V192RoundDef;
            foreach (Card c in Play)
            {
                switch (c.Def.Code)
                {
                    case "14008": if (!IsTextBlanked(c)) v += 1; break;   // 가속 반사
                    case "14016": if (!IsTextBlanked(c)) v += 1; break;   // 방탄조끼
                }
            }
            return v;
        }

        internal int V192HeroRetaliateBonus()
        {
            if (IsGiant && Play.Any(c => c.Def.Code == "13008" && !IsTextBlanked(c))) return 1;   // 레드 룸 훈련
            return 0;
        }

        /// <summary>동료 공격력 보정 — v1.9.2 카드.</summary>
        private int V192AllyAtkBonus(Card ally)
        {
            int v = 0;
            switch (ally.Def.Code)
            {
                case "12012": if (ally.MaxHp - ally.Damage >= 3) v += 2; break;    // 자이언트맨
                case "12013": if (ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)) v += 1; break;   // 로닌 — 업그레이드가 장착된 동안만
                case "13002":
                    if (IsGiant && !IsTextBlanked(ally)) v += 1;
                    break;
                case "13011": break;
            }
            if (Play.Any(c => c.Def.Code == "13016" && !IsTextBlanked(c))) v += 1;  // 신병 훈련소
            return v;
        }

        private int V192AllyThwBonus(Card ally)
        {
            int v = 0;
            switch (ally.Def.Code)
            {
                case "12013": if (ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)) v += 1; break;   // 로닌 — 업그레이드가 장착된 동안만
                case "13002": if (IsTiny && !IsTextBlanked(ally)) v += 1; break;     // 앤트맨(동료)
                case "13019": v += ally.TempThw; break;
            }
            return v;
        }

        /// <summary>기본 공격이 관통을 얻는가 — 레드 룸 훈련(타이니) · 무력.</summary>
        private bool V192BasicAttackPiercing()
        {
            if (IsTiny && Play.Any(c => c.Def.Code == "13008" && !IsTextBlanked(c))) return true;
            if (Play.Any(c => c.Def.Code == "14029" && !IsTextBlanked(c))) return true;
            return false;
        }

        // ══════════════════════════════════════════════ 이벤트 처리기


        /// <summary>비용 없이 손패의 카드를 플레이한다(혼돈 마법).</summary>
        public void PlayCardFree(Card card)
        {
            if (card == null || !Hand.Contains(card)) return;
            ExecuteCard(card, new PaymentResult(), null);
        }

        /// <summary>지금 낼 수 있는 자원 수(대략).</summary>
        public int MaxPayable()
        {
            return BuildPaymentOptions(null).Sum(o => o.Value);
        }

        /// <summary>빌런이 암약한다(스칼라 카드용).</summary>
        internal void VillainSchemeAct()
        {
            if (Villain == null || Villain.Exhausted) return;
            Villain.Exhausted = true;
            PlaceThreat(MainScheme, VillainScheme, Villain.Def.Ko);
        }

        // ══════════════════════════════════════════════ 업그레이드·서포트 능력


        /// <summary>히어로와 특성을 공유하는 손패 카드인가.</summary>
        internal bool SharesTraitWithHero(Card h)
        {
            if (h == null || HeroDef == null) return false;
            foreach (string t in TraitList(h.Def.Traits))
                if (TraitList(HeroDef.Traits).Contains(t)) return true;
            return false;
        }

        /// <summary>자원 조건(pp/mm/ee/emp)을 지불한다. 취소하면 false.</summary>
        internal bool V192PayNeed(string title, string need, Card source)
        {
            var req = new PaymentRequest
            {
                Title = title,
                Message = "",
                Card = source != null ? source.Def : null,
                Cost = need.Length,
                RequireMix = need,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled) { Say(title + ": 취소"); return false; }
            if (!PaymentMeets(req, pay))
            {
                Say($"{title}: 자원이 부족합니다.");
                Ui.Sound(SoundKind.Bad);
                return false;
            }
            ApplyPayment(pay, pay.Total);
            return true;
        }

        // ══════════════════════════════════════════════ 조우 카드 (캉 제외)


        /// <summary>스칼렛 위치(동료 14002) — 기본 능력 사용 시 조우 덱 카드의 부스트 아이콘만큼 +.</summary>
        public int V192SWAllyBonus(Card ally, string kind)
        {
            if (ally == null || ally.Def.Code != "14002" || GameEnded || IsTextBlanked(ally)) return 0;   // 웨이브2 재검사 — 본문 무효면 난입 없음
            var p = new ChoicePrompt
            {
                Title = "스칼렛 위치",
                Message = "기본 능력을 사용합니다. 조우 덱 맨 위 카드를 버리고 그 부스트 아이콘만큼 이번 사용에 +할까요?",
                PreviewCode = "14002",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("카드를 버리고 부스트 아이콘만큼 +");
            if (Choose(p) != 0) return 0;
            Card c;
            int n = V192DiscardTopBoost(out c);
            // 웨이브2 확인 필요 39 — 버린 카드의 부스트 아이콘을 세는 순간이라
            // 스칼렛 위치의 문장(15009, "부스트 아이콘을 셀 때 ±1")도 개입할 수 있다.
            PlayerState crestOwner = Players.FirstOrDefault(pl => !pl.Defeated
                && pl.Play.Any(x => x.Def.Code == "15009" && !x.Exhausted && !IsTextBlanked(x)));
            Card crest = crestOwner != null
                ? crestOwner.Play.FirstOrDefault(x => x.Def.Code == "15009" && !x.Exhausted) : null;
            if (crest != null && c != null)
            {
                var pc = new ChoicePrompt
                {
                    Title = "스칼렛 위치의 문장",
                    Message = $"버린 카드의 부스트 아이콘 {n}개 — 문장을 소진해 1 늘리거나 줄일까요?",
                    PreviewCode = "15009",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                pc.Add("1 늘린다");
                pc.Add("1 줄인다");
                int ci = Choose(pc);
                if (ci == 0) { crest.Exhausted = true; n += 1; Say("스칼렛 위치의 문장: 부스트 아이콘 +1"); }
                else if (ci == 1) { crest.Exhausted = true; n = Math.Max(0, n - 1); Say("스칼렛 위치의 문장: 부스트 아이콘 -1"); }
            }
            // v3.15.5 — 조우 덱 맨 위에서 어떤 카드가 나왔는지 화면으로 보여 준다(부스트 아이콘을 세는 근거).
            if (c != null) Ui.RevealTaken(new List<Card> { c }, $"부스트 아이콘 {n}개");
            Say($"스칼렛 위치: {(kind == "attack" ? "공격" : "저지")} +{n}");
            return n;
        }


        /// <summary>동료가 공격·저지한 뒤 — 파워 글러브.</summary>
        /// <param name="hadPowerGloves">v3.15.16 — 공격 직전 파워 글러브(12017)가 장착돼 있었는지.
        /// 보복으로 동료가 격파되면 장착물이 함께 버려져 아래 장착 검사가 실패하므로, AllyAttack이
        /// 보복 전에 확정해 넘긴다. 사용자 결정 2026-12-12: 보복으로 쓰러져도 "공격한 뒤" 반응 해결.</param>
        public void V192AfterAllyAction(Card ally, string kind, Card target, bool hadPowerGloves = false)
        {
            if (ally == null || GameEnded) return;
            if (hadPowerGloves || ally.Attachments.Any(a => a.Def.Code == "12017" && !IsTextBlanked(a)) || (ally.Host != null && ally.Host.Def.Code == "12017" && !IsTextBlanked(ally.Host)))
            {
                Card t = PickEnemy("파워 글러브 — 피해 1", true, true, true);
                if (t != null)
                {
                    Say($"{ally.Name}의 파워 글러브: {t.Name}에게 피해 1");
                    DealDamage(t, 1, false, "파워 글러브");
                }
            }
        }

        /// <summary>하수인이 등장했을 때 — 매복 · 마더스 오더 등.</summary>
        public void V192OnMinionEnter(Card m)
        {
            if (m == null || GameEnded) return;
            // 매복 (13017) — 하수인과 교전하게 되면 버리고 피해 3
            // 웨이브2 재검사 — 매복은 히어로 반응이고, 당신과 교전하게 된 하수인에게만 쓴다.
            if (Form != Form.Hero) return;
            if (m.EngagedWith != null && m.EngagedWith != Active) return;
            foreach (Card lie in Play.Where(c => c.Def.Code == "13017").ToList())
            {
                if (GameEnded) break;
                var p = new ChoicePrompt
                {
                    Title = "매복",
                    Message = $"{m.Name}이(가) 교전하게 되었습니다. 매복을 버리고 피해 3을 줄까요?",
                    PreviewCode = "13017",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 피해 3");
                if (Choose(p) != 0) continue;
                DiscardFromPlay(lie, "매복");
                if (Minions.Contains(m)) DealDamage(m, 3, false, "매복");
            }
        }

        /// <summary>하수인이 격파된 뒤 — 와스프(타이니) · 승리의 순간 · 캠페인 개량 공격.</summary>
        public void V192AfterMinionDefeated(Card m)
        {
            if (GameEnded) return;
            // 웨이브2 재검사 — 작지만 강하다는 선택 반응이고, 와스프/내 이벤트가 격파했을 때만.
            // 격파 출처는 결정 목록 14번의 LastMinionDefeatCredit로 판정한다.
            if (HeroIs("13001a") && IsTiny && Villain != null && LastMinionDefeatCredit == Active)
            {
                var p = new ChoicePrompt
                {
                    Title = "작지만 강하다",
                    Message = "하수인을 격파했습니다. 빌런에게 피해 1을 줄까요?",
                    PreviewCode = "13001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("빌런에게 피해 1");
                if (Choose(p) == 0)
                {
                    Say("작지만 강하다: 하수인 격파 → 빌런에게 피해 1");
                    DealDamage(Villain, 1, false, "작지만 강하다");
                }
            }
            // 웨이브2 재검사 — "After you defeat a minion": 내가 격파했을 때만 제시한다.
            if (LastMinionDefeatCredit == Active) OfferCampaignImprovedDraw("04160b", "하수인 격파");
        }

        /// <summary>부가 음모가 격파된 뒤 — 와스프(타이니) · 캠페인 개량 저지.</summary>
        public void V192AfterSideSchemeDefeated(Card scheme)
        {
            if (GameEnded) return;
            // 웨이브2 결정 34 — 부가 음모 격파 출처 추적(LastSchemeDefeatCredit)으로
            // 본인이 격파했을 때만 제시한다.
            if (HeroIs("13001a") && IsTiny && Villain != null && LastSchemeDefeatCredit == Active)
            {
                var p = new ChoicePrompt
                {
                    Title = "작지만 강하다",
                    Message = "부가 음모를 격파했습니다. 빌런에게 피해 1을 줄까요?",
                    PreviewCode = "13001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("빌런에게 피해 1");
                if (Choose(p) == 0)
                {
                    Say("작지만 강하다: 부가 음모 격파 → 빌런에게 피해 1");
                    DealDamage(Villain, 1, false, "작지만 강하다");
                }
            }
            // 웨이브2 결정 34 — "After you defeat a side scheme": 격파 출처가 본인일 때만.
            if (LastSchemeDefeatCredit == Active) OfferCampaignImprovedDraw("04159b", "부가 음모 격파");
        }

        // ══════════════════════════════════════════════ 캠페인 개량 업그레이드 (TODO 3)

        /// <summary>
        /// 개량 캠페인 업그레이드(04159b~04162b)의 '소진 → 카드 1장' 반응.
        /// 조건이 맞으면 소진하고 1장을 뽑는다.
        /// </summary>
        public void OfferCampaignImprovedDraw(string code, string reason)
        {
            if (GameEnded) return;
            Card up = Play.FirstOrDefault(c => c.Def.Code == code && !c.Exhausted);
            if (up == null) return;
            var p = new ChoicePrompt
            {
                Title = up.Name,
                Message = $"{reason} — 이 카드를 소진하고 카드 1장을 뽑을까요?",
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add("소진하고 1장 뽑기");
            if (Choose(p) != 0) return;
            up.Exhausted = true;
            DrawToHand(1);
            Say($"{up.Name}: 소진 → 카드 1장");
        }

        // ══════════════════════════════════════════════ 의무 카드 (캉)

        /// <summary>캉의 의무 카드 — 일상 행동으로 자원을 버리고 해제한다.</summary>
        public bool V192ActivateObligation(Card c)
        {
            if (Form != Form.AlterEgo)
            {
                Say($"{c.Name}의 '<b>일상 행동</b>'은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (SideSchemes.Any(s => s.Def.Code == "11022"))
            {
                Say("오염된 시간의 흐름 때문에 의무 카드의 일상 행동을 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            string need = c.Def.Code == "11018" ? "physical" : c.Def.Code == "11019" ? "mental" : c.Def.Code == "11021" ? "energy" : "any";
            if (c.Def.Code == "11049")
            {
                // 웨이브2 재검사 — 일상 행동: 손패에서 무작위 카드 1장을 버림 → 이 의무를 버린다.
                if (Hand.Count == 0) { Say("캉에 대한 두려움: 버릴 손패가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                DiscardFromHand(Hand[Rng.Next(Hand.Count)], "캉에 대한 두려움");
            }
            if (c.Def.Code == "11020")
            {
                var cands = Hand.Where(h => DeckRules.IsHeroSpecific(h.Def)).ToList();
                if (cands.Count == 0) { Say("능력 상실: 손패에 히어로 전용 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
                Card pick = cands.Count == 1 ? cands[0] : PickCharacter("능력 상실 — 버릴 카드", cands);
                if (pick == null) return true;
                DiscardFromHand(pick, "능력 상실");
            }
            else if (c.Def.Code != "11049" && !V192DiscardResourceFromHand(need, c.Name))
            {
                return true;
            }
            // 이 카드 아래의 뒷면 카드를 버린다
            foreach (Card a in c.Attachments.ToList())
            {
                c.Attachments.Remove(a);
                ResetCard(a);
                a.Zone = Zone.Discard;
                Discard.Add(a);
                Say($"{a.Name}을(를) 버립니다.");
            }
            DiscardFromPlay(c, c.Name);
            Say($"{c.Name}: 의무 카드를 버렸습니다.");
            return true;
        }
    }
}
