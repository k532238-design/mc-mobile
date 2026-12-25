using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간52 묶음1 확정 E1~E3 · 묶음2 확정 E4~E7 + 근사 A4·A5 (2026-12-25).</summary>
    public static partial class Program
    {
        private static Card S52PutPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card S52Minion(Game g, string code, int hp = 0)
        {
            Card m = g.NewCard(code);
            g.PutMinion(m, false);
            if (hp > 0) m.MaxHp = hp;
            return m;
        }

        private static Card S52Attach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void CoreAuditSection52Keep20261225(StubUi ui)
        {
            Section("전수조사 구간52 묶음1 E1~E3 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 샘 윌슨(53001b) 같은 깃털의 새들 "(Limit once per round.)":
            //      LimitRegistry 에 규칙이 없어 같은 라운드에 몇 번이든 발동하던 것.
            // E2 — 같은 등록이 모바일 PowerUsedOf 의 공용 한도 조회(사용 표시)와
            //      PC 능력 버튼 Used 표시의 근거가 된다(버튼 자체는 PC 컴파일로 확인).
            {
                LimitRule rule = LimitRegistry.ForAbility("53001b", "birds-of-a-feather");
                Check(rule != null && rule.Period == LimitPeriod.Round && rule.Max == 1,
                    "E1 53001b birds-of-a-feather 라운드당 1회 규칙 등록됨");

                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Hand.Clear(); g.Deck.Clear(); g.Discard.Clear();
                Card cost = g.NewCard("53025"); cost.Zone = Zone.Hand; g.Hand.Add(cost);
                Card bird = g.NewCard("53002"); bird.Zone = Zone.Discard; g.Discard.Add(bird);
                Card bird2 = g.NewCard("53006"); bird2.Zone = Zone.Deck; g.Deck.Add(bird2);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, bird));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };

                Check(g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E2 사용 전에는 한도 남음(버튼 활성 표시 근거)");
                JsonObject snap0 = BoardSnapshot.Build(g, 0, false);
                Check(snap0["heroPowerName"]?.GetValue<string>() == "같은 깃털의 새들" &&
                      !(snap0["powerUsed"] != null && snap0["powerUsed"].GetValue<bool>()),
                    "E2 모바일 버튼 이름·사용 전 활성 표시",
                    snap0["heroPowerName"]?.GetValue<string>());
                g.AlterEgoSpecial();
                Check(g.Hand.Contains(bird) && g.Discard.Contains(cost),
                    "E1 1회째: 손 1장 버리고 [[새]] 카드(53002)를 손에 넣음",
                    "hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)));
                Check(!g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E2 사용 뒤에는 한도 참(모바일·PC 사용 표시 근거)");
                JsonObject snap1 = BoardSnapshot.Build(g, 0, false);
                Check(snap1["powerUsed"] != null && snap1["powerUsed"].GetValue<bool>(),
                    "E2 모바일 사용 완료 표시 켜짐");

                int handBefore = g.Hand.Count;
                g.AlterEgoSpecial();
                Check(g.Hand.Count == handBefore && g.Hand.Contains(bird) && g.Deck.Contains(bird2),
                    "E1 같은 라운드 2회째는 막힘(손패·덱 그대로)",
                    "hand=" + string.Join(",", g.Hand.Select(c => c.Def.Code)) +
                    " deck=" + string.Join(",", g.Deck.Select(c => c.Def.Code)));

                // 다음 라운드에는 다시 쓸 수 있다(라운드 에포크).
                g.Round++;
                Check(g.LimitUsage.CanUse(rule, g.Identity, g.Active),
                    "E1 다음 라운드에는 한도 회복");
            }

            // E3 — 캡틴 아메리카 타이틀(53023) "Play only if you are the Bucky Barnes
            //      or Sam Wilson player.": 블랙 위도우(08001a)가 허용되던 것.
            //      버키는 윈터 솔저 54001a/54001b, 샘은 팔콘 53001a/53001b.
            {
                Game falcon = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                falcon.Form = Form.Hero;
                Check(falcon.PlayBlockReason(falcon.NewCard("53023")) == null,
                    "E3 팔콘(샘 윌슨)은 53023 플레이 가능",
                    falcon.PlayBlockReason(falcon.NewCard("53023")) ?? "");

                Game winter = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 52);
                winter.Form = Form.Hero;
                Check(winter.HeroDef.Code == "54001a" && winter.AlterDef.Code == "54001b",
                    "E3 윈터 솔저 면 코드 54001a/54001b",
                    winter.HeroDef.Code + "/" + winter.AlterDef.Code);
                Check(winter.PlayBlockReason(winter.NewCard("53023")) == null,
                    "E3 윈터 솔저(버키 반스)는 53023 플레이 가능",
                    winter.PlayBlockReason(winter.NewCard("53023")) ?? "");

                Game bwid = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid", 52);
                bwid.Form = Form.Hero;
                string reason = bwid.PlayBlockReason(bwid.NewCard("53023"));
                Check(bwid.HeroDef.Code == "08001a" && reason != null,
                    "E3 블랙 위도우(08001a)는 53023 플레이 불가",
                    reason ?? "ALLOWED");

                Game silk = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                silk.Form = Form.Hero;
                Check(silk.PlayBlockReason(silk.NewCard("53023")) != null,
                    "E3 실크도 53023 플레이 불가(대조)");
            }
            // ── 묶음2 ──
            Section("전수조사 구간52 묶음2 E4~E7·A4·A5 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // E4/A5 — 랩터(53003) (attack): 보복 발동 + 공격 이벤트 대상 기록.
            //      추가 피해(아이콘 3)까지 줘도 보복은 한 번만.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card whiplash = S52Minion(g, "01172", 20);   // 보복 1
                g.EncounterDeck[0] = g.NewCard("01119");      // 부스트 아이콘 3
                Card raptor = GiveCard(g, "53003");
                Card recorded = null;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, whiplash));
                    if (i >= 0) return i;
                    if (p.Title == "랩터") { recorded = g.LastAttackEventTarget; return 0; }   // 추가 피해 수락
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(raptor);
                Check(whiplash.Damage == 7, "E4 랩터 피해 4 + 아이콘 3 추가 = 7", whiplash.Damage.ToString());
                Check(g.Identity.Damage == 1, "E4 랩터에 보복 1 발동(추가 피해로 두 번 아님)",
                    g.Identity.Damage.ToString());
                Check(ReferenceEquals(recorded, whiplash),
                    "A5 랩터 공격 이벤트 대상 기록됨(추가 피해 선택 시점)");
            }

            // E5/A5 — "자꾸 왜 자기를 때려!"(52016) (attack): 보복 발동 + 대상 기록.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                g.Form = Form.Hero;
                Card whiplash = S52Minion(g, "01172", 20);   // 보복 1
                S52PutPlay(g, "06019");                       // 야른비외른 — 기록 확인용 반응 창
                g.Hand.Clear(); g.Discard.Clear();
                Card quip = g.NewCard("52016"); quip.Zone = Zone.Hand; g.Hand.Add(quip);
                Card pay = g.NewCard("52025"); pay.Zone = Zone.Hand; g.Hand.Add(pay);      // 에너지 2
                Card phys = g.NewCard("52027"); phys.Zone = Zone.Hand; g.Hand.Add(phys);   // 육체 2
                Card recorded = null;
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.Contains("자꾸 왜")) return 0;
                    if (p.Title == "야른비외른") { recorded = g.LastAttackEventTarget; return -1; }
                    return p.Cancelable ? -1 : 0;
                };
                g.W96AfterHeroDefended(whiplash, 0, 3);
                Check(whiplash.Damage == 3, "E5 방어력 3만큼 피해", whiplash.Damage.ToString());
                Check(g.Identity.Damage == 1, "E5 (attack) 반응에 보복 1 발동", g.Identity.Damage.ToString());
                Check(ReferenceEquals(recorded, whiplash),
                    "A5 52016 공격 이벤트 대상 기록됨(야른비외른 창 시점)");
            }

            // E6 — 에너지 방패(52018): [energy] 아이콘 2개 카드 1장으로 2점 방지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                g.Form = Form.Hero;
                S52Attach(g, g.Identity, "52018");
                g.Hand.Clear(); g.Discard.Clear();
                Card energy = g.NewCard("52025"); energy.Zone = Zone.Hand; g.Hand.Add(energy);   // 에너지 2
                ui.Chooser = p => 0;
                int amount = 2;
                bool done = g.W96InterceptDamage(g.Identity, ref amount, "테스트");
                Check(done && amount == 0 && g.Discard.Contains(energy),
                    "E6 에너지 카드 1장(아이콘 2)으로 피해 2 전부 방지", "amount=" + amount);

                // 피해 3이면 2점만 방지하고, 육체 카드는 에너지로 못 쓴다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                g2.Form = Form.Hero;
                S52Attach(g2, g2.Identity, "52018");
                g2.Hand.Clear(); g2.Discard.Clear();
                Card e2 = g2.NewCard("52025"); e2.Zone = Zone.Hand; g2.Hand.Add(e2);
                Card p2 = g2.NewCard("52027"); p2.Zone = Zone.Hand; g2.Hand.Add(p2);   // 육체 2
                ui.Chooser = p => 0;
                int amount2 = 3;
                g2.W96InterceptDamage(g2.Identity, ref amount2, "테스트");
                Check(amount2 == 1 && g2.Hand.Contains(p2),
                    "E6 피해 3 중 2점 방지(육체 카드는 안 쓰임)", "amount=" + amount2);
            }

            // E7 — 윙맨(53024) 호스트 2명: 결과 피해 2를 각각 1점씩 방지.
            //      본문 무효인 윙맨은 제시되지 않는다(대조).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card aero = S52PutPlay(g, "53015");        // 비행 동료(대상)
                Card hostA = S52PutPlay(g, "53014");
                Card hostB = S52PutPlay(g, "53016");
                S52Attach(g, hostA, "53024");
                S52Attach(g, hostB, "53024");
                ui.Chooser = p => 0;
                int left = g.W97WingmanPrevent(aero, 2);
                Check(left == 0 && hostA.Exhausted && hostB.Exhausted,
                    "E7 윙맨 2호스트가 결과 피해 2를 전부 방지", "left=" + left);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g2.Form = Form.Hero;
                Card aero2 = S52PutPlay(g2, "53015");
                Card hostA2 = S52PutPlay(g2, "53014");
                Card hostB2 = S52PutPlay(g2, "53016");
                Card wingA = S52Attach(g2, hostA2, "53024");
                S52Attach(g2, hostB2, "53024");
                g2.VivianBlankedCards.Add(wingA);          // 본문 무효
                ui.Chooser = p => 0;
                int left2 = g2.W97WingmanPrevent(aero2, 2);
                Check(left2 == 1 && !hostA2.Exhausted && hostB2.Exhausted,
                    "E7 본문 무효 윙맨은 미제시, 나머지 1장만 방지", "left=" + left2);
            }

            // A4 — 작전 통제실(53037) 2사본: 방어 중 피해 2를 각각 1점씩 방지 + 위협 1씩 제거.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card opsA = S52PutPlay(g, "53037"); opsA.Counters = 3;
                Card opsB = S52PutPlay(g, "53037"); opsB.Counters = 3;
                g.Threat = 5;
                g.LastDefendingCharacter = g.Identity;
                ui.Chooser = p => 0;
                int left = g.W97InterceptDamage(g.Identity, 2, "테스트");
                Check(left == 0 && opsA.Counters == 2 && opsB.Counters == 2,
                    "A4 작전 통제실 2사본이 각각 1점 방지", "left=" + left +
                    " counters=" + opsA.Counters + "/" + opsB.Counters);
                Check(g.Threat == 3, "A4 위협도 사본마다 1씩 제거", g.Threat.ToString());
                g.LastDefendingCharacter = null;
            }

            // ── 묶음3 ──
            Section("전수조사 구간52 묶음3 P1~P7·A1~A3·A6·A7·T1~T6 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // P1 — 발톱 와이어(53012): 아이콘마다 choose는 필수(취소 없음).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero; g.Phase = Phase.Player;
                S52PutPlay(g, "53012");
                Card minion = S52Minion(g, "01172", 20);
                g.Identity.Exhausted = true;
                g.EncounterDeck[0] = g.NewCard("01119");   // 아이콘 3
                var mandatory = new List<bool>();
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.StartsWith("발톱 와이어 ("))
                    { mandatory.Add(!p.Cancelable); return p.Cancelable ? -1 : 0; }
                    return 0;
                };
                g.W97AfterCardPlayed(g.NewCard("53003"), null, g.Active);
                Check(mandatory.Count >= 1 && mandatory.All(x => x),
                    "P1 발톱 와이어 아이콘 선택 창은 취소 불가", string.Join(",", mandatory));
                Check(!g.Identity.Exhausted, "P1 첫 아이콘으로 캐릭터 준비 해결됨");
            }

            // P2 — 다양성의 힘(53019): 특성마다 choose는 필수.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero; g.Threat = 5;
                var mandatory = new List<bool>();
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.StartsWith("다양성의 힘"))
                    { mandatory.Add(!p.Cancelable); return p.Cancelable ? -1 : 0; }
                    return p.Cancelable ? -1 : 0;
                };
                g.W97StrengthInDiversity();
                Check(mandatory.Count == 2 && mandatory.All(x => x),
                    "P2 다양성의 힘 특성 2개 선택 모두 취소 불가", string.Join(",", mandatory));
                Check(g.Threat == 3, "P2 위협 제거 2회 해결됨", g.Threat.ToString());
            }

            // P3 — 하늘 높이(53005): printed icon만(다음 진화 보정 +1 미적용).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card evo = g.NewCard("15024"); evo.Zone = Zone.Play; g.SideSchemes.Add(evo);
                g.Hand.Clear(); g.Deck.Clear();
                Card up = g.NewCard("53005"); up.Zone = Zone.Hand; g.Hand.Add(up);
                for (int i = 0; i < 6; i++) { Card d = g.NewCard("53025"); d.Zone = Zone.Deck; g.Deck.Add(d); }
                Card boost = g.NewCard("01119");   // 인쇄 아이콘 3
                var container = new List<Card> { boost };
                ui.Chooser = p => p.Title != null && p.Title.Contains("교환") ? 1 : 0;
                g.W97OfferUpUpAway(BoostKind.Attack, boost, container, g.Villain);
                Check(g.Hand.Count == 3, "P3 인쇄 아이콘 3장만 드로우(보정 +1 없음)",
                    g.Hand.Count.ToString());
            }

            // P4 — 연합(53019) 공동 결제: 2P 상대 손패가 대납 선택지로 뜬다.
            {
                var g = new Game(ui, 52);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "falcon")
                    { PlayerCount = 2, HeroKey2 = "silk" });
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                g.ActiveIndex = 0; g.RecalcIdentity();
                Card ev = g.NewCard("53019"); ev.Zone = Zone.Hand; g.Hand.Add(ev);
                Card partnerRes = g.NewCard("52025"); partnerRes.Zone = Zone.Hand;
                g.Players[1].Hand.Add(partnerRes);
                var opts = g.BuildPaymentOptions(ev);
                Check(opts.Any(o => o.Source == "help" && o.Card == partnerRes),
                    "P4 연합 카드 결제에 상대 대납 선택지 있음");
                Check(g.ComputeCost(ev.Def) == 4, "P4 2P 비용 2[per_hero]=4",
                    g.ComputeCost(ev.Def).ToString());
            }

            // P5 — 스파이더버스 너머로(52023) 2P 반복: 상대 기준으로 소진·탐색·결제.
            {
                var g = new Game(ui, 52);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "silk")
                    { PlayerCount = 2, HeroKey2 = "falcon" });
                foreach (PlayerState p in g.Players)
                { p.Form = Form.Hero; p.Identity.Exhausted = false; p.Hand.Clear(); p.Discard.Clear(); }
                g.ActiveIndex = 0; g.RecalcIdentity();
                Card ally1 = g.NewCard("52013"); ally1.Zone = Zone.Discard; g.Players[0].Discard.Add(ally1);
                // 상대: 웹 워리어 동료(소진 대상) + 버린 더미 동료 + 자원 3
                Card web2 = g.NewCard("52022"); web2.Zone = Zone.Play; web2.Owner = g.Players[1];
                web2.MaxHp = web2.Def.Hp; g.Players[1].Play.Add(web2);
                Card ally2 = g.NewCard("52021"); ally2.Zone = Zone.Discard; g.Players[1].Discard.Add(ally2);
                for (int i = 0; i < 3; i++)
                { Card r = g.NewCard("52025"); r.Zone = Zone.Hand; g.Players[1].Hand.Add(r); }
                Card ev = g.NewCard("52023"); ev.Zone = Zone.Hand; g.Hand.Add(ev);
                for (int i = 0; i < 2; i++)
                { Card r = g.NewCard("52027"); r.Zone = Zone.Hand; g.Hand.Add(r); }
                int playerPick = 0;
                ui.Chooser = p =>
                {
                    // 플레이어 선택 창: 첫 번은 상대(인덱스 1), 반복 뒤에는 그만둔다
                    if (p.Message != null && p.Message.Contains("반복할 수 있는 플레이어"))
                        return playerPick++ == 0 ? 1 : -1;
                    if (p.Title == "스파이더버스 너머로") return playerPick > 1 ? -1 : 0;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(ev);
                Check(g.Players[0].Play.Contains(ally1), "P5 1회째 자기 버린 더미 동료 배치");
                Check(g.Players[1].Play.Contains(ally2) && web2.Exhausted,
                    "P5 반복은 상대 기준 소진·탐색으로 배치",
                    "ally2=" + g.Players[1].Play.Contains(ally2) + " web2Exh=" + web2.Exhausted);
            }

            // P6 — 팔콘의 무리(53006): 사본마다 카드당 1회 선택지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card f1 = S52PutPlay(g, "53006"); f1.Counters = 5;
                Card f2 = S52PutPlay(g, "53006"); f2.Counters = 5;
                var aerial = g.BuildPaymentOptions(g.NewCard("53003"));
                Check(aerial.Count(o => o.Source == "w97flock") == 2,
                    "P6 무리 2사본이면 선택지 2개(카드당 1회)",
                    aerial.Count(o => o.Source == "w97flock").ToString());
                g.VivianBlankedCards.Add(f2);
                var blanked = g.BuildPaymentOptions(g.NewCard("53003"));
                Check(blanked.Count(o => o.Source == "w97flock") == 1,
                    "P6 본문 무효 무리는 선택지 없음");
                var nonAerial = g.BuildPaymentOptions(g.NewCard("53019"));
                Check(nonAerial.Count(o => o.Source == "w97flock") == 0,
                    "P6 비행 아닌 카드에는 무리 자원 없음");
            }

            // P7 — 픽서(53038) 문구 치환: 테크 장착이 픽서에게 붙고 빌런 문구가 픽서에 작용.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card fixer = S52Minion(g, "53038", 15);
                Card ai = g.NewCard("32095");   // 학습 AI: 빌런 보복 1
                g.AttachEncounter(ai);
                Check(fixer.Attachments.Contains(ai) && g.W97IsFixerRedirected(ai),
                    "P7 장착 핸들러 경로도 픽서에게 리다이렉트");
                Check(g.RetaliateOf(fixer) >= 1, "P7 학습 AI 보복 1이 픽서에 적용",
                    g.RetaliateOf(fixer).ToString());
                Card beam = g.NewCard("32094");   // 건틀릿 빔: 빌런 공격 관통·원거리
                g.AttachEncounter(beam);
                Check(fixer.Attachments.Contains(beam) && g.W6AttackPiercing(fixer) && g.W6AttackRanged(fixer),
                    "P7 건틀릿 빔 관통·원거리가 픽서 공격에 적용");
                int hpBefore = fixer.MaxHp;
                Card armor = g.NewCard("32096");   // 적응형 장갑: 빌런 최대 체력 +8
                g.AttachEncounter(armor);
                Check(fixer.Attachments.Contains(armor) && fixer.MaxHp == hpBefore + 8,
                    "P7 적응형 장갑 최대 체력 +8이 픽서에 적용", fixer.MaxHp.ToString());
                // 본문 무효 픽서에게는 리다이렉트 없음
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g2.Form = Form.Hero;
                Card fixer2 = S52Minion(g2, "53038", 15);
                g2.VivianBlankedCards.Add(fixer2);
                Card ai2 = g2.NewCard("32095");
                g2.AttachEncounter(ai2);
                Check(!fixer2.Attachments.Contains(ai2), "P7 본문 무효 픽서에게는 리다이렉트 없음");
            }

            // A1 — 팔콘 앞면 공개: 플레이어 단계·히어로 형태에서만 맨 위 표시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero; g.Phase = Phase.Player;
                Check(g.W97EncounterTopFaceUp(), "A1 플레이어 단계 히어로 형태 앞면 공개");
                JsonObject snap = BoardSnapshot.Build(g, 0, false);
                Check(snap["sectorScanTop"] is JsonArray arr && arr.Count == 1,
                    "A1 모바일 스냅샷에 조우 덱 맨 위 포함");
                g.Phase = Phase.Villain;
                Check(!g.W97EncounterTopFaceUp(), "A1 빌런 단계에는 앞면 공개 아님");
                g.Phase = Phase.Player; g.Form = Form.AlterEgo; g.RecalcIdentity();
                Check(!g.W97EncounterTopFaceUp(), "A1 일상 형태에는 앞면 공개 아님");
            }

            // A2 — 공중 정찰(53009) 공용 지급 경로 커버리지.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card recon = S52PutPlay(g, "53009"); recon.Counters = 2;
                ui.Chooser = p => 0;   // 정찰로 막는다
                Card specific = g.NewCard("01172");
                bool dealt = g.W97DealFacedownEncounter(g.Active, specific);
                Check(!dealt && recon.Counters == 1 && g.EncounterDiscard.Contains(specific) &&
                      g.Active.FacedownEncounters.Count == 0,
                    "A2 특정 카드 지급도 정찰로 막히고 버린 더미로");
                Card topBefore = g.EncounterDeck[0];
                g.MtsGiveFacedownEncounter(g.Active, "테스트");
                Check(recon.Counters == 0 && g.EncounterDeck[0] == topBefore &&
                      g.Active.FacedownEncounters.Count == 0,
                    "A2 덱 맨 위 지급 헬퍼도 정찰로 막히고 카드는 덱에 남음");
                // 본문 무효 정찰은 제시 없음
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g2.Form = Form.Hero;
                Card recon2 = S52PutPlay(g2, "53009"); recon2.Counters = 1;
                g2.VivianBlankedCards.Add(recon2);
                Card c2 = g2.NewCard("01172");
                Check(g2.W97DealFacedownEncounter(g2.Active, c2) && recon2.Counters == 1,
                    "A2 본문 무효 공중 정찰은 막지 않음");
            }

            // A3 — 스칼렛 스파이더(52013): 아군만 + 사본마다 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                g.Form = Form.Hero;
                Card scarlet1 = S52PutPlay(g, "52013");
                Card scarlet2 = S52PutPlay(g, "52013");
                int offers = 0;
                ui.Chooser = p => { if (p.Title == "스칼렛 스파이더") return offers++ == 0 ? -1 : 0; return 0; };
                int amount = 2;
                bool done = g.W96InterceptDamage(g.Identity, ref amount, "테스트");
                Check(done && amount == 0 && offers == 2 && scarlet2.Damage == 2,
                    "A3 첫 사본 거절 뒤 두 번째 사본도 제시", "offers=" + offers);
                // 적(웹 워리어 특성 부여)은 대상 아님
                Card enemy = S52Minion(g, "01172", 20);
                enemy.GrantedTraits.Add("Web-Warrior");
                offers = 0;
                int amount2 = 2;
                g.W96InterceptDamage(enemy, ref amount2, "테스트");
                Check(offers == 0 && amount2 == 2, "A3 웹 워리어 적에게는 제시 없음");
            }

            // A6 — 닥터 싱클레어(52017) 지불 취소 시 소진 롤백.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "silk", 52);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                Card sinclair = S52PutPlay(g, "52017");
                g.Hand.Clear();
                Card mental = g.NewCard("52026"); mental.Zone = Zone.Hand; g.Hand.Add(mental);
                ui.PayOverride = r => new PaymentResult { Cancelled = true };
                g.W96SinclairActivate(sinclair);
                Check(!sinclair.Exhausted && g.Hand.Contains(mental),
                    "A6 지불 취소 시 소진 롤백·손패 그대로");
                ui.PayOverride = null;
            }

            // A7 — 레드윙(53002) X=0이면 선택지 없이 효과 없음(현행 유지 확인).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 52);
                g.Form = Form.Hero;
                Card redwing = S52PutPlay(g, "53002");
                g.EncounterDeck[0] = g.NewCard("01120");   // 부스트 아이콘 1인 카드면 안 되므로 교체 확인용
                // 아이콘 0 카드 찾기: 부스트 0·★ 없음
                Card zero = g.EncounterDeck.FirstOrDefault(c => c.Def.Boost == 0 && !Game.HasStarBoostIcon(c.Def));
                if (zero != null)
                {
                    g.EncounterDeck.Remove(zero); g.EncounterDeck.Insert(0, zero);
                    int prompts = 0;
                    ui.Chooser = p => { prompts++; return 0; };
                    g.W97Redwing(redwing);
                    Check(g.Hand.Contains(redwing), "A7 X=0이어도 레드윙은 손으로 돌아옴");
                }
            }

            // T3·T4·T6 — 데이터 문구.
            {
                Check(CardDatabase.Get("52020").Text.Contains("기절 총을 소진하고"),
                    "T4 52020 조사 오타 수정");
                Check(CardDatabase.Get("53005").Text.Contains("기본 아이콘"),
                    "T6 53005 printed = 기본 아이콘 표기(번역 규약 printed→기본)");
                foreach (string code in new[] { "52037", "52038", "53032", "53042" })
                    Check(!string.IsNullOrEmpty(CardDatabase.Get(code).BoostTextEn),
                        "T3 " + code + " boostTextEn 보강");
            }
        }
    }
}
