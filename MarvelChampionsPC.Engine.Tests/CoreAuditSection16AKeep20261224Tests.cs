using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간16 덩어리A 킵(2026-12-24): E1 부스트 취소 무시 · E2 반항 비공격 제시 ·
    /// E3 브레인스토밍/위험을 무릅쓰고 순찰 · E4+P10 파워 스톤 DEF 후 피해/방어자 판정 ·
    /// P1 공격 이벤트 16151·16152·16159 보복/경호/파워 스톤 경로 ·
    /// P7 돌격 쇄도 현행 유지 · P8 보호 강인함 상한 후보 제외.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection16AKeep20261224(StubUi ui)
        {
            Section("전수조사 구간16 덩어리A 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 기본 선택기: 난입은 넘어가고, 방어 창은 태그로 고르고, 나머지는 첫 활성.
            Func<string, Func<ChoicePrompt, int>> chooser = defenseTag => p =>
            {
                if (p.Mode == ChoiceMode.Defense)
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == defenseTag && o.Enabled);
                    return i >= 0 ? i : 0;
                }
                if (p.Mode == ChoiceMode.Interrupt && p.Cancelable) return -1;
                for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                return p.Cancelable ? -1 : 0;
            };
            ui.Chooser = chooser("none");

            Card Engage(Game g, string code)
            {
                Card m = g.NewCard(code); m.Zone = Zone.Play; m.EngagedWith = g.Active;
                g.Minions.Add(m);
                return m;
            }
            void MoveStone(Game g, Card host)
            {
                Card stone = g.GmwPowerStoneCard();
                if (stone == null) { stone = g.NewCard("16149"); }
                if (stone.Host != null) stone.Host.Attachments.Remove(stone);
                stone.Host = host; stone.Zone = Zone.Play;
                host.Attachments.Add(stone);
            }
            bool StoneOn(Game g, Card host) => host.Attachments.Any(a => a.Def.Code == "16149");

            // ── E1: 부스트 능력 취소 시 16119·16120·16121·16133 사전 해결도 없다
            foreach (var (code, kind, add) in new[]
            {
                ("16119", BoostKind.Scheme, 2),
                ("16121", BoostKind.Attack, 2),
                ("16133", BoostKind.Attack, 3),
            })
            {
                int printed = CardDatabase.All[code].Boost;
                // 대조군: 취소 없으면 아이콘 +N
                {
                    Game g = GmwGame(ui, "drang", "groot");
                    g.Form = Form.Hero; g.Minions.Clear();
                    g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                    g.EncounterDeck.Add(g.NewCard(code));
                    ui.Chooser = chooser("none");
                    int icons = g.DrawBoostCards(1, "테스트", kind, 0, g.Villain);
                    Check(icons == printed + add, $"E1 {code} 대조군 — 취소 없으면 부스트 아이콘 +{add}",
                        icons.ToString());
                }
                // 목표 확보(08024)로 취소하면 인쇄 아이콘만
                {
                    Game g = GmwGame(ui, "drang", "groot");
                    g.Form = Form.Hero; g.Minions.Clear();
                    PutPlay(g, "08024");
                    g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                    g.EncounterDeck.Add(g.NewCard(code));
                    ui.Chooser = p =>
                    {
                        int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "08024");
                        if (pick >= 0) return pick;
                        if (p.Title == "목표 확보") return 0;
                        return chooser("none")(p);
                    };
                    int icons = g.DrawBoostCards(1, "테스트", kind, 0, g.Villain);
                    Check(icons == printed, $"E1 {code} — 부스트 능력 취소 시 아이콘 +{add} 없음",
                        icons.ToString());
                }
            }
            // E1 16120: 취소 시 빌런 강인함 부여도 없다 (대조군은 부여)
            foreach (bool cancel in new[] { false, true })
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Villain.Status &= ~Status.Tough; g.Villain.ToughCards = 0;
                if (cancel) PutPlay(g, "08024");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(g.NewCard("16120"));
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "08024");
                    if (pick >= 0) return pick;
                    if (p.Title == "목표 확보") return 0;
                    return chooser("none")(p);
                };
                g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(g.Villain.Tough == !cancel,
                    cancel ? "E1 16120 — 부스트 능력 취소 시 빌런 강인함 없음"
                           : "E1 16120 대조군 — 취소 없으면 빌런 강인함");
            }

            // ── E2: 반항(16153)은 공격 피해에만 제시
            {
                Game g = GmwGame(ui, "drang", "rocket");
                g.Form = Form.Hero;
                GiveCard(g, "16153");
                bool offered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag is ReactionOffer ro && ro.Code == "16153")) offered = true;
                    return chooser("none")(p);
                };
                int dmg = g.Identity.Damage;
                g.HitIdentity(2, "테스트 배반");
                Check(!offered && g.Identity.Damage == dmg + 2,
                    "E2 반항 — 비공격 효과 피해에 미제시", (g.Identity.Damage - dmg).ToString());

                offered = false;
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "16153");
                    if (pick >= 0) { offered = true; return pick; }
                    return chooser("none")(p);
                };
                dmg = g.Identity.Damage;
                int hand = g.Hand.Count;
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(offered && g.Identity.Damage == dmg + 1,
                    "E2 반항 대조군 — 공격 피해에는 제시되어 2 방지",
                    "offered=" + offered + " dmg=" + (g.Identity.Damage - dmg) + " hand=" + hand + "→" + g.Hand.Count);
            }

            // ── E3: 브레인스토밍(16150)·위험을 무릅쓰고(16160) 순찰
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Engage(g, "16136");   // 하인 로봇 — 경호·순찰
                g.Threat = 6;
                g.Deck.Insert(0, g.NewCard("16002"));   // 이벤트
                ui.Chooser = p => p.Title == "브레인스토밍" && p.Options.Any(o => o.Label == "이벤트")
                    ? 1 : chooser("none")(p);
                new GmwMarket_16150().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16150"), null);
                Check(g.Threat == 6, "E3 브레인스토밍 — 순찰 중 메인 음모 위협 제거 불가",
                    g.Threat.ToString());
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Threat = 6;
                g.Deck.Insert(0, g.NewCard("16002"));
                ui.Chooser = p => p.Title == "브레인스토밍" && p.Options.Any(o => o.Label == "이벤트")
                    ? 1 : chooser("none")(p);
                new GmwMarket_16150().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16150"), null);
                Check(g.Threat == 3, "E3 브레인스토밍 대조군 — 순찰 없으면 위협 3 제거",
                    g.Threat.ToString());
            }
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Engage(g, "16136");
                g.Threat = 6;
                Card side = g.NewCard("16113"); side.Zone = Zone.Play; side.Threat = 5;
                g.SideSchemes.Add(side);
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "음모 선택" && p.Options.Any(o => o.Label.Contains("메인 음모"))) mainOffered = true;
                    return chooser("none")(p);
                };
                new GmwMarket_16160().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16160"), null);
                Check(!mainOffered && g.Threat == 6 && side.Threat == 0,
                    "E3 위험을 무릅쓰고 — 순찰 중 메인 음모 후보 제외, 부가 음모 제거",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat + " side=" + side.Threat);
            }

            // ── E4: 파워 스톤 — DEF로 줄어든 뒤 준 피해로 판정
            {
                // 그루트 DEF 3: 공격 5를 방어하면 준 피해 2 → 이동 없음
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Check(StoneOn(g, g.Identity), "E4 준비 — 파워 스톤이 히어로에게 장착");
                ui.Chooser = chooser("hero");
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(StoneOn(g, g.Identity) && !StoneOn(g, g.Villain),
                    "E4 파워 스톤 — DEF 후 준 피해 2면 이동 없음",
                    "def=" + g.HeroDef_ + " idDmg=" + g.Identity.Damage);
            }
            {
                // 공격 6을 방어하면 준 피해 3 → 빌런에게 이동
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                ui.Chooser = chooser("hero");
                g.AttackPlayer(6, false, false, "테스트 공격", true, g.Villain);
                Check(StoneOn(g, g.Villain) && !StoneOn(g, g.Identity),
                    "E4 파워 스톤 대조군 — DEF 후 준 피해 3이면 빌런에게 이동",
                    "idDmg=" + g.Identity.Damage);
            }
            {
                // 방지(공중제비)는 준 피해를 줄이지 않는다: 공격 3 전량 방지해도 이동
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                // GMW가 아니면 스톤이 안 움직이므로 로난으로 다시 만든다
                g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                GiveCard(g, "01003");   // 공중제비
                ui.Chooser = chooser("backflip");
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(g.Identity.Damage == 0 && StoneOn(g, g.Villain),
                    "E4 파워 스톤 — 전량 방지해도 준 피해 3이라 이동",
                    "idDmg=" + g.Identity.Damage);
            }

            // ── P10: 방어자 판정 — 동료 방어·교차 방어
            {
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card ally = g.NewCard("16047"); ally.Zone = Zone.Play; g.Play.Add(ally);
                MoveStone(g, ally);
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    int a = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    if (a >= 0) return a;
                    return chooser("none")(p);
                };
                g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
                Check(StoneOn(g, g.Villain) && !StoneOn(g, ally),
                    "P10 파워 스톤 — 동료가 방어해 3점 이상 받으면 빌런에게 이동",
                    "allyDmg=" + ally.Damage);
            }
            {
                // 2인: 스톤은 로켓(2P)에게, 그루트(1P)를 향한 공격을 로켓이 교차 방어
                var setup = new GameSetup("ronan", Difficulty.Normal, null, "groot")
                    { PlayerCount = 2, HeroKey2 = "rocket" };
                Game g = new Game(ui, 4242);
                ui.Chooser = chooser("none");
                g.NewGame(setup);
                g.Form = Form.Hero; g.Minions.Clear();
                PlayerState rocket = g.Players[1];
                rocket.Form = Form.Hero;
                MoveStone(g, rocket.Identity);
                ui.Chooser = chooser("crosshero:1");
                // 로켓 DEF 2: 공격 5 교차 방어 → 준 피해 3 → 빌런에게 이동
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(StoneOn(g, g.Villain) && !StoneOn(g, rocket.Identity),
                    "P10 파워 스톤 — 교차 방어한 스톤 소지자 기준 판정",
                    "rocketDmg=" + rocket.Identity.Damage);
            }
            {
                // 2인 대조군: 스톤은 그루트(1P)에게 있는데 로켓이 교차 방어하면 이동 없음
                var setup = new GameSetup("ronan", Difficulty.Normal, null, "groot")
                    { PlayerCount = 2, HeroKey2 = "rocket" };
                Game g = new Game(ui, 4242);
                ui.Chooser = chooser("none");
                g.NewGame(setup);
                g.Form = Form.Hero; g.Minions.Clear();
                PlayerState groot = g.Players[0];
                g.Players[1].Form = Form.Hero;
                MoveStone(g, groot.Identity);
                ui.Chooser = chooser("crosshero:1");
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(StoneOn(g, groot.Identity) && !StoneOn(g, g.Villain),
                    "P10 파워 스톤 대조군 — 방어자가 소지자가 아니면 이동 없음");
            }

            // ── P1: 공격 이벤트 16151·16152·16159 — 보복/경호/파워 스톤
            {
                // 16151: 빌런 피해 3이 공격이라 파워 스톤이 히어로에게 이동
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.Villain.Status &= ~Status.Tough; g.Villain.ToughCards = 0;
                MoveStone(g, g.Villain);
                g.Threat = 0;
                ui.Chooser = chooser("none");
                new GmwMarket_16151().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16151"), null);
                Check(g.Villain.Damage == 3 && StoneOn(g, g.Identity) && g.Threat == 2,
                    "P1 수단과 방법을 가리지 않고 — 공격 경로라 파워 스톤 이동",
                    "villainDmg=" + g.Villain.Damage + " threat=" + g.Threat);
            }
            {
                // 16151: 경호 하수인과 교전 중이면 빌런을 공격할 수 없다
                Game g = GmwGame(ui, "ronan", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Engage(g, "16136");   // 경호
                int vDmg = g.Villain.Damage;
                ui.Chooser = chooser("none");
                new GmwMarket_16151().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16151"), null);
                Check(g.Villain.Damage == vDmg,
                    "P1 수단과 방법을 가리지 않고 — 경호 중 빌런 공격 불가",
                    "villainDmg=" + g.Villain.Damage);
            }
            {
                // 16152: 보복 1 하수인을 공격하면 보복 피해
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card sentry = Engage(g, "16120");   // 보복 1
                g.Deck.Clear();
                g.Deck.Add(g.NewCard("01088"));   // 에너지
                g.Deck.Add(g.NewCard("01089"));   // 정신
                g.Deck.Add(g.NewCard("01088"));
                g.Deck.Add(g.NewCard("01089"));
                for (int i = 0; i < 5; i++) g.Deck.Add(g.NewCard("01088"));
                int idDmg = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, sentry));
                    return i >= 0 ? i : chooser("none")(p);
                };
                new GmwMarket_16152().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16152"), null);
                // 종류마다 1점씩 나눠 주는 공격이라 보복도 타격마다 발동한다(2타격 → 보복 2).
                Check(sentry.Damage == 2 && g.Identity.Damage == idDmg + 2,
                    "P1 비상 계획 — 공격 경로라 보복이 타격마다 발동",
                    "sentryDmg=" + sentry.Damage + " idDmg=" + (g.Identity.Damage - idDmg) + " | " + string.Join(" / ", ui.Lines.Skip(Math.Max(0, ui.Lines.Count - 12))));
            }
            {
                // 16159: 보복 1 하수인 공격 + 조우 덱 위 부스트 0
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card sentry = Engage(g, "16120");
                sentry.Damage = -3;   // 피해 5에도 격파되지 않아 보복이 발동하는 상태
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(g.NewCard("16121"));   // 부스트 0
                int idDmg = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, sentry));
                    return i >= 0 ? i : chooser("none")(p);
                };
                new GmwMarket_16159().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16159"), null);
                Check(sentry.Damage == 2 && g.Identity.Damage == idDmg + 1,
                    "P1 위험에 맞서기 — 공격 경로라 보복 1 발동",
                    "idDmg=" + (g.Identity.Damage - idDmg));
            }
            {
                // 16159 경호: 경호 하수인이 있으면 빌런이 후보에 없다
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                Card guard = Engage(g, "16136");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(g.NewCard("16121"));
                bool villainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.TargetEnemy &&
                        p.Options.Any(o => ReferenceEquals(o.Tag, g.Villain))) villainOffered = true;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, guard));
                    return i >= 0 ? i : chooser("none")(p);
                };
                new GmwMarket_16159().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16159"), null);
                Check(!villainOffered, "P1 위험에 맞서기 — 경호 중 빌런 후보 제외");
            }

            // ── P7: 돌격(16167) — 모든 효과 취소라 쇄도까지 사라진다(현행 유지)
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                GiveCard(g, "16167");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card surge = g.NewCard("16186");   // 현상금 사냥꾼의 부하 — 쇄도·순찰
                g.EncounterDeck.Add(surge);
                g.EncounterDeck.Add(g.NewCard("16120"));   // 쇄도가 살아 있으면 이 카드가 뒷면으로 온다
                ui.Chooser = p => p.Title == "돌격" ? 0 : chooser("none")(p);
                g.RevealEncounterCard("테스트");
                Check(g.EncounterDiscard.Contains(surge) && !g.Minions.Contains(surge) &&
                      g.Active.FacedownEncounters.Count == 0,
                    "P7 돌격 — 효과 취소로 쇄도까지 사라짐(현행 유지)",
                    "facedown=" + g.Active.FacedownEncounters.Count + " minions=" + g.Minions.Count);
            }

            // ── P8: 보호(16168) — 이미 강인함 상한인 캐릭터는 후보에서 제외
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero; g.Minions.Clear();
                g.AddStatus(g.Identity, Status.Tough, "강인함");
                Card ally = g.NewCard("16047"); ally.Zone = Zone.Play; g.Play.Add(ally);
                bool identityOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("보호") &&
                        p.Options.Any(o => ReferenceEquals(o.Tag, g.Identity))) identityOffered = true;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    return i >= 0 ? i : chooser("none")(p);
                };
                new GmwMarket_16168().ResolveEvent(CardSystem.Runtime(g), g.NewCard("16168"), null);
                Check(!identityOffered && ally.Tough && g.Identity.ToughCards == 1,
                    "P8 보호 — 강인함 상한인 아이덴티티 후보 제외, 동료에게 부여",
                    "identityOffered=" + identityOffered + " allyTough=" + ally.Tough);
            }
        }
    }
}
