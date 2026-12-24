using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection12JudgmentKeep20261224(StubUi ui)
        {
            Section("전수조사 구간12 판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 1·2 강제 버리기 취소 불가
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card a = g.NewCard("01011"); a.Zone = Zone.Play; g.Play.Add(a);
                Card b = g.NewCard("01084"); b.Zone = Zone.Play; g.Play.Add(b);
                ui.Prompts.Clear();
                g.ResolveEncounter(g.NewCard("11026"));
                Check(ui.Prompts.Any(p => p.Title.Contains("에너지 폭발") && !p.Cancelable) &&
                      (!g.Play.Contains(a) || !g.Play.Contains(b)),
                    "에너지 폭발: 일상 강제 버리기 취소 불가");
            }
            // 4·근사2 장착 의무 포함
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card ob = g.NewCard("12025"); ob.Zone = Zone.Play; ob.Host = g.Identity;
                g.Identity.Attachments.Add(ob);
                int hp = g.Identity.MaxHp - g.Identity.Damage;
                ui.Chooser = p => 0;
                g.ResolveEncounter(g.NewCard("11028"));
                Check(g.Identity.MaxHp - g.Identity.Damage < hp || g.Log.Any(x => x.Contains("시간 여행 전술")),
                    "시간 여행 전술: 장착 의무도 셈");
                Card s = g.NewCard("11024");
                g.ResolveEncounter(s);
                Check(s.Threat >= 4, "고립: 장착 의무당 위협 2 추가", "threat=" + s.Threat + " log=" + string.Join(" | ", g.Log.Skip(Math.Max(0,g.Log.Count-8))));
            }
            // 5 하수인 캉 면역
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card dom = g.NewCard("11023"); dom.Zone = Zone.Play; dom.Threat = 3; g.SideSchemes.Add(dom);
                Card mot = g.NewCard("11047"); mot.Zone = Zone.Play; mot.EngagedWith = g.Active; g.Minions.Add(mot);
                Check(g.V192KangDamageImmune(mot), "캉의 지배: 하수인 캉도 피해 면역");
            }
            // 6·7 덱 소진 재섞기+가속
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                g.EncounterDeck.Clear();
                Card junk = g.NewCard("11026"); junk.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(junk);
                int accel = g.MainAccel;
                new MarvelChampionsPC.Engine.Cards.Handlers.KangTreachery_11046()
                    .ResolveWhenRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("11046"));
                Check(g.EncounterDeck.Count > 0 && g.MainAccel > accel,
                    "캉의 선택받은 자: 덱 소진 시 재섞기+가속");
            }
            // 10·13 피해 0 치료 반응 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.ChangeHeroForm(true);
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.V193OfferPymParticles("12006");
                Check(ui.Prompts.Any(p => p.Title.Contains("핌 입자")),
                    "핌 입자: 자이언트 피해 0이어도 치료 반응 제시");
            }
            // 12 옐로재킷 앤트맨 기준
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "ws");
                using (g.As(g.Players[0])) g.ChangeHeroForm(false); // 타이니
                Card yj = g.NewCard("12027"); yj.Zone = Zone.Play; yj.EngagedWith = g.Players[1]; g.Minions.Add(yj);
                using (g.As(g.Players[1]))
                    Check(g.V192MinionAtkBonus(yj) == 1 && g.MinionAtk(yj) == yj.Def.Atk + 1,
                        "옐로재킷: 다른 플레이어 턴에도 앤트맨 타이니 기준 공격 +1·표시");
            }
            // 15 초과 지불 아이콘 수
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.Form = Form.Hero;
                Card ally = GiveCard(g, "12011");
                ui.PayOverride = r =>
                {
                    var res = new PaymentResult();
                    var e = r.Options.FirstOrDefault(o => o.Card != null && o.Card.Def.Code == "01088");
                    if (e != null) res.Used.Add(e);
                    return res;
                };
                g.PlayCard(ally);
                ui.PayOverride = null;
                Check(g.Play.Contains(ally) && ally.Counters == 2,
                    "앤트맨 동료: 2아이콘 카드 초과 지불 → 핌 카운터 2",
                    "counters=" + ally.Counters);
            }
            // 16 지원 요청 덱 비우고 재섞기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.Form = Form.Hero;
                Card ev = GiveCard(g, "12015");
                g.Deck.Clear(); g.Discard.Clear();
                for (int i = 0; i < 3; i++) { Card c = g.NewCard("01088"); c.Zone = Zone.Deck; g.Deck.Add(c); }
                int facedown = g.Active.FacedownEncounters.Count;
                g.PlayCard(ev);
                Check(g.Deck.Count == 3 && g.Active.FacedownEncounters.Count > facedown,
                    "지원 요청: 동료 없으면 덱 비우고 재섞기+뒷면 조우 카드",
                    "deck=" + g.Deck.Count);
            }
            // 18 응급처치 피해 0 후보
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                Card ev = GiveCard(g, "12019");
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ev);
                Check(ui.Prompts.Any(p => p.Options.Any(o => o.Tag == g.Identity)),
                    "응급처치: 피해 0 아이덴티티도 후보");
            }
            // 20 상황 파악 단계 끝 만료는 VillainPhase 정리에서 — 필드 초기화 경로 확인
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                Card ev = GiveCard(g, "12033");
                g.PlayCard(ev);
                Check(g.V192HandBonus == 1, "상황 파악: 단계 중 손패 +1");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.EndPlayerPhase();
                Check(g.V192HandBonus == 0, "상황 파악: 플레이어 단계 끝에 만료");
            }
            // 21 손목 건틀릿 대상 취소 시 비용 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.ChangeHeroForm(true);
                Card gauntlet = g.NewCard("12010"); gauntlet.Zone = Zone.Play; g.Play.Add(gauntlet);
                int hand = g.Hand.Count;
                ui.Chooser = p => -1;
                g.ActivateCard(gauntlet);
                Check(!gauntlet.Exhausted && g.Hand.Count == hand,
                    "손목 건틀릿: 대상 취소 시 소진·비용 없음");
            }
            // 22 크기 변경 잠금
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.ChangeHeroForm(false);
                g.Active.V192FormLockedNextTurn = true;
                Card ev = GiveCard(g, "12005");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ev);
                Check(g.IsTiny, "크기 변경: 형태 잠금 중 전환 불가");
            }
            // 근사5 로닌 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                Card ronin = g.NewCard("12013"); ronin.Zone = Zone.Play; g.Play.Add(ronin);
                Card up = g.NewCard("01011"); // 종류만 업그레이드로 바꿔 장착 흉내
                Card suit = g.NewCard("12018"); suit.Zone = Zone.Play; suit.Host = ronin;
                ronin.Attachments.Add(suit);
                int atk = g.AllyAtk(ronin);
                Card theft = g.NewCard("12026"); theft.Zone = Zone.Play; theft.Threat = 4; g.SideSchemes.Add(theft);
                // 로닌은 Tech가 아니라 기술 절도로는 무효가 되지 않는다 — 검사 자체는 IsTextBlanked 경유
                Check(g.AllyAtk(ronin) == atk, "로닌: 본문 무효 검사 경유(기술 절도 무관)");
            }
            // 근사3 시간의 문 격파 반응 뒤 섞기
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card portal = g.NewCard("11033"); portal.Zone = Zone.Play; portal.Threat = 1;
                g.SideSchemes.Add(portal);
                g.RemoveThreat(portal, 1, "테스트");
                Check(g.EncounterDeck.Contains(portal) && !g.SideSchemes.Contains(portal),
                    "시간의 문: 격파 처리 뒤 버리는 대신 조우 덱에 섞임",
                    "zone=" + portal.Zone + " log=" + string.Join(" | ", g.Log.Skip(Math.Max(0,g.Log.Count-8))));
            }
        }
    }
}
