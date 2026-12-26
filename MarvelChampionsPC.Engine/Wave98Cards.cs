using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// Wave 9 — 윈터 솔저 영웅 팩(코드 54) 카드별 효과.
    /// 공용 상태·훅은 Wave98.cs, 등록은 Cards/Handlers/Wave98Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 버키 반스(54001b) 일상 행동

        /// <summary>54001b 사이버네틱 강화 — 아무 자원 1 소비 → 덱·버린 더미에서 사이버네틱 팔을 놓는다.</summary>
        public bool W98AlterEgoSpecial()
        {
            if (!W98IsWinterSoldier(Active)) return false;
            if (Form != Form.AlterEgo)
            {
                Say("사이버네틱 강화는 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (IsTextBlanked(Identity))
            {
                Say("버키 반스의 본문이 무효라 사이버네틱 강화를 사용할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Play.Any(c => c.Def != null && c.Def.Code == "54002"))
            {
                Say("사이버네틱 팔이 이미 플레이 영역에 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            Card arm = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "54002")
                       ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "54002");
            if (arm == null)
            {
                Say("사이버네틱 강화: 덱과 버린 더미에 사이버네틱 팔이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (!W98CanSpendAnyResource())
            {
                Say("사이버네틱 강화: 소비할 자원이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (!W98SpendAnyResource("사이버네틱 강화",
                    "아무 자원 1개를 소비해 덱과 버린 더미에서 사이버네틱 팔을 찾아 플레이 영역에 놓습니다.",
                    AlterDef))
                return true;
            Deck.Remove(arm);
            Discard.Remove(arm);
            ResetCard(arm);
            arm.Zone = Zone.Play;
            arm.Owner = Active;
            Play.Add(arm);
            Shuffle(Deck);
            Say("사이버네틱 강화: 사이버네틱 팔을 플레이 영역에 놓습니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 동료 등장 반응

        /// <summary>54003 블랙 위도우 — 손에서 플레이한 뒤 버린 더미에서 [[공격]] 이벤트 1장을 손으로.</summary>
        public void W98BlackWidowEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            if (!AllyEnteringFromHand) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                var cands = Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Event &&
                                               HasTrait(c, "Attack")).ToList();
                if (cands.Count == 0)
                {
                    Say("블랙 위도우: 버린 더미에 [[공격]] 이벤트가 없습니다.");
                    return;
                }
                var p = new ChoicePrompt
                {
                    Title = "블랙 위도우",
                    Message = "손에서 플레이했습니다. 버린 더미에서 [[공격]] 이벤트 1장을 손으로 되돌릴까요?",
                    PreviewCode = "54003",
                    CancelLabel = "넘어간다"
                };
                p.Add("[[공격]] 이벤트 1장 되돌리기");
                if (Choose(p) != 0) return;
                Card pick = cands.Count == 1 ? cands[0]
                    : PickCharacter("블랙 위도우 — 손으로 되돌릴 [[공격]] 이벤트", cands);
                if (pick == null) return;
                Discard.Remove(pick);
                ResetCard(pick);
                pick.Zone = Zone.Hand;
                EnterHand(Active, pick);
                Say($"블랙 위도우: {Josa.QEul(pick.Name)} 손으로 되돌립니다.");
                Ui.Refresh();
            }
        }

        /// <summary>54012 캡틴 아메리카 — 강인함으로 등장, [[S.H.I.E.L.D.]] 캐릭터 1명 준비.</summary>
        public void W98CaptainAmericaEnter(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (!ally.Tough) AddStatus(ally, Status.Tough, "강인함");
            if (IsTextBlanked(ally)) return;
            var chars = W98ShieldCharacters().Where(c => c.Exhausted).ToList();
            if (chars.Count == 0)
            {
                Say("캡틴 아메리카: 준비할 소진된 [[S.H.I.E.L.D.]] 캐릭터가 없습니다.");
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "캡틴 아메리카",
                Message = "등장했습니다. [[S.H.I.E.L.D.]] 캐릭터 1명을 준비할까요?",
                PreviewCode = "54012",
                CancelLabel = "넘어간다"
            };
            p.Add("[[S.H.I.E.L.D.]] 캐릭터 1명 준비");
            if (Choose(p) != 0) return;
            Card target = chars.Count == 1 ? chars[0]
                : PickCharacter("캡틴 아메리카 — 준비할 [[S.H.I.E.L.D.]] 캐릭터", chars);
            if (target != null) TryReady(target, "캡틴 아메리카");
            Ui.Refresh();
        }

        /// <summary>54013 데스록 — 덱·버린 더미에서 S.H.I.E.L.D. 보조 무기를 찾아 자신에게 장착.</summary>
        public void W98DeathlokEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                if (ally.Attachments.Any(a => a.Def != null && a.Def.Code == "54020"))
                {
                    Say("데스록: 이미 S.H.I.E.L.D. 보조 무기가 장착되어 있습니다. (캐릭터당 최대 1장)");
                    Shuffle(Deck);
                    return;
                }
                Card gun = Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "54020")
                           ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "54020");
                if (gun == null)
                {
                    Say("데스록: 덱과 버린 더미에 S.H.I.E.L.D. 보조 무기가 없습니다.");
                    Shuffle(Deck);
                    return;
                }
                var p = new ChoicePrompt
                {
                    Title = "데스록",
                    Message = "등장했습니다. 덱과 버린 더미에서 S.H.I.E.L.D. 보조 무기를 찾아 데스록에게 장착할까요?",
                    PreviewCode = "54013",
                    CancelLabel = "넘어간다"
                };
                p.Add("보조 무기 장착");
                if (Choose(p) != 0) { Shuffle(Deck); return; }
                Deck.Remove(gun);
                Discard.Remove(gun);
                ResetCard(gun);
                gun.Zone = Zone.Play;
                gun.Owner = owner;
                InitEntryCounters(gun);
                gun.Host = ally;
                ally.Attachments.Add(gun);
                Shuffle(Deck);
                Say($"데스록: S.H.I.E.L.D. 보조 무기를 장착합니다. (탄약 {gun.Counters})");
                Ui.Refresh();
            }
        }

        /// <summary>
        /// 54021 닉 퓨리 시니어 — 등장 강제 반응(선택지 3개). 라운드 종료 버리기는 W98EndOfRound.
        /// 구간53 P5 — 지금 수행할 수 없는 선택지(제거할 위협이 없음·[[S.H.I.E.L.D.]]
        /// 캐릭터가 없음)는 목록에서 빼고, 불가 선택을 뽑기 2장으로 자동 대체하지 않는다.
        /// </summary>
        public void W98NickFurySrEnter(Card ally)
        {
            if (ally == null || IsTextBlanked(ally) || GameEnded) return;
            PlayerState owner = ally.Owner ?? ControllerOf(ally) ?? Active;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "닉 퓨리 시니어",
                    Message = "하나를 선택하세요. (라운드 끝까지 남아 있으면 버립니다)",
                    PreviewCode = "54021",
                    Cancelable = false
                };
                if (ThreatRemovalCandidates(false).Count > 0)
                    p.Add("음모에서 위협 3 제거", "threat", "강제 반응");
                p.Add("카드 2장 뽑기", "draw", "강제 반응");
                if (W98ShieldCharacters().Count > 0)
                    p.Add("[[S.H.I.E.L.D.]] 캐릭터에게 강인함", "tough", "강제 반응");
                // 강제 반응이라 취소가 없다 — 유효하지 않은 응답이 돌아오면
                // 다른 효과로 대체하지 않고 다시 묻는다(UI 누수 방지 상한 포함).
                string mode = null;
                for (int attempt = 0; attempt < 100 && mode == null; attempt++)
                {
                    int i = Choose(p);
                    if (i >= 0 && i < p.Options.Count) mode = (string)p.Options[i].Tag;
                }
                if (mode == null) { Ui.Refresh(); return; }
                if (mode == "threat")
                {
                    Card scheme = PickSchemeForThreatRemoval(3, null, true);   // 2026-12-24 — 강제 반응이라 취소 불가
                    if (scheme != null) RemoveThreat(scheme, 3, "닉 퓨리 시니어");
                }
                else if (mode == "tough")
                {
                    var chars = W98ShieldCharacters();
                    if (chars.Count > 0)
                    {
                        Card t = chars.Count == 1 ? chars[0]
                            : PickCharacter("닉 퓨리 시니어 — 강인함을 줄 캐릭터", chars, true);   // 강제 반응이라 취소 불가(2026-12-24)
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

        // ══════════════════════════════════════════════ 이벤트

        /// <summary>54005 금속 펀치 — 피해 7, 팔로 지불했으면 압살.</summary>
        public void W98MetalPunch(PaymentResult pay)
        {
            Card target = PickEnemy("금속 펀치 — 피해 7", true, true, false);
            if (target == null) { Say("금속 펀치: 대상이 없습니다."); return; }
            bool overkill = pay != null && pay.Used.Any(o => o.Source == "w98arm");
            Say($"금속 펀치: {target.Name}에게 피해 7점" + (overkill ? " (압살)" : ""));
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "7");
            StrikeAndRetaliate(Identity, target, 7, "금속 펀치", true, overkill);
            Ui.Refresh();
        }

        /// <summary>54006 전기 방전 — 피해 4, [energy]로 지불했으면 기절.</summary>
        public void W98ElectricalDischarge(PaymentResult pay)
        {
            Card target = PickEnemy("전기 방전 — 피해 4", true, true, false);
            if (target == null) { Say("전기 방전: 대상이 없습니다."); return; }
            bool energy = pay != null && pay.Used.Any(o => o.Type == "energy" || o.Type == "wild");
            Say($"전기 방전: {target.Name}에게 피해 4점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            StrikeAndRetaliate(Identity, target, 4, "전기 방전", true);
            if (energy && !GameEnded && EnemyAsSameCharacter(target) != null)
            {
                Say($"전기 방전: [energy]로 지불해 {Josa.Eul(target.Name)} 기절시킵니다.");
                AddStatus(target, Status.Stunned, "기절");
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 54014 화력 — 조종하는 [[무기]] 업그레이드 최대 3장 소진 →
        /// 소진한 무기마다 적 1명에게 피해 3. 원거리.
        /// </summary>
        public void W98Firepower()
        {
            var weapons = new List<Card>();
            weapons.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                             HasTrait(c, "Weapon") && !c.Exhausted && !IsTextBlanked(c)));
            foreach (Card ally in Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                weapons.AddRange(ally.Attachments.Where(a => a.Def != null &&
                    a.Def.Kind == CardType.Upgrade && HasTrait(a, "Weapon") &&
                    !a.Exhausted && !IsTextBlanked(a)));
            weapons.AddRange(Identity.Attachments.Where(a => a.Def != null &&
                a.Def.Kind == CardType.Upgrade && HasTrait(a, "Weapon") &&
                !a.Exhausted && !IsTextBlanked(a)));
            weapons = weapons.Distinct().ToList();
            if (weapons.Count == 0)
            {
                Say("화력: 소진할 [[무기]] 업그레이드가 없습니다.");
                return;
            }
            var chosen = new List<Card>();
            while (chosen.Count < 3)
            {
                var rest = weapons.Where(c => !chosen.Contains(c)).ToList();
                if (rest.Count == 0) break;
                var p = new ChoicePrompt
                {
                    Title = "화력",
                    Message = $"소진할 [[무기]] 업그레이드를 고르세요. (최대 3장, 현재 {chosen.Count}장)",
                    PreviewCode = "54014",
                    CancelLabel = chosen.Count == 0 ? "소진하지 않음" : "이대로 확정"
                };
                foreach (Card w in rest) p.Add(w.Name, w, "[[무기]] 업그레이드");
                int i = Choose(p);
                if (i < 0 || i >= p.Options.Count) break;
                chosen.Add((Card)p.Options[i].Tag);
            }
            if (chosen.Count == 0)
            {
                Say("화력: 소진한 무기가 없어 효과가 없습니다.");
                return;
            }
            foreach (Card w in chosen) w.Exhausted = true;
            Say($"화력: [[무기]] 업그레이드 {chosen.Count}장을 소진합니다.");
            for (int i = 0; i < chosen.Count && !GameEnded; i++)
            {
                if (!Enemies.Any()) break;
                Card target = PickEnemy($"화력 — 피해 3 ({i + 1}/{chosen.Count})", true, true, false);
                if (target == null) break;
                Say($"화력: {target.Name}에게 피해 3점 (원거리)");
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "3");
                StrikeAndRetaliate(Identity, target, 3, "화력", true, false, false, true);
            }
            Ui.Refresh();
        }

        /// <summary>54015 하나씩 — 피해 2, 격파했다면 적 1명에게 피해 2(28014 재판과 동일).</summary>
        public void W98OneByOne()
        {
            Card target = PickEnemy("하나씩 — 피해 2", true, true, false);
            if (target == null) { Say("하나씩: 대상이 없습니다."); return; }
            bool wasMinion = target.Def.Kind == CardType.Minion;
            int stageBefore = VillainStage;
            Say($"하나씩: {target.Name}에게 피해 2점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "2");
            StrikeAndRetaliate(Identity, target, 2, "하나씩", true);
            bool defeated = (wasMinion && !Minions.Contains(target)) ||
                            (target == Villain && VillainStage != stageBefore);
            if (!defeated || GameEnded) return;
            Card second = PickEnemy("하나씩 — 피해 2 (추가)", true, true, false);
            if (second == null) return;
            Say($"하나씩: {second.Name}에게 피해 2점");
            StrikeAndRetaliate(Identity, second, 2, "하나씩", true);
            Ui.Refresh();
        }

        /// <summary>
        /// 54016 싸움을 벼르다 — 하수인이 나올 때까지 조우 덱 위를 버리고,
        /// 그 하수인을 교전하게 놓은 뒤 히어로 준비.
        /// </summary>
        public void W98SpoilingForAFight()
        {
            // 구간53 A2 — 하수인이 "버려질 때까지"라 맞는 하수인도 버려진 것으로
            // 치고 서펜트 솔루션스(53031) 강제 반응을 거친다. 그 반응으로 선
            // 플레이어에게 뒷면 조우 카드로 가면 플레이 영역에 놓을 수 없고
            // 히어로 준비도 하지 않는다. 덱이 비면 멈추고 재섞기+가속은 뒤에
            // 하며, 재섞은 덱에서 계속 찾지 않는다(공용 DiscardEncounterUntil).
            Card found = DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion, "싸움을 벼르다",
                matchDiscarded: true, out bool diverted);
            if (found == null)
            {
                Say(diverted
                    ? "싸움을 벼르다: 버려진 하수인이 서펜트 솔루션스로 선 플레이어에게 가 플레이 영역에 놓을 수 없습니다."
                    : "싸움을 벼르다: 조우 덱에서 하수인을 찾지 못했습니다.");
                Ui.Refresh();
                return;
            }
            Say($"싸움을 벼르다: {Josa.Eul(found.Name)} 당신과 교전한 상태로 플레이 영역에 놓습니다.");
            PutMinion(found, false);
            if (!GameEnded) TryReady(Identity, "싸움을 벼르다");
            Ui.Refresh();
        }

        /// <summary>54022 슈퍼 솔저스 — 피해 6, 캡틴 아메리카와 윈터 솔저 각각 강인함.</summary>
        public void W98SuperSoldiers()
        {
            Card target = PickEnemy("슈퍼 솔저스 — 피해 6", true, true, false);
            if (target != null)
            {
                Say($"슈퍼 솔저스: {target.Name}에게 피해 6점");
                Ui.Animate(AnimKind.HeroStrike, target.Uid, "6");
                StrikeAndRetaliate(Identity, target, 6, "슈퍼 솔저스", true);
            }
            if (GameEnded) return;
            // 구간53 P3 — 이름 일치 캐릭터 전부에게 각각 강인함(동명 동료+아이덴티티
            // 둘 다). 일상 면(스티브 로저스·버키 반스)은 타이틀이 달라 제외된다.
            foreach (string name in new[] { "Captain America", "Winter Soldier" })
            {
                foreach (Card c in W98CharactersByName(name))
                {
                    AddStatus(c, Status.Tough, "강인함");
                    Say($"슈퍼 솔저스: {c.Name}에게 강인함 상태 카드를 줍니다.");
                }
            }
            Ui.Refresh();
        }

        /// <summary>54023 겨울, 과부, 병사, 스파이 — 버린 더미 [[준비]] 업그레이드를 놓고 피해 4.</summary>
        public void W98WinterWidowSoldierSpy()
        {
            var cands = Discard.Where(c => c.Def != null && c.Def.Kind == CardType.Upgrade &&
                                           HasTrait(c, "Preparation")).ToList();
            if (cands.Count > 0)
            {
                Card pick = cands.Count == 1 ? cands[0]
                    : PickCharacter("겨울, 과부, 병사, 스파이 — 플레이 영역에 놓을 [[준비]] 업그레이드", cands);
                if (pick != null)
                {
                    Discard.Remove(pick);
                    ResetCard(pick);
                    pick.Zone = Zone.Play;
                    pick.Owner = Active;
                    Play.Add(pick);
                    Say($"겨울, 과부, 병사, 스파이: {Josa.QEul(pick.Name)} 플레이 영역에 놓습니다.");
                }
            }
            else Say("겨울, 과부, 병사, 스파이: 버린 더미에 [[준비]] 업그레이드가 없습니다.");
            if (GameEnded) return;
            Card target = PickEnemy("겨울, 과부, 병사, 스파이 — 피해 4", true, true, false);
            if (target == null) { Ui.Refresh(); return; }
            Say($"겨울, 과부, 병사, 스파이: {target.Name}에게 피해 4점");
            Ui.Animate(AnimKind.HeroStrike, target.Uid, "4");
            StrikeAndRetaliate(Identity, target, 4, "겨울, 과부, 병사, 스파이", true);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 서포트·업그레이드 활성화

        /// <summary>54007 제30 안전가옥 — 일상 행동: 소진 → 조우 덱 하수인 탐색·교전 배치, 카드 1장.</summary>
        public void W98SafeHouse(Card card)
        {
            if (card == null) return;
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.AlterEgo)
            {
                Say("제30 안전가옥의 일상 행동은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted) { Say("제30 안전가옥이 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            var minions = EncounterDeck.Where(c => c.Def != null &&
                                                   c.Def.Kind == CardType.Minion).ToList();
            if (minions.Count == 0)
            {
                Say("제30 안전가옥: 조우 덱에 하수인이 없습니다.");
            }
            else
            {
                Card pick = minions.Count == 1 ? minions[0]
                    : PickCharacter("제30 안전가옥 — 당신과 교전할 하수인", minions);
                if (pick != null)
                {
                    EncounterDeck.Remove(pick);
                    Say($"제30 안전가옥: {Josa.Eul(pick.Name)} 당신과 교전한 상태로 플레이 영역에 놓습니다.");
                    PutMinion(pick, false);
                }
            }
            Shuffle(EncounterDeck);
            if (!GameEnded)
            {
                Say("제30 안전가옥: 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
            Ui.Refresh();
        }

        /// <summary>54019 벽 위의 사나이 — 히어로 행동: 소진 → 이번 단계 다음 카드 비용 감소.</summary>
        public void W98ManOnTheWall(Card card)
        {
            if (card == null) return;
            if (IsTextBlanked(card)) { Say(TextBlankBlock(card)); Ui.Sound(SoundKind.Deny); return; }
            if (Form != Form.Hero)
            {
                Say("벽 위의 사나이의 히어로 행동은 히어로 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            if (card.Exhausted) { Say("벽 위의 사나이가 이미 소진되었습니다."); Ui.Sound(SoundKind.Deny); return; }
            card.Exhausted = true;
            int engaged = Minions.Count(m => m.EngagedWith == Active);
            W98SetDiscount(Active, engaged);
            Say($"벽 위의 사나이: 소진 → 이번 단계에 다음으로 플레이하는 카드 비용 -{engaged} (교전 중인 하수인 {engaged}명)");
            Ui.Refresh();
        }

        /// <summary>자원·난입 업그레이드 클릭(직접 발동 능력 없음).
        /// 2026-12-24 구간5 — 안내 문구는 내지 않고 거부음만 낸다(message는 호출부 호환용).</summary>
        public void W98InterruptOnlyInfo(Card card, string message)
        {
            Ui.Sound(SoundKind.Deny);
        }

        // ══════════════════════════════════════════════ 의무(54027)

        /// <summary>
        /// 54027 레드 룸 세뇌 — 버키 반스 플레이어에게 준다.
        /// 일상 전환 선택 → 소진해 제거 / 최고 비용 카드 버리고 그만큼 간접 피해.
        /// 두 선택지 모두 불가능하면 효과 없이 버린다(의무 통일 원칙).
        /// </summary>
        public bool W98ResolveObligation(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "54027") return false;
            PlayerState bucky = W98WinterPlayer() ?? Active;
            using (As(bucky))
            {
                Say($"레드 룸 세뇌: {IdentityName} 플레이어에게 줍니다.");
                bool secondAvailable = Hand.Count > 0;
                if (Form == Form.Hero)
                {
                    bool mustFlip = !secondAvailable && !Identity.Exhausted;
                    var p = new ChoicePrompt
                    {
                        Title = "레드 룸 세뇌",
                        Message = mustFlip
                            ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다."
                            : "일상 형태로 전환할 수 있습니다. 전환할까요?",
                        PreviewCode = "54027",
                        Cancelable = false
                    };
                    p.Add("일상 형태로 전환한다");
                    if (!mustFlip) p.Add("히어로 형태를 유지한다");
                    if (Choose(p) == 0 && !ChangeFormByEffect())
                        Say("레드 룸 세뇌: 형태를 바꾸지 못합니다.");
                }

                bool canRemove = Form == Form.AlterEgo && !Identity.Exhausted;
                if (!canRemove && !secondAvailable)
                {
                    Say("레드 룸 세뇌: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return true;
                }

                var q = new ChoicePrompt
                {
                    Title = "레드 룸 세뇌",
                    Message = "다음 중 하나를 합니다.",
                    PreviewCode = "54027",
                    Cancelable = false
                };
                q.Add($"{Josa.Eul(IdentityName)} 소진 → 레드 룸 세뇌를 게임에서 제거", "remove", null, canRemove);
                q.Add("손에서 인쇄 비용이 가장 높은 카드를 버리고 그 비용만큼 간접 피해. 이 의무를 버린다",
                      "discard", secondAvailable ? null : "손패가 없어 고를 수 없습니다", secondAvailable);
                int pick = Choose(q);
                if (pick == 0 && !canRemove) pick = 1;
                if (pick == 1 && !secondAvailable) pick = 0;
                if (pick < 0) pick = canRemove ? 0 : 1;

                if (pick == 0)
                {
                    Identity.Exhausted = true;
                    c.Zone = Zone.Removed;
                    Say($"{Josa.Iga(IdentityName)} 소진되고 레드 룸 세뇌가 게임에서 제거됩니다.");
                }
                else
                {
                    int maxCost = Hand.Max(x => Math.Max(0, x.Def.Cost));
                    var ties = Hand.Where(x => Math.Max(0, x.Def.Cost) == maxCost).ToList();
                    Card drop = ties.Count == 1 ? ties[0]
                        : PickCharacter("레드 룸 세뇌 — 버릴 카드(최고 비용)", ties, true) ?? ties[0];
                    DiscardFromHand(drop, "레드 룸 세뇌");
                    Say($"레드 룸 세뇌: '{drop.Name}'(비용 {maxCost}){Josa.EulP(drop.Name)} 버리고 간접 피해 {maxCost}점을 받습니다.");
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    if (maxCost > 0 && !GameEnded) AssignDamage(maxCost, "레드 룸 세뇌");
                }
                Ui.Refresh();
                return true;
            }
        }

        // ══════════════════════════════════════════════ 네메시스·모듈러 조우

        /// <summary>
        /// 54030 첨단 무장 장착 — 크로스본즈에게, 없으면 빌런에게.
        /// 장착한 뒤 그 적이 당신을 상대로 활성화한다(강제 반응).
        /// </summary>
        public bool W98AttachHighTechArmament(Card card)
        {
            if (card == null) return false;
            Card host = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "54028")
                        ?? Villain;
            if (host == null) return false;
            card.Zone = Zone.Play;
            card.Host = host;
            host.Attachments.Add(card);
            Say($"첨단 무장: {host.Name}에게 장착합니다. (공격 +1) 그 적은 당신을 상대로 활성화합니다.");
            Ui.Refresh();
            if (GameEnded) return true;
            if (host == Villain)
            {
                VillainActivation();
            }
            else
            {
                // 크로스본즈가 다른 플레이어와 교전 중이어도 활성화는 공개한 플레이어를 상대로 한다.
                // 정리 3단계 항목14 — 이 임시 대입은 실제 교전 변경이 아니므로
                // 교전 훅 연기 구간으로 감싼다. 원래 상대로 되돌아오면 대기가
                // 합쳐져 취소되고, 활성화 중 하수인이 떠나면 교전 해제로 취소된다.
                PlayerState engagedBefore = host.EngagedWith;
                using (DeferEngagementHook())
                {
                    host.EngagedWith = Active;
                    MinionActivation(host);
                    if (Minions.Contains(host)) host.EngagedWith = engagedBefore ?? Active;
                }
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>54030 첨단 무장 히어로 행동 — 조종 캐릭터 1명 소진 → 버리기.</summary>
        public void W98RemoveHighTechArmament(Card card)
        {
            if (card == null) return;
            if (Form != Form.Hero)
            {
                Say("첨단 무장을 버리려면 히어로 형태여야 합니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var chars = new List<Card>();
            if (Identity != null && !Identity.Exhausted) chars.Add(Identity);
            chars.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.Exhausted));
            if (chars.Count == 0)
            {
                Say("첨단 무장: 소진할 캐릭터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card pick = chars.Count == 1 ? chars[0]
                : PickCharacter("첨단 무장 — 소진할 캐릭터", chars);
            if (pick == null) return;
            pick.Exhausted = true;
            if (card.Host != null) card.Host.Attachments.Remove(card);
            card.Host = null;
            ResetCard(card);
            ToEncounterDiscard(card);
            Say($"첨단 무장: {Josa.Eul(pick.Name)} 소진해 이 카드를 버립니다.");
            Ui.Refresh();
        }

        /// <summary>54029 하이드라 암살조 격파 — 격파자는 [[하이드라]] 하수인을 찾아 공개.</summary>
        public void W98HydraHitSquadDefeated(Card scheme)
        {
            if (scheme == null || GameEnded) return;
            W5FRefreshEnemyHp();   // 암살조가 사라져 [[하이드라]] 하수인 체력 보정 해제
            PlayerState credit = LastSchemeDefeatCredit ?? Active;
            using (As(credit))
            {
                var cands = EncounterDeck.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Minion && HasTrait(c, "Hydra"))
                    .Concat(EncounterDiscard.Where(c => c.Def != null &&
                        c.Def.Kind == CardType.Minion && HasTrait(c, "Hydra")))
                    .ToList();
                if (cands.Count == 0)
                {
                    Say("하이드라 암살조: 조우 덱과 버린 더미에 [[하이드라]] 하수인이 없습니다.");
                    Shuffle(EncounterDeck);
                    return;
                }
                Card pick = cands.Count == 1 ? cands[0]
                    : PickSearchCandidate("하이드라 암살조 — 공개할 [[하이드라]] 하수인", cands);
                if (pick == null) { Shuffle(EncounterDeck); return; }
                EncounterDeck.Remove(pick);
                EncounterDiscard.Remove(pick);
                Shuffle(EncounterDeck);
                Say($"하이드라 암살조: {Josa.Iga(credit.Label)} {Josa.Eul(pick.Name)} 찾아 공개합니다.");
                PutMinion(pick, true);
                Ui.Refresh();
            }
        }

        /// <summary>54035 얼음에 갇히다 장착 — 공개한 플레이어의 아이덴티티에게.</summary>
        public bool W98AttachEncasedInIce(Card card)
        {
            if (card == null || Identity == null) return false;
            card.Zone = Zone.Play;
            card.Host = Identity;
            Identity.Attachments.Add(card);
            Say($"얼음에 갇히다: {IdentityName}에게 장착합니다. 장착된 캐릭터는 이 카드가 아닌 적을 공격할 수 없습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 54035 얼음에 갇히다를 하수인인 것처럼 기본 공격한다(아무 플레이어든 가능).
        /// 구간53 A1 — 종전에는 인쇄 공격력만 써서 기본 공격 난입(윈터 라이플
        /// 54011·밤비노 54018·S.H.I.E.L.D. 보조 무기 54020)과 ATK 보정
        /// (AttackBoost·정적 보정)이 빠졌다. 일반 기본 공격과 같은 순서로
        /// 공격자를 소진한 뒤 난입을 제시하고, 피해 누적·초과 이동은 공격
        /// 이벤트와 공유하는 W98DealDamageToIce로 처리한다. 관통·원거리·압살은
        /// 얼음 자체에는 실질이 없어 공격력 증가만 반영된다.
        /// </summary>
        public void W98AttackEncasedInIce(Card ice)
        {
            if (ice == null || ice.Host == null) return;
            if (IsTextBlanked(ice))
            {
                Say("얼음에 갇히다: 본문이 무효라 하수인처럼 공격할 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            var attackers = new List<Card>();
            if (Form == Form.Hero && Identity != null && !Identity.Exhausted) attackers.Add(Identity);
            attackers.AddRange(Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                               !c.Exhausted));
            if (attackers.Count == 0)
            {
                Say("얼음에 갇히다: 기본 공격할 준비된 캐릭터가 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return;
            }
            Card attacker = attackers.Count == 1 ? attackers[0]
                : PickCharacter("얼음에 갇히다 — 기본 공격할 캐릭터", attackers);
            if (attacker == null) return;

            if (attacker.Stunned)
            {
                attacker.Status &= ~Status.Stunned;
                attacker.Exhausted = true;
                Say($"얼음에 갇히다: {Josa.Eun(attacker.Name)} 기절 상태라 공격하지 못하고 기절을 제거합니다.");
                Ui.Refresh();
                return;
            }
            // 항목25 — 베어 허그(60164) 강제 난입은 얼음 기본 공격에도 적용된다
            // (일반 기본 공격과 같은 순서: 기절 뒤, 난입 제시 전).
            if (attacker == Identity && W113TryBearHug(Identity))
            {
                Identity.Exhausted = true;
                ClearAttackBoost();
                Ui.Refresh();
                return;
            }

            // 항목22 — 일반 기본 공격 난입 개시(헐크 스매시 10003·묵직한 일격·
            // 능숙한 일격·팀워크 등 OfferWave1BAttackInterrupts)도 얼음 공격에서
            // 제시한다. 히어로 본인이 공격할 때만이다(히어로 난입). 기존
            // AttackBoost는 OfferWave1B가 초기화하므로 보존해 합산한다.
            if (attacker == Identity)
            {
                int priorBoost = AttackBoost;
                OfferWave1BAttackInterrupts();
                AttackBoost += priorBoost;
            }
            // 정적 ATK 보정은 HeroAtk/AllyAtk에 이미 포함돼 있다. 히어로는
            // AttackBoost(다음 공격 +X)까지 더하고 일반 기본 공격처럼 소모한다.
            int atk = attacker == Identity ? HeroAtk + AttackBoost : AllyAtk(attacker);
            attacker.Exhausted = true;
            bool overkill = false, piercing = false, ranged = false;
            atk = W98OfferBasicAttackInterrupts(attacker, atk, ref overkill, ref piercing, ref ranged);
            // 항목22 — 날카로운 발톱·거침없는 일격(W101)도 일반 기본 공격과 같이 제시.
            atk = W101OfferBasicAttackInterrupts(attacker, atk, ref overkill, ref piercing);
            if (attacker == Identity) ClearAttackBoost();
            Say($"{Josa.Iga(attacker.Name)} 얼음에 갇히다를 기본 공격합니다. (공격력 {atk})");
            Ui.Animate(AnimKind.HeroStrike, ice.Uid, atk.ToString());
            // 보조 무기 등 난입 피해로 얼음이 이미 버려졌으면 본 공격 피해는
            // 갈 곳이 없다(초과분은 그 피해에서 이미 옮겨졌다).
            if (atk > 0 && W98IsEncasedIce(ice)) W98DealDamageToIce(ice, atk, "기본 공격");
            else if (atk > 0) Say("얼음에 갇히다: 이미 버려져 기본 공격 피해가 적용되지 않습니다.");
            // 동료 기본 공격 결과 피해
            if (attacker.Def != null && attacker.Def.Kind == CardType.Ally &&
                Play.Contains(attacker) && !GameEnded)
            {
                int conseq = attacker.Def.AtkConseq;
                if (conseq > 0)
                {
                    Say($"{attacker.Name}: 결과 피해 {conseq}점");
                    DealDamage(attacker, conseq, false, "결과 피해", sourceCard: attacker);
                }
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 54037 화이트아웃 — 블리자드를 찾아 공개(있으면 교전), 당신을 상대로 활성화.
        /// 활성화한 적이 없으면 쇄도.
        /// </summary>
        public void W98Whiteout()
        {
            Card blizzard = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "54034");
            if (blizzard == null)
            {
                blizzard = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "54034")
                           ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "54034");
                if (blizzard != null)
                {
                    EncounterDeck.Remove(blizzard);
                    EncounterDiscard.Remove(blizzard);
                    Shuffle(EncounterDeck);
                    Say("화이트아웃: 블리자드를 찾아 공개합니다.");
                    PutMinion(blizzard, true);
                    if (!Minions.Contains(blizzard)) blizzard = null;
                }
            }
            else
            {
                blizzard.EngagedWith = Active;
                Say("화이트아웃: 블리자드가 당신과 교전합니다.");
            }
            if (blizzard == null || GameEnded || !Minions.Contains(blizzard))
            {
                if (!GameEnded)
                {
                    Say("화이트아웃: 활성화한 적이 없어 쇄도를 얻습니다.");
                    Surge("화이트아웃");
                }
                Ui.Refresh();
                return;
            }
            SmMinionActivationProceeded = false;
            MinionActivation(blizzard);
            if (!SmMinionActivationProceeded && !GameEnded)
            {
                Say("화이트아웃: 활성화한 적이 없어 쇄도를 얻습니다.");
                Surge("화이트아웃");
            }
            Ui.Refresh();
        }

        /// <summary>54037 화이트아웃 ★부스트 — 기절, 이미 기절이면 피해 1.</summary>
        public void W98WhiteoutBoost()
        {
            if (GameEnded || Identity == null) return;
            if (Identity.Stunned)
            {
                Say("화이트아웃(부스트): 이미 기절 상태라 피해 1점을 입습니다.");
                DealDamage(Identity, 1, false, "화이트아웃");
            }
            else
            {
                Say("화이트아웃(부스트): 당신은 기절 상태가 됩니다.");
                AddStatus(Identity, Status.Stunned, "기절");
            }
            Ui.Refresh();
        }
    }
}
