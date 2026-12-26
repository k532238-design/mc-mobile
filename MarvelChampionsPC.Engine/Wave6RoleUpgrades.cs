using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.10 — 캠페인 역할 업그레이드(일격 필살·위세)의 엔진 훅과 이번 페이즈 한정 보정.
    /// </summary>
    public sealed partial class Game
    {
        public bool W6PreventAllyConsequential { get; set; }
        public bool W6PreventAllyThwartConsequential { get; set; }

        private bool _w6SwaggerUsed;

        /// <summary>구간32 P1 — 일격 필살을 공격 이벤트에 쓴 동안 그 공격이 압살을 얻는다.</summary>
        public bool W6CoupEventOverkill { get; set; }

        /// <summary>
        /// 구간32 P1 — "When you attack"는 기본 공격만이 아니라 (attack) 라벨
        /// 능력·이벤트도 포함한다(RRG Attack (Player Ability Type)). 공격 이벤트를
        /// 플레이할 때 일격 필살을 제안하고, 피해 +3은 이벤트 피해 보정으로,
        /// 압살은 W6CoupEventOverkill로 적용한다.
        /// </summary>
        public void W6OfferCoupDeGraceForAttackEvent(Card eventCard)
        {
            if (GameEnded || Form != Form.Hero || eventCard == null || eventCard.Def == null) return;
            if (!HasTrait(eventCard, "Attack")) return;
            Card card = Play.FirstOrDefault(c => c.Def != null && (c.Def.Code == "32176" || c.Def.Code == "32181"));
            if (card == null) return;
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = $"'{eventCard.Name}' 공격에 피해 3점을 추가하고 압살을 얻을까요? (이 카드는 게임과 캠페인 풀에서 제거됩니다)",
                PreviewCode = card.Def.Code, CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 +3 · 압살");
            if (Choose(p) != 0) return;
            EventDamageBonus += 3;
            if (string.IsNullOrEmpty(Active._bonusDamageName)) Active._bonusDamageName = "일격 필살";
            W6CoupEventOverkill = true;
            Say("일격 필살: 이 공격은 피해 3점을 추가로 주고 압살을 얻습니다.");
            Play.Remove(card);
            card.Zone = Zone.Removed;
        }

        /// <summary>기본 공격 난입 — 일격 필살(32176·32181): +3 피해 · 압살.</summary>
        public void W6OfferCoupDeGrace(ref int atkValue, ref bool overkill)
        {
            if (GameEnded || Form != Form.Hero) return;
            Card card = Play.FirstOrDefault(c => c.Def != null && (c.Def.Code == "32176" || c.Def.Code == "32181"));   // 웨이브6 검수 D — 소진 비용이 없는 난입이라 소진 상태여도 쓸 수 있다
            if (card == null) return;
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "이 공격에 피해 3점을 추가하고 압살을 얻을까요? (이 카드는 게임과 캠페인 풀에서 제거됩니다)",
                PreviewCode = card.Def.Code, CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 +3 · 압살");
            if (Choose(p) != 0) return;
            atkValue += 3;
            overkill = true;
            Say($"일격 필살: 이 공격은 피해 3점을 추가로 주고 압살을 얻습니다. (공격력 {atkValue})");
            Play.Remove(card);
            card.Zone = Zone.Removed;   // 웨이브6 검수 D — 게임에서 제거(승리 영역 아님)
        }

        /// <summary>기본 방어 난입 — 위세(32177·32186): 방어 +3, 방어 뒤 준비.</summary>
        public int W6OfferSwaggerDefense()
        {
            if (GameEnded || Form != Form.Hero) return 0;
            Card card = Play.FirstOrDefault(c => c.Def != null && (c.Def.Code == "32177" || c.Def.Code == "32186"));   // 웨이브6 검수 D — 소진 비용 없음
            if (card == null) return 0;
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "이번 방어에 방어 +3을 얻고, 방어한 뒤 히어로를 준비시킬까요? (이 카드는 제거됩니다)",
                PreviewCode = card.Def.Code, CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 방어 +3 · 준비");
            if (Choose(p) != 0) return 0;
            Say("위세: 이번 기본 방어에 방어 +3, 방어한 뒤 히어로를 준비시킵니다.");
            Play.Remove(card);
            card.Zone = Zone.Removed;   // 웨이브6 검수 D — 게임에서 제거(승리 영역 아님)
            _w6SwaggerUsed = true;
            // 큰 변경 — 간접 전환 시 위세 복원 + 방어 뒤 준비 후속 취소(이중 이득 방지).
            PlayerState swaggerOwner = Active;
            RecordDefenseRestore("위세", () =>
            {
                if (card.Zone == Zone.Removed && !swaggerOwner.Play.Contains(card))
                {
                    card.Zone = Zone.Play;
                    swaggerOwner.Play.Add(card);
                }
                _w6SwaggerUsed = false;
            });
            return 3;
        }

        /// <summary>
        /// v3.11 — 자원 카드(32180·32185·32190·32195)의 [wild][wild]를 실제로 쓴 뒤의 부가 효과.
        ///  (카드는 게임과 캠페인 풀에서 제거된다.)
        /// </summary>
        public void W6RoleResourceUsed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            string code = card.Def.Code;
            if (code != "32180" && code != "32185" && code != "32190" && code != "32195") return;
            switch (code)
            {
                case "32180":   // 전투 함성 — 강인함 상태 카드 1장
                    if (Identity != null)
                    {
                        AddStatus(Identity, Status.Tough, "강인함");
                        Say("전투 함성: 강인함 상태 카드를 얻습니다.");
                    }
                    break;
                case "32185":   // 즉흥 — 동료 하나를 준비시키고 피해 2 회복
                    {
                        var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList();
                        if (allies.Count > 0)
                        {
                            Card ally = PickCharacter("즉흥 — 준비시킬 동료", allies, true) ?? allies[0];
                            TryReady(ally, "즉흥", Active);   // 웨이브6 검수 D — 준비 금지·추가 비용 경유
                            Heal(ally, 2);
                            Say($"즉흥: {Josa.Eul(ally.Name)} 준비시키고 피해 2를 회복합니다.");
                        }
                        break;
                    }
                case "32190":   // 경호원 — 카드 1장
                    DrawToHand(1);
                    Say("경호원: 카드 1장을 뽑습니다.");
                    break;
                case "32195":   // 불굴 — 적 하나를 기절
                    {
                        Card enemy = PickEnemy("불굴 — 기절시킬 적", true, true, true);
                        if (enemy != null)
                        {
                            AddStatus(enemy, Status.Stunned, "기절");
                            Say($"불굴: {Josa.Eul(enemy.Name)} 기절시킵니다.");
                        }
                        break;
                    }
            }
            Play.Remove(card);
            card.Host = null;
            ResetCard(card);
            card.Zone = Zone.Removed;
            Say($"{card.Name}: 카드를 게임과 캠페인 풀에서 제거합니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 웨이브6 검수 D — 종류가 정해진 자원 지불(32174b 반응 방어 [energy][mental][physical]).
        /// W6PayAny는 아무 종류나 받아 본문과 달랐다.
        /// </summary>
        public bool W6PayMix(string mix, string title)
        {
            if (TestFreePlay) return true;
            var req = new PaymentRequest
            {
                Title = title,
                Message = "[energy] [mental] [physical] 자원을 각각 1개씩 소비하세요.",
                Cost = mix.Length,
                RequireMix = mix,
                CancelLabel = "취소"
            };
            req.Options.AddRange(BuildPaymentOptions(null));
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return false;
            ApplyPayment(pay, mix.Length);
            return true;
        }

        /// <summary>
        /// 웨이브6 검수 D — 기습!(32187·32191) 히어로 반응: 저지한 뒤 음모들에서 위협 3을
        /// 나눠 제거하고 적 하나를 혼란시킨다. 전에는 아무 때나 클릭 발동할 수 있었다.
        /// </summary>
        public void W6OfferSurpriseAfterThwart()
        {
            if (GameEnded || Form != Form.Hero) return;
            Card card = Play.FirstOrDefault(c => c.Def != null && (c.Def.Code == "32187" || c.Def.Code == "32191"));
            if (card == null) return;
            var p = new ChoicePrompt
            {
                Title = card.Name,
                Message = "저지한 뒤입니다. 음모들에서 위협 3을 나눠 제거하고 적 하나를 혼란시킬까요? (이 카드는 게임과 캠페인 풀에서 제거됩니다)",
                PreviewCode = card.Def.Code, CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 위협 3 제거 · 혼란");
            if (Choose(p) != 0) return;
            Play.Remove(card);
            card.Zone = Zone.Removed;
            Say("기습!: 음모들에서 위협 3을 제거하고 적 하나를 혼란시킵니다. 카드를 게임과 캠페인 풀에서 제거합니다.");
            Cards.Handlers.RoleUpgrade.RemoveThreatAmong(new Cards.CardRuntime(this), 3, card.Name, card.Def.Code);
            if (GameEnded) return;
            Card enemy = PickEnemy(card.Name, true, true, true);
            if (enemy != null) AddStatus(enemy, Status.Confused, "혼란");
            Ui.Refresh();
        }

        /// <summary>
        /// 정리1C 근사13 — 연민 제시 억제 카운터. 기본 회복(Recover 말미 명시 제시)과
        /// 연민 자신의 회복(Heal 훅 재진입)에서 같은 회복으로 이중 제시하지 않게 막는다.
        /// </summary>
        private int _w6CompassionSuppress;

        /// <summary>
        /// 웨이브6 검수 D — 연민(32182·32192) 일상 반응: 회복한 뒤 조종하는 캐릭터들에서
        /// 피해 합계 3을 나눠 회복하고 카드 1장을 뽑는다. 전에는 아무 때나 클릭 발동했고
        /// 회복 분배도 자동이었다.
        /// 정리1C 근사13 — 원문 "After you recover"는 기본 회복만이 아니라 카드 효과로
        /// 아이덴티티가 회복한 뒤에도 격발한다. 공용 Heal 말미 훅(내상·매기 수녀 선례)에서
        /// 회복한 플레이어(owner) 기준으로 제시하므로 다른 플레이어의 연민도 열린다.
        /// 사본이 둘 다 있으면 같은 회복에 각각 한 번씩 제시한다.
        /// </summary>
        public void W6OfferCompassionAfterRecover(PlayerState owner = null)
        {
            if (GameEnded || _w6CompassionSuppress > 0) return;
            owner = owner ?? Active;
            if (owner == null || owner.Defeated || owner.Form != Form.AlterEgo) return;
            var copies = owner.Play.Where(c => c.Def != null &&
                (c.Def.Code == "32182" || c.Def.Code == "32192") && !IsTextBlanked(c)).ToList();
            if (copies.Count == 0) return;
            _w6CompassionSuppress++;
            try
            {
                using (As(owner))
                {
                    foreach (Card card in copies)
                    {
                        if (GameEnded || owner.Form != Form.AlterEgo) break;
                        if (!owner.Play.Contains(card)) continue;
                        var p = new ChoicePrompt
                        {
                            Title = card.Name,
                            Message = "회복한 뒤입니다. 조종하는 캐릭터들에서 피해 합계 3을 나눠 회복하고 카드 1장을 뽑을까요? (이 카드는 게임과 캠페인 풀에서 제거됩니다)",
                            PreviewCode = card.Def.Code, CancelLabel = "넘어간다"
                        };
                        p.Add("사용한다 — 피해 3 회복 · 카드 1장");
                        if (Choose(p) != 0) continue;
                        Play.Remove(card);
                        card.Zone = Zone.Removed;
                        int left = 3;
                        int guard = 0;
                        while (left > 0 && guard++ < 6 && !GameEnded)
                        {
                            var targets = new List<Card>();
                            if (Identity != null && Identity.Damage > 0) targets.Add(Identity);
                            targets.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
                            if (targets.Count == 0) break;
                            Card pick = targets.Count == 1 ? targets[0] : PickCharacter("연민 — 회복할 캐릭터", targets);
                            if (pick == null) break;
                            int max = Math.Min(left, pick.Damage);
                            int amount = max;
                            if (max > 1)
                            {
                                var ap = new ChoicePrompt
                                {
                                    Title = "연민",
                                    Message = $"'{pick.Name}'의 피해를 몇 점 회복할까요? (남은 회복량 {left})",
                                    PreviewCode = card.Def.Code,
                                    Cancelable = false
                                };
                                for (int n = max; n >= 1; n--) ap.Add($"피해 {n} 회복", n);
                                int i = Choose(ap);
                                if (i >= 0 && i < ap.Options.Count) amount = (int)ap.Options[i].Tag;
                            }
                            Heal(pick, amount);
                            left -= amount;
                        }
                        DrawToHand(1);
                        Say("연민: 카드 1장을 뽑습니다. 카드를 게임과 캠페인 풀에서 제거합니다.");
                    }
                }
            }
            finally { _w6CompassionSuppress--; }
            Ui.Refresh();
        }

        /// <summary>방어 뒤 위세 — 히어로 준비.</summary>
        public void W6AfterSwaggerDefense()
        {
            if (!_w6SwaggerUsed) return;
            _w6SwaggerUsed = false;
            if (GameEnded || Identity == null) return;
            // 웨이브6 검수 D — 준비 금지·추가 비용을 거치는 공용 준비 경로를 쓴다.
            if (TryReady(Identity, "위세", Active)) Say("위세: 히어로를 준비시킵니다.");
            Ui.Refresh();
        }
    }
}
