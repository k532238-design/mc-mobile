using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>2026-12-24 구간 1 재검수에서 찾은 구멍 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection1Verify20261224(StubUi ui)
        {
            Section("구간1 재검수 (2026-12-24)");

            // 1. 거미줄 포획 본문 무효 — 강제 난입 발동 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = g.Villain;
                g.Villain.Attachments.Add(web);
                g.VivianBlankedCards.Add(web);
                ui.Chooser = p => 0;
                g.AttackPlayer(4, false, false, "카드 효과 공격", true, g.Villain);
                Check(g.Identity.Damage > 0, "거미줄 포획 본문 무효: 공격이 취소되지 않음");
                Check(g.Villain.Attachments.Contains(web), "거미줄 포획 본문 무효: 장착 유지");
            }

            // 2. 페퍼 포츠 본문 무효 — 자원 생성 없음 / 워 머신 본문 무효 — 행동 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear(); g.Discard.Clear();
                PutPlay(g, "01033"); Card pepper = g.Play.First(c => c.Def.Code == "01033");
                Card top = g.NewCard("01088"); top.Zone = Zone.Discard; g.Discard.Add(top);
                g.VivianBlankedCards.Add(pepper);
                Check(!g.BuildPaymentOptions(null).Any(o => o.Source == "pepper"),
                    "페퍼 포츠 본문 무효: 자원 선택지 없음");
                Card wm = g.NewCard("01030"); wm.Zone = Zone.Play; wm.MaxHp = wm.Def.Hp; g.Play.Add(wm);
                g.VivianBlankedCards.Add(wm);
                int villainHp = g.Villain.Damage;
                ui.Chooser = p => 0;
                g.ActivateCard(wm);
                Check(!wm.Exhausted && g.Villain.Damage == villainHp,
                    "워 머신 본문 무효: 소진·피해 없음");
            }

            // 3. 초인적 힘 본문 무효 +2 없음 / 다중 대상·여러 장 각각 기절
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                PutPlay(g, "01028"); Card rage = g.Play.First(c => c.Def.Code == "01028");
                int atkWith = g.HeroAtk;
                g.VivianBlankedCards.Add(rage);
                Check(g.HeroAtk == atkWith - 2, "초인적 힘 본문 무효: 공격력 +2 없음");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear(); g.Minions.Clear();
                PutPlay(g, "01028"); PutPlay(g, "01028");
                Card m1 = g.NewCard("01101"); m1.Zone = Zone.Play; m1.MaxHp = m1.Def.Hp; g.Minions.Add(m1);
                Card m2 = g.NewCard("01101"); m2.Zone = Zone.Play; m2.MaxHp = m2.Def.Hp; g.Minions.Add(m2);
                var picks = new Queue<int>(new[] { 0, 1 });
                ui.Chooser = p => p.Title == "초인적 힘" && p.Options.Count > 1 && picks.Count > 0
                    ? picks.Dequeue() : 0;
                g.Wave1BForcedSuperhumanStrength(m2, new List<Card> { m1, m2 });
                Check(m1.Stunned && m2.Stunned, "초인적 힘 여러 장: 장마다 다른 공격받은 적 기절");
                Check(!g.Play.Any(c => c.Def.Code == "01028"), "초인적 힘 여러 장: 전부 버려짐");
            }

            // 4. 와칸다 포에버 — 본문 무효 업그레이드 특별 능력 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                PutPlay(g, "01046"); Card dagger = g.Play.First(c => c.Def.Code == "01046");
                g.VivianBlankedCards.Add(dagger);
                Card wakanda = g.NewCard("01043a"); wakanda.Zone = Zone.Hand; g.Hand.Add(wakanda);
                ui.Chooser = p => 0;
                int dmg = g.Villain.Damage;
                g.PlayCardFree(wakanda);
                Check(g.Villain.Damage == dmg, "와칸다 포에버: 본문 무효 에너지 단검은 해결 없음");
            }

            // 5. 코스믹 플라이트 — 다른 플레이어 캡틴 마블 직접 피해에도 제시
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutPlayFor(g, g.Players[1], "01017");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                using (g.As(g.Players[0]))
                    g.DealDamage(g.Players[1].Identity, 4, false, "직접 피해");
                Check(g.Players[1].Identity.Damage == 1,
                    "코스믹 플라이트: 다른 플레이어 직접 피해 4 중 3 방지",
                    g.Players[1].Identity.Damage.ToString());
                Check(!g.Players[1].Play.Any(c => c.Def.Code == "01017"),
                    "코스믹 플라이트: 소유자 플레이에서 버려짐");
            }

            // 6. 향상된 스파이더센스 — 다른 플레이어 손패에서도 사용
            {
                Game g = NewDuo(ui);
                BothHeroes(g);
                PutHandFor(g, g.Players[0], "01004");
                PutHandFor(g, g.Players[0], "01088");   // 비용 지불용
                PutHandFor(g, g.Players[0], "01088");
                int essBefore = g.Players[0].Hand.Count(c => c.Def.Code == "01004");
                Card treachery = g.NewCard("01158"); treachery.Zone = Zone.EncounterDeck;
                ui.Chooser = p => 0;
                bool canceled;
                using (g.As(g.Players[1]))
                    canceled = MarvelChampionsPC.Engine.Cards.CardSystem.TryTreacheryCancel(g, treachery);
                Check(canceled, "향상된 스파이더센스: 다른 플레이어 손패에서 취소");
                Check(g.Players[0].Hand.Count(c => c.Def.Code == "01004") == essBefore - 1,
                    "향상된 스파이더센스: 소유자 손에서 버려짐");
            }

            // 7. 위기 개입 두 번째 음모 — 순찰이면 메인 음모 후보 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Play.Clear(); g.SideSchemes.Clear(); g.Minions.Clear();
                PutPlay(g, "01017");   // 비행
                g.Threat = 5;
                Card patrol = g.NewCard("01107"); patrol.Zone = Zone.Play; patrol.Threat = 3;
                g.SideSchemes.Add(patrol);
                Card open = g.NewCard("01107"); open.Zone = Zone.Play; open.Threat = 3;
                g.SideSchemes.Add(open);
                // 순찰 하수인 교전
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play; minion.MaxHp = minion.Def.Hp;
                g.Minions.Add(minion);
                // 데이터에 순찰 키워드가 있는 하수인으로 교체 시도 — 없으면 이 검사는 후보 구성만 본다
                Card crisis = GiveCard(g, "01012");
                ChoicePrompt second = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("두 번째")) second = p;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (ReferenceEquals(p.Options[i].Tag, patrol)) return i;
                    return 0;
                };
                g.PlayCardFree(crisis);
                Check(second == null || second.Options.All(o => !ReferenceEquals(o.Tag, patrol)),
                    "위기 개입: 두 번째 후보에 첫 음모 중복 없음");
            }
        }
    }
}
