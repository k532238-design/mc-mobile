using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CleanupStage1B20261225(StubUi ui)
        {
            Section("정리 1단계 묶음 B — 대상 선택·취소 롤백·회복 기준·경미한 UX (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // A3 응급처치 — 세 재판 모두 적 포함 전 캐릭터, 피해 0도 후보, 자동 선택 없음
            foreach (string code in new[] { "01086", "12019", "22023" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Identity.Damage = 0;
                Card ally = CaPlay(g, g.Active, "01020"); ally.Damage = 0;
                g.Villain.Damage = 3;
                Card ev = CaHand(g, g.Active, code);
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                List<Card> tags = null;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    if (i >= 0) { tags = p.Options.Select(o => o.Tag as Card).ToList(); return i; }
                    return -1;
                };
                g.PlayCard(ev);
                Check(g.Villain.Damage == 1 && tags != null && tags.Contains(g.Identity) && tags.Contains(ally),
                    "A3 " + code + " 빌런 치료 가능, 피해 0 아이덴티티·동료도 후보(선택창 제시)",
                    "villainDmg=" + g.Villain.Damage + " tags=" + (tags == null ? "-" : tags.Count.ToString()));
            }
            // A3 취소 시 강제 치료 없이 롤백 (22023)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Villain.Damage = 3;
                Card ev = CaHand(g, g.Active, "22023");
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                int hand0 = g.Hand.Count;
                ui.Chooser = p => -1;
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev) && g.Hand.Count == hand0 && g.Villain.Damage == 3,
                    "A3 22023 대상 취소 시 플레이 롤백(강제 치료 없음)",
                    "hand " + hand0 + "->" + g.Hand.Count + " villainDmg=" + g.Villain.Damage);
            }
            ui.Chooser = p => 0;

            // B3 헬리캐리어 — 대상 먼저, 취소하면 소진·보너스 없음, 고른 플레이어에게 보너스
            foreach (string code in new[] { "01092", "10024", "59033", "29026" })
            {
                Game g = CaDuo(ui);
                Card heli = CaPlay(g, g.Players[0], code);
                ui.Chooser = p => -1;   // 대상 선택 취소
                g.ActivateCard(heli);
                Check(!heli.Exhausted && g.Players[0].HelicarrierBonus == 0 && g.Players[1].HelicarrierBonus == 0,
                    "B3 " + code + " 대상 취소 시 소진·보너스 없음",
                    "exh=" + heli.Exhausted + " b0=" + g.Players[0].HelicarrierBonus + " b1=" + g.Players[1].HelicarrierBonus);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Players[1]));
                    return i >= 0 ? i : -1;
                };
                g.ActivateCard(heli);
                Check(heli.Exhausted && g.Players[0].HelicarrierBonus == 0 && g.Players[1].HelicarrierBonus == 1,
                    "B3 " + code + " 고른 플레이어에게 비용 -1, 소진",
                    "exh=" + heli.Exhausted + " b0=" + g.Players[0].HelicarrierBonus + " b1=" + g.Players[1].HelicarrierBonus);
            }
            ui.Chooser = p => 0;

            // B4 사기 진작 — 대상 취소 시 롤백, 다른 히어로 선택 가능
            foreach (string code in new[] { "05032", "29019" })
            {
                Game g = CaDuo(ui);
                Card ev = CaHand(g, g.Players[0], code);
                for (int i = 0; i < 8; i++) CaHand(g, g.Players[0], "01088");
                int hand0 = g.Players[0].Hand.Count;
                ui.Chooser = p => -1;
                g.PlayCard(ev);
                Check(g.Players[0].Hand.Contains(ev) && g.Players[0].Hand.Count == hand0 &&
                      g.Players[0].Identity.TempAtk == 0 && g.Players[1].Identity.TempAtk == 0,
                    "B4 " + code + " 대상 취소 시 플레이 롤백",
                    "hand " + hand0 + "->" + g.Players[0].Hand.Count);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Players[1]) ||
                                                     ReferenceEquals(o.Tag, g.Players[1].Identity));
                    return i >= 0 ? i : -1;
                };
                g.PlayCard(ev);
                Check(g.Players[1].Identity.TempAtk == 1 && g.Players[1].Identity.TempThw == 1 &&
                      g.Players[1].Identity.TempDef == 1 && g.Players[0].Identity.TempAtk == 0,
                    "B4 " + code + " 다른 플레이어 히어로에게 +1/+1/+1",
                    "p1atk=" + g.Players[1].Identity.TempAtk);
            }
            ui.Chooser = p => 0;

            // D2 어퍼컷 — 대상 없으면 안내, 카드 소모
            foreach (string code in new[] { "01054", "18014", "21044" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear(); g.CrewVillains.Clear(); g.Villain = null;
                Card ev = CaHand(g, g.Active, code);
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                int log0 = g.Log.Count;
                ui.Chooser = p => 0;
                g.PlayCard(ev);
                Check(g.Log.Skip(log0).Any(l => l.Contains("대상이 없어 효과가 사라집니다")) && g.Discard.Contains(ev),
                    "D2 " + code + " 대상 없으면 안내 문구",
                    string.Join(" / ", g.Log.Skip(log0).Take(6)));
            }

            // A6 야간 간호사 — 치료 먼저, 그다음 상태 선택 버리기 (세 재판)
            foreach (string code in new[] { "09019", "64017", "56044" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card nurse = CaPlay(g, g.Active, code);
                nurse.Counters = 3;
                g.Identity.Damage = 2;
                g.Identity.Status |= Status.Stunned | Status.Confused;
                int dmgAtStatusPrompt = -1;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("기절"));
                    if (i >= 0) { dmgAtStatusPrompt = g.Identity.Damage; return i; }
                    return 0;
                };
                g.ActivateCard(nurse);
                Check(dmgAtStatusPrompt == 1 && g.Identity.Damage == 1 &&
                      !g.Identity.Stunned && g.Identity.Confused && nurse.Counters == 2 && nurse.Exhausted,
                    "A6 " + code + " 치료 후 상태 선택(기절만 버림)",
                    "dmgAtPrompt=" + dmgAtStatusPrompt + " dmg=" + g.Identity.Damage +
                    " stun=" + g.Identity.Stunned + " conf=" + g.Identity.Confused);
            }
            // A6 일상 형태는 후보 아님 — 히어로 없으면 비용 무손실 (세 재판)
            foreach (string code in new[] { "09019", "64017", "56044" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                g.Hand.Clear();
                Card nurse = CaPlay(g, g.Active, code);
                nurse.Counters = 3;
                ui.Chooser = p => 0;
                g.ActivateCard(nurse);
                Check(!nurse.Exhausted && nurse.Counters == 3,
                    "A6 " + code + " 일상 형태만 있으면 발동 불가·비용 무손실",
                    "exh=" + nurse.Exhausted + " counters=" + nurse.Counters);
            }
            // A6 56044 강인함 다중 — 1장만 버린다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card nurse = CaPlay(g, g.Active, "56044");
                nurse.Counters = 3;
                g.Identity.Damage = 1;
                g.Identity.ToughCards = 2;
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => o.Label.Contains("강인함"));
                    return i >= 0 ? i : 0;
                };
                g.ActivateCard(nurse);
                Check(g.Identity.ToughCards == 1 && g.Identity.Tough,
                    "A6 56044 강인함 상태 카드 1장만 버림",
                    "toughCards=" + g.Identity.ToughCards);
            }
            ui.Chooser = p => 0;

            // A9 혁신 — 피해 0 동료만 있어도/동료 없어도 제시 (세 재판)
            foreach (string code in new[] { "21058", "23021", "62016" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card ally = CaPlay(g, g.Active, "01020"); ally.Damage = 0;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => 0;
                Card spent = g.NewCard(code);
                if (code == "21058") g.MtsAfterResourceSpent(spent);
                else if (code == "23021") g.Wave4BAfterResourceSpent(spent);
                else g.W115AfterResourceSpent(spent);
                Check(ui.Prompts.Skip(prompts0).Any(p => p.Title == "혁신"),
                    "A9 " + code + " 피해 0 동료만 있어도 혁신 제시");
            }
            foreach (string code in new[] { "23021", "62016" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => 0;
                Card spent = g.NewCard(code);
                if (code == "23021") g.Wave4BAfterResourceSpent(spent);
                else g.W115AfterResourceSpent(spent);
                Check(ui.Prompts.Skip(prompts0).Any(p => p.Title == "혁신"),
                    "A9 " + code + " 동료가 없어도 혁신 제시(21058 기준)");
            }

            // B8 보존 — 항상 묻고, 피해 0이어도 발동 가능, 거절 가능 (세 재판)
            foreach (string code in new[] { "21064", "56051", "26021" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                g.Identity.Damage = 0;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p => -1;   // 넘어간다
                Card spent = g.NewCard(code);
                if (code == "21064") g.MtsAfterResourceSpent(spent);
                else if (code == "56051") g.W101AfterResourceSpent(spent);
                else g.Wave4BAfterResourceSpent(spent);
                Check(ui.Prompts.Skip(prompts0).Any(p => p.Title == "보존") && g.Identity.Damage == 0,
                    "B8 " + code + " 피해 0이어도 보존 제시·거절 가능");

                g.Identity.Damage = 2;
                ui.Chooser = p => 0;
                spent = g.NewCard(code);
                if (code == "21064") g.MtsAfterResourceSpent(spent);
                else if (code == "56051") g.W101AfterResourceSpent(spent);
                else g.Wave4BAfterResourceSpent(spent);
                Check(g.Identity.Damage == 1, "B8 " + code + " 수락하면 피해 1 치료",
                    "dmg=" + g.Identity.Damage);
            }
            ui.Chooser = p => 0;

            // D1 임기응변 — 양 재판 클릭 가능 + 자원 안내, 카드 자체는 남음
            foreach (string code in new[] { "10032", "20020" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card c = CaPlay(g, g.Active, code);
                int log0 = g.Log.Count;
                bool clickable = g.CanActivate(c);
                g.ActivateCard(c);
                Check(clickable && g.Log.Skip(log0).Any(l => l.Contains("자원으로 버려 만능 자원")) &&
                      g.Play.Contains(c) && !c.Exhausted,
                    "D1 " + code + " 클릭 가능·자원 사용 안내",
                    "clickable=" + clickable);
            }

            // C14 사이드 스텝 — 14015도 방어 카드 후속 반응(물처럼 흐르듯) 제시
            foreach (string code in new[] { "14015", "26019" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                CaPlay(g, g.Active, "26016");   // 물처럼 흐르듯
                CaHand(g, g.Active, code);
                for (int i = 0; i < 8; i++) CaHand(g, g.Active, "01088");
                g.Identity.Damage = 0;
                int villain0 = g.Villain.Damage;
                int prompts0 = ui.Prompts.Count;
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("none");
                    int i = p.Options.FindIndex(o => o.Label.Contains("사이드 스텝") || o.Label.Contains("옆걸음"));
                    if (i >= 0) return i;
                    if (p.Title == "물처럼 흐르듯") return 0;
                    return -1;
                };
                g.AttackPlayer(4, false, false, "라이노");
                Check(g.Identity.Damage == 1 && g.Villain.Damage == villain0 + 1 &&
                      ui.Prompts.Skip(prompts0).Any(p => p.Title == "물처럼 흐르듯"),
                    "C14 " + code + " 피해 3 방지 + 물처럼 흐르듯 후속 반응",
                    "idDmg=" + g.Identity.Damage + " villain " + villain0 + "->" + g.Villain.Damage);
            }
            ui.Chooser = p => 0;
            ui.MultiChooser = null; ui.PayOverride = null;
        }
    }
}
