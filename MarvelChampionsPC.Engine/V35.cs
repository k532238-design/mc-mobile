using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.5 — 원작 룰 보완 패치에서 카드 밖에서 처리하는 규칙.
    ///  · 위험(Peril): 해결하는 동안 다른 플레이어의 도움(교차 방어) 차단
    ///  · 강인함 상태 카드 여러 장(아르마딜로)
    ///  · 인쇄 체력이 없는 캐릭터(헬라 부상 면) — 격파·피해 불가
    ///  · 동료를 하수인으로 취급(전사한 전사·매혹·조종된 정신) — 암약 = 기본 저지, 특성 부여, 결과 피해 없음
    ///  · 24027 미스터 피어 — 개별 준비에도 추가 비용
    ///  · 29035 핀포인트 — 플레이 영역에서 버려질 카드를 덱으로
    ///  · 27131 흔한 범죄자 — 하수인 클릭 일상 행동
    ///  · 28012 되치기 · 28011 적을 추적하다 — 공격 뒤 반응 창
    ///  · 31015 스파이더맨 누아르 — 배반 카드를 뒷면으로 장착
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 27153 유도된 공황

        /// <summary>v3.5 — 27153 유도된 공황: 히어로 기본 본문의 유발 능력을 해결할 수 없다.</summary>
        public bool HeroTriggersBlocked => Form == Form.Hero && SmBlocksHeroTriggeredAbilities;

        // ══════════════════════════════════════════════ 21185 시스템 충격

        /// <summary>21185 시스템 충격 — 손에 있는 동안 일상 행동으로 [mental] 1개를 내고 게임에서 제거한다.</summary>
        public bool V35SystemShockAction(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "21185") return false;
            if (!Hand.Contains(c))
            {
                Say("시스템 충격은 손에 있을 때만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (Form != Form.AlterEgo)
            {
                Say("시스템 충격의 일상 행동은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            // 구간21 P4 — 시스템 충격 제거 비용은 손에 든 본인이 낸다(타 플레이어 대납 제외).
            var mental = BuildPaymentOptions(null).Where(o => o.Source != "help" && (o.Type == "mental" || o.Type == "wild")).ToList();
            if (mental.Count == 0)
            {
                Say("시스템 충격: [mental] 자원이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var req = new PaymentRequest
            {
                Title = "시스템 충격",
                Message = "[mental] 자원 1개를 소비해 이 카드를 게임에서 제거합니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "m",
                CancelLabel = "취소"
            };
            req.Options.AddRange(mental);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
            {
                Say("시스템 충격: 취소합니다.");
                return true;
            }
            ApplyPayment(pay, 1);
            Hand.Remove(c);
            ResetCard(c);
            c.Zone = Zone.Removed;
            Say("시스템 충격: [mental] 자원을 내고 게임에서 제거합니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 18027 속박 — 가모라 기본 본문 무효

        /// <summary>v3.5 — 18027 속박: 가모라의 기본 본문(기교·정밀함)을 없는 것으로 취급한다.</summary>
        public bool GamoraBaseBlanked =>
            Identity != null && Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "18027" && !IsTextBlanked(a));

        // ══════════════════════════════════════════════ 위험(Peril)

        /// <summary>지금 위험(Peril) 카드를 해결하는 중인가 — 다른 플레이어의 도움을 막는다.</summary>
        public bool PerilResolving;

        /// <summary>이 카드가 위험(Peril) 키워드를 가졌는가.</summary>
        public static bool IsPeril(CardDef d)
        {
            if (d == null) return false;
            string t = (d.Text ?? "") + " " + (d.TextEn ?? "");
            if (t.IndexOf("Peril", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return (d.Text ?? "").StartsWith("위험", StringComparison.Ordinal);
        }

        // ══════════════════════════════════════════════ 강인함 여러 장

        /// <summary>
        /// 강인함 상태 카드를 1장 소모한다. 여러 장을 가질 수 있는 적(아르마딜로)은
        /// 남은 장수가 있으면 강인함 상태를 유지한다.
        /// </summary>
        public void StripTough(Card target)
        {
            if (target == null) return;
            if (target.ToughCards > 1)
            {
                target.ToughCards--;
                Say($"{target.Name}의 강인함 상태 카드를 1장 버립니다. (남은 {target.ToughCards}장)");
                Ui.Animate(AnimKind.Flash, target.Uid, null);
                W6OnToughDiscarded(target);
                W115OnToughDiscarded(target);   // Wave 11 구간 E — 루크 케이지 강제 반응·포그웰·파워 맨
                return;
            }
            bool had = target.Tough;
            target.ToughCards = 0;
            target.Status &= ~Status.Tough;
            if (had) { W6OnToughDiscarded(target); W115OnToughDiscarded(target); }   // Wave 11 구간 E — 루크 케이지 강제 반응·포그웰·파워 맨
        }

        // ══════════════════════════════════════════════ 인쇄 체력 없음 (헬라 부상 면)

        /// <summary>인쇄된 체력이 없어 피해는 받지만 격파되지는 않는 캐릭터인가.</summary>
        public static bool HasNoHitPoints(Card c)
        {
            return c != null && c.NoHitPoints;
        }

        // ══════════════════════════════════════════════ 동료 → 하수인

        /// <summary>
        /// 동료를 본문이 없는 하수인으로 만든다(전사한 전사 21153 · 매혹 21178/25031 · 조종된 정신 27171).
        ///  · 플레이 영역에서 빼고 하수인 줄로 옮긴다(조종자와 교전).
        ///  · 특성을 부여한다(언데드 · 매료된).
        ///  · 암약 수치는 기본 저지(THW)를 쓴다(EnemySchemeValue).
        ///  · 결과 피해는 받지 않는다(하수인은 결과 피해 규칙이 없다).
        /// </summary>
        public void V35TurnAllyIntoMinion(Card ally, Card attachment, string grantedTrait, PlayerState controller, string reason)
        {
            if (ally == null || attachment == null) return;
            controller = controller ?? Active;
            // 웨이브4 재검사 D — 조종자가 활성 플레이어가 아니어도 그 영역에서 빼고,
            // 이미 입은 피해와 소유자는 그대로 둔다(같은 카드가 하수인으로 취급될 뿐).
            foreach (PlayerState p in Players) p.Play.Remove(ally);
            // 봇 검수 — 음모 등에 붙어 있던 동료가 하수인이 되면 옛 호스트 부착물을
            // 떼어 낸다. 남겨 두면 부착물과 하수인 목록에 같은 카드가 동시에 남는다.
            if (ally.Host != null && ally.Host != attachment)
            {
                ally.Host.Attachments.Remove(ally);
                ally.Host = null;
            }
            ally.Zone = Zone.Play;
            if (ally.MaxHp <= 0) ally.MaxHp = ally.Def.Hp;
            ally.AsMinion = true;
            ally.EngagedWith = controller;
            if (ally.Owner == null) ally.Owner = controller;
            if (!string.IsNullOrEmpty(grantedTrait) && !ally.GrantedTraits.Contains(grantedTrait))
                ally.GrantedTraits.Add(grantedTrait);
            if (!Minions.Contains(ally)) Minions.Add(ally);
            attachment.Zone = Zone.Play;
            attachment.Host = ally;
            if (!ally.Attachments.Contains(attachment)) ally.Attachments.Add(attachment);
            Say($"{reason}: {Josa.Eul(ally.Name)} 본문이 없는 하수인으로 취급합니다." +
                (string.IsNullOrEmpty(grantedTrait) ? "" : $" ([[{TraitNameKo(grantedTrait)}]] 특성)") +
                $"{Josa.Wa(controller?.Label)} 교전 · 암약 {ally.Def.Thw}");
            RefreshGrantedTraits();
            Ui.Refresh();
        }

        /// <summary>동료를 하수인으로 취급하는 장착물이 붙은 카드인가.</summary>
        public static bool IsAllyAsMinion(Card c)
        {
            return c != null && c.AsMinion;
        }

        /// <summary>적의 암약 수치 — 동료를 하수인으로 취급하면 기본 저지(THW)를 쓴다.</summary>
        public int EnemySchemeValue(Card enemy)
        {
            if (enemy == null || enemy.Def == null) return 0;
            if (enemy.AsMinion)
            {
                // 47027 "잃어버린" 아이 — 암약 = 인쇄 저지, 장착물의 -1 SCH 아이콘까지 반영한다.
                int sch = enemy.Def.Thw;
                foreach (Card a in enemy.Attachments)
                    if (a != null && a.Def != null && a.Def.Code == "47027") sch += a.Def.Sch;
                sch += W111EnemySchDelta(enemy);   // 구간61 P1 — 법적 문제 -2
                return Math.Max(0, sch);
            }
            // v3.15.7 — 하수인에 붙은 장착물의 인쇄 +N 암약도 더한다(빌런 암약이 장착의 sch 를 더하는 것과 같은 규칙).
            //  (전에는 04119 신경 이식 장치 같은 장착의 암약 보정이 하수인에게서 무시됐다.)
            int v = enemy.Def.Sch;
            foreach (Card a in enemy.Attachments)
                if (a != null && a.Def != null && a.Def.Kind == CardType.Attachment && !IsTextBlanked(a)) v += a.Def.Sch;   // 웨이브8 검수 A — 본문 무효면 수치 보정 해제
            v -= W81EnemyStatPenalty(enemy);   // Wave 8 — 동상(46002)
            v += W93MinionSchBonus(enemy);   // v3.16.14 — 비행 개조 암약 +1
            v += W96MinionSchBonus(enemy);   // Wave 9 — 몰룬(52029) 끼워 넣은 카드마다 +1
            v += W112MinionSchBonus(enemy);  // Wave 11 — 카멜레온 +X·마지아 행동대원 암약=마지아 적 수
            v += W113SchemeBonus(enemy);     // Wave 11 구간 C — 스틸트맨(60172) 죽마 카운터당 암약 +1
            v += W114MinionSchBonus(enemy);  // Wave 11 구간 D — 퍼플 맨(61031) ★암약
            v += W116MinionStatBonus(enemy); // Wave 11 중앙 검수 — 핸드에 맞는 주먹(63030)·핸드 검객(63032) 암약 +1
            v += W73MinionSchBonus(enemy);   // 구간41 E13 — 키메라 암약 표시값(활성화 외부 가산 제거)
            v += W111EnemySchDelta(enemy);   // 구간61 P1 — 법적 문제(60026) -2를 암약 수치 자체에 포함
            return Math.Max(0, v);
        }

        // ══════════════════════════════════════════════ 24027 미스터 피어 — 개별 준비

        /// <summary>
        /// 24027 미스터 피어 — 교전 중인 플레이어가 히어로·동료를 준비시키려면 [mental] 1개를 더 낸다.
        /// 개별 준비(카드 효과·행동)에서도 같은 비용을 요구한다.
        /// </summary>
        public bool ReadyExtraCost(Card c, string reason)
        {
            return Wave4ReadyExtraCost(c, reason) && W94SupportReadyExtraCost(c);   // v3.16.14 — 이사 서포트 준비 자원 1
        }

        /// <summary>
        /// 정리1A 준비 공용 — 이 카드를 지금 준비시키는 것이 유효한 대상인가(부작용 없는 조회).
        /// TryReady의 준비 금지(카드 자체 플래그·폭풍·얼어붙음/속박·세상의 무게·공모의 망상·
        /// 단독 인터뷰·의무 장착·입담 좋은 용병)와 추가 비용(미스터 피어·지원 기반 약화)을
        /// 낼 수 있는지를 함께 본다. 이미 준비된 카드는 여기서 막지 않는다 — 준비하라(01069·17016)
        /// 처럼 준비된 동료를 무효 준비 용도로 고르는 카드가 있기 때문이다. 소진 여부로
        /// 후보를 거르는 것은 각 카드가 정한다(에이전트 13은 소진 서포트만).
        /// 시간 속에 얼어붙다(11016)는 준비를 대체하는 효과라 유효 대상에서 빼지 않는다.
        /// </summary>
        public bool CanBeReadied(Card c, PlayerState payer = null)
        {
            if (c == null || c.Def == null) return false;
            PlayerState owner = ControllerOf(c) ?? Active;
            using (As(owner))
            {
                if (c.Exhausted && (c.CannotReady || c.CannotReadyLocked)) return false;
                if (c == Identity && V192CannotReadyIdentity()) return false;
                if (c == Identity && TiedUpInPlay) return false;
                if (MtsBlocksPlayerReady(c, silent: true)) return false;
                if (MtsCannotReady(c)) return false;
                if (W5FCannotReady(c)) return false;
                if (SmCannotReady(c)) return false;
                if (W113SupportCannotReady(c)) return false;
                if (W72CannotReady(c)) return false;
            }
            if (!ReadyOptionAllowed(c, payer ?? Active)) return false;
            // 구간62 A2 — 전력 고갈(60080): 낼 자원이 없으면 준비 후보가 아니다.
            if (W112UpgradeReadyNeedsPayment(c))
            {
                PlayerState upOwner = W112UpgradeController(c) ?? owner;
                using (As(upOwner))
                {
                    var opts = BuildPaymentOptions(null).Where(o => o.Value > 0).ToList();
                    bool canPay = opts.Any(o => o.Type == "energy" || o.Type == "wild") ||
                                  opts.Sum(o => o.Value) >= 2;
                    if (!canPay) return false;
                }
            }
            if (c.Def.Kind == CardType.Support && c.Exhausted && W94UndermineSupportInPlay)
            {
                using (As(payer ?? Active))
                    if (!BuildPaymentOptions(null).Any(o => o.Value > 0)) return false;
            }
            return true;
        }

        /// <summary>
        /// 정리1A A4 — 준비하라(01069·17016) 공용 처리. 원문 "Ready an ally"라 전 플레이어
        /// 동료가 후보이고, 이미 준비된 동료도 무효 준비 용도로 후보에 남는다. 소진 동료 중
        /// 준비 금지·추가 비용을 낼 수 없는 동료는 유효 대상이 아니다. 후보가 1명이어도
        /// 자동 선택하지 않고 항상 선택창을 띄우며, 해결 전 취소하면 플레이가 롤백된다
        /// (PickCharacter의 AbortPlayIfCanceled).
        /// </summary>
        public void ResolveGetReady()
        {
            var allies = AllPlay.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.FaceDown &&
                                            (!c.Exhausted || CanBeReadied(c))).ToList();
            if (allies.Count == 0) { Say("준비하라: 준비시킬 동료가 없습니다."); return; }
            Card target = PickCharacter("준비하라 — 준비시킬 동료", allies);
            if (target == null) return;
            if (TryReady(target, "준비하라"))
            {
                Say($"준비하라: {Josa.Iga(target.Name)} 준비됩니다.");
                Ui.Animate(AnimKind.Banner, null, "준비!");
            }
        }

        /// <summary>
        /// 준비 + 24027 추가 비용. 비용을 내지 못하면 false(준비되지 않는다).
        /// 웨이브4 확인 필요 1 — payer는 준비시키는 플레이어다(기본 Active). 다른 플레이어의
        /// 캐릭터를 준비시키면 미스터 피어 비용은 준비시키는 쪽이 낸다. 준비 금지 판정은
        /// 대상 조종자 기준으로 본다.
        /// </summary>
        public bool TryReady(Card c, string reason, PlayerState payer = null, bool extraCostAlreadyPaid = false)
        {
            if (c == null) return false;
            PlayerState owner = ControllerOf(c) ?? Active;
            using (As(owner))
            {
                // 구간22 재검수 C P3 — 카드 자체 준비 금지 플래그(14024·55035 등)도
                // 표준 절차에서 막는다. 전에는 Exhausted 세터가 대입만 조용히 막아
                // TryReady가 성공(true)으로 돌아가 호출자가 거짓 성공 로그를 남겼다.
                if (c.Exhausted && (c.CannotReady || c.CannotReadyLocked))
                { Say($"{Josa.Eun(c.Name)} 준비될 수 없습니다."); return false; }
                // v3.15.10 — 14024 속도에 대한 갈망: 다음 턴이 끝날 때까지 아이덴티티를 준비시킬 수 없다.
                if (c == Identity && V192CannotReadyIdentity()) return false;
                // 구간4 — 꽁꽁 묶인(02048): 카드 효과로도 준비될 수 없다.
                if (c == Identity && TiedUpInPlay) { Say($"{Josa.Eun(c.Name)} 꽁꽁 묶인 때문에 준비될 수 없습니다."); return false; }
                // v3.15.10 — 11016 시간 속에 얼어붙다: 준비하려 할 때 대신 카드를 버린다(카드 효과 준비에도 적용).
                if (c == Identity && V192FrozenInTime()) return false;
                // v3.15.12 — 21159 부자연스러운 폭풍: 플레이어 카드 효과로는 준비될 수 없다(자연 준비는 허용).
                if (MtsBlocksPlayerReady(c)) return false;
                // 웨이브4 재검사 D — 21158 얼어붙음: 장착된 아이덴티티는 어떤 효과로도
                // 준비될 수 없다(전에는 자연 준비만 막고 카드 효과 준비는 통과했다).
                if (MtsCannotReady(c)) { Say($"{Josa.Eun(c.Name)} " + (c.Attachments.Any(a => a.Def != null && a.Def.Code == "21158" && !IsTextBlanked(a)) ? "얼어붙음" : "속박") + " 때문에 준비될 수 없습니다."); return false; }
                // 웨이브5 재검사(28021) — 세상의 무게가 있는 동안 슈퍼노바 헬멧은 준비될 수 없다.
                if (W5FCannotReady(c)) { Say($"{Josa.Eun(c.Name)} 준비될 수 없습니다. (세상의 무게)"); return false; }
                // 웨이브5 재검사 D — 27170 공모의 망상: 카드 효과로도 준비시킬 수 없다.
                if (SmCannotReady(c)) { Say($"{Josa.Eun(c.Name)} 공모의 망상 때문에 준비될 수 없습니다."); return false; }
                // Wave 11 구간 C — 단독 인터뷰(60157): [[데일리 뷰글]] 서포트는 준비될 수 없다.
                if (W113SupportCannotReady(c)) { Say($"{Josa.Eun(c.Name)} 단독 인터뷰 때문에 준비될 수 없습니다."); return false; }
                // 2026-12-15 의무 감사 — 꾸며낸 드라마·불화의 씨앗은 효과 준비도 막는다.
                if (W72CannotReady(c)) { Say($"{Josa.Eun(c.Name)} 준비될 수 없습니다. (꾸며낸 드라마·불화의 씨앗)"); return false; }
                // 웨이브7 검수(44) — 44032 입담 좋은 용병: 그 플레이어의 동료는 준비될 수 없다.
                if (c.Def != null && c.Def.Kind == CardType.Ally && Play.Any(x => x.Def != null && x.Def.Code == "44032"))
                { Say($"{Josa.Eun(c.Name)} 입담 좋은 용병 때문에 준비될 수 없습니다."); return false; }
                // 구간62 A2 — 전력 고갈(60080): 카드 효과로 준비되는 업그레이드도
                // 강제 난입 대상이다(자원을 안 내면 준비되지 않는다).
                if (!W112UpgradeReadyAllowed(c)) return false;
            }
            using (As(payer ?? Active))
            {
                if (!extraCostAlreadyPaid && !ReadyExtraCost(c, reason)) return false;
            }
            bool wasExhausted = c.Exhausted;
            c.Exhausted = false;
            if (c == owner.Identity)
            {
                using (As(owner)) OfferFrictionResistance(wasExhausted);
            }
            return true;
        }

        /// <summary>
        /// 14009 마찰 저항 — "<b>Hero Response:</b> After you ready Quicksilver, ready this card."
        /// 웨이브2 결정(42): TryReady 를 거치지 않고 Identity.Exhausted 를 직접 푸는 준비
        /// 효과(필사의 방어·불굴의 정신·전투의 분노 등 범용 준비)에서도 반응이 발동하게,
        /// 그런 지점들이 준비 직후 이 훅을 부른다. wasExhausted 는 준비 전 소진 여부다
        /// (이미 준비돼 있었으면 "준비시킨 뒤"가 아니다).
        /// </summary>
        public void OfferFrictionResistance(bool wasExhausted)
        {
            if (!wasExhausted || Identity == null || Identity.Exhausted) return;
            if (Form != Form.Hero || !HeroIs("14001a") || GameEnded) return;
            // 구간13 재검수 — 사본마다 각자 Hero Response라 소진한 사본을 전부 묻는다.
            foreach (Card fr in Play.Where(x => x.Def != null && x.Def.Code == "14009" && x.Exhausted && !x.FaceDown && !IsTextBlanked(x)).ToList())
            {
                if (GameEnded) break;
                var p = new ChoicePrompt
                {
                    Title = "마찰 저항",
                    Message = "퀵실버를 준비시켰습니다. 마찰 저항 반응으로 이 카드도 준비시킬까요?",
                    PreviewCode = "14009",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("준비시킨다", fr);
                if (Choose(p) == 0 && Play.Contains(fr) && fr.Exhausted)
                {
                    // 구간22 재검수 C P3 — 준비 표준 절차(TryReady): 준비 차단·추가 비용을
                    // 거친다. 원문은 선택 히어로 반응이라 차단·추가 비용 거부로 준비가
                    // 안 되면 그 반응 창은 지나간 것으로 보고(제한 횟수는 없음) 성공
                    // 로그를 남기지 않는다. 사본마다 각자 반응이라 다음 사본은 계속 묻는다.
                    if (TryReady(fr, "마찰 저항", ControllerOf(fr) ?? Active))
                    {
                        Say("마찰 저항: 퀵실버를 준비시켜 이 카드도 준비됩니다.");
                        Ui.Refresh();
                    }
                }
            }
        }

        // ══════════════════════════════════════════════ 29035 핀포인트

        /// <summary>
        /// 29035 핀포인트 — 플레이 영역의 플레이어 카드가 버려지려 할 때, 핀포인트를 소진해
        /// 그 카드를 소유자의 덱에 섞어 넣는다. 처리했으면 true(카드는 버려지지 않는다).
        /// </summary>
        public bool PinpointInterrupt(Card leaving)
        {
            if (leaving == null || leaving.Def == null) return false;
            if (leaving == Identity || leaving.Def.Code == "29035") return false;
            if (leaving.Def.Permanent) return false;   // 영속 카드는 플레이를 떠나지 않는다
            if (leaving.Def.Faction == Faction.Encounter || IsCampaignAllyCard(leaving.Def)) return false;
            if (GameEnded) return false;
            // 웨이브5 재검사 — 히어로 난입이라 조종 플레이어가 히어로 형태일 때만, 다른 플레이어의 핀포인트도 가능.
            Card pin = null;
            foreach (PlayerState pl in PlayersInPlayerOrder())
            {
                if (pl.Defeated || pl.Form != Form.Hero) continue;
                pin = pl.Play.FirstOrDefault(c => c.Def.Code == "29035" && !c.Exhausted && !IsTextBlanked(c));
                if (pin != null) break;
            }
            if (pin == null) return false;
            var p = new ChoicePrompt
            {
                Title = "핀포인트",
                Message = $"{Josa.Iga(leaving.Name)} 버려지려 합니다. 핀포인트를 소진해 덱에 섞어 넣을까요?",
                PreviewCode = "29035",
                CancelLabel = "넘어간다"
            };
            p.Add("소진 — 덱에 섞는다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return false;
            pin.Exhausted = true;
            if (leaving.Host != null) { leaving.Host.Attachments.Remove(leaving); leaving.Host = null; }
            foreach (Card a in leaving.Attachments.ToList()) DiscardFromPlay(a, "핀포인트");
            leaving.Attachments.Clear();
            foreach (PlayerState pl in Players) pl.Play.Remove(leaving);
            PlayerState owner = leaving.Owner ?? PlayerOf(leaving) ?? Active;
            ResetCard(leaving);
            leaving.Zone = Zone.Deck;
            owner.Deck.Add(leaving);
            Shuffle(owner.Deck);
            Say($"핀포인트: {Josa.Eul(leaving.Name)} 소유자의 덱에 섞어 넣습니다.");
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 27131 흔한 범죄자 — 일상 행동

        /// <summary>27131 흔한 범죄자의 일상 행동(하수인 클릭).</summary>
        public bool V35AlterEgoMinionAction(Card c)
        {
            if (c == null || c.Def == null || c.Def.Code != "27131") return false;
            if (Form != Form.AlterEgo)
            {
                Say("흔한 범죄자의 일상 행동은 일상 형태에서만 사용할 수 있습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            if (!Minions.Contains(c))
            {
                Say("흔한 범죄자가 플레이 영역에 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var phys = BuildPaymentOptions(null).Where(o => o.Type == "physical" || o.Type == "wild").ToList();
            if (phys.Count == 0)
            {
                Say("흔한 범죄자: [physical] 자원이 없습니다.");
                Ui.Sound(SoundKind.Deny);
                return true;
            }
            var req = new PaymentRequest
            {
                Title = "흔한 범죄자",
                Message = "[physical] 자원 1개를 소비합니다.",
                Card = c.Def,
                Cost = 1,
                RequireMix = "p",
                CancelLabel = "취소"
            };
            req.Options.AddRange(phys);
            PaymentResult pay = Ui.Pay(req);
            if (pay == null || pay.Cancelled || !PaymentMeets(req, pay))
            {
                Say("흔한 범죄자: 취소합니다.");
                return true;
            }
            ApplyPayment(pay, 1);
            Say("흔한 범죄자: 피해 3점");
            Ui.Animate(AnimKind.HeroStrike, c.Uid, "3");
            Ui.Pause(200);
            bool wasInPlay = Minions.Contains(c);
            DealDamage(c, 3, false, "흔한 범죄자", true);
            if (wasInPlay && !Minions.Contains(c))
            {
                var p = new ChoicePrompt
                {
                    Title = "흔한 범죄자",
                    PreviewCode = "27131",
                    Cancelable = false
                };
                p.Add("카드 1장을 뽑는다");
                p.Add("부가 음모에서 위협 3을 제거한다");
                if (Choose(p) == 0)
                {
                    DrawToHand(1);
                }
                else
                {
                    // 웨이브5 재검사 C — 위협을 제거할 부가 음모는 플레이어가 고른다.
                    var cands = VisibleSideSchemes().Where(s => s.Threat > 0).ToList(); // 구간11 재검수 B: 3B 제외
                    if (cands.Count == 0) Say("흔한 범죄자: 위협이 있는 부가 음모가 없습니다.");
                    else if (cands.Count == 1) RemoveThreat(cands[0], 3, "흔한 범죄자");
                    else
                    {
                        var pp = new ChoicePrompt { Title = "흔한 범죄자", Message = "위협 3을 제거할 부가 음모를 고르세요.", PreviewCode = "27131", Cancelable = false };
                        foreach (Card s2 in cands) pp.Add($"{s2.Name} (위협 {s2.Threat})", s2);
                        int pick = Choose(pp);
                        Card sch = (pick >= 0 && pick < pp.Options.Count) ? pp.Options[pick].Tag as Card : cands[0];
                        if (sch != null) RemoveThreat(sch, 3, "흔한 범죄자");
                    }
                }
            }
            Ui.Refresh();
            return true;
        }

        // ══════════════════════════════════════════════ 28012 반응 창

        /// <summary>
        /// 히어로 기본 공격이 끝난 뒤 — 되치기(28012) 반응 창을 연다.
        /// 웨이브5 검수 — 적을 추적하다(28011)는 기본 공격만이 아니라 모든 히어로 공격으로
        /// 격파했을 때 열려야 하므로 공용 격파 반응 큐(OfferChaseThemDown)로 옮겼다.
        /// 여기서 또 제시하면 같은 격파에 두 번 묻는다. defeatedEnemy 는 호출부 호환용으로 남긴다.
        /// </summary>
        public void V35OfferAttackResponses(bool defeatedEnemy)
        {
            if (GameEnded || Form != Form.Hero) return;
            W5FOfferPitchback();
        }

        // ══════════════════════════════════════════════ 31015 스파이더맨 누아르

        /// <summary>배반 카드를 해결한 뒤 — 31015 스파이더맨 누아르에게 뒷면으로 장착한다(최대 3장).</summary>
        public void V35AfterTreacheryResolved(Card treachery)
        {
            if (treachery == null || GameEnded) return;
            // 웨이브5 재검사 — 반응에 히어로 형태 제한이 없다.
            Card noir = Play.FirstOrDefault(c => c.Def.Code == "31015" && !IsTextBlanked(c));
            if (noir == null) return;
            bool otherWeb = HasTrait(Identity, "Web-Warrior") ||
                Play.Any(c => c != noir && HasTrait(c, "Web-Warrior"));
            if (!otherWeb) return;
            if (noir.Attachments.Count(a => a.FaceDown) >= 3)
            {
                Say("스파이더맨 누아르: 뒷면 카드가 이미 3장입니다.");
                return;
            }
            var p = new ChoicePrompt
            {
                Title = "스파이더맨 누아르",
                Message = $"{Josa.Eul(treachery.Name)} 누아르에게 뒷면으로 장착할까요? (최대 3장)",
                PreviewCode = "31015",
                CancelLabel = "넘어간다"
            };
            p.Add("장착한다");
            p.Add("넘어간다");
            if (Choose(p) != 0) return;
            Zone z = treachery.Zone;
            if (EncounterDiscard.Contains(treachery)) EncounterDiscard.Remove(treachery);
            if (EncounterDeck.Contains(treachery)) EncounterDeck.Remove(treachery);
            treachery.Zone = Zone.Play;
            treachery.FaceDown = true;
            treachery.Host = noir;
            noir.Attachments.Add(treachery);
            Say($"스파이더맨 누아르: {Josa.Eul(treachery.Name)} 뒷면으로 장착합니다. (X = {noir.Attachments.Count(a => a.FaceDown)})");
            RecalcIdentity();
            Ui.Refresh();
        }

        /// <summary>누아르에게 뒷면으로 장착된 카드 수(X).</summary>
        public int V35NoirX(Card noir)
        {
            if (noir == null || noir.Attachments == null) return 0;
            return noir.Attachments.Count(a => a.FaceDown);
        }
    }
}
