using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 14 덩어리 A 확정 오류 1~7 킵 수정(2026-12-24) 회귀 테스트.
    /// 1) 부스트 아이콘 세기 보정(15024 +1·15009 ±1·15001a 대체) 전 경로
    /// 2) 15024 시작 위협 2[per_hero] 3) 15023 ★ 판정
    /// 4) (저지) 순찰 필터 15012·15013·15030·16003·16043·16041
    /// 5) 15014 경호 6) 16036 경호 7) 15028 빌런 단계 수
    /// </summary>
    public static partial class Program
    {
        private static Card S14Minion(Game g, string code, int hp)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play; m.MaxHp = hp; m.Damage = 0; m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static Card S14Scheme(Game g, string code, int threat)
        {
            Card s = g.NewCard(code);
            s.Zone = Zone.Play; s.Threat = threat;
            g.SideSchemes.Add(s);
            return s;
        }

        /// <summary>조우 덱 맨 위에 지정 코드들을 순서대로 쌓는다(첫 코드가 맨 위).</summary>
        private static void S14Top(Game g, params string[] codes)
        {
            for (int i = codes.Length - 1; i >= 0; i--)
            {
                Card c = g.NewCard(codes[i]);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Insert(0, c);
            }
        }

        private static void CoreAuditSection14AKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 덩어리A 확정 오류 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1a) 15005 분자 붕괴 + 다음 진화(15024): 버린 2장(부스트 0+0)에 각 +1 → 피해 7
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                S14Scheme(g, "15024", 2);
                S14Top(g, "01121", "01123");   // 부스트 0, 0
                Card ev = GiveCard(g, "15005");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈 통제") || p.Title.Contains("문장")) return -1;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before + 7,
                    "15005+15024: 버린 2장 아이콘 0+0에 다음 진화 +1씩 → 피해 5+2=7",
                    "damage=" + (g.Villain.Damage - before));
            }

            // 1b) 15005 + 문장(15009): 합계 0에 +1 → 피해 6, 문장 소진
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card crest = g.NewCard("15009"); crest.Zone = Zone.Play; g.Play.Add(crest);
                S14Top(g, "01121", "01123");   // 부스트 0, 0
                Card ev = GiveCard(g, "15005");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("문장")) return 0;   // 1 늘린다
                    if (p.Title.Contains("혼돈 통제")) return -1;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before + 6 && crest.Exhausted,
                    "15005+15009: 문장 소진해 아이콘 합계 +1 → 피해 6",
                    "damage=" + (g.Villain.Damage - before) + " crestExhausted=" + crest.Exhausted);
            }

            // 1c) 15005 + 혼돈 통제(15001a): 한 장의 0을 다음 카드 부스트 3으로 대체 → 피해 8
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                S14Top(g, "01121", "01123", "01118");   // 버릴 2장 0,0 / 대체 카드 부스트 3
                Card ev = GiveCard(g, "15005");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈 통제")) return 0;
                    if (p.Title.Contains("문장")) return -1;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before + 8,
                    "15005+15001a: 혼돈 통제로 한 장의 아이콘을 3으로 대체 → 피해 5+3=8",
                    "damage=" + (g.Villain.Damage - before));
            }

            // 1d) 15004 헥스 볼트 + 다음 진화: 부스트 0인 3장이 각 1로 세어져 위협 제거 3회
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Scheme(g, "15024", 2);
                S14Top(g, "01121", "01123", "01127");   // 부스트 0,0,0
                Card ev = GiveCard(g, "15004");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈 통제") || p.Title.Contains("문장")) return -1;
                    int i = p.Options.FindIndex(o => o.Tag == g.MainScheme);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(g.Threat == 4,
                    "15004+15024: 0인 카드 3장이 각 1로 세어져 메인 위협 2씩 3회 제거(10→4)",
                    "threat=" + g.Threat);
            }

            // 1e) 15025 루미너스 + 다음 진화: 부스트 1+1=2 → 뒷면 조우 카드 1장
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                S14Scheme(g, "15024", 2);
                Card lum = S14Minion(g, "15025", 6);
                S14Top(g, "01153");   // 부스트 1
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int before = g.FacedownEncounterCount;
                g.V311AfterMinionActivated(lum);
                Check(g.FacedownEncounterCount == before + 1,
                    "15025+15024: 부스트 1에 다음 진화 +1 = 2개 이상 → 뒷면 조우 1장",
                    "facedown=" + g.FacedownEncounterCount);
            }

            // 1f) 15011 위칸 + 다음 진화: 부스트 1+1=2 피해
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear(); g.Threat = 5;
                S14Scheme(g, "15024", 2);
                Card wiccan = g.NewCard("15011");
                wiccan.Zone = Zone.Play; wiccan.MaxHp = wiccan.Def.Hp; g.Play.Add(wiccan);
                S14Top(g, "01153");   // 부스트 1
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("혼돈 통제") || p.Title.Contains("문장")) return -1;
                    if (p.Title == "위칸") return 0;
                    int i = p.Options.FindIndex(o => o.Tag == g.Villain);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int before = g.Villain.Damage;
                g.AllyThwart(wiccan, g.MainScheme);
                Check(g.Villain.Damage == before + 2,
                    "15011+15024: 부스트 1에 다음 진화 +1 → 피해 2",
                    "damage=" + (g.Villain.Damage - before));
            }

            // 2) 15024 시작 위협 2[per_hero] — 1인 2, 2인 4
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                Card tne = g.NewCard("15024");
                Check(g.SideSchemeBaseThreat(tne) == 2, "15024: 1인 시작 위협 2",
                    g.SideSchemeBaseThreat(tne).ToString());
                var duo = new Game(ui, 78);
                duo.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch")
                    { PlayerCount = 2, HeroKey2 = "quicksilver" });
                Card tne2 = duo.NewCard("15024");
                Check(duo.SideSchemeBaseThreat(tne2) == 4, "15024: 2인 시작 위협 2[per_hero]=4",
                    duo.SideSchemeBaseThreat(tne2).ToString());
            }

            // 3) 15023 ★ 판정 — 실제 ★ 데이터 기준
            {
                Check(!Game.HasStarBoostIcon(CardDatabase.Get("12028")),
                    "15023: 12028 크기 증가는 부스트 영역 ★가 아니다(가짜 boostText 제거됨)");
                Check(Game.HasStarBoostIcon(CardDatabase.Get("49030")),
                    "15023: 49030은 boostText가 빠져 있어도 원문 [star] Boost라 ★로 센다");
                Check(Game.HasStarBoostIcon(CardDatabase.Get("01153")) ==
                      !string.IsNullOrEmpty(CardDatabase.Get("01153").BoostText),
                    "15023: boostText 있는 카드는 ★로 센다");
            }

            // 4a) 15012 위기 모면 — 순찰 중 메인 위협 제거 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                Card ev = GiveCard(g, "15012");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Threat == 10, "15012: 순찰 하수인과 교전 중에는 메인 위협 제거 불가",
                    "threat=" + g.Threat);
                g.Minions.Clear();
                Card ev2 = GiveCard(g, "15012");
                g.PlayCardFree(ev2);
                Check(g.Threat == 4, "15012: 순찰이 없으면 메인 위협 6 제거(10→4)",
                    "threat=" + g.Threat);
            }

            // 4b) 15013 멀티태스킹 — 순찰 중 메인 음모가 후보에서 빠진다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                Card side = S14Scheme(g, "01127", 5);
                Card ev = GiveCard(g, "15013");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(!mainOffered && g.Threat == 10 && side.Threat == 3,
                    "15013: 순찰 중 메인 음모 후보 제외, 부가 음모 위협 2 제거",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat + " side=" + side.Threat);
            }

            // 4c) 15030 미끼와 교체 — 순찰 중 빌런 공격 뒤에도 메인 위협 제거 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                Card ev = GiveCard(g, "15030");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Threat == 10, "15030: 순찰 하수인과 교전 중에는 메인 위협 제거 불가",
                    "threat=" + g.Threat);
            }

            // 4d) 16003 "나는 그루트" — 순찰 중 메인 음모 후보 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                Card side = S14Scheme(g, "01127", 5);
                g.Identity.Counters = 3;   // 성장 카운터
                Card ev = GiveCard(g, "16003");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCardFree(ev);
                Check(!mainOffered && g.Threat == 10 && side.Threat == 2,
                    "16003: 순찰 중 메인 음모 후보 제외, 부가 음모 위협 3 제거",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat + " side=" + side.Threat);
            }

            // 4e) 16043 문제를 찾아서 — 순찰 중 메인 위협 제거 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                S14Top(g, "01121");   // 하수인
                Card ev = GiveCard(g, "16043");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Threat == 10, "16043: 순찰 하수인과 교전 중에는 메인 위협 제거 불가",
                    "threat=" + g.Threat);
            }

            // 4f) 16041 적을 추적하다 — 순찰 중 메인 음모 후보 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Threat = 10;
                S14Minion(g, "16119", 6);   // 순찰
                Card side = S14Scheme(g, "01127", 5);
                GiveCard(g, "16041");
                bool mainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "적을 추적하다") return 0;
                    if (p.Options.Any(o => o.Tag == g.MainScheme)) mainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == side);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.OfferChaseThemDown();
                Check(!mainOffered && g.Threat == 10 && side.Threat == 3,
                    "16041: 순찰 중 메인 음모 후보 제외, 부가 음모 위협 2 제거",
                    "mainOffered=" + mainOffered + " threat=" + g.Threat + " side=" + side.Threat);
            }

            // 5) 15014 신속한 응징 — 경호 중 빌런 피해 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                S14Minion(g, "01101", 3);   // 경호
                Card ev = GiveCard(g, "15014");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before,
                    "15014: 경호 하수인과 교전 중에는 빌런에게 피해 4를 줄 수 없다",
                    "damage=" + (g.Villain.Damage - before));
                g.Minions.Clear();
                Card ev2 = GiveCard(g, "15014");
                g.PlayCardFree(ev2);
                Check(g.Villain.Damage == before + 4,
                    "15014: 경호가 없으면 빌런에게 피해 4",
                    "damage=" + (g.Villain.Damage - before));
            }

            // 6) 16036 입자 포 — 경호 중 빌런을 고를 수 없다(원거리는 경호 무시 아님)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear(); g.Play.Clear();
                Card guard = S14Minion(g, "01101", 10);   // 경호
                Card cannon = g.NewCard("16036");
                cannon.Zone = Zone.Play; cannon.Counters = 2; g.Play.Add(cannon);
                bool villainOffered = false;
                ui.Chooser = p =>
                {
                    if (p.Options.Any(o => o.Tag == g.Villain)) villainOffered = true;
                    int i = p.Options.FindIndex(o => o.Tag == guard);
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                int vBefore = g.Villain.Damage;
                g.ActivateCard(cannon);
                Check(!villainOffered && g.Villain.Damage == vBefore && guard.Damage == 4,
                    "16036: 경호 중 빌런 후보 제외, 경호 하수인에게 피해 4",
                    "villainOffered=" + villainOffered + " guardDamage=" + guard.Damage);
            }

            // 7) 15028 위압 — 전문가 모드 단계 수(II=2, III=3)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Expert, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.Minions.Clear();
                Check(g.VillainStageNumber() == 2, "15028: 전문가 시작 단계는 II=2",
                    "stage=" + g.VillainStageNumber() + " printed=" + g.Villain.Def.Stage);
                Card ev = GiveCard(g, "15028");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                int before = g.Villain.Damage;
                g.PlayCardFree(ev);
                Check(g.Villain.Damage == before + 4,
                    "15028: 전문가 II단계에서 피해 2+X(2)=4",
                    "damage=" + (g.Villain.Damage - before));
            }
        }
    }
}
