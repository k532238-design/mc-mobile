using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 코드 55 — 트릭스터 테이크오버 카드별 효과 본체.
    /// 등록은 Cards/Handlers/Wave99Handlers.cs, 공용 상태·훅은 Wave99.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ────────────────────────────────────────── 빌런·메인 음모 공개

        /// <summary>인챈트리스 (II)/(III) 공개될 때 — 절망의 미래를 놓고 추가 위협.</summary>
        public void W99EnchantressRevealed(Card villain)
        {
            if (villain == null || IsTextBlanked(villain)) return;
            bool standardII = W99Code(villain, "55002") && !W99Expert;
            bool stageIII = W99Code(villain, "55003");
            if (!standardII && !stageIII) return;
            Card future = W99SetAsideFuture;
            if (future == null)
            {
                Say("인챈트리스: 따로 빼 둔 절망의 미래가 이미 플레이에 있습니다.");
                return;
            }
            W99SetAsideFuture = null;
            PutSideScheme(future, villain.Name, true);
            int extra = (stageIII ? 4 : 3) * PlayerCount;
            future.Threat += extra;
            Say($"인챈트리스: 절망의 미래에 위협 {extra}개를 추가로 놓습니다. (위협 {future.Threat})");
            Ui.Refresh();
        }

        /// <summary>마녀 군주 (2B) 공개될 때 — 왕관이 있으면 각 아이덴티티 기절, 없으면 찾아 공개.</summary>
        public void W99SovereignRevealed()
        {
            if (Villain != null && Villain.Attachments.Any(a => W99Code(a, "55016")))
            {
                Say("마녀 군주: 인챈트리스의 왕관이 플레이에 있어 각 아이덴티티를 기절시킵니다.");
                foreach (PlayerState p in LivingPlayersFromFirst())
                    AddStatus(p.Identity, Status.Stunned, "마녀 군주");
                return;
            }
            Card crown = W99FindEncounter(c => W99Code(c, "55016"));
            if (crown == null)
            {
                Say("마녀 군주: 조우 덱과 버린 카드 더미에서 인챈트리스의 왕관을 찾지 못했습니다.");
                return;
            }
            W99RevealFound(crown, "마녀 군주");
            Shuffle(EncounterDeck);
        }

        /// <summary>강렬한/완전한 집중 공개될 때 — 조우 덱·각 플레이어 덱 버리기(+어둠의 홀).</summary>
        public void W99FocusRevealed(Card focus)
        {
            if (focus == null || IsTextBlanked(focus)) return;
            if (W99Code(focus, "55034a") && W99Expert && Villain != null &&
                Villain.Attachments.Contains(focus) && W99LokiDamage == 0)
            {
                // 전문가 셋업 장착은 '공개될 때'가 아니다(셋업 지시로 장착).
                return;
            }
            int n = 2 * PlayerCount;
            // 덱 버리기 — 버리는 도중 조우 덱이 비면 재셔플 뒤 더 버리지 않는다
            // (TopEncounter 경유는 재셔플 후 계속 버렸다).
            DiscardTopEncounterCards(n, focus.Name);
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                using (As(p)) DiscardTopCards(5, focus.Name);
            }
            if (W99Code(focus, "55034b"))
            {
                Card scepter = W99FindEncounter(c => W99Code(c, "55036"));
                if (scepter != null)
                {
                    W99RevealFound(scepter, "완전한 집중");
                }
                else if (Villain != null && !Villain.Attachments.Any(a => W99Code(a, "55036")))
                {
                    Say("완전한 집중: 어둠의 홀이 플레이에 들어오지 않아 [[로키의 화신]] 빌런에게 강인함 상태 카드를 줍니다.");
                    AddStatus(Villain, Status.Tough, "완전한 집중");
                }
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 장착

        public bool W99Attach(Card attachment)
        {
            if (attachment == null || attachment.Def == null) return false;
            string code = attachment.Def.Code;
            if (code == "55012" || code == "55013" || code == "55014" || code == "55015" || code == "55035")
            {
                attachment.Zone = Zone.Play;
                attachment.Host = Identity;
                attachment.Owner = Active;
                Identity.Attachments.Add(attachment);
                Say($"{Josa.QIga(attachment.Name)} {Active.Label}의 아이덴티티에게 장착됩니다.");
                if (code == "55035" && !IsTextBlanked(attachment))
                {
                    Identity.Exhausted = true;
                    // 구간54 E7 — 장착 동안의 준비 금지는 Locked 쪽이다. CannotReady는
                    // 플레이어 단계 끝 자연 준비가 만료 처리로 지워 버린다.
                    Identity.CannotReadyLocked = true;
                    Say("사슬에 묶이다: 아이덴티티를 소진합니다. 장착된 동안 준비할 수 없습니다.");
                }
                Ui.Refresh();
                return true;
            }
            if (code == "55016" || code == "55034a" || code == "55034b" || code == "55036")
            {
                AttachToVillain(attachment);
                if (code == "55034a" || code == "55034b")
                {
                    if (Villain != null) Villain.MaxHp = W99AvatarMaxHp();
                    W99FocusRevealed(attachment);
                }
                return true;
            }
            if (code == "55062")
            {
                var allies = Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !MtsCannotHaveEncounterAttached(c)).ToList();
                if (allies.Count == 0)
                {
                    Say("삼각관계: 장착할 동료가 없어 쇄도를 얻습니다.");
                    ResetCard(attachment);
                    ToEncounterDiscard(attachment);
                    Surge("삼각관계");
                    return true;
                }
                Card ally = allies.Count == 1 ? allies[0]
                    : PickCharacter("삼각관계 — 장착할 동료", allies, true) ?? allies[0];
                attachment.Zone = Zone.Play;
                attachment.Host = ally;
                attachment.Owner = Active;
                ally.Attachments.Add(attachment);
                Say($"삼각관계가 '{ally.Name}'에게 장착됩니다.");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>장착물 버리기 공통 — 호스트에서 떼고 조우 버린 더미로.</summary>
        public void W99DiscardAttachment(Card c, string source)
        {
            if (c == null) return;
            Card chainHost = W99Code(c, "55035") ? c.Host : null;
            if (c.Host != null) c.Host.Attachments.Remove(c);
            // 구간54 E7 — 사슬이 빠지면 잠금을 다시 계산한다(다른 사슬·꽁꽁 묶인 유지).
            if (chainHost != null) SyncTiedUpLocks();
            c.Host = null;
            ResetCard(c);
            ToEncounterDiscard(c);
            Say($"{source}: {Josa.QEul(c.Name)} 버립니다.");
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 강제 행동·무아경

        /// <summary>무아경 공개될 때(뒤집힌 직후, Active = 그 플레이어).</summary>
        public void W99TranceRevealed(Card trance)
        {
            if (trance == null || IsTextBlanked(trance)) return;
            switch (trance.Def.Code)
            {
                case "55007b": // 시기의 무아경
                    if (!W99DiscardControlled("시기의 무아경"))
                    {
                        Say("시기의 무아경: 조종하는 카드가 없어 덱 맨 위 카드 8장을 버립니다.");
                        DiscardTopCards(8, "시기의 무아경");
                    }
                    break;
                case "55008b": // 탐욕의 무아경
                    if (!Identity.Confused && !Identity.PendingConfuse)
                    {
                        Say("탐욕의 무아경: 당신은 혼란합니다.");
                        AddStatus(Identity, Status.Confused, "탐욕의 무아경");
                    }
                    else
                    {
                        Say("탐욕의 무아경: 이미 혼란 상태라 피해 2점을 받습니다.");
                        DealDamage(Identity, 2, false, "탐욕의 무아경");
                    }
                    break;
                case "55009b": // 오만의 무아경
                    if (!Identity.Exhausted)
                    {
                        Identity.Exhausted = true;
                        Say("오만의 무아경: 아이덴티티를 소진합니다.");
                    }
                    else if (Hand.Count > 0)
                    {
                        Card drop = Hand[Rng.Next(Hand.Count)];
                        Say($"오만의 무아경: 아이덴티티가 이미 소진되어 손에서 무작위 {Josa.QEul(drop.Name)} 버립니다.");
                        DiscardFromHand(drop, "오만의 무아경");
                    }
                    break;
                case "55010b": // 나태의 무아경
                    if (!Identity.Stunned && !Identity.PendingStun)
                    {
                        Say("나태의 무아경: 당신은 기절합니다.");
                        AddStatus(Identity, Status.Stunned, "나태의 무아경");
                    }
                    else
                    {
                        Say("나태의 무아경: 이미 기절 상태라 메인 음모에 위협 2개를 놓습니다.");
                        PlaceThreat(MainScheme, 2, "나태의 무아경");
                    }
                    break;
                case "55011b": // 분노의 무아경
                    W99SearchTopEncounter(5, "분노의 무아경");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 조종하는 카드 1장 버리기 — 버렸으면 true.
        /// 구간53 A3 — "Discard a card you control"은 아이덴티티 자체를 뺀
        /// 조종하는 카드 전부다. 플레이 영역의 동료·업그레이드·서포트뿐 아니라
        /// 아이덴티티·동료에 장착된 카드(유혹의 부름 55012 등 [[매혹]] 장착물과
        /// 장착 업그레이드)도 후보에 넣는다. 영속 카드는 버릴 수 없어 제외한다
        /// (무아경 자체도 영속이라 후보가 되지 않는다).
        /// </summary>
        public bool W99DiscardControlled(string source)
        {
            var candidates = Play.Where(c => c.Def != null && c != Identity &&
                (c.Def.Kind == CardType.Ally || c.Def.Kind == CardType.Upgrade ||
                 c.Def.Kind == CardType.Support || c.Def.Kind == CardType.Attachment) &&
                !c.Def.Permanent).ToList();
            var hosts = new List<Card>();
            if (Identity != null) hosts.Add(Identity);
            hosts.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
            foreach (Card host in hosts)
                foreach (Card a in host.Attachments)
                    if (a.Def != null && !a.Def.Permanent && !candidates.Contains(a))
                        candidates.Add(a);
            if (candidates.Count == 0) return false;
            Card pick = candidates.Count == 1 ? candidates[0]
                : PickCharacter(source + " — 버릴 카드", candidates, true) ?? candidates[0];
            Say($"{source}: 조종하는 {Josa.QEul(pick.Name)} 버립니다.");
            DiscardFromPlay(pick, source);
            return true;
        }

        /// <summary>조우 덱 맨 위 N장에서 카드 1장을 찾아 공개(섞는다).</summary>
        public void W99SearchTopEncounter(int n, string source)
        {
            var top = EncounterDeck.Take(Math.Min(n, EncounterDeck.Count)).ToList();
            if (top.Count == 0)
            {
                Say($"{source}: 조우 덱에 카드가 없습니다.");
                return;
            }
            Card pick = top.Count == 1 ? top[0]
                : PickCharacter(source + $" — 맨 위 {top.Count}장에서 공개할 카드", top, true) ?? top[0];
            EncounterDeck.Remove(pick);
            Shuffle(EncounterDeck);
            W99RevealFound(pick, source);
        }

        /// <summary>강제 행동 수행(Active = 그 플레이어). 비용은 이 카드 소진.</summary>
        public void W99ForcedAction(Card c)
        {
            if (c == null || c.Exhausted || GameEnded || IsTextBlanked(c)) return;
            c.Exhausted = true;
            switch (c.Def.Code)
            {
                case "55007b": // 시기의 무아경
                    // 구간53 P4 — 뒷면 부스트 배분은 재섞기 규칙을 탄다. 조우 덱이
                    // 비어 있으면 TopEncounter가 버린 더미를 재섞어(가속 토큰 포함)
                    // 계속 배분하고, 덱·버린 더미가 모두 비면 부스트 없이 넘어간다.
                    // 없는 카드를 만들어 넣지 않는다(종전 유령 55026 생성 제거).
                    Card boost = Villain != null ? TakeBoostCard() : null;
                    if (boost != null)
                    {
                        Villain.FacedownBoosts.Add(boost);
                        Say("시기의 무아경 강제 행동: 인챈트리스에게 뒷면 부스트 카드 1장을 주고 아이덴티티를 준비합니다.");
                    }
                    else
                        Say("시기의 무아경 강제 행동: 조우 덱과 버린 더미가 모두 비어 뒷면 부스트 카드를 줄 수 없습니다. 아이덴티티를 준비합니다.");
                    TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    break;
                case "55008b": // 탐욕의 무아경
                    W99GreedForced();
                    break;
                case "55009b": // 오만의 무아경
                    Say("오만의 무아경 강제 행동: 메인 음모에 위협 1개를 놓고 부가 음모에서 위협 2개를 제거합니다.");
                    PlaceThreat(MainScheme, 1, "오만의 무아경");
                    // 구간54 E4 — 원문은 "부가 음모에서 위협 2개 제거"라 메인 음모는
                    // 후보가 아니다. 제거 차단 음모는 공용 후보 판정으로 제외한다.
                    var prideSchemes = ThreatRemovalCandidates(false)
                        .Where(s => SideSchemes.Contains(s)).ToList();
                    if (prideSchemes.Count > 0)
                    {
                        Card scheme = prideSchemes.Count == 1 ? prideSchemes[0]
                            : PickCharacter("오만의 무아경 — 위협 2개를 제거할 부가 음모", prideSchemes, true) ?? prideSchemes[0];
                        RemoveThreat(scheme, 2, "오만의 무아경");
                    }
                    break;
                case "55010b": // 나태의 무아경
                    Say("나태의 무아경 강제 행동: 인챈트리스의 피해 1점을 회복하고 카드 1장을 뽑은 뒤 1장을 버립니다.");
                    if (Villain != null) Heal(Villain, 1);
                    DrawToHand(1);
                    W93DiscardFromHand(1, "나태의 무아경");
                    break;
                case "55011b": // 분노의 무아경
                    Say("분노의 무아경 강제 행동: 간접 피해 1점을 받고 하수인 1명에게 피해 2점을 입힙니다.");
                    AssignDamage(1, "분노의 무아경");
                    if (!GameEnded && Minions.Count > 0)
                    {
                        Card minion = Minions.Count == 1 ? Minions[0]
                            : PickCharacter("분노의 무아경 — 피해 2점을 입힐 하수인", Minions.ToList(), true) ?? Minions[0];
                        DealDamage(minion, 2, false, "분노의 무아경");
                    }
                    break;
                case "55012": // 유혹의 부름
                    W99PlaceCharm(Active, 1, "유혹의 부름");
                    W99PlayFromHandDiscount1("유혹의 부름");
                    break;
                case "55013": // 유혹의 입맞춤
                    W99PlaceCharm(Active, 1, "유혹의 입맞춤");
                    DrawToHand(1);
                    W93DiscardFromHand(1, "유혹의 입맞춤");
                    break;
                case "55014": // 사랑의 묘약
                    W99PlaceCharm(Active, 1, "사랑의 묘약");
                    TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    Say("사랑의 묘약: 아이덴티티를 준비합니다.");
                    break;
            }
            Ui.Refresh();
        }

        private Card TakeBoostCard()
        {
            // TopEncounter가 빈 덱 재섞기+가속을 처리한다. 덱·버린 더미가 모두
            // 비면 null — 유령 카드를 만들지 않는다(구간53 P4).
            Card top = TopEncounter();
            if (top == null) return null;
            top.FaceDown = true;
            top.Zone = Zone.SetAside;
            return top;
        }

        /// <summary>탐욕의 무아경 — 뽑은 카드를 비용을 내고 플레이, 못 하면 피해 1.</summary>
        private void W99GreedForced()
        {
            Card drawn = DrawCard();
            if (drawn == null)
            {
                Say("탐욕의 무아경: 뽑을 카드가 없어 피해 1점을 받습니다.");
                DealDamage(Identity, 1, false, "탐욕의 무아경");
                return;
            }
            Say($"탐욕의 무아경: {Josa.QEul(drawn.Name)} 뽑았습니다. 비용을 내고 플레이해야 합니다.");
            // 구간53 P4 — 강제 행동이라 낼 수 있으면 거절할 수 없다. 예/아니오를
            // 묻지 않고 바로 플레이를 개시한다. 낼 수 없을 때(차단·비용 부족)만
            // 피해 1점이고, 결제 취소 등으로 플레이를 마치지 못한 경우도 피해
            // 1점이되 로그를 실제 사유대로 나눠 적는다.
            string block = PlayBlockReason(drawn);
            if (block == null && CanAfford(ComputeCost(drawn.Def), drawn))
            {
                PlayCard(drawn);
                if (!GameEnded && Hand.Contains(drawn))
                {
                    Say("탐욕의 무아경: 플레이를 마치지 못해 피해 1점을 받습니다.");
                    DealDamage(Identity, 1, false, "탐욕의 무아경");
                }
            }
            else
            {
                Say(block != null
                    ? $"탐욕의 무아경: 카드를 플레이할 수 없어 피해 1점을 받습니다. ({block})"
                    : "탐욕의 무아경: 비용을 낼 수 없어 카드를 플레이할 수 없으므로 피해 1점을 받습니다.");
                DealDamage(Identity, 1, false, "탐욕의 무아경");
            }
        }

        /// <summary>유혹의 부름 — 손에서 카드 1장을 비용 1 줄여 플레이.
        /// 구간54 P1 — 강제 행동의 필수 지시라, 할인 뒤 비용을 낼 수 있는 카드가
        /// 있으면 거절할 수 없다(탐욕의 무아경 구간53 P4와 같은 원칙).
        /// 낼 수 있는 카드가 없을 때만 아무 일 없이 넘어간다.</summary>
        private void W99PlayFromHandDiscount1(string source)
        {
            var playable = Hand.Where(c => PlayBlockReason(c) == null &&
                CanAfford(Math.Max(0, ComputeCost(c.Def) - 1), c)).ToList();
            if (playable.Count == 0)
            {
                Say($"{source}: 손에서 플레이할 수 있는 카드가 없습니다.");
                return;
            }
            Card pick = PickCharacter(source + " — 비용 1을 줄여 플레이할 카드", playable, true);
            if (pick == null) return;
            // 할인 1은 임시 보정으로 적용한다(헬리카리어 보정 재사용).
            int prev = HelicarrierBonus;
            HelicarrierBonus = prev + 1;
            // UX 2차 섹션 5 — 성사 시 기존 보너스(prev)도 이 카드에 소모됐으므로 되살리지 않는다.
            try { PlayCard(pick); }
            finally { HelicarrierBonus = Hand.Contains(pick) ? prev : 0; }
        }

        // ────────────────────────────────────────── 클릭 행동(장착·환경)

        /// <summary>ActivateCardCore 훅 — 장착/환경 클릭 행동. 처리했으면 true.</summary>
        public bool W99CardAction(Card c)
        {
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (W99IsTrance(c))
            {
                if (c.Host != Identity) { Say("무아경은 붙은 플레이어만 수행할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (c.Exhausted) { Say($"{Josa.Eun(c.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                W99ForcedAction(c);
                return true;
            }
            if (code == "55012" || code == "55013" || code == "55014")
            {
                if (c.Host != Identity) { Say($"{Josa.Eun(c.Name)} 붙은 플레이어만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (c.Exhausted) { Say($"{Josa.Eun(c.Name)} 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                var p = new ChoicePrompt
                {
                    Title = c.Name, Message = "수행할 행동을 고르세요.", PreviewCode = code,
                    CancelLabel = "취소", PlayerIndex = ActiveIndex,
                };
                p.Add("강제 행동 (이 카드 소진)");
                if (Form == Form.AlterEgo) p.Add("일상 행동: 이 카드 소진 → 버린다");
                int pick = Choose(p);
                if (pick == 0) W99ForcedAction(c);
                else if (pick == 1)
                {
                    c.Exhausted = true;
                    W99DiscardAttachment(c, c.Name + " (일상 행동)");
                }
                return true;
            }
            if (code == "55016")
            {
                if (Form != Form.Hero) { Say("인챈트리스의 왕관은 히어로 행동으로만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                foreach (PlayerState pl in LivingPlayersFromFirst())
                    if (pl.Identity.Exhausted)
                    {
                        Say($"인챈트리스의 왕관: {pl.Label}의 아이덴티티가 이미 소진되어 버릴 수 없습니다.");
                        Ui.Sound(SoundKind.Deny);
                        return true;
                    }
                if (!W99Ask("인챈트리스의 왕관",
                        "히어로 행동: 각 플레이어가 아이덴티티를 소진하고 피해 1점을 받아 이 카드를 버리겠습니까?",
                        code, "버린다")) return true;
                foreach (PlayerState pl in LivingPlayersFromFirst())
                {
                    pl.Identity.Exhausted = true;
                    DealDamage(pl.Identity, 1, false, "인챈트리스의 왕관");
                    if (GameEnded) return true;
                }
                W99DiscardAttachment(c, "인챈트리스의 왕관");
                return true;
            }
            if (code == "55035")
            {
                if (c.Host != Identity) { Say("사슬에 묶이다는 붙은 플레이어만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Form != Form.Hero) { Say("사슬에 묶이다는 히어로 행동으로만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (!W99SpendSameType2("사슬에 묶이다", code)) return true;
                W99DiscardAttachment(c, "사슬에 묶이다");
                W99PlaceShatter(1, "사슬에 묶이다");
                return true;
            }
            if (code == "55062")
            {
                if (Form != Form.AlterEgo) { Say("삼각관계는 일상 행동으로만 버릴 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Card ally = c.Host;
                if (ally == null || ally.Exhausted) { Say("삼각관계: 장착된 동료가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (!W93SpendMix("m", "삼각관계", code)) return true;
                ally.Exhausted = true;
                W99DiscardAttachment(c, "삼각관계");
                return true;
            }
            if (code == "55055")
            {
                if (c.Counters <= 0) { Say("통합 전선: 시너지 카운터가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
                Say("통합 전선 자원 능력은 결제 창에서 시너지 카운터를 자원으로 쓸 때 사용합니다. (결제 옵션 참조)");
                return true;
            }
            if (code == "55052" || code == "55053" || code == "55054")
            {
                Say($"{Josa.Eun(c.Name)} 해당 타이밍(공격/피해/저지)에 난입으로 제시됩니다. (시너지 카운터 {c.Counters}개)");
                return true;
            }
            if (code == "55034a" || code == "55034b")
            {
                // 구간54 A3 — 집중은 클릭 행동이 없는 영속 장착물이다. 무동작 대신 안내한다.
                Say($"{c.Name}: [[로키의 화신]] 빌런에게 붙어 있는 영속 장착물이라 클릭으로 쓸 행동이 없습니다.");
                return true;
            }
            if (code == "55036")
            {
                Say("어둠의 홀은 배반 카드를 해결한 뒤 히어로 반응으로 버릴 수 있습니다.");
                return true;
            }
            return false;
        }

        /// <summary>통합 전선 자원 옵션 — 결제 창에 [wild][wild] 선택지를 더한다.</summary>
        public void W99AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            Card env = W99SynergyEnv("55055");
            if (env == null || env.Counters <= 0 || IsTextBlanked(env)) return;
            opts.Add(new ResourceOption
            {
                Card = env, Type = "wild", Value = 2, Source = "w99unified",
                Label = "통합 전선 — 시너지 카운터 1개 제거 → [wild][wild]",
            });
        }

        public void W99ResourceUsed(Card card, string source)
        {
            if (source != "w99unified" || card == null) return;
            if (card.Counters > 0) card.Counters--;
            Say($"통합 전선: 시너지 카운터 1개를 제거해 [wild][wild] 자원을 생성합니다. (남은 {card.Counters}개)");
        }

        // ────────────────────────────────────────── 하수인 등장

        public void W99MinionRevealed(Card minion)
        {
            if (minion == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "55019": // 신드르
                    if (W99IsDefiant(Active))
                    {
                        Say("신드르: 아이덴티티가 [[저항]] 특성이라 당신을 상대로 활성화합니다.");
                        MinionActivation(minion);
                    }
                    else if (W99IsEnthralled(Active))
                    {
                        Say("신드르: 아이덴티티가 [[매료된]] 특성이라 강인함 상태 카드를 얻습니다.");
                        AddStatus(minion, Status.Tough, "신드르");
                    }
                    break;
                case "55020": // 울릭
                    if (W99Expert)
                    {
                        Say("울릭: 전문가 모드라 강인함을 얻습니다.");
                        AddStatus(minion, Status.Tough, "울릭");
                    }
                    break;
                case "55040": // 미노타우로스
                    int treacheries = EncounterDiscard.Count(c => c.Def != null && c.Def.Kind == CardType.Treachery);
                    if (treacheries >= 5)
                    {
                        Say($"미노타우로스: 조우 버린 카드 더미에 배반이 {treacheries}장 있어 당신을 상대로 활성화합니다.");
                        MinionActivation(minion);
                    }
                    break;
                case "55043": // 흐레스벨그
                    bool any = false;
                    for (int i = 0; i < 3; i++)
                        if (W99DiscardTopEncounterIsTreachery("흐레스벨그")) any = true;
                    if (any)
                    {
                        Say("흐레스벨그: 배반이 버려져 간접 피해 2점을 받습니다.");
                        AssignDamage(2, "흐레스벨그");
                    }
                    break;
                case "55059": // 즈작스
                    var gone = DiscardTopCards(4, "즈작스");
                    int energy = gone.Sum(c => c.Def.Res.Count(r => r == "energy"));
                    if (energy > 0)
                    {
                        Say($"즈작스: 버려진 인쇄 [energy] 자원 {energy}개만큼 간접 피해 {energy}점을 받습니다.");
                        AssignDamage(energy, "즈작스");
                    }
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 하수인 격파

        public void W99MinionDefeated(Card minion)
        {
            if (minion == null || minion.Def == null) return;
            PlayerState credit = CurrentDefeatCredit() ?? Active;
            switch (minion.Def.Code)
            {
                case "55020": // 울릭
                    if (!IsTextBlanked(minion) && Villain != null && !GameEnded)
                    {
                        Say("울릭: 인챈트리스가 울릭을 격파한 플레이어를 공격합니다. (공격력 +1)");
                        using (As(credit)) VillainAttacks("울릭", false, 1);
                    }
                    break;
                case "55037": // 드라우그르 친구
                    if (!IsTextBlanked(minion))
                    {
                        Card top = TopEncounter();
                        if (top != null && top.Def.Kind == CardType.Treachery)
                        {
                            EncounterDeck.Remove(top);
                            Say($"드라우그르 친구: 조우 덱 맨 위 '{top.Name}'(배반)을 버립니다.");
                            ToEncounterDiscard(top);
                            EncounterDiscard.Remove(minion);
                            W99GiveFacedown(minion, credit, "드라우그르 친구");
                        }
                        else if (top != null)
                        {
                            EncounterDeck.Remove(top);
                            Say($"드라우그르 친구: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.");
                            ToEncounterDiscard(top);
                        }
                    }
                    break;
                case "55038": W99PlaceShatter(3, "그렌델"); break;
                case "55039": W99PlaceShatter(2, "말레키스"); break;
                case "55040": W99PlaceShatter(2, "미노타우로스"); break;
                case "55041":
                    W99PlaceShatter(3, "맨고그");
                    W99PlaceSynergyChoice("맨고그");
                    break;
                case "55042":
                    W99PlaceShatter(3, "펜리르");
                    W99PlaceSynergy("55054", 1, "펜리르");
                    break;
                case "55043":
                    W99PlaceShatter(3, "흐레스벨그");
                    W99PlaceSynergy("55052", 1, "흐레스벨그");
                    break;
                case "55044":
                    W99PlaceShatter(3, "라우페이");
                    W99PlaceSynergy("55055", 1, "라우페이");
                    break;
                case "55056": W99LinkedAllyEnters("55063", credit); break;
                case "55057": W99LinkedAllyEnters("55064", credit); break;
                case "55058": W99LinkedAllyEnters("55065", credit); break;
                case "55059": W99LinkedAllyEnters("55066", credit); break;
            }
            Ui.Refresh();
        }

        /// <summary>연결 동료를 격파한 플레이어 조종 하에 플레이에 놓는다(동료 제한 제외).</summary>
        public void W99LinkedAllyEnters(string allyCode, PlayerState owner)
        {
            Card ally = W99LinkedAllies.FirstOrDefault(c => W99Code(c, allyCode));
            if (ally == null)
            {
                ally = NewCard(allyCode);
            }
            else W99LinkedAllies.Remove(ally);
            ally.Zone = Zone.Play;
            ally.Owner = owner;
            ally.Exhausted = false;
            ally.Damage = 0;
            ally.MaxHp = ally.Def.Hp;
            if (!owner.Play.Contains(ally)) owner.Play.Add(ally);
            Say($"최면이 풀렸습니다 — '{ally.Name}' 동료가 {owner.Label}의 조종 하에 플레이에 들어옵니다.");
            using (As(owner)) OnAllyEnter(ally);
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>즈작스 동료 등장 반응 — 덱 맨 위 5장에서 [energy] 자원 카드 찾기.</summary>
        public void W99ZzzaxAllyEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally)) return;
            if (!W99Ask("즈작스", "반응: 덱 맨 위 카드 5장에서 인쇄 [energy] 자원이 있는 카드를 찾아 손에 넣겠습니까?",
                    "55066", "찾는다")) return;
            // 정리1C 근사16 — 덱 확인은 있는 만큼만 본다(재섞어 마저 보지 않음).
            var top = TakeTopPlayerCards(5);
            var candidates = top.Where(c => c.Def.Res.Contains("energy")).ToList();
            if (candidates.Count == 0)
            {
                Say("즈작스: 맨 위 5장에 [energy] 자원 카드가 없습니다.");
                foreach (Card c in top) { c.Zone = Zone.Deck; Deck.Add(c); }
                Shuffle(Deck);
                return;
            }
            Card pick = candidates.Count == 1 ? candidates[0]
                : PickCharacter("즈작스 — 손에 넣을 카드", candidates, true) ?? candidates[0];
            foreach (Card c in top)
            {
                if (c == pick) continue;
                c.Zone = Zone.Deck;
                Deck.Add(c);
            }
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Shuffle(Deck);
            Say($"즈작스: {Josa.QEul(pick.Name)} 찾아 손에 넣습니다. (섞습니다)");
            Ui.Refresh();
        }

        /// <summary>동료 공격 보정 — 업소빙 맨(업그레이드/서포트 소진) · 휠윈드(각 음모 위협 -1) · 위압적인 힘.</summary>
        public int W99AllyAttackBonus(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return 0;
            int bonus = 0;
            if (W99Code(ally, "55063") && !IsTextBlanked(ally))
            {
                var supports = Play.Where(c => c.Def != null && !c.Exhausted &&
                    (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList();
                if (supports.Count > 0 && W99Ask("업소빙 맨",
                        "난입: 당신이 조종하는 업그레이드나 서포트 1장을 소진해 그 인쇄 비용만큼(최대 +3) 공격력을 얻겠습니까?",
                        "55063", "소진한다"))
                {
                    Card pick = supports.Count == 1 ? supports[0]
                        : PickCharacter("업소빙 맨 — 소진할 업그레이드/서포트", supports, true) ?? supports[0];
                    pick.Exhausted = true;
                    bonus += Math.Min(3, Math.Max(0, pick.Def.Cost));
                    Say($"업소빙 맨: {Josa.QEul(pick.Name)} 소진해 공격력 +{bonus}을 얻습니다.");
                }
            }
            if (W99Code(ally, "55065") && !IsTextBlanked(ally))
            {
                if (W99Ask("휠윈드", "난입: 플레이에 있는 각 음모에서 위협 1개를 제거하고, 제거한 위협 1개마다 공격력 +1을 얻겠습니까?",
                        "55065", "제거한다"))
                {
                    // 구간54 E11 — 위기 등으로 제거가 막히면 "제거한 위협"으로 세지 않는다.
                    int removed = 0;
                    if (Threat > 0)
                    {
                        int before = Threat;
                        RemoveThreat(MainScheme, 1, "휠윈드");
                        removed += Math.Max(0, Math.Min(1, before - Threat));
                    }
                    foreach (Card scheme in VisibleSideSchemes().Where(s => s.Threat > 0).ToList()) // 구간11 재검수 B: 각 음모(3B 중복 제외)
                    {
                        int before = scheme.Threat;
                        RemoveThreat(scheme, 1, "휠윈드");
                        removed += Math.Max(0, Math.Min(1, before - scheme.Threat));
                    }
                    bonus += removed;
                    Say($"휠윈드: 위협 {removed}개를 제거해 공격력 +{removed}을 얻습니다.");
                }
            }
            bonus += W99OfferDomineeringForce();
            return bonus;
        }

        /// <summary>동료 저지 보정 — 업소빙 맨 · 거세지는 저항.</summary>
        public int W99AllyThwartBonus(Card ally)
        {
            if (ally == null || ally.Def == null || GameEnded) return 0;
            int bonus = 0;
            if (W99Code(ally, "55063") && !IsTextBlanked(ally))
            {
                var supports = Play.Where(c => c.Def != null && !c.Exhausted &&
                    (c.Def.Kind == CardType.Upgrade || c.Def.Kind == CardType.Support)).ToList();
                if (supports.Count > 0 && W99Ask("업소빙 맨",
                        "난입: 당신이 조종하는 업그레이드나 서포트 1장을 소진해 그 인쇄 비용만큼(최대 +3) 저지력을 얻겠습니까?",
                        "55063", "소진한다"))
                {
                    Card pick = supports.Count == 1 ? supports[0]
                        : PickCharacter("업소빙 맨 — 소진할 업그레이드/서포트", supports, true) ?? supports[0];
                    pick.Exhausted = true;
                    bonus += Math.Min(3, Math.Max(0, pick.Def.Cost));
                    Say($"업소빙 맨: {Josa.QEul(pick.Name)} 소진해 저지력 +{bonus}을 얻습니다.");
                }
            }
            bonus += W99OfferMountingResistance();
            return bonus;
        }

        public bool W99AllyOverkill(Card ally) =>
            W99Code(ally, "55064") && !IsTextBlanked(ally);

        public bool W99AllyPiercing(Card ally) =>
            W99Code(ally, "55064") && !IsTextBlanked(ally);

        // ────────────────────────────────────────── 부가 음모 등장/격파

        public void W99SideSchemeRevealed(Card scheme)
        {
            if (scheme == null || IsTextBlanked(scheme)) return;
            switch (scheme.Def.Code)
            {
                case "55006": // 절망의 미래
                    foreach (PlayerState p in LivingPlayersFromFirst())
                        W99PlaceCharm(p, 1, "절망의 미래");
                    break;
                case "55021": // 끌림의 법칙
                    // 전수 검사 고장 — TopEncounter로 뽑으면 덱+버린 더미에 [[매료된]]
                    // 하수인이 없을 때 버린 더미 재셔플을 무한 반복했다. 공용
                    // DiscardEncounterUntil(지금 덱 한 바퀴만 뒤지고, 덱이 비면 효과
                    // 종료 후 재셔플+가속 토큰 1개)로 교체한다.
                    {
                        // 구간54 A7 — 원문은 "[[매료된]] 하수인이 버려질 때까지"라 찾은
                        // 하수인도 버려진 것으로 친다(버림 반응 경유). 덱이 비면 그 자리에서
                        // 멈추고 재섞기+가속 뒤 새 덱에서 이어 찾지 않는다(확정 판정).
                        Card found = DiscardEncounterUntil(
                            c => c.Def.Kind == CardType.Minion && HasTrait(c, "Enthralled"),
                            "끌림의 법칙", matchDiscarded: true, out bool diverted);
                        if (found != null && !diverted) W99RevealFound(found, "끌림의 법칙");
                        else if (!diverted) Say("끌림의 법칙: 조우 덱에서 [[매료된]] 하수인을 찾지 못했습니다.");
                    }
                    break;
                case "55045": // 정지의 기운: 맨 위 2장(전문가 3장) 버리고 배반이면 아이덴티티 소진
                    {
                        int n = W99Expert ? 3 : 2;
                        bool treachery = false;
                        for (int i = 0; i < n; i++)
                            if (W99DiscardTopEncounterIsTreachery("정지의 기운")) treachery = true;
                        if (treachery && Identity != null && !Identity.Exhausted)
                        {
                            Identity.Exhausted = true;
                            Say("정지의 기운: 배반이 버려져 아이덴티티를 소진합니다.");
                        }
                    }
                    break;
                case "55022": // 주문에 사로잡히다
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        if (GameEnded) break;
                        if (W99IsDefiant(p)) W99PlaceCharm(p, 1, "주문에 사로잡히다");
                        else if (W99IsEnthralled(p))
                        {
                            using (As(p)) W99DiscardControlled("주문에 사로잡히다");
                        }
                    }
                    break;
            }
            Ui.Refresh();
        }

        public void W99SideSchemeDefeated(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return;
            switch (scheme.Def.Code)
            {
                case "55046":
                    W99PlaceShatter(3, "세계들 사이의 문");
                    W99PlaceSynergyChoice("세계들 사이의 문");
                    break;
                case "55047": W99PlaceShatter(2, "원대한 목표"); break;
                case "55048":
                    W99PlaceShatter(3, "신 요툰헤임");
                    W99PlaceSynergy("55053", 1, "신 요툰헤임");
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 배반

        /// <summary>반항이면 하나 선택, 매료면 둘 다(순서 선택).</summary>
        private void W99DefiantOrEnthralled(string title, string code,
            string labelA, Action doA, string labelB, Action doB)
        {
            if (W99IsEnthralled(Active))
            {
                var p = new ChoicePrompt
                {
                    Title = title, Message = "[[매료된]] 상태라 둘 다 수행합니다. 먼저 수행할 것을 고르세요.",
                    PreviewCode = code, Cancelable = false, PlayerIndex = ActiveIndex,
                };
                p.Add(labelA);
                p.Add(labelB);
                if (Choose(p) == 0) { doA(); if (!GameEnded) doB(); }
                else { doB(); if (!GameEnded) doA(); }
            }
            else
            {
                var p = new ChoicePrompt
                {
                    Title = title, Message = "하나를 선택하세요.", PreviewCode = code,
                    Cancelable = false, PlayerIndex = ActiveIndex,
                };
                p.Add(labelA);
                p.Add(labelB);
                if (Choose(p) == 0) doA(); else doB();
            }
        }

        /// <summary>구간54 A2 — 탐색은 탐색자가 고른다. 덱+버린 더미 후보를 모두 보여 주고
        /// 고른 카드를 꺼낸다(후보 1장이면 묻지 않음, 강제 탐색이라 취소 없음).</summary>
        private Card W99SearchEncounterChoice(Func<Card, bool> pred, string title, bool discardOnly = false)
        {
            var cands = new List<Card>();
            if (!discardOnly)
                cands.AddRange(EncounterDeck.Where(c => c != null && c.Def != null && pred(c)));
            cands.AddRange(EncounterDiscard.Where(c => c != null && c.Def != null && pred(c)));
            if (cands.Count == 0) return null;
            Card pick = cands.Count == 1 ? cands[0] : PickSearchCandidate(title, cands);
            EncounterDeck.Remove(pick);
            EncounterDiscard.Remove(pick);
            return pick;
        }

        public void W99Treachery(Card treachery)
        {
            if (treachery == null || treachery.Def == null) return;
            switch (treachery.Def.Code)
            {
                case "55023":
                    W99DefiantOrEnthralled("\"내 명을 따르라\"", "55023",
                        "하수인 1명을 찾아 공개한다",
                        () =>
                        {
                            Card m = W99SearchEncounterChoice(c => c.Def.Kind == CardType.Minion,
                                "\"내 명을 따르라\" — 찾아 공개할 하수인");
                            if (m != null) W99RevealFound(m, "\"내 명을 따르라\"");
                            Shuffle(EncounterDeck);
                        },
                        "부가 음모 1장을 찾아 공개한다",
                        () =>
                        {
                            Card s = W99SearchEncounterChoice(c => c.Def.Kind == CardType.SideScheme,
                                "\"내 명을 따르라\" — 찾아 공개할 부가 음모");
                            if (s != null) W99RevealFound(s, "\"내 명을 따르라\"");
                            Shuffle(EncounterDeck);
                        });
                    break;
                case "55024":
                    W99DefiantOrEnthralled("마법 구속구", "55024",
                        "기절 + 매력 카운터 1개",
                        () =>
                        {
                            AddStatus(Identity, Status.Stunned, "마법 구속구");
                            W99PlaceCharm(Active, 1, "마법 구속구");
                        },
                        "혼란 + 매력 카운터 1개",
                        () =>
                        {
                            AddStatus(Identity, Status.Confused, "마법 구속구");
                            W99PlaceCharm(Active, 1, "마법 구속구");
                        });
                    break;
                case "55025":
                    W99DefiantOrEnthralled("주문 폭발", "55025",
                        "인챈트리스가 책략을 쓴다" + (W99Expert ? " (책략 +1)" : ""),
                        () => VillainScheming("주문 폭발", W99Expert ? 1 : 0),
                        "인챈트리스가 당신을 공격한다" + (W99Expert ? " (공격력 +1)" : ""),
                        () => VillainAttacks("주문 폭발", false, W99Expert ? 1 : 0));
                    break;
                case "55026":
                    int before = Identity.Damage;
                    AssignDamage(3, "주문 파편");
                    if (!GameEnded && Identity.Damage > before)
                        W99PlaceCharm(Active, 1, "주문 파편");
                    break;
                case "55049":
                    if (W99Expert)
                    {
                        Say("어둠의 마법: 전문가 모드라 선동 1로 메인 음모에 위협 1개를 놓습니다.");
                        PlaceThreat(MainScheme, 1, "어둠의 마법 (선동)");
                    }
                    Card minion = W99SearchEncounterChoice(c => c.Def.Kind == CardType.Minion,
                        "어둠의 마법 — 버린 더미에서 찾아 공개할 하수인", discardOnly: true);
                    if (minion != null)
                    {
                        W99RevealFound(minion, "어둠의 마법");
                    }
                    else
                    {
                        Say("어둠의 마법: 조우 버린 카드 더미에 하수인이 없어 메인 음모에 위협 3개를 놓습니다.");
                        PlaceThreat(MainScheme, 3, "어둠의 마법");
                    }
                    break;
                case "55050":
                    if (Villain != null && Villain.Counters > 0)
                    {
                        Villain.Counters--;
                        Say($"비열한 수법: [[로키의 화신]] 빌런에게서 분쇄 카운터 1개를 제거합니다. (남은 {Villain.Counters}개)");
                    }
                    DealDamage(Identity, W99Expert ? 3 : 2, false, "비열한 수법");
                    break;
                case "55051":
                    W99SwapAvatar("이야기와 거짓말");
                    if (Villain != null && (W99Code(Villain, "55031a") || W99Code(Villain, "55030a")))
                        VillainScheming("이야기와 거짓말", W99Expert ? 1 : 0);
                    else if (Villain != null)
                        VillainAttacks("이야기와 거짓말", false, W99Expert ? 1 : 0);
                    break;
            }
            Ui.Refresh();
        }

        // ────────────────────────────────────────── 부스트

        public void W99Boost(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return;
            switch (boost.Def.Code)
            {
                case "55012":
                case "55013":
                case "55014":
                    Say($"{boost.Name} ★부스트: 이 카드를 공개합니다.");
                    RevealDealtEncounterCard(boost, boost.Name + " ★부스트", Active);
                    break;
                case "55017":
                    W99BoostChoice(boost, "혼란", () => AddStatus(Identity, Status.Confused, "매료된 졸개 (부스트)"));
                    break;
                case "55018":
                    W99BoostChoice(boost, "아이덴티티 소진", () => { Identity.Exhausted = true; });
                    break;
                case "55021":
                case "55026":
                    W99PlaceCharm(Active, 1, boost.Name + " (부스트)");
                    break;
                case "55047":
                case "55050":
                    int chars = 1 + Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);
                    Say($"{boost.Name} ★부스트: 조종하는 캐릭터 {chars}명만큼 간접 피해 {chars}점을 받습니다.");
                    AssignDamage(chars, boost.Name + " (부스트)");
                    break;
                case "55049":
                    int chars2 = 1 + Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally);
                    Say($"어둠의 마법 ★부스트: 조종하는 캐릭터 {chars2}명만큼 메인 음모에 위협 {chars2}개를 놓습니다.");
                    PlaceThreat(MainScheme, chars2, "어둠의 마법 (부스트)");
                    break;
                case "55060":
                    // 초과 피해 이전은 부스트 아이콘 계산 단계에서 플래그로 처리한다.
                    Say("트릭스터 탱고 ★부스트: 이 활성화가 공격이라면 초과 피해 이전을 얻습니다.");
                    W99BoostOverkill = true;
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>트릭스터 탱고 부스트 — 이번 활성화 초과 피해 이전.</summary>
        public bool W99BoostOverkill;

        private void W99BoostChoice(Card boost, string otherLabel, Action other)
        {
            var p = new ChoicePrompt
            {
                Title = boost.Name + " (부스트)",
                Message = "하나를 선택하세요.",
                PreviewCode = boost.Def.Code, Cancelable = false, PlayerIndex = ActiveIndex,
            };
            p.Add("[[마법 부여]] 카드에 매력 카운터 1개");
            p.Add(otherLabel);
            if (Choose(p) == 0) W99PlaceCharm(Active, 1, boost.Name + " (부스트)");
            else other();
        }
        public bool W99IsActivatable(Card c) => c != null && c.Def != null &&
            (W99IsTrance(c) || new[] { "55012", "55013", "55014", "55015", "55016", "55034a", "55034b", "55035", "55062",
                "55052", "55053", "55054", "55055" }.Contains(c.Def.Code));

        /// <summary>꼭두각시 조종자(55061): 동료는 빌런의 공격을 방어할 수 없다.
        /// 삼각관계(55062): 장착된 동료는 빌런의 공격을 방어할 수 없다.</summary>
        public bool W99AllyCannotDefend(Card src, Card ally)
        {
            if (src == null || ally == null || src != Villain) return false;
            if (SideSchemes.Any(s => W99Code(s, "55061") && !IsTextBlanked(s))) return true;
            return ally.Attachments.Any(a => W99Code(a, "55062") && !IsTextBlanked(a));
        }

    }
}
