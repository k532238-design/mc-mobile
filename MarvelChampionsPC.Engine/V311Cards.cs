using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.11 — 원작 룰북 전수 보완 패치(2/3): 조우 카드 1장 효과 미구현분(18장)과
    ///  악당(Villainous) 부스트 카드의 ★ 효과 해결, 빌런 장착물의 능력.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>이번 공격이 방어되지 않았는가 — 부스트 ★(04145) 판정용.</summary>
        public bool V311UndefendedThisAttack;

        // ══════════════════════════════════════════════════════════════════
        //  빌런 장착물 — 공격 키워드 · 추가 부스트 · 활성화 뒤 정리
        // ══════════════════════════════════════════════════════════════════

        /// <summary>04102 태스크마스터의 검 — 장착된 빌런의 공격은 관통을 얻는다.</summary>
        public bool V311AttachmentPiercing(Card attacker)
        {
            return attacker != null && attacker.Attachments.Any(a => a != null && a.Def != null && a.Def.Code == "04102" && !IsTextBlanked(a));
        }

        /// <summary>04029 크로스파이어의 소총 — 장착된 적의 공격은 원거리를 얻는다.</summary>
        public bool V311AttachmentRanged(Card attacker)
        {
            return attacker != null && attacker.Attachments.Any(a => a != null && a.Def != null && a.Def.Code == "04029" && !IsTextBlanked(a));
        }

        /// <summary>04134 최고 전략가 — 레드 스컬이 활성화할 때 부가 음모 수만큼 부스트 카드를 더 준다.</summary>
        public int V311VillainExtraBoost(Card villain)
        {
            if (villain == null || villain.Def == null || Villain != villain) return 0;
            // 결정 23 — 2장 장착이면 각 복사본이 발동한다(복사본마다 부가 음모 수만큼).
            int copies = villain.Attachments.Count(a => a != null && a.Def != null && a.Def.Code == "04134");
            if (copies == 0) return 0;
            int n = SideSchemes.Count * copies;
            if (n > 0) Say($"최고 전략가 {copies}장: 부가 음모 {SideSchemes.Count}개 × {copies} → 이번 활성화에 부스트 카드 {n}장 추가");
            return n;
        }

        /// <summary>11015 미래 무기 — 공격이 압살을 얻는다.</summary>
        public bool V311VillainAttackOverkill(Card villain)
        {
            return villain != null && villain == Villain &&
                   villain.Attachments.Any(a => a != null && a.Def != null && a.Def.Code == "11015" && !IsTextBlanked(a));
        }

        /// <summary>11015 미래 무기 — 공격이 히어로에게 피해를 주면 기절, 공격이 끝나면 버린다.</summary>
        public void V311AfterVillainAttack(Card villain, bool dealt)
        {
            if (villain == null || villain != Villain) return;
            Card weapon = villain.Attachments.FirstOrDefault(a => a != null && a.Def != null && a.Def.Code == "11015");
            if (weapon != null)
            {
                if (dealt && Identity != null) AddStatus(Identity, Status.Stunned, "기절");
                villain.Attachments.Remove(weapon);
                weapon.Host = null;
                ToEncounterDiscard(weapon);
                Say("미래 무기: 공격이 끝나 버립니다.");
            }
            DiscardMasterStrategist(villain);
        }

        /// <summary>04134 최고 전략가 — 활성화 뒤 버린다(활성화당 1회).</summary>
        public void DiscardMasterStrategist(Card villain)
        {
            if (villain == null || villain != Villain) return;
            // 결정 23 — 발동한 복사본을 각각 순서대로 버린다.
            foreach (Card strategist in villain.Attachments.Where(a => a != null && a.Def != null && a.Def.Code == "04134").ToList())
            {
                villain.Attachments.Remove(strategist);
                strategist.Host = null;
                ToEncounterDiscard(strategist);
                Say("최고 전략가: 활성화가 끝나 버립니다.");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  악당(Villainous) — 부스트 카드의 ★ 효과까지 해결
        // ══════════════════════════════════════════════════════════════════

        /// <summary>하수인의 악당(Villainous) 여부 — 모든 웨이브 공통.</summary>
        public bool V311IsVillainous(Card m)
        {
            return m != null && m.Def != null && (m.Def.Villainous || W5FGrantVillainous(m) || W93GrantVillainous(m) || W94IsReluctantFoe(m) || W112GrantVillainous(m));   // v3.16.14 — 사이오닉 개조·모니카·꺼리는 적 · Wave 11 — 퍼플맨 II/III [[조종]] 악당
        }

        /// <summary>
        /// 악당 하수인 활성화의 부스트 카드 — 아이콘 합산 + ★ 부스트 능력까지.
        /// </summary>
        /// <summary>악당 하수인이 받는 부스트 카드 수(구간5B — 개시 시점에 나눠 둘 장수).</summary>
        public int V311MinionBoostCount(Card minion)
        {
            int count = minion.Def != null && minion.Def.Code == "50143" && !IsTextBlanked(minion) ? 2 : 1;   // v3.16.14 — 송버드 추가 부스트
            count += W112MinionExtraBoost(minion);   // Wave 11 — 마지아 부두목: 당신이 기절이면 부스트 +1장
            return count;
        }

        public int V311DrawMinionBoost(Card minion, bool attack, int baseValue)
        {
            return DrawBoostCards(V311MinionBoostCount(minion), minion.Name + " 활성화(악당)", attack ? BoostKind.Attack : BoostKind.Scheme, baseValue, minion);
        }

        // ══════════════════════════════════════════════════════════════════
        //  조우 카드 1장 효과 — 진입점
        // ══════════════════════════════════════════════════════════════════

        /// <summary>빌런 페이즈 시작 — 16026 맹렬한 화염(각 플레이어에게 간접 피해 2).</summary>
        public void V311VillainPhaseStart()
        {
            if (GameEnded) return;
            if (!SideSchemes.Any(s => s.Def != null && s.Def.Code == "16026")) return;
            Say("맹렬한 화염: 빌런 단계가 시작되어 각 플레이어에게 간접 피해 2점.");
            GmwIndirectDamageEachPlayer(2, "맹렬한 화염");   // 웨이브3 재검사 — 총량 분배가 아니다
        }

        /// <summary>하수인이 공격해 피해를 준 뒤 — 16139 · 22028 · 26029.</summary>
        public void V311AfterMinionAttackDamage(Card minion, bool dealt)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            switch (minion.Def.Code)
            {
                case "16138":   // v3.15.11 해적 사령관 — 손에서 카드 1장을 무작위로 게임에서 제거
                    if (!dealt) return;
                    if (Hand.Count > 0)
                    {
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        Hand.Remove(lost);
                        ResetCard(lost);
                        lost.Zone = Zone.Removed;
                        Say($"해적 사령관: 손에서 '{lost.Name}'을(를) 무작위로 게임에서 제거합니다.");
                    }
                    break;
                case "16139":   // 해적 졸개 — 덱 맨 위를 게임에서 제거
                    if (!dealt) return;
                    if (Deck.Count > 0)
                    {
                        Card top = Deck[0];
                        Deck.RemoveAt(0);
                        ResetCard(top);
                        top.Zone = Zone.Removed;
                        Say($"해적 졸개: 덱 맨 위 '{top.Name}'을(를) 게임에서 제거합니다.");
                    }
                    break;
                case "22028":   // 가모라 — 업그레이드 1장 버리기
                    if (!dealt || IsTextBlanked(minion)) return;
                    V311DiscardOwnUpgrade("가모라");
                    break;
            }
        }

        /// <summary>하수인 활성화가 끝난 뒤 — 16027 퍼낙스 · 15025 루미너스.</summary>
        public void V311AfterMinionActivated(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null || IsTextBlanked(minion)) return;
            switch (minion.Def.Code)
            {
                case "16027":   // 퍼낙스 — 각 플레이어에게 간접 피해 2
                    Say("퍼낙스: 활성화한 뒤 각 플레이어에게 간접 피해 2점.");
                    GmwIndirectDamageEachPlayer(2, "퍼낙스");   // 웨이브3 재검사 — 총량 분배가 아니다
                    break;
                case "15025":   // 루미너스 — 조우 덱 맨 위 버리고 부스트 2 이상이면 조우 1장
                    {
                        // 구간14 확정1 — "2개 이상" 확인도 아이콘 세기라 다음 진화·
                        //   문장·혼돈 통제 보정이 걸린다(FFG #222).
                        Card top;
                        int icons = V192DiscardTopBoost(out top);
                        if (top == null) return;
                        Say($"루미너스: 조우 덱 맨 위 '{top.Name}'을(를) 버립니다. (부스트 {icons})");
                        if (icons >= 2 && !GameEnded)
                        {
                            Say("루미너스: 부스트 아이콘 2개 이상 → 뒷면 조우 카드 1장을 받습니다.");
                            // 웨이브2 재검사 — "deal yourself 1 encounter card"는 뒷면으로 받는
                            // 것이지 즉시 공개가 아니다(빌런 페이즈 공개 단계에서 공개된다).
                            Wave3GiveFacedownEncounter(Active, "루미너스");
                        }
                        break;
                    }
            }
        }

        /// <summary>
        /// 26029 울트론 — 공격할 때 26031 울트론 드론이 있으면 덱 맨 위를 뒷면 드론으로.
        /// 하수인 공격 전에 부른다.
        /// </summary>
        public void V311BeforeMinionAttack(Card minion)
        {
            if (GameEnded || minion == null || minion.Def == null) return;
            if (minion.Def.Code != "26029") return;
            // 구간24 E3 — 같은 이름의 코어 재판 01140(울트론 드론)도 "Ultron Drones is in play"로 센다.
            if (!AllPlay.Any(c => c.Def != null && (c.Def.Code == "26031" || c.Def.Code == "01140"))) return;   // 웨이브4 재검사(26) — 환경은 다른 플레이어 영역에 있을 수 있다
            Say("울트론: 울트론 드론이 있어 덱 맨 위 카드를 뒷면 드론 하수인으로 놓습니다.");
            PutDroneIntoPlay("울트론");
        }

        /// <summary>22028 가모라 — 강제 난입: 플레이에 들어오려 할 때(진입·고유 차단 전) 가모라 동료를 버린다.</summary>
        public void V311OnMinionEnter(Card minion)
        {
            if (minion == null || minion.Def == null) return;
            if (minion.Def.Code != "22028" || IsTextBlanked(minion)) return;
            foreach (PlayerState p in Players)
            {
                var ally = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Kind == CardType.Ally &&
                                                      string.Equals(c.Def.Ko, "가모라", StringComparison.Ordinal));
                if (ally == null) continue;
                // 웨이브4 재검사 — 장착물·플레이를 떠날 때 반응까지 공용 경로로 버린다.
                using (As(p)) DiscardFromPlay(ally, "가모라");
                Say($"가모라 수하: 플레이 영역의 가모라 동료를 버립니다.");
            }
        }

        /// <summary>자신이 조종하는 업그레이드 1장을 골라 버린다.</summary>
        public void V311DiscardOwnUpgrade(string source)
        {
            var ups = HoodControlledCards(CardType.Upgrade).Where(c => !c.Def.Permanent).ToList(); // 구간22 E11 — 장착 업그레이드 포함, 영속 제외
            if (ups.Count == 0) { Say($"{source}: 버릴 업그레이드가 없습니다."); return; }
            Card pick = PickCharacter(source + " — 버릴 업그레이드", ups, true);
            if (pick == null) pick = ups[0];
            DiscardFromPlay(pick, source);
            Say($"{source}: 업그레이드 '{pick.Name}'을(를) 버립니다.");
        }

        /// <summary>자신이 조종하는 서포트 1장을 골라 버린다.</summary>
        public void V311DiscardOwnSupport(string source)
        {
            var sups = Play.Where(c => c.Def != null && !c.Def.Permanent && c.Def.Kind == CardType.Support).ToList(); // 영속 제외
            if (sups.Count == 0) { Say($"{source}: 버릴 서포트가 없습니다."); return; }
            Card pick = PickCharacter(source + " — 버릴 서포트", sups, true);
            if (pick == null) pick = sups[0];
            DiscardFromPlay(pick, source);
            Say($"{source}: 서포트 '{pick.Name}'을(를) 버립니다.");
        }

        /// <summary>방어되지 않은 공격 뒤 — 04145 하이드라 화염 병사.</summary>
        public void V311AfterUndefendedAttack(Card attacker, int amount)
        {
            if (GameEnded || attacker == null || attacker.Def == null) return;
            if (attacker.Def.Code != "04145" || amount <= 0) return;
            Say("하이드라 화염 병사: 방어되지 않은 공격 → 서포트 1장을 버립니다.");
            V311DiscardOwnSupport("하이드라 화염 병사");
        }

        /// <summary>구간13 근사 — 비틀을 격파 뒤 조우 덱에 섞을 하수인(목적지 지점에서 소비).</summary>
        internal readonly HashSet<Card> BeetleShuffleOnDefeat = new HashSet<Card>();

        /// <summary>
        /// 하수인 격파 직전 난입 — 13028 비틀.
        /// 구간13 사용자 결정: 섞어 넣어도 격파로 본다 — 격파 반응은 전부 발동하고
        /// 목적지만 조우 덱으로 바뀐다(11033 시간의 문과 같은 처리). 그래서 여기서
        /// 격파 경로를 끝내지 않고 목적지 플래그만 세운다.
        /// </summary>
        public bool V311MinionDefeatInterrupt(Card minion)
        {
            if (minion == null || minion.Def == null) return false;
            if (minion.Def.Code != "13028" || IsTextBlanked(minion)) return false;
            var phys = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            bool paid = false;
            if (phys.Count > 0)
            {
                var p = new ChoicePrompt
                {
                    Title = "비틀",
                    Message = "격파될 때: 육체 자원 1개를 소모하거나, 비틀을 조우 덱에 섞어 넣습니다.",
                    PreviewCode = "13028",
                    CancelLabel = "섞어 넣는다"
                };
                p.Add("육체 자원 1개를 소모한다");
                if (Choose(p) == 0)
                {
                    var req = new PaymentRequest
                    {
                        Title = "비틀", Message = "육체 자원 1개를 소모합니다.",
                        Card = minion.Def, Cost = 1, RequireMix = "p", CancelLabel = "취소"
                    };
                    req.Options.AddRange(phys);
                    PaymentResult pay = Ui.Pay(req);
                    if (pay != null && !pay.Cancelled && PaymentMeets(req, pay))
                    {
                        ApplyPayment(pay, 1);
                        paid = true;
                        Say("비틀: 육체 자원을 소모해 격파를 확정합니다.");
                    }
                }
            }
            if (paid) return false;
            BeetleShuffleOnDefeat.Add(minion);
            Say("비틀: 격파된 뒤 버리는 대신 조우 덱에 섞어 넣습니다.");
            return false;
        }

        /// <summary>부가 음모 목적지 처리 — 11033 시간의 문은 격파 반응 발동 후 버리는 대신 조우 덱으로.
        /// (CompleteSideScheme의 목적지 지점에서 부른다. 단독 호출 시에도 장착물·목록 정리를 한다.)</summary>
        public bool V311SideSchemeDefeatInterrupt(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return false;
            if (scheme.Def.Code != "11033") return false;
            foreach (Card a in scheme.Attachments.ToList()) { a.Host = null; ToEncounterDiscard(a); }
            scheme.Attachments.Clear();
            SideSchemes.Remove(scheme);
            ResetCard(scheme);
            scheme.Zone = Zone.EncounterDeck;
            EncounterDeck.Add(scheme);
            Shuffle(EncounterDeck);
            Say("시간의 문: 격파되는 대신 조우 덱에 섞어 넣습니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>부스트 카드 ★ — 04145 하이드라 화염 병사(방어되지 않은 공격 중).</summary>
        public bool V311BoostEffect(Card boost, bool attackDealtDamage, bool undefended)
        {
            if (boost == null || boost.Def == null) return false;
            if (boost.Def.Code == "04145" && undefended)
            {
                Say("하이드라 화염 병사 (부스트): 방어되지 않은 공격 → 서포트 1장을 버립니다.");
                V311DiscardOwnSupport("하이드라 화염 병사 (부스트)");
                return true;
            }
            return false;
        }
    }
}
