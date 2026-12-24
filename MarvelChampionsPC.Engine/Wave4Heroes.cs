using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.1 (Wave 4 3/3) — 영웅 팩 4종의 카드 밖 규칙.
    ///  · 네뷸라: [[테크닉]] 업그레이드의 '특수' · 전투 프로토콜(턴 시작) · 사이버 개조.
    ///  · 워 머신: 탄약 카운터(아이덴티티) · 형태 전환 시 장전/탄약 버리기 · 탄약고.
    ///  · 발키리: 죽음의 빛(게임 밖 ↔ 적 장착) · 공격/방어 보정 · 격파 반응.
    ///  · 비전: 밀도 형태(비실체/밀집) 양면 전환 · 폼별 수치·제한·피해 감소.
    /// 카드별 효과는 `Cards/Handlers/Wave4*Handlers.cs` 가 맡는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 영웅 판정

        public bool IsNebula => HeroDef != null && HeroDef.Code == "22001a";
        public bool IsWarMachine => HeroDef != null && HeroDef.Code == "23001a";
        public bool IsValkyrie => HeroDef != null && HeroDef.Code == "25001a";
        public bool IsVision => HeroDef != null && HeroDef.Code == "26001a";

        /// <summary>이번 판의 영웅 팩 4종인가(어느 하나).</summary>
        public bool IsWave4Hero => IsNebula || IsWarMachine || IsValkyrie || IsVision;

        /// <summary>1인·2인 공통 영웅별 셋업.</summary>
        public void Wave4HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            using (As(p))
            {
                if (p.HeroDef.Code == "26001a") VisionSetup();
                else if (p.HeroDef.Code == "25001a") ValkyrieSetup();
            }
        }

        /// <summary>형태를 바꾼 뒤(OnFormChanged)의 영웅별 반응.</summary>
        public void Wave4OnFormChanged()
        {
            if (Identity == null) return;
            if (IsWarMachine && !HeroTriggersBlocked) WmOnFormChanged();   // v3.5 27153
            if (IsVision) VisionOnFormChanged();
        }

        /// <summary>라운드(플레이어 턴)가 시작될 때의 영웅별 강제 반응.</summary>
        public void Wave4OnTurnStart()
        {
            if (GameEnded || Identity == null) return;
            if (IsNebula) NebulaCombatProtocol();
        }

        /// <summary>
        /// 구간22 P4 — 네뷸라 전투 프로토콜은 "After your turn begins"라
        /// 라운드 시작에 전 플레이어 일괄이 아니라 각자 턴이 시작될 때 해결한다.
        /// </summary>
        public void NebulaTurnBegin(PlayerState p)
        {
            if (p == null || p.Defeated || p.Identity == null || GameEnded) return;
            if (p.HeroDef == null || p.HeroDef.Code != "22001a") return;
            using (As(p)) Wave4OnTurnStart();
        }

        /// <summary>카드를 플레이한 뒤(ExecuteCard 첫머리)의 영웅별 반응.</summary>
        public void Wave4OnCardPlayed(Card card)
        {
            if (card == null || GameEnded) return;
            if (IsNebula && Form == Form.AlterEgo && IsTechniqueCard(card)) NebulaCyberModification();
        }

        // ══════════════════════════════════════════════════════ 네뷸라 — [[테크닉]]

        public const string TechniqueTrait = "Technique";

        public static bool IsTechniqueCard(Card c)
        {
            if (c == null || c.Def == null) return false;
            return c.Def.Kind == CardType.Upgrade && TraitsContain(c.Def.Traits, TechniqueTrait);
        }

        /// <summary>지금 플레이 영역에 있는 [[테크닉]] 업그레이드.</summary>
        public List<Card> NebulaTechniques =>
            Play.Where(c => IsTechniqueCard(c) && !c.FaceDown && c.Zone == Zone.Play).ToList();

        /// <summary>
        /// 기법 업그레이드의 '특수' 능력을 처리한다(카드는 버리지 않는다 — 버리는 것은 전투 프로토콜).
        /// </summary>
        /// <summary>웨이브4 재검사(네뷸라) — 잔혹한 야망(22004)이 살아 있어 네뷸라의 공격이 관통·압살을 얻는가.
        /// 기본 공격만이 아니라 공격 이벤트·무기 명인 특수 등 네뷸라의 모든 공격에 붙는다.</summary>
        public bool NebulaRuthlessActive(Card attacker)
        {
            if (attacker == null || attacker.Def == null || attacker.Def.Code != "22001a") return false;
            PlayerState owner = ControllerOf(attacker) ?? PlayerOf(attacker) ?? Active;
            if (owner == null || owner.Form != Form.Hero) return false;
            return owner.Play.Any(c => c.Def != null && c.Def.Code == "22004" && !IsTextBlanked(c));
        }

        public void NebulaResolveTechniqueSpecial(Card tech, string reason)
        {
            if (tech == null || tech.Def == null || GameEnded) return;
            // 웨이브4 재검사 — 본문이 무효인 기법은 특수 능력도 없다.
            if (IsTextBlanked(tech)) { Say($"{reason}: '{tech.Name}'의 본문이 무효라 특수 능력을 처리하지 않습니다."); return; }
            Say($"{reason}: '{tech.Name}'의 특수 능력을 처리합니다.");
            switch (tech.Def.Code)
            {
                case "22004":   // 잔혹한 야망 — (저지) 음모 하나에서 위협 3
                    {
                        // 웨이브4 재검사 — (저지) 특수라 혼란 상태면 저지 대신 혼란을 제거한다.
                        if (Identity != null && Identity.Confused)
                        {
                            Identity.Status &= ~Status.Confused;
                            Say("잔혹한 야망: 혼란 상태라 저지하지 못하고 혼란을 제거합니다.");
                            break;
                        }
                        // 구간22 E3 — (저지) 특수라 순찰 중에는 메인 음모를 후보에서 뺀다.
                        Card s = PickSchemeForThreatRemoval(3, true);
                        if (s != null) RemoveThreat(s, 3, tech.Name, ThreatRemovalSource.HeroThwart);
                        break;
                    }
                case "22005":   // 회피 기동 — 적 하나를 기절 또는 혼란
                    {
                        Card t = PickEnemy(tech.Name + " — 대상", true, true, true);
                        if (t == null) break;
                        var p = new ChoicePrompt
                        {
                            Title = tech.Name,
                            PreviewCode = "22005",
                            Cancelable = false
                        };
                        p.Add("기절");
                        p.Add("혼란");
                        if (Choose(p) == 0) AddStatus(t, Status.Stunned, "기절");
                        else AddStatus(t, Status.Confused, "혼란");
                        break;
                    }
                case "22006":   // 굴하지 않는 집념 — 강인함
                    AddStatus(Identity, Status.Tough, "강인함");
                    break;
                case "22007":   // 무기 명인 — (공격) 적 하나에게 피해 4
                    {
                        // 웨이브4 재검사 — (공격) 특수라 기절 상태면 공격 대신 기절을 제거하고,
                        // 경호 하수인이 있으면 빌런을 대상으로 고를 수 없다(회피 기동이 있으면 무시).
                        if (Identity != null && Identity.Stunned)
                        {
                            Identity.Status &= ~Status.Stunned;
                            Say("무기 명인: 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                            break;
                        }
                        Card t = PickEnemy(tech.Name + " — 피해 4", true, true, false);
                        if (t == null) break;
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "4");
                        Ui.Pause(220);
                        StrikeAndRetaliate(Identity, t, 4, tech.Name, true);
                        break;
                    }
                case "22008":   // 넓은 자세 — 조우 덱 위 3장을 보고 1장 버리고 나머지를 원하는 순서로
                    NebulaGlanceTop(3, tech.Name);
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>전투 프로토콜 — 내 턴이 시작된 뒤 모든 기법의 특수를 처리하고 기법을 모두 버린다.</summary>
        public void NebulaCombatProtocol()
        {
            if (!IsNebula || Form != Form.Hero || GameEnded) return;
            // 구간22 재검수 A6 — 아이덴티티 본문이 무효면 전투 프로토콜 자체가 없다
            //   ([[테크닉]]을 처리·버리지 않는다).
            if (Identity != null && IsTextBlanked(Identity)) return;
            if (HeroTriggersBlocked) return;   // v3.5 27153
            var techs = NebulaTechniques.Where(t => !IsTextBlanked(t)).ToList();
            if (techs.Count == 0) return;
            Say("전투 프로토콜: [[테크닉]] 업그레이드의 특수 능력을 모두 처리하고 버립니다.");
            // 웨이브4 재검사 — 처리 순서는 플레이어가 정한다(원문에 순서 지정이 없음).
            var remaining = techs.ToList();
            while (remaining.Count > 0 && !GameEnded)
            {
                Card next = remaining[0];
                if (remaining.Count > 1)
                {
                    var p = new ChoicePrompt { Title = "전투 프로토콜 — 처리 순서", PreviewCode = "22001a", Cancelable = false };
                    foreach (Card t in remaining) p.Add(t.Name, t);
                    int i = Choose(p);
                    if (i >= 0 && i < p.Options.Count) next = (Card)p.Options[i].Tag;
                }
                remaining.Remove(next);
                if (Play.Contains(next)) NebulaResolveTechniqueSpecial(next, "전투 프로토콜");
            }
            foreach (Card t in techs.ToList())
            {
                if (!Play.Contains(t)) continue;
                Say($"전투 프로토콜: '{t.Name}'을(를) 버립니다.");
                DiscardFromPlay(t, "전투 프로토콜");
            }
            Ui.Refresh();
        }

        /// <summary>사이버 개조 — [[테크닉]] 업그레이드를 플레이한 뒤 카드 2장(라운드당 1회).</summary>
        public void NebulaCyberModification()
        {
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). NebulaCyberUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("22001b", "cybernetic-upgrades"), Identity, Active)) return;
            // 웨이브4 재검사 — 선택 반응이라 사용 여부를 묻는다(거절하면 라운드 한도도 쓰지 않는다).
            var cp = new ChoicePrompt
            {
                Title = "사이버 개조",
                Message = "[[테크닉]] 업그레이드를 플레이했습니다. 카드 2장을 뽑을까요? (라운드당 1회)",
                PreviewCode = "22001b",
                CancelLabel = "넘어간다"
            };
            cp.Add("카드 2장을 뽑는다");
            if (Choose(cp) != 0) return;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("22001b", "cybernetic-upgrades"), Identity, Active);
            NebulaCyberUsed = true;
            Say("사이버 개조: [[테크닉]] 업그레이드를 플레이해 카드 2장을 뽑습니다.");
            DrawToHand(2);
            Ui.Refresh();
        }

        /// <summary>조우 덱 위 n장을 보고 1장을 버리고 나머지를 원하는 순서로 되돌린다(넓은 자세 22008).</summary>
        public void NebulaGlanceTop(int n, string reason)
        {
            // 웨이브4 재검사 — 예전에는 플레이어 덱(Deck)에서 뽑아 조우 덱에 넣고 있었다.
            // 조우 덱이 모자라면 TopEncounter 가 버린 더미를 섞고 가속 토큰을 놓는다.
            var top = new List<Card>();
            for (int i = 0; i < n; i++)
            {
                Card c = TopEncounter();
                if (c == null) break;
                top.Add(c);
            }
            if (top.Count == 0) { Say($"{reason}: 조우 덱이 비어 있습니다."); return; }
            var p = new ChoicePrompt { Title = reason + " — 버릴 카드", PreviewCode = "22008", Cancelable = false };
            foreach (Card c in top) p.Add(c.Name + " 버리기", c);
            int i2 = Choose(p);
            Card drop = i2 >= 0 && i2 < p.Options.Count ? (Card)p.Options[i2].Tag : top[0];
            var rest = top.Where(c => c != drop).ToList();
            drop.Zone = Zone.EncounterDiscard;
            EncounterDiscard.Add(drop);
            Say($"{reason}: '{drop.Name}'을(를) 버립니다.");
            // 남은 카드는 원하는 순서로 되돌린다 — 맨 위에 올 카드를 고르게 한다.
            while (rest.Count > 1)
            {
                var q = new ChoicePrompt { Title = reason + " — 맨 위에 올 카드", PreviewCode = "22008", Cancelable = false };
                foreach (Card c in rest) q.Add(c.Name, c);
                int qi = Choose(q);
                Card first = qi >= 0 && qi < q.Options.Count ? (Card)q.Options[qi].Tag : rest[0];
                rest.Remove(first);
                EncounterDeck.Insert(0, first);
                // 다음에 고르는 카드가 그 아래로 가도록 삽입 위치를 한 칸씩 내린다.
                // (남은 카드가 1장이면 아래에서 그 아래에 넣는다.)
                if (rest.Count == 1)
                {
                    EncounterDeck.Insert(1, rest[0]);
                    rest.Clear();
                }
            }
            if (rest.Count == 1) EncounterDeck.Insert(0, rest[0]);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 워 머신 — 탄약

        /// <summary>워 머신의 탄약 카운터(아이덴티티 카운터).</summary>
        public int WmAmmo => IsWarMachine && Identity != null ? Identity.Counters : 0;

        public void WmSetAmmo(int n, string reason)
        {
            if (Identity == null) return;
            Identity.Counters = Math.Max(0, n);
            Say($"{reason}: 탄약 카운터 {Identity.Counters}개");
            Ui.Refresh();
        }

        public void WmAddAmmo(int n, string reason)
        {
            if (!IsWarMachine || Identity == null || n <= 0) return;
            Identity.Counters += n;
            Say($"{reason}: 탄약 카운터 +{n} → {Identity.Counters}개");
            Ui.Refresh();
        }

        /// <summary>탄약 n개를 제거한다 — 모자라면 false(효과를 시작하지 않는다).</summary>
        public bool WmSpendAmmo(int n, string reason)
        {
            if (!IsWarMachine || Identity == null) return false;
            if (n <= 0) return true;
            if (Identity.Counters < n)
            {
                Say($"{reason}: 탄약 카운터가 {n}개 필요합니다. (지금 {Identity.Counters}개)");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            Identity.Counters -= n;
            Say($"{reason}: 탄약 카운터 -{n} → {Identity.Counters}개");
            Ui.Refresh();
            return true;
        }

        /// <summary>형태 전환 — 히어로가 되면 장전(탄약 5), 일상이 되면 탄약을 모두 버린다.</summary>
        public void WmOnFormChanged()
        {
            if (!IsWarMachine || Identity == null) return;
            if (Form == Form.Hero)
            {
                // 웨이브4 재검사(23) — 장전 완료는 선택 반응이고 "탄약 카운터 5개를 놓는다"라
                //   기존 탄약에 더한다(5개로 맞추는 게 아니다).
                var lp = new ChoicePrompt
                {
                    Title = "장전 완료",
                    Message = "히어로 형태로 변신했습니다. 워 머신에게 탄약 카운터 5개를 놓을까요?",
                    PreviewCode = "23001a",
                    CancelLabel = "넘어간다"
                };
                lp.Add("탄약 카운터 5개를 놓는다");
                if (Choose(lp) == 0) WmAddAmmo(5, "장전 완료");
            }
            else
            {
                if (Identity.Counters > 0) WmSetAmmo(0, "제임스 로즈 — 탄약을 모두 버립니다");
            }
            // 개량 섀시 — 히어로로 변신한 뒤 소진하면 강인함.
            Card armor = Play.FirstOrDefault(c => c.Def.Code == "23004" && !c.Exhausted && !IsTextBlanked(c));
            if (armor != null && Form == Form.Hero)
            {
                var p = new ChoicePrompt
                {
                    Title = armor.Name,
                    Message = "히어로 형태로 변신했습니다. 개량 섀시를 소진해 강인함 상태 카드를 줄까요?",
                    PreviewCode = "23004",
                    CancelLabel = "넘어간다"
                };
                p.Add("소진한다 — 강인함");
                if (Choose(p) == 0)
                {
                    armor.Exhausted = true;
                    AddStatus(Identity, Status.Tough, "강인함");
                    Say("개량 섀시: 강인함 상태 카드를 받습니다.");
                    Ui.Refresh();
                }
            }
        }

        /// <summary>제임스 로즈 — 버린 더미의 워 머신 카드 1장을 덱에 섞어 넣는다(페이즈 1회).</summary>
        public bool WmAlterAction()
        {
            if (!IsWarMachine) return false;
            if (Form != Form.AlterEgo) { Say("제임스 로즈의 행동은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). WmAlterUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("23001b", "action"), Identity, Active)) { Say("제임스 로즈의 행동은 페이즈당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var pool = Discard.Where(c => c.Def.Set == "warm").ToList();
            if (pool.Count == 0) { Say("제임스 로즈: 버린 더미에 워 머신 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
            var p = new ChoicePrompt { Title = "제임스 로즈", PreviewCode = "23001b", CancelLabel = "취소" };
            foreach (Card c in pool) p.Add(c.Name, c);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return true;
            Card pick = (Card)p.Options[i].Tag;
            Discard.Remove(pick);
            ResetCard(pick);
            pick.Zone = Zone.Deck;
            Deck.Add(pick);
            Shuffle(Deck);
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("23001b", "action"), Identity, Active);
            WmAlterUsed = true;
            Say($"제임스 로즈: {pick.Name}을(를) 덱에 섞어 넣습니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════════════ 발키리 — 죽음의 빛

        /// <summary>발키리 플레이어(2인에서 활성 플레이어가 아니어도). 없으면 null.</summary>
        public PlayerState ValkyriePlayer =>
            Players.FirstOrDefault(p => p != null && !p.Defeated && p.HeroDef != null && p.HeroDef.Code == "25001a");

        /// <summary>죽음의 빛 카드(따로 놓였거나 적에게 장착됨). 없으면 null.</summary>
        public Card ValkyrieDeathGlowCard
        {
            get
            {
                if (Identity != null)
                {
                    Card own = Identity.Attachments.FirstOrDefault(a => a.Def.Code == "25002");
                    if (own != null) return own;
                }
                foreach (Card m in Enemies)
                    if (m != null && m.Attachments != null)
                    {
                        Card a = m.Attachments.FirstOrDefault(x => x.Def.Code == "25002");
                        if (a != null) return a;
                    }
                return SetAside.FirstOrDefault(c => c.Def.Code == "25002");
            }
        }

        /// <summary>죽음의 빛이 장착된 적(없으면 null).</summary>
        public Card ValkyrieDeathGlowEnemy
        {
            get
            {
                foreach (Card m in Enemies)
                    if (m != null && m.Attachments != null && m.Attachments.Any(a => a.Def.Code == "25002")) return m;
                return null;
            }
        }

        /// <summary>
        /// v3.7 (0-21) — 덱 밖에 따로 놓여 플레이어가 쓰는 특수 카드(발키리 '죽음의 빛' 등).
        /// 닥터 스트레인지의 인보케이션 덱처럼 **턴 종료 / 덱 / 버린 카드 밑 영역**에 그린다.
        /// (조우 카드·빌런·음모처럼 따로 놓는 적측 카드는 제외한다.)
        /// </summary>
        public List<Card> OutOfDeckPlayerCards
        {
            get
            {
                var list = new List<Card>();
                foreach (Card c in SetAside)
                {
                    if (c == null || c.Def == null) continue;
                    if (c.Def.Faction == Faction.Encounter) continue;
                    switch (c.Def.Kind)
                    {
                        case CardType.Upgrade:
                        case CardType.Support:
                        case CardType.Ally:
                        case CardType.Event:
                            list.Add(c);
                            break;
                    }
                }
                return list;
            }
        }

        /// <summary>셋업 — 죽음의 빛을 게임 밖에 따로 놓는다.</summary>
        private void ValkyrieSetup()
        {
            // 웨이브4 재검사(25) — 셋업이 겹쳐 불려도 죽음의 빛은 1장만 따로 놓는다.
            if (SetAside.Any(c => c.Def != null && c.Def.Code == "25002")) return;
            Card dg = NewCard("25002");
            dg.Zone = Zone.SetAside;
            dg.Owner = Active;
            SetAside.Add(dg);
            Say("셋업: 죽음의 빛을 게임 밖에 따로 놓습니다.");
        }

        /// <summary>'죽음의 감지' — 따로 놓은 죽음의 빛을 손에 있는 것처럼 플레이한다.</summary>
        public bool ValkyrieSenseDeath()
        {
            if (!IsValkyrie) return false;
            if (!RequirePlayerPhase()) return true;
            // 구간24 재검수 — 아이덴티티 본문이 무효면 죽음의 감지도 없다.
            if (Identity != null && IsTextBlanked(Identity)) { Say("죽음의 감지: 아이덴티티 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Form != Form.Hero) { Say("죽음의 감지는 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // 웨이브4 재검사(25) — "따로 놓은" 죽음의 빛만 손에 있는 것처럼 플레이한다.
            //  이미 장착됐거나 버린 더미에 있는 죽음의 빛은 이 능력으로 낼 수 없다.
            Card dg = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "25002");
            if (dg == null)
            {
                Say("따로 놓인 죽음의 빛이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간24 A4 — 손에 있는 것처럼 플레이하므로 손패로 옮겨 정식 PlayCard를 태운다
            // (비용 보정·플레이 차단·결제 취소·플레이한 뒤 후처리가 모두 공용 경로를 거친다).
            // 플레이하지 못하고 손에 남으면 다시 게임 밖에 따로 놓는다(조캐스타 26013과 같은 방식).
            SetAside.Remove(dg);
            dg.Zone = Zone.Hand;
            dg.Owner = Active;
            Hand.Add(dg);
            bool played = PlayCard(dg);
            // 구간22 재검수와 같은 판정 — 플레이에 성공해 손으로 돌아온 경우는
            // 그대로 손에 두고, 실패했을 때만 다시 따로 놓는다.
            if (!played && Hand.Contains(dg))
            {
                Hand.Remove(dg);
                dg.Zone = Zone.SetAside;
                if (!SetAside.Contains(dg)) SetAside.Add(dg);
                Ui.Refresh();
            }
            else Ui.Animate(AnimKind.Banner, null, "죽음의 빛!");
            return true;
        }

        /// <summary>"오늘은 아니야." — 죽음의 빛을 떼어내 게임 밖에 따로 놓는다.</summary>
        public void ValkyrieNotToday()
        {
            if (!IsValkyrie) return;
            if (!RequirePlayerPhase()) return;
            if (Identity != null && IsTextBlanked(Identity)) { Say("\"오늘은 아니야.\": 아이덴티티 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return; }
            Card dg = ValkyrieDeathGlowCard;
            // 웨이브4 재검사(25) — "떼어내"는 장착된 죽음의 빛에만 쓴다(따로 놓인 상태에서는 효과 없음).
            if (dg == null || dg.Host == null) { Say("장착된 죽음의 빛이 없습니다."); Ui.Sound(SoundKind.Deny); return; }
            if (dg.Host != null && dg.Host.Attachments.Contains(dg)) dg.Host.Attachments.Remove(dg);
            dg.Host = null;
            ResetCard(dg);
            dg.Zone = Zone.SetAside;
            if (!SetAside.Contains(dg)) SetAside.Add(dg);
            Say("죽음의 빛을 떼어내 게임 밖에 따로 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>죽음의 빛이 장착된 적을 격파한 뒤 — 죽음의 빛을 따로 놓고, 발키리가 격파했으면 준비.</summary>
        public void Wave4OnEnemyDefeated(Card enemy)
        {
            if (enemy == null || GameEnded) return;
            Card dg = enemy.Attachments != null ? enemy.Attachments.FirstOrDefault(a => a.Def.Code == "25002") : null;
            if (dg == null) return;
            PlayerState valk = ValkyriePlayer;
            // 웨이브4 재검사(25) — 격파 출처를 이 격파 시점으로 확정한다.
            //  · 지금 해결 중인 공격(StrikeAndRetaliate 안)의 공격자가 발키리면 "공격해 격파".
            //  · 공격 이벤트를 직접 피해로 해결하는 경로도 발키리의 공격으로 본다.
            //  · Wave4LastAttacker는 대상까지 일치할 때만 쓴다(옛 공격 기록으로 오발동 방지).
            // 구간14 재검수 C — 로켓 피해 귀속과 같은 출처 판정(출처 카드+조종자).
            // 공격 능력 업그레이드(권총류) 피해도 발키리의 공격이고, 동료 능력
            // 피해는 발키리가 격파한 것이 아니다.
            Card dmgSrc = CurrentEffectSourceCard;
            bool byValkyrieAttack = valk != null &&
                (GmwCurrentStrikeAttacker == valk.Identity ||
                 (ResolvingEventCard != null && HasTrait(ResolvingEventCard, "Attack") && Active == valk) ||
                 (dmgSrc != null && DamageDealtByPlayer(valk, false) &&
                  (HasTrait(dmgSrc, "Attack") ||
                   (dmgSrc.Def != null && dmgSrc.Def.TextEn != null && dmgSrc.Def.TextEn.Contains("(attack)")))) ||
                 (Wave4LastAttacker == valk.Identity &&
                  (Wave4LastAttackTarget == null || Wave4LastAttackTarget == enemy)));
            // 공격이 아닌 발키리 본인 카드(이벤트·업그레이드·서포트) 피해로 격파해도
            // "발키리가 격파"라 준비는 된다(발할라는 공격 전용).
            bool byValkyrie = byValkyrieAttack ||
                (valk != null && DamageDealtByPlayer(valk, false));
            Wave4LastAttacker = null;
            Wave4LastAttackTarget = null;
            // 본문이 무효면 강제 난입 자체가 없다(장착물은 격파 정리 경로로 버려진다).
            if (IsTextBlanked(dg)) return;
            enemy.Attachments.Remove(dg);
            dg.Host = null;
            ResetCard(dg);
            dg.Zone = Zone.SetAside;
            if (!SetAside.Contains(dg)) SetAside.Add(dg);
            Say($"죽음의 빛: {enemy.Name}이(가) 격파되어 게임 밖에 따로 놓습니다.");
            if (byValkyrie) ValkyrieReadyFromDeathGlow();
            ValkyrieAfterDeathGlowDefeat(enemy, byValkyrieAttack);
            Ui.Refresh();
        }

        /// <summary>발키리가 죽음의 빛이 장착된 적을 격파 → 발키리를 준비시킨다.</summary>
        public void ValkyrieReadyFromDeathGlow()
        {
            PlayerState valk = ValkyriePlayer;
            if (valk == null || valk.Identity == null) return;
            using (As(valk))
            {
                // 준비 금지·추가 비용(미스터 피어 등)은 공용 TryReady가 판정한다.
                if (TryReady(valk.Identity, "죽음의 빛"))
                {
                    Say("죽음의 빛: 발키리를 준비시킵니다.");
                    Ui.Animate(AnimKind.Banner, null, "준비!");
                }
            }
        }

        /// <summary>격파 뒤 반응 — 발할라(카드 1장 + 피해 1 치료) · 발키리오르의 비행(위협 5).</summary>
        public void ValkyrieAfterDeathGlowDefeat(Card enemy, bool byValkyrieAttack = false)
        {
            PlayerState valk = ValkyriePlayer;
            if (valk == null || GameEnded) return;
            using (As(valk))
            {
                // 발할라(25004) — "발키리가 공격해 격파한 뒤"에만 반응한다(동료·다른 플레이어 격파 제외).
                Card valhalla = byValkyrieAttack
                    ? Play.FirstOrDefault(c => c.Def.Code == "25004" && !c.Exhausted && !IsTextBlanked(c))
                    : null;
                if (valhalla != null)
                {
                    var p = new ChoicePrompt
                    {
                        Title = valhalla.Name,
                        Message = "발키리가 죽음의 빛이 장착된 적을 공격해 격파했습니다. 발할라를 소진해 카드 1장을 뽑고 피해 1점을 치료할까요?",
                        PreviewCode = "25004",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("소진한다");
                    if (Choose(p) == 0)
                    {
                        valhalla.Exhausted = true;
                        Say("발할라: 카드 1장을 뽑고 피해 1점을 치료합니다.");
                        DrawToHand(1);
                        if (!GameEnded) Heal(Identity, 1);
                    }
                }
                // 발키리오르의 비행(25008) — 장착된 적이 격파된 뒤라면 누가 격파했든 반응하고,
                //  여러 장이 있으면 장마다 따로 반응할 수 있다.
                foreach (Card flight in Play.Where(c => c.Def.Code == "25008" && !IsTextBlanked(c)).ToList())
                {
                    if (GameEnded || !Play.Contains(flight)) break;
                    var q = new ChoicePrompt
                    {
                        Title = flight.Name,
                        Message = "죽음의 빛이 장착된 적이 격파되었습니다. 발키리오르의 비행을 버리고 음모 하나에서 위협 5를 제거할까요?",
                        PreviewCode = "25008",
                        CancelLabel = "넘어간다"
                    };
                    q.Add("버린다 — 위협 5 제거");
                    if (Choose(q) != 0) continue;
                    DiscardFromPlay(flight, "발키리오르의 비행");
                    Card s = PickSchemeForThreatRemoval(5);
                    // 저지 능력이 아니라 직접 위협 제거다(순찰·혼란의 저지 제한을 받지 않는다).
                    if (s != null) RemoveThreat(s, 5, "발키리오르의 비행", ThreatRemovalSource.Direct);
                }
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 드래곤팽(25006)의 <b>추가분</b> — 상시 +1은 Players.HeroAtk에 들어 있으므로
        /// 여기서는 죽음의 빛이 장착된 적을 공격할 때의 추가 +1만 돌려준다(합계 +2, 이중 계산 방지).
        /// </summary>
        public int ValkyrieAttackBonus(Card target)
        {
            if (!IsValkyrie || target == null || Form != Form.Hero) return 0;
            bool dg = target.Attachments != null && target.Attachments.Any(a => a.Def.Code == "25002");
            int v = 0;
            if (dg && Play.Any(c => c.Def.Code == "25006" && !IsTextBlanked(c))) v += 1;   // 드래곤팽 추가분
            return v;
        }

        /// <summary>
        /// 발키리의 창(25005)의 <b>추가분</b> — 상시 +1은 Players.HeroDef_에 들어 있으므로
        /// 여기서는 죽음의 빛이 장착된 적을 방어할 때의 추가 +1만 돌려준다(합계 +2, 이중 계산 방지).
        /// </summary>
        public int ValkyrieDefenseBonus(Card attacker)
        {
            if (!IsValkyrie || attacker == null || Form != Form.Hero) return 0;
            bool dg = attacker.Attachments != null && attacker.Attachments.Any(a => a.Def.Code == "25002");
            int v = 0;
            if (dg && Play.Any(c => c.Def.Code == "25005" && !IsTextBlanked(c))) v += 1;   // 발키리의 창 추가분
            return v;
        }

        /// <summary>아더월드의 문제(25028) — 죽음의 빛이 장착된 적을 공격할 수 없다.</summary>
        public bool ValkyrieAttackBlocked(Card target)
        {
            return ValkyrieAttackBlocked(Identity, target, true);
        }

        /// <summary>공격자가 발키리 본인일 때만 아더월드의 문제(25028)가 막는다(동료 공격은 허용).</summary>
        public bool ValkyrieAttackBlocked(Card attacker, Card target, bool announce = false)
        {
            PlayerState valk = ValkyriePlayer;
            if (valk == null || attacker == null || attacker != valk.Identity || target == null) return false;
            if (!valk.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "25028" && !IsTextBlanked(a))) return false;
            if (target.Attachments == null || !target.Attachments.Any(a => a.Def != null && a.Def.Code == "25002")) return false;
            if (announce)
            {
                Say("아더월드의 문제: 죽음의 빛이 장착된 적은 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
            }
            return true;
        }

        // ══════════════════════════════════════════════════════ 비전 — 밀도 형태

        public static bool IsDensityForm(string code) => code == "26002" || code == "26002b";

        /// <summary>지금 밀도 형태가 밀집인가(26002b 가 앞면).</summary>
        public bool VisionDense => VisionDensityCard != null && !VisionDensityCard.FaceDown && VisionDensityCard.Def.Code == "26002b";

        /// <summary>지금 밀도 형태가 비실체인가(26002 가 앞면).</summary>
        public bool VisionIntangible => VisionDensityCard != null && !VisionDensityCard.FaceDown && VisionDensityCard.Def.Code == "26002";

        /// <summary>앞면 밀도 형태 업그레이드.</summary>
        public Card VisionDensityCard =>
            Play.FirstOrDefault(c => c.Def != null && IsDensityForm(c.Def.Code) && !c.FaceDown);

        private void VisionSetup()
        {
            foreach (string code in new[] { "26002", "26002b" })
            {
                if (Play.Any(c => c.Def.Code == code)) continue;
                Card c = NewCard(code);
                c.Zone = Zone.Play;
                c.FaceDown = code != "26002";
                c.MaxHp = 0;
                Play.Add(c);
            }
            Say("셋업: 밀도 형태 업그레이드를 '비실체' 면이 앞면이 되도록 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>밀도 조작 — 밀도 형태를 뒤집는다(라운드당 1회).</summary>
        public bool VisionFlipDensity(string reason = null)
        {
            if (!IsVision) return false;
            if (Identity != null && IsTextBlanked(Identity)) { Say("밀도 조작: 아이덴티티 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Form != Form.Hero) { Say("밀도 조작은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). VisionDensityUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("26001a", "density-manipulation"), Identity, Active))
            {
                Say("밀도 조작은 라운드당 1회만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var forms = Play.Where(c => c.Def != null && IsDensityForm(c.Def.Code)).ToList();
            if (forms.Count < 2) return true;
            bool toDense = VisionIntangible;
            foreach (Card c in forms) c.FaceDown = (c.Def.Code == "26002b") != toDense;
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("26001a", "density-manipulation"), Identity, Active);
            VisionDensityUsed = true;
            Say($"밀도 형태 → {(toDense ? "밀집" : "비실체")}" + (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"));
            Ui.Animate(AnimKind.Banner, null, toDense ? "밀집!" : "비실체!");
            Ui.Sound(SoundKind.Transform);
            RecalcIdentity();
            Ui.Refresh();
            VisionAfterFormChanged(toDense);
            return true;
        }

        private void VisionOnFormChanged()
        {
            // 형태(히어로/일상) 전환은 밀도 형태를 바꾸지 않는다.
            // v3.15.12 — C7: 밀집의 '반응: 바꾼 뒤 1장'은 **밀도 형태를 바꿀 때만**이다.
            //  (전에는 히어로↔일상 전환에도 불려 턴마다 공짜로 1장을 뽑았다.)
            if (!IsVision || GameEnded) return;
        }

        /// <summary>
        /// v3.15.12 — C6: 오염된 프로그램(26028)이 아이덴티티에 붙어 있으면 밀도 형태 업그레이드의
        /// 본문을 키워드를 제외하고 없는 것으로 본다(공격·방어 불가 / +2/+2 / 피해 -2 / 반응 드로우가 모두 꺼진다).
        /// </summary>
        public bool VisionDensityBlanked =>
            Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "26028" && !IsTextBlanked(a));   // 구간24 재검수 — 오염된 프로그램 자체가 무효면 밀도 본문도 살아난다

        private void VisionAfterFormChanged(bool toDense)
        {
            if (GameEnded) return;
            if (toDense && !VisionDensityBlanked) VisionDenseResponse();
            // 웨이브4 재검사(26) — 밀도 제어(26007)는 히어로 반응이라 장수마다 각각 쓸 수 있고,
            //   가져올 비전 이벤트도 고른다. 오염된 프로그램(26028)이 무효로 만드는 것은
            //   밀도 형태 업그레이드 본문뿐이라 밀도 제어 자체는 그대로 발동한다.
            foreach (Card control in Play.Where(c => c.Def != null && c.Def.Code == "26007" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || !Play.Contains(control)) continue;
                var events = Discard.Where(c => c.Def != null && c.Def.Set == "vision" && c.Def.Kind == CardType.Event).ToList();
                if (events.Count == 0) continue;
                var p = new ChoicePrompt
                {
                    Title = control.Name,
                    Message = "밀도 형태를 바꿨습니다. 밀도 제어를 버리고 버린 더미의 비전 이벤트 1장을 손에 넣을까요?",
                    PreviewCode = "26007",
                    CancelLabel = "넘어간다"
                };
                foreach (Card ev in events) p.Add(ev.Name + " 가져오기", ev);
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) continue;
                Card pick = (Card)p.Options[i].Tag;
                DiscardFromPlay(control, "밀도 제어");
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                Hand.Add(pick);
                Say($"밀도 제어: {pick.Name}을(를) 손에 넣습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>밀집으로 바꾼 뒤 카드 1장.</summary>
        private void VisionDenseResponse()
        {
            if (GameEnded) return;
            // 웨이브4 재검사(26) — 밀집의 드로우는 선택 반응(Response)이다.
            var p = new ChoicePrompt
            {
                Title = "밀집",
                Message = "밀집 형태로 바꿨습니다. 카드 1장을 뽑을까요?",
                PreviewCode = "26002b",
                CancelLabel = "넘어간다"
            };
            p.Add("카드 1장을 뽑는다");
            if (Choose(p) != 0) return;
            Say("밀집: 카드 1장을 뽑습니다.");
            DrawToHand(1);
            Ui.Refresh();
        }

        /// <summary>비실체 — 비전은 공격하거나 방어할 수 없다.</summary>
        public bool VisionCannotAttack => IsVision && Form == Form.Hero && VisionIntangible && !VisionDensityBlanked;
        public bool VisionCannotDefend => IsVision && Form == Form.Hero && VisionIntangible && !VisionDensityBlanked;

        // ══════════════════════════════════════════════════════ 피해 · 수치 훅

        /// <summary>공격자(발키리 공격 직전 등) — 마지막으로 공격한 캐릭터(격파 반응 판정용).</summary>
        public Card Wave4LastAttacker;
        /// <summary>마지막 공격의 대상 — 죽음의 빛 격파 출처가 옛 공격 기록에 끌려가지 않게 함께 본다.</summary>
        public Card Wave4LastAttackTarget;

        /// <summary>StrikeTarget(공격 피해) 직전 — 대상에 따른 피해 보정.</summary>
        public int Wave4ModifyAttackDamage(int amount, Card target, Card attacker, string source)
        {
            if (target == null || amount <= 0) return amount;
            // 비전 — 비실체: 각 공격에서 받는 피해 2 감소.
            if (IsVision && target == Identity && VisionIntangible && !VisionDensityBlanked)   // 웨이브4 재검사(26) — 비실체 피해 감소는 형태 제한이 없다
            {
                int before = amount;
                amount = Math.Max(0, amount - 2);
                if (before != amount) Say($"비실체: 받는 피해 -2 ({before} → {amount})");
                if (amount <= 0) { Ui.Sound(SoundKind.Thwart); return 0; }
            }
            // 네뷸라 — 넓은 자세: 각 공격에서 받는 피해 1 감소(장수만큼).
            if (IsNebula && target == Identity && Form == Form.Hero)
            {
                int n = Play.Count(c => c.Def.Code == "22008" && !IsTextBlanked(c));
                if (n > 0)
                {
                    int before = amount;
                    amount = Math.Max(0, amount - n);
                    if (before != amount) Say($"넓은 자세: 받는 피해 -{n} ({before} → {amount})");
                    if (amount <= 0) { Ui.Sound(SoundKind.Thwart); return 0; }
                }
            }
            // v3.15.12 — C11: 야수 모드(24014)의 +1은 비공격 피해용(Wave4ModifyAnyDamage)에만 둔다.
            //  (공격 피해는 StrikeTarget → DealDamage 를 거치므로 여기서 또 더하면 +2가 된다.)
            // v3.15.12 — 26015 빅터 맨차: 각 공격에서 받는 피해 -1.
            if (target.Def != null && target.Def.Code == "26015" && !IsTextBlanked(target))
            {
                int before = amount;
                amount = Math.Max(0, amount - 1);
                if (before != amount) Say($"빅터 맨차: 받는 피해 -1 ({before} → {amount})");
            }
            // 컨트롤러(24024) — 공격 피해에 그 캐릭터의 공격 값만큼 더한다.
            if (attacker != null && attacker.Def != null && attacker.Def.Code == "24024" && !IsTextBlanked(attacker))
            {
                // 재검사 — 공격 값은 보정까지 포함한 현재 값이다(동료는 AllyAtk,
                //  아이덴티티는 그 소유 플레이어의 HeroAtk. 교차 방어 대상도 마찬가지).
                PlayerState targetOwner = PlayerOf(target);
                int atk = targetOwner != null ? targetOwner.HeroAtk
                        : target.Def != null && target.Def.Kind == CardType.Ally ? AllyAtk(target)
                        : target.Def != null ? Math.Max(0, target.Def.Atk + target.TempAtk) : 0;
                if (atk > 0)
                {
                    amount += atk;
                    Say($"컨트롤러: 그 캐릭터의 공격 값만큼 피해 +{atk} → {amount}");
                }
            }
            // 제트팩(24039) — 장착된 하수인이 공격으로 피해를 받으려 할 때 조우 덱 위를 버리고 부스트 아이콘만큼 감소.
            if (target.Attachments != null && target.Attachments.Any(a => a.Def.Code == "24039" && !IsTextBlanked(a)))
            {
                Card top;
                int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                if (top != null)
                {
                    Say($"제트팩: 조우 덱 위 {top.Name} (부스트 아이콘 {icons})");
                    if (icons > 0)
                    {
                        int before = amount;
                        amount = Math.Max(0, amount - icons);
                        Say($"제트팩: 공격 피해 -{icons} ({before} → {amount})");
                    }
                }
            }
            return amount;
        }

        /// <summary>공격이 아닌 피해에도 적용되는 보정(야수 모드).</summary>
        public int Wave4ModifyAnyDamage(int amount, Card target, string source)
        {
            if (target == null || amount <= 0) return amount;
            // 재검사 — 야수 모드(24014)는 부가 음모라 SideSchemes에 있다. MtsFindInPlay는
            //  플레이어 Play만 봐서 실제로는 한 번도 발동하지 않았다. 장수만큼 각각 +1.
            int modes = SideSchemes.Concat(AllPlay)
                .Where(c => c != null && c.Def != null && c.Def.Code == "24014" && !IsTextBlanked(c))
                .Distinct().Count();
            if (modes > 0 && IsFriendlyCharacter(target) && (target.Stunned || target.Confused))
            {
                amount += modes;
                Say($"야수 모드: 기절·혼란 상태인 {target.Name}이(가) 받는 피해 +{modes} → {amount}");
            }
            return amount;
        }

        public bool IsFriendlyCharacter(Card c)
        {
            if (c == null || c.Def == null) return false;
            // 재검사 — 아군 캐릭터는 전 플레이어의 아이덴티티·동료다.
            if (Players.Any(p => p != null && !p.Defeated && p.Identity == c)) return true;
            if (c.Def.Kind == CardType.Ally && AllPlay.Contains(c)) return true;
            return false;
        }

        // ══════════════════════════════════════════════════════ 수치 보정 (Players.cs 에서 부름)

        internal int Wave4HeroAtkBonus()
        {
            if (Identity == null || Form != Form.Hero) return 0;
            int v = 0;
            // 비전 — 밀집: 공격 +2
            if (IsVision && VisionDense && !VisionDensityBlanked) v += 2;
            // 웨이브4 재검사 — 자기 보존(22029): 가모라 히어로도 공격 +1(동료만 적용되고 있었다).
            if (Identity != null && Identity.Def != null && Identity.Def.Code == "18001a") v += Wave4BGamoraBonus(Identity);
            // 네뷸라 — 굴하지 않는 집념: 공격 +1
            if (IsNebula && Play.Any(c => c.Def.Code == "22006" && !IsTextBlanked(c))) v += 1;
            return v;
        }

        internal int Wave4HeroThwBonus()
        {
            if (Identity == null || Form != Form.Hero) return 0;
            int v = 0;
            if (IsNebula && Play.Any(c => c.Def.Code == "22006" && !IsTextBlanked(c))) v += 1;
            return v;
        }

        internal int Wave4HeroDefBonus()
        {
            if (Identity == null || Form != Form.Hero) return 0;
            int v = 0;
            if (IsVision && VisionDense && !VisionDensityBlanked) v += 2;
            return v;
        }

        internal int Wave4HeroRetaliateBonus()
        {
            if (Identity == null || Form != Form.Hero) return 0;
            int v = 0;
            if (IsNebula && Play.Any(c => c.Def.Code == "22007" && !IsTextBlanked(c))) v += 1;   // 무기 명인
            if (IsVision && VisionDense && Play.Any(c => c.Def.Code == "26006" && !IsTextBlanked(c))) v += 1;  // 비전의 망토
            return v;
        }

        /// <summary>일상 형태 손패 보정 — 비전이 비실체면 +1.</summary>
        internal int Wave4HandBonus()
        {
            if (Identity == null || Form != Form.AlterEgo) return 0;
            if (IsVision && VisionIntangible && !IsTextBlanked(Identity)) return 1;   // 웨이브4 재검사(26) — 일상 면 능력이라 밀도 본문 무효와 무관
            return 0;
        }

        /// <summary>일상 형태 회복 보정 — 비전이 밀집이면 +2.</summary>
        internal int Wave4RecBonus()
        {
            if (Identity == null || Form != Form.AlterEgo) return 0;
            if (IsVision && VisionDense && !IsTextBlanked(Identity)) return 2;   // 웨이브4 재검사(26) — 일상 면 능력이라 밀도 본문 무효와 무관
            return 0;
        }

        /// <summary>확고 — 비전의 망토(비실체) · 네뷸라 굴하지 않는 집념.</summary>
        internal bool Wave4IsStalwart()
        {
            if (Identity == null) return false;
            if (IsVision && VisionIntangible && Play.Any(c => c.Def.Code == "26006" && !IsTextBlanked(c))) return true;
            if (IsNebula && Form == Form.Hero && Play.Any(c => c.Def.Code == "22006" && !IsTextBlanked(c))) return true;
            return false;
        }

        /// <summary>경호·순찰·위기 무시 — 네뷸라 회피 기동(히어로 형태).</summary>
        public bool Wave4IgnoresGuard
        {
            get { return IsNebula && Form == Form.Hero && Play.Any(c => c.Def.Code == "22005" && !IsTextBlanked(c)); }
        }

        /// <summary>
        /// v3.15.12 — C4: 회피 기동(22005)은 순찰·위기 아이콘도 무시한다.
        /// (전에는 경호만 판정해 카드의 절반이 무효였다.)
        /// </summary>
        public bool Wave4IgnoresPatrol
        {
            get { return IsNebula && Form == Form.Hero && Play.Any(c => c.Def.Code == "22005" && !IsTextBlanked(c)); }
        }

        public bool Wave4IgnoresCrisis
        {
            get { return IsNebula && Form == Form.Hero && Play.Any(c => c.Def.Code == "22005" && !IsTextBlanked(c)); }
        }

        /// <summary>비행 — 워 머신 개량 섀시 · 비전 태양 보석 · 발키리 아라고른.</summary>
        internal bool Wave4AerialBonus()
        {
            foreach (Card c in Play)
            {
                if (c.Def == null || IsTextBlanked(c)) continue;
                if (c.Def.Code == "23004") return true;   // 개량 섀시
                if (c.Def.Code == "26005") return true;   // 태양 보석
                if (c.Def.Code == "25007") return true;   // 아라고른
            }
            return false;
        }

        /// <summary>최대 체력 보정 — 아라고른(+4).</summary>
        internal int Wave4HpBonus()
        {
            if (Play.Any(c => c.Def.Code == "25007" && !IsTextBlanked(c))) return 4;
            return 0;
        }

        /// <summary>동료 수치 보정 — 비비안(밀도 형태에 따라).</summary>
        internal int Wave4AllyAtkBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (IsVision && ally.Def.Code == "26003" && VisionDense && !IsTextBlanked(ally)) return 2;
            return 0;
        }

        internal int Wave4AllyThwBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (IsVision && ally.Def.Code == "26003" && VisionIntangible && !IsTextBlanked(ally)) return 2;
            return 0;
        }

        /// <summary>소진할 수 없는 '추가 비용' — 미스터 피어(24027): 준비에 정신 자원 1개.</summary>
        public bool Wave4ReadyExtraCost(Card c, string reason)
        {
            if (c == null) return true;
            // 재검사 — 이미 준비된 카드는 준비시키는 게 아니므로 추가 비용이 없다.
            //  (준비 단계 일괄 준비가 준비된 동료에게도 비용을 묻고 있었다.)
            if (!c.Exhausted) return true;
            // 확인 필요 1 — 대상은 어느 플레이어의 히어로·동료든 된다. 비용은 준비시키는
            // 플레이어(지금 Active 맥락)가 낸다: 미스터 피어가 그 플레이어와 교전 중일 때만.
            bool isHero = Players.Any(p => p != null && p.Identity == c);
            if (!isHero && (c.Def == null || c.Def.Kind != CardType.Ally)) return true;
            if (!Minions.Any(m => m.Def != null && m.Def.Code == "24027" && !IsTextBlanked(m) && (m.EngagedWith ?? Active) == Active)) return true;
            var mental = BuildPaymentOptions(null).Where(o => o.Type == "mental" || o.Type == "wild").ToList();
            if (mental.Count == 0)
            {
                Say($"미스터 피어: {reason} — 정신 자원이 없어 준비할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            var p = new ChoicePrompt
            {
                Title = "미스터 피어",
                Message = $"{reason}: 준비하려면 추가로 [mental] 자원 1개를 소비합니다.",
                PreviewCode = "24027",
                CancelLabel = "준비하지 않는다"
            };
            p.Add("정신 자원 1개 소비");
            if (Choose(p) != 0) return false;
            var req = new PaymentRequest
            {
                Title = "미스터 피어", CardKo = "미스터 피어",
                Message = "정신 자원 1개를 소비하세요.", Cost = 1, RequireMix = "m"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return false;
            ApplyPayment(pay, 1);
            return true;
        }
    }
}
