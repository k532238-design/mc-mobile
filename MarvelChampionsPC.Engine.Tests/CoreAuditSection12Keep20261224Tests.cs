using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection12Keep20261224(StubUi ui)
        {
            Section("전수조사 구간12 확정 오류 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 1 인당 시작 위협 5장 + 캉 시간대 분리 스케일
            {
                Game g = NewDuo(ui);
                Check(g.SideSchemeBaseThreat(g.NewCard("11023")) == 6 &&
                      g.SideSchemeBaseThreat(g.NewCard("11033")) == 4 &&
                      g.SideSchemeBaseThreat(g.NewCard("11045")) == 6 &&
                      g.SideSchemeBaseThreat(g.NewCard("11050")) == 6 &&
                      g.SideSchemeBaseThreat(g.NewCard("12026")) == 4,
                    "인당 시작 위협: 2인에서 11023·11045·11050=6, 11033·12026=4");
                Game k = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                k.Villain.Damage = k.Villain.MaxHp; k.VillainDefeated(); k.KangProcessPendingPhaseEnd();
                Check(k.KangTimeSplit && k.SideSchemeBaseThreat(k.NewCard("11023")) == 3,
                    "인당 시작 위협: 캉 시간대 분리 중에는 1인 스케일");
            }
            // 2 3형태 형태 잠금 + 의무 소유자
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.Active.V192FormLockedNextTurn = true;
                g.ChangeHeroForm(true);
                Check(g.Form == Form.AlterEgo, "캐시 돌보기 잠금: 3형태 자발 전환 차단");
                g.ChangeHeroFormByEffect(false);
                Check(g.Form == Form.AlterEgo, "캐시 돌보기 잠금: 3형태 효과 전환 차단");
                g.Active.V192FormLockedNextTurn = false;
                g.ChangeHeroForm(true);
                Check(g.Form == Form.Hero, "잠금 해제 뒤 3형태 전환 가능");
                g.Active.SmFormLockedNextTurn = true;
                g.ChangeToAlterEgoByEffect();
                Check(g.Form == Form.Hero, "위협인가 재앙인가 잠금: 3형태 일상 전환 차단");
            }
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man", "ws");
                int h1 = g.Players[0].Hand.Count, h2 = g.Players[1].Hand.Count;
                ui.Chooser = p => p.Title.Contains("캐시 돌보기") ? 1 : 0;
                using (g.As(g.Players[1])) g.ResolveEncounter(g.NewCard("12025"));
                Check(g.Players[0].Hand.Count == h1 - 1 && g.Players[1].Hand.Count == h2 &&
                      g.Players[0].V192FormLockedNextTurn,
                    "캐시 돌보기: 스콧 랭 플레이어 손패·잠금으로 해결");
            }
            // 3 미래 무기 관통
            {
                Game g = NewSetup(ui, "kang", Difficulty.Normal, "temporal", "spider-man");
                Card w = g.NewCard("11015"); w.Zone = Zone.Play; w.Host = g.Villain;
                g.Villain.Attachments.Add(w);
                Check(g.EnemyAttackHasOverkill(g.Villain), "미래 무기: 카드 효과 공격에도 관통");
            }
            // 4 크기 증가·동상 활성화 후 처리
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card size = g.NewCard("12028"); size.Zone = Zone.Play; size.Host = g.Villain; size.Counters = 3;
                g.Villain.Attachments.Add(size);
                Card frost = g.NewCard("46002"); frost.Zone = Zone.Play; frost.Host = g.Villain;
                g.Villain.Attachments.Add(frost);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.VillainScheming("테스트");
                Check(size.Counters == 2 && !g.Villain.Attachments.Contains(frost),
                    "크기 증가·동상: 카드 효과 암약 뒤 카운터 감소·동상 회수");
                g.VillainAttacks("테스트");
                Check(size.Counters == 1, "크기 증가: 카드 효과 공격 뒤 카운터 감소");
                Card m = g.NewCard("01121"); m.Zone = Zone.Play; m.EngagedWith = g.Active; g.Minions.Add(m);
                Card size2 = g.NewCard("12028"); size2.Zone = Zone.Play; size2.Host = m; size2.Counters = 3;
                m.Attachments.Add(size2);
                g.MinionAttack(m, false, false);
                Check(size2.Counters == 2, "크기 증가: 하수인 직접 공격 뒤 카운터 감소");
            }
            // 5 강화 슈트 본문 무효
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                Card ally = g.NewCard("01011"); ally.Zone = Zone.Play; g.Play.Add(ally);
                int hp = ally.MaxHp;
                Card suit = g.NewCard("12018"); suit.Zone = Zone.Play; suit.Host = ally;
                ally.Attachments.Add(suit);
                g.RecalcIdentity();
                Check(ally.MaxHp == hp + 2, "강화 슈트: 동료 체력 +2");
                Card theft = g.NewCard("12026"); theft.Zone = Zone.Play; theft.Threat = 4;
                g.SideSchemes.Add(theft);
                g.RecalcIdentity();
                Check(ally.MaxHp == hp && g.V194CanHostReinforcedSuit,
                    "강화 슈트: 기술 절도 본문 무효면 +2·최대 1장 제한 해제");
            }
            // 6 캉 하수인 의무 보너스 1회·활성화 대상 기준
            {
                Game g = NewDuo(ui);
                Card m = g.NewCard("11047"); m.Zone = Zone.Play; m.EngagedWith = g.Players[0];
                g.Minions.Add(m);
                Card ob = g.NewCard("12025"); ob.Zone = Zone.Play; g.Players[1].Play.Add(ob);
                using (g.As(g.Players[1]))
                {
                    Check(g.Wave1BMinionAtkBonus(m) == 1 && g.Wave1BMinionSchBonus(m) == 1 &&
                          g.MinionAtk(m) == 2,
                        "캉(시간의 지배자): 활성화 대상 의무 1장당 공격·암약 +1 한 번만");
                }
            }
            // 7 캉의 분노 각 플레이어 네메시스
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                string n1 = g.Players[0].HeroDeck.NemesisMinion;
                string n2 = g.Players[1].HeroDeck.NemesisMinion;
                new MarvelChampionsPC.Engine.Cards.Handlers.Wave2MainScheme_KangWrath()
                    .OnMainSchemeRevealed(MarvelChampionsPC.Engine.Cards.CardSystem.Runtime(g), g.NewCard("11013"));
                g.DuoEachPlayerMainSchemeRevealed(g.NewCard("11013"));
                Check(g.Minions.Count(m => m.Def.Code == n1) == 1 &&
                      g.Minions.Count(m => m.Def.Code == n2) == 1 &&
                      g.Minions.First(m => m.Def.Code == n1).EngagedWith == g.Players[0] &&
                      g.Minions.First(m => m.Def.Code == n2).EngagedWith == g.Players[1],
                    "캉의 분노: 각자 네메시스 1장씩 자기와 교전(중복 소환 없음)");
            }
            // 8 오염된 시간의 흐름 1회만
            {
                Game g = NewDuo(ui, "kang", Difficulty.Normal, "temporal", "ant-man", "ws");
                Card s = g.NewCard("11022");
                int prompts = 0;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("오염된 시간의 흐름")) { prompts++; return 1; }
                    return p.Cancelable ? -1 : 0;
                };
                g.ResolveEncounter(s);
                Check(prompts == 2 && s.Threat == s.Def.BaseThreat + 4,
                    "오염된 시간의 흐름: 각 플레이어 1회, 위협 +4까지만",
                    prompts + "/" + s.Threat);
            }
            // 9 시간 속에 얼어붙다 직접 준비 경로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-america");
                g.Form = Form.Hero; g.Identity.Exhausted = true;
                Card frozen = g.NewCard("11016"); frozen.Zone = Zone.Play; frozen.Host = g.Identity;
                g.Identity.Attachments.Add(frozen);
                ui.Chooser = p => 0;
                g.Wave1HeroSpecial();
                Check(g.Identity.Exhausted && !g.Identity.Attachments.Contains(frozen),
                    "시간 속에 얼어붙다: 카드 효과 준비 대신 버려짐");
            }
            // 10 집단 의식·법을 집행하다 저지 필터
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.ChangeHeroForm(false);
                g.Threat = 5;
                var def = CardDatabase.All.Values.First(d => d.TextEn != null && d.TextEn.Contains("Patrol") && d.Kind == CardType.Minion);
                Card pm = g.NewCard(def.Code); pm.Zone = Zone.Play; pm.EngagedWith = g.Active; g.Minions.Add(pm);
                Card ev = GiveCard(g, "12004");
                ui.Prompts.Clear(); ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ev);
                Check(ui.Prompts.All(p => p.Options.All(o => o.Tag != g.MainScheme)),
                    "집단 의식: 순찰 중 메인 음모 후보 제외");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "ant-man");
                g.Threat = 5;
                var def = CardDatabase.All.Values.First(d => d.TextEn != null && d.TextEn.Contains("Patrol") && d.Kind == CardType.Minion);
                Card pm = g.NewCard(def.Code); pm.Zone = Zone.Play; pm.EngagedWith = g.Active; g.Minions.Add(pm);
                GiveCard(g, "12031");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label != null && o.Label.Contains("법을 집행하다"));
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.ChangeHeroForm(false);
                Check(ui.Prompts.All(p => p.Options.All(o => o.Tag != g.MainScheme)),
                    "법을 집행하다: 순찰 중 메인 음모 후보 제외");
            }
            // 번역·데이터
            Check(CardDatabase.Get("12025").Text.Contains("•") &&
                  !Game.HasBoostStarEffect(CardDatabase.Get("12028")),
                "12025 선택지 표기 · 12028 없는 ★부스트 제거");
        }
    }
}
