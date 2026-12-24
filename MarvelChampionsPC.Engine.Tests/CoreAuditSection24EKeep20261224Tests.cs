using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 24 확정 E1-E9 킵 (2026-12-24).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection24EKeep20261224(StubUi ui)
        {
            Section("전수조사 구간24 확정 E1-E9 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // E1 — 통과하기(26010): 위기 아이콘 부가 음모가 있어도 메인 음모를 고를 수 있다.
            //      (핸들러가 MtsIgnoreCrisis를 켜고 후보 필터가 이를 보는 현행 확인·고정)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.TestFreePlay = true;
                g.FlipForm();   // 히어로 · 투과
                Card crisis = g.NewCard("01108");   // 군중 통제(위기)
                crisis.Zone = Zone.Play; crisis.Threat = 2; g.SideSchemes.Add(crisis);
                g.Threat = 5;
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "음모 선택")
                    {
                        int i = p.Options.FindIndex(o => o.Label != null && o.Label.StartsWith("메인 음모"));
                        mainOffered = i >= 0;
                        return i >= 0 ? i : 0;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                Card pass = g.TestAddToHand("26010");
                g.PlayCard(pass);
                Check(mainOffered && g.Threat == 2,
                    "E1 통과하기 — 위기 아이콘이 있어도 메인 음모 선택·위협 3 제거",
                    "offered=" + mainOffered + " threat=" + g.Threat);
            }

            // E2 — 반항(26018): 암약 부스트에는 창이 없고, 공격 부스트에서는
            //      뒷면 카드 이름을 노출하지 않고 대신 버린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.TestFreePlay = true;
                g.FlipForm();
                Card defiance = g.TestAddToHand("26018");
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));   // 강화 라이노 슈트(부스트 0)
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.DrawBoostCards(1, "테스트 암약", BoostKind.Scheme, 0);
                Check(!ui.Prompts.Any(p => p.Title == "반항") && g.Hand.Contains(defiance),
                    "E2 반항 — 암약 부스트에는 제시되지 않음");
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01098"));
                ui.Prompts.Clear();
                g.DrawBoostCards(1, "테스트 공격", BoostKind.Attack, 0);
                var prompt = ui.Prompts.FirstOrDefault(p => p.Title == "반항");
                Check(prompt != null && !prompt.Message.Contains("강화 라이노 슈트")
                        && prompt.Options.All(o => o.Label == null || !o.Label.Contains("강화 라이노 슈트"))
                        && !g.Hand.Contains(defiance),
                    "E2 반항 — 공격 부스트는 이름 숨기고 대신 버림",
                    prompt == null ? "no prompt" : prompt.Message);
            }

            // E3 — 울트론 드론 판정은 코어 재판 01140도 센다(26029·26032).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.FlipForm();
                PutPlay(g, "01140");   // 코어 울트론 드론 환경만
                Card ultron = PutMinionForTest(g, "26029");
                int minions0 = g.Minions.Count;
                g.V311BeforeMinionAttack(ultron);
                Check(g.Minions.Count == minions0 + 1,
                    "E3 울트론(26029) — 01140만 있어도 덱 맨 위를 드론으로",
                    minions0 + "→" + g.Minions.Count);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.FlipForm();
                PutPlay(g, "01140");
                int hand0 = g.Hand.Count;
                int minions0 = g.Minions.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveTreachery(g.NewCard("26032"));
                Check(g.Minions.Count == minions0 + 2 && g.Hand.Count == hand0,
                    "E3 가차 없는 안드로이드(26032) — 01140만 있어도 드론 2장·손패 유지",
                    "minions " + minions0 + "→" + g.Minions.Count + " hand " + hand0 + "→" + g.Hand.Count);
            }

            // E4 — 죽음의 빛(25002): 발키리가 공격했으나 못 잡은 뒤 다른 피해로
            //      격파되면 준비·발할라가 발동하지 않는다(옛 공격 기록 오인 방지).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.FlipForm();
                Card foe = PutMinionForTest(g, "01182");   // 하이드라 병사 HP4
                Card dg = g.NewCard("25002"); dg.Zone = Zone.Play; dg.Host = foe;
                foe.Attachments.Add(dg);
                Card valhalla = g.NewCard("25004"); valhalla.Zone = Zone.Play; g.Play.Add(valhalla);
                ui.Chooser = p => 0;
                g.StrikeAndRetaliate(g.Identity, foe, 2, "기본 공격", false);
                Check(g.Wave4LastAttacker == null && g.Wave4LastAttackTarget == null && g.Minions.Contains(foe),
                    "E4 죽음의 빛 — 공격이 끝나면 공격 기록이 남지 않음");
                g.Identity.Exhausted = true;
                g.DealDamage(foe, 10, false, "조우 효과 테스트", true);
                Check(!g.Minions.Contains(foe) && g.Identity.Exhausted && !valhalla.Exhausted
                        && g.SetAside.Any(c => c.Def.Code == "25002"),
                    "E4 죽음의 빛 — 비공격 격파는 준비·발할라 없이 따로 놓기만",
                    "exhausted=" + g.Identity.Exhausted + " valhallaExhausted=" + valhalla.Exhausted);
            }
            {
                // 대조: 발키리 공격으로 그 자리에서 격파하면 준비된다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.FlipForm();
                Card foe = PutMinionForTest(g, "01182");
                Card dg = g.NewCard("25002"); dg.Zone = Zone.Play; dg.Host = foe;
                foe.Attachments.Add(dg);
                g.Identity.Exhausted = true;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.StrikeAndRetaliate(g.Identity, foe, 10, "기본 공격", false);
                Check(!g.Minions.Contains(foe) && !g.Identity.Exhausted,
                    "E4 죽음의 빛 — 발키리 공격 격파는 준비됨(대조)");
            }

            // E5 — 물처럼 흐르듯(26016): 방패 여전사(25011)·최선의 방어…(25020)로
            //      방어해도 [[방어]] 카드 플레이 뒤 반응이 뜬다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "valkyrie", 24);
                g.TestFreePlay = true;
                g.FlipForm();
                PutPlay(g, "26016");
                Card dg = g.NewCard("25002"); dg.Zone = Zone.Play; dg.Host = g.Villain;
                g.Villain.Attachments.Add(dg);
                g.TestAddToHand("25011");
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("shieldmaiden");
                    if (p.Title == "물처럼 흐르듯") return 0;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(g.Villain.Damage == vhp + 1,
                    "E5 물처럼 흐르듯 — 방패 여전사 방어 뒤 공격한 적에게 피해 1",
                    vhp + "→" + g.Villain.Damage);
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 24);
                g.TestFreePlay = true;
                g.Form = Form.Hero;
                PutPlay(g, "26016");
                g.TestAddToHand("25020");
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense) return p.IndexOfTag("bestdefense");
                    if (p.Title == "물처럼 흐르듯") return 0;
                    int i = p.Options.FindIndex(o => (o.Tag as ReactionOffer)?.Code == "25020"
                                                  || (o.Data as ReactionOffer)?.Code == "25020");
                    if (i >= 0) return i;
                    return 0;
                };
                int vhp = g.Villain.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(g.Villain.Damage == vhp + 1,
                    "E5 물처럼 흐르듯 — 최선의 방어… 방어 뒤 공격한 적에게 피해 1",
                    vhp + "→" + g.Villain.Damage);
            }

            // E6 — 물처럼 흐르듯은 아무 플레이어의 조종으로 플레이할 수 있다.
            Check(Game.AnyPlayerControlCodes.Contains("26016"),
                "E6 물처럼 흐르듯 — AnyPlayerControlCodes 포함");

            // E7 — 투과 비전은 최선의 방어…로도 방어할 수 없다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.TestFreePlay = true;
                g.FlipForm();   // 투과
                g.TestAddToHand("25020");
                bool bestEnabled = true;
                ui.Chooser = p =>
                {
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        var opt = p.Options.FirstOrDefault(o => (o.Tag as string) == "bestdefense");
                        bestEnabled = opt != null && opt.Enabled;
                        return p.IndexOfTag("none");
                    }
                    return p.Cancelable ? -1 : 0;
                };
                int dmg0 = g.Identity.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                int defense;
                Check(!bestEnabled && g.Identity.Damage == dmg0 + 1 && !g.V38DefendWithAtk(out defense),
                    "E7 최선의 방어… — 투과 비전 방어 창 비활성·피해 -2만 적용",
                    "enabled=" + bestEnabled + " dmg " + dmg0 + "→" + g.Identity.Damage);
            }

            // E8 — 우연한 만남(26034): 낸 플레이어가 소유자라, 다른 플레이어
            //      차례에 음모가 격파돼도 낸 플레이어가 동료를 가져간다.
            {
                var setup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
                    { PlayerCount = 2, HeroKey2 = "captain-marvel" };
                Game g = new Game(ui, 24);
                g.NewGame(setup);
                g.TestFreePlay = true;
                Card side = g.NewCard("01126");
                side.Zone = Zone.Play; side.Threat = 2; g.SideSchemes.Add(side);
                Card ally = g.NewCard("01083"); ally.Zone = Zone.Deck;
                g.Players[0].Deck.Insert(0, ally);
                ui.Chooser = p => 0;
                Card chance = g.TestAddToHand("26034");
                g.PlayCard(chance);
                Check(chance.Owner == g.Players[0] && side.Attachments.Contains(chance),
                    "E8 우연한 만남 — 장착 시 낸 플레이어가 소유자");
                g.ActiveIndex = 1;   // 다른 플레이어 차례에 격파
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally));
                    return i >= 0 ? i : 0;
                };
                g.CompleteSideSchemePublic(side);
                Check(g.Players[0].Hand.Contains(ally) && !g.Players[1].Hand.Contains(ally),
                    "E8 우연한 만남 — 동료는 낸 플레이어 손으로");
            }

            // E9 — 위상 붕괴(26011): 플레이어 장착물은 소유자 버린 더미로,
            //      조우 장착물은 조우 버린 더미로 간다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.TestFreePlay = true;
                g.FlipForm();   // 투과
                Card dance = g.NewCard("60031");   // 악마와의 춤(플레이어 업그레이드, Hero Action)
                dance.Zone = Zone.Play; dance.Host = g.Villain; dance.Owner = g.Active;
                g.Villain.Attachments.Add(dance);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, dance)
                                                  || ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                Card phase = g.TestAddToHand("26011");
                g.PlayCard(phase);
                Check(g.Discard.Contains(dance) && !g.EncounterDiscard.Contains(dance)
                        && !g.Villain.Attachments.Contains(dance),
                    "E9 위상 붕괴 — 플레이어 장착물은 소유자 버린 더미로");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "vision", 24);
                g.TestFreePlay = true;
                g.FlipForm();
                Card cloak = g.NewCard("24008");   // 더 후드의 망토(조우 장착, Hero Action)
                cloak.Zone = Zone.Play; cloak.Host = g.Villain;
                g.Villain.Attachments.Add(cloak);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, cloak)
                                                  || ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : 0;
                };
                Card phase = g.TestAddToHand("26011");
                g.PlayCard(phase);
                Check(g.EncounterDiscard.Contains(cloak) && !g.Discard.Contains(cloak),
                    "E9 위상 붕괴 — 조우 장착물은 조우 버린 더미로(대조)");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
