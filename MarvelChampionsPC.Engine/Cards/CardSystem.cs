using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// 새 카드 등록 시스템의 진입점 — "스트랭글러(strangler)" 공존 패턴.
    ///
    /// 구조:
    ///  · <b>정형 효과(card_effects.json)</b> — 피해·위협·회복·드로우·상태이상·스탯·카운터처럼
    ///    반복되는 효과를 데이터로 선언한다. 해석기는 공용(CardEffectInterpreter).
    ///  · <b>특수 핸들러(ICardHandler + [CardHandler])</b> — 한 카드만의 복잡한 규칙을 클래스 하나에 모은다.
    ///  · <b>폴백</b> — 여기 등록되지 않은 카드는 지금까지처럼 기존 switch 가 처리한다.
    ///    그래서 이관되지 않은 900여 장의 동작은 이 시스템을 도입해도 1비트도 바뀌지 않는다.
    ///
    /// 검증기는 CardRegistrationValidator 가 맡는다(데이터·핸들러·카드 정의의 정합성).
    /// </summary>
    public static class CardSystem
    {
        public const string EffectsFileName = "card_effects.json";

        /// <summary>
        /// "팩 미지정 핸들러만" 디스패치 — 코어 디스패치 지점(옛 switch 자리)이 팩별 처리기가
        /// 이미 처리한 카드를 다시 실행하지 않게 한다(`Pack` 이 적힌 핸들러는 제외).
        /// </summary>
        public const string CoreOnly = "";

        private static bool _loaded;
        private static string _loadError;
        private static readonly Dictionary<string, CardEffectDef> _effects =
            new Dictionary<string, CardEffectDef>(StringComparer.Ordinal);

        private sealed class HandlerEntry
        {
            public ICardHandler Handler;
            public CardHandlerAttribute Attribute;
            public Type Type;
        }

        private static readonly Dictionary<string, List<HandlerEntry>> _handlers =
            new Dictionary<string, List<HandlerEntry>>(StringComparer.Ordinal);

        // ── 통계(보고·테스트용)
        public static int EffectCardCount { get { Ensure(); return _effects.Count; } }
        public static int HandlerCardCount
        {
            get { Ensure(); return _handlers.Values.SelectMany(v => v).Select(e => e.Attribute.Trigger + "|" + e.Attribute.Code).Distinct().Count(); }
        }
        public static long NewSystemResolves { get; private set; }
        public static long LegacyFallbacks { get; private set; }
        public static string LoadError { get { Ensure(); return _loadError; } }

        public static IReadOnlyDictionary<string, CardEffectDef> Effects { get { Ensure(); return _effects; } }

        /// <summary>이 코드가 새 시스템에 등록돼 있는가(어느 시점이든).</summary>
        public static bool IsRegistered(string code)
        {
            Ensure();
            if (code == null) return false;
            if (_effects.ContainsKey(code)) return true;
            return _handlers.ContainsKey(code);
        }

        /// <summary>테스트·도구용 파사드 생성(핸들러 단위 시험).</summary>
        public static CardRuntime Runtime(Game game) { return new CardRuntime(game); }

        /// <summary>이 코드·시점 조합이 새 시스템에 등록돼 있는가.</summary>
        public static bool IsRegistered(string code, CardTrigger trigger)
        {
            Ensure();
            if (code == null) return false;
            CardEffectDef def;
            if (_effects.TryGetValue(code, out def) && def.Has(trigger)) return true;
            List<HandlerEntry> list;
            if (_handlers.TryGetValue(code, out list) && list.Any(e => e.Attribute.Trigger == trigger)) return true;
            return false;
        }

        public static CardEffectDef EffectDef(string code)
        {
            Ensure();
            CardEffectDef def;
            return code != null && _effects.TryGetValue(code, out def) ? def : null;
        }

        /// <summary>테스트용 — 다음 Ensure 에서 다시 읽는다.</summary>
        public static void Reset()
        {
            _loaded = false;
            _loadError = null;
            _effects.Clear();
            _handlers.Clear();
            NewSystemResolves = 0;
            LegacyFallbacks = 0;
        }

        // ─────────────────────────────────────────────── 디스패치

        /// <summary>이벤트 카드 사용 — 새 시스템이 처리했으면 true(기존 switch 로 넘기지 않는다).</summary>
        public static bool TryResolveEvent(Game game, Card card, PaymentResult pay, string pack = null)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return false;
            var ctx = new CardEventContext { Card = card, Pay = pay, Trigger = CardTrigger.Event };
            return Dispatch(game, card, ctx, CardTrigger.Event, pack);
        }

        /// <summary>동료 등장 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryAllyEnter(Game game, Card ally, string pack = null)
        {
            Ensure();
            if (game == null || ally == null || ally.Def == null) return false;
            var ctx = new CardEventContext { Card = ally, Trigger = CardTrigger.AllyEnter };
            return Dispatch(game, ally, ctx, CardTrigger.AllyEnter, pack);
        }

        /// <summary>카드 발동(클릭) — 새 시스템이 처리했으면 true.</summary>
        public static bool TryActivate(Game game, Card card, string pack = null)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return false;
            var ctx = new CardEventContext { Card = card, Trigger = CardTrigger.Activate };
            return Dispatch(game, card, ctx, CardTrigger.Activate, pack);
        }

        /// <summary>카드를 낼 수 없는 이유 — 새 시스템이 판정하지 않으면 null.</summary>
        public static string PlayBlock(Game game, Card card)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return null;
            // v3.15.16 — Limit once per 사전 차단(결제 전): 한도를 이미 쓴 이벤트는 낼 수 없다.
            //   조회만 하므로(차감 없음) UI 가 자주 불러도 안전하다.
            string limitBlock = LimitBlockReason(game, card);
            if (limitBlock != null) return limitBlock;
            // 빠른 경로 — 등록된 플레이 제한이 없으면 파사드조차 만들지 않는다(UI 가 자주 부른다).
            // v3.7 (0-17) — PlayBlock 시점 핸들러를 먼저 보고, 옛 Event 등록도 함께 본다(호환).
            List<HandlerEntry> handlers = HandlersFor(card.Def.Code, CardTrigger.PlayBlock);
            var legacy = HandlersFor(card.Def.Code, CardTrigger.Event);
            CardEffectDef def;
            bool hasDefBlock = _effects.TryGetValue(card.Def.Code, out def) && !string.IsNullOrEmpty(def.PlayBlock);
            if (!hasDefBlock && handlers.Count == 0 && legacy.Count == 0) return null;

            var rt = new CardRuntime(game);
            foreach (HandlerEntry e in handlers.Concat(legacy))
            {
                var h = e.Handler as IPlayBlockHandler;
                if (h == null) continue;
                string reason = h.BlockReason(rt, card);
                if (!string.IsNullOrEmpty(reason)) return reason;
            }
            if (hasDefBlock) return def.PlayBlock;
            return null;
        }

        /// <summary>
        /// v3.15.16 — Limit once per 플레이 전 판정(조회만, 차감 없음). 한도를 이미 쓴 이벤트면
        /// 그 이유를 돌려주고, 아니면 null. CardSystem.PlayBlock 과 PlayerActions.PlayBlockReason 이 쓴다.
        /// </summary>
        public static string LimitBlockReason(Game game, Card card)
        {
            if (game == null || card == null || card.Def == null || game.LimitUsage == null) return null;
            LimitRule rule;
            if (!LimitRegistry.TryGet(card.Def.Code, CardTrigger.Event, out rule)) return null;
            if (game.LimitUsage.CanUse(rule, card, game.Active)) return null;
            return Josa.Eun(card.Def.Ko) + " " + LimitUsage.PeriodKo(rule.Period) + "당 " + rule.Max +
                LimitUsage.CountWord(CardTrigger.Event) + "만 사용할 수 있습니다. (이번 " +
                LimitUsage.PeriodKo(rule.Period) + "에 이미 사용)";
        }

        /// <summary>
        /// 결제 때 그 카드를 자원으로 쓰는 선택지 — 등록된 카드면 opts 에 추가하고 true.
        /// (BuildPaymentOptions 가 플레이 영역을 훑는 바로 그 자리에서 부른다 — 순서 보존.)
        /// </summary>
        public static bool TryResourceOption(Game game, Card card, Card playing, List<ResourceOption> opts, string pack = null)
        {
            Ensure();
            if (game == null || card == null || card.Def == null || opts == null) return false;
            List<HandlerEntry> handlers = HandlersFor(card.Def.Code, CardTrigger.Resource, pack);
            if (handlers.Count == 0) return false;
            var rt = new CardRuntime(game);
            bool added = false;
            NewSystemResolves++;
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IResourceHandler;
                if (h != null && h.AddResourceOption(rt, card, playing, opts)) added = true;
            }
            return added;
        }

        /// <summary>배반 카드의 '공개될 때' — 새 시스템이 처리했으면 true.</summary>
        /// <remarks>`exceptPack` — 마지막 catch-all 자리에서 빼 둘 팩(그 팩은 공개 즉시 자리에서 처리된다).</remarks>
        public static bool TryTreachery(Game game, Card card, string pack = null, string exceptPack = null)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return false;
            // v3.15.16 — 해결 기록 장부(항목 4): 공개 중에 같은 카드·같은 팩의 When Revealed를
            //   두 번 해결하지 않는다. 공개 밖(시나리오 효과의 직접 해결 등)에서는 장부를 쓰지 않아
            //   기존 동작이 그대로 유지된다. 의도된 재해결(언론 보도)은 세대를 올린다.
            //   이미 해결됐으면 true를 돌려 체인이 다음 팩을 또 시도하지 않게 한다.
            string ledgerKey = game.IsRevealing ? "reveal:treachery:" + (pack ?? "-") + ":" + card.Uid + ":" + game.RevealGeneration : null;
            if (ledgerKey != null && game.IsResolved(ledgerKey)) return true;
            bool handled = Dispatch(game, card, new CardEventContext { Card = card, Trigger = CardTrigger.Treachery }, CardTrigger.Treachery, pack, exceptPack);
            if (handled && ledgerKey != null) game.TryMarkResolved(ledgerKey);
            return handled;
        }

        /// <summary>부스트 카드의 ★ 효과 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryBoost(Game game, Card boost, bool attackDealtDamage, string pack = null)
        {
            Ensure();
            if (game == null || boost == null || boost.Def == null) return false;
            var ctx = new CardEventContext { Card = boost, Trigger = CardTrigger.Boost };
            ctx.Flags["attackDealtDamage"] = attackDealtDamage;
            return Dispatch(game, boost, ctx, CardTrigger.Boost, pack);
        }

        /// <summary>
        /// 빌런 단계가 새로 공개될 때 — 등록된 빌런이면 핸들러를 부르고 **함께 공개되는 카드 코드**를 돌려준다.
        /// 미등록 빌런이면 null(기존 switch 로 폴백).
        /// </summary>
        public static List<string> TryVillainReveal(Game game, Card villain, string pack = null)
        {
            Ensure();
            if (game == null || villain == null || villain.Def == null) return null;
            List<HandlerEntry> handlers = HandlersFor(villain.Def.Code, CardTrigger.VillainReveal, pack);
            if (handlers.Count == 0) { LegacyFallbacks++; return null; }
            var rt = new CardRuntime(game);
            NewSystemResolves++;
            var extras = new List<string>();
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IVillainRevealHandler;
                if (h != null) h.OnVillainRevealed(rt, villain, extras);
            }
            return extras;
        }

        /// <summary>메인 음모가 다음 단계로 공개될 때 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryMainSchemeReveal(Game game, Card scheme, string pack = null)
        {
            Ensure();
            if (game == null || scheme == null || scheme.Def == null) return false;
            List<HandlerEntry> handlers = HandlersFor(scheme.Def.Code, CardTrigger.MainSchemeReveal, pack);
            if (handlers.Count == 0) { LegacyFallbacks++; return false; }
            var rt = new CardRuntime(game);
            NewSystemResolves++;
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IMainSchemeRevealHandler;
                if (h != null) h.OnMainSchemeRevealed(rt, scheme);
            }
            return true;
        }

        /// <summary>방어되지 않은 빌런 공격 뒤 환경 카드의 강제 반응 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryEnvironmentResponse(Game game, Card environment, string pack = null)
        {
            Ensure();
            if (game == null || environment == null || environment.Def == null) return false;
            List<HandlerEntry> handlers = HandlersFor(environment.Def.Code, CardTrigger.EnvironmentResponse, pack);
            if (handlers.Count == 0) { LegacyFallbacks++; return false; }
            var rt = new CardRuntime(game);
            NewSystemResolves++;
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IEnvironmentResponseHandler;
                if (h != null) h.OnUndefendedAttack(rt, environment);
            }
            return true;
        }

        /// <summary>
        /// 렉킹 크루 부가 음모의 위협이 임계치 이상일 때의 강타자 계열 반응 — 새 시스템이 처리했으면 true.
        /// `index` 는 그 음모가 달린 빌런의 크루 순서(0~3).
        /// </summary>
        public static bool TryHardHitter(Game game, Card scheme, int index, string pack = null)
        {
            Ensure();
            if (game == null || scheme == null || scheme.Def == null) return false;
            List<HandlerEntry> handlers = HandlersFor(scheme.Def.Code, CardTrigger.HardHitter, pack);
            if (handlers.Count == 0) { LegacyFallbacks++; return false; }
            var rt = new CardRuntime(game);
            NewSystemResolves++;
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IHardHitterHandler;
                if (h != null) h.OnHardHitter(rt, scheme, index);
            }
            return true;
        }

        /// <summary>하수인 등장 — 새 시스템이 처리했으면 true.</summary>
        /// <remarks>
        /// `exceptPack` — 일반 등장 디스패치에서 빼 둘 팩. 그 팩의 카드는 배치가 끝난 뒤
        /// 다른 자리(예: 캉의 `ResolveV192Encounter`)에서 처리되므로, 여기서 처리하면 두 번 실행된다.
        /// v3.15.8 — `isRevealed` 는 이번 배치가 공개인가. 핸들러는 `rt.IsRevealed` 로 When Revealed 부분만
        /// 조건부로 실행한다(put into play 는 false).
        /// </remarks>
        public static bool TryMinionEnter(Game game, Card minion, string pack = null, string exceptPack = null, bool isRevealed = true)
        {
            Ensure();
            if (game == null || minion == null || minion.Def == null) return false;
            // v3.15.16 — 해결 기록 장부(항목 4): 공개 중에 같은 카드·같은 팩의 When Revealed를
            //   두 번 해결하지 않는다(일반 등장 디스패치는 팩 구분으로 이미 나뉘어 있고, 장부는 그 위의
            //   안전망이다). 공개 밖(put into play 등)에서는 장부를 쓰지 않는다.
            //   이미 해결됐으면 true를 돌려 호출처가 다른 경로를 또 시도하지 않게 한다.
            string ledgerKey = (isRevealed && game.IsRevealing)
                ? "reveal:minionenter:" + (pack ?? "-") + ":" + minion.Uid + ":" + game.RevealGeneration : null;
            if (ledgerKey != null && game.IsResolved(ledgerKey)) return true;
            bool handled = Dispatch(game, minion, new CardEventContext { Card = minion, Trigger = CardTrigger.MinionEnter, IsRevealed = isRevealed }, CardTrigger.MinionEnter, pack, exceptPack);
            if (handled && ledgerKey != null) game.TryMarkResolved(ledgerKey);
            return handled;
        }

        /// <summary>하수인 격파 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryMinionDefeat(Game game, Card minion, string pack = null)
        {
            Ensure();
            if (game == null || minion == null || minion.Def == null) return false;
            // 구간55 E4 — 일격 필살(56016)의 격파될 때 무시: 하수인 코드로 디스패치되는
            // 본인 격파될 때 핸들러는 전부 건너뛴다(다른 카드 반응은 이 경로가 아니다).
            if (game.IsWhenDefeatedIgnored(minion)) return false;
            return Dispatch(game, minion, new CardEventContext { Card = minion, Trigger = CardTrigger.MinionDefeat }, CardTrigger.MinionDefeat, pack);
        }

        /// <summary>부가 음모 등장 — 새 시스템이 처리했으면 true. (v3.15.8 — `isRevealed` 는 이번 배치가 공개인가)</summary>
        public static bool TrySideSchemeEnter(Game game, Card scheme, string pack = null, bool isRevealed = true)
        {
            Ensure();
            if (game == null || scheme == null || scheme.Def == null) return false;
            // v3.15.16 — 해결 기록 장부(항목 4): TryMinionEnter와 같은 이유(공개 중 같은 카드·같은 팩
            //   When Revealed 중복 해결 방지). 공개 밖에서는 장부를 쓰지 않는다.
            string ledgerKey = (isRevealed && game.IsRevealing)
                ? "reveal:sideschemeenter:" + (pack ?? "-") + ":" + scheme.Uid + ":" + game.RevealGeneration : null;
            if (ledgerKey != null && game.IsResolved(ledgerKey)) return true;
            bool handled = Dispatch(game, scheme, new CardEventContext { Card = scheme, Trigger = CardTrigger.SideSchemeEnter, IsRevealed = isRevealed }, CardTrigger.SideSchemeEnter, pack);
            if (handled && ledgerKey != null) game.TryMarkResolved(ledgerKey);
            return handled;
        }

        /// <summary>부가 음모 격파 — 새 시스템이 처리했으면 true.</summary>
        /// <remarks>`exceptPack` — 일반 격파 디스패치에서 빼 둘 팩(그 팩은 자기 전용 자리에서 처리된다).</remarks>
        public static bool TrySideSchemeDefeat(Game game, Card scheme, string pack = null, string exceptPack = null)
        {
            Ensure();
            if (game == null || scheme == null || scheme.Def == null) return false;
            return Dispatch(game, scheme, new CardEventContext { Card = scheme, Trigger = CardTrigger.SideSchemeDefeat }, CardTrigger.SideSchemeDefeat, pack, exceptPack);
        }

        /// <summary>장착 카드의 부착 — 핸들러가 실제로 붙였으면 true(못 붙였으면 기본 경로로 넘긴다).
        /// v3.15.21 (결정 22) — <paramref name="isRevealed"/> 로 공개/놓기를 구분해 핸들러가
        /// <c>rt.IsRevealed</c> 로 '공개될 때' 부분(고블린 글라이더 쇄도 등)만 가릴 수 있게 한다.</summary>
        public static bool TryAttach(Game game, Card card, string pack = null, bool isRevealed = true)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return false;
            List<HandlerEntry> handlers = HandlersFor(card.Def.Code, CardTrigger.Attach, pack);
            if (handlers.Count == 0) { LegacyFallbacks++; return false; }
            var rt = new CardRuntime(game)
            {
                Ctx = new CardEventContext { Card = card, Trigger = CardTrigger.Attach, IsRevealed = isRevealed }
            };
            NewSystemResolves++;
            bool placed = false;
            foreach (HandlerEntry e in handlers)
            {
                var h = e.Handler as IAttachHandler;
                if (h != null && h.Attach(rt, card)) placed = true;
            }
            return placed;
        }

        /// <summary>의무 카드의 두 번째 선택지 — 새 시스템이 처리했으면 true.</summary>
        public static bool TryObligation(Game game, Card card, string pack = null)
        {
            Ensure();
            if (game == null || card == null || card.Def == null) return false;
            return Dispatch(game, card, new CardEventContext { Card = card, Trigger = CardTrigger.Obligation }, CardTrigger.Obligation, pack);
        }

        /// <summary>
        /// 조우 카드 공개 난입 — 손패에서 등록된 난입 카드가 있으면 그 핸들러에게 묻는다.
        /// 하나라도 취소했으면 true(공개된 카드의 효과를 해결하지 않는다).
        /// </summary>
        public static bool TryTreacheryCancel(Game game, Card treachery)
        {
            Ensure();
            if (game == null || treachery == null) return false;
            // 구간1 재검수 — 향상된 스파이더센스(01004)는 "당신" 제한이 없는 히어로
            // 난입이라, 배반을 공개한 플레이어가 아닌 다른 플레이어(스파이더맨)도
            // 자기 손패에서 쓸 수 있다(내 뒤로! 26020과 같은 판정). 소유자 기준으로
            // 형태·비용·손패를 본다.
            foreach (PlayerState owner in game.PlayersInPlayerOrder())
            {
                if (owner == null || owner.Defeated) continue;
                using (game.As(owner))
                {
                    foreach (Card handCard in game.Hand.ToList())
                    {
                        if (handCard == null || handCard.Def == null) continue;
                        List<HandlerEntry> handlers = HandlersFor(handCard.Def.Code, CardTrigger.Interrupt);
                        if (handlers.Count == 0) continue;
                        var rt = new CardRuntime(game);
                        NewSystemResolves++;
                        foreach (HandlerEntry e in handlers)
                        {
                            var h = e.Handler as IInterruptHandler;
                            if (h != null && h.TryCancel(rt, handCard, treachery)) return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool Dispatch(Game game, Card card, CardEventContext ctx, CardTrigger trigger, string pack = null, string exceptPack = null)
        {
            // v3.8.4 — 조우 카드(조우 팩트 · 적 · 부가 음모 · 배반 · 의무 · 장착)의 능력은
            // 그 해결 동안 '조우 측 효과'로 표시된다. 위기(Crisis)가 있어도 메인 음모 위협을
            // 제거할 수 있는 쪽이기 때문이다(원작 RRG: 조우 카드 능력은 영향을 받지 않는다).
            // 로그 추적: 핸들러 안의 하드코딩 이름 로그는 이 카드의 것으로 확정한다.
            using (LogNameTracker.Scope(card))
            {
                if (card != null && card.Def != null && card.Def.Faction == Faction.Encounter)
                {
                    using (game.AsEncounterEffect()) return DispatchCore(game, card, ctx, trigger, pack, exceptPack);
                }
                return DispatchCore(game, card, ctx, trigger, pack, exceptPack);
            }
        }

        private static bool DispatchCore(Game game, Card card, CardEventContext ctx, CardTrigger trigger, string pack, string exceptPack)
        {
            CardEffectDef def = null;
            // 팩 한정 호출(pack != null)은 그 팩 핸들러만 본다 — 팩별 디스패처가 서로의 카드를 가로채지 않게.
            // (v3.15.16 — 처리 여부를 먼저 가려야 Limit 게이트가 미등록 카드를 소모하지 않는다.
            //  팩 폴백(TryResolveEvent → ResolveWave2Event → …)에서 두 번 차감되는 것을 막는다.)
            // 구간17 재검수 A4 — 등장 핸들러가 없는 가디언 동료도 영광의 불꽃을 받는다.
            if (trigger == CardTrigger.AllyEnter) game.Wave3ApplyFlameTo(card);
            bool hasJson = pack == null && _effects.TryGetValue(card.Def.Code, out def) && def.Has(trigger);
            List<HandlerEntry> handlers = hasJson ? NoHandlers : HandlersFor(card.Def.Code, trigger, pack, exceptPack);
            if (!hasJson && handlers.Count == 0)
            {
                LegacyFallbacks++;
                return false;
            }

            // v3.15.16 — Limit once per 공용 게이트(RRG p.26-27 Limit).
            //   개시 시점에 차감한다: 효과가 나중에 취소돼도(PlayCanceledException) 소진은 남는다.
            //   한도가 찼으면 이벤트·발동은 기존 03015 패턴대로 취소 예외를 던져 비용·카드를 되돌리고,
            //   그 외 시점(등장 등)은 효과만 건너뛴다.
            //   (def 는 JSON 효과 여부와 무관하게 넘긴다 — 정형 효과 없이 limit 만 선언한 카드도 게이트를 타야 한다.)
            if (!LimitGatePass(game, card, trigger, def))
            {
                if (trigger == CardTrigger.Event || trigger == CardTrigger.Activate)
                    throw new Game.PlayCanceledException();
                return true;
            }

            // 정리 3단계 항목8 — 동료 진입 반응 공용 연기 큐: 공개 과정 중 격발된
            // 진입 반응은 핸들러/정형 효과 구분 없이 여기서 한 번에 공개 종료 뒤로
            // 미룬다(종전에는 핸들러마다 따로 연기해 브라더 부두·재판 콜슨·재판
            // 스파이더걸처럼 빠진 경로가 있었다). 진입 상태·난입·정적 재계산은
            // AllyEnterReactionDefers가 걸러 지금 해결한다. 연기된 실행 안의
            // 핸들러 개별 TryDeferRevealResponse는 플러시 시점에 공개가 끝나 있어
            // 그대로 통과하므로 이중 연기는 되지 않는다.
            bool enterForced;
            if (trigger == CardTrigger.AllyEnter && Game.AllyEnterReactionDefers(card.Def, out enterForced) &&
                game.DeferAllyEnterReaction(card,
                    () => DispatchCoreExecute(game, card, ctx, trigger, def, hasJson, handlers), enterForced))
                return true;

            return DispatchCoreExecute(game, card, ctx, trigger, def, hasJson, handlers);
        }

        private static bool DispatchCoreExecute(Game game, Card card, CardEventContext ctx, CardTrigger trigger,
            CardEffectDef def, bool hasJson, List<HandlerEntry> handlers)
        {
            // 2026-12-18 — 효과 출처는 지금 해결 중인 카드다. 메이크 더 콜처럼
            // 바깥 이벤트 안에서 동료가 들어오면, 동료의 진입 반응 창이 바깥
            // 이벤트(메이크 더 콜) 반응으로 표시되던 문제. 중첩 디스패치가
            // 안쪽 카드로 범위를 다시 열어야 출처가 그 카드로 바뀐다.
            using (game.EffectScope(card))
            {
            if (hasJson)
            {
                var rt = new CardRuntime(game) { Ctx = ctx };   // v3.15.8 — 공개/놓기 문맥
                NewSystemResolves++;
                CardEffectInterpreter.Run(rt, ctx, def.For(trigger));
                return true;
            }

            if (handlers.Count > 0)
            {
                var rt = new CardRuntime(game) { Ctx = ctx };   // v3.15.8 — 핸들러가 rt.IsRevealed 를 본다
                NewSystemResolves++;
                foreach (HandlerEntry e in handlers)
                {
                    switch (trigger)
                    {
                        case CardTrigger.Event:
                            var ev = e.Handler as IEventCardHandler;
                            if (ev != null) ev.ResolveEvent(rt, card, ctx.Pay);
                            break;
                        case CardTrigger.AllyEnter:
                            var al = e.Handler as IAllyEnterHandler;
                            if (al != null) al.OnEnterPlay(rt, card);
                            break;
                        case CardTrigger.Activate:
                            var ac = e.Handler as IActivateHandler;
                            if (ac != null) ac.Activate(rt, card);
                            break;
                        case CardTrigger.Treachery:
                            var tr = e.Handler as ITreacheryHandler;
                            if (tr != null) tr.ResolveWhenRevealed(rt, card);
                            break;
                        case CardTrigger.Boost:
                            var bo = e.Handler as IBoostHandler;
                            if (bo != null) bo.ResolveBoost(rt, card, ctx.Flags.ContainsKey("attackDealtDamage") && ctx.Flags["attackDealtDamage"]);
                            break;
                        case CardTrigger.MinionEnter:
                            var me = e.Handler as IMinionEnterHandler;
                            if (me != null) me.OnMinionEnter(rt, card);
                            break;
                        case CardTrigger.MinionDefeat:
                            var md = e.Handler as IMinionDefeatHandler;
                            if (md != null) md.OnMinionDefeated(rt, card);
                            break;
                        case CardTrigger.SideSchemeEnter:
                            var se = e.Handler as ISideSchemeEnterHandler;
                            if (se != null) se.OnSideSchemeEnter(rt, card);
                            break;
                        case CardTrigger.SideSchemeDefeat:
                            var sd = e.Handler as ISideSchemeDefeatHandler;
                            if (sd != null) sd.OnSideSchemeDefeated(rt, card);
                            break;
                        case CardTrigger.Attach:
                            var at = e.Handler as IAttachHandler;
                            if (at != null) at.Attach(rt, card);
                            break;
                        case CardTrigger.Obligation:
                            var ob = e.Handler as IObligationHandler;
                            if (ob != null) ob.ResolveSecondOption(rt, card);
                            break;
                    }
                }
                return true;
            }
            }

            LegacyFallbacks++;
            return false;
        }

        /// <summary>
        /// v3.15.16 — Limit once per 공용 게이트. 이 디스패치가 실제로 처리할 카드에 한도 규칙이
        /// 있으면 개시 시점에 1회 차감하고 true, 한도가 찼으면 안내 문구를 남기고 false.
        /// 규칙은 정형 효과의 "limit" 선언이 우선이고, 없으면 코드 표(LimitRegistry)를 쓴다.
        /// </summary>
        private static bool LimitGatePass(Game game, Card card, CardTrigger trigger, CardEffectDef def)
        {
            if (game == null || game.LimitUsage == null) return true;
            LimitRule rule = null;
            if (def != null) rule = def.LimitFor(trigger);
            if (rule == null) LimitRegistry.TryGet(card.Def.Code, trigger, out rule);
            if (rule == null) return true;
            if (game.LimitUsage.TryConsume(rule, card, game.Active)) return true;
            game.Say(Josa.Eun(card.Name) + " " + LimitUsage.PeriodKo(rule.Period) + "당 " + rule.Max +
                LimitUsage.CountWord(trigger) + "만 사용할 수 있습니다. (이번 " +
                LimitUsage.PeriodKo(rule.Period) + "에 이미 사용)");
            return false;
        }

        private static readonly List<HandlerEntry> NoHandlers = new List<HandlerEntry>();

        private static List<HandlerEntry> HandlersFor(string code, CardTrigger trigger, string pack = null, string exceptPack = null)
        {
            List<HandlerEntry> list;
            if (code == null || !_handlers.TryGetValue(code, out list) || list.Count == 0) return NoHandlers;
            // 같은 코드·시점 핸들러가 하나뿐인 경우(대부분) 정렬·할당을 건너뛴다.
            // pack == null → 팩 구분 없음 / pack == "" → **팩 미지정 핸들러만**(코어 디스패치) / 그 외 → 그 팩만.
            // exceptPack → pack == null 일 때 그 팩만 빼 준다(카드가 자기 전용 자리에서 처리되는 경우).
            var matched = new List<HandlerEntry>();
            foreach (HandlerEntry e in list)
            {
                if (e.Attribute.Trigger != trigger) continue;
                if (exceptPack != null && e.Attribute.Pack == exceptPack) continue;
                if (pack == null) matched.Add(e);
                else if (pack.Length == 0) { if (string.IsNullOrEmpty(e.Attribute.Pack)) matched.Add(e); }
                else if (e.Attribute.Pack == pack) matched.Add(e);
            }
            if (matched.Count <= 1) return matched;
            matched.Sort((a, b) =>
            {
                int c = a.Attribute.Order.CompareTo(b.Attribute.Order);
                return c != 0 ? c : string.CompareOrdinal(a.Type.FullName, b.Type.FullName);
            });
            return matched;
        }

        // ─────────────────────────────────────────────── 로딩

        private static void Ensure()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                string json = ReadEffectsJson();
                if (json != null)
                {
                    foreach (KeyValuePair<string, CardEffectDef> kv in CardEffectParser.Parse(json))
                        _effects[kv.Key] = kv.Value;
                }
            }
            catch (Exception ex)
            {
                // 데이터가 깨져도 게임은 기존 switch 로 완전히 돌아간다(안전한 폴백).
                _loadError = ex.GetType().Name + ": " + ex.Message;
            }

            try
            {
                BuildHandlerRegistry();
            }
            catch (Exception ex)
            {
                _loadError = (_loadError == null ? "" : _loadError + " / ") + "핸들러: " + ex.Message;
            }
        }

        private static void BuildHandlerRegistry()
        {
            Assembly asm = typeof(CardSystem).Assembly;
            foreach (Type t in asm.GetTypes().OrderBy(x => x.FullName, StringComparer.Ordinal))
            {
                if (t.IsAbstract || t.IsInterface || t.IsGenericTypeDefinition) continue;
                object[] attrs = t.GetCustomAttributes(typeof(CardHandlerAttribute), false);
                if (attrs.Length == 0) continue;
                if (!typeof(ICardHandler).IsAssignableFrom(t)) continue;

                ICardHandler instance;
                try { instance = (ICardHandler)Activator.CreateInstance(t); }
                catch { continue; }

                foreach (CardHandlerAttribute a in attrs.Cast<CardHandlerAttribute>())
                {
                    List<HandlerEntry> list;
                    if (!_handlers.TryGetValue(a.Code, out list))
                    {
                        list = new List<HandlerEntry>();
                        _handlers[a.Code] = list;
                    }
                    list.Add(new HandlerEntry { Handler = instance, Attribute = a, Type = t });
                }
            }
        }

        private static string ReadEffectsJson()
        {
            Assembly asm = typeof(CardSystem).Assembly;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (!name.EndsWith(EffectsFileName, StringComparison.OrdinalIgnoreCase)) continue;
                using (Stream s = asm.GetManifestResourceStream(name))
                using (var r = new StreamReader(s))
                    return r.ReadToEnd();
            }

            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "Data", EffectsFileName),
                Path.Combine(AppContext.BaseDirectory, EffectsFileName),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "MarvelChampionsPC.Engine", "Data", EffectsFileName),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Data", EffectsFileName),
            };
            foreach (string c in candidates)
                if (File.Exists(c)) return File.ReadAllText(c);
            return null;
        }

        /// <summary>핸들러 등록 상태(검증기용) — 코드·시점·타입 이름.</summary>
        public static List<string> HandlerRegistrations()
        {
            Ensure();
            var list = new List<string>();
            foreach (KeyValuePair<string, List<HandlerEntry>> kv in _handlers.OrderBy(k => k.Key, StringComparer.Ordinal))
                foreach (HandlerEntry e in kv.Value.OrderBy(x => x.Attribute.Order))
                    list.Add(kv.Key + "|" + e.Attribute.Trigger + "|" + e.Type.FullName);
            return list;
        }

        /// <summary>핸들러 인스턴스(테스트·검증용).</summary>
        public static IReadOnlyList<ICardHandler> HandlerInstances()
        {
            Ensure();
            return _handlers.Values.SelectMany(v => v).Select(e => e.Handler).Distinct().ToList();
        }
    }
}
