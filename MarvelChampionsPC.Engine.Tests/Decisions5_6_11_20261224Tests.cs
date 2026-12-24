using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 결정 5·6·11 회귀 테스트.
    /// 5) 정전기 갑옷(10031) — 수동 방어 라벨 5지점(60004·61013·64015·53005·50042)
    ///    전부에서 제시되고, 소유자(방어 라벨 사용자) 스코프로 열린다.
    /// 6) 크루 동료 대상 공격(10015·10028) — 렉킹 크루 빌런이 동료를 공격할 때도
    ///    그 빌런 전용 조우 덱에서 부스트 카드를 받는다.
    /// 11) 비틀(13028) — 격파 플레이어 기준 선택, 자원 요청(확인 후 대납),
    ///    거절하면 자기 자원/섞기 선택으로 복귀.
    /// </summary>
    public static partial class Program
    {
        private static Card D5611PutPlay(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            p.Play.Add(c);
            return c;
        }

        private static Card D5611GiveHand(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = p;
            p.Hand.Add(c);
            return c;
        }

        // 방어 라벨 카드 사용 + 정전기 갑옷 사용, 나머지는 거절하는 선택기.
        private static Func<ChoicePrompt, int> D5611ArmorChooser(string labelTitle)
        {
            return p =>
            {
                if (p.Title.Contains(labelTitle)) return 0;
                int i = PickOffer(p, "10031", "정전기 갑옷");
                return i != -2 ? i : Decline(p);
            };
        }

        private static void Decisions5_6_11_20261224(StubUi ui)
        {
            ui.MultiChooser = null; ui.PayOverride = null; ui.OptionalDiscardChooser = null;

            Section("결정5 — 정전기 갑옷: 수동 방어 라벨 5지점");
            {
                // 60004 예민한 청각 (공격 선언 난입, AttackPlayer 진입 전)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "daredevil", 61301);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card hearing = g.NewCard("60004");
                hearing.Zone = Zone.Play; hearing.Owner = g.Active; hearing.Host = g.Villain;
                g.Villain.Attachments.Add(hearing);
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = D5611ArmorChooser("예민한 청각");
                g.VillainAttacks("테스트 공격");
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && !g.Villain.Attachments.Contains(hearing),
                    "10031/60004: 예민한 청각 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage.ToString());
            }
            {
                // 61013 마지못한 비행 (피해 확정 직전)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "jessica-jones", 61302);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card flier = D5611PutPlay(g, g.Active, "61013");
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = D5611ArmorChooser("마지못한 비행");
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && g.Identity.Damage == 1 &&
                      g.Discard.Contains(flier),
                    "10031/61013: 마지못한 비행 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage + "/" + g.Identity.Damage);
            }
            {
                // 64015 반항 (부스트 공개 난입)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-fist", 61303);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card defiance = D5611GiveHand(g, g.Active, "64015");
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = D5611ArmorChooser("반항");
                g.VillainAttacks("테스트 공격");
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && g.Discard.Contains(defiance),
                    "10031/64015: 반항 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage.ToString());
            }
            {
                // 53005 하늘 높이 (부스트가 주어진 뒤 반응)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 61304);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card sky = D5611GiveHand(g, g.Active, "53005");
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return 0;
                    if (p.Title.Contains("교환")) return -1;
                    int i = PickOffer(p, "10031", "정전기 갑옷");
                    return i != -2 ? i : Decline(p);
                };
                g.VillainAttacks("테스트 공격");
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && g.Discard.Contains(sky),
                    "10031/53005: 하늘 높이 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage.ToString());
            }
            {
                // 50042 전자기 방패 (공격 피해 전부 방지)
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "maria-hill", 61305);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card shield = D5611PutPlay(g, g.Active, "50042");
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = D5611ArmorChooser("전자기 방패");
                g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && g.Identity.Damage == 0 &&
                      g.Discard.Contains(shield),
                    "10031/50042: 전자기 방패 뒤 방어한 뒤 반응으로 피해 1",
                    g.Villain.Damage + "/" + g.Identity.Damage);
            }
            {
                // 소유자 스코프 — 팔콘이 다른 플레이어를 향한 공격에 하늘 높이를
                // 쓰면 팔콘의 정전기 갑옷이 제시된다(대상 플레이어 스코프 아님).
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "falcon", 61306);
                PlayerState spider = g.Players[0];
                PlayerState falcon = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    using (g.As(p)) g.Form = Form.Hero;
                    p.Hand.Clear(); p.Play.Clear();
                }
                g.Minions.Clear();
                D5611PutPlay(g, falcon, "10031");
                Card sky = D5611GiveHand(g, falcon, "53005");
                int before = g.Villain.Damage;
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return 0;
                    if (p.Title.Contains("교환")) return -1;
                    int i = PickOffer(p, "10031", "정전기 갑옷");
                    return i != -2 ? i : Decline(p);
                };
                using (g.As(spider)) g.VillainAttacks("테스트 공격");
                Check(ui.Prompts.Any(p => PromptOffers(p, "10031", "정전기 갑옷")) &&
                      g.Villain.Damage == before + 1 && falcon.Discard.Contains(sky),
                    "10031/53005(듀오): 팔콘 소유 스코프로 정전기 갑옷 제시",
                    g.Villain.Damage.ToString());
            }
            {
                // 라벨 뒤 동료가 방어하면 방어한 뒤 반응은 열리지 않는다(기존 판정 유지).
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "maria-hill", 61307);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                D5611PutPlay(g, g.Active, "10031");
                Card shield = D5611PutPlay(g, g.Active, "50042");
                Card ally = D5611PutPlay(g, g.Active, "01011");
                ally.MaxHp = 20;
                int before = g.Villain.Damage;
                bool armorOffered = false;
                ui.Chooser = p =>
                {
                    if (PromptOffers(p, "10031", "정전기 갑옷")) armorOffered = true;
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int a = p.Options.FindIndex(o => (o.Tag as string) == "ally");
                        if (a >= 0) return a;
                    }
                    int allyPick = p.Options.FindIndex(o => o.Tag == ally);
                    if (allyPick >= 0) return allyPick;
                    return Decline(p);
                };
                g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
                Check(!armorOffered && g.Villain.Damage == before && g.Play.Contains(shield),
                    "10031/50042: 동료 방어면 전자기 방패·정전기 갑옷 제시 없음",
                    g.Villain.Damage.ToString());
            }

            Section("결정6 — 크루 동료 대상 공격 부스트 덱");
            {
                // 10028 타이탄들의 충돌: 비활성 크루 빌런이 동료를 공격하면
                // 부스트는 그 빌런 전용 덱에서 받는다.
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hlk", 61311);
                g.Form = Form.Hero; g.Hand.Clear(); g.Minions.Clear();
                Card prevActive = g.Villain;
                Card attacker = g.CrewVillains.First(v => v != prevActive);
                int attackerIdx = g.CrewVillains.IndexOf(attacker);
                attacker.TempAtk += 10;
                Card ally = D5611PutPlay(g, g.Active, "01011");
                ally.MaxHp = 30; ally.TempAtk += 10;
                Card marker = g.NewCard("01153"); marker.Zone = Zone.EncounterDeck;
                g.WithCrewDeck(attackerIdx, () => g.EncounterDeck.Insert(0, marker));
                Card activeMarker = g.NewCard("01154"); activeMarker.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, activeMarker);
                ui.Chooser = Decline;
                Card clash = g.NewCard("10028"); clash.Zone = Zone.Play;
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave1BTreachery_10028()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), clash);
                bool markerInAttackerDiscard = false;
                g.WithCrewDeck(attackerIdx,
                    () => markerInAttackerDiscard = g.EncounterDiscard.Contains(marker));
                Check(ally.Damage > 0 && markerInAttackerDiscard &&
                      g.EncounterDeck.Contains(activeMarker) && g.Villain == prevActive,
                    "10028(크루): 동료 대상 부스트는 공격자 빌런 전용 덱에서 받는다",
                    "allyDmg=" + ally.Damage + " markerDiscard=" + markerInAttackerDiscard);
            }
            {
                // 10015 정면 승부: 비활성 크루 빌런이 히어로를 공격해도 전용 덱 부스트.
                Game g = NewSetup(ui, "wrecking_crew", Difficulty.Normal, "", "hlk", 61312);
                g.Form = Form.Hero; g.Minions.Clear();
                Card prevActive = g.Villain;
                Card attacker = g.CrewVillains.First(v => v != prevActive);
                int attackerIdx = g.CrewVillains.IndexOf(attacker);
                Card marker = g.NewCard("01153"); marker.Zone = Zone.EncounterDeck;
                g.WithCrewDeck(attackerIdx, () => g.EncounterDeck.Insert(0, marker));
                Card activeMarker = g.NewCard("01154"); activeMarker.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, activeMarker);
                Card face = GiveCard(g, "10015");
                int identityBefore = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == attacker);
                    if (p.Title.Contains("정면 승부") && i >= 0) return i;
                    return Decline(p);
                };
                g.PlayCard(face);
                bool markerInAttackerDiscard = false;
                g.WithCrewDeck(attackerIdx,
                    () => markerInAttackerDiscard = g.EncounterDiscard.Contains(marker));
                Check(g.Identity.Damage > identityBefore && attacker.Damage >= 5 &&
                      markerInAttackerDiscard && g.EncounterDeck.Contains(activeMarker) &&
                      g.Villain == prevActive,
                    "10015(크루): 비활성 빌런 공격 부스트는 그 빌런 전용 덱에서 받는다",
                    "idDmg=" + g.Identity.Damage + " atkDmg=" + attacker.Damage);
            }

            Section("결정11 — 비틀 격파 플레이어·자원 요청");
            {
                // 요청 수락 — 격파 플레이어에게 육체 자원이 없어도 상대 확인 후 대납.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 61321);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    using (g.As(p)) g.Form = Form.Hero;
                    p.Hand.Clear(); p.Play.Clear();
                }
                g.Minions.Clear();
                Card phys = D5611GiveHand(g, p1, "01090");
                Card beetle = g.NewCard("13028");
                beetle.Zone = Zone.Play; beetle.MaxHp = 1; beetle.EngagedWith = p0;
                g.Minions.Add(beetle);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("자원 요청")) return 0;
                    int i = p.Options.FindIndex(o => o.Label.Contains("자원 요청"));
                    if (i >= 0) return i;
                    return Decline(p);
                };
                using (g.As(p0)) g.DefeatMinion(beetle);
                ChoicePrompt beetlePrompt = ui.Prompts.FirstOrDefault(p => p.Title == "비틀");
                ChoicePrompt confirmPrompt = ui.Prompts.FirstOrDefault(p => p.Title.Contains("자원 요청"));
                Check(g.EncounterDiscard.Contains(beetle) && !g.EncounterDeck.Contains(beetle) &&
                      p1.Discard.Contains(phys) && !p1.Hand.Contains(phys),
                    "13028: 자원 요청 수락 시 상대 손패 육체 자원으로 지불하고 격파 확정");
                Check(beetlePrompt != null && beetlePrompt.PlayerIndex == p0.Index &&
                      confirmPrompt != null && confirmPrompt.PlayerIndex == p1.Index,
                    "13028: 선택 창은 격파 플레이어, 확인 창은 요청받은 플레이어 기준",
                    (beetlePrompt?.PlayerIndex.ToString() ?? "-") + "/" +
                    (confirmPrompt?.PlayerIndex.ToString() ?? "-"));
            }
            {
                // 요청 거절 → 격파 플레이어 선택으로 복귀 → 자기 자원으로 지불.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 61322);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    using (g.As(p)) g.Form = Form.Hero;
                    p.Hand.Clear(); p.Play.Clear();
                }
                g.Minions.Clear();
                Card ownPhys = D5611GiveHand(g, p0, "01090");
                Card partnerPhys = D5611GiveHand(g, p1, "01090");
                Card beetle = g.NewCard("13028");
                beetle.Zone = Zone.Play; beetle.MaxHp = 1; beetle.EngagedWith = p0;
                g.Minions.Add(beetle);
                int beetlePrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("자원 요청")) return -1;   // 거절
                    if (p.Title == "비틀")
                    {
                        beetlePrompts++;
                        if (beetlePrompts == 1)
                        {
                            int i = p.Options.FindIndex(o => o.Label.Contains("자원 요청"));
                            if (i >= 0) return i;
                        }
                        int own = p.Options.FindIndex(o => o.Label.Contains("소모한다"));
                        if (own >= 0) return own;
                    }
                    return Decline(p);
                };
                using (g.As(p0)) g.DefeatMinion(beetle);
                Check(beetlePrompts == 2 && g.EncounterDiscard.Contains(beetle) &&
                      p0.Discard.Contains(ownPhys) && p1.Hand.Contains(partnerPhys),
                    "13028: 요청 거절 시 선택으로 돌아가 자기 자원으로 지불",
                    "prompts=" + beetlePrompts);
            }
            {
                // 요청 거절 → 섞기 선택.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 61323);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    using (g.As(p)) g.Form = Form.Hero;
                    p.Hand.Clear(); p.Play.Clear();
                }
                g.Minions.Clear();
                Card ownPhys = D5611GiveHand(g, p0, "01090");
                Card partnerPhys = D5611GiveHand(g, p1, "01090");
                Card beetle = g.NewCard("13028");
                beetle.Zone = Zone.Play; beetle.MaxHp = 1; beetle.EngagedWith = p0;
                g.Minions.Add(beetle);
                int beetlePrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("자원 요청")) return -1;   // 거절
                    if (p.Title == "비틀")
                    {
                        beetlePrompts++;
                        if (beetlePrompts == 1)
                        {
                            int i = p.Options.FindIndex(o => o.Label.Contains("자원 요청"));
                            if (i >= 0) return i;
                        }
                        return -1;   // 섞어 넣는다
                    }
                    return Decline(p);
                };
                using (g.As(p0)) g.DefeatMinion(beetle);
                Check(beetlePrompts == 2 && g.EncounterDeck.Contains(beetle) &&
                      p0.Hand.Contains(ownPhys) && p1.Hand.Contains(partnerPhys),
                    "13028: 요청 거절 뒤 섞기를 고르면 조우 덱에 섞고 자원은 남는다",
                    "prompts=" + beetlePrompts);
            }
            {
                // 격파 플레이어 기준 — Active가 아닌 플레이어가 격파하면 그 플레이어가 고른다.
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 61324);
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                foreach (PlayerState p in g.Players)
                {
                    using (g.As(p)) g.Form = Form.Hero;
                    p.Hand.Clear(); p.Play.Clear();
                }
                g.Minions.Clear();
                g.ActiveIndex = p0.Index;
                Card phys = D5611GiveHand(g, p0, "01090");
                Card beetle = g.NewCard("13028");
                beetle.Zone = Zone.Play; beetle.MaxHp = 1; beetle.EngagedWith = p1;
                g.Minions.Add(beetle);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("자원 요청")) return 0;
                    int i = p.Options.FindIndex(o => o.Label.Contains("자원 요청"));
                    if (i >= 0) return i;
                    return Decline(p);
                };
                using (g.As(p1)) g.DefeatMinion(beetle);
                ChoicePrompt beetlePrompt = ui.Prompts.FirstOrDefault(p => p.Title == "비틀");
                ChoicePrompt confirmPrompt = ui.Prompts.FirstOrDefault(p => p.Title.Contains("자원 요청"));
                Check(g.EncounterDiscard.Contains(beetle) && p0.Discard.Contains(phys) &&
                      beetlePrompt != null && beetlePrompt.PlayerIndex == p1.Index &&
                      confirmPrompt != null && confirmPrompt.PlayerIndex == p0.Index,
                    "13028: Active가 아닌 격파 플레이어 기준으로 선택·요청한다",
                    (beetlePrompt?.PlayerIndex.ToString() ?? "-") + "/" +
                    (confirmPrompt?.PlayerIndex.ToString() ?? "-"));
            }

            ui.PayOverride = null; ui.OptionalDiscardChooser = null;
        }
    }
}
