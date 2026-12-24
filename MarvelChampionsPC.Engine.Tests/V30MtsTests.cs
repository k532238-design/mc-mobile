using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.0 (Wave 4 2/3) — 매드 타이탄의 그림자 박스·캠페인.
    ///  · 스펙트럼 에너지 형태 3종 · 아담 워록 전투 마법사·덱 규칙
    ///  · 침착(Steady) · 인피니티 건틀렛 스톤 덱
    ///  · 시나리오 5종(에보니 모·타워 디펜스·타노스·헬라·로키)의 카드 밖 규칙
    ///  · 원작 캠페인 풀·익스퍼트 체력 이월·저장
    /// </summary>
    public static partial class Program
    {
        private static void V30Mts(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 등록
            Section("v3.0 — 카드 등록(플레이어·조우·캠페인) (1)");
            foreach (string code in new[]
            {
                "21005", "21006", "21007", "21008", "21010", "21012", "21013", "21016", "21018",
                "21020", "21021", "21033", "21034", "21038", "21039", "21040", "21044", "21047",
                "21049", "21050", "21055", "21056", "21080", "21081", "21083",
                "21084", "21089", "21090", "21091", "21102", "21106", "21108", "21109", "21116",
                "21120", "21121", "21123", "21124", "21128", "21149", "21150", "21151", "21152",
                "21154", "21155", "21157", "21159", "21174", "21175", "21176", "21177", "21179",
                "21180a", "21181", "21182a", "21184a", "21185", "21186a", "21187a", "21188",
                "21189a", "21190", "21193"
            })
                Check(MarvelChampionsPC.Engine.Cards.CardSystem.IsRegistered(code), $"{code} 등록", "미등록");

            // ══════════════════════════════════════════ 2. 스펙트럼
            Section("v3.0 — 스펙트럼: 에너지 형태 3종 (2)");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
            var forms = g.Play.Where(c => Game.IsSpectrumForm(c.Def.Code)).ToList();
            Check(forms.Count == 3, "셋업 — 에너지 형태 3장이 플레이 영역에", forms.Count.ToString());
            Check(forms.All(c => c.FaceDown), "셋업 — 3장 모두 뒷면");
            Check(g.Active.SpectrumForm == "", "셋업 — 앞면 형태 없음", g.Active.SpectrumForm);

            g.Form = Form.Hero;   // 에너지 형태 보정은 히어로 형태에서만
            g.MtsChangeForm("21002", "테스트");
            Check(g.Active.SpectrumForm == "21002", "감마로 변신");
            Check(g.Play.First(c => c.Def.Code == "21002").FaceDown == false, "감마만 앞면");
            Check(g.HeroAtk == 3, "감마 — 공격 +2", g.HeroAtk.ToString());

            g.MtsChangeForm("21003", "테스트");
            Check(g.HeroThw == 3 && g.HeroAtk == 1, "포톤 — 저지 +2(공격 보정 사라짐)", $"THW {g.HeroThw} ATK {g.HeroAtk}");
            g.MtsChangeForm("21004", "테스트");
            Check(g.HeroDef_ == 3, "펄서 — 방어 +2", g.HeroDef_.ToString());
            Check(g.Play.Where(c => Game.IsSpectrumForm(c.Def.Code)).Count(c => !c.FaceDown) == 1, "항상 앞면은 한 장만");

            g.MtsPowerDown();
            Check(g.Active.SpectrumForm == "" && g.Play.Where(c => Game.IsSpectrumForm(c.Def.Code)).All(c => c.FaceDown),
                "동력 차단 — 모든 형태 뒷면");

            // 위에서 g.Form 을 히어로로 직접 지정해 뒀으므로, 그대로 FlipForm 하면
            // 일상 형태로 돌아간다. 일상에서 히어로로 변신하는 경로를 보려면 먼저 되돌린다.
            g.Form = Form.AlterEgo;
            ui.Chooser = p => 0;   // 에너지 변환 — 뒷면 형태 중 첫 번째를 고른다
            g.FlipForm();
            Check(g.Form == Form.Hero && Game.IsSpectrumForm(g.Active.SpectrumForm),
                "히어로 변신 → 에너지 변환으로 형태 선택", g.Active.SpectrumForm);

            ui.Chooser = p => 0;
            // 제어 상실 — 형태 변경 금지
            Card loc = g.NewCard("21026");
            loc.Zone = Zone.Hand;
            g.Hand.Add(loc);
            ui.Chooser = p => p.Options.Count - 1;   // '그대로 둔다'
            g.ResolveObligation(loc);
            Check(g.Active.SpectrumLocked, "제어 상실 — 형태 변경 잠금");
            string before = g.Active.SpectrumForm;
            bool changed = g.MtsChangeForm("21004", "테스트");
            Check(!changed && g.Active.SpectrumForm == before, "제어 상실 중에는 형태를 바꿀 수 없다");

            // 공격력/저지/방어 업그레이드(격투 훈련·히어로의 직감·방탄 조끼)
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
            g.FlipForm();
            int atk0 = g.HeroAtk;
            PutPlay(g, "21045");
            Check(g.HeroAtk == atk0 + 1, "격투 훈련 — 공격 +1", g.HeroAtk.ToString());

            // ══════════════════════════════════════════ 3. 아담 워록
            Section("v3.0 — 아담 워록: 전투 마법사 · 덱 규칙 (3)");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
            g.FlipForm();
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card aggr = g.NewCard("21044");   // 공격 이벤트
            aggr.Zone = Zone.Hand;
            g.Hand.Add(aggr);
            int dmg0 = g.Villain.Damage;
            ui.Chooser = p => 0;
            g.MtsBattleMage();
            Check(g.Villain.Damage == dmg0 + 2, "전투 마법사 — 공격 카드 버리면 피해 2", (g.Villain.Damage - dmg0).ToString());
            Check(g.Active.BattleMageUsed, "전투 마법사 — 페이즈 1회 표시");

            Card just = g.NewCard("21049");
            just.Zone = Zone.Hand;
            g.Hand.Add(just);
            g.MtsBattleMage();
            Check(!g.Active.BattleMageUsed == false, "전투 마법사 — 같은 페이즈 재사용 불가(핸드 소모 없음)");
            Check(g.Hand.Contains(just), "재사용 불가 — 카드가 손에 남는다");

            var deck = new DeckDefinition { HeroKey = "adam-warlock" };
            deck.Set("21044", 1);   // 공격
            deck.Set("21049", 1);   // 정의
            deck.Set("21016", 1);   // 지휘
            deck.Set("21062", 1);   // 보호
            Check(g.MtsAdamWarlockDeckProblem(deck) == null, "4성향 같은 수 — 덱 규칙 통과",
                g.MtsAdamWarlockDeckProblem(deck) ?? "");
            deck.Set("21044", 2);
            Check(g.MtsAdamWarlockDeckProblem(deck) != null, "4성향 수가 다르면 덱 규칙 위반");

            // 워록의 망토 · 신비한 감각
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "adam-warlock");
            g.FlipForm();
            PutPlay(g, "21035");
            PutPlay(g, "21037");
            g.Identity.Exhausted = true;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card aggr2 = g.NewCard("21044");
            aggr2.Zone = Zone.Hand;
            g.Hand.Add(aggr2);
            int hand0 = g.Hand.Count;
            g.MtsBattleMage();
            Check(!g.Identity.Exhausted, "워록의 망토 — 전투 마법사 뒤 준비");
            Check(g.Hand.Count >= hand0, "신비한 감각 — 전투 마법사 뒤 카드 1장", g.Hand.Count.ToString());

            // ══════════════════════════════════════════ 4. 침착
            Section("v3.0 — 침착(Steady): 상태 카드 2장 (4)");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
            var steadyEnv = g.NewCard("24049a");
            steadyEnv.Zone = Zone.Play;
            g.Play.Add(steadyEnv);
            g.AddStatus(g.Villain, Status.Stunned, "기절");
            Check(!g.Villain.Stunned && g.Villain.StunCards == 1, "1장 — 아직 기절 아님", g.Villain.StunCards.ToString());
            g.AddStatus(g.Villain, Status.Stunned, "기절");
            Check(g.Villain.Stunned && g.Villain.StunCards == 2, "2장 — 기절 상태");
            g.Villain.Status &= ~Status.Stunned;
            Check(g.Villain.StunCards == 0, "기절 소모 시 카드 2장 모두 제거");
            g.AddStatus(g.Villain, Status.Confused, "혼란");
            g.AddStatus(g.Villain, Status.Confused, "혼란");
            Check(g.Villain.Confused, "혼란도 같은 규칙");
            Check(Game.MtsStatusText(g.Villain).Contains("혼란"), "상태 문구 표시", Game.MtsStatusText(g.Villain));

            // ══════════════════════════════════════════ 5. 인피니티 건틀렛 · 타노스
            Section("v3.0 — 인피니티 건틀렛 · 타노스 (5)");
            g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spectrum");
            Check(g.MtsGauntlet != null && g.Villain.Attachments.Contains(g.MtsGauntlet), "셋업 — 건틀렛을 타노스에게 장착");
            Check(g.MtsStoneDeck.Count == 5, "셋업 — 스톤 덱 맨 위 1장을 놓고 5장 남음", g.MtsStoneDeck.Count.ToString());
            Check(g.Play.Any(Game.IsInfinityStone), "셋업 — 플레이 영역에 스톤 1장");
            Check(g.SideSchemes.Any(s => s.Def.Code == "21116"), "셋업 — 생크추어리 부가 음모");
            Check(g.Villain.Status.HasFlag(Status.Tough) == false || g.Villain.Def.Code == "21111",
                "타노스 (I) — 강인함 없음(인쇄)");

            // 생크추어리 — 플레이어 카드 피해 차단
            int hp0 = g.Villain.Damage;
            g.DealDamage(g.Villain, 5, false, "테스트");
            Check(g.Villain.Damage == hp0, "생크추어리 — 타노스는 플레이어 카드 피해를 받지 않는다", g.Villain.Damage.ToString());
            var bio = g.SideSchemes.First(s => s.Def.Code == "21116");
            g.SideSchemes.Remove(bio);
            g.DealDamage(g.Villain, 3, false, "테스트");
            Check(g.Villain.Damage == hp0 + 3, "생크추어리이 없으면 피해를 받는다", g.Villain.Damage.ToString());

            // 스톤 특수 — 파워 스톤(기절)
            Card power = g.NewCard("21131");
            power.Zone = Zone.Play;
            g.Play.Add(power);
            g.Identity.Status = Status.None;
            g.MtsResolveStoneSpecial(power);
            Check(g.Identity.Stunned, "파워 스톤 특수 — 기절");
            Check(!g.Play.Contains(power), "스톤은 특수 처리 뒤 스톤 덱 버린 더미로");

            // 스톤 덱이 바닥나면 타노스에게 부스트 카드
            g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spectrum");
            while (g.MtsStoneDeck.Count > 0) g.MtsStoneDeck.RemoveAt(0);
            int handBefore = g.Hand.Count;
            g.MtsAfterStoneDeckEmpty();
            Check(g.Villain.FacedownBoosts.Count >= 1, "스톤 덱이 비면 빌런 위에 뒷면 부스트 카드 1장");

            // 타노스 (II) 공개 — 투구
            g = NewSetup(ui, "thanos", Difficulty.Normal, "black_order", "spectrum");
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            Check(g.Villain.Def.Code == "21112", "타노스 (II)로 단계 전환", g.Villain.Def.Code);
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "21118"), "타노스 (II) 공개 — 투구를 찾아 장착");
            Check(g.VillainRetaliate >= 1, "투구 — 보복 1");

            // ══════════════════════════════════════════ 6. 타워 디펜스
            Section("v3.0 — 타워 디펜스: 빌런 2명 · 메인 음모 2장 · 어벤져스 타워 (6)");
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            Check(g.CrewVillains.Count == 2, "빌런 2명", g.CrewVillains.Count.ToString());
            Check(g.CrewVillains.Any(g.TdIsProxima) && g.CrewVillains.Any(g.TdIsCorvus), "프록시마 · 코버스");
            Check(g.TdSchemes.Count == 2 && g.MainScheme == g.TdSchemes[0], "메인 음모 2장");
            Check(g.TdSchemes[1].Def.Code == "21099", "2B — 타노스의 군대", g.TdSchemes[1].Def.Code);
            Check(g.TdTower != null && g.TdTower.Def.Code == "21100a", "어벤져스 타워 (요새)");
            Check(g.TdFocusedDefense != null && g.TdFocusedDefense.Host == g.TdSchemes[1], "집중 방어 — 2B에 장착");
            Check(g.ActiveCrewVillain != null && g.TdIsCorvus(g.ActiveCrewVillain), "집중 방어 — 코버스가 활성 빌런");
            Check(g.SideSchemes.Count == 0, "2A — 부가 음모는 세팅되지 않는다", g.SideSchemes.Count.ToString());

            g.TdAddThreatBoth(2, "테스트");
            // v3.6 — 두 메인 음모 모두 시작 위협 1[per_hero] 로 시작한다.
            Check(g.Threat == 3 && g.TdSchemes[1].Threat == 3, "위협은 두 메인 음모 모두에",
                $"{g.Threat} / {g.TdSchemes[1].Threat}");
            g.TdRemoveThreat(g.TdSchemes[1], 1, "테스트", ThreatRemovalSource.Direct);
            Check(g.TdSchemes[1].Threat == 2, "두 번째 음모에서도 위협 제거");

            g.TdDamageTower(9, "테스트");
            Check(g.TdTower.Def.Code == "21100", "타워 — 9 피해에서 손상 면으로 뒤집힘", g.TdTower.Def.Code);
            Check(g.TdTower.Damage == 0, "뒤집힐 때 피해를 모두 제거");
            g.TdDamageTower(9, "테스트");
            Check(g.GameEnded && !g.PlayerWon, "손상 면이 9 피해를 받으면 패배");

            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            var prox = g.CrewVillains.First(g.TdIsProxima);
            var cor = g.CrewVillains.First(g.TdIsCorvus);
            prox.Damage = prox.MaxHp;
            g.TdVillainDefeated(prox);
            // v3.6 — 체력을 1로 되돌리지 않고 0 으로 유지한다(상대가 체력을 가진 동안 미격파).
            Check(prox.Damage == prox.MaxHp, "상대 빌런이 살아 있으면 격파 불가(체력 0 유지)");
            // 코버스만 남긴 뒤 프록시마 격파 → 단계 II
            g.CrewVillains.Remove(cor);
            prox.Damage = prox.MaxHp;
            g.TdVillainDefeated(prox);
            Check(g.CrewVillains.Any(v => v.Def.Code == "21093"), "빌런 단계 I → II", string.Join(",", g.CrewVillains.Select(v => v.Def.Code)));

            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            Check(g.Minions.Any(c => c.Def.Code == "21102"), "2A — 블랙 오더 포위병이 교전 상태로 등장");
            int towerBefore = g.TdTower.Damage;
            g.TdDamageTower(1, "포위병 테스트");
            Check(g.TdTower.Damage == towerBefore + 1, "타워 피해 누적");

            // 집중 방어 이동 — 플레이어 페이즈가 끝나면 다른 음모로
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
            Check(g.TdFocusedDefense.Host == g.TdSchemes[1], "전 — 집중 방어는 2B");
            g.MtsOnPlayerPhaseEnd();
            Check(g.TdFocusedDefense.Host == g.TdSchemes[0], "후 — 집중 방어가 1B로");
            Check(g.TdIsProxima(g.ActiveCrewVillain), "활성 빌런도 프록시마로");

            // ══════════════════════════════════════════ 7. 헬라
            Section("v3.0 — 헬라: 부상 면 전환 · 오딘 구출 (7)");
            g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
            Check(g.Villain.Def.Code == "21136a", "헬라 신비 면(A1)으로 시작", g.Villain.Def.Code);
            Check(g.MtsOdin != null && g.MainScheme.Attachments.Contains(g.MtsOdin), "오딘 — 메인 음모에 포로로 장착");
            Check(g.SideSchemes.Any(s => s.Def.Code == "21140"), "셋업 — 그니파헬리르 공개");
            Check(g.Minions.Any(m => m.Def.Code == "21143"), "셋업 — 가름 공개");
            Check(g.Minions.First(m => m.Def.Code == "21143").EngagedWith == g.FirstPlayer, "가름은 첫 번째 플레이어와 교전");

            int helaHp = g.Villain.MaxHp;
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            Check(g.MtsHelaWounded && g.Villain.Def.Code == "21136b", "오딘이 잡혀 있으면 부상 면으로 뒤집힌다", g.Villain.Def.Code);
            // v3.5 — 부상 면은 인쇄된 체력이 없다(9999 같은 임의값 제거).
            Check(g.Villain.NoHitPoints && g.Villain.MaxHp == 0, "부상 면 — 인쇄 체력 없음(체력바 없음)", g.Villain.MaxHp.ToString());
            int dmgBefore = g.Villain.Damage;
            g.DealDamage(g.Villain, 5, false, "검증");
            Check(g.Villain.Damage == dmgBefore + 5 && g.Villain.Def.Code == "21136b" && !g.GameEnded, "부상 면 — 피해 토큰은 쌓이지만 격파되지 않는다(구간21 근사 A4)");
            Check(!g.GameEnded, "부상 면 전환은 승리가 아니다");

            // 부가 음모 격파 → 신비 면으로
            var gni = g.SideSchemes.First(s => s.Def.Code == "21140");
            g.MtsAfterSideSchemeDefeated(gni);
            Check(g.Villain.Def.Code == "21136a", "부가 음모 격파 → 신비 면으로 되돌아온다", g.Villain.Def.Code);
            Check(!g.Villain.NoHitPoints && g.Villain.MaxHp > 0, "신비 면 — 체력 초기화", g.Villain.MaxHp.ToString());

            // 오딘 구출 → 격파 = 승리
            g.MainScheme.Attachments.Remove(g.MtsOdin);
            g.MtsOdin.Host = null;
            g.Villain.Damage = g.Villain.MaxHp;
            g.VillainDefeated();
            Check(g.GameEnded && g.PlayerWon, "오딘이 풀린 뒤 헬라 격파 → 승리");

            // 승리 영역의 부가 음모만큼 공격·암약 +1
            g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
            int atkBase = g.VillainAtk;
            g.VictoryDisplay.Add(g.NewCard("21140"));
            Check(g.VillainAtk == atkBase + 1, "승리 영역 1장 — 공격 +1", g.VillainAtk.ToString());

            // 가름이 있으면 그니파헬리르 위협 제거 불가
            g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
            var gn2 = g.SideSchemes.First(s => s.Def.Code == "21140");
            gn2.Threat = 3;
            Check(g.MtsBlocksThreatRemoval(gn2), "가름이 있는 동안 그니파헬리르 위협 제거 불가");
            g.Minions.RemoveAll(m => m.Def.Code == "21143");
            Check(!g.MtsBlocksThreatRemoval(gn2), "가름이 없으면 제거 가능");

            // ══════════════════════════════════════════ 8. 로키
            Section("v3.0 — 로키: 분신 교체 · 승리 조건 (8)");
            g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
            Check(Game.IsLokiVillainCode(g.Villain.Def.Code), "로키 분신 중 하나로 시작", g.Villain.Def.Code);
            Check(g.MtsLokiSetAside.Count == 4, "따로 놓은 분신 4명", g.MtsLokiSetAside.Count.ToString());
            Check(g.SideSchemes.Any(s => s.Def.Code == "21167"), "셋업 — 아스가르드의 전쟁");
            Check(g.MtsLokiWinTarget == 2, "스탠다드 — 로키 2명 격파가 승리 조건");
            string first = g.Villain.Def.Code;
            var firstCard = g.Villain;
            var spear = g.NewCard("21170");
            spear.Zone = Zone.Play;
            spear.Host = firstCard;
            firstCard.Attachments.Add(spear);
            g.MtsSwapLoki("테스트");
            Check(g.Villain.Def.Code != first, "분신 교체 — 다른 로키로", g.Villain.Def.Code);
            Check(g.Villain.Attachments.Any(a => a.Def.Code == "21170"), "교체 — 장착물이 새 로키에게 넘어간다");
            Check(g.MtsLokiSetAside.Count == 4, "교체해도 따로 놓은 분신은 4명 유지", g.MtsLokiSetAside.Count.ToString());

            g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
            g.VictoryDisplay.Add(g.NewCard("21160"));
            g.MtsLokiSetAside.RemoveAll(c => c.Def.Code == "21160");
            g.MtsLokiDefeated(g.Villain);
            Check(g.GameEnded && g.PlayerWon, "두 번째 로키 격파 → 승리");
            Check(g.VictoryDisplay.Count(c => Game.IsLokiVillainCode(c.Def.Code)) >= 2, "승리 영역에 로키 2명");

            // 분신 — 부가 음모가 있으면 피해를 받지 않는다
            g = NewSetup(ui, "loki", Difficulty.Normal, "enchantress", "spectrum");
            while (g.Villain.Def.Code != "21160" && g.MtsLokiSetAside.Any(c => c.Def.Code == "21160"))
                g.MtsSwapLoki("테스트");
            if (g.Villain.Def.Code == "21160")
            {
                int d0 = g.Villain.Damage;
                g.DealDamage(g.Villain, 4, false, "테스트");
                Check(g.Villain.Damage == d0, "로키 (분신) — 부가 음모가 있는 동안 피해 불가");
            }

            // ══════════════════════════════════════════ 9. 에보니 모
            Section("v3.0 — 에보니 모: 주문 환경 · 주문 카운터 (9)");
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
            var mySpells = g.Play.Where(c => c.Def.Kind == CardType.Environment && g.HasTrait(c, "Spell")).ToList();
            Check(mySpells.Count > 0, "1B — 각 플레이어가 [[주문]] 환경을 하나씩 놓는다", mySpells.Count.ToString());
            Check(mySpells.All(c => c.Counters > 0), "주문 환경은 주문 카운터를 가진 채로 들어온다");
            var spell = mySpells[0];
            int spellBefore = spell.Counters;
            g.MtsBeforeVillainActivation(g.Villain, g.Active);
            Check(spell.Counters == spellBefore - 1 || !g.Play.Contains(spell), "에보니 모 활성화 — 주문 카운터 -1",
                spell.Counters.ToString());

            // 마지막 카운터 제거 → 카드 버림 + 효과
            g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
            Card fire = g.NewCard("21076");
            fire.Zone = Zone.Play;
            fire.Counters = 1;
            g.Play.Add(fire);
            int heroDmg = g.Identity.Damage;
            g.MtsRemoveInvocationCounter(fire, "테스트");
            Check(!g.Play.Contains(fire), "마지막 주문 카운터 — 카드를 버린다");
            Check(g.Identity.Damage == heroDmg + 4, "화염구 — 피해 4", (g.Identity.Damage - heroDmg).ToString());

            // ══════════════════════════════════════════ 10. 캠페인
            Section("v3.0 — 매드 타이탄 캠페인: 풀 · 저장 · 체력 이월 (10)");
            var progress = Progress.CreateNew();
            progress.Data.UnlockedScenarios.Add("ebony_maw");
            progress.Data.UnlockedScenarios.Add("hela");
            progress.Data.UnlockedHeroes.Add("spectrum");
            progress.Data.UnlockedHeroes.Add("adam-warlock");
            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("ebony_maw", Difficulty.Normal, "black_order", "spectrum"));
            Check(g.IsMtsCampaign, "캠페인 시나리오로 인식");
            Check(g.SideSchemes.Any(s => s.Def.Code == "21180a"), "캠페인 셋업 — 착륙장 사수");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "21181"), "캠페인 셋업 — 보안 침해를 조우 덱에");

            g.MtsDefeatedSchemes.Add("21180a");
            bool td, s1b;
            List<int> hp;
            var add = g.MtsEarnedPool(out td, out s1b, out hp);
            Check(add.Contains("cosmo"), "승리 — 착륙장 사수를 격파했으면 코스모", string.Join(",", add));

            var scMaw = CardDatabase.Scenario("ebony_maw");
            MtsVictory mv = progress.ApplyMtsVictory("spectrum", scMaw, add, false, false, new List<int> { 5 });
            Check(mv.Applied && mv.Stage == 1, "캠페인 1단계 기록", mv.Stage.ToString());
            Check(progress.MtsOf("spectrum").Pool.Contains("cosmo"), "캠페인 풀에 코스모");
            Check(!progress.IsMtsScenarioOpen("spectrum", CardDatabase.Scenario("thanos")), "타노스는 아직 잠김");
            progress.ApplyMtsVictory("spectrum", CardDatabase.Scenario("tower_defense"), new List<string> { "shawarma", "black_swan" }, true, false, new List<int> { 4 });
            Check(progress.IsMtsScenarioOpen("spectrum", CardDatabase.Scenario("thanos")), "타워 디펜스 클리어 → 타노스 열림");
            Check(progress.MtsOf("spectrum").TowerDamaged, "타워 손상 기록");

            // 저장/불러오기
            string tmp = Path.Combine(Path.GetTempPath(), "mts_progress_test.json");
            ProgressStore.Save(progress, tmp);
            Progress loaded = ProgressStore.Load(tmp);
            Check(loaded.MtsOf("spectrum").Pool.Contains("cosmo"), "저장 — 캠페인 풀 유지",
                string.Join(",", loaded.MtsOf("spectrum").Pool));
            Check(loaded.MtsOf("spectrum").Stage == 2, "저장 — 단계 유지", loaded.MtsOf("spectrum").Stage.ToString());
            Check(loaded.MtsOf("spectrum").TowerDamaged, "저장 — 타워 손상 유지");
            try { File.Delete(tmp); } catch { }

            // 다음 시나리오 셋업 — 캠페인 풀 반영
            progress.ApplyMtsVictory("spectrum", CardDatabase.Scenario("thanos"), new List<string> { "system_shock" }, true, true, new List<int> { 3 });
            // v3.15.6 — v3.15.3 캠페인 잠금 규칙(`stage + 1 == order`)에서는 이미 깬 단계가 잠긴다.
            //  이 테스트는 타노스를 클리어한 직후 같은 셋업을 한 번 더 열어 보므로, 그 동안만 한 단계 되돌려 다시 열고
            //  뒤(헬라)를 열기 전에 원래 단계로 되돌려놓는다.
            int mtsStageForReplay = progress.MtsOf("spectrum").Stage;
            progress.MtsOf("spectrum").Stage = 2;
            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("thanos", Difficulty.Normal, "black_order", "spectrum"));
            Check(g.Play.Any(c => c.Def.Code == "21180b"), "타노스 셋업 — 코스모를 첫 번째 플레이어 조종으로", "코스모 없음");
            Check(g.SideSchemes.Any(s => s.Def.Code == "21184a"), "타노스 셋업 — 생크추어리 컴퓨터 해킹");
            Check(g.Minions.Any(c => c.Def.Code == "21182b"), "타노스 셋업 — 블랙 스완이 교전");
            Check(g.Deck.Any(c => c.Def.Code == "21183"), "타노스 셋업 — 샤와르마를 덱에");
            progress.MtsOf("spectrum").Stage = mtsStageForReplay;   // v3.15.6 — 다음 단계(헬라)를 열기 위해 되돌린다

            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("hela", Difficulty.Normal, "legions_of_hel", "spectrum"));
            Check(g.SideSchemes.Any(s => s.Def.Code == "21186a"), "헬라 셋업 — 노른 스톤 찾기");
            Check(g.EncounterDeck.Any(c => c.Def.Code == "21188"), "헬라 셋업 — 소환되어 돌아가다");
            Check(g.Deck.Any(c => c.Def.Code == "21185"), "헬라 셋업 — 시스템 충격을 덱에");

            // ══════════════════════════════════════════ 11. 1인 스모크
            Section("v3.0 — 1인 스모크: MTS 5시나리오 × 두 영웅 (11)");
            ui.Chooser = p => 0;
            foreach (string sc in new[] { "ebony_maw", "tower_defense", "thanos", "hela", "loki" })
                foreach (string hero in new[] { "spectrum", "adam-warlock" })
                {
                    bool ok = true;
                    for (int seed = 0; seed < 3; seed++) ok &= SmokePlay(sc, hero, seed);
                    Check(ok, $"{sc} / {hero} — 3시드 0예외");
                }

            // 익스퍼트 체력 이월 — v3.11: 가속 토큰 회복 선택은 거절하고 기록 체력만 확인한다.
            // v3.15.3 캠페인 잠금(stage + 1 == order)에서는 이미 진행한 캠페인의 첫 시나리오가 잠긴다.
            //  기록 체력(PartyHp)은 그대로 두고, 셋업을 여는 동안만 단계를 0으로 되돌렸다가 복원한다.
            ui.Chooser = p => p.Title == "체력 회복 선택" ? -1 : 0;
            int mtsStageForExpert = progress.MtsOf("spectrum").Stage;
            progress.MtsOf("spectrum").Stage = 0;
            g = new Game(ui, 77);
            g.Progress = progress;
            g.NewGame(new GameSetup("ebony_maw", Difficulty.Expert, "black_order", "spectrum"));
            progress.MtsOf("spectrum").Stage = mtsStageForExpert;
            Check(g.Identity.Damage == 0,
                "익스퍼트 — 별도 캠페인이라 첫 시나리오는 전체 체력으로 시작", g.Identity.Damage.ToString());
        }

    }
}
