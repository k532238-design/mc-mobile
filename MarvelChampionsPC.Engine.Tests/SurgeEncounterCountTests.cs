using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-17 — 조우 단계 쇄도 공개 장수 확인(사용자 체감: 쇄도하면 더 많이 공개되는 것 같다).
    /// RRG v1.8: 쇄도는 공개될 때 뒷면 조우 카드 1장을 받고, 그 카드는 같은 조우 단계에서
    /// 받은 순서대로 공개된다. 기본 공개는 플레이어당 1장 + 수렁 아이콘당 1장(선 플레이어부터).
    /// 합성 배반 카드(효과 없음/쇄도만)로 실제 공개 창 수를 세어 이중 처리가 없는지 고정한다.
    /// </summary>
    public static partial class Program
    {
        private static int _surgeSynth;

        private static Card SurgeTestCard(Game g, bool surge)
        {
            _surgeSynth++;
            var def = new CardDef
            {
                Code = "surge_count_" + _surgeSynth,
                Ko = surge ? "테스트 쇄도" : "테스트 조우",
                En = surge ? "Test Surge" : "Test Encounter",
                Kind = CardType.Treachery,
                Faction = Faction.Encounter,
                Set = "rhino",
                Text = surge ? "쇄도." : "",
                Surge = surge
            };
            return new Card(def) { Uid = "surgecount" + _surgeSynth, Zone = Zone.EncounterDeck };
        }

        /// <summary>덱 맨 위부터 주어진 순서(쇄도 여부)로 채우고 조우 단계를 돌려 공개된 코드 순서를 돌려준다.</summary>
        private static List<string> SurgeDealAndCount(StubUi ui, Game g, params bool[] topFirst)
        {
            g.EncounterDeck.Clear();
            g.EncounterDiscard.Clear();
            foreach (bool s in topFirst) g.EncounterDeck.Add(SurgeTestCard(g, s));
            // 덱이 모자라 버린 더미를 재순환하지 않게 여유분을 뒤에 둔다.
            for (int i = 0; i < 6; i++) g.EncounterDeck.Add(SurgeTestCard(g, false));
            ui.Prompts.Clear();
            g.DealEncounterCards();
            return ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal)
                .Select(p => p.PickedCard != null && p.PickedCard.Def.Surge ? "S" : "-").ToList();
        }

        private static Game SurgeSoloGame(StubUi ui, int hazard)
        {
            Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.TestFreePlay = true;
            g.SideSchemes.Clear();
            g.Minions.Clear();
            foreach (PlayerState p in g.Players) p.Play.RemoveAll(c => c.Def != null && c.Def.Hazard > 0);
            for (int i = 0; i < hazard; i++)
            {
                Card h = g.NewCard("01107");   // 부수고 털고 — 수렁 1
                g.PutSideScheme(h, "테스트");
            }
            return g;
        }

        private static void SurgeEncounterCount(StubUi ui)
        {
            Section("조우 단계 쇄도 공개 장수 (2026-12-17 확인)");
            ui.Chooser = p => { for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i; return 0; };

            // 1인 · 수렁 0 · 쇄도 없음 → 기본 1장만
            {
                Game g = SurgeSoloGame(ui, 0);
                List<string> r = SurgeDealAndCount(ui, g, false);
                Check(r.Count == 1, "수렁 0·쇄도 없음 → 1장 공개", string.Join("", r));
                Check(g.Active.FacedownEncounters.Count == 0, "수렁 0·쇄도 없음 → 뒷면 줄 빔");
            }

            // 1인 · 수렁 0 · 쇄도 1장 → 기본 1 + 쇄도 1 = 2장
            {
                Game g = SurgeSoloGame(ui, 0);
                List<string> r = SurgeDealAndCount(ui, g, true, false);
                Check(r.Count == 2 && r[0] == "S", "쇄도 1장 → 총 2장 공개(기본+쇄도)", string.Join("", r));
            }

            // 1인 · 수렁 0 · 쇄도 연쇄 2장 → 기본 1 + 쇄도 2 = 3장 (각각 1장씩만)
            {
                Game g = SurgeSoloGame(ui, 0);
                List<string> r = SurgeDealAndCount(ui, g, true, true, false);
                Check(r.Count == 3, "쇄도 연쇄 2장 → 총 3장 공개(장당 1장씩)", string.Join("", r));
                Check(g.Active.FacedownEncounters.Count == 0, "쇄도 연쇄 뒤 뒷면 줄 빔");
            }

            // 1인 · 수렁 1 · 쇄도 없음 → 기본 1 + 수렁 1 = 2장
            {
                Game g = SurgeSoloGame(ui, 1);
                Check(g.HazardTotal() == 1, "수렁 1 준비", g.HazardTotal().ToString());
                List<string> r = SurgeDealAndCount(ui, g, false, false);
                Check(r.Count == 2, "수렁 1·쇄도 없음 → 2장 공개", string.Join("", r));
            }

            // 1인 · 수렁 1 · 첫 장 쇄도 → 기본 1 + 수렁 1 + 쇄도 1 = 3장 (겹쳐 세지 않음)
            {
                Game g = SurgeSoloGame(ui, 1);
                List<string> r = SurgeDealAndCount(ui, g, true, false, false);
                Check(r.Count == 3, "수렁 1 + 쇄도 1 → 총 3장 공개", string.Join("", r));
            }

            // 1인 · 수렁 1 · 기본·수렁 두 장 다 쇄도 → 2 + 2 = 4장
            {
                Game g = SurgeSoloGame(ui, 1);
                List<string> r = SurgeDealAndCount(ui, g, true, true, false, false);
                Check(r.Count == 4, "수렁 1 + 쇄도 2장 → 총 4장 공개", string.Join("", r));
            }

            // 인쇄 쇄도 실카드 01121 무기 상인 — 공개 1회에 뒷면 1장만(핸들러 중복 없음)
            {
                Game g = SurgeSoloGame(ui, 0);
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                Card runner = g.NewCard("01121");
                runner.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(runner);
                g.EncounterDeck.Add(SurgeTestCard(g, false));
                int fd0 = g.Active.FacedownEncounters.Count;
                g.RevealEncounterCard("조우 카드");
                Check(g.Active.FacedownEncounters.Count == fd0 + 1,
                    "01121 무기 상인 공개 → 뒷면 조우 +1장만",
                    (g.Active.FacedownEncounters.Count - fd0).ToString());
            }

            // 쇄도를 언급만 한 카드 01106 짓밟기(히어로 형태) — 쇄도 아님
            {
                Game g = SurgeSoloGame(ui, 0);
                g.Form = Form.Hero;
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                Card stampede = g.NewCard("01106");
                stampede.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(stampede);
                g.EncounterDeck.Add(SurgeTestCard(g, false));
                int fd0 = g.Active.FacedownEncounters.Count;
                g.RevealEncounterCard("조우 카드");
                Check(g.Active.FacedownEncounters.Count == fd0,
                    "01106 짓밟기(히어로) → 쇄도 없음(언급만으로 처리 안 함)",
                    (g.Active.FacedownEncounters.Count - fd0).ToString());
            }

            // ── 공개 멘트 (순번/전체 + 사유) ─────────────────────────────
            // 기존 뒷면 1장 + 기본 1장 + 수렁 1장 → (1/3), (2/3), (3/3) - 수렁
            {
                Game g = SurgeSoloGame(ui, 1);
                Card existing = SurgeTestCard(g, false);
                existing.Zone = Zone.SetAside;
                g.Active.FacedownEncounters.Add(existing);
                SurgeDealAndCount(ui, g, false, false);
                var caps = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal)
                    .Select(p => p.EncounterIndex + "/" + p.EncounterTotal +
                        (string.IsNullOrEmpty(p.EncounterReason) ? "" : "-" + p.EncounterReason)).ToList();
                Check(string.Join(",", caps) == "1/3,2/3,3/3-수렁",
                    "기존 뒷면+기본+수렁 → (1/3)(2/3)(3/3)-수렁", string.Join(",", caps));
            }

            // 수렁 카드가 쇄도면 전체 장수가 늘어나 쇄도 카드가 (4/4) - 쇄도!
            {
                Game g = SurgeSoloGame(ui, 1);
                Card existing = SurgeTestCard(g, false);
                existing.Zone = Zone.SetAside;
                g.Active.FacedownEncounters.Add(existing);
                SurgeDealAndCount(ui, g, false, true, false);
                var caps = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal)
                    .Select(p => p.EncounterIndex + "/" + p.EncounterTotal +
                        (string.IsNullOrEmpty(p.EncounterReason) ? "" : "-" + p.EncounterReason)).ToList();
                Check(string.Join(",", caps) == "1/3,2/3,3/3-수렁,4/4-쇄도!",
                    "수렁 카드 쇄도 → 전체 늘어 (4/4)-쇄도!", string.Join(",", caps));
            }

            // 조우 단계 전에 쇄도로 받아 둔 뒷면 카드 — 첫 공개에 - 쇄도!
            {
                Game g = SurgeSoloGame(ui, 0);
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                g.EncounterDeck.Add(SurgeTestCard(g, false));   // 쇄도로 받을 카드
                g.EncounterDeck.Add(SurgeTestCard(g, false));   // 기본 조우 카드
                for (int i = 0; i < 4; i++) g.EncounterDeck.Add(SurgeTestCard(g, false));
                g.Surge("테스트");
                ui.Prompts.Clear();
                g.DealEncounterCards();
                var caps = ui.Prompts.Where(p => p.Mode == ChoiceMode.EncounterReveal)
                    .Select(p => p.EncounterIndex + "/" + p.EncounterTotal +
                        (string.IsNullOrEmpty(p.EncounterReason) ? "" : "-" + p.EncounterReason)).ToList();
                Check(string.Join(",", caps) == "1/2-쇄도!,2/2",
                    "기존 쇄도 뒷면 → (1/2)-쇄도! 뒤 기본 (2/2)", string.Join(",", caps));
            }

            // 부스트로 뒤집힌 쇄도 카드 — 조우 공개로 새지 않는다
            {
                Game g = SurgeSoloGame(ui, 0);
                g.EncounterDeck.Clear();
                g.EncounterDiscard.Clear();
                Card runner = g.NewCard("01121");   // 쇄도 인쇄 + ★부스트: 교전 상태로 등장
                runner.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(runner);
                for (int i = 0; i < 4; i++) g.EncounterDeck.Add(SurgeTestCard(g, false));
                int fd0 = g.Active.FacedownEncounters.Count;
                g.DrawBoostCards(1, "테스트 부스트", BoostKind.Attack, 1, g.Villain);
                g.ResolveBoostEffects(false);
                Check(g.Active.FacedownEncounters.Count == fd0,
                    "부스트로 나온 쇄도 카드 → 뒷면 조우 추가 없음",
                    (g.Active.FacedownEncounters.Count - fd0).ToString());
            }
        }
    }
}
