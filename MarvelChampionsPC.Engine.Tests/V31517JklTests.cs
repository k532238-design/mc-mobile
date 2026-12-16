using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.15.17 — 남은 규칙 항목 J · K · L.
    ///  · J: 2인 동시 격발 순서 — 선 플레이어 우선 기본 순서 + 선 플레이어 선택 UI(기존 Choose 창 재사용).
    ///       ResolveTriggerQueue 연결은 v3.15.17 항목 I에서 완료됐다(같은 등급 묶음을 꺼낸 직후,
    ///       대기 판정 뒤에 ChooseSimultaneousOrder 호출).
    ///  · K: 팀업 교체(RRG Appendix I p.50) — 셋업 시점에 상대 정체성과 매칭되는 고유 동료를 팀업 카드로 교체.
    ///  · L: 멀리건 호출 순서(RRG Appendix II) — 드로우(14단계)를 시나리오 셋업(12·13단계) 뒤로 이동.
    ///       플레이어 셋업 능력(16단계)의 멀리건 뒤 이동은 Menu.cs 연결이 필요해 남은 항목이다.
    /// 빌드/테스트 실행은 이 환경에서 불가(.NET SDK 없음) — 작성만 하고 돌리지 않았다.
    /// </summary>
    public static partial class Program
    {
        private static void V31517Jkl(StubUi ui)
        {
            // ══════════════════════════════════════════ J-1. 기본 순서: 선 플레이어 우선
            Section("v3.15.17 — J: 동시 격발 기본 순서(선 플레이어 우선)");
            {
                Game g = NewDuo(ui);
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                ReactionOffer o1 = new ReactionOffer { Name = "p1 능력", Card = p1.Hand[0] };
                ReactionOffer o2 = new ReactionOffer { Name = "p2 능력", Card = p2.Hand[0] };
                TriggeredAbility unknown = TriggeredAbility.OptionalResponse("빌런 능력", "공개될 때",
                    () => true);
                // 일부러 2P 것부터 접수한다 — 기본 순서가 선 플레이어(1P) 것부터로 바로잡아야 한다.
                var tier = new List<TriggeredAbility>
                {
                    o2.ToTriggered("테스트"), o1.ToTriggered("테스트"), unknown
                };
                List<TriggeredAbility> ordered = g.OrderTriggeredFirstPlayerFirst(tier);
                Check(string.Join(",", ordered.Select(a => a.Name)) == "p1 능력,p2 능력,빌런 능력",
                    "기본 순서: 선 플레이어 능력 → 다른 플레이어 능력 → 주인 없는 능력(빌런·조우)",
                    string.Join(",", ordered.Select(a => a.Name)));
                Check(g.OwnerIndexOfTriggered(o1.ToTriggered("테스트")) == 0
                    && g.OwnerIndexOfTriggered(o2.ToTriggered("테스트")) == 1
                    && g.OwnerIndexOfTriggered(unknown) == -1,
                    "격발 능력 주인 판정: 손패 카드가 있는 플레이어 / 없으면 -1");
            }

            // ══════════════════════════════════════════ J-2. 선택 UI: 선 플레이어가 순서를 고른다
            Section("v3.15.17 — J: 선 플레이어 순서 선택 UI(기존 Choose 창)");
            {
                var u2 = new StubUi();
                Game g = NewDuo(u2);
                PlayerState p1 = g.Players[0], p2 = g.Players[1];
                var tier = new List<TriggeredAbility>
                {
                    new ReactionOffer { Name = "p2 능력", Card = p2.Hand[0] }.ToTriggered("테스트"),
                    new ReactionOffer { Name = "p1 능력", Card = p1.Hand[0] }.ToTriggered("테스트")
                };
                int promptsBefore = u2.Prompts.Count;
                List<TriggeredAbility> picked = g.ChooseSimultaneousOrder(tier, "테스트 격발");
                Check(string.Join(",", picked.Select(a => a.Name)) == "p1 능력,p2 능력",
                    "선 플레이어가 첫 선택지(기본 순서 첫째)를 고르면 그 순서대로 해결된다",
                    string.Join(",", picked.Select(a => a.Name)));
                ChoicePrompt shown = u2.Prompts.Skip(promptsBefore)
                    .FirstOrDefault(p => p.Title != null && p.Title.StartsWith("동시 격발 순서"));
                Check(shown != null && shown.PlayerIndex == 0,
                    "순서 선택 창은 선 플레이어(플레이어 1) 매트로 뜬다",
                    shown == null ? "창 없음" : "PlayerIndex=" + shown.PlayerIndex);
            }

            // ══════════════════════════════════════════ J-3. 1인에서는 묻지 않는다
            {
                var u1 = new StubUi();
                Game g = NewSetup(u1, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                var tier = new List<TriggeredAbility>
                {
                    TriggeredAbility.OptionalResponse("a", "x", () => true),
                    TriggeredAbility.OptionalResponse("b", "x", () => true)
                };
                int promptsBefore = u1.Prompts.Count;
                List<TriggeredAbility> kept = g.ChooseSimultaneousOrder(tier, "테스트 격발");
                Check(string.Join(",", kept.Select(a => a.Name)) == "a,b"
                    && u1.Prompts.Count == promptsBefore,
                    "1인에서는 순서 선택 창을 띄우지 않고 접수 순서 그대로",
                    "prompts+" + (u1.Prompts.Count - promptsBefore));
            }

            // ══════════════════════════════════════════ K-1. 팀업 카드 찾기(본문 기반)
            Section("v3.15.17 — K: 팀업 카드 찾기(RRG Appendix I p.50)");
            {
                Check(DeckRules.FindTeamUpCard("ant-man", "wasp") == "12020"
                    && DeckRules.FindTeamUpCard("wasp", "ant-man") == "13020",
                    "군집 전술: 바꾸는 플레이어의 팩 코드를 쓴다(앤트맨 12020 / 와스프 13020)");
                Check(DeckRules.FindTeamUpCard("gamora", "nebula") == "22022",
                    "타노스의 딸들: 가모라+네뷸라");
                Check(DeckRules.FindTeamUpCard("iron-man", "war-machine") == "23024",
                    "둘이서 세상을 마주하다: 아이언맨+워 머신");
                Check(DeckRules.FindTeamUpCard("cyclops", "phoenix") == "33023"
                    && DeckRules.FindTeamUpCard("phoenix", "cyclops") == "34023",
                    "정신 교감: 사이클롭스 33023 / 피닉스 34023");
                Check(DeckRules.FindTeamUpCard("ghost-spider", "miles-morales") == "27019",
                    "어린 사랑: 일상명(그웬 스테이시·마일스 모랄레스)으로 적힌 팀업 카드도 찾는다");
                Check(DeckRules.FindTeamUpCard("spider-man", "captain-marvel") == null
                    && DeckRules.FindTeamUpCard("spider-man", "spider-man") == null,
                    "팀업 카드가 없는 조합·같은 영웅끼리는 null");
            }

            // ══════════════════════════════════════════ K-2. 교체 대상 찾기
            {
                Check(DeckRules.FindTeamUpSwapTarget("gamora", "nebula",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("gamora").Deck)) == "18002",
                    "가모라 덱의 네뷸라 동료(18002)가 교체 대상이다");
                Check(DeckRules.FindTeamUpSwapTarget("iron-man", "war-machine",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("iron-man").Deck)) == "01030",
                    "아이언맨 덱의 워 머신 동료(01030)가 교체 대상이다");
                Check(DeckRules.FindTeamUpSwapTarget("ant-man", "wasp",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("ant-man").Deck)) == "12002",
                    "앤트맨 덱의 와스프 동료(12002)가 교체 대상이다");
                Check(DeckRules.FindTeamUpSwapTarget("cyclops", "phoenix",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("cyclops").Deck)) == "33002",
                    "사이클롭스 덱의 피닉스 동료(33002)가 교체 대상이다");
                Check(DeckRules.FindTeamUpSwapTarget("spider-man", "captain-marvel",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("spider-man").Deck)) == null,
                    "매칭되는 고유 카드가 없으면 교체 대상이 없다");
                Check(DeckRules.FindTeamUpSwapTarget("phoenix", "storm",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("phoenix").Deck)) == null,
                    "피닉스 덱의 스톰 동료(34021)는 성향 동료라 identity-specific이 아니어서 교체 대상이 아니다");
                Check(DeckRules.FindTeamUpSwapTarget("gambit", "rogue",
                        CardDatabase.DeckCards(CardDatabase.HeroDeck("gambit").Deck)) == null,
                    "갬빗 덱의 로그 동료(37002)는 부제가 없어 기존 고유 매칭(RRG p.45)으로는 로그 아이덴티티와 매칭되지 않는다");
            }

            // ══════════════════════════════════════════ K-3. 팀업 카드 덱 검증(표 확장)
            {
                Check(!DeckRules.TeamUpHeroMatches("spider-man", "12020")
                    && DeckRules.TeamUpHeroMatches("ant-man", "12020")
                    && DeckRules.TeamUpHeroMatches("wasp", "13020"),
                    "군집 전술은 앤트맨·와스프 덱에만 들어간다(예전에는 아무 덱에나 들어갔다)");
                Check(DeckRules.TeamUpHeroMatches("ghost-spider", "27019")
                    && DeckRules.TeamUpHeroMatches("miles-morales", "27019")
                    && !DeckRules.TeamUpHeroMatches("spider-man", "27019"),
                    "어린 사랑은 고스트 스파이더·마일스 모랄레스 덱에만 들어간다");
            }

            // ══════════════════════════════════════════ K-4. 셋업 시점 교체(가모라 + 네뷸라)
            Section("v3.15.17 — K: 셋업 시점 팀업 교체(가모라 + 네뷸라)");
            {
                // ① 그대로 두기(첫 선택지) — 창은 뜨지만 덱은 바뀌지 않는다.
                var uk = new StubUi();
                Game gk = NewDuo(uk, "rhino", Difficulty.Normal, "bomb_scare", "gamora", "nebula");
                PlayerState gp = gk.Players[0], np = gk.Players[1];
                Check(uk.Prompts.Any(p => p.Title != null && p.Title.StartsWith("팀업 교체")),
                    "가모라+네뷸라 2인 셋업에서 팀업 교체 창이 뜬다");
                Check(uk.Prompts.Count(p => p.Title != null && p.Title.StartsWith("팀업 교체")) == 1,
                    "팀업 교체 창은 가모라 쪽에 한 번만 뜬다(네뷸라 쪽은 팀업 카드를 이미 가졌다)",
                    uk.Prompts.Count(p => p.Title != null && p.Title.StartsWith("팀업 교체")).ToString());
                Check(gp.Deck.Concat(gp.Hand).Any(c => c.Def.Code == "18002")
                    && !gp.Deck.Concat(gp.Hand).Any(c => c.Def.Code == "22022"),
                    "그대로 두면 네뷸라 동료가 남고 타노스의 딸들은 들어오지 않는다");
                Check(gp.Deck.Count + gp.Hand.Count == 40, "교체 여부와 무관하게 덱 장수는 40장 유지",
                    (gp.Deck.Count + gp.Hand.Count).ToString());
                Check(np.Deck.Concat(np.Hand).Any(c => c.Def.Code == "22022"),
                    "네뷸라 쪽은 추천 덱에 팀업 카드가 이미 있어 교체 창이 뜨지 않는다");

                // ② 교체하기(두 번째 선택지) — 네뷸라 동료 1장이 타노스의 딸들 1장으로 바뀐다.
                var us = new StubUi();
                us.Chooser = p =>
                {
                    if (p.Title != null && p.Title.StartsWith("팀업 교체")) return 1;
                    for (int i = 0; i < p.Options.Count; i++) if (p.Options[i].Enabled) return i;
                    return p.Options.Count > 0 ? 0 : -1;
                };
                var gs = new Game(us, 4242);
                gs.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "gamora")
                    { PlayerCount = 2, HeroKey2 = "nebula" });
                PlayerState sp = gs.Players[0];
                Check(!sp.Deck.Concat(sp.Hand).Any(c => c.Def.Code == "18002")
                    && sp.Deck.Concat(sp.Hand).Any(c => c.Def.Code == "22022"),
                    "교체하면 네뷸라 동료 대신 타노스의 딸들이 덱에 들어간다");
                Check(sp.Deck.Count + sp.Hand.Count == 40 && sp.Hand.Count == 6,
                    "교체는 1장 대 1장 — 덱 40장·손패 6장 유지",
                    $"deck+hand={sp.Deck.Count + sp.Hand.Count} hand={sp.Hand.Count}");
            }

            // ══════════════════════════════════════════ L. 드로우는 시나리오 셋업 뒤
            Section("v3.15.17 — L: 드로우(14단계)는 시나리오 셋업(12·13단계) 뒤");
            {
                Game cap = NewSetup(ui, "risky_business", Difficulty.Normal, "goblin_gimmicks", "captain-america");
                Check(cap.Hand.Count == 7 && cap.Deck.Count == 33
                    && cap.Hand.Any(c => c.Def.Code == "03009"),
                    "캡틴 아메리카: 셋업이 가득 찬 덱에서 방패를 항상 찾아 손패 7(6+방패)·덱 33",
                    $"hand={cap.Hand.Count} deck={cap.Deck.Count}");
                Game tch = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
                Check(tch.Hand.Count == 7 && tch.Deck.Count == 33
                    && tch.Hand.Any(c => c.Def.Code == "01046" || c.Def.Code == "01047"
                        || c.Def.Code == "01048" || c.Def.Code == "01049"),
                    "티찰라: 예지가 가득 찬 덱에서 블랙 팬서 업그레이드를 항상 찾아 손패 7·덱 33",
                    $"hand={tch.Hand.Count} deck={tch.Deck.Count}");
                Game sp = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                Check(sp.Hand.Count == 6 && sp.Deck.Count == 34,
                    "셋업 탐색이 없는 영웅은 예전과 같다 — 손패 6·덱 34",
                    $"hand={sp.Hand.Count} deck={sp.Deck.Count}");
                Game duo = NewDuo(ui);
                Check(duo.Players[0].Hand.Count == 6 && duo.Players[1].Hand.Count == 6,
                    "2인도 셋업 뒤에 뽑는다 — 각자 손패 6장",
                    $"{duo.Players[0].Hand.Count}/{duo.Players[1].Hand.Count}");
            }
        }
    }
}
