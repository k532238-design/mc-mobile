using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.2 (Wave 7-3) — 사일록 · 엔젤 영웅 팩의 규칙 본체.
    ///
    ///  · <b>사일록</b>: [[사이 에너지]] 양면 업그레이드 2장(사이-나이프 ↔ 사이-카타나)을 셋업으로 놓고,
    ///    기본 능력(저지·공격·방어)을 사용할 때마다 1장을 뒤집는다(Psi-Energy Control).
    ///    나이프는 저지 +1 · [mental] 자원, 카타나(제한)는 공격 +1 · 기본 공격 관통 · [physical] 자원.
    ///    두 면 모두 "소진 → 자원 생성, 이 카드를 뒤집을 수 있다"(히어로 자원).
    ///  · <b>엔젤</b>: 워런 워딩턴 3세의 아이덴티티는 접이식 3면 카드다(일상 / 엔젤 / 아크엔젤).
    ///    형태 전환은 표준 규칙을 그대로 따르므로, 턴당 1회 전환으로 어느 다른 면으로든 갈 수 있고
    ///    히어로 면끼리의 전환도 형태 전환이다(변신 반응이 격발한다).
    ///    카드가 "당신이 엔젤이라면"이라고 하면 아크엔젤·일상은 해당하지 않는다(FFG 2025-07-25 재정).
    ///
    /// 카드별 효과는 Wave73Cards.cs, 등록은 Cards/Handlers/Wave73Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 신원 판정

        public bool IsPsylockeHero => HeroDef != null && HeroDef.Code == "41001a";
        public bool IsAngelHero => HeroDef != null && (HeroDef.Code == "42001a" || HeroDef.Code == "42001c");
        /// <summary>지금 엔젤 히어로 면인가(아크엔젤·일상은 아니다).</summary>
        public bool W73IsAngelFace => Form == Form.Hero && HeroDef != null && HeroDef.Code == "42001a";
        /// <summary>지금 아크엔젤 히어로 면인가.</summary>
        public bool W73IsArchangelFace => Form == Form.Hero && HeroDef != null && HeroDef.Code == "42001c";
        /// <summary>지금 일상(워런 워딩턴 3세)인가.</summary>
        public bool W73IsWarrenFace => Form == Form.AlterEgo && AlterDef != null && AlterDef.Code == "42001b";

        // ══════════════════════════════════════════════ 사일록 — 사이 에너지

        /// <summary>플레이 영역의 [[사이 에너지]] 업그레이드(양면 어느 쪽이든).</summary>
        public IEnumerable<Card> W73PsiUpgrades =>
            Play.Where(c => c != null && c.Def != null && (c.Def.Code == "41002a" || c.Def.Code == "41002b"));

        public int W73KnifeCount => W73PsiUpgrades.Count(c => c.Def.Code == "41002a");
        public int W73KatanaCount => W73PsiUpgrades.Count(c => c.Def.Code == "41002b");

        /// <summary>이 카드가 [[사이 에너지]] 업그레이드인가.</summary>
        public static bool W73IsPsiCard(CardDef d) => d != null && (d.Code == "41002a" || d.Code == "41002b");

        /// <summary>
        /// 사이 에너지 업그레이드를 뒤집는다(같은 카드의 Def 만 바꾼다 — 소진·카운터 등 상태는 그대로).
        /// toKatana 를 주면 그 면으로 맞춘다(이미 그 면이면 아무 것도 하지 않는다).
        /// </summary>
        public void W73FlipPsi(Card c, bool? toKatana = null, string reason = null, bool force = false)
        {
            if (c == null || c.Def == null) return;
            string other;
            if (c.Def.Code == "41002a") other = "41002b";
            else if (c.Def.Code == "41002b") other = "41002a";
            else return;
            if (toKatana.HasValue && ((toKatana.Value && c.Def.Code == "41002b") || (!toKatana.Value && c.Def.Code == "41002a")))
                return;
            if (!force && c.Def.Code == "41002b" && W73CannotFlipKatana)
            {
                Say("육체 교환: 사이-카타나 업그레이드를 뒤집을 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            CardDef nd;
            if (!CardDatabase.All.TryGetValue(other, out nd)) return;
            string oldName = c.Name;   // 구간40 E10 — 교체 전 이름
            c.Def = nd;
            Say($"{oldName} → {c.Name}" + (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"));
            RecalcIdentity();
            Ui.Sound(SoundKind.Transform);
            Ui.Refresh();
        }

        /// <summary>41025 육체 교환 — 플레이 영역에 있는 동안 카타나를 뒤집을 수 없다.</summary>
        public bool W73CannotFlipKatana
        {
            get
            {
                if (ObligationInPlay("41025") != null) return true;
                return Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "41025");
            }
        }

        /// <summary>의무 카드가 플레이 영역(아이덴티티 장착 포함)에 있는가.</summary>
        public Card ObligationInPlay(string code)
        {
            Card c = Play.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
            if (c != null) return c;
            if (Identity != null)
            {
                Card a = Identity.Attachments.FirstOrDefault(x => x.Def != null && x.Def.Code == code);
                if (a != null) return a;
            }
            return null;
        }

        /// <summary>
        /// 41001a Psi-Energy Control — 기본 능력을 사용할 때 [[사이 에너지]] 업그레이드 1장을 뒤집는다.
        /// 인쇄는 "Interrupt"(강제 난입 아님)라 RRG상 선택 능력이다 — 뒤집지 않을 수도 있다
        /// (웨이브7 §3-3 검증, 2026-12-14: 종전 강제 뒤집기는 TODO의 설계 기록이었으나 원문과 다름).
        /// 굴리는 시점은 그 기본 능력의 수치를 계산하기 전이다(뒤집은 면의 +1 이 이번 사용에 적용된다).
        /// </summary>
        public void W73PsiEnergyControl()
        {
            if (GameEnded) return;
            if (HeroDef == null || HeroDef.Code != "41001a") return;
            if (Form != Form.Hero) return;
            if (Identity == null || IsTextBlanked(Identity)) return;
            // 웨이브7 검수 — 육체 교환 중에는 카타나를 뒤집을 수 없으므로 선택지에서 뺀다.
            var psi = W73PsiUpgrades.Where(c => !(c.Def.Code == "41002b" && W73CannotFlipKatana)).ToList();
            if (psi.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "사이 에너지 제어",
                Message = "기본 능력을 사용합니다. 사이 에너지 제어를 사용할까요? " +
                          "뒤집을 [[사이 에너지]] 업그레이드를 고르세요.",
                PreviewCode = "41001a",
                CancelLabel = "뒤집지 않는다"
            };
            foreach (Card c in psi)
                p.Add(c.Name + " → " + (c.Def.Code == "41002a" ? "사이-카타나" : "사이-나이프"), c);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;   // 선택 능력 — 거절하면 뒤집지 않는다
            Card pick = p.Options[i].Tag as Card;
            if (pick != null) W73FlipPsi(pick, null, "사이 에너지 제어");
        }

        /// <summary>히어로 자원 — 사이 에너지 업그레이드를 소진해 자원을 낸다(뒤집기는 결제 뒤 W73PsiResourceUsed).</summary>
        public void W73AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (Form != Form.Hero) return;
            if (HeroDef == null || HeroDef.Code != "41001a") return;
            if (Identity == null) return;
            foreach (Card c in W73PsiUpgrades)
            {
                if (c.Exhausted || IsTextBlanked(c)) continue;   // 웨이브7 검수 — 본문 무효면 자원 생성 없음
                string type = c.Def.Code == "41002a" ? "mental" : "physical";
                // 카드 한 장에 옵션 하나만 둔다 — 결제 화면이 카드 클릭 시 그 카드의 모든 옵션을 함께
                // 고르기 때문에, '면 유지/뒤집기'를 두 옵션으로 나누면 같은 카드로 자원 2개를 내게 된다.
                // 뒤집기 여부는 결제가 끝난 뒤(W73PsiResourceUsed)에서 묻는다.
                opts.Add(new ResourceOption
                {
                    Id = "w73psi:" + c.Uid,
                    Label = c.Name + " (" + ResName(type) + " 1)",
                    Type = type,
                    Value = 1,
                    Card = c,
                    Source = "w73psi"
                });
            }
        }

        /// <summary>사이 에너지 업그레이드를 자원으로 쓴 뒤 — "이 카드를 뒤집을 수 있습니다"를 묻는다.</summary>
        public void W73PsiResourceUsed(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return;
            if (!W73IsPsiCard(c.Def)) return;
            if (c.Def.Code == "41002b" && W73CannotFlipKatana) return;
            var p = new ChoicePrompt
            {
                Title = c.Name,
                Message = "이 카드를 뒤집을까요?",
                PreviewCode = c.Def.Code,
                CancelLabel = "그대로 둔다"
            };
            p.Add("뒤집는다");
            if (Choose(p) != 0) return;
            W73FlipPsi(c, null, "자원 생성");
        }

        // ══════════════════════════════════════════════ 사일록 — 스탯

        public int W73HeroThwBonus(PlayerState p) => 0;   // 나이프 +1 은 Heroes.cs 의 BonusCards 루프가 처리한다

        /// <summary>v3.16.2 — 42006 타고난 비행(엔젤) 한 번의 저지만 위기·순찰을 무시한다.</summary>
        public bool W73IgnoreCrisisThisThwart { get; set; }
        public bool W73IgnorePatrolThisThwart { get; set; }

        /// <summary>사일록의 기본 공격이 관통을 얻는가(사이-카타나).</summary>
        public bool W73BasicAttackPiercing =>
            IsPsylockeHero && Form == Form.Hero && W73KatanaCount > 0;

        /// <summary>사일록은 경호·순찰을 무시한다(41010 사이오닉 훈련).</summary>
        public bool W73IgnoresGuardPatrol =>
            IsPsylockeHero && Form == Form.Hero &&
            Play.Any(c => c.Def != null && c.Def.Code == "41010" && !IsTextBlanked(c));

        // ══════════════════════════════════════════════ 사일록 · 엔젤 셋업

        /// <summary>셋업 — 사일록의 [[사이 에너지]] 2장(나이프 면) · 엔젤의 아크엔젤 면.</summary>
        public void W73HeroSetup(PlayerState player)
        {
            if (player == null || player.HeroDef == null) return;
            using (As(player))
            {
                if (HeroDef.Code == "41001a")
                {
                    if (W73PsiUpgrades.Any()) return;
                    for (int i = 0; i < 2; i++)
                    {
                        Card psi = NewCard("41002a");
                        psi.Zone = Zone.Play;
                        Play.Add(psi);
                    }
                    Say("사이오닉 현현: [[사이 에너지]] 업그레이드 2장을 사이-나이프 면이 위로 오게 놓습니다.");
                    RecalcIdentity();
                    Ui.Refresh();
                }
                else if (HeroDef.Code == "42001a" || HeroDef.Code == "42001c")
                {
                    CardDef arch;
                    if (CardDatabase.All.TryGetValue("42001c", out arch)) ArchangelDef = arch;
                    if (Form == Form.Hero && HeroDef.Code == "42001c") Identity.Def = HeroDef;
                }
            }
        }

        // ══════════════════════════════════════════════ 엔젤 — 3면 아이덴티티

        /// <summary>지금 면의 이름 — "엔젤" / "아크엔젤" / "일상".</summary>
        public string W73AngelFormName => Form == Form.AlterEgo ? "일상" : HeroDef != null && HeroDef.Code == "42001c" ? "아크엔젤" : "엔젤";

        /// <summary>
        /// 엔젤의 형태 전환(턴당 1회) — 지금 면을 뺀 나머지 두 면 중 하나로.
        /// face: "angel" / "archangel" / "alter".
        /// </summary>
        public void ChangeAngelForm(string face)
        {
            if (!IsAngelThreeForm) return;
            if (!RequirePlayerPhase()) return;
            if (W73AngelFormName == (face == "alter" ? "일상" : face == "archangel" ? "아크엔젤" : "엔젤"))
            {
                Say("이미 그 형태입니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (FormChangedThisRound) { Say("이번 라운드에는 이미 형태를 바꿨습니다."); Ui.Sound(SoundKind.Bad); return; }
            if (!W73AngelFormChangeAllowed(face)) return;
            W73ApplyAngelForm(face, true);
        }

        /// <summary>구간41 — 모바일 자발 전환: 지금 면을 뺀 두 면 중 하나를 고른다.</summary>
        public void ChooseAngelFormVoluntary()
        {
            if (!IsAngelThreeForm) { FlipForm(); return; }
            var options = new List<(string Face, string Label)>();
            if (!W73IsAngelFace) options.Add(("angel", "엔젤"));
            if (!W73IsArchangelFace) options.Add(("archangel", "아크엔젤"));
            if (Form != Form.AlterEgo) options.Add(("alter", "일상"));
            var p = new ChoicePrompt
            {
                Title = "형태 전환",
                Message = "전환할 형태를 고르세요.",
                PreviewCode = Identity != null && Identity.Def != null ? Identity.Def.Code : "42001a",
                CancelLabel = "전환하지 않는다"
            };
            foreach (var o in options) p.Add(o.Label);
            int i = Choose(p);
            if (i < 0 || i >= options.Count) return;
            ChangeAngelForm(options[i].Face);
        }

        /// <summary>구간41 — 엔젤 형태 전환 차단·추가 비용을 일반 FlipForm과 방향에 맞게 적용한다.</summary>
        private bool W73AngelFormChangeAllowed(string face)
        {
            if (face == "alter" && Form == Form.Hero && W113CannotChangeForm())
            {
                Say("일상 형태로 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (TiedUpInPlay) { Say("꽁꽁 묶인: 형태를 바꿀 수 없습니다."); Ui.Sound(SoundKind.Deny); return false; }
            // 폐소공포증은 양방향 형태 전환 금지(엔젤↔아크엔젤 포함).
            if (W64CannotChangeToHero())
            {
                Say("폐소공포증: 형태를 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (Active != null && Active.SmFormLockedNextTurn)
            {
                Say("이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (Active != null && Active.V192FormLockedNextTurn)
            {
                Say("캐시 돌보기: 이번 턴에는 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (face == "alter" && W6TargetedBlocksFlip())
            {
                Say("제거 대상 지정: 센티넬과 교전 중이라 일상 형태로 전환할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            if (Form == Form.AlterEgo && face != "alter" && Phase == Phase.Player && !W84PayGroundedCost()) return false;
            if (face == "alter" && W114FormChangeBlocked()) return false;
            if (!W114PayFormChangeCost()) return false;
            return true;
        }

        /// <summary>
        /// 카드 효과로 엔젤의 형태를 바꾼다 — 턴당 1회 제한을 쓰지 않는다(FAQ).
        /// face 가 null 이면 지금 면을 뺀 나머지 중에서 고른다.
        /// </summary>
        public bool ChangeAngelFormByEffect(string face)
        {
            if (!IsAngelThreeForm) return false;
            if (face != null && W73AngelFormName == (face == "alter" ? "일상" : face == "archangel" ? "아크엔젤" : "엔젤")) return false;
            bool allowedChecked = face != null;
            if (face != null && !W73AngelFormChangeAllowed(face)) return false;
            if (face == null)
            {
                var options = new List<string>();
                if (Form != Form.AlterEgo) options.Add("일상");
                if (!W73IsAngelFace) options.Add("엔젤");
                if (!W73IsArchangelFace) options.Add("아크엔젤");
                var p = new ChoicePrompt
                {
                    Title = "형태 전환",
                    Message = "전환할 형태를 고르세요.",
                    PreviewCode = HeroDef != null ? HeroDef.Code : "42001a",
                    CancelLabel = "전환하지 않는다"
                };
                foreach (string o in options) p.Add(o);
                int i = Choose(p);
                // 코드42 검수 — 전환을 고르지 않으면 바뀐 것이 아니다(탈바꿈 후속 효과도 없음).
                if (i < 0 || i >= p.Options.Count) return false;
                string picked = (string)p.Options[i].Tag ?? options[i];
                face = picked == "일상" ? "alter" : picked == "아크엔젤" ? "archangel" : "angel";
            }
            if (W73AngelFormName == (face == "alter" ? "일상" : face == "archangel" ? "아크엔젤" : "엔젤")) return false;
            if (!allowedChecked && !W73AngelFormChangeAllowed(face)) return false;
            W73ApplyAngelForm(face, false);
            return true;
        }

        /// <summary>엔젤의 면을 실제로 바꾸고 변신 반응을 태운다.</summary>
        private void W73ApplyAngelForm(string face, bool voluntary)
        {
            if (face == "alter")
            {
                Form = Form.AlterEgo;
                Identity.Def = AlterDef;
                HeroDef = CardDatabase.All.TryGetValue("42001a", out CardDef angel) ? angel : HeroDef;
            }
            else
            {
                CardDef target;
                if (!CardDatabase.All.TryGetValue(face == "archangel" ? "42001c" : "42001a", out target)) return;
                Form = Form.Hero;
                HeroDef = target;
                Identity.Def = target;
            }
            if (voluntary) FormChangedThisRound = true;
            OnFormChanged();
            W63AfterFormChanged();
            W64AfterFormChanged();
            W65AfterFormChanged();
            Wave2OnFormChanged();
            Wave3OnFormChanged();
            Say(Form == Form.Hero
                ? $"변신! {HeroName} ({W73AngelFormName} 형태, 손패 {MaxHandSize})"
                : $"{Josa.Euro(AlterName)} 돌아갑니다 (일상 형태, 손패 {MaxHandSize})");
            Ui.Animate(AnimKind.Transform, null, Form == Form.Hero ? W73AngelFormName + "!" : AlterName);
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            if (Form == Form.Hero && !GameEnded) W65OfferMoira(Active);
            if (Form == Form.AlterEgo && !GameEnded) SmMilesAlterResponse();
            V192AfterFormChange();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 엔젤 — 비행(AERIAL) 도우미

        /// <summary>이 카드가 [[비행]] 이벤트인가.</summary>
        public bool W73IsAerialEvent(Card c) => c != null && c.Def != null && c.Def.Kind == CardType.Event && HasTrait(c, "Aerial");

        /// <summary>손에 있는 [[비행]] 카드 수(캐논볼 42020).</summary>
        public int W73HandAerialCount => Hand.Count(c => c.Def != null && HasTrait(c, "Aerial"));   // 코드42 검수 — "손에 있는"이라 장착 이벤트는 세지 않는다(42020)

        /// <summary>당신이 조종하는 [[비행]] 캐릭터(아이덴티티·동료).</summary>
        public List<Card> W73AerialCharacters()
        {
            var list = new List<Card>();
            if (Identity != null && Form == Form.Hero && HasTrait(Identity, "Aerial")) list.Add(Identity);
            list.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "Aerial")));
            return list;
        }

        /// <summary>구간41 P1 — 소진할 수 있는 조종 [[비행]] 캐릭터가 있는가(폭탄 투하 비용).</summary>
        public bool W73HasReadyControlledAerial => W73AerialCharacters().Any(c => !c.Exhausted);

        /// <summary>[[비행]] 캐릭터 1명을 소진한다(가능하면). 고른 캐릭터를 돌려준다.</summary>
        public Card W73ExhaustAerial(string title)
        {
            var list = W73AerialCharacters().Where(c => !c.Exhausted).ToList();
            if (list.Count == 0)
            {
                Say($"{title}: 소진할 [[비행]] 캐릭터가 없습니다.");
                return null;
            }
            Card pick = list.Count == 1 ? list[0] : PickCharacter(title + " — 소진할 [[비행]] 캐릭터", list);
            if (pick == null) return null;
            pick.Exhausted = true;
            Say($"{title}: {Josa.Eul(pick.Name)} 소진합니다.");
            return pick;
        }

        // ══════════════════════════════════════════════ 엔젤 — 이벤트 뒤 반응

        /// <summary>
        /// [[비행]] 이벤트를 플레이한 뒤 — 엔젤(카드 1장) / 아크엔젤(이벤트의 기본 비용만큼 피해).
        /// 각각 단계당 1회. pay 가 있으면 42008 조류 해부학(이벤트를 손으로)도 함께 처리한다.
        /// </summary>
        public void W73AfterEventPlayed(Card ev, PaymentResult pay)
        {
            if (GameEnded || ev == null || ev.Def == null) return;
            if (!HasTrait(ev, "Aerial")) return;
            // 42008 조류 해부학 — 이 카드를 비용으로 낸 [[비행]] 이벤트는 해결 뒤 손으로 돌아간다.
            if (pay != null && pay.Used != null && pay.Used.Any(o => o.Card != null && o.Card.Def != null && o.Card.Def.Code == "42008"))
            {
                if (Discard.Contains(ev))
                {
                    Discard.Remove(ev);
                    ResetCard(ev);
                    ev.Zone = Zone.Hand;
                    Hand.Add(ev);
                    Say($"조류 해부학: {Josa.QEul(ev.Name)} 손으로 되돌립니다.");
                    Ui.Refresh();
                }
            }
            if (Active != null) Active.W73PlayedAerialThisPhase = W71PhaseStamp;
            if (Form != Form.Hero || HeroDef == null) return;
            if (Identity != null && IsTextBlanked(Identity)) return;   // 코드42 검수 — 본문 무효면 생명/죽음의 천사도 없다
            if (W73IsAngelFace)
            {
                if (Active.W73AngelLifeStamp == W71PhaseStamp) return;
                var p = new ChoicePrompt
                {
                    Title = "엔젤",
                    Message = $"{Josa.QEul(ev.Name)} 플레이했습니다. 카드 1장을 뽑을까요? (단계당 1회)",
                    PreviewCode = "42001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("뽑는다");
                if (Choose(p) != 0) return;
                Active.W73AngelLifeStamp = W71PhaseStamp;
                Say("생명의 천사: 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
            else if (W73IsArchangelFace)
            {
                if (Active.W73AngelDeathStamp == W71PhaseStamp) return;
                int dmg = Math.Max(0, ev.Def.Cost);
                if (dmg <= 0) return;
                var p = new ChoicePrompt
                {
                    Title = "아크엔젤",
                    Message = $"{Josa.QEul(ev.Name)} 플레이했습니다. 적 하나에게 피해 {dmg}점을 줄까요? (단계당 1회)",
                    PreviewCode = "42001c",
                    CancelLabel = "넘어간다"
                };
                p.Add($"피해 {dmg}");
                if (Choose(p) != 0) return;
                Card target = PickEnemy("죽음의 천사 — 피해 " + dmg, true, true, true);
                if (target == null) return;
                Active.W73AngelDeathStamp = W71PhaseStamp;
                Say($"죽음의 천사: {target.Name}에게 피해 {dmg}점");
                DealDamage(target, dmg, false, "죽음의 천사", true);
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 기본 능력 뒤 반응 · 공격/저지/방어

        /// <summary>사일록의 기본 공격 뒤(41011 무기 훈련은 자기 공격도 포함한다).</summary>
        public void W73AfterHeroBasicAttack(Card target, bool dealt)
        {
            if (GameEnded) return;
            // 웨이브7 검수 — 41015 헤드샷은 플레이 영역 업그레이드가 아니라 손패 히어로 반응 이벤트다.
            // 전에는 Play에서 찾아 영원히 발동하지 않았다. 비용을 내고 사용 여부를 묻는다.
            if (dealt && target != null && Form == Form.Hero && Enemies.Contains(target))
            {
                Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "41015");
                if (ev != null && CanAfford(ComputeCost(ev.Def)))
                {
                    var p15 = new ChoicePrompt
                    {
                        Title = "헤드샷",
                        Message = target.Confused
                            ? $"{Josa.Iga(target.Name)} 이미 혼란 상태입니다. 헤드샷을 써서 기절 상태로 만들까요?"
                            : $"{Josa.Eul(target.Name)} 혼란 상태로 만들까요?",
                        PreviewCode = "41015",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p15.Add("사용한다");
                    if (Choose(p15) == 0 && MtsPayAndDiscard(ev, "헤드샷") && Enemies.Contains(target))
                    {
                        if (target.Confused)
                        {
                            AddStatus(target, Status.Stunned, "기절");
                            Say($"헤드샷: {Josa.Iga(target.Name)} 이미 혼란이라 기절 상태로 만듭니다.");
                        }
                        else
                        {
                            AddStatus(target, Status.Confused, "혼란");
                            Say($"헤드샷: {Josa.Eul(target.Name)} 혼란 상태로 만듭니다.");
                        }
                    }
                }
            }
            W73OfferAfterHeroAttack();
        }

        /// <summary>히어로가 공격한 뒤 — 41011 무기 훈련(사일록). 사본마다 각각 제시한다.</summary>
        public void W73OfferAfterHeroAttack()
        {
            if (GameEnded || Form != Form.Hero || HeroDef == null || HeroDef.Code != "41001a") return;
            foreach (Card wt in Play.Where(c => c.Def != null && c.Def.Code == "41011" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(wt)) continue;
                // 웨이브7 검수 — 조종하는 [[무기]] 업그레이드는 장착된 것도 포함, 준비 금지는 TryReady로 존중한다.
                var weapons = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && TraitsContain(c.Def.Traits, "Weapon") && c.Exhausted).ToList();
                if (Identity != null) weapons.AddRange(Identity.Attachments.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && TraitsContain(c.Def.Traits, "Weapon") && c.Exhausted));
                foreach (Card ally in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                    weapons.AddRange(ally.Attachments.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && TraitsContain(c.Def.Traits, "Weapon") && c.Exhausted));
                weapons = weapons.Distinct().ToList();
                if (weapons.Count == 0) continue;   // 구간40 E7 — 다음 사본까지 막지 않는다
                var p = new ChoicePrompt
                {
                    Title = "무기 훈련",
                    Message = "무기 훈련을 버리고 당신이 조종하는 각각의 [[무기]] 업그레이드를 준비시킬까요?",
                    PreviewCode = "41011",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 준비시킨다");
                if (Choose(p) != 0) continue;
                DiscardFromPlay(wt, "무기 훈련");
                foreach (Card w in weapons) TryReady(w, "무기 훈련");
                Say("무기 훈련: [[무기]] 업그레이드를 모두 준비시킵니다.");
                Ui.Refresh();
            }
        }

        /// <summary>히어로가 저지한 뒤 — 41010 사이오닉 훈련(사일록). 사본마다 각각 제시한다.</summary>
        public void W73AfterHeroThwart(Card scheme)
        {
            if (GameEnded || Form != Form.Hero || HeroDef == null || HeroDef.Code != "41001a") return;
            foreach (Card up in Play.Where(c => c.Def != null && c.Def.Code == "41010" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(up) || Enemies.Count() == 0) return;
                var p = new ChoicePrompt
                {
                    Title = "사이오닉 훈련",
                    Message = "사이오닉 훈련을 버리고 적 하나를 혼란 상태로 만들까요?",
                    PreviewCode = "41010",
                    CancelLabel = "넘어간다"
                };
                p.Add("버리고 혼란시킨다");
                if (Choose(p) != 0) continue;
                Card target = PickEnemy("사이오닉 훈련 — 혼란", true, true, true);
                if (target == null) continue;
                DiscardFromPlay(up, "사이오닉 훈련");
                AddStatus(target, Status.Confused, "혼란");
                Say($"사이오닉 훈련: {Josa.Eul(target.Name)} 혼란 상태로 만듭니다.");
                Ui.Refresh();
            }
        }

        /// <summary>히어로가 공격을 방어한 뒤 — 41009 무술 훈련(사일록) · 42019 봉쇄 전략.</summary>
        public void W73AfterHeroDefended(Card attacker)
        {
            if (GameEnded) return;
            if (Form == Form.Hero && HeroDef != null && HeroDef.Code == "41001a")
            {
                // 웨이브7 검수 — 사본마다 각각 제시한다.
                foreach (Card up in Play.Where(c => c.Def != null && c.Def.Code == "41009" && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || !Play.Contains(up)) break;
                    var p = new ChoicePrompt
                    {
                        Title = "무술 훈련",
                        Message = "무술 훈련을 버리고 사일록을 준비시킬까요?",
                        PreviewCode = "41009",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("버리고 준비시킨다");
                    if (Choose(p) == 0)
                    {
                        DiscardFromPlay(up, "무술 훈련");
                        TryReady(Identity, "무술 훈련");   // 웨이브7 검수 — 준비 금지 존중
                        Say("무술 훈련: 사일록을 준비시킵니다.");
                        Ui.Animate(AnimKind.Banner, null, "준비!");
                        Ui.Refresh();
                    }
                }
            }
            // 41032 사이 도리깨 강타 — 방어한 뒤 그 적에게 피해 3 + 기절(히어로 반응, 손패에서 지불).
            // 구간40 E11 — 기절 상태면 비용을 내고 버린 뒤 기절만 제거하고 효과는 없다.
            // 웨이브7 검수 — 사일록 전용이 아니라 [[사이오닉]] 히어로면 누구나, 사본마다 제시한다.
            if (Form == Form.Hero && Identity != null && HasTrait(Identity, "Psionic") &&
                attacker != null && Enemies.Contains(attacker))
            {
                foreach (Card ev in HandLikeCards().Where(c => c.Def.Code == "41032").ToList())
                {
                    if (GameEnded || attacker == null || !Enemies.Contains(attacker)) break;
                    if (!CanAfford(ComputeCost(ev.Def))) continue;
                    var p32 = new ChoicePrompt
                    {
                        Title = "사이 도리깨 강타",
                        Message = $"{attacker.Name}에게 피해 3점을 주고 기절시킬까요?",
                        PreviewCode = "41032",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p32.Add($"사용한다 — 피해 3 + 기절");
                    if (Choose(p32) == 0 && MtsPayAndDiscard(ev, "사이 도리깨 강타"))
                    {
                        if (Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("기절 상태라 사이 도리깨 강타의 효과가 없습니다. (기절 제거)");
                            Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                            Ui.Refresh();
                            continue;
                        }
                        Say($"사이 도리깨 강타: {attacker.Name}에게 피해 3점");
                        // 웨이브7 검수 — (attack) 반응이라 보복을 받는다.
                        StrikeAndRetaliate(Identity, attacker, 3, "사이 도리깨 강타", true);
                        if (!GameEnded && EnemyAsSameCharacter(attacker) != null)
                        {
                            AddStatus(attacker, Status.Stunned, "기절");
                            Say($"사이 도리깨 강타: {Josa.Eul(attacker.Name)} 기절 상태로 만듭니다.");
                        }
                        W73AfterEventPlayed(ev, null);
                        Ui.Refresh();
                    }
                }
            }
            W73AerieAndContainment();
        }

        /// <summary>
        /// 42018 엔젤의 보금자리 · 42019 봉쇄 전략 — 기본 방어만이 아니라 어떤 방식으로든
        /// 히어로가 방어한 뒤에 제시한다(코드42 검수). damageTaken 은 실제 받은 피해.
        /// </summary>
        public void W73AfterHeroDefendedAnyMode(int damageTaken)
        {
            if (GameEnded) return;
            W73HeroDefenseTookDamage = damageTaken > 0;
            W73AerieAndContainment();
        }

        private void W73AerieAndContainment()
        {
            // 42018 엔젤의 보금자리 — 방어한 뒤 피로 카운터 1(선택 반응이라 사본마다 묻는다).
            foreach (Card aerie in Play.Where(c => c.Def != null && c.Def.Code == "42018" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(aerie)) break;
                var p = new ChoicePrompt
                {
                    Title = "엔젤의 보금자리",
                    Message = "엔젤의 보금자리에 피로 카운터 1개를 놓을까요?",
                    PreviewCode = "42018",
                    CancelLabel = "넘어간다"
                };
                p.Add("피로 카운터 1");
                if (Choose(p) != 0) continue;
                aerie.Counters++;
                Say($"엔젤의 보금자리: 피로 카운터 1 (합계 {aerie.Counters})");
                Ui.Refresh();
            }
            // 42019 봉쇄 전략 — 장착된 음모에서 위협 1(피해를 받지 않았으면 2).
            W73ContainmentStrategy();
        }

        /// <summary>직전 히어로 방어에서 실제 피해를 받았는가(42019 봉쇄 전략의 1/2 판정).</summary>
        public bool W73HeroDefenseTookDamage { get; set; }

        /// <summary>42019 봉쇄 전략 — 방어 뒤 장착된 부가 음모의 위협 제거(피해를 받지 않았으면 2).</summary>
        public void W73ContainmentStrategy()
        {
            foreach (Card host in SideSchemes.Where(s => s.Attachments.Any(a => a.Def != null && a.Def.Code == "42019")).ToList())
            {
                Card up = host.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "42019" && !IsTextBlanked(a));
                if (up == null) continue;
                int n = W73HeroDefenseTookDamage ? 1 : 2;
                // 구간41 P3 — 어느 히어로가 방어해도 발동하되 결정은 카드 소유자가 한다.
                PlayerState owner = up.Owner != null && Players.Contains(up.Owner) ? up.Owner : Active;
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "봉쇄 전략",
                        Message = $"'{host.Name}'에서 위협 {n}을 제거할까요?",
                        PreviewCode = "42019",
                        CancelLabel = "넘어간다"
                    };
                    p.Add($"위협 {n} 제거");
                    if (Choose(p) != 0) continue;
                    RemoveThreat(host, n, "봉쇄 전략");
                    Ui.Refresh();
                }
            }
        }

        // ══════════════════════════════════════════════ 동료 행동 뒤 반응

        /// <summary>동료가 공격한 뒤 — 41003 엔젤? · 41013 사이퍼 · 41012 캡틴 브리튼 · 42002 사일록 · 42011 엘릭서 · 42012 시린.</summary>
        public void W73AfterAllyAttack(Card ally, Card target, bool dealt)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            switch (ally.Def.Code)
            {
                case "41013":   // 사이퍼 — 혼란한 적에게 피해를 준 뒤 1장
                    if (dealt && target != null && target.Confused && !IsTextBlanked(ally)) W73Opt("사이퍼", "카드 1장을 뽑습니다.", "41013", () => DrawToHand(1));
                    break;
                case "42012":   // 시린 — 공격 뒤 하수인 하나 기절
                    if (!IsTextBlanked(ally))
                        W73Opt("시린", "하수인 하나를 기절 상태로 만듭니다.", "42012", () =>
                        {
                            Card m = Minions.Count == 1 ? Minions[0] : (Minions.Count > 1 ? PickEnemy("시린 — 기절", false, true, true) : null);
                            if (m == null) { Say("시린: 기절시킬 하수인이 없습니다."); return; }
                            AddStatus(m, Status.Stunned, "기절");
                            Say($"시린: {Josa.Eul(m.Name)} 기절 상태로 만듭니다.");
                        });
                    break;
                case "42002":   // 사일록(동료) — 엔젤: 치료 1 / 아크엔젤: 히어로 준비
                    if (IsTextBlanked(ally)) break;
                    if (W73IsAngelFace)
                        W73Opt("사일록", "엔젤 — 사일록의 피해 1점을 치료합니다.", "42002", () => Heal(ally, 1));
                    else if (W73IsArchangelFace)
                        W73Opt("사일록", "아크엔젤 — 당신의 히어로를 준비시킵니다.", "42002", () =>
                        {
                            TryReady(Identity, "사일록");   // 코드42 검수 — 준비 금지 존중
                            Ui.Animate(AnimKind.Banner, null, "준비!");
                        });
                    break;
                case "42011":   // 엘릭서 — 다른 아군 캐릭터 피해 1 치료
                    if (!IsTextBlanked(ally))
                        W73Opt("엘릭서", "다른 아군 캐릭터의 피해 1점을 치료합니다.", "42011", () => W73ElixirHeal(ally));
                    break;
            }
            // 41031 도미노 — 기본 능력 사용 뒤 교환 (기본 능력은 호출부가 직접 처리)
        }

        /// <summary>42011 엘릭서 — 다른 아군 캐릭터(다른 플레이어의 캐릭터 포함) 피해 1 치료.</summary>
        private void W73ElixirHeal(Card ally)
        {
            var chars = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                if (p.Identity != null && p.Identity != ally && p.Identity.Damage > 0) chars.Add(p.Identity);
                chars.AddRange(p.Play.Where(c => c != ally && c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
            }
            if (chars.Count == 0) { Say("엘릭서: 치료할 아군이 없습니다."); return; }
            Card t = chars.Count == 1 ? chars[0] : PickCharacter("엘릭서 — 치료", chars);
            if (t != null) Heal(t, 1);
        }

        /// <summary>동료가 저지한 뒤 — 41012 캡틴 브리튼(부가 음모) · 42011 엘릭서.</summary>
        public void W73AfterAllyThwart(Card ally, Card scheme)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (ally.Def.Code == "42011" && !IsTextBlanked(ally))
                W73Opt("엘릭서", "다른 아군 캐릭터의 피해 1점을 치료합니다.", "42011", () => W73ElixirHeal(ally));
        }

        /// <summary>42013 워패스 반응 창 — 빌런 페이즈에도 "히어로 행동" 이벤트를 낼 수 있다.</summary>
        public bool W73WarpathEventWindow { get; set; }

        /// <summary>동료가 공격을 방어한 뒤 — 42013 워패스(손에서 히어로 행동 이벤트 플레이).</summary>
        public void W73AfterAllyDefended(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            // 전수조사 구간7 — 04161b 개량 방어 업그레이드: 동료 방어도 플레이어가
            //  방어한 것이므로 히어로 형태면 "방어한 뒤" 반응을 제시한다.
            PlayerState allyOwner = Players.FirstOrDefault(pl => pl.Play.Contains(ally)) ?? Active;
            if (allyOwner.Form == Form.Hero) { using (As(allyOwner)) OfferCampaignImprovedDraw("04161b", "방어"); }
            if (ally.Def.Code != "42013" || IsTextBlanked(ally)) return;
            if (Form != Form.Hero) return;   // 코드42 검수 — 히어로 반응이라 일상 형태에서는 발동하지 않는다
            var events = HandLikeCards().Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                (c.Def.TextEn ?? "").IndexOf("Hero Action", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (events.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "워패스",
                Message = "손에서 \"히어로 행동\" 이벤트 1장을 플레이할까요? (비용을 지불합니다.)",
                PreviewCode = "42013",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "넘어간다"
            };
            foreach (Card e in events) p.Add(e.Name + " (" + e.Def.Cost + ")", e);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card picked = p.Options[i].Tag as Card;
            if (picked == null) return;
            if (!CanAfford(ComputeCost(picked.Def))) { Say("워패스: 비용을 지불할 수 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 코드42 검수 — 빌런 페이즈에도 플레이할 수 있어야 한다(전에는 페이즈 검사에 막혀
            // 반응이 사실상 미구현이었다). 장착 이벤트는 조캐스타처럼 손에 있는 것처럼 낸다.
            Card host = null;
            if (!Hand.Contains(picked) && picked.Host != null)
            {
                host = picked.Host;
                host.Attachments.Remove(picked);
                picked.Host = null;
                picked.FaceDown = false;
                picked.Zone = Zone.Hand;
                Hand.Add(picked);
            }
            W73WarpathEventWindow = true;
            try { PlayCard(picked); }
            finally { W73WarpathEventWindow = false; }
            if (host != null && Hand.Contains(picked))
            {
                Hand.Remove(picked);
                picked.Zone = Zone.Play;
                picked.FaceDown = true;
                picked.Host = host;
                host.Attachments.Add(picked);
                Say($"워패스: {Josa.QEul(picked.Name)} 플레이하지 않아 다시 장착합니다.");
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 히어로 셋업 · 일상 행동

        /// <summary>사일록 일상(사이오닉 현현) · 엔젤 일상(재생)의 고유 행동.</summary>
        public bool W73AlterEgoSpecial()
        {
            if (AlterDef == null) return false;
            if (Form != Form.AlterEgo) return false;
            if (AlterDef.Code == "41001b")
            {
                if (!RequirePlayerPhase()) return true;
                var psi = W73PsiUpgrades.ToList();
                if (psi.Count == 0) { Say("소진할 [[사이 에너지]] 업그레이드가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Card pick = psi.Count == 1 ? psi[0] : null;
                if (pick == null)
                {
                    var pp = new ChoicePrompt
                    {
                        Title = "사이오닉 현현",
                        Message = "소진할 [[사이 에너지]] 업그레이드를 고르세요.",
                        PreviewCode = "41001b",
                        CancelLabel = "취소"
                    };
                    foreach (Card c in psi) pp.Add(c.Name + (c.Exhausted ? " (소진됨)" : ""), c);
                    int i = Choose(pp);
                    if (i < 0 || i >= pp.Options.Count) return true;
                    pick = pp.Options[i].Tag as Card;
                }
                if (pick == null || pick.Exhausted) { Say("그 업그레이드는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                var psionic = Discard.Where(c => c.Def != null && HasTrait(c, "Psionic")).ToList();
                if (psionic.Count == 0) { Say("버린 더미에 [[사이오닉]] 카드가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Card card = psionic.Count == 1 ? psionic[0] : PickCharacter("사이오닉 현현 — 덱에 섞을 카드", psionic);
                if (card == null) return true;
                pick.Exhausted = true;
                Discard.Remove(card);
                ResetCard(card);
                card.Zone = Zone.Deck;
                Deck.Add(card);
                Shuffle(Deck);
                Say($"사이오닉 현현: {Josa.Eul(pick.Name)} 소진 → {Josa.QEul(card.Name)} 덱에 섞어 넣습니다.");
                Ui.Refresh();
                return true;
            }
            if (AlterDef.Code == "42001b")
            {
                // 재생 — 피해 1 치료(라운드당 1회).
                if (Active.W73RegrowthRound == Round) { Say("재생은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Identity != null && IsTextBlanked(Identity)) { Say("재생: 본문이 무효라 사용할 수 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // 코드42 검수 — 피해가 없어도 회복 능력 개시는 허용한다(사용자 결정 원칙).
                Active.W73RegrowthRound = Round;
                Heal(Identity, 1);
                Say("재생: 피해 1점을 치료합니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>선택 반응 도우미 — 제목·문구·미리보기 카드로 묻고 [사용한다]를 고르면 실행.</summary>
        public void W73Opt(string title, string message, string code, Action use)
        {
            if (GameEnded) return;
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return;
            use();
            RecalcIdentity();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 엔젤 — 탈바꿈 · 기타 카드 도우미

        /// <summary>42005 탈바꿈 — 형태를 전환한 뒤 지금 면에 따라 효과.</summary>
        public void W73Metamorphosis()
        {
            // 코드42 검수 — 형태를 바꾸지 않으면(취소·차단) 후속 효과도 없다.
            if (!ChangeAngelFormByEffect(null)) return;
            if (GameEnded) return;
            if (W73IsWarrenFace)
            {
                Say("탈바꿈: 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            else if (W73IsAngelFace)
            {
                Card sch = PickSchemeForThreatRemoval(2);
                if (sch != null) RemoveThreat(sch, 2, "탈바꿈", ThreatRemovalSource.Direct);   // 코드42 검수 — 저지 능력이 아니다
            }
            else if (W73IsArchangelFace)
            {
                Card target = PickEnemy("탈바꿈 — 피해 3");
                if (target != null)
                {
                    Say("탈바꿈: 적 하나에게 피해 3점");
                    // 코드42 검수 — 행동이지 공격이 아니라 보복·경호를 거치지 않는다.
                    DealDamage(target, 3, false, "탈바꿈", true);
                }
            }
            Ui.Refresh();
        }

        /// <summary>42010 테크노 오가닉 날개 — 아크엔젤: 다음 [[비행]] 이벤트 -2.</summary>
        public int W73AerialEventDiscount { get; set; }
        /// <summary>42010 할인 유효 단계 스탬프 — "이번 단계"라 단계가 바뀌면 사라진다(코드42 검수).</summary>
        public int W73AerialEventDiscountStamp { get; set; } = -1;
        /// <summary>구간41 E12 — 할인을 만든 플레이어. 그 플레이어의 다음 [[비행]] 이벤트에만 적용·소모된다.</summary>
        public PlayerState W73AerialEventDiscountOwner { get; set; }

        // ══════════════════════════════════════════════ 엔젤 — 공격 난입 · 방해

        /// <summary>42004 공중 민첩성(아크엔젤): 이 공격에 보복 1.</summary>
        public int W73ArchangelRetaliate { get; set; }
        /// <summary>보복 1을 얻은 아크엔젤 아이덴티티(공격 대상이 다른 플레이어여도 그 아이덴티티 기준).</summary>
        public Card W73ArchangelRetaliateIdentity { get; set; }

        public int W73RetaliateBonus(Card c)
        {
            if (W73ArchangelRetaliate <= 0 || c == null) return 0;
            return ReferenceEquals(c, W73ArchangelRetaliateIdentity ?? Identity) ? 1 : 0;
        }

        /// <summary>42016 도발 — 다른 캐릭터가 이 공격을 방어할 수 없다.</summary>
        public bool W73NoOtherDefenders { get; set; }

        /// <summary>
        /// 공격 피해를 받으려 할 때의 난입 — 41006 사이오닉 전환 · 42004 공중 민첩성 · 42014 공중 개입.
        /// attacker 가 null 이면 간접 피해 등 비공격 피해(=42014 만 해당).
        /// </summary>
        public List<ReactionOffer> W73AttackInterruptOffers(int[] box, Card attacker, Card target, bool aerialInterventionOnly = false, bool excludeAerialAgility = false)
        {
            var list = new List<ReactionOffer>();
            // 구간41 E2/E4 — 기본 공격력이 0이어도 지연 부스트가 남아 있으면 제시한다.
            if (GameEnded || (box[0] <= 0 && !HasPendingAttackBoostFor(attacker))) return list;

            // 41006 사이오닉 전환 — 히어로 난입(방어), 적의 공격 피해 2(+카타나당 2) 방지, 나이프당 혼란.
            if (!aerialInterventionOnly && attacker != null && target == Identity && Form == Form.Hero && IsPsylockeHero)
            {
                list.Add(new ReactionOffer
                {
                    Name = "사이오닉 전환",
                    Label = "피해 방지",
                    Detail = "사이오닉 전환 (손패)",
                    Code = "41006",
                    Title = "사이오닉 전환",
                    MessageOf = () =>
                    {
                        int prevent = 2 + 2 * W73KatanaCount;
                        return $"이 공격의 피해 {box[0]}점 중 {prevent}점을 방지할까요? (카타나 {W73KatanaCount}, 나이프 {W73KnifeCount})";
                    },
                    Available = () => !GameEnded && box[0] > 0 && attacker != null && target == Identity &&
                        HandLikeCards().Any(c => c.Def.Code == "41006") &&
                        CanAfford(ComputeCost(CardDatabase.Get("41006"))),
                    Use = () =>
                    {
                        Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "41006");
                        if (ev == null) return false;
                        if (!MtsPayAndDiscard(ev, "사이오닉 전환")) return false;
                        int prevent = 2 + 2 * W73KatanaCount;
                        int real = Math.Min(box[0], prevent);
                        box[0] -= real;
                        Say($"사이오닉 전환: 피해 {real}점 방지 (남은 {box[0]})");
                        int knives = W73KnifeCount;
                        for (int i = 0; i < knives; i++)
                        {
                            if (GameEnded || attacker == null || !Enemies.Contains(attacker)) break;
                            AddStatus(attacker, Status.Confused, "혼란");
                            Say($"사이오닉 전환: {Josa.Eul(attacker.Name)} 혼란 상태로 만듭니다.");
                        }
                        W73AfterEventPlayed(ev, null);
                        return true;
                    }
                });
            }

            // 42004 공중 민첩성 — 적의 공격 때, 엔젤: 부스트 무시 / 아크엔젤: 강인함 + 보복 1.
            // 웨이브7 확인 필요 9 — 격발은 "적이 공격할 때"라 동료가 방어한 공격에도,
            // 공격 대상이 다른 플레이어여도 제시한다(당신이 엔젤/아크엔젤이기만 하면 된다).
            if (!aerialInterventionOnly && !excludeAerialAgility && attacker != null && target != null)
            {
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated &&
                             p.Form == Form.Hero && p.HeroDef != null &&
                             (p.HeroDef.Code == "42001a" || p.HeroDef.Code == "42001c")).ToList())
                {
                    PlayerState o = owner;
                    bool has;
                    using (As(o))
                        has = HandLikeCards().Any(c => c.Def.Code == "42004") &&
                              CanAfford(ComputeCost(CardDatabase.Get("42004")));
                    if (!has) continue;
                    list.Add(new ReactionOffer
                    {
                        Name = "공중 민첩성",
                        Label = "방어 난입",
                        Detail = "공중 민첩성 (" + o.Label + " 손패)",
                        Code = "42004",
                        Title = "공중 민첩성",
                        MessageOf = () => o.HeroDef != null && o.HeroDef.Code == "42001a"
                            ? (HasPendingAttackBoostFor(attacker)
                                ? "이번 공격의 부스트 아이콘과 \"부스트\" 능력을 무시할까요? (부스트 공개 전)"
                                : $"이번 공격의 부스트 아이콘과 \"부스트\" 능력을 무시할까요? (부스트 아이콘 {BoostIcons})")
                            : "아크엔젤: 강인함 상태 카드를 얻고 이번 공격에 보복 1을 얻을까요?",
                        Available = () =>
                        {
                            if (GameEnded || attacker == null || o.Defeated || o.Form != Form.Hero ||
                                o.HeroDef == null || (o.HeroDef.Code != "42001a" && o.HeroDef.Code != "42001c"))
                                return false;
                            using (As(o))
                                return HandLikeCards().Any(c => c.Def.Code == "42004") &&
                                       CanAfford(ComputeCost(CardDatabase.Get("42004")));
                        },
                        Use = () =>
                        {
                            using (As(o))
                            {
                                Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "42004");
                                if (ev == null) return false;
                                if (!MtsPayAndDiscard(ev, "공중 민첩성")) return false;
                                if (o.HeroDef != null && o.HeroDef.Code == "42001a")
                                {
                                    // 구간41 E2 — 부스트가 아직 공개 전이면 공격 단위로 예약해
                                    // 공개 시점에 아이콘·★능력을 모두 무시한다(전에는 취소 상태가 지워졌다).
                                    if (HasPendingAttackBoostFor(attacker))
                                    {
                                        ReserveIgnoreBoostForCurrentAttack(attacker);
                                        Say("공중 민첩성: 이번 공격의 부스트 아이콘과 \"부스트\" 능력을 무시합니다. (부스트 공개 시 적용)");
                                    }
                                    else
                                    {
                                        int icons = Math.Min(BoostIcons, box[0]);
                                        box[0] -= icons;
                                        CancelBoostAbility = true;
                                        Say($"공중 민첩성: 부스트 아이콘 {icons}개와 \"부스트\" 능력을 무시합니다. (남은 피해 {box[0]})");
                                    }
                                }
                                else if (o.HeroDef != null && o.HeroDef.Code == "42001c")
                                {
                                    AddStatus(o.Identity, Status.Tough, "강인함");
                                    W73ArchangelRetaliate = 1;
                                    W73ArchangelRetaliateIdentity = o.Identity;
                                    Say("공중 민첩성: 강인함 상태 카드를 얻고 이번 공격에 보복 1을 얻습니다.");
                                }
                                W73AfterEventPlayed(ev, null);
                                return true;
                            }
                        }
                    });
                }
            }

            // 42014 공중 개입 — 캐릭터가 공격 피해를 받으려 할 때, [[비행]] 캐릭터 소진 → 3 방지.
            // 코드42 검수 — "당신" 제한이 없는 난입이라 다른 플레이어 손패에서도 제시하고,
            // [[비행]] 캐릭터 소진을 먼저 확정한다(전에는 카드를 낸 뒤 소진을 취소하면 카드만 사라졌다).
            if (attacker != null && W73IsFriendlyCharacter(target))
            {
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated).ToList())
                {
                    PlayerState o = owner;
                    bool has;
                    using (As(o))
                        has = HandLikeCards().Any(c => c.Def.Code == "42014") &&
                              W73AerialCharacters().Any(c => !c.Exhausted);
                    if (!has) continue;
                    list.Add(new ReactionOffer
                    {
                        Name = "공중 개입",
                        Label = "피해 3 방지",
                        Detail = "공중 개입 (" + o.Label + " 손패)",
                        Code = "42014",
                        Title = "공중 개입",
                        MessageOf = () => HasPendingAttackBoostFor(attacker)
                            ? $"{Josa.Iga(target.Name)} 이 공격으로 받을 피해 중 최대 3점을 방지할까요? (부스트 공개 뒤 최종 피해에 적용 · [[비행]] 캐릭터 1명 소진)"
                            : $"{Josa.Iga(target.Name)} 받을 피해 {box[0]}점 중 최대 3점을 방지할까요? ([[비행]] 캐릭터 1명 소진)",
                        Available = () =>
                        {
                            if (GameEnded || (box[0] <= 0 && !HasPendingAttackBoostFor(attacker)) || attacker == null || target == null || !W73IsFriendlyCharacter(target)) return false;
                            using (As(o))
                                return HandLikeCards().Any(c => c.Def.Code == "42014") &&
                                       W73AerialCharacters().Any(c => !c.Exhausted);
                        },
                        Use = () =>
                        {
                            using (As(o))
                            {
                                Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "42014");
                                if (ev == null) return false;
                                Card aerial = W73ExhaustAerial("공중 개입");
                                if (aerial == null) return false;
                                if (!MtsPayAndDiscard(ev, "공중 개입"))
                                {
                                    aerial.Exhausted = false;   // 결제 취소 — 소진도 되돌린다
                                    return false;
                                }
                                // 구간41 E4 — 부스트 공개 전이면 방지 풀 3을 예약해
                                // 부스트까지 붙은 최종 공격 피해에서 막는다.
                                if (HasPendingAttackBoostFor(attacker))
                                {
                                    ReserveAerialInterventionForCurrentAttack(attacker, 3);
                                    Say("공중 개입: 이 공격의 피해 최대 3점을 방지합니다. (부스트 공개 뒤 적용)");
                                }
                                else
                                {
                                    int real = Math.Min(3, box[0]);
                                    box[0] -= real;
                                    Say($"공중 개입: 피해 {real}점 방지 (남은 {box[0]})");
                                }
                                W73AfterEventPlayed(ev, null);
                                return true;
                            }
                        }
                    });
                }
            }
            return list;
        }

        /// <summary>아군 캐릭터(아이덴티티·동료)인가.</summary>
        public bool W73IsFriendlyCharacter(Card c)
        {
            if (c == null) return false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                if (ReferenceEquals(p.Identity, c)) return true;
                if (c.Def != null && c.Def.Kind == CardType.Ally && p.Play.Contains(c)) return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 조우 카드 "공개될 때" 취소

        /// <summary>41007 · 42030 이 취소한 카드(그 카드의 "공개될 때"를 해결하지 않는다).</summary>
        public Card W73RevealedSuppressed { get; set; }
        /// <summary>하늘의 눈(42030) — 취소한 카드를 버린다. 텔레파시 암시(41007)는 카드를 남긴다.</summary>
        public bool W73SuppressDiscard { get; set; }

        /// <summary>
        /// 조우 카드가 공개될 때의 난입 — 41007 텔레파시 암시 / 42030 하늘의 눈.
        /// 하나라도 "공개될 때"를 취소했으면 true.
        /// </summary>
        public bool W73OfferRevealCancel(Card revealed)
        {
            if (revealed == null || revealed.Def == null || GameEnded) return false;
            if (revealed.Def.Kind == CardType.Obligation) return false;

            // 41007 텔레파시 암시 — 사이오닉 전환과 같은 팩. 히어로 난입(비용 2).
            if (Form == Form.Hero && IsPsylockeHero)
            {
                Card ev = HandLikeCards().FirstOrDefault(c => c.Def.Code == "41007");
                if (ev != null && CanAfford(ComputeCost(ev.Def)))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "텔레파시 암시",
                        Message = $"'{revealed.Name}'의 \"공개될 때\" 효과를 취소할까요?",
                        PreviewCode = "41007",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    p.Add("사용한다 — 효과 취소");
                    if (Choose(p) == 0)
                    {
                        if (!MtsPayAndDiscard(ev, "텔레파시 암시")) return false;
                        W73RevealedSuppressed = revealed;
                        Say($"텔레파시 암시: '{revealed.Name}'의 \"공개될 때\" 효과를 취소합니다.");
                        int katanas = W73KatanaCount;
                        for (int i = 0; i < katanas; i++)
                        {
                            Card t = PickEnemy("텔레파시 암시 — 피해 2", true, true, true);
                            if (t == null) break;
                            Say($"텔레파시 암시: {t.Name}에게 피해 2점");
                            DealDamage(t, 2, false, "텔레파시 암시", true);
                        }
                        int knives = W73KnifeCount;
                        for (int i = 0; i < knives; i++)
                        {
                            Card sch = PickSchemeForThreatRemoval(1, knives > 1 ? $"{i + 1}/{knives}" : null);
                            if (sch == null) break;
                            RemoveThreat(sch, 1, "텔레파시 암시");
                        }
                        W73AfterEventPlayed(ev, null);
                        Ui.Refresh();
                        return true;
                    }
                }
            }

            // 42030 하늘의 눈 — [[정예]]가 아닌 하수인이 공개될 때.
            if (revealed.Def.Kind == CardType.Minion && !HasTrait(revealed, "Elite"))
            {
                // 코드42 검수 — "당신이 공개할 때"라 공개한 플레이어(Active)의 것만 제시한다.
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(p => p != null && !p.Defeated && p == Active))
                {
                    using (As(owner))
                    {
                        if (Form != Form.Hero) continue;
                        Card up = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "42030" && !IsTextBlanked(c));
                        if (up == null) continue;
                        if (!W73AerialCharacters().Any(c => !c.Exhausted)) continue;
                        var p = new ChoicePrompt
                        {
                            Title = "하늘의 눈",
                            Message = $"{Josa.QIga(revealed.Name)} 공개됩니다. [[비행]] 캐릭터를 소진하고 이 카드를 버려 그 카드를 취소·버릴까요?",
                            PreviewCode = "42030",
                            Mode = ChoiceMode.Interrupt,
                            CancelLabel = "넘어간다"
                        };
                        p.Add("사용한다 — 취소하고 버린다");
                        if (Choose(p) != 0) continue;
                        Card aerial = W73ExhaustAerial("하늘의 눈");
                        if (aerial == null) continue;
                        DiscardFromPlay(up, "하늘의 눈");
                        W73RevealedSuppressed = revealed;
                        W73SuppressDiscard = true;
                        AfterPreparationTriggered(up, owner);   // 구간10 근사1
                        Ui.Refresh();
                        return true;
                    }
                }
            }
            return false;
        }

        // ══════════════════════════════════════════════ 간접 피해 · 부가 음모 격파 보상

        /// <summary>42026 통째로 속기 — [[투사]] 적의 공격은 간접 피해를 준다.</summary>
        public bool W73BruteAttackIndirect(Card attacker)
        {
            if (attacker == null || attacker.Def == null) return false;
            if (!HasTrait(attacker, "Brute")) return false;
            return SideSchemes.Any(s => s.Def != null && s.Def.Code == "42026" && !IsTextBlanked(s));
        }

        /// <summary>42026 통째로 속기 — 아군이 간접 피해를 받은 뒤 그 캐릭터를 소진.</summary>
        public void W73AfterIndirectDamage(Card character)
        {
            if (GameEnded || character == null) return;
            Card hook = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "42026" && !IsTextBlanked(s));
            if (hook == null) return;
            if (!character.Exhausted)
            {
                character.Exhausted = true;
                Say($"통째로 속기: {Josa.Eul(character.Name)} 소진시킵니다.");
                Ui.Refresh();
            }
        }

        /// <summary>41016 함정 설치 · 42017 의료 지원 — 격파 보상.</summary>
        public void W73PlayerSideSchemeReward(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            switch (scheme.Def.Code)
            {
                case "41016":
                {
                    int dmg = 5 * Math.Max(1, PlayerCount);
                    Card v = PickVillainForEffect("함정 설치 — 피해 " + dmg);
                    if (v != null)
                    {
                        Say($"함정 설치: 빌런에게 피해 {dmg}점");
                        DealDamage(v, dmg, false, "함정 설치", true);
                    }
                    break;
                }
                case "42017":
                {
                    ForEachPlayer(p =>
                    {
                        if (GameEnded) return;
                        int left = 5;
                        using (As(p))
                        {
                            while (left > 0 && !GameEnded)
                            {
                                var chars = new List<Card>();
                                if (Identity != null && Identity.Damage > 0) chars.Add(Identity);
                                chars.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && c.Damage > 0));
                                if (chars.Count == 0) break;
                                Card t = chars.Count == 1 ? chars[0] : PickCharacter("의료 지원 — 치료", chars);
                                if (t == null) break;
                                // 코드42 검수 — 총 5점 안에서 치료량을 고를 수 있다.
                                int maxN = Math.Min(left, t.Damage);
                                int n = maxN;
                                if (maxN > 1)
                                {
                                    var ap = new ChoicePrompt
                                    {
                                        Title = "의료 지원",
                                        Message = $"{t.Name}의 피해를 몇 점 치료할까요? (남은 총량 {left})",
                                        PreviewCode = "42017",
                                        CancelLabel = "그만둔다"
                                    };
                                    for (int k = 1; k <= maxN; k++) ap.Add(k + "점");
                                    int ai = Choose(ap);
                                    if (ai < 0 || ai >= ap.Options.Count) break;
                                    n = ai + 1;
                                }
                                Heal(t, n);
                                left -= n;
                            }
                            Say($"의료 지원: {Josa.Iga(p.Label)} 총 {5 - left}점의 피해를 치료했습니다.");
                        }
                    });
                    break;
                }
            }
        }

        /// <summary>
        /// `TotalPsiResources` — 조종하는 카드에 인쇄된 [mental] 자원 아이콘 수(사일록 네메시스).
        /// </summary>
        public int W73MentalIconCount
        {
            get
            {
                int n = 0;
                // 웨이브7 검수 — 조종하는 카드에는 아이덴티티·동료에 장착된 카드도 포함된다.
                var controlled = Play.ToList();
                if (Identity != null) controlled.AddRange(Identity.Attachments);
                foreach (Card ally in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally).ToList())
                    controlled.AddRange(ally.Attachments);
                foreach (Card c in controlled)
                {
                    if (c == null || c.Def == null) continue;
                    foreach (string r in c.Def.Res)
                        if (string.Equals(r, "mental", StringComparison.OrdinalIgnoreCase)) n++;
                }
                if (Identity != null && Identity.Def != null)
                {
                    foreach (string r in Identity.Def.Res)
                        if (string.Equals(r, "mental", StringComparison.OrdinalIgnoreCase)) n++;
                }
                return n;
            }
        }

        /// <summary>트레이트 이름으로 특성을 가졌는가(대소문자 무시) — 기존 HasTrait 를 그대로 쓴다.</summary>
        public bool W73Has(Card c, string trait) => HasTrait(c, trait);

        // ══════════════════════════════════════════════ 결과 피해 · 비용 · 팀업

        /// <summary>직전 동료 공격/저지의 대상 — 결과 피해 감소 판정(41012 캐틴 브리튼)에 쓴다.</summary>
        public Card W73ConseqTarget { get; set; }

        /// <summary>동료의 결과 피해 감소 — 41012 캐틴 브리튼 · 42020 캐논볼.</summary>
        public int W73AllyConseqReduction(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "41012" && !IsTextBlanked(ally))
            {
                Card t = W73ConseqTarget;
                if (t != null && t.Def != null)
                {
                    if (t.Def.Kind == CardType.Minion) return 1;
                    // 웨이브7 검수 — 격파한 부가 음모는 이미 목록에서 빠져 있으므로 종류로 판정한다.
                    if (t.Def.Kind == CardType.SideScheme || t.Def.Kind == CardType.PlayerSideScheme) return 1;
                }
            }
            if (ally.Def.Code == "42020" && !IsTextBlanked(ally)) return Math.Max(0, W73HandAerialCount);
            return 0;
        }

        /// <summary>42010 테크노 오가닉 날개(아크엔젤) — 다음 [[비행]] 이벤트 비용 -2.</summary>
        public int W73AerialEventDiscountFor(CardDef def)
        {
            if (W73AerialEventDiscount <= 0 || def == null) return 0;
            if (W73AerialEventDiscountStamp != W71PhaseStamp) return 0;   // 코드42 검수 — 단계가 지나면 할인 소멸
            if (W73AerialEventDiscountOwner != null && W73AerialEventDiscountOwner != Active) return 0;   // 구간41 E12
            if (def.Kind != CardType.Event) return 0;
            if ((def.Traits ?? "").IndexOf("Aerial", StringComparison.OrdinalIgnoreCase) < 0) return 0;
            return Math.Min(W73AerialEventDiscount, Math.Max(0, def.Cost));
        }

        /// <summary>비상하는 마음(41020·42021) 팀업 — 엔젤(엔젤 형태)과 사일록이 모두 플레이에 있어야 한다.</summary>
        public string W73SoaringHeartsBlock()
        {
            bool angel = false, psylocke = false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p == null || p.Defeated) continue;
                if (p.Form == Form.Hero && p.HeroDef != null && p.HeroDef.Code == "42001a") angel = true;
                if (p.Form == Form.Hero && p.HeroDef != null && p.HeroDef.Code == "41001a") psylocke = true;
                if (p.Play.Any(c => c.Def != null && (c.Def.Code == "41003" || c.Def.Code == "33019"))) angel = true;      // 엔젤(동료)
                if (p.Play.Any(c => c.Def != null && (c.Def.Code == "42002" || c.Def.Code == "35013"))) psylocke = true;   // 사일록(동료)
            }
            if (angel && psylocke) return null;
            if (!angel) return "비상하는 마음: 팀업 — 엔젤이 플레이에 있어야 합니다. (아크엔젤·일상 형태는 안 됩니다.)";
            return "비상하는 마음: 팀업 — 사일록이 플레이에 있어야 합니다.";
        }
    }
}
