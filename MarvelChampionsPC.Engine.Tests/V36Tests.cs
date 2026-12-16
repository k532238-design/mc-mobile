using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.6 — 패치 검증.
    ///  · 타워 디펜스: 상대가 체력을 가진 동안 격파 불가(체력 0 유지) → 둘 다 0 이면 함께 격파
    ///  · 메인 음모 시작 위협(BaseThreat) — 시작·진행 시 인쇄값 × 인원 (캉 3B 는 고정값)
    ///  · 2인 대납(다른 플레이어의 자원 카드로 결제) — 위험(Peril) 해결 중 차단
    ///  · 다른 플레이어의 [행동] 카드를 내 턴에 사용
    ///  · 24027 미스터 피어 — 추가 비용을 낼 수 없으면 준비 선택 자체를 막는다
    /// </summary>
    public static partial class Program
    {
        private static void V36Patch(StubUi ui)
        {
            Game g;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };

            // ══════════════════════════════════════════ 1. 타워 디펜스 두 빌런
            Section("v3.6 — 타워 디펜스: 두 빌런은 함께 격파된다 (10)");
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            var prox = g.CrewVillains.First(g.TdIsProxima);
            var cor = g.CrewVillains.First(g.TdIsCorvus);
            int proxMax = prox.MaxHp;
            prox.Damage = proxMax;
            g.TdVillainDefeated(prox);
            Check(prox.Damage == proxMax, "한쪽만 0 — 체력을 1로 되돌리지 않고 0 으로 유지", "Damage " + prox.Damage + "/" + proxMax);
            Check(g.CrewVillains.Count == 2 && !g.GameEnded, "한쪽만 0 — 아직 격파되지 않는다");
            Check(g.CrewVillains.Contains(prox) && !g.CrewVillains.Any(v => v.Def.Code == "21093"), "한쪽만 0 — 단계도 넘어가지 않는다");

            // 0 인 빌런을 다시 쳐도 그대로
            int dmgBefore = prox.Damage;
            g.DealDamage(prox, 5, false, "테스트");
            Check(prox.Damage == dmgBefore, "체력 0 인 빌런을 다시 공격해도 0 유지", "Damage " + prox.Damage);

            // 다른 쪽이 0 이 되는 순간 둘 다 다음 단계
            g.DealDamage(cor, cor.MaxHp, false, "테스트");
            Check(!g.GameEnded, "둘 다 0 — 게임이 끝나지 않는다(단계 I→II)");
            Check(g.CrewVillains.Count == 2, "둘 다 0 — 빌런 2명이 다음 단계로", string.Join(",", g.CrewVillains.Select(v => v.Def.Code)));
            Check(g.CrewVillains.Any(v => v.Def.Code == "21093") && g.CrewVillains.Any(v => v.Def.Code == "21096"),
                "둘 다 0 — 프로시마 II · 코버스 II 동시 등장", string.Join(",", g.CrewVillains.Select(v => v.Def.Code)));
            Check(g.CrewVillains.All(v => v.Damage == 0) && g.CrewVillains.All(v => v.MaxHp == v.Def.Hp),
                "새 단계는 피해 0 · 체력 인쇄값", string.Join(",", g.CrewVillains.Select(v => v.MaxHp.ToString())));
            Check(g.ActiveCrewVillain != null && g.Villain == g.CrewVillains[g.ActiveCrewIndex], "활성 빌런이 새 카드로 이어진다");

            // 최종 단계 — 둘 다 0 이면 승리
            var p2v = g.CrewVillains.First(g.TdIsProxima);
            var c2v = g.CrewVillains.First(g.TdIsCorvus);
            g.DealDamage(p2v, p2v.MaxHp, false, "테스트");
            Check(!g.GameEnded && p2v.Damage == p2v.MaxHp, "최종 단계 — 한쪽만 0 이면 아직 승리 아님");
            g.DealDamage(c2v, c2v.MaxHp, false, "테스트");
            Check(g.GameEnded && g.PlayerWon, "최종 단계 — 둘 다 0 이면 승리");

            // 전문가 — II 에서 시작해 III 로
            g = NewSetup(ui, "tower_defense", Difficulty.Expert, "armies_of_titan", "spectrum");
            var pe = g.CrewVillains.First(g.TdIsProxima);
            var ce = g.CrewVillains.First(g.TdIsCorvus);
            Check(pe.Def.Code == "21093" && ce.Def.Code == "21096", "전문가 — II 단계로 시작", pe.Def.Code + "/" + ce.Def.Code);
            g.DealDamage(pe, pe.MaxHp, false, "테스트");
            g.DealDamage(ce, ce.MaxHp, false, "테스트");
            Check(g.CrewVillains.Any(v => v.Def.Code == "21094") && g.CrewVillains.Any(v => v.Def.Code == "21097"),
                "전문가 — 둘 다 0 이면 III 동시 등장", string.Join(",", g.CrewVillains.Select(v => v.Def.Code)));

            // 비활성 빌런을 MoveDamage 로 0 으로 만들어도 같은 규칙
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            var p3 = g.CrewVillains.First(g.TdIsProxima);
            var c3 = g.CrewVillains.First(g.TdIsCorvus);
            g.MoveDamage(c3, c3.MaxHp, "테스트");
            Check(c3.Damage == c3.MaxHp && g.CrewVillains.Count == 2, "피해 이동으로도 0 유지(격파 아님)");
            g.MoveDamage(p3, p3.MaxHp, "테스트");
            Check(g.CrewVillains.Any(v => v.Def.Code == "21093"), "피해 이동 경로도 둘 다 0 이면 단계 진행");

            // 체력 0 인 빌런이 활성이어도 활성화는 그대로(격파 전)
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            var p4 = g.CrewVillains.First(g.TdIsProxima);
            p4.Damage = p4.MaxHp;
            g.TdVillainDefeated(p4);
            g.SetTdActive(g.CrewVillains.IndexOf(p4), "테스트");
            Check(g.Villain == p4 && g.Villain.Damage == g.Villain.MaxHp, "체력 0 빌런도 아직 활성 빌런이 될 수 있다");

            // ══════════════════════════════════════════ 2. 메인 음모 시작 위협
            Section("v3.6 — 메인 음모 시작 위협(BaseThreat) (9)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.Threat == 0, "라이노 1B — 시작 위협 0 (인쇄값 없음)", g.Threat.ToString());

            g = NewSetup(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord");
            Check(g.MainScheme.Def.Code == "16082b", "박물관 탈출 — 1B 사라진 밀라노", g.MainScheme.Def.Code);
            Check(g.Threat == 7, "박물관 탈출 1B — 시작 위협 7 (1인)", g.Threat.ToString());

            g = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            Check(g.Threat == 2, "위험한 사업 1B — 시작 위협 2", g.Threat.ToString());

            g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            Check(g.Threat == 2, "뮤타젠 방출 1B — 시작 위협 2", g.Threat.ToString());

            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            Check(g.Threat == 1 && g.TdSchemes[1].Threat == 1, "타워 디펜스 — 두 메인 음모 모두 시작 위협 1",
                g.Threat + " / " + g.TdSchemes[1].Threat);

            g = NewSetup(ui, "venom_goblin", Difficulty.Normal, "goblin_gear", "spider-ham");
            Check(g.SmMains[0].Threat == 1 && g.SmMains[1].Threat == 2 && g.SmMains[2].Threat == 0,
                "베놈 고블린 — 메인 음모 3장 시작 위협 1/2/0",
                string.Join("/", g.SmMains.Select(s => s.Threat.ToString())));

            // v3.7 (3-2) — 1B 는 위협이 꽉 차면 패배하고, 마지막 위협을 제거해야 2B 로 진행한다.
            g = NewSetup(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord");
            g.Threat = g.MainSchemeMax;
            g.CheckMainSchemeThreshold();
            Check(g.GameEnded && !g.PlayerWon, "박물관 탈출 1B — 위협이 꽉 차면 패배");

            g = NewSetup(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord");
            ui.Chooser = p => -1;
            g.RemoveThreat(g.MainScheme, 99, "테스트");
            Check(g.MainScheme.Def.Code == "16083b", "박물관 탈출 — 마지막 위협 제거로 2B 로 진행", g.MainScheme.Def.Code);
            Check(g.Threat == 11, "박물관 탈출 2B — 시작 위협 11", g.Threat.ToString());

            // 2인 — 인원 수만큼 (per_hero)
            g = NewDuo(ui, "collector2", Difficulty.Normal, "menagerie_medley", "star-lord", "gamora");
            Check(g.Threat == 14, "박물관 탈출 1B (2인) — 시작 위협 14", g.Threat.ToString());

            // 캉 3B 는 인쇄 고정값(×인원 아님)
            Check(CardDatabase.Get("11010").BaseThreatFixed && CardDatabase.Get("11010").BaseThreat == 1,
                "캉 11010 — 고정 시작 위협 1 플래그");

            // ══════════════════════════════════════════ 3. 2인 대납
            Section("v3.6 — 2인 대납: 다른 플레이어의 자원 카드로 결제 (9)");
            var ui2 = new StubUi();
            ui2.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };
            Game dg = NewDuo(ui2);
            PlayerState p1 = dg.Players[0], p2 = dg.Players[1];
            ClearHand(dg, p1);
            ClearHand(dg, p2);
            Card p2res = dg.NewCard("01088");   // 에너지 2
            p2res.Zone = Zone.Hand;
            p2.Hand.Add(p2res);
            List<ResourceOption> helpOpts;
            using (dg.As(p1)) helpOpts = dg.BuildPaymentOptions(null).Where(o => o.Source == "help").ToList();
            Check(helpOpts.Count > 0, "대납 선택지가 생긴다", helpOpts.Count.ToString());
            Check(helpOpts.All(o => o.HelpFrom == p2 && o.HelpFromIndex == 1), "대납 선택지는 상대 플레이어를 가리킨다");
            Check(helpOpts.Any(o => o.Label.Contains("대납")), "대납 선택지 라벨에 '대납' 표시", helpOpts.FirstOrDefault()?.Label);

            // 실제 결제 — P1 이 1코스트 카드를 상대 자원으로 낸다
            Card playMe = dg.NewCard("01006");   // 메이 숙부 cost 1
            playMe.Zone = Zone.Hand;
            playMe.Owner = p1;
            p1.Hand.Add(playMe);
            int p2DiscardBefore = p2.Discard.Count;
            using (dg.As(p1)) dg.PlayCard(playMe);
            Check(p1.Play.Contains(playMe), "P1 카드가 플레이 영역에 놓인다", string.Join(",", p1.Play.Select(c => c.Def.Code)));
            Check(p2.Discard.Contains(p2res), "대납한 카드는 상대의 버린 더미로", "P2 discard " + p2.Discard.Count + " (before " + p2DiscardBefore + ")");
            Check(!p2.Hand.Contains(p2res) && !p1.Discard.Contains(p2res), "대납한 카드는 P1 의 버린 더미로 가지 않는다");
            Check(dg.Threat == 0 && !dg.GameEnded, "결제 뒤 게임 상태 정상");

            // 1인에서는 대납 선택지가 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            using (g.As(g.Players[0]))
                Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "help"), "1인 — 대납 선택지 없음");

            // 위험(Peril) 해결 중에는 대납도 막힌다
            dg.PerilResolving = true;
            using (dg.As(p1))
                Check(!dg.BuildPaymentOptions(null).Any(o => o.Source == "help"), "위험 해결 중 — 대납 선택지가 사라진다");
            Check(!dg.HelpAvailable, "위험 해결 중 — HelpAvailable false");
            dg.PerilResolving = false;
            Card p2res2 = dg.NewCard("01089");
            p2res2.Zone = Zone.Hand;
            p2.Hand.Add(p2res2);
            using (dg.As(p1))
                Check(dg.BuildPaymentOptions(null).Any(o => o.Source == "help"), "위험 해결이 끝나면 대납이 다시 열린다");

            // ══════════════════════════════════════════ 4. 다른 플레이어의 [행동] 카드
            Section("v3.6 — 내 턴에 다른 플레이어의 [행동] 카드 사용 (5)");
            Game ag = NewDuo(ui2);
            Card mansion = PutPlayFor(ag, ag.Players[1], "01091");   // 어벤져스 맨션
            using (ag.As(ag.Players[0]))
            {
                Check(ag.CanHelpActivate(mansion), "상대의 어벤져스 맨션 — 내 턴에 사용 가능");
            }
            int p1HandBefore = ag.Players[0].Hand.Count;
            ag.ActivateHelpCard(mansion);
            Check(mansion.Exhausted, "상대의 맨션을 소진한다");
            Check(ag.Players[0].Hand.Count == p1HandBefore + 1 || ag.Players[1].Hand.Count > 0,
                "맨션 효과 — 고른 플레이어가 1장 뽑는다",
                "P1 " + p1HandBefore + "→" + ag.Players[0].Hand.Count);

            // 폼 제한 카드(일상 행동)는 상대가 대신 쓰지 못한다
            Game ag2 = NewDuo(ui2);
            Card mae = PutPlayFor(ag2, ag2.Players[1], "01006");   // 메이 숙부 — 일상 행동
            using (ag2.As(ag2.Players[0]))
                Check(!ag2.CanHelpActivate(mae), "일상 행동 카드는 상대 턴에 쓸 수 없다");

            // 위험 해결 중에는 행동 도움도 막힌다
            ag.PerilResolving = true;
            using (ag.As(ag.Players[0]))
                Check(!ag.CanHelpActivate(mansion), "위험 해결 중 — 상대 카드 행동 차단");
            ag.PerilResolving = false;

            // ══════════════════════════════════════════ 5. 24027 미스터 피어
            Section("v3.6 — 24027 미스터 피어: 비용을 낼 수 없으면 준비 선택 불가 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card fear = PutMinionForTest(g, "24027");
            fear.EngagedWith = g.Active;
            g.Form = Form.Hero;   // 과학자(일상 형태) 자원 배제
            ClearHand(g, g.Active);
            Check(g.ReadyExtraCostApplies(g.Identity), "미스터 피어 — 추가 비용이 붙는다");
            Check(!g.CanPayReadyExtraCost(g.Identity), "정신 자원이 없으면 비용을 낼 수 없다");
            Check(!g.ReadyOptionAllowed(g.Identity), "정신 자원이 없으면 준비 선택 자체가 막힌다");
            g.Identity.Exhausted = true;   // 이미 준비된 카드는 준비시키는 게 아니라 추가 비용이 없다
            Check(!g.TryReady(g.Identity, "테스트") && g.Identity.Exhausted, "TryReady 도 실패한다(준비되지 않음)");

            Card mental = g.NewCard("01089");   // 정신 2
            mental.Zone = Zone.Hand;
            g.Hand.Add(mental);
            ui.Chooser = p => 0;
            Check(g.CanPayReadyExtraCost(g.Identity), "정신 자원이 생기면 비용을 낼 수 있다");
            g.Identity.Exhausted = true;
            Check(g.TryReady(g.Identity, "테스트"), "비용을 내고 준비된다");
            Check(!g.Identity.Exhausted, "준비됨(소진 해제)");

            // 21022 결전 준비 — 비용을 낼 수 없으면 선택 창이 뜨지 않는다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card fear2 = PutMinionForTest(g, "24027");
            fear2.EngagedWith = g.Active;
            g.Form = Form.Hero;
            PutPlayFor(g, g.Active, "21022");
            ClearHand(g, g.Active);
            int promptsBefore = ui.Prompts.Count(p => p.Title == "결전 준비");
            g.MtsOnFormChangedResponses();
            Check(ui.Prompts.Count(p => p.Title == "결전 준비") == promptsBefore,
                "21022 결전 준비 — 추가 비용을 낼 수 없으면 창이 뜨지 않는다");
        }
    }
}
