using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.0 (Wave 4 2/3) — 매드 타이탄의 그림자(`mts`) 박스 엔진.
    ///  · 스펙트럼 에너지 형태(감마·포톤·펄서) · 아담 워록 전투 마법사 · 침착(Steady)
    ///  · 인피니티 건틀렛 스톤 덱 · 시나리오 5종의 카드 밖 규칙(MtsScenarios.cs) · 캠페인(MtsCampaign.cs)
    /// 카드 효과는 `Cards/Handlers/Wave4MtsHandlers.cs` 가 맡는다.
    /// 원작 룰북(mc21)의 SETUP·Special·Victory 규칙을 그대로 옮겼다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 시나리오 판정

        public bool IsMts => Scenario != null && Scenario.Pack == "mts";
        /// <summary>지금 처리 중인 플레이어가 스펙트럼인가.</summary>
        public bool IsSpectrum => Active != null && Active.IsSpectrum;
        public string MtsKey => Scenario != null ? Scenario.Key : "";
        public bool IsMtsCampaign => Scenario != null && Scenario.CampaignKey == "mts";
        public bool IsTowerDefense => IsMts && MtsKey == "tower_defense";
        public bool IsHela => IsMts && MtsKey == "hela";
        public bool IsLokiScenario => IsMts && MtsKey == "loki";
        public bool IsThanos => IsMts && MtsKey == "thanos";
        public bool IsEbonyMaw => IsMts && MtsKey == "ebony_maw";

        /// <summary>플레이 영역(모든 플레이어)에서 코드로 카드를 찾는다.</summary>
        public Card MtsFindInPlay(string code)
        {
            foreach (Card c in AllPlay)
                if (c != null && c.Def != null && c.Def.Code == code) return c;
            return null;
        }

        public int MtsCountInPlay(string code)
        {
            return AllPlay.Count(c => c != null && c.Def != null && c.Def.Code == code);
        }

        /// <summary>첫 번째 플레이어 상태.</summary>
        public PlayerState FirstPlayer =>
            Players.Count > 0 ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))] : Active;

        /// <summary>
        /// 웨이브4 재검사 D — "첫 번째 플레이어가 조종권을 얻습니다"(오딘 21139a/b ·
        /// 코스모 21180b)는 상시 규칙이라 선 플레이어 토큰이 넘어가면 조종권도 함께
        /// 넘어간다(밀라노 16142와 같은 처리). 오딘이 메인 음모에 장착된 포로 상태면
        /// 플레이어 영역에 없어 건드리지 않는다.
        /// </summary>
        public void MtsMoveFirstPlayerAllies()
        {
            if (PlayerCount <= 1) return;
            PlayerState first = FirstPlayer;
            if (first == null || first.Defeated) return;
            foreach (PlayerState p in Players)
            {
                if (p == first) continue;
                foreach (Card c in p.Play.Where(x => x.Def != null &&
                    (x.Def.Code == "21139a" || x.Def.Code == "21139b" || x.Def.Code == "21180b" ||
                    x.Def.Code == "32171b" || x.Def.Code == "32172b")).ToList())   // 웨이브6 검수 D — 메트로 경찰국·매그니토도 선 플레이어가 조종한다
                {
                    p.Play.Remove(c);
                    c.Owner = first;
                    first.Play.Add(c);
                    Say($"{c.Name}의 조종권이 첫 번째 플레이어({first.Label})에게 넘어갑니다.");
                }
            }
        }

        /// <summary>
        /// 구간21 P2 — 오딘(21139a 포로)이 메인 음모에 장착되어 있지 않은 동안은
        /// "오딘에게는 카드를 장착할 수 없다". 메인 음모에 붙은 포로 상태에서는
        /// 이 문장이 없지만 그때는 플레이어 영역에 없어 장착 후보가 되지 않는다.
        /// (21139b 왕은 조우 카드만 장착 불가 — 플레이어 업그레이드는 허용.)
        /// </summary>
        public bool MtsCannotHaveCardsAttached(Card c)
        {
            if (c == null || c.Def == null || IsTextBlanked(c)) return false;
            // 구간30 E3 — 로버트 켈리(32066)는 플레이어 카드를 장착할 수 없다
            // (의원 찾기/보호의 업그레이드 장착 금지 포함). 이 판정은 플레이어 카드
            // 장착 후보 경로에서만 쓰인다.
            if (c.Def.Code == "32066") return true;
            if (c.Def.Code != "21139a") return false;
            return MainScheme == null || !MainScheme.Attachments.Contains(c);
        }

        /// <summary>구간21 재검수 — 오딘에게는 조우 카드를 장착할 수 없다(21139a 포로·21139b 왕).</summary>
        public bool MtsCannotHaveEncounterAttached(Card c)
        {
            if (c == null || c.Def == null || IsTextBlanked(c)) return false;
            if (c.Def.Code == "21139b") return true;
            return MtsCannotHaveCardsAttached(c);
        }

        // ══════════════════════════════════════════════════════ 침착 (Steady)

        /// <summary>
        /// 이 캐릭터가 [[침착]]을 가지는가.
        ///  · 24008 더 후드의 망토(장착) — 장착된 캐릭터
        ///  · 24049/24049a 강적(스탠다드) — 빌런 · 24049b(익스퍼트) — 적 각각
        ///  · 24063 창고 지구 — 플레이 영역의 캐릭터 각각
        /// </summary>
        public bool MtsIsSteady(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Attachments.Any(a => a.Def.Code == "24008" && !IsTextBlanked(a))) return true;
            Card nemesis49 = MtsFindInPlay("24049") ?? MtsFindInPlay("24049a");
            if (nemesis49 != null && !IsTextBlanked(nemesis49))
            {
                if (c == Villain || IsCrewVillain(c)) return true;   // 빌런이 여럿인 시나리오의 각 빌런도 포함
            }
            Card nemesis49b = MtsFindInPlay("24049b"); if (nemesis49b != null && !IsTextBlanked(nemesis49b) && (c == Villain || Minions.Contains(c) || IsCrewVillain(c))) return true;
            Card warehouse = MtsFindInPlay("24063"); if (warehouse != null && !IsTextBlanked(warehouse)) return true;
            return false;
        }

        /// <summary>구간23 근사 A4 — 침착 출처가 사라진 뒤 대기 상태 카드 1장을 상태로 전환한다.</summary>
        public void MtsSyncSteadyAfterLoss()
        {
            var chars = new List<Card>();
            if (Villain != null) chars.Add(Villain);
            chars.AddRange(Minions);
            foreach (PlayerState p in Players) { if (p.Identity != null) chars.Add(p.Identity); chars.AddRange(p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally)); }
            foreach (Card c in chars.Distinct())
            {
                // 구간31 A1 — 후드 계열뿐 아니라 인쇄 침착·맨션 아트리움 등 다른 침착 출처가 남아 있으면 전환하지 않는다.
                if (c == null || MtsIsSteady(c) || W6IsSteady(c)) continue;
                if (c.StunCards >= 1 && !c.Stunned) { c.Status |= Status.Stunned; Say($"{c.Name}: 침착을 잃어 기절 카드 1장으로 기절 상태가 됩니다."); }
                if (c.ConfuseCards >= 1 && !c.Confused) { c.Status |= Status.Confused; Say($"{c.Name}: 침착을 잃어 혼란 카드 1장으로 혼란 상태가 됩니다."); }
            }
        }

        /// <summary>침착 캐릭터에게 상태 카드를 준다 — 같은 종류 2장이어야 기절·혼란.</summary>
        public bool MtsAddSteadyStatus(Card target, Status st, string name)
        {
            if (st == Status.Stunned)
            {
                // 결정8-3(2026-12-24) — 침착 예외는 2장까지다. 이미 기절이면 더 놓이지 않는다.
                if (target.Stunned) { Say($"{target.Name}: 이미 기절 상태 카드가 있어 더 놓이지 않습니다. (침착 최대 2장)"); Ui.Refresh(); return true; }
                if (target.StunCards >= 1)
                {
                    target.StunCards = 2;
                    target.Status |= Status.Stunned;
                    Say($"{target.Name}: 침착 — 기절 카드 2장이 모여 기절 상태가 됩니다.");
                    Ui.Animate(AnimKind.Status, target.Uid, "기절!");
                    Ui.Refresh();
                    return true;
                }
                target.StunCards = 1;
                Say($"{target.Name}: 침착 — 기절 카드 1장. (같은 종류 2장이어야 기절 상태)");
                Ui.Refresh();
                return true;
            }
            if (st == Status.Confused)
            {
                if (target.Confused) { Say($"{target.Name}: 이미 혼란 상태 카드가 있어 더 놓이지 않습니다. (침착 최대 2장)"); Ui.Refresh(); return true; }
                if (target.ConfuseCards >= 1)
                {
                    target.ConfuseCards = 2;
                    target.Status |= Status.Confused;
                    Say($"{target.Name}: 침착 — 혼란 카드 2장이 모여 혼란 상태가 됩니다.");
                    Ui.Animate(AnimKind.Status, target.Uid, "혼란!");
                    Ui.Refresh();
                    return true;
                }
                target.ConfuseCards = 1;
                Say($"{target.Name}: 침착 — 혼란 카드 1장. (같은 종류 2장이어야 혼란 상태)");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════════════ 스펙트럼 — 에너지 형태

        public static bool IsSpectrumForm(string code)
        {
            return code == "21002" || code == "21003" || code == "21004";
        }

        /// <summary>에너지 형태 코드 → 형태 이름.</summary>
        public static string MtsFormName(string code)
        {
            switch (code)
            {
                case "21002": return "감마";
                case "21003": return "포톤";
                case "21004": return "펄서";
                default: return "";
            }
        }

        /// <summary>에너지 형태 코드 → 인쇄 자원(에너지 복제 21006).</summary>
        public static string MtsFormResource(string code)
        {
            switch (code)
            {
                case "21002": return "physical";
                case "21003": return "mental";
                case "21004": return "energy";
                default: return "wild";
            }
        }

        /// <summary>영웅별 셋업(1인·2인 공통).</summary>
        public void MtsHeroSetup(PlayerState p)
        {
            if (p == null || p.HeroDef == null) return;
            if (p.IsSpectrum) MtsSetupSpectrum(p);
        }

        /// <summary>모니카 램보 셋업 — 에너지 형태 업그레이드 3장을 모두 뒷면으로 플레이 영역에 놓는다.</summary>
        public void MtsSetupSpectrum(PlayerState p)
        {
            if (p == null) return;
            using (As(p))
            {
                foreach (string code in new[] { "21002", "21003", "21004" })
                {
                    if (p.Play.Any(c => c.Def.Code == code)) continue;
                    Card f = NewCard(code);
                    f.Zone = Zone.Play;
                    f.FaceDown = true;
                    f.MaxHp = 0;
                    p.Play.Add(f);
                }
                p.SpectrumForm = "";
                Say("셋업: 에너지 형태 3장(감마·포톤·펄서)을 뒷면으로 플레이 영역에 놓습니다.");
                Ui.Refresh();
            }
        }

        /// <summary>제어 상실(21026)이 실제로 붙어 있어 에너지 형태를 바꿀 수 없는가.
        /// 플래그만 남아 있고 카드가 다른 효과로 떠났으면 잠금은 풀린다.</summary>
        public bool MtsSpectrumLockedNow(PlayerState p)
        {
            bool locked = p != null && p.Identity != null &&
                p.Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "21026" && !IsTextBlanked(a));
            if (p != null) p.SpectrumLocked = locked;
            return locked;
        }

        /// <summary>선택 반응을 쓸지 묻는다(넘어간다 = 쓰지 않음).</summary>
        public bool MtsOfferOptional(string title, string code, string message)
        {
            var p = new ChoicePrompt { Title = title, Message = message, PreviewCode = code, CancelLabel = "넘어간다" };
            p.Add("사용한다");
            return Choose(p) == 0;
        }

        /// <summary>스펙트럼의 에너지 형태를 바꾼다 — 대상 형태를 앞면으로, 나머지는 뒷면으로.
        /// 이미 그 형태면 '바꾼' 것이 아니므로 형태 반응·형태 변경 반응이 격발되지 않고 false를 돌려준다.
        /// deferResponses면 동시 해결 효과(감마 폭발의 피해 등)가 끝난 뒤 호출자가
        /// MtsResolveFormChangeResponses를 불러 반응을 해결한다(원작 "and" 동시 해결).</summary>
        public bool MtsChangeForm(string code, string reason = null, bool deferResponses = false)
        {
            PlayerState p = Active;
            if (p == null || p.Identity == null) return false;
            if (!IsSpectrumForm(code)) return false;
            Card want = p.Play.FirstOrDefault(c => c.Def.Code == code);
            if (want == null) return false;
            if (!want.FaceDown && p.SpectrumForm == code) return false;   // 이미 그 형태 — 변경 없음
            if (MtsSpectrumLockedNow(p))
            {
                Say("제어 상실: 에너지 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return false;
            }
            foreach (Card c in p.Play.Where(c => IsSpectrumForm(c.Def.Code)))
                c.FaceDown = c != want;
            p.SpectrumForm = code;
            if (!p.SpectrumFormsSeen.Contains(code)) p.SpectrumFormsSeen.Add(code);
            // 추가 형태 전환은 '턴 1회 변신 한도'에 포함되지 않는다(원작 Additional Forms).
            Say($"에너지 형태 → {MtsFormName(code)}" + (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"));
            Ui.Animate(AnimKind.Transform, null, MtsFormName(code) + "!");
            Ui.Sound(SoundKind.PlayCard);
            RecalcIdentity();
            Ui.Refresh();
            if (!deferResponses) MtsResolveFormChangeResponses(code);
            return true;
        }

        /// <summary>에너지 형태를 바꾼 뒤의 반응 — 형태 업그레이드의 히어로 반응과
        /// 투지(21017)·결전 준비(21022) 같은 '형태를 바꾼 뒤' 반응(추가 형태도 형태 변경이다).</summary>
        public void MtsResolveFormChangeResponses(string code)
        {
            if (GameEnded || code == null) return;
            MtsFormResponse(code);
            if (!GameEnded) MtsOnFormChangedResponses();
        }

        /// <summary>형태 전환 반응(선택) — 감마 피해 1 · 포톤 위협 1 · 펄서 피해 1 치료.</summary>
        private void MtsFormResponse(string code)
        {
            if (GameEnded || !IsSpectrum || Form != Form.Hero) return;
            Card formCard = Play.FirstOrDefault(c => c.Def.Code == code && !c.FaceDown);
            if (formCard == null || IsTextBlanked(formCard)) return;
            switch (code)
            {
                case "21002":
                    if (Enemies.Any() && MtsOfferOptional("감마", "21002", "감마 형태로 변신했습니다. 적 하나에게 피해 1점을 줄까요?"))
                    {
                        Card t = PickEnemy("감마 — 피해 1", true, true, true);
                        if (t != null)
                        {
                            Say($"감마: {t.Name}에게 피해 1점");
                            Ui.Animate(AnimKind.HeroStrike, t.Uid, "1");
                            DealDamage(t, 1, false, "감마", true);
                        }
                    }
                    break;
                case "21003":
                    if (MtsOfferOptional("포톤", "21003", "포톤 형태로 변신했습니다. 음모 하나에서 위협 1을 제거할까요?"))
                    {
                        Card s = PickSchemeForThreatRemoval(1);
                        if (s != null) RemoveThreat(s, 1, "포톤");
                    }
                    break;
                case "21004":
                    if (Identity.Damage > 0 && MtsOfferOptional("펄서", "21004", "펄서 형태로 변신했습니다. 스펙트럼의 피해 1점을 치료할까요?"))
                        Heal(Identity, 1);
                    break;
            }
        }

        /// <summary>형태 전환 선택 창 — '에너지 형태를 바꾼다'는 지금 형태가 아닌 형태로 바꿔야 한다.
        /// 실제로 바꾼 형태 코드를, 바꾸지 않았으면 null을 돌려준다.</summary>
        public string MtsOfferChangeForm(string title, string message, bool deferResponses = false, bool mandatory = false)
        {
            if (Active == null || !Active.IsSpectrum || Form != Form.Hero) return null;
            if (MtsSpectrumLockedNow(Active))
            {
                Say("제어 상실: 에너지 형태를 바꿀 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return null;
            }
            // 구간19 P2 — mandatory(광속 21010)면 취소 없이 반드시 바꿀 형태를 고른다.
            //   바꿀 수 없을 때(제어 상실·후보 없음)만 위/아래에서 null로 빠져 나머지가 해결된다.
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                CancelLabel = mandatory ? null : "넘어간다",
                Cancelable = !mandatory
            };
            foreach (string code in new[] { "21002", "21003", "21004" })
            {
                if (Active.SpectrumForm == code) continue;
                if (!Play.Any(c => c.Def.Code == code)) continue;
                p.Add(MtsFormName(code), code);
            }
            if (p.Options.Count == 0) return null;
            int i = Choose(p);
            if (mandatory && (i < 0 || i >= p.Options.Count)) i = 0;   // 구간19 P2 — 강제 변경은 취소로 건너뛸 수 없다
            if (i < 0 || i >= p.Options.Count) return null;
            string picked = (string)p.Options[i].Tag;
            return MtsChangeForm(picked, title, deferResponses) ? picked : null;
        }

        /// <summary>스펙트럼 히어로 면 '에너지 변환' — 뒷면 형태 하나를 골라 뒤집어 그 형태가 된다.</summary>
        public bool MtsHeroEnergyTransformation()
        {
            if (!IsSpectrum) return false;
            if (MtsSpectrumLockedNow(Active)) return false;
            var facedown = Play.Where(c => IsSpectrumForm(c.Def.Code) && c.FaceDown).ToList();
            if (facedown.Count == 0) return false;
            var p = new ChoicePrompt
            {
                Title = "에너지 변환",
                Message = "뒷면 에너지 형태 하나를 골라 그 형태로 변신합니다.",
                PreviewCode = "21001a",
                Cancelable = false
            };
            foreach (Card c in facedown) p.Add(MtsFormName(c.Def.Code), c.Def.Code);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) i = 0;   // 구간19 재검수 — 강제 반응이라 취소 누수가 와도 첫 형태를 고른다
            return MtsChangeForm((string)p.Options[i].Tag, "에너지 변환");
        }

        /// <summary>모니카 램보 일상 면 '동력 차단' — 모든 에너지 형태를 뒷면으로.</summary>
        public void MtsPowerDown()
        {
            if (!IsSpectrum) return;
            bool any = false;
            foreach (Card c in Play.Where(c => IsSpectrumForm(c.Def.Code)))
            {
                if (!c.FaceDown) any = true;
                c.FaceDown = true;
            }
            Active.SpectrumForm = "";
            if (any)
            {
                Say("동력 차단: 에너지 형태를 모두 뒷면으로 돌립니다.");
                RecalcIdentity();
                Ui.Refresh();
            }
        }

        internal int MtsHeroAtkBonus()
        {
            int v = 0;
            // 스펙트럼 — 앞면 에너지 형태의 +2
            if (Active != null && Active.IsSpectrum)
            {
                Card f = Active.SpectrumFaceUpForm;
                if (Form == Form.Hero && f != null && f.Def.Code == "21002" && !IsTextBlanked(f)) v += 2;
            }
            if (Form != Form.Hero) return v;
            // v3.15.12 — 노른 스톤(21187a·21187b): 영웅 공격 +1 (전에는 주석에만 있고 코드가 없었다).
            if (MtsHasNornStone()) v += 1;
            // 공용 업그레이드(아무 플레이어에게): 격투 훈련
            foreach (Card c in Active.BonusCards)
                if (c.Def.Code == "21045" && !IsTextBlanked(c)) v += 1;
            return v;
        }

        internal int MtsHeroThwBonus()
        {
            int v = 0;
            if (Active != null && Active.IsSpectrum)
            {
                Card f = Active.SpectrumFaceUpForm;
                if (Form == Form.Hero && f != null && f.Def.Code == "21003" && !IsTextBlanked(f)) v += 2;
            }
            if (Form != Form.Hero) return v;
            if (MtsHasNornStone()) v += 1;   // v3.15.12 노른 스톤(21187a·21187b): 영웅 저지 +1
            foreach (Card c in Active.BonusCards)
                if (c.Def.Code == "21051" && !IsTextBlanked(c)) v += 1;   // 히어로의 직감
            return v;
        }

        internal int MtsHeroDefBonus()
        {
            int v = 0;
            if (Active != null && Active.IsSpectrum)
            {
                Card f = Active.SpectrumFaceUpForm;
                if (Form == Form.Hero && f != null && f.Def.Code == "21004" && !IsTextBlanked(f)) v += 2;
            }
            if (Form != Form.Hero) return v;
            if (MtsHasNornStone()) v += 1;   // v3.15.12 노른 스톤(21187a·21187b): 영웅 방어 +1
            foreach (Card c in Active.BonusCards)
                if (c.Def.Code == "21063" && !IsTextBlanked(c)) v += 1;   // 방탄 조끼
            return v;
        }

        internal int MtsAllyAtkBonus(Card ally)
        {
            int v = 0;
            foreach (Card a in ally.Attachments)
                if (a.Def.Code == "21057" && !IsTextBlanked(a)) v += 1;   // 영감
            v += MtsMightyAvengersBonus(ally);
            return v;
        }

        internal int MtsAllyThwBonus(Card ally)
        {
            int v = 0;
            foreach (Card a in ally.Attachments)
                if (a.Def.Code == "21057" && !IsTextBlanked(a)) v += 1;
            v += MtsMightyAvengersBonus(ally);
            return v;
        }

        /// <summary>마이티 어벤져스(21015) — 조종 플레이어의 캐릭터가 모두 [[어벤져]]면 그 동료 +1.
        /// 동료의 조종 플레이어 기준으로 본다(다른 플레이어 동료의 수치를 물을 때도).</summary>
        private int MtsMightyAvengersBonus(Card ally)
        {
            PlayerState ctl = ControllerOf(ally) ?? Active;
            if (ctl == null) return 0;
            if (!ctl.Play.Any(c => c.Def.Code == "21015" && !IsTextBlanked(c))) return 0;
            if (ctl.Identity == null || !HasTrait(ctl.Identity, "Avenger")) return 0;
            foreach (Card a in ctl.Play.Where(c => c.Def.Kind == CardType.Ally))
                if (!HasTrait(a, "Avenger")) return 0;
            return 1;
        }

        public bool MtsAllCharactersAvenger()
        {
            if (Identity != null && !HasTrait(Identity, "Avenger")) return false;
            foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally))
                if (!HasTrait(a, "Avenger")) return false;
            return true;
        }

        internal int MtsAllyLimitBonus()
        {
            // 어벤져스 타워(21020) — '동료가 모두 [[어벤져]]'면 한도 +1 (아이덴티티 특성은 보지 않는다)
            if (!Play.Any(c => c.Def.Code == "21020" && !IsTextBlanked(c))) return 0;
            foreach (Card a in Play.Where(c => c.Def.Kind == CardType.Ally))
                if (!HasTrait(a, "Avenger")) return 0;
            return 1;
        }

        /// <summary>비용 감소 — 캡틴 아메리카(어벤져 캐릭터당 1) · 마티넥스(가디언).</summary>
        internal int MtsCostReduction(CardDef def)
        {
            if (def == null) return 0;
            int d = 0;
            if (def.Code == "21011")
            {
                int n = Play.Count(c => c.Def.Kind == CardType.Ally && HasTrait(c, "Avenger"));
                if (Identity != null && HasTrait(Identity, "Avenger")) n++;
                d += n;
            }
            if (def.Code == "21065" && Identity != null && HasTrait(Identity, "Guardian")) d += 1;
            return d;
        }

        // ══════════════════════════════════════════════════════ 아담 워록

        /// <summary>아담 워록 '전투 마법사' — 손에서 카드 1장을 버리고 그 성향에 따라 효과.</summary>
        public bool MtsBattleMage()
        {
            if (!Active.IsAdamWarlock) return false;
            if (Form != Form.Hero) { Say("전투 마법사는 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            // v3.15.18 — Limit once per 공용 게이트로 이관(RRG p.26-27). BattleMageUsed 쓰기는 골든·테스트 호환용으로만 남긴다.
            if (!LimitUsage.CanUse(Cards.LimitRegistry.ForAbility("21031a", "battle-mage"), Identity, Active)) { Say("전투 마법사는 페이즈당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Hand.Count == 0) { Say("버릴 손패가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
            var p = new ChoicePrompt
            {
                Title = "전투 마법사",
                Message = "손에서 카드 1장을 버립니다. 그 카드의 성향에 따라 효과가 달라집니다.",
                PreviewCode = "21031a",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card h in Hand) p.Add(h.Name, h, FactionKoOf(h));
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return true;
            Card pick = (Card)p.Options[i].Tag;
            if (pick == null || !Hand.Contains(pick)) return true;
            Faction f = pick.Def.Faction;
            DiscardFromHand(pick, "전투 마법사");
            LimitUsage.TryConsume(Cards.LimitRegistry.ForAbility("21031a", "battle-mage"), Identity, Active);
            Active.BattleMageUsed = true;
            Say($"전투 마법사: {pick.Name}을(를) 버립니다. ({FactionKoOf(pick)})");
            switch (f)
            {
                case Faction.Aggression:
                    {
                        Card t = PickEnemy("전투 마법사 — 피해 2", true, true, true);
                        if (t != null)
                        {
                            Ui.Animate(AnimKind.HeroStrike, t.Uid, "2");
                            DealDamage(t, 2, false, "전투 마법사", true);
                        }
                        break;
                    }
                case Faction.Justice:
                    {
                        Card s = PickSchemeForThreatRemoval(2);
                        if (s != null) RemoveThreat(s, 2, "전투 마법사");
                        break;
                    }
                case Faction.Protection:
                    {
                        // "Heal 1 damage from an ally" — '당신의' 제한이 없어 다른 플레이어 동료도 대상이다.
                        Card a = PickAlly("전투 마법사 — 피해 1 치료", false, true, null, true);
                        if (a != null) Heal(a, 1);
                        break;
                    }
                case Faction.Leadership:
                    if (PlayerCount > 1)
                    {
                        var hp = new ChoicePrompt { Title = "전투 마법사 — 대상 히어로", PreviewCode = "21031a" };
                        foreach (PlayerState pl in PlayersInPlayerOrder())
                            if (!pl.Defeated && pl.Form == Form.Hero) hp.Add(pl.IdentityName, pl);
                        int k = Choose(hp);
                        PlayerState tgt = k >= 0 && k < hp.Options.Count ? (PlayerState)hp.Options[k].Tag : Active;
                        using (As(tgt))
                        {
                            Identity.TempAtk += 1; Identity.TempThw += 1; Identity.TempDef += 1;
                            Say($"{tgt.IdentityName}: 이번 라운드 저지 +1, 공격 +1, 방어 +1");
                        }
                    }
                    else
                    {
                        Identity.TempAtk += 1; Identity.TempThw += 1; Identity.TempDef += 1;
                        Say("이번 라운드 저지 +1, 공격 +1, 방어 +1");
                    }
                    break;
                default:
                    Say("공용 카드 — 성향 효과가 없습니다.");
                    break;
            }
            MtsAfterBattleMage();
            Ui.Refresh();
            return true;
        }

        private static string FactionKoOf(Card c)
        {
            return c != null && c.Def != null ? c.Def.FactionName : "";
        }

        /// <summary>아담 워록 일상 면 — 손에서 카드 1장을 버려 자신의 상태 카드를 하나 제거한다.</summary>
        public bool MtsWarlockCleanse()
        {
            if (!Active.IsAdamWarlock) return false;
            if (Form != Form.AlterEgo) { Say("이 능력은 일상 형태에서만 사용할 수 있습니다."); return true; }
            bool any = Identity.Stunned || Identity.Confused || Identity.Tough ||
                       Identity.StunCards > 0 || Identity.ConfuseCards > 0;
            if (!any) { Say("제거할 상태 카드가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
            if (Hand.Count == 0) { Say("버릴 손패가 없습니다."); Ui.Sound(SoundKind.Bad); return true; }
            var p = new ChoicePrompt
            {
                Title = "생명의 화신",
                Message = "손에서 카드 1장을 버려 아담 워록의 상태 카드 1장을 제거합니다.",
                PreviewCode = "21031b",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card h in Hand) p.Add(h.Name, h);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return true;
            Card pick = (Card)p.Options[i].Tag;
            if (pick == null) return true;
            // 제거할 상태 카드 종류는 플레이어가 고른다(강인함을 멋대로 벗기지 않는다).
            var kinds = new List<KeyValuePair<string, string>>();
            if (Identity.Stunned || Identity.StunCards > 0) kinds.Add(new KeyValuePair<string, string>("stun", "기절"));
            if (Identity.Confused || Identity.ConfuseCards > 0) kinds.Add(new KeyValuePair<string, string>("confuse", "혼란"));
            if (Identity.Tough) kinds.Add(new KeyValuePair<string, string>("tough", "강인함"));
            string kind = kinds.Count > 0 ? kinds[0].Key : null;
            if (kinds.Count > 1)
            {
                var sp = new ChoicePrompt { Title = "생명의 화신", Message = "제거할 상태 카드를 고르세요.", PreviewCode = "21031b", CancelLabel = "취소" };
                foreach (var kv in kinds) sp.Add(kv.Value, kv.Key);
                int si = Choose(sp);
                if (si < 0 || si >= sp.Options.Count) return true;
                kind = (string)sp.Options[si].Tag;
            }
            DiscardFromHand(pick, "생명의 화신");
            // 구간15 P10 — 상태 카드 1장 제거: 침착이면 1장 남을 때 상태가 풀리고,
            // 일반 캐릭터는 카드가 남아 있는 한 기절/혼란이 유지된다.
            if (kind == "stun")
            {
                if (Identity.StunCards > 0) Identity.StunCards--;
                if (Identity.StunCards <= 0 || (Identity.StunCards <= 1 && MtsIsSteady(Identity))) Identity.Status &= ~Status.Stunned;
            }
            else if (kind == "confuse")
            {
                if (Identity.ConfuseCards > 0) Identity.ConfuseCards--;
                if (Identity.ConfuseCards <= 0 || (Identity.ConfuseCards <= 1 && MtsIsSteady(Identity))) Identity.Status &= ~Status.Confused;
            }
            else if (kind == "tough") StripTough(Identity);
            Say($"생명의 화신: {pick.Name}을(를) 버리고 상태 카드 1장을 제거합니다.");
            Ui.Refresh();
            return true;
        }

        /// <summary>전투 마법사를 처리한 뒤 — 워록의 망토(준비) · 신비한 감각(드로우).</summary>
        public void MtsAfterBattleMage()
        {
            if (GameEnded) return;
            // 둘 다 선택 반응이다 — 이미 준비 상태면 망토를 멋대로 소진하지 않는다.
            Card cape = Play.FirstOrDefault(c => c.Def.Code == "21035" && !c.Exhausted && !IsTextBlanked(c));
            if (cape != null && Identity.Exhausted &&
                MtsOfferOptional("워록의 망토", "21035", "전투 마법사를 처리했습니다. 워록의 망토를 소진해 아담 워록을 준비시킬까요?"))
            {
                // 확인 필요 1 — 카드 효과 준비라 미스터 피어 비용이 붙는다. 못 내면 망토도 소진하지 않는다.
                if (TryReady(Identity, "워록의 망토"))
                {
                    cape.Exhausted = true;
                    Say("워록의 망토: 아담 워록을 준비시킵니다.");
                }
            }
            foreach (Card sense in Play.Where(c => c.Def.Code == "21037" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded) break;
                if (!MtsOfferOptional("신비한 감각", "21037", "전투 마법사를 처리했습니다. 카드 1장을 뽑을까요?")) continue;
                Say("신비한 감각: 카드 1장을 뽑습니다.");
                DrawToHand(1);
            }
        }

        /// <summary>아담 워록 덱 규칙 — 4성향 같은 수 · 비-아담 워록 카드는 1장까지.</summary>
        public static bool IsAdamWarlockDeck(string heroKey)
        {
            HeroDeckInfo h = CardDatabase.HeroDeck(heroKey);
            return h != null && h.Key == heroKey && h.Hero == "21031a";
        }

        /// <summary>아담 워록 덱 검사 — 문제가 있으면 안내 문구, 없으면 null.</summary>
        public string MtsAdamWarlockDeckProblem(DeckDefinition deck)
        {
            if (deck == null) return null;
            int agg = deck.AspectCount(Faction.Aggression);
            int jus = deck.AspectCount(Faction.Justice);
            int lea = deck.AspectCount(Faction.Leadership);
            int pro = deck.AspectCount(Faction.Protection);
            if (agg == 0 && jus == 0 && lea == 0 && pro == 0) return null;
            if (!(agg == jus && jus == lea && lea == pro))
                return $"아담 워록은 4성향(공격·정의·지휘·보호)을 같은 수만큼 넣어야 합니다. (공격 {agg} · 정의 {jus} · 지휘 {lea} · 보호 {pro})";
            return null;
        }

        // ══════════════════════════════════════════════════════ 인피니티 건틀렛

        /// <summary>인피니티 스톤 덱(원작: 6장 환경 더미, 별도 버린 더미).</summary>
        public readonly List<Card> MtsStoneDeck = new List<Card>();
        public readonly List<Card> MtsStoneDiscard = new List<Card>();
        public Card MtsGauntlet;

        public static bool IsInfinityStone(Card c)
        {
            if (c == null || c.Def == null) return false;
            return c.Def.Kind == CardType.Environment && TraitsContainStatic(c.Def.Traits, "Infinity Stone");
        }

        private static bool TraitsContainStatic(string traits, string want)
        {
            return TraitsContain(traits, want);
        }

        /// <summary>인피니티 건틀렛 셋업 — 빌런에게 장착하고 스톤 6장을 따로 섞어 둔다.</summary>
        public void MtsSetupInfinityGauntlet()
        {
            MtsStoneDeck.Clear();
            MtsStoneDiscard.Clear();
            MtsGauntlet = null;
            if (Villain != null)
            {
                Card g = MtsFindInPlay("21129");
                if (g == null)
                {
                    g = NewCard("21129");
                    g.Zone = Zone.Play;
                    g.Host = Villain;
                    Villain.Attachments.Add(g);
                }
                MtsGauntlet = g;
                Say("인피니티 건틀렛을 빌런에게 장착합니다.");
            }
            for (int i = 0; i < EncounterDeck.Count; i++)
            {
                Card c = EncounterDeck[i];
                if (c.Def.Code == "21129") continue;
                if (IsInfinityStone(c)) MtsStoneDeck.Add(c);
            }
            foreach (Card c in MtsStoneDeck.ToList()) EncounterDeck.Remove(c);
            if (MtsStoneDeck.Count == 0)
            {
                foreach (string code in new[] { "21130", "21131", "21132", "21133", "21134", "21135" })
                {
                    if (!CardDatabase.All.ContainsKey(code)) continue;
                    Card c = NewCard(code);
                    MtsStoneDeck.Add(c);
                }
            }
            foreach (Card c in MtsStoneDeck) { c.Zone = Zone.SetAside; }
            Shuffle(MtsStoneDeck);
            Say($"인피니티 스톤 덱을 만듭니다. ({MtsStoneDeck.Count}장)");
        }

        /// <summary>스톤 덱 맨 위를 플레이 영역에 놓는다(없으면 버린 더미를 섞는다).</summary>
        public Card MtsDrawStone(string reason = null)
        {
            if (MtsStoneDeck.Count == 0)
            {
                if (MtsStoneDiscard.Count == 0) { Say("인피니티 스톤 덱이 비어 있습니다."); return null; }
                foreach (Card c in MtsStoneDiscard) { ResetCard(c); c.Zone = Zone.SetAside; MtsStoneDeck.Add(c); }
                MtsStoneDiscard.Clear();
                Shuffle(MtsStoneDeck);
                Say("인피니티 스톤 덱이 비어 버린 스톤을 섞어 다시 만듭니다.");
            }
            Card stone = MtsStoneDeck[0];
            MtsStoneDeck.RemoveAt(0);
            stone.Zone = Zone.Play;
            stone.Damage = 0;
            stone.Threat = 0;
            stone.FaceDown = false;
            Play.Add(stone);
            Say($"인피니티 스톤: '{stone.Name}'을(를) 플레이 영역에 놓습니다." + (string.IsNullOrEmpty(reason) ? "" : $" ({reason})"));
            Ui.Animate(AnimKind.Banner, null, stone.Name + "!");
            Ui.Refresh();
            MtsAfterStoneDeckEmpty();
            return stone;
        }

        /// <summary>스톤을 스톤 덱 버린 더미로 보낸다.</summary>
        public void MtsDiscardStone(Card stone)
        {
            if (stone == null) return;
            Play.Remove(stone);
            foreach (PlayerState p in Players) p.Play.Remove(stone);
            ResetCard(stone);
            stone.Zone = Zone.SetAside;
            MtsStoneDiscard.Add(stone);
            Say($"'{stone.Name}'을(를) 인피니티 스톤 덱의 버린 더미에 놓습니다.");
            Ui.Refresh();
        }

        /// <summary>타노스 — 스톤 덱이 바닥나면 뒷면 부스트 카드 1장.</summary>
        public void MtsAfterStoneDeckEmpty()
        {
            if (!IsThanos || Villain == null) return;
            if (MtsStoneDeck.Count > 0) return;
            // v3.15.12 — 버리지 않고 빌런 위에 뒷면 부스트로 쌓는다(다음 활성화에 실제로 쓰인다).
            Say("타노스: 인피니티 스톤 덱이 바닥나 뒷면 부스트 카드 1장을 줍니다.");
            MtsGiveFacedownBoost("타노스 (스톤 덱 바닥)");
        }

        /// <summary>인피니티 건틀렛 — 빌런이 활성화한 뒤 각 스톤의 특수 능력을 처리한다.</summary>
        public void MtsResolveGauntlet()
        {
            if (MtsGauntlet == null || Villain == null) return;
            if (!Villain.Attachments.Contains(MtsGauntlet)) return;
            if (IsTextBlanked(MtsGauntlet)) return;   // 구간21 근사 A4 — 본문 무효면 강제 반응 없음
            var stones = AllPlay.Where(c => IsInfinityStone(c)).ToList();
            if (stones.Count == 0)
            {
                Say("인피니티 건틀렛: 플레이 영역에 스톤이 없어 스톤 덱 맨 위를 놓습니다.");
                MtsDrawStone("인피니티 건틀렛");
                return;
            }
            // 웨이브4 재검사 C — 스톤이 여럿이면 해결 순서는 활성화 대상 플레이어가 정한다
            //   (전에는 플레이 영역 순서대로 자동 해결했다).
            while (stones.Count > 0 && !GameEnded)
            {
                Card stone = stones[0];
                if (stones.Count > 1)
                {
                    var p = new ChoicePrompt
                    {
                        Title = "인피니티 건틀렛",
                        Message = "다음에 해결할 [[인피니티 스톤]]의 특수 능력을 고르세요.",
                        PreviewCode = "21129",
                        Cancelable = false
                    };
                    foreach (Card s in stones) p.Add(s.Name + " 특수 능력 해결", s);
                    int i = Choose(p);
                    if (i >= 0 && i < p.Options.Count) stone = (Card)p.Options[i].Tag;
                }
                stones.Remove(stone);
                MtsResolveStoneSpecial(stone);
            }
        }

        /// <summary>스톤별 '특수' 능력.</summary>
        public void MtsResolveStoneSpecial(Card stone)
        {
            if (stone == null) return;
            string n = stone.Def.Ko;
            switch (stone.Def.Code)
            {
                case "21130":   // 마인드 스톤 — 혼란. 이미 혼란이라면 손에서 무작위 1장 버리기.
                    if (Identity.Confused)
                    {
                        if (Hand.Count > 0)
                        {
                            Card lost = Hand[Rng.Next(Hand.Count)];
                            DiscardFromHand(lost, "마인드 스톤");
                            Say($"마인드 스톤: 이미 혼란 상태 → 손에서 {lost.Name}을(를) 무작위로 버립니다.");
                        }
                    }
                    else AddStatus(Identity, Status.Confused, "혼란");
                    break;
                case "21131":   // 파워 스톤 — 기절. 이미 기절이라면 피해 3.
                    if (Identity.Stunned) { Say("파워 스톤: 이미 기절 상태 → 피해 3점"); DealDamage(Identity, 3, false, "파워 스톤"); }
                    else AddStatus(Identity, Status.Stunned, "기절");
                    break;
                case "21132":   // 리얼리티 스톤 — 동료·업그레이드·서포트 1장 버리기
                    {
                        // 웨이브4 재검사 C — 영속 카드는 버릴 수 없어 후보에서 뺀다.
                        var own = HoodControlledCards(CardType.Ally, CardType.Upgrade, CardType.Support)
                            .Where(c => !c.Def.Permanent).ToList();   // 구간21 재검수 — 장착 업그레이드 포함
                        if (own.Count > 0)
                        {
                            var p = new ChoicePrompt { Title = "리얼리티 스톤", PreviewCode = "21132", Cancelable = false };
                            foreach (Card c in own) p.Add(c.Name + " 버리기", c);
                            int i = Choose(p);
                            Card drop = i >= 0 && i < p.Options.Count ? (Card)p.Options[i].Tag : own[0];
                            Say($"리얼리티 스톤: {drop.Name}을(를) 버립니다.");
                            DiscardFromPlay(drop, "리얼리티 스톤");
                        }
                        break;
                    }
                case "21133":   // 소울 스톤 — 빌런 피해 3 치료 + 뒷면 부스트 1
                    if (Villain != null)
                    {
                        Heal(Villain, 3);
                        MtsGiveFacedownBoost("소울 스톤");
                    }
                    break;
                case "21134":   // 스페이스 스톤 — 조우 덱에서 하수인이 나올 때까지 버리고 그 하수인과 교전
                    {
                        // 구간21 재검수 — 조우 덱 버리기 판정: 지금 덱에서만 찾고,
                        //   시작 시 비면 재섞기·가속만, 도중 비면 멈추고 재섞기·가속.
                        Card m = MtsDigEncounter(c => c.Def != null && c.Def.Kind == CardType.Minion, "스페이스 스톤");
                        if (m != null) { Say("스페이스 스톤: 그 하수인과 교전합니다."); PutMinion(m, false); }   // v3.15.8 — put that minion into play
                        break;
                    }
                case "21135":   // 타임 스톤 — 덱 맨 위 4장 버리고 종류당 위협 1
                    {
                        var gone = DiscardTopCards(4, "타임 스톤");
                        int kinds = gone.Select(c => (int)c.Def.Kind).Distinct().Count();
                        if (kinds > 0) PlaceThreat(MainScheme, kinds, "타임 스톤");
                        break;
                    }
            }
            MtsDiscardStone(stone);
        }

        // ══════════════════════════════════════════════════════ 보조

        /// <summary>조우 덱(없으면 버린 더미·따로 놓은 영역)에서 코드로 카드를 꺼낸다.</summary>
        public Card MtsTakeFromEncounter(string code)
        {
            Card c = EncounterDeck.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDeck.Remove(c); return c; }
            c = EncounterDiscard.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { EncounterDiscard.Remove(c); return c; }
            c = SetAside.FirstOrDefault(x => x.Def.Code == code);
            if (c != null) { SetAside.Remove(c); return c; }
            return null;
        }

        /// <summary>따로 놓은 카드 더미에서 코드로 꺼낸다.</summary>
        public Card MtsTakeSetAside(string code)
        {
            Card c = SetAside.FirstOrDefault(x => x.Def.Code == code);
            if (c == null) return null;
            SetAside.Remove(c);
            return c;
        }

        /// <summary>조우 덱 맨 위에서 조건에 맞는 카드가 나올 때까지 버리고 그 카드를 돌려준다.</summary>
        public Card MtsDigEncounter(Func<Card, bool> match, string reason, int limit = 120)
        {
            // 웨이브4 재검사 — "덱에서 ~가 나올 때까지 버린다"는 지금 덱 범위에서만 뒤진다.
            //   TopEncounter()는 덱이 비면 버린 더미를 재섞어 계속 뒤지므로, 방금 버린 카드까지
            //   다시 뒤지는 일이 생긴다. 덱이 비어 시작하면 먼저 재섞고(덱 소진 규칙),
            //   못 찾고 덱이 비면 재섞기+가속 토큰으로 마무리한다.
            if (EncounterDeck.Count == 0) { ResetEncounterDeckIfEmpty(); return null; }   // 구간21 재검수 — 시작 시 비면 재섞기·가속만 하고 종료
            for (int i = 0; i < limit && !GameEnded && EncounterDeck.Count > 0; i++)
            {
                Card c = EncounterDeck[0];
                EncounterDeck.RemoveAt(0);
                Say($"{reason}: {c.Name}");
                if (match(c))
                {
                    if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
                    return c;
                }
                ToEncounterDiscard(c);
            }
            if (EncounterDeck.Count == 0) ResetEncounterDeckIfEmpty();
            return null;
        }

        /// <summary>조우 카드 1장을 뒤집어 놓는다(각 플레이어에게 뒷면 조우 카드).</summary>
        public void MtsGiveFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || p.Defeated) return;
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            p.FacedownEncounters.Add(c);
            Say($"{p.Label}: 뒷면 조우 카드 1장 ({reason})");
        }

        /// <summary>플레이어의 업그레이드를 각각 소진시킨다(진정 21078).</summary>
        public void MtsExhaustUpgrades(string reason)
        {
            // 웨이브4 재검사 — 원문은 "Exhaust each upgrade you control"이라 서포트는 소진하지 않는다.
            foreach (Card c in Play.Where(x => x.Def.Kind == CardType.Upgrade))
                c.Exhausted = true;
            Say($"{reason}: 업그레이드를 각각 소진시킵니다.");
            Ui.Refresh();
        }

        /// <summary>플레이어가 조종하는 캐릭터(히어로+동료) 각각에게 피해.</summary>
        public void MtsDamageEachFriendlyCharacter(int amount, string source)
        {
            foreach (Card c in Play.Where(x => x.Def.Kind == CardType.Ally).ToList())
            {
                if (GameEnded) break;
                DealDamage(c, amount, false, source);
            }
            if (!GameEnded) DealDamage(Identity, amount, false, source);
        }

        /// <summary>[[주문]] 환경 카드(이름에 주문 카운터가 있는 환경) 목록.</summary>
        public List<Card> MtsSpellEnvironments(PlayerState p)
        {
            if (p == null) return new List<Card>();
            return p.Play.Where(c => c.Def.Kind == CardType.Environment &&
                                     TraitsContain(c.Def.Traits, "Spell")).ToList();
        }

        /// <summary>주문 카운터 1개 제거 — 0이 되면 카드를 버리고 그 효과를 처리한다.</summary>
        public void MtsRemoveInvocationCounter(Card env, string reason)
        {
            if (env == null) return;
            env.Counters = Math.Max(0, env.Counters - 1);
            Say($"{reason}: '{env.Name}'의 주문 카운터 -1 → {env.Counters}");
            Ui.Animate(AnimKind.Flash, env.Uid, null);
            if (env.Counters <= 0) MtsExpireSpell(env);
        }

        /// <summary>주문 환경의 마지막 카운터가 제거된 뒤 — 카드를 버리고 효과.</summary>
        public void MtsExpireSpell(Card env)
        {
            if (env == null) return;
            // 웨이브4 재검사 — 주문 효과는 그 주문이 놓인 플레이어를 기준으로 해결한다.
            //   에보니 모 강제 난입처럼 다른 플레이어 문맥에서 만료될 수 있어 소유자로 맞춘다.
            // 구간20 재검수 A7 — 본문이 무효면 강제 반응이 발동하지 않아 버리지도, 효과도 없다.
            if (IsTextBlanked(env)) return;
            PlayerState spellOwner = Players.FirstOrDefault(p => p != null && p.Play.Contains(env));
            if (spellOwner != null && spellOwner != Active)
            {
                using (As(spellOwner)) MtsExpireSpell(env);
                return;
            }
            string name = env.Def.Ko;
            Play.Remove(env);
            foreach (PlayerState p2 in Players) p2.Play.Remove(env);
            ResetCard(env);
            env.Zone = Zone.EncounterDiscard;
            EncounterDiscard.Add(env);
            Say($"마지막 주문 카운터가 제거되어 '{name}'을(를) 버립니다.");
            switch (env.Def.Code)
            {
                case "21076":   // 화염구 — 피해 4
                    Say("화염구: 당신의 아이덴티티에게 피해 4점");
                    DealDamage(Identity, 4, false, "화염구", true);
                    break;
                case "21077":   // 조종 — 손에서 무작위 1장 + 혼란
                    if (Hand.Count > 0)
                    {
                        Card lost = Hand[Rng.Next(Hand.Count)];
                        DiscardFromHand(lost, "조종");
                        Say($"조종: 손에서 {lost.Name}을(를) 무작위로 버립니다.");
                    }
                    AddStatus(Identity, Status.Confused, "혼란");
                    break;
                case "21078":   // 진정 — 업그레이드 소진 + 기절
                    MtsExhaustUpgrades("진정");
                    AddStatus(Identity, Status.Stunned, "기절");
                    break;
                case "21079":   // 파편 폭풍 — 캐릭터 각각 피해 2
                    Say("파편 폭풍: 당신이 조종하는 캐릭터 각각에게 피해 2점");
                    MtsDamageEachFriendlyCharacter(2, "파편 폭풍");
                    break;
            }
            Ui.Refresh();
        }

        /// <summary>주문 환경을 플레이 영역에 놓는다 — 주문 카운터는 인쇄값(데이터).</summary>
        public Card MtsPutSpell(Card c, string reason)
        {
            if (c == null) return null;
            c.Zone = Zone.Play;
            InitEntryCounters(c);
            if (c.Counters <= 0)
            {
                switch (c.Def.Code)
                {
                    case "21076": c.Counters = 4; break;
                    case "21077": c.Counters = 2; break;
                    default: c.Counters = 3; break;
                }
            }
            Play.Add(c);
            Say($"{reason}: [[주문]] 환경 '{c.Name}'이(가) 플레이 영역에 놓입니다. (주문 카운터 {c.Counters})");
            Ui.Animate(AnimKind.Banner, null, c.Name + "!");
            Ui.Refresh();
            return c;
        }

        /// <summary>특정 플레이어의 플레이 영역에 주문 환경을 놓는다.</summary>
        public Card MtsPutSpellFor(PlayerState p, Card c, string reason)
        {
            if (p == null || c == null) return null;
            using (As(p)) return MtsPutSpell(c, reason);
        }

        /// <summary>'조우 덱 맨 위에서 주문 카드가 나올 때까지 버리고 그 카드를 플레이 영역에' — 각 플레이어.</summary>
        public void MtsDealSpellsToPlayers(string reason)
        {
            // 웨이브4 재검사 — "각 플레이어" 동시 해결은 선 플레이어 순서로.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (p.Defeated || GameEnded) continue;
                using (As(p))
                {
                    Card c = MtsDigEncounter(x => x.Def.Kind == CardType.Environment && TraitsContain(x.Def.Traits, "Spell"),
                        reason + " — 주문 카드 찾기");
                    if (c != null) MtsPutSpell(c, reason);
                    else Say($"{p.Label}: 조우 덱에 [[주문]] 카드가 없습니다.");
                }
            }
        }

        /// <summary>승리 X 값을 판정한다(이 박스 카드).</summary>
        public static int MtsVictoryValue(string code)
        {
            switch (code)
            {
                case "21140": return 2;   // 그니파헬리르
                case "21141": return 4;   // 나스트론드 전당
                case "21142": return 3;   // 갈레르브루
                case "21143": return 2;   // 가름
                case "21144": return 3;   // 스커지
                case "21145": return 4;   // 니드호그
                case "21116": return 1;   // 생크추어리
                case "21160": case "21161": case "21162": case "21163": case "21164": return 1;  // 로키 5종
                case "21180b": return 0;
                case "21182b": return 2;   // 블랙 스완
                case "21181": return 2;    // 보안 침해
                case "21184b": return 2;   // 방어 프로토콜
                case "21186b": return 1;   // 오딘의 갑옷 탈환
                default: return GmwVictoryValue(code);
            }
        }

        /// <summary>격파된 카드를 승리 영역에 넣는다.</summary>
        public bool MtsTryScoreVictory(Card c)
        {
            if (c == null || IsTextBlanked(c)) return false;   // 구간21 재검수 — 본문 무효면 승리 키워드 없음
            int v = MtsVictoryValue(c.Def.Code);
            if (v <= 0) return false;
            if (VictoryDisplay.Contains(c)) return true;   // 봇 검수(2026-12-15) — 승리 영역 중복 추가 금지
            SideSchemes.Remove(c);
            Minions.Remove(c);
            EncounterDiscard.Remove(c);
            foreach (PlayerState p in Players) p.Play.Remove(c);
            ResetCard(c);
            c.Zone = Zone.Victory;
            VictoryDisplay.Add(c);
            Say($"'{c.Name}'을(를) 승리 영역에 넣습니다. (승리 {v})");
            Ui.Animate(AnimKind.Banner, null, "승리 " + v);
            MtsAfterVictoryDisplayChanged(c);
            return true;
        }

        /// <summary>승리 영역이 바뀐 뒤 — 헬라·로키 승리 조건을 다시 본다.</summary>
        public void MtsAfterVictoryDisplayChanged(Card added)
        {
            if (GameEnded) return;
            // v3.15.12 — C28: 승리 영역이 바뀌면 헬라의 최대 체력도 다시 계산한다.
            if (IsHela) MtsRefreshHelaHp();
            if (IsLokiScenario && added != null && added.Def.Kind == CardType.Villain)
                MtsCheckLokiVictory();
        }

        // ══════════════════════════════════════════════════════ 속성 표시 보조
        /// <summary>카드의 상태 표시 문구(침착 1장 대기 포함).</summary>
        public static string MtsStatusText(Card c)
        {
            if (c == null) return "";
            var parts = new List<string>();
            if (c.Stunned) parts.Add("기절");
            else if (c.StunCards > 0) parts.Add("기절 1/2");
            if (c.Confused) parts.Add("혼란");
            else if (c.ConfuseCards > 0) parts.Add("혼란 1/2");
            if (c.Tough) parts.Add("강인함");
            return string.Join(" · ", parts);
        }

        // ══════════════════════════════════════════════════════ 보유 효과 · 공용 도우미

        /// <summary>펄서 실드로 얻은 보복 1(이번 페이즈).</summary>
        public bool MtsPulsarRetaliate;

        /// <summary>위기 아이콘을 무시하는 위협 제거(포톤 스피드).</summary>
        public bool MtsIgnoreCrisis;

        /// <summary>이번 한 번의 공격만 원거리(보복 무시) — 마벨 보이.</summary>
        public bool MtsAttackRangedOnce;

        /// <summary>동료가 이 히어로와 같은 [[특성]]을 가졌는가(집단 공격 21016).</summary>
        public bool MtsSharesTraitWithHero(Card ally)
        {
            if (ally == null || Identity == null) return false;
            foreach (string t in TraitList(ally.Def.Traits))
                if (HasTrait(Identity, t)) return true;
            foreach (string t in ally.GrantedTraits)
                if (HasTrait(Identity, t)) return true;
            return false;
        }

        /// <summary>부가 음모를 다른 면으로 뒤집는다(격파 대신 뒤집는 캠페인 음모).</summary>
        public Card MtsFlipSideScheme(Card old, string newCode, string reason)
        {
            if (old == null) return null;
            Card nu = NewCard(newCode);
            nu.Zone = Zone.Play;
            int idx = SideSchemes.IndexOf(old);
            if (idx >= 0) SideSchemes[idx] = nu; else SideSchemes.Add(nu);
            old.Zone = Zone.SetAside;
            Say($"{reason}: '{old.Name}'을(를) 뒤집어 '{nu.Name}'이(가) 됩니다.");
            Utils_InitThreat(nu);
            Ui.Refresh();
            return nu;
        }

        private void Utils_InitThreat(Card scheme)
        {
            if (scheme == null) return;
            // v3.15.9 — 시작 위협 + Hinder X×인원(전에는 Hinder 값으로 덮어썼고, 표에 없는 팩은 빠졌다).
            // v3.15.12 — C16: 인당 기본 위협(N[per_hero])을 곱한다.
            scheme.Threat = Math.Max(0, MtsSideSchemeStartThreat(scheme));
        }

        /// <summary>부가 음모의 '방해 X[per_hero]' 인쇄값.</summary>
        public static int MtsHinderPerHero(string code)
        {
            switch (code)
            {
                case "21110": return 1;   // 공격받는 도시
                case "21184b": return 2;  // 방어 프로토콜
                case "21186b": return 2;  // 오딘의 갑옷 탈환
                case "21167": return 1;   // 아스가르드의 전쟁
                case "21166": return 1;
                case "21168": return 1;
                case "21169": return 1;
                case "21140": return 1;
                case "21141": return 1;
                case "21142": return 1;
                case "21155": return 0;
                case "21159": return 0;
                case "21084": return 0;
                case "21180a": return 1;
                case "21181": return 2;
                case "21182a": return 1;
                case "21184a": return 1;
                case "21186a": return 0;
                case "21116": return 1;
                default: return -1;
            }
        }

        /// <summary>이 음모에서 위협을 제거할 수 없는 특수 조건인가.</summary>
        public bool MtsBlocksThreatRemoval(Card scheme)
        {
            // 진리의 보편 교회(21068)는 네메시스라 MTS 시나리오 밖에서도 나온다 — 팩으로 막지 않는다.
            if (scheme == null || scheme.Def == null) return false;
            string code = scheme.Def.Code;
            // 블랙 오더 — [[블랙 오더]] 하수인이 있는 동안
            if (code == "21087" && !IsTextBlanked(scheme) && Minions.Any(m => HasTrait(m, "Black Order"))) return true;
            // 헬라 — 가름·스커지·니드호그가 연결된 음모
            if (!IsTextBlanked(scheme))
            {
                if (code == "21140" && Minions.Any(m => m.Def.Code == "21143" && !IsTextBlanked(m))) return true;
                if (code == "21142" && Minions.Any(m => m.Def.Code == "21144" && !IsTextBlanked(m))) return true;
                if (code == "21141" && Minions.Any(m => m.Def.Code == "21145" && !IsTextBlanked(m))) return true;
                // 캠페인 — 노른 스톤 찾기: 헬라가 부상 특성이 아닐 때
                if (code == "21186a" && !MtsHelaWounded) return true;
                // 캠페인 — 오딘의 갑옷 탈환: 첫 번째 플레이어가 오딘을 조종하지 않을 때
                if (code == "21186b" && (MtsOdin == null || !FirstPlayer.Play.Contains(MtsOdin))) return true;
            }
            // 진리의 보편 교회 — 광신도
            if (code == "21068" && !IsTextBlanked(scheme) && Minions.Any(m => m.Def.Code == "21069")) return true;
            return false;
        }

        /// <summary>준비될 수 없는 카드(속박 · 얼어붙음 · 유혹 · 언데드 등).</summary>
        public bool MtsCannotReady(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Attachments.Any(a => a.Def.Code == "21083" && !IsTextBlanked(a))) return true;
            if (c.Attachments.Any(a => a.Def.Code == "21158" && !IsTextBlanked(a))) return true;
            // v3.15.12 — 21159 부자연스러운 폭풍은 '플레이어 카드 효과로만' 준비를 막는다(MtsBlocksPlayerReady).
            return false;
        }

        /// <summary>구간20 근사 A4 — 직접 공격(21105): 대신 맞은 동료가 격파돼도 타워 피해 3.</summary>
        public void TdDirectAssaultAllyDefeated(Card attacker, Card ally)
        {
            if (!IsTowerDefense || attacker == null || ally == null) return;
            if (Players.Any(pl => pl != null && pl.Play.Contains(ally))) return;
            int n = attacker.Attachments.Count(a => a.Def.Code == "21105" && !IsTextBlanked(a));
            if (n <= 0) return;
            Say($"직접 공격: 동료가 격파되어 어벤져스 타워에 피해 {3 * n}점");
            TdDamageTower(3 * n, "직접 공격");
        }

        /// <summary>카드 정의의 한국어 이름(없으면 코드).</summary>
        public string CardDefName(string code)
        {
            return CardDatabase.All.TryGetValue(code, out CardDef d) ? d.Ko : code;
        }

        /// <summary>하수인이 공격해 피해를 준 뒤 — 슈퍼자이언트 · 라우페이.</summary>
        public void MtsAfterMinionActivated(Card minion)
        {
            if (minion == null || GameEnded) return;
            if (minion.Def.Code == "21027" && !IsTextBlanked(minion))   // 방사능 인간
            {
                Say("방사능 인간: 당신이 조종하는 캐릭터 각각에게 피해 1점");
                MtsDamageEachFriendlyCharacter(1, "방사능 인간");
            }
            if (minion.Def.Code == "21067" && !IsTextBlanked(minion))   // 매구스 (구간20 E5 본문 무효)
            {
                Say("매구스: 덱 맨 위 5장을 버립니다.");
                DiscardTopCards(5, "매구스");
            }
        }

        /// <summary>빌런이 공격한 뒤 — 직접 공격(21105)을 버린다.</summary>
        public void MtsAfterVillainActivatedAttack(Card villain)
        {
            if (!IsTowerDefense || villain == null || GameEnded) return;
            // 웨이브4 재검사 — 직접 공격이 2장 붙어 있으면 각 복사본의 강제 난입이 모두
            //   "이 공격이 끝난 뒤 버린다"이므로 전부 버린다.
            foreach (Card dir in villain.Attachments.Where(a => a.Def.Code == "21105").ToList())
            {
                DiscardFromPlay(dir, "직접 공격");
                Say("직접 공격: 공격이 끝나 이 카드를 버립니다.");
            }
        }

        /// <summary>빌런이 암약한 뒤 — 헬라의 왕관(21147).</summary>
        public void MtsAfterVillainSchemed(Card villain)
        {
            if (!IsMts || villain == null || GameEnded) return;
            if (villain.Attachments.Any(a => a.Def.Code == "21147" && !IsTextBlanked(a)))
            {
                Say("헬라의 왕관: 헬라에게 뒷면 부스트 카드 1장");
                MtsGiveFacedownBoost("헬라의 왕관");
            }
        }

        /// <summary>MTS 의무 카드 — 제어 상실(21026) · 재생 순환(21066).</summary>
        public bool MtsResolveObligation(Card c)
        {
            // 의무는 영웅을 따라다니므로 MTS 시나리오 밖에서도 해결한다.
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code != "21026" && code != "21066") return false;
            // "모니카 램보/아담 워록 플레이어에게 줍니다" — 공개한 플레이어가 달라도 그 플레이어가 해결한다.
            string heroCode = code == "21026" ? "21001a" : "21031a";
            PlayerState target = Players.FirstOrDefault(pl => pl.HeroDef != null && pl.HeroDef.Code == heroCode) ?? Active;
            if (target != null && target != Active)
            {
                using (As(target)) return MtsResolveObligation(c);
            }
            if (code == "21026")
            {
                // 제어 상실 — 플레이 영역에 남아 에너지 형태를 막는다.
                // 제거는 일상 행동(모니카 램보 소진)이라 공개 시점에 바로 묻지 않는다(Activate 핸들러).
                c.Zone = Zone.Play;
                c.Host = Identity;
                Identity.Attachments.Add(c);
                Active.SpectrumLocked = true;
                Say("의무 카드: 제어 상실 — 에너지 형태를 바꿀 수 없습니다. (일상 행동: 모니카 램보를 소진 → 게임에서 제거)");
                Ui.Refresh();
                return true;
            }
            if (code == "21066")
            {
                // 재생 순환 — 일상으로 전환할 수 있고, 둘 중 하나를 고른다.
                // 2026-12-12 사용자 결정(의무 통일) — 두 번째 선택지(덱 위 5장 버리기)는
                //  덱+버린 더미에 카드가 있을 때만 고를 수 있고, 고를 수 없으면 전환을
                //  거부해 첫 선택지(일상 소진 → 제거)까지 피할 수 없다.
                bool secondAvailable = Deck.Count + Discard.Count > 0;
                if (Form == Form.Hero)
                {
                    bool mustFlip = !secondAvailable && !Identity.Exhausted;
                    var fp = new ChoicePrompt
                    {
                        Title = "재생 순환",
                        Message = mustFlip ? "두 번째 선택지를 고를 수 없어 일상 형태로 전환해야 합니다." : "일상 형태로 전환할까요?",
                        PreviewCode = code,
                        Cancelable = false
                    };
                    fp.Add("일상 형태로 전환한다");
                    if (!mustFlip) fp.Add("히어로 형태를 유지한다");
                    if (Choose(fp) == 0)
                    {
                        if (!ChangeFormByEffect()) Say("재생 순환: 형태를 바꾸지 못합니다.");
                    }
                }
                // 원문 "Exhaust your alter-ego" — 일상 형태에서만 제거를 고를 수 있다.
                bool canRemove = Form == Form.AlterEgo && !Identity.Exhausted;
                secondAvailable = Deck.Count + Discard.Count > 0;
                if (!canRemove && !secondAvailable)
                {
                    Say("재생 순환: 고를 수 있는 선택지가 없어 효과 없이 버립니다.");
                    ResetCard(c);
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                    Ui.Refresh();
                    return true;
                }
                var q = new ChoicePrompt
                {
                    Title = "재생 순환",
                    Message = canRemove ? "다음 중 하나를 고르세요."
                        : Form != Form.AlterEgo ? "히어로 형태에서는 '일상 소진 → 제거'를 고를 수 없습니다."
                        : $"{IdentityName}이(가) 이미 소진되어 '소진 → 제거'를 고를 수 없습니다.",
                    PreviewCode = code,
                    Cancelable = false
                };
                q.Add("일상을 소진 → 이 카드를 게임에서 제거", "remove", null, canRemove);
                q.Add("덱 맨 위 5장을 버리고, 다른 성향 1종마다 위협 1", "other",
                    secondAvailable ? null : "버릴 카드가 없어 고를 수 없습니다", secondAvailable);
                int pick = Choose(q);
                if (pick == 0 && !canRemove) pick = 1;
                if (pick == 1 && !secondAvailable) pick = 0;
                if (pick < 0) pick = canRemove ? 0 : 1;
                if (pick == 0)
                {
                    Identity.Exhausted = true;
                    ResetCard(c);
                    c.Zone = Zone.Removed;
                    Say("재생 순환을 게임에서 제거합니다.");
                }
                else
                {
                    var gone = DiscardTopCards(5, "재생 순환");
                    int kinds = gone.Select(x => (int)x.Def.Faction).Distinct().Count(
                        f => f == (int)Faction.Aggression || f == (int)Faction.Justice ||
                             f == (int)Faction.Leadership || f == (int)Faction.Protection);
                    if (kinds > 0) PlaceThreat(MainScheme, kinds, "재생 순환");
                    ResetCard(c);
                    c.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(c);
                }
                Ui.Refresh();
                return true;
            }
            return false;
        }
        public void MtsAfterMinionAttack(Card minion, bool dealt)
        {
            // 웨이브4 재검사 — 슈퍼자이언트(21086)는 "캐릭터에게 피해를 준 뒤" 그 캐릭터를
            //   기절시킨다. 동료가 방어해 피해를 입으면 아이덴티티 피해 기준인 dealt가
            //   false여도 발동해야 한다.
            if (minion == null || GameEnded) return;
            if (!dealt && LastAttackDamagedCharacter == null) return;
            if ((minion.Def.Code == "21086" || minion.Def.Code == "21156") && !IsTextBlanked(minion))
            {
                // v3.15.12 — '피해를 입힌 그 캐릭터'를 기절시킨다(전에는 항상 아이덴티티였다).
                Card victim = LastAttackDamagedCharacter ?? Identity;
                if (victim == null) return;
                Say($"{minion.Name}: 피해를 입힌 {victim.Name}을(를) 기절시킵니다.");
                AddStatus(victim, Status.Stunned, "기절");
            }
        }

        /// <summary>히어로가 빌런에게 기본 공격을 한 뒤 — 타노스의 갑옷·투구 · 로키의 장비 해제 반응.</summary>
        public void MtsAfterHeroBasicAttackOnVillain(Card villain)
        {
            if (!IsMts || villain == null || GameEnded || villain != Villain) return;
            var gear = villain.Attachments.Where(a => !IsTextBlanked(a) && (
                a.Def.Code == "21117" || a.Def.Code == "21118" ||
                a.Def.Code == "21170" || a.Def.Code == "21171" || a.Def.Code == "21172")).ToList();   // 구간21 재검수 — 본문 무효면 해제 반응 없음
            foreach (Card g in gear)
            {
                if (GameEnded) break;
                string need, label;
                switch (g.Def.Code)
                {
                    case "21117": need = "ep"; label = "에너지·육체 자원 각 1개"; break;
                    case "21118": need = "mp"; label = "정신·육체 자원 각 1개"; break;
                    case "21170": need = "ep"; label = "에너지·육체 자원 각 1개"; break;
                    case "21171": need = "mp"; label = "정신·육체 자원 각 1개"; break;
                    default: need = "em"; label = "에너지·정신 자원 각 1개"; break;
                }
                var p = new ChoicePrompt
                {
                    Title = g.Name,
                    Message = $"기본 공격을 했습니다. {label}을(를) 소비해 이 카드를 버릴까요?",
                    PreviewCode = g.Def.Code,
                    CancelLabel = "넘어간다"
                };
                p.Add("버린다 — " + label + " 소비");
                if (Choose(p) != 0) continue;
                var req = new PaymentRequest
                {
                    Title = g.Name, CardKo = g.Def.Ko, Message = label + "을(를) 소비하세요.",
                    Card = g.Def, Cost = need.Length, RequireMix = need, CancelLabel = "취소"
                };
                // 구간21 P4 — 장비 해제 비용은 공격한 본인이 낸다. 타 플레이어 대납(help) 제외,
                // 본인 손패·플레이 영역 자원은 그대로.
                req.Options.AddRange(BuildPaymentOptions(null).Where(o => o.Source != "help"));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) continue;
                ApplyPayment(pay, need.Length);
                DiscardFromPlay(g, g.Name);
                Say($"{g.Name}을(를) 버렸습니다.");
            }
        }

        /// <summary>스톤 덱의 버린 더미를 스톤 덱에 섬는다(무한한 장난).</summary>
        public void MtsReshuffleStones(string reason)
        {
            if (MtsStoneDiscard.Count == 0) return;
            foreach (Card c in MtsStoneDiscard) { ResetCard(c); c.Zone = Zone.SetAside; MtsStoneDeck.Add(c); }
            MtsStoneDiscard.Clear();
            Shuffle(MtsStoneDeck);
            Say($"{reason}: 인피니티 스톤 덱의 버린 더미를 섞습니다.");
        }

        /// <summary>산 자의 자리 없음(21154) — 비용이 가장 높은 업그레이드·서포트를 버리거나 수만큼 피해.</summary>
        public void MtsNoPlaceForLiving(PlayerState p)
        {
            if (p == null) return;
            using (As(p))
            {
                var ups = HoodControlledCards(CardType.Upgrade, CardType.Support);   // 구간21 재검수 — 장착분 포함(개수·최고 비용)
                // 웨이브4 재검사 D — 비용이 가장 높은 카드가 여럿이면 그 플레이어가 고른다.
                // 영속 카드는 버릴 수 없어 가장 높은 비용이 전부 영속이면 버리기 선택지를
                // 고를 수 없고 피해를 받아야 한다.
                int best = ups.Count > 0 ? ups.Max(c => c.Def.Cost) : 0;
                var top = ups.Where(c => c.Def.Cost == best && !c.Def.Permanent).ToList();
                var q = new ChoicePrompt { Title = "산 자의 자리 없음", PreviewCode = "21154", Cancelable = false, PlayerIndex = p.Index };
                q.Add(top.Count > 0 ? $"비용이 가장 높은 카드 버리기" : "버릴 수 있는 업그레이드·서포트 없음", "drop", null, top.Count > 0);
                q.Add($"업그레이드·서포트 {ups.Count}장만큼 피해 받기");
                int i = Choose(q);
                if (top.Count > 0 && i == 0)
                {
                    Card drop = top.Count == 1 ? top[0] : PickCharacter("산 자의 자리 없음 — 버릴 카드", top, true, p.Index);
                    if (drop == null) drop = top[0];
                    DiscardFromPlay(drop, "산 자의 자리 없음");
                    Say($"{p.Label}: {drop.Name}을(를) 버립니다.");
                }
                else
                {
                    Say($"{p.Label}: 업그레이드·서포트 {ups.Count}장만큼 피해 {ups.Count}점");
                    DealDamage(Identity, ups.Count, false, "산 자의 자리 없음", true);
                }
            }
        }

        internal int MtsHeroRetaliateBonus()
        {
            if (Form != Form.Hero) return 0;
            return MtsPulsarRetaliate ? 1 : 0;
        }

        /// <summary>발동(클릭)할 수 있는 MTS 카드 — 업그레이드·서포토·동료의 '행동'.</summary>
        public static bool MtsIsActivatable(string code)
        {
            switch (code)
            {
                case "21012":   // 파워 맨 — 기 카운터 → 공격 +2
                case "21020":   // 어벤져스 타워 — 다음 어벤져 동료 -1
                case "21021":   // 어벤져스 맨션 — 카드 1장
                case "21033":   // 소울 월드 — 영혼 카운터 → 모두 치료
                case "21056":   // 호출 — 버린 동료를 낸다
                case "21187b":  // 노른 스톤 (뒷면)
                    return true;
                default: return false;
            }
        }

        /// <summary>카드를 비용과 함께 버린다(핸들러 공용).</summary>
        public bool MtsPayAndDiscard(Card card, string title, int cost = -1)
        {
            return MtsPayAndDiscardPay(card, title, cost) != null;
        }

        /// <summary>v3.5 — 결제 결과까지 돌려주는 판(공중제비처럼 '어떤 자원으로 냈는가'가 중요한 카드).</summary>
        public PaymentResult MtsPayAndDiscardPay(Card card, string title, int cost = -1)
        {
            // 웨이브5 검수 A — 조지 스테이시(27007) 장착 이벤트처럼 손에 있는 것처럼
            //   플레이 가능한 카드도 이 결제 경로를 탄다.
            if (card == null || !IsHandLike(card)) return null;
            if (cost < 0) cost = ComputeCost(card.Def);
            // v3.15.17 — 요구(Requirement, RRG p.37): "A card with the requirement keyword cannot be
            //   played unless each resource of the specified type is spent while paying for that card's cost."
            //   일반 결제 경로(PlayCardCore, v3.15.15)에는 있으나 이 Mts 결제 판에는 없어, 거미줄 결박
            //   27006([mental], 비용 2)의 난입 경로가 요구를 우회했다. RequirementMixOf는
            //   PlayerActions.cs의 public static이라 여기서 그대로 재사용한다.
            string reqMix = RequirementMixOf(card.Def.Code);
            if (!string.IsNullOrEmpty(reqMix) && cost <= 0)
            {
                // 비용을 무시하고 내는 플레이는 요구를 채울 수 없어 원작에서도 낼 수 없다(RRG p.37).
                Say($"{card.Name}: 요구 자원({PaymentRules.Describe(reqMix)})을 내야 하므로 비용 없이 낼 수 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return null;
            }
            if (!string.IsNullOrEmpty(reqMix) && !PaymentRules.Satisfied(reqMix, BuildPaymentOptions(card)))
            {
                Say($"{card.Name}: 요구 자원({PaymentRules.Describe(reqMix)})이 부족합니다.");
                Ui.Sound(SoundKind.Deny);
                return null;
            }
            if (cost > 0)
            {
                var req = new PaymentRequest
                {
                    Title = title,
                    CardKo = card.Def.Ko,
                    Message = $"비용 {cost}을(를) 지불하세요.",
                    Card = card.Def,
                    PlayingCard = card,
                    Cost = cost,
                    RequireMix = reqMix
                };
                req.Options.AddRange(BuildPaymentOptions(card));
                PaymentResult pay = Ui.Pay(req);
                if (pay == null || pay.Cancelled) return null;
                // v3.15.17 — 요구: 결제 창은 RequireMix만 채워도 확인을 허용하므로(혼합 분기는 비용 총액을
                //   보지 않는다), 요구 자원과 비용 총액을 여기서 다시 확인한다. PlayCardCore와 같은 검사다.
                //   미충족이면 지불을 적용하지 않고 카드를 손패에 남긴다.
                if (!string.IsNullOrEmpty(reqMix) &&
                    (pay == null || !PaymentRules.Satisfied(reqMix, pay.Used) || pay.Total < cost))
                {
                    Say($"{card.Name}: 요구 자원({PaymentRules.Describe(reqMix)})을 포함해 비용 {cost}을(를) 내야 합니다.");
                    Ui.Sound(SoundKind.Deny);
                    return null;
                }
                ApplyPayment(pay, cost);
                if (IsHandLike(card)) DiscardFromHand(card);
                OfferMorphogenetics(card);   // 구간8 — 난입 이벤트 플레이 뒤 형태 유전
                return pay;
            }
            if (IsHandLike(card)) DiscardFromHand(card);
            OfferMorphogenetics(card);   // 구간8 — 난입 이벤트 플레이 뒤 형태 유전
            return new PaymentResult();
        }

        /// <summary>
        /// 구간19 E5 — 펄서 실드(21009) "스펙트럼이 방어할 때" 히어로 난입 (방어).
        /// 방어 선언 전 공격 피해 방지 창(OfferAttackInterrupts)이나 비공격 피해 창에서는
        /// 제시하지 않고, 방어자로 선언된 뒤 방어 보정 창(OfferDefenseBoosts)에서만 제시한다.
        /// 2P 교차 방어에서는 Active가 방어하는 스펙트럼으로 바뀌어 있어 그 손패를 본다.
        /// 펄서로 변신하면 이번 방어의 방어력에 형태 보정 변화분(+2)을 더한다.
        /// </summary>
        public void MtsAddDefenseOffers(List<ReactionOffer> offers, int[] box, bool defenseIsAtk = false)
        {
            if (offers == null || box == null) return;
            offers.Add(new ReactionOffer
            {
                Name = "펄서 실드",
                Label = "펄서 변신 · 준비",
                Detail = "펄서 실드 (손패)",
                Card = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "21009"),
                Code = "21009",
                Title = "펄서 실드",
                MessageOf = () => "방어할 때 펄서 에너지 형태로 변신하고 스펙트럼을 준비시킬까요?",
                // 제어 상실로 형태를 못 바꿔도 준비(와 이미 펄서면 보복)는 해결할 수 있다.
                Available = () =>
                {
                    if (GameEnded || Active == null || !Active.IsSpectrum || Form != Form.Hero) return false;
                    Card shield = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "21009");
                    return shield != null && CanAfford(ComputeCost(shield.Def));
                },
                Use = () =>
                {
                    Card shield = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "21009");
                    if (shield == null) return false;
                    int defBefore = defenseIsAtk ? MtsHeroAtkBonus() : MtsHeroDefBonus();
                    if (!MtsPayAndDiscard(shield, "펄서 실드")) return false;
                    bool already = Active.SpectrumForm == "21004";
                    bool changed = MtsChangeForm("21004", "펄서 실드", true);
                    // 확인 필요 1 — 카드 효과 준비라 미스터 피어 비용이 붙는다(못 내면 준비만 안 됨).
                    if (TryReady(Identity, "펄서 실드"))
                        Say("펄서 실드: 스펙트럼을 준비시킵니다.");
                    if (already)
                    {
                        MtsPulsarRetaliate = true;
                        Say("펄서 실드: 이미 펄서 형태 → 이번 페이즈 보복 1");
                    }
                    box[0] += (defenseIsAtk ? MtsHeroAtkBonus() : MtsHeroDefBonus()) - defBefore;
                    if (changed) MtsResolveFormChangeResponses("21004");
                    return true;
                }
            });
        }

        /// <summary>
        /// 구간19 E5 — OfferDefenseBoosts를 거치지 않는 특수 방어 선언(최선의 방어… 25020은
        /// 공격 값으로 방어하므로 defenseIsAtk, 단호한 방어 32189)에서도 펄서 실드만 따로 제시한다.
        /// 보정된 방어 값을 돌려준다.
        /// </summary>
        public int MtsOfferPulsarShield(int defense, bool defenseIsAtk = false)
        {
            var box = new int[] { defense };
            var offers = new List<ReactionOffer>();
            MtsAddDefenseOffers(offers, box, defenseIsAtk);
            ResolveOffersViaQueue(offers, "방어할 때", TriggerKind.Interrupt, StageLabel + " 난입!");
            return box[0];
        }

        /// <summary>
        /// 구간19 E6 — 트롤 핍(21032)은 "당신의 손패"에 있는 동안 격발하므로 전 플레이어
        /// 손패를 본다. 공격받는 플레이어 먼저, 그다음 선 플레이어 순서이며, [energy][mental]을
        /// 낼 수 있는 소유자를 우선한다(낼 수 있는 사람이 없으면 첫 소유자를 돌려줘 결제 창에서 취소된다).
        /// </summary>
        private Card MtsFindPipInHand(out PlayerState owner)
        {
            owner = null;
            Card fallback = null;
            PlayerState fallbackOwner = null;
            foreach (PlayerState p in InterruptOwnersInOrder())
            {
                Card pip = p.Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "21032");
                if (pip == null) continue;
                if (fallback == null) { fallback = pip; fallbackOwner = p; }
                using (As(p))
                {
                    if (PaymentRules.Satisfied("em", BuildPaymentOptions(pip)))
                    {
                        owner = p;
                        return pip;
                    }
                }
            }
            owner = fallbackOwner;
            return fallback;
        }

        /// <summary>
        /// 구간20 재검수 E3 — 수호 주문(21061)은 방어 선언 전 창에서 제시하지 않는다.
        /// 그 시점 피해는 부스트 공개 전이라, 버릴 장수가 최종 피해와 다르고 부스트
        /// 피해는 방지되지 않았다. StrikeTarget의 최종 피해(방어력·부스트 반영 뒤)에서
        /// "받으려 하는 피해만큼 버리고 모두 방지"로 제시한다.
        /// </summary>
        public int MtsOfferShieldSpell(int damage, Card attacker)
        {
            if (damage <= 0 || GameEnded || attacker == null || attacker.Def == null ||
                (attacker.Def.Kind != CardType.Villain && attacker.Def.Kind != CardType.Minion) ||
                Form != Form.Hero || Identity == null || !HasTrait(Identity, "Mystic") || Identity.Tough)
                return damage;
            Card ward = HandLikeCards().FirstOrDefault(c => c.Def != null && c.Def.Code == "21061");
            if (ward == null || !IsHandLike(ward)) return damage;
            // 버릴 장수를 실제로 버릴 수 있을 때만(덱이 모자라면 재순환 뒤 더 버리지 않는다).
            int canDiscard = Deck.Count > 0 ? Deck.Count : Discard.Count;
            if (canDiscard < damage) return damage;
            var q = new ChoicePrompt
            {
                Title = "수호 주문",
                Message = $"공격으로 피해 {damage}점을 받으려 합니다. 덱 맨 위 {damage}장을 버리고 모두 방지할까요?",
                PreviewCode = "21061",
                Mode = ChoiceMode.Dialog,
                CancelLabel = "그냥 받는다"
            };
            q.Add($"수호 주문 — 덱 맨 위 {damage}장 버리고 피해 모두 방지", "ward");
            q.Add($"그냥 받는다 (피해 {damage})", "none");
            if (Choose(q) != 0) return damage;
            if (!MtsPayAndDiscard(ward, "수호 주문", 0)) return damage;
            DiscardTopCards(damage, "수호 주문");
            Say("수호 주문: 이 공격의 피해를 모두 방지합니다.");
            Ui.Animate(AnimKind.Banner, null, "수호 주문!");
            // (defense) 라벨 능력이라 방어자가 없던 공격에서는 아이덴티티가 방어자가 된다(RRG).
            MarkDefenseLabelDefended();
            LastAttackUndefended = false;
            return 0;
        }

        /// <summary>공격 피해 난입 — 트롤 핍(손패에서). 수호 주문은 최종 피해 시점(MtsOfferShieldSpell).</summary>
        public List<ReactionOffer> MtsAttackInterruptOffers(int[] box, Card attacker, bool heroTarget = true)
        {
            var list = new List<ReactionOffer>();
            if (box == null || box[0] <= 0) return list;

            // 트롤 핍(21032) — 플레이어가 공격받을 때, 손에 들고 있는 플레이어가
            // [energy][mental]을 소비해 공격받은 플레이어 조종으로 플레이 영역에 놓는다.
            // 구간19 E6: 공격이 아닌 피해(attacker == null) 창에서는 제시하지 않고,
            // 공격받는 플레이어만이 아니라 전 플레이어 손패를 본다.
            PlayerState attacked = Active;
            Card pipInHand = MtsFindPipInHand(out _);
            list.Add(new ReactionOffer
            {
                Name = "트롤 핍",
                Label = "손에서 내어 방해",
                Detail = "트롤 핍 (손패)",
                Card = pipInHand,
                Code = "21032",
                Title = "트롤 핍",
                MessageOf = () => "에너지·정신 자원을 소비해 트롤 핍을 공격받은 플레이어 조종으로 플레이 영역에 놓을까요?",
                Available = () =>
                {
                    if (GameEnded || attacker == null || !heroTarget) return false;
                    Card pip = MtsFindPipInHand(out PlayerState owner);
                    return pip != null && owner != null && owner.Hand.Contains(pip) && !DuplicateUniqueInPlay(pip);
                },
                Use = () =>
                {
                    if (attacker == null || !heroTarget) return false;
                    Card pip = MtsFindPipInHand(out PlayerState owner);
                    if (pip == null || owner == null || !owner.Hand.Contains(pip)) return false;
                    using (As(owner))
                    {
                        var opts = BuildPaymentOptions(pip).ToList();
                        var req = new PaymentRequest
                        {
                            Title = "트롤 핍",
                            CardKo = pip.Def.Ko,
                            Message = "에너지·정신 자원 1개씩(만능 가능)을 소비하세요.",
                            Card = pip.Def,
                            PlayingCard = pip,
                            Cost = 2,
                            RequireMix = "em"
                        };
                        req.Options.AddRange(opts);
                        PaymentResult pay = Ui.Pay(req);
                        if (pay == null || pay.Cancelled) return false;
                        // [energy][mental]을 실제로 소비해야 한다(만능은 어느 쪽으로도 센다).
                        if (!PaymentRules.Satisfied("em", pay.Used) || pay.Total < 2) return false;
                        ApplyPayment(pay, 2);
                        owner.Hand.Remove(pip);
                    }
                    using (As(attacked))
                    {
                        ResetCard(pip);
                        pip.Zone = Zone.Play;
                        pip.MaxHp = pip.Def.Hp;
                        pip.Owner = attacked;
                        Play.Add(pip);
                        Say("트롤 핍: 플레이 영역에 놓습니다.");
                        EnforceAllyLimitAfterPlay(pip);
                        if (Play.Contains(pip)) OnAllyEnter(pip);
                    }
                    return true;
                }
            });

            return list;
        }

        /// <summary>마벨 보이(21041) — 공격할 때 [physical] 소비 → 관통·원거리.</summary>
        public int MtsMarvelBoyBoost(Card ally, Card target, int atk, ref bool ranged)
        {
            if (ally == null || ally.Def.Code != "21041" || target == null || IsTextBlanked(ally)) return atk;
            var opts = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (opts.Count == 0) return atk;
            var p = new ChoicePrompt
            {
                Title = "마벨 보이",
                Message = "육체 자원 1개를 소비해 이 공격에 관통과 원거리를 줄까요?",
                PreviewCode = "21041",
                CancelLabel = "넘어간다"
            };
            p.Add("소비한다 — 관통 · 원거리");
            if (Choose(p) != 0) return atk;
            var req = new PaymentRequest
            {
                Title = "마벨 보이", CardKo = ally.Def.Ko, Message = "육체 자원 1개를 소비하세요.",
                Card = ally.Def, Cost = 1, RequirePhysical = true, PhysicalNeeded = 1
            };
            req.Options.AddRange(opts);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay)) return atk;
            ApplyPayment(pay, 1);
            StripToughForPlayerAttack(target, true);
            ranged = true;
            Say("마벨 보이: 이 공격은 관통과 원거리를 얻습니다.");
            return atk;
        }

        /// <summary>방어 뒤 반응 — 카운터 펀치(21062).</summary>
        public ReactionOffer MtsCounterPunchOffer(Card attacker)
        {
            Card cp = HandLikeCards().FirstOrDefault(c => c.Def.Code == "21062");
            return new ReactionOffer
            {
                Name = "카운터 펀치",
                Label = (attacker != null ? attacker.Name : "상대") + "에게 피해 " + HeroAtk,
                Detail = "카운터 펀치 (손패)",
                Code = "21062",
                Title = "카운터 펀치",
                MessageOf = () => $"방어한 상대에게 피해 {HeroAtk}점을 줄까요?" +
                    (attacker == Villain && GuardMinionInPlay ? " (경호 하수인과 교전 중이라 빌런에게는 쓸 수 없습니다)" : ""),
                // (attack) 반응이라 경호를 적용받고, 기절 상태면 기절만 제거한다(01077과 같은 처리).
                Available = () => !GameEnded && attacker != null && Enemies.Contains(attacker) && cp != null && IsHandLike(cp) &&
                    !(attacker == Villain && GuardMinionInPlay),
                Use = () =>
                {
                    if (cp == null || !IsHandLike(cp) || attacker == null) return false;
                    int dmg = HeroAtk;
                    DiscardFromHand(cp);
                    if (Identity != null && Identity.Stunned)
                    {
                        Identity.Status &= ~Status.Stunned;
                        Say("카운터 펀치: 기절 상태라 피해를 주지 못하고 기절만 제거합니다.");
                        Ui.Animate(AnimKind.Status, Identity.Uid, "기절!");
                        return true;
                    }
                    Say($"카운터 펀치! {attacker.Name}에게 피해 {dmg}점");
                    Ui.Animate(AnimKind.HeroStrike, attacker.Uid, dmg.ToString());
                    Ui.Pause(240);
                    StrikeAndRetaliate(Identity, attacker, dmg, "카운터 펀치", true);
                    return true;
                }
            };
        }

        /// <summary>자원 카드를 소비한 뒤 효과(대담함 · 결의 · 혁신 · 보존) — 전부 히어로 반응(선택)이다.</summary>
        public void MtsAfterResourceSpent(Card card)
        {
            if (card == null || GameEnded || Form != Form.Hero || IsTextBlanked(card)) return;
            switch (card.Def.Code)
            {
                case "21046":
                    if (Villain != null && MtsOfferOptional("대담함", "21046", "대담함을 소비했습니다. 빌런에게 피해 1점을 줄까요?"))
                    { Say("대담함: 빌런에게 피해 1점"); DealDamage(Villain, 1, false, "대담함"); }
                    break;
                case "21052":
                    // 구간20 P5·P6 — 위협 0이어도 제시하고, 타워 디펜스에서는 메인 음모 중 고른다.
                    if (MainScheme != null &&
                        MtsOfferOptional("결의", "21052", "결의를 소비했습니다. 메인 음모에서 위협 1을 제거할까요?"))
                    {
                        Card scheme = MainScheme;
                        if (IsTowerDefense && TdSchemes.Count > 1)
                            scheme = PickCharacter("결의 — 위협을 제거할 메인 음모", TdSchemes.ToList(), true) ?? MainScheme;
                        RemoveThreat(scheme, 1, "결의");
                    }
                    break;
                case "21058":
                    // 구간20 P6 — 동료가 없어도 제시한다(효과만 없음).
                    if (MtsOfferOptional("혁신", "21058", "혁신을 소비했습니다. 당신이 조종하는 동료 하나의 피해 1점을 치료할까요?"))
                    { Card a = PickAlly("혁신 — 피해 1 치료", false); if (a != null) Heal(a, 1); }
                    break;
                case "21064":
                    // 구간20 P6 — 피해 0이어도 회복 반응을 제시한다.
                    if (Identity != null &&
                        MtsOfferOptional("보존", "21064", "보존을 소비했습니다. 당신의 히어로 피해 1점을 치료할까요?"))
                        Heal(Identity, 1);
                    break;
            }
        }

        /// <summary>동료가 공격·저지한 뒤 — 블레이드(21019) · 마벨 보이(21041) · 일당(21053).</summary>
        public void MtsAfterAllyActivated(Card ally, bool attack)
        {
            if (ally == null || GameEnded) return;
            if (ally.Def.Code == "21019" && !IsTextBlanked(ally))
            {
                // v3.15.16 — 보복으로 이미 격파된 블레이드는 강제 반응의 "버린다" 쪽이 이미 충족됐다.
                //   프롬프트를 띄우면 없는 자원을 내거나 이미 버려진 카드를 또 버리게 된다(버린 더미 중복).
                //   사용자 결정 2026-12-12: 보복으로 쓰러져도 "공격한 뒤" 반응은 해결된다 — 여기는
                //   이미 버려져 해결할 효과가 없으므로 조용히 넘어간다.
                if (!Play.Contains(ally))
                {
                    Say("블레이드: 보복으로 이미 격파되어 버릴 필요가 없습니다.");
                    return;
                }
                // "spend a [physical] resource from your hand" — 손패 카드 자원만(업그레이드 자원 제외, 만능 가능).
                var phys = BuildPaymentOptions(null).Where(o => o.Source == "hand" && (o.Type == "physical" || o.Type == "wild")).ToList();
                bool can = phys.Count > 0;
                var p = new ChoicePrompt
                {
                    Title = "블레이드",
                    Message = can ? "육체 자원 1개를 소비하거나 블레이드를 버립니다." : "육체 자원이 없어 블레이드를 버립니다.",
                    PreviewCode = "21019",
                    Cancelable = false
                };
                p.Add("육체 자원 1개 소비", "pay", null, can);
                p.Add("블레이드를 버린다");
                int i = Choose(p);
                if (i == 0 && can)
                {
                    var req = new PaymentRequest { Title = "블레이드", CardKo = ally.Def.Ko, Message = "육체 자원 1개를 소비하세요.", Card = ally.Def, Cost = 1, RequirePhysical = true, PhysicalNeeded = 1 };
                    req.Options.AddRange(phys);
                    PaymentResult pay = Ui.Pay(req);
                    if (pay != null && !pay.Cancelled && PaymentMeets(req, pay)) { ApplyPayment(pay, 1); return; }
                }
                Say("블레이드: 원하는 자원을 내지 않아 버립니다.");
                DiscardFromPlay(ally, "블레이드");
            }
        }

        /// <summary>덱을 새로 섞은 뒤 — 소울 월드 · 진리의 보편 교회.</summary>
        public void MtsAfterDeckReset(PlayerState p)
        {
            if (p == null || GameEnded) return;
            using (As(p))
            {
                Card soul = Play.FirstOrDefault(c => c.Def.Code == "21033" && !IsTextBlanked(c));
                if (soul != null && MtsOfferOptional("소울 월드", "21033", "덱이 다 떨어졌습니다. 소울 월드에 영혼 카운터 1개를 놓을까요?"))
                {
                    soul.Counters++;
                    Say($"소울 월드: 영혼 카운터 +1 (총 {soul.Counters})");
                }
                if (SideSchemes.Any(s => s.Def.Code == "21068" && !IsTextBlanked(s)))
                {
                    Say("진리의 보편 교회: 덱을 섞어 아이덴티티를 소진시키고 기절시킵니다.");
                    Identity.Exhausted = true;
                    AddStatus(Identity, Status.Stunned, "기절");
                }
            }
        }

        /// <summary>코스믹 수호(21036) — 강제 난입: 당신이 공개한 배반의 '공개될 때'를 취소한다.
        /// 아담 워록 카드라 MTS 시나리오 밖에서도 발동하고, 강제라 묻지 않는다.</summary>
        public bool MtsTryCosmicWard(Card treachery)
        {
            if (treachery == null) return false;
            Card ward = Play.FirstOrDefault(c => c.Def.Code == "21036" && !IsTextBlanked(c));
            if (ward == null) return false;
            DiscardFromPlay(ward, "코스믹 수호");
            Say($"코스믹 수호: '{treachery.Name}'의 효과를 취소하고 버립니다.");
            ToEncounterDiscard(treachery);
            Ui.Refresh();
            return true;
        }

        /// <summary>조우 덱에서 공개된 [[코스믹 존재]] 이벤트 카드(21042 · 21048 · 21054 · 21060).</summary>
        public bool MtsResolveEncounterEvent(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Event) return false;
            switch (c.Def.Code)
            {
                case "21042":
                    Say("인비트위너: 빌런에게 피해 2점 (취소 불가)");
                    if (Villain != null) DealDamage(Villain, 2, false, "인비트위너", true);
                    break;
                case "21048":
                    Say("리빙 트리뷰널: 메인 음모에서 위협 2 제거 (취소 불가)");
                    RemoveThreat(MainScheme, 2, "리빙 트리뷰널");
                    break;
                case "21054":
                    Say("이터니티: 카드 1장을 뽑습니다. (취소 불가)");
                    DrawToHand(1);
                    break;
                case "21060":
                    Say("정원사: 당신의 아이덴티티 피해 2점을 치료합니다. (취소 불가)");
                    Heal(Identity, 2);
                    break;
                default: return false;
            }
            c.Zone = Zone.Removed;
            EncounterDiscard.Remove(c);
            Say("이 카드를 게임에서 제거합니다.");
            Ui.Refresh();
            return true;
        }
    }
}
