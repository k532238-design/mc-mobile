using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.12.1 — MarvelCDB FAQ 전수 대조 32건 반영 검증.
    ///  불일치 15 · 부분 반영 16 · 미구현 1(06014) + 스파이더센스 형태 확인 1.
    /// </summary>
    public static partial class Program
    {
        private static Card V3121Minion(Game g, string code, int hp = -1)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = hp > 0 ? hp : m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card V3121Play(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Kind == CardType.Ally) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        /// <summary>선택지 라벨에 원하는 글자가 든 첫 항목(사용 가능한 것만)을 고른다.</summary>
        private static Func<ChoicePrompt, int> V3121Pick(params string[] contains)
        {
            return p =>
            {
                foreach (string want in contains)
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Enabled && p.Options[i].Label.Contains(want)) return i;
                }
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Cancelable ? -1 : 0;
            };
        }

        private static void V3121Faq(StubUi ui)
        {
            Game g;
            CardRuntime rt;

            // ══════════════════════════════════════════════════════ 탐색 (04003 · 04034)
            Section("v3.12.1 — 탐색은 남은 카드를 덱에 섞는다 (04003 · 04034) (2)");
            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hawkeye");
            g.Form = Form.Hero;
            g.Play.Clear(); g.Discard.Clear(); g.Deck.Clear(); g.Hand.Clear();
            Card quiver = V3121Play(g, "04003");
            for (int i = 0; i < 5; i++) { Card c = g.NewCard("01083"); c.Zone = Zone.Deck; g.Deck.Add(c); }
            int disc0 = g.Discard.Count;
            g.ActivateCard(quiver);
            Check(g.Discard.Count == disc0 && g.Deck.Count == 5,
                "04003 화살통: 찾지 않은 카드를 버리지 않고 덱에 섞는다",
                $"deck={g.Deck.Count}, discarded={g.Discard.Count - disc0}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-woman");
            g.Form = Form.AlterEgo;
            g.Play.Clear(); g.Discard.Clear(); g.Deck.Clear(); g.Hand.Clear();
            Card apt = V3121Play(g, "04034");
            for (int i = 0; i < 5; i++) { Card c = g.NewCard("01083"); c.Zone = Zone.Deck; g.Deck.Add(c); }
            disc0 = g.Discard.Count;
            g.ActivateCard(apt);
            Check(g.Discard.Count == disc0 && g.Deck.Count == 5,
                "04034 제시카 드류의 아파트: 같은 탐색 헬퍼 — 남은 카드는 덱으로",
                $"deck={g.Deck.Count}, discarded={g.Discard.Count - disc0}");

            // ══════════════════════════════════════════════════════ 01190 과거의 그림자
            Section("v3.12.1 — 01190 과거의 그림자: 같은 이름 적 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            ui.Chooser = V3121Pick();
            string nem = g.HeroDeck.NemesisMinion;
            Card twin = g.NewCard(nem);
            twin.Zone = Zone.Play; twin.MaxHp = twin.Def.Hp; twin.EngagedWith = g.Active; g.Minions.Add(twin);
            g.SetAside.Clear();
            Card held = g.NewCard(nem);
            held.Zone = Zone.SetAside;
            g.SetAside.Add(held);
            int before = g.Minions.Count;
            rt = CardSystem.Runtime(g);
            new CoreTreachery_01190().ResolveWhenRevealed(rt, g.NewCard("01190"));
            Check(!g.Minions.Contains(held), "01190: 같은 이름의 적이 있으면 네메시스 하수인은 진입하지 않는다",
                $"minions={g.Minions.Count}");
            Check(g.SetAside.Contains(held), "01190: 진입하지 못한 하수인은 따로 빼 둔 채 유지된다");

            // ══════════════════════════════════════════════════════ 10015 정면 승부
            Section("v3.12.1 — 10015 정면 승부: 기절한 적 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card stunned = V3121Minion(g, "02024", 8);
            g.AddStatus(stunned, Status.Stunned, "기절");
            int idDmg = g.Identity.Damage;
            ui.Chooser = p => p.Title.Contains("정면 승부") ? p.Options.FindIndex(o => (o.Tag as Card) == stunned) : 0;
            rt = CardSystem.Runtime(g);
            new Wave1BEvent_10015().ResolveEvent(rt, g.NewCard("10015"), null);
            Check(!stunned.Stunned, "10015: 기절한 적은 기절 상태만 제거된다");
            Check(g.Identity.Damage == idDmg, "10015: 기절한 적은 공격하지 않는다", "피해 " + (g.Identity.Damage - idDmg));
            Check(stunned.Damage == 5, "10015: 피해 5는 그대로 들어간다", "damage=" + stunned.Damage);

            // ══════════════════════════════════════════════════════ 01077 카운터 펀치
            Section("v3.12.1 — 01077 카운터 펀치: 경호 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            V3121Minion(g, "01120");   // 경호 하수인
            Card cp = GiveCard(g, "01077");
            ui.Chooser = V3121Pick("방어한다");
            int vDmg = g.Villain.Damage;
            g.VillainAttacks("테스트");
            Check(g.Villain.Damage == vDmg, "01077: 경호 하수인과 교전 중이면 빌런에게 카운터 펀치를 쓸 수 없다",
                $"villain dmg {g.Villain.Damage}");
            Check(g.Hand.Contains(cp), "01077: 카운터 펀치가 손에 그대로 남는다");

            // ══════════════════════════════════════════════════════ 03024 어벤져스 타워
            Section("v3.12.1 — 03024 어벤져스 타워: 한도에서 내고 즉시 버린다 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear(); g.Discard.Clear(); g.Hand.Clear(); g.Minions.Clear();
            V3121Play(g, "03024");
            V3121Play(g, "01011"); V3121Play(g, "01011"); V3121Play(g, "01011");   // [[어벤져]] 3명
            Check(g.AllyLimit == 4, "03024: 모든 동료가 [[어벤져]]면 한도 +1", "limit=" + g.AllyLimit);
            Card moon = g.NewCard("04097");   // 문 나이트(어벤져 아님, 비용 0)
            moon.Zone = Zone.Hand; g.Hand.Add(moon);
            ui.Chooser = p => 0;
            g.PlayCard(moon);
            Check(g.Play.Count(c => c.Def.Kind == CardType.Ally) == 3,
                "03024: 어벤져가 아닌 동료를 내면 한도가 3으로 돌아가고 즉시 하나를 버린다",
                "allies=" + g.Play.Count(c => c.Def.Kind == CardType.Ally));

            // ══════════════════════════════════════════════════════ 01028 초인적 힘
            Section("v3.12.1 — 01028 초인적 힘: 강제 반응 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card rage = V3121Play(g, "01028");
            ui.Chooser = V3121Pick("공격 대상을");
            g.HeroBasicAttack();
            Check(g.Discard.Contains(rage), "01028: 공격 뒤 반드시 버린다(넘어가기 없음)");
            Check(g.Villain.Stunned, "01028: 공격한 적을 기절시킨다");
            ChoicePrompt rageNotice = ui.Prompts.LastOrDefault(p => p.Title == "초인적 힘");
            Check(rageNotice != null && rageNotice.Options.Count == 1 && rageNotice.Options[0].Label == "확인",
                "01028: 선택지 없이 확인창 하나만 뜬다",
                rageNotice == null ? "창 없음" : string.Join(",", rageNotice.Options.Select(o => o.Label)));

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            rage = V3121Play(g, "01028");
            g.AddStatus(g.Villain, Status.Stunned, "기절");
            ui.Chooser = V3121Pick("공격 대상을");
            g.HeroBasicAttack();
            Check(g.Discard.Contains(rage), "01028: 대상이 이미 기절이어도 카드를 버린다");

            // ══════════════════════════════════════════════════════ 01150 울트론의 명령
            Section("v3.12.1 — 01150 울트론의 명령: 덱 소진 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
            g.Form = Form.Hero; g.Play.Clear(); g.Discard.Clear(); g.Deck.Clear();
            Card res = g.NewCard("01088"); res.Zone = Zone.Discard; g.Discard.Add(res);
            int faceDown = g.Active.FacedownEncounters.Count;
            Card drone = g.PutDroneIntoPlay("울트론의 명령");
            Check(drone != null, "01150: 덱이 비어도 버린 더미를 섞어 드론을 만든다");
            Check(g.Active.FacedownEncounters.Count == faceDown + 1,
                "01150: 덱을 다시 섞었으므로 뒷면 조우 카드 1장을 받는다",
                "facedown=" + g.Active.FacedownEncounters.Count);

            // ══════════════════════════════════════════════════════ 01138 NORAD 2B
            Section("v3.12.1 — 01138b NORAD: 위협이 방지되면 강제 반응 없음 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear();
            ui.Chooser = V3121Pick("사용한다");
            g.PlaceThreat(g.MainScheme, 3, "테스트");
            Check(g.LastPlacedThreatAmount == 3, "01138b: 평소에는 놓인 위협 수를 기록한다", "placed=" + g.LastPlacedThreatAmount);
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear();
            V3121Play(g, "08017");   // 방첩 — 위협 3 방지
            ui.Chooser = V3121Pick("사용한다");
            g.PlaceThreat(g.MainScheme, 3, "테스트");
            Check(g.LastPlacedThreatAmount == 0, "01138b: 위협이 방지되면 놓인 양은 0 → 강제 반응이 발동하지 않는다",
                "placed=" + g.LastPlacedThreatAmount);

            // ══════════════════════════════════════════════════════ 01127 "불멸의" 클로
            Section("v3.12.1 — 01127 \"불멸의\" 클로: 단계 전환에도 +10 (2)");
            ui.Chooser = V3121Pick();
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            g.AdvanceVillain("테스트");
            int hpNoScheme = g.Villain.MaxHp;
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            Card klawScheme = g.NewCard("01127");
            g.PutSideScheme(klawScheme, "테스트");
            int hpWithScheme = g.Villain.MaxHp;
            g.AdvanceVillain("테스트");
            // 기준 게임(hpNoScheme)도 클로 (II) 공개 효과로 01127이 자동 공개돼 +10을 받는다.
            // 그래서 비교 기준은 다음 단계 인쇄 체력 + 10이다(이중 적용도, 소실도 없어야 한다).
            Check(g.Villain.MaxHp == CardDatabase.Get(g.Villain.Def.Code).Hp * g.PlayerCount + 10 && hpNoScheme == g.Villain.MaxHp,
                "01127: 단계가 바뀌어도 +10 체력이 유지된다",
                $"with={g.Villain.MaxHp}, without={hpNoScheme}, 계획 전={hpWithScheme}");

            // ══════════════════════════════════════════════════════ 01155 국무
            Section("v3.12.1 — 01155 국무: 효과 없는 선택지 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo; g.Play.Clear(); g.Hand.Clear();
            ui.Chooser = p => 1;   // '업그레이드 버리기'를 노린다
            Card aff = g.NewCard("01155");
            g.ResolveObligation(aff);
            Check(g.Identity.Exhausted, "01155: 블랙 팬서 업그레이드가 없으면 소진(첫 선택지)해야 한다");
            Check(aff.Zone == Zone.Removed, "01155: 의무 카드가 게임에서 제거된다", aff.Zone.ToString());

            // ══════════════════════════════════════════════════════ 05030 난투
            Section("v3.12.1 — 05030 난투: 같은 빌런의 다음 단계 (2)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            g.Villain.Damage = g.Villain.MaxHp - 1;   // 3점에 단계가 바뀐다
            int stage0 = g.VillainStage;
            Card melee = g.NewCard("05030");
            ui.Chooser = p => p.Title.Contains("첫 번째") ? p.Options.FindIndex(o => (o.Tag as Card) == g.Villain) : 0;
            rt = CardSystem.Runtime(g);
            new BrawlHandler().ResolveEvent(rt, melee, null);
            ChoicePrompt second = ui.Prompts.LastOrDefault(p => p.Title != null && p.Title.Contains("두 번째"));
            bool villainOffered = second != null && second.Options.Any(o => (o.Tag as Card) == g.Villain);
            Check(g.VillainStage > stage0, "05030: 첫 피해로 빌런 단계가 바뀐다", $"{stage0}→{g.VillainStage}");
            Check(!villainOffered, "05030: 단계가 바뀐 같은 빌런은 두 번째 대상으로 고를 수 없다");

            // ══════════════════════════════════════════════════════ 05012 노바
            Section("v3.12.1 — 05012 노바: 공격자가 격파되면 공격 중단 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card dead = V3121Minion(g, "02024", 4);
            dead.Damage = 4;   // 이미 격파 상태로 목록에서 빠졌다고 가정
            g.Minions.Remove(dead);
            int beforeDmg = g.Identity.Damage;
            g.AttackPlayer(3, false, false, "테스트", true, dead);
            Check(g.Identity.Damage == beforeDmg, "05012: 공격자가 이미 격파되었으면 공격 피해가 들어가지 않는다",
                "피해 " + (g.Identity.Damage - beforeDmg));

            // ══════════════════════════════════════════════════════ 01051 티그라
            Section("v3.12.1 — 01051 티그라: 결과 피해 전에 치료 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card tigra = V3121Play(g, "01051");
            tigra.Damage = tigra.MaxHp - 1;   // 체력 1
            Card victim = V3121Minion(g, "02024", 1);
            ui.Chooser = p => p.Title != null && p.Title.Contains("공격") ? p.Options.FindIndex(o => (o.Tag as Card) == victim) : 0;
            g.AllyAttack(tigra, victim);
            Check(g.Play.Contains(tigra), "01051: 결과 피해로 격파되기 전에 치료해 살아남는다");

            // ══════════════════════════════════════════════════════ 06014 이리 와!
            Section("v3.12.1 — 06014 이리 와!: 신규 구현 (3)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            Card target = V3121Minion(g, "02024", 6);
            target.EngagedWith = null;
            ui.Chooser = p => p.Title.Contains("이리 와") ? p.Options.FindIndex(o => (o.Tag as Card) == target) : 0;
            rt = CardSystem.Runtime(g);
            new Wave1BEvent_06014().ResolveEvent(rt, g.NewCard("06014"), null);
            Check(target.Damage == 1, "06014: 하수인에게 피해 1", "damage=" + target.Damage);
            Check(target.EngagedWith == g.Active, "06014: 비행([[Aerial]])이면 그 적과 교전한다",
                target.EngagedWith == null ? "교전 없음" : "교전");

            // ══════════════════════════════════════════════════════ 09019 야간 간호사
            Section("v3.12.1 — 09019 야간 간호사: 상태 카드 먼저 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
            Card nurse = g.NewCard("09019");
            nurse.Zone = Zone.Play; nurse.Counters = 3; g.Play.Add(nurse);
            g.Identity.Damage = 2;
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            ui.Chooser = p => 0;   // 강인함 하나뿐 → 첫 항목
            g.ActivateCard(nurse);
            Check(!g.Identity.Tough, "09019: 치료 전에 상태 카드를 반드시 버린다");
            Check(g.Identity.Damage == 1, "09019: 그 뒤 1점을 치료한다", "damage=" + g.Identity.Damage);

            // ══════════════════════════════════════════════════════ 06018 전투의 분노
            Section("06018 전투의 분노: 강인함이 비용을 막아도 지불 인정 (2026-12-15 결정)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card fury = V3121Play(g, "06018");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.Identity.Exhausted = true;
            ui.Chooser = p => p.Title.Contains("전투의 분노") ? 0 : 0;
            g.OfferWave1BAfterHeroAttack(null, true);
            Check(!g.Play.Contains(fury), "06018: 강인함이 막아도 비용 지불 인정 — 카드를 버린다");
            Check(!g.Identity.Exhausted, "06018: 준비된다");

            // ══════════════════════════════════════════════════════ 06028 로키
            Section("v3.12.1 — 06028 로키: 격파되려 할 때 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            Card loki = V3121Minion(g, "06028", 5);
            loki.Damage = 5;
            g.EncounterDeck.Clear();
            Card treach = g.NewCard("01190");
            treach.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(treach);
            ui.Chooser = V3121Pick();
            g.DefeatMinion(loki);
            Check(g.Minions.Contains(loki) && loki.Damage == 0, "06028: 배반이 나오면 피해를 모두 치료하고 살아남는다");
            Check(!g.EncounterDiscard.Contains(loki), "06028: 살아남았으므로 조우 버린 더미로 가지 않는다");

            // ══════════════════════════════════════════════════════ 01135 / 01136 울트론
            Section("v3.12.1 — 01135 울트론 II · 01136 울트론 III (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Discard.Clear();
            g.Villain = g.NewCard("01136");
            g.Villain.Zone = Zone.Play; g.Villain.MaxHp = 30;
            Card drone1 = g.PutDroneIntoPlay("테스트");
            g.BeginEnemyDamageBatch();
            g.DealDamage(drone1, 5, false, "테스트");
            int dealt = g.DealDamage(g.Villain, 3, false, "테스트");
            g.EndEnemyDamageBatch();
            Check(dealt == 0 && g.Villain.Damage == 0,
                "01136: 모든 적 피해에서 드론이 함께 격파되어도 울트론 III는 피해를 받지 않는다",
                "damage=" + g.Villain.Damage);

            // ══════════════════════════════════════════════════════ 01123 음파 폭발
            Section("v3.12.1 — 01123 음파 폭발: 이행 불가 선택지 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            g.Identity.Exhausted = true;
            ui.PayOverride = r => new PaymentResult { Cancelled = true };
            rt = CardSystem.Runtime(g);
            new CoreTreachery_01123().ResolveWhenRevealed(rt, g.NewCard("01123"));
            g.Identity.Exhausted = false;
            ui.PayOverride = null;
            g.Identity.Exhausted = true;
            new CoreTreachery_01123().ResolveWhenRevealed(rt, g.NewCard("01123"));
            Check(g.Identity.Exhausted, "01123: 이미 전원 소진이고 자원도 없으면 아무 일도 일어나지 않는다");

            // ══════════════════════════════════════════════════════ 09035 발토르의 증기
            Section("v3.12.1 — 09035 발토르의 증기: 이미 가진 상태로 교체 불가 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
            g.Villain.Status = Status.Stunned | Status.Confused | Status.Tough;
            ui.Chooser = p => 0;
            g.ResolveInvocationSpecial(g.NewCard("09035"));
            Check(g.Villain.Tough && g.Villain.Stunned && g.Villain.Confused,
                "09035: 세 상태를 다 가진 적은 다른 상태로 교체할 수 없다",
                g.Villain.Status.ToString());

            // ══════════════════════════════════════════════════════ 01071 메이크 더 콜
            Section("v3.12.1 — 01071 메이크 더 콜: 소유권·결제 옵션 (1)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear(); g.Discard.Clear();
            Card drake = g.NewCard("04097");   // 문 나이트(비용 0 동료)
            drake.Zone = Zone.Discard; g.Discard.Add(drake);
            ui.PayOverride = null;
            ui.Chooser = V3121Pick("불러올 동료");
            g.ResolveMakeTheCall();
            Check(g.Play.Contains(drake) && drake.Owner == g.Active,
                "01071: 버린 더미의 동료가 지금 플레이어의 조종(소유자)으로 들어온다");

            // ══════════════════════════════════════════════════════ 01042 선조의 지혜
            Section("v3.12.1 — 01042 선조의 지혜: 같은 이름 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.AlterEgo; g.Discard.Clear(); g.Hand.Clear(); g.Deck.Clear();
            Card w1 = g.NewCard("01043a"); w1.Zone = Zone.Discard; g.Discard.Add(w1);
            Card w2 = g.NewCard("01043a"); w2.Zone = Zone.Discard; g.Discard.Add(w2);
            Card other = g.NewCard("01083"); other.Zone = Zone.Discard; g.Discard.Add(other);
            ui.Chooser = p => 0;
            rt = CardSystem.Runtime(g);
            new AncestralKnowledgeHandler().ResolveEvent(rt, g.NewCard("01042"), null);
            Check(g.Deck.Count == 2, "01042: 같은 이름 2장은 함께 고를 수 없다(서로 다른 카드 2장만)",
                "deck=" + g.Deck.Count);

            // ══════════════════════════════════════════════════════ 01001a 스파이더센스
            Section("v3.12.1 — 01001a 스파이더센스: 일상 형태 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            ui.Chooser = V3121Pick("그냥 맞는다");
            int hand0 = g.Hand.Count;
            g.VillainActivation();
            Check(g.Hand.Count == hand0, "01001a: 일상 형태에서는 스파이더센스가 발동하지 않는다",
                "hand " + hand0 + "→" + g.Hand.Count);
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear(); g.Hand.Clear();
            ui.Chooser = V3121Pick("그냥 맞는다");
            hand0 = g.Hand.Count;
            g.VillainActivation();
            Check(g.Hand.Count == hand0 + 1, "01001a: 히어로 형태에서는 카드 1장을 뽑는다",
                "hand " + hand0 + "→" + g.Hand.Count);
        }

        private static Card allyDef2Card(Game g, string code)
        {
            Card c = g.NewCard(code);
            return c;
        }
    }
}
