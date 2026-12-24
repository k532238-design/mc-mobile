using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간19 확정 오류 E5~E7 킵 (2026-12-24).
    /// E5 펄서 실드(21009)는 방어 선언 뒤에만(2P 교차 방어 포함) ·
    /// E6 트롤 핍(21032)은 전 플레이어 손패에서, 공격받을 때만 ·
    /// E7 라디오액티브 맨(21027)은 취소된 활성화에서 강제 반응 미발동.
    /// </summary>
    public static partial class Program
    {
        // 난입 창에서 해당 카드 선택지를 고르고, 방어 창에서는 지정 태그를 고른다.
        private static Func<ChoicePrompt, int> S19E57Chooser(string cardName, string defenseTag, List<string> titles)
        {
            return p =>
            {
                if (titles != null) titles.Add(p.Title);
                if (p.Title == "방어 선택")
                {
                    int di = p.IndexOfTag(defenseTag);
                    return di >= 0 ? di : p.IndexOfTag("none");
                }
                for (int i = 0; i < p.Options.Count; i++)
                    if (p.Options[i].Enabled && p.Options[i].Label != null &&
                        p.Options[i].Label.Contains(cardName))
                        return i;
                if (p.Title == cardName) return 0;
                return p.Cancelable ? -1 : 0;
            };
        }

        private static void CoreAuditSection19E5E7Keep20261224(StubUi ui)
        {
            Section("전수조사 구간19 E5~E7 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // ── E5a. 펄서 실드: 기본 방어 선언 뒤에 제시되어 변신·준비·방어 +2 ──
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21002", "테스트");   // 감마 형태
                g.Hand.Clear();
                Card shield = PutHandFor(g, g.Active, "21009");
                PutHandFor(g, g.Active, "01088");     // 에너지 자원
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("펄서 실드", "hero", titles);
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(titles.IndexOf("방어 선택") >= 0 && titles.IndexOf("펄서 실드") > titles.IndexOf("방어 선택"),
                    "E5 펄서 실드: 방어 선언 뒤에 제시",
                    string.Join(",", titles));
                Check(g.Active.SpectrumForm == "21004", "E5 펄서 실드: 펄서 형태로 변신", g.Active.SpectrumForm);
                Check(!g.Identity.Exhausted, "E5 펄서 실드: 방어 소진 뒤 준비");
                Check(g.Identity.Damage == 2, "E5 펄서 실드: 방어력 1+2로 피해 5→2", g.Identity.Damage.ToString());
                Check(!g.Hand.Contains(shield), "E5 펄서 실드: 사용한 카드는 손패에서 나감");
            }

            // ── E5b. 방어하지 않으면 펄서 실드는 제시되지 않는다 ──
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21002", "테스트");
                g.Hand.Clear();
                Card shield = PutHandFor(g, g.Active, "21009");
                PutHandFor(g, g.Active, "01088");
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("펄서 실드", "none", titles);
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(!titles.Contains("펄서 실드"), "E5 펄서 실드: 방어하지 않으면 미제시",
                    string.Join(",", titles));
                Check(g.Hand.Contains(shield) && g.Active.SpectrumForm == "21002" && g.Identity.Damage == 5,
                    "E5 펄서 실드: 미방어 시 카드·형태 그대로, 피해 5",
                    $"form {g.Active.SpectrumForm} dmg {g.Identity.Damage}");
            }

            // ── E5c. 비공격 피해 창에서도 펄서 실드는 제시되지 않는다 ──
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21002", "테스트");
                g.Hand.Clear();
                Card shield = PutHandFor(g, g.Active, "21009");
                PutHandFor(g, g.Active, "01088");
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("펄서 실드", "none", titles);
                g.HitIdentity(3, "테스트 비공격 피해");
                Check(!titles.Contains("펄서 실드") && g.Hand.Contains(shield) && g.Identity.Damage == 3,
                    "E5 펄서 실드: 비공격 피해에는 미제시",
                    string.Join(",", titles) + " dmg " + g.Identity.Damage);
            }

            // ── E5d. 2P 교차 방어: 스펙트럼이 다른 플레이어를 막을 때 제시 ──
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "spectrum");
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Form = Form.Hero; p1.Form = Form.Hero;
                ui.Chooser = p => -1;
                using (g.As(p1)) g.MtsChangeForm("21002", "테스트");   // 감마 형태
                p0.Hand.Clear(); p1.Hand.Clear();
                Card shield = PutHandFor(g, p1, "21009");
                PutHandFor(g, p1, "01088");
                g.ActiveIndex = 0;
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("펄서 실드", "crosshero:1", titles);
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(titles.Contains("펄서 실드"), "E5 펄서 실드: 2P 교차 방어에서 제시",
                    string.Join(",", titles));
                Check(p1.SpectrumForm == "21004" && !p1.Identity.Exhausted,
                    "E5 펄서 실드: 교차 방어 뒤 펄서 변신·준비", p1.SpectrumForm);
                Check(p1.Identity.Damage == 2 && p0.Identity.Damage == 0,
                    "E5 펄서 실드: 교차 방어 피해는 스펙트럼이 방어력 3으로 받음",
                    $"p0 {p0.Identity.Damage} p1 {p1.Identity.Damage}");
                Check(!p1.Hand.Contains(shield), "E5 펄서 실드: 교차 방어에서 카드 소모");
            }

            // ── E5e. 최선의 방어…(공격 값으로 방어) 선언 뒤에도 펄서 실드 제시 ──
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21002", "테스트");   // 감마: 공격 1+2
                g.Hand.Clear();
                PutHandFor(g, g.Active, "25020");     // 최선의 방어…
                PutHandFor(g, g.Active, "21009");
                PutHandFor(g, g.Active, "01088");
                PutHandFor(g, g.Active, "01088");
                var titles = new List<string>();
                var bestChooser = S19E57Chooser("펄서 실드", "bestdefense", titles);
                ui.Chooser = p => p.Title.Contains("최선의 방어") ? 0 : bestChooser(p);
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(titles.Contains("펄서 실드") && g.Active.SpectrumForm == "21004" && !g.Identity.Exhausted,
                    "E5 펄서 실드: 최선의 방어 선언 뒤 제시·변신·준비", string.Join(",", titles));
                Check(g.Identity.Damage == 4,
                    "E5 펄서 실드: 감마→펄서로 공격 값 방어 3→1, 피해 5-1=4", g.Identity.Damage.ToString());
            }

            // ── E5f. 단호한 방어 선언 뒤에도 펄서 실드 제시(방어력 +2 반영) ──
            {
                Game g = NewSetup(ui, "ebony_maw", Difficulty.Normal, "black_order", "spectrum");
                g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21002", "테스트");
                PutPlay(g, "32189");                  // 단호한 방어
                g.Threat = 5;
                g.Hand.Clear();
                PutHandFor(g, g.Active, "21009");
                PutHandFor(g, g.Active, "01088");
                PutHandFor(g, g.Active, "01088");
                PutHandFor(g, g.Active, "01088");
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("펄서 실드", "w6determined", titles);
                g.AttackPlayer(5, false, false, "테스트 공격", true, g.Villain);
                Check(titles.Contains("펄서 실드") && g.Active.SpectrumForm == "21004" && !g.Identity.Exhausted,
                    "E5 펄서 실드: 단호한 방어 선언 뒤 제시·변신·준비", string.Join(",", titles));
                Check(g.Identity.Damage == 0 && g.Threat == 3,
                    "E5 펄서 실드: 단호한 방어 위협 제거 5-(1+2)=2", $"threat {g.Threat} dmg {g.Identity.Damage}");
            }

            // ── E6a. 트롤 핍: 다른 플레이어 손패에서, 공격받은 플레이어 조종으로 ──
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "captain-marvel");
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                p0.Form = Form.Hero; p1.Form = Form.Hero;
                p0.Hand.Clear(); p1.Hand.Clear();
                Card pip = PutHandFor(g, p1, "21032");
                PutHandFor(g, p1, "01088");   // 에너지
                PutHandFor(g, p1, "01089");   // 정신
                g.ActiveIndex = 0;
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("트롤 핍", "none", titles);
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(p0.Play.Contains(pip) && pip.Owner == p0,
                    "E6 트롤 핍: 다른 플레이어 손패에서 공격받은 플레이어 조종으로 등장");
                Check(pip.Tough, "E6 트롤 핍: 강인함을 가진 채 등장");
                Check(!p1.Hand.Contains(pip) && p1.Hand.Count == 0,
                    "E6 트롤 핍: 비용은 들고 있던 플레이어가 지불",
                    "p1 hand " + p1.Hand.Count);
                Check(p0.Identity.Damage == 3, "E6 트롤 핍: 등장만으로 공격 피해는 막지 않음",
                    p0.Identity.Damage.ToString());
            }

            // ── E6b. 비공격 피해 창에서는 트롤 핍이 제시되지 않는다 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card pip = PutHandFor(g, g.Active, "21032");
                PutHandFor(g, g.Active, "01088");
                PutHandFor(g, g.Active, "01089");
                var titles = new List<string>();
                ui.Chooser = S19E57Chooser("트롤 핍", "none", titles);
                g.HitIdentity(3, "테스트 비공격 피해");
                Check(!titles.Contains("트롤 핍") && g.Hand.Contains(pip) && g.Identity.Damage == 3,
                    "E6 트롤 핍: 비공격 피해에는 미제시",
                    string.Join(",", titles) + " dmg " + g.Identity.Damage);
            }

            // ── E7a. 라디오액티브 맨: 기절로 취소된 활성화에서는 강제 반응 없음 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear(); g.SideSchemes.Clear(); g.Hand.Clear();
                Card ally = g.NewCard("01050");
                ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; ally.Owner = g.Active;
                g.Play.Add(ally);
                Card rm = g.NewCard("21027");
                rm.Zone = Zone.Play; rm.MaxHp = rm.Def.Hp; rm.EngagedWith = g.Active;
                g.Minions.Add(rm);
                rm.Status |= Status.Stunned;
                ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : (p.Cancelable ? -1 : 0);
                g.MinionActivation(rm);
                Check(!rm.Stunned && g.Identity.Damage == 0 && ally.Damage == 0,
                    "E7 라디오액티브 맨: 취소된 활성화에서는 피해 1 강제 반응 없음",
                    $"id {g.Identity.Damage} ally {ally.Damage}");
            }

            // ── E7b. 실제로 활성화하면 조종 캐릭터 각각 피해 1 ──
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear(); g.SideSchemes.Clear(); g.Hand.Clear();
                Card ally = g.NewCard("01050");
                ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; ally.Owner = g.Active;
                g.Play.Add(ally);
                Card rm = g.NewCard("21027");
                rm.Zone = Zone.Play; rm.MaxHp = rm.Def.Hp; rm.EngagedWith = g.Active;
                g.Minions.Add(rm);
                int atk = rm.Def.Atk;
                ui.Chooser = p => p.IndexOfTag("none") >= 0 ? p.IndexOfTag("none") : (p.Cancelable ? -1 : 0);
                g.MinionActivation(rm);
                Check(g.Identity.Damage == atk + 1 && ally.Damage == 1,
                    "E7 라디오액티브 맨: 활성화 뒤 조종 캐릭터 각각 피해 1",
                    $"atk {atk} id {g.Identity.Damage} ally {ally.Damage}");
            }
        }
    }
}
