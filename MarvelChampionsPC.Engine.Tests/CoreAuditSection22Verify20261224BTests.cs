using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 22 재검수 구멍 수정 묶음 B (2026-12-24).
    /// E6/P1 부스트 취소 게임 단위화 · 추가/교체 부스트 난입 창 · 운도 실력 ★ 보정 되돌림
    /// E7 함께 맞선다 한 공격 한 번 · E8 노웨어 중첩/플레이한 플레이어 · P4 턴 시작 소유자 기준.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection22Verify20261224B(StubUi ui)
        {
            Section("전수조사 구간22 재검수 묶음 B (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── E6/P1: 취소 집합이 게임 단위라 교차 방어로 Active가 바뀌어도 유지되고,
            //    활성화(부스트 해결)가 끝나면 정리된다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "spider-man", 22);
                BothHeroes(g);
                foreach (Card c in g.Players[0].Hand.ToList()) g.Players[0].Hand.Remove(c);
                foreach (Card c in g.Players[1].Hand.ToList()) g.Players[1].Hand.Remove(c);
                Card wraith = PutPlayFor(g, g.Players[1], "22012");
                Card up = PutPlayFor(g, g.Players[0], "22032");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card laser = g.NewCard("23031"); laser.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(laser);
                ui.Chooser = p =>
                {
                    int offer = p.Options.FindIndex(o =>
                        (o.Tag is ReactionOffer ro && ro.Code == "22012") ||
                        (o.Data is ReactionOffer rd && rd.Code == "22012"));
                    return offer >= 0 ? offer : (p.Cancelable ? -1 : 0);
                };
                g.ActiveIndex = 0;
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(g.BoostAbilityCanceled(laser) && icons == laser.Def.Boost,
                    "E6/P1 레이스 취소·인쇄 아이콘 유지", icons.ToString());
                g.ActiveIndex = 1;   // 교차 방어로 Active가 바뀐 상황
                Check(g.BoostAbilityCanceled(laser),
                    "E6/P1 Active가 바뀌어도 레이스 취소 유지");
                g.ResolveBoostEffects(true);
                Check(g.Players[0].Play.Contains(up) && !g.BoostAbilityCanceled(laser),
                    "E6/P1 취소된 ★는 해결 안 되고, 해결 뒤 취소 상태 정리");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E6/P1: 중첩 활성화에서도 바깥 취소가 스냅샷으로 복원된다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card laser = g.NewCard("23031"); laser.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(laser);
                Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
                int wraithPrompts = 0;
                ui.Chooser = p =>
                {
                    int offer = p.Options.FindIndex(o =>
                        (o.Tag is ReactionOffer ro && ro.Code == "22012") ||
                        (o.Data is ReactionOffer rd && rd.Code == "22012"));
                    if (offer >= 0) { wraithPrompts++; return wraithPrompts == 1 ? offer : -1; }
                    return p.Cancelable ? -1 : 0;
                };
                g.DrawBoostCards(1, "바깥", BoostKind.Attack, 0, g.Villain);
                Check(g.BoostAbilityCanceled(laser), "E6/P1 바깥 활성화 레이스 취소");
                wraith.Exhausted = false;
                g.DrawBoostCards(1, "안쪽", BoostKind.Attack, 0, g.Villain);   // 중첩 활성화
                Check(!g.BoostAbilityCanceled(laser) && g.BoostCards.Contains(dealer),
                    "E6/P1 안쪽 활성화에서는 바깥 취소가 보이지 않음");
                g.ResolveBoostEffects(true);   // 안쪽 해결 → 바깥 상태 복원
                Check(g.BoostAbilityCanceled(laser) && g.BoostCards.Contains(laser),
                    "E6/P1 안쪽 해결 뒤 바깥 취소·부스트 카드 복원");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P1: ★로 추가된 부스트 카드에도 레이스 창이 열린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card fury = g.NewCard("01164"); fury.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(fury);
                Card laser = g.NewCard("23031"); laser.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(laser);
                int wraithPrompts = 0;
                ui.Chooser = p =>
                {
                    int offer = p.Options.FindIndex(o =>
                        (o.Tag is ReactionOffer ro && ro.Code == "22012") ||
                        (o.Data is ReactionOffer rd && rd.Code == "22012"));
                    if (offer >= 0) { wraithPrompts++; return wraithPrompts == 1 ? -1 : offer; }
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(wraithPrompts == 2 && g.BoostCards.Count == 2 && g.BoostAbilityCanceled(laser),
                    "P1 ★추가 부스트 카드에도 레이스 창 제시·취소",
                    "prompts=" + wraithPrompts + " cards=" + g.BoostCards.Count);
                Check(icons == fury.Def.Boost + laser.Def.Boost,
                    "P1 추가 카드 취소해도 인쇄 아이콘 유지", icons.ToString());
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P1: 베티 교체 카드에도 창이 열리고, 교체 카드가 추가 부스트 ★면 더 뽑는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                Card betty = g.NewCard("60154"); betty.Zone = Zone.Play; betty.Counters = 2; g.Play.Add(betty);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
                Card fury = g.NewCard("01164"); fury.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(fury);
                Card laser = g.NewCard("23031"); laser.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(laser);
                int wraithPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "베티 브랜트") return 0;
                    int offer = p.Options.FindIndex(o =>
                        (o.Tag is ReactionOffer ro && ro.Code == "22012") ||
                        (o.Data is ReactionOffer rd && rd.Code == "22012"));
                    if (offer >= 0) { wraithPrompts++; return wraithPrompts >= 3 ? offer : -1; }
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(g.EncounterDiscard.Contains(dealer) && g.BoostCards.Contains(fury) &&
                      g.BoostCards.Contains(laser) && g.BoostAbilityCanceled(laser),
                    "P1 베티 교체 카드가 추가 부스트 ★면 더 뽑고 그 카드도 취소 가능",
                    "prompts=" + wraithPrompts + " cards=" + string.Join(",", g.BoostCards.Select(c => c.Def.Code)));
                Check(icons == fury.Def.Boost + laser.Def.Boost,
                    "P1 베티 교체 뒤에도 인쇄 아이콘 유지", icons.ToString());
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P1: 운도 실력(40047)은 ★ 아이콘 보정(GMW +3)까지 되돌리고 취소 기록을 남긴다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card lucky = g.NewCard("40047"); lucky.Zone = Zone.Play; g.Play.Add(lucky);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card captain = g.NewCard("16133"); captain.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(captain);
                Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
                ui.Chooser = p => p.Title == "운도 실력" ? 0 : (p.Cancelable ? -1 : 0);
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(icons == 0 && g.BoostAbilityCanceled(captain) && lucky.Exhausted,
                    "P1 운도 실력 — GMW +3 보정까지 되돌리고 취소 기록",
                    "icons=" + icons + " canceled=" + g.BoostAbilityCanceled(captain));
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                // 아이콘 보정(56127 정밀 타격 플레이어마다 +1)도 되돌린다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card lucky = g.NewCard("40047"); lucky.Zone = Zone.Play; g.Play.Add(lucky);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card strike = g.NewCard("56127"); strike.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(strike);
                Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
                ui.Chooser = p => p.Title == "운도 실력" ? 0 : (p.Cancelable ? -1 : 0);
                int icons = g.DrawBoostCards(1, "테스트", BoostKind.Attack, 0, g.Villain);
                Check(icons == 0 && g.BoostAbilityCanceled(strike),
                    "P1 운도 실력 — 아이콘 보정까지 되돌림", "icons=" + icons);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E7: 함께 맞선다는 한 공격 한 번 기회(방어선언 전 + 동료 피해 시점 이중 제시 없음).
            foreach (bool accept in new[] { true, false })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("22012"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Card defender = g.NewCard("21053"); defender.Zone = Zone.Play; defender.MaxHp = 10; g.Play.Add(defender);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return accept ? si : -1; }
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "ally" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    if (p.Title != null && p.Title.Contains("함께 맞선다 —")) return 0;
                    int di = p.Options.FindIndex(o => ReferenceEquals(o.Tag, defender));
                    if (di >= 0) return di;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                if (accept)
                    Check(standPrompts == 1 && defender.Damage == 0 && g.Villain.Damage == vhp + 3,
                        "E7 동료 방어 — 함께 맞선다 한 번만 제시·방지·반사",
                        "prompts=" + standPrompts);
                else
                    Check(standPrompts == 1 && defender.Damage == 3 && g.Villain.Damage == vhp,
                        "E7 동료 방어 — 거절하면 재제시 없이 피해 적용",
                        "prompts=" + standPrompts + " defenderDmg=" + defender.Damage + " av=" + avenger.Damage + "/" + avenger.Exhausted + " gu=" + guardian.Damage + "/" + guardian.Exhausted + " defEx=" + defender.Exhausted + " id=" + g.Identity.Damage + " hand=" + g.Hand.Count);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E7: 몰록 대신 받기에도 제시된다.
            {
                Game g = NewSetup(ui, "morlock_siege", Difficulty.Normal, "military_grade", "cable", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Card morlock = g.NewCard("40079"); morlock.Zone = Zone.Play; morlock.MaxHp = morlock.Def.Hp;
                morlock.Owner = g.Active; g.Play.Add(morlock);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return si; }
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    if (p.Title != null && p.Title.Contains("함께 맞선다 —")) return 0;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(standPrompts == 1 && morlock.Damage == 0 && g.Villain.Damage == vhp + 3,
                    "E7 몰록 대신 받기에도 함께 맞선다 제시·방지·반사",
                    "prompts=" + standPrompts + " morlockDmg=" + morlock.Damage);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E7: 로버트 켈리 대신 받기에도 제시된다.
            {
                Game g = NewSetup(ui, "sabretooth", Difficulty.Normal, "brotherhood", "colossus", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.W6FindTheSenatorDefeated(g.W6FindSide("32065a"));
                Card kelly = g.W6RobertKelly;
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return si; }
                    if (p.Mode == ChoiceMode.Defense)
                    {
                        int i = p.Options.FindIndex(o => (o.Tag as string) == "none" && o.Enabled);
                        if (i >= 0) return i;
                    }
                    if (p.Title != null && p.Title.Contains("함께 맞선다 —")) return 0;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                int kellyDmg = kelly.Damage;
                g.AttackPlayer(3, false, false, "테스트", true, g.Villain);
                Check(standPrompts == 1 && kelly.Damage == kellyDmg && g.Villain.Damage == vhp + 3,
                    "E7 로버트 켈리 대신 받기에도 함께 맞선다 제시·방지·반사",
                    "prompts=" + standPrompts + " kellyDmg=" + kelly.Damage);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E7: 간접 공격 배정으로 동료가 피해받을 때도 제시되고, 거절하면 끝이다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Card defender = g.NewCard("01020"); defender.Zone = Zone.Play; defender.MaxHp = defender.Def.Hp; g.Play.Add(defender);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return si; }
                    if (p.Title != null && p.Title.Contains("함께 맞선다 —")) return 0;
                    int di = p.Options.FindIndex(o => ReferenceEquals(o.Tag, defender));
                    if (di >= 0) return di;
                    return p.Cancelable ? -1 : 0;
                };
                int vhp = g.Villain.Damage;
                g.AssignIndirectAttackDamage(3, "테스트 간접 공격", g.Villain);
                Check(standPrompts == 1 && defender.Damage == 0 && g.Villain.Damage == vhp + 3,
                    "E7 간접 공격 배정 동료 피해에도 함께 맞선다 제시·방지·반사",
                    "prompts=" + standPrompts + " defenderDmg=" + defender.Damage + " av=" + avenger.Damage + "/" + avenger.Exhausted + " gu=" + guardian.Damage + "/" + guardian.Exhausted + " defEx=" + defender.Exhausted + " id=" + g.Identity.Damage + " hand=" + g.Hand.Count);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
            {
                // 나눠 배정해도 거절하면 두 번째 피해자에게 재제시하지 않는다.
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                Card avenger = g.NewCard("04020"); avenger.Zone = Zone.Play; avenger.MaxHp = avenger.Def.Hp; g.Play.Add(avenger);
                Card guardian = g.NewCard("21053"); guardian.Zone = Zone.Play; guardian.MaxHp = guardian.Def.Hp; g.Play.Add(guardian);
                Card defender = g.NewCard("01020"); defender.Zone = Zone.Play; defender.MaxHp = defender.Def.Hp; g.Play.Add(defender);
                g.TestAddToHand("23034");
                int standPrompts = 0;
                int assigns = 0;
                ui.Chooser = p =>
                {
                    int si = p.Options.FindIndex(o => (o.Data as ReactionOffer)?.Code == "23034" ||
                                                     (o.Tag as ReactionOffer)?.Code == "23034");
                    if (si >= 0) { standPrompts++; return -1; }
                    if (p.Mode == ChoiceMode.TargetCharacter)
                    {
                        assigns++;
                        Card want = assigns == 1 ? defender : g.Identity;
                        int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, want));
                        if (i >= 0) return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.AssignIndirectAttackDamage(2, "테스트 간접 공격", g.Villain);
                Check(standPrompts == 1 && defender.Damage == 1 && g.Identity.Damage == 1,
                    "E7 간접 공격 나눠 배정 — 거절하면 재제시 없음",
                    "prompts=" + standPrompts + " defender=" + defender.Damage + " identity=" + g.Identity.Damage);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E8: 중첩 플레이에서도 바깥 AllyEnteringByPlay가 복원돼 노웨어 반응이 남는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", 22);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card know = g.NewCard("22021"); know.Zone = Zone.Play; g.Play.Add(know);
                Card cosmo = g.TestAddToHand("22020");
                ui.Chooser = p => p.Title == "노웨어" ? 0 : (p.Cancelable ? -1 : 0);
                g.AllyEnteringByPlay = true;            // 바깥 동료가 플레이되어 들어오는 중
                g.AllyEnteringPlayedBy = g.Active;
                int hand = g.Hand.Count;
                g.PlayCard(cosmo);                       // 안쪽 플레이(중첩)
                Check(know.Exhausted && g.Hand.Count == hand && g.AllyEnteringByPlay &&
                      g.AllyEnteringPlayedBy == g.Active,
                    "E8 노웨어 — 중첩 플레이 뒤에도 바깥 플레이 플래그 복원",
                    "hand " + hand + "→" + g.Hand.Count + " byPlay=" + g.AllyEnteringByPlay);
                know.Exhausted = false;
                Card wraith = g.NewCard("22012"); wraith.Zone = Zone.Play; g.Play.Add(wraith);
                g.Wave4BOnAllyPlayedFor(g.AllyEnteringPlayedBy, wraith);
                Check(know.Exhausted && g.Hand.Count == hand + 1,
                    "E8 노웨어 — 바깥 동료 반응도 그대로 발동");
                g.AllyEnteringByPlay = false;
                g.AllyEnteringPlayedBy = null;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── E8: 뽑는 플레이어는 조종자가 아니라 플레이한 플레이어다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "nebula", "spider-man", 22);
                BothHeroes(g);
                Card know = PutPlayFor(g, g.Players[0], "22021");
                Card wraith = PutPlayFor(g, g.Players[1], "22012");   // 조종자는 P2
                ui.Chooser = p => p.Title == "노웨어" ? 0 : (p.Cancelable ? -1 : 0);
                int hand0 = g.Players[0].Hand.Count;
                int hand1 = g.Players[1].Hand.Count;
                g.ActiveIndex = 1;
                g.AllyEnteringByPlay = true;
                g.AllyEnteringPlayedBy = g.Players[0];   // 플레이한 플레이어는 P1
                g.OnAllyEnter(wraith);
                g.AllyEnteringByPlay = false;
                g.AllyEnteringPlayedBy = null;
                Check(know.Exhausted && g.Players[0].Hand.Count == hand0 + 1 &&
                      g.Players[1].Hand.Count == hand1,
                    "E8 노웨어 — 조종자가 아닌 플레이한 플레이어가 뽑음",
                    "p0 " + hand0 + "→" + g.Players[0].Hand.Count + " p1 " + hand1 + "→" + g.Players[1].Hand.Count);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P4: 퀸젯·울버린·고도 우위는 소유자 자기 턴 시작에 처리된다.
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "war-machine", "nebula", 22);
                BothHeroes(g);
                Card quinjet0 = PutPlayFor(g, g.Players[0], "03019"); quinjet0.Counters = 5;
                Card quinjet1 = PutPlayFor(g, g.Players[1], "03019"); quinjet1.Counters = 0;
                Card wolverine = PutPlayFor(g, g.Players[1], "32041");
                wolverine.MaxHp = wolverine.Def.Hp; wolverine.Damage = 2;
                Card highGround = PutPlayFor(g, g.Players[1], "28027");
                ui.Chooser = p => p.Title == "울버린" ? 0 : (p.Cancelable ? -1 : 0);
                g.ActiveIndex = 0;
                Check(quinjet1.Counters == 0 && wolverine.Damage == 2 &&
                      g.Players[1].Play.Contains(highGround),
                    "P4 다른 플레이어 턴에는 턴 시작 효과 없음");
                g.EndPlayerPhase();   // P1 턴 종료 → P2(네뷸라) 턴 시작
                Check(quinjet1.Counters == 1 && quinjet0.Counters == 5 &&
                      wolverine.Damage == 1 && !g.Players[1].Play.Contains(highGround),
                    "P4 자기 턴 시작에 퀸젯 카운터·울버린 치료·고도 우위 버림",
                    "q0=" + quinjet0.Counters + " q1=" + quinjet1.Counters + " wolv=" + wolverine.Damage);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P4: 1인/첫 턴 소유자도 빌런 단계 뒤 한 번 처리된다(회귀 없음).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.Form = Form.Hero;
                Card quinjet = g.NewCard("03019"); quinjet.Zone = Zone.Play; quinjet.Counters = 0; g.Play.Add(quinjet);
                Card wolverine = g.NewCard("32041"); wolverine.Zone = Zone.Play;
                wolverine.MaxHp = wolverine.Def.Hp; wolverine.Damage = 1; g.Play.Add(wolverine);
                Card highGround = g.NewCard("28027"); highGround.Zone = Zone.Play; g.Play.Add(highGround);
                ui.Chooser = p => p.Title == "울버린" ? 0 : (p.Cancelable ? -1 : 0);
                g.EndOfVillainPhase();
                Check(quinjet.Counters == 1 && wolverine.Damage == 0 && !g.Play.Contains(highGround),
                    "P4 1인 첫 턴 소유자 턴 시작 효과 한 번 처리",
                    "q=" + quinjet.Counters + " wolv=" + wolverine.Damage);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // ── P4: 다가오는 것(45080)도 같은 턴 시작 경로를 탄다.
            {
                Game g = NewSetup(ui, "apocalypse", Difficulty.Normal, "bomb_scare", "spider-man", 22);
                g.Form = Form.Hero;
                if (g.Scenario != null) g.Scenario.Standard3 = true;
                Card coming = g.NewCard("45080"); coming.Zone = Zone.Play; g.Play.Add(coming);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int deck = g.Deck.Count;
                int discard = g.Discard.Count;
                g.PlayerTurnBeginEffects(g.Active);
                Check(g.Deck.Count == deck - 1 && g.Discard.Count == discard + 1,
                    "P4 다가오는 것 — 자기 턴 시작에 덱 위 버림",
                    "deck " + deck + "→" + g.Deck.Count + " discard " + discard + "→" + g.Discard.Count);
            }
        }
    }
}
