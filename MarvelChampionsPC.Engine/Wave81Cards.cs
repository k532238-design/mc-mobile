using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 8 — 아이스맨 팩(코드 46) 카드별 효과.
    /// 공용 상태·훅은 Wave81.cs, 등록은 Cards/Handlers/Wave81Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 시그니처 이벤트

        /// <summary>46009 북극의 공격 — 선택: 피해 4+동상 장착 / 동상 적에게 피해 6.</summary>
        public void W81ArcticAttack()
        {
            var frosted = Enemies.Where(e => W81HasFrostbite(e)).ToList();
            var p = new ChoicePrompt
            {
                Title = "북극의 공격",
                Message = "효과를 선택하세요.",
                CancelLabel = "취소"
            };
            p.Add("적에게 피해 4점 + 동상 장착", "mode1", "히어로 행동 (공격)");
            if (frosted.Count > 0)
                p.Add("동상이 장착된 적에게 피해 6점", "mode2", "히어로 행동 (공격)");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            if ((string)p.Options[i].Tag == "mode2")
            {
                Card t2 = frosted.Count == 1 ? frosted[0] : PickCharacter("북극의 공격 — 피해 6점을 줄 적", frosted);
                if (t2 == null) return;
                StrikeAndRetaliate(Identity, t2, 6, "북극의 공격", false);
                Ui.Refresh();
                return;
            }
            Card target = PickEnemy("북극의 공격 — 피해 4점을 줄 적");
            if (target == null) return;
            StrikeAndRetaliate(Identity, target, 4, "북극의 공격", false);
            if (!GameEnded && Enemies.Contains(target))
                W81AttachFrostbite(target, "북극의 공격");
            Ui.Refresh();
        }

        /// <summary>46010 아이스 블래스트 — 플레이어 지정, 빌런+교전 하수인에게 동상, 동상 적 전원 피해 3.</summary>
        public void W81IceBlast()
        {
            PlayerState chosen = Active;
            if (PlayerCount > 1)
            {
                var p = new ChoicePrompt
                {
                    Title = "아이스 블래스트",
                    Message = "빌런과 교전 중인 하수인에게 동상을 장착할 플레이어를 정하세요.",
                    CancelLabel = "취소"
                };
                foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated))
                    p.Add(pl.Label + " (" + pl.IdentityName + ")", pl, "플레이어 선택");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) return;
                chosen = (PlayerState)p.Options[i].Tag;
            }
            if (Villain != null) W81AttachFrostbite(Villain, "아이스 블래스트");
            foreach (Card m in Minions.Where(m => m.EngagedWith == chosen).ToList())
                if (!GameEnded) W81AttachFrostbite(m, "아이스 블래스트");
            foreach (Card e in Enemies.Where(e => W81HasFrostbite(e)).ToList())
            {
                if (GameEnded) break;
                DealDamage(e, 3, false, "아이스 블래스트");
            }
            Ui.Refresh();
        }

        /// <summary>46011 진정해! — 음모 위협 3 제거 + 적에게 동상 장착.</summary>
        public void W81ChillOut()
        {
            Card scheme = PickSchemeForThreatRemoval(3, true);
            if (scheme != null) RemoveThreat(scheme, 3, "진정해!", ThreatRemovalSource.HeroThwart);
            if (GameEnded) return;
            Card enemy = PickEnemy("진정해! — 동상을 장착할 적", true, true, true);
            if (enemy != null) W81AttachFrostbite(enemy, "진정해!");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 동료 등장 반응

        /// <summary>46013 글롭 — 등장 뒤 업그레이드 장착 적에게 피해 2(선택).</summary>
        public void W81GlobEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            var cands = Enemies.Where(e => e.Attachments != null &&
                e.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)).ToList();
            if (cands.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "글롭",
                Message = "업그레이드가 장착된 적에게 피해 2점을 주시겠습니까?",
                CancelLabel = "주지 않음"
            };
            p.Add("피해 2점", ally, "반응");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("글롭 — 피해 2점을 줄 적", cands);
            if (target != null) DealDamage(target, 2, false, "글롭");
            Ui.Refresh();
        }

        /// <summary>46019 섀도우캣 — 손에서 플레이한 뒤 부가 음모 아이콘을 라운드 끝까지 무효화(선택).</summary>
        public void W81ShadowcatEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded || !AllyEnteringFromHand) return;
            var schemes = SideSchemes.Where(s => s.Def != null).ToList();
            if (schemes.Count == 0) return;
            var p = new ChoicePrompt
            {
                Title = "섀도우캣",
                Message = "부가 음모 하나를 정해 라운드가 끝날 때까지 그 음모의 가속·증폭·위기·위험 아이콘을 무효화하시겠습니까?",
                CancelLabel = "하지 않음"
            };
            p.Add("음모 선택", ally, "반응");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card scheme = schemes.Count == 1 ? schemes[0] : PickCharacter("섀도우캣 — 아이콘을 무효화할 부가 음모", schemes);
            if (scheme == null) return;
            W81SchemeIconsSuppressed[scheme] = Round;
            Say($"섀도우캣: {Josa.Eun(scheme.Name)} 라운드가 끝날 때까지 가속·증폭·위기·위험 아이콘을 잃습니다.");
            Ui.Refresh();
        }

        /// <summary>46020 비크 — 손에서 플레이한 뒤 [[엑스맨]] 동료 수만큼 위협 제거(선택).</summary>
        public void W81BeakEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded || !AllyEnteringFromHand) return;
            int n = Play.Count(c => c.Def != null && c.Def.Kind == CardType.Ally && HasTrait(c, "X-Men"));
            if (n <= 0) return;
            var p = new ChoicePrompt
            {
                Title = "비크",
                Message = $"음모 하나에서 위협 {Josa.Eul(n)} 제거하시겠습니까? ([[엑스맨]] 동료 {n}명)",
                CancelLabel = "제거하지 않음"
            };
            p.Add("위협 제거", ally, "반응");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            Card scheme = PickSchemeForThreatRemoval(n);
            if (scheme != null) RemoveThreat(scheme, n, "비크");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 성향/기본 이벤트

        /// <summary>46016 받아라! — 업그레이드가 장착된 적에게 피해 7.</summary>
        public void W81TakeThat()
        {
            var cands = Enemies.Where(e => e.Attachments != null &&
                e.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade)).ToList();
            if (cands.Count == 0)
            {
                Say("받아라!: 업그레이드가 장착된 적이 없습니다.");
                Ui.Refresh();
                return;
            }
            Card target = cands.Count == 1 ? cands[0] : PickCharacter("받아라! — 피해 7점을 줄 적", cands);
            if (target != null) StrikeAndRetaliate(Identity, target, 7, "받아라!", false);
            Ui.Refresh();
        }

        /// <summary>
        /// 46018 압박 유지 격파 — 각 플레이어는 덱/버린 더미에서 [[공격]] 이벤트를 찾아 손에 넣을 수 있고,
        /// 단계 끝까지 [[공격]] 이벤트 피해 +1.
        /// </summary>
        public void W81KeepUpPressureDefeat()
        {
            W81AttackEventBonusCount++;
            Say("압박 유지: 단계가 끝날 때까지 각 [[공격]] 이벤트는 피해 1점을 추가로 줍니다.");
            foreach (PlayerState pl in PlayersInPlayerOrder().Where(x => x != null && !x.Defeated).ToList())
            {
                if (GameEnded) break;
                using (As(pl))
                {
                    var cands = Deck.Concat(Discard)
                        .Where(c => c.Def != null && c.Def.Kind == CardType.Event && HasTrait(c, "Attack"))
                        .ToList();
                    Shuffle(Deck);
                    if (cands.Count == 0)
                    {
                        Say($"압박 유지: {pl.Label}의 덱·버린 더미에 [[공격]] 이벤트가 없습니다.");
                        continue;
                    }
                    var p = new ChoicePrompt
                    {
                        Title = "압박 유지",
                        Message = $"{pl.Label}: 덱과 버린 더미에서 [[공격]] 이벤트 1장을 찾아 손에 넣으시겠습니까?",
                        CancelLabel = "찾지 않음"
                    };
                    p.Add("찾아 손에 넣기", pl.Identity, "격파될 때");
                    int i = Choose(p);
                    if (i < 0 || i >= p.Options.Count) continue;
                    Card found = cands.Count == 1 ? cands[0] : PickCharacter("압박 유지 — 가져올 [[공격]] 이벤트", cands);
                    if (found == null) continue;
                    Deck.Remove(found);
                    Discard.Remove(found);
                    ResetCard(found);
                    found.Zone = Zone.Hand;
                    EnterHand(Active, found);
                    Shuffle(Deck);
                    Say($"압박 유지: {Josa.Iga(pl.Label)} {Josa.QEul(found.Name)} 찾아 손에 넣습니다.");
                }
            }
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 의무 · 네메시스

        /// <summary>46024 다혈질 — 바비 드레이크 플레이어에게 주고 플레이 영역에 남는다.</summary>
        public bool W81ResolveObligation(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "46024") return false;
            PlayerState ice = W81IcemanPlayer() ?? Active;
            c.Owner = ice;
            c.Zone = Zone.Play;
            if (!ice.Play.Contains(c)) ice.Play.Add(c);
            Say("다혈질: 바비 드레이크 플레이어에게 줍니다. 동상을 장착할 때마다 피해 1점, 기본 회복 뒤 버릴 수 있습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>46024 다혈질 — 기본 회복 뒤 버리기(일상 반응, 선택).</summary>
        public void W81AfterBasicRecovery()
        {
            Card obl = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "46024" && !IsTextBlanked(c));
            if (obl == null || Form != Form.AlterEgo || GameEnded) return;
            var p = new ChoicePrompt
            {
                Title = "다혈질",
                Message = "기본 회복을 했습니다. 다혈질을 버리시겠습니까?",
                CancelLabel = "버리지 않음"
            };
            p.Add("다혈질 버리기", obl, "일상 반응");
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return;
            DiscardPlayerCard(obl);
            Say("다혈질: 의무 카드를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>덱 맨 위 카드를 버리고 자원 아이콘 수를 센다(파이로 세트 공용).</summary>
        public int W81DiscardTopCountResources(string source, PlayerState player)
        {
            using (As(player))
            {
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                if (Deck.Count == 0) return 0;
                Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) return 0;
                // 도미노 2배 확정 판정(2026-12-30) — 해로운 효과라도 도미노 본인
                // 덱(player)에서 버려지면 만능 자원을 무조건 2배로 센다.
                int icons = W71ResourceIconCount(top, player);
                Say($"{source}: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)} — 자원 아이콘 {icons}개{W71WildDoublingNote(new[] { top }, player)})");
                Ui.Refresh();
                return icons;
            }
        }

        /// <summary>46026 불장난 격파 — 격파자 덱 위 3장 버리고 자원 아이콘마다 간접 피해 1.</summary>
        public void W81PlayingWithFireDefeat(PlayerState credit)
        {
            PlayerState pl = credit ?? Active;
            int icons = 0;
            for (int i = 0; i < 3; i++) icons += W81DiscardTopCountResources("불장난", pl);
            if (icons > 0 && !GameEnded)
            {
                using (As(pl))
                {
                    Say($"불장난: 자원 아이콘 {icons}개만큼 간접 피해 {icons}점");
                    AssignDamage(icons, "불장난");
                }
            }
            Ui.Refresh();
        }

        /// <summary>46028 불타라! 공개 — 덱 위 2장(파이로 있으면 3장) 버리고 아이콘마다 간접 피해 1.</summary>
        public void W81BurnRevealed()
        {
            bool pyro = Minions.Any(m => m.Def != null && m.Def.Code == "46025");
            int count = pyro ? 3 : 2;
            int icons = 0;
            for (int i = 0; i < count; i++) icons += W81DiscardTopCountResources("불타라!", Active);
            if (icons > 0 && !GameEnded)
            {
                Say($"불타라!: 자원 아이콘 {icons}개만큼 간접 피해 {icons}점");
                AssignDamage(icons, "불타라!");
            }
            Ui.Refresh();
        }

        /// <summary>46028 부스트 ★ — 덱 위 1장 버리고 아이콘마다 부스트 +1. 추가 부스트 수를 돌려준다.</summary>
        public int W81BurnBoost()
        {
            int icons = W81DiscardTopCountResources("불타라! 부스트", Active);
            // 아이콘 검사 문구 명시 — 버린 카드의 자원 아이콘 수가 그대로
            // 부스트 아이콘 증가분으로 전환됨을 밝힌다.
            if (icons > 0) Say($"불타라! 부스트: 버린 카드의 자원 아이콘 {icons}개만큼 부스트 아이콘 +{icons} (자원→부스트 전환)");
            return icons;
        }

        /// <summary>
        /// 46027 파이로의 화염방사기 강제 난입 — 파이로가 공격할 때 덱 위 1장 버리고
        /// 아이콘마다 이번 공격 공격 +1. 추가 공격력을 돌려준다.
        /// </summary>
        public int W81FlamethrowerBonus(Card attacker)
        {
            if (attacker == null || attacker.Def == null || attacker.Def.Code != "46025") return 0;
            if (attacker.Attachments == null ||
                !attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "46027" && !IsTextBlanked(a)))
                return 0;
            int icons = W81DiscardTopCountResources("파이로의 화염방사기", Active);
            if (icons > 0) Say($"파이로의 화염방사기: 이번 공격에 공격 +{icons}");
            return icons;
        }

        // ══════════════════════════════════════════════ 사우론 모듈러

        /// <summary>46029 사우론 공개 — 조우 덱/버린 더미에서 생명력 흡수를 찾아 공개한다.</summary>
        public void W81SauronRevealed()
        {
            Card drain = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "46031")
                         ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "46031");
            if (drain == null)
            {
                Say("사우론: 조우 덱과 버린 더미에 생명력 흡수가 없습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(drain);
            EncounterDiscard.Remove(drain);
            Shuffle(EncounterDeck);
            Say("사우론: 생명력 흡수를 찾아 공개합니다.");
            RevealDealtEncounterCard(drain, "사우론", Active);
            Ui.Refresh();
        }

        /// <summary>46029 부스트 ★ — 활성화한 적 치료 3 + 강인함.</summary>
        public void W81SauronBoost(Card activatingEnemy)
        {
            if (activatingEnemy == null) return;
            Heal(activatingEnemy, 3);
            AddStatus(activatingEnemy, Status.Tough, "강인함");
            Say($"사우론 부스트: {Josa.Eul(activatingEnemy.Name)} 피해 3점 치료하고 강인함 상태 카드를 줍니다.");
            Ui.Refresh();
        }

        /// <summary>46030 사우론은 살아 있다! 격파 — 격파자가 사우론을 뒷면 조우 카드로 받는다.</summary>
        public void W81SauronLivesDefeat(PlayerState credit)
        {
            PlayerState pl = credit ?? Active;
            Card sauron = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "46029")
                          ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "46029");
            if (sauron == null)
            {
                Say("사우론은 살아 있다!: 조우 덱과 버린 더미에 사우론이 없습니다.");
                Shuffle(EncounterDeck);
                return;
            }
            EncounterDeck.Remove(sauron);
            EncounterDiscard.Remove(sauron);
            Shuffle(EncounterDeck);
            ResetCard(sauron);
            sauron.FaceDown = true;   // 구간46 E10 — 뒷면 조우 카드 관례
            sauron.Zone = Zone.EncounterDeck;
            W97DealFacedownEncounter(pl, sauron);
            Say($"사우론은 살아 있다!: {Josa.Iga(pl.Label)} 사우론을 뒷면 조우 카드로 받습니다.");
            Ui.Refresh();
        }

        /// <summary>
        /// 46031 생명력 흡수 장착 — 인쇄 체력 최고 하수인에게 장착하고 그 하수인이 당신을 상대로 활성화.
        /// 활성화한 하수인이 없으면 쇄도. 장착 성공 시 true.
        /// </summary>
        public bool W81LifeDrainAttach(Card card)
        {
            var minions = Minions.Where(m => m.Def != null).ToList();
            if (minions.Count == 0)
            {
                Say("생명력 흡수: 장착할 하수인이 없어 쇄도를 얻습니다.");
                Surge("생명력 흡수");
                return false;
            }
            int maxHp = minions.Max(m => m.Def.Hp);
            var cands = minions.Where(m => m.Def.Hp == maxHp).ToList();
            Card host = cands.Count == 1 ? cands[0] : PickCharacter("생명력 흡수 — 장착할 하수인", cands, true);
            if (host == null) host = cands[0];
            card.Zone = Zone.Play;
            card.Host = host;
            host.Attachments.Add(card);
            Say($"생명력 흡수: {host.Name}에게 장착합니다. 그 하수인이 당신을 상대로 활성화합니다.");
            Ui.Refresh();
            host.EngagedWith = Active;
            // 사용자 보고(2026-12-13) — 기절·혼란·완전 동결 등으로 활성화가
            // 취소/대체되면 "활성화한 하수인이 없으므로" 쇄도를 얻는다.
            // MinionActivation의 조기 반환 경로는 플래그를 초기화하지 않으므로
            // 호출 전에 직접 false로 두고, 실제로 공격/암약까지 갔는지 본다
            // (냉혈한 27029·난도질 27060과 같은 판정 방식).
            SmMinionActivationProceeded = false;
            MinionActivation(host);
            if (!SmMinionActivationProceeded && !GameEnded)
            {
                Say("생명력 흡수: 활성화한 하수인이 없어 쇄도를 얻습니다.");
                Surge("생명력 흡수");
            }
            return true;
        }

        /// <summary>
        /// 46031 강제 난입 — 장착된 적이 당신을 공격할 때 피해 2 + 공격자에게 강인함.
        /// 공격 피해 계산 전에 부른다.
        /// </summary>
        public void W81LifeDrainOnAttack(Card attacker)
        {
            if (attacker == null || attacker.Attachments == null || GameEnded) return;
            if (!attacker.Attachments.Any(a => a.Def != null && a.Def.Code == "46031" && !IsTextBlanked(a))) return;
            Say($"생명력 흡수: 피해 2점을 받고 {attacker.Name}에게 강인함 상태 카드를 줍니다.");
            DealDamage(Identity, 2, false, "생명력 흡수");
            if (!GameEnded) AddStatus(attacker, Status.Tough, "강인함");
            Ui.Refresh();
        }

        /// <summary>46032 사우론의 눈 공개 — 덱 위 2장(사우론 있으면 3장), 아이콘 종류별 효과.</summary>
        public void W81EyeOfSauronRevealed()
        {
            bool sauron = Minions.Any(m => m.Def != null && m.Def.Code == "46029");
            int count = sauron ? 3 : 2;
            for (int i = 0; i < count && !GameEnded; i++)
            {
                if (Deck.Count == 0) RefillPlayerDeckIfEmpty();
                if (Deck.Count == 0) break;
                Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                if (top == null) break;
                Say($"사우론의 눈: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다.{W71WildDoublingNote(new[] { top }, Active)}");
                if (top.Def == null || top.Def.Res == null) continue;
                // 도미노 본인 덱이면 [wild] 아이콘을 2개로 세어 효과를 두 번 해결한다.
                foreach (string res in W71CountedResources(top, Active))
                {
                    if (GameEnded) break;
                    switch (res)
                    {
                        case "energy":
                            Say("사우론의 눈 [에너지]: 메인 음모에 위협 1을 놓습니다.");
                            PlaceThreat(MainScheme, 1, "사우론의 눈");
                            break;
                        case "mental":
                            if (Hand.Count > 0)
                            {
                                Card pick = Hand.Count == 1 ? Hand[0]
                                    : PickCharacter("사우론의 눈 [정신] — 버릴 카드", Hand.ToList(), true);
                                if (pick != null)
                                {
                                    DiscardFromHand(pick);
                                    Say($"사우론의 눈 [정신]: {Josa.QEul(pick.Name)} 버립니다.");
                                }
                            }
                            break;
                        case "physical":
                            Say("사우론의 눈 [육체]: 아이덴티티에게 피해 1점을 줍니다.");
                            DealDamage(Identity, 1, false, "사우론의 눈");
                            break;
                        case "wild":
                            var chars = new List<Card>();
                            if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
                            chars.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted));
                            if (chars.Count > 0)
                            {
                                Card pick = chars.Count == 1 ? chars[0]
                                    : PickCharacter("사우론의 눈 [만능] — 소진시킬 캐릭터", chars, true);
                                if (pick != null)
                                {
                                    pick.Exhausted = true;
                                    Say($"사우론의 눈 [만능]: {Josa.Eul(pick.Name)} 소진시킵니다.");
                                }
                            }
                            break;
                    }
                }
                Ui.Refresh();
            }
        }
    }
}
