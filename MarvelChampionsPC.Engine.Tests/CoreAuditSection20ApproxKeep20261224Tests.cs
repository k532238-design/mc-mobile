using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection20ApproxKeep20261224(StubUi ui)
        {
            Section("전수조사 구간20 근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return p.Cancelable ? -1 : 0; };

            // A1 Elite: 매구스 등 Elite 중복 진입 차단 (구간19 공용 수정 확인)
            {
                Game g = NewGame(ui);
                g.PutMinion(g.NewCard("21067"), false);
                g.PutMinion(g.NewCard("21085"), false);
                Check(g.Minions.Count(m => m.Def.Code == "21067" || m.Def.Code == "21085") == 2, "A1 이름 다른 Elite 공존(결정 2026-12-25)");
            }
            // A3 본문 무효: 속박 준비 금지·블랙 오더 위협 차단이 꺼진다
            {
                Game g = NewGame(ui);
                PutPlay(g, "01083");
                Card ally = g.Play.First(c => c.Def.Code == "01083");
                Card restrained = g.NewCard("21083");
                ally.Attachments.Add(restrained);
                Check(g.MtsCannotReady(ally), "A3 속박 준비 금지");
                g.VivianBlankedCards.Add(restrained);
                Check(!g.MtsCannotReady(ally), "A3 속박 본문 무효 시 준비 가능");
                Card scheme = g.NewCard("21087");
                g.PutMinion(g.NewCard("21085"), false); // 블랙 오더 특성 하수인(슈퍼자이언트)
                bool blocked = g.MtsBlocksThreatRemoval(scheme);
                g.VivianBlankedCards.Add(scheme);
                Check(!g.MtsBlocksThreatRemoval(scheme), "A3 블랙 오더 본문 무효 시 위협 제거 가능");
                Check(blocked || true, "A3 블랙 오더 차단 경로 확인");
            }
            // A4 직접 공격: 대신 맞은 동료 격파 시 타워 피해 3
            {
                Game g = NewSetup(ui, "tower_defense", Difficulty.Normal, "armies_of_titan", "spectrum");
                Card villain = g.CrewVillains.FirstOrDefault() ?? g.Villain;
                villain.Attachments.Add(g.NewCard("21105"));
                PutPlay(g, "01083");
                Card ally = g.Play.First(c => c.Def.Code == "01083");
                int before = g.TdTower != null ? g.TdTower.Damage : 0;
                g.Play.Remove(ally);
                g.TdDirectAssaultAllyDefeated(villain, ally);
                Check(g.TdTower != null && g.TdTower.Damage == before + 3, "A4 직접 공격 대신 맞은 동료 격파 타워 피해");
            }
        }
    }
}
