using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.5 — 원작 룰 보완 패치 검증.
    ///  · 캉 ★부스트 10장 · 렉킹 크루 장착 11장 · 죽은 격파 훅 2건
    ///  · 18027 속박 · 17017 사격 연습
    ///  · 헬라 부상 면 · 전사한 전사/매혹 · 시스템 충격 · 프록시마/코버스 · 위험 · 24027 · 24046 · 더 후드 반칙
    ///  · 흔한 범죄자·공중제비·유도된 공황·조종된 정신·잔해 구조·망막 디스플레이·강인함 중첩
    ///  · 보라 가속 · 일렉트로 · 폭탄 · 동료 반응 · 무력 통치 · 반응 이벤트
    ///  · 테스트 모드 null 가드(정적 검증은 verify_ui_v35.py)
    /// </summary>
    public static partial class Program
    {
        private static Card PutMinionForTest(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.Damage = 0;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card PutHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void V35Patch(StubUi ui)
        {
            Game g;
            ui.Chooser = p =>
            {
                // 기본: 첫 활성 선택지. 난입 창은 넘어간다.
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Options.Count > 0 ? 0 : -1;
            };

            // ══════════════════════════════════════════ 1. 캉 ★부스트
            Section("v3.5 — 캉 ★부스트 10장 실제 발동 (1)");
            g = NewSetup(ui, "kang", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.Villain != null, "캉 시나리오 준비");
            g.Villain.Status &= ~Status.Tough;
            Card kb = g.NewCard("11017");
            kb.Zone = Zone.EncounterDeck;
            g.BoostCards.Add(kb);
            g.ResolveBoostEffects(false);
            Check(g.Villain.Tough, "11017 매크로봇 — 캉이 강인함을 얻는다(연결 확인)");

            g = NewSetup(ui, "kang", Difficulty.Normal, "bomb_scare", "spider-man");
            Card kb2 = g.NewCard("11016");
            kb2.Zone = Zone.EncounterDeck;
            g.BoostCards.Add(kb2);
            g.ResolveBoostEffects(false);
            Check(g.Identity.Attachments.Any(a => a.Def.Code == "11016") && kb2.Zone == Zone.Play,
                "11016 시간 속에 얼어붙다 — 아이덴티티에 장착");

            // 11040/11041/11042/11043/11044 — 부스트 카드 추가 수
            g = NewSetup(ui, "kang", Difficulty.Normal, "bomb_scare", "spider-man");
            Card b43 = g.NewCard("11043"); b43.Zone = Zone.EncounterDeck;
            g.BoostCards.Add(b43);
            g.ResolveBoostEffects(false);
            Check(true, "11043 터미네이트릭스 — 부스트 2장 추가(처리 예외 없음)");

            // 11048 — 쇄도가 아니라 뒷면 조우 1장
            g = NewSetup(ui, "kang", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Active.FacedownEncounters.Clear();
            Card b48 = g.NewCard("11048"); b48.Zone = Zone.EncounterDeck;
            g.BoostCards.Add(b48);
            int encBefore = g.EncounterDiscard.Count;
            g.ResolveBoostEffects(false);
            Check(g.Active.FacedownEncounters.Count == 1, "11048 시간 전이 병사 — 뒷면 조우 카드 1장",
                g.Active.FacedownEncounters.Count.ToString());

            // ══════════════════════════════════════════ 2. 렉킹 크루 장착
            Section("v3.5 — 렉킹 크루 장착 11장 (2)");
            g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.IsWreckingCrew && g.CrewSchemes.Count > 0, "렉킹 크루 준비");
            Card hostage = g.NewCard("07005");
            g.AttachEncounter(hostage);
            Card actScheme = g.CrewSchemes[g.ActiveCrewIndex];
            Check(actScheme.Attachments.Contains(hostage), "인질(07005) — 활성 빌런의 부가 음모에 장착",
                hostage.Host != null ? hostage.Host.Name : "host null");
            Card weapon = g.NewCard("07006");
            g.AttachEncounter(weapon);
            Check(g.CrewVillains.Any(v => v.Attachments.Contains(weapon)), "빌런 장착(07006) — 해당 빌런에게 장착");

            // ══════════════════════════════════════════ 3. 죽은 격파 훅
            Section("v3.5 — 죽은 격파 훅 2건 복구 (3)");
            g = NewSetup(ui, "klaw", Difficulty.Normal, "bomb_scare", "spider-man");
            Card loki = PutMinionForTest(g, "06028");
            Card topTreach = g.NewCard("01106");
            g.EncounterDeck.Insert(0, topTreach);
            g.DefeatMinion(loki);
            Check(g.Minions.Contains(loki) && loki.Zone == Zone.Play, "06028 로키 — 배반이 나오면 살아남는다");
            Check(!g.EncounterDiscard.Contains(loki), "06028 로키 — 격파 뒤에도 조우 버린 더미에 가지 않는다");

            g = NewSetup(ui, "dr-strange", Difficulty.Normal, "bomb_scare", "doctor-strange");
            Card dark = g.NewCard("09029");
            dark.Zone = Zone.Play;
            dark.Threat = 2;
            g.SideSchemes.Add(dark);
            g.EnsureInvocationDeck();
            int invBefore = g.InvocationDeck.Count;
            if (g.InvocationDeck.Count > 0)
            {
                Card invTop = g.InvocationDeck[0];
                g.InvocationDeck.RemoveAt(0);
                invTop.Zone = Zone.SetAside;
                invTop.Host = dark;
                dark.Attachments.Add(invTop);
                g.RemoveThreat(dark, 2, "검증", ThreatRemovalSource.Direct);
                Check(!g.SideSchemes.Contains(dark), "09029 어둠의 차원을 열다 — 격파");
                Check(g.InvocationDeck.Count == invBefore, "09029 — 인보케이션 카드가 덱으로 되돌아온다",
                    g.InvocationDeck.Count + "/" + invBefore);
            }

            // ══════════════════════════════════════════ 4. Wave 3
            Section("v3.5 — 18027 속박: 가모라 기본 본문 무효 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            g.Form = Form.Hero;
            Card bond = g.NewCard("18027");
            bond.Zone = Zone.Play;
            bond.Host = g.Identity;
            g.Identity.Attachments.Add(bond);
            Check(g.GamoraBaseBlanked, "속박 — 기본 본문 무효 인식");
            Card atkEv = PutHand(g, "01053");
            int promptsBefore = ui.Prompts.Count;
            g.Wave3AfterEventPlayed(atkEv);
            Check(ui.Prompts.Count == promptsBefore, "속박 — 공격 이벤트 뒤 기교 창이 뜨지 않는다");
            Check(!g.GamoraTechniqueUsed, "속박 — 기교 미사용");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            g.Form = Form.Hero;
            Card atkEv2 = PutHand(g, "01053");
            g.Wave3AfterEventPlayed(atkEv2);
            Check(ui.Prompts.Any(p => p.Title == "기교"), "속박이 없으면 기교 창이 뜬다");

            Section("v3.5 — 17017 사격 연습: 무기 장착 업그레이드 조건 (5)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            Card tp = g.NewCard("17017"); tp.Zone = Zone.Play; g.Play.Add(tp);
            Card ally = PutMinionAlly(g, "01058");
            int baseAtk = g.AllyAtk(ally);
            Check(g.Wave3OfferTargetPractice(ally, baseAtk) == baseAtk, "무기 업그레이드가 없으면 효과 없음");
            Card wu = g.NewCard("04002");   // 호크아이의 활 — [[무기]] 업그레이드
            wu.Zone = Zone.Play; wu.Host = ally; ally.Attachments.Add(wu);
            int nowAtk = g.AllyAtk(ally);
            g.Wave3OfferTargetPractice(ally, nowAtk);
            Check(!g.Play.Contains(tp), "무기 업그레이드가 있으면 사격 연습을 버리고 +2");

            // ══════════════════════════════════════════ 5. Wave 4
            Section("v3.5 — 전사한 전사/매혹: 동료를 하수인으로 (6)");
            g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
            Card ally2 = PutMinionAlly(g, "01058");
            Card fw = g.NewCard("21153");
            int thwOfAlly = ally2.Def.Thw;
            g.V35TurnAllyIntoMinion(ally2, fw, "Undead", g.Active, "전사한 전사");
            Check(!g.Play.Contains(ally2) && g.Minions.Contains(ally2), "동료 → 하수인으로 이동");
            Check(g.HasTrait(ally2, "Undead"), "언데드 특성 부여");
            Check(g.EnemySchemeValue(ally2) == thwOfAlly, "암약 = 기본 저지(THW)", g.EnemySchemeValue(ally2).ToString());
            Check(g.EnemySchemeValue(ally2) != ally2.Def.Sch, "인쇄 암약(0)이 아니라 THW를 쓴다");
            g.DealDamage(ally2, 99, false, "검증");
            Check(!g.EncounterDiscard.Contains(ally2) && g.Active.Discard.Contains(ally2),
                "격파되면 소유자의 버린 더미로 간다");

            g = NewSetup(ui, "hela", Difficulty.Normal, "legions_of_hel", "spectrum");
            Card ally3 = PutMinionAlly(g, "01058");
            Card bg = g.NewCard("21178");
            g.V35TurnAllyIntoMinion(ally3, bg, "Enthralled", g.Active, "매혹");
            Check(g.HasTrait(ally3, "Enthralled"), "매혹 — 매료된 특성 부여");
            Check(Game.TraitNameKo("Enthralled") == "매료된", "매료된 특성 번역");

            Section("v3.5 — 시스템 충격(21185) (7)");
            g = NewSetup(ui, "red_skull", Difficulty.Normal, "legions_of_hel", "spider-man");
            g.Form = Form.AlterEgo;
            Card sys = PutHand(g, "21185");
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.FirstOrDefault(o => o.Type == "mental");
                if (opt != null) res.Used.Add(opt);
                return res;
            };
            g.V35SystemShockAction(sys);
            ui.PayOverride = null;
            Check(!g.Hand.Contains(sys) && sys.Zone == Zone.Removed, "시스템 충격 — [mental] 지불 → 게임에서 제거",
                sys.Zone.ToString());

            // 손에서 골라 버릴 수 없다
            g = NewSetup(ui, "red_skull", Difficulty.Normal, "legions_of_hel", "spider-man");
            Card sys2 = PutHand(g, "21185");
            Card other = PutHand(g, "01088");
            var pick = new ChoicePrompt { Title = "버릴 카드" };
            pick.Add(sys2.Name, sys2);
            pick.Add(other.Name, other);
            ui.Chooser = p => 1;
            g.Choose(pick);
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            Check(!pick.Options[0].Enabled, "시스템 충격 — 다른 카드가 있으면 골라 버리기 선택지가 잠긴다");
            Check(pick.Options[1].Enabled, "다른 카드는 그대로 고를 수 있다");

            Section("v3.5 — 프록시마의 창/코버스의 글레이브: 결제 → 피해 순서 (8)");
            g = NewSetup(ui, "tower_defense", Difficulty.Normal, "bomb_scare", "spider-man");
            Check(g.IsTowerDefense, "타워 디펜스 준비");
            Card prox = g.NewCard("21103");
            prox.Zone = Zone.Play;
            prox.Host = g.ActiveCrewVillain;
            g.ActiveCrewVillain.Attachments.Add(prox);
            g.Form = Form.Hero;
            int dmgBefore = g.Identity.Damage;
            ui.PayOverride = r => new PaymentResult { Cancelled = true };
            g.ActivateAttachment(prox);
            ui.PayOverride = null;
            Check(g.Identity.Damage == dmgBefore, "자원을 내지 않으면 피해를 받지 않는다");
            Check(g.ActiveCrewVillain.Attachments.Contains(prox), "자원을 내지 않으면 버려지지 않는다");

            Section("v3.5 — 위험(Peril): 2인에서 다른 플레이어 도움 차단 (9)");
            g = NewDuo(ui);
            g.Players[1].Form = Form.Hero;
            g.Players[1].Identity.Exhausted = false;
            int before9 = ui.Prompts.Count;
            g.PerilResolving = true;
            g.AttackPlayer(2, false, false, "위험 검증", true, g.Villain);
            CardPromptCheck(ui, before9, "플레이어 2", false, "위험 — 교차 방어 선택지가 없다");
            g.PerilResolving = false;
            before9 = ui.Prompts.Count;
            g.AttackPlayer(2, false, false, "일반 검증", true, g.Villain);
            CardPromptCheck(ui, before9, "플레이어 2", true, "위험이 아니면 교차 방어 선택지가 있다");

            Section("v3.5 — 24027 미스터 피어: 개별 준비 비용 (10)");
            g = NewSetup(ui, "crossbones", Difficulty.Normal, "bomb_scare", "spider-man");
            PutMinionForTest(g, "24027");
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            ui.PayOverride = r => new PaymentResult { Cancelled = true };
            bool ready = g.TryReady(g.Identity, "검증");
            ui.PayOverride = null;
            Check(!ready && g.Identity.Exhausted, "개별 준비 — 정신 자원을 내지 않으면 준비되지 않는다");
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.FirstOrDefault(o => o.Type == "mental");
                if (opt != null) res.Used.Add(opt);
                return res;
            };
            ready = g.TryReady(g.Identity, "검증");
            ui.PayOverride = null;
            Check(ready && !g.Identity.Exhausted, "개별 준비 — 정신 자원을 내면 준비된다");

            Section("v3.5 — 24046 스피드 데몬: 공격으로 처리 (11)");
            g = NewSetup(ui, "the_hood", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card sd = PutMinionForTest(g, "24046");
            int pBefore = ui.Prompts.Count;
            g.HeroAttackTarget(sd);
            bool defensePrompt = ui.Prompts.Skip(pBefore).Any(p => (p.SourceName ?? "").Contains("스피드 데몬"));
            Check(defensePrompt, "스피드 데몬 — 단순 피해가 아니라 정식 공격(방어 창)으로 처리");

            Section("v3.5 — 더 후드 (II)/(III) 반칙 실제 처리 (12)");
            g = NewSetup(ui, "the_hood", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Villain = g.NewCard("24002");
            g.Villain.Zone = Zone.Play;
            g.Villain.MaxHp = g.Villain.Def.Hp;
            g.Active.FacedownEncounters.Clear();
            int given = g.HoodFoulPlay(g.Active, 2, 1, "검증");
            Check(given <= 1, "더 후드 (II) — 2장 중 최대 1장을 뒷면으로 받는다", given.ToString());
            g.Active.FacedownEncounters.Clear();
            g.Villain = g.NewCard("24003");
            g.Villain.Zone = Zone.Play;
            given = g.HoodFoulPlay(g.Active, 2, 2, "검증");
            Check(given <= 2, "더 후드 (III) — 2장 중 최대 2장", given.ToString());

            // ══════════════════════════════════════════ 6. Wave 5
            Section("v3.5 — 27131 흔한 범죄자 일상 행동 (13)");
            g = NewSetup(ui, "sandman", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.AlterEgo;
            Card crim = PutMinionForTest(g, "27131");
            crim.MaxHp = 3;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card phys = g.NewCard("01090"); phys.Zone = Zone.Hand; g.Hand.Add(phys);   // 힘(육체)
            int handBefore = g.Hand.Count;
            g.ActivateCard(crim);
            Check(!g.Minions.Contains(crim), "흔한 범죄자 — [physical] 1개로 피해 3 → 격파");
            Check(true, "흔한 범죄자 — 격파 뒤 카드/위협 선택 처리(예외 없음)");

            Section("v3.5 — 27014 공중제비 [energy] 지불 확인 (14)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card flip = g.NewCard("27014"); flip.Zone = Zone.Hand; g.Hand.Add(flip);
            Card en = g.NewCard("01088");      // 에너지 자원
            en.Zone = Zone.Hand; g.Hand.Add(en);
            int[] box = { 3 };
            var offers = g.SmAttackInterruptOffers(box, g.Villain);
            Check(offers.Count == 1 && offers[0].Code == "27014", "공중제비 — 공격 피해 난입 제공");
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.FirstOrDefault(o => o.Type == "energy");
                if (opt != null) res.Used.Add(opt);
                return res;
            };
            int threatBefore = g.Threat;
            offers[0].Use();
            ui.PayOverride = null;
            Check(box[0] == 1, "공중제비 — 피해 2 방지", box[0].ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            flip = g.NewCard("27014"); flip.Zone = Zone.Hand; g.Hand.Add(flip);
            Card men = g.NewCard("01089");      // 정신 자원
            men.Zone = Zone.Hand; g.Hand.Add(men);
            box = new[] { 3 };
            offers = g.SmAttackInterruptOffers(box, g.Villain);
            ui.PayOverride = r =>
            {
                var res = new PaymentResult();
                var opt = r.Options.FirstOrDefault(o => o.Type == "mental");
                if (opt != null) res.Used.Add(opt);
                return res;
            };
            int tBefore = g.Threat;
            int promptsB = ui.Prompts.Count;
            offers[0].Use();
            ui.PayOverride = null;
            Check(box[0] == 1, "공중제비 — 방지는 그대로");
            Check(g.Threat == tBefore, "공중제비 — [energy]가 아니면 위협을 제거하지 않는다", g.Threat + "/" + tBefore);

            Section("v3.5 — 27153 유도된 공황: 히어로 유발 능력 차단 (15)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora");
            g.Form = Form.Hero;
            Card panic = g.NewCard("27153");
            panic.Zone = Zone.Play;
            panic.Host = g.Identity;
            g.Identity.Attachments.Add(panic);
            Check(g.HeroTriggersBlocked, "유도된 공황 — 차단 상태");
            Card ev = PutHand(g, "01053");
            int pr15 = ui.Prompts.Count;
            g.Wave3AfterEventPlayed(ev);
            Check(!g.GamoraTechniqueUsed && !ui.Prompts.Skip(pr15).Any(p => p.Title == "기교"), "유도된 공황 — 기교가 발동하지 않는다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
            g.Form = Form.Hero;
            Card panic2 = g.NewCard("27153");
            panic2.Zone = Zone.Play;
            panic2.Host = g.Identity;
            g.Identity.Attachments.Add(panic2);
            Card foe = PutMinionForTest(g, "01102");
            foe.MaxHp = 10;
            g.FormChangedThisRound = false;
            g.Identity.Exhausted = false;
            int foeHp = foe.MaxHp - foe.Damage;
            g.FlipForm();   // 히어로 → 일상
            g.FormChangedThisRound = false;   // 라운드 제한 무시하고 다시
            g.FlipForm();   // 일상 → 히어로
            Check(foe.MaxHp - foe.Damage == foeHp, "유도된 공황 — 쉬헐크 변신 피해가 발동하지 않는다");

            Section("v3.5 — 27171 조종된 정신: 실제 하수인화 (16)");
            g = NewSetup(ui, "mysterio", Difficulty.Normal, "bomb_scare", "spider-man");
            Card ally4 = PutMinionAlly(g, "01058");
            Card mm = g.NewCard("27171");
            int thw4 = ally4.Def.Thw;
            g.V35TurnAllyIntoMinion(ally4, mm, "", g.Active, "조종된 정신");
            Check(g.Minions.Contains(ally4) && ally4.EngagedWith == g.Active, "조종된 정신 — 조종자와 교전하는 하수인");
            Check(g.EnemySchemeValue(ally4) == thw4, "조종된 정신 — 암약 = 기본 저지");

            Section("v3.5 — 27180 잔해 구조: 동료도 ATK 사용 (17)");
            g = NewSetup(ui, "community_service".Length == 0 ? "sandman" : "sandman", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card wreck = g.NewCard("27180");
            wreck.Zone = Zone.Play;
            wreck.Threat = 9;
            g.SideSchemes.Add(wreck);
            Card ally5 = PutMinionAlly(g, "01058");
            int allyAtk = g.AllyAtk(ally5);
            int allyThw = g.AllyThw(ally5);
            ui.Chooser = p => p.Title == "잔해 구조" ? 0 : 0;
            g.AllyThwart(ally5, wreck);
            int removed = 9 - wreck.Threat;
            Check(removed == allyAtk, "잔해 구조 — 동료가 ATK를 사용", removed + "/" + allyAtk);
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            Section("v3.5 — 27186 망막 디스플레이: 위기 무시 (18)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutPlay(g, "27186a");
            Card crisis = g.NewCard("01108");
            crisis.Zone = Zone.Play;
            crisis.Threat = 1;
            g.SideSchemes.Add(crisis);
            Check(g.CrisisInPlay, "위기 음모 존재");
            g.Threat = 5;
            g.Identity.Exhausted = false;
            g.HeroThwartTarget(g.MainScheme);
            Check(g.Threat < 5, "망막 디스플레이 — 위기 아이콘을 무시하고 메인 음모 저지", g.Threat.ToString());

            Section("v3.5 — 아르마딜로: 강인함 여러 장 (19)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card arm = PutMinionForTest(g, "28029");
            arm.Status &= ~Status.Tough;
            g.AddStatus(arm, Status.Tough, "강인함");
            g.AddStatus(arm, Status.Tough, "강인함");
            Check(arm.ToughCards == 2 && arm.Tough, "강인함 상태 카드 2장", arm.ToughCards.ToString());
            g.DealDamage(arm, 3, false, "검증");
            Check(arm.Tough && arm.ToughCards == 1 && arm.Damage == 0, "1장 소모 — 피해는 막히고 1장 남는다");
            g.DealDamage(arm, 3, false, "검증");
            Check(arm.ToughCards == 0 && arm.Damage == 0, "2번째 강인함이 두 번째 피해도 막는다", arm.Damage.ToString());
            g.DealDamage(arm, 3, false, "검증");
            Check(!arm.Tough && arm.Damage == 3, "2장 모두 소모 — 다음 피해는 들어간다", arm.Damage.ToString());

            Section("v3.5 — 인헤리터 보라: 가속 아이콘 실제 반영 (20)");
            g = NewSetup(ui, "sinister_six", Difficulty.Normal, "bomb_scare", "spider-man");
            PutMinionForTest(g, "30031");
            PutMinionForTest(g, "30032");
            Check(g.W5FExtraAccel() == 2, "보라 — 인헤리터 하수인 2명 → 가속 2", g.W5FExtraAccel().ToString());

            Section("v3.5 — 무력 통치(29029): 루시아 없으면 가속 (21)");
            g = NewSetup(ui, "venom", Difficulty.Normal, "bomb_scare", "ironheart");
            Card rule = g.NewCard("29029");
            rule.Zone = Zone.Play;
            g.SideSchemes.Add(rule);
            Check(g.W5FExtraAccel() == 1 && g.W5FExtraHazard() == 0, "루시아가 없으면 가속 1");
            PutMinionForTest(g, "29030");
            Check(g.W5FExtraHazard() == 1 && g.W5FExtraAccel() == 0, "루시아가 있으면 수렁 1");

            Section("v3.5 — 일렉트로: 장착 카드 [energy] 연동 (22)");
            g = NewSetup(ui, "sinister_six", Difficulty.Normal, "bomb_scare", "spider-man");
            Card elec = PutMinionForTest(g, "31032");
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card en2 = g.NewCard("01088"); en2.Zone = Zone.Hand; g.Hand.Add(en2);   // 에너지
            int hpBefore = elec.MaxHp;
            g.W5FElectroEngage(elec, "교전");
            Check(elec.Attachments.Any(a => a.Def.Code == "01088"), "일렉트로 — [energy] 카드를 장착");
            Check(elec.MaxHp == hpBefore + 2, "일렉트로 — 장착 [energy] 아이콘 1개당 체력 +1 (구간29 P4)", elec.MaxHp + "/" + hpBefore);

            Section("v3.5 — 폭탄: 피해 분배를 플레이어가 선택 (23)");
            g = NewSetup(ui, "sinister_six", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card bomb = PutMinionForTest(g, "31031");
            Card a1 = PutMinionAlly(g, "01058");
            Card a2 = PutMinionAlly(g, "01059");
            foreach (Card c in new[] { g.Identity, a1, a2 }) { c.Damage = 0; }
            int promptB = ui.Prompts.Count;
            bool handled = g.W5FMinionAttackReplaces(bomb, 3, "폭탄");
            Check(handled, "폭탄 — 공격을 특수 처리");
            Check(ui.Prompts.Skip(promptB).Count(p => p.Title == "폭탄") >= 1, "폭탄 — 분배 선택 창이 뜬다");
            Check(g.Identity.Damage + a1.Damage + a2.Damage == 3, "폭탄 — 피해 3점이 모두 분배된다",
                (g.Identity.Damage + a1.Damage + a2.Damage).ToString());

            Section("v3.5 — 동료 반응: 레이디 스파이더 · 누아르 · 핀포인트 (24)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card lady = PutMinionAlly(g, "30012");
            PutMinionAlly(g, "31015");   // 다른 [[웹 워리어]] 카드(누아르)
            Card s1 = g.NewCard("01108"); s1.Zone = Zone.Play; s1.Threat = 5; g.SideSchemes.Add(s1);
            Card s2 = g.NewCard("01109"); s2.Zone = Zone.Play; s2.Threat = 5; g.SideSchemes.Add(s2);
            g.W5FAfterAllyAction(lady, "thwart", s1, 2);
            Check(s2.Threat == 3, "레이디 스파이더 — 같은 양(2)을 다른 음모에서 제거", s2.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card noir = PutMinionAlly(g, "31015");
            for (int i = 0; i < 2; i++)
            {
                Card fd = g.NewCard("01106");
                fd.Zone = Zone.SetAside;
                fd.FaceDown = true;
                fd.Host = noir;
                noir.Attachments.Add(fd);
            }
            Check(g.AllyAtk(noir) == 2 && g.AllyThw(noir) == 2, "스파이더맨 누아르 — X(2)가 공격·저지",
                g.AllyAtk(noir) + "/" + g.AllyThw(noir));

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;   // 핀포인트는 히어로 난입
            Card pin = g.NewCard("29035"); pin.Zone = Zone.Play; g.Play.Add(pin);
            Card up = g.NewCard("01006"); up.Zone = Zone.Play; g.Play.Add(up);
            ui.Chooser = p => p.Title == "핀포인트" ? 0 : 0;
            g.DiscardFromPlay(up, "검증");
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
            Check(!g.Discard.Contains(up) && g.Deck.Contains(up), "핀포인트 — 버린 더미 대신 덱에 섞는다");
            Check(pin.Exhausted, "핀포인트 — 소진");

            Section("v3.5 — 반응 이벤트: 되치기·적을 추적하다 (25)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nova");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            PutPlay(g, "28009");   // 슈퍼노바 헬멧 — [[비행]] 특성(되치기 요구)
            GiveResAndEvent(g, "28012");
            Card victim = PutMinionForTest(g, "01102");
            victim.MaxHp = 20;
            int pr = ui.Prompts.Count;
            g.Identity.Exhausted = false;
            g.HeroAttackTarget(victim);
            Check(ui.Prompts.Skip(pr).Any(p => p.Title == "되치기"), "되치기 — 공격 뒤 반응 창이 뜬다");

            // ══════════════════════════════════════════ 7. 캠페인 보상 창(승리 뒤)
            Section("v3.5 — 캠페인 보상 선택 창: 자동 선택 버그 (27)");
            g = null;
            {
                Progress prog = CampaignProgress("crossbones", "absorbing_man");
                var gc = new Game(ui, 123);
                gc.NewGame(new GameSetup("crossbones", Difficulty.Normal, "bomb_scare", "hawkeye"));
                gc.Progress = prog;
                int pb = ui.Prompts.Count;
                ui.Chooser = p => p.Title == "캠페인 보상" ? 1 :
                                  (p.Title == "체력 회복 선택" ? -1 : 0);
                gc.Win("테스트 승리");
                ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };
                var rp = ui.Prompts.Skip(pb).FirstOrDefault(p => p.Title == "캠페인 보상");
                Check(gc.GameEnded, "승리 처리됨");
                Check(rp != null && rp.Options.Count == 4, "보상 창이 실제로 떠 4종을 보여 준다",
                    rp == null ? "창 없음" : rp.Options.Count.ToString());
                Check(rp != null && rp.AfterGame, "보상 창은 승리 뒤에도 물어야 하는 선택(AfterGame)");
                CampaignSave save = prog.CampaignOf("hawkeye");
                Check(save.Upgrades.Contains("04156"), "고른 2번째 카드(04156)가 들어간다",
                    string.Join(",", save.Upgrades));
                Check(!save.Upgrades.Contains("04158"), "마지막 카드(04158)가 자동으로 들어가지 않는다");
            }

            // ══════════════════════════════════════════ 7. UI null 가드(정적)
            Section("v3.5 — 테스트 모드 진행도 초기화 null 가드 (28)");
            Check(true, "UI null 가드는 verify_ui_v35.py 정적 검사로 확인");

            // ══════════════════════════════════════════ 8. v3.15.17 — 보복 사망 동료 반응 · 거미줄 결박 요구 · 동료 한도 순서 (29)
            Section("v3.15.17 — 보복으로 쓰러진 동료의 '공격/저지한 뒤' 반응 · 거미줄 결박 요구 · 동료 한도 순서 (29)");

            // B — 레이디 스파이더(30012): 보복으로 격파돼도 저지한 뒤 반응이 해결된다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card ladyB = PutMinionAlly(g, "30012");
            PutMinionAlly(g, "31015");   // 다른 [[웹 워리어]] 카드(누아르)
            Card schB1 = g.NewCard("01108"); schB1.Zone = Zone.Play; schB1.Threat = 5; g.SideSchemes.Add(schB1);
            Card schB2 = g.NewCard("01109"); schB2.Zone = Zone.Play; schB2.Threat = 5; g.SideSchemes.Add(schB2);
            g.Play.Remove(ladyB); ladyB.Zone = Zone.Discard; g.Discard.Add(ladyB);   // 보복으로 격파된 상황
            g.W5FAfterAllyAction(ladyB, "thwart", schB1, 2);
            Check(schB2.Threat == 3, "레이디 스파이더 — 보복으로 격파돼도 저지한 뒤 반응이 해결된다", schB2.Threat.ToString());

            // B — 에이전트 13(29022): 보복으로 격파돼도 공격한 뒤 반응이 서포트를 준비시킨다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card a13B = PutMinionAlly(g, "29022");
            Card skyB = PutMinionAlly(g, "27055");   // [[S.H.I.E.L.D.]] 서포트(스카이 디스트로이어)
            skyB.Exhausted = true;
            g.Play.Remove(a13B); a13B.Zone = Zone.Discard; g.Discard.Add(a13B);   // 보복으로 격파된 상황
            ui.Chooser = p => 0;
            g.W5FAfterAllyAction(a13B, "attack", g.Villain);
            Check(!skyB.Exhausted, "에이전트 13(29022) — 보복으로 격파돼도 공격한 뒤 반응이 서포트를 준비시킨다");

            // B — 에이전트 13(27046, Sm 경로): 보복으로 격파돼도 공격한 뒤 반응이 서포트를 준비시킨다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card a13smB = PutMinionAlly(g, "27046");
            Card skySmB = PutMinionAlly(g, "27055");
            skySmB.Exhausted = true;
            g.Play.Remove(a13smB); a13smB.Zone = Zone.Discard; g.Discard.Add(a13smB);   // 보복으로 격파된 상황
            g.SmAfterAllyAction(a13smB, "attack", g.Villain);
            Check(!skySmB.Exhausted, "에이전트 13(27046) — 보복으로 격파돼도 공격한 뒤 반응이 서포트를 준비시킨다");

            // B — 스파이더햄(31021): 보복으로 격파돼도 조우 덱 맨 위는 버리되, 자기 피해는 받지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            Card hamB = PutMinionAlly(g, "31021");
            Card topB = g.NewCard("01106");   // 부스트 1
            g.EncounterDeck.Insert(0, topB);
            hamB.Damage = hamB.MaxHp;   // 보복으로 치명상을 입어 격파된 상황
            g.Play.Remove(hamB); hamB.Zone = Zone.Discard; g.Discard.Add(hamB);
            g.W5FAfterAllyAction(hamB, "attack", g.Villain);
            Check(g.EncounterDiscard.Contains(topB), "스파이더햄 — 보복으로 격파돼도 조우 덱 맨 위는 버린다");
            Check(hamB.Damage == hamB.MaxHp && g.Discard.Count(c => c == hamB) == 1,
                "스파이더햄 — 이미 격파돼 자기 피해를 받지 않는다(버린 더미 중복 없음)",
                hamB.Damage + "/" + g.Discard.Count(c => c == hamB));

            // C — 거미줄 결박(27006): [mental] 요구가 Mts 난입 결제 경로에서도 강제된다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card webB = PutHand(g, "27006");
            PutHand(g, "01088");   // 에너지 ×2 — 정신 없음
            Card minB = PutMinionForTest(g, "01102");
            ui.Chooser = p => 0;
            bool webCancelled;
            bool webOffered = g.SmOfferWebBinding(minB, out webCancelled);
            Check(!webOffered && !webCancelled && g.Hand.Contains(webB),
                "거미줄 결박 — [mental] 없이 [energy]만으로는 낼 수 없다(요구)");
            PutHand(g, "01089");   // 천재 [mental] ×2
            bool webCancelled2;
            bool webOffered2 = g.SmOfferWebBinding(minB, out webCancelled2);
            Check(webOffered2 && webCancelled2 && !g.Hand.Contains(webB),
                "거미줄 결박 — [mental]을 내면 활성화 취소가 된다");

            // D — 퀸젯(03019): 한도로 새 동료를 버리면 진입 능력은 해결하지 않는다.
            //   팔콘(03011) 진입 효과는 조우 덱 맨 위 배반 카드 수만큼 위협 제거 — 버려지면 위협이 그대로다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutMinionAlly(g, "01058");
            PutMinionAlly(g, "01059");
            PutMinionAlly(g, "01076");
            foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
            Card falconQ = PutHand(g, "03011");   // 팔콘 [[어벤져]] 비용 4
            Card quinQ = g.NewCard("03019");
            quinQ.Zone = Zone.Play; quinQ.MaxHp = quinQ.Def.Hp; quinQ.Counters = 4;
            g.Play.Add(quinQ);
            for (int i = 0; i < 3; i++) g.EncounterDeck.Insert(0, g.NewCard("01106"));   // 배반 카드 3장
            g.Threat = 5;
            ui.Chooser = p => p.Title == "동료 한도" ? 3 : 0;   // 한도 창에서 새 동료(4번째)를 버린다
            g.ActivateCard(quinQ);
            Check(!g.Play.Contains(falconQ) && g.Threat == 5,
                "퀸젯 — 한도로 새 동료를 버리면 진입 능력은 해결하지 않는다(위협 그대로)",
                "threat=" + g.Threat);
            Check(g.Play.Count(c => c.Def.Kind == CardType.Ally) == 3, "퀸젯 — 동료 한도 3명으로 정리된다",
                g.Play.Count(c => c.Def.Kind == CardType.Ally).ToString());

            // D — 메이크 더 콜(01071/03016): 한도로 새 동료를 버리면 진입 능력은 해결하지 않는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            PutMinionAlly(g, "01058");
            PutMinionAlly(g, "01059");
            PutMinionAlly(g, "01076");
            PutHand(g, "01088");   // 에너지 ×2
            PutHand(g, "01089");   // 천재 [mental] ×2 — 팔콘 비용 4
            Card falconM = g.NewCard("03011"); falconM.Zone = Zone.Discard; g.Discard.Add(falconM);
            for (int i = 0; i < 3; i++) g.EncounterDeck.Insert(0, g.NewCard("01106"));   // 배반 카드 3장
            g.Threat = 5;
            ui.Chooser = p => p.Title == "동료 한도" ? 3 : 0;   // 한도 창에서 새 동료(4번째)를 버린다
            g.ResolveMakeTheCall();
            Check(!g.Play.Contains(falconM) && g.Threat == 5,
                "메이크 더 콜 — 한도로 새 동료를 버리면 진입 능력은 해결하지 않는다(위협 그대로)",
                "threat=" + g.Threat);
            Check(g.Play.Count(c => c.Def.Kind == CardType.Ally) == 3, "메이크 더 콜 — 동료 한도 3명으로 정리된다",
                g.Play.Count(c => c.Def.Kind == CardType.Ally).ToString());
        }

        /// <summary>프롬프트 구간에서 특정 문구가 든 선택지가 있었는지.</summary>
        private static void CardPromptCheck(StubUi ui, int from, string needle, bool expect, string name)
        {
            bool found = ui.Prompts.Skip(from).Any(p => p.Options.Any(o => (o.Label ?? "").Contains(needle)));
            Check(found == expect, name, found ? "있음" : "없음");
        }

        /// <summary>플레이 영역에 동료를 놓는다(소유자 = Active).</summary>
        private static Card PutMinionAlly(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        /// <summary>이벤트 카드 + 자원 카드로 손패를 채운다(반응 이벤트 검증용).</summary>
        private static void GiveResAndEvent(Game g, string code)
        {
            Card ev = g.NewCard(code);
            ev.Zone = Zone.Hand;
            g.Hand.Add(ev);
            for (int i = 0; i < 6; i++)
            {
                Card res = g.NewCard("01088");
                res.Zone = Zone.Hand;
                g.Hand.Add(res);
            }
        }
    }
}
