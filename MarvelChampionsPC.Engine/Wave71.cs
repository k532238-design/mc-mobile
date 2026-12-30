using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.0 (Wave 7-1) — 넥스트 에볼루션: 케이블 · 도미노 · 플레이어 부가 음모.
    ///
    ///  · <b>플레이어 부가 음모</b>(RRG 1.8 · NE 룰북): 플레이어가 자기 턴에 비용을 지불하고 내며,
    ///    메인 음모 옆(빌런 플레이 영역)에 놓인다. 시작 위협은 인쇄값. 플레이어 부가 음모 한도는
    ///    1~2인 1장 · 3~4인 2장이며 넘으면 첫 번째 플레이어가 버린다(격파가 아니다).
    ///    위협이 0이 되면 격파되고, 승리 X 가 있으면 승리 영역, 없으면 소유자의 버린 더미로 간다.
    ///    "음모/부가 음모"를 가리키는 규칙은 플레이어 부가 음모에도 적용된다.
    ///  · 케이블: 부가 음모를 격파한 뒤 준비(단계당 1회). 네이선 서머스의 병사 X 셋업.
    ///    테크노바이러스 정화가 승리 영역에 있으면 사이오닉 특성 +1/+1/+1.
    ///  · 도미노: 덱 맨 위에서 버린 카드의 [wild] 아이콘을 2개로 센다. 형태에 따라 교환 능력.
    ///
    /// 카드별 효과는 Wave71Cards.cs, 등록은 Cards/Handlers/Wave71Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 판정

        public bool IsNextEvolHero => HeroDeck != null && HeroDeck.Pack == "next_evol";
        public bool IsCableHero => HeroDef != null && HeroDef.Code == "40001a";
        public bool IsDominoHero => HeroDef != null && HeroDef.Code == "40037a";

        /// <summary>이 플레이어의 아이덴티티가 케이블(히어로·일상)인가.</summary>
        public bool W71IsCablePlayer(PlayerState p)
        {
            if (p == null) return false;
            return (p.HeroDef != null && p.HeroDef.Code == "40001a") ||
                   (p.AlterDef != null && p.AlterDef.Code == "40001b");
        }

        /// <summary>승리 영역의 부가 음모 수 (플레이어 부가 음모 + 조우 부가 음모).</summary>
        public int W71VictorySideSchemeCount
        {
            get
            {
                int n = 0;
                foreach (Card c in VictoryDisplay)
                    if (c != null && c.Def != null &&
                        (c.Def.Kind == CardType.SideScheme || c.Def.Kind == CardType.PlayerSideScheme)) n++;
                return n;
            }
        }

        /// <summary>테크노바이러스 정화(40006)가 승리 영역에 있는가.</summary>
        public bool W71TechnoPurgeInVictory =>
            VictoryDisplay.Any(c => c != null && c.Def != null && c.Def.Code == "40006");

        public int W71HeroThwBonus(PlayerState p) => W71IsCablePlayer(p) && W71TechnoPurgeInVictory ? 1 : 0;
        public int W71HeroAtkBonus(PlayerState p) => W71IsCablePlayer(p) && W71TechnoPurgeInVictory ? 1 : 0;
        public int W71HeroDefBonus(PlayerState p) => W71IsCablePlayer(p) && W71TechnoPurgeInVictory ? 1 : 0;

        /// <summary>케이블·네이선 서머스가 [[사이오닉]]을 얻는가(정화가 승리 영역에 있을 때).</summary>
        public bool W71CablePsionicGrant(Card c)
        {
            if (!W71TechnoPurgeInVictory || c == null || c.Def == null) return false;
            return c.Def.Code == "40001a" || c.Def.Code == "40001b";
        }

        // ══════════════════════════════════════════════ 플레이어 부가 음모

        /// <summary>플레이 영역의 플레이어 부가 음모.</summary>
        public IEnumerable<Card> W71PlayerSideSchemes =>
            SideSchemes.Where(s => s != null && s.Def != null && s.Def.Kind == CardType.PlayerSideScheme &&
                                   s.Def.Set != "next_evol_campaign" && !W114PssExempt(s));   // v3.16.1 — 캠페인 부가 음모는 한도 제외 · Wave 11 구간 D — 조각 모음(61007) 한도 제외

        /// <summary>플레이어 부가 음모 한도 — 시작 인원이 1~2명이면 1, 3~4명이면 2.</summary>
        public int W71PssLimit => PlayerCount >= 3 ? 2 : 1;

        /// <summary>손에서 플레이어 부가 음모를 낸다(비용은 PlayCard 가 이미 지불했다).</summary>
        public void W71PlayPlayerSideScheme(Card card)
        {
            if (card == null || card.Def == null) return;
            RemoveCardFromAllZones(card);   // 봇 검수 — 손패/플레이 목록 잔재 제거
            card.FaceDown = false;
            card.Zone = Zone.Play;
            card.Owner = Active;
            InitEntryCounters(card);
            card.Threat = SideSchemeBaseThreat(card) + SideSchemeHinderThreat(card);   // 웨이브7 검수 — 인당 시작 위협 · Wave 11 구간 D — 플레이어 부가 음모 방해 가산(61029 등)
            SideSchemes.Add(card);
            Say($"{card.Name} 플레이 (플레이어 부가 음모, 위협 {card.Threat}/{SideSchemeBaseThreat(card)})");
            Ui.Animate(AnimKind.Banner, null, card.Def.Ko + " 등장!");
            Ui.Sound(SoundKind.PlayCard);
            W71EnforcePssLimit();
            Ui.Refresh();
        }

        /// <summary>한도를 넘은 플레이어 부가 음모를 첫 번째 플레이어가 버린다(격파가 아니다).</summary>
        public void W71EnforcePssLimit()
        {
            int guard = 0;
            while (!GameEnded && W71PlayerSideSchemes.Count() > W71PssLimit && guard++ < 8)
            {
                var list = W71PlayerSideSchemes.ToList();
                // 웨이브7 검수(40001~40070) — 한도 초과로 버릴 카드는 첫 번째 플레이어가 고른다.
                PlayerState first = Players.Count > 0
                    ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))] : Active;
                Card drop;
                using (As(first))
                    drop = list.Count == 1
                        ? list[0]
                        : PickSchemeList("플레이어 부가 음모 한도 초과", list);
                if (drop == null) drop = list[list.Count - 1];
                Say($"플레이어 부가 음모 한도({W71PssLimit}장)를 넘어 {Josa.QEul(drop.Name)} 버립니다. (격파 아님)");
                W71DiscardPss(drop);
            }
        }

        /// <summary>
        /// 웨이브7 검수 — 플레이어 부가 음모가 플레이를 떠날 때 장착물(감시·의무 등)을 버린다.
        /// 전에는 장착물이 음모에 붙은 채 버린 더미/승리 영역으로 따라갔다.
        /// </summary>
        public void W71DiscardSchemeAttachments(Card scheme)
        {
            if (scheme == null) return;
            foreach (Card a in scheme.Attachments.ToList())
            {
                scheme.Attachments.Remove(a);
                a.Host = null;
                PlayerState owner = a.Owner != null && Players.Contains(a.Owner) ? a.Owner : Active;
                using (As(owner)) DiscardFromPlay(a, scheme.Name);
            }
            scheme.Attachments.Clear();
        }

        /// <summary>플레이어 부가 음모를 소유자의 버린 더미로 보낸다(격파 아님).</summary>
        public void W71DiscardPss(Card scheme)
        {
            if (scheme == null) return;
            W71DiscardSchemeAttachments(scheme);
            SideSchemes.Remove(scheme);
            PlayerState owner = scheme.Owner != null && Players.Contains(scheme.Owner) ? scheme.Owner : Active;
            ResetCard(scheme);
            scheme.Zone = Zone.Discard;
            if (owner != null) owner.Discard.Add(scheme);
            else Discard.Add(scheme);
            Ui.Refresh();
        }

        /// <summary>플레이어 부가 음모 격파 — '격파될 때' 보상을 해결한 뒤 승리 영역/버린 더미로.</summary>
        public void W71CompletePlayerSideScheme(Card scheme, PlayerState credit)
        {
            Say($"플레이어 부가 음모 '{scheme.Name}' 격파!");
            Ui.Animate(AnimKind.Banner, null, "부가 음모 격파!");
            Ui.Sound(SoundKind.Win);
            W71PlayerSideSchemeReward(scheme, credit);   // '격파될 때' — 카드가 플레이를 떠나기 전에 해결
            if (GameEnded) return;
            V38TryChanceEncounter(scheme);   // 웨이브7 검수 — 우연한 만남(26034)이 붙은 플레이어 부가 음모도 격파 시 탐색
            W71DiscardSchemeAttachments(scheme);
            bool victory = W71HasVictoryKeyword(scheme.Def);
            PlayerState owner = scheme.Owner != null && Players.Contains(scheme.Owner) ? scheme.Owner : Active;
            RemoveCardFromAllZones(scheme);   // 봇 검수 — 플레이 목록 잔재까지 제거(의료 지원)
            ResetCard(scheme);
            scheme.FaceDown = false;
            if (victory)
            {
                scheme.Zone = Zone.Victory;
                VictoryDisplay.Add(scheme);
                Say($"{Josa.QEul(scheme.Name)} 승리 영역에 넣습니다. (승리 0)");
            }
            else
            {
                scheme.Zone = Zone.Discard;
                if (owner != null) owner.Discard.Add(scheme);
                else Discard.Add(scheme);
            }
            Ui.Refresh();
        }

        /// <summary>승리 X 가 인쇄된 카드인가.</summary>
        public static bool W71HasVictoryKeyword(CardDef d)
        {
            if (d == null) return false;
            string en = d.TextEn ?? "";
            if (en.IndexOf("Victory ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                en.IndexOf("Victory\r", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return (d.Text ?? "").StartsWith("승리", StringComparison.Ordinal);
        }

        /// <summary>하수인을 격파가 아닌 버리기로 플레이에서 제거한다(40054 경비 제거).</summary>
        public void W71DiscardMinionFromPlay(Card minion)
        {
            if (minion == null || !Minions.Contains(minion)) return;
            Minions.Remove(minion);
            // 구간41 E11 — 공용 조우 버림 경로를 타 사이버 개조(43031) 섞기·승리·수집품을 적용한다.
            ToEncounterDiscard(minion);
            // 구간51 A2 — 격파가 아닌 버리기로 플레이를 떠나도 더 래프트(51018) 반응 제시.
            if (!GameEnded) W95AfterMinionLeavesPlay(minion);
            Ui.Refresh();
        }

        /// <summary>플레이어 부가 음모의 '격파될 때' 보상.</summary>
        public void W71PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (scheme == null || scheme.Def == null) return;
            switch (scheme.Def.Code)
            {
                case "40006":   // 테크노바이러스 정화 — 고유 효과 없음(승리 영역에 있는 동안 지속)
                    break;
                case "40018":   // 지원군 호출 — 각 플레이어가 동료 1장을 찾아 놓는다
                    W71EachPlayerSearchPut("지원군 호출",
                        c => c.Def.Kind == CardType.Ally);
                    break;
                case "40019":   // 탄약 장전 — 비용 3 이하 [[무기]] 업그레이드
                    W71EachPlayerSearchPut("탄약 장전",
                        c => c.Def.Kind == CardType.Upgrade && HasTrait(c, "Weapon") && c.Def.Cost <= 3);
                    break;
                case "40020":   // 방어선 구축 — 각 아이덴티티에 강인함
                    foreach (PlayerState p in PlayersInPlayerOrder())
                    {
                        if (p.Defeated || p.Identity == null) continue;
                        using (As(p)) AddStatus(p.Identity, Status.Tough, "강인함");
                    }
                    Say("방어선 구축: 각 아이덴티티가 강인함 상태 카드를 얻습니다.");
                    break;
                case "40027":   // 지원 구축 — 비용 3 이하 서포트
                case "51026":   // Wave 9 — 지원 구축 재판
                    W71EachPlayerSearchPut("지원 구축",
                        c => c.Def.Kind == CardType.Support && c.Def.Cost <= 3);
                    break;
                case "40054":   // 경비 제거 — [[정예]]가 아닌 하수인 1명을 버린다
                {
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    using (As(p))
                    {
                        if (GameEnded) break;
                        var cands = Minions.Where(m => m != null && m.Def != null && !HasTrait(m, "Elite")).ToList();
                        if (cands.Count == 0) continue;
                        var prompt = new ChoicePrompt
                        {
                            Title = "경비 제거",
                            PreviewCode = "40054",
                            Message = "[[정예]]가 아닌 하수인 1명을 버릴 수 있습니다.",
                            CancelLabel = "넘어간다"
                        };
                        foreach (Card m in cands) prompt.Add(Josa.Eul(m.Name) + " 버린다", m, "하수인");
                        int pick = Choose(prompt);
                        if (pick < 0 || pick >= prompt.Options.Count) continue;
                        Card target = prompt.Options[pick].Tag as Card;
                        if (target == null) continue;
                        Say($"경비 제거: {Josa.Eul(target.Name)} 버립니다.");
                        // 웨이브7 검수(40054) — 원문은 "discard"다. 격파 반응·승리 처리를 타지 않는다.
                        W71DiscardMinionFromPlay(target);
                    }
                    break;
                }
                case "40059":   // 초능력 훈련 — 아이덴티티 전용 업그레이드
                    W71EachPlayerSearchPut("초능력 훈련",
                        c => c.Def.Kind == CardType.Upgrade && IsIdentitySpecificUpgrade(c.Def));
                    break;
                case "46018":   // Wave 8 — 압박 유지
                    W81KeepUpPressureDefeat();
                    break;
                default:
                    if (W111PlayerSideSchemeReward(scheme, credit)) break;  // Wave 11 — 감각 집중·긴장 완화·초능력 훈련
                    if (W114PlayerSideSchemeReward(scheme, credit)) break;  // Wave 11 구간 D — 제시카 존스 플레이어 부가 음모 보상
                    if (W116PlayerSideSchemeReward(scheme, credit)) break;  // Wave 11 구간 F — 이중 배신(63034) 연결 카드 섞기
                    if (W96PlayerSideSchemeReward(scheme, credit)) break;   // Wave 9 — 특종을 잡아라(52005)
                    if (W84PlayerSideSchemeReward(scheme, credit)) break;   // v3.16.11 — 쇼핑 삼매경 · 제너레이션 X · 어스토니싱 엑스맨 · 신병 모집
                    if (W74PlayerSideSchemeReward(scheme, credit)) break;   // v3.16.3 — 붙잡아 두기 · 특수 훈련 · 병력 결집 · 위험하게 살아라
                    if (W95PlayerSideSchemeReward(scheme, credit)) break;   // Wave 9 — 위장 잠입(51016)
                    if (W106PlayerSideSchemeReward(scheme, credit)) break;  // Wave 10 — 지원군 호출(59022) · 위협 평가(59028)
                    W73PlayerSideSchemeReward(scheme);   // v3.16.2 — 함정 설치(41016) · 의료 지원(42017)
                    break;
            }
        }

        /// <summary>플레이어 부가 음모의 '격파될 때' 보상 — Wave 7-4(43018 · 43021 · 43039).</summary>
        public bool W74PlayerSideSchemeReward(Card scheme, PlayerState credit = null)
        {
            if (scheme == null || scheme.Def == null) return false;
            switch (scheme.Def.Code)
            {
                case "43018":   // 붙잡아 두기 — 메인 음모에서 위협 5[per_hero]
                    W74KeepThemBusyDefeat(credit);
                    return true;
                case "43021":   // 특수 훈련 — [[전문화]] 업그레이드 획득
                    W74SpecializedTrainingDefeat();
                    return true;
                case "43039":   // 병력 결집 — 각 동료 피해 2 치료
                    W74RallyTheTroopsDefeat();
                    return true;
                case "44024":   // 위험하게 살아라 — 격파 보상 없음(플레이에 있는 동안 손패 +2)
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>아이덴티티 고유 업그레이드인가 — 그 영웅 세트의 업그레이드.</summary>
        public bool IsIdentitySpecificUpgrade(CardDef d)
        {
            if (d == null || d.Kind != CardType.Upgrade) return false;
            if (string.IsNullOrEmpty(d.Set)) return false;
            return HeroDef != null && d.Set == HeroDef.Set;
        }

        /// <summary>"각 플레이어는 …를 찾아 플레이 영역에 놓을 수 있습니다" — 탐색 뒤 덱을 섞는다.</summary>
        public void W71EachPlayerSearchPut(string source, Func<Card, bool> predicate)
        {
            // 웨이브7 검수 — "각 플레이어" 효과는 선 플레이어부터 순서대로 해결한다.
            foreach (PlayerState p in LivingPlayersFromFirst())
            {
                if (GameEnded) break;
                using (As(p))
                {
                    W71SearchPutIntoPlay(source, predicate, true);
                    Shuffle(Deck);   // RRG: 찾지 못해도 섞는다
                }
            }
        }

        /// <summary>
        /// 덱·버린 더미에서 조건에 맞는 카드 1장을 찾아 플레이 영역에 놓는다.
        /// 후보가 여럿이면 고르고, 없으면 조용히 넘어간다.
        /// </summary>
        public Card W71SearchPutIntoPlay(string source, Func<Card, bool> predicate, bool optional)
        {
            var cands = new List<Card>();
            cands.AddRange(Deck.Where(c => c != null && c.Def != null && predicate(c)));
            cands.AddRange(Discard.Where(c => c != null && c.Def != null && predicate(c)));
            if (cands.Count == 0)
            {
                Say($"{source}: 조건에 맞는 카드가 없습니다.");
                return null;
            }
            var prompt = new ChoicePrompt
            {
                Title = source,
                Message = "덱과 버린 더미에서 놓을 카드를 고르세요.",
                CancelLabel = optional ? "넘어간다" : null,
                Cancelable = optional
            };
            foreach (Card c in cands) prompt.Add(c.Name, c);
            int pick = Choose(prompt);
            if (pick < 0 || pick >= prompt.Options.Count) return null;
            Card found = prompt.Options[pick].Tag as Card;
            if (found == null) return null;
            Deck.Remove(found);
            Discard.Remove(found);
            ResetCard(found);
            W71PutCardIntoPlay(found, source);
            return found;
        }

        /// <summary>덱·버린 더미에서 조건에 맞는 카드 1장을 찾아 (놓지 않고) 돌려준다.</summary>
        public Card W71SearchFind(string source, Func<Card, bool> predicate, bool optional)
        {
            var cands = new List<Card>();
            cands.AddRange(Deck.Where(c => c != null && c.Def != null && predicate(c)));
            cands.AddRange(Discard.Where(c => c != null && c.Def != null && predicate(c)));
            if (cands.Count == 0)
            {
                Say($"{source}: 조건에 맞는 카드가 없습니다.");
                return null;
            }
            var prompt = new ChoicePrompt
            {
                Title = source,
                Message = "덱과 버린 더미에서 가져올 카드를 고르세요.",
                CancelLabel = optional ? "넘어간다" : null,
                Cancelable = optional
            };
            foreach (Card c in cands) prompt.Add(c.Name, c);
            int pick = Choose(prompt);
            if (pick < 0 || pick >= prompt.Options.Count) return null;
            Card found = prompt.Options[pick].Tag as Card;
            if (found == null) return null;
            Deck.Remove(found);
            Discard.Remove(found);
            ResetCard(found);
            return found;
        }

        /// <summary>
        /// 카드를 지금 플레이어의 플레이 영역에 놓는다(동료는 진입 효과까지).
        /// 웨이브7 검수 — 플레이어 부가 음모는 음모 영역+시작 위협+한도, 장착 업그레이드는
        /// 장착 대상, 고유/최대1장/팀/제한 한도를 플레이할 때와 같게 지킨다.
        /// </summary>
        public void W71PutCardIntoPlay(Card c, string source)
        {
            if (c == null || c.Def == null) return;
            if (c.Def.Kind == CardType.PlayerSideScheme)
            {
                W71PlayPlayerSideScheme(c);
                W72AfterCardEntersPlay(c, Active);   // 구간40 A1
                return;
            }
            // 고유 카드가 이미 플레이에 있으면 새로 들어오는 쪽을 버린다.
            if (c.Def.Unique && DuplicateUniqueInPlay(c))
            {
                Say($"{source}: {Josa.Eun(c.Name)} 고유 카드라 이미 플레이 영역에 있어 버립니다.");
                ResetCard(c);
                c.Zone = Zone.Discard;
                Discard.Add(c);
                Ui.Refresh();
                return;
            }
            if (c.Def.Kind == CardType.Ally)
            {
                c.Zone = Zone.Play;
                c.Owner = Active;
                Play.Add(c);
                InitEntryCounters(c);
                Say($"{source}: {Josa.Iga(c.Name)} 플레이 영역에 들어옵니다.");
                // 동료 한도는 진입 능력보다 먼저 처리한다(RRG p.7).
                EnforceAllyLimitAfterPlay(c);
                if (!Play.Contains(c)) return;
                bool prev = AllyEnteringByPlay;
                bool prevHand = AllyEnteringFromHand;
                AllyEnteringByPlay = false;   // 탐색으로 놓는 것이라 '플레이'가 아니다
                AllyEnteringFromHand = false;
                try { OnAllyEnter(c); } finally { AllyEnteringByPlay = prev; AllyEnteringFromHand = prevHand; }
                return;
            }
            // 플레이어당 최대 1장 · 팀 카드 최대 1장.
            bool teamCard = HasTrait(c, "Team");
            if ((c.Def.MaxOnePerPlayer && Play.Any(x => x.Def != null && x.Def.Code == c.Def.Code)) ||
                (teamCard && Play.Any(x => x.Def != null && HasTrait(x, "Team"))))
            {
                Say($"{source}: {Josa.Eun(c.Name)} 플레이어당 최대 1장이라 버립니다.");
                ResetCard(c);
                c.Zone = Zone.Discard;
                Discard.Add(c);
                Ui.Refresh();
                return;
            }
            // 장착 대상이 필요한 업그레이드(보조 무기 등)는 대상을 골라 붙인다.
            Card host = c.Def.Kind == CardType.Upgrade ? PickHostForCard(c.Def) : null;
            if (c.Def.Kind == CardType.Upgrade && Cards.CardLookup.HostPick(c.Def.Code) != null && host == null)
            {
                Say($"{source}: {Josa.Eul(c.Name)} 장착할 대상이 없어 버립니다.");
                ResetCard(c);
                c.Zone = Zone.Discard;
                Discard.Add(c);
                Ui.Refresh();
                return;
            }
            c.Zone = Zone.Play;
            c.Owner = Active;
            if (host != null)
            {
                c.Host = host;
                host.Attachments.Add(c);
                Say($"{source}: {Josa.Eul(c.Name)} {host.Name}에게 장착합니다.");
            }
            else
            {
                Play.Add(c);
                Say($"{source}: {Josa.Eul(c.Name)} 플레이 영역에 놓습니다.");
            }
            InitEntryCounters(c);
            // 제한 카드는 2장까지 — 넘으면 하나를 버린다.
            if (c.Def.Restricted)
            {
                var restricted = RestrictedCardsInPlay();
                while (restricted.Count > 2)
                {
                    // 영속 제한 카드는 버릴 후보가 될 수 없다. 버릴 수 있는 카드가
                    // 없으면(전부 영속) 무한 반복을 막고 그대로 둔다.
                    var discardable = restricted.Where(r => r.Def == null || !r.Def.Permanent).ToList();
                    if (discardable.Count == 0) break;
                    var rp = new ChoicePrompt
                    {
                        Title = "제한 카드",
                        Message = "제한 카드는 2장까지만 조종할 수 있습니다. 버릴 카드를 고르세요.",
                        Cancelable = false
                    };
                    foreach (Card r in discardable) rp.Add(Josa.Eul(r.Name) + " 버린다", r);
                    int ri = Choose(rp);
                    Card drop = ri >= 0 && ri < rp.Options.Count ? rp.Options[ri].Tag as Card : discardable[0];
                    DiscardFromPlay(drop, "제한");
                    restricted = RestrictedCardsInPlay();
                }
            }
            RecalcIdentity();
            W72AfterCardEntersPlay(c, Active);   // 구간40 A1 — 놓인 업그레이드·서포트도 enters play
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 부가 음모 격파 뒤 반응

        /// <summary>
        /// 어떤 부가 음모든 격파된 뒤의 반응 — 케이블 · 그레이몰킨 · 임무 지휘관.
        /// 강제 기억상실은 격파될 때 별도로 처리한다(<see cref="W71ForcedAmnesia"/>).
        /// </summary>
        public void W71AfterSideSchemeDefeated(Card scheme, PlayerState defeatCredit = null,
            ThreatRemovalSource via = ThreatRemovalSource.Direct)
        {
            if (GameEnded || scheme == null) return;
            // 2026-12-26 — 케이블·그레이몰킨·임무 지휘관은 전부 선택 반응이라
            // 공개 과정 중이면 강제 반응 뒤로 연기한다(격파자는 지금 확정).
            PlayerState credit = defeatCredit ?? LastSchemeDefeatCredit ?? CurrentDefeatCredit();
            if (TryDeferRevealResponse("부가 음모 격파 반응", "부가 음모가 격파된 뒤",
                    () => { W71AfterSideSchemeDefeatedNow(scheme, credit, via); return true; }))
                return;
            W71AfterSideSchemeDefeatedNow(scheme, credit, via);
        }

        private void W71AfterSideSchemeDefeatedNow(Card scheme, PlayerState credit,
            ThreatRemovalSource via)
        {
            if (GameEnded || scheme == null) return;
            // 케이블 — 케이블 본인이 부가 음모를 격파했으면 준비(단계당 1회).
            // 웨이브7 검수(40001a) — 케이블 면의 반응이라 히어로 형태일 때만, 본문 무효는 그 플레이어 기준.
            // 웨이브7 확인 필요 4 — "After Cable defeats"라 동료 저지로 격파한 것은 케이블이
            // 격파한 게 아니다. 조우 효과 격파도 마찬가지라, 케이블 본인 저지(HeroThwart)와
            // 본인 능력의 직접 제거(Direct)일 때만 반응한다.
            if (via != ThreatRemovalSource.AllyThwart && via != ThreatRemovalSource.Encounter &&
                W71IsCablePlayer(credit) && credit.Form == Form.Hero && !W71IdentityTextBlankedFor(credit) &&
                credit.Identity != null && credit.Identity.Exhausted &&
                W71CableReadyUseStamp != W71PhaseStamp)
            {
                var p = new ChoicePrompt
                {
                    Title = "케이블",
                    Message = $"부가 음모 {Josa.QEul(scheme.Name)} 격파했습니다. 케이블을 준비시킬까요? (단계당 1회)",
                    PreviewCode = "40001a",
                    CancelLabel = "넘어간다"
                };
                p.Add("준비시킨다");
                using (As(credit))
                {
                    if (Choose(p) == 0)
                    {
                        TryReady(credit.Identity, "케이블", credit);
                        W71CableReadyUseStamp = W71PhaseStamp;
                        Say("케이블: 부가 음모를 격파해 준비됩니다.");
                        Ui.Animate(AnimKind.Banner, null, "준비!");
                        W71SuperpowerFeedback();   // 구간38 E2 — 아이덴티티 능력
                    }
                }
            }
            // 그레이몰킨 — 소진됐으면 준비.
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                using (As(owner))
                {
                    Card gray = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40007" && c.Exhausted && !IsTextBlanked(c));
                    if (gray == null) continue;
                    var pg = new ChoicePrompt
                    {
                        Title = "그레이몰킨",
                        Message = "부가 음모가 격파되었습니다. 그레이몰킨을 준비시킬까요?",
                        PreviewCode = "40007",
                        CancelLabel = "넘어간다"
                    };
                    pg.Add("준비시킨다");
                    if (Choose(pg) == 0)
                    {
                        // 구간22 재검수 C P3 — 준비 표준 절차(TryReady): 준비 차단·추가 비용
                        // (50174 서포트 준비 자원 1 등)을 거친다. 원문은 선택 반응이라
                        // 차단·추가 비용 거부로 준비가 안 되면 그 반응 창은 지나간 것으로
                        // 보고(제한 횟수는 없음) 성공 로그를 남기지 않는다.
                        if (TryReady(gray, "그레이몰킨", owner))
                        {
                            Say("그레이몰킨: 준비됩니다.");
                            W71SuperpowerFeedback();   // 구간38 E2
                        }
                    }
                }
            }
            // 임무 지휘관 — 소진했으면 각 플레이어 1장 드로우.
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                using (As(owner))
                {
                    // 웨이브7 검수(40023) — 히어로 반응이라 조종자가 히어로 형태일 때만.
                    Card leader = owner.Form == Form.Hero
                        ? Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40023" && !c.Exhausted && !IsTextBlanked(c))
                        : null;
                    if (leader == null) continue;
                    var pl = new ChoicePrompt
                    {
                        Title = "임무 지휘관",
                        Message = "부가 음모가 격파되었습니다. 임무 지휘관을 소진해 각 플레이어가 카드 1장을 뽑을까요?",
                        PreviewCode = "40023",
                        CancelLabel = "넘어간다"
                    };
                    pl.Add("사용한다 — 각 플레이어 1장 드로우");
                    if (Choose(pl) == 0)
                    {
                        leader.Exhausted = true;
                        Say("임무 지휘관: 각 플레이어가 카드 1장을 뽑습니다.");
                        foreach (PlayerState p2 in PlayersInPlayerOrder())
                        {
                            if (p2.Defeated) continue;
                            DrawFor(p2, 1);
                        }
                    }
                }
            }
        }

        /// <summary>단계 구분용 스탬프(단계당 1회 판정에 쓴다).</summary>
        public int W71PhaseStamp => Round * 10 + (int)Phase;
        public int W71CableReadyUseStamp = -1;

        /// <summary>
        /// 강제 기억상실(40010) — 히어로 반응: 영속이 아닌 부가 음모가 격파된 뒤,
        /// 이 카드와 그 음모를 승리 영역에 넣는다. 격파 처리(격파될 때·장착물·목적지)가
        /// 끝난 뒤에 부른다. 웨이브7 검수 — 전에는 격파 처리 전에 가로채 격파될 때 효과를
        /// 건너뛰었고, 조종자·형태를 보지 않았으며 플레이어 부가 음모는 제외했다.
        /// </summary>
        public void W71ForcedAmnesia(Card scheme)
        {
            if (GameEnded || scheme == null || scheme.Def == null) return;
            if (scheme.Def.Permanent) return;
            if (scheme.Zone == Zone.Removed) return;
            // 2026-12-26 — 히어로 선택 반응이라 공개 과정 중이면 강제 반응 뒤로 연기.
            if (TryDeferRevealResponse("강제 기억상실", "부가 음모가 격파된 뒤",
                    () => { W71ForcedAmnesiaNow(scheme); return true; }))
                return;
            W71ForcedAmnesiaNow(scheme);
        }

        private void W71ForcedAmnesiaNow(Card scheme)
        {
            if (GameEnded || scheme == null || scheme.Def == null) return;
            if (scheme.Def.Permanent) return;
            if (scheme.Zone == Zone.Removed) return;
            foreach (PlayerState owner in LivingPlayersFromFirst())
            {
                if (owner.Form != Form.Hero) continue;
                Card fa = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40010" && !IsTextBlanked(c));
                if (fa == null) continue;
                using (As(owner))
                {
                    var p = new ChoicePrompt
                    {
                        Title = "강제 기억상실",
                        Message = $"{Josa.QIga(scheme.Name)} 격파되었습니다. 이 음모와 강제 기억상실을 승리 영역에 넣을까요?",
                        PreviewCode = "40010",
                        CancelLabel = "넘어간다"
                    };
                    p.Add("승리 영역에 넣는다");
                    if (Choose(p) != 0) continue;
                    // 봇 전 조합(2026-12-26) — 부가 음모 버린 더미·조우 덱(시간의 문) 등
                    // 목적지 처리가 이미 끝난 뒤라 전 구역 잔재를 걷어내고 승리 영역으로.
                    RemoveCardFromAllZones(scheme);
                    if (!VictoryDisplay.Contains(scheme))
                    {
                        ResetCard(scheme);
                        scheme.Zone = Zone.Victory;
                        VictoryDisplay.Add(scheme);
                    }
                    RemoveCardFromAllZones(fa);
                    ResetCard(fa);
                    fa.Zone = Zone.Victory;
                    VictoryDisplay.Add(fa);
                    Say($"강제 기억상실: '{scheme.Name}'과 강제 기억상실을 승리 영역에 넣습니다.");
                    Ui.Animate(AnimKind.Banner, null, "승리 영역!");
                    Ui.Refresh();
                    W71SuperpowerFeedback();   // 구간38 E2 — 조종자(As(owner)) 기준
                    return;
                }
            }
        }

        // ══════════════════════════════════════════════ 위협 제거 제한

        /// <summary>플레이어 부가 음모·과거로 되돌리기가 위협 제거를 막는가. 막으면 안내 문구.</summary>
        public string W71ThreatRemovalBlock(Card scheme)
        {
            return W71ThreatRemovalBlock(scheme, ThreatRemovalSource.Direct);
        }

        /// <summary>구간37 A6 — 위협 제거·피해 제한의 행위 플레이어.
        /// 효과 출처 범위가 열려 있으면 그 카드의 조종자 기준(다른 플레이어 턴에
        /// 내 동료 반응이 내는 위협/피해 포함), 조우 효과면 플레이어 제한을 적용하지
        /// 않는다. 범위가 없으면 활성 플레이어 기준(종전).</summary>
        public PlayerState W71ActingPlayer(string sourceName = null)
        {
            // 정리4 묶음A 근사8 — 범위 없는 직접 호출도 출처 이름 실물의 조종자 기준으로
            // 판정하고, 조우 출처로 확정되면 활성 플레이어로 추정하지 않는다.
            return ActingPlayer(sourceName);
        }

        public string W71ThreatRemovalBlock(Card scheme, ThreatRemovalSource via, string sourceName = null)
        {
            if (scheme == null || scheme.Def == null) return null;
            if (via == ThreatRemovalSource.Encounter || InEncounterEffect) return null;
            PlayerState actor = W71ActingPlayer(sourceName);
            if (actor == null) return null;
            // 테크노바이러스 정화 — 케이블이 아닌 캐릭터는 제거할 수 없다.
            // 웨이브7 검수(40006) — 케이블 플레이어의 동료 저지도 케이블 본인이 아니므로 막는다.
            if (scheme.Def.Code == "40006" && !IsTextBlanked(scheme) &&
                (!W71IsCablePlayer(actor) || via == ThreatRemovalSource.AllyThwart))
                return "테크노바이러스 정화: 케이블이 아닌 캐릭터는 이 음모에서 위협을 제거할 수 없습니다.";
            // 과거로 되돌리기(40033) — 양방향 제한.
            // 구간37 E1 — 제거 대상이 40033 자신일 때도 제한이 걸려야 한다
            // (종전 !ReferenceEquals 조건 때문에 도달 불가 분기였다).
            bool bt = SideSchemes.Any(s => s.Def != null && s.Def.Code == "40033" && !IsTextBlanked(s));
            if (bt)
            {
                bool cable = W71IsCablePlayer(actor);
                if (cable && scheme.Def.Code != "40033")
                    return "과거로 되돌리기: 케이블 플레이어는 다른 음모에서 위협을 제거할 수 없습니다.";
                if (!cable && scheme.Def.Code == "40033")
                    return "과거로 되돌리기: 다른 플레이어는 이 음모에서 위협을 제거할 수 없습니다.";
            }
            return null;
        }

        // ══════════════════════════════════════════════ 도미노 — 자원 아이콘 세기

        /// <summary>
        /// 도미노 [wild] 2배 확정 판정(2026-12-30) — 원문 "your deck" / 게임 내
        /// 카드 텍스트 "당신의 덱" 기준, 도미노 본인 덱 맨 위에서 버려질 때만
        /// 만능 자원을 무조건 2배로 센다(이로운 효과든 해로운 효과든).
        /// 다른 플레이어 덱·조우 덱 카드는 적용 제외.
        /// </summary>
        public bool W71DominoWildDoublingActiveFor(PlayerState deckOwner) =>
            deckOwner != null && !deckOwner.Defeated && deckOwner.Form == Form.Hero &&
            deckOwner.HeroDef != null && deckOwner.HeroDef.Code == "40037a" &&
            !W71IdentityTextBlankedFor(deckOwner);

        /// <summary>현재 처리 중인 플레이어(Active)의 덱 기준 도미노 2배 활성 여부.</summary>
        public bool W71DominoWildDoublingActive => W71DominoWildDoublingActiveFor(Active);

        /// <summary>
        /// 카드에 인쇄된 자원 아이콘 수. 덱 소유자가 히어로 면 도미노 본인이면
        /// [wild] 1개를 2개로 센다. deckOwner가 null이면 2배 없음(조우 덱 등).
        /// </summary>
        public int W71ResourceIconCount(Card c, PlayerState deckOwner)
        {
            if (c == null || c.Def == null) return 0;
            bool domino = W71DominoWildDoublingActiveFor(deckOwner);
            int n = 0;
            foreach (string r in c.Def.Res)
            {
                if (string.IsNullOrEmpty(r)) continue;
                n += domino && string.Equals(r, "wild", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
            }
            return n;
        }

        /// <summary>Active의 덱에서 버린 카드 기준 자원 아이콘 수.</summary>
        public int W71ResourceIconCount(Card c) => W71ResourceIconCount(c, Active);

        /// <summary>
        /// 도미노 2배를 반영한 자원 목록 — 본인 덱에서 버린 카드면 [wild]를
        /// 두 번 넣는다. 아이콘마다 효과를 해결하는 경로(사우론의 눈 등)가 쓴다.
        /// </summary>
        public List<string> W71CountedResources(Card c, PlayerState deckOwner)
        {
            var list = new List<string>();
            if (c == null || c.Def == null || c.Def.Res == null) return list;
            bool domino = W71DominoWildDoublingActiveFor(deckOwner);
            foreach (string r in c.Def.Res)
            {
                if (string.IsNullOrEmpty(r)) continue;
                list.Add(r);
                if (domino && string.Equals(r, "wild", StringComparison.OrdinalIgnoreCase))
                    list.Add(r);
            }
            return list;
        }

        /// <summary>지정 종류(들)의 자원 아이콘 수 — 도미노 본인 덱이면 [wild] 2배.</summary>
        public int W71ResourceTypeCount(Card c, PlayerState deckOwner, params string[] types)
        {
            if (types == null || types.Length == 0) return 0;
            return W71CountedResources(c, deckOwner)
                .Count(r => types.Any(t => string.Equals(r, t, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>도미노 2배로 늘어나는 [wild] 개수(본인 덱이 아니면 0).</summary>
        public int W71WildExtraCount(Card c, PlayerState deckOwner)
        {
            if (c == null || c.Def == null || c.Def.Res == null) return 0;
            if (!W71DominoWildDoublingActiveFor(deckOwner)) return 0;
            return c.Def.Res.Count(r => string.Equals(r, "wild", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 종류 존재로 발동하는 효과의 반복 횟수 — 기본 1회에 도미노 2배로
        /// 늘어난 [wild]만큼 더한다(만능 1개면 효과 두 번). 존재하지 않으면 0.
        /// </summary>
        public int W71PresenceRepetitions(Card c, PlayerState deckOwner, bool present)
        {
            return present ? 1 + W71WildExtraCount(c, deckOwner) : 0;
        }

        /// <summary>
        /// 아이콘 검사 문구 명시 — 카드에 인쇄된 자원 아이콘 목록 표기
        /// (예: "에너지·만능", 없으면 "자원 없음"). [wild]는 "만능"으로 적힌다.
        /// </summary>
        public static string PrintedResourceLabel(Card c)
        {
            if (c == null || c.Def == null || c.Def.Res == null || c.Def.Res.Count == 0)
                return "자원 없음";
            return string.Join("·", c.Def.Res.Where(r => !string.IsNullOrEmpty(r)).Select(ResName));
        }

        /// <summary>
        /// 아이콘 검사 문구 명시 — 버린 카드에 [wild]가 있고 도미노 2배가
        /// 걸리는 상황이면 그 사실을 Say 뒤에 붙일 꼬리말로 돌려준다.
        /// 2배가 걸리지 않으면 빈 문자열(자원 목록의 "만능" 표기로 충분하다).
        /// </summary>
        public string W71WildDoublingNote(IEnumerable<Card> cards) =>
            W71WildDoublingNote(cards, Active);

        /// <summary>덱 소유자 기준 도미노 2배 꼬리말. 본인 덱이 아니면 빈 문자열.</summary>
        public string W71WildDoublingNote(IEnumerable<Card> cards, PlayerState deckOwner)
        {
            if (cards == null || !W71DominoWildDoublingActiveFor(deckOwner)) return "";
            int wild = cards.Where(c => c != null && c.Def != null && c.Def.Res != null)
                .Sum(c => c.Def.Res.Count(r => string.Equals(r, "wild", StringComparison.OrdinalIgnoreCase)));
            return wild > 0 ? $" (도미노 능력으로 [wild] {wild}개를 각각 2개로 셈)" : "";
        }

        /// <summary>덱 맨 위를 버리고 그 카드의 자원 아이콘 수를 돌려준다(도미노 규칙 반영).</summary>
        public Card W71DiscardTopCounted(string reason, out int icons)
        {
            icons = 0;
            Card top = TopDiscardCandidate();
            if (top == null) return null;
            // TopDiscardCandidate는 Active의 덱에서 버리므로 덱 소유자는 Active.
            icons = W71ResourceIconCount(top, Active);
            Say($"{reason}: 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (자원: {PrintedResourceLabel(top)} — 자원 아이콘 {icons}개{W71WildDoublingNote(new[] { top }, Active)})");
            return top;
        }

        /// <summary>
        /// 덱 맨 위에서 버려진 카드의 반응 — 잭팟! · 깊이 파기 · 화이트 폭스 · 페인티드 레이디.
        /// 웨이브7 검수 — 전부 선택 반응(Response)이라 묻고, 겹치면 해결 순서를 고르게 한다.
        /// 전에는 잭팟!/깊이 파기/화이트 폭스가 자동으로 발동해 페인티드 레이디 선택지가 사라졌다.
        /// </summary>
        public void W71AfterDiscardFromTop(Card c)
        {
            if (c == null || c.Def == null || GameEnded) return;
            PlayerState owner = Active;
            if (owner == null || !owner.Discard.Contains(c)) return;
            var options = new List<(string Label, string Code, Action Resolve)>();
            if (c.Def.Code == "40043")
                options.Add(("잭팟! — 덱에 섞어 넣는다", "40043", () =>
                {
                    owner.Discard.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Deck;
                    owner.Deck.Add(c);
                    Shuffle(owner.Deck);
                    Say("잭팟!: 덱에 섞어 넣습니다.");
                }));
            if (c.Def.Code == "40060")
                options.Add(("깊이 파기 — 손에 넣는다", "40060", () =>
                {
                    owner.Discard.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Hand;
                    EnterHand(owner, c);
                    Say("깊이 파기: 덱 맨 위에서 버려져 손에 넣습니다.");
                }));
            if (c.Def.Code == "40057")
                options.Add(("화이트 폭스 — 플레이 영역에 놓는다", "40057", () =>
                {
                    owner.Discard.Remove(c);
                    ResetCard(c);
                    using (As(owner)) W71PutCardIntoPlay(c, "화이트 폭스");
                }));
            Card lady = owner.Play.FirstOrDefault(x => x.Def != null && x.Def.Code == "40045" && !IsTextBlanked(x));
            if (lady != null && lady.Attachments.Count < 3)
                options.Add(($"페인티드 레이디 — 아래에 뒷면으로 놓는다 ({lady.Attachments.Count}/3)", "40045", () =>
                {
                    owner.Discard.Remove(c);
                    ResetCard(c);
                    c.Zone = Zone.Play;
                    c.FaceDown = true;
                    c.Host = lady;
                    lady.Attachments.Add(c);
                    Say($"페인티드 레이디: {Josa.QEul(c.Name)} 아래에 뒷면으로 놓습니다. ({lady.Attachments.Count}/3)");
                }));
            if (options.Count == 0) return;
            using (As(owner))
            {
                var p = new ChoicePrompt
                {
                    Title = "덱 맨 위에서 버린 카드",
                    Message = $"{Josa.QIga(c.Name)} 덱 맨 위에서 버려졌습니다. 반응을 고르세요.",
                    PreviewCode = options[0].Code,
                    CancelLabel = "넘어간다"
                };
                foreach (var o in options) p.Add(o.Label);
                int pick = Choose(p);
                if (pick < 0 || pick >= options.Count) return;
                if (!owner.Discard.Contains(c)) return;
                options[pick].Resolve();
                // 구간38 E1 — 잭팟!/페인티드 레이디 반응은 도미노 전용 카드 능력이라 초능력 반동 격발.
                if (options[pick].Code == "40043" || options[pick].Code == "40045")
                    W71SuperpowerFeedback();
                Ui.Refresh();
            }
        }

        // ══════════════════════════════════════════════ 히어로 셋업 · 고유 행동

        /// <summary>네이선 서머스의 병사 X — 셋업: 덱·버린 더미에서 플레이어 부가 음모 1장을 찾아 놓는다.</summary>
        public void W71HeroSetup(PlayerState player)
        {
            if (AlterDef == null) return;
            if (AlterDef.Code == "40001b")
            {
                W71SearchPutIntoPlay("병사 X (셋업)",
                    c => c.Def.Kind == CardType.PlayerSideScheme, false);
                Shuffle(Deck);
            }
        }

        /// <summary>히어로 면 고유 행동 — 도미노의 교환.</summary>
        public bool W71HeroSpecial()
        {
            if (HeroDef == null) return false;
            if (W71IdentityTextBlanked && HeroDef.Code == "40037a") { Say("아마겟돈의 기억: 아이덴티티의 본문이 없는 것으로 취급됩니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (HeroDef.Code != "40037a") return false;
            if (!RequirePlayerPhase()) return true;
            if (Form != Form.Hero) { Say("도미노의 교환은 히어로 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (W71DominoSwapUsed == Round) { Say("도미노의 교환은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Hand.Count == 0) { Say("교환할 손패가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var p = new ChoicePrompt
            {
                Title = "도미노",
                Message = "손에서 카드 1장을 골라 덱 맨 위 카드와 교환합니다.",
                PreviewCode = "40037a",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card h in Hand) p.Add(h.Name, h);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return true;
            Card handCard = p.Options[i].Tag as Card;
            if (handCard == null) return true;
            if (Deck.Count == 0 && !RefillPlayerDeckIfEmpty()) return true;
            Card top = Deck[0];
            Deck.RemoveAt(0);
            Hand.Remove(handCard);
            ResetCard(handCard);
            handCard.Zone = Zone.Deck;
            Deck.Insert(0, handCard);
            ResetCard(top);
            top.Zone = Zone.Hand;
            EnterHand(Active, top);
            W71DominoSwapUsed = Round;
            Say($"도미노: {Josa.QEul(handCard.Name)} 덱 맨 위로, {Josa.QEul(top.Name)} 손으로 교환합니다.");
            Ui.Refresh();
            W71SuperpowerFeedback();   // v3.16 초능력 반동(40069)
            return true;
        }

        /// <summary>일상 면 고유 행동 — 니나 서먼의 교환(버린 더미 맨 위).</summary>
        public bool W71AlterEgoSpecial()
        {
            if (AlterDef == null) return false;
            if (W71IdentityTextBlanked && AlterDef.Code == "40037b") { Say("아마겟돈의 기억: 아이덴티티의 본문이 없는 것으로 취급됩니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (AlterDef.Code != "40037b") return false;
            if (!RequirePlayerPhase()) return true;
            if (Form != Form.AlterEgo) { Say("니나 서먼의 교환은 일상 형태에서만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (W71NinaSwapUsed == Round) { Say("니나 서먼의 교환은 라운드당 1회만 사용할 수 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Hand.Count == 0) { Say("교환할 손패가 없습니다."); Ui.Sound(SoundKind.Deny); return true; }
            if (Discard.Count == 0) { Say("버린 더미가 비어 있습니다."); Ui.Sound(SoundKind.Deny); return true; }
            var p = new ChoicePrompt
            {
                Title = "니나 서먼",
                Message = "손에서 카드 1장을 골라 버린 더미 맨 위 카드와 교환합니다.",
                PreviewCode = "40037b",
                Mode = ChoiceMode.TargetHand,
                CancelLabel = "취소"
            };
            foreach (Card h in Hand) p.Add(h.Name, h);
            int i = Choose(p);
            if (i < 0 || i >= p.Options.Count) return true;
            Card handCard = p.Options[i].Tag as Card;
            if (handCard == null) return true;
            Card top = Discard[Discard.Count - 1];
            Discard.RemoveAt(Discard.Count - 1);
            Hand.Remove(handCard);
            ResetCard(handCard);
            handCard.Zone = Zone.Discard;
            Discard.Add(handCard);
            ResetCard(top);
            top.Zone = Zone.Hand;
            EnterHand(Active, top);
            W71NinaSwapUsed = Round;
            Say($"니나 서먼: {Josa.QEul(handCard.Name)} 버린 더미 맨 위로, {Josa.QEul(top.Name)} 손으로 교환합니다.");
            Ui.Refresh();
            W71SuperpowerFeedback();   // v3.16 초능력 반동(40069)
            return true;
        }

        public int W71DominoSwapUsed = -1;
        public int W71NinaSwapUsed = -1;

        /// <summary>
        /// 40021 E.V.A. — 팬토멕스가 플레이에 없으면 즉시 버린다(상시 능력).
        /// `RecalcIdentity` 끝에서 부른다(플레이·버리기 때마다 상태가 바뀌므로).
        /// </summary>
        public void W71CheckEvaConstant()
        {
            if (_w71EvaChecking || GameEnded) return;
            _w71EvaChecking = true;
            try
            {
                foreach (PlayerState p in PlayersInPlayerOrder())
                {
                    if (p == null || p.Defeated) continue;
                    using (As(p))
                    {
                        Card eva = p.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "40021");
                        if (eva == null) continue;
                        // 웨이브7 검수(40021) — 팬토멕스는 어느 플레이어가 조종하든 플레이에 있는 것이다.
                        bool fantomex = AllPlay.Any(c => c.Def != null && c.Def.Code == "40015");
                        if (fantomex) continue;
                        Say("E.V.A.: 팬토멕스가 플레이 영역에 없어 버립니다.");
                        DiscardFromPlay(eva, "E.V.A.");
                    }
                }
            }
            finally { _w71EvaChecking = false; }
        }

        private bool _w71EvaChecking;
    }
}
