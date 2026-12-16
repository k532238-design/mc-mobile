using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.18 — Limit 미이관 32개(A) + 팔콘 자원 종류·트롤 핍 한도 확인(H).
    ///
    /// A — 레지스트리에 목록만 있고 카드별 플래그가 강제하던 32개 능력을 공용 게이트
    ///     (LimitUsage.CanUse/TryConsume 직접 호출)로 이관했다(RRG p.26-27 Limit).
    ///     옛 플래그 쓰기는 골든·테스트 호환용 사용 표시로만 남는다.
    ///     대표 케이스:
    ///      1. 레지스트리 전수 — 32개 규칙이 기간·범위대로 있고 전부 강제된다.
    ///         의도적 미강제 2개(04104·04134)는 그대로, 트롤 핍(21032)은 규칙 자체가 없다(H).
    ///      2. 그웬 스테이시(27001b) — 기존 강제 없음 → 게이트가 새로 막는다.
    ///      3. 키티 프라이드(32030b) — 옛 플래그는 풀리는 곳이 없어 게임당 1회였다 → 라운드마다 다시 쓴다.
    ///      4. 나타샤 로마노프(08001b) — 원문은 단계당 1회인데 옛 플래그는 라운드당 1회였다 → 단계가 바뀌면 다시 쓴다.
    ///      5. 초능력 남매(14001b·15001b) — 피에트로·완다 각자의 능력이라 따로 센다.
    ///      6. 아이언하트(29001b·29002b·29003b) — 현재 버전 규칙만 차감한다(레벨 업하면 다른 카드라 같은 라운드 재사용 가능 — 확정 결정).
    ///      7. 도시의 거리(27065) — 공유 카드 "per player" 라 플레이어별로 센다(PerPlayer).
    ///      8. 스타로드(17001a) — 호출부 게이트. 결제 취소로 롤백돼도 게이트 소진은 남는다.
    /// H — 팔콘(29015): 원문 "spend a [energy] resource" — [mental] 만으로는 못 내고,
    ///     [energy] 를 내면 준비시킨다. 트롤 핍(21032)은 원문에 한도 문구가 없어 한도를 만들지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31518LimitRemaining(StubUi ui)
        {
            Game g;
            LimitRule rule;

            // ══════════════════════════════════════════ A1. 레지스트리 전수
            Section("v3.15.18 — Limit 남은 32개: 레지스트리 전수");
            var expected = new[]
            {
                Tuple.Create("22001b", "cybernetic-upgrades", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("32030b", "phase-control", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("33001b", "constant-training", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("06001a", "have-at-thee", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("21031a", "battle-mage", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("04001b", "weapon-of-choice", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("04031b", "double-agent", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("06001b", "worthy", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("08001b", "mission-prep", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("09001b", "natural-talent", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("10001b", "experimental-research", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("13001b", "girl", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("14001b", "superpowered-siblings", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("15001b", "superpowered-siblings", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("15010", "response", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("17001a", "what-could-go-wrong", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("23001b", "action", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("26001a", "density-manipulation", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("26014", "interrupt", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("27001a", "dizzying-reflexes", LimitPeriod.Phase, LimitScope.PerInstance),
                Tuple.Create("27001b", "action", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("29001b", "child-prodigy", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("29002b", "child-prodigy", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("29003b", "child-prodigy", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("33001a", "optic-blast", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("36001a", "weather-control", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("37001a", "charge-de-card", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("38001a", "skin-contact", LimitPeriod.Round, LimitScope.PerInstance),
                Tuple.Create("16073b", "action", LimitPeriod.Round, LimitScope.PerPlayer),
                Tuple.Create("16085a", "action", LimitPeriod.Round, LimitScope.PerPlayer),
                Tuple.Create("27065", "action", LimitPeriod.Round, LimitScope.PerPlayer),
                Tuple.Create("27136", "forced-response", LimitPeriod.Round, LimitScope.PerPlayer),
            };
            Check(expected.Length == 32, "이관 대상은 32개", expected.Length.ToString());
            foreach (var e in expected)
            {
                LimitRule r = LimitRegistry.ForAbility(e.Item1, e.Item2);
                Check(r != null && r.Enforced && r.Max == 1 && r.Period == e.Item3 && r.Scope == e.Item4,
                    e.Item1 + " " + e.Item2 + " — 규칙 존재·강제·기간·범위",
                    r == null ? "규칙 없음" : r.Period + "/" + r.Scope + "/Enforced=" + r.Enforced);
            }
            // 의도적 미강제 2개는 그대로 둔다(공격/활성화당 1회 — 해결 뒤 스스로 버려진다).
            Check(!LimitRegistry.ForAbility("04104", "forced-interrupt").Enforced, "04104 — 의도적 미강제 유지");
            Check(!LimitRegistry.ForAbility("04134", "forced-interrupt").Enforced, "04134 — 의도적 미강제 유지");
            // H — 트롤 핍(21032) 원문에는 한도 문구가 없다. 규칙을 만들지 않는다.
            Check(!LimitRegistry.ByCode.ContainsKey("21032"), "21032 트롤 핍 — 한도 문구가 없어 규칙 없음");

            // ══════════════════════════════════════════ A2. 그웬 스테이시 — 신규 강제
            Section("v3.15.18 — 그웬 스테이시(27001b): 라운드 1회 신규 강제");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ghost-spider");
            g.Form = Form.AlterEgo;
            Card george = g.NewCard("27007");
            george.Zone = Zone.Play;
            george.Exhausted = true;
            g.Play.Add(george);
            ui.Chooser = p => p.Title == "그웬 스테이시" ? p.IndexOfTag("ready") : 0;   // 조지 스테이시를 준비시킨다(티켓 선택지 유무와 무관하게 태그로 고른다)
            rule = LimitRegistry.ForAbility("27001b", "action");
            g.SmGhostSpiderAlterAbility();
            Check(!george.Exhausted, "그웬 스테이시 — 조지 스테이시 준비");
            Check(g.LimitUsage.Used(rule, g.Identity, g.Active) == 1, "그웬 스테이시 — 게이트에 1회 차감");
            george.Exhausted = true;
            g.SmGhostSpiderAlterAbility();
            Check(george.Exhausted, "그웬 스테이시 — 같은 라운드 두 번째는 막힌다");
            Check(g.LimitUsage.Used(rule, g.Identity, g.Active) == 1, "그웬 스테이시 — 두 번째 차감 없음");
            g.LimitUsage.ResetRoundCounts();
            g.SmGhostSpiderAlterAbility();
            Check(!george.Exhausted, "그웬 스테이시 — 다음 라운드에는 다시 사용 가능");

            // ══════════════════════════════════════════ A3. 키티 프라이드 — 게임당 1회 버그 수정
            Section("v3.15.18 — 키티 프라이드(32030b): 라운드마다 다시 사용");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;
            rule = LimitRegistry.ForAbility("32030b", "phase-control");
            Check(g.W6Solid, "위상 제어 — 처음에는 고체 상태");
            g.W6PhaseControl();
            Check(g.W6Phased, "위상 제어 — 위상 상태로 전환");
            Check(g.Active.W6PhaseControlUsed, "위상 제어 — 사용 표시(호환용)도 남는다");
            g.W6PhaseControl();
            Check(g.W6Phased, "위상 제어 — 같은 라운드 두 번째는 막힌다");
            g.LimitUsage.ResetRoundCounts();
            g.W6PhaseControl();
            Check(g.W6Solid, "위상 제어 — 다음 라운드에는 다시 사용 가능(옛 플래그는 영영 안 풀렸다)");

            // ══════════════════════════════════════════ A4. 나타샤 — 단계당 1회
            Section("v3.15.18 — 임무 준비(08001b): 단계당 1회");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
            g.Form = Form.AlterEgo;
            g.Phase = Phase.Player;
            Card prep = g.NewCard("08002");
            int hand0 = g.Hand.Count;
            g.OnPreparationPlayed(prep);
            Check(g.Hand.Count == hand0 + 1, "임무 준비 — 준비 카드를 내면 1장 뽑는다");
            g.OnPreparationPlayed(prep);
            Check(g.Hand.Count == hand0 + 1, "임무 준비 — 같은 단계 두 번째는 뽑지 않는다");
            g.Phase = Phase.Villain;
            g.OnPreparationPlayed(prep);
            Check(g.Hand.Count == hand0 + 2, "임무 준비 — 단계가 바뀌면 다시 뽑는다(옛 플래그는 라운드당 1회였다)");
            g.Phase = Phase.Player;

            // ══════════════════════════════════════════ A5. 초능력 남매 — 각자 따로
            Section("v3.15.18 — 초능력 남매(14001b·15001b): 각자 따로 센다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;
            while (g.Hand.Count < 2) g.TestAddToHand("14003");
            g.AlterEgoSpecial();
            Check(g.LimitUsage.Used(LimitRegistry.ForAbility("14001b", "superpowered-siblings"), g.Identity, g.Active) == 1,
                "초능력 남매 — 피에트로 게이트에 1회 차감");
            Check(g.LimitUsage.CanUse(LimitRegistry.ForAbility("15001b", "superpowered-siblings"), g.Identity, g.Active),
                "초능력 남매 — 완다 쪽 한도는 따로 남아 있다");
            int hand1 = g.Hand.Count;
            g.AlterEgoSpecial();
            Check(g.Hand.Count == hand1, "초능력 남매 — 같은 라운드 두 번째는 막힌다");

            // ══════════════════════════════════════════ A6. 아이언하트 — 현재 버전만 차감(레벨 업 재사용 가능)
            Section("v3.15.18 — 어린 천재(29001b·29002b·29003b): 현재 버전 규칙만 차감");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ironheart");
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.First(o => o.Type == "mental" || o.Type == "wild");
                res.Used.Add(opt);
                return res;
            };
            g.IronheartChildProdigy();
            ui.PayOverride = null;
            // 확정 결정: 버전이 바뀌면 다른 카드라 제한이 새로 걸린다 — 현재 버전(29001b)만 차감되고
            // 레벨 업 뒤 버전(29002b·29003b)의 어린 천재는 같은 라운드에도 다시 쓸 수 있다.
            Check(g.LimitUsage.Used(LimitRegistry.ForAbility("29001b", "child-prodigy"), g.Identity, g.Active) == 1,
                "어린 천재 — 현재 버전(29001b) 규칙 차감");
            foreach (string code in new[] { "29002b", "29003b" })
                Check(g.LimitUsage.Used(LimitRegistry.ForAbility(code, "child-prodigy"), g.Identity, g.Active) == 0,
                    "어린 천재 — " + code + " 규칙은 차감 없음(레벨 업하면 같은 라운드 재사용 가능)");
            int progress0 = g.W5FProgress;
            g.Identity.Exhausted = false;
            g.IronheartChildProdigy();
            Check(g.W5FProgress == progress0, "어린 천재 — 같은 라운드 두 번째는 막힌다");

            // ══════════════════════════════════════════ A7. 도시의 거리 — PerPlayer
            Section("v3.15.18 — 도시의 거리(27065): 플레이어당 라운드 1회");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "down_to_earth", "ghost-spider");
            g.FlipForm();
            ui.Chooser = p => 0;
            rule = LimitRegistry.ForAbility("27065", "action");
            int sand0 = g.SmSandCounters;
            g.SmCityStreetsAction();
            Check(g.SmSandCounters < sand0, "도시의 거리 — 모래 카운터 제거");
            Check(g.LimitUsage.Used(rule, g.SmCityStreets, g.Active) == 1, "도시의 거리 — 게이트에 1회 차감");
            Check(!g.LimitUsage.CanUse(rule, g.SmCityStreets, g.Active), "도시의 거리 — 같은 플레이어는 다시 못 쓴다");
            var other = new PlayerState(g, 1);
            Check(g.LimitUsage.CanUse(rule, g.SmCityStreets, other),
                "도시의 거리 — 다른 플레이어의 한도는 따로 남아 있다(PerPlayer)");
            g.Identity.Exhausted = false;
            int sand1 = g.SmSandCounters;
            g.SmCityStreetsAction();
            Check(g.SmSandCounters == sand1, "도시의 거리 — 같은 라운드 두 번째는 막힌다");

            // ══════════════════════════════════════════ A8. 스타로드 — 호출부 게이트·취소 소진
            Section("v3.15.18 — 무모한 계획(17001a): 호출부 게이트, 취소해도 소진");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            ui.Chooser = p => 0;
            g.ChangeHeroForm(false);
            rule = LimitRegistry.ForAbility("17001a", "what-could-go-wrong");
            g.TestAddToHand("01090");               // 힘 — [physical] ×2 (할인 뒤 비용 2를 낼 수 있게)
            Card nova = g.TestAddToHand("17002");   // 노바 프라임 — 비용 5, 할인하면 2
            ui.PayOverride = r => new PaymentResult { Cancelled = true };
            g.PlayCard(nova);
            ui.PayOverride = null;
            Check(g.Hand.Contains(nova), "무모한 계획 — 결제 취소로 카드 플레이가 롤백된다");
            Check(!g.StarLordDiscountUsed, "무모한 계획 — 옛 플래그는 롤백으로 되돌아간다");
            Check(g.LimitUsage.Used(rule, g.Identity, g.Active) == 1,
                "무모한 계획 — 취소된 개시도 게이트 한도에 산다(RRG Limit)");
            int facedown0 = g.FacedownEncounterCount;
            Card ev = g.TestAddToHand("17004");     // 배짱 승부 — 비용 2
            g.PlayCard(ev);
            Check(g.FacedownEncounterCount == facedown0, "무모한 계획 — 같은 라운드 두 번째 카드에는 할인이 없다");

            // ══════════════════════════════════════════ H. 팔콘 — [energy] 전용
            Section("v3.15.18 — 팔콘(29015): [energy] 자원만 받는다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            ui.PayOverride = null;
            Card falcon = g.NewCard("29015");
            falcon.Zone = Zone.Play;
            g.Play.Add(falcon);
            Card patriot = g.NewCard("29016");      // 패트리어트 — [[챔피언]] 동료
            patriot.Zone = Zone.Play;
            patriot.Exhausted = true;
            g.Play.Add(patriot);
            g.RefreshGrantedTraits();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card mental = g.TestAddToHand("01089"); // 천재 — [mental] ×2
            g.W5FAfterAllyAction(falcon, "attack", g.Villain);
            Check(patriot.Exhausted, "팔콘 — [mental] 자원만으로는 반응을 쓸 수 없다");
            Check(g.Hand.Contains(mental), "팔콘 — [mental] 카드는 손에 남는다");
            Card energy = g.TestAddToHand("01093"); // 불굴의 의지 — [energy]
            g.W5FAfterAllyAction(falcon, "attack", g.Villain);
            Check(!patriot.Exhausted, "팔콘 — [energy] 를 내면 다른 챔피언을 준비시킨다");
            Check(!g.Hand.Contains(energy), "팔콘 — [energy] 카드가 비용으로 버려진다");
            Check(g.Hand.Contains(mental), "팔콘 — [mental] 카드는 그대로 남는다");
        }
    }
}
