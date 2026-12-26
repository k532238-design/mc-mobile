using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>남은 근사 구조 개선 (2026-12-25) — 소드맨 타이밍·죽음은 죽지 않는다
    /// 대기열·잠입 버리기·어벤져스 본부 본문 무효·하늘 높이 제시 시점.</summary>
    public static partial class Program
    {
        private static Card AsPutPlay(Game g, PlayerState p, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = p;
            p.Play.Add(c);
            return c;
        }

        private static void ApproxStructure20261225(StubUi ui)
        {
            Section("남은 근사 구조 개선 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1. 소드맨 — 방어 선택 뒤 부스트가 뒤집힌 다음에야 제시되고,
            //    선언하면 소진 없이 그 공격을 받는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 61225);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Identity.Damage = 0;
                Card sw = AsPutPlay(g, g.Active, "58022");
                sw.MaxHp = 10;
                g.EncounterDeck.Insert(0, g.NewCard("01122"));   // 부스트 아이콘 1
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "방어 선택") return p.IndexOfTag("none");
                    int i = p.Options.FindIndex(o => o.Label.Contains("방어자로 선언한다"));
                    return i >= 0 ? i : -1;
                };
                g.VillainActivation();
                int defIdx = ui.Prompts.FindIndex(p => p.Title == "방어 선택");
                int swIdx = ui.Prompts.FindIndex(p =>
                    p.Options.Any(o => o.Label.Contains("방어자로 선언한다")));
                Check(defIdx >= 0 && swIdx > defIdx,
                    "소드맨 제시는 방어 선택 뒤 부스트 공개 시점",
                    "def=" + defIdx + " sw=" + swIdx);
                Check(g.Identity.Damage == 0 && sw.Damage == 3 && !sw.Exhausted,
                    "소드맨이 소진 없이 공격 2+부스트 1을 받음",
                    "id=" + g.Identity.Damage + " sw=" + sw.Damage + " exh=" + sw.Exhausted);
            }

            // 2. 죽음은 죽지 않는다 ★부스트 — 부스트 정리 뒤에 한 번만 활성화한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wonder-man", 61225);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                g.Identity.Damage = 0;
                Card reaper = g.NewCard("58026");
                reaper.Zone = Zone.Play;
                reaper.EngagedWith = g.Active;
                g.Minions.Add(reaper);
                Card boost = g.NewCard("58029");
                g.BoostCards.Add(boost);
                ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none") : -1;
                int log0 = g.Log.Count;
                g.ResolveBoostEffects(false);
                Check(g.Identity.Damage == 2,
                    "그림 리퍼가 활성화 뒤 한 번만 공격해 피해 2",
                    g.Identity.Damage.ToString());
                Check(g.EncounterDiscard.Contains(boost),
                    "부스트 카드는 활성화 전에 정리돼 버린 더미로 감");
                int queueIdx = g.Log.Skip(log0).ToList()
                    .FindIndex(s => s.Contains("이번 활성화 뒤 그림 리퍼"));
                int actIdx = g.Log.Skip(log0).ToList()
                    .FindIndex(s => s.StartsWith("죽음은 죽지 않는다: 그림 리퍼가 당신을 상대로 활성화합니다. (부스트)"));
                Check(queueIdx >= 0 && actIdx > queueIdx,
                    "예약 로그 뒤에 실제 활성화가 이어짐",
                    "queue=" + queueIdx + " act=" + actIdx);
            }

            // 3. 잠입 — 조우 덱이 모자라면 재섞지 않고 있는 카드만 버린다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther", 61225);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.EncounterDeck.Clear();
                g.EncounterDeck.Add(g.NewCard("01122"));
                g.EncounterDeck.Add(g.NewCard("01125"));
                int discard0 = g.EncounterDiscard.Count;
                int accel0 = g.MainAccel;
                g.SideSchemes.Clear(); g.Minions.Clear();
                g.Threat = 5;
                ui.Chooser = p => p.Title == "잠입" ? 4 : 0;   // 5장 버린다
                g.W95ResolveEvent(g.NewCard("51015"));
                Check(g.EncounterDeck.Count == 0 &&
                      g.EncounterDiscard.Count == discard0 + 2,
                    "잠입은 있는 2장만 버리고 재섞지 않음",
                    "deck=" + g.EncounterDeck.Count + " discard=" + g.EncounterDiscard.Count);
                Check(g.MainAccel == accel0 && g.Threat == 3,
                    "가속 토큰 없이 버린 2장만큼 위협 제거",
                    "accel=" + g.MainAccel + " threat=" + g.Threat);
            }

            // 4. 어벤져스 본부 — 본문이 무효면 행동할 수 없다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wonder-man", 61225);
                g.Hand.Clear();
                Card hq = AsPutPlay(g, g.Active, "58034");
                Card ally = g.NewCard("01020");
                ally.Zone = Zone.Hand;
                ally.Owner = g.Active;
                g.Active.Hand.Add(ally);
                g.VivianBlankedCards.Add(hq);
                ui.Chooser = p => 0;
                g.ResolveAvengersCompound(hq, g.Active);
                Check(!hq.Exhausted && g.Active.Hand.Contains(ally) && hq.Attachments.Count == 0,
                    "본문 무효인 어벤져스 본부는 소진·끼우기 없음");
            }

            // 5. 하늘 높이 — 지연 공개 부스트도 주어진 직후에 제시되고,
            //    공개 시점에 다시 묻지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "falcon", 61225);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Minions.Clear();
                Card sky = g.NewCard("53005");
                sky.Zone = Zone.Hand;
                sky.Owner = g.Active;
                g.Active.Hand.Add(sky);
                g.EncounterDeck.Insert(0, g.NewCard("01123"));   // 조우 덱 맨 위
                g.EncounterDeck.Insert(0, g.NewCard("01122"));   // 주어질 부스트(아이콘 1)
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "하늘 높이") return 0;
                    if (p.Title.Contains("교환")) return 1;
                    return -1;
                };
                g.DeferAttackBoost(g.Villain, 1,
                    () => g.DrawBoostCards(1, "근사 구조 테스트", BoostKind.Attack, 2, g.Villain));
                Check(ui.Prompts.Count(p => p.Title == "하늘 높이") == 1 &&
                      g.Active.Discard.Contains(sky),
                    "하늘 높이는 부스트가 주어진 직후 제시·사용됨");
                int icons = g.RevealPendingAttackBoostAmount(g.Villain, 2);
                Check(ui.Prompts.Count(p => p.Title == "하늘 높이") == 1 && icons == 1,
                    "공개 시점에 하늘 높이를 다시 묻지 않음",
                    "prompts=" + ui.Prompts.Count(p => p.Title == "하늘 높이") + " icons=" + icons);
            }
            ui.Chooser = p => 0;
        }
    }
}
