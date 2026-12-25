using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간51 묶음1(E1~E6)·묶음2(E7~E11·P1~P5) (2026-12-25).</summary>
    public static partial class Program
    {
        private static Card S51PutPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card S51Minion(Game g, string code, int hp = 0)
        {
            Card m = g.NewCard(code);
            g.PutMinion(m, false);
            if (hp > 0) m.MaxHp = hp;
            return m;
        }

        private static void CoreAuditSection51Keep20261225(StubUi ui)
        {
            Section("전수조사 구간51 묶음1 E1~E6 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E1 — 동료 방어는 기본 능력 사용이 아니다: 티찰라·도라 반응 제시 없음.
            //      기본 공격 뒤에는 그대로 제시된다(대조).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card tchalla = S51PutPlay(g, "51002");
                Card aneka = S51PutPlay(g, "51022");
                S51PutPlay(g, "51023");   // 아요 — 도라 특별 후보
                S51PutPlay(g, "51010");   // 키모요 구슬 — 티찰라 특별 후보
                g.Threat = 5;
                var titles = new List<string>();
                ui.Chooser = p =>
                {
                    titles.Add(p.Title);
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    int di = p.Options.FindIndex(o => ReferenceEquals(o.Tag, aneka));
                    if (di >= 0) return di;
                    return p.Cancelable ? -1 : 0;
                };
                g.AttackPlayer(2, false, false, "테스트 공격", true, g.Villain);
                Check(aneka.Damage == 2 && g.Identity.Damage == 0,
                    "E1 아네카가 방어해 피해 2를 받음",
                    "aneka=" + aneka.Damage + " hero=" + g.Identity.Damage);
                Check(!titles.Any(t => t != null && (t.Contains("티찰라") || t.Contains("아네카"))),
                    "E1 동료 방어 뒤 티찰라·도라 반응 제시 없음",
                    string.Join(" / ", titles));
                Check(g.Threat == 5, "E1 방어 뒤 특별(위협 제거) 해결 없음",
                    g.Threat.ToString());

                // 대조: 티찰라 기본 공격 뒤에는 반응이 제시된다.
                titles.Clear();
                ui.Chooser = p => { titles.Add(p.Title); return p.Cancelable ? -1 : 0; };
                g.AllyAttack(tchalla, g.Villain);
                Check(titles.Any(t => t != null && t.Contains("티찰라")),
                    "E1 대조 — 동료 기본 공격 뒤 티찰라 반응 제시",
                    string.Join(" / ", titles));
            }

            // E2 — 발톱 강타(51003) (attack): 보복 발동.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card whiplash = S51Minion(g, "01172", 20);   // 보복 1
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, whiplash));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.W95ResolveEvent(g.NewCard("51003"));
                Check(whiplash.Damage == 4, "E2 발톱 강타 피해 4", whiplash.Damage.ToString());
                Check(g.Identity.Damage == 1, "E2 발톱 강타에 보복 1 발동", g.Identity.Damage.ToString());
            }

            // E3 — 실크 날아차기(52003) (attack): 경호 적용 + 보복 발동.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g.Form = Form.Hero;
                Card guard = S51Minion(g, "01101", 20);   // 하이드라 용병 — 경호
                var offered = new List<Card>();
                ui.Chooser = p =>
                {
                    offered.AddRange(p.Options.Select(o => o.Tag as Card).Where(c => c != null));
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, guard));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.W96SwingingSilkKick();
                Check(!offered.Contains(g.Villain) && offered.Contains(guard),
                    "E3 경호 중 빌런은 날아차기 후보에서 제외");
                Check(guard.Damage == 7, "E3 날아차기 피해 7", guard.Damage.ToString());

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g2.Form = Form.Hero;
                Card whiplash = S51Minion(g2, "01172", 20);   // 보복 1
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, whiplash));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g2.W96SwingingSilkKick();
                Check(whiplash.Damage == 7 && g2.Identity.Damage == 1,
                    "E3 날아차기에 보복 1 발동",
                    "whiplash=" + whiplash.Damage + " hero=" + g2.Identity.Damage);
            }

            // E4 — 클로(51032) 공격 시 부스트 1장(비악당). 암약 때는 없음. 본문 무효면 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card klaw = S51Minion(g, "51032");
                g.EncounterDeck[0] = g.NewCard("01101");   // 부스트 아이콘 1, ★ 없음
                int boosts = ui.BoostDetails.Count;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.MinionAttack(klaw);
                Check(ui.BoostDetails.Count == boosts + 1, "E4 클로 공격 부스트 카드 1장 공개",
                    (ui.BoostDetails.Count - boosts).ToString());
                Check(g.Identity.Damage == 1, "E4 클로 공격력 0 + 부스트 1 = 피해 1",
                    g.Identity.Damage.ToString());

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.AlterEgo;
                Card klaw2 = S51Minion(g2, "51032");
                int threat = g2.Threat;
                boosts = ui.BoostDetails.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g2.MinionAttack(klaw2);   // 일상 형태 — 암약
                Check(g2.Threat == threat + 2 && ui.BoostDetails.Count == boosts,
                    "E4 클로 암약은 암약력 2, 부스트 없음",
                    "threat " + threat + "→" + g2.Threat);

                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g3.Form = Form.Hero;
                Card klaw3 = S51Minion(g3, "51032");
                g3.VivianBlankedCards.Add(klaw3);
                g3.EncounterDeck[0] = g3.NewCard("01101");
                boosts = ui.BoostDetails.Count;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g3.MinionAttack(klaw3);
                Check(g3.Identity.Damage == 0 && ui.BoostDetails.Count == boosts,
                    "E4 클로 본문 무효면 부스트 없음",
                    "hero=" + g3.Identity.Damage);
            }

            // E5 — 목숨을 건 승부(51041): 비악당 하수인 공격·암약 활성화에도 부스트 1장.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card merc = S51Minion(g, "01101");   // 공격 1, 비악당
                Card keeps = g.NewCard("51041");
                keeps.Zone = Zone.Play; keeps.Threat = 3; g.SideSchemes.Add(keeps);
                g.EncounterDeck[0] = g.NewCard("01101");   // 부스트 1
                int boosts = ui.BoostDetails.Count;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.MinionAttack(merc);
                Check(ui.BoostDetails.Count == boosts + 1 && g.Identity.Damage == 2,
                    "E5 비악당 하수인 공격 활성화 부스트 1장 (1+1=2 피해)",
                    "boosts=" + (ui.BoostDetails.Count - boosts) + " hero=" + g.Identity.Damage);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.AlterEgo;
                Card merc2 = S51Minion(g2, "01101");   // 암약 0
                Card keeps2 = g2.NewCard("51041");
                keeps2.Zone = Zone.Play; keeps2.Threat = 3; g2.SideSchemes.Add(keeps2);
                g2.EncounterDeck[0] = g2.NewCard("01101");   // 부스트 1
                int threat = g2.Threat;
                boosts = ui.BoostDetails.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g2.MinionAttack(merc2);   // 암약 활성화
                Check(ui.BoostDetails.Count == boosts + 1 && g2.Threat == threat + 1,
                    "E5 비악당 하수인 암약 활성화 부스트 1장 (0+1 위협)",
                    "boosts=" + (ui.BoostDetails.Count - boosts) +
                    " threat " + threat + "→" + g2.Threat);

                // 본문 무효면 추가 부스트 없음.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g3.Form = Form.Hero;
                Card merc3 = S51Minion(g3, "01101");
                Card keeps3 = g3.NewCard("51041");
                keeps3.Zone = Zone.Play; keeps3.Threat = 3; g3.SideSchemes.Add(keeps3);
                g3.VivianBlankedCards.Add(keeps3);
                g3.EncounterDeck[0] = g3.NewCard("01101");
                boosts = ui.BoostDetails.Count;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g3.MinionAttack(merc3);
                Check(ui.BoostDetails.Count == boosts && g3.Identity.Damage == 1,
                    "E5 목숨을 건 승부 본문 무효면 부스트 없음",
                    "hero=" + g3.Identity.Damage);
            }

            // E6 — 표적 관측수(51038): 1P 본인 교전에도 제시, 수락 시 카운터 -1·활성화 불가.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card spotter = S51PutPlay(g, "51038");
                spotter.Counters = 2;
                ui.Chooser = p => p.Title != null && p.Title.Contains("표적 관측수")
                    ? 0 : (p.Cancelable ? -1 : 0);
                Card minion = g.NewCard("01182");
                g.PutMinion(minion, false);
                Check(spotter.Counters == 1, "E6 1P 표적 관측수 제시·수락 시 카운터 2→1",
                    spotter.Counters.ToString());
                Check(g.W95CannotActivate(minion) && minion.EngagedWith == g.Active,
                    "E6 하수인 단계 끝까지 활성화 불가·본인과 교전");
                g.MinionAttack(minion);
                Check(g.Identity.Damage == 0, "E6 활성화 차단으로 공격 없음",
                    g.Identity.Damage.ToString());

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.Hero;
                Card spotter2 = S51PutPlay(g2, "51038");
                spotter2.Counters = 2;
                ui.Chooser = p => p.Cancelable ? -1 : 0;   // 거절
                Card minion2 = g2.NewCard("01182");
                g2.PutMinion(minion2, false);
                Check(spotter2.Counters == 2 && !g2.W95CannotActivate(minion2),
                    "E6 거절하면 카운터·활성화 그대로");
            }

            CoreAuditSection51Bundle2(ui);
        }

        private static Card S51PutPlayFor(Game g, PlayerState owner, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = owner;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            owner.Play.Add(c);
            return c;
        }

        private static Game S51Duo(StubUi ui, string hero1, string hero2)
        {
            var g = new Game(ui, 51);
            g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", hero1)
                { PlayerCount = 2, HeroKey2 = hero2 });
            foreach (PlayerState p in g.Players)
            {
                p.Form = Form.Hero;
                p.Identity.Exhausted = false;
                p.Hand.Clear();
            }
            g.ActiveIndex = 0;
            g.RecalcIdentity();
            return g;
        }

        private static Card S51SideScheme(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play;
            s.Owner = g.Active;
            s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        private static void CoreAuditSection51Bundle2(StubUi ui)
        {
            Section("전수조사 구간51 묶음2 E7~E11·P1~P5 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E7 — 구원 동료는 [[구원받음]]만, 정신 지배 동료는 [[지배됨]]만 유지한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card minion = S51Minion(g, "01101");
                Card redemption = g.NewCard("51036");
                redemption.Zone = Zone.SetAside;
                redemption.Owner = g.Active;
                g.SetAside.Add(redemption);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W95AttachRedemption(redemption, minion, g.Active);
                g.RefreshGrantedTraits();
                Check(g.HasTrait(minion, "Redeemed") && !g.HasTrait(minion, "Controlled"),
                    "E7 구원 동료 특성 = 구원받음(지배됨 아님)",
                    string.Join(",", minion.GrantedTraits));

                Card minion2 = S51Minion(g, "01182");
                Card controlled = g.W63ConvertMinionToAlly(minion2);
                g.RefreshGrantedTraits();
                Check(controlled != null && g.HasTrait(controlled, "Controlled") &&
                      !g.HasTrait(controlled, "Redeemed"),
                    "E7 대조 — 정신 지배 동료 특성 = 지배됨",
                    controlled == null ? "null" : string.Join(",", controlled.GrantedTraits));
            }

            // E8 — 키모요 구슬 특별(thwart): 순찰 중 메인 음모는 후보에 없고 부가 음모만 고른다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                g.Threat = 5;
                S51Minion(g, "16136");   // 하인 로봇 — 순찰
                Card kimoyo = S51PutPlay(g, "51010");
                var offered = new List<Card>();
                ui.Chooser = p =>
                {
                    offered.AddRange(p.Options.Select(o => o.Tag as Card).Where(c => c != null));
                    return -1;
                };
                g.W95ResolveNewSpecial(kimoyo);
                Check(!offered.Contains(g.MainScheme) && g.Threat == 5,
                    "E8 순찰 중 키모요 후보에 메인 음모 없음·위협 그대로",
                    "threat=" + g.Threat);

                Card side = S51SideScheme(g, "51041", 3);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    return i >= 0 ? i : -1;
                };
                g.W95ResolveNewSpecial(kimoyo);
                Check(side.Threat == 2 && g.Threat == 5,
                    "E8 순찰 중 키모요는 부가 음모 위협만 제거",
                    "side=" + side.Threat + " main=" + g.Threat);
            }

            // E9 — 벽 타기(thwart): 순찰 중 메인 음모 자동 선택 없이, 부가 음모에서만 제거한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g.Form = Form.Hero;
                g.Threat = 5;
                S51Minion(g, "16136");   // 순찰
                var offered = new List<Card>();
                ui.Chooser = p =>
                {
                    offered.AddRange(p.Options.Select(o => o.Tag as Card).Where(c => c != null));
                    return -1;
                };
                g.W96Wallcrawl();
                Check(!offered.Contains(g.MainScheme) && g.Threat == 5,
                    "E9 순찰 중 벽 타기 메인 음모 후보 없음·위협 그대로",
                    "threat=" + g.Threat);

                Card side = S51SideScheme(g, "51041", 5);
                g.W96TuckUnderIdentity(g.Active, g.NewCard("51042"), "테스트", false);   // 같은 세트(extreme_risk)
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    if (i >= 0) return i;
                    return p.Options.Count > 0 ? 0 : -1;   // 끼워 넣은 카드 버리기 수락
                };
                g.W96Wallcrawl();
                Check(side.Threat == 0 && g.Threat == 5,
                    "E9 순찰 중 벽 타기 부가 음모 2+3 제거, 메인 그대로",
                    "side=" + side.Threat + " main=" + g.Threat);
            }

            // E10 — 비단처럼 매끄럽게: 조우 덱이 비면 재섞지 않고 멈춘다(가속 토큰 없음).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g.Form = Form.Hero;
                Card side = S51SideScheme(g, "51041", 3);   // extreme_risk
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01182"));
                g.EncounterDeck.Add(g.NewCard("01182"));
                g.EncounterDiscard.Clear();
                g.EncounterDiscard.Add(g.NewCard("51042"));   // 같은 세트지만 버린 더미
                int accel = g.MainAccel;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side));
                    return i >= 0 ? i : 0;
                };
                g.W96SmoothAsSilk();
                Check(g.W96TuckedCount(g.Active) == 0 && g.EncounterDeck.Count == 0 &&
                      g.EncounterDiscard.Count == 3 && g.MainAccel == accel,
                    "E10 덱 소진 시 재섞기·가속 없이 중단",
                    "deck=" + g.EncounterDeck.Count + " discard=" + g.EncounterDiscard.Count +
                    " accel " + accel + "→" + g.MainAccel);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g2.Form = Form.Hero;
                Card side2 = S51SideScheme(g2, "51041", 3);
                g2.EncounterDeck.Clear();
                g2.EncounterDeck.Add(g2.NewCard("01182"));
                g2.EncounterDeck.Add(g2.NewCard("51042"));
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, side2));
                    return i >= 0 ? i : 0;
                };
                g2.W96SmoothAsSilk();
                Check(g2.W96TuckedCount(g2.Active) == 1,
                    "E10 대조 — 덱 안에서 같은 세트를 찾으면 끼워 넣음");
            }

            // E11 — 일상 행동 엔진 경로(PC·모바일 버튼은 빌드로 확인): 발명가·신디 문 발동과 라운드 기록.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.AlterEgo;
                g.RecalcIdentity();
                Card kimoyo = g.NewCard("51010");
                kimoyo.Zone = Zone.Deck;
                g.Deck.Insert(0, kimoyo);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, kimoyo));
                    return i >= 0 ? i : -1;
                };
                g.AlterEgoSpecial();
                Check(g.Play.Contains(kimoyo) && g.Identity.Exhausted && g.W95InventorRound == g.Round,
                    "E11 슈리 발명가 발동·소진·라운드 기록");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g2.Form = Form.AlterEgo;
                g2.RecalcIdentity();
                g2.W96TuckUnderIdentity(g2.Active, g2.NewCard("51042"), "테스트", false);
                int hand = g2.Hand.Count;
                ui.Chooser = p => 0;
                g2.AlterEgoSpecial();
                Check(g2.Hand.Count == hand + 2 && g2.W96CindyActionRound[g2.Active] == g2.Round,
                    "E11 신디 문 행동 발동·2장 드로우·라운드 기록",
                    "hand " + hand + "→" + g2.Hand.Count);
                g2.W96TuckUnderIdentity(g2.Active, g2.NewCard("51042"), "테스트", false);
                hand = g2.Hand.Count;
                g2.AlterEgoSpecial();
                Check(g2.Hand.Count == hand, "E11 신디 문 라운드당 1회");
                g2.VivianBlankedCards.Add(g2.Identity);
                g2.W96CindyActionRound.Clear();
                g2.AlterEgoSpecial();
                Check(g2.Hand.Count == hand, "E11 신디 문 본문 무효면 발동 없음");
            }

            // P1 — 팬서의 심장 팀업: 23012 동료·일상 형태 아이덴티티도 이름 일치로 센다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card heart = g.NewCard("51025");
                Check(g.W95PlayBlock(heart) != null, "P1 슈리 혼자면 팀업 미달");
                S51PutPlay(g, "23012");   // 블랙 팬서/티찰라 동료
                Check(g.W95PlayBlock(heart) == null, "P1 23012 동료로 팀업 충족");

                Game g2 = S51Duo(ui, "black-panther-shuri", "black-panther");
                g2.Players[1].Form = Form.AlterEgo;   // 티찰라 일상 형태
                Check(g2.W95PlayBlock(g2.NewCard("51025")) == null,
                    "P1 티찰라 일상 형태 아이덴티티도 팀업 충족");

                Game g3 = S51Duo(ui, "black-panther", "black-panther-shuri");
                g3.Players[1].Form = Form.AlterEgo;   // 슈리 일상 형태
                Check(g3.W95PlayBlock(g3.NewCard("51025")) == null,
                    "P1 슈리 일상 형태 아이덴티티도 팀업 충족");

                Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g4.Form = Form.Hero;
                S51PutPlay(g4, "01041");   // 슈리 동료만 — 티찰라 쪽이 없다
                Check(g4.W95PlayBlock(g4.NewCard("51025")) != null,
                    "P1 슈리 동료만으로는 팀업 미달");
            }

            // P2 — 이벤트 본문 특별 해결은 필수, 반응은 선택, up to 4는 중간 종료 가능.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                g.Threat = 5;
                S51PutPlay(g, "51010");
                var messages = new List<string>();
                ui.Chooser = p =>
                {
                    messages.Add(p.Message ?? "");
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    if (i >= 0) return i;
                    int s = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                    return s >= 0 ? s : -1;   // 묻는 창은 전부 거절 시도
                };
                g.W95ResolveEvent(g.NewCard("51003"));
                Check(g.Villain.Damage == 4 && g.Threat == 4 &&
                      !messages.Any(m => m.Contains("해결할까요")),
                    "P2 발톱 강타 특별은 묻지 않고 필수 해결",
                    "villain=" + g.Villain.Damage + " threat=" + g.Threat);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.Hero;
                g2.Threat = 5;
                S51PutPlay(g2, "51010");
                S51PutPlay(g2, "51011");
                S51PutPlay(g2, "51012");
                bool sequenceCancelable = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "와칸다 포에버!") { sequenceCancelable = sequenceCancelable || p.Cancelable; return -1; }
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g2.Villain));
                    if (i >= 0) return i;
                    int s = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g2.MainScheme));
                    return s >= 0 ? s : -1;
                };
                g2.W95ResolveEvent(g2.NewCard("51005"));
                Check(!sequenceCancelable && g2.Threat == 4 && g2.Villain.Damage == 3,
                    "P2 와칸다 포에버! 각 업그레이드 전부 해결(중단 불가)",
                    "threat=" + g2.Threat + " villain=" + g2.Villain.Damage);

                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g3.Form = Form.Hero;
                g3.Threat = 5;
                S51PutPlay(g3, "51010");
                ui.Chooser = p => -1;   // 반응 거절
                g3.W95OfferResolveOneSpecial(g3.Active, "블랙 팬서", "51001a");
                Check(g3.Threat == 5, "P2 대조 — 반응 특별은 거절 가능");

                Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g4.Form = Form.Hero;
                g4.Threat = 5;
                Card kimoyo4 = S51PutPlay(g4, "51010");
                S51PutPlay(g4, "51011");
                int sequencePicks = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "팬서의 심장")
                    {
                        sequencePicks++;
                        if (sequencePicks > 1) return -1;   // 여기서 멈춘다
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, kimoyo4));
                        return i >= 0 ? i : 0;
                    }
                    int s = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g4.MainScheme));
                    return s >= 0 ? s : -1;
                };
                g4.W95ResolveSpecialSequence(g4.Active, 4, "팬서의 심장");
                Check(g4.Threat == 4 && g4.Villain.Damage == 0,
                    "P2 대조 — up to 4는 중간 종료 가능",
                    "threat=" + g4.Threat + " villain=" + g4.Villain.Damage);
            }

            // P3 — 도라 특별 후보는 다른 플레이어 동료 포함(반응·도라 밀라제 서포트 모두).
            {
                Game g = S51Duo(ui, "black-panther-shuri", "captain-marvel");
                Card aneka = S51PutPlayFor(g, g.Players[0], "51022");
                Card ayo = S51PutPlayFor(g, g.Players[1], "51023");
                ui.Chooser = p =>
                {
                    int a = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ayo));
                    if (a >= 0) return a;
                    int v = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return v >= 0 ? v : 0;   // 반응 수락
                };
                g.W95OfferDoraSpecial(g.Players[0], aneka);
                Check(g.Villain.Damage == 1,
                    "P3 다른 플레이어 도라 동료 특별 해결",
                    "villain=" + g.Villain.Damage);

                Game g2 = S51Duo(ui, "black-panther-shuri", "captain-marvel");
                Card support = S51PutPlayFor(g2, g2.Players[0], "51030");
                Card ayo2 = S51PutPlayFor(g2, g2.Players[1], "51023");
                ayo2.Damage = 1;
                ui.Chooser = p =>
                {
                    int a = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ayo2));
                    if (a >= 0) return a;
                    int v = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g2.Villain));
                    return v >= 0 ? v : 0;
                };
                g2.W95Activate(support);
                Check(g2.Villain.Damage == 1 && ayo2.Damage == 0 && support.Exhausted,
                    "P3 도라 밀라제 서포트도 다른 플레이어 동료 해결·치료",
                    "villain=" + g2.Villain.Damage + " ayo=" + ayo2.Damage);
            }

            // P4 — 보기(look)는 있는 만큼만(재섞기·가속 없음), 위/아래 순서 모두 플레이어가 정한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 51);
                g.Form = Form.AlterEgo;
                g.EncounterDeck.Clear();
                Card only = g.NewCard("01182");
                g.EncounterDeck.Add(only);
                g.EncounterDiscard.Clear();
                g.EncounterDiscard.Add(g.NewCard("51042"));
                g.EncounterDiscard.Add(g.NewCard("51042"));
                int accel = g.MainAccel;
                ui.Chooser = p => 0;
                g.W96PlayerSideSchemeReward(g.NewCard("52005"), g.Active);
                Check(g.W96TuckedCount(g.Active) == 1 && g.EncounterDeck.Count == 0 &&
                      g.EncounterDiscard.Count == 2 && g.MainAccel == accel,
                    "P4 특종을 잡아라 덱 1장이면 1장만 보고 재섞지 않음");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.Hero;
                Card a = g2.NewCard("01182");
                Card b = g2.NewCard("51042");
                Card c = g2.NewCard("16136");
                Card d = g2.NewCard("01182");
                g2.EncounterDeck.Clear();
                g2.EncounterDeck.AddRange(new[] { a, b, c, d });
                g2.EncounterDiscard.Clear();
                int bottomPicks = 0;
                // 맨 위 첫 선택에서만 b를 고르고, 다음 맨 위 창에서는 취소한다.
                bool topChosen = false;
                ui.Chooser = p =>
                {
                    if ((p.Message ?? "").Contains("승리 영역")) return -1;
                    if ((p.Title ?? "").Contains("맨 아래 순서"))
                    {
                        bottomPicks++;
                        Card want = bottomPicks == 1 ? c : d;
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, want));
                        return i >= 0 ? i : 0;
                    }
                    if (!topChosen)
                    {
                        topChosen = true;
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, b));
                        return i >= 0 ? i : -1;
                    }
                    return -1;
                };
                g2.W95PlayerSideSchemeReward(g2.NewCard("51016"), g2.Active);
                Check(g2.EncounterDeck.Count == 4 &&
                      ReferenceEquals(g2.EncounterDeck[0], b) &&
                      ReferenceEquals(g2.EncounterDeck[1], a) &&
                      ReferenceEquals(g2.EncounterDeck[2], d) &&
                      ReferenceEquals(g2.EncounterDeck[3], c),
                    "P4 위장 잠입 위/아래 순서 모두 지정대로",
                    string.Join(",", g2.EncounterDeck.Select(x => x.Def.Code)));
            }

            // P5 — 동료 방어도 방어한 플레이어의 의무 카운터가 줄고, 슈리 반응은 제시되지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                g.Threat = 5;
                Card obligation = S51PutPlay(g, "51031");
                obligation.Counters = 4;
                Card aneka = S51PutPlay(g, "51022");
                S51PutPlay(g, "51010");
                var titles = new List<string>();
                ui.Chooser = p =>
                {
                    titles.Add(p.Title ?? "");
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    int a = p.Options.FindIndex(o => ReferenceEquals(o.Tag, aneka));
                    return a >= 0 ? a : (p.Cancelable ? -1 : 0);
                };
                g.AttackPlayer(2, false, false, "테스트 공격", true, g.Villain);
                Check(obligation.Counters == 3 && g.Threat == 5 &&
                      !titles.Any(t => t.Contains("블랙 팬서")),
                    "P5 동료 방어 뒤 의심 카운터 4→3, 슈리 반응 없음",
                    "counters=" + obligation.Counters + " threat=" + g.Threat);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.Hero;
                Card obligation2 = S51PutPlay(g2, "51031");
                obligation2.Counters = 4;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g2.AttackPlayer(2, false, false, "테스트 공격", true, g2.Villain);
                Check(obligation2.Counters == 4, "P5 대조 — 방어하지 않으면 카운터 그대로");
            }

            // ── 묶음3 근사 A1~A7 · 번역 T5 ──
            Section("전수조사 구간51 묶음3 A1~A7·T5 (2026-12-25)");

            // A1 — 본문 무효 업그레이드·도라 동료는 특별 후보/해결에서 제외.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero; g.Threat = 5;
                Card beads = S51PutPlay(g, "51010");
                g.VivianBlankedCards.Add(beads);
                int prompts = 0;
                ui.Chooser = p => { prompts++; return 0; };
                g.W95OfferResolveOneSpecial(g.Active, "발톱 강타", "51003", mandatory: true);
                g.W95ResolveNewSpecial(beads);
                Check(g.Threat == 5 && prompts == 0,
                    "A1 본문 무효 키모요 구슬 특별 해결 없음", "threat=" + g.Threat + " prompts=" + prompts);

                Card ayo = S51PutPlay(g, "51023");
                Card aneka = S51PutPlay(g, "51022");
                g.VivianBlankedCards.Add(aneka);
                g.W95OfferDoraSpecial(g.Active, ayo);
                g.W95ResolveDoraSpecial(g.Active, aneka);
                Check(g.Threat == 5 && prompts == 0,
                    "A1 본문 무효 도라 동료 특별 후보·해결 없음", "threat=" + g.Threat);

                Card dora = S51PutPlay(g, "51030");
                g.VivianBlankedCards.Add(ayo);
                g.W95Activate(dora);
                Check(!dora.Exhausted && g.Threat == 5,
                    "A1 51030 무효 도라 동료만 있으면 활성화 불가·소진 없음");
            }

            // A2 — 격파가 아닌 버리기로 하수인이 떠나도 더 래프트 반응 제시(공용 경로 2곳).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero; g.Threat = 5;
                Card raft = S51PutPlay(g, "51018");
                Card minion = S51Minion(g, "01182");   // SCH 1
                ui.Chooser = p => 0;   // 래프트 수락 + 음모 선택
                g.W71DiscardMinionFromPlay(minion);
                Check(raft.Attachments.Contains(minion) && g.Threat == 4,
                    "A2 공용 버리기 경로에서 래프트 끼워 넣기+위협 -1",
                    "attached=" + raft.Attachments.Contains(minion) + " threat=" + g.Threat);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g2.Form = Form.Hero; g2.Threat = 5;
                Card raft2 = S51PutPlay(g2, "51018");
                Card minion2 = S51Minion(g2, "01182");
                ui.Chooser = p => 0;
                g2.DiscardFromPlay(minion2, "테스트 버리기");
                Check(raft2.Attachments.Contains(minion2) && g2.Threat == 4,
                    "A2 DiscardFromPlay 하수인 버리기에서도 래프트 반응",
                    "attached=" + raft2.Attachments.Contains(minion2) + " threat=" + g2.Threat);
            }

            // A3 — 극한의 위험으로 이미 있는 조이스틱이 새로 교전하면 표적 관측수 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card joystick = S51Minion(g, "51039");
                joystick.EngagedWith = null;
                Card spotter = S51PutPlay(g, "51038");
                spotter.Counters = 2;
                var titles = new List<string>();
                ui.Chooser = p =>
                {
                    titles.Add(p.Title ?? "");
                    if ((p.Title ?? "").Contains("조이스틱")) return 1;   // 강인함 선택
                    return 0;   // 표적 관측수 수락
                };
                g.W95Treachery(g.NewCard("51042"));
                Check(titles.Any(t => t.Contains("표적 관측수")) && spotter.Counters == 1 &&
                      g.W95CannotActivate(joystick),
                    "A3 51042 재교전 순간 표적 관측수 제시·카운터 -1·활성화 차단",
                    string.Join(" / ", titles) + " counters=" + spotter.Counters);
            }

            // A4 — 플레이 취소 롤백이 슈리·실크 팩 상태까지 되돌린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Villain.Damage = 3;
                Card ev = g.NewCard("22023"); ev.Zone = Zone.Hand; ev.Owner = g.Active; g.Hand.Add(ev);
                for (int i = 0; i < 8; i++)
                {
                    Card r = g.NewCard("01088"); r.Zone = Zone.Hand; r.Owner = g.Active; g.Hand.Add(r);
                }
                Card someMinion = g.NewCard("01101");
                ui.Chooser = p =>
                {
                    // 결제·대상 선택 도중 상태가 바뀐 상황을 흉내 낸다.
                    g.W95OkoyeBonus[g.Identity] = 1;
                    g.W95CannotActivateSet.Add(someMinion);
                    g.W95InventorRound = g.Round;
                    g.W96CindyActionRound[g.Active] = g.Round;
                    g.W96AerialRound[g.Active] = g.Round;
                    g.W96ReflexPending.Add(g.Active);
                    return -1;
                };
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev) && g.W95OkoyeBonus.Count == 0 &&
                      g.W95CannotActivateSet.Count == 0 && g.W95InventorRound == -1 &&
                      g.W96CindyActionRound.Count == 0 && g.W96AerialRound.Count == 0 &&
                      g.W96ReflexPending.Count == 0,
                    "A4 취소 롤백: 오코예 보정·활성화 차단·라운드 플래그 복원",
                    "okoye=" + g.W95OkoyeBonus.Count + " inventor=" + g.W95InventorRound);
            }

            // A6 — 공격 이벤트 대상 기록(E2·E3 StrikeAndRetaliate 경유로 해소 확인).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero;
                Card minion = S51Minion(g, "01101", 20);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, minion));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                Card ev = g.NewCard("51003");
                g.ResolvingEventCard = ev;   // 실제 플레이 경로가 설정하는 값
                g.W95ResolveEvent(ev);
                g.ResolvingEventCard = null;
                Check(ReferenceEquals(g.LastAttackEventTarget, minion) ||
                      g.LastAttackEventTargets.Contains(minion),
                    "A6 발톱 강타 공격 이벤트 대상 기록");
            }

            // A7 — 남은 업그레이드 1장이면 순서 창 없이 바로 해결(현행 확인).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                g.Form = Form.Hero; g.Threat = 5;
                S51PutPlay(g, "51010");
                var titles = new List<string>();
                ui.Chooser = p => { titles.Add(p.Title ?? ""); return p.Cancelable ? -1 : 0; };
                g.W95ResolveSpecialSequence(g.Active, -1, "와칸다 포에버!", mandatory: true);
                Check(g.Threat == 4 && !titles.Any(t => t.Contains("와칸다 포에버")),
                    "A7 업그레이드 1장 순서 창 없이 해결",
                    "threat=" + g.Threat + " titles=" + string.Join(" / ", titles));
            }

            // T5 — 조이스틱 한글 본문 그녀에게.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther-shuri", 51);
                string text = g.NewCard("51039").Def.Text ?? "";
                Check(text.Contains("그녀에게") && !text.Contains("그에게"),
                    "T5 51039 한글 본문 그녀에게", text);
            }
        }
    }
}
