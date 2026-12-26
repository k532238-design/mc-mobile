using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 듀오 봇 65판 준비 중 발견한 이상(2026-12-26).
    /// 팀업 표의 54023(겨울, 과부, 병사, 스파이) 영웅 키가 "black-widow"로 적혀 있었는데
    /// 실제 블랙 위도우 영웅 키는 "bwid"라, 블랙 위도우 덱에 이 팀업 카드를 넣으면
    /// 덱 검증이 "이 영웅의 덱에 넣을 수 없습니다"로 막았다(윈터 솔저 덱에는 들어갔다).
    /// </summary>
    public static partial class Program
    {
        private static void DuoPlan20261226(StubUi ui)
        {
            Section("듀오 봇 65판 2026-12-26 — 팀업 표 블랙 위도우 키");
            Check(DeckRules.TeamUpHeroMatches("bwid", "54023") &&
                  DeckRules.TeamUpHeroMatches("winter-soldier", "54023") &&
                  !DeckRules.TeamUpHeroMatches("spider-man", "54023"),
                "겨울, 과부, 병사, 스파이(54023) — 블랙 위도우(bwid)·윈터 솔저 덱에만 넣을 수 있다");

            var bwidDeck = new DeckDefinition { Name = "테스트", HeroKey = "bwid" };
            Check(DeckRules.AddBlockReason(bwidDeck, "54023") == null,
                "블랙 위도우 덱 빌딩 — 54023 추가가 막히지 않는다",
                DeckRules.AddBlockReason(bwidDeck, "54023") ?? "");
            var spiderDeck = new DeckDefinition { Name = "테스트", HeroKey = "spider-man" };
            Check(DeckRules.AddBlockReason(spiderDeck, "54023") != null,
                "스파이더맨 덱 빌딩 — 54023 추가는 막힌다");

            // 팀업 카드 전수 — 이름이 적힌 두 영웅 중 최소 한쪽은 실제 영웅 키여야 한다.
            // (표의 키가 실제 키와 어긋나면 그 영웅 덱에서 팀업이 통째로 막힌다.)
            string[] teamUpCodes =
            {
                "12020", "13020", "14018", "15018", "16020", "16048", "22022", "23024",
                "27019", "27050", "32021", "32050", "33023", "34023", "34035", "35023",
                "37019", "38020", "40026", "44031", "41020", "42021", "47022", "50024",
                "54022", "54023", "52024", "51025", "59026", "60031", "60055", "61027",
                "62023", "62024", "63027", "64024",
            };
            var heroKeys = CardDatabase.HeroDecks.Select(h => h.Key).ToList();
            var orphan = teamUpCodes
                .Where(code => !heroKeys.Any(k => DeckRules.TeamUpHeroMatches(k, code)))
                .ToList();
            Check(orphan.Count == 0,
                "팀업 카드 전수 — 모든 팀업 카드가 실제 영웅 덱에 들어갈 수 있다",
                string.Join(",", orphan));
            // 각 팀업 카드는 정확히 두 영웅 덱에만 들어간다.
            var wrongCount = teamUpCodes
                .Where(code => heroKeys.Count(k => DeckRules.TeamUpHeroMatches(k, code)) != 2)
                .Select(code => code + ":" + heroKeys.Count(k => DeckRules.TeamUpHeroMatches(k, code)))
                .ToList();
            Check(wrongCount.Count == 0,
                "팀업 카드 전수 — 각 팀업 카드는 정확히 두 영웅 덱에만 들어간다",
                string.Join(",", wrongCount));

            // ── 탈락 정리 — 영속 카드가 어느 구역에도 없이 남지 않는다
            // (듀오 봇 65판 이상 16건: 발톱·피닉스 포스·고체 상태 등이 Zone=Play인 채 유실)
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "wolverine", "spider-man", 61240);
                PlayerState wolf = g.Players[0];
                Card claws = wolf.Play.FirstOrDefault(c => c.Def.Code == "35002");
                Check(claws != null, "탈락 정리 준비 — 울버린의 발톱(35002)이 플레이 영역에 있다");
                g.DefeatPlayer(wolf, "테스트 탈락");
                Check(claws != null && claws.Zone == Zone.SetAside &&
                      g.RemovedFromGame.Contains(claws) &&
                      g.Players.All(p => !p.Play.Contains(claws)),
                    "탈락 정리 — 영속인 발톱도 게임에서 제거되어 유실 상태가 되지 않는다",
                    claws == null ? "none" : claws.Zone.ToString());
                Check(!g.GameEnded && g.Players[1].Defeated == false,
                    "탈락 정리 — 남은 플레이어로 게임이 계속된다");
            }

            // ── 탈락 정리 — 영속 조우 환경은 남은 플레이어 영역에 남는다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                    "spider-man", "captain-marvel", 61241);
                Card env = g.NewCard("45075a");   // 과거의 추격 — 영속 환경
                env.Zone = Zone.Play;
                g.Players[0].Play.Add(env);
                g.DefeatPlayer(g.Players[0], "테스트 탈락");
                Check(env.Zone == Zone.Play && g.Players[1].Play.Contains(env) &&
                      !g.Players[0].Play.Contains(env),
                    "탈락 정리 — 영속 조우 환경은 남은 플레이어 플레이 영역으로 옮겨 남는다",
                    env.Zone.ToString());
            }

            // ── 주문 만료 — 이미 버려진 주문은 카운터 제거로 다시 만료되지 않는다
            // (듀오 봇 65판 18판: 탈락으로 버려진 파편 폭풍이 다시 터져 조우 버린 더미에 중복)
            {
                Game g = NewDuo(ui, "ebony_maw", Difficulty.Normal, "black_order",
                    "angel", "psylocke", 61242);
                Card spell = g.NewCard("21079");   // 파편 폭풍
                spell.Counters = 1;
                spell.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(spell);
                int discardBefore = g.EncounterDiscard.Count(c => c == spell);
                int hpBefore = g.Players.Sum(p => p.Identity.Damage);
                g.MtsRemoveInvocationCounter(spell, "테스트");
                g.MtsExpireSpell(spell);
                Check(g.EncounterDiscard.Count(c => c == spell) == discardBefore &&
                      g.Players.Sum(p => p.Identity.Damage) == hpBefore,
                    "주문 만료 — 버려진 파편 폭풍은 다시 만료되지 않아 중복·피해가 없다");
            }
        }
    }
}
