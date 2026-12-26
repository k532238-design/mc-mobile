using System;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 13 판단·근사 킵 수정(2026-12-24) 회귀 테스트.
    /// 판단 확정 가능 9건 + 확정 불가 결정 3건 + 근사 6건.
    /// </summary>
    public static partial class Program
    {
        private static Card S13JPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection13JudgmentKeep20261224(StubUi ui)
        {
            Section("전수조사 구간13 판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 판단1+근사4) 생체 합성 날개 — 일상에서는 비행 없음, 사본마다 방지 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);   // 타이니
                Card w1 = S13JPlay(g, "13009");
                Card w2 = S13JPlay(g, "13009");
                Check(g.Active.Aerial, "13009: 히어로 형태에서는 비행");
                ui.Chooser = p => 0;
                int left = g.V192OfferWingsPrevention(3, "테스트");
                Check(left == 1 && w1.Exhausted && w2.Exhausted,
                    "13009: 사본 2장을 같은 피해에 소진해 2점 방지", "left=" + left);
                g.ChangeToAlterEgoByEffect();
                Check(!g.Active.Aerial, "13009: 일상 형태에서는 비행 없음");
            }

            // 판단2·12) 앤트맨 동료·신병 훈련소 — 조종자 기준
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "wasp");
                using (g.As(g.Players[0])) g.ChangeHeroForm(true);    // 앤트맨 자이언트
                using (g.As(g.Players[1])) g.ChangeHeroForm(false);   // 와스프 타이니
                Card ally = g.NewCard("13002"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp;
                g.Players[1].Play.Add(ally);
                Card camp = g.NewCard("13016"); camp.Zone = Zone.Play;
                g.Players[1].Play.Add(camp);
                using (g.As(g.Players[0]))
                {
                    Check(g.AllyThw(ally) == ally.Def.Thw + 1,
                        "13002: 조종자(와스프 타이니) 기준 저지 +1",
                        "thw=" + g.AllyThw(ally));
                    Check(g.AllyAtk(ally) == ally.Def.Atk + 1,
                        "13002·13016: 자이언트 보너스는 없고 신병 훈련소 +1만",
                        "atk=" + g.AllyAtk(ally));
                }
                // 형태 전환 즉시 특성 반영
                using (g.As(g.Players[1])) g.ChangeHeroFormByEffect(true);
                Check(ally.GrantedTraits.Contains("Giant") && !ally.GrantedTraits.Contains("Tiny"),
                    "13002: 조종자 형태 전환 즉시 거인 특성으로 교체");
            }

            // 판단3) 핌 입자 미리보기 코드 — 와스프 카드(13007)를 쓰면 13007 표시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(true);   // 자이언트
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.V193OfferPymParticles("13007");
                Check(ui.Prompts.Any(p => p.Title.Contains("핌 입자") && p.PreviewCode == "13007"),
                    "13007: 자이언트여도 쓴 카드(13007)로 표시");
            }

            // 판단5) 동료 선택 반응 — 거절 가능
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                g.PlayingPayment = new PaymentResult();
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card thor = S13JPlay(g, "13011");
                new V192Ally_13011().OnEnterPlay(CardSystem.Runtime(g), thor);
                Check(g.Villain.Damage == 0, "13011: 반응 거절 시 빌런 피해 없음");
                int handBefore = g.Hand.Count;
                Card ih = S13JPlay(g, "13018");
                new V192Ally_13018().OnEnterPlay(CardSystem.Runtime(g), ih);
                Check(g.Hand.Count == handBefore, "13018: 반응 거절 시 드로우 없음");
                Card sm = S13JPlay(g, "13019");
                new V192Ally_13019().OnEnterPlay(CardSystem.Runtime(g), sm);
                Check(sm.TempAtk == 0 && sm.TempThw == 0, "13019: 반응 거절 시 보너스 없음");
                g.PlayingPayment = null;
            }

            // 판단6) 매복 — 다른 플레이어와 교전한 하수인에도 그 플레이어 매복 제시
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "wasp");
                using (g.As(g.Players[1])) g.ChangeHeroForm(false);
                Card lie = g.NewCard("13017"); lie.Zone = Zone.Play;
                g.Players[1].Play.Add(lie);
                Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.MaxHp = 5;
                g.Minions.Add(m);
                ui.Chooser = p => 0;
                m.EngagedWith = g.Players[1];   // 큰 변경 1 — 교전 훅이 그 플레이어 매복을 제시한다
                using (g.As(g.Players[0])) g.V192OnMinionEnter(m);
                Check(m.Damage == 3 && !g.Players[1].Play.Contains(lie),
                    "13017: 교전 상대 플레이어의 매복 발동", "damage=" + m.Damage);
            }

            // 판단7) 비틀 매니아 — 소진한 비틀도 공격하므로 쇄도 없음(2026-12-24 뒤집힘)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                Card beetle = g.NewCard("13028"); beetle.Zone = Zone.Play; beetle.MaxHp = beetle.Def.Hp;
                beetle.EngagedWith = g.Active; beetle.Exhausted = true;
                g.Minions.Add(beetle);
                int facedown = g.Active.FacedownEncounters.Count;
                int dmg = g.Identity.Damage;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.ResolveEncounter(g.NewCard("13030"));
                Check(g.Identity.Damage > dmg && beetle.Exhausted &&
                      g.Active.FacedownEncounters.Count == facedown,
                    "13030: 소진한 비틀도 카드 효과 공격, 쇄도 없음, 소진 유지");
            }

            // 판단10) 워록 — 피해 0이어도 치료 능력 개시 가능
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                Card warlock = S13JPlay(g, "14013");
                g.Hand.Clear();
                Card mental = g.NewCard("01022"); mental.Zone = Zone.Hand; g.Hand.Add(mental);
                ui.Chooser = p => 0;
                new V192Activate_14013().Activate(CardSystem.Runtime(g), warlock);
                Check(!g.Hand.Contains(mental), "14013: 피해 0이어도 정신 자원 내고 능력 사용");
            }

            // 판단11) 질서와 혼돈 — 선동도 공개될 때 취소에 함께 취소
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                // 팀업 상대(스칼렛 위치 동료)와 질서와 혼돈을 손패에 둔다
                S13JPlay(g, "14002");
                g.Hand.Clear();
                Card chaos = g.NewCard("14018"); chaos.Zone = Zone.Hand; g.Hand.Add(chaos);
                Card res = g.NewCard("01021"); res.Zone = Zone.Hand; g.Hand.Add(res);
                int threat = g.Threat;
                ui.Chooser = p => 0;
                // 14028 지진 — 선동 1 배반. 취소하면 선동 위협이 놓이지 않는다.
                Card quake = g.NewCard("14028");
                quake.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, quake);
                g.RevealEncounterCard("테스트");
                Check(g.Threat == threat && !g.Hand.Contains(chaos),
                    "14018: 배반 취소 시 선동 위협도 없음",
                    "threat " + threat + "->" + g.Threat);
            }

            // 확정 불가1) 와스프 동료 초과 지불 — 앤트맨 동료와 똑같이 아이콘대로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                Card ally = GiveCard(g, "13012");
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    var e = r.Options.FirstOrDefault(o => o.Card != null && o.Card.Def.Code == "01088");
                    if (e != null) res.Used.Add(e);
                    return res;
                };
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ally);
                ui.PayOverride = null;
                Check(g.Play.Contains(ally) && ally.Counters == 2,
                    "13012: 에너지 2아이콘 카드 초과 지불 → 핌 카운터 2",
                    "counters=" + ally.Counters);
            }

            // 확정 불가2) 피에트로 — 히어로·동료 스칼렛 위치 둘 다 완다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                // 일상(피에트로) 상태에서 동료 스칼렛 위치가 있으면 3장
                S13JPlay(g, "14002");
                g.Hand.Clear();
                for (int i = 0; i < 2; i++) { Card c = g.NewCard("01021"); c.Zone = Zone.Hand; g.Hand.Add(c); }
                int deckBefore = g.Deck.Count;
                ui.Chooser = p => 0;
                g.AlterEgoSpecial();
                Check(g.Hand.Count == 3 && g.Deck.Count == deckBefore - 3,
                    "14001b: 동료 스칼렛 위치도 완다로 세어 3장 뽑기",
                    "hand=" + g.Hand.Count);
            }

            // 확정 불가3) 서벌 인더스트리 — 시그니처만, 중간 취소 시 소진·이동 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                Card serval = S13JPlay(g, "14007");
                g.Discard.Clear();
                Card q1 = g.NewCard("14003"); q1.Zone = Zone.Discard; g.Discard.Add(q1);
                Card q2 = g.NewCard("14004"); q2.Zone = Zone.Discard; g.Discard.Add(q2);
                Card q3 = g.NewCard("14005"); q3.Zone = Zone.Discard; g.Discard.Add(q3);
                Card team = g.NewCard("14018"); team.Zone = Zone.Discard; g.Discard.Add(team);
                int call = 0;
                ui.Chooser = p => { call++; return call == 1 ? 0 : -1; };
                new V192Activate_14007().Activate(CardSystem.Runtime(g), serval);
                Check(!serval.Exhausted && g.Discard.Contains(q1) && g.Discard.Contains(q2) && g.Discard.Contains(q3),
                    "14007: 두 번째 선택 취소 시 소진·이동 없음");
                ui.Chooser = p => 0;
                new V192Activate_14007().Activate(CardSystem.Runtime(g), serval);
                Check(serval.Exhausted && !g.Discard.Contains(q1) && !g.Discard.Contains(q2)
                      && g.Discard.Contains(team),
                    "14007: 시그니처 2장만 덱으로, 팀업 카드는 남음");
            }

            // 근사1) 자이언트 와스프 분할 — 대상 한 번만 묻고 취소 시 소진 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(true);   // 자이언트
                g.Minions.Clear();
                Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.MaxHp = 10; m.EngagedWith = g.Active;
                g.Minions.Add(m);
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("기본 공격")) return -1;   // 분할 첫 선택 취소
                    return p.Cancelable ? -1 : 0;
                };
                g.HeroBasicAttack();
                Check(!g.Identity.Exhausted && m.Damage == 0,
                    "13001c: 분할 첫 선택 취소 시 소진 없음");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Tag == m);
                    if (i >= 0) return i;
                    int j = p.Options.FindIndex(o => o.Tag is int);
                    if (j >= 0) return p.Options.Count - 1;   // 분할량 최대
                    return p.Cancelable ? -1 : 0;
                };
                g.HeroAttackTarget(m);
                Check(m.Damage > 0 && g.Identity.Exhausted,
                    "13001c: 보드에서 고른 적에게 분할 피해(다시 묻지 않음)",
                    "damage=" + m.Damage);
            }

            // 근사3) 진동 저항 — 직접 피해 공격 이벤트에도 -1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                Card vib = g.NewCard("14027"); vib.Zone = Zone.Play; vib.Host = g.Villain;
                g.Villain.Attachments.Add(vib);
                Card ev = g.NewCard("14004");   // 이중 시간은 공격 아님 — 공격 이벤트로 교체
                ev = g.NewCard("01005");        // 스윙(공격 이벤트)
                g.ResolvingEventCard = ev;
                int dealt = g.DealDamage(g.Villain, 3, false, "스윙");
                g.ResolvingEventCard = null;
                Check(dealt == 2 && g.Villain.Damage == 2,
                    "14027: 직접 피해 공격 이벤트도 피해 -1", "dealt=" + dealt);
            }

            // 근사5) 비틀 — 섞어 넣어도 격파 반응 발동(영웅의 전당 카운터)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wasp");
                g.ChangeHeroForm(false);
                Card hoh = S13JPlay(g, "06017");
                Card beetle = g.NewCard("13028"); beetle.Zone = Zone.Play; beetle.MaxHp = 1;
                beetle.EngagedWith = g.Active;
                g.Minions.Add(beetle);
                g.Hand.Clear();
                ui.Chooser = p => p.Title == "비틀" ? -1 : 0;   // 섞기 선택, 격파 반응은 사용
                g.HeroAttackTarget(beetle);
                Check(!g.Minions.Contains(beetle) && g.EncounterDeck.Contains(beetle)
                      && hoh.Counters == 1,
                    "13028: 조우 덱에 섞여도 격파 반응(영웅의 전당) 발동",
                    "counters=" + hoh.Counters);
            }

            // 근사6) 속도 회오리 — 비용이 올라도 추가 지불 창
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "quicksilver");
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card m1 = g.NewCard("01121"); m1.Zone = Zone.Play; m1.MaxHp = 5; m1.EngagedWith = g.Active;
                Card m2 = g.NewCard("01121"); m2.Zone = Zone.Play; m2.MaxHp = 5; m2.EngagedWith = g.Active;
                g.Minions.Add(m1); g.Minions.Add(m2);
                g.Hand.Clear();
                for (int i = 0; i < 3; i++) { Card c = g.NewCard("01021"); c.Zone = Zone.Hand; g.Hand.Add(c); }
                Card ev = g.NewCard("14006");
                var pay = new PaymentResult();
                pay.Used.Add(new ResourceOption { Type = "energy", Value = 1, Source = "hand" });
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "속도 회오리")
                    {
                        int i = p.Options.FindIndex(o => o.Tag is int n && n == 2);
                        if (i >= 0) return i;
                    }
                    int j = p.Options.FindIndex(o => o.Tag == m1 || o.Tag == m2);
                    return j >= 0 ? j : (p.Cancelable ? -1 : 0);
                };
                new V192Event_14006().ResolveEvent(CardSystem.Runtime(g), ev, pay);
                Check(ui.Prompts.Any(p => p.Title == "속도 회오리")
                      && (m1.Stunned || m2.Stunned),
                    "14006: 이미 낸 자원이 있어도 추가 지불 창 제시");
            }
        }
    }
}
