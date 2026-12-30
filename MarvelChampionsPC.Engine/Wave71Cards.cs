using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.0 (Wave 7-1) — 넥스트 에볼루션 카드별 효과(케이블 · 도미노 · 성향/기본 · 네메시스).
    /// 공용 상태·플레이어 부가 음모 규칙은 Wave71.cs, 등록은 Cards/Handlers/Wave71Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 이벤트

        /// <summary>40002 바디슬라이드 — 형태 전환. 다른 플레이어는 같은 형태로 전환할 수 있다.</summary>
        public void W71Bodyslide()
        {
            if (!ChangeFormByEffect()) return;
            Say($"바디슬라이드: {Josa.Iga(IdentityName)} 형태를 전환합니다.");
            if (PlayerCount > 1)
            {
                Form target = Form;
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == Active || p.Defeated || p.Identity == null) continue;
                    if (p.Form == target) continue;
                    string fromLabel = Active.Label;
                    using (As(p))
                    {
                        var ask = new ChoicePrompt
                        {
                            Title = "바디슬라이드",
                            Message = $"{Josa.Iga(fromLabel)} {(target == Form.Hero ? "히어로" : "일상")} 형태로 전환했습니다. 같은 형태로 전환할까요?",
                            PreviewCode = "40002",
                            CancelLabel = "넘어간다"
                        };
                        ask.Add("전환한다");
                        // 웨이브7 검수(40002) — "may change"라 묻지 않고 전환하면 안 된다.
                        if (Choose(ask) == 0 && ChangeFormByEffect()) Say($"{p.Label}: 형태를 전환합니다.");
                    }
                }
            }
            Ui.Refresh();
            W71SuperpowerFeedback();   // 구간38 E2 — 케이블 전용 카드 능력
        }

        /// <summary>40003 정신 스캔 — 위협 3 + 승리 영역의 부가 음모 수.</summary>
        public void W71MindScan()
        {
            int amount = 3 + W71VictorySideSchemeCount;
            Card scheme = PickSchemeForThreatRemoval(amount, true);   // 웨이브7 검수 — 저지라 순찰·제한 음모 제외
            if (scheme == null) return;
            Say($"정신 스캔: 위협 {amount} 제거 (승리 영역 부가 음모 {W71VictorySideSchemeCount})");
            RemoveThreat(scheme, amount, "정신 스캔", ThreatRemovalSource.HeroThwart);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 구간38 E2
        }

        /// <summary>40004 예지 — 조우 덱 맨 위 X장을 보고 1장을 버릴 수 있다.</summary>
        public void W71Precognition()
        {
            int x = W71VictorySideSchemeCount;
            if (x <= 0) { Say("예지: 승리 영역에 부가 음모가 없어 아무것도 보지 않습니다."); return; }
            var peek = new List<Card>();
            for (int i = 0; i < x; i++)
            {
                Card c = TopEncounterPeek();
                if (c == null) break;
                EncounterDeck.Remove(c);
                peek.Add(c);
            }
            if (peek.Count == 0) { Say("예지: 조우 덱이 비어 있습니다."); return; }
            Say($"예지: 조우 덱 맨 위 {peek.Count}장을 봅니다 — " + string.Join(", ", peek.Select(c => c.Name)));
            var p = new ChoicePrompt
            {
                Title = "예지",
                Message = "조우 덱 맨 위에서 버릴 카드 1장을 고르세요.",
                PreviewCode = "40004",
                CancelLabel = "버리지 않는다"
            };
            foreach (Card c in peek) p.Add(Josa.Eul(c.Name) + " 버린다", c);
            int pick = Choose(p);
            if (pick >= 0 && pick < p.Options.Count)
            {
                Card drop = p.Options[pick].Tag as Card;
                if (drop != null)
                {
                    peek.Remove(drop);
                    ToEncounterDiscard(drop);
                    Say($"예지: {Josa.QEul(drop.Name)} 버립니다.");
                }
            }
            // 웨이브7 검수(40004) — 나머지는 원하는 순서로 되돌린다(맨 위부터 고른다).
            var ordered = new List<Card>();
            while (peek.Count > 1)
            {
                var rp = new ChoicePrompt
                {
                    Title = "예지",
                    Message = "조우 덱 맨 위에 놓을 카드를 고르세요.",
                    PreviewCode = "40004",
                    CancelLabel = "지금 순서대로 둔다"
                };
                foreach (Card c in peek) rp.Add(Josa.Eul(c.Name) + " 맨 위에", c);
                int ri = Choose(rp);
                if (ri < 0 || ri >= rp.Options.Count) break;
                Card chosen = rp.Options[ri].Tag as Card;
                if (chosen == null) break;
                peek.Remove(chosen);
                ordered.Add(chosen);
            }
            ordered.AddRange(peek);
            for (int i = ordered.Count - 1; i >= 0; i--) EncounterDeck.Insert(0, ordered[i]);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 구간38 E2
        }

        /// <summary>40005 염동 폭발 — 피해 6 + 승리 영역의 부가 음모 수.</summary>
        public void W71TelekineticBlastEvent()
        {
            Card target = PickEnemy("염동 폭발 — 공격 대상");
            if (target == null) return;
            int amount = 6 + W71VictorySideSchemeCount;
            Say($"염동 폭발: 피해 {amount} (승리 영역 부가 음모 {W71VictorySideSchemeCount})");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "!" + amount);
            StrikeAndRetaliate(Identity, target, amount, "염동 폭발", true);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 구간38 E2
        }

        /// <summary>40040 제대로 된 운동 — 피해 4 + 버린 카드 자원 아이콘.</summary>
        public void W71AGoodWorkout()
        {
            Card target = PickEnemy("제대로 된 운동 — 공격 대상");
            if (target == null) return;
            int extra = 0;
            int icons;
            W71DiscardTopCounted("제대로 된 운동", out icons);
            extra = icons;
            int amount = 4 + extra;
            ShowAttack("제대로 된 운동", target, amount);
            StrikeAndRetaliate(Identity, target, amount, "제대로 된 운동", true);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40041 행운의 여신 — 버린 카드의 자원마다 효과.</summary>
        public void W71LuckBeALady()
        {
            int icons;
            Card top = W71DiscardTopCounted("행운의 여신", out icons);
            if (top == null) return;
            // 도미노의 [wild] 2배를 반영해 원래 자원을 하나씩 푼다.
            var seq = new List<string>();
            // 웨이브7 검수(40041) — 아마겟돈의 기억으로 본문이 무효면 와일드 2배도 없다.
            // 도미노 2배 확정 판정 — 본인 덱(Active)에서 버릴 때만 적용.
            bool domino = W71DominoWildDoublingActiveFor(Active);
            foreach (string r in top.Def.Res)
            {
                if (string.IsNullOrEmpty(r)) continue;
                seq.Add(r);
                if (domino && string.Equals(r, "wild", StringComparison.OrdinalIgnoreCase)) seq.Add(r);
            }
            foreach (string res in seq)
            {
                if (GameEnded) break;
                string pick = res;
                if (string.Equals(res, "wild", StringComparison.OrdinalIgnoreCase))
                {
                    var pw = new ChoicePrompt
                    {
                        Title = "행운의 여신",
                        Message = "만능 자원입니다. 효과를 고르세요."
                            + (domino ? " (도미노 능력으로 [wild]를 2개로 세므로, 이 선택이 한 번 더 나옵니다.)" : ""),
                        PreviewCode = "40041",
                        Cancelable = false, CancelLabel = null   // 2026-12-24 — 효과 중 하나를 반드시 고른다
                    };
                    pw.Add("캐릭터 하나의 피해 2점 치료");
                    pw.Add("음모 하나에서 위협 2 제거");
                    pw.Add("적 하나에게 피해 3점");
                    int pi = Choose(pw);
                    pick = pi == 1 ? "mental" : pi == 2 ? "physical" : "energy";
                }
                if (pick == "energy")
                {
                    // 구간37 P2 — "a character"는 적 캐릭터(빌런·하수인)도 포함한다.
                    var chars = new List<Card>();
                    foreach (PlayerState p in PlayersInPlayerOrder())
                        if (!p.Defeated && p.Identity != null) chars.Add(p.Identity);
                    chars.AddRange(AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                    if (Villain != null) chars.Add(Villain);
                    chars.AddRange(Minions);
                    if (chars.Count == 0) { Say("행운의 여신: 치료할 캐릭터가 없습니다."); continue; }
                    Card t = chars.Count == 1 ? chars[0] : PickCharacter("행운의 여신 — 치료", chars, true);
                    if (t != null) { Heal(t, 2); Say($"행운의 여신: {t.Name}의 피해 2점 치료"); }
                }
                else if (pick == "mental")
                {
                    Card sch = PickSchemeForThreatRemoval(2, "", true);   // 2026-12-24 — 고른 효과의 대상은 반드시 고른다
                    if (sch != null) RemoveThreat(sch, 2, "행운의 여신");
                }
                else
                {
                    Card enemy = PickEnemy("행운의 여신 — 피해 3", true, true, true, null, true);
                    if (enemy != null)
                    {
                        Ui.Animate(AnimKind.HeroStrike, enemy.Uid, "3");
                        DealDamage(enemy, 3, false, "행운의 여신");
                    }
                }
            }
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40042 적시적소 — 위협 3 + 버린 카드 자원 아이콘.</summary>
        public void W71RightPlaceRightTime()
        {
            int icons;
            Card top = W71DiscardTopCounted("적시적소", out icons);
            int amount = 3 + icons;
            Card scheme = PickSchemeForThreatRemoval(amount, true);   // 웨이브7 검수 — 저지라 순찰·제한 음모 제외
            if (scheme == null) return;
            Say($"적시적소: 위협 {amount} 제거 (버린 카드 아이콘 {icons})");
            RemoveThreat(scheme, amount, "적시적소", ThreatRemovalSource.HeroThwart);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40017 임무 계획 — 이번 단계, 당신이 조종하는 동료만 필수 피해 면제.</summary>
        public void W71MissionPlanning()
        {
            // 웨이브7 검수(40017) — 전역 플래그라 다른 플레이어 동료까지 면제되던 것을 플레이어별로.
            W71NoConsequentialPlayers.Add(Active);
            Say("임무 계획: 단계가 끝날 때까지 당신이 조종하는 동료는 필수 피해를 받지 않습니다.");
            Ui.Refresh();
        }

        public readonly HashSet<PlayerState> W71NoConsequentialPlayers = new HashSet<PlayerState>();

        /// <summary>40026 프레너미즈 — 케이블·데드풀 각각 피해 1, 서로 다른 음모에서 위협 3씩.</summary>
        public void W71Frenemies()
        {
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated || p.Identity == null) continue;
                bool cable = W71IsCablePlayer(p);
                bool dp = p.HeroDef != null && p.HeroDef.Code == "44001a";
                if (!cable && !dp) continue;
                using (As(p)) HitIdentity(1, "프레너미");
            }
            // 케이블·데드풀 동료도 이름으로 찾아 피해 1씩(원문은 캐릭터). 다른 플레이어 동료 포함.
            foreach (Card c in AllPlay.ToList())
            {
                if (GameEnded) break;
                if (c.Def == null || c.Def.Kind != CardType.Ally) continue;
                bool named = (c.Def.Ko == "케이블") || (c.Def.Ko == "데드풀");
                if (!named) continue;
                DealDamage(c, 1, false, "프레너미", true);
            }
            var used = new List<Card>();
            for (int k = 0; k < 2; k++)
            {
                var cands = new List<Card>();
                // 웨이브7 검수(40026) — 저지라 순찰·위기·제거 제한 음모는 후보에서 뺀다.
                bool patrol = PatrolBlocksMainAgainstActive() &&
                    !W6IgnoresPatrol && !Wave4IgnoresPatrol && !W73IgnorePatrolThisThwart;
                if (MainScheme != null && Threat > 0 && !used.Contains(MainScheme) && !patrol &&
                    !CrisisInPlay && W71ThreatRemovalBlock(MainScheme) == null) cands.Add(MainScheme);
                cands.AddRange(VisibleSideSchemes().Where(s => s.Threat > 0 && !used.Contains(s) &&
                    W71ThreatRemovalBlock(s) == null));
                if (cands.Count == 0) break;
                Card sch = PickSchemeList("프레너미 — 위협 3", cands);
                if (sch == null) break;
                used.Add(sch);
                RemoveThreat(sch, 3, "프레너미", ThreatRemovalSource.HeroThwart);
            }
            Ui.Refresh();
        }

        /// <summary>40052 균형 맞추기 — 각 부가 음모에서 위협 1[per_hero], 격파 수만큼 빌런 피해.</summary>
        public void W71EvenTheOdds()
        {
            int per = Math.Max(1, PlayerCount);
            int defeated = 0;
            foreach (Card s in VisibleSideSchemes()) // 구간11 재검수 B: 각 부가 음모(3B 제외)
            {
                if (GameEnded) break;
                if (s == null || s.Threat <= 0) continue;
                bool was = SideSchemes.Contains(s);
                RemoveThreat(s, per, "균형 맞추기", ThreatRemovalSource.HeroThwart);
                if (was && !SideSchemes.Contains(s)) defeated++;
            }
            if (defeated > 0 && Villain != null && !GameEnded)
            {
                Say($"균형 맞추기: 격파한 부가 음모 {defeated}장 → 빌런에게 피해 {defeated}");
                DealDamage(Villain, defeated, false, "균형 맞추기");
            }
            Ui.Refresh();
        }

        /// <summary>40053 합동 수사 — 부가 음모 하나에서 위협 3[per_hero].</summary>
        public void W71TeamInvestigation()
        {
            int amount = 3 * Math.Max(1, PlayerCount);
            var cands = VisibleSideSchemes().Where(s => s.Threat > 0 && W71ThreatRemovalBlock(s) == null).ToList();
            if (cands.Count == 0) { Say("합동 수사: 위협을 제거할 부가 음모가 없습니다."); return; }
            Card sch = PickSchemeList("합동 수사", cands);
            if (sch == null) return;
            // 웨이브7 검수(40053) — 히어로 행동이지만 (저지) 분류가 아니라 순찰·감시 저지 반응을 타지 않는다.
            RemoveThreat(sch, amount, "합동 수사");
            Ui.Refresh();
        }

        /// <summary>40058 패거리 — [[패거리]] 캐릭터를 치료하고 준비.</summary>
        public void W71ThePosse()
        {
            int n = 0;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    var posse = new List<Card>();
                    if (p.Identity != null && HasTrait(p.Identity, "Posse")) posse.Add(p.Identity);
                    posse.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "Posse")));
                    foreach (Card c in posse)
                    {
                        Heal(c, 1);
                        TryReady(c, "패거리", p);
                        n++;
                    }
                }
            }
            Say($"패거리: [[패거리]] 캐릭터 {n}명의 피해 1점을 치료하고 준비시킵니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 업그레이드 · 서포트 발동

        /// <summary>40008 프로페서 — 소진 → 1장 드로우 또는 플레이어 부가 음모 탐색.</summary>
        public void W71ProfessorAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("프로페서는 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("프로페서는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "프로페서", PreviewCode = "40008", CancelLabel = "취소" };
            p.Add("카드 1장을 뽑는다");
            p.Add("플레이어 부가 음모를 찾는다");
            int i = Choose(p);
            if (i < 0) return;
            card.Exhausted = true;
            if (i == 0) { DrawToHand(1); Say("프로페서: 카드 1장을 뽑습니다."); }
            else
            {
                Card found = W71SearchFind("프로페서", c => c.Def.Kind == CardType.PlayerSideScheme, true);
                if (found != null)
                {
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Say($"프로페서: {Josa.QEul(found.Name)} 손에 넣습니다.");
                }
                Shuffle(Deck);
            }
            Ui.Refresh();
            W71SuperpowerFeedback();   // v3.16 초능력 반동(40069)
        }

        /// <summary>40011 플라스마 라이플 — 승리 영역 부가 음모 수만큼 피해(최대 4), 원거리.</summary>
        public void W71PlasmaRifleAction(Card card)
        {
            if (Form != Form.Hero) { Say("플라스마 라이플은 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("플라스마 라이플은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            int n = Math.Min(4, W71VictorySideSchemeCount);
            // 웨이브7 검수(40011) — 승리 영역이 비어도 능력 개시는 허용한다(명사수 등으로 오를 수 있다).
            var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (energy.Count == 0) { Say("플라스마 라이플: [energy] 자원이 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            Card target = PickEnemy("플라스마 라이플 — 공격 대상");
            if (target == null) return;
            var req = new PaymentRequest
            {
                Title = "플라스마 라이플",
                CardKo = "플라스마 라이플",
                Card = card.Def,
                Cost = 1,
                RequireEnergy = true,
                EnergyNeeded = 1
            };
            req.Options.AddRange(energy);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 1);
            card.Exhausted = true;
            Say($"플라스마 라이플: 피해 {n} (원거리)");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, n.ToString());
            // 웨이브7 검수 — 원거리를 전달해야 보복을 받지 않고 명사수(40064)가 중앙 경로에서 묻는다.
            StrikeAndRetaliate(Identity, target, n, "플라스마 라이플", true, false, false, true);
            Ui.Refresh();
            W71SuperpowerFeedback();   // v3.16 초능력 반동(40069)
        }

        /// <summary>40046 도미노의 권총 — 버린 카드 자원 아이콘만큼 피해, 원거리.</summary>
        public void W71DominoPistolAction(Card card)
        {
            if (Form != Form.Hero) { Say("도미노의 권총은 히어로 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("도미노의 권총은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Card target = PickEnemy("도미노의 권총 — 공격 대상");
            if (target == null) return;
            int icons;
            W71DiscardTopCounted("도미노의 권총", out icons);
            card.Exhausted = true;
            Say($"도미노의 권총: 피해 {icons} (원거리)");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, icons.ToString());
            // 웨이브7 검수(40046) — 아이콘이 0이어도 공격은 해결된다(보복·명사수 판정 포함).
            StrikeAndRetaliate(Identity, target, icons, "도미노의 권총", true, false, false, true);
            Ui.Refresh();
            W71SuperpowerFeedback();   // v3.16 초능력 반동(40069)
        }

        /// <summary>40021 E.V.A. — 위협 1 / 피해 1 / 팬토멕스 치료 1.</summary>
        public void W71EvaAction(Card card)
        {
            if (card.Exhausted) { Say("E.V.A.는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            var p = new ChoicePrompt { Title = "E.V.A.", PreviewCode = "40021", CancelLabel = "취소" };
            p.Add("음모 하나에서 위협 1 제거");
            p.Add("적 하나에게 피해 1");
            p.Add("팬토멕스의 피해 1 치료");
            int i = Choose(p);
            if (i < 0) return;
            // 웨이브7 검수(40021) — 대상을 먼저 골라, 취소·대상 없음으로 소진이 낭비되지 않게 한다.
            if (i == 0)
            {
                Card sch = PickSchemeForThreatRemoval(1);
                if (sch == null) return;
                card.Exhausted = true;
                RemoveThreat(sch, 1, "E.V.A.");
            }
            else if (i == 1)
            {
                Card enemy = PickEnemy("E.V.A. — 피해 1", true, true, true);
                if (enemy == null) return;
                card.Exhausted = true;
                Ui.Animate(AnimKind.HeroStrike, enemy.Uid, "1");
                DealDamage(enemy, 1, false, "E.V.A.");
            }
            else
            {
                Card fantomex = AllPlay.FirstOrDefault(c => c.Def != null && c.Def.Code == "40015");
                if (fantomex == null) { Say("E.V.A.: 팬토멕스가 플레이에 없습니다."); Ui.Sound(SoundKind.Bad); return; }
                card.Exhausted = true;
                Heal(fantomex, 1);
                Say("E.V.A.: 팬토멕스의 피해 1점을 치료합니다.");
            }
            Ui.Refresh();
            // 웨이브7 검수 — E.V.A.는 아이덴티티 전용 카드가 아니라 초능력 반동(40069)을 격발하지 않는다.
        }

        /// <summary>40038 다이아몬드백 — 소진 + 피해 1 + 덱 맨 위 → 각 적에게 아이콘만큼 피해.</summary>
        public void W71DiamondbackAction(Card ally)
        {
            if (ally.Exhausted) { Say("다이아몬드백은 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            ally.Exhausted = true;
            DealDamage(ally, 1, false, "다이아몬드백", true);
            int icons;
            W71DiscardTopCounted("다이아몬드백", out icons);
            Say($"다이아몬드백: 자원 아이콘 {icons} → 각각의 적에게 피해 {icons}");
            var enemies = new List<Card>();
            if (Villain != null) enemies.Add(Villain);
            enemies.AddRange(Minions);
            foreach (Card e in enemies) if (!GameEnded) DealDamage(e, icons, false, "다이아몬드백");
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40044 핍 더 퍼그 — 버린 더미에서 도미노/[[패거리]] 카드 1장을 덱 위로.</summary>
        public void W71PipThePugAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("핍 더 퍼그는 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("핍 더 퍼그는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            var cands = Discard.Where(c => c.Def != null &&
                ((c.Def.Set == "domino" && c.Def.Kind != CardType.Obligation) || HasTrait(c, "Posse"))).ToList();
            if (cands.Count == 0) { Say("핍 더 퍼그: 버린 더미에 도미노·[[패거리]] 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("핍 더 퍼그 — 덱 맨 위에 놓을 카드", cands);
            if (pick == null) return;
            card.Exhausted = true;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Insert(0, pick);
            Say($"핍 더 퍼그: {Josa.QEul(pick.Name)} 덱 맨 위에 놓습니다.");
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40045 페인티드 레이디 — 아래에 뒷면으로 놓인 카드 1장을 손으로.</summary>
        public void W71PaintedLadyAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("페인티드 레이디는 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Exhausted) { Say("페인티드 레이디는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (card.Attachments.Count == 0) { Say("페인티드 레이디: 아래에 놓인 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            Card pick = card.Attachments.Count == 1 ? card.Attachments[0]
                : PickCharacter("페인티드 레이디 — 손에 넣을 카드", card.Attachments.ToList());
            if (pick == null) return;
            card.Exhausted = true;
            card.Attachments.Remove(pick);
            pick.Host = null;
            ResetCard(pick);
            pick.Zone = Zone.Hand;
            EnterHand(Active, pick);
            Say($"페인티드 레이디: {Josa.QEul(pick.Name)} 손에 넣습니다.");
            Ui.Refresh();
            W71SuperpowerFeedback();   // 웨이브7 검수 — 도미노 전용 카드 능력
        }

        /// <summary>40056 아틀라스 베어 — 덱 맨 위를 보고 이벤트면 피해 1로 손에.</summary>
        public void W71AtlasBearAction(Card ally)
        {
            if (ally.Exhausted) { Say("아틀라스 베어는 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            // 웨이브7 검수(40056) — 원문은 "a player deck"이라 아무 플레이어 덱이나 볼 수 있다.
            PlayerState owner = Active;
            var living = LivingPlayersFromFirst();
            if (living.Count > 1)
            {
                var dp = new ChoicePrompt
                {
                    Title = "아틀라스 베어",
                    Message = "맨 위 카드를 볼 플레이어 덱을 고르세요.",
                    PreviewCode = "40056",
                    CancelLabel = "취소"
                };
                foreach (PlayerState q in living) dp.Add(q.Label + "의 덱", q);
                int di = Choose(dp);
                if (di < 0 || di >= dp.Options.Count) return;
                owner = dp.Options[di].Tag as PlayerState ?? Active;
            }
            using (As(owner))
            {
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return;
                Card top = Deck[0];
                Deck.RemoveAt(0);
                ally.Exhausted = true;
                Say($"아틀라스 베어: {owner.Label}의 덱 맨 위 {Josa.QEul(top.Name)} 봅니다.");
                if (top.Def.Kind == CardType.Event)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "아틀라스 베어",
                        Message = $"{Josa.QEun(top.Name)} 이벤트입니다. 아틀라스 베어에게 피해 1점을 주고 손에 넣을까요?",
                        PreviewCode = "40056",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("피해 1을 주고 손에 넣는다");
                    if (Choose(p) == 0)
                    {
                        top.Zone = Zone.Hand;
                        EnterHand(Active, top);
                        DealDamage(ally, 1, false, "아틀라스 베어", true);
                        Say($"아틀라스 베어: {Josa.QEul(top.Name)} 손에 넣습니다.");
                        Ui.Refresh();
                        return;
                    }
                }
                top.Zone = Zone.Deck;
                Deck.Insert(0, top);
            }
            Ui.Refresh();
        }

        /// <summary>40007 그레이몰킨 — 자원 선택지(소진 → [energy]).</summary>
        public bool W71GraymalkinResource(Card card, Card playing, List<ResourceOption> opts)
        {
            if (card == null || card.Exhausted) return false;
            opts.Add(new ResourceOption
            {
                Id = "graymalkin-" + card.Uid,
                Label = "그레이몰킨을 소진 → [energy]",
                Type = "energy",
                Value = 1,
                Card = card,
                Source = "w71gray"   // 웨이브7 검수(40007) — "play" 분기가 없어 소진되지 않던 것
            });
            return true;
        }

        // ══════════════════════════════════════════════ 반응 · 난입 (필드)

        /// <summary>40009 아스카니의 아들 — 방어한 뒤 자원을 써 위협 제거.</summary>
        public void W71OfferAskaniSon(Card attacker, string source)
        {
            if (GameEnded) return;
            if (Form != Form.Hero) return;   // 웨이브7 검수(40009) — 히어로 반응
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40009" && !c.Exhausted && !IsTextBlanked(c));
            if (card == null) return;
            var energy = BuildPaymentOptions(null).Where(o => o.Type == "energy" || o.Type == "wild").ToList();
            if (energy.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "아스카니의 아들",
                Message = $"{Josa.Eul(source)} 방어했습니다. 아스카니의 아들을 소진하고 [energy] 자원 1개를 소비해 위협을 제거할까요?",
                PreviewCode = "40009",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add($"사용한다 — 위협 {HeroThw} 제거");
            if (Choose(p) != 0) return;
            // 웨이브7 검수(40009) — 음모를 먼저 골라, 막힌 음모뿐일 때 비용이 낭비되지 않게 한다.
            bool confused = Identity != null && Identity.Confused;
            Card sch = confused ? null : PickSchemeForThreatRemoval(HeroThw, true);
            if (!confused && sch == null) return;
            var req = new PaymentRequest
            {
                Title = "아스카니의 아들",
                CardKo = "아스카니의 아들",
                Card = card.Def,
                Cost = 1,
                RequireEnergy = true,
                EnergyNeeded = 1
            };
            req.Options.AddRange(energy);
            PaymentResult pay = Pay(req);
            if (pay == null || pay.Cancelled) return;
            ApplyPayment(pay, 1);
            card.Exhausted = true;
            if (confused)
            {
                // 웨이브7 검수(40009) — 혼란 상태의 저지는 혼란을 버리는 것으로 대체된다.
                Identity.Status &= ~Status.Confused;
                Say("아스카니의 아들: 혼란 상태라 위협 제거 대신 혼란을 버립니다.");
            }
            else if (sch != null) RemoveThreat(sch, HeroThw, "아스카니의 아들", ThreatRemovalSource.HeroThwart);
            Ui.Refresh();
            W71SuperpowerFeedback();   // 구간38 E2
        }

        /// <summary>40012 염동 역장 / 40034 (네메시스) — 아군 피해 방지. 방지했으면 true.</summary>
        public bool W71TryPreventFriendlyDamage(Card target, ref int amount)
        {
            if (GameEnded || target == null || amount <= 0) return false;
            // 웨이브7 검수 — 강인함 상태 카드가 먼저 피해를 막는다(역장을 묻거나 발동시키지 않는다).
            if (target.Tough) return false;
            // 40034 — 스트라이프/빌런에게 장착되는 강제 난입이라 아군 판정보다 먼저 본다.
            Card ff = target.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40034" && !IsTextBlanked(a));
            if (ff != null)
            {
                Say($"염동 역장: {Josa.Iga(target.Name)} 받을 피해 {amount}점을 방지합니다.");
                // 웨이브7 검수(40034) — 누적 카운터가 아니라 한 번에 2점 이상 방지했을 때 버린다.
                if (amount >= 2)
                {
                    target.Attachments.Remove(ff);
                    ff.Host = null;
                    ToEncounterDiscard(ff);
                    Say("염동 역장: 2점 이상 방지해 카드를 버립니다.");
                }
                amount = 0;
                return true;
            }
            // 아군 캐릭터인가
            bool friendly = false;
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                if (ReferenceEquals(p.Identity, target)) { friendly = true; break; }
                if (p.Play.Contains(target) && target.Def != null && target.Def.Kind == CardType.Ally) { friendly = true; break; }
            }
            if (!friendly) return false;
            // 40012 — 조종자가 버려서 모두 방지.
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                if (p.Defeated) continue;
                using (As(p))
                {
                    if (p.Form != Form.Hero) continue;
                    Card shield = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40012" && !IsTextBlanked(c));
                    if (shield == null) continue;
                    var pr = new ChoicePrompt
                    {
                        Title = "염동 역장",
                        Message = $"{Josa.Iga(target.Name)} 피해 {amount}점을 받으려 합니다. 염동 역장을 버려 모두 방지할까요?",
                        PreviewCode = "40012",
                        Mode = ChoiceMode.Interrupt,
                        CancelLabel = "넘어간다"
                    };
                    pr.Add("버리고 방지한다");
                    if (Choose(pr) != 0) return false;
                    DiscardFromPlay(shield, "염동 역장");
                    Say($"염동 역장: 피해 {amount}점을 모두 방지합니다.");
                    Ui.Animate(AnimKind.Banner, null, "방지!");
                    amount = 0;
                    W71SuperpowerFeedback();   // 구간38 E2 — 조종자(As(p)) 기준
                    return true;
                }
            }
            return false;
        }

        /// <summary>40013 시간 도약 — 메인 음모 완료를 막고 승리 영역의 부가 음모로 위협 4를 옮긴다.</summary>
        public bool W71TemporalLeapInterrupt()
        {
            // 웨이브7 검수(40013) — 히어로 난입이라 조종자가 히어로 형태일 때만, 어느 플레이어든.
            PlayerState owner = null;
            Card card = null;
            foreach (PlayerState q in LivingPlayersFromFirst())
            {
                if (q.Form != Form.Hero) continue;
                Card found = q.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40013" && !IsTextBlanked(c));
                if (found != null) { owner = q; card = found; break; }
            }
            if (card == null) return false;
            var victory = VictoryDisplay.Where(c => c.Def != null &&
                (c.Def.Kind == CardType.PlayerSideScheme || c.Def.Kind == CardType.SideScheme)).ToList();
            if (victory.Count == 0) return false;
            var p = new ChoicePrompt
            {
                Title = "시간 도약",
                Message = "메인 음모가 완료되려 합니다. 시간 도약을 게임에서 제거하고 승리 영역의 부가 음모를 놓아 위협 4를 옮길까요?",
                PreviewCode = "40013",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            using (As(owner)) { if (Choose(p) != 0) return false; }
            owner.Play.Remove(card);
            ResetCard(card);
            card.Zone = Zone.Removed;
            Say("시간 도약: 이 카드를 게임에서 제거합니다.");
            Card sv;
            using (As(owner))
                sv = victory.Count == 1 ? victory[0] : PickSchemeList("시간 도약 — 놓을 부가 음모", victory, true);
            if (sv == null) sv = victory[0];
            VictoryDisplay.Remove(sv);
            sv.Zone = Zone.Play;
            // 웨이브7 검수(40013) — 시작 위협은 인당/고정을 반영해 다시 놓는다.
            sv.Threat = SideSchemeBaseThreat(sv);
            if (sv.Def.Kind == CardType.PlayerSideScheme) sv.Owner = owner;
            if (!SideSchemes.Contains(sv)) SideSchemes.Add(sv);
            Say($"시간 도약: 승리 영역의 {Josa.QEul(sv.Name)} 플레이 영역에 놓습니다.");
            int moved = Math.Min(4, Threat);
            if (moved > 0)
            {
                Threat -= moved;
                Say($"시간 도약: 메인 음모에서 위협 {Josa.Eul(moved)} {Josa.QEuro(sv.Name)} 옮깁니다.");
                // 결정8-4 — 위협 이동은 목적지 배치로 취급해 난입 창을 연다.
                PlaceThreat(sv, moved, "시간 도약");
                // 구간62 E8 — 위협 이동으로 메인 음모가 0이 돼도 선두는 뒤집힌다.
                if (!GameEnded && Threat <= 0) W113CheckOutFrontFlip();
            }
            if (sv.Def.Kind == CardType.PlayerSideScheme) W71EnforcePssLimit();
            Ui.Refresh();
            using (As(owner)) W71SuperpowerFeedback();   // 구간38 E2
            // 웨이브7 검수(40013) — 옮긴 뒤에도 임계치 이상이면 메인 음모는 그대로 완료된다.
            return Threat < MainSchemeMax;
        }

        /// <summary>40047 운도 실력 — 뒤집힌 부스트 카드 1장의 아이콘/능력 취소, 부스트 카드 1장 더.</summary>
        public int W71OfferLuckyAndGood(int icons, BoostKind kind)
        {
            // 웨이브7 검수(40047) — 당신을 향한 공격에서만, 아이콘이 0이어도 ★ 능력을 취소할 수 있다.
            if (GameEnded || kind != BoostKind.Attack || BoostCards.Count == 0) return icons;
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40047" && !c.Exhausted && !IsTextBlanked(c));
            if (card == null || Form != Form.Hero) return icons;
            var p = new ChoicePrompt
            {
                Title = "운도 실력",
                Message = "부스트 카드가 공개되었습니다. 운도 실력을 소진해 그 카드의 부스트 아이콘과 능력을 취소하고 공격한 적에게 부스트 카드를 1장 더 줄까요?",
                PreviewCode = "40047",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return icons;
            Card canceled = BoostCards[0];
            if (BoostCards.Count > 1)
            {
                var cp = new ChoicePrompt
                {
                    Title = "운도 실력",
                    Message = "아이콘과 능력을 취소할 부스트 카드를 고르세요.",
                    PreviewCode = "40047",
                    CancelLabel = "취소"
                };
                foreach (Card b in BoostCards) cp.Add($"{b.Name} (아이콘 {Math.Max(0, b.Def.Boost)})", b);
                int ci = Choose(cp);
                if (ci < 0 || ci >= cp.Options.Count) return icons;
                canceled = cp.Options[ci].Tag as Card ?? canceled;
            }
            card.Exhausted = true;
            // 구간22 재검수 P1 — 인쇄 아이콘 중 아직 취소되지 않은 몫과, ★능력으로
            // 이미 얻은 아이콘 보정(GMW +2/+3·아이콘 보정 등)을 함께 되돌린다.
            // 전에는 인쇄 아이콘만 빼서 ★ 보정이 그대로 남았다.
            int printedCut = Math.Max(0, canceled.Def.Boost - BoostIconsCanceledOf(canceled));
            int starCut = BoostStarIconsOf(canceled);
            // 구간38 P3 — 취소한 카드 몫의 증폭 아이콘도 함께 취소한다.
            int amplifyCut = AmplifyIconsInPlay();
            int cut = printedCut + starCut + amplifyCut;
            icons = Math.Max(0, icons - cut);
            RecordBoostIconsCanceled(canceled, printedCut);
            // 웨이브7 검수(40047) — 그 카드의 ★ 능력도 취소한다(사전 해결·장부 양쪽).
            // 구간22 재검수 P1 — 카드별 취소 집합에도 기록해 뒤의 판정이 보게 한다.
            CancelBoostAbilityOf(canceled);
            _boostPreResolved.Add(canceled);
            TryMarkResolved("boost:" + canceled.Uid);
            Say($"운도 실력: '{canceled.Name}'의 부스트 아이콘 {printedCut}개" +
                (starCut > 0 ? $"와 ★ 아이콘 보정 {starCut}개" : "") + "와 능력을 취소합니다.");
            Card extra = TopEncounter();
            if (extra != null)
            {
                // 웨이브7 검수(40047) — 추가 부스트 카드는 BoostCards에 넣어 ★ 능력까지 해결되게 한다.
                BoostCards.Add(extra);
                // 정리 3단계 항목12 — 더 받은 부스트에도 하늘 높이(53005) 제시.
                // 아이콘 합산 전에 교환해 교체된 카드 아이콘을 센다.
                extra = W97OfferUpUpAway(kind, extra, BoostCards, BoostActivatingEnemy);
                // 구간38 P3 — 더 받은 부스트 카드에도 증폭 아이콘이 적용된다.
                int add = CountBoostIcons(Math.Max(0, extra.Def.Boost), new List<Card> { extra }) + AmplifyIconsInPlay();
                icons += add;
                Say($"운도 실력: 부스트 카드 {Josa.QEul(extra.Name)} 더 받습니다. (아이콘 +{add})");
                // 구간22 재검수 P1 — 더 받은 카드에도 레이스·목표 확보·아이콘 취소
                // 창을 열고, 추가 부스트 ★면 그만큼 더 뽑아 인쇄 아이콘을 더한다.
                var drawnExtra = new List<Card>();
                int extraCanceled = OfferBoostRevealBatches(new List<Card> { extra }, kind, drawnExtra);
                icons = Math.Max(0, icons - extraCanceled);
                foreach (Card drawn in drawnExtra)
                    icons += CountBoostIcons(Math.Max(0, drawn.Def.Boost), new List<Card> { drawn }) + AmplifyIconsInPlay();   // 구간38 P3
            }
            W71SuperpowerFeedback();   // 도미노 전용 카드 능력
            return icons;
        }

        private bool IsBypassed() => GameEnded || Phase != Phase.Villain;

        /// <summary>
        /// 40048 뜻밖의 행운 — 조우 카드를 공개할 때 이 업그레이드를 버려 그 카드의 효과를
        /// 취소하고 버린 뒤 다른 조우 카드를 공개한다. 취소했으면 true.
        /// 웨이브7 검수(40048) — 손패 난입 핸들러로 등록돼 있어 플레이 영역 업그레이드로는
        /// 발동하지 않던 것을 공개 경로에 직접 연결했다(배반뿐 아니라 모든 조우 카드).
        /// </summary>
        public bool W71OfferLuckyBreak(Card revealed)
        {
            if (GameEnded || revealed == null || Form != Form.Hero) return false;
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40048" && !IsTextBlanked(c));
            if (card == null) return false;
            var p = new ChoicePrompt
            {
                Title = "뜻밖의 행운",
                Message = $"{Josa.QEul(revealed.Name)} 공개했습니다. 뜻밖의 행운을 버려 그 효과를 취소하고 다른 조우 카드를 공개할까요?",
                PreviewCode = "40048",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("버리고 취소한다");
            if (Choose(p) != 0) return false;
            DiscardFromPlay(card, "뜻밖의 행운");
            Say($"뜻밖의 행운: '{revealed.Name}'의 효과를 취소하고 버립니다. 다른 조우 카드를 공개합니다.");
            ToEncounterDiscard(revealed);
            W71SuperpowerFeedback();   // 도미노 전용 카드 능력
            if (!GameEnded) RevealEncounterCard("뜻밖의 행운");
            return true;
        }

        /// <summary>40064 명사수 — 원거리 공격 피해 +버린 카드 아이콘.</summary>
        public int W71OfferSharpshooter(int amount)
        {
            if (GameEnded) return amount;
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40064" && !IsTextBlanked(c));
            if (card == null || Form != Form.Hero) return amount;
            var p = new ChoicePrompt
            {
                Title = "명사수",
                Message = "원거리 공격입니다. 덱 맨 위 카드를 버려 이번 공격 피해를 올릴까요?",
                PreviewCode = "40064",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return amount;
            int icons;
            W71DiscardTopCounted("명사수", out icons);
            return amount + icons;
        }

        /// <summary>40049 확률장 — 기본 능력 사용 시 덱 맨 위를 버려 +아이콘.</summary>
        public int W71OfferProbabilityBoost(int value, string kind)
        {
            if (GameEnded) return value;
            Card card = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40049" && !IsTextBlanked(c));
            if (card == null) return value;
            var p = new ChoicePrompt
            {
                Title = "확률장",
                Message = $"기본 {kind}입니다. 덱 맨 위 카드를 버려 이번 사용에 보정을 받을까요?",
                PreviewCode = "40049",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return value;
            int icons;
            W71DiscardTopCounted("확률장", out icons);
            value += icons;
            Say($"확률장: 이번 {kind}에 +{icons}");
            W71SuperpowerFeedback();   // 구간38 E1 — 도미노 전용 카드 능력
            return value;
        }

        /// <summary>40029 사이미타 — 다른 [[사이오닉]] 카드를 플레이한 뒤 피해 2.</summary>
        public void W71AfterPsionicCardPlayed(Card played)
        {
            if (GameEnded || played == null || played.Def == null) return;
            if (!HasTrait(played, "Psionic")) return;
            if (played.Def.Code == "40029") return;   // 사이미타 자신은 제외
            if (Form != Form.Hero) return;   // 웨이브7 검수(40029) — 히어로 반응 (공격)
            Card psimitar = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40029" && !c.Exhausted && !IsTextBlanked(c));
            if (psimitar == null) return;
            var p = new ChoicePrompt
            {
                Title = "사이미타",
                Message = $"{Josa.QEul(played.Name)} 플레이했습니다. 사이미타를 소진해 적 하나에게 피해 2점을 줄까요?",
                PreviewCode = "40029",
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 피해 2");
            if (Choose(p) != 0) return;
            // 웨이브7 검수(40029) — 공격 반응이라 경호를 적용한다.
            Card enemy = PickEnemy("사이미타 — 피해 2");
            if (enemy == null) return;
            psimitar.Exhausted = true;
            if (enemy != null)
            {
                Ui.Animate(AnimKind.HeroStrike, enemy.Uid, "2");
                DealDamage(enemy, 2, false, "사이미타");
            }
            Ui.Refresh();
        }

        /// <summary>40050 페럴 · 40051 울프스베인 — 동료가 저지한 뒤 반응.</summary>
        public void W71AfterAllyThwart(Card ally, Card scheme)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (ally.Def.Code == "40050")
            {
                if (!Play.Contains(ally) || IsTextBlanked(ally)) return;
                // 웨이브7 검수(40050) — 선택 반응이라 묻는다.
                var fp = new ChoicePrompt
                {
                    Title = "페럴",
                    Message = "페럴이 저지했습니다. 덱 맨 위 카드를 버려 자원 아이콘만큼 빌런에게 피해를 줄까요?",
                    PreviewCode = "40050",
                    CancelLabel = "넘어간다"
                };
                fp.Add("사용한다");
                if (Choose(fp) != 0) return;
                int icons;
                W71DiscardTopCounted("페럴", out icons);
                if (icons <= 0 || Villain == null) return;
                Say($"페럴: 자원 아이콘 {icons} → 빌런에게 피해 {icons}");
                Ui.Animate(AnimKind.HeroStrike, Villain.Uid, icons.ToString());
                DealDamage(Villain, icons, false, "페럴");
                return;
            }
            if (ally.Def.Code == "40051")
            {
                if (!Play.Contains(ally) || IsTextBlanked(ally)) return;
                var p = new ChoicePrompt
                {
                    Title = "울프스베인",
                    Message = "카드 종류 하나를 말하세요. 덱 맨 위 카드가 그 종류이면 손에 넣을 수 있습니다.",
                    PreviewCode = "40051",
                    CancelLabel = "넘어간다"
                };
                p.Add("동료", CardType.Ally);
                p.Add("이벤트", CardType.Event);
                p.Add("업그레이드", CardType.Upgrade);
                p.Add("서포트", CardType.Support);
                p.Add("자원", CardType.Resource);
                p.Add("플레이어 부가 음모", CardType.PlayerSideScheme);
                int i = Choose(p);
                if (i < 0) return;
                CardType named = (CardType)p.Options[i].Tag;
                int icons;
                Card top = W71DiscardTopCounted("울프스베인", out icons);
                if (top == null) return;
                if (top.Def.Kind == named && Discard.Contains(top))
                {
                    // 웨이브7 검수(40051) — "may add to your hand"라 묻는다.
                    var wp = new ChoicePrompt
                    {
                        Title = "울프스베인",
                        Message = $"{Josa.QEun(top.Name)} 말한 종류입니다. 손에 넣을까요?",
                        PreviewCode = "40051",
                        CancelLabel = "버린 더미에 둔다"
                    };
                    wp.Add("손에 넣는다");
                    if (Choose(wp) != 0) { Ui.Refresh(); return; }
                    Discard.Remove(top);
                    ResetCard(top);
                    top.Zone = Zone.Hand;
                    EnterHand(Active, top);
                    Say($"울프스베인: {Josa.QIga(top.Name)} 말한 종류라 손에 넣습니다.");
                }
                else Say($"울프스베인: {Josa.QEun(top.Name)} 말한 종류가 아닙니다.");
                Ui.Refresh();
            }
        }

        /// <summary>40055 감시(재판) — 장착된 음모에서 저지로 위협이 빠질 때 다른 음모로 같은 양.</summary>
        public void W71OfferOverwatch(Card scheme, int removed)
        {
            if (GameEnded || scheme == null || removed <= 0) return;
            Card ow = scheme.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40055" && !IsTextBlanked(a));
            if (ow == null) return;
            // 웨이브7 검수(40055) — 히어로 난입이라 조종자가 히어로 형태일 때만 묻는다.
            PlayerState owOwner = ow.Owner != null && Players.Contains(ow.Owner) ? ow.Owner : Active;
            if (owOwner == null || owOwner.Defeated || owOwner.Form != Form.Hero) return;
            var others = new List<Card>();
            if (MainScheme != null && !ReferenceEquals(scheme, MainScheme) && Threat > 0 &&
                !CrisisInPlay && W71ThreatRemovalBlock(MainScheme) == null) others.Add(MainScheme);
            others.AddRange(VisibleSideSchemes().Where(s => !ReferenceEquals(s, scheme) && s.Threat > 0 && // 구간11 재검수 B
                W71ThreatRemovalBlock(s) == null));
            if (others.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "감시",
                Message = $"'{scheme.Name}'에서 위협 {Josa.Iga(removed)} 제거되었습니다. 감시를 버리고 다른 음모에서 같은 양을 제거할까요?",
                PreviewCode = "40055",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            Card dest;
            using (As(owOwner))
            {
                if (Choose(p) != 0) return;
                dest = others.Count == 1 ? others[0] : PickSchemeList("감시 — 위협을 제거할 음모", others);
            }
            if (dest == null) return;
            scheme.Attachments.Remove(ow);
            ow.Host = null;
            using (As(owOwner)) DiscardFromPlay(ow, "감시");
            int amt = Math.Min(removed, SchemeThreatOf(dest));
            if (amt > 0) RemoveThreat(dest, amt, "감시");
            Say($"감시: '{dest.Name}'에서 위협 {amt} 제거");
            Ui.Refresh();
        }

        /// <summary>40030 보조 무기 — 장착된 동료의 공격 +1.</summary>
        public int W71SidearmAtkBonus(Card ally)
        {
            if (ally == null) return 0;
            return ally.Attachments.Count(a => a.Def != null && a.Def.Code == "40030" && !IsTextBlanked(a));
        }

        /// <summary>40022 언캐니 엑스포스 — 조건이 맞으면 동료 저지 +1 · 부가 음모 필수 피해 -1.</summary>
        public int W71UncannyThwBonus(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return 0;
            PlayerState owner = ControllerOf(ally) ?? Active;   // 웨이브7 검수(40022) — 소유자가 비어도 조종자 기준
            using (As(owner))
            {
                if (!Play.Any(c => c.Def != null && c.Def.Code == "40022" && !IsTextBlanked(c))) return 0;
                var chars = new List<Card>();
                if (owner.Identity != null) chars.Add(owner.Identity);
                chars.AddRange(owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                if (chars.Count == 0) return 0;
                if (!chars.All(c => HasTrait(c, "X-Force"))) return 0;
                return 1;
            }
        }

        public bool W71UncannyThwartConseqReduction(Card ally)
        {
            if (ally == null) return false;
            PlayerState owner = ControllerOf(ally) ?? Active;   // 웨이브7 검수(40022) — 소유자가 비어도 조종자 기준
            using (As(owner))
            {
                if (!Play.Any(c => c.Def != null && c.Def.Code == "40022" && !IsTextBlanked(c))) return false;
                var chars = new List<Card>();
                if (owner.Identity != null) chars.Add(owner.Identity);
                chars.AddRange(owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                return chars.Count > 0 && chars.All(c => HasTrait(c, "X-Force"));
            }
        }

        public bool W71UncannyReducesSideSchemeConseq(Card ally, Card scheme)
        {
            if (ally == null || scheme == null) return false;
            if (scheme.Def == null) return false;
            if (scheme.Def.Kind != CardType.SideScheme && scheme.Def.Kind != CardType.PlayerSideScheme) return false;
            PlayerState owner = ControllerOf(ally) ?? Active;   // 웨이브7 검수(40022) — 소유자가 비어도 조종자 기준
            using (As(owner))
            {
                if (!Play.Any(c => c.Def != null && c.Def.Code == "40022" && !IsTextBlanked(c))) return false;
                var chars = new List<Card>();
                if (owner.Identity != null) chars.Add(owner.Identity);
                chars.AddRange(owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally));
                return chars.Count > 0 && chars.All(c => HasTrait(c, "X-Force"));
            }
        }

        // ══════════════════════════════════════════════ 동료 진입

        /// <summary>웨이브7 검수 — 동료 진입 선택 반응을 묻는다.</summary>
        private bool W71AskEnter(string title, string code, string message)
        {
            var p = new ChoicePrompt { Title = title, PreviewCode = code, Message = message, CancelLabel = "넘어간다" };
            p.Add("사용한다");
            return Choose(p) == 0;
        }

        /// <summary>40014 칼리반 — 엑스팩터·엑스포스·엑스맨 동료가 나올 때까지 덱을 버려 손에.</summary>
        public void W71CalibanEnter(Card ally)
        {
            // 웨이브7 검수(40014) — 선택 반응이라 묻는다.
            if (!W71AskEnter("칼리반", "40014",
                "반응: 덱 맨 위 카드를 [[엑스팩터]]·[[엑스포스]]·[[엑스맨]] 동료가 나올 때까지 버리고, 그 동료를 손에 넣을까요?"))
                return;
            var flipped = new List<Card>();
            Card found = null;
            // 웨이브7 검수(40014) — 덱이 비면 재섞기/뒷면 조우 카드까지 공용 경로로, 무한 순환 방지 상한.
            int guard = Deck.Count + Discard.Count + 5;
            while (guard-- > 0)
            {
                Card top = TopDiscardCandidate();
                if (top == null) break;
                flipped.Add(top);
                if (top.Def.Kind == CardType.Ally &&
                    (HasTrait(top, "X-Factor") || HasTrait(top, "X-Force") || HasTrait(top, "X-Men")))
                {
                    found = top;
                    break;
                }
            }
            if (flipped.Count > 0)
                Say($"칼리반: 덱 맨 위에서 {Josa.Eul(string.Join(", ", flipped.Select(c => c.Name)))} 버립니다.");
            if (found != null && Discard.Contains(found))
            {
                Discard.Remove(found);
                ResetCard(found);
                found.Zone = Zone.Hand;
                EnterHand(Active, found);
                Say($"칼리반: {Josa.QEul(found.Name)} 손에 넣습니다.");
            }
            Ui.Refresh();
        }

        /// <summary>40015 팬토멕스 — E.V.A. 를 찾아 플레이.</summary>
        public void W71FantomexEnter(Card ally)
        {
            // 웨이브7 검수(40015) — 선택 반응이라 묻는다.
            if (!W71AskEnter("팬토멕스", "40015",
                "반응: 덱과 버린 더미에서 E.V.A.를 찾아 플레이 영역에 놓을까요? (덱을 섞습니다)"))
                return;
            // 웨이브7 검수(40015) — 고유 카드라 다른 플레이어가 조종 중이어도 새로 놓지 않는다.
            if (AllPlay.Any(c => c.Def != null && c.Def.Code == "40021"))
            {
                Say("팬토멕스: E.V.A.는 이미 플레이 영역에 있습니다.");
                Shuffle(Deck);
                Ui.Refresh();
                return;
            }
            Card eva = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "40021")
                       ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "40021");
            if (eva != null)
            {
                Deck.Remove(eva);
                Discard.Remove(eva);
                ResetCard(eva);
                W71PutCardIntoPlay(eva, "팬토멕스");
            }
            else Say("팬토멕스: E.V.A.를 찾지 못했습니다.");
            Shuffle(Deck);
            Ui.Refresh();
        }

        /// <summary>40016 선스팟 — 플레이어를 골라 [energy] 지불 수만큼 빌런·하수인 피해.</summary>
        public void W71SunspotEnter(Card ally)
        {
            // 웨이브7 검수(40016) — "손에서 플레이한 뒤" 반응이라 탐색으로 놓으면 발동하지 않는다.
            if (!AllyEnteringFromHand) return;
            int energy = 0;
            PaymentResult pay = PlayingPayment;
            if (pay != null)
                foreach (ResourceOption o in pay.Used)
                {
                    if (o.Card != null && o.Card.Def != null && o.Card.Def.Code == "40016") continue;
                    if (o.Type == "energy" || o.Type == "wild") energy += o.Value;
                }
            if (energy <= 0) return;
            // 웨이브7 검수(40016) — 선택 반응이라 묻는다.
            if (!W71AskEnter("선스팟", "40016",
                $"반응: 빌런과 플레이어 한 명과 교전한 각 하수인에게 피해 {energy}점을 줄까요?"))
                return;
            PlayerState target = ChooseOnePlayer("선스팟", "피해를 받을 플레이어를 고르세요.");
            if (target == null) target = Active;
            Say($"선스팟: [energy] {energy} → 빌런과 {target.Label}와 교전한 하수인에게 피해 {energy}");
            if (Villain != null) DealDamage(Villain, energy, false, "선스팟");
            foreach (Card m in Minions.ToList())
                if (m.EngagedWith == target || PlayerCount <= 1) DealDamage(m, energy, false, "선스팟");
            Ui.Refresh();
        }

        /// <summary>40025 데스록 — 버린 더미에서 비용 1 이하 업그레이드를 장착.</summary>
        public void W71DeathlokEnter(Card ally)
        {
            // 웨이브7 검수(40025) — 히어로 반응이라 히어로 형태일 때만.
            if (Form != Form.Hero) return;
            var cands = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
                if (!p.Defeated)
                    cands.AddRange(p.Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade && c.Def.Cost <= 1 &&
                        W71CanAttachToAlly(c, ally)));
            if (cands.Count == 0) { Say("데스록: 장착할 업그레이드가 버린 더미에 없습니다."); return; }
            // 웨이브7 검수(40025) — 선택 반응이라 묻는다.
            if (!W71AskEnter("데스록", "40025",
                "히어로 반응: 버린 더미에서 비용 1 이하 업그레이드 1장을 데스록에게 장착할까요?"))
                return;
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("데스록 — 장착할 업그레이드", cands);
            if (pick == null) return;
            // 웨이브7 검수(40025) — 다른 플레이어 버린 더미에서 가져와도 두 곳에 남지 않게 전부 제거.
            foreach (PlayerState p in Players) p.Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Play;
            pick.Host = ally;
            ally.Attachments.Add(pick);
            InitEntryCounters(pick);
            Say($"데스록: {Josa.QEul(pick.Name)} 장착합니다.");
            Ui.Refresh();
        }

        /// <summary>구간37 E3 — 영문 "Attach to …" 문구가 이 동료에게 장착을 허용하는가.
        /// 허용: ally / friendly character / character / card, [[특성]] ally·character
        /// (특성 보유 시), 제목에 "Spider"가 있는 캐릭터. 그 외(음모·적·아이덴티티·
        /// identity-specific ally 등)와 장착 문구 없는 업그레이드는 불가.</summary>
        private bool W71AttachTextAllowsAlly(string text, Card ally)
        {
            int i = text.IndexOf("Attach to ", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return false;
            string rest = text.Substring(i + "Attach to ".Length);
            // 문장 끝까지만 본다. 단 [[S.H.I.E.L.D.]] 안의 마침표는 건너뛴다.
            int end = rest.Length;
            for (int k = 0; k < rest.Length; k++)
            {
                if (rest[k] == '[' && k + 1 < rest.Length && rest[k + 1] == '[')
                {
                    int close = rest.IndexOf("]]", k, StringComparison.Ordinal);
                    if (close >= 0) { k = close + 1; continue; }
                }
                if (rest[k] == '.' || rest[k] == '\n') { end = k; break; }
            }
            string target = rest.Substring(0, end).Trim();
            string low = target.ToLowerInvariant();
            if (low == "an ally" || low == "a friendly character" ||
                low == "a character" || low == "a card") return true;
            if (low.StartsWith("a character with \"spider\""))
                return ally.Def != null && (ally.Def.En ?? "").IndexOf("Spider", StringComparison.OrdinalIgnoreCase) >= 0;
            // [[특성]] ally / [[특성]] character / [[특성]] or [[특성]] ally
            if ((low.EndsWith(" ally") || low.EndsWith(" character")) && target.Contains("[["))
            {
                int pos = 0;
                while (true)
                {
                    int a = target.IndexOf("[[", pos, StringComparison.Ordinal);
                    if (a < 0) break;
                    int b = target.IndexOf("]]", a, StringComparison.Ordinal);
                    if (b < 0) break;
                    string trait = target.Substring(a + 2, b - a - 2);
                    if (HasTrait(ally, trait)) return true;
                    pos = b + 2;
                }
                return false;
            }
            return false;
        }

        /// <summary>웨이브7 검수(40025) — 이 업그레이드를 동료에게 장착할 수 있는가.</summary>
        private bool W71CanAttachToAlly(Card up, Card ally)
        {
            if (up == null || up.Def == null || ally == null) return false;
            string text = up.Def.TextEn ?? "";
            // 구간37 E3 — "데스록에게 장착할 수 있는" 업그레이드만 후보.
            // 장착 문구가 없거나 음모·적·아이덴티티 전용이면 붙일 수 없고,
            // [[특성]] 제한은 데스록이 그 특성을 가졌을 때만 통과한다.
            if (!W71AttachTextAllowsAlly(text, ally)) return false;
            if (up.Def.Set != null && up.Def.Set.EndsWith("_nemesis")) return false;
            // 고유 중복
            if (up.Def.Unique && AllPlay.Any(c => c.Def != null && c.Def.Code == up.Def.Code)) return false;
            // 동료/캐릭터당 최대 1장
            if ((text.Contains("Max 1 per ally") || text.Contains("Max 1 per character") ||
                 text.Contains("Limit 1 per character")) &&
                ally.Attachments.Any(a => a.Def != null && a.Def.Code == up.Def.Code)) return false;
            // 제한 카드 한도
            if (up.Def.Restricted)
            {
                PlayerState owner = ControllerOf(ally) ?? Active;
                int restricted = 0;
                if (owner != null)
                {
                    restricted += owner.Play.Count(c => c.Def != null && c.Def.Restricted);
                    restricted += owner.Play.SelectMany(c => c.Attachments).Count(a => a.Def != null && a.Def.Restricted);
                    if (owner.Identity != null)
                        restricted += owner.Identity.Attachments.Count(a => a.Def != null && a.Def.Restricted);
                }
                if (restricted >= 2) return false;
            }
            return true;
        }

        /// <summary>40204 호프 서머스 — 조종자 아이덴티티의 특성을 얻고, 손에서 플레이한 뒤 반응으로 초능력 카드를 찾아 손에.</summary>
        public void W71HopeSummersEnter(Card ally)
        {
            // 웨이브7 검수 — 특성은 활성 플레이어가 아니라 조종자의 아이덴티티 기준이다.
            PlayerState controller = ControllerOf(ally) ?? Active;
            if (controller != null && controller.Identity != null && controller.Identity.Def != null)
            {
                foreach (string t in TraitList(controller.Identity.Def.Traits))
                    if (!ally.GrantedTraits.Contains(t)) ally.GrantedTraits.Add(t);
                Say($"호프 서머스: 아이덴티티의 특성을 얻습니다. ({TraitsText(controller.Identity.Def)})");
            }
            // 반응은 '손에서 플레이한 뒤'에만, 그리고 선택이다(효과로 놓이면 발동하지 않는다).
            if (!AllyEnteringFromHand || controller == null) { Ui.Refresh(); return; }
            using (As(controller))
            {
                var ask = new ChoicePrompt
                {
                    Title = "호프 서머스",
                    PreviewCode = "40204",
                    Message = "반응: 덱에서 [[초능력]] 카드 1장을 찾아 손에 넣을까요? (덱을 섞습니다)",
                    CancelLabel = "넘어간다"
                };
                ask.Add("찾아 손에 넣는다");
                if (Choose(ask) != 0) { Ui.Refresh(); return; }
                var cands = Deck.Where(c => c.Def != null && HasTrait(c, "Superpower")).ToList();
                if (cands.Count == 0) { Say("호프 서머스: 덱에 [[초능력]] 카드가 없습니다."); Shuffle(Deck); Ui.Refresh(); return; }
                Card pick = cands.Count == 1 ? cands[0] : PickCharacter("호프 서머스 — 찾을 [[초능력]] 카드", cands);
                if (pick != null)
                {
                    Deck.Remove(pick);
                    pick.Zone = Zone.Hand;
                    EnterHand(Active, pick);
                    Say($"호프 서머스: {Josa.QEul(pick.Name)} 손에 넣습니다.");
                }
                Shuffle(Deck);
            }
            Ui.Refresh();
        }

        /// <summary>40024 데드풀 — 필수 피해로 격파되려 할 때 대신 피해 3 치료 + 가속 1. 처리했으면 true.</summary>
        public bool W71DeadpoolSurvives(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "40024") return false;
            if (IsTextBlanked(ally)) return false;
            if (ally.Damage < ally.MaxHp) return false;
            ally.Damage = Math.Max(0, ally.Damage - 3);
            Say("데드풀: 필수 피해로 격파되는 대신 피해 3점을 치료합니다. 메인 음모에 가속 카운터 1개를 놓습니다.");
            PlaceAccelerationTokenOnMain("데드풀 (40024)");
            Ui.Animate(AnimKind.Banner, null, "데드풀!");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 조우 · 의무 · 네메시스

        /// <summary>40031 테크노바이러스 재발 — 정화를 찾아 놓고 장착, 아니면 뒷면 조우.</summary>
        public void W71TechnovirusResurgence(Card obligation)
        {
            PlayerState me = Active;
            Card purge = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "40006");
            bool purgeInPlay = purge != null;
            purge = purge ?? me.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "40006")
                 ?? me.Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "40006")
                 ?? me.Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "40006")
                 ?? VictoryDisplay.FirstOrDefault(c => c.Def != null && c.Def.Code == "40006");
            if (purge == null)
            {
                Say("테크노바이러스 재발: 테크노바이러스 정화를 찾지 못해 이 카드를 버리고 조우 카드 1장을 뒷면으로 받습니다.");
                ToEncounterDiscard(obligation);
                Wave3GiveFacedownEncounter(me, "테크노바이러스 재발");
                Shuffle(me.Deck);   // 웨이브7 검수(40031) — 덱을 탐색했으면 섞는다
                Ui.Refresh();
                return;
            }
            if (!purgeInPlay)
            {
                VictoryDisplay.Remove(purge);
                me.Hand.Remove(purge);
                me.Deck.Remove(purge);
                me.Discard.Remove(purge);
                ResetCard(purge);
                purge.Zone = Zone.Play;
                purge.Owner = me;
                purge.Threat = SideSchemeBaseThreat(purge);   // 웨이브7 검수(40031) — 남은 위협을 이어받지 않는다
                if (!SideSchemes.Contains(purge)) SideSchemes.Add(purge);
                Say($"테크노바이러스 재발: {Josa.QEul(purge.Name)} 플레이 영역에 놓습니다. (위협 {purge.Threat})");
                W71EnforcePssLimit();
            }
            else Say("테크노바이러스 재발: 이미 플레이 중인 테크노바이러스 정화에 장착합니다.");
            // 정화가 남아 있으면 이 카드를 장착한다.
            if (SideSchemes.Contains(purge))
            {
                obligation.Zone = Zone.Play;
                obligation.Host = purge;
                purge.Attachments.Add(obligation);
                Say("테크노바이러스 재발을 테크노바이러스 정화에 장착합니다.");
            }
            else
            {
                Say("테크노바이러스 재발: 정화가 버려져 장착할 수 없으므로 이 카드를 버리고 조우 카드 1장을 뒷면으로 받습니다.");
                ToEncounterDiscard(obligation);
                Wave3GiveFacedownEncounter(me, "테크노바이러스 재발");
            }
            Shuffle(me.Deck);
            Ui.Refresh();
        }

        /// <summary>40065 아마겟돈의 기억 — 아이덴티티 본문 무효. 일상 행동으로 버린다.</summary>
        public bool W71ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "40065")
            {
                c.Zone = Zone.Play;
                Play.Add(c);
                W71MemoriesBlank = true;
                Say("아마겟돈의 기억: 아이덴티티의 인쇄된 본문을 없는 것으로 취급합니다. (일상 행동으로 버립니다)");
                Ui.Refresh();
                return true;
            }
            if (c.Def.Code == "40031")
            {
                W71TechnovirusResurgence(c);
                return true;
            }
            return false;
        }

        /// <summary>아마겟돈의 기억이 아이덴티티 본문을 무효화하는가.</summary>
        public bool W71MemoriesBlank;
        // 웨이브7 검수(40065) — 조종자 기준으로 판정한다(전에는 활성 플레이어 Play만 봐서
        // 도미노가 다른 플레이어면 케이블 능력까지 막거나, 반대로 안 막혔다).
        public bool W71IdentityTextBlankedFor(PlayerState p) =>
            p != null && (p.Play.Any(c => c.Def != null && c.Def.Code == "40065" && !IsTextBlanked(c))
                // 구간38 E13 — 억제 목걸이(40092)도 아이덴티티 본문 무효라 도미노/케이블 고유 능력에 적용.
                || (p.Identity != null && p.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "40092" && !IsTextBlanked(a))));
        public bool W71IdentityTextBlanked => W71IdentityTextBlankedFor(Active);

        /// <summary>40065 일상 행동 — 아이덴티티 소진 → 버린다.</summary>
        public void W71MemoriesDiscardAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("아마겟돈의 기억은 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            if (Identity.Exhausted) { Say("아이덴티티가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            Identity.Exhausted = true;
            DiscardFromPlay(card, "아마겟돈의 기억");
            if (!Play.Any(c => c.Def != null && c.Def.Code == "40065")) W71MemoriesBlank = false;
            Say("아마겟돈의 기억을 버립니다. 아이덴티티 본문이 돌아옵니다.");
            Ui.Refresh();
        }

        /// <summary>40032 스트라이프 — [[사이오닉]] 이벤트를 취소하고 자신에게 피해 1. 취소했으면 true.</summary>
        public bool W71StryfeCancelsPsionic(Card ev)
        {
            if (GameEnded || ev == null || ev.Def == null) return false;
            if (!HasTrait(ev, "Psionic")) return false;
            Card stryfe = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "40032" && !IsTextBlanked(m));
            if (stryfe == null) return false;
            Say($"스트라이프: [[사이오닉]] 이벤트 '{ev.Name}'의 효과를 취소하고 스트라이프에게 피해 1점을 줍니다.");
            DealDamage(stryfe, 1, false, "스트라이프", true);
            Ui.Refresh();
            return true;
        }

        /// <summary>40034 네메시스 염동 역장 — 스트라이프가 없으면 빌런에게 장착.
        /// 부스트 ★는 활성화 중인 적에게 장착하므로 hostOverride를 받는다.</summary>
        public bool W71AttachNemesisForceField(Card card, Card hostOverride = null)
        {
            Card host = hostOverride
                        ?? Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "40032")
                        ?? Villain;
            if (host == null) return false;
            card.Zone = Zone.Play;
            InitEntryCounters(card);
            card.Host = host;
            host.Attachments.Add(card);
            Say($"{Josa.Eul(card.Name)} {host.Name}에게 장착합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>40069 초능력 반동 — 당신의 아이덴티티에게 장착.</summary>
        public bool W71AttachToIdentity(Card card)
        {
            if (card == null || Identity == null) return false;
            card.Zone = Zone.Play;
            InitEntryCounters(card);
            card.Host = Identity;
            Identity.Attachments.Add(card);
            Say($"{Josa.Eul(card.Name)} {IdentityName}에게 장착합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>40033 과거로 되돌리기 — 피해 제한. 케이블 플레이어는 자신과 교전하지
        /// 않은 적(빌런 포함 — 빌런은 어느 플레이어와도 교전 상태가 아니다, RRG ENGAGE)에게
        /// 피해를 줄 수 없고, 다른 플레이어는 케이블과 교전한 하수인을 때릴 수 없다.</summary>
        public bool W71BlocksDamage(Card target, string sourceName = null)
        {
            if (GameEnded || target == null || target.Def == null) return false;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "40033" && !IsTextBlanked(s))) return false;
            PlayerState actor = W71ActingPlayer(sourceName);   // 구간37 A6·정리4 묶음A — 출처 카드 조종자 기준
            if (actor == null) return false;         // 조우 효과 피해는 플레이어 제한 밖
            bool cable = W71IsCablePlayer(actor);
            if (target.Def.Kind == CardType.Villain)
            {
                if (!cable) return false;
                Say("과거로 되돌리기: 케이블 플레이어는 자신과 교전하지 않은 적에게 피해를 줄 수 없습니다.");
                return true;
            }
            if (target.Def.Kind != CardType.Minion) return false;
            PlayerState engaged = target.EngagedWith;
            if (engaged == null)
            {
                // 교전하지 않은 하수인도 케이블에게는 "자신과 교전하지 않은 적"이다.
                if (!cable) return false;
                Say("과거로 되돌리기: 케이블 플레이어는 자신과 교전하지 않은 적에게 피해를 줄 수 없습니다.");
                return true;
            }
            if (cable && !W71IsCablePlayer(engaged))
            {
                Say("과거로 되돌리기: 케이블 플레이어는 자신과 교전하지 않은 적에게 피해를 줄 수 없습니다.");
                return true;
            }
            if (!cable && W71IsCablePlayer(engaged))
            {
                Say("과거로 되돌리기: 다른 플레이어는 케이블 플레이어와 교전한 하수인에게 피해를 줄 수 없습니다.");
                return true;
            }
            return false;
        }

        /// <summary>40035 정신 스캔(배반).</summary>
        public void W71TreacheryMindScan()
        {
            int n = 2 + W71VictorySideSchemeCount;
            Say($"정신 스캔: 메인 음모에 위협 {n}");
            PlaceThreat(MainScheme, n, "정신 스캔");
            Ui.Refresh();
        }

        /// <summary>40036 염동 폭발(배반).</summary>
        public void W71TreacheryTelekineticBlast()
        {
            int n = 2 + W71VictorySideSchemeCount;
            Say($"염동 폭발: 피해 {n}");
            HitIdentity(n, "염동 폭발");
            Ui.Refresh();
        }

        /// <summary>40066 토파즈 — 초능력 반동을 찾아 아이덴티티에 장착.</summary>
        public void W71TopazEnter(Card minion)
        {
            Card fb = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "40069")
                      ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "40069")
                      ?? SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "40069");
            if (fb == null) { Say("토파즈: 초능력 반동을 찾지 못했습니다."); Shuffle(EncounterDeck); return; }
            EncounterDeck.Remove(fb);
            EncounterDiscard.Remove(fb);
            SetAside.Remove(fb);
            ResetCard(fb);
            fb.Zone = Zone.Play;
            fb.Host = Identity;
            Identity.Attachments.Add(fb);
            InitEntryCounters(fb);
            Say($"토파즈: 초능력 반동을 {IdentityName}에게 장착합니다.");
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        /// <summary>40067 운 없는 날 — 각 플레이어는 피해 1 또는 이곳에 위협 2.</summary>
        public void W71NotMyLuckyDay(Card scheme)
        {
            // 웨이브7 검수(40067) — 각 플레이어는 선 플레이어 순서로 해결한다.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                using (As(p))
                {
                var ask = new ChoicePrompt
                {
                    Title = "운 없는 날",
                    Message = "피해 1점을 받거나 이 음모에 위협 2를 놓습니다.",
                    PreviewCode = "40067",
                    Cancelable = false, CancelLabel = null   // 2026-12-24 — 둘 중 하나를 반드시 고른다
                };
                ask.Add("피해 1점을 받는다");
                ask.Add("위협 2를 놓는다");
                int i = Choose(ask);
                // 웨이브7 검수(40067) — 위협 배치는 공용 경로로(배치 반응 포함).
                if (i == 1) PlaceThreat(scheme, 2, "운 없는 날");
                else HitIdentity(1, "운 없는 날");
                }
            }
            Ui.Refresh();
        }

        /// <summary>40068 프로토타입 — 받은 피해만큼 행운 카운터.</summary>
        public void W71PrototypeEnter(Card minion)
        {
            int dmg = Identity != null ? Identity.Damage : 0;
            minion.Counters = dmg;
            Say($"프로토타입: 아이덴티티의 피해 {dmg}만큼 행운 카운터를 놓습니다. (체력 {minion.MaxHp})");
            Ui.Refresh();
        }

        /// <summary>
        /// 40069 초능력 반동 — 아이덴티티 능력을 해결한 뒤 피해 1.
        /// 웨이브7 확인 필요 6 — 기본 능력(기본 공격/저지/방어/회복)은 아이덴티티 카드의
        /// 능력이 아니므로 제외한다. 이 함수는 아이덴티티 본문 능력(교환 등)과
        /// 아이덴티티 전용 카드 능력의 해결 지점에서만 명시적으로 불리며,
        /// 기본 능력 경로(PlayerActions)에서는 부르지 않는다.
        /// </summary>
        public void W71SuperpowerFeedback()
        {
            if (GameEnded || Identity == null) return;
            var fb = Identity.Attachments.FirstOrDefault(a => a.Def != null && a.Def.Code == "40069" && !IsTextBlanked(a));
            if (fb == null) return;
            Say("초능력 반동: 아이덴티티의 능력을 해결해 피해 1점을 받습니다.");
            HitIdentity(1, "초능력 반동");
            Ui.Refresh();
        }

        /// <summary>40069 일상 행동 — 아이덴티티 전용 카드를 버려 이 카드를 버린다.</summary>
        public void W71SuperpowerFeedbackAction(Card card)
        {
            if (Form != Form.AlterEgo) { Say("초능력 반동은 일상 행동입니다."); Ui.Sound(SoundKind.Deny); return; }
            // 웨이브7 검수(40069) — 연산자 우선순위로 빈 set 카드까지 후보가 되던 것을 고친다.
            var cands = Hand.Where(c => c.Def != null && HeroDef != null &&
                c.Def.Set == HeroDef.Set && c.Def.Kind != CardType.Obligation).ToList();
            if (cands.Count == 0) { Say("초능력 반동: 손에 아이덴티티 전용 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return; }
            Card pick = cands.Count == 1 ? cands[0] : PickCharacter("초능력 반동 — 버릴 아이덴티티 전용 카드", cands);
            if (pick == null) return;
            DiscardFromHand(pick);
            Identity.Attachments.Remove(card);
            card.Host = null;
            DiscardFromPlay(card, "초능력 반동");
            Say($"초능력 반동: {Josa.QEul(pick.Name)} 버려 이 카드를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>40023 임무 지휘관 — [[군인]]이면 비용 -1.</summary>
        public int W71MissionLeaderDiscount(CardDef def)
        {
            if (def == null || def.Code != "40023") return 0;
            if (Identity == null) return 0;
            return HasTrait(Identity, "Soldier") ? 1 : 0;
        }

        /// <summary>40024 데드풀 — 필수 피해 격파 난입 (DefeatAlly 훅).</summary>
        public bool W71DeadpoolDefeatInterrupt(Card ally)
        {
            return W71DeadpoolSurvives(ally);
        }

        /// <summary>40039 아웃로 — 공격 시 덱 맨 위를 버려 공격 +아이콘 (공격 전 보정).</summary>
        public int W71OutlawAttackBoost(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Code != "40039") return 0;
            if (IsTextBlanked(ally)) return 0;
            var p = new ChoicePrompt
            {
                Title = "아웃로",
                Message = "아웃로가 공격합니다. 덱 맨 위 카드를 버려 공격을 올릴까요?",
                PreviewCode = "40039",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다");
            if (Choose(p) != 0) return 0;
            int icons;
            W71DiscardTopCounted("아웃로", out icons);
            return icons;
        }

        /// <summary>공격 연출 — 큰 숫자 표시용 공용.</summary>
        private void ShowAttack(string source, Card target, int amount)
        {
            Say($"{source}: 피해 {amount}");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, amount >= 10 ? "!" + amount : amount.ToString());
            Ui.Pause(220);
        }
    }
}
