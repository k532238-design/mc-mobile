using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.12 (Wave 6-3) — 사이클롭스 · 피닉스 영웅 팩 73장 검증.
    ///
    ///  · 데이터 — 33001~33035(36장) · 34001~34035(37장) · 기본 덱 40장씩
    ///  · 해금 — 뮤턴트 제네시스 익스 클리어 보상(사이클롭스·피닉스) · 성향 무관 [[엑스맨]] 덱 규칙
    ///  · 사이클롭스 — 옵틱 블래스트 · 풀 블래스트 · 단련 · 임시 전술 · 야전 사령관 · 유토피아 · 데인저 룸 · 팀워크
    ///  · 피닉스 — 피닉스 포스(억제↔해방) · 사이오닉 유대 · 염동 방패 · 잿더미에서의 부활 · 정신 지배 · 정신 마비
    ///  · 조우 — 타오르는 굶주림 · 다크 피닉스 · 세계를 삼키다 · 유전자 치료 · 불타는 분노
    /// </summary>
    public static partial class Program
    {
        /// <summary>v3.13 — Wave 6 영웅 팩 4명 중 해금된 수.</summary>
        private static int Wave6UnlockedCount(Progress p)
        {
            int n = 0;
            foreach (string key in Progress.Wave6HeroKeys()) if (p.IsHeroUnlocked(key)) n++;
            return n;
        }

        private static Card V312Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card V312Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static Card V312Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Func<ChoicePrompt, int> V312Pick(params string[] contains)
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

        /// <summary>이벤트를 무료로 내어 효과까지 해결한다(비용·대상 선택만 건너뛰고 본문은 그대로).</summary>
        private static bool V312Play(Game g, string code)
        {
            Card c = V312Hand(g, code);
            g.PlayCardFree(c);
            return !g.Hand.Contains(c);
        }

        private static void V312Wave63(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v3.12 — 사이클롭스 · 피닉스 데이터 (8)");
            var cyc = CardDatabase.All.Keys.Where(k => k.StartsWith("33", StringComparison.Ordinal)).ToList();
            var phx = CardDatabase.All.Keys.Where(k => k.StartsWith("34", StringComparison.Ordinal)).ToList();
            Check(cyc.Count == 36 && phx.Count == 37, "33xxx 36장 · 34xxx 37장", $"{cyc.Count}/{phx.Count}");
            Check(CardDatabase.All.Count == 4644, "전체 카드 4,644장", CardDatabase.All.Count.ToString());
            Check(CardDatabase.HeroDecks.Count == 71 && CardDatabase.HeroDeck("cyclops") != null && CardDatabase.HeroDeck("phoenix") != null,
                "영웅 덱 71종 — 사이클롭스 · 피닉스 등록");
            Check(CardDatabase.DeckCards("cyclops-leadership").Count == 40 && CardDatabase.DeckCards("phoenix-justice").Count == 40,
                "기본 덱 40장씩", CardDatabase.DeckCards("cyclops-leadership").Count + "/" + CardDatabase.DeckCards("phoenix-justice").Count);
            Check(CardDatabase.PackOwner("33001a") == "cyclops" && CardDatabase.PackOwner("34001a") == "phoenix" &&
                  CardDatabase.PackOwner("33002") == "cyclops" && CardDatabase.PackOwner("34011") == "phoenix",
                "코드 접두사 → 영웅 팩(33 사이클롭스 · 34 피닉스)");
            Check(CardDatabase.Get("33005").Temporary && CardDatabase.Get("33006").Temporary && CardDatabase.Get("33007").Temporary &&
                  !CardDatabase.Get("33016").Temporary,
                "임시(Temporary) — 약점 공략 · 숙련된 방어 · 우선 표적만");
            Check(CardDatabase.Get("34030").Permanent && CardDatabase.Get("34030").Amplify == 1 &&
                  CardDatabase.Get("34002a").Permanent && CardDatabase.Get("34002b").Permanent,
                "세계를 삼키다 영속·증폭 1 · 피닉스 포스 영속");
            Check(!CardDatabase.All.Values.Any(c => (c.Code.StartsWith("33", StringComparison.Ordinal) || c.Code.StartsWith("34", StringComparison.Ordinal)) &&
                    ((c.Text ?? "").Contains("페이즈") || (c.Text ?? "").Contains("인쇄"))),
                "새 카드(33·34) 문구 — '단계' 표기 · '인쇄' 없음");

            // ══════════════════════════════════════════ 2. 해금
            Section("v3.12 — 해금 · 영웅 팩 보상 (5)");
            Progress fresh = Progress.CreateNew();
            fresh.AutoSave = false;
            Check(!fresh.IsHeroUnlocked("cyclops") && !fresh.IsHeroUnlocked("phoenix") &&
                  !fresh.IsCardAvailable("33002") && !fresh.IsCardAvailable("34011"),
                "진행도 0 — 두 영웅과 그 팩 카드는 잠겨 있다");
            fresh.Data.UnlockedHeroes.Add("cyclops");
            Check(fresh.IsCardAvailable("33002") && !fresh.IsCardAvailable("34011"),
                "사이클롭스 해금 — 33xxx 는 열리고 34xxx 는 잠긴다");
            var pr = Progress.CreateNew();
            pr.AutoSave = false;
            pr.ApplyVictory("cyclops", "sabretooth", Difficulty.Expert, 6);
            Check(pr.Wave6RewardsEarned() == 1 && pr.HasPendingWave6Choice, "세이버투스 익스 1회 → 영웅 택1 보상 1",
                pr.Wave6RewardsEarned().ToString());
            Check(pr.ChooseWave6Hero("cyclops") && pr.IsHeroUnlocked("cyclops") && !pr.IsHeroUnlocked("phoenix"),
                "사이클롭스 선택 — 보상 1회로는 한 명만 해금");
            pr.ApplyVictory("cyclops", "mansion_attack", Difficulty.Expert, 6);
            // v3.13 — Wave 6 영웅 팩이 4개(사이클롭스·피닉스·울버린·스톰)라 한 번 더 고른다.
            Check(pr.IsHeroUnlocked("cyclops") && !pr.IsHeroUnlocked("phoenix") && pr.HasPendingWave6Choice,
                "보상이 하나 더 쌓이면 택1 보상 1회 추가(남은 3명)");
            Check(pr.ChooseWave6Hero("phoenix") && pr.IsHeroUnlocked("phoenix"),
                "피닉스 선택 — 보상 2회로 두 영웅 해금");
            var pr2 = Progress.CreateNew();
            pr2.AutoSave = false;
            pr2.ApplyVictory("cyclops", "magneto", Difficulty.Expert, 6);
            pr2.ApplyVictory("colossus", "sabretooth", Difficulty.Expert, 6);
            pr2.GrantWave6Rewards();
            Check(pr2.PendingHeroChoices(Progress.Wave6Pack) + Wave6UnlockedCount(pr2) == 2,
                "서로 다른 영웅 2명 × 익스 → 보상 2(택1 2회 또는 자동 해금)");

            // ══════════════════════════════════════════ 3. 피닉스 포스
            Section("v3.12 — 피닉스 포스 · 사이오닉 유대 (11)");
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            Check(g.IsPhoenix && g.W63ForceFront != null && g.W63ForceFront.Def.Code == "34002a",
                "셋업 — 억제 면이 위로");
            Check(g.W63ForceFront.Counters == 4 && g.W63Restrained, "셋업 — 파워 카운터 4개 · [[억제]]",
                g.W63ForceFront.Counters.ToString());
            int atkBase = g.HeroAtk, thwBase = g.HeroThw;
            g.W63RemovePower(1);
            Check(g.W63ForceFront.Counters == 3 && g.W63Restrained, "카운터 1개 제거 → 3 · 여전히 억제");
            g.W63RemovePower(3);
            Check(g.W63Unleashed && g.W63ForceFront.Counters == 0, "마지막 카운터 제거 → [[해방]]");
            Check(g.HeroAtk == atkBase + 2 && g.HeroThw == Math.Max(0, thwBase - 2),
                $"해방 — 공격 +2 · 저지 -2 ({atkBase}→{g.HeroAtk}, {thwBase}→{g.HeroThw})");
            Check(g.HasTrait(g.Identity, "Unleashed") && !g.HasTrait(g.Identity, "Restrained"),
                "해방 특성 부여 · 억제 특성 상실");
            g.W63PlacePower(4);
            Check(g.W63Restrained && g.W63ForceFront.Counters == 4, "카운터 4개 이상 → 억제 면으로 복귀",
                g.W63ForceFront.Counters.ToString());
            Check(g.HeroAtk == atkBase && g.HeroThw == thwBase, "억제 복귀 — 수치 원래대로");
            if (g.Form != Form.Hero) g.FlipForm();
            var opts = g.BuildPaymentOptions(null);
            Check(opts.Any(o => o.Source == "w63bond"), "사이오닉 유대 — 결제 후보(만능 1)");
            var visorOpts = g.BuildPaymentOptions(null);
            Check(visorOpts != null && visorOpts.All(o => o.Source != "w63visor"), "루비 쿼츠 바이저는 일반 결제 후보에 없다");
            Card fieldCat = V312Put(g, "34005");
            g.W63PlacePower(0);
            g.W63RemovePower(4);
            Check(g.W63Unleashed && g.Players[0].Aerial, "해방 + 피닉스 슈트 — 비행");
            Check(g.HeroRetaliate >= 1, "해방 + 피닉스 슈트 — 보복 1", g.HeroRetaliate.ToString());
            g.W63PlacePower(4);
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            Check(!g.Identity.Stunned, "억제 + 피닉스 슈트 — 침착(기절·혼란 무효)");

            // ══════════════════════════════════════════ 4. 염동 방패 · 잿더미
            Section("v3.12 — 염동 방패 · 잿더미에서의 부활 (4)");
            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            Card shield = g.NewCard("34007");
            shield.Zone = Zone.Play;
            shield.Host = g.Identity;
            g.Identity.Attachments.Add(shield);
            Card attacker = V312Minion(g, "01132");
            int before = g.Identity.Damage;
            g.AttackPlayer(3, false, false, "테스트 공격", true, attacker);
            Check(g.Identity.Damage == before && shield.Damage == 3, "염동 방패 — 공격 피해를 대신 받는다",
                $"{g.Identity.Damage}/{shield.Damage}");
            g.AttackPlayer(2, false, false, "테스트 공격", true, attacker);
            Check(!g.Identity.Attachments.Contains(shield), "염동 방패 — 피해 5점 누적에 버린다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            Card rise = V312Put(g, "34006");
            g.Identity.Damage = g.Identity.MaxHp;
            g.DealDamage(g.Identity, 5, false, "테스트");
            Check(!g.GameEnded && g.Identity.Damage == 0 && g.RemovedFromGame.Any(c => c.Def.Code == "34006"),
                "잿더미에서의 부활 — 패배 대신 기본 체력으로 복귀, 카드는 게임에서 제거");
            Check(g.W63ForceFront.Counters == 0, "잿더미에서의 부활 — 파워 카운터를 모두 제거");

            // ══════════════════════════════════════════ 5. 사이클롭스
            Section("v3.12 — 사이클롭스 (10)");
            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            Check(g.IsCyclops, "사이클롭스로 게임 시작");
            g.Phase = Phase.Player;
            Card villain = g.Villain;
            Card tactic = g.NewCard("33005");
            villain.Attachments.Add(tactic);
            g.Identity.Exhausted = false;
            if (g.Form != Form.Hero) g.FlipForm();
            g.Hand.Clear();
            for (int i = 0; i < 3; i++) V312Hand(g, "33024");
            int hp = villain.Damage;
            g.HeroSpecial();
            Check(villain.Damage == hp + 4, "옵틱 블래스트 — 피해 3 + 약점 공략 1", (villain.Damage - hp).ToString());
            Check(g.W63OpticBlastUsed, "옵틱 블래스트 — 라운드 1회 플래그");
            g.Identity.Exhausted = false;
            int hp2 = villain.Damage;
            g.HeroSpecial();
            Check(villain.Damage == hp2, "옵틱 블래스트 — 같은 라운드 두 번째는 막힌다");
            // v3.15.18 — 옵틱 블래스트 한도는 공용 게이트(LimitUsage)가 강제한다. 풀 블래스트 검사를 위해
            //   같은 라운드에서 다시 쓰려면 플래그가 아니라 게이트의 라운드 사용량을 비워야 한다.
            g.W63OpticBlastUsed = false;
            g.LimitUsage.ResetRoundCounts();
            g.Identity.Exhausted = false;
            g.Villain.Damage = 0;
            if (g.Villain.Damage >= g.Villain.MaxHp) g.Villain.MaxHp = 40;
            g.Villain.MaxHp = 40;
            V312Hand(g, "33008");
            g.Identity.Exhausted = false;
            int hp3 = g.Villain.Damage;
            g.HeroSpecial();
            Check(g.Villain.Damage - hp3 >= 11 && g.Identity.Exhausted,
                "풀 블래스트 — 사이클롭스를 소진해 피해 +8 · 압살", (g.Villain.Damage - hp3).ToString());
            // 임시 전술 — 라운드 끝에 버린다.
            g.Villain.Damage = 0;
            g.Villain.MaxHp = 40;
            g.EndOfVillainPhase();
            Check(!g.Villain.Attachments.Contains(tactic) || g.Villain.Attachments.All(a => a.Def.Code != "33005"),
                "임시 — 라운드가 끝나면 적 장착 카드를 버린다");
            // 야전 사령관이 있으면 하수인 장착은 남는다.
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            V312Put(g, "33004");
            Card minion = V312Minion(g, "01132");
            Card mark = g.NewCard("33032");
            minion.Attachments.Add(mark);
            g.EndOfVillainPhase();
            Check(g.Minions.Contains(minion) && minion.Attachments.Contains(mark),
                "야전 사령관 — 하수인에 장착한 전술은 임시를 잃고 남는다");
            // 유토피아 · 데인저 룸
            ui.Chooser = p => 0;
            foreach (string allyCode in new[] { "33011", "33019", "34021" }) V312Put(g, allyCode);
            V312Put(g, "33020");
            Check(g.Players[0].AllyLimit == 4, "유토피아 — 모두 [[엑스맨]]이면 동료 한도 4", g.Players[0].AllyLimit.ToString());
            Card mj = V312Put(g, "01050");
            Check(g.Players[0].AllyLimit == 3, "비-엑스맨 동료가 들어오면 한도 3으로 복귀", g.Players[0].AllyLimit.ToString());
            g.Play.Remove(mj);

            // ══════════════════════════════════════════ 6. 단련 · 팀워크 · 팀업
            Section("v3.12 — 끊임없는 훈련 · 팀워크 · 팀업 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            ui.Chooser = p => 0;
            if (g.Form != Form.AlterEgo) g.FlipForm();
            Card training = g.NewCard("33005");
            training.Zone = Zone.Deck;
            g.Deck.Insert(0, training);
            g.AlterEgoSpecial();
            Check(g.Hand.Contains(training) && g.W63TrainingUsed,
                "끊임없는 훈련 — 덱에서 [[전술]] 업그레이드를 찾아 손에");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            ui.Chooser = p => 0;
            if (g.Form != Form.Hero) g.FlipForm();
            Card helper = V312Put(g, "33013");   // 록슬라이드 공격력 2
            helper.Exhausted = false;
            V312Hand(g, "33017");
            for (int i = 0; i < 3; i++) V312Hand(g, "33024");
            int beforeAtk = helper.Exhausted ? 0 : g.AllyAtk(helper);
            int twSum = g.W63OfferTeamwork(3, true);
            Check(twSum == 3 + beforeAtk && helper.Exhausted, "팀워크 — 동료를 소진해 기본 공격에 공격력 합산",
                $"{twSum} (동료 {beforeAtk})");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            ui.Chooser = p => 0;
            Card rapport = V312Hand(g, "33023");
            Check(g.PlayBlockReason(rapport) != null, "정신 교감 — 피닉스가 없으면 사용할 수 없다",
                g.PlayBlockReason(rapport));
            Check(!DeckRules.TeamUpHeroMatches("cyclops", "34035") && DeckRules.TeamUpHeroMatches("phoenix", "34035")
                  && DeckRules.TeamUpHeroMatches("storm", "34035"),
                "팀업 덱 규칙 — 소울 시스터즈는 피닉스·스톰 모두 편성 가능 (구간33 E3)");
            Check(DeckRules.IsAnyAspectXMenAlly(CardDatabase.Get("34014")) &&
                  DeckRules.AddBlockReason(DeckFor("cyclops-leadership"), "34014") == null,
                "사이클롭스 — 성향에 관계없이 [[엑스맨]] 동료 편성");
            Check(DeckRules.AddBlockReason(DeckFor("cyclops-leadership"), "01050") != null,
                "사이클롭스 — [[엑스맨]]이 아닌 다른 성향 동료는 막는다");

            // ══════════════════════════════════════════ 7. 피닉스 카드
            Section("v3.12 — 정신 지배 · 정신 마비 · 사이킥 조작 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            Card host = V312Minion(g, "01132");
            g.W63ConvertMinionToAlly(host);
            Check(!g.Minions.Contains(host) && g.Play.Contains(host) && host.Def.Kind == CardType.Ally,
                "정신 지배 — 하수인이 조종하는 동료가 된다");
            Check(host.Def.Thw == CardDatabase.Get("01132").Sch && (host.Def.Text ?? "") == "",
                "정신 지배 — 텍스트 공백 · 저지 = 기본 암약 수치", host.Def.Thw.ToString());
            Check(g.HasTrait(host, "Controlled"), "정신 지배 — [[지배됨]] 특성");
            g.DefeatAlly(host);
            Check(g.EncounterDiscard.Contains(host) && host.Def.Kind == CardType.Minion,
                "정신 지배 — 격파되면 조우 버린 더미로(원래 카드로 복귀)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            Card para = V312Minion(g, "01132");
            Card mp = g.NewCard("34008");
            mp.Host = para;
            para.Attachments.Add(mp);
            para.Exhausted = false;
            int dmg = para.Damage;
            g.MinionActivation(para);
            Check(para.Damage == dmg && !para.Exhausted, "정신 마비 — 장착된 하수인은 활성화할 수 없다");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = V312Pick("사용한다");
            if (g.Form != Form.Hero) g.FlipForm();
            g.Hand.Clear();
            for (int i = 0; i < 3; i++) V312Hand(g, "34025");   // 결제용 자원
            V312Hand(g, "34017");
            g.Threat = 3;
            int threatBefore = g.Threat;
            g.VillainScheming("테스트 암약");
            Check(g.Threat < threatBefore, "사이킥 조작 — 암약 위협을 놓는 대신 그만큼 제거", $"{threatBefore}→{g.Threat}");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            V312Put(g, "01088");
            int th0 = g.Threat;
            g.VillainScheming("테스트 암약");
            Check(g.Threat > th0, "사이킥 조작 없이는 위협이 그대로 놓인다");

            // ══════════════════════════════════════════ 8. 조우 카드
            Section("v3.12 — 다크 피닉스 · 세계를 삼키다 · 타오르는 굶주림 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            Card dp = g.NewCard("34029");
            dp.Zone = Zone.SetAside;
            g.SetAside.Add(dp);
            Card ctw = g.NewCard("34030");
            ctw.Zone = Zone.SetAside;
            g.SetAside.Add(ctw);
            g.W63RevealDarkPhoenix();
            Check(g.Minions.Any(m => m.Def.Code == "34029"), "다크 피닉스 공개");
            Check(g.SideSchemes.Any(s => s.Def.Code == "34030"), "다크 피닉스 — 세계를 삼키다를 찾아 공개");
            Card ctwInPlay = g.SideSchemes.First(s => s.Def.Code == "34030");
            Check(ctwInPlay.Threat == ctwInPlay.Def.BaseThreat && ctwInPlay.Def.BaseThreat == 6,
                "세계를 삼키다 — 시작 위협 6", ctwInPlay.Threat.ToString());
            g.RemoveThreat(ctwInPlay, 6, "테스트");
            Check(g.SideSchemes.Contains(ctwInPlay) && ctwInPlay.Threat == 0,
                "세계를 삼키다 — 영속이라 위협 0에서도 격파되지 않는다");
            int amp = g.AmplifyIconsInPlay();
            Check(amp == g.SideSchemes.Concat(new[] { g.MainScheme }).Sum(c => c != null && c.Def != null ? c.Def.Amplify : 0) - 1,
                "세계를 삼키다 — 위협 0이면 증폭 아이콘을 잃는다", amp.ToString());
            g.PlaceThreat(ctwInPlay, 12, "테스트");
            Check(g.GameEnded, "세계를 삼키다 — 위협 12 이상이면 즉시 패배");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            g.W63RemovePower(4);
            Card bh = g.NewCard("34028");
            g.EncounterDiscard.Add(bh);
            Card dp2 = g.NewCard("34029");
            g.EncounterDeck.Add(dp2);
            Card ctw2 = g.NewCard("34030");
            g.EncounterDeck.Add(ctw2);
            bool handled = g.W63ResolveObligation(bh);
            Check(handled && g.Minions.Any(m => m.Def.Code == "34029"),
                "타오르는 굶주림 — [[해방]]이면 다크 피닉스를 찾아 공개");
            Check(g.RemovedFromGame.Any(c => c.Def.Code == "34028"),
                "타오르는 굶주림 — 해방이면 게임에서 제거");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix");
            ui.Chooser = p => 0;
            Card bh2 = g.NewCard("34028");
            g.EncounterDiscard.Add(bh2);
            int cnt = g.W63ForceFront.Counters;
            g.W63ResolveObligation(bh2);
            Check(g.W63ForceFront.Counters == cnt - 1, "타오르는 굶주림 — [[억제]]면 파워 카운터 1 제거",
                g.W63ForceFront.Counters.ToString());
            // 유전자 치료
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops");
            ui.Chooser = p => 0;
            Card lowM = V312Minion(g, "01132");
            Card gt = g.NewCard("33030");
            g.W63AttachGeneTherapy(gt);
            Check(g.Villain.Attachments.Contains(gt) || lowM.Attachments.Contains(gt),
                "유전자 치료 — 가장 낮은 공격력의 적에게 장착");

            // ══════════════════════════════════════════ 9. 2인
            Section("v3.12 — 2인: 야전 사령관 턴 순서 (2)");
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            var gd = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", "phoenix");
            Check(gd.Players.Count == 2 && gd.Players[0].HeroDef.Code == "33001a" &&
                  gd.Players[1].HeroDef.Code == "34001a",
                "2인 — 사이클롭스 + 피닉스 시작");
            Check(gd.Players[1].Play.Any(c => c.Def.Code == "34002a"), "2인 — 피닉스 플레이어만 피닉스 포스를 셋업한다");
            gd.EndOfVillainPhase();
            int naturalFirst = gd.ActiveIndex;
            var gd2 = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", "phoenix");
            V312Put(gd2, "33004");
            gd2.EndOfVillainPhase();
            Check(gd2.ActiveIndex == 0 && naturalFirst != 0,
                "야전 사령관 — 선 플레이어 토큰을 빼앗지 않고 첫 턴만 사이클롭스가", $"야전={gd2.ActiveIndex} 기본={naturalFirst}");
            // 다른 플레이어가 야전 사령관을 조종해도 하수인 장착 전술은 남는다(2인).
            var gd3 = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", "cyclops");
            using (gd3.As(gd3.Players[1])) V312Put(gd3, "33004");
            Card m63 = V312Minion(gd3, "01132");
            m63.Attachments.Add(gd3.NewCard("33005"));
            gd3.EndOfVillainPhase();
            Check(gd3.Minions.Contains(m63) && m63.Attachments.Count == 1,
                "2인 — 야전 사령관이 다른 플레이어에 있어도 하수인 장착 전술은 남는다");

            // ══════════════════════════════════════════ 10. 이벤트 전수 실행
            Section("v3.12 — 새 이벤트 · 카드 실행 (13)");
            ui.Chooser = p => 0;
            foreach (string code in new[] { "33009", "33010", "33021", "33022", "34010", "34011", "34012",
                                            "34013", "34018", "34019", "34032", "34034", "34035" })
            {
                g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    code.StartsWith("34", StringComparison.Ordinal) ? "phoenix" : "cyclops");
                ui.Chooser = p => 0;
                if (g.Form != Form.Hero) g.FlipForm();
                V312Minion(g, "01132");
                V312Put(g, "33020");
                V312Put(g, "34004");
                bool played = V312Play(g, code);
                Check(played, $"카드 실행 — {code} {CardDatabase.Get(code).Ko}");
            }
        }

        /// <summary>덱 빌딩 검사용 — 비어 있는 영웅 덱.</summary>
        private static DeckDefinition DeckFor(string heroDeckKey)
        {
            bool cyclops = heroDeckKey.StartsWith("cyclops", StringComparison.Ordinal);
            return new DeckDefinition
            {
                HeroKey = cyclops ? "cyclops" : "phoenix",
                AspectKey = cyclops ? "leadership" : "justice"
            };
        }
    }
}
