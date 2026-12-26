using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.9 (Wave 6-1) — 뮤턴트 제네시스 동봉 영웅 2명(콜로서스 · 섀도우캣) 검증.
    ///
    ///  · 데이터 — 카드 62장(인쇄 94장) · 기본 덱 40장씩 · 특성·키워드·아이콘
    ///  · 콜로서스 — 강인함 2장 · 관통은 전부 벗김 · 강철 피부 · 화가 지망생 · 강철의 의지 · 티타늄 근육
    ///               · 유기 강철 · 분노의 화신 · 강철 주먹 · 방탄 수호자 · 아머 업 · 향수병
    ///  · 섀도우캣 — 질량 형태(고체 상태/위상 상태) 셋업·전환(턴 제한 없음) · 방어 피해 0 · 경호·순찰·위기 무시
    ///               · 고체 상태 자원 · 정밀 제어 · 무형의 간섭 · 록히드 · 키티의 방 · 에어워크
    ///               · 위상 타격 · 위상 상태와 혼란 · 영구 위상 상태
    ///  · 동봉·숙적 — 저거너트(부스트) · 날뛰는 저거너트 · 멈출 수 없는 힘 · 강타
    ///               · 화이트 퀸 · 헬파이어 클럽 · 헬파이어 졸병 · 텔레파시 구속
    /// </summary>
    public static partial class Program
    {
        private static Card V39Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card V39Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static Card V39Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        /// <summary>선택 창에서 문구로 고른다 — 없으면 첫 활성, 다 없으면 취소(-1).</summary>
        private static Func<ChoicePrompt, int> V39Pick(params string[] contains)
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

        private static void V39Wave6(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터 · 해금
            Section("v3.9 — 뮤텐트 제네시스 데이터 · 해금 (9)");
            var codes = CardDatabase.All.Keys.Where(k => k.StartsWith("32", StringComparison.Ordinal)).ToList();
            Check(codes.Count == 237, "32001a~32195 카드 237장", codes.Count.ToString());
            Check(CardDatabase.HeroDeck("colossus") != null && CardDatabase.HeroDeck("shadowcat") != null,
                "영웅 덱 등록 — 콜로서스·섀도우캣");
            Check(CardDatabase.DeckCards("colossus-protection").Count == 40, "콜로서스 기본 덱 40장",
                CardDatabase.DeckCards("colossus-protection").Count.ToString());
            Check(CardDatabase.DeckCards("shadowcat-aggression").Count == 40, "섀도우캣 기본 덱 40장",
                CardDatabase.DeckCards("shadowcat-aggression").Count.ToString());
            Check(CardDatabase.Get("32001b").Traits.Contains("Mutant") && CardDatabase.Get("32001a").Traits.Contains("X-Men"),
                "콜로서스 일상=뮤턴트 / 히어로=엑스맨");
            Check(CardDatabase.Get("32026").StalwartKeyword && CardDatabase.Get("32026").ToughOnEntry,
                "저거너트 — 완강·강인함 인쇄");
            Check(CardDatabase.Get("32058").Guard && CardDatabase.Get("32058").PatrolKeyword && CardDatabase.Get("32058").Surge,
                "헬파이어 졸병 — 경호·순찰·쇄도");
            Check(CardDatabase.Get("32027").Amplify == 1 && CardDatabase.Get("32057").Accel == 1,
                "날뛰는 저거너트 증폭 1 · 헬파이어 클럽 가속 1");
            Progress fresh = Progress.CreateNew();
            Check(!fresh.IsHeroUnlocked("colossus") && !fresh.IsHeroUnlocked("shadowcat") &&
                  !fresh.IsCardAvailable("32011") && !fresh.IsCardAvailable("32045"),
                "진행도 0 — Wave 6 동봉 영웅과 그 카드는 잠겨 있다(세이버투스 해금 필요)");

            // ══════════════════════════════════════════ 2. 콜로서스
            Section("v3.9 — 콜로서스 (14)");
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            Check(g.IsColossus, "콜로서스로 게임 시작");
            Check(g.Hand.Any(c => c.Def.Code == "32006"), "셋업: 덱에서 유기 강철을 찾아 손에 넣는다");

            g.Identity.Status &= ~Status.Tough;
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            Check(g.Identity.Tough && g.Identity.ToughCards == 2, "콜로서스 — 강인함 상태 카드 2장",
                g.Identity.ToughCards.ToString());
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            Check(g.Identity.ToughCards == 2, "콜로서스 — 3장째는 받지 않는다", g.Identity.ToughCards.ToString());

            g.StripToughForPlayerAttack(g.Identity, true);
            Check(!g.Identity.Tough && g.Identity.ToughCards == 0, "관통 — 강인함 상태 카드를 전부 벗긴다",
                g.Identity.ToughCards.ToString());

            // 강철 피부 — 히어로 형태로 전환하면 강인함 1장.
            g.Identity.Status &= ~Status.Tough;
            ui.Chooser = V39Pick("강인함 1장을 준다");   // 강철 피부는 선택 반응
            if (g.Form != Form.Hero) g.FlipForm();
            Check(g.Form == Form.Hero && g.Identity.Tough, "강철 피부: 히어로 전환 뒤 강인함 1장");

            // 화가 지망생 — 일상 형태로 전환하면 버린 콜로서스 카드 1장을 덱에 섞는다.
            Card burned = g.NewCard("32008");
            burned.Zone = Zone.Discard;
            g.Discard.Add(burned);
            int deckBefore = g.Deck.Count;
            g.FormChangedThisRound = false;
            ui.Chooser = V39Pick("섞어 넣는다");   // 화가 지망생은 선택 반응
            g.FlipForm();
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            Check(g.Form == Form.AlterEgo && g.Deck.Contains(burned) && g.Deck.Count == deckBefore + 1,
                "화가 지망생: 버린 콜로서스 카드를 덱에 섞어 넣는다");

            // 강철의 의지 — 강인함이 버려지면 카드 1장.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            V39Put(g, "32004");
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            int handBefore = g.Hand.Count;
            ui.Chooser = V39Pick("카드 1장을 뽑는다");   // 강철의 의지는 선택 반응
            g.StripTough(g.Identity);
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            Check(g.Hand.Count == handBefore + 1, "강철의 의지: 강인함이 버려져 카드 1장",
                g.Hand.Count + "/" + handBefore);

            // 티타늄 근육 — 강인함 장수만큼 [physical].
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            if (g.Form != Form.Hero) { g.FormChangedThisRound = false; g.FlipForm(); }
            Card titanium = V39Put(g, "32005");
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 2;
            var opts = g.BuildPaymentOptions(null);
            var titan = opts.FirstOrDefault(o => o.Card == titanium);
            Check(titan != null && titan.Type == "physical" && titan.Value == 2,
                "티타늄 근육: 강인함 2장 → [physical] 2",
                titan == null ? "없음" : titan.Value.ToString());

            // 유기 강철 — 강인함이 버려지면 카운터를 써서 다시 준다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Form = Form.Hero;   // 유기 강철은 히어로 반응
            Card steel = V39Put(g, "32006");
            steel.Counters = 2;
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            ui.Chooser = V39Pick("다시 준다");
            g.StripTough(g.Identity);
            Check(g.Identity.Tough && steel.Counters == 1 && steel.Exhausted,
                "유기 강철: 강철 카운터 1개 → 강인함 1장", "카운터 " + steel.Counters);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 분노의 화신 — 강인함을 버려 공격 +6 · 압살.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            if (g.Form != Form.Hero) { g.FormChangedThisRound = false; g.FlipForm(); }
            g.Identity.Exhausted = false;
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            g.Villain.Status &= ~Status.Tough;
            int villainHp = g.Villain.MaxHp;
            g.Villain.Damage = 0;
            Card rage = V39Hand(g, "32007");
            ui.Chooser = V39Pick("사용한다");
            // 보드 클릭(적 지정)으로 기본 공격 — 경호·대상 선택 창을 건너뛰기 위해 직접 대상 지정.
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage >= 8 && !g.Identity.Tough,
                "분노의 화신: 강인함을 버려 공격 +6(공격력 2 → 8)", "피해 " + g.Villain.Damage);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 강철 주먹 — 피해 5, 강인함을 버리면 기절·혼란.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            if (g.Form != Form.Hero) { g.FormChangedThisRound = false; g.FlipForm(); }
            Card fist = V39Hand(g, "32008");
            Card dummy = V39Minion(g, "32058");
            dummy.MaxHp = 20;
            dummy.Status = Status.None;
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 1;
            ui.Chooser = V39Pick("버린다", dummy.Name);
            new SteelFistHandler().ResolveEvent(CardSystem.Runtime(g), fist, null);
            Check(dummy.Damage == 5 && dummy.Stunned && dummy.Confused,
                "강철 주먹: 피해 5 + 강인함을 버려 기절·혼란",
                "피해 " + dummy.Damage + " 기절 " + dummy.Stunned + " 혼란 " + dummy.Confused);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 아머 업 — 빌런 활성화 전환.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = false;
            V39Hand(g, "32010");
            ui.Chooser = V39Pick("사용한다");
            bool armorUp = g.W6OfferArmorUp();
            Check(armorUp && g.Form == Form.Hero, "아머 업: 빌런 활성화 전 히어로로 전환");

            // 향수병 — 소진하고 게임에서 제거.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            Card home = g.NewCard("32025");
            home.Zone = Zone.Play;
            g.Play.Add(home);
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = false;
            ui.Chooser = V39Pick("게임에서 제거");
            g.W6ResolveObligation(home);
            Check(home.Zone == Zone.Removed && g.Identity.Exhausted, "향수병: 소진 → 게임에서 제거");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ══════════════════════════════════════════ 3. 섀도우캣
            Section("v3.9 — 섀도우캣 (19)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Check(g.IsShadowcat, "섀도우캣으로 게임 시작");
            Card mass = g.W6MassFormCard;
            Check(mass != null && mass.Def.Code == "32031a" && !mass.FaceDown, "셋업: 질랑 형태가 고체 상태 면으로");
            Check(g.W6Solid && !g.W6Phased, "처음에는 고체 상태 질랑 형태");

            g.Form = Form.AlterEgo;
            g.Active.W6PhaseControlUsed = false;
            ui.Chooser = p => 0;
            bool flipped = g.W6PhaseControl();
            Check(flipped && g.W6Phased && g.Active.W6PhaseControlUsed, "위상 제어: 위상 상태로 전환(라운드 1회)");
            Check(!g.FormChangedThisRound, "질량 형태 전환은 일상↔히어로 턴당 1회 제한을 쓰지 않는다");
            g.W6PhaseControl();
            Check(g.W6Phased, "위상 제어 두 번째는 막힌다");

            // 결전 준비 — 질량 형태를 바꾸면 '형태를 바꾼 뒤' 반응이 발동한다.
            Card ready = V39Put(g, "32051");
            g.Form = Form.Hero;
            g.Identity.Exhausted = true;
            ui.Chooser = V39Pick("버리고 준비한다");
            g.W6FlipMassForm("테스트");
            Check(!g.Play.Contains(ready) && !g.Identity.Exhausted,
                "결전 준비: 질량 형태를 바꾼 뒤 버리고 히어로 준비");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 위상 상태 방어 — 피해 0, 그리고 방어 뒤 고체 상태로 전환.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            g.Identity.Exhausted = false;
            var massNow = g.W6MassFormCard;
            var phases = g.Play.Where(c => c.Def != null && Game.IsMassForm(c.Def.Code)).ToList();
            foreach (Card c in phases) c.FaceDown = c.Def.Code != "32031b";
            Check(g.W6Phased, "위상 상태 상태 준비");
            g.Identity.Damage = 0;
            ui.Chooser = V39Pick("방어한다");
            g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
            Check(g.Identity.Damage == 0, "위상 상태: 방어하는 동안 피해 0", "피해 " + g.Identity.Damage);
            Check(g.W6Solid, "방어를 마치면 고체 상태로 전환");
            g.Identity.Exhausted = false;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 경호·순찰·위기 무시.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            foreach (Card c in g.Play.Where(c => c.Def != null && Game.IsMassForm(c.Def.Code)).ToList())
                c.FaceDown = c.Def.Code != "32031b";
            Card guard = V39Minion(g, "32058");
            Check(!g.GuardMinionInPlay && g.W6IgnoresGuard, "위상 상태 — 교전 중 경호를 무시한다");
            Check(g.Minions.Contains(guard) && g.W6GuardMinions().Count == 1, "경호 하수인은 여전히 필드에 있다");
            Check(g.W6IgnoresCrisis, "위상 상태 — 위기 아이콘도 무시한다");

            // 정밀 제어 — 경호를 무시한 뒤 피해 2.
            Card ac = V39Put(g, "32034");
            ui.Chooser = p => 0;
            g.W6OfferAcuteControl(guard);
            Check(guard.Damage == 2 && ac.Exhausted, "정밀 제어: 소진하고 하수인에게 피해 2",
                "피해 " + guard.Damage);

            // 무형의 간섭 — 위기를 무시한 뒤 위협 2 제거.
            Card inf = V39Put(g, "32035");
            // 위기 아이콘이 있는 음모(01108 군중 통제)에서 위협을 제거한다.
            Card crisis = g.NewCard("01108"); crisis.Zone = Zone.Play; crisis.Threat = 4;
            g.SideSchemes.Add(crisis);
            ui.Chooser = p => 0;
            g.W6OfferIntangibleInterference(crisis);
            Check(crisis.Threat == 2 && inf.Exhausted, "무형의 간섭: 소진하고 위협 2 제거", "위협 " + crisis.Threat);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 록히드 — 고체 상태면 피해 2 / 위상 상태면 위협 2.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            Card lockheed = V39Hand(g, "32032");
            g.Play.Add(lockheed);
            lockheed.Zone = Zone.Play;
            lockheed.MaxHp = lockheed.Def.Hp;
            g.Villain.Damage = 0;
            ui.Chooser = V39Pick("피해 2");
            new LockheedHandler().OnEnterPlay(CardSystem.Runtime(g), lockheed);
            Check(g.Villain.Damage == 2, "록히드(고체 상태): 적 하나에게 피해 2", "피해 " + g.Villain.Damage);

            // 키티의 방 — 고체 상태면 피해 2 치료.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.AlterEgo;
            g.Identity.Damage = 3;
            Card room = V39Put(g, "32033");
            new KittyRoomHandler().Activate(CardSystem.Runtime(g), room);
            Check(g.Identity.Damage == 1 && room.Exhausted, "키티의 방(고체 상태): 피해 2 치료", "피해 " + g.Identity.Damage);

            // 에어워크 — 위상 상태면 위협 4.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            foreach (Card c in g.Play.Where(x => x.Def != null && Game.IsMassForm(x.Def.Code)).ToList())
                c.FaceDown = c.Def.Code != "32031b";
            g.Threat = 6;
            Card air = V39Hand(g, "32039");
            ui.Chooser = V39Pick("메인 음모", "음모");
            new AirwalkHandler().ResolveEvent(CardSystem.Runtime(g), air, null);
            Check(g.Threat == 2, "에어워크(위상 상태): 위협 4 제거", "위협 " + g.Threat);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 고체 상태 자원 — 공격·방어 이벤트에만.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            Card solid = g.W6MassFormCard;
            Card attackEvent = new Card(CardDatabase.Get("32037"));
            var solidOpts = g.BuildPaymentOptions(attackEvent);
            Check(solidOpts.Any(o => o.Card == solid && o.Type == "physical"),
                "고체 상태: [[공격]] 이벤트를 위해 [physical] 자원을 낸다");
            Card upgradeCard = new Card(CardDatabase.Get("32051"));
            var solidOpts2 = g.BuildPaymentOptions(upgradeCard);
            Check(!solidOpts2.Any(o => o.Card == solid), "고체 상태: 공격·방어 이벤트가 아니면 자원으로 못 쓴다");

            // 영구 위상 상태 — 공격·방어·질량 형태 변경 불가.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            Card perm = g.NewCard("32055");
            perm.Zone = Zone.Play;
            perm.Host = g.Identity;
            g.Identity.Attachments.Add(perm);
            g.W6ApplyPermanentPhased(perm);
            Check(g.W6PermanentlyPhased && g.W6CannotAttack && g.W6CannotDefend && g.W6Phased,
                "영구 위상 상태: 위상 상태로 고정 · 공격·방어 불가");
            g.Active.W6PhaseControlUsed = false;
            g.Form = Form.AlterEgo;
            Check(!g.W6FlipMassForm("테스트") && g.W6Phased, "영구 위상 상태: 질량 형태를 바꿀 수 없다");

            // 영구 위상 상태 — 공개되면 플레이 영역에 남고 질량 형태가 위상 상태로 고정된다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card permCard = g.NewCard("32055");
            g.W6ResolveObligation(permCard);
            Check(g.Play.Contains(permCard) && g.W6Phased && g.W6PermanentlyPhased,
                "영구 위상 상태(공개): 플레이 영역에 놓이고 질량 형태가 위상 상태로 고정");
            g.Form = Form.AlterEgo;
            g.Identity.Exhausted = false;
            ui.Chooser = p => 0;
            new PermanentlyPhasedActivateHandler().Activate(CardSystem.Runtime(g), permCard);
            Check(!g.Play.Contains(permCard) && permCard.Zone == Zone.Removed && g.Identity.Exhausted,
                "영구 위상 상태: 일상 행동으로 소진해 게임에서 제거");
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 공격 훈련 — 동료 공격 +1 (최대 체력 보정도 함께).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card xally = V39Put(g, "32041");
            xally.MaxHp = xally.Def.Hp;
            int atkBefore = g.AllyAtk(xally);
            Card train = g.NewCard("32043");
            train.Zone = Zone.Play;
            train.Host = xally;
            xally.Attachments.Add(train);
            Check(g.AllyAtk(xally) == atkBefore + 1, "공격 훈련: 동료 공격 +1",
                atkBefore + " → " + g.AllyAtk(xally));
            g.RefreshGrantedTraits();
            Check(xally.MaxHp == xally.Def.Hp + 2, "공격 훈련: 동료 체력 +2", xally.MaxHp.ToString());

            // 게이트키퍼 — 하수인이 순찰을 얻어 메인 음모 저지를 막는다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card gk = V39Minion(g, "32058");
            gk.Status = Status.None;
            Card gkAttach = g.NewCard("32044");
            gkAttach.Zone = Zone.Play;
            gkAttach.Host = gk;
            gk.Attachments.Add(gkAttach);
            // 잔존 근사 11 — +2는 MaxHp 게터 동적 보정이라 재계산 호출 전에도
            // 부착 즉시 반영된다(상시 효과). 옛 기대값(재계산 전에는 인쇄 체력)은
            // 직접 가산 방식 기준이라 폐기.
            Check(gk.MaxHp == gk.Def.Hp + 2, "게이트키퍼: 체력 +2 는 부착 즉시 반영(동적 보정)",
                gk.MaxHp.ToString());
            Wave6Aggression.RefreshGatekeeperHp(g, gk);
            Check(gk.MaxHp == gk.Def.Hp + 2, "게이트키퍼: 재계산 뒤에도 체력 +2(이중 계산 없음)", gk.MaxHp.ToString());
            Check(g.SmPatrolBlocksMain, "게이트키퍼: 하수인이 순찰을 얻어 메인 음모 저지를 막는다");

            // 위상 타격 — 위상 상태면 장착 카드 1장을 버린다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Form = Form.Hero;
            foreach (Card c in g.Play.Where(x => x.Def != null && Game.IsMassForm(x.Def.Code)).ToList())
                c.FaceDown = c.Def.Code != "32031b";
            Card armor = g.NewCard("01152");   // 비브라늄 아머 — 본문에 '히어로 행동'이 있다
            armor.Zone = Zone.Play;
            g.Villain.Attachments.Add(armor);
            armor.Host = g.Villain;
            g.Villain.Damage = 0;
            g.Villain.MaxHp = 40;
            Card strike = V39Hand(g, "32038");
            ui.Chooser = V39Pick("장착 카드 1장을 버린다", "버린다");
            new PhasedStrikeHandler().ResolveEvent(CardSystem.Runtime(g), strike, null);
            Check(g.Villain.Damage == 6 && !g.Villain.Attachments.Contains(armor),
                "위상 타격: 피해 6 + 위상 상태면 장착 카드 1장을 버린다",
                "피해 " + g.Villain.Damage + " 남은 장착 " + g.Villain.Attachments.Count);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 위상 상태와 혼란 — 장착된 적이 공격하려 하면 카드를 버리고 혼란.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card pc = g.NewCard("32036");
            pc.Zone = Zone.Play;
            g.Villain.Attachments.Add(pc);
            pc.Host = g.Villain;
            g.Villain.Status = Status.None;
            bool cancelled = g.W6PhasedAndConfusedCancels(g.Villain);
            Check(cancelled && !g.Villain.Attachments.Contains(pc) && g.Villain.Confused,
                "위상 상태와 혼란: 공격을 취소하고 버린 뒤 혼란");

            // ══════════════════════════════════════════ 4. 동봉·숙적
            Section("v3.9 — 동봉 · 숙적 카드 (12)");
            // 저거너트 ★부스트 — 공격 전 압살·관통.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            Card jugg = g.NewCard("32026");
            g.BoostCards.Add(jugg);
            Check(g.W6BoostGrantsOverkill() && g.W6BoostGrantsPiercing(), "저거너트 ★부스트: 압살·관통");
            g.BoostCards.Clear();

            // 날뛰는 저거너트 — 아군 강인함을 모두 버리고 그 수 × 2 위협.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Identity.Status |= Status.Tough;
            g.Identity.ToughCards = 2;
            Card ramp = g.NewCard("32027");
            ramp.Zone = Zone.Play;
            ramp.Threat = ramp.Def.BaseThreat;
            g.SideSchemes.Add(ramp);
            new RampagingJuggernautHandler().OnSideSchemeEnter(CardSystem.Runtime(g), ramp);
            Check(!g.Identity.Tough && ramp.Threat == ramp.Def.BaseThreat + 4,
                "날뛰는 저거너트: 강인함 2장을 버려 위협 4", "위협 " + ramp.Threat);

            // 멈출 수 없는 힘 — 공격력 가장 높은 적에게 장착, 공격은 압살·관통, 끝나면 버린다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            Card weak = V39Minion(g, "32058");
            weak.Def.Atk = 1;
            Card unst = g.NewCard("32028");
            unst.Zone = Zone.Play;
            new UnstoppableAttachHandler().Attach(CardSystem.Runtime(g), unst);
            Check(g.Villain.Attachments.Contains(unst), "멈출 수 없는 힘: 공격력이 가장 높은 적(빌런)에게 장착");
            Check(g.W6HasUnstoppable(g.Villain) && g.AttackHasPiercing(g.Villain),
                "멈출 수 없는 힘: 장착된 적의 공격은 압살·관통");
            g.W6AfterEnemyAttack(g.Villain);
            Check(!g.Villain.Attachments.Contains(unst), "멈출 수 없는 힘: 공격이 끝나면 버린다");

            // 강타 — 기절, 이미 기절이면 피해 2.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Identity.Status = Status.None;
            g.Identity.Damage = 0;
            new SlammedHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("32029"));
            Check(g.Identity.Stunned, "강타: 기절 상태가 된다");
            new SlammedHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("32029"));
            Check(g.Identity.Damage == 2, "강타: 이미 기절이면 피해 2", "피해 " + g.Identity.Damage);

            // 화이트 퀸 — 교전하는 동안 혼란.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Identity.Status = Status.None;
            Card queen = g.NewCard("32056");
            queen.Zone = Zone.Play;
            queen.MaxHp = queen.Def.Hp;
            queen.EngagedWith = g.Active;
            g.Minions.Add(queen);
            new WhiteQueenEnterHandler().OnMinionEnter(CardSystem.Runtime(g), queen);
            Check(g.Identity.Confused, "화이트 퀸: 교전하는 동안 혼란 상태");

            // 헬파이어 클럽 — 격파되면 헬파이어 졸병을 찾아 교전.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card pawn = g.NewCard("32058");
            pawn.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(pawn);
            Card club = g.NewCard("32057");
            club.Zone = Zone.Play;
            g.SideSchemes.Add(club);
            new HellfireClubDefeatHandler().OnSideSchemeDefeated(CardSystem.Runtime(g), club);
            Check(g.Minions.Contains(pawn) && pawn.EngagedWith == g.Active,
                "헬파이어 클럽: 헬파이어 졸병이 격파한 플레이어와 교전");

            // 헬파이어 졸병 ★부스트 — 교전 상태로 등장.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            Card pawnBoost = g.NewCard("32058");
            pawnBoost.Zone = Zone.EncounterDeck;
            new HellfirePawnBoostHandler().ResolveBoost(CardSystem.Runtime(g), pawnBoost, false);
            Check(g.Minions.Contains(pawnBoost) && pawnBoost.EngagedWith == g.Active,
                "헬파이어 졸병 ★부스트: 당신과 교전하도록 등장");

            // 텔레파시 구속 — 아이덴티티에 장착되어 기절, [mental][mental]로 버린다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "shadowcat");
            g.Identity.Status = Status.None;
            Card restraint = g.NewCard("32059");
            restraint.Zone = Zone.Play;
            new TelepathicRestraintAttachHandler().Attach(CardSystem.Runtime(g), restraint);
            Check(g.Identity.Attachments.Contains(restraint) && g.Identity.Stunned,
                "텔레파시 구속: 아이덴티티에 장착되고 기절");
            g.Hand.Clear();
            V39Hand(g, "01089");   // 천재(정신 2)
            V39Hand(g, "01089");
            ui.Chooser = p => 0;
            new TelepathicRestraintActivateHandler().Activate(CardSystem.Runtime(g), restraint);
            Check(!g.Identity.Attachments.Contains(restraint) && restraint.Zone == Zone.EncounterDiscard,
                "텔레파시 구속: [mental] 2개를 내고 버린다", restraint.Zone.ToString());
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 나이트크롤러 — [energy]를 내고 손으로 돌려 피해를 모두 방지.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Form = Form.Hero;
            Card nc = V39Put(g, "32011");
            nc.MaxHp = nc.Def.Hp;
            g.Hand.Clear();
            V39Hand(g, "01088");   // 에너지(에너지 2)
            g.Identity.Damage = 0;
            ui.Chooser = V39Pick("나이트크롤러");
            int taken = g.OfferAttackInterrupts(5, g.Villain);
            Check(taken == 0 && g.Hand.Any(c => c.Def.Code == "32011"),
                "나이트크롤러: 피해를 모두 방지하고 손으로 돌아간다", "남은 피해 " + taken);

            // 그림자와 강철 — 피해 전부 방지 + 적에게 피해 4.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus");
            g.Form = Form.Hero;
            g.Hand.Clear();
            V39Hand(g, "32021");
            V39Hand(g, "01088");
            V39Hand(g, "01088");
            g.Villain.Damage = 0;
            g.Villain.MaxHp = 40;
            Card shadowcatAlly = V39Put(g, "32002");   // 팀업 — 두 캐릭터가 모두 플레이에 있어야 한다
            shadowcatAlly.MaxHp = shadowcatAlly.Def.Hp;
            ui.Chooser = V39Pick("그림자와 강철");
            int taken2 = g.OfferAttackInterrupts(5, g.Villain);
            Check(taken2 == 0 && g.Villain.Damage == 4,
                "그림자와 강철: 피해 전부 방지 + 적에게 피해 4",
                "남은 피해 " + taken2 + " / 적 피해 " + g.Villain.Damage);
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 팀업 — 콜로서스·섀도우캣이 아니면 플레이할 수 없다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card teamUp = V39Hand(g, "32021");
            Check(g.PlayBlockReason(teamUp) != null, "그림자와 강철: 콜로서스·섀도우캣이 아니면 플레이 불가");
        }
    }
}
