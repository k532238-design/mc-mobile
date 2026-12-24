using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간19 일부 킵(2026-12-24): E8·E9·P1·P2·P3 + 번역·데이터 표 4).</summary>
    public static partial class Program
    {
        private static void CoreAuditSection19E8P3Keep20261224(StubUi ui)
        {
            Section("전수조사 구간19 E8-E9·P1-P3·번역데이터 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => 0;

            // E8 파워 맨(21012) — "until the end of the phase": 플레이어 페이즈 끝에 만료
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 19012);
                g.Form = Form.Hero;
                Card pm = g.NewCard("21012"); pm.Zone = Zone.Play; pm.MaxHp = pm.Def.Hp; pm.Counters = 2;
                g.Play.Add(pm);
                ui.Chooser = p => p.Title == "파워 맨" ? 0 : 0;   // 기 카운터 1개 → 공격 +2
                g.ActivateCard(pm);
                Check(pm.TempAtk == 2 && pm.Counters == 1, "E8 파워 맨 기 1개 → 이번 단계 공격 +2",
                    $"tempAtk={pm.TempAtk} counters={pm.Counters}");
                g.EndOfPlayerPhase();
                Check(pm.TempAtk == 0, "E8 파워 맨 보정은 플레이어 페이즈 끝에 만료(빌런 단계로 안 넘어감)",
                    "tempAtk=" + pm.TempAtk);
            }

            // E9 양자 마법(21040) — 자기 자신은 후보에서 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock", 19040);
                g.TestFreePlay = true; g.Form = Form.Hero;
                Card target = g.NewCard("21044"); target.Zone = Zone.Discard; g.Discard.Add(target);
                bool selfOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title != null && p.Title.StartsWith("양자 마법"))
                        selfOffered = p.Options.Any(o => o.Tag is Card c && c.Def.Code == "21040");
                    return 0;
                };
                Card ev = g.TestAddToHand("21040");
                g.PlayCard(ev);
                Check(!selfOffered, "E9 양자 마법 후보에 자기 자신이 없다");
                Check(g.Hand.Contains(target) && !g.Hand.Contains(ev),
                    "E9 양자 마법은 다른 버린 카드를 손에 넣고 자신은 버린 더미에 남는다");
            }
            // E9 버린 더미에 자기 자신뿐이면 롤백(비용·카드 유지)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "adam-warlock", 19041);
                g.TestFreePlay = true; g.Form = Form.Hero;
                g.Discard.Clear();
                ui.Chooser = p => 0;
                Card ev = g.TestAddToHand("21040");
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "E9 양자 마법 후보가 없으면 플레이 롤백");
            }

            // P1 집단 공격(21016) — 동료 선택 취소 시 카드·소진 롤백
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 19016);
                g.TestFreePlay = true; g.Form = Form.Hero;
                var allies = new[] { "21011", "21012", "21013" }
                    .Select(code => { Card a = g.NewCard(code); a.Zone = Zone.Play; a.MaxHp = a.Def.Hp; g.Play.Add(a); return a; })
                    .ToList();
                int picks = 0;
                ui.Chooser = p => p.Title != null && p.Title.StartsWith("집단 공격")
                    ? (picks++ == 0 ? 0 : -1) : 0;
                Card ev = g.TestAddToHand("21016");
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "P1 집단 공격 동료 선택 취소 시 카드 손으로 롤백");
                Check(allies.All(a => !a.Exhausted), "P1 집단 공격 취소 시 동료 소진 없음");
            }

            // P2 광속(21010) — 가능하면 형태 변경 강제(취소 불가)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 19010);
                g.TestFreePlay = true; g.Form = Form.Hero;
                ui.Chooser = p => -1;   // 형태 반응 거절
                g.MtsChangeForm("21002", "테스트");
                Check(g.Active.SpectrumForm == "21002", "P2 사전 조건 감마 형태");
                bool cancelable = true;
                ui.Chooser = p =>
                {
                    if (p.Title == "광속") { cancelable = p.Cancelable; return -1; }   // 취소 시도
                    return -1;
                };
                Card ev = g.TestAddToHand("21010");
                g.PlayCard(ev);
                Check(!cancelable, "P2 광속 형태 변경 창은 취소 불가");
                Check(g.Active.SpectrumForm != "21002" && Game.IsSpectrumForm(g.Active.SpectrumForm),
                    "P2 광속은 취소해도 형태가 바뀐다", g.Active.SpectrumForm);
            }
            // P2 감마 폭발(21007) — 형태 변경을 건너뛰고 피해만 줄 수 없다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spectrum", 19007);
                g.TestFreePlay = true; g.Form = Form.Hero;
                ui.Chooser = p => -1;
                g.MtsChangeForm("21003", "테스트");   // 포톤
                int dmg0 = g.Villain.Damage;
                ui.Chooser = p => p.Title == "감마" ? -1 : 0;   // 형태 반응만 거절, 대상은 고름
                Card ev = g.TestAddToHand("21007");
                g.PlayCard(ev);
                Check(g.Active.SpectrumForm == "21002", "P2 감마 폭발은 감마 형태로 강제 변경",
                    g.Active.SpectrumForm);
                Check(g.Villain.Damage == dmg0 + 7, "P2 감마 폭발 피해 7",
                    (g.Villain.Damage - dmg0).ToString());
            }

            // P3 결전 준비(21022) — 소진일 때만 묻는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 19022);
                g.Form = Form.Hero;
                foreach (Card c in g.Hand.ToList()) g.DiscardFromHand(c);
                PutPlay(g, "21022");
                Card rtr = g.Play.First(c => c.Def.Code == "21022");
                g.Identity.Exhausted = false;
                int before = ui.Prompts.Count(p => p.Title == "결전 준비");
                ui.Chooser = p => 0;
                g.MtsOnFormChangedResponses();
                Check(ui.Prompts.Count(p => p.Title == "결전 준비") == before && g.Play.Contains(rtr),
                    "P3 결전 준비는 준비 상태면 묻지 않는다");
                g.Identity.Exhausted = true;
                g.MtsOnFormChangedResponses();
                Check(!g.Identity.Exhausted && !g.Play.Contains(rtr),
                    "P3 결전 준비는 소진일 때 버려 준비시킨다");
            }

            // 번역·데이터 표 4)
            Check(CardDatabase.All["21041"].TextEn.Contains("[physical]") &&
                  !CardDatabase.All["21041"].TextEn.Contains("[physics]"),
                "번역 21041 textEn [physics]->[physical]");
            Check(CardDatabase.All["21032"].TextEn.Contains("spend [energy][mental]"),
                "번역 21032 textEn 공백 복원");
            Check(CardDatabase.All["21001b"].TextEn.Contains("facedown.\n<i>Power Down</i>"),
                "번역 21001b textEn 줄바꿈");
            Check(CardDatabase.All["21031b"].TextEn.Contains("card.\n<b>Action</b>"),
                "번역 21031b textEn 줄바꿈");
            Check(CardDatabase.All["21023"].DeckLimit == 1 &&
                  CardDatabase.All["21024"].DeckLimit == 1 &&
                  CardDatabase.All["21025"].DeckLimit == 1,
                "데이터 21023·21024·21025 deckLimit 1");
            ui.Chooser = p => 0;
        }
    }
}
