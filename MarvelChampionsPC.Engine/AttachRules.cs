using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 잔존 근사 15(2026-12-26) — 업그레이드를 동료에게 장착할 수 있는가 공용 판정.
    ///
    /// 출동 준비(45017)처럼 "그 동료에게 장착할 수 있는 업그레이드"를 찾는
    /// 탐색 카드가 쓴다. 종전 W82UpgradeCanAttachToAlly는 장착 문구의 특성만
    /// 봐서 다음을 놓쳤다:
    ///  · 플레이 제한 문구 — 명예 어벤져(03025) 등 "Play only if your identity
    ///    has the [[Avenger]] trait"는 아이덴티티 특성이 없으면 낼 수 없으므로
    ///    장착할 수도 없다. 기존 플레이 조건 표(RequiredPlayTrait)를 재사용한다.
    ///  · 이름 지정 장착 — 위대한 거미줄의 전사(30029)는 제목에 "Spider"가
    ///    있는 캐릭터에게만, 리더 지정(56131·56213·57034)은 동료가 아니라
    ///    리더 아이덴티티 전용이라 동료에게는 붙일 수 없다.
    ///  · 동료당 최대 1장 중복 — 같은 카드(제목 기준 재판 포함)가 이미 그
    ///    동료에게 붙어 있으면 안 되고, [[훈련]] 업그레이드는 동료당 1장이다.
    ///    덱마다 최대 1장(사이드킥 45015)·플레이어마다 최대 1장·고유 중복도
    ///    이미 플레이 영역에 있으면 낼 수 없어 제외한다.
    ///  · 장착 불가 동료 — 눈 클론(46003)·오딘(21139a)·로버트 켈리(32066)·
    ///    아자젤(48027)은 업그레이드를 장착할 수 없다.
    /// 장착 대상 종류는 HostPick 표를 우선하고, 표에 없는 카드(보호 훈련
    /// 32013·공격 훈련 32043·염동 방패 34007·알파 플라이트 신병 56135·
    /// 검은 띠 62037)는 원문 "Attach to …" 문구를 파싱한다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>
        /// 이 업그레이드를 이 동료에게 장착할 수 있는가.
        /// owner는 업그레이드를 낼 플레이어(플레이 제한·덱 제한 판정 기준,
        /// null이면 Active). 동료가 아직 플레이 영역에 없어도(덱·버린 더미
        /// 탐색) 인쇄 특성·제목으로 판정한다.
        /// </summary>
        public bool CanAttachUpgradeToAlly(Card ally, CardDef upgrade, PlayerState owner = null)
        {
            if (ally == null || ally.Def == null || upgrade == null) return false;
            if (ally.Def.Kind != CardType.Ally || upgrade.Kind != CardType.Upgrade) return false;
            owner = owner ?? Active;

            // 장착 불가 동료.
            if (W81CannotHaveUpgrades(ally) || MtsCannotHaveCardsAttached(ally)) return false;
            if (ally.Def.Code == "48027" && !IsTextBlanked(ally)) return false;   // 아자젤

            // 플레이 제한 문구 — 낼 수 없으면 장착할 수도 없다.
            if (owner != null)
            {
                using (As(owner))
                {
                    if (PlayTraitConditionBlock(upgrade) != null) return false;
                }
                // 플레이어마다 최대 1장 — 이미 조종 중이면 낼 수 없다.
                if (upgrade.MaxOnePerPlayer && PlayerHasMaxOneTitle(owner, upgrade)) return false;
            }
            // 고유 — 같은 제목이 이미 플레이 영역에 있으면 낼 수 없다.
            if (upgrade.Unique && UniqueTitleInPlay(upgrade)) return false;
            // 덱마다 최대 1장(사이드킥 45015) — 이미 플레이 영역에 있으면 안 된다.
            if (upgrade.Code == "45015" && AllPlay.Any(c => c != null && c.Def != null &&
                    (c.Def.Code == "45015" ||
                     c.Attachments.Any(a => a.Def != null && a.Def.Code == "45015"))))
                return false;

            // 동료당 최대 1장 중복 — 같은 제목(재판 포함)이 이미 붙어 있으면 안 된다.
            // 제한 문구가 없는 카드(밤비노 54018·부국장 54033)는 겹쳐 붙일 수 있다.
            string text = upgrade.TextEn ?? "";
            bool perAllyLimit = Regex.IsMatch(text,
                @"(?i)(max(?:imum)?|limit) 1 (?:\[\[[^\]]+\]\] )?(?:upgrade )?per (ally|character)");
            if (perAllyLimit && ally.Attachments.Any(a => a.Def != null &&
                    string.Equals(a.Def.En, upgrade.En, StringComparison.OrdinalIgnoreCase)))
                return false;
            // [[훈련]] 업그레이드는 동료당 1장(보호·공격·데인저 룸·임무 훈련).
            if (HasTraitForDef(upgrade, "Training") &&
                ally.Attachments.Any(a => a.Def != null && HasTrait(a, "Training")))
                return false;

            // 이름 지정 — 위대한 거미줄의 전사(30029)는 제목에 Spider가 있어야 한다.
            if (upgrade.Code == "30029")
                return (ally.Def.En ?? "").IndexOf("Spider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       (ally.Def.Ko ?? "").Contains("스파이더");

            var rule = Cards.CardLookup.HostPick(upgrade.Code);
            if (rule != null)
            {
                switch (rule.Kind)
                {
                    case Cards.CardLookup.HostPickKind.Ally:
                    case Cards.CardLookup.HostPickKind.SuitAlly:
                    case Cards.CardLookup.HostPickKind.Character:
                        // 캐릭터 장착은 동료도 대상이다. 특성 제한(윙맨 [[비행]]·
                        // 밤비노/보조 무기 [[S.H.I.E.L.D.]])은 원문으로 본다.
                        return AttachTraitRequirementMet(ally, text);
                    case Cards.CardLookup.HostPickKind.AvengerAlly:
                        return HasTrait(ally, "Avenger");
                    case Cards.CardLookup.HostPickKind.GuardianAlly:
                        return HasTrait(ally, "Guardian");
                    case Cards.CardLookup.HostPickKind.XMenTrainingAlly:
                        return HasTrait(ally, "X-Men");
                    case Cards.CardLookup.HostPickKind.XForceAlly:
                        return HasTrait(ally, "X-Force") || HasTrait(ally, "X-Men");
                    case Cards.CardLookup.HostPickKind.IdentityAlly:
                        return DeckRules.IsIdentitySpecific(ally.Def);
                    default:
                        return false;   // 적·하수인·음모 장착은 동료에게 붙일 수 없다
                }
            }

            // 표에 없는 카드 — 원문 "Attach to …" 문구를 파싱한다.
            Match m = Regex.Match(text, @"(?i)attach to ([^.]{0,90})");
            if (!m.Success) return false;
            string head = m.Groups[1].Value.Trim();
            string lower = head.ToLowerInvariant();
            // 리더·아이덴티티·적·음모 지정은 동료 대상이 아니다.
            if (lower.Contains("leader") || lower.Contains("your hero") ||
                lower.Contains("your identity") || lower.Contains("enemy") ||
                lower.Contains("minion") || lower.Contains("scheme"))
                return false;
            if (!lower.Contains("ally") && !lower.Contains("character")) return false;
            return AttachTraitRequirementMet(ally, text);
        }

        /// <summary>
        /// 장착 문구의 [[특성]] 제한을 동료가 만족하는가.
        /// "[[X-Force]] or [[X-Men]]"처럼 대안이면 하나만 있어도 된다.
        /// </summary>
        private bool AttachTraitRequirementMet(Card ally, string textEn)
        {
            Match m = Regex.Match(textEn ?? "", @"(?i)attach to ([^.]{0,90})");
            if (!m.Success) return true;
            string head = m.Groups[1].Value;
            var traits = Regex.Matches(head, @"\[\[([^\]]+)\]\]")
                .Cast<Match>().Select(x => x.Groups[1].Value.Trim())
                .Where(t => t.Length > 0).ToList();
            if (traits.Count == 0) return true;
            if (head.IndexOf(" or ", StringComparison.OrdinalIgnoreCase) >= 0)
                return traits.Any(t => HasTrait(ally, t));
            return traits.All(t => HasTrait(ally, t));
        }

        /// <summary>같은 제목의 고유 카드가 이미 플레이 영역(장착 포함)에 있는가.</summary>
        private bool UniqueTitleInPlay(CardDef def)
        {
            bool Same(Card c) => c != null && c.Def != null && c.Def.Unique &&
                string.Equals(c.Def.En, def.En, StringComparison.OrdinalIgnoreCase);
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                if (Same(p.Identity)) return true;
                if (p.Identity != null && p.Identity.Attachments.Any(Same)) return true;
                foreach (Card c in p.Play)
                {
                    if (Same(c) || c.Attachments.Any(Same)) return true;
                }
            }
            if (Villain != null && Villain.Attachments.Any(Same)) return true;
            if (Minions.Any(mn => mn.Attachments.Any(Same))) return true;
            if (SideSchemes.Any(s => s.Attachments.Any(Same))) return true;
            return false;
        }
    }
}
