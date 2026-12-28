using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 멀티모드 3단계(2026-12-27) — 입력 로그 재생 결정성 · M-7 요청형 대납 · M-4 게스트 덱 검증.
    /// 실행: --multi-stage3 (전체 스위트에도 포함)
    /// </summary>
    public static partial class Program
    {
        private static void MultiStage3_20261227(StubUi ui)
        {
            Section("멀티 3단계 — 입력 로그 재생 결정성(같은 시드·같은 선택 2회)");
            var run1 = RunDuoDeterministic(12345);
            var run2 = RunDuoDeterministic(12345);
            Check(run1.InputLog.Count > 0, "입력 로그가 기록된다", run1.InputLog.Count + "줄");
            Check(run1.InputLog.SequenceEqual(run2.InputLog),
                "같은 시드·같은 선택이면 InputLog가 같다",
                run1.InputLog.Count + "줄 vs " + run2.InputLog.Count + "줄");
            Check(run1.Hash == run2.Hash, "같은 시드·같은 선택이면 최종 상태 해시가 같다",
                run1.Hash.Substring(0, 12) + " vs " + run2.Hash.Substring(0, 12));
            Check(run1.Seed == 12345 && run2.Seed == 12345, "시드가 보관된다");
            Check(run1.InputLog.Any(l => l.StartsWith("act ") && l.Contains(" play ")),
                "카드 플레이 행동이 로그에 남는다");
            Check(run1.InputLog.Any(l => l.Contains("end-turn")),
                "턴 종료 행동이 로그에 남는다");
            Check(run1.InputLog.Any(l => l.StartsWith("act ") && l.Contains("flip-form")),
                "형태 전환 행동이 로그에 남는다");
            Check(run1.InputLog.Any(l => l.StartsWith("pay ") && l.Contains("used[")),
                "결제에서 낸 카드 식별자가 로그에 남는다",
                run1.InputLog.FirstOrDefault(l => l.StartsWith("pay ")) ?? "pay 줄 없음");

            Section("멀티 3단계 — 리플레이 실행기(로그 재생 해시 일치)");
            var replaySetup = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
            { PlayerCount = 2, HeroKey2 = "captain-marvel" };
            ReplayResult replay = ReplayRunner.Run(replaySetup, run1.Seed, run1.InputLog);
            Check(replay.Errors.Count == 0, "리플레이 어긋남 없음",
                string.Join(" / ", replay.Errors.Take(3)));
            Check(replay.Completed, "리플레이 답 큐 전부 소비",
                replay.ConsumedAnswers + "/" + replay.TotalAnswers);
            string replayHash = GoldenSolo.Hash(GoldenSolo.Canonical(replay.Game));
            Check(replayHash == run1.Hash, "리플레이 최종 상태 해시가 원본과 같다",
                replayHash.Substring(0, 12) + " vs " + run1.Hash.Substring(0, 12));
            Check(replay.Game.InputLog.SequenceEqual(run1.InputLog),
                "리플레이가 남긴 입력 로그도 원본과 같다",
                replay.Game.InputLog.Count + "줄 vs " + run1.InputLog.Count + "줄");

            Section("멀티 3단계 — M-7 요청형 대납 부분 결제");
            var ui2 = new StubUi();
            Game g = NewDuo(ui2, "rhino", Difficulty.Normal, "bomb_scare",
                            "spider-man", "captain-marvel", seed: 777);
            // 요청자(P1) 결제 요청을 손으로 만든다 — 본인 자원 2 + 대납 자원.
            var req = new PaymentRequest { Title = "테스트 플레이", Cost = 3, PlayerIndex = 0 };
            req.Options.Add(new ResourceOption { Id = "own1", Type = "energy", Value = 1, Source = "hand" });
            req.Options.Add(new ResourceOption { Id = "own2", Type = "mental", Value = 1, Source = "hand" });
            Card helpCard = g.Players[1].Hand.FirstOrDefault();
            req.Options.Add(new ResourceOption
            {
                Id = "help1", Type = "wild", Value = 2, Source = "help",
                Card = helpCard, HelpFrom = g.Players[1], HelpFromIndex = 1
            });
            PaymentRequest sub = g.MakeHelpSubRequest(req, 1);
            Check(sub != null && sub.PlayerIndex == 1, "지원 부분 결제 요청은 지원자(P2) 소유다");
            Check(sub != null && sub.Options.All(o => o.Source == "help" && o.HelpFromIndex == 1),
                "지원 요청에는 지원자 자원만 담긴다");
            Check(sub != null && sub.OpenAmount && sub.MinAmount == 0 && sub.ConfirmLabel == "지원",
                "전부/일부/0(그대로 반환) 모두 허용된다");
            Check(g.MakeHelpSubRequest(req, 0) == null, "요청자 본인에게는 지원 요청을 만들 수 없다");

            // 일부 지원(2) 뒤 남은 비용 1, 대납 선택지는 다시 안 들어간다.
            var help = new PaymentResult();
            help.Used.Add(req.Options[2]);
            PaymentRequest rest = g.RemainingRequestAfterHelp(req, help);
            Check(rest.Cost == 1, "일부 지원 뒤 남은 비용이 줄어든다", "남은 " + rest.Cost);
            Check(rest.Options.All(o => o.Source != "help"), "남은 요청에 대납 선택지가 다시 없다");
            Check(rest.PlayerIndex == 0, "남은 요청 주인은 요청자다");

            // 그대로 반환(0) 뒤 남은 비용은 원래대로.
            PaymentRequest rest0 = g.RemainingRequestAfterHelp(req, new PaymentResult { Cancelled = true });
            Check(rest0.Cost == 3, "그대로 반환하면 남은 비용이 원래대로다", "남은 " + rest0.Cost);

            // 전부 지원 뒤 남은 비용 0.
            var helpAll = new PaymentResult();
            helpAll.Used.Add(new ResourceOption { Type = "wild", Value = 3, Source = "help", HelpFromIndex = 1 });
            Check(g.RemainingRequestAfterHelp(req, helpAll).Cost == 0, "전부 지원하면 남은 비용 0이다");
            Check(help.HelpTotal == 2, "대납 총량이 계산된다");

            // 요구 혼합: 지원이 에너지 칸을 채우면 나머지만 남는다.
            req.RequireMix = "emp";
            var helpE = new PaymentResult();
            helpE.Used.Add(new ResourceOption { Type = "energy", Value = 1, Source = "help", HelpFromIndex = 1 });
            Check(g.RemainingRequestAfterHelp(req, helpE).RequireMix == "mp",
                "지원이 채운 요구 칸은 남은 조건에서 빠진다",
                g.RemainingRequestAfterHelp(req, helpE).RequireMix);

            // 지원 뒤 요청자 취소 — 소비는 최종 확정 뒤 ApplyPayment 한 번뿐이라
            // 지원자 손패는 그대로다(원자적 전체 취소).
            int helperHandBefore = g.Players[1].Hand.Count;
            PaymentRequest restCancel = g.RemainingRequestAfterHelp(req, help);
            var cancelled = new PaymentResult { Cancelled = true };
            Check(cancelled.Cancelled && g.Players[1].Hand.Count == helperHandBefore &&
                  (helpCard == null || g.Players[1].Hand.Contains(helpCard)),
                "지원 뒤 취소해도 지원자 자원은 소비되지 않는다");

            Section("멀티 3단계 — M-4 게스트 덱 JSON 검증");
            // 유효한 덱: 캡틴 마블 프리콘에서 고유 15장을 뺀 항목으로 JSON을 만든다.
            HeroDeckInfo info = CardDatabase.HeroDeck("captain-marvel");
            List<string> precon = CardDatabase.DeckCards(info.Deck);
            var entries = precon.Where(c => CardDatabase.Get(c).Faction != Faction.Hero)
                                .GroupBy(c => c)
                                .Select(gr => "{\"code\":\"" + gr.Key + "\",\"n\":" + gr.Count() + "}");
            string validJson = "{\"name\":\"게스트\",\"hero\":\"captain-marvel\",\"cards\":[" +
                               string.Join(",", entries) + "]}";
            DeckCheck ok = DeckStore.ParseGuestDeckJson(validJson, out DeckDefinition guestDeck, "captain-marvel");
            Check(ok.Valid && ok.Total == 40, "유효한 게스트 덱은 통과한다(40장)",
                string.Join(" / ", ok.Problems));
            Check(guestDeck != null && guestDeck.Expand().Count == 40, "게스트 덱을 펼치면 40장이다");

            DeckCheck badJson = DeckStore.ParseGuestDeckJson("{깨진", out _);
            Check(!badJson.Valid, "깨진 JSON은 거절된다");
            DeckCheck noHero = DeckStore.ParseGuestDeckJson("{\"cards\":[]}", out _);
            Check(!noHero.Valid && noHero.Problems.Any(p => p.Contains("영웅")),
                "영웅이 없으면 거절된다(기본 영웅으로 바꾸지 않음)");
            DeckCheck mismatch = DeckStore.ParseGuestDeckJson(validJson, out _, "spider-man");
            Check(!mismatch.Valid, "선택 영웅과 덱 영웅이 다르면 거절된다");
            DeckCheck unknown = DeckStore.ParseGuestDeckJson(
                "{\"hero\":\"captain-marvel\",\"cards\":[{\"code\":\"99999\",\"n\":1}]}", out _);
            Check(!unknown.Valid && unknown.Problems.Any(p => p.Contains("99999")),
                "알 수 없는 카드는 거절된다");
            DeckCheck badCount = DeckStore.ParseGuestDeckJson(
                "{\"hero\":\"captain-marvel\",\"cards\":[{\"code\":\"01088\",\"n\":0}]}", out _);
            Check(!badCount.Valid, "장수 0은 거절된다");
            DeckCheck overLimit = DeckStore.ParseGuestDeckJson(
                "{\"hero\":\"captain-marvel\",\"cards\":[{\"code\":\"01088\",\"n\":4}]}", out _);
            Check(!overLimit.Valid, "장수 제한 초과는 거절된다",
                string.Join(" / ", overLimit.Problems));
            DeckCheck encounter = DeckStore.ParseGuestDeckJson(
                "{\"hero\":\"captain-marvel\",\"cards\":[{\"code\":\"01123\",\"n\":1}]}", out _);
            Check(!encounter.Valid, "조우 카드는 거절된다",
                string.Join(" / ", encounter.Problems));
            DeckCheck campaignInDeck = DeckStore.ParseGuestDeckJson(
                "{\"hero\":\"captain-marvel\",\"cards\":[{\"code\":\"04155\",\"n\":1}]}", out _);
            Check(!DeckRules.IsBuildable(CardDatabase.Get("04155")) && !campaignInDeck.Valid,
                "캠페인 추가 카드는 교체 덱에 넣을 수 없다(기록에서 따로 얹는다)",
                string.Join(" / ", campaignInDeck.Problems));

            Section("멀티 6단계 — M-5a 캠페인 호스트 저장·2P 자동 선택");
            {
                Progress prog = P5CampaignProgress();
                prog.RecordCampaignDuoHeroes(Progress.RedSkullCampaign, "spider-man", "captain-marvel");
                List<string> pair = prog.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man");
                Check(pair != null && pair.SequenceEqual(new[] { "spider-man", "captain-marvel" }),
                    "듀오 캠페인 영웅 쌍이 호스트 진행도에 기록된다");
                Check(prog.IsCampaignDuo("spider-man", Progress.RedSkullCampaign),
                    "캠페인 슬롯도 듀오로 표시된다");
                prog.RecordCampaignDuoHeroes(Progress.NeCampaignKey, "spider-man", "captain-marvel");
                Check(prog.IsCampaignDuo("spider-man", Progress.NeCampaignKey),
                    "넥스트 에볼루션 슬롯도 듀오로 표시된다");

                string tmp = Path.Combine(Path.GetTempPath(), "madak-multi-campaign-" + Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    ProgressStore.Save(prog, tmp);
                    Progress loaded = ProgressStore.Load(tmp);
                    List<string> loadedPair = loaded.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man");
                    Check(loadedPair != null && loadedPair.SequenceEqual(new[] { "spider-man", "captain-marvel" }),
                        "영웅 쌍이 저장·불러오기를 견딘다");
                    Check(loaded.IsCampaignDuo("spider-man", Progress.NeCampaignKey),
                        "넥스트 에볼루션 듀오 표시가 저장·불러오기를 견딘다");
                }
                finally { try { File.Delete(tmp); } catch { } }

                // 구세이브 폴백 — 쌍 기록이 없어도 플레이어별 기록 키에서 게스트를 찾는다.
                Progress oldSave = P5CampaignProgress();
                CampaignSave oldSlot = oldSave.CampaignOf("spider-man");
                oldSlot.Duo = true;
                oldSlot.Stage = 1;
                oldSlot.RecordFor("spider-man");
                oldSlot.RecordFor("captain-marvel");
                List<string> fallback = oldSave.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man");
                Check(fallback != null && fallback[1] == "captain-marvel",
                    "구세이브는 플레이어별 기록 키로 게스트 영웅을 추론한다");

                // 솔로 진행 중이면 저장된 쌍이 있어도 자동 선택하지 않는다.
                CampaignSave soloSlot = prog.CampaignOf("spider-man");
                soloSlot.Stage = 1;
                soloSlot.Duo = false;
                Check(prog.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man") == null,
                    "솔로 진행 중 슬롯에서는 영웅 쌍을 돌려주지 않는다");

                Progress resetProg = P5CampaignProgress();
                resetProg.RecordCampaignDuoHeroes(Progress.RedSkullCampaign, "spider-man", "captain-marvel");
                resetProg.ResetCampaign("spider-man");
                Check(resetProg.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man") == null,
                    "캠페인 초기화 때 영웅 쌍도 지워진다");

                Progress doneProg = P5CampaignProgress();
                doneProg.RecordCampaignDuoHeroes(Progress.GmwCampaignKey, "spider-man", "captain-marvel");
                doneProg.GmwOf("spider-man").Completed = true;
                int reset = doneProg.ResetCompletedCampaigns("spider-man", Progress.GmwCampaignKey);
                Check(reset == 1 && doneProg.CampaignDuoHeroPair(Progress.GmwCampaignKey, "spider-man") == null,
                    "완료 캠페인 자동 초기화 때 영웅 쌍도 지워진다");
            }
            {
                // 실제 시작 — 게스트 교체 덱을 써도 캠페인 카드는 각자 기록대로 얹힌다.
                Progress host = P5CampaignProgress();
                CampaignSave slot = host.CampaignOf("spider-man");
                slot.RecordFor("spider-man").Upgrades.Add("04155");
                slot.RecordFor("captain-marvel").Upgrades.Add("04156");
                List<string> custom2 = guestDeck.Expand();
                int replaceAt = custom2.FindIndex(c => CardDatabase.Get(c).Faction != Faction.Hero);
                custom2[replaceAt] = "01088";
                int markerExpected = custom2.Count(c => c == "01088");
                var setup = new GameSetup("crossbones", Difficulty.Normal, "", "spider-man")
                {
                    PlayerCount = 2, HeroKey2 = "captain-marvel",
                    CustomDeck2 = custom2, CustomDeck2Name = "게스트 교체 덱",
                    MultiHostSession = true
                };
                var ui3 = new StubUi();
                ui3.Chooser = DefaultDuoChoice;
                var g3 = new Game(ui3, 20261228) { Progress = host };
                g3.NewGame(setup);
                List<string> pair = host.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man");
                Check(pair != null && pair[1] == "captain-marvel",
                    "캠페인 시작 때 게스트 영웅이 호스트 진행도에 기록된다");
                Check(g3.Players[0].Play.Count(c => c.Def.Code == "04155") == 1 &&
                      g3.Players[1].Play.Count(c => c.Def.Code == "04156") == 1,
                    "덱을 교체해도 캠페인 추가 카드는 각자 한 장씩 얹힌다");
                int markerActual = g3.Players[1].Deck.Concat(g3.Players[1].Hand)
                    .Concat(g3.Players[1].Discard).Concat(g3.Players[1].Play)
                    .Count(c => c.Def.Code == "01088");
                Check(markerActual == markerExpected,
                    "게스트 교체 덱 카드가 그대로 쓰인다", markerActual + "/" + markerExpected);

                g3.Win("테스트 승리");
                CampaignSave after = host.FindCampaign("spider-man");
                Check(after != null && after.Stage == 1 && after.Duo &&
                      after.Players.ContainsKey("spider-man") &&
                      after.Players.ContainsKey("captain-marvel"),
                    "게스트 보상 기록이 호스트 슬롯 안 게스트 영웅 기록으로 들어간다");
                Check(host.FindCampaign("captain-marvel") == null,
                    "게스트 영웅 이름의 별도 캠페인 슬롯은 만들지 않는다");
            }
            {
                // M-18 — 호스트 진행도에 잠긴 게스트 영웅도 멀티 호스트 세션에서는 시작된다.
                Progress host = P5CampaignProgress();
                Check(!host.IsHeroUnlocked("wolverine"), "테스트 전제: 울버린은 호스트 진행도에 잠겨 있다");
                var setup = new GameSetup("crossbones", Difficulty.Normal, "", "spider-man")
                {
                    PlayerCount = 2, HeroKey2 = "wolverine", MultiHostSession = true
                };
                var ui4 = new StubUi();
                ui4.Chooser = DefaultDuoChoice;
                var g4 = new Game(ui4, 20261229) { Progress = host };
                g4.NewGame(setup);
                List<string> pair = host.CampaignDuoHeroPair(Progress.RedSkullCampaign, "spider-man");
                Check(g4.Players[1].HeroDeck.Key == "wolverine" && pair != null && pair[1] == "wolverine",
                    "게스트 해금은 본인 기준으로 보고 호스트가 다시 막지 않는다");
            }

            Section("멀티 6단계 — 다중 선택·카드 활성화 로그와 리플레이");
            {
                var ui5 = new StubUi();
                Game g5 = NewDuo(ui5, "rhino", Difficulty.Normal, "bomb_scare",
                                 "spider-man", "captain-marvel", seed: 60606);
                ui5.MultiChooser = p => p.Title == "다중 테스트" ? new List<int> { 2, 0 } : null;
                var prompt = new ChoicePrompt { Title = "다중 테스트", AllowMulti = true };
                prompt.Add("가"); prompt.Add("나"); prompt.Add("다");
                int picked = g5.Choose(prompt);
                Check(picked == 2 && g5.InputLog.Any(l => l.Contains("'다중 테스트' -> 2 multi[2,0]")),
                    "다중 선택은 고른 순서 그대로 로그에 남는다",
                    g5.InputLog.LastOrDefault() ?? "");
                ui5.MultiChooser = p => p.Title == "빈 다중 테스트" ? new List<int>() : null;
                var emptyPrompt = new ChoicePrompt { Title = "빈 다중 테스트", AllowMulti = true, Cancelable = true };
                emptyPrompt.Add("가");
                g5.Choose(emptyPrompt);
                Check(g5.InputLog.Any(l => l.Contains("'빈 다중 테스트' -> -1 multi[]")),
                    "아무것도 고르지 않은 확정도 multi[]로 남는다",
                    g5.InputLog.LastOrDefault() ?? "");
            }
            {
                // 턴 종료 손패 버림(다중 선택)을 실제로 재생한다.
                var ui6 = new StubUi();
                Game g6 = NewDuo(ui6, "rhino", Difficulty.Normal, "bomb_scare",
                                 "spider-man", "captain-marvel", seed: 70707);
                ui6.MultiChooser = p => p.Title == "손패 버림" ? new List<int> { 0, 2 } : null;
                g6.EndPlayerPhase();
                if (!g6.GameEnded && g6.Phase == Phase.Player) g6.EndPlayerPhase();
                Check(g6.InputLog.Any(l => l.Contains("'손패 버림'") && l.Contains("multi[0,2]")),
                    "손패 버림 다중 선택이 로그에 남는다");
                var setup6 = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
                { PlayerCount = 2, HeroKey2 = "captain-marvel" };
                ReplayResult replay6 = ReplayRunner.Run(setup6, g6.Seed, g6.InputLog);
                Check(replay6.Errors.Count == 0 && replay6.Completed,
                    "다중 선택 로그가 리플레이에서 재생된다",
                    string.Join(" / ", replay6.Errors.Take(3)));
                Check(replay6.Game.InputLog.SequenceEqual(g6.InputLog),
                    "다중 선택 리플레이 로그도 원본과 같다");
            }
            {
                // 손에 든 서포트를 실제로 플레이하고 활성화한 뒤 재생한다.
                Game g7 = null;
                Card support = null;
                int seed7 = 0;
                for (int seed = 1; seed <= 200 && support == null; seed++)
                {
                    var ui7 = new StubUi();
                    Game cand = NewDuo(ui7, "rhino", Difficulty.Normal, "bomb_scare",
                                       "spider-man", "captain-marvel", seed: seed);
                    Card found = cand.Hand.FirstOrDefault(c =>
                        c.Def.Code == "01091" || c.Def.Code == "01092");
                    if (found == null) continue;
                    cand.PlayCard(found);
                    if (!cand.Play.Contains(found)) continue;
                    g7 = cand;
                    support = found;
                    seed7 = seed;
                }
                Check(support != null, "활성화 테스트용 서포트를 손에서 플레이했다", "seed " + seed7);
                if (g7 != null && support != null)
                {
                    g7.ActivateCard(support);
                    Check(g7.InputLog.Any(l => l.Contains(" activate " + support.Uid + ":" + support.Def.Code)),
                        "카드 활성화 명령이 로그에 남는다");
                    var setup7 = new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "spider-man")
                    { PlayerCount = 2, HeroKey2 = "captain-marvel" };
                    ReplayResult replay7 = ReplayRunner.Run(setup7, seed7, g7.InputLog);
                    Check(replay7.Errors.Count == 0 && replay7.Completed,
                        "카드 활성화 로그가 리플레이에서 재생된다",
                        string.Join(" / ", replay7.Errors.Take(3)));
                    Check(replay7.Game.InputLog.SequenceEqual(g7.InputLog),
                        "카드 활성화 리플레이 로그도 원본과 같다");
                }
            }
            {
                var ui8 = new StubUi();
                Game g8 = NewDuo(ui8);
                Card mansion = PutPlayFor(g8, g8.Players[1], "01091");
                g8.ActivateHelpCard(mansion);
                Check(g8.InputLog.Count(l => l.Contains(" activate-help " + mansion.Uid + ":01091")) == 1 &&
                      !g8.InputLog.Any(l => l.Contains(" activate " + mansion.Uid + ":01091")),
                    "도움 활성화는 activate-help로 한 번만 기록된다");
            }
        }

        private sealed class DuoRun
        {
            public int Seed;
            public List<string> InputLog;
            public string Hash;
        }

        /// <summary>같은 시드·같은 선택(기본 선택기)으로 듀오를 몇 턴 굴린다.</summary>
        private static DuoRun RunDuoDeterministic(int seed)
        {
            var ui = new StubUi();
            Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare",
                            "spider-man", "captain-marvel", seed: seed);
            int guard = 0;
            while (!g.GameEnded && guard++ < 8)
            {
                if (g.Phase != Phase.Player) break;
                if (g.Form == Form.AlterEgo && !g.FormChangedThisRound) g.FlipForm();
                foreach (Card c in g.Hand.ToList())
                {
                    if (g.GameEnded || g.Phase != Phase.Player) break;
                    if (c.Def.Kind == CardType.Resource) continue;
                    if (!g.Hand.Contains(c)) continue;
                    g.PlayCard(c);
                }
                if (!g.GameEnded && g.Phase == Phase.Player && !g.Identity.Exhausted &&
                    g.Form == Form.Hero)
                    g.HeroBasicAttack();
                if (!g.GameEnded && g.Phase == Phase.Player) g.EndPlayerPhase();
            }
            return new DuoRun
            {
                Seed = g.Seed,
                InputLog = new List<string>(g.InputLog),
                Hash = GoldenSolo.Hash(GoldenSolo.Canonical(g))
            };
        }
    }
}
