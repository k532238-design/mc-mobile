using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.8 (Wave 3 3/3) — 영웅 팩 4종(스타로드·가모라·드랙스·베놈)의 엔진 쪽 규칙.
    ///
    /// 카드 효과는 `Cards/Handlers/Wave3HeroHandlers.cs` 가 맡고, 이 파일은 카드 밖의 상태·능력치 보정·
    /// 고유 행동·난입 창 연결만 담는다. 1인과 2인 모두 Active(지금 처리 중인 플레이어) 기준이다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════════ 신원 판정

        private bool HeroPackIs(string pack)
        {
            return HeroDeck != null && HeroDeck.Pack == pack;
        }

        public bool IsStarLord { get { return HeroDef != null && HeroDef.Code == "17001a"; } }
        public bool IsGamora { get { return HeroDef != null && HeroDef.Code == "18001a"; } }
        public bool IsDrax { get { return HeroDef != null && HeroDef.Code == "19001a"; } }
        public bool IsVenom { get { return HeroDef != null && HeroDef.Code == "20001a"; } }

        /// <summary>앞에 놓인 뒷면 조우 카드 수 — 스타로드 카드들이 센다.</summary>
        public int FacedownEncounterCount { get { return Active.FacedownEncounters.Count; } }

        // ══════════════════════════════════════════════════════════ 능력치 보정

        /// <summary>드랙스의 복수 카운터(최대 3).</summary>
        public int VengeanceCounters
        {
            get
            {
                if (Identity == null || HeroDef == null || HeroDef.Code != "19001a") return 0;
                return Math.Min(3, Math.Max(0, Identity.Counters));
            }
        }

        internal int Wave3HeroAtkBonus()
        {
            int v = 0;
            // 드랙스 — 복수 카운터 1개당 공격 +1
            v += VengeanceCounters;
            foreach (Card c in Active.BonusCards)
            {
                if (IsTextBlanked(c)) continue;
                switch (c.Def.Code)
                {
                    case "18017": v += 1; break;                                        // 격투 훈련
                    case "19008": if (Form == Form.Hero) v += 1; break;                 // 드랙스의 단검
                }
            }
            return v;
        }

        internal int Wave3HeroThwBonus()
        {
            int v = 0;
            foreach (Card c in Active.BonusCards)
            {
                if (IsTextBlanked(c)) continue;
                if (c.Def.Code == "17009" && HasTrait(Identity, "Guardian")) v += 1;    // 가디언즈의 지도자
            }
            return v;
        }

        internal int Wave3HeroRetaliateBonus()
        {
            foreach (Card c in Active.BonusCards)
            {
                if (IsTextBlanked(c)) continue;
                if (c.Def.Code == "19009" && Form == Form.Hero) return 1;               // 드랙스의 다른 단검
            }
            return 0;
        }

        internal bool Wave3HeroAerial()
        {
            if (Form != Form.Hero) return false;
            return Play.Any(c => c.Def.Code == "17008" && !IsTextBlanked(c));           // 제트 부츠
        }

        /// <summary>스타로드의 헬멧 — 뒷면 조우 카드 1장당 손패 +1 (최대 +3).</summary>
        internal int Wave3HeroHandBonus()
        {
            if (Form != Form.Hero) return 0;
            if (!Play.Any(c => c.Def.Code == "17010" && !IsTextBlanked(c))) return 0;
            return Math.Min(3, FacedownEncounterCount);
        }

        internal int Wave3AllyAtkBonus(Card ally)
        {
            int v = 0;
            foreach (Card a in ally.Attachments)
                if (a.Def.Code == "17019" && !IsTextBlanked(a)) v += 1;                 // 레이저 블래스터
            return v;
        }

        internal int Wave3AllyThwBonus(Card ally)
        {
            int v = 0;
            // 가디언즈의 지도자 — 조종하는 각 가디언 캐릭터 저지 +1
            if (Play.Any(c => c.Def.Code == "17009" && !IsTextBlanked(c)) && HasTrait(ally, "Guardian")) v += 1;
            foreach (Card a in ally.Attachments)
                if (a.Def.Code == "18030" && !IsTextBlanked(a)) v += 1;                 // 통신 이식 장치
            return v;
        }

        internal int Wave3AllyLimitBonus()
        {
            return Play.Any(c => c.Def.Code == "17022" && !IsTextBlanked(c)) ? 1 : 0;                        // 노웨어
        }

        /// <summary>제한 카드를 몇 장 더 조종할 수 있는가 — 베놈(양면)·사이드 홀스터.</summary>
        public int Wave3RestrictedLimitBonus()
        {
            // 베놈(양면) — 제한 업그레이드 1장 추가(종류 무관).
            return HeroDef != null && HeroDef.Code == "20001a" ? 1 : 0;
        }

        /// <summary>사이드 홀스터(20021) — [[무기]] 제한 업그레이드만 1장 추가.</summary>
        public int Wave3WeaponRestrictedLimitBonus()
        {
            return Play.Any(c => c.Def.Code == "20021" && !IsTextBlanked(c)) ? 1 : 0;
        }

        internal bool Wave3AttackHasRanged(Card attacker)
        {
            if (attacker == null) return false;
            if (attacker.Def.Code == "17013" && !IsTextBlanked(attacker)) return true;                              // 욘두 [star]
            if (attacker.Def.Code == "20016") return true;                              // 스타로드(동료) [star]
            if (attacker == Identity && Wave3HeroAerial()) return true;                 // 제트 부츠 — 비행
            return false;
        }

        // ══════════════════════════════════════════════════════════ 결제 · 비용

        /// <summary>비용 감소 — 드랙스의 '단검 도약'(19005)은 복수 카운터 1개당 1.</summary>
        public int Wave3CostReduction(CardDef def)
        {
            if (def == null) return 0;
            if (def.Code == "19005")
                return Math.Min(Math.Max(0, def.Cost), VengeanceCounters);
            return 0;
        }

        /// <summary>공생체 유대 — 이번 페이즈 1회, 피해 1을 받고 만능 자원 1.</summary>
        internal void Wave3AddVenomBondOption(List<ResourceOption> opts)
        {
            if (HeroDef == null || HeroDef.Code != "20001a" || Form != Form.Hero) return;
            // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). VenomBondUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("20001a", "symbiotic-bond"), Identity, Active) || GameEnded) return;
            opts.Add(new ResourceOption
            {
                Id = "venombond",
                Label = "공생체 유대 (피해 1 → 만능 1)",
                Type = "wild",
                Value = 1,
                Card = Identity,
                Source = "venombond"
            });
        }

        /// <summary>스타로드 '무모한 계획' — 뒷면 조우 카드 1장을 받고 이 카드의 비용을 3 줄인다(라운드 1회).</summary>
        public int Wave3OfferStarLordDiscount(Card card, int cost)
        {
            if (cost < 0 || card == null || GameEnded) return cost; // 비용 0이어도 뒷면 조우를 받을 수 있다(텍스트)
            if (HeroDef == null || HeroDef.Code != "17001a" || Form != Form.Hero) return cost;
            if (StarLordDiscountUsed) return cost;
            if (EncounterDeck.Count == 0 && EncounterDiscard.Count == 0) return cost;
            if (!CanAfford(Math.Max(0, cost - 3))) return cost;   // 할인해도 낼 수 없으면 묻지 않는다
            var p = new ChoicePrompt
            {
                Title = "무모한 계획",
                Message = $"'{card.Def.Ko}'을(를) 플레이합니다. 뒷면 조우 카드 1장을 받고 비용을 3 줄일까요? (라운드당 1회)",
                PreviewCode = "17001a",
                CancelLabel = "넘어간다"
            };
            p.Add("뒷면 조우 카드 1장을 받는다 — 비용 -3");
            // v3.7 (3-3) — '그냥 낸다' 선택지는 취소 버튼과 같은 뜻이라 중복이었다. 취소 버튼 하나만 둔다.
            if (Choose(p) != 0) return cost;
            if (!Wave3GiveFacedownEncounter(Active, "무모한 계획")) return cost;
            StarLordDiscountUsed = true;
            int reduced = Math.Max(0, cost - 3);
            Say($"무모한 계획: 비용 {cost} → {reduced} (뒷면 조우 {FacedownEncounterCount}장)");
            return reduced;
        }

        /// <summary>뒷면 조우 카드 3장을 특정 플레이어 앞에 받는가(스타로드 능력·17016 등).</summary>
        public bool Wave3GiveFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || GameEnded) return false;
            // Wave 9 — 공중 정찰(53009) 난입: 정찰 카운터로 뒷면 조우 카드 수령 방지(쇄도 포함).
            if (W97OfferReconPrevent(p)) return true;
            Card c = TopEncounter();
            if (c == null) { Say($"{reason}: 조우 덱이 비어 뒷면 조우 카드를 받지 못합니다."); return false; }
            c.Zone = Zone.SetAside;
            p.FacedownEncounters.Add(c);
            // 공개 멘트용 — 쇄도로 받은 카드인지 기록하고, 조우 단계 중이면 전체 장수를 늘린다.
            NoteFacedownEncounterGiven(p, c, reason);
            Say($"{reason}: 뒷면 조우 카드 1장을 받습니다. ({p.Label} 앞 뒷면 조우 {p.FacedownEncounters.Count}장)");
            Ui.Animate(AnimKind.EncounterReveal, c.Uid, null);
            return true;
        }

        // ══════════════════════════════════════════════════════════ 플레이·이벤트 반응

        /// <summary>손에서 카드를 플레이했다 — 이번 라운드 카드 수를 센다(가모라).</summary>
        public void Wave3OnCardPlayed(Card card)
        {
            if (card == null) return;
            Active.CardsPlayedThisRound++;
            // 웨이브3 재검사 — 난입/반응 이벤트도 플레이한 공격/저지 이벤트로 센다.
            if (card.Def != null && card.Def.Kind == CardType.Event)
            {
                if (TraitsContain(card.Def.Traits ?? "", "Attack")) Active.AttackEventPlayedThisTurn = true;
                if (TraitsContain(card.Def.Traits ?? "", "Thwart")) Active.ThwartEventPlayedThisTurn = true;
            }
        }

        /// <summary>이벤트 해결 뒤의 반응 — 가모라 기교·정밀함, 가모라의 검, 스타로드/베놈 카드 연계.</summary>
        public void Wave3AfterEventPlayed(Card card)
        {
            if (card == null || card.Def == null || GameEnded) return;
            string traits = card.Def.Traits ?? "";
            bool atk = TraitsContain(traits, "Attack");
            bool thw = TraitsContain(traits, "Thwart");
            if (atk) Active.AttackEventPlayedThisTurn = true;
            if (thw) Active.ThwartEventPlayedThisTurn = true;

            // 가모라 (히어로) — 기교: 공격 이벤트 뒤 위협 1 / 정밀함: 저지 이벤트 뒤 피해 1. 페이즈당 각 1회.
            // v3.5 — 속박(18027)이 장착되어 있으면 가모라의 기본 본문은 없는 것으로 취급한다.
            // v3.15.16 — 공용 한도(LimitUsage)로 이관. 개시 시점(사용을 고른 직후, 대상 고르기 전)에 차감한다:
            //   대상을 고르다 취소해도 한도는 소진된다(RRG p.26-27 Limit). 거절(넘어간다)하면 차감하지 않는다.
            if (IsGamora && Form == Form.Hero && !GamoraBaseBlanked && !HeroTriggersBlocked)
            {
                if (atk && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("18001a", "finesse"), Identity, Active))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "기교",
                        Message = "공격 이벤트를 플레이했습니다. 음모 하나에서 위협 1을 제거할까요? (페이즈당 1회)",
                        PreviewCode = "18001a",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("기교 — 위협 1 제거");
                    p.Add("넘어간다");
                    if (Choose(p) == 0)
                    {
                        LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("18001a", "finesse"), Identity, Active);
                        // 구간17 E4 — 대상 취소는 반응만 취소, 이벤트 플레이 롤백 아님(한도는 소진 유지).
                        Card sch; SuppressPlayCancelDepth++;
                        try { sch = PickSchemeForThreatRemoval(1); } finally { SuppressPlayCancelDepth--; }
                        if (sch != null)
                        {
                            Say("기교: 음모에서 위협 1을 제거합니다.");
                            RemoveThreat(sch, 1, "기교", ThreatRemovalSource.Direct);
                        }
                    }
                }
                if (thw && LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("18001a", "precision"), Identity, Active))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "정밀함",
                        Message = "저지 이벤트를 플레이했습니다. 적 하나에게 피해 1점을 줄까요? (페이즈당 1회)",
                        PreviewCode = "18001a",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("정밀함 — 피해 1");
                    p.Add("넘어간다");
                    if (Choose(p) == 0)
                    {
                        LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("18001a", "precision"), Identity, Active);
                        Card t; SuppressPlayCancelDepth++;
                        try { t = PickEnemy("정밀함 — 피해 1", true, true, true); } finally { SuppressPlayCancelDepth--; }   // 구간17 E4 취소=반응만 취소
                        if (t != null)
                        {
                            Say($"정밀함: {t.Name}에게 피해 1점");
                            Ui.Animate(AnimKind.HeroStrike, t.Uid, "1");
                            Ui.Pause(180);
                            DealDamage(t, 1, false, "정밀함", true);
                        }
                    }
                }
            }

            // 가모라의 검(18010) — 공격 이벤트를 플레이한 뒤 적 하나에게 피해 1.
            // 구간17 재검수 E4 — 가모라의 검은 사본마다 반응한다.
            foreach (Card sword in Play.Where(c => c.Def.Code == "18010" && !IsTextBlanked(c)).ToList())
            {
                if (!atk || Form != Form.Hero || GameEnded || !Enemies.Any()) break;
                // 웨이브3 재검사 — 선택 반응(Response)이라 쓸지 묻고, 공격 능력이 아니라 경호를 무시한다.
                var sp = new ChoicePrompt { Title = "가모라의 검", Message = "공격 이벤트를 플레이했습니다. 적 하나에게 피해 1점을 줄까요?", PreviewCode = "18010", CancelLabel = "넘어간다" };
                sp.Add("가모라의 검 — 피해 1");
                sp.Add("넘어간다");
                if (Choose(sp) == 0)
                {
                    Card t; SuppressPlayCancelDepth++;
                    try { t = PickEnemy("가모라의 검 — 피해 1", true, true, true); } finally { SuppressPlayCancelDepth--; } // 구간17 E4
                    if (t != null)
                    {
                        Say($"가모라의 검: {t.Name}에게 피해 1점");
                        Ui.Animate(AnimKind.HeroStrike, t.Uid, "1");
                        Ui.Pause(180);
                        DealDamage(t, 1, false, "가모라의 검", true);
                    }
                }
            }
        }

        /// <summary>히어로가 기본 공격을 할 때의 난입 — 단검 도약(19005)·선두 타격(19017)·갓슬레이어(18018).</summary>
        public int Wave3OfferBasicAttackBoost(Card target, int atk, ref bool overkill, ref bool piercing, ref bool readyAfter)
        {
            // 갓슬레이어(18018) — 고유 적에게 기본 공격할 때 소진 → 공격 +2
            Card slayer = Play.FirstOrDefault(c => c.Def.Code == "18018" && !c.Exhausted && !IsTextBlanked(c));   // 웨이브3 재검사 — 본문 무효면 발동 불가
            if (slayer != null && target != null && target.Def != null && target.Def.Unique)
            {
                var p = new ChoicePrompt
                {
                    Title = "갓슬레이어",
                    Message = $"고유 적 {target.Name}에게 기본 공격합니다. 갓슬레이어를 소진하고 공격 +2를 얻을까요?",
                    PreviewCode = "18018",
                    CancelLabel = "넘어간다"
                };
                p.Add("갓슬레이어 — 공격 +2");
                p.Add("넘어간다");
                if (Choose(p) == 0)
                {
                    slayer.Exhausted = true;
                    atk += 2;
                    Say("갓슬레이어: 공격 +2");
                }
            }
            // 단검 도약(19005, 손패) — 기본 공격 +5, 압살·관통.
            Card leap;
            while ((leap = Hand.FirstOrDefault(c => c.Def.Code == "19005")) != null && Form == Form.Hero) // 구간18 A3 사본마다
            {
                int cost = ComputeCost(leap.Def);
                var p = new ChoicePrompt
                {
                    Title = "단검 도약",
                    Message = $"기본 공격에 공격 +5와 압살·관통을 줄까요? (비용 {cost})",
                    PreviewCode = "19005",
                    CancelLabel = "넘어간다"
                };
                p.Add($"단검 도약 — 공격 +5 (비용 {cost})");
                p.Add("넘어간다");
                if (Choose(p) != 0) break;
                if (PayThenDiscard(leap, "단검 도약", cost))
                {
                    atk += 5;
                    overkill = true;
                    piercing = true;
                    Say("단검 도약: 공격 +5 (압살·관통)");
                }
                else break;
            }
            // 선두 타격(19017, 손패) — 조우 덱 맨 위를 버려 그 부스트 아이콘만큼 공격 -X, 그래도 피해를 주면 준비.
            Card lead;
            while ((lead = Hand.FirstOrDefault(c => c.Def.Code == "19017")) != null && Form == Form.Hero && EncounterDeck.Count > 0) // 구간18 A3 사본마다
            {
                var p = new ChoicePrompt
                {
                    Title = "선두 타격",
                    Message = "조우 덱 맨 위 카드를 버려 그 부스트 아이콘만큼 이번 공격의 공격력을 줄이고, 그래도 피해를 주면 히어로를 준비시킬까요?",
                    PreviewCode = "19017",
                    CancelLabel = "넘어간다"
                };
                p.Add("선두 타격 사용");
                p.Add("넘어간다");
                if (Choose(p) != 0) break;
                if (PayThenDiscard(lead, "선두 타격", ComputeCost(lead.Def)))
                {
                    Card top;
                    int icons = V192DiscardTopBoost(out top);   // 구간14 재검수 A
                    if (top != null)
                    {
                        Say($"선두 타격: {top.Name}을(를) 버립니다. (부스트 아이콘 {icons})");
                        atk = Math.Max(0, atk - icons);
                        readyAfter = true;
                    }
                }
                else break;
            }
            return atk;
        }

        /// <summary>히어로가 기본 저지를 할 때의 난입 — 화려한 등장(20013).</summary>
        public int Wave3OfferBasicThwartBoost(Card scheme, int thw, ref bool healAfter)
        {
            Card entrance = Hand.FirstOrDefault(c => c.Def.Code == "20013");
            if (entrance == null || Form != Form.Hero || scheme == null) return thw;
            int cost = ComputeCost(entrance.Def);
            var p = new ChoicePrompt
            {
                Title = "화려한 등장",
                Message = $"기본 저지에 저지 +2를 줄까요? (비용 {cost})",
                PreviewCode = "20013",
                CancelLabel = "넘어간다"
            };
            p.Add($"화려한 등장 — 저지 +2 (비용 {cost})");
            p.Add("넘어간다");
            if (Choose(p) == 0 && PayThenDiscard(entrance, "화려한 등장", cost))
            {
                thw += 2;
                healAfter = true;
                Say("화려한 등장: 저지 +2");
            }
            return thw;
        }

        // ══════════════════════════════════════════════════════════ 빌런 활성화 · 형태 전환

        /// <summary>빌런이 이 플레이어를 공격한 뒤 — 드랙스 복수 카운터, 앙갚음(19007)·불굴의 정신(19019).</summary>
        /// <summary>
        /// v3.7 (3-5) — 드랙스 '복수' — 빌런이 나를 공격한 뒤 복수 카운터 1개(최대 3).
        /// 기본 활성화뿐 아니라 조우 카드·부스트 등으로 일어난 추가 공격에도 똑같이 센다.
        /// (AttackPlayer 가 빌런 공격마다 부른다.)
        /// </summary>
        public void Wave3DraxVengeanceOnVillainAttack()
        {
            if (GameEnded || !IsDrax || Form != Form.Hero || Identity == null || HeroTriggersBlocked) return;
            // 원문은 선택 반응(Response)이다 — 받을지 묻는다.
            var vp = new ChoicePrompt
            {
                Title = "드랙스 — 복수",
                Message = VengeanceCounters < 3
                    ? "빌런이 드랙스를 공격했습니다. 복수 카운터 1개를 놓을까요?"
                    : "복수 카운터가 가득 찼습니다. 카드 1장을 뽑을까요?",
                PreviewCode = "19001a",
                CancelLabel = "넘어간다"
            };
            vp.Add("반응 사용");
            vp.Add("넘어간다");
            if (Choose(vp) != 0) return;
            if (VengeanceCounters < 3)
            {
                Identity.Counters = VengeanceCounters + 1;
                Say($"드랙스: 복수 카운터 1개 (총 {Identity.Counters}/3) — 공격 +{Identity.Counters}");
                Ui.Animate(AnimKind.Status, Identity.Uid, "복수!");
            }
            else
            {
                Say("드랙스: 복수 카운터가 가득 차(3개) 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
        }

        public void Wave3AfterVillainAttacked(Card src)
        {
            if (GameEnded || src == null) return;
            // 드랙스 복수 카운터는 AttackPlayer 안에서 모든 빌런 공격(기본·추가)에 붙는다 — v3.7 (3-5).
            // 앙갚음(19007, 손패) — 빌런이 공격한 뒤 공격력만큼 피해
            Card revenge = Hand.FirstOrDefault(c => c.Def.Code == "19007");
            // 공격 능력이므로 경호 하수인이 교전 중이면 빌런을 공격할 수 없다.
            bool guardBlocks = GuardMinionInPlay;
            // 2026-12-16 — 다중 빌런에서는 공격한 빌런이 Villain 객체가 아닐 수 있다.
            if (revenge != null && Form == Form.Hero && src.Def != null && src.Def.Kind == CardType.Villain && Enemies.Contains(src) && !guardBlocks)
            {
                int cost = ComputeCost(revenge.Def);
                var p = new ChoicePrompt
                {
                    Title = "앙갚음",
                    Message = $"빌런 {src.Name}에게 공격력({HeroAtk})만큼 피해를 줄까요? (비용 {cost})",
                    PreviewCode = "19007",
                    CancelLabel = "넘어간다"
                };
                p.Add($"앙갚음 — 피해 {HeroAtk} (비용 {cost})");
                p.Add("넘어간다");
                if (Choose(p) == 0 && PayThenDiscard(revenge, "앙갚음", cost) && Enemies.Contains(src))
                {
                    // Hero Response (attack)라 기절 상태면 피해 대신 기절만 버린다.
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        Say("앙갚음: 기절 상태라 공격하지 못하고 기절만 제거합니다.");
                        return;
                    }
                    int dmg = HeroAtk;
                    Say($"앙갚음: {src.Name}에게 피해 {dmg}점");
                    Ui.Animate(AnimKind.HeroStrike, src.Uid, dmg.ToString());
                    Ui.Pause(200);
                    StrikeAndRetaliate(Identity, src, dmg, "앙갚음", true);
                }
            }
        }

        /// <summary>형태 전환 뒤 — 드랙스가 일상으로 돌아오면 복수 카운터를 모두 제거하고 카운터당 피해 2 치료.</summary>
        public void Wave3OnFormChanged()
        {
            RefreshGrantedTraits();   // 스타로드 — 히어로/일상 전환에 따라 동료의 가디언 특성이 붙고 떨어진다
            if (HeroDef == null || Identity == null) return;
            if (HeroDef.Code == "19001a" && Form == Form.AlterEgo && Identity.Counters > 0)
            {
                int n = Identity.Counters;
                Identity.Counters = 0;
                int heal = n * 2;
                Say($"드랙스: 복수 카운터 {n}개를 모두 제거하고 피해 {heal}점을 치료합니다.");
                Heal(Identity, heal);
            }
        }

        /// <summary>하수인이 공격을 개시할 때의 난입 — 선제타(18015)·제압(19018). 피해로 하수인이 격파되면 true.</summary>
        public bool Wave3OfferMinionAttackInterrupts(Card minion)
        {
            Wave3SubdueOffered = true; // 구간18 A1
            if (minion == null || GameEnded) return false;
            // 제압(19018, 손패) — 이 공격 동안 공격 -3. 구간18 재검수: 원문에 'you' 제한이
            // 없어 전 플레이어 히어로 손패·사본마다 제시하고, 기절한 하수인은 공격을
            // 개시하지 못하므로 제시하지 않는다(선제타와 같은 판정).
            if (!minion.Stunned)
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(pl => !pl.Defeated && pl.Form == Form.Hero).ToList())
            {
                Card suppress;
                while (!GameEnded && (suppress = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "19018")) != null)
                {
                    bool used = false;
                    using (As(owner))
                    {
                        int cost = ComputeCost(suppress.Def);
                        var p = new ChoicePrompt
                        {
                            Title = "제압",
                            Message = $"'{minion.Name}'이(가) 공격을 개시합니다. 그 공격에 공격 -3을 줄까요? (비용 {cost})",
                            PreviewCode = "19018",
                            CancelLabel = "넘어간다"
                        };
                        p.Add($"제압 — 공격 -3 (비용 {cost})");
                        p.Add("넘어간다");
                        if (Choose(p) == 0 && PayThenDiscard(suppress, "제압", cost))
                        {
                            MinionTempAtkPenalty += 3;
                            Say($"제압: {minion.Name}의 이번 공격 공격 -3");
                            used = true;
                        }
                    }
                    if (!used) break;
                }
            }
            // 선제타(18015, 손패) — 하수인이 공격을 개시할 때 그 하수인에게 피해 2.
            // 웨이브3 재검사 — 원문에 'you' 제한이 없어 다른 플레이어의 선제타도 쓸 수 있고,
            // 기절한 하수인은 공격을 개시하지 못하므로 난입 창 자체가 열리지 않는다.
            if (!minion.Stunned && Minions.Contains(minion))
            {
                foreach (PlayerState owner in PlayersInPlayerOrder().Where(pl => !pl.Defeated && pl.Form == Form.Hero).ToList())
                {
                    while (!GameEnded && Minions.Contains(minion))
                    {
                        Card pre = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "18015");
                        if (pre == null) break;
                        bool used = false;
                        using (As(owner))
                        {
                            int cost = ComputeCost(pre.Def);
                            var p = new ChoicePrompt
                            {
                                Title = "선제타",
                                Message = $"'{minion.Name}'이(가) 공격을 개시합니다. 그 하수인에게 피해 2점을 줄까요? (비용 {cost})",
                                PreviewCode = "18015",
                                CancelLabel = "넘어간다"
                            };
                            p.Add($"선제타 — 피해 2 (비용 {cost})");
                            p.Add("넘어간다");
                            if (Choose(p) == 0 && PayThenDiscard(pre, "선제타", cost))
                            {
                                used = true;
                                // (attack) 난입 — 사용자가 기절이면 전체가 취소되고 기절만 제거된다.
                                if (Identity != null && Identity.Stunned)
                                {
                                    Identity.Status &= ~Status.Stunned;
                                    Say("선제타: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                                }
                                else
                                {
                                    Say($"선제타: {minion.Name}에게 피해 2점");
                                    Ui.Animate(AnimKind.HeroStrike, minion.Uid, "2");
                                    Ui.Pause(180);
                                    DealDamage(minion, 2, false, "선제타", true);
                                }
                                Wave3AfterEventPlayed(pre);
                            }
                        }
                        if (!used) break;
                        if (!Minions.Contains(minion) || minion.Damage >= minion.MaxHp) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// v3.15.11 — 반격(18004)·받아넘기기(19006): 인쇄문이 "당신이 피해를 받으려 할 때"라
        /// 공격 피해 난입 창과 '공격이 아닌 피해'(간접 피해·배반) 난입 창에서 모두 제안한다.
        /// </summary>
        public List<ReactionOffer> Wave3AnyDamageInterruptOffers(int[] box)
        {
            var list = new List<ReactionOffer>();
            if (box == null || box[0] <= 0) return list;

            // 반격(18004, 손패) — 피해 3 방지 + 적 1 피해 + 위협 1.
            // 웨이브3 재검사 — 여러 장이면 한 장씩 이어서 쓸 수 있게 매번 손패에서 다시 찾는다.
            list.Add(new ReactionOffer
            {
                Name = "반격",
                Label = "피해 3 방지 · 적 1 피해 · 위협 1",
                Detail = "반격 (손패)",
                Code = "18004",
                Title = "반격",
                MessageOf = () => $"피해 {box[0]}점 중 3점을 방지하고 적에게 피해 1·음모 위협 1을 할까요?",
                Available = () => !GameEnded && Form == Form.Hero && HandLikeCards().Any(c => c.Def.Code == "18004") && box[0] > 0,
                Use = () =>
                {
                    Card riposte = HandLikeCards().FirstOrDefault(c => c.Def.Code == "18004");
                    if (riposte == null) return false;
                    int cost = ComputeCost(riposte.Def);
                    if (!PayThenDiscard(riposte, "반격", cost)) return false;
                    // 웨이브3 재검사 — (attack/defense/thwart)라 기절·혼란 중 하나라도 있으면
                    // 전체 능력이 취소되고 해당 상태 카드가 모두 제거된다(RRG Player Ability Type).
                    if (Identity != null && (Identity.Stunned || Identity.Confused))
                    {
                        Identity.Status &= ~(Status.Stunned | Status.Confused);
                        Say("반격: 기절/혼란 상태라 효과가 취소되고 상태만 제거됩니다.");
                        Wave3AfterEventPlayed(riposte);
                        return true;
                    }
                    int n = Math.Min(3, box[0]);
                    box[0] -= n;
                    Say($"반격: 피해 {n}점 방지");
                    if (Enemies.Any())
                    {
                        Card t = PickEnemy("반격 — 피해 1");
                        if (t != null)
                        {
                            Ui.Animate(AnimKind.HeroStrike, t.Uid, "1");
                            DealDamage(t, 1, false, "반격", true);
                        }
                    }
                    Card sch = PickSchemeForThreatRemoval(1, true); // 구간17 P3 반격 (thwart) 순찰 적용
                    if (sch != null) RemoveThreat(sch, 1, "반격", ThreatRemovalSource.HeroThwart); // 구간17 재검수 P3 — (thwart)라 저지 출처
                    Wave3AfterEventPlayed(riposte);
                    return true;
                }
            });

            // 받아넘기기(19006, 손패) — 공격 값의 두 배만큼 방지.
            Card deflect = HandLikeCards().FirstOrDefault(c => c.Def.Code == "19006");
            list.Add(new ReactionOffer
            {
                Name = "받아넘기기",
                Label = "공격력×2 만큼 방지",
                Detail = "받아넘기기 (손패)",
                Code = "19006",
                Title = "받아넘기기",
                MessageOf = () => $"피해 {box[0]}점 중 공격력×2({HeroAtk * 2})만큼 방지할까요?",
                Available = () => !GameEnded && Form == Form.Hero && HandLikeCards().Any(c => c.Def.Code == "19006") && box[0] > 0, // 구간18 A3 사본마다
                Use = () =>
                {
                    Card d2 = HandLikeCards().FirstOrDefault(c => c.Def.Code == "19006"); if (d2 == null) return false;
                    int cost = ComputeCost(d2.Def);
                    if (!PayThenDiscard(d2, "받아넘기기", cost)) return false;
                    int n = Math.Min(box[0], HeroAtk * 2);
                    box[0] -= n;
                    Say($"받아넘기기: 피해 {n}점 방지 (남은 {box[0]})");
                    return true;
                }
            });
            return list;
        }

        /// <summary>
        /// v3.15.11 — 제압(19018): '적(enemy)'이 공격을 개시할 때 — 빌런의 공격에도 쓸 수 있다.
        /// (전에는 하수인 공격 개시 지점에만 제안되어 빌런의 큰 공격을 깎지 못했다.)
        /// </summary>
        public int Wave3OfferVillainAttackInterrupts(int dmg, Card villain)
        {
            Wave3SubdueOffered = true; // 구간18 A1
            if (GameEnded || dmg <= 0 || villain == null) return dmg;
            // 구간18 재검수 — 원문에 'you' 제한이 없어 전 플레이어 히어로 손패·사본마다 제시.
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(pl => !pl.Defeated && pl.Form == Form.Hero).ToList())
            {
                Card suppress;
                while (!GameEnded && dmg > 0 && (suppress = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "19018")) != null)
                {
                    bool used = false;
                    using (As(owner))
                    {
                        int cost = ComputeCost(suppress.Def);
                        var p = new ChoicePrompt
                        {
                            Title = "제압",
                            Message = $"'{villain.Name}'이(가) 공격을 개시합니다. 그 공격에 공격 -3을 줄까요? (비용 {cost})",
                            PreviewCode = "19018",
                            CancelLabel = "넘어간다"
                        };
                        p.Add($"제압 — 공격 -3 (비용 {cost})");
                        p.Add("넘어간다");
                        if (Choose(p) == 0 && PayThenDiscard(suppress, "제압", cost))
                        {
                            Say($"제압: {villain.Name}의 이번 공격 공격 -3 (피해 {dmg} → {Math.Max(0, dmg - 3)})");
                            dmg = Math.Max(0, dmg - 3);
                            used = true;
                        }
                    }
                    if (!used) break;
                }
            }
            return dmg;
        }

        /// <summary>하수인 공격의 임시 공격력 감소(제압).</summary>
        public int MinionTempAtkPenalty;
        public bool Wave3SubdueOffered; // 구간18 A1 카드 효과 공격 중복 제시 방지

        // ══════════════════════════════════════════════════════════ 공격 피해 난입

        /// <summary>빌런·하수인 공격 피해를 막는 난입 목록 — 배드 보이·제트 부츠·반격·받아넘기기·튕겨내기·휘감는 촉수.</summary>
        public List<ReactionOffer> Wave3AttackInterruptOffers(int[] box, Card attacker)
        {
            var list = new List<ReactionOffer>();
            if (box == null || box[0] <= 0) return list;

            // 배드 보이(17006) — 빌런 공격 피해를 모두 방지하고 일상으로 전환 + 카드 2장.
            list.Add(new ReactionOffer
            {
                Name = "배드 보이",
                Label = "피해 모두 방지 · 일상 전환 · 카드 2장",
                Detail = "배드 보이 (서포트)",
                Code = "17006",
                Title = "배드 보이",
                MessageOf = () => $"피해 {box[0]}점을 받으려 합니다. 배드 보이를 버리고 모두 방지할까요?",
                Available = () => !GameEnded && Form == Form.Hero && attacker == Villain &&
                    Play.Any(c => c.Def.Code == "17006" && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card bad = Play.FirstOrDefault(c => c.Def.Code == "17006" && !IsTextBlanked(c));
                    if (bad == null) return false;
                    DiscardFromPlay(bad, "배드 보이");
                    box[0] = 0;
                    Say("배드 보이! 공격 피해를 모두 방지합니다.");
                    Ui.Animate(AnimKind.Banner, null, "배드 보이!");
                    if (Form == Form.Hero) FlipFormQuiet();
                    DrawToHand(2);
                    return true;
                }
            });

            // 제트 부츠(17008)는 "피해를 받으려 할 때"라 DealDamage 공용 경로에서만 묻는다(이중 창 방지).

            // 반격(18004)·받아넘기기(19006) — '피해를 받으려 할 때'면 어떤 피해든 막을 수 있다.
            list.AddRange(Wave3AnyDamageInterruptOffers(box));

            // 튕겨내기(19015, 손패) — 최대 5 방지, 방지한 만큼 덱 맨 위를 버린다.
            // 웨이브3 확인 필요 4 — "an identity"라 전 플레이어 손패에서 쓸 수 있다(경고와 동일).
            // 비용·덱 버리기는 카드 소유 플레이어 기준이다.
            list.Add(new ReactionOffer
            {
                Name = "튕겨내기",
                Label = "최대 피해 5 방지",
                Detail = "튕겨내기 (손패)",
                Code = "19015",
                Title = "튕겨내기",
                MessageOf = () =>
                {
                    Card parry = FindInterruptHandCard("19015", true, out PlayerState owner);
                    string who = parry != null && owner != null && owner != Active ? $" ({owner.Label}의 튕겨내기)" : "";
                    return $"피해 {box[0]}점 중 최대 5점을 방지할까요?{who}";
                },
                Available = () => !GameEnded && box[0] > 0 &&
                    FindInterruptHandCard("19015", true, out _) != null,
                Use = () =>
                {
                    Card parry = FindInterruptHandCard("19015", true, out PlayerState owner);
                    if (parry == null) return false;
                    using (As(owner))
                    {
                        int cost = ComputeCost(parry.Def);
                        if (!PayThenDiscard(parry, "튕겨내기", cost)) return false;
                    }
                    int maxPrevent = Math.Min(box[0], 5);
                    int n = maxPrevent;
                    if (maxPrevent > 1)
                    {
                        var ap = new ChoicePrompt { Title = "튕겨내기", Message = "얼마나 방지할까요? 방지한 만큼 덱 맨 위를 버립니다.", PreviewCode = "19015", Cancelable = false };
                        for (int i = maxPrevent; i >= 1; i--) ap.Add($"피해 {i} 방지 (덱 {i}장 버림)", i);
                        int sel = Choose(ap);
                        if (sel >= 0 && sel < ap.Options.Count) n = (int)ap.Options[sel].Tag;
                    }
                    box[0] -= n;
                    Say($"튕겨내기: 피해 {n}점 방지");
                    using (As(owner))
                    {
                        for (int i = 0; i < n && Deck.Count > 0; i++)
                        {
                            Card top = TopDiscardCandidate();   // 봇 검수(별건) — 공용 덱 위 버리기(거울의 미로·재순환·반응)
                            if (top == null) break;
                            Say($"튕겨내기: 덱 맨 위 {top.Name}을(를) 버립니다.");
                        }
                    }
                    return true;
                }
            });

            // 휘감는 촉수(20003)는 공격 개시 시점(OfferSpiderSenseInterrupt)에서 처리한다.
            return list;
        }

        /// <summary>제트 부츠(17008) — 어떤 피해든, 소진해 뒷면 조우 1장당 1 방지. DealDamage에서 부른다.</summary>
        public int Wave3OfferJetBootsPrevention(int amount)
        {
            if (GameEnded || amount <= 0 || Form != Form.Hero) return amount;
            Card boots = Play.FirstOrDefault(c => c.Def.Code == "17008" && !c.Exhausted && !IsTextBlanked(c));
            if (boots == null || FacedownEncounterCount <= 0) return amount;
            var p = new ChoicePrompt
            {
                Title = "제트 부츠",
                Message = $"피해 {amount}점을 받으려 합니다. 제트 부츠를 소진해 뒷면 조우 {FacedownEncounterCount}장만큼 막을까요?",
                PreviewCode = "17008",
                CancelLabel = "넘어간다"
            };
            p.Add("제트 부츠 — 피해 방지");
            p.Add("넘어간다");
            if (Choose(p) != 0) return amount;
            boots.Exhausted = true;
            int n = Math.Min(amount, FacedownEncounterCount);
            Say($"제트 부츠: 뒷면 조우 {FacedownEncounterCount}장 → 피해 {n} 방지 (남은 {amount - n})");
            return amount - n;
        }

        /// <summary>형태 전환을 안내 창 없이 조용히 처리한다(배드 보이 — 피해 방지 뒤 일상으로).</summary>
        private void FlipFormQuiet()
        {
            Form = Form == Form.Hero ? MarvelChampionsPC.Engine.Form.AlterEgo : MarvelChampionsPC.Engine.Form.Hero;
            // RRG — 카드 효과 전환(죽기엔 너무 고집스러워)은 기본 자발적 전환을 소모하지 않는다.
            OnFormChanged();
            Wave2OnFormChanged();
            Wave3OnFormChanged();
            Say(Form == Form.Hero ? $"변신! {HeroName}" : $"{AlterName}(으)로 돌아갑니다");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════════ 동료 행동 뒤

        // 웨이브3 확인 필요 3 — 마터(19012) 스냅샷: 공격 전 빌런 단계 · 결과 피해 실제 수령 여부.
        public int Wave3AllyAttackStageBefore;
        public bool Wave3AllyConseqTaken;

        /// <summary>동료가 공격·저지한 뒤 — 아담 워록 · 베타 레이 빌 · 마터 · 코스모 · 가모라(동료) · 사격 연습.</summary>
        public void Wave3AfterAllyAction(Card ally, string kind, Card target)
        {
            if (ally == null || GameEnded) return;
            bool attack = kind == "attack";

            // 아담 워록(17011) — 공격/저지 뒤 손에서 무작위 1장 버리고 자원 종류로 분기.
            // v3.15.11 — 인쇄는 '반응'(선택)이다: 먼저 쓸지 물어보고, [wild] 선택지에 '치료 3'도 넣는다.
            // Wave 9 — 53014 재판도 같은 처리.
            if ((ally.Def.Code == "17011" || ally.Def.Code == "53014") && Hand.Count > 0)
            {
                var q0 = new ChoicePrompt
                {
                    Title = "아담 워록",
                    Message = "공격/저지 뒤입니다. 손에서 카드 1장을 무작위로 버리고 그 자원의 효과를 낼까요?",
                    PreviewCode = "17011",
                    CancelLabel = "넘어간다"
                };
                q0.Add("사용한다 — 무작위 1장 버리기");
                q0.Add("넘어간다");
                bool adUsed = Choose(q0) == 0;
                if (adUsed)
                {
                    Card lost = Hand[Rng.Next(Hand.Count)];
                    DiscardFromHand(lost, "아담 워록");
                    Say($"아담 워록: 손에서 {lost.Name}을(를) 무작위로 버립니다.");
                    // 웨이브3 재검사 — 인쇄 자원이 여러 종류면 고른다. [wild]면 아래 선택지로.
                    var resTypes = lost.Def.Res.Distinct().ToList();
                    string res = resTypes.Count == 0 ? "wild" : resTypes[0];
                    if (resTypes.Count > 1 && !resTypes.Contains("wild"))
                    {
                        var rp = new ChoicePrompt { Title = "아담 워록", Message = "버린 카드의 자원 중 하나를 고르세요.", PreviewCode = "17011" };
                        foreach (string r in resTypes) rp.Add(r, r);
                        int ri = Choose(rp);
                        if (ri >= 0) res = (string)rp.Options[ri].Tag;
                    }
                    else if (resTypes.Contains("wild")) res = "wild";
                    switch (res)
                    {
                        case "physical":
                            {
                                Card sch = PickSchemeForThreatRemoval(3);
                                if (sch != null) { Say("아담 워록: 육체 → 위협 3 제거"); RemoveThreat(sch, 3, "아담 워록", ThreatRemovalSource.Direct); }
                                break;
                            }
                        case "energy":
                            {
                                Say("아담 워록: 에너지 → 피해 3 치료");
                                // "an identity" — 다른 플레이어 아이덴티티도 가능.
                                var ids = Players.Where(pl => !pl.Defeated && pl.Identity != null).Select(pl => pl.Identity).ToList();
                                Card healTarget = ids.Count <= 1 ? Identity : PickCharacter("아담 워록 — 치료할 아이덴티티", ids);
                                if (healTarget != null) Heal(healTarget, 3);
                                break;
                            }
                        case "mental":
                            {
                                Card t = PickEnemy("아담 워록 — 피해 3");
                                if (t != null) { Say($"아담 워록: 정신 → {t.Name}에게 피해 3"); DealDamage(t, 3, false, "아담 워록", true); }
                                break;
                            }
                        default:
                            {
                                var p = new ChoicePrompt { Title = "아담 워록", Message = "만능 — 위협 3 제거 · 피해 3 · 피해 3 치료 중 하나.", PreviewCode = "17011", CancelLabel = "넘어간다" };
                                p.Add("위협 3 제거");
                                p.Add("피해 3");
                                p.Add("피해 3 치료");
                                int wp = Choose(p);
                                if (wp == 0)
                                {
                                    Card sch = PickSchemeForThreatRemoval(3);
                                    if (sch != null) RemoveThreat(sch, 3, "아담 워록", ThreatRemovalSource.Direct);
                                }
                                else if (wp == 1)
                                {
                                    Card t = PickEnemy("아담 워록 — 피해 3");
                                    if (t != null) DealDamage(t, 3, false, "아담 워록", true);
                                }
                                else if (wp == 2)
                                {
                                    Say("아담 워록: 만능 → 피해 3 치료");
                                    var ids = Players.Where(pl => !pl.Defeated && pl.Identity != null).Select(pl => pl.Identity).ToList();
                                    Card healTarget = ids.Count <= 1 ? Identity : PickCharacter("아담 워록 — 치료할 아이덴티티", ids);
                                    if (healTarget != null) Heal(healTarget, 3);
                                }
                                break;
                            }
                    }
                }
            }

            // 베타 레이 빌(17012) — 공격으로 하수인을 격파한 뒤 메인 음모 위협 2 제거.
            bool defeatedMinion = attack && target != null && target.Def.Kind == CardType.Minion &&
                !Minions.Contains(target);
            if (ally.Def.Code == "17012" && defeatedMinion && !IsTextBlanked(ally))
            {
                // 선택 반응(Response) — 쓸지 묻는다.
                var bp = new ChoicePrompt { Title = "베타 레이 빌", Message = "하수인을 격파했습니다. 메인 음모에서 위협 2를 제거할까요?", PreviewCode = "17012", CancelLabel = "넘어간다" };
                bp.Add("사용한다 — 위협 2 제거");
                bp.Add("넘어간다");
                if (Choose(bp) == 0)
                {
                    Say("베타 레이 빌: 하수인 격파 → 메인 음모 위협 2 제거");
                    RemoveThreat(MainScheme, 2, "베타 레이 빌", ThreatRemovalSource.Direct);
                }
            }

            // 마터(19012) — 공격으로 결과 피해를 받은 뒤 적을 격파했다면 강인함.
            // 웨이브3 확인 필요 3 — 빌런 단계 격파·크루 빌런 격파도 세고, 결과 피해가
            // 방지된 경우(코스모·강인함 등)에는 제시하지 않는다.
            bool defeatedEnemy = defeatedMinion ||
                (attack && target != null && target.Def.Kind == CardType.Villain &&
                 (VillainStage != Wave3AllyAttackStageBefore || !Enemies.Contains(target)));
            if (ally.Def.Code == "19012" && !IsTextBlanked(ally) && attack && defeatedEnemy && Play.Contains(ally) && Wave3AllyConseqTaken)
            {
                // 원문은 선택 반응(Response)이다.
                var mp = new ChoicePrompt { Title = "마터", Message = "마터가 공격으로 적을 격파했습니다. 강인함을 줄까요?", PreviewCode = "19012", CancelLabel = "넘어간다" };
                mp.Add("강인함을 준다");
                mp.Add("넘어간다");
                if (Choose(mp) == 0)
                {
                    AddStatus(ally, Status.Tough, "강인함");
                    Say("마터: 적을 격파해 강인함을 얻습니다.");
                }
            }

            // 코스모(17020) — 결과 피해 방지는 AllyAttack/Thwart 가 사용 전에 따로 묻는다(Wave3OfferCosmo).

            // 잭 플래그(20011) — 저지한 뒤 탄약 카운터 1개.
            if (ally.Def.Code == "20011" && !attack && Play.Contains(ally))
            {
                // 웨이브3 재검사 — 원문은 선택 반응(Response)이라 사용 여부를 묻는다.
                var pj = new ChoicePrompt
                {
                    Title = "잭 플래그",
                    Message = "저지한 뒤입니다. 잭 플래그에게 탄약 카운터 1개를 놓을까요?",
                    PreviewCode = "20011",
                    CancelLabel = "넘어간다"
                };
                pj.Add("탄약 카운터 1개를 놓는다");
                pj.Add("넘어간다");
                if (Choose(pj) == 0)
                {
                    ally.Counters++;
                    Say($"잭 플래그: 저지한 뒤 탄약 카운터 1개 (총 {ally.Counters})");
                }
            }

            // 가모라(동료, 19020) — 공격/저지 뒤 덱 맨 위를 이벤트가 나올 때까지 버려 그 카드를 손에.
            if (ally.Def.Code == "19020" && !IsTextBlanked(ally) && Form == Form.Hero)
            {
                // 원문은 선택 반응(Hero Response)이다.
                var gp = new ChoicePrompt { Title = "가모라(동료)", Message = "덱 맨 위를 이벤트가 나올 때까지 버려 그 카드를 손에 넣을까요?", PreviewCode = "19020", CancelLabel = "넘어간다" };
                gp.Add("반응 사용");
                gp.Add("넘어간다");
                if (Choose(gp) != 0) { /* 넘어간다 */ }
                else
                {
                // 전수 검사 — 덱+버린 더미에 이벤트가 없으면 가드 200까지 재순환을
                // 반복하던 것을 한 바퀴(덱+버린 더미 장수)로 제한한다.
                int guard = Deck.Count + Discard.Count;
                while (guard-- > 0)
                {
                    if (Deck.Count == 0)
                    {
                        // 덱 소진 — 버린 더미를 섞어 계속하고 뒷면 조우 카드 1장(덱 소진 규칙).
                        if (Discard.Count == 0) break;
                        RefillPlayerDeckIfEmpty();
                        if (Deck.Count == 0) break;
                    }
                    Card top = Deck[0];
                    Deck.RemoveAt(0);
                    // 봇 검수 — 거울의 미로 강제 난입(덱에서 조우 카드 버리기).
                    if (SmMazeOfMirrorsInterrupt(top)) continue;
                    if (top.Def.Kind == CardType.Event)
                    {
                        top.Zone = Zone.Hand;
                        Hand.Add(top);
                        Say($"가모라(동료): 이벤트 '{top.Name}'을(를) 손에 넣습니다.");
                        break;
                    }
                    ResetCard(top);
                    top.Zone = Zone.Discard;
                    Discard.Add(top);
                    Say($"가모라(동료): {top.Name}을(를) 버립니다.");
                }
                }
            }

            // 사격 연습(17017) — 무기 업그레이드를 가진 동료가 공격할 때 +2 (수동 사용 — 17017은 아래 발동으로 처리)
        }

        /// <summary>코스모(17020) — 공격/저지 전에 카드 종류를 정하고 맨 위를 버린다. 맞으면 결과 피해를 받지 않는다(true).</summary>
        public bool Wave3OfferCosmo(Card ally)
        {
            // v3.15.12 — 네뷸라 팩의 코스모(22020)도 같은 문장이다.
            if (ally == null || (ally.Def.Code != "17020" && ally.Def.Code != "22020") || GameEnded || IsTextBlanked(ally)) return false;   // 웨이브4 재검사 — 본문 무효면 없음
            string preview = ally.Def.Code;
            var p = new ChoicePrompt
            {
                Title = "코스모",
                Message = "카드 종류를 정합니다. 플레이어 덱 또는 조우 덱 맨 위를 버려 그 종류면 결과 피해를 받지 않습니다.",
                PreviewCode = preview,
                CancelLabel = "넘어간다"
            };
            p.Add("동료", "ally");
            p.Add("자원", "resource");
            p.Add("이벤트", "event");
            p.Add("업그레이드", "upgrade");
            p.Add("지원", "support");
            // v3.15.11 — 인쇄는 '아무 카드 종류'다: 조우 쪽 종류도 고를 수 있다.
            p.Add("하수인", "minion");
            p.Add("배반", "treachery");
            p.Add("부가 음모", "sidescheme");
            p.Add("의무", "obligation");
            p.Add("빌런", "villain");
            p.Add("메인 음모", "mainscheme");
            p.Add("장착물", "attachment");
            // 구간22 재검수 C A7 — '아무 카드 종류'라 환경·플레이어 부가 음모도 고를 수 있다.
            p.Add("환경", "environment");
            p.Add("플레이어 부가 음모", "playersidescheme");
            int pick = Choose(p);
            if (pick < 0) return false;
            string want = (string)p.Options[pick].Tag;
            // 구간22 재검수 C A7 — 덱 선택 창 미리보기도 실제 코스모 코드(17020/22020)로.
            var q = new ChoicePrompt { Title = "코스모", Message = "어느 덱의 맨 위를 버릴까요?", PreviewCode = preview, CancelLabel = "넘어간다" };
            // "a player deck" — 다른 플레이어 덱도 고를 수 있다.
            foreach (PlayerState pl in Players) q.Add(pl.Label + " 덱", pl);
            q.Add("조우 덱", null);
            int which = Choose(q);
            if (which < 0) return false;
            PlayerState deckOwner = q.Options[which].Tag as PlayerState;
            Card top = null;
            if (deckOwner == null)
            {
                top = TopEncounter();
                if (top != null)
                {
                    Say($"코스모: 조우 덱 맨 위 {top.Name}을(를) 버립니다.");
                    ToEncounterDiscard(top);
                }
            }
            else if (deckOwner.Deck.Count > 0 || deckOwner.Discard.Count > 0)
            {
                // 웨이브4 재검사 — 덱이 비면 버린 더미를 섞어 계속한다(뒷면 조우 카드 규칙).
                if (deckOwner.Deck.Count == 0)
                    using (As(deckOwner)) RefillPlayerDeckIfEmpty();
                if (deckOwner.Deck.Count == 0) return false;
                // 봇 검수(별건) — 덱 소유자 기준으로 공용 덱 위 버리기(거울의 미로 등).
                using (As(deckOwner)) top = TopDiscardCandidate();
                if (top == null) return false;
                Say($"코스모: {deckOwner.Label} 덱 맨 위 {top.Name}을(를) 버립니다.");
            }
            if (top == null) return false;
            if (KindKey(top.Def.Kind) == want)
            {
                Say("코스모: 종류가 맞아 이번 사용의 결과 피해를 받지 않습니다.");
                return true;
            }
            return false;
        }

        private static string KindKey(CardType kind)
        {
            switch (kind)
            {
                case CardType.Ally: return "ally";
                case CardType.Event: return "event";
                case CardType.Upgrade: return "upgrade";
                case CardType.Support: return "support";
                case CardType.Resource: return "resource";
                case CardType.Minion: return "minion";
                case CardType.Treachery: return "treachery";
                case CardType.SideScheme: return "sidescheme";
                case CardType.Obligation: return "obligation";
                case CardType.Villain: return "villain";
                case CardType.MainScheme: return "mainscheme";
                case CardType.Attachment: return "attachment";
                case CardType.Environment: return "environment";   // 구간22 재검수 C A7
                case CardType.PlayerSideScheme: return "playersidescheme";   // 구간22 재검수 C A7
                default: return "other";
            }
        }

        // ══════════════════════════════════════════════════════════ 고유 행동 · 셋업

        /// <summary>히어로 면 고유 행동 — 이 팩의 네 영웅은 히어로 면에 '행동'이 없다.</summary>
        public bool Wave3HeroSpecial()
        {
            return false;
        }

        /// <summary>일상 면 고유 행동 — 피터 퀼(카드 교환) · 가모라(덱 맨 위 확인).</summary>
        public bool Wave3AlterEgoSpecial()
        {
            if (AlterDef == null) return false;

            // 피터 퀼 — 능청스러운 말솜씨: 손 1장을 덱 맨 위와 교환 (라운드 1회)
            if (AlterDef.Code == "17001b")
            {
                if (Form != Form.AlterEgo) { Say("능청스러운 말솜씨는 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27). 차감은 교환 확정 뒤(옛 플래그 자리)에서 한다.
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("17001b", "smooth-talker"), Identity, Active)) { Say("능청스러운 말솜씨는 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Hand.Count == 0) { Say("교환할 손패가 없습니다."); return true; }
                if (Deck.Count == 0) { Say("덱이 비어 있습니다."); return true; }
                var p = new ChoicePrompt
                {
                    Title = "능청스러운 말솜씨",
                    Message = "손에서 카드 1장을 골라 덱 맨 위 카드와 교환합니다.",
                    PreviewCode = "17001b",
                    Mode = ChoiceMode.TargetHand,
                    CancelLabel = "취소"
                };
                foreach (Card h in Hand) p.Add(h.Name, h);
                int i = Choose(p);
                if (i < 0) return true;
                Card pick = (Card)p.Options[i].Tag;
                Card top = Deck[0];
                Deck.RemoveAt(0);
                Hand.Remove(pick);
                Deck.Insert(0, pick);
                pick.Zone = Zone.Deck;
                top.Zone = Zone.Hand;
                Hand.Add(top);
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("17001b", "smooth-talker"), Identity, Active);
                HeroAbilityUsed = true;
                Say($"능청스러운 말솜씨: {pick.Name}을(를) 덱 맨 위로, {top.Name}을(를) 손으로.");
                Ui.Refresh();
                return true;
            }

            // 가모라 — 덱 맨 위를 보고 공격/저지 이벤트면 뽑는다 (라운드 1회)
            if (AlterDef.Code == "18001b")
            {
                // v3.15.11 — 속박(18027): 인쇄된 본문이 무효라 이 행동도 쓸 수 없다.
                if (GamoraBaseBlanked) { Say("속박: 가모라의 인쇄된 본문이 무효입니다."); Ui.Sound(SoundKind.Deny); return true; }
                if (Form != Form.AlterEgo) { Say("이 능력은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // v3.15.17 — Limit once per 공용 게이트로 이관(RRG p.26-27).
                if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("18001b", "skilled-tactician"), Identity, Active)) { Say("이 능력은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
                // 웨이브3 재검사 — 덱이 비었으면 버린 더미를 섞어 새 덱을 만든 뒤 맨 위를 본다.
                if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) { Say("덱이 비어 있습니다."); return true; }
                LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("18001b", "skilled-tactician"), Identity, Active);
                HeroAbilityUsed = true;
                Card top = Deck[0];
                Ui.RevealTaken(new List<Card> { top }, "덱 맨 위");
                string traits = top.Def.Traits ?? "";
                if (top.Def.Kind == CardType.Event && (TraitsContain(traits, "Attack") || TraitsContain(traits, "Thwart")))
                {
                    Deck.RemoveAt(0);
                    top.Zone = Zone.Hand;
                    Hand.Add(top);
                    Say($"가모라: 덱 맨 위 '{top.Name}'이(가) 공격/저지 이벤트 → 손에 넣습니다.");
                }
                else
                {
                    Say($"가모라: 덱 맨 위 '{top.Name}'은(는) 공격/저지 이벤트가 아니라 그대로 둡니다.");
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>셋업 — 피터 퀼(엘리먼트 건 찾기) · 플래시 톰슨(무기 업그레이드 찾기).</summary>
        public void Wave3HeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            if (p.AlterDef != null && p.AlterDef.Code == "17001b")
            {
                Card found = null;
                foreach (Card c in p.Deck.ToList())
                {
                    if (c.Def.Code == "17007") { found = c; p.Deck.Remove(c); break; }
                }
                if (found == null)
                {
                    foreach (Card c in p.Discard.ToList())
                    {
                        if (c.Def.Code != "17007") continue;
                        found = c; p.Discard.Remove(c); break;
                    }
                }
                if (found == null) found = NewCard("17007");
                found.Zone = Zone.Hand;
                p.Hand.Add(found);
                Say($"셋업 — 피터 퀼: '엘리먼트 건'을 손에 넣습니다.");
                Shuffle(p.Deck);   // v3.15.18 — 17001b 셋업 탐색(RRG p.39)
            }
            if (p.AlterDef != null && p.AlterDef.Code == "20001b")
            {
                Card found = null;
                int guard = 0;
                while (guard++ < 60 && p.Deck.Count > 0)
                {
                    Card top = p.Deck[0];
                    p.Deck.RemoveAt(0);
                    if (top.Def.Kind == CardType.Upgrade && TraitsContain(top.Def.Traits ?? "", "Weapon"))
                    {
                        found = top;
                        break;
                    }
                    ResetCard(top);
                    top.Zone = Zone.Discard;
                    p.Discard.Add(top);
                    Say($"셋업 — 플래시 톰슨: {top.Name}을(를) 버립니다.");
                }
                if (found != null)
                {
                    found.Zone = Zone.Hand;
                    p.Hand.Add(found);
                    Say($"셋업 — 플래시 톰슨: 무기 업그레이드 '{found.Name}'을(를) 손에 넣습니다.");
                }
            }
        }

        // ══════════════════════════════════════════════════════════ 조우 배분 — 뒷면 조우

        // ══════════════════════════════════════════════════════════ 추가 연결(방어·공격·조우)

        /// <summary>부가 음모 '약자를 솎아내다'(19026) — 각각의 적 공격 +2.</summary>
        public int Wave3EnemyAtkBonus()
        {
            return SideSchemes.Count(s => s.Def.Code == "19026") * 2;
        }

        /// <summary>이 음모에서 위협을 제거할 수 없는가 — 자매의 경쟁(18025)·클린타르의 광란(20024).</summary>
        public bool Wave3BlocksThreatRemoval(Card scheme, ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            if (scheme == null) return false;
            if (scheme.Def != null && scheme.Def.Code == "18025" && !IsGamora && !IsTextBlanked(scheme) && !IsEncounterThreatRemoval(via)) // 구간17 A5 조우 측 제거는 막지 않음 · 구간11 재검수 A 본문 무효면 차단 없음
            {
                Say("자매의 경쟁: 가모라만 이 음모에서 위협을 제거할 수 있습니다.");
                Ui.Sound(SortBad());
                return true;
            }
            if (scheme.Def != null && scheme.Def.Code == "20024" && !IsTextBlanked(scheme) &&
                (Minions.Any(m => HasTrait(m, "Symbiote")) || SideSchemes.Any(s => s.Def.Code == "20024" && HasTrait(Villain, "Symbiote"))))
            {
                Say("클린타르의 광란: 공생체 적이 있는 동안 이 음모에서 위협을 제거할 수 없습니다.");
                Ui.Sound(SortBad());
                return true;
            }
            return false;
        }

        private static SoundKind SortBad() { return SoundKind.Bad; }

        /// <summary>
        /// v3.15.11 — 영웅 4팩 의무 카드의 인쇄된 두 번째 선택지 문구(공용 문구 대신 보여 준다).
        /// 효과 자체는 각 카드 핸들러(`ResolveSecondOption`)가 실행한다.
        /// </summary>
        public static string Wave3ObligationSecondLabel(string code)
        {
            switch (code)
            {
                case "17024": return "엘리먼트 건 1장을 버린다 (없으면 메인 음모에 위협 3)";
                case "18024": return "손에서 이벤트 2장을 버린다";
                case "19025": return "당신은 기절합니다. 이미 기절이면 이 카드는 쇄도를 얻는다";
                case "20023": return "격노한 심비오트 1장을 첫 번째 플레이어와 교전 상태로 놓는다 (놓지 못하면 쇄도)";
                default: return null;
            }
        }

        /// <summary>첫 번째 플레이어(탈락했으면 살아 있는 첫 사람).</summary>
        public PlayerState FirstPlayerOrFirst()
        {
            if (Players.Count == 0) return null;
            int i = Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex));
            if (!Players[i].Defeated) return Players[i];
            return Players.FirstOrDefault(p => !p.Defeated) ?? Players[0];
        }

        /// <summary>영광의 불꽃(17015) — 페이즈 끝에 피해 1을 받을 가디언 캐릭터.</summary>
        public readonly List<Card> Wave3FlameTargets = new List<Card>();
        public int Wave3FlameActiveCount; // 구간17 A4 해결 뒤 들어온 가디언도 포함
        public void Wave3ApplyFlameTo(Card c) { if (Wave3FlameActiveCount<=0 || c==null || Wave3FlameTargets.Contains(c) || !HasTrait(c,"Guardian")) return; for(int i=0;i<Wave3FlameActiveCount;i++) W5FAddPhaseTemp(c,2,2); Wave3FlameTargets.Add(c); Say($"영광의 불꽃: {c.Name}이(가) 이번 단계 저지 +2, 공격 +2"); }

        /// <summary>
        /// 페이즈 끝 — 영광의 불꽃 피해.
        /// v3.15.18 — 대상 판정을 Active 상대(Identity·Play)에서 소유자 상대로 바꿨다.
        ///   전에는 페이즈 끝 시점의 Active 가 아닌 플레이어의 가디언 캐릭터는
        ///   (2인에서 불꽃을 쓴 쪽이 Active 가 아니면) 피해 판정에서 통째로 빠졌다.
        ///   ControllerOf 는 아이덴티티이거나 그 플레이어의 플레이 영역에 있을 때만
        ///   소유자를 돌려주므로, 이미 떠난 동료는 그대로 제외된다. 피해 해결도
        ///   소유자 컨텍스트(As)로 돌려 방지·반응이 소유자 기준으로 판정되게 한다.
        ///   탈락한 플레이어의 아이덴티티는 참조가 남아 있어 ControllerOf 가 잡으므로
        ///   Defeated 가드로 제외한다(탈락자의 캐릭터는 플레이를 떠난 상태다).
        ///   이 변경으로 선 플레이어 토큰을 라운드 종료 효과보다 먼저 옮겨도
        ///   (VillainPhase.EndOfVillainPhase) 불꽃 대상이 바뀌지 않는다.
        /// </summary>
        public void Wave3EndOfPhaseFlame()
        {
            // 구간17 재검수 E3/A4 — 대상이 없어도 활성 카운트를 비워 다음 단계로 새지 않게 한다.
            if (Wave3FlameTargets.Count == 0) { Wave3FlameActiveCount = 0; return; }
            var list = new List<Card>(Wave3FlameTargets);
            Wave3FlameTargets.Clear(); Wave3FlameActiveCount = 0;
            foreach (Card c in list)
            {
                if (GameEnded) return;
                PlayerState owner = ControllerOf(c);
                if (owner == null || owner.Defeated) continue;
                using (As(owner))
                {
                    Say($"영광의 불꽃: {c.Name}에게 피해 1점");
                    DealDamage(c, 1, false, "영광의 불꽃");
                }
            }
        }

        /// <summary>드랙스 '죽기엔 너무 고집스러워'(19011) — 격파되려 할 때 체력 4, 일상 전환.</summary>
        public bool Wave3DraxClingToLife()
        {
            if (Identity == null || HeroDef == null || HeroDef.Code != "19001a") return false;
            if (Form != Form.Hero) return false;   // Hero Interrupt — 히어로 형태에서만
            Card c = Play.FirstOrDefault(x => x.Def.Code == "19011" && !IsTextBlanked(x)); // 구간18 재검수 본문 무효
            if (c == null) return false; // 구간18 A8 피해 없는 격파에서도 격발 (호출부가 격파 시점 보장)
            // 원문은 선택 난입(Hero Interrupt)이다.
            var cp = new ChoicePrompt { Title = "죽기엔 너무 고집스러워", Message = "드랙스가 격파되려 합니다. 체력을 4로 맞추고 일상 형태로 전환할까요?", PreviewCode = "19011", CancelLabel = "넘어간다" };
            cp.Add("사용한다 — 체력 4, 일상 전환");
            cp.Add("넘어간다");
            if (Choose(cp) != 0) return false;
            Identity.Damage = Math.Max(0, Identity.MaxHp - 4);
            Play.Remove(c);
            ResetCard(c);
            c.Zone = Zone.Removed;   // 원문: remove this card from the game (버림이 아님)
            Say("죽기엔 너무 고집스러워: 드랙스의 체력을 4로 맞추고 일상 형태로 전환합니다.");
            FlipFormQuiet();
            return true;
        }

        /// <summary>어둠의 공격 뒤 반응 창 — 카운터 펀치(19014)·진정한 투지(18031)·불굴의 정신(19019).
        /// v3.15.11 — 이 함수는 정의만 있고 호출부가 0곳이었다(C1). `AfterHeroDefended` 의 같은 반응 창에
        ///  합치도록 직접 창을 띄우지 않고 목록을 돌려준다.</summary>
        public List<ReactionOffer> Wave3AfterHeroDefendedOffers(Card attacker, string source)
        {
            var offers = new List<ReactionOffer>();
            if (GameEnded) return offers;

            offers.Add(new ReactionOffer
            {
                Name = "카운터 펀치",
                Label = "방어한 적에게 피해 " + HeroAtk,
                Detail = "카운터 펀치 (손패)",
                Code = "19014",
                Title = "카운터 펀치",
                MessageOf = () => $"방어한 상대에게 피해 {HeroAtk}점을 줄까요?",
                Available = () => !GameEnded && Form == Form.Hero && attacker != null && Enemies.Contains(attacker) &&
                    Hand.Any(c => c.Def.Code == "19014") &&
                    // 구간18 E1 — (attack)이라 경호 하수인과 교전 중이면 빌런을 칠 수 없다.
                    !((attacker == Villain || IsCrewVillain(attacker)) && GuardMinionInPlay),
                Use = () =>
                {
                    Card cp = Hand.FirstOrDefault(c => c.Def.Code == "19014");
                    if (cp == null || attacker == null) return false;
                    int cost = ComputeCost(cp.Def);
                    if (!PayThenDiscard(cp, "카운터 펀치", cost)) return false;
                    // 구간18 E1 — Response (attack)라 기절 상태면 피해 대신 기절만 제거한다.
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        Say("카운터 펀치: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                        Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                        return true;
                    }
                    int dmg = HeroAtk;
                    Say($"카운터 펀치! {attacker.Name}에게 피해 {dmg}점");
                    Ui.Animate(AnimKind.HeroStrike, attacker.Uid, dmg.ToString());
                    Ui.Pause(220);
                    StrikeAndRetaliate(Identity, attacker, dmg, "카운터 펀치", true);
                    return true;
                }
            });

            offers.Add(new ReactionOffer
            {
                Name = "진정한 투지",
                Label = "저지력만큼 위협 제거",
                Detail = "진정한 투지 (손패)",
                Code = "18031",
                Title = "진정한 투지",
                MessageOf = () => $"방어한 뒤입니다. 저지력({HeroThw})만큼 음모에서 위협을 제거할까요?",
                Available = () => !GameEnded && Form == Form.Hero && Hand.Any(c => c.Def.Code == "18031"),
                Use = () =>
                {
                    Card c = Hand.FirstOrDefault(x => x.Def.Code == "18031");
                    if (c == null) return false;
                    int cost = ComputeCost(c.Def);
                    if (!PayThenDiscard(c, "진정한 투지", cost)) return false;
                    // 웨이브3 재검사 — (thwart) 반응이라 혼란이면 취소되고 혼란만 제거된다.
                    if (Identity != null && Identity.Confused)
                    {
                        Identity.Status &= ~Status.Confused;
                        Say("진정한 투지: 혼란 상태라 위협을 제거하지 못하고 혼란만 제거합니다.");
                        Wave3AfterEventPlayed(c);
                        return true;
                    }
                    Card sch = PickSchemeForThreatRemoval(HeroThw, true); // 구간17 E2 (thwart) 순찰 필터
                    if (sch != null)
                    {
                        Say($"진정한 투지: 위협 {HeroThw} 제거");
                        RemoveThreat(sch, HeroThw, "진정한 투지", ThreatRemovalSource.HeroThwart);
                    }
                    Wave3AfterEventPlayed(c);
                    return true;
                }
            });

            offers.Add(new ReactionOffer
            {
                Name = "불굴의 정신",
                Label = "버리고 준비한다",
                Detail = "불굴의 정신 (필드)",
                Code = "19019",
                Title = "불굴의 정신",
                MessageOf = () => $"{source}을(를) 방어했습니다. 불굴의 정신을 버리고 히어로를 준비할까요?",
                Available = () => !GameEnded && Identity.Exhausted && Play.Any(c => c.Def.Code == "19019" && !IsTextBlanked(c)),
                Use = () =>
                {
                    Card ind = Play.FirstOrDefault(c => c.Def.Code == "19019" && !IsTextBlanked(c));
                    if (ind == null) return false;
                    DiscardFromPlay(ind, "불굴의 정신");
                    TryReady(Identity, "카드 효과");   // 구간12 — 11016 등 준비 대체·금지 적용
                    Say("불굴의 정신: 히어로가 준비됩니다.");
                    Ui.Animate(AnimKind.Banner, null, "준비!");
                    return true;
                }
            });

            return offers;
        }

        /// <summary>베놈의 권총(20010) — 기본 능력 하나에 +1 (소진).</summary>
        public int Wave3PistolBoost(int value)
        {
            // 웨이브3 재검사 — 원문은 "Venom's basic powers"라 베놈이 아닌 히어로는 발동하지 않는다.
            if (Form != Form.Hero || !IsVenom) return value;
            Card gun = Play.FirstOrDefault(c => c.Def.Code == "20010" && !c.Exhausted && !IsTextBlanked(c));
            if (gun == null) return value;
            var p = new ChoicePrompt
            {
                Title = "베놈의 권총",
                Message = "베놈의 권총을 소진해 이번 기본 능력에 +1을 얻을까요?",
                PreviewCode = "20010",
                CancelLabel = "넘어간다"
            };
            p.Add("권총을 소진한다 — +1");
            p.Add("넘어간다");
            if (Choose(p) != 0) return value;
            gun.Exhausted = true;
            Say("베놈의 권총: 이번 사용 +1");
            return value + 1;
        }

        /// <summary>사격 연습(17017) — 무기 업그레이드를 가진 동료의 공격 +2 (카드 버림).</summary>
        public int Wave3OfferTargetPractice(Card ally, int atk)
        {
            if (ally == null) return atk;
            // 구간17 재검수 P2 — 사본마다 따로 버려 중첩할 수 있다. 조종자(Play) 것만 개시.
            while (true)
            {
            Card tp = Play.FirstOrDefault(c => c.Def.Code == "17017" && !IsTextBlanked(c)); // 구간17 P2 조종자만 개시
            if (tp == null) return atk;
            // 원작: '[[무기]] 장착 업그레이드를 가진 동료' — 그 동료에게 장착된 무기 업그레이드가 있어야 한다.
            bool weapon = ally.Attachments.Any(a => a.Def != null && a.Def.Kind == CardType.Upgrade && TraitsContain(a.Def.Traits ?? "", "Weapon"));
            if (!weapon) return atk;
            var p = new ChoicePrompt
            {
                Title = "사격 연습",
                Message = $"{ally.Name}의 공격에 공격 +2를 줄까요? (사격 연습 버림)",
                PreviewCode = "17017",
                CancelLabel = "넘어간다"
            };
            p.Add("사격 연습 — 공격 +2");
            p.Add("넘어간다");
            if (Choose(p) != 0) return atk;
            DiscardFromPlay(tp, "사격 연습");
            Say("사격 연습: 공격 +2");
            atk += 2;
            }
        }

        /// <summary>가디언 캐릭터가 공격으로 피해를 받은 뒤 — 털어내기(20028)로 강인함.</summary>
        public void Wave3OfferShedIt(Card target)
        {
            if (GameEnded || target == null) return;
            if (!HasTrait(target, "Guardian")) return;
            // 구간18 재검수 — 원문에 'you' 제한이 없어 전 플레이어 히어로 손패에서 제시.
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(pl => !pl.Defeated && pl.Form == Form.Hero).ToList())
            {
                Card ev = HandLikeCards(owner).FirstOrDefault(c => c.Def.Code == "20028"); // 구간18 A6 손패 이벤트는 본문 무효 대상 아님
                if (ev == null) continue;
                bool paid = false;
                using (As(owner))
                {
                    int cost = ComputeCost(ev.Def);
                    var p = new ChoicePrompt
                    {
                        Title = "털어내기",
                        Message = $"{target.Name}이(가) 공격으로 피해를 받았습니다. 털어내기로 강인함을 줄까요? (비용 {cost})",
                        PreviewCode = "20028",
                        CancelLabel = "넘어간다"
                    };
                    p.Add($"털어내기 — 강인함 (비용 {cost})");
                    p.Add("넘어간다");
                    if (Choose(p) == 0 && PayThenDiscard(ev, "털어내기", cost)) paid = true;
                }
                if (!paid) continue;
                // 웨이브3 재검사 — 그 피해로 격파된 캐릭터에게는 강인함을 줄 수 없다.
                if (!Players.Any(pl => pl.Identity == target) && !AllPlay.Contains(target)) return;
                AddStatus(target, Status.Tough, "강인함");
                Say($"털어내기: {target.Name}이(가) 강인함을 얻습니다.");
                return;
            }
        }

        /// <summary>재집결(19032) — 동료가 적의 공격으로 격파되려 할 때 손으로 되돌린다.</summary>
        public bool Wave3OfferRegroup(Card ally)
        {
            if (GameEnded || ally == null) return false;   // 원문에 히어로 형태 제한 없음
            Card rg = AllPlay.FirstOrDefault(c => c.Def.Code == "19032" && !IsTextBlanked(c)); // 구간18 재검수 본문 무효
            if (rg == null) return false;
            var p = new ChoicePrompt
            {
                Title = "재집결",
                Message = $"{ally.Name}이(가) 공격으로 격파되려 합니다. 버리는 대신 손으로 되돌릴까요?",
                PreviewCode = "19032",
                CancelLabel = "넘어간다"
            };
            p.Add("재집결 — 손으로 되돌린다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return false;
            // 원문은 재집결 자체를 버리지 않는다(라운드 끝에 강제 난입으로 버림).
            // 구간18 P4 — 원문은 소유자의 손으로. 소유자는 동료가 놓인 플레이 영역 기준.
            PlayerState allyOwner = Players.FirstOrDefault(pl => pl.Play.Contains(ally)) ?? ControllerOf(ally) ?? Active;
            if (allyOwner.Play.Contains(ally))
            {
                DiscardAttachmentsOf(ally, "재집결"); // 구간18 재검수 — 장착물은 버려진다(고아로 남기지 않음)
                allyOwner.Play.Remove(ally);
                ResetCard(ally);
                ally.Zone = Zone.Hand;
                allyOwner.Hand.Add(ally);   // 원문: 소유자의 손으로
                Say($"재집결: {ally.Name}을(를) 손으로 되돌립니다.");
                Ui.Refresh();
            }
            return true;
        }

        /// <summary>빌런 페이즈 시작 — 자매의 경쟁(18025)은 가모라에게 뒷면 조우 1장.</summary>
        public void Wave3VillainPhaseStart()
        {
            int copies = SideSchemes.Count(s => s.Def.Code == "18025");
            if (copies == 0) return;
            PlayerState gamora = Players.FirstOrDefault(p => p.HeroDef != null && p.HeroDef.Code == "18001a");
            if (gamora == null || gamora.Defeated) return;
            int saved = ActiveIndex;
            ActiveIndex = gamora.Index;
            // 웨이브3 재검사 — 강제 반응은 복사본마다 각각 격발한다.
            try { for (int i = 0; i < copies && !GameEnded; i++) Wave3GiveFacedownEncounter(gamora, "자매의 경쟁"); }
            finally { ActiveIndex = saved; }
        }

        /// <summary>동료를 플레이한 뒤 — 노웨어(17022): 가디언 동료면 소진하고 그 플레이어가 카드 1장.</summary>
        public void Wave3AfterAllyPlayed(Card ally)
        {
            if (ally == null || GameEnded) return;
            if (!HasTrait(ally, "Guardian")) return;
            // "After a player plays a [[Guardian]] ally" — 노웨어 조종자가 다른 플레이어여도 발동.
            foreach (PlayerState owner in PlayersInPlayerOrder())
            {
                if (owner.Defeated) continue;
                Card nowhere = owner.Play.FirstOrDefault(c => c.Def.Code == "17022" && !c.Exhausted && !IsTextBlanked(c));
                if (nowhere == null) continue;
                var p = new ChoicePrompt
                {
                    Title = "노웨어",
                    Message = $"가디언 동료 {ally.Name}이(가) 플레이됐습니다. 노웨어를 소진해 그 플레이어가 카드 1장을 뽑을까요?",
                    PreviewCode = "17022",
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 카드 1장");
                p.Add("넘어간다");
                if (Choose(p) != 0) continue;
                nowhere.Exhausted = true;
                Say($"노웨어: 가디언 동료 {ally.Name} → {Active.Label}이(가) 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
        }

        /// <summary>빌런 페이즈 조우 단계 — 플레이어 앞에 놓인 뒷면 조우 카드를 먼저 공개한다.
        /// v3.15.14 — RRG 1.8 REVEAL: "During step four of the villain phase, each player
        /// (in player order) reveals and resolves all facedown encounter cards that have been
        /// dealt to them, one card at a time in the order in which they were dealt."
        /// · 선 플레이어부터(LivingPlayersFromFirst) 돌며, 각 플레이어는 자기 뒷면 줄을
        ///   완전히 비울 때까지 한 장씩 공개한다. 공개 중 Surge로 같은 플레이어에게 들어온
        ///   카드는 그 플레이어 차례 안에서 바로 다음에 공개된다(다음 플레이어로 밀리지 않는다).
        /// · 예전의 플레이어별 스냅샷(Clear 후 복사본 순회)은 Surge로 새로 들어온 카드를
        ///   다음 플레이어 뒤로 밀어 버려서 버렸다.
        /// · RevealDealtEncounterCard가 target != Active일 때 As(target)을 처리하므로
        ///   별도 As 래핑은 필요 없다.</summary>
        public void Wave3RevealFacedownEncounters()
        {
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) return;
                // v3.15.14 — 한 플레이어당 50장 상한: Surge가 날 때마다 조우 덱 카드 1장을
                // 소모하므로 정상 덱에서는 끝나지만, 모든 카드가 Surge인 덱이 재순환되면
                // 무한 루프가 될 수 있어 상한을 둔다. 상한에 걸린 나머지는 큐에 남아
                // RevealQueuedFacedownEncounters() 안전망(50회 가드)이 이어서 공개하거나,
                // 다음 빌런 페이즈 시작 시 공개한다.
                // v3.15.16 — When Revealed는 동시 타이밍 3단계(RRG p.5): 각 공개를 공용 큐에
                //   담아 받은 순서대로(FIFO) 해결한다. 한 장씩 담아 해결하므로 공개 중 Surge로
                //   들어온 카드도 같은 플레이어 차례 안에서 바로 다음에 공개된다.
                int shown = 0;
                while (!GameEnded && !p.Defeated && p.FacedownEncounters.Count > 0 && shown < 50)
                {
                    Card c = p.FacedownEncounters[0];
                    p.FacedownEncounters.RemoveAt(0);
                    Card captured = c;
                    PlayerState owner = p;
                    var queue = new TriggerQueue();
                    queue.Enqueue(TriggeredAbility.WhenRevealed("뒷면 조우 카드", "조우 카드 공개",
                        () => { RevealDealtEncounterCard(captured, "뒷면 조우 카드", owner); return true; }));
                    ResolveTriggerQueue(queue);
                    shown++;
                }
            }
        }
    }
}
