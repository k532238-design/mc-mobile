using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 8(미즈 마블·토르) 후속 킵 수정 회귀 테스트.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection8Keep20261224(StubUi ui)
        {
            Section("전수조사 구간8 후속 킵 (2026-12-24)");

            // 1. 레드 대거(05002) — 조종권이 넘어가도 소유자 손으로 반환
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel", "spider-man");
                Card dagger = PutPlayFor(g, g.Players[1], "05002");
                dagger.Owner = g.Players[0];
                // 조종자(P2) 손패에 서로 다른 자원 2종을 채운다
                using (g.As(g.Players[1]))
                {
                    g.Hand.Clear();
                    foreach (string code in new[] { "01088", "01089", "01090", "01088" })
                    {
                        Card r = g.NewCard(code); r.Zone = Zone.Hand; g.Hand.Add(r);
                    }
                    ui.Chooser = p => 0;
                    // 서로 다른 종류 2개(에너지+정신)를 내도록 결제 선택을 고정한다
                    ui.PayOverride = r =>
                    {
                        if (r.Title != "레드 대거") return null;
                        var res = new PaymentResult();
                        var e = r.Options.FirstOrDefault(o => o.Type == "energy");
                        var m = r.Options.FirstOrDefault(o => o.Type == "mental");
                        if (e != null) res.Used.Add(e);
                        if (m != null) res.Used.Add(m);
                        return res;
                    };
                    bool saved = g.OfferRedDaggerSave(dagger);
                    ui.PayOverride = null;
                    Check(saved && g.Players[0].Hand.Contains(dagger) && !g.Players[1].Hand.Contains(dagger),
                        "레드 대거: 소유자 손으로 반환(조종자 손 아님)");
                }
            }

            // 2. 레이디 시프(06002) — 사용 여부 창, 거절하면 준비 안 됨
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;
                Card sif = GiveCard(g, "06002");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title.Contains("레이디 시프") ? 1 : 0;   // 거절
                g.PlayCard(sif);
                Check(ui.Prompts.Any(p => p.Title.Contains("레이디 시프")) && g.Identity.Exhausted,
                    "레이디 시프: 사용 여부 창이 뜨고 거절하면 준비 안 됨");
                // 수락하면 준비
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g2.Form = Form.Hero;
                g2.Identity.Exhausted = true;
                Card sif2 = GiveCard(g2, "06002");
                ui.Chooser = p => 0;
                g2.PlayCard(sif2);
                Check(!g2.Identity.Exhausted, "레이디 시프: 수락하면 토르 준비");
            }

            // 3. 발키리(06012) — 사용 여부 창, 거절하면 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                Card minion = g.NewCard("01124"); minion.Zone = Zone.Play; g.Minions.Add(minion);
                Card valk = GiveCard(g, "06012");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title.Contains("발키리") && p.Message.Contains("반응으로") ? 1 : 0;
                g.PlayCard(valk);
                Check(ui.Prompts.Any(p => p.Title.Contains("발키리")) && minion.Damage == 0,
                    "발키리: 사용 여부 창이 뜨고 거절하면 피해 없음");
            }

            // 4. 아스가르드를 위하여(06004) — 탐색 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.AlterEgo;
                // 덱에 아스가르드 카드 2장을 심는다
                foreach (string code in new[] { "06009", "06010" })
                {
                    Card c = g.NewCard(code); c.Zone = Zone.Deck; g.Deck.Insert(0, c);
                }
                Card ev = GiveCard(g, "06004");
                int handBefore = g.Hand.Count;
                ui.Prompts.Clear();
                ui.Chooser = p => -1;   // 취소 시도
                g.PlayCard(ev);
                Check(g.Hand.Any(c => c.Def.Code == "06009" || c.Def.Code == "06010"),
                    "아스가르드를 위하여: 취소해도 탐색해 손에 넣음",
                    "hand " + handBefore + " → " + g.Hand.Count);
            }

            // 5. 덱 버리기 — 재셔플 후 더 버리지 않음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Deck.Clear();
                for (int i = 0; i < 2; i++) { Card c = g.NewCard("01088"); c.Zone = Zone.Deck; g.Deck.Add(c); }
                g.Discard.Clear();
                for (int i = 0; i < 10; i++) { Card c = g.NewCard("01089"); c.Zone = Zone.Discard; g.Discard.Add(c); }
                int facedownBefore = g.Active.FacedownEncounters.Count;
                var gone = g.DiscardTopCards(5, "테스트");
                Check(gone.Count == 2 && g.Active.FacedownEncounters.Count == facedownBefore + 1,
                    "덱 버리기: 덱이 비면 재셔플+뒷면 조우 1장, 새 덱에서 더 버리지 않음",
                    "gone=" + gone.Count);
            }

            // 6. 전투의 분노(06018) — 피해 방지 시 비용 미지불, 강인함은 예외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Form = Form.Hero; g.Play.Clear(); g.Minions.Clear();
                Card fury = g.NewCard("06018"); fury.Zone = Zone.Play; g.Play.Add(fury);
                g.Identity.Exhausted = true;
                g.ChampionsImmuneCards.Add(g.Identity);   // 피해 방지(면역) 상황
                ui.Chooser = p => 0;
                g.OfferWave1BAfterHeroAttack(null, true);
                Check(g.Play.Contains(fury) && g.Identity.Exhausted,
                    "전투의 분노: 피해 방지 시 비용 미지불 — 버리지 않고 준비 안 됨");
            }

            // 7. 미즈 마블 형태 유전 — 방어 이벤트(필사의 방어) 경로
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card dd = GiveCard(g, "09015");   // 필사의 방어 [[방어]] 이벤트
                ui.Prompts.Clear();
                // 필사의 방어와 형태 유전만 수락하고 다른 방어 난입은 넘긴다
                bool ddUsed = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "형태 유전") return 0;
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "09015");
                    if (pick >= 0 && !ddUsed) { ddUsed = true; return pick; }
                    return p.Cancelable ? -1 : 0;
                };
                int defense = g.OfferDefenseBoosts(1);
                Check(defense == 3 && g.Hand.Contains(dd) && g.Identity.Exhausted
                      && ui.Prompts.Any(p => p.Title == "형태 유전"),
                    "형태 유전: 방어 이벤트 뒤에도 반응 제시·손으로 반환",
                    "defense=" + defense + " prompts=" + string.Join(",", ui.Prompts.Select(p => p.Title + ":" + string.Join("/", p.Options.Select(o => o.Label)))));
            }

            // 8. 에디슨의 거대 로봇 본문 무효 — 플레이어 단계 끝에 만료
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                Card robot = g.NewCard("05028"); robot.Zone = Zone.Play; g.Minions.Add(robot);
                g.Wave1BlankTextThisPhase(robot);
                Check(g.IsTextBlanked(robot), "에디슨 로봇: 단계 중 본문 무효");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.EndOfPlayerPhase();
                Check(!g.IsTextBlanked(robot), "에디슨 로봇: 플레이어 단계 끝에 본문 무효 만료");
            }

            // 9. 아홉 왕국의 수호자(06003) — 조우 덱 재섞기 공용 훅(가속 토큰)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                g.EncounterDeck.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Card c = g.NewCard("01109"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c);
                }
                g.EncounterDiscard.Clear();
                int accelBefore = g.MainAccel;
                Card ev = GiveCard(g, "06003");
                ui.Chooser = p => 0;
                g.PlayCard(ev);
                Check(g.MainAccel == accelBefore + 1 && g.EncounterDeck.Count == 3,
                    "아홉 왕국의 수호자: 하수인 못 찾으면 공용 재섞기+가속 1",
                    "accel " + accelBefore + "→" + g.MainAccel);
            }

            // 10. 토머스 에디슨(05027) — 교전 상대 없으면 면역 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ms-marvel");
                Card ed = g.NewCard("05027"); ed.Zone = Zone.Play; ed.EngagedWith = null; g.Minions.Add(ed);
                Card other = g.NewCard("01124"); other.Zone = Zone.Play; other.EngagedWith = g.Active; g.Minions.Add(other);
                Check(!g.Wave1DamageImmune(ed), "토머스 에디슨: 교전 상대 없으면 면역 없음");
                ed.EngagedWith = g.Active;
                Check(g.Wave1DamageImmune(ed), "토머스 에디슨: 같은 플레이어와 다른 하수인 교전 중이면 면역");
            }

            // 11. 묵직한 일격(06015) — 아이덴티티 장착 무기·본문 무효 무기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                Card mj = g.NewCard("06009"); mj.Zone = Zone.Play; mj.Host = g.Identity;
                g.Identity.Attachments.Add(mj);
                Card ev = GiveCard(g, "06015");
                ui.Chooser = p => 0;
                g.OfferWave1BAttackInterrupts();
                Check(mj.Exhausted && g.AttackBoost == 3,
                    "묵직한 일격: 아이덴티티 장착 무기도 소진 후보",
                    "boost=" + g.AttackBoost);
                // 본문 무효 무기만 있으면 제안하지 않는다
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g2.Form = Form.Hero;
                Card mj2 = g2.NewCard("06009"); mj2.Zone = Zone.Play; g2.Play.Add(mj2);
                g2.VivianBlankedCards.Add(mj2);
                GiveCard(g2, "06015");
                ui.Chooser = p => 0;
                g2.OfferWave1BAttackInterrupts();
                Check(!mj2.Exhausted && g2.AttackBoost == 0,
                    "묵직한 일격: 본문 무효 무기는 후보 제외");
            }

            // 12. 팀워크(06032) 공격 경로 — 비용 검사·지불
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                Card ally = g.NewCard("06002"); ally.Zone = Zone.Play; g.Play.Add(ally);
                // 손패를 팀워크 1장만으로 — 비용 증가 카드가 있어도 기본 비용 0이라
                // 비용 검사는 통과하되, 자원 없이도 동료 소진·부스트가 적용되는지 본다.
                g.Hand.Clear();
                Card tw = g.NewCard("06032"); tw.Zone = Zone.Hand; g.Hand.Add(tw);
                ui.Chooser = p => 0;
                g.OfferWave1BAttackInterrupts();
                Check(ally.Exhausted && g.AttackBoost == g.AllyAtk(ally) && !g.Hand.Contains(tw),
                    "팀워크 공격: 동료 소진+공격력 가산+카드 버림",
                    "boost=" + g.AttackBoost);
            }

            // 13. 본문 무효 검사 6장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g.Form = Form.Hero;
                int maxBefore = g.MainSchemeMax;
                Card watch = g.NewCard("06031"); watch.Zone = Zone.Play; g.Play.Add(watch);
                Check(g.MainSchemeMax == maxBefore + 4, "감시 아래: 목표 위협 +4");
                g.VivianBlankedCards.Add(watch);
                Check(g.MainSchemeMax == maxBefore, "감시 아래: 본문 무효면 +4 없음");
                Card helm = g.NewCard("06010"); helm.Zone = Zone.Play; g.Play.Add(helm);
                int hpBonus = g.Wave1BHeroHpBonus();
                g.VivianBlankedCards.Add(helm);
                Check(hpBonus == 5 && g.Wave1BHeroHpBonus() == 0,
                    "토르의 투구: 본문 무효면 체력 보정 없음");
                Card down = g.NewCard("05033"); down.Zone = Zone.Play; g.Play.Add(down);
                int rec = g.HeroRec;
                g.VivianBlankedCards.Add(down);
                Check(g.HeroRec == rec - 2, "다운 타임: 본문 무효면 회복 보정 없음");
                // 자원 핸들러(06008·06034) — 결제 선택지 생성 경로로 확인
                Card god = g.NewCard("06008"); god.Zone = Zone.Play; g.Play.Add(god);
                Check(g.BuildPaymentOptions(null).Any(o => o.Card == god),
                    "천둥의 신: 자원 선택지 생성");
                g.VivianBlankedCards.Add(god);
                Check(!g.BuildPaymentOptions(null).Any(o => o.Card == god),
                    "천둥의 신: 본문 무효면 자원 없음");
                Card phys = g.NewCard("06034"); phys.Zone = Zone.Play; phys.Counters = 3; g.Play.Add(phys);
                Check(g.BuildPaymentOptions(null).Any(o => o.Card == phys),
                    "향상된 체격: 자원 선택지 생성");
                g.VivianBlankedCards.Add(phys);
                Check(!g.BuildPaymentOptions(null).Any(o => o.Card == phys),
                    "향상된 체격: 본문 무효면 자원 없음");
                // 야른비외른(06019) 본문 무효면 제안 없음
                Card jarn = g.NewCard("06019"); jarn.Zone = Zone.Play; g.Play.Add(jarn);
                g.VivianBlankedCards.Add(jarn);
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.OfferJarnbjorn(g.Villain);
                Check(!ui.Prompts.Any(p => p.Title.Contains("야른비외른")),
                    "야른비외른: 본문 무효면 제안 없음");
            }
        }
    }
}
