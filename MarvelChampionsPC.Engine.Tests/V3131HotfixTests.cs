using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.13.1 — 클로 셋업 1B(지하 거래) 핫픽스 회귀 테스트.
    ///
    /// 원작 01116b: "Discard cards from the encounter deck until a minion is discarded.
    ///   <b>Put that minion into play</b> engaged with the first player." — 공개(Reveal)가 아니다.
    /// 그래서 쇄도(01121 무기 상인)와 '공개될 때' 능력은 셋업에서 발동하지 않아야 한다.
    /// (v3.13 까지는 1B 가 ResolveEncounter 로 '공개'해 무기 상인이 나오면 쇄도가 한 장을 더 공개했다.)
    /// </summary>
    public static partial class Program
    {
        private static void V3131Hotfix(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 1B 는 '공개'가 아니라 '놓기'
            Section("v3.13.1 — 클로 1B(지하 거래) 하수인 놓기 (7)");

            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "spider-man");
            int minionsBefore = g.Minions.Count;
            int surgeBefore = g.Log.Count(l => l.Contains("쇄도"));
            int discardBefore = g.EncounterDiscard.Count;

            // 1B 가 뽑을 순서를 통제한다 — 맨 위가 무기 상인(01121, 인쇄 쇄도), 그 아래는
            // 쇄도가 잘못 발동하면 그대로 끌려 올라올 하수인(01120)과 배반(01122).
            g.EncounterDeck.Clear();
            Card merchant = g.NewCard("01121");
            merchant.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(merchant);
            Card nextMinion = g.NewCard("01120");
            nextMinion.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(nextMinion);
            Card nextTreachery = g.NewCard("01122");
            nextTreachery.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(nextTreachery);
            int deckBefore = g.EncounterDeck.Count;

            g.SetupKlaw1BMinion();

            Check(g.Minions.Count == minionsBefore + 1 && g.Minions.Contains(merchant),
                "1B — 무기 상인 1장만 플레이에 놓인다", (g.Minions.Count - minionsBefore).ToString());
            Check(!g.Minions.Contains(nextMinion),
                "1B — 무기 상인의 쇄도로 다음 하수인(01120)이 끌려 나오지 않는다");
            Check(g.Log.Count(l => l.Contains("쇄도")) == surgeBefore,
                "1B — '놓을 때'는 쇄도가 발동하지 않는다",
                (g.Log.Count(l => l.Contains("쇄도")) - surgeBefore).ToString());
            Check(g.EncounterDeck.Count == deckBefore - 1 && g.EncounterDiscard.Count == discardBefore,
                "1B — 조우 덱에서 하수인 1장만 가져간다(추가 공개 0장)",
                $"덱 {deckBefore}→{g.EncounterDeck.Count} · 버린 더미 {discardBefore}→{g.EncounterDiscard.Count}");
            Check(merchant.Zone == Zone.Play && merchant.EngagedWith == g.Active && merchant.MaxHp == merchant.Def.Hp,
                "1B — 하수인은 첫 번째 플레이어와 교전 상태로 필드에", merchant.Zone.ToString());

            // 비하수인은 버리고, 첫 하수인에서 멈춘다.
            g = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel");
            minionsBefore = g.Minions.Count;
            discardBefore = g.EncounterDiscard.Count;
            surgeBefore = g.Log.Count(l => l.Contains("쇄도"));
            g.EncounterDeck.Clear();
            Card firstTrea = g.NewCard("01122");
            firstTrea.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(firstTrea);
            Card after = g.NewCard("01121");
            after.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(after);
            Card after2 = g.NewCard("01101");
            after2.Zone = Zone.EncounterDeck;
            g.EncounterDeck.Add(after2);
            deckBefore = g.EncounterDeck.Count;

            g.SetupKlaw1BMinion();

            Check(g.EncounterDiscard.Contains(firstTrea) && g.EncounterDeck.Count == deckBefore - 2,
                "1B — 앞의 비하수인은 버리고 하수인에서 멈춘다",
                $"덱 {deckBefore}→{g.EncounterDeck.Count}");
            Check(g.Minions.Count == minionsBefore + 1 && g.Minions.Contains(after) && !g.Minions.Contains(after2) &&
                  g.Log.Count(l => l.Contains("쇄도")) == surgeBefore,
                "1B — 멈춘 하수인 1장만 놓이고 쇄도는 없다", (g.Minions.Count - minionsBefore).ToString());

            // ══════════════════════════════════════════ 2. 실제 클로 셋업(SetupKlaw) 경로
            Section("v3.13.1 — 실제 솔로 클로 셋업에서 01121 (3)");

            // 셔플은 시드로 고정되므로, 01121이 1B 하수인으로 나오는 판을 찾아 그 판을 검증한다.
            Game klawGame = null;
            int foundSeed = 0;
            for (int seed = 1; seed <= 60 && klawGame == null; seed++)
            {
                Game candidate = NewSetup(ui, "klaw", Difficulty.Normal, "masters_of_evil", "captain-marvel", seed);
                if (candidate.Minions.Any(m => m.Def.Code == "01121")) { klawGame = candidate; foundSeed = seed; }
            }

            Check(klawGame != null, "실제 셋업 — 60시드 안에서 01121이 1B 하수인으로 나오는 판을 찾는다",
                foundSeed.ToString());
            if (klawGame != null)
            {
                Check(klawGame.Minions.Count == 1 &&
                      klawGame.Minions[0].Def.Code == "01121" && klawGame.Minions[0].Zone == Zone.Play,
                    "실제 셋업 — 필드 하수인은 무기 상인 1장뿐", klawGame.Minions.Count.ToString());
                Check(!klawGame.Log.Any(l => l.Contains("쇄도")),
                    "실제 셋업 — 쇄도 로그가 없다(조우 카드 추가 공개 없음)");
            }
        }
    }
}
