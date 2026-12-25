using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간53 묶음2 — P4·P6·A1·A2·A3·A6 + 같은 패턴 3종
    /// (공격 에너지 총 +1, (attack/defense) 기절 처리, 닉 퓨리 50054) (2026-12-25).
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection53B20261225(StubUi ui)
        {
            Section("전수조사 구간53 묶음2 P4·P6·A1·A2·A3·A6+같은패턴3종 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── P4 탐욕의 무아경(55008b): 낼 수 있으면 거절 불가, 못 낼 때만 피해 1.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                S53Hand(g, "54024");                              // 자원
                Card ev = g.NewCard("54015"); ev.Zone = Zone.Deck;
                g.Deck.Insert(0, ev);                             // 뽑을 카드 = 하나씩(비용 1)
                Card trance = S53Attach(g, g.Identity, "55008b");
                int promptsBefore = ui.Prompts.Count;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.W99ForcedAction(trance);
                Check(g.Discard.Contains(ev) && g.Villain.Damage == 2 && g.Identity.Damage == 0,
                    "P4 탐욕: 낼 수 있는 카드는 묻지 않고 플레이(빌런 피해 2, 본인 피해 0)",
                    "villain=" + g.Villain.Damage + " self=" + g.Identity.Damage);
                Check(!ui.Prompts.Skip(promptsBefore).Any(p => p.Title == "탐욕의 무아경"),
                    "P4 탐욕: 플레이 여부를 묻는 예/아니오 창이 없음");

                // 비용을 낼 수 없으면 피해 1, 로그도 실제 사유대로.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear();
                Card pricey = g2.NewCard("54005"); pricey.Zone = Zone.Deck;
                g2.Deck.Insert(0, pricey);                        // 금속 펀치 비용 3, 자원 없음
                Card trance2 = S53Attach(g2, g2.Identity, "55008b");
                int log0 = g2.Log.Count;
                g2.W99ForcedAction(trance2);
                Check(g2.Identity.Damage == 1 && g2.Hand.Contains(pricey),
                    "P4 탐욕: 비용을 낼 수 없으면 피해 1, 카드는 손에 남음");
                Check(g2.Log.Skip(log0).Any(l => l.Contains("비용을 낼 수 없어")),
                    "P4 탐욕: 로그가 실제 사유(비용 부족)를 적음");

                // 본문 무효인 무아경은 강제 행동 자체가 없다.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                Card trance3 = S53Attach(g3, g3.Identity, "55008b");
                g3.VivianBlankedCards.Add(trance3);
                int hand3 = g3.Hand.Count;
                g3.W99ForcedAction(trance3);
                Check(!trance3.Exhausted && g3.Hand.Count == hand3 && g3.Identity.Damage == 0,
                    "P4 본문 무효인 탐욕의 무아경은 강제 행동 없음");
            }

            // ── P4 시기의 무아경(55007b) 뒷면 부스트: 재섞어 계속, 유령 카드 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card disc = g.NewCard("54031"); disc.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(disc);
                Card envy = S53Attach(g, g.Identity, "55007b");
                g.Identity.Exhausted = true;
                int boostsBefore = g.Villain.FacedownBoosts.Count;
                int accelBefore = g.MainAccel;
                g.W99ForcedAction(envy);
                Check(g.Villain.FacedownBoosts.Count == boostsBefore + 1 &&
                      g.Villain.FacedownBoosts.Contains(disc),
                    "P4 시기: 조우 덱이 비면 버린 더미를 재섞어 뒷면 부스트를 계속 줌");
                Check(g.MainAccel == accelBefore + 1 && !g.Identity.Exhausted,
                    "P4 시기: 재섞기 가속 토큰 +1, 아이덴티티 준비",
                    "accel=" + g.MainAccel + "/" + accelBefore);

                // 덱·버린 더미가 모두 비면 부스트 없이 넘어가고 55026을 만들지 않는다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.EncounterDeck.Clear(); g2.EncounterDiscard.Clear();
                Card envy2 = S53Attach(g2, g2.Identity, "55007b");
                g2.Identity.Exhausted = true;
                int boosts2 = g2.Villain.FacedownBoosts.Count;
                int log0 = g2.Log.Count;
                g2.W99ForcedAction(envy2);
                Check(g2.Villain.FacedownBoosts.Count == boosts2 &&
                      !g2.Villain.FacedownBoosts.Any(c => c.Def.Code == "55026"),
                    "P4 시기: 줄 카드가 없으면 유령 카드 55026을 만들지 않음");
                Check(!g2.Identity.Exhausted &&
                      g2.Log.Skip(log0).Any(l => l.Contains("줄 수 없습니다")),
                    "P4 시기: 부스트를 못 줘도 아이덴티티 준비는 수행, 로그 정정");
            }

            // ── A3 시기의 무아경 버릴 후보: 장착물 포함, 아이덴티티 자체 제외.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Play.Clear(); g.Identity.Attachments.Clear();
                Card charm = S53Attach(g, g.Identity, "55012");   // 유혹의 부름(장착물)
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                bool discarded = g.W99DiscardControlled("시기의 무아경");
                Check(discarded && !g.Identity.Attachments.Contains(charm) &&
                      g.EncounterDiscard.Contains(charm),
                    "A3 아이덴티티 장착물도 버릴 카드 후보(조우 버린 더미로)");

                // 동료 장착물도 후보.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Play.Clear(); g2.Identity.Attachments.Clear();
                Card nick = S53PutPlay(g2, "54021");
                Card gun = S53Attach(g2, nick, "54020");
                gun.Counters = 3;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, gun));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                bool discarded2 = g2.W99DiscardControlled("시기의 무아경");
                Check(discarded2 && !nick.Attachments.Contains(gun) && g2.Discard.Contains(gun),
                    "A3 동료 장착물도 버릴 카드 후보(소유자 버린 더미로)");

                // 후보가 전혀 없으면 false(호출부가 덱 8장 버리기로 넘어간다).
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g3.Play.Clear(); g3.Identity.Attachments.Clear();
                Check(!g3.W99DiscardControlled("시기의 무아경"),
                    "A3 조종하는 카드가 없으면 버리지 않음(아이덴티티 자체는 후보 아님)");
            }

            // ── P6 공격 자세(54017): 교전 훅 경유 — 등장·직접 대입·화이트아웃.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                S53PutPlay(g, "54017");
                Card attackEv = g.NewCard("54015"); attackEv.Zone = Zone.Deck;
                g.Deck.Insert(0, attackEv);
                int stanceAsks = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "공격 자세") { stanceAsks++; return -1; }   // 넘어간다
                    return p.Cancelable ? -1 : 0;
                };
                Card m1 = g.NewCard("54031");
                g.PutMinion(m1, false);
                Check(stanceAsks == 1, "P6 하수인 등장 교전 시 공격 자세 한 번만 제시",
                    stanceAsks.ToString());

                Card m2 = g.NewCard("54031");
                m2.Zone = Zone.Play; m2.MaxHp = m2.Def.Hp;
                g.Minions.Add(m2);
                m2.EngagedWith = g.Active;                        // 직접 대입 경로
                Check(stanceAsks == 2, "P6 EngagedWith 직접 대입에서도 공격 자세 제시",
                    stanceAsks.ToString());

                Card blizzard = g.NewCard("54034");
                blizzard.Zone = Zone.Play; blizzard.MaxHp = blizzard.Def.Hp;
                g.Minions.Add(blizzard);
                g.W98Whiteout();                                  // 이미 플레이 중인 블리자드와 교전
                Check(stanceAsks == 3 && ReferenceEquals(blizzard.EngagedWith, g.Active),
                    "P6 화이트아웃으로 교전해도 공격 자세 제시",
                    stanceAsks.ToString());

                // 본문 무효인 공격 자세는 제시되지 않는다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                Card stance2 = S53PutPlay(g2, "54017");
                g2.VivianBlankedCards.Add(stance2);
                int asks2 = 0;
                ui.Chooser = p => { if (p.Title == "공격 자세") asks2++; return p.Cancelable ? -1 : 0; };
                Card m3 = g2.NewCard("54031");
                m3.Zone = Zone.Play; m3.MaxHp = m3.Def.Hp;
                g2.Minions.Add(m3);
                m3.EngagedWith = g2.Active;
                Check(asks2 == 0, "P6 본문 무효인 공격 자세는 제시되지 않음");

                // 일상 형태에서는 히어로 반응이라 제시되지 않는다.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g3.Form = Form.AlterEgo; g3.RecalcIdentity();
                S53PutPlay(g3, "54017");
                int asks3 = 0;
                ui.Chooser = p => { if (p.Title == "공격 자세") asks3++; return p.Cancelable ? -1 : 0; };
                Card m4 = g3.NewCard("54031");
                m4.Zone = Zone.Play; m4.MaxHp = m4.Def.Hp;
                g3.Minions.Add(m4);
                m4.EngagedWith = g3.Active;
                Check(asks3 == 0, "P6 일상 형태에서는 공격 자세 제시 없음(히어로 반응)");
            }

            // ── A1 얼음에 갇히다(54035) 클릭 기본 공격 난입·ATK 보정.
            {
                // 윈터 라이플 +2
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Play.Clear();
                Card rifle = S53PutPlay(g, "54011");
                Card ice = S53Attach(g, g.Identity, "54035");
                int atkBefore = g.HeroAtk;
                ui.Chooser = p => 0;                              // 난입 사용
                g.W98AttackEncasedInIce(ice);
                Check(rifle.Exhausted && g.EncounterDiscard.Contains(ice),
                    "A1 얼음 클릭 공격에서 윈터 라이플 난입 제시·소진, 얼음 버림");
                Check(g.Identity.Damage == atkBefore + 2 - 3,
                    "A1 라이플 +2 반영(초과분만 장착 캐릭터에게)",
                    "atk=" + atkBefore + " dmg=" + g.Identity.Damage);

                // 밤비노 +3 (동료 공격)
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Play.Clear();
                Card nick = S53PutPlay(g2, "54021");
                Card bambino = S53Attach(g2, nick, "54018");
                bambino.Counters = 3;
                Card ice2 = S53Attach(g2, g2.Identity, "54035");
                g2.Identity.Exhausted = true;                     // 공격자는 닉뿐
                int nickAtk = g2.AllyAtk(nick);
                ui.Chooser = p => 0;
                g2.W98AttackEncasedInIce(ice2);
                Check(bambino.Counters == 2 && g2.EncounterDiscard.Contains(ice2) &&
                      g2.Identity.Damage == nickAtk + 3 - 3,
                    "A1 밤비노 난입 +3·탄약 감소, 초과분 이동",
                    "nickAtk=" + nickAtk + " dmg=" + g2.Identity.Damage);

                // 보조 무기 별도 피해 1
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g3.Form = Form.Hero; g3.RecalcIdentity();
                g3.Play.Clear();
                Card gun = S53Attach(g3, g3.Identity, "54020");
                gun.Counters = 3;
                Card ice3 = S53Attach(g3, g3.Identity, "54035");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g3.Villain));
                    return i >= 0 ? i : 0;
                };
                g3.W98AttackEncasedInIce(ice3);
                Check(gun.Exhausted && gun.Counters == 2 && g3.Villain.Damage == 1,
                    "A1 보조 무기 난입 제시·별도 피해 1·탄약 감소");
                Check(g3.Identity.Attachments.Contains(ice3) && ice3.Damage == g3.HeroAtk,
                    "A1 얼음에는 기본 공격력만큼 누적(3 미만이면 남음)",
                    "ice=" + ice3.Damage + " atk=" + g3.HeroAtk);

                // AttackBoost 반영·소모
                Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g4.Form = Form.Hero; g4.RecalcIdentity();
                g4.Play.Clear();
                Card ice4 = S53Attach(g4, g4.Identity, "54035");
                g4.AttackBoost = 2;
                int atk4 = g4.HeroAtk;
                ui.Chooser = p => 0;
                g4.W98AttackEncasedInIce(ice4);
                Check(g4.EncounterDiscard.Contains(ice4) &&
                      g4.Identity.Damage == atk4 + 2 - 3 && g4.AttackBoost == 0,
                    "A1 히어로 AttackBoost 반영 후 소모",
                    "atk=" + atk4 + " dmg=" + g4.Identity.Damage);
            }

            // ── A1 공격 이벤트로 얼음을 하수인처럼 대상 지정.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                Card ice = S53Attach(g, g.Identity, "54035");
                Card ev = S53Hand(g, "54005");                    // 금속 펀치 비용 3 피해 7
                S53Hand(g, "54024"); S53Hand(g, "54024"); S53Hand(g, "54024");
                Check(g.PlayBlockReason(ev) == null,
                    "A1 얼음에 갇혀도 [[공격]] 이벤트 플레이 자체는 차단되지 않음",
                    g.PlayBlockReason(ev) ?? "");
                var targetTags = new List<Card>();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ice));
                    if (i >= 0)
                    {
                        targetTags = p.Options.Select(o => o.Tag as Card).ToList();
                        return i;
                    }
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCard(ev);
                Check(targetTags.Count == 1 && ReferenceEquals(targetTags[0], ice),
                    "A1 갇힌 플레이어의 공격 대상은 얼음뿐(다른 적 선택 불가)",
                    string.Join(",", targetTags.Select(c => c?.Def.Code)));
                Check(g.EncounterDiscard.Contains(ice) && g.Villain.Damage == 0 &&
                      g.Identity.Damage == 4,
                    "A1 공격 이벤트 피해 7이 얼음에 누적되고 초과 4점만 장착 캐릭터에게",
                    "villain=" + g.Villain.Damage + " self=" + g.Identity.Damage);
            }

            // ── A2 싸움을 벼르다(54016)와 서펜트 솔루션스(53031).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ev = S53Hand(g, "54016");
                Card scheme = g.NewCard("53031"); scheme.Zone = Zone.Play;
                g.SideSchemes.Add(scheme);
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card serpent = g.NewCard("53032"); serpent.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(serpent);
                g.Identity.Exhausted = true;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ev);
                Check(g.Active.FacedownEncounters.Contains(serpent) &&
                      !g.Minions.Contains(serpent),
                    "A2 버려진 서펜트 하수인은 선 플레이어에게 뒷면 조우 카드로");
                Check(g.Identity.Exhausted,
                    "A2 전환된 경우 플레이 영역에 놓지 않고 히어로 준비도 없음");

                // 서펜트 솔루션스가 없으면 정상적으로 놓고 준비한다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear();
                Card ev2 = S53Hand(g2, "54016");
                g2.EncounterDeck.Clear(); g2.EncounterDiscard.Clear();
                Card serpent2 = g2.NewCard("53032"); serpent2.Zone = Zone.EncounterDeck;
                g2.EncounterDeck.Add(serpent2);
                g2.Identity.Exhausted = true;
                g2.PlayCard(ev2);
                Check(g2.Minions.Contains(serpent2) &&
                      ReferenceEquals(serpent2.EngagedWith, g2.Active) &&
                      !g2.Identity.Exhausted,
                    "A2 솔루션스가 없으면 하수인을 교전 상태로 놓고 히어로 준비");

                // 시작 시점에 덱이 비면 재섞기+가속만 하고 새 덱에서 찾지 않는다.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g3.Form = Form.Hero; g3.RecalcIdentity();
                g3.Hand.Clear();
                Card ev3 = S53Hand(g3, "54016");
                g3.EncounterDeck.Clear(); g3.EncounterDiscard.Clear();
                Card serpent3 = g3.NewCard("53032"); serpent3.Zone = Zone.EncounterDiscard;
                g3.EncounterDiscard.Add(serpent3);
                g3.Identity.Exhausted = true;
                int accel3 = g3.MainAccel;
                g3.PlayCard(ev3);
                Check(!g3.Minions.Contains(serpent3) && g3.EncounterDeck.Contains(serpent3) &&
                      g3.MainAccel == accel3 + 1 && g3.Identity.Exhausted,
                    "A2 덱이 비면 멈춤+재섞기·가속은 뒤, 재섞은 덱에서 계속 찾지 않음");
            }

            // ── A6 동료 등장 반응: 빠졌던 배치 경로가 공용 훅을 탄다(미끄러운 지면으로 확인).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card slippery = g.NewCard("54036"); slippery.Zone = Zone.Play;
                g.SideSchemes.Add(slippery);
                ui.Chooser = p => p.Cancelable ? -1 : 0;

                Card ally1 = g.NewCard("01050");                  // 헐크
                g.W6PutAllyUnder(ally1, g.Active);
                Check(g.Play.Contains(ally1) && ally1.Exhausted,
                    "A6 W6PutAllyUnder 배치도 등장 반응(미끄러운 지면 소진)");

                Card env = S53PutPlay(g, "40190b");
                env.Counters = 1;
                g.Deck.Clear(); g.Discard.Clear();
                Card ally2 = g.NewCard("01051"); ally2.Zone = Zone.Deck;   // 티그라 비용 3
                g.Deck.Add(ally2);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, ally2));
                    return i >= 0 ? i : 0;
                };
                g.W72TeamAssembledAction(env);
                Check(g.Play.Contains(ally2) && ally2.Exhausted,
                    "A6 팀 결성 완료 배치도 공용 등장 반응");

                Card ally3 = S53Hand(g, "01050");
                g.Hand.Remove(ally3);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W84PutAllyIntoPlay(ally3, "뮤턴트 소동");
                Check(g.Play.Contains(ally3) && ally3.Exhausted,
                    "A6 뮤턴트 소동 재플레이도 공용 등장 반응");

                Card cell = S53PutPlay(g, "50108a");
                cell.Counters = 1;
                g.W93HoldingCell = cell;
                g.W93RemoveLockCounters(cell, 1, "테스트");
                Card rescued = g.Play.FirstOrDefault(c => c.Def.Code == "50108b");
                Check(rescued != null && rescued.Exhausted && rescued.Tough,
                    "A6 구출 동료 등장도 공용 훅(소진+강인함)");
            }

            // ── 같은 패턴 1: 공격 에너지(32047·35020) 총 +1(첫 피해만).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                g.Threat = 0;
                Card minion = g.NewCard("54031");                 // HP 3
                g.PutMinion(minion, false);
                Card ev = S53Hand(g, "54015");                    // 하나씩 비용 1
                S53Hand(g, "32047");                              // 공격 에너지로 지불
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    ResourceOption opt = r.Options.FirstOrDefault(
                        o => o.Card != null && o.Card.Def.Code == "32047");
                    if (opt != null) res.Used.Add(opt);
                    else res.Cancelled = true;
                    return res;
                };
                int pick = 0;
                ui.Chooser = p =>
                {
                    Card want = pick++ == 0 ? minion : g.Villain;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, want));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCard(ev);
                ui.PayOverride = null;
                Check(!g.Minions.Contains(minion) && g.Villain.Damage == 2,
                    "공격 에너지 32047: 첫 피해 2+1로 격파, 후속 피해는 2 그대로(총 +1)",
                    "villain=" + g.Villain.Damage);
                Check(g.AttackEnergyBonusPending == 0,
                    "공격 에너지 대기 보너스는 이벤트 뒤 남지 않음");

                // 35020 재판도 같다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear(); g2.Discard.Clear();
                Card ev2 = S53Hand(g2, "54005");                  // 금속 펀치 비용 3 피해 7
                S53Hand(g2, "35020");
                S53Hand(g2, "54024");
                S53Hand(g2, "54024");
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    foreach (ResourceOption o in r.Options.Where(
                        o => o.Card != null && (o.Card.Def.Code == "35020" || o.Card.Def.Code == "54024")))
                        res.Used.Add(o);
                    if (res.Used.Count == 0) res.Cancelled = true;
                    return res;
                };
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g2.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g2.PlayCard(ev2);
                ui.PayOverride = null;
                Check(g2.Villain.Damage == 8 && g2.AttackEnergyBonusPending == 0,
                    "공격 에너지 35020: 피해 7+1=8, 대기 보너스 소멸",
                    "villain=" + g2.Villain.Damage);
            }

            // ── 같은 패턴 2: (attack/defense) 기절 시 제시+취소.
            {
                // 강력 펀치 32014
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                S53Hand(g, "32014");
                S53Hand(g, "54024"); S53Hand(g, "54024");
                g.Identity.Status |= Status.Stunned;
                g.Identity.StunCards = 1;
                int[] box = { 3 };
                ReactionOffer offer = g.W6AttackInterruptOffers(box, g.Villain)
                    .First(o => o.Code == "32014");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Check(offer.Available(), "강력 펀치 32014: 기절 중에도 제시됨");
                Check(offer.Use() && !g.Identity.Stunned && g.Identity.StunCards == 0 &&
                      g.Villain.Damage == 0 && box[0] == 3,
                    "강력 펀치 32014: 비용 지불 뒤 취소+기절 제거, 피해 없음");

                // 그림자와 강철 32021 — 방지까지 취소된다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear(); g2.Discard.Clear();
                S53PutPlay(g2, "32048");                          // 콜로서스 동료
                S53PutPlay(g2, "32002");                          // 섀도우캣 동료
                S53Hand(g2, "32021");
                S53Hand(g2, "54024"); S53Hand(g2, "54024");
                g2.Identity.Status |= Status.Stunned;
                g2.Identity.StunCards = 1;
                int[] box2 = { 3 };
                ReactionOffer offer2 = g2.W6AttackInterruptOffers(box2, g2.Villain)
                    .First(o => o.Code == "32021");
                Check(offer2.Available(), "그림자와 강철 32021: 기절 중에도 제시됨");
                Check(offer2.Use() && !g2.Identity.Stunned &&
                      g2.Villain.Damage == 0 && box2[0] == 3,
                    "그림자와 강철 32021: 취소+기절 제거, 방지·피해 모두 없음");

                // 강력 펀치 60051 — 기절이면 취소, 아니면 정상 피해 4.
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g3.Form = Form.Hero; g3.RecalcIdentity();
                g3.Hand.Clear(); g3.Discard.Clear();
                Card punch = S53Hand(g3, "60051");
                S53Hand(g3, "54024"); S53Hand(g3, "54024");
                g3.Identity.Status |= Status.Stunned;
                g3.Identity.StunCards = 1;
                ui.Chooser = p => 0;                              // 플레이한다
                g3.W111OfferEnemyAttackInterrupts(g3.Villain, g3.Active);
                Check(g3.Discard.Contains(punch) && !g3.Identity.Stunned &&
                      g3.Villain.Damage == 0,
                    "강력 펀치 60051: 기절 중 제시·비용 지불 뒤 취소+기절 제거");

                Game g4 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g4.Form = Form.Hero; g4.RecalcIdentity();
                g4.Hand.Clear(); g4.Discard.Clear();
                S53Hand(g4, "60051");
                S53Hand(g4, "54024"); S53Hand(g4, "54024");
                ui.Chooser = p => 0;
                g4.W111OfferEnemyAttackInterrupts(g4.Villain, g4.Active);
                Check(g4.Villain.Damage == 4,
                    "강력 펀치 60051: 기절이 아니면 피해 4 정상 해결",
                    g4.Villain.Damage.ToString());
            }

            // ── 같은 패턴 3: 닉 퓨리 시니어 50054 불가 선택지 자동 대체 제거.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 53);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Threat = 0;
                foreach (Card s in g.SideSchemes) s.Threat = 0;
                Card nick = g.NewCard("50054");                   // 플레이 영역 밖 — 자기 자신도 후보 아님
                List<string> tags = null;
                int asks = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "닉 퓨리 시니어")
                    {
                        tags = p.Options.Select(o => (string)o.Tag).ToList();
                        return asks++ == 0 ? -1 : 0;              // 유효하지 않은 응답 뒤 재질문
                    }
                    return p.Cancelable ? -1 : 0;
                };
                int handBefore = g.Hand.Count;
                g.W91NickFurySrEnter(nick);
                Check(tags != null && tags.Count == 1 && tags[0] == "draw",
                    "닉 퓨리 50054: 위협·S.H.I.E.L.D. 캐릭터가 없으면 뽑기만 남음",
                    tags == null ? "no prompt" : string.Join(",", tags));
                Check(asks == 2 && g.Hand.Count == handBefore + 2,
                    "닉 퓨리 50054: 유효하지 않은 응답은 대체하지 않고 다시 물음");

                // 본문 무효면 강제 반응 자체가 없다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 53);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                Card nick2 = S53PutPlay(g2, "50054");
                g2.VivianBlankedCards.Add(nick2);
                int promptsBefore = ui.Prompts.Count;
                int hand2 = g2.Hand.Count;
                g2.W91NickFurySrEnter(nick2);
                Check(ui.Prompts.Count == promptsBefore && g2.Hand.Count == hand2,
                    "닉 퓨리 50054: 본문 무효면 강제 반응 없음");
            }

            ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
