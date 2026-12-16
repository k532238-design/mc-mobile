using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.16.9 (Wave 8-2) — 에이지 오브 아포칼립스: 비숍 · 매직 · 성향/기본 플레이어 카드.
    /// 실행은 사용자 몫(빌드/테스트 미실행 규칙) — 여기서는 등록·수치·헬퍼 판정만 확인한다.
    /// </summary>
    public static partial class Program
    {
        private static void V3169Wave82(StubUi ui)
        {
            Section("v3.16.9 — 에이지 오브 아포칼립스 플레이어 카드 (비숍 · 매직)");

            string[] must =
            {
                "45001a", "45001b", "45002", "45003", "45004", "45005", "45006", "45007", "45008",
                "45009", "45010", "45011", "45012", "45013", "45014", "45015", "45016", "45017",
                "45018", "45019", "45020", "45021", "45022", "45023", "45024", "45030a", "45030b",
                "45031", "45032", "45033", "45034", "45035", "45036", "45037", "45038", "45039",
                "45040", "45041", "45042", "45043", "45044", "45045", "45046", "45047", "45048",
                "45049", "45050", "45051", "45052",
                "45025", "45026", "45027", "45028", "45029", "45053", "45054", "45055", "45056",
                "45057", "45058",
            };
            int missing = must.Count(c => !CardDatabase.All.ContainsKey(c));
            Check(missing == 0, "에이지 오브 아포칼립스 카드 60면 등록", "없는 코드 " + missing);
            Check(CardDatabase.All.Count >= 3099, "cards.json 총 면수 ≥ 3,099", CardDatabase.All.Count.ToString());

            // 수치 — 비숍
            var bishop = CardDatabase.Get("45001a");
            Check(bishop.Atk == 2 && bishop.Thw == 2 && bishop.Def == 1 && bishop.Hp == 12 && bishop.Hand == 5,
                "비숍 히어로 2/2/1 · HP 12 · 손패 5");
            Check(CardDatabase.Get("45001b").Hand == 6 && CardDatabase.Get("45001b").Rec == 4,
                "루카스 비숍 손패 6 · 회복 4");
            Check(CardDatabase.Get("45010").Kind == CardType.Resource && CardDatabase.Get("45010").Qty == 3,
                "축적된 에너지 = 자원 카드 3장");
            Check(CardDatabase.Get("45004").Restricted && CardDatabase.Get("45034").Restricted,
                "비숍의 소총 · 소울소드 = 제한");

            // 수치 — 매직
            var magik = CardDatabase.Get("45030a");
            Check(magik.Atk == 2 && magik.Thw == 1 && magik.Def == 2 && magik.Hp == 10 && magik.Hand == 5,
                "매직 히어로 2/1/2 · HP 10");
            Check(CardDatabase.Get("45030b").Hand == 6 && CardDatabase.Get("45030b").Rec == 3,
                "일리아나 라스푸틴 손패 6 · 회복 3");

            // 성향·기본
            Check(CardDatabase.Get("45049").DefaultCounters == 3, "스텝퍼드 쿠쿠스 = 사이 카운터 3");
            Check(CardDatabase.Get("45031").ToughOnEntry, "콜로서스 = 강인함");
            Check(CardDatabase.Get("45027").Accel == 1, "시간 통로 = 가속 1");
            Check(CardDatabase.Get("45058").Boost == 0, "림보 쟁탈전 = 부스트 아이콘 0 (★ 능력 표식만, 웨이브8 검수)");
            Check(CardDatabase.Get("45042").Traits.Contains("X-Men") && CardDatabase.Get("45021").Traits.Contains("X-Force"),
                "템퍼스 엑스맨 · 매로우 엑스포스 특성");

            // 영웅 덱·해금
            HeroDeckInfo hb = CardDatabase.HeroDeck("bishop");
            HeroDeckInfo hm = CardDatabase.HeroDeck("magik");
            Check(hb.Key == "bishop" && hb.Obligation == "45025" && hb.NemesisMinion == "45026" && hb.NemesisScheme == "45027",
                "비숍 영웅 덱 = 의무 45025 · 네메시스 45026/45027");
            Check(hm.Key == "magik" && hm.Obligation == "45053" && hm.NemesisMinion == "45054" && hm.NemesisScheme == "45055",
                "매직 영웅 덱 = 의무 45053 · 네메시스 45054/45055");
            Check(CardDatabase.DeckCards("bishop-leadership").Count == 40, "비숍 프리콘 40장",
                CardDatabase.DeckCards("bishop-leadership").Count.ToString());
            Check(CardDatabase.DeckCards("magik-aggression").Count == 40, "매직 프리콘 40장",
                CardDatabase.DeckCards("magik-aggression").Count.ToString());
            Check(CardDatabase.NemesisSet("bishop").Count == 4, "비숍 네메시스 세트 4장",
                CardDatabase.NemesisSet("bishop").Count.ToString());
            Check(CardDatabase.NemesisSet("magik").Count == 5, "매직 네메시스 세트 5장",
                CardDatabase.NemesisSet("magik").Count.ToString());

            var progress = new Progress();
            progress.ResetToDefault();
            Check(!progress.IsHeroUnlocked("bishop") && !progress.IsHeroUnlocked("magik"),
                "초기화 시 비숍·매직 잠김(우누스 해금 시 동봉 해금)");
            // 45007은 성향 카드가 아니라 비숍 시그니처라 세트 소유(bishop)가 접두(aoa)보다 우선한다.
            Check(CardDatabase.PackOwner("45007") == "bishop", "비숍 시그니처 팩 = bishop",
                CardDatabase.PackOwner("45007"));

            // 게임 — 비숍: 자원 카드 판정 · 에너지 흡수 · 제복
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bishop");
            ui.Chooser = p => 0;
            Check(g.Deck.Count + g.Hand.Count == 40, "비숍 시작 덱 40장",
                (g.Deck.Count + g.Hand.Count).ToString());
            g.Form = Form.Hero;
            g.RecalcIdentity();

            Check(Game.W82IsResourceCard(g.NewCard("45010")), "축적된 에너지 = 자원 카드");
            Check(!Game.W82IsResourceCard(g.NewCard("45007")), "이벤트는 자원 카드가 아니다");

            // 덱 맨 위 5장을 자원 카드/비자원 카드로 세팅해 에너지 흡수 검증
            var p = g.Active;
            p.Deck.Clear();
            p.Discard.Clear();
            p.Hand.Clear();
            Card r1 = g.NewCard("45010"); r1.Zone = Zone.Deck;
            Card e1 = g.NewCard("45007"); e1.Zone = Zone.Deck;
            Card r2 = g.NewCard("45022"); r2.Zone = Zone.Deck;
            p.Deck.Add(r1); p.Deck.Add(e1); p.Deck.Add(r2);
            Card filler = g.NewCard("45051"); filler.Zone = Zone.Deck;
            p.Deck.Add(filler);
            g.W82ResolveEnergyAbsorption(p, 3);
            Check(p.Hand.Contains(r1) && p.Hand.Contains(r2) && !p.Hand.Contains(e1),
                "에너지 흡수: 버린 3장 중 자원 카드 2장을 손에", p.Hand.Count.ToString());
            Check(p.Discard.Contains(e1), "에너지 흡수: 자원 카드가 아니면 버린 더미");
            Check(Game.W82PrintedIconCount(r2) == 2, "천재 = 인쇄 자원 아이콘 2개",
                Game.W82PrintedIconCount(r2).ToString());

            // 과충전 — 자원 카드를 버려 아이콘 수만큼 충전 카운터
            Card super = g.NewCard("45006");
            super.Zone = Zone.Play;
            p.Play.Add(super);
            p.Hand.Add(g.NewCard("45022"));
            p.Hand[0].Zone = Zone.Hand;
            g.W82SuperChargedAction(super);
            Check(super.Counters == 2 && p.Hand.Count == 2,
                "과충전: 자원 카드 1장(아이콘 2) → 충전 카운터 2", super.Counters.ToString());

            Check(g.W82TeamTrainingInPlay == false, "팀 훈련 없음 → 동료 체력 보정 없음");

            // 게임 — 매직: 덱 맨 위 앞면 · 왕관 보정
            Game m = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik");
            ui.Chooser = p2 => 0;
            Check(m.Deck.Count + m.Hand.Count == 40, "매직 시작 덱 40장",
                (m.Deck.Count + m.Hand.Count).ToString());
            m.Form = Form.Hero;
            m.RecalcIdentity();
            Check(m.W82MagikTopFaceup(m.Active), "매직 히어로 형태 = 덱 맨 위 앞면");
            var mp = m.Active;
            mp.Deck.Clear();
            Card mental = m.NewCard("45008");   // [mental]
            mental.Zone = Zone.Deck;
            mp.Deck.Add(mental);
            int thwBefore = m.HeroThw;
            Card crown = m.NewCard("45033");
            crown.Zone = Zone.Play;
            mp.Play.Add(crown);
            m.RecalcIdentity();
            Check(m.HeroThw == thwBefore + 1, "매직의 왕관: 맨 위 [mental] → 저지 +1",
                m.HeroThw + " / " + thwBefore);
            Card soul = m.NewCard("45034");
            soul.Zone = Zone.Play;
            mp.Play.Add(soul);
            int atkBefore = m.HeroAtk;
            Card phys = m.NewCard("45046");      // [physical]
            phys.Zone = Zone.Deck;
            mp.Deck.Insert(0, phys);
            m.RecalcIdentity();
            Check(m.HeroAtk == atkBefore + 1, "소울소드: 맨 위 [physical] → 공격 +1",
                m.HeroAtk + " / " + atkBefore);
            Check(m.W82BasicAttackPiercing(mp), "소울소드: 기본 공격 관통");

            // 덱 맨 위 플레이 — 손에 있는 것처럼 옮기고 비용 -1
            Check(m.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("45030a", "top-play"), m.Identity, mp),
                "매직 덱 맨 위 플레이 한도 처음엔 사용 가능");
            Card cheap = m.NewCard("45051");     // 비용 2 → 1
            cheap.Zone = Zone.Deck;
            mp.Deck.Insert(0, cheap);
            m.W82MagikDiscountCard = cheap;
            Check(m.ComputeCost(cheap.Def) == 1, "덱 맨 위 플레이 = 비용 -1",
                m.ComputeCost(cheap.Def).ToString());
            m.W82MagikDiscountCard = null;
            Check(m.ComputeCost(cheap.Def) == 2, "평소 비용은 그대로 2",
                m.ComputeCost(cheap.Def).ToString());

            // 강타(재판) — 이번 라운드 첫 카드면 손으로
            Game c = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik");
            ui.Chooser = p3 => 0;
            c.Form = Form.Hero;
            c.RecalcIdentity();
            c.CardsPlayedThisRound = 1;
            Card clob = c.NewCard("45046");
            clob.Zone = Zone.Discard;
            c.Discard.Add(clob);
            c.W82Clobber(clob);
            Check(c.Hand.Contains(clob), "강타(45046): 라운드 첫 카드 → 손으로");

            // 매직 장벽 — 방어 난입 제안(손패에 있을 때)
            Game d = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik");
            ui.Chooser = p4 => 0;
            d.Form = Form.Hero;
            d.RecalcIdentity();
            Card barrier = d.NewCard("45040");
            barrier.Zone = Zone.Hand;
            d.Hand.Add(barrier);
            var box = new int[] { 6 };
            var offers = d.W82AttackInterruptOffers(box, d.Villain);
            Check(offers.Any(o => o.Code == "45040"), "마법 장벽: 방어 난입 제안", offers.Count.ToString());

            // 웨이브8 검수 — 히어로 행동 폼 제한
            Check(Game.RequiresHeroFormForTest("45018") && Game.RequiresHeroFormForTest("45037"),
                "선두 지휘·스테핑 디스크 = 히어로 형태 전용");

            // 웨이브8 검수 — 콜로서스는 일상 형태에서도, 이미 플레이에 있으면 불가
            Game colGame = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik");
            ui.Chooser = p5 => 0;
            colGame.Form = Form.AlterEgo;
            colGame.RecalcIdentity();
            colGame.Hand.Clear();
            Card colHand = colGame.NewCard("45031"); colHand.Zone = Zone.Hand;
            colGame.Hand.Add(colHand);
            foreach (string code in new[] { "45022", "45023" })
            {
                Card res = colGame.NewCard(code); res.Zone = Zone.Hand;
                colGame.Hand.Add(res);
            }
            Check(colGame.W82CanOfferColossus(), "콜로서스: 일상 형태에서도 방어 난입 가능");
            Card colPlay = colGame.NewCard("45031"); colPlay.Zone = Zone.Play;
            colGame.Play.Add(colPlay);
            Check(!colGame.W82CanOfferColossus(), "콜로서스: 이미 플레이 영역에 있으면 중복 불가");

            // 웨이브8 검수 — 에너지 전환 상한은 비숍 아이덴티티에게만
            g.W82EnergyConversionThisAttack = true;
            g.W82EnergyConversionPlayer = g.Active;
            g.W82EnergyConversionAttacker = g.Villain;
            Check(g.W82ApplyEnergyConversionCap(g.Identity, g.Villain, 6) == 3,
                "에너지 전환: 비숍이 받는 피해 상한 3");
            Card allyTarget = g.NewCard("45002"); allyTarget.Zone = Zone.Play;
            g.W82EnergyConversionThisAttack = true;
            g.W82EnergyConversionPlayer = g.Active;
            g.W82EnergyConversionAttacker = g.Villain;
            Check(g.W82ApplyEnergyConversionCap(allyTarget, g.Villain, 6) == 6,
                "에너지 전환: 방어한 동료에게는 상한 미적용");
            g.W82ClearEnergyConversion();

            // 웨이브8 검수 — 사이드킥은 아이덴티티 전용 동료만
            Check(g.W82CanAttachSidekick(g.NewCard("45002")), "사이드킥: 맬컴(아이덴티티 전용) 가능");
            Check(!g.W82CanAttachSidekick(g.NewCard("45011")), "사이드킥: 케이블(성향 동료) 불가");

            // 웨이브8 검수 — 벨라스코 활성화 뒤 덱 위 3장을 림보의 지배자에 장착
            Game belGame = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "magik");
            ui.Chooser = p6 => 0;
            Card ruler = belGame.NewCard("45055"); ruler.Zone = Zone.Play; ruler.Threat = 3;
            belGame.SideSchemes.Add(ruler);
            Card belasco = belGame.NewCard("45054"); belasco.Zone = Zone.Play;
            belGame.Minions.Add(belasco);
            belGame.W82BelascoAfterActivation(belasco, belGame.Active);
            Check(ruler.Attachments.Count == 3 && ruler.Attachments.All(a => a.FaceDown),
                "벨라스코: 활성화 뒤 카드 3장을 뒷면으로 장착", ruler.Attachments.Count.ToString());

            // 웨이브8 검수 — 림보 하수인이 없으면 림보 쟁탈전은 쇄도(뒷면 지급)
            int facedownBefore = belGame.Active.FacedownEncounters.Count;
            belGame.Minions.Clear();
            belGame.W82BattleForLimbo();
            Check(belGame.Active.FacedownEncounters.Count == facedownBefore + 1,
                "림보 쟁탈전: 활성화한 하수인이 없으면 뒷면 조우 카드 1장");
        }
    }
}
