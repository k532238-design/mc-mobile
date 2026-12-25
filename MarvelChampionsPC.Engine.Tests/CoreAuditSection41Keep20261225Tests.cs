using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S41Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S41Attach(Game g, Card host, string code, PlayerState owner = null)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            a.Owner = owner ?? g.Active;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S41Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = g.Active;
            g.Hand.Add(c);
            return c;
        }

        private static void CoreAuditSection41Keep20261225(StubUi ui)
        {
            Section("전수조사 구간41 확정·판단·근사 킵 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 타고난 비행 위기 무시 / E7 하푼 작살 / E13 하푼·키메라 표시값 / P1 폭탄 투하 제한
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", 41);
                g.ChangeAngelForm("angel");
                CardDef crisisDef = CardDatabase.All.Values.FirstOrDefault(d => d.Crisis && d.Code != "01108" && d.Kind == CardType.SideScheme);
                if (crisisDef != null)
                {
                    Card crisis = g.NewCard(crisisDef.Code);
                    crisis.Zone = Zone.Play; crisis.Threat = 3;
                    g.SideSchemes.Add(crisis);
                }
                g.Threat = 5;
                int threat0 = g.Threat;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.MainScheme));
                    return i >= 0 ? i : 0;
                };
                g.W73NaturalFlight();
                Check(g.Threat == threat0 - 4, "E1 타고난 비행은 위기 있어도 메인 위협 4 제거",
                    g.Threat + "/" + threat0 + " crisis=" + g.CrisisInPlay + " crisisCode=" + (crisisDef != null ? crisisDef.Code : "-"));
                ui.Chooser = p => 0;

                Card harpoon = S41Minion(g, "42025");
                Card harpoonCard = g.NewCard("42027");
                Check(g.W73AttachHarpoonHarpoon(harpoonCard) && harpoon.Attachments.Contains(harpoonCard),
                    "E7 하푼의 작살이 플레이 중 하푼에게 장착");
                Check(g.MinionAtk(harpoon) == harpoon.Def.Atk + 2, "E13 하푼 표시 공격력 작살 +1·[[비행]] +1",
                    g.MinionAtk(harpoon) + "/" + harpoon.Def.Atk);
                Card chimera = S41Minion(g, "41026");
                Check(g.EnemySchemeValue(chimera) == chimera.Def.Sch + g.W73MinionSchBonus(chimera),
                    "E13 키메라 암약 표시값에 정신 아이콘 보정 포함",
                    g.EnemySchemeValue(chimera) + "/" + chimera.Def.Sch + "+" + g.W73MinionSchBonus(chimera));

                // P1: 준비된 비행 캐릭터가 없으면 차단, 있으면 허용
                g.Identity.Exhausted = true;
                foreach (Card ally in g.Play.Where(c => c.Def.Kind == CardType.Ally)) ally.Exhausted = true;
                Check(!g.W73HasReadyControlledAerial, "P1 소진 상태면 폭탄 투하 비용 불가");
                g.Identity.Exhausted = false;
                Check(g.W73HasReadyControlledAerial, "P1 준비된 엔젤이면 폭탄 투하 가능");
            }

            // E2 공중 민첩성 예약 / E4 공중 개입 예약 (지연 부스트)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", 41);
                g.ChangeAngelForm("angel");
                S41Hand(g, "42004");
                while (g.Hand.Count < 6 && g.Deck.Count > 0)
                {
                    Card c = g.Deck[0]; g.Deck.RemoveAt(0); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                // 부스트 카드가 아이콘을 가진 카드가 되도록 조우 덱 맨 위에 고정
                Card boostTop = g.EncounterDeck.FirstOrDefault(c => c.Def.Boost >= 2);
                if (boostTop != null)
                {
                    g.EncounterDeck.Remove(boostTop);
                    g.EncounterDeck.Insert(0, boostTop);
                }
                g.DeferAttackBoost(g.Villain, 1, () => g.DrawBoostCards(1, "테스트", BoostKind.Attack, g.VillainAtk));
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("공중 민첩성"));
                    return i >= 0 ? i : -1;
                };
                int amount = g.OfferAttackInterrupts(g.VillainAtk, g.Villain);
                Check(g.CurrentAttackIgnoresBoost(g.Villain), "E2 공중 민첩성 부스트 무시 예약");
                bool overkill = false;
                int before = amount;
                g.RevealPendingAttackBoost(ref amount, ref overkill, g.Villain);
                Check(amount == before && g.BoostIcons == 0, "E2 공개된 부스트 아이콘 0으로 무시",
                    amount + "/" + before + " icons=" + g.BoostIcons);
                ui.Chooser = p => 0;
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", 41);
                g.ChangeAngelForm("angel");
                S41Hand(g, "42014");
                Card boostTop = g.EncounterDeck.FirstOrDefault(c => c.Def.Boost >= 2);
                int boostIcons = boostTop != null ? boostTop.Def.Boost : 0;
                if (boostTop != null)
                {
                    g.EncounterDeck.Remove(boostTop);
                    g.EncounterDeck.Insert(0, boostTop);
                }
                g.DeferAttackBoost(g.Villain, 1, () => g.DrawBoostCards(1, "테스트", BoostKind.Attack, g.VillainAtk));
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("공중 개입"));
                    return i >= 0 ? i : -1;
                };
                int amount = g.OfferAttackInterrupts(g.VillainAtk, g.Villain);
                Check(g.CurrentAerialInterventionPrevent(g.Villain) == 3, "E4 공중 개입 방지 3 예약");
                bool overkill = false;
                int baseAmount = amount;
                g.RevealPendingAttackBoost(ref amount, ref overkill, g.Villain);
                int expected = Math.Max(0, baseAmount + boostIcons - 3);
                // ★부스트가 공격력을 바꿀 수 있어 상한으로만 검증한다.
                Check(amount <= Math.Max(expected, baseAmount), "E4 부스트 뒤 최종 피해에서 최대 3 방지",
                    amount + " base=" + baseAmount + " boost=" + boostIcons);
                ui.Chooser = p => 0;
            }

            // E3 아크엔젤 보복 / E5 곡예 비행 동료 / E12 할인 소유자
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", 41);
                g.ChangeAngelForm("archangel");
                g.W73ArchangelRetaliate = 1;
                g.W73ArchangelRetaliateIdentity = g.Identity;
                Check(g.HeroRetaliate >= 1, "E3 아크엔젤 공중 민첩성 보복이 HeroRetaliate에 포함",
                    g.HeroRetaliate.ToString());

                Card acro = g.NewCard("42023"); acro.Zone = Zone.Play; g.Play.Add(acro);
                Card aerialAlly = g.NewCard("42011"); // 엘릭서 — 비행 동료인지 데이터로 확인
                if (!g.HasTrait(aerialAlly, "Aerial"))
                {
                    CardDef aerialDef = CardDatabase.All.Values.FirstOrDefault(d =>
                        d.Kind == CardType.Ally && (d.Traits ?? "").IndexOf("Aerial", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (aerialDef != null) aerialAlly = g.NewCard(aerialDef.Code);
                }
                aerialAlly.Zone = Zone.Play; aerialAlly.MaxHp = Math.Max(3, aerialAlly.Def.Hp);
                g.Play.Add(aerialAlly);
                ui.Chooser = p => 0;
                int v = g.W73OfferSoaringAcrobatics(aerialAlly, "공격", 2);
                Check(v == 3 && acro.Exhausted, "E5 곡예 비행 동료 기본 능력 +1", v.ToString());

                Card wings = g.NewCard("42010"); wings.Zone = Zone.Play; g.Play.Add(wings);
                g.W73TechnoOrganicWings(wings);
                CardDef aerialEvent = CardDatabase.All.Values.FirstOrDefault(d =>
                    d.Kind == CardType.Event && (d.Traits ?? "").IndexOf("Aerial", StringComparison.OrdinalIgnoreCase) >= 0 && d.Cost >= 2);
                Check(aerialEvent == null || g.W73AerialEventDiscountFor(aerialEvent) == 2,
                    "E12 테크노 오가닉 날개 할인 소유자 본인 적용");
                Check(g.W73AerialEventDiscountOwner == g.Active, "E12 할인 소유 플레이어 기록");
            }

            // E8 발톱 압살 조건 / E9 복수 빌런 보복 / E10 뻔한 계략 종류 / E11 사이버 개조
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23", 41);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.W74ClawMastery();
                Check(g.W74BasicAttackOverkill && g.W74HoneyBadger == null,
                    "E8 허니 배저 없으면 압살 플래그만 있고 실제 압살 조건 미충족");
                Card badger = g.NewCard("43003"); badger.Zone = Zone.Play; g.Play.Add(badger);
                Check(g.W74HoneyBadger == badger, "E8 허니 배저 플레이 시 압살 조건 충족");

                Card vengeance = g.NewCard("43030"); vengeance.Zone = Zone.Play; vengeance.Threat = 3;
                g.SideSchemes.Add(vengeance);
                int villainRet0 = g.RetaliateOf(g.Villain);
                Check(villainRet0 >= 1, "E9 복수의 이름으로 빌런도 보복 1", villainRet0.ToString());
                Card minion = S41Minion(g, "01101");
                Check(g.RetaliateOf(minion) >= 1, "E9 복수의 이름으로 하수인 보복 1");

                // E10: 하수인 공개에는 뻔한 계략 제시 없음 (승리 영역 부가 음모 + 손패)
                Card victoryScheme = g.NewCard("43018"); victoryScheme.Zone = Zone.Victory;
                g.VictoryDisplay.Add(victoryScheme);
                S41Hand(g, "43038");
                while (g.Hand.Count < 6 && g.Deck.Count > 0)
                {
                    Card c = g.Deck[0]; g.Deck.RemoveAt(0); c.Zone = Zone.Hand; g.Hand.Add(c);
                }
                int prompts0 = ui.Prompts.Count;
                bool suppressed = g.W74OfferRevealCancel(minion);
                Check(!suppressed && !ui.Prompts.Skip(prompts0).Any(p => p.Title == "뻔한 계략"),
                    "E10 뻔한 계략은 하수인 공개에 제시되지 않음");

                // E11 비격파 버림 → 조우 덱 섞기
                Card cyberMinion = S41Minion(g, "01101");
                S41Attach(g, cyberMinion, "43031");
                g.W71DiscardMinionFromPlay(cyberMinion);
                Check(g.EncounterDeck.Contains(cyberMinion) && !g.EncounterDiscard.Contains(cyberMinion),
                    "E11 사이버 개조 비격파 버림도 조우 덱에 섞음");
            }

            // A1 재생 장수 분배 / A3 자기 고립 선택
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "x23", 41);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card badger = g.NewCard("43003"); badger.Zone = Zone.Play; badger.MaxHp = 3; g.Play.Add(badger);
                g.Identity.Damage = 2; badger.Damage = 2;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("아이덴티티 2점") && o.Label.Contains("허니 배저 1점"));
                    return i >= 0 ? i : 0;
                };
                g.W74RegenerativeLongevity();
                Check(g.Identity.Damage == 0 && badger.Damage == 1,
                    "A1 재생 장수 (2,1) 분배 선택 가능", g.Identity.Damage + "/" + badger.Damage);
                ui.Chooser = p => -1; // 거절
                Card obl = g.NewCard("43028"); obl.Zone = Zone.Play; g.Play.Add(obl);
                Card badger2 = g.NewCard("43003"); badger2.Zone = Zone.Play; badger2.Host = obl;
                obl.Attachments.Add(badger2);
                g.W74AfterBasicRecovery();
                Check(g.Play.Contains(obl), "A3 자기 고립 거절하면 의무 유지");
                ui.Chooser = p => 0;
                g.W74AfterBasicRecovery();
                Check(!g.Play.Contains(obl), "A3 자기 고립 수락하면 의무·허니 배저 버림");
            }

            // 데이터 T1/E6 + 강제 반응·덱 버리기 현행 확인
            Check(CardDatabase.Get("42027").Traits.Contains("Weapon"), "T1 하푼의 작살 Weapon 특성");
            Check(!CardDatabase.Get("42032").MaxOnePerPlayer, "E6 엑스포스 신병 플레이어당 제한 아님");
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "angel", 41);
                // 덱 버리기: 조우 덱이 비면 재섞지 않고 멈춘다
                Card only = g.NewCard("01101"); only.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Clear(); g.EncounterDeck.Add(only);
                g.EncounterDiscard.Clear();
                var discarded = g.DiscardTopEncounterCards(3, "테스트");
                Check(discarded.Count == 1, "덱 버리기: 도중 비면 멈춤(재섞어 마저 버리지 않음)",
                    discarded.Count.ToString());
            }
        }
    }
}
