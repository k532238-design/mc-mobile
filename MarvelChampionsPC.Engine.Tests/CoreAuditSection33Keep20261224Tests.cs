using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static Card S33Put(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = g.Active;
            g.Play.Add(c);
            return c;
        }

        private static Card S33PutFor(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = c.Def.Hp;
            c.Owner = p;
            p.Play.Add(c);
            return c;
        }

        private static Card S33Hand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = g.Active;
            g.Hand.Add(c);
            return c;
        }

        private static Card S33Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = m.Def.Hp;
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CoreAuditSection33Keep20261224(StubUi ui)
        {
            Section("전수조사 구간33 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 록슬라이드 보복 1 (이중 합산 금지)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                Card rock = S33Put(g, "33013");
                Check(g.RetaliateOf(rock) == 1, "E1 록슬라이드 보복 1", g.RetaliateOf(rock).ToString());
            }

            // E2 신속한 응징 — 경호 하수인이 있으면 빌런 피해 없음 / 없으면 4
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                S33Minion(g, "01120");   // 무장 경비원(경호)
                int vd = g.Villain.Damage;
                Card ev = S33Hand(g, "34019");
                ui.Chooser = p => 0;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == vd, "E2 신속한 응징 — 경호 중 빌런 피해 없음",
                    g.Villain.Damage.ToString());
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g2.Form = Form.Hero;
                int vd2 = g2.Villain.Damage;
                Card ev2 = S33Hand(g2, "34019");
                g2.PlayCardFree(ev2);
                Check(g2.Villain.Damage == vd2 + 4, "E2 신속한 응징 — 경호 없으면 빌런 피해 4",
                    g2.Villain.Damage.ToString());
            }

            // E3 소울 시스터즈 — 스톰 편성, 피닉스 동료 인정·준비·치료
            {
                Check(DeckRules.TeamUpHeroMatches("storm", "34035") &&
                      DeckRules.TeamUpHeroMatches("phoenix", "34035") &&
                      !DeckRules.TeamUpHeroMatches("cyclops", "34035"),
                    "E3 소울 시스터즈 덱 편성 — 피닉스·스톰 모두 가능");
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm", "cyclops");
                PlayerState storm = g.Players[0];
                g.ActiveIndex = 0;
                storm.Form = Form.Hero;
                storm.Identity.Exhausted = true;
                storm.Identity.Damage = 3;
                Card phoenixAlly = S33PutFor(g, storm, "33002");
                phoenixAlly.Exhausted = true;
                phoenixAlly.Damage = 2;
                Card sisters = GiveCard(g, "34035");
                ui.Chooser = p => 0;
                Check(g.PlayBlockReason(sisters) == null,
                    "E3 소울 시스터즈 — 스톰 아이덴티티+피닉스 동료로 플레이 가능",
                    g.PlayBlockReason(sisters) ?? "");
                g.PlayCard(sisters);
                Check(!storm.Identity.Exhausted && storm.Identity.Damage == 1 &&
                      !phoenixAlly.Exhausted && phoenixAlly.Damage == 0,
                    "E3 소울 시스터즈 — 스톰 아이덴티티·피닉스 동료 준비·치료 2",
                    storm.Identity.Damage + "/" + phoenixAlly.Damage);
            }

            // E4 유토피아·데인저 룸 — OnAllyEnter 공용 훅, 중복 제시 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g.Form = Form.Hero;
                Card utopia = S33Put(g, "33020");
                g.Identity.Exhausted = true;
                Card ally = S33Put(g, "33013");
                ui.Chooser = p => 0;
                g.OnAllyEnter(ally);   // 효과로 놓는 경로 대표
                Check(utopia.Exhausted && !g.Identity.Exhausted,
                    "E4 유토피아 — 효과로 놓은 X-Men 동료에도 반응");
                // 손패 플레이에서 거절하면 다시 묻지 않는다(중복 호출 제거)
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g2.Form = Form.Hero;
                S33Put(g2, "33020");
                int utopiaPrompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title == "유토피아") { utopiaPrompts++; return -1; }
                    return 0;
                };
                Card rock = GiveCard(g2, "33013");
                g2.PlayCard(rock);
                Check(utopiaPrompts == 1, "E4 유토피아 — 손패 플레이 시 1회만 제시",
                    utopiaPrompts.ToString());
                // 데인저 룸도 공용 훅에서
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g3.Form = Form.AlterEgo;
                Card room = S33Put(g3, "33021");
                Card ally3 = S33Put(g3, "33013");
                ui.Chooser = p => 0;
                g3.OnAllyEnter(ally3);
                Check(room.Exhausted && ally3.Attachments.Any(a => g3.HasTrait(a, "Training")),
                    "E4 데인저 룸 — 효과로 놓은 X-Men 동료에도 반응해 훈련 장착");
            }

            // E5+A3 사이킥 주의 돌리기 — 경호 중에도 빌런을 대체 대상으로, 압살 이월, 본문 무효 미제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                S33Minion(g, "01120");   // 경호
                Card attacker = S33Minion(g, "01132");
                g.Villain.Status &= ~Status.Tough; g.Villain.ToughCards = 0;
                S33Hand(g, "34033");
                for (int i = 0; i < 4; i++) S33Hand(g, "01088");
                int vd = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == "psychicmisdirection");
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains(g.Villain.Name));
                    return i >= 0 ? i : 0;
                };
                // 공격자가 하수인일 때 빌런은 "다른 적"이라 경호가 선택을 막으면 안 된다.
                // (공격자가 빌런이면 빌런 자신은 different enemy가 아니라 고를 수 없다.)
                g.AttackPlayer(3, false, false, "테스트 공격", true, attacker);
                Check(g.Villain.Damage == vd + 3,
                    "E5 사이킥 주의 돌리기 — 경호 중에도 빌런이 대신 받음",
                    g.Villain.Damage + " id=" + g.Identity.Damage + " log=" + string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 8))));
                // 압살 이월: 체력 1 하수인이 대신 받으면 초과분이 빌런에게
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g2.Form = Form.Hero;
                Card minion = S33Minion(g2, "01132");
                minion.Damage = minion.MaxHp - 1;
                S33Hand(g2, "34033");
                for (int i = 0; i < 4; i++) S33Hand(g2, "01088");
                int vd2 = g2.Villain.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => (o.Tag as string) == "psychicmisdirection");
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains(minion.Name));
                    return i >= 0 ? i : 0;
                };
                g2.AttackPlayer(3, true, false, "테스트 공격", true, g2.Villain);
                Check(g2.Villain.Damage == vd2 + 2,
                    "A3 사이킥 주의 돌리기 — 원 공격 압살 초과분 빌런에게",
                    g2.Villain.Damage.ToString());
                // 본문 무효면 선택지 비활성
                Game g3 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g3.Form = Form.Hero;
                S33Minion(g3, "01132");
                Card mis = S33Hand(g3, "34033");
                g3.VivianBlankedCards.Add(mis);
                for (int i = 0; i < 4; i++) S33Hand(g3, "01088");
                bool? enabled = null;
                ui.Chooser = p =>
                {
                    foreach (Choice o in p.Options)
                        if ((o.Tag as string) == "psychicmisdirection") enabled = o.Enabled;
                    int i = p.Options.FindIndex(o => (o.Tag as string) == "none");
                    return i >= 0 ? i : 0;
                };
                g3.AttackPlayer(2, false, false, "테스트 공격", true, g3.Villain);
                Check(enabled == false, "A3 사이킥 주의 돌리기 — 본문 무효면 비활성");
            }

            // E6 사이킥 추가타 — 다음 기본 행동 1회만 소비
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                Card ally = S33Put(g, "33013");
                int baseAtk = g.AllyAtk(ally);
                g.W63PsychicKicker(ally);
                Check(g.AllyAtk(ally) == baseAtk + 2 && ally.TempAtk == 2,
                    "E6 사이킥 추가타 — 적용 중 공격 +2");
                int vd = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.AllyAttack(ally, g.Villain);
                Check(g.Villain.Damage == vd + baseAtk + 2 && ally.TempAtk == 0 && ally.TempThw == 0,
                    "E6 사이킥 추가타 — 기본 공격 1회 뒤 보정 종료",
                    g.Villain.Damage + "/" + ally.TempAtk);
                ally.Exhausted = false;
                int vd2 = g.Villain.Damage;
                g.AllyAttack(ally, g.Villain);
                Check(g.Villain.Damage == vd2 + baseAtk,
                    "E6 사이킥 추가타 — 두 번째 기본 공격에는 보정 없음",
                    g.Villain.Damage.ToString());
                // 저지로 소비
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g2.Form = Form.Hero;
                Card ally2 = S33Put(g2, "33013");
                int baseThw = g2.AllyThw(ally2);
                g2.Threat = 10;
                g2.W63PsychicKicker(ally2);
                ui.Chooser = p => 0;
                g2.AllyThwart(ally2, g2.MainScheme);
                Check(g2.Threat == 10 - (baseThw + 2) && ally2.TempThw == 0,
                    "E6 사이킥 추가타 — 기본 저지 1회 뒤 보정 종료",
                    g2.Threat + "/" + ally2.TempThw);
            }

            // E7 비행 특성 — 다른 출처가 지워지지 않음
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", "iceman");
                g.Players[0].Form = Form.Hero;
                g.Players[1].Form = Form.Hero;
                S33PutFor(g, g.Players[0], "34005");   // 피닉스 슈트
                S33PutFor(g, g.Players[1], "46006");   // 아이스 슬라이드
                g.RefreshGrantedTraits();
                Check(g.HasTrait(g.Players[0].Identity, "Aerial") &&
                      g.HasTrait(g.Players[1].Identity, "Aerial") &&
                      g.Players[0].Aerial && g.Players[1].Aerial,
                    "E7 비행 — 피닉스 슈트·아이스 슬라이드 모두 특성 유지");
                // 날개 형태(56032) 부여와 이탈 시 해제
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g2.Form = Form.Hero;
                Card winged = S33Put(g2, "56032");
                g2.RefreshGrantedTraits();
                bool wingedAerial = g2.HasTrait(g2.Identity, "Aerial") && g2.Active.Aerial;
                g2.DiscardFromPlay(winged);
                g2.RefreshGrantedTraits();
                Check(wingedAerial && !g2.HasTrait(g2.Identity, "Aerial"),
                    "E7 비행 — 날개 형태 부여·이탈 시 해제");
                // 자가 추진 활공(04039) 라운드 임시 비행
                g2.Active.AerialRoundTemp = true;
                g2.RefreshGrantedTraits();
                Check(g2.HasTrait(g2.Identity, "Aerial"),
                    "E7 비행 — 자가 추진 활공 임시 비행 특성 유지");
            }

            // E8 전술적 탁월함 — 위협이 없어도 전술 카드 회수
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g.Form = Form.Hero;
                g.Threat = 0;
                foreach (Card s in g.SideSchemes) s.Threat = 0;
                Card tactic = g.NewCard("33005");
                tactic.Zone = Zone.Discard;
                g.Discard.Add(tactic);
                Card ev = S33Hand(g, "33010");
                ui.Chooser = p => 0;
                g.PlayCardFree(ev);
                Check(g.Hand.Contains(tactic),
                    "E8 전술적 탁월함 — 위협 0이어도 전술 카드 회수");
            }

            // P1 정의에 대한 열정 — 나눠 제거하는 한 번의 제거량에는 보정 1회
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                g.Threat = 3;
                Card side = g.NewCard("01107");
                side.Zone = Zone.Play;
                side.Threat = 3;
                g.SideSchemes.Add(side);
                Card ev = g.NewCard("34018");
                g.OfferEventBoost(ev);
                g.EventThreatBonus = 1;   // 정의에 대한 열정을 비용으로 쓴 상황
                int amountPrompts = 0;
                ui.Chooser = p =>
                {
                    // 제거량 선택: 처음엔 2, 그다음엔 첫 선택지
                    int i = p.Options.FindIndex(o => o.Label.Contains("위협 2 제거"));
                    if (i >= 0 && amountPrompts++ == 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains(g.MainScheme.Name));
                    return i >= 0 ? i : 0;
                };
                new MutantPeacekeepersHandler().ResolveEvent(CardSystem.Runtime(g), ev, null);
                Check(g.Threat == 0 && side.Threat == 2,
                    "P1 뮤턴트 평화유지군 — 분할 제거 전체에 보정 +1만",
                    g.Threat + "/" + side.Threat);
                g.EndEventBoost();
            }

            // P2 도탄 빔 — 두 번째 대상도 경호 제한
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g.Form = Form.Hero;
                Card guard = S33Minion(g, "01120");
                guard.MaxHp = 10;   // 첫 피해로 격파되면 두 번째 문장에서 빌런을 칠 수 있다(FAQ)
                Card up = g.NewCard("33005");
                up.Zone = Zone.Play;
                up.Host = g.Villain;
                g.Villain.Attachments.Add(up);
                int vd = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains(guard.Name));
                    if (i >= 0) return i;
                    i = p.Options.FindIndex(o => o.Label.Contains(g.Villain.Name));
                    return i >= 0 ? i : 0;
                };
                Card ev = S33Hand(g, "33009");
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == vd && guard.Damage >= 3,
                    "P2 도탄 빔 — 경호 중 두 번째 피해로 빌런을 고를 수 없음",
                    g.Villain.Damage + "/" + guard.Damage);
            }

            // P3 정신 교감 — 사이클롭스 카드는 사이클롭스 영웅 셋 카드
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                S33Put(g, "34003");   // 사이클롭스 동료(피닉스 셋)
                Card inDiscard = g.NewCard("34003");
                inDiscard.Zone = Zone.Discard;
                g.Discard.Add(inDiscard);
                int counters = g.W63ForceFront.Counters;
                bool? returnEnabled = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "정신 교감" && p.Options.Count > 0)
                    {
                        returnEnabled = p.Options[0].Enabled;
                        return p.Options.Count - 1;   // 파워 카운터 선택
                    }
                    return 0;
                };
                Card ev = S33Hand(g, "34023");
                g.PlayCardFree(ev);
                Check(returnEnabled == false && !g.Hand.Contains(inDiscard) &&
                      g.W63ForceFront.Counters == counters + 2,
                    "P3 정신 교감 — 버린 더미의 사이클롭스 동료(34003)는 회수 대상 아님");
            }

            // P4+A5 데인저 룸 — 발동자 선택, 이미 훈련이면 안내
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", "phoenix");
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Form = Form.AlterEgo;
                p1.Form = Form.AlterEgo;
                g.ActiveIndex = 0;
                Card room = S33PutFor(g, p0, "33021");
                foreach (PlayerState pl in g.Players)
                {
                    Card tr = g.NewCard("33015");
                    tr.Zone = Zone.Deck;
                    tr.Owner = pl;
                    pl.Deck.Insert(0, tr);
                }
                Card ally = S33PutFor(g, p0, "33013");
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains(p1.Label));
                    return i >= 0 ? i : 0;
                };
                g.OnAllyEnter(ally);
                Card attached = ally.Attachments.FirstOrDefault(a => g.HasTrait(a, "Training"));
                Check(room.Exhausted && attached != null && attached.Owner == p1,
                    "P4 데인저 룸 — 고른 플레이어(2P)의 덱에서 탐색해 장착");
                // 이미 훈련이 붙은 동료
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g2.Form = Form.AlterEgo;
                S33Put(g2, "33021");
                Card ally2 = S33Put(g2, "33013");
                Card tr2 = g2.NewCard("33015");
                tr2.Zone = Zone.Play;
                tr2.Host = ally2;
                ally2.Attachments.Add(tr2);
                ui.Chooser = p => 0;
                g2.OnAllyEnter(ally2);
                Check(g2.Log.Any(l => l.Contains("데인저 룸") && l.Contains("이미")),
                    "A5 데인저 룸 — 이미 훈련이 있으면 안내 로그");
            }

            // A1 잿더미에서의 부활 — 인쇄 체력까지만
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                S33Put(g, "34006");
                g.Identity.MaxHp = 10;   // 명예 엑스맨 등으로 최대 +1인 상황
                g.Identity.Damage = 9;
                ui.Chooser = p => 0;
                bool rose = g.W63TryRiseFromTheAshes();
                Check(rose && g.Identity.Damage == 1 && g.W63ForceFront.Counters == 0,
                    "A1 잿더미에서의 부활 — 최대 10에서 인쇄 9까지만 회복",
                    g.Identity.Damage.ToString());
            }

            // A2 정신 지배 — 장착물만 떠나면 하수인 복귀
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                Card host = S33Minion(g, "01132");
                g.W63ConvertMinionToAlly(host);
                Card mc = g.NewCard("34009");
                mc.Zone = Zone.Play;
                mc.Host = host;
                mc.Owner = g.Active;
                host.Attachments.Add(mc);
                g.DiscardFromPlay(mc);
                Check(g.Minions.Contains(host) && host.OriginalDef == null &&
                      !g.Play.Contains(host) && host.EngagedWith == g.Active,
                    "A2 정신 지배 — 장착물 이탈 시 하수인으로 복귀·교전");
            }

            // A4 유전자 치료 — 빌런 압살 판정, 본문 무효면 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                Card gt = g.NewCard("33030");
                gt.Zone = Zone.Play;
                gt.Host = g.Villain;
                g.Villain.Attachments.Add(gt);
                bool overkill = g.EnemyAttackHasOverkill(g.Villain);
                g.VivianBlankedCards.Add(gt);
                Check(overkill && !g.EnemyAttackHasOverkill(g.Villain),
                    "A4 유전자 치료 — 빌런 압살 판정·본문 무효면 없음");
            }

            // 본문 무효 — 피닉스 포스 강제 반응·특성, 아이덴티티 능력
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "phoenix", 33);
                g.Form = Form.Hero;
                Card front = g.W63ForceFront;
                g.VivianBlankedCards.Add(front);
                g.W63RemovePower(front.Counters);
                Check(g.W63ForceFront.Def.Code == "34002a" && !g.W63Unleashed && !g.W63Restrained,
                    "본문 무효 — 피닉스 포스 강제 뒤집기·억제/해방 특성 없음");
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "cyclops", 33);
                g2.Form = Form.Hero;
                g2.VivianBlankedCards.Add(g2.Identity);
                ui.Chooser = p => 0;
                bool handled = g2.W63HeroSpecial();
                Check(handled && g2.Villain.Damage == 0,
                    "본문 무효 — 옵틱 블래스트 사용 불가");
            }
        }
    }
}
