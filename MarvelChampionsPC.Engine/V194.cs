using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 위협 제거의 출처 — `RemoveThreat` 가 받아 전세 역전(15015)의 '당신의 히어로가 저지했는가'를 가른다.
    /// 원작 문구가 "당신의 **히어로**가 저지해 음모의 위협을 모두 제거한 뒤"이므로 히어로 저지만 반응한다.
    /// </summary>
    public enum ThreatRemovalSource
    {
        /// <summary>저지가 아닌 제거 — 음모 직접 격파 · 서포트/업그레이드의 일반 능력(저지 아이콘 없음) ·
        /// 공격·격파의 부수 효과. 전세 역전은 반응하지 않는다.</summary>
        Direct,
        /// <summary>당신의 히어로가 수행한 저지 — 기본 저지와 (저지) 아이콘이 붙은 히어로 이벤트/능력.
        /// 전세 역전이 반응하는 유일한 출처다.</summary>
        HeroThwart,
        /// <summary>동료가 수행한 저지 — 히어로가 저지한 것이 아니므로 전세 역전은 반응하지 않는다.</summary>
        AllyThwart,
        /// <summary>
        /// v3.8.4 — 조우 카드·빌런·시나리오 효과가 제거한 위협.
        /// 원작 RRG: 위기 아이콘은 "플레이어 카드로는 메인 음모의 위협을 제거할 수 없다"만 막고
        /// **조우 카드의 능력은 영향을 받지 않는다**. 그래서 이 출처는 위기 차단을 받지 않는다.
        /// (조우 카드가 해결되는 동안에는 <c>Game.InEncounterEffect</c> 가 자동으로 서므로,
        ///  출처를 넘기지 않는 옛 호출부도 조우 효과로 판정된다.)
        /// </summary>
        Encounter
    }

    /// <summary>
    /// v1.9.4 — 완성도 보강(새 카드 없음 · 918장 그대로).
    ///  · 피에트로 막시모프(14001b) 이미지 — 영웅·일상 이미지 예외 해제(카드 규칙 검사가 전수로 본다).
    ///  · 정전기 갑옷(10031) — 히어로가 공격을 방어한 뒤, 공격한 적에게 피해 1 (기술 절도 12026 이면 본문 무효).
    ///  · 강화 슈트(12018) — 장착한 동료의 최대 체력 +2 (필드를 떠나거나 부착이 풀리면 원래대로).
    ///  · 전세 역전(15015) — 원작 문구대로 **당신의 히어로가 저지해**(기본 저지 · (저지) 히어로 이벤트/능력)
    ///    음모의 위협을 모두 제거했을 때만 반응한다. 동료 저지·저지가 아닌 직접 제거·음모 격파에는 창이 뜨지 않는다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 정전기 갑옷 (10031)

        /// <summary>정전기 갑옷(10031)이 본문을 살린 채 플레이 영역에 있는가.</summary>
        public Card ElectrostaticArmorInPlay
        {
            get
            {
                return Play.FirstOrDefault(c => c != null && c.Def.Code == "10031" && !IsTextBlanked(c));
            }
        }

        /// <summary>
        /// 정전기 갑옷(10031) — 히어로가 공격을 방어한 뒤, 공격한 캐릭터에게 피해 1.
        /// (반응 카드 · 소진 없음 · 매 공격마다. 기술 절도(12026)가 깔리면 [[기술]] 카드라 본문이 무효다.)
        /// </summary>
        public ReactionOffer V194ElectrostaticArmorOffer(Card attacker, string source)
        {
            // 한 번의 방어에 한 번만 쓴다 — RunReactions 가 쓸 수 있는 카드를 반복해 묻기 때문에
            // 소진이 없는 이 업그레이드는 '사용됨' 표시가 없으면 같은 방어에서 계속 피해를 준다.
            bool used = false;
            return new ReactionOffer
            {
                Name = "정전기 갑옷",
                Label = (attacker != null ? attacker.Name : "공격한 적") + "에게 피해 1",
                Detail = "정전기 갑옷 (필드)",
                Code = "10031",
                Title = "정전기 갑옷",
                MessageOf = () => attacker == null
                    ? "방어했습니다. 공격한 적에게 피해 1을 줄까요?"
                    : $"{Josa.Eul(source)} 방어했습니다. {attacker.Name}에게 피해 1을 줄까요?",
                Available = () => !used && !GameEnded && attacker != null && Enemies.Contains(attacker) &&
                                   ElectrostaticArmorInPlay != null,
                Use = () =>
                {
                    if (used || GameEnded || attacker == null || !Enemies.Contains(attacker)) return false;
                    if (ElectrostaticArmorInPlay == null) return false;
                    used = true;
                    Say($"정전기 갑옷: {attacker.Name}에게 피해 1");
                    Ui.Animate(AnimKind.HeroStrike, attacker.Uid, "1");
                    Ui.Pause(180);
                    DealDamage(attacker, 1, false, "정전기 갑옷");
                    return true;
                }
            };
        }

        // ══════════════════════════════════════════════ 강화 슈트 (12018)

        /// <summary>강화 슈트(12018)를 아직 붙이지 않은 동료가 있는가 — 비용을 내기 전에 막는 데 쓴다.</summary>
        public bool V194CanHostReinforcedSuit
        {
            get
            {
                // 다른 플레이어 동료에게도 장착할 수 있고, 본문이 무효인 기존 슈트는
                // '동료당 최대 1장' 제한을 만들지 않는다.
                return Players.Any(p => !p.Defeated && p.Play.Any(c => c != null && c.Def.Kind == CardType.Ally &&
                                     !c.Attachments.Any(a => a.Def != null && a.Def.Code == "12018" && !IsTextBlanked(a))));
            }
        }

        /// <summary>장착된 강화 슈트의 최대 체력 보정(동료당 최대 1장).</summary>
        public int V194ReinforcedSuitBonus(Card ally)
        {
            if (ally == null) return 0;
            // 전수조사 구간12 — 기술 절도(12026)로 본문이 무효면 +2 체력도 꺼진다.
            return ally.Attachments.Count(a => a.Def != null && a.Def.Code == "12018" && !IsTextBlanked(a)) * 2;
        }

        // ══════════════════════════════════════════════ 전세 역전 (15015)

        /// <summary>전세 역전의 반응 창을 여는 중인가 — 창 안에서 다시 창이 열리지 않게 한다.</summary>
        private bool _v194InTotalDomination;

        /// <summary>
        /// 전세 역전(15015) — 당신의 히어로가 저지해 음모의 위협을 모두 제거했을 때의 반응 창.
        /// 위협 제거 공통 경로(`RemoveThreat`)가 출처(`via`)를 달고 부른다.
        /// **히어로가 수행한 저지(HeroThwart)만** 반응한다 — 동료 저지(AllyThwart)·저지가 아닌 제거/격파(Direct)는
        /// 원작 문구("당신의 히어로가 저지해")에 맞지 않으므로 창이 뜨지 않는다.
        /// 위협이 이미 0이면 다시 부르지 않으므로 창이 두 번 뜨지 않는다.
        /// </summary>
        public void V194OfferTotalDomination(Card scheme, string source, ThreatRemovalSource via)
        {
            if (via != ThreatRemovalSource.HeroThwart) return;
            if (GameEnded || scheme == null || _v194InTotalDomination) return;
            if (SchemeThreatOf(scheme) > 0) return;
            if (Hand.All(c => c.Def.Code != "15015")) return;
            _v194InTotalDomination = true;
            try
            {
                V193OfferTotalDomination(scheme);
            }
            finally
            {
                _v194InTotalDomination = false;
            }
        }
    }
}
