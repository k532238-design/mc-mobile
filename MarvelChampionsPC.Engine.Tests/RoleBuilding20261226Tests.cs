using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 뮤턴트 제네시스 역할 선택·역할 빌딩 (2026-12-26).
    /// 역할은 첫 시나리오 셋업 때 서로 다르게 골라 캠페인 내내 고정하고,
    /// 역할 빌딩은 매 시나리오 셋업 때 역할의 두 성향에서 이벤트 최대 1장 +
    /// 업그레이드 최대 1장을 골라 덱에 얹는다(안 골라도, 한 종류만 골라도 됨).
    /// 후보는 해금된 카드만, 영웅 전용 카드와 이미 덱에 든 카드는 제외한다.
    /// </summary>
    public static partial class Program
    {
        private static void RoleBuilding20261226(StubUi ui)
        {
            Section("뮤턴트 제네시스 역할 선택·역할 빌딩 (2026-12-26)");
            var prevChooser = ui.Chooser;
            var prevMulti = ui.MultiChooser;

            // ── 역할별 성향 표
            Check(Progress.W6RoleAspects("brawler").SequenceEqual(
                      new[] { Faction.Aggression, Faction.Protection }), "역할 브롤러 = 공격+보호");
            Check(Progress.W6RoleAspects("commander").SequenceEqual(
                      new[] { Faction.Aggression, Faction.Leadership }), "역할 커맨더 = 공격+지휘");
            Check(Progress.W6RoleAspects("defender").SequenceEqual(
                      new[] { Faction.Justice, Faction.Protection }), "역할 디펜더 = 정의+보호");
            Check(Progress.W6RoleAspects("peacekeeper").SequenceEqual(
                      new[] { Faction.Justice, Faction.Leadership }), "역할 피스키퍼 = 정의+지휘");

            // ── 후보: 두 성향의 이벤트·업그레이드만, 영웅 전용 제외
            var brawler = DeckRules.RoleBuildCandidates("colossus",
                Progress.W6RoleAspects("brawler"), new List<string>(), null);
            Check(brawler.Count > 0 && brawler.All(d =>
                      (d.Faction == Faction.Aggression || d.Faction == Faction.Protection) &&
                      (d.Kind == CardType.Event || d.Kind == CardType.Upgrade)),
                "역할 빌딩 후보는 역할 두 성향의 이벤트·업그레이드만", brawler.Count.ToString());
            Check(brawler.Any(d => d.Kind == CardType.Event && d.Faction == Faction.Aggression) &&
                  brawler.Any(d => d.Kind == CardType.Event && d.Faction == Faction.Protection) &&
                  brawler.Any(d => d.Kind == CardType.Upgrade && d.Faction == Faction.Aggression) &&
                  brawler.Any(d => d.Kind == CardType.Upgrade && d.Faction == Faction.Protection),
                "역할 빌딩 이벤트·업그레이드 각각 두 성향 모두 고를 수 있음");
            Check(!brawler.Any(d => DeckRules.IsIdentitySpecific(d)),
                "역할 빌딩 후보에 영웅 전용 카드 없음");
            Check(!brawler.Any(d => d.Code == "04035"),
                "역할 빌딩 스파이더우먼 고유 공격 이벤트(04035) 제외");

            // ── 이미 덱에 든 카드는 후보에서 빠진다
            string inDeck = brawler[0].Code;
            var without = DeckRules.RoleBuildCandidates("colossus",
                Progress.W6RoleAspects("brawler"), new List<string> { inDeck }, null);
            Check(!without.Any(d => d.Code == inDeck),
                "역할 빌딩 이미 덱에 든 카드는 추가 불가", inDeck);

            // ── 해금된 카드만: 새 진행도에서는 뮤턴트 제네시스(32) 카드가 빠진다
            var locked = brawler.FirstOrDefault(d => d.Code.StartsWith("32"));
            var fresh = Progress.CreateNew();
            fresh.AutoSave = false;
            var freshCands = DeckRules.RoleBuildCandidates("colossus",
                Progress.W6RoleAspects("brawler"), new List<string>(), fresh);
            Check(locked != null && !freshCands.Any(d => d.Code == locked.Code) &&
                  freshCands.All(d => fresh.IsCardAvailable(d.Code)),
                "역할 빌딩 해금된 카드만 후보", locked != null ? locked.Code : "32 후보 없음");

            // ── 실제 셋업: 역할 선택(커맨더) → 빌딩 창(공격 이벤트 + 지휘 업그레이드)
            var prog = Progress.CreateNew();
            prog.AutoSave = false;
            if (!prog.Data.UnlockedScenarios.Contains("sabretooth")) prog.Data.UnlockedScenarios.Add("sabretooth");
            if (!prog.Data.UnlockedHeroes.Contains("colossus")) prog.Data.UnlockedHeroes.Add("colossus");
            ChoicePrompt buildPrompt = null;
            string pickedEvent = "", pickedUpgrade = "";
            ui.Chooser = p =>
            {
                if (p.Title == "역할 선택")
                    return p.Options.FindIndex(o => (o.Tag as string) == "commander");
                return p.Cancelable ? -1 : 0;
            };
            ui.MultiChooser = p =>
            {
                if (p.Title != "역할 빌딩") return null;
                buildPrompt = p;
                int ev = p.Options.FindIndex(o => o.Group == "이벤트" && o.SubGroup == "공격");
                int up = p.Options.FindIndex(o => o.Group == "업그레이드" && o.SubGroup == "지휘");
                pickedEvent = ev >= 0 ? p.Options[ev].CardCode : "";
                pickedUpgrade = up >= 0 ? p.Options[up].CardCode : "";
                return new List<int> { ev, up }.Where(i => i >= 0).ToList();
            };
            var g = new Game(ui, 4242);
            g.Progress = prog;
            g.NewGame(new GameSetup("sabretooth", Difficulty.Normal, "brotherhood", "colossus"));
            Check(g.W6Roles.Count == 1 && g.W6Roles[0] == "commander" &&
                  prog.W6Of("colossus").Roles[0] == "commander",
                "역할 선택 창에서 고른 역할이 캠페인에 기록됨", string.Join(",", g.W6Roles));
            Check(buildPrompt != null && buildPrompt.TabbedCards && buildPrompt.AllowMulti &&
                  buildPrompt.GroupPickLimit == 1 && buildPrompt.ConfirmLabel == "선택완료",
                "역할 빌딩 창은 탭 카드 선택·탭마다 1장·선택완료 버튼");
            Check(buildPrompt != null &&
                  buildPrompt.Options.Select(o => o.Group).Distinct().OrderBy(x => x)
                      .SequenceEqual(new[] { "업그레이드", "이벤트" }.OrderBy(x => x)) &&
                  buildPrompt.Options.Select(o => o.SubGroup).Distinct().OrderBy(x => x)
                      .SequenceEqual(new[] { "공격", "지휘" }.OrderBy(x => x)),
                "역할 빌딩 탭은 이벤트/업그레이드, 성향 필터는 공격·지휘");
            Check(buildPrompt != null && buildPrompt.Options[0].Group == "이벤트",
                "역할 빌딩 첫 탭은 이벤트");
            var allMine = g.Deck.Concat(g.Hand).Concat(g.Discard).Concat(g.Play)
                           .Where(c => c.Def != null).Select(c => c.Def.Code).ToList();
            Check(pickedEvent.Length > 0 && allMine.Count(c => c == pickedEvent) == 1 &&
                  pickedUpgrade.Length > 0 && allMine.Count(c => c == pickedUpgrade) == 1,
                "역할 빌딩으로 고른 이벤트·업그레이드가 덱에 얹힘",
                pickedEvent + "/" + pickedUpgrade);

            // ── 다음 시나리오: 역할은 다시 묻지 않고, 빌딩은 다시 고른다(한 종류만)
            int roleAsks = 0;
            string secondEvent = "";
            ui.Chooser = p =>
            {
                if (p.Title == "역할 선택") roleAsks++;
                return p.Cancelable ? -1 : 0;
            };
            ui.MultiChooser = p =>
            {
                if (p.Title != "역할 빌딩") return null;
                int ev = p.Options.FindIndex(o => o.Group == "이벤트" && o.SubGroup == "지휘");
                secondEvent = ev >= 0 ? p.Options[ev].CardCode : "";
                return ev >= 0 ? new List<int> { ev } : new List<int>();
            };
            prog.W6Of("colossus").Stage = 1;   // 1번 시나리오를 깬 상태
            if (!prog.Data.UnlockedScenarios.Contains("project_wideawake"))
                prog.Data.UnlockedScenarios.Add("project_wideawake");
            var g2 = new Game(ui, 4343);
            g2.Progress = prog;
            g2.NewGame(new GameSetup("project_wideawake", Difficulty.Normal, "sentinels", "colossus"));
            Check(roleAsks == 0 && g2.W6Roles.Count == 1 && g2.W6Roles[0] == "commander",
                "역할은 캠페인 내내 고정(다음 시나리오에서 다시 묻지 않음)");
            var all2 = g2.Deck.Concat(g2.Hand).Concat(g2.Discard).Concat(g2.Play)
                         .Where(c => c.Def != null).Select(c => c.Def.Code).ToList();
            Check(secondEvent.Length > 0 && all2.Count(c => c == secondEvent) == 1 &&
                  !all2.Contains(pickedUpgrade),
                "역할 빌딩은 시나리오마다 다시 고르고 한 종류만 골라도 됨", secondEvent);

            // ── 안 고르고 확정하면 아무것도 얹히지 않는다(토글로 풀어 빈 선택)
            var prog3 = Progress.CreateNew();
            prog3.AutoSave = false;
            if (!prog3.Data.UnlockedScenarios.Contains("sabretooth")) prog3.Data.UnlockedScenarios.Add("sabretooth");
            if (!prog3.Data.UnlockedHeroes.Contains("colossus")) prog3.Data.UnlockedHeroes.Add("colossus");
            prog3.W6Of("colossus").Roles[0] = "brawler";
            ui.Chooser = p => p.Cancelable ? -1 : 0;
            ui.MultiChooser = p => p.Title == "역할 빌딩" ? new List<int>() : null;
            var g3 = new Game(ui, 4444);
            g3.Progress = prog3;
            g3.NewGame(new GameSetup("sabretooth", Difficulty.Normal, "brotherhood", "colossus"));
            int deckTotal = g3.Deck.Count + g3.Hand.Count + g3.Discard.Count +
                            g3.Play.Count(c => c.Def != null && c.Owner == g3.Players[0]);
            Check(g3.W6Roles[0] == "brawler" && deckTotal <= 41,
                "역할 빌딩 안 고르면 덱이 늘지 않음", deckTotal.ToString());

            // ── 2인: 서로 다른 역할
            var prog4 = Progress.CreateNew();
            prog4.AutoSave = false;
            if (!prog4.Data.UnlockedScenarios.Contains("sabretooth")) prog4.Data.UnlockedScenarios.Add("sabretooth");
            if (!prog4.Data.UnlockedHeroes.Contains("colossus")) prog4.Data.UnlockedHeroes.Add("colossus");
            if (!prog4.Data.UnlockedHeroes.Contains("shadowcat")) prog4.Data.UnlockedHeroes.Add("shadowcat");
            ui.Chooser = p => p.Title == "역할 선택" ? 0 : (p.Cancelable ? -1 : 0);
            ui.MultiChooser = p => p.Title == "역할 빌딩" ? new List<int>() : null;
            var g4 = new Game(ui, 4545);
            g4.Progress = prog4;
            g4.NewGame(new GameSetup("sabretooth", Difficulty.Normal, "brotherhood", "colossus")
                { PlayerCount = 2, HeroKey2 = "shadowcat" });
            Check(g4.W6Roles.Count == 2 && g4.W6Roles[0] != g4.W6Roles[1],
                "2인 역할은 서로 다르게 고름", string.Join(",", g4.W6Roles));

            ui.Chooser = prevChooser;
            ui.MultiChooser = prevMulti;
        }
    }
}
