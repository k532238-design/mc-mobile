using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static int _permSynth;

        /// <summary>테스트용 합성 카드(종류·비용·영속 지정).</summary>
        private static Card MakeSynth(Game g, string ko, CardType kind, int cost, bool permanent)
        {
            _permSynth++;
            var def = new CardDef
            {
                Code = "test_perm_" + _permSynth,
                Ko = ko,
                En = ko,
                Kind = kind,
                Faction = Faction.Basic,
                Cost = cost,
                Hp = 3,
                Permanent = permanent,
                Text = permanent ? "영속." : ""
            };
            var c = new Card(def) { Uid = "permsynth" + _permSynth, Zone = Zone.Play, MaxHp = 3 };
            g.Play.Add(c);
            return c;
        }

        // 영속(Permanent) 카드는 플레이를 떠나게 하는 효과의 대상이 될 수 없다 —
        // 버림/제거/되돌림 선택창 후보에 뜨지 않아야 한다(2026-12-17 지시서 2번).
        private static void PermanentDiscardCandidates(StubUi ui)
        {
            Section("영속 카드 — 버림 후보 제외");

            // 1) 허를 찔림(01188): 영속 업그레이드(21002 감마 에너지 형태)는 후보에서 빠지고
            //    일반 업그레이드(03009 방패)만 버려진다.
            var g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "21002");   // 영속 업그레이드
            PutPlay(g, "03009");   // 일반 업그레이드
            Card sabotage = g.NewCard("01188");
            sabotage.Zone = Zone.EncounterDeck;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ResolveEncounter(sabotage);
            var pickPrompt = ui.Prompts.FirstOrDefault(p => p.Title == "버릴 업그레이드/서포트");
            Check(pickPrompt != null, "영속: 허를 찔림 버림 선택창이 뜬다");
            Check(pickPrompt != null && !pickPrompt.Options.Any(o => o.Tag is Card t && t.Def.Code == "21002"),
                "영속: 허를 찔림 후보에 영속 카드가 없다");
            Check(g.Play.Any(c => c.Def.Code == "21002"), "영속: 영속 업그레이드는 플레이에 남는다");
            Check(!g.Play.Any(c => c.Def.Code == "03009"), "영속: 일반 업그레이드는 버려진다");

            // 2) 영속만 있으면 버릴 후보가 없어 선택창 자체가 뜨지 않는다(쇄도 경로).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "21002");   // 영속 업그레이드
            PutPlay(g, "16142");   // 영속 서포트(밀라노)
            sabotage = g.NewCard("01188");
            sabotage.Zone = Zone.EncounterDeck;
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.ResolveEncounter(sabotage);
            Check(!ui.Prompts.Any(p => p.Title == "버릴 업그레이드/서포트"),
                "영속: 영속만 있으면 버림 선택창이 뜨지 않는다");
            Check(g.Play.Any(c => c.Def.Code == "21002") && g.Play.Any(c => c.Def.Code == "16142"),
                "영속: 영속 카드 둘 다 플레이에 남는다");

            // 3) 최고 비용 버리기(W72DiscardOwnCard): 영속이 가장 비싸도 후보가 아니므로
            //    그다음 일반 카드가 버려진다.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Play.Clear();
            Card permUp = MakeSynth(g, "영속 업그레이드", CardType.Upgrade, 5, true);
            Card normalUp = MakeSynth(g, "일반 업그레이드", CardType.Upgrade, 1, false);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            Card dropped = g.W72DiscardOwnCard(false, true, "테스트");
            Check(ReferenceEquals(dropped, normalUp), "영속: 최고 비용 버리기에서 영속을 건너뛴다");
            Check(g.Play.Contains(permUp) && !g.Play.Contains(normalUp),
                "영속: 최고 비용 버리기 뒤 영속만 남는다");

            // 4) 비용 기준 버리기(SmDiscardControlledByCost): 영속 동료가 가장 비싸도 제외.
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Play.Clear();
            Card permAlly = MakeSynth(g, "영속 동료", CardType.Ally, 5, true);
            Card normalSup = MakeSynth(g, "일반 서포트", CardType.Support, 1, false);
            ui.Prompts.Clear();
            ui.Chooser = p => 0;
            g.SmDiscardControlledByCost(true, "테스트");
            Check(g.Play.Contains(permAlly) && !g.Play.Contains(normalSup),
                "영속: 비용 기준 버리기에서 영속 동료는 남고 일반 서포트가 버려진다");
            Check(!ui.Prompts.Any(p => p.Options.Any(o => ReferenceEquals(o.Tag, permAlly))),
                "영속: 비용 기준 버리기 후보에 영속 동료가 없다");

            // 5) 소진 효과는 영속 카드도 대상이다(전자기 폭발 32153 — 업그레이드·서포트 모두 소진).
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;
            g.Play.Clear();
            PutPlay(g, "21002");   // 영속 업그레이드
            Card blast = g.NewCard("32153");
            blast.Zone = Zone.EncounterDeck;
            ui.Chooser = p => 0;
            g.ResolveEncounter(blast);
            Card gamma = g.Play.FirstOrDefault(c => c.Def.Code == "21002");
            Check(gamma != null && gamma.Exhausted, "영속: 소진 효과는 영속 카드에도 적용된다");
        }
    }
}
