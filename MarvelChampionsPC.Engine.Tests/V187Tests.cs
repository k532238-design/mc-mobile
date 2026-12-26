using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>v1.8.7 — 실기 피드백 19건 중 엔진에서 검증할 수 있는 항목.</summary>
    public static partial class Program
    {
        /// <summary>방어 선택 창에서 늘 '그냥 맞는다'를 고르는 대응.</summary>
        private static int TakeHit(ChoicePrompt p)
        {
            if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("none");
            return 0;
        }

        private static void PutMinionForTest(Game g, string code, int damage = 0)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Damage = damage;
            g.Minions.Add(c);
        }

        private static void V187(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 신비술의 대가 — 지불 취소 시 완전 롤백
            Section("v1.8.7 — 신비술의 대가 취소 롤백 (1)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drs");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.EnsureInvocationDeck();
            var expensive = g.NewCard("09032");     // 시토락의 크림슨 밴드 (비용 2)
            expensive.Zone = Zone.SetAside;
            g.InvocationDeck.Insert(0, expensive);
            Card master = GiveCard(g, "09005");
            int handBefore = g.Hand.Count;
            Card topBefore = g.InvocationTop;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            ui.PayOverride = r =>
            {
                // 인보케이션 비용 결제만 취소한다.
                if (r.Title != null && r.Title.StartsWith("신비술의 대가")) return new PaymentResult { Cancelled = true };
                return null;
            };
            g.PlayCard(master);
            ui.PayOverride = null;
            Check(g.Hand.Contains(master), "취소하면 신비술의 대가가 손패로 돌아온다", "hand=" + g.Hand.Count);
            Check(!g.Discard.Contains(master), "취소하면 카드가 버린 더미에 남지 않는다");
            Check(g.Hand.Count == handBefore, "취소하면 지불한 비용(자원 카드)도 손패로 돌아온다",
                $"기대 {handBefore}, 실제 {g.Hand.Count}");
            Check(g.InvocationTop == topBefore, "취소하면 인보케이션 덱 맨 위 카드가 그대로다");

            // ══════════════════════════════════════════ 2. 조우 공격 카드의 일상 형태 처리
            Section("v1.8.7 — 일상 형태에서는 조우 공격 카드가 공격하지 않는다 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.AlterEgo;
            g.Minions.Clear();
            PutMinionForTest(g, "01129");           // 라디오액티브 맨 (악의 지배자들)
            int dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("01133")); // 대혼란의 지배자들
            Check(g.Identity.Damage == dmgBefore, "대혼란의 지배자들: 일상 형태에서는 공격이 없다",
                $"{dmgBefore} → {g.Identity.Damage}");
            Check(g.Minions.Count >= 2 || g.Log.Any(l => l.Contains("찾지 못했습니다")),
                "대혼란의 지배자들: 공격이 없었으므로 대체 효과(하수인 탐색)가 처리된다", "minions=" + g.Minions.Count);
            g = NewSetup(ui, "rhino", Difficulty.Normal, "masters_of_evil", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01129");
            dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("01133"));
            Check(g.Identity.Damage > dmgBefore, "대혼란의 지배자들: 히어로 형태에서는 하수인이 공격한다",
                $"{dmgBefore} → {g.Identity.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
            g.Form = Form.AlterEgo;
            g.Minions.Clear();
            PutMinionForTest(g, "03029");           // 하이드라 병사
            g.EncounterDeck.Insert(0, g.NewCard("03029"));
            dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("03030"));
            Check(g.Identity.Damage == dmgBefore, "하이드라 만세!: 일상 형태에서는 공격하지 않는다",
                $"{dmgBefore} → {g.Identity.Damage}");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "legions_of_hydra", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "03029");
            dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("03030"));
            Check(g.Identity.Damage > dmgBefore, "하이드라 만세!: 히어로 형태에서는 하이드라가 공격한다",
                $"{dmgBefore} → {g.Identity.Damage}");

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.AlterEgo;
            g.PutDroneIntoPlay("테스트");
            dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("01147"));
            Check(g.Identity.Damage == dmgBefore, "무리 공격: 일상 형태에서는 드론이 공격하지 않는다",
                $"{dmgBefore} → {g.Identity.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.AlterEgo;
            PutMinionForTest(g, "01162", 3);        // 타이타니아
            Card titania = g.Minions.Last();
            dmgBefore = g.Identity.Damage;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("01164"));
            Check(g.Identity.Damage == dmgBefore, "타이타니아의 분노: 일상 형태에서는 공격하지 않는다");
            Check(titania.Damage == 0, "타이타니아의 분노: 공격이 없었으므로 피해를 모두 치료한다", titania.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "goblin_gimmicks", "spider-man");
            g.Form = Form.AlterEgo;
            PutMinionForTest(g, "02038");           // 스콜피온
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("02040"));
            Check(g.Identity.Stunned, "꼬리 휘두르기: 일상 형태에서는 기절(대체 효과)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hlk");
            g.Form = Form.AlterEgo;
            ui.Chooser = TakeHit;
            g.ResolveEncounter(g.NewCard("10028"));
            Check(g.Log.Any(l => l.Contains("타이탄들의 충돌")), "타이탄들의 충돌: 일상 형태에서도 예외 없이 처리된다");

            // ══════════════════════════════════════════ 3. 음파 폭발 — 에너지·정신·육체 각 1
            Section("v1.8.7 — 음파 폭발은 에너지·정신·육체 각 1을 요구한다 (3)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            for (int i = 0; i < 3; i++)
            {
                Card e = g.NewCard("01088");        // 에너지 자원 카드
                e.Zone = Zone.Hand;
                g.Hand.Add(e);
            }
            ui.Pays.Clear();
            ui.Chooser = p => 0;
            PaymentResult badPay = null;
            ui.PayOverride = r =>
            {
                badPay = new PaymentResult();
                foreach (var o in r.Options.Where(o => o.Type == "energy").Take(3)) badPay.Used.Add(o);
                return badPay;
            };
            g.ResolveEncounter(g.NewCard("01123"));
            ui.PayOverride = null;
            PaymentRequest sound = ui.Pays.FirstOrDefault(r => r.Title == "음파 폭발");
            Check(sound != null, "음파 폭발 결제 창이 뜬다");
            Check(sound != null && sound.RequireMix == "emp", "요구 조건이 'emp'(에너지·정신·육체 각 1)",
                sound == null ? "없음" : (sound.RequireMix ?? ""));
            Check(badPay != null && badPay.Used.Count == 3 && !Game.PaymentMeets(sound, badPay),
                "에너지 3개를 냈지만 조건에 못 미친다", badPay == null ? "없음" : badPay.Used.Count + "장");
            Check(g.Identity.Exhausted, "에너지 3개만으로는 막을 수 없어 캐릭터가 소진된다");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            ui.Chooser = p => 0;
            g.ResolveEncounter(g.NewCard("01123"));
            Check(!g.Identity.Exhausted, "에너지·정신·육체를 각 1씩 내면 소진되지 않는다");

            // ══════════════════════════════════════════ 4. 특성 Skill 번역
            Section("v1.8.7 — 특성 Skill 은 '스킬' (4)");
            Check(Game.TraitNameKo("Skill") == "스킬", "Skill → 스킬", Game.TraitNameKo("Skill"));
            Check(!CardDatabase.All.Values.Any(d => Game.TraitsText(d) == "기능"), "'기능'으로 표시되는 카드가 없다");

            // ══════════════════════════════════════════ 10. 방패 던지기 — 서로 다른 적 X명
            Section("v1.8.7 — 방패 던지기는 서로 다른 적에게 한 번씩 (10)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01129");           // 라디오액티브 맨 7
            PutMinionForTest(g, "01130");           // 휠윈드 6
            Card mm1 = g.Minions[0], mm2 = g.Minions[1];
            PutPlay(g, "03009");                    // 캡틴 아메리카의 방패
            Card toss = GiveCard(g, "03006");
            ui.Prompts.Clear();
            int discardPicks = 0;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.TargetHand)
                {
                    if (discardPicks < 2) { discardPicks++; return 0; }
                    return -1;
                }
                return 0;
            };
            g.PlayCard(toss);
            var targetPrompts = ui.Prompts.Where(p => p.Title != null && p.Title.StartsWith("방패 던지기 — 대상")).ToList();
            Check(targetPrompts.Count > 0, "방패 던지기: 대상 선택 창이 뜬다");
            if (targetPrompts.Count > 1)
                Check(targetPrompts[1].Options.Count == targetPrompts[0].Options.Count - 1,
                    "두 번째 대상 선택에서 이미 맞은 적은 목록에서 빠진다",
                    $"{targetPrompts[0].Options.Count} → {targetPrompts[1].Options.Count}");
            Check(new[] { g.Villain.Damage, mm1.Damage, mm2.Damage }.All(x => x <= 4),
                "한 대상에게 여러 번 들어가지 않는다(대상당 최대 4)",
                $"villain={g.Villain.Damage}, m1={mm1.Damage}, m2={mm2.Damage}");
            Check(g.Villain.Damage + mm1.Damage + mm2.Damage > 0, "고른 적에게 피해가 들어간다",
                $"villain={g.Villain.Damage}, m1={mm1.Damage}, m2={mm2.Damage}");
            // 경호 하수인이 있으면 빌런은 목록에 없다
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01120");           // 무장 경비원(경호)
            PutPlay(g, "03009");
            toss = GiveCard(g, "03006");
            ui.Prompts.Clear();
            discardPicks = 0;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.TargetHand)
                {
                    if (discardPicks < 1) { discardPicks++; return 0; }
                    return -1;
                }
                return 0;
            };
            g.PlayCard(toss);
            var guardPrompt = ui.Prompts.FirstOrDefault(p => p.Title != null && p.Title.StartsWith("방패 던지기 — 대상"));
            Check(guardPrompt != null && guardPrompt.Options.All(o => !ReferenceEquals(o.Tag, g.Villain)),
                "경호 하수인이 있으면 빌런은 대상이 될 수 없다(동시 피해)");

            // ══════════════════════════════════════════ 11. 보복 — 동료 방어 시 오발동
            Section("v1.8.7 — 보복은 직접 공격받았을 때만 (11)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutPlay(g, "01002");
            int villainHp = g.Villain.Damage;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("ally");
                if (p.Title != null && p.Title.StartsWith("방어할 동료")) return 0;
                return -1;
            };
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Villain.Damage == villainHp, "동료가 방어하면 영웅의 보복은 발동하지 않는다",
                $"빌런 피해 {villainHp} → {g.Villain.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Minions.Clear();
            villainHp = g.Villain.Damage;
            ui.Chooser = p => p.Mode == ChoiceMode.Defense ? p.IndexOfTag("hero") : -1;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Villain.Damage == villainHp + 1, "영웅이 직접 방어하면 보복 1이 발동한다",
                $"빌런 피해 {villainHp} → {g.Villain.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Minions.Clear();
            villainHp = g.Villain.Damage;
            ui.Chooser = TakeHit;
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Villain.Damage == villainHp + 1, "그냥 맞아도 대상은 영웅이므로 보복이 발동한다",
                $"빌런 피해 {villainHp} → {g.Villain.Damage}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutPlay(g, "01050");                    // 헐크 동료(체력 5) — 3점 공격에도 살아남는다
            Card retAlly = g.Play.Last(c => c.Def.Kind == CardType.Ally);
            var retDef = new CardDef
            {
                Code = "test_ret", Ko = "테스트 보복", En = "Test Retaliate",
                Kind = CardType.Upgrade, Retaliate = 1
            };
            var retCard = new Card(retDef) { Uid = "test-ret-1", Zone = Zone.Play, Host = retAlly };
            retAlly.Attachments.Add(retCard);
            villainHp = g.Villain.Damage;
            ui.Chooser = p =>
            {
                if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("ally");
                if (p.Title != null && p.Title.StartsWith("방어할 동료")) return 0;
                return -1;
            };
            g.AttackPlayer(3, false, false, "라이노", true, g.Villain);
            Check(g.Villain.Damage == villainHp + 1, "보복을 가진 동료가 방어하면 그 동료의 보복이 발동한다",
                $"빌런 피해 {villainHp} → {g.Villain.Damage}");

            // ══════════════════════════════════════════ 12. 신속 — 등장 뒤 공격
            Section("v1.8.7 — 신속 하수인은 등장한 뒤에 공격한다 (12)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = TakeHit;
            g.PutMinion(g.NewCard("01167"));
            int appearIdx = g.Log.FindIndex(l => l.Contains("등장"));
            int quickIdx = g.Log.FindIndex(l => l.Contains("신속"));
            Check(appearIdx >= 0, "벌처 등장 로그가 남는다");
            Check(quickIdx > appearIdx, "등장 → (필드 표시) → 신속 공격 순서", $"등장 {appearIdx}, 신속 {quickIdx}");
            Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense), "신속 공격의 방어 창이 뜬다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            ui.Prompts.Clear();
            ui.Chooser = TakeHit;
            PutMinionForTest(g, "01167", 4);
            g.ResolveQuickstrike(g.Minions[0]);
            Check(!ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense), "이미 처치된 신속 하수인은 공격하지 않는다");
            Check(g.Log.Any(l => l.Contains("이미 처치되어 신속 공격을 하지 않습니다")), "그 사실을 로그로 알린다");

            // ══════════════════════════════════════════ 13. 행동 비용 감소는 행동 타이밍에만
            Section("v1.8.7 — 헬리캐리어 할인은 카드 플레이 결제에서만 (13)");
            var probe = new PaymentRequest();
            Check(!probe.DiscountAllowed, "결제 요청의 기본값은 '할인 불가'");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutPlay(g, "01092");                    // 헬리캐리어
            ui.Pays.Clear();
            ui.Chooser = p => 0;
            Card play = GiveCard(g, "01005");       // 거미줄 날아차기
            g.PlayCard(play);
            PaymentRequest playPay = ui.Pays.FirstOrDefault(r => r.Title != null && r.Title.Contains("플레이"));
            Check(playPay != null && playPay.DiscountAllowed, "카드 플레이 결제에서는 행동 할인을 쓸 수 있다");
            ui.Pays.Clear();
            g.ResolveEncounter(g.NewCard("01123"));
            PaymentRequest soundPay = ui.Pays.FirstOrDefault(r => r.Title == "음파 폭발");
            Check(soundPay != null && !soundPay.DiscountAllowed, "조우 결제 창에서는 할인 선택지가 없다");
            ui.Pays.Clear();
            g.PlayCard(g.NewCard("01005"));         // 손에 없는 카드 — 조용히 무시
            Check(true, "예외 없이 처리된다");

            // ══════════════════════════════════════════ 15. 어벤져스 집결! — 영웅도 준비
            Section("v1.8.7 — 어벤져스 집결!은 영웅도 준비시킨다 (15)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Identity.Exhausted = true;
            Card assemble = GiveCard(g, "03015");
            ui.Chooser = p => 0;
            g.PlayCard(assemble);
            Check(!g.Identity.Exhausted, "[[어벤져]] 영웅(캡틴 아메리카)도 준비된다");
            Check(g.Identity.TempAtk >= 1 && g.Identity.TempThw >= 1, "영웅 공격·저지 +1",
                $"atk+{g.Identity.TempAtk}, thw+{g.Identity.TempThw}");
            Card second = GiveCard(g, "03015");
            string block = g.PlayBlockReason(second);
            Check(block != null, "라운드당 1장 — 두 번째는 플레이 전에 막힌다", block ?? "막히지 않음");
            int handAfterAssemble = g.Hand.Count;
            g.PlayCard(second);
            Check(g.Hand.Contains(second) && g.Hand.Count == handAfterAssemble, "막혔을 때 카드와 비용이 그대로 남는다");

            // ══════════════════════════════════════════ 17. 경호는 '공격'만 막는다
            Section("v1.8.7 — 경호는 공격만 막는다 (17)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
            g.Form = Form.Hero;
            g.Minions.Clear();
            PutMinionForTest(g, "01120");           // 무장 경비원(경호)
            Check(g.GuardMinionInPlay, "경호 하수인이 필드에 있다");
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            Card mock = g.NewCard("03020");         // 모킹버드(재판)
            mock.Zone = Zone.Play; mock.MaxHp = mock.Def.Hp;
            g.Play.Add(mock);
            g.OnAllyEnter(mock);
            // 2026-12-24 — 재판 모킹버드도 사전 질문이 먼저 뜨므로 대상 창을 찾는다.
            ChoicePrompt stun = ui.Prompts.FirstOrDefault(p => p.Mode == ChoiceMode.TargetEnemy);
            Check(stun != null, "모킹버드: 기절시킬 적 선택 창이 뜬다");
            Check(stun != null && stun.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)),
                "모킹버드(재판): 경호 하수인이 있어도 빌런을 고를 수 있다",
                stun == null ? "없음" : string.Join(" / ", stun.Options.Select(o => o.Label)));
            ui.Prompts.Clear();
            Card mockCore = g.NewCard("01083");
            mockCore.Zone = Zone.Play; mockCore.MaxHp = mockCore.Def.Hp;
            g.Play.Add(mockCore);
            g.OnAllyEnter(mockCore);
            ChoicePrompt stun2 = ui.Prompts.FirstOrDefault(p => p.Options.Any(o => ReferenceEquals(o.Tag, g.Villain)));
            Check(stun2 != null, "모킹버드(코어본): 경호 하수인이 있어도 빌런을 고를 수 있다",
                string.Join(" / ", ui.Prompts.Select(p => p.Title + ":" + p.Options.Count)));
            // 공격은 여전히 막힌다
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.PickEnemy("공격 대상");
            ChoicePrompt attackPrompt = ui.Prompts.LastOrDefault();
            Check(attackPrompt != null && attackPrompt.Options.All(o => !ReferenceEquals(o.Tag, g.Villain)),
                "경호 중에는 빌런 공격이 막힌다(공격 대상 목록에 빌런 없음)",
                attackPrompt == null ? "없음" : string.Join(" / ", attackPrompt.Options.Select(o => o.Label)));

            // ══════════════════════════════════════════ 18. 호크아이 — 재판본(03012)도 반응
            Section("v1.8.7 — 호크아이 반응은 재판본도 작동한다 (18)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            Card hawk = g.NewCard("03012");
            hawk.Zone = Zone.Play; hawk.MaxHp = hawk.Def.Hp; hawk.Counters = 4;
            g.Play.Add(hawk);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            var v2 = g.NewCard("01167");
            g.PutMinion(v2);
            ChoicePrompt hawkPrompt = ui.Prompts.FirstOrDefault(p => p.Title == "호크아이");
            Check(hawkPrompt != null, "호크아이(03012): 하수인 등장에 반응한다");
            Check(v2.Damage >= 2, "(재판) 화살 1개로 피해 2", v2.Damage.ToString());
            Check(hawk.Counters == 3, "(재판) 화살 카운터 1개 소모", hawk.Counters.ToString());
            Check(hawkPrompt != null && hawkPrompt.PreviewCode == "03012", "반응 창이 실제 보유 카드(03012)를 보여 준다",
                hawkPrompt == null ? "없음" : hawkPrompt.PreviewCode);

            g = NewSetup(ui, "ultron", Difficulty.Normal, "under_attack", "spider-man");
            g.Form = Form.Hero;
            hawk = g.NewCard("03012"); hawk.Zone = Zone.Play; hawk.MaxHp = hawk.Def.Hp; hawk.Counters = 4; g.Play.Add(hawk);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            Card drone = g.PutDroneIntoPlay("테스트");
            Check(ui.Prompts.Any(p => p.Title == "호크아이"), "드론 등장에도 호크아이가 반응한다");
            Check(drone != null && (!g.Minions.Contains(drone) || drone.Damage == 2),
                "드론에게도 화살 피해가 들어간다(드론은 체력 1이라 처치)", drone == null ? "없음" : $"damage {drone.Damage}, alive {g.Minions.Contains(drone)}");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Minions.Clear();
            hawk = g.NewCard("03012"); hawk.Zone = Zone.Play; hawk.MaxHp = hawk.Def.Hp; hawk.Counters = 4; g.Play.Add(hawk);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            var nearlyDead = g.NewCard("01167");
            nearlyDead.MaxHp = nearlyDead.Def.Hp;
            nearlyDead.Damage = nearlyDead.MaxHp - 2;      // 호크아이 2점에 처치
            g.PutMinion(nearlyDead);
            Check(!g.Minions.Contains(nearlyDead), "호크아이 화살로 하수인이 처치된다",
                $"{nearlyDead.Damage}/{nearlyDead.MaxHp}, alive {g.Minions.Contains(nearlyDead)}");
            // 항목28(2026-12-26) — 신속(강제 반응)이 호크아이(선택 반응)보다
            // 먼저 해결되므로, 체력 2 신속 하수인도 먼저 공격한 뒤 처치된다.
            Check(ui.Prompts.Any(p => p.Mode == ChoiceMode.Defense),
                "신속 하수인이 호크아이보다 먼저 공격한다(항목28)");

            // ══════════════════════════════════════════ 19. 방패 던지기 — 방패 없으면 플레이 불가
            Section("v1.8.7 — 방패가 없으면 방패 던지기를 쓸 수 없다 (19)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
            g.Form = Form.Hero;
            Card noShield = GiveCard(g, "03006");
            string blocked = g.PlayBlockReason(noShield);
            Check(blocked != null, "방패가 없으면 플레이 전에 막힌다", blocked ?? "막히지 않음");
            int before = g.Hand.Count;
            ui.Chooser = p => 0;
            g.PlayCard(noShield);
            Check(g.Hand.Contains(noShield) && g.Hand.Count == before, "막히면 카드도 비용도 그대로다");
            PutPlay(g, "03009");
            Check(g.PlayBlockReason(noShield) == null, "방패가 있으면 플레이할 수 있다");
        }
    }
}
