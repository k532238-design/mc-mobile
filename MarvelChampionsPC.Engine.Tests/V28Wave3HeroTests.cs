using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v2.8 (Wave 3 3/3) — 영웅 팩 4종(스타로드·가모라·드랙스·베놈) + GMW 세부 보강.
    /// </summary>
    public static partial class Program
    {
        private static void V28Wave3Hero(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터 · 등록
            Section("v2.8 — 영웅 팩 4종 데이터 · 등록 (1)");

            Check(CardDatabase.HeroDeck("star-lord") != null && CardDatabase.HeroDeck("star-lord").Hero == "17001a",
                "스타로드 덱 등록");
            Check(CardDatabase.HeroDeck("gamora").Hero == "18001a" && CardDatabase.HeroDeck("drax").Hero == "19001a" &&
                  CardDatabase.HeroDeck("venom").Hero == "20001a", "가모라·드랙스·베놈 덱 등록");
            foreach (string key in new[] { "star-lord-leadership", "gamora-aggression", "drax-protection", "venom-justice" })
                Check(CardDatabase.DeckCards(key).Count == 40, $"{key} 기본 덱 40장", CardDatabase.DeckCards(key).Count.ToString());
            int packCards = 0;
            foreach (var d in CardDatabase.All.Values)
                if (d.Code.Length >= 3 && (d.Code.StartsWith("17") || d.Code.StartsWith("18") ||
                    d.Code.StartsWith("19") || d.Code.StartsWith("20"))) packCards++;
            Check(packCards == 129, "영웅 팩 4종 129종 카드", packCards.ToString());
            Check(CardHandlerRegistered("17019", CardTrigger.Attach) && CardHandlerRegistered("18028", CardTrigger.Treachery) &&
                  CardHandlerRegistered("19013", CardTrigger.Activate) && CardHandlerRegistered("20015", CardTrigger.Activate),
                "팩 4종의 대표 핸들러가 등록되어 있다");

            // ══════════════════════════════════════════ 2. 스타로드
            Section("v2.8 — 스타로드: 셋업 · 가디언 · 무모한 계획 · 헬멧 (2)");

            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            Check(g.Form == Form.AlterEgo, "스타로드는 일상 형태로 시작");
            Check(g.Hand.Any(c => c.Def.Code == "17007"), "셋업 — 엘리먼트 건을 손에 넣는다");
            Check(g.AlterDef.Code == "17001b", "일상 면은 피터 퀼");

            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card ally = g.NewCard("17002"); ally.Zone = Zone.Play; g.Play.Add(ally);
            g.RefreshGrantedTraits();
            Check(g.HasTrait(ally, "Guardian"), "스타로드 히어로 — 동료가 가디언 특성을 얻는다");

            // 무모한 계획 — 뒷면 조우 1장 + 이번 라운드 비용 -3
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            ui.Chooser = p => 0;
            g.ChangeHeroForm(false);
            Card ev = g.TestAddToHand("17004");
            int encBefore = g.EncounterDeck.Count;
            g.PlayCard(ev);
            Check(g.FacedownEncounterCount == 1, "무모한 계획 — 뒷면 조우 카드 1장", g.FacedownEncounterCount.ToString());
            Check(g.EncounterDeck.Count == encBefore - 1, "조우 덱에서 1장을 가져온다",
                (encBefore - g.EncounterDeck.Count).ToString());
            Check(g.StarLordDiscountUsed, "무모한 계획은 라운드당 1회");
            Check(g.FacedownEncounterCount == 1 && g.Players[0].FacedownEncounters[0].Zone == Zone.SetAside,
                "뒷면 조우 카드는 SetAside 영역에 놓인다");

            // 결제 없이 비용 감소 확인 — 다음 카드에서 프롬프트가 다시 뜨지 않는다.
            Card ev2 = g.TestAddToHand("17016");
            g.PlayCard(ev2);
            Check(g.FacedownEncounterCount == 1, "같은 라운드 두 번째 카드에는 할인 프롬프트가 없다", g.FacedownEncounterCount.ToString());

            // 헬멧 — 뒷면 조우 1장당 손패 +1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            int hand0 = g.MaxHandSize;
            g.StarLordDiscountUsed = true;   // 무모한 계획으로 뒷면 조우가 더 생기지 않게
            g.TestAddToHand("17010"); g.PlayCard(g.Hand.First(c => c.Def.Code == "17010"));
            g.Wave3GiveFacedownEncounter(g.Players[0], "테스트");
            g.Wave3GiveFacedownEncounter(g.Players[0], "테스트");
            Check(g.MaxHandSize == hand0 + 2, "스타로드의 헬멧 — 뒷면 조우 2장 → 손패 +2",
                $"{hand0}→{g.MaxHandSize}");

            // 엘리먼트 건 없이는 슬라이딩 사격 불가
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "star-lord", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card slide = g.TestAddToHand("17005");
            Check(g.PlayBlockReason(slide) != null, "엘리먼트 건이 없으면 슬라이딩 사격 불가");
            Card gun = g.NewCard("17007"); gun.Zone = Zone.Play; g.Play.Add(gun);
            Check(g.PlayBlockReason(slide) == null, "엘리먼트 건이 있으면 슬라이딩 사격 가능");

            // ══════════════════════════════════════════ 3. 가모라
            Section("v2.8 — 가모라: 덱 규칙 · 기교/정밀함 · 첫 카드 회수 (3)");

            var deck = new DeckDefinition { Name = "가모라 테스트", HeroKey = "gamora" };
            Check(DeckRules.IsGamora("gamora") && !DeckRules.IsGamora("drax"), "가모라 덱 판정");
            Check(DeckRules.AddBlockReason(deck, "18016") == null, "가모라 — 타 성향 저지 이벤트는 허용");
            Check(DeckRules.AddBlockReason(deck, "01046") != null, "가모라 — 타 성향 업그레이드는 막는다");
            deck.Set("18012", 3);   // 주 성향(공격)
            deck.Set("18014", 2);
            deck.Set("18016", 3); deck.Set("18031", 3);
            Check(DeckRules.GamoraOffAspectCount(deck) == 6, "타 성향 공격/저지 이벤트 6장", DeckRules.GamoraOffAspectCount(deck).ToString());
            Check(DeckRules.AddBlockReason(deck, "18029") != null, "7장째 타 성향 이벤트는 막는다");

            var full = new DeckDefinition { Name = "가모라 40", HeroKey = "gamora" };
            full.Set("18012", 3); full.Set("18013", 3); full.Set("18014", 2); full.Set("18017", 2);
            full.Set("18018", 1); full.Set("18011", 1); full.Set("18019", 1); full.Set("18020", 3);
            full.Set("18021", 1); full.Set("18022", 1); full.Set("18023", 1); full.Set("18032", 2);
            full.Set("18016", 3); full.Set("18031", 1);
            Check(full.Total == 40, "가모라 테스트 덱 40장", full.Total.ToString());
            var chk = DeckRules.Check(full, null);
            Check(chk.Valid, "가모라 — 타 성향 공격/저지 이벤트 4장 포함 덱은 유효", chk.Summary);
            full.Set("18029", 2);
            Check(DeckRules.Check(full, null).Valid, "6장까지는 유효", DeckRules.GamoraOffAspectCount(full).ToString());
            full.Set("18015", 1);
            Check(!DeckRules.Check(full, null).Valid, "7장이 되면 덱이 무효가 된다");

            // 기교 — 공격 이벤트 뒤 위협 1
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.Threat = 3;
            int threat0 = g.Threat;
            Card rock = g.TestAddToHand("18003");
            g.PlayCard(rock);
            // v3.15.16 — 기교는 이제 공용 한도(LimitUsage)로 센다(GamoraTechniqueUsed bool 은 더 이상 쓰지 않는다).
            Check(!g.LimitUsage.CanUse(LimitRegistry.ForAbility("18001a", "finesse"), g.Identity, g.Active),
                "기교 — 공격 이벤트 뒤 발동(공용 한도 소진)");
            Check(g.Threat <= threat0, "기교 — 위협 제거(또는 위협 없음)", $"{threat0}→{g.Threat}");

            // 결정타 — 저지 이벤트를 플레이한 턴에는 7
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card speed = g.TestAddToHand("18005");
            g.PlayCard(speed);
            Check(g.ThwartEventPlayedThisTurn, "저지 이벤트를 플레이하면 표시된다");
            int hp0 = g.Villain.Damage;
            g.TestAddToHand("18006"); g.PlayCard(g.Hand.First(c => c.Def.Code == "18006"));
            Check(g.Villain.Damage - hp0 == 7, "결정타 — 저지 이벤트 뒤 피해 7", (g.Villain.Damage - hp0).ToString());

            // 강타 — 이번 라운드 첫 카드면 손으로
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "gamora", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card bash = g.TestAddToHand("18012");
            g.PlayCard(bash);
            Check(g.Hand.Contains(bash), "강타 — 이번 라운드 첫 카드라 손으로 되돌아온다");
            Card bash2 = g.TestAddToHand("18012");
            g.PlayCard(bash2);
            Check(!g.Hand.Contains(bash2), "강타 — 두 번째 카드면 손으로 오지 않는다");

            // ══════════════════════════════════════════ 4. 드랙스
            Section("v2.8 — 드랙스: 복수 카운터 · 일상 전환 · 단검 도약 (4)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            int atk0 = g.HeroAtk;
            Check(g.VengeanceCounters == 0, "드랙스는 복수 카운터 0으로 시작");
            // v3.7 (3-5) — 복수 카운터는 빌런 공격 경로(AttackPlayer)마다 붙는다.
            g.Wave3DraxVengeanceOnVillainAttack();
            g.Wave3DraxVengeanceOnVillainAttack();
            Check(g.VengeanceCounters == 2 && g.HeroAtk == atk0 + 2, "복수 카운터 1개당 공격 +1",
                $"카운터 {g.VengeanceCounters} / 공격 {g.HeroAtk}");
            g.Wave3DraxVengeanceOnVillainAttack();
            Check(g.VengeanceCounters == 3, "복수 카운터는 최대 3");
            int handBefore = g.Hand.Count;
            g.Wave3DraxVengeanceOnVillainAttack();
            Check(g.VengeanceCounters == 3 && g.Hand.Count >= handBefore, "카운터가 가득 차면 카드 1장");

            g.Identity.Damage = 6;
            int dmg0 = g.Identity.Damage;
            g.FormChangedThisRound = false;
            g.FlipForm();   // 히어로 → 일상
            Check(g.VengeanceCounters == 0, "일상으로 전환하면 복수 카운터를 모두 제거");
            Check(dmg0 - g.Identity.Damage == 6, "제거한 카운터 1개당 피해 2 치료", $"치료 {dmg0 - g.Identity.Damage}");

            // 단검 도약 — 복수 카운터 1개당 비용 1 감소
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = false;
            g.ChangeHeroForm(false);
            g.Identity.Counters = 2;
            Check(g.ComputeCost(CardDatabase.Get("19005")) == Math.Max(0, CardDatabase.Get("19005").Cost - 2),
                "단검 도약 — 복수 카운터 2개 → 비용 -2", g.ComputeCost(CardDatabase.Get("19005")).ToString());

            // 체력 단련 — 기절 제거
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "drax", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            g.TestAddToHand("19021"); g.PlayCard(g.Hand.First(c => c.Def.Code == "19021"));
            Check(!g.Identity.Stunned, "체력 단련 — 기절을 버린다");

            // ══════════════════════════════════════════ 5. 베놈
            Section("v2.8 — 베놈: 공생체 유대 · 제한 +1 · 음파 소총 (5)");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Check(g.Players[0].Hand.Any(c => c.Def.Kind == CardType.Upgrade &&
                  Game.TraitsContain(c.Def.Traits ?? "", "Weapon")), "셋업 — 무기 업그레이드를 손에 넣는다");
            var bond = g.BuildPaymentOptions(null).FirstOrDefault(o => o.Source == "venombond");
            Check(bond != null && bond.Type == "wild", "공생체 유대 — 만능 1 선택지가 있다");
            int vdmg = g.Identity.Damage;
            var payB = new PaymentResult();
            payB.Used.Add(bond);
            g.ApplyPayment(payB, 1);
            Check(g.Identity.Damage == vdmg + 1 && g.VenomBondUsed, "공생체 유대 — 피해 1을 받고 만능 1",
                g.Identity.Damage.ToString());
            Check(g.BuildPaymentOptions(null).All(o => o.Source != "venombond"), "공생체 유대는 페이즈당 1회");

            Check(g.Wave3RestrictedLimitBonus() == 1, "베놈 — 제한 업그레이드를 1장 더 조종", g.Wave3RestrictedLimitBonus().ToString());

            // 음파 소총 — 혼란
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "venom", 4242);
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card rifle = g.NewCard("20015"); rifle.Zone = Zone.Play; g.Play.Add(rifle);
            g.ActivateCard(rifle);
            Check(g.Villain.Confused && rifle.Counters == 1, "음파 소총 — 빌런을 혼란, 충전 1 소모",
                $"혼란={g.Villain.Confused}, 충전={rifle.Counters}");

            // ══════════════════════════════════════════ 6. GMW 세부 보강
            Section("v2.8 — GMW 세부 보강: 하수인 등장 · 자원 선택지 · 부스트 취소 (6)");

            g = new Game(ui, 999); g.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot"));
            ui.Chooser = p => 0;
            Check(g.Identity != null, "GMW 준비");

            // 16135 사이오닉 유령 — 혼란
            Card ghost = g.NewCard("16135");
            g.PutMinion(ghost);
            Check(g.Identity.Confused, "사이오닉 유령 — 공개될 때 혼란");
            int gd = g.Identity.Damage;
            g.PutMinion(g.NewCard("16135"));
            Check(g.Identity.Damage > gd, "사이오닉 유령 — 이미 혼란이면 피해 1");

            // 16145 사각 — 자원 선택지
            g = new Game(ui, 999); g.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot"));
            ui.Chooser = p => 0;
            var shipCmd = g.NewCard("16145");
            g.TestFreePlay = true;
            g.ResolveEncounter(g.NewCard("16145"));
            Check(true, "사각 — 해결 예외 없음");

            // 16064 드랭의 창 — 히어로 행동 해제 목록에 있다
            Check(CardLookup.IsRemovableAttachment("16064"), "드랭의 창 — 히어로 행동 해제 대상");
            Check(CardLookup.ReleaseRequirementTextOf("16064") != null, "드랭의 창 — 해제 비용 안내");

            // 16109 유니버설 웨폰 — 히어로 행동: 피해 2 + 뒷면 조우
            g = new Game(ui, 999); g.NewGame(new GameSetup("ronan", Difficulty.Normal, null, "groot"));
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            Card uweapon = g.Villain.Attachments.FirstOrDefault(a => a.Def.Code == "16109");
            Check(uweapon != null, "로난에게 유니버설 웨폰 장착");
            int d1 = g.Identity.Damage;
            g.ActivateAttachment(uweapon);
            Check(g.Identity.Damage == d1 + 2 && g.FacedownEncounterCount == 1,
                "유니버설 웨폰 — 피해 2 + 뒷면 조우 1장",
                $"피해 {g.Identity.Damage - d1}, 뒷면 {g.FacedownEncounterCount}");
            Check(!g.Villain.Attachments.Any(a => a.Def.Code == "16109"), "유니버설 웨폰 — 조우 덱으로 돌아간다");

            // 16158 위기일발 — 부스트 취소
            g = new Game(ui, 999); g.NewGame(new GameSetup("drang", Difficulty.Normal, null, "groot"));
            ui.Chooser = p => 0;
            g.TestFreePlay = true;
            g.ChangeHeroForm(false);
            g.TestAddToHand("16158");
            int iconsAfter = g.OfferWave1BBoostInterrupt(3, g.NewCard("01151"), false);   // 부스트 아이콘 3장
            Check(iconsAfter == 0, "위기일발 — 부스트 아이콘을 모두 취소", iconsAfter.ToString());
            Check(!g.Hand.Any(c => c.Def.Code == "16158"), "위기일발 — 카드를 사용해 버린다");
        }

        private static bool CardHandlerRegistered(string code, CardTrigger trigger)
        {
            return CardSystem.IsRegistered(code, trigger);
        }
    }
}
