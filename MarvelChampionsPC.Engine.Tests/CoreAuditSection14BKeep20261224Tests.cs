using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간 14 확정 불가·근사 결정 킵 수정(2026-12-24) 회귀 테스트.
    /// 혼돈 마법 롤백 · 조우 덱 버리기 멈춤(RRG v1.8) · 로켓 고유 업그레이드 ·
    /// 능숙한 집중 소모 · 우리는 그루트 0개 · 탐색 상한 제거 · 초과분만 세기 ·
    /// 인양 확인 창.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection14BKeep20261224(StubUi ui)
        {
            Section("전수조사 구간14 확정 불가·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;

            // 1) 조우 덱 버리기 멈춤 — 덱 2장뿐이면 5장을 버리려 해도 2장만,
            //    그 뒤 재섞기+가속 1. 새 덱에서 이어 버리지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                for (int i = 0; i < 2; i++) { Card c = g.NewCard("01123"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                for (int i = 0; i < 3; i++) { Card c = g.NewCard("01123"); c.Zone = Zone.EncounterDiscard; g.EncounterDiscard.Add(c); }
                int accel = g.MainAccel;
                var gone = g.DiscardTopEncounterCards(5, "테스트");
                Check(gone.Count == 2, "조우 덱 버리기 — 덱이 비면 멈춤(2장만)", gone.Count.ToString());
                Check(g.MainAccel == accel + 1, "조우 덱 버리기 — 멈춘 뒤 재섞기+가속 1",
                    accel + "→" + g.MainAccel);
                Check(g.EncounterDeck.Count == 5 && g.EncounterDiscard.Count == 0,
                    "조우 덱 버리기 — 버린 카드 포함 재섞기", g.EncounterDeck.Count.ToString());
            }

            // 2) 혼돈 마법 — 플레이할 카드가 없으면 전체 롤백(손으로 돌아옴)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "scarlet-witch");
                g.Form = Form.Hero; g.TestFreePlay = true;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                Card ev = GiveCard(g, "15003");   // 손패 나머지는 자원 카드뿐
                g.PlayCard(ev);
                Check(g.Hand.Contains(ev), "혼돈 마법 — 후보 없으면 롤백돼 손에 남음");
            }

            // 3) 식물군과 동물군 — 로켓 고유 업그레이드만 후보(핸드 캐논 16046 제외)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero;
                Card skeleton = g.NewCard("16035"); skeleton.Zone = Zone.Play; g.Play.Add(skeleton);
                Card cannon = g.NewCard("16046"); cannon.Zone = Zone.Play; g.Play.Add(cannon);
                int cannonBefore = cannon.Counters;
                Card ev = GiveCard(g, "16020");
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("동식물") && p.Options.Count == 2) return 1;   // 로켓 선택지
                    int i = p.Options.FindIndex(o => o.Tag == skeleton);
                    if (i >= 0) return i;
                    return p.Cancelable ? -1 : 0;
                };
                g.PlayCardFree(ev);
                Check(skeleton.Counters == 2, "동식물 — 로켓 고유 업그레이드에 충전 2",
                    skeleton.Counters.ToString());
                Check(cannon.Counters == cannonBefore, "동식물 — 비고유 업그레이드는 후보 아님",
                    cannonBefore + "→" + cannon.Counters);
            }

            // 4) 우리는 그루트 — 0개 허용(취소=0개, 성장 유지)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "groot");
                g.Form = Form.Hero;
                g.GmwAddGrowth(3, "테스트");
                Card ev = GiveCard(g, "16006");
                ui.Chooser = p => -1;
                g.PlayCardFree(ev);
                Check(g.GmwGrowth == 3, "우리는 그루트 — 0개 제거 허용", g.GmwGrowth.ToString());
            }

            // 5) 문제를 찾아서 — 탐색 상한 없음(46장째 하수인도 찾음)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                for (int i = 0; i < 45; i++) { Card c = g.NewCard("01123"); c.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(c); }
                Card minion = g.NewCard("01121"); minion.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(minion);
                Card ev = GiveCard(g, "16043");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCardFree(ev);
                Check(g.Minions.Contains(minion), "문제를 찾아서 — 40장 상한 없이 하수인 탐색");
            }

            // 6) 로켓 초과 피해 — 초과분일 때만 드로우
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero; g.Minions.Clear();
                ui.Chooser = p => p.Title == "죽였어!" ? 0 : (p.Cancelable ? -1 : 0);   // 구간14 판단 — 선택 반응 확인 창 수락
                Card m1 = g.NewCard("01121"); m1.Zone = Zone.Play; m1.MaxHp = 10; m1.Damage = 0;
                m1.EngagedWith = g.Active; g.Minions.Add(m1);
                int hand = g.Hand.Count;
                g.DealDamage(m1, 3, false, "테스트");
                Check(g.Hand.Count == hand, "죽였어 — 초과 아닌 피해는 드로우 없음",
                    hand + "→" + g.Hand.Count);
                Card m2 = g.NewCard("01121"); m2.Zone = Zone.Play; m2.MaxHp = 2; m2.Damage = 0;
                m2.EngagedWith = g.Active; g.Minions.Add(m2);
                g.DealDamage(m2, 5, false, "테스트");
                Check(g.Hand.Count == hand + 1, "죽였어 — 초과 피해면 1장 드로우",
                    hand + "→" + g.Hand.Count);
            }

            // 7) 인양 — 확인 창에서 거절하면 아무것도 안 일어남, 수락하면 덱 맨 위로
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.Form = Form.Hero;
                Card tech = g.NewCard("16034"); tech.Zone = Zone.Discard; g.Discard.Add(tech);
                ui.Chooser = p => -1;
                g.GmwAfterResourceSpent16033();
                Check(g.Discard.Contains(tech), "인양 — 거절하면 버린 더미에 남음");
                ui.Chooser = p => 0;
                g.GmwAfterResourceSpent16033();
                Check(g.Deck.Count > 0 && g.Deck[0] == tech, "인양 — 수락하면 덱 맨 위로");
            }

            // 8) 능숙한 집중 — 비용 0 초능력 카드에서도 소모
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "rocket");
                g.GmwSuperpowerDiscount = 1;
                g.GmwSuperpowerDiscountOwner = g.ActiveIndex;
                Card free = g.NewCard("01018");   // 비용 0 초능력
                g.GmwConsumeDiscounts(free);
                Check(g.GmwSuperpowerDiscount == 0, "능숙한 집중 — 비용 0 카드에서도 소모");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
