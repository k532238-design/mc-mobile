using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;

namespace MarvelChampionsPC.Mobile.Smoke
{
    /// <summary>
    /// EngineBridge 를 리눅스에서 실제로 돌려 보는 하네스.
    ///
    ///  1) 화면(JS) 대신 이 클래스가 '받는 쪽'이 되어 메시지를 기록하고 자동으로 답한다.
    ///  2) 메뉴(진행도·영웅·시나리오·모듈러) → 덱 빌딩(담기·저장) → 내 덱으로 게임 시작 →
    ///     메인 메뉴로 나가기(quit) → 듀오 시작 검사 → 실제 게임 진행(멀리건 → 카드 → 공격 → 턴 종료)
    ///     까지 PC판과 같은 순서로 밟아 본다.
    ///  3) 브릿지가 쓰는 엔진 타입·메서드 시그니처가 실제와 맞는지, JSON 이 만들어지는지 확인한다.
    ///
    /// iOS 를 빌드할 수 없는 환경에서 브릿지 코드를 검증하는 용도다(앱에는 포함되지 않는다).
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            int turns = 3;
            string scenario = "rhino";
            string hero = "spider-man";
            string dump = null;
            string menuJson = null;
            string deckJson = null;
            string historyJson = null;
            bool unlockAll = false;
            bool pipe = false;
            int dumpRound = 0;
            bool dumpBest = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--turns" && i + 1 < args.Length) int.TryParse(args[i + 1], out turns);
                if (args[i] == "--scenario" && i + 1 < args.Length) scenario = args[i + 1];
                if (args[i] == "--hero" && i + 1 < args.Length) hero = args[i + 1];
                if (args[i] == "--dump" && i + 1 < args.Length) dump = args[i + 1];
                if (args[i] == "--menu-json" && i + 1 < args.Length) menuJson = args[i + 1];
                if (args[i] == "--deck-json" && i + 1 < args.Length) deckJson = args[i + 1];
                if (args[i] == "--unlock-all") unlockAll = true;
                if (args[i] == "--dump-round" && i + 1 < args.Length) int.TryParse(args[i + 1], out dumpRound);
                if (args[i] == "--dump-best") dumpBest = true;
                if (args[i] == "--history-json" && i + 1 < args.Length) historyJson = args[i + 1];
                if (args[i] == "--pipe" || args[i] == "--stdio") pipe = true;
            }

            // 양방향 파이프 모드 — Playwright 봇(tools/mobile_bot_e2e.py)이 실제 화면과 연결한다.
            if (pipe) return RunPipe(unlockAll);

            // 검증용 임시 저장소(진행도·덱) — 하네스가 지우고 시작해 결과가 항상 같게 만든다.
            string dataDir = Path.Combine(AppContext.BaseDirectory, "_smoke_data");
            try { if (Directory.Exists(dataDir)) Directory.Delete(dataDir, true); } catch { }
            Directory.CreateDirectory(dataDir);
            Environment.SetEnvironmentVariable("MC_DATA_DIR", dataDir);

            Harness h = new Harness();
            EngineBridge bridge = new EngineBridge(h);
            h.Bridge = bridge;

            Console.WriteLine("=== 브릿지 스모크: 준비 ===");
            bridge.Hello();
            if (!h.Ready.Wait(20000))
            {
                Fail("ready 메시지가 오지 않았습니다(카드 데이터를 읽지 못했을 수 있습니다).");
                return 1;
            }
            Console.WriteLine("카드 수: " + bridge.CardCount);

            // 'Pool 성향(데드풀 팩 44xxx) 카드가 해금 전에는 풀에 없고, 전체 해금 뒤에는 보이는지 확인한다.
            int poolBefore = PoolCount(bridge, h, "spider-man");
            Console.WriteLine("'Pool 성향 카드(해금 전): " + poolBefore + "장");

            if (unlockAll)
            {
                // 화면 확인용 — 설정의 '전체 해금(연습)'을 누른 상태로 덤프한다.
                int us = h.MenuSeq;
                bridge.SendCommand("{\"cmd\":\"unlockAll\"}");
                h.WaitUntil(() => h.MenuSeq > us, 20000);
                Console.WriteLine("전체 해금 적용 — 영웅 " + h.Int(h.Obj(h.LastMenu, "progress"), "heroes") +
                                  "명 · 시나리오 " + h.Int(h.Obj(h.LastMenu, "progress"), "scenarios") + "개");
                // 덱 빌딩도 해금된 카드 전체에서 고른다.
                Console.WriteLine("'Pool 성향 카드(전체 해금 후): " + PoolCount(bridge, h, "spider-man") + "장");
            }

            // ── 1) 메뉴 — PC판 메인 메뉴가 읽는 진행도·영웅·시나리오·모듈러
            Console.WriteLine();
            Console.WriteLine("=== 1) 메뉴(진행도 → 영웅·시나리오·모듈러·내 덱) ===");
            int menuSeq = h.MenuSeq;
            bridge.SendCommand("{\"cmd\":\"menu\"}");
            if (!h.WaitUntil(() => h.MenuSeq > menuSeq, 20000) || h.LastMenu == null)
            {
                Fail("메뉴 응답이 오지 않았습니다.\n" + h.LastError);
                return 1;
            }
            JsonObject menu = h.LastMenu;
            Console.WriteLine("영웅 " + h.Count(menu["heroes"] as JsonArray) + "명(해금 " +
                              h.Int(menu["progress"] as JsonObject, "heroes") + ") · 시나리오 " +
                              h.Count(menu["scenarios"] as JsonArray) + "개(해금 " +
                              h.Int(menu["progress"] as JsonObject, "scenarios") + ") · 모듈러 " +
                              h.Count(menu["modules"] as JsonArray) + " · 내 덱 " +
                              h.Count(menu["decks"] as JsonArray) + "벌");
            if (h.Count(menu["heroes"] as JsonArray) == 0 || h.Count(menu["modules"] as JsonArray) == 0)
            {
                Fail("메뉴에 영웅·모듈러가 없습니다.");
                return 1;
            }
            int unlockedHeroes = 0;
            foreach (JsonNode n in menu["heroes"] as JsonArray)
                if (h.Bool(n as JsonObject, "unlocked")) unlockedHeroes++;
            Console.WriteLine("기본 해금 영웅 " + unlockedHeroes + "명 · 택1 보상 팩 " +
                              h.Count((menu["progress"] as JsonObject)["pendingChoices"] as JsonArray) + "개");

            // 시나리오 잠금 상태(영웅 기준) — 라이노는 열려 있고, 뒤 단계는 잠겨 있어야 한다
            JsonObject rhino = h.Find(menu["scenarios"] as JsonArray, "key", "rhino");
            JsonObject ultron = h.Find(menu["scenarios"] as JsonArray, "key", "ultron");
            Console.WriteLine("라이노 open=" + h.Bool(rhino, "open") + " · 울트론 open=" + h.Bool(ultron, "open") +
                              (ultron != null && !h.Bool(ultron, "open") ? " (사유: " + h.Str(ultron, "why") + ")" : ""));
            if (rhino == null || !h.Bool(rhino, "open"))
            {
                Fail("라이노가 열려 있지 않습니다(진행도 기본값 문제).");
                return 1;
            }

            if (!string.IsNullOrEmpty(menuJson))
            {
                try
                {
                    File.WriteAllText(menuJson, menu.ToJsonString());
                    Console.WriteLine("메뉴 JSON 저장: " + menuJson);
                }
                catch (Exception ex) { Console.WriteLine("메뉴 JSON 저장 실패: " + ex.Message); }
            }

            // ── 2) 덱 빌딩 — 새 덱 → 카드 담기(40장 규칙) → 저장 → 목록
            Console.WriteLine();
            Console.WriteLine("=== 2) 덱 빌딩(새 덱 → 담기 → 저장) ===");
            int deckSeq = h.DeckSeq;
            bridge.SendCommand("{\"cmd\":\"deckNew\",\"hero\":\"" + hero + "\",\"aspect\":\"justice\"}");
            if (!h.WaitUntil(() => h.DeckSeq > deckSeq, 20000) || h.LastDeck == null)
            {
                Fail("덱 화면 응답이 없습니다.\n" + h.LastError);
                return 1;
            }
            Console.WriteLine("새 덱 성향=" + h.Str(h.Obj(h.LastDeck, "deck"), "aspect") + " · 풀 " +
                              h.Count(h.LastDeck["pool"] as JsonArray) + "장");

            int added = 0;
            // 성향 탭을 옮겨 가며 담는다(PC판 덱 빌딩과 같은 방식: 성향 카드 + 공용 카드).
            string[] tabs = { "justice", "basic" };
            foreach (string tab in tabs)
            {
                int tabSeq = h.DeckSeq;
                bridge.SendCommand("{\"cmd\":\"deck\",\"aspect\":\"" + tab + "\"}");
                h.WaitUntil(() => h.DeckSeq > tabSeq, 15000);
                Console.WriteLine("성향 탭 " + tab + " — 풀 " + h.Count(h.LastDeck["pool"] as JsonArray) + "장");
                for (int guard = 0; guard < 120 && !h.Bool(h.Obj(h.LastDeck, "deck"), "valid"); guard++)
                {
                    JsonObject pickCard = h.FirstAddable(h.LastDeck["pool"] as JsonArray);
                    if (pickCard == null) break;
                    int before = h.DeckSeq;
                    bridge.SendCommand("{\"cmd\":\"deckAdd\",\"code\":\"" + h.Str(pickCard, "code") +
                                       "\",\"aspect\":\"" + tab + "\"}");
                    if (!h.WaitUntil(() => h.DeckSeq > before, 15000)) break;
                    added++;
                    if (h.Int(h.Obj(h.LastDeck, "deck"), "total") >= 50) break;
                }
                if (h.Bool(h.Obj(h.LastDeck, "deck"), "valid")) break;
            }
            int deckTotal = h.Int(h.Obj(h.LastDeck, "deck"), "total");
            bool deckValid = h.Bool(h.Obj(h.LastDeck, "deck"), "valid");
            Console.WriteLine("카드 " + added + "장 담음 → " + deckTotal + "장 · 검증=" +
                              (deckValid ? "플레이 가능" : h.Str(h.Obj(h.LastDeck, "deck"), "summary")));
            if (!deckValid)
            {
                Fail("덱 빌딩으로 플레이 가능한 덱(40~50장)을 만들지 못했습니다: " + h.Str(h.Obj(h.LastDeck, "deck"), "summary"));
                return 1;
            }

            // 덱 이름을 정하고 저장한다(PC판 SAVE 와 같은 경로).
            int nameSeq = h.DeckSeq;
            bridge.SendCommand("{\"cmd\":\"deckName\",\"name\":\"스파이더맨 정의\"}");
            h.WaitUntil(() => h.DeckSeq > nameSeq, 15000);

            if (!string.IsNullOrEmpty(deckJson))
            {
                try
                {
                    File.WriteAllText(deckJson, h.LastDeck.ToJsonString());
                    Console.WriteLine("덱 JSON 저장: " + deckJson);
                }
                catch (Exception ex) { Console.WriteLine("덱 JSON 저장 실패: " + ex.Message); }
            }

            int saveSeq = h.DeckSavedSeq;
            bridge.SendCommand("{\"cmd\":\"deckSave\"}");
            if (!h.WaitUntil(() => h.DeckSavedSeq > saveSeq, 20000))
            {
                Fail("덱 저장 응답이 없습니다.\n" + h.LastError);
                return 1;
            }
            string deckPath = h.LastDeckPath;
            Console.WriteLine("덱 저장: " + deckPath + " · 목록 " + h.Count(h.LastDecks, "items") + "벌");
            if (string.IsNullOrEmpty(deckPath) || !File.Exists(deckPath))
            {
                Fail("덱 파일이 만들어지지 않았습니다: " + deckPath);
                return 1;
            }

            // ── 2b) MarvelCDB 덱 가져오기 — (1) 붙여넣은 텍스트 (2) 주소(인터넷 되면)
            Console.WriteLine();
            Console.WriteLine("=== 2b) MarvelCDB 덱 가져오기 ===");
            int impSeq = h.DeckImportSeq;
            string pasted = "{\"cmd\":\"deckImport\",\"input\":\"" +
                "스파이더맨\\n2x 웹슈터\\n2x 거미줄 날아차기\\n2x 정의의 힘\\n2x 응급처치\\n1x 메이 숙모" + "\"}";
            bridge.SendCommand(pasted);
            if (h.WaitUntil(() => h.DeckImportSeq > impSeq, 30000))
            {
                Console.WriteLine("텍스트 가져오기 → " + (h.Bool(h.LastImport, "ok") ? "OK" : "실패") +
                                  " · " + h.Int(h.LastImport, "total") + "장 — " + h.Str(h.LastImport, "message").Split('\n')[0]);
                if (!h.Bool(h.LastImport, "ok"))
                {
                    Fail("덱 텍스트 가져오기가 실패했습니다: " + h.Str(h.LastImport, "message"));
                    return 1;
                }
            }
            else
            {
                Fail("덱 텍스트 가져오기 응답이 없습니다.");
                return 1;
            }
            // 주소 가져오기는 인터넷이 있어야 한다 — 실패해도 검사 실패로 보지 않고 결과만 적는다.
            impSeq = h.DeckImportSeq;
            bridge.SendCommand("{\"cmd\":\"deckImport\",\"input\":\"https://marvelcdb.com/decklist/view/100\"}");
            if (h.WaitUntil(() => h.DeckImportSeq > impSeq, 30000))
                Console.WriteLine("주소 가져오기(marvelcdb) → " + (h.Bool(h.LastImport, "ok") ? "OK" : "실패(네트워크/덱 ID)") +
                                  " · " + h.Str(h.LastImport, "message").Split('\n')[0]);

            // ── 3) 내 덱으로 게임 시작(저장한 덱 = PC판 2단계 덱 선택)
            Console.WriteLine();
            Console.WriteLine("=== 3) 내 덱으로 게임 시작 ===");
            h.MulliganSeen.Reset();
            bridge.SendCommand("{\"cmd\":\"start\",\"scenario\":\"" + scenario + "\",\"hero\":\"" + hero +
                               "\",\"players\":1,\"decks\":[\"" + deckPath.Replace("\\", "\\\\") + "\"]}");
            if (!h.MulliganSeen.Wait(30000))
            {
                Fail("저장한 덱으로 게임이 시작되지 않았습니다.\n" + h.LastError);
                return 1;
            }
            Console.WriteLine("시작 OK — 빌런 " + h.Str(h.LastSnap, "villain.name") +
                              " · 손패 " + h.Count(h.LastSnap["hand"] as JsonArray) +
                              " · 덱 " + h.Int(h.LastSnap, "deckCount") + "장(내 덱 40장 기준)");
            int deckCount = h.Int(h.LastSnap, "deckCount");
            if (deckCount > 40)
            {
                Fail("저장한 덱이 쓰이지 않은 것 같습니다(덱 " + deckCount + "장).");
                return 1;
            }

            // ── 4) 메인 메뉴로 나가기(진행 중인 판 버리기) + 진행도 저장
            Console.WriteLine();
            Console.WriteLine("=== 4) 메인 메뉴로 나가기 · 진행도 저장 ===");
            int quitSeq = h.QuitSeq;
            int menuSeq2 = h.MenuSeq;
            bridge.SendCommand("{\"cmd\":\"quit\"}");
            if (!h.WaitUntil(() => h.QuitSeq > quitSeq, 15000))
            {
                Fail("quit 응답이 없습니다.");
                return 1;
            }
            h.WaitUntil(() => h.MenuSeq > menuSeq2, 15000);
            string progressPath = MobileStore.ProgressPath;
            Console.WriteLine("quit OK · 진행도 파일 " + (File.Exists(progressPath) ? "있음" : "없음") + " (" + progressPath + ")");
            if (!File.Exists(progressPath))
            {
                Fail("진행도(progress.json)가 저장되지 않았습니다.");
                return 1;
            }
            // 저장한 진행도를 다시 읽어 같은 값인지(이어하기 경로) 확인
            Progress reloaded = ProgressStore.Load(progressPath);
            Console.WriteLine("다시 읽기 OK — 해금 영웅 " + reloaded.Data.UnlockedHeroes.Count +
                              "명 · 해금 시나리오 " + reloaded.Data.UnlockedScenarios.Count + "개");

            // ── 5) 시작 검사 — 잠긴 시나리오는 거절되어야 한다
            Console.WriteLine();
            Console.WriteLine("=== 5) 시작 검사(잠긴 시나리오 거절) ===");
            int failSeq = h.StartFailSeq;
            bridge.SendCommand("{\"cmd\":\"start\",\"scenario\":\"ronan\",\"hero\":\"" + hero + "\"}");
            bool rejected = h.WaitUntil(() => h.StartFailSeq > failSeq, 15000);
            Console.WriteLine("로난(잠김) 시작 → " + (rejected ? "거절: " + h.LastStartFail : "!! 통과됨(잘못)"));

            // ── 6) 듀오 시작 — 같은 영웅은 거절, 다른 영웅은 2인으로 시작
            Console.WriteLine();
            Console.WriteLine("=== 6) 듀오(2인) 시작 ===");
            int failSeq2 = h.StartFailSeq;
            bridge.SendCommand("{\"cmd\":\"start\",\"players\":2,\"scenario\":\"" + scenario + "\",\"hero\":\"" + hero +
                               "\",\"hero2\":\"" + hero + "\"}");
            bool sameRejected = h.WaitUntil(() => h.StartFailSeq > failSeq2, 15000);
            Console.WriteLine("같은 영웅 듀오 → " + (sameRejected ? "거절: " + h.LastStartFail : "!! 통과됨(잘못)"));

            string hero2 = hero == "captain-marvel" ? "spider-man" : "captain-marvel";
            h.MulliganSeen.Reset();
            bridge.SendCommand("{\"cmd\":\"start\",\"players\":2,\"scenario\":\"" + scenario + "\",\"hero\":\"" + hero +
                               "\",\"hero2\":\"" + hero2 + "\"}");
            if (!h.MulliganSeen.Wait(30000))
            {
                Fail("듀오 게임이 시작되지 않았습니다.\n" + h.LastError);
                return 1;
            }
            Console.WriteLine("듀오 시작 OK — 플레이어 " + h.Int(h.LastSnap, "playerCount") +
                              " · 빌런 HP " + h.Int(h.LastSnap, "villain.hp") + "/" + h.Int(h.LastSnap, "villain.maxHp") +
                              " (2인은 빌런 체력이 늘어난다)");
            if (h.Int(h.LastSnap, "playerCount") < 2)
            {
                Fail("듀오로 시작되지 않았습니다.");
                return 1;
            }

            // ── 7) 실제 게임 진행(솔로) — 멀리건 → 카드 → 공격 → 턴 종료
            Console.WriteLine();
            Console.WriteLine("=== 7) 실제 게임 진행(솔로) ===");
            h.MulliganSeen.Reset();
            bridge.SendCommand("{\"cmd\":\"start\",\"scenario\":\"" + scenario + "\",\"hero\":\"" + hero + "\"}");
            if (!h.MulliganSeen.Wait(30000))
            {
                Fail("새 게임이 시작되지 않았습니다.\n" + h.LastError);
                return 1;
            }
            Console.WriteLine("게임 시작 OK — 빌런: " + h.Str(h.LastSnap, "villain.name") +
                              " / 메인 음모 위협 " + h.Int(h.LastSnap, "mainThreat") + "/" + h.Int(h.LastSnap, "mainMax") +
                              " / 손패 " + h.Count(h.LastSnap["hand"] as JsonArray));

            bridge.SendCommand("{\"cmd\":\"mulligan\",\"uids\":[]}");
            h.WaitMulliganClosed(20000);
            Console.WriteLine("멀리건 OK — 손패 " + h.Count(h.LastSnap["hand"] as JsonArray) + "장, 덱 " +
                              h.Int(h.LastSnap, "deckCount") + "장");

            int playedCards = 0;
            for (int t = 0; t < turns; t++)
            {
                h.WaitIdle(15000);
                if (h.GameOverSeen) break;
                int roundBefore = h.Int(h.LastSnap, "round");
                Console.WriteLine("--- 라운드 " + roundBefore + " / " + h.Str(h.LastSnap, "stage") + " ---");

                if (!h.Bool(h.LastSnap, "heroForm"))
                {
                    h.SendAndWait("{\"cmd\":\"flip\"}", 20000);
                }
                JsonObject card = h.FirstPlayable();
                if (card != null)
                {
                    string uid = h.Str(card, "uid");
                    h.SendAndWait("{\"cmd\":\"play\",\"uid\":\"" + uid + "\"}", 30000);
                    playedCards++;
                    Console.WriteLine("  카드 사용: " + h.Str(card, "name") + " → " + (h.HasError ? "오류" : "OK"));
                }
                else
                {
                    Console.WriteLine("  (지금 낼 수 있는 카드 없음)");
                }

                h.SendAndWait("{\"cmd\":\"attack\"}", 30000);
                Console.WriteLine("  기본 공격 → 빌런 HP " + h.Int(h.LastSnap, "villain.hp") + " / 메인 위협 " +
                                  h.Int(h.LastSnap, "mainThreat") + (h.HasError ? " (오류)" : ""));

                h.SendAndWait("{\"cmd\":\"endTurn\"}", 90000);
                int roundAfter = h.Int(h.LastSnap, "round");
                Console.WriteLine("  턴 종료 → 라운드 " + roundAfter + " / " + h.Str(h.LastSnap, "stage") +
                                  " / 영웅 HP " + h.Int(h.LastSnap, "hero.hp") + "/" + h.Int(h.LastSnap, "hero.maxHp") +
                                  " / 손패 " + h.Count(h.LastSnap["hand"] as JsonArray) + (h.HasError ? " (오류)" : ""));
                if (roundAfter == roundBefore && !h.GameOverSeen)
                    Console.WriteLine("  !! 라운드가 늘지 않았습니다(빌런 단계가 끝나지 않음)");
            }

            Console.WriteLine();
            Console.WriteLine("=== 결과 ===");
            Console.WriteLine("스냅샷 " + h.Snapshots + "회 / 선택창 " + h.Prompts + "회 / 결제창 " + h.Pays +
                              "회 / 큰카드 " + h.BigCards + "회 / 알림 " + h.Notices + "회 / 카드 사용 " + playedCards + "장");
            Console.WriteLine("마지막 상태: 라운드 " + h.Int(h.LastSnap, "round") +
                              ", " + h.Str(h.LastSnap, "stage") +
                              ", 빌런 HP " + h.Int(h.LastSnap, "villain.hp") + "/" + h.Int(h.LastSnap, "villain.maxHp") +
                              ", 메인 위협 " + h.Int(h.LastSnap, "mainThreat") + "/" + h.Int(h.LastSnap, "mainMax") +
                              ", 영웅 HP " + h.Int(h.LastSnap, "hero.hp") + "/" + h.Int(h.LastSnap, "hero.maxHp") +
                              ", 손패 " + h.Count(h.LastSnap["hand"] as JsonArray));

            if (h.Errors.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("!! 오류 " + h.Errors.Count + "건");
                foreach (string e in h.Errors) Console.WriteLine("  - " + e);
                return 2;
            }
            if (!rejected || !sameRejected)
            {
                Fail("시작 검사(잠긴 시나리오 · 같은 영웅 듀오)가 동작하지 않았습니다.");
                return 2;
            }
            if (h.Prompts == 0)
            {
                Fail("선택창이 한 번도 뜨지 않았습니다(엔진이 진행되지 않은 것으로 보입니다).");
                return 2;
            }
            if (!string.IsNullOrEmpty(dump))
            {
                try
                {
                    // 화면 확인용 — 기본은 마지막 스냅샷. --dump-best / --dump-round N 으로 골라 담는다.
                    JsonObject pick = h.LastSnap;
                    if (dumpBest)
                    {
                        int bestScore = int.MinValue;
                        foreach (JsonObject s2 in h.History)
                        {
                            if (h.Bool(s2, "mulligan") || h.Bool(s2, "gameOver")) continue;
                            int score = Math.Min(2, h.Count(s2, "minions")) * 4 + Math.Min(2, h.Count(s2, "allies")) * 4
                                      + Math.Min(2, h.Count(s2, "sideSchemes")) * 3 + Math.Min(2, h.Count(s2, "upgrades")) * 2
                                      + Math.Min(1, h.Count(s2, "supports")) * 2 + Math.Min(6, h.Count(s2, "hand")) * 1;
                            if (h.Int(s2, "hero.hp") > 3) score += 14; else score -= 30;
                            if (h.Int(s2, "villain.hp") > 0) score += 2;
                            if (score > bestScore) { bestScore = score; pick = s2; }
                        }
                        Console.WriteLine("덤프 선택: 라운드 " + h.Int(pick, "round") + " · 영웅 HP " + h.Int(pick, "hero.hp") +
                                          " · 하수인 " + h.Count(pick, "minions") + " · 동료 " + h.Count(pick, "allies") +
                                          " · 부가음모 " + h.Count(pick, "sideSchemes"));
                    }
                    else if (dumpRound > 0)
                    {
                        JsonObject best = null;
                        foreach (JsonObject s2 in h.History)
                            if (h.Int(s2, "round") == dumpRound && !h.Bool(s2, "mulligan") && !h.Bool(s2, "gameOver")) best = s2;
                        if (best != null) pick = best;
                    }
                    File.WriteAllText(dump, pick != null ? pick.ToJsonString() : "{}");
                    Console.WriteLine("스냅샷 저장: " + dump);
                }
                catch (Exception ex) { Console.WriteLine("스냅샷 저장 실패: " + ex.Message); }
            }
            if (!string.IsNullOrEmpty(historyJson))
            {
                var arr = new JsonArray();
                foreach (JsonObject s2 in h.History)
                    arr.Add(new JsonObject
                    {
                        ["round"] = h.Int(s2, "round"),
                        ["hp"] = h.Int(s2, "hero.hp"),
                        ["vhp"] = h.Int(s2, "villain.hp"),
                        ["min"] = h.Count(s2, "minions"),
                        ["ally"] = h.Count(s2, "allies"),
                        ["side"] = h.Count(s2, "sideSchemes"),
                        ["up"] = h.Count(s2, "upgrades"),
                        ["sup"] = h.Count(s2, "supports"),
                        ["hand"] = h.Count(s2, "hand"),
                        ["stage"] = h.Str(s2, "stage")
                    });
                File.WriteAllText(historyJson, arr.ToJsonString());
            }
            Console.WriteLine("브릿지 스모크 통과 ✔");
            return 0;
        }

        /// <summary>
        /// 양방향 브릿지 파이프 모드.
        ///  · 브릿지가 보내는 모든 메시지(ready/menu/deck/snapshot/prompt/pay/notice/gameover 등)를
        ///    stdout 에 한 줄 JSON 으로 그대로 출력한다(진단 출력은 stderr 로만).
        ///  · stdin 으로 한 줄씩 JSON 명령({"cmd":...})을 읽어 bridge.SendCommand 로 그대로 전달한다.
        ///  · MC_DATA_DIR 가 이미 있으면 그 폴더를 쓰고, 없으면 실행마다 임시 폴더를 만들어 쓴다.
        ///  · --unlock-all 이면 첫 명령을 처리한 뒤 전체 해금을 적용한다
        ///    (메뉴 메시지가 hello 보다 먼저 나가지 않게 하기 위해서다).
        ///  · stdin 이 닫히면(EOF) 정상 종료한다.
        /// </summary>
        private static int RunPipe(bool unlockAll)
        {
            string dataDir = Environment.GetEnvironmentVariable("MC_DATA_DIR");
            bool tempDir = string.IsNullOrEmpty(dataDir);
            if (tempDir)
            {
                dataDir = Path.Combine(Path.GetTempPath(), "mc_mobile_pipe_" + Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("MC_DATA_DIR", dataDir);
            }
            try { Directory.CreateDirectory(dataDir); } catch { }

            PipePresenter presenter = new PipePresenter();
            EngineBridge bridge = new EngineBridge(presenter);
            bool pendingUnlock = unlockAll;
            Console.Error.WriteLine("[pipe] ready dataDir=" + dataDir + (unlockAll ? " unlockAll" : ""));
            try
            {
                string line;
                while ((line = Console.In.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0) continue;
                    Console.Error.WriteLine("[pipe] cmd " + (line.Length > 120 ? line.Substring(0, 120) : line));
                    try { bridge.SendCommand(line); }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("[pipe] 명령 처리 오류: " + ex);
                        presenter.Post("{\"t\":\"error\",\"message\":" +
                                       System.Text.Json.JsonSerializer.Serialize("명령 처리 오류: " + ex.Message) + "}");
                    }
                    if (pendingUnlock)
                    {
                        // 첫 명령(보통 hello)을 먼저 처리한 뒤 해금한다 — ready 보다 menu 가 먼저 나가지 않게.
                        pendingUnlock = false;
                        try { bridge.SendCommand("{\"cmd\":\"unlockAll\"}"); }
                        catch (Exception ex) { Console.Error.WriteLine("[pipe] unlockAll 실패: " + ex.Message); }
                    }
                }
            }
            finally
            {
                if (tempDir)
                {
                    try { Directory.Delete(dataDir, true); } catch { }
                }
            }
            return 0;
        }

        /// <summary>브릿지 메시지를 stdout 한 줄 JSON 으로 내보내는 프레젠터(여러 스레드에서 호출됨).</summary>
        private sealed class PipePresenter : IWebPresenter
        {
            private readonly object _gate = new object();
            private readonly StreamWriter _out;

            public PipePresenter()
            {
                _out = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false));
                _out.AutoFlush = true;
            }

            public void Post(string json)
            {
                if (string.IsNullOrEmpty(json)) return;
                // 한 줄 JSON 보장 — 메시지 안의 실제 줄바꿈은 JSON 문자열 이스케이프라 그대로 둬도 되지만,
                // 혹시 원문 줄바꿈이 섞여 있으면 파이프가 깨지므로 공백으로 바꾼다.
                string one = json.Replace("\r", " ").Replace("\n", " ");
                lock (_gate)
                {
                    try { _out.WriteLine(one); }
                    catch (Exception ex) { Console.Error.WriteLine("[pipe] stdout 쓰기 실패: " + ex.Message); }
                }
            }
        }

        /// <summary>덱 빌더의 'Pool 탭 카드 수 — 해금 상태에 따라 달라져야 한다(PC판과 같은 규칙).</summary>
        private static int PoolCount(EngineBridge bridge, Harness h, string hero)
        {
            int seq = h.DeckSeq;
            bridge.SendCommand("{\"cmd\":\"deckNew\",\"hero\":\"" + hero + "\",\"aspect\":\"pool\"}");
            h.WaitUntil(() => h.DeckSeq > seq, 20000);
            seq = h.DeckSeq;
            bridge.SendCommand("{\"cmd\":\"deck\",\"aspect\":\"pool\"}");
            h.WaitUntil(() => h.DeckSeq > seq, 20000);
            return h.Count(h.LastDeck != null ? h.LastDeck["pool"] as JsonArray : null);
        }

        private static void Fail(string msg)
        {
            Console.WriteLine("!! 실패: " + msg);
            Environment.ExitCode = 1;
        }
    }

    /// <summary>화면 대신 메시지를 받아 기록하고 자동으로 답하는 하네스.</summary>
    internal sealed class Harness : IWebPresenter
    {
        public EngineBridge Bridge;
        public readonly ManualResetEventSlim Ready = new ManualResetEventSlim(false);
        public readonly ManualResetEventSlim MulliganSeen = new ManualResetEventSlim(false);
        public JsonObject LastSnap;
        public readonly List<JsonObject> History = new List<JsonObject>();
        public JsonObject LastPrompt;
        public JsonObject LastMenu;
        public JsonObject LastDeck;
        public JsonObject LastDecks;
        public string LastDeckPath = "";
        public string LastStartFail = "";
        public string LastError = "";
        public int Snapshots, Prompts, Pays, BigCards, Notices, Animations;
        public int MenuSeq, DeckSeq, DeckSavedSeq, DeckListSeq, StartFailSeq, QuitSeq, DeckImportSeq;
        public JsonObject LastImport;
        public bool GameOverSeen;
        public readonly List<string> Errors = new List<string>();
        private readonly object _gate = new object();

        public bool HasError { get { lock (_gate) return Errors.Count > 0; } }

        public void Post(string json)
        {
            JsonObject o;
            try { o = JsonNode.Parse(json) as JsonObject; }
            catch { return; }
            if (o == null) return;
            string t = Str(o, "t");
            switch (t)
            {
                case "ready":
                    Ready.Set();
                    break;
                case "catalog":
                    Console.WriteLine("카탈로그: 시나리오 " + Count(o["scenarios"] as JsonArray) + " · 영웅 " +
                                      Count(o["heroes"] as JsonArray) + " · 모듈러 " + Count(o["modules"] as JsonArray));
                    break;
                case "menu":
                    lock (_gate) { MenuSeq++; LastMenu = o; }
                    break;
                case "deck":
                    lock (_gate) { DeckSeq++; LastDeck = o; }
                    break;
                case "decks":
                    lock (_gate) { DeckListSeq++; LastDecks = o; }
                    break;
                case "deckSaved":
                    lock (_gate)
                    {
                        DeckSavedSeq++;
                        LastDeckPath = Str(o, "path");
                        LastDecks = o;
                    }
                    break;
                case "deckImport":
                    lock (_gate) { DeckImportSeq++; LastImport = o; }
                    break;
                case "deckBlock":
                    Console.WriteLine("  (담을 수 없음: " + Str(o, "message") + ")");
                    break;
                case "startFail":
                    lock (_gate) { StartFailSeq++; LastStartFail = Str(o, "message"); }
                    break;
                case "quit":
                    lock (_gate) { QuitSeq++; }
                    break;
                case "campaign":
                case "heroChoice":
                    break;
                case "snapshot":
                    lock (_gate)
                    {
                        Snapshots++;
                        LastSnap = o;
                        if (Bool(o, "mulligan")) MulliganSeen.Set();
                        if (!Bool(o, "mulligan") && History.Count < 400) History.Add(JsonNode.Parse(o.ToJsonString()) as JsonObject);
                    }
                    break;
                case "prompt":
                    lock (_gate) { Prompts++; LastPrompt = o; }
                    Answer(o);
                    break;
                case "pay":
                    lock (_gate) { Pays++; LastPrompt = o; }
                    Bridge.SendCommand("{\"cmd\":\"payAuto\",\"id\":" + Int(o, "id") + "}");
                    break;
                case "bigcard":
                    BigCards++;
                    // 부스트는 탭 확인을 기다리며 엔진이 멈춘다 — 하네스는 바로 확인해 준다.
                    if (o["boostId"] != null)
                        Bridge.SendCommand("{\"cmd\":\"boostAck\",\"id\":" + Int(o, "boostId") + "}");
                    break;
                case "reveal":
                case "victoryProgress":
                    BigCards++;
                    break;
                case "notice":
                    Notices++;
                    break;
                case "anim":
                    Animations++;
                    break;
                case "gameover":
                    GameOverSeen = true;
                    Console.WriteLine("  게임 종료: " + (Bool(o, "win") ? "승리" : "패배") + " — " + Str(o, "reason"));
                    break;
                case "error":
                    lock (_gate)
                    {
                        LastError = Str(o, "message");
                        Errors.Add(LastError);
                    }
                    break;
            }
        }

        /// <summary>선택창: 켜져 있는 첫 선택지를 고른다. 없으면 취소(-1).</summary>
        private void Answer(JsonObject prompt)
        {
            int id = Int(prompt, "id");
            JsonArray opts = prompt["options"] as JsonArray;
            int pick = -1;
            if (opts != null)
            {
                for (int i = 0; i < opts.Count; i++)
                {
                    JsonObject c = opts[i] as JsonObject;
                    if (c != null && Bool(c, "enabled")) { pick = i; break; }
                }
            }
            if (Bool(prompt, "allowMulti"))
                Bridge.SendCommand("{\"cmd\":\"answerMulti\",\"id\":" + id + ",\"indexes\":[" + (pick < 0 ? "" : pick.ToString()) + "]}");
            else
                Bridge.SendCommand("{\"cmd\":\"answer\",\"id\":" + id + ",\"index\":" + pick + "}");
        }

        public JsonObject FirstPlayable()
        {
            lock (_gate)
            {
                if (LastSnap == null) return null;
                JsonArray hand = LastSnap["hand"] as JsonArray;
                if (hand == null) return null;
                foreach (JsonNode n in hand)
                {
                    JsonObject c = n as JsonObject;
                    if (c != null && Bool(c, "playable")) return c;
                }
                return null;
            }
        }

        /// <summary>덱에 아직 담기지 않은 카드 하나(품이 이미 한도까지 들어간 카드는 뺀다).</summary>
        public JsonObject FirstAddable(JsonArray pool)
        {
            if (pool == null) return null;
            foreach (JsonNode n in pool)
            {
                JsonObject c = n as JsonObject;
                if (c == null || Bool(c, "readOnly")) continue;
                int inDeck = Int(c, "inDeck");
                int limit = Int(c, "limit");
                if (limit <= 0) limit = 3;
                if (inDeck >= limit) continue;
                return c;
            }
            return null;
        }

        /// <summary>엔진이 쉬는 순간까지 기다린다(큐가 비고, 화면 답을 기다리지 않음).</summary>
        public void WaitIdle(int ms)
        {
            int deadline = Environment.TickCount + ms;
            int quiet = 0;
            while (Environment.TickCount < deadline)
            {
                Thread.Sleep(30);
                bool idle = Bridge.QueueCount == 0 && !Bridge.WaitingForAnswer;
                if (idle)
                {
                    quiet++;
                    if (quiet >= 3) return;
                }
                else quiet = 0;
            }
            Console.WriteLine("  (경고: " + ms + "ms 안에 엔진이 쉬지 않았습니다)");
        }

        /// <summary>조건이 참이 될 때까지 기다린다.</summary>
        public bool WaitUntil(Func<bool> cond, int ms)
        {
            int deadline = Environment.TickCount + ms;
            while (Environment.TickCount < deadline)
            {
                if (cond()) return true;
                Thread.Sleep(20);
            }
            return cond();
        }

        /// <summary>명령을 보내고 그 결과 처리가 끝날 때까지 기다린다.</summary>
        public bool SendAndWait(string cmd, int ms)
        {
            int before;
            lock (_gate) before = Snapshots;
            Bridge.SendCommand(cmd);
            int deadline = Environment.TickCount + ms;
            while (Environment.TickCount < deadline)
            {
                Thread.Sleep(20);
                int now;
                lock (_gate) now = Snapshots;
                if (now > before && Bridge.QueueCount == 0 && !Bridge.WaitingForAnswer) return true;
            }
            Console.WriteLine("  (경고: 명령이 " + ms + "ms 안에 끝나지 않았습니다 — " + cmd + ")");
            return false;
        }

        public void WaitMulliganClosed(int ms)
        {
            int deadline = Environment.TickCount + ms;
            while (Environment.TickCount < deadline)
            {
                Thread.Sleep(25);
                lock (_gate)
                {
                    if (LastSnap != null && !Bool(LastSnap, "mulligan")) return;
                }
            }
        }

        public JsonObject Find(JsonArray list, string key, string value)
        {
            if (list == null) return null;
            foreach (JsonNode n in list)
            {
                JsonObject o = n as JsonObject;
                if (o != null && Str(o, key) == value) return o;
            }
            return null;
        }

        // ── JSON 읽기 도우미
        public string Str(JsonObject o, string path)
        {
            object v = Read(o, path);
            return v == null ? "" : v.ToString();
        }

        public int Int(JsonObject o, string path)
        {
            object v = Read(o, path);
            if (v == null) return 0;
            int i;
            return int.TryParse(v.ToString(), out i) ? i : 0;
        }

        public bool Bool(JsonObject o, string path)
        {
            object v = Read(o, path);
            if (v == null) return false;
            bool b;
            return bool.TryParse(v.ToString(), out b) && b;
        }

        public int Count(JsonArray a) { return a != null ? a.Count : 0; }

        public JsonObject Obj(JsonObject o, string key)
        {
            if (o == null) return null;
            return o[key] as JsonObject;
        }

        public int Count(JsonObject o, string path)
        {
            JsonArray a = Node(o, path) as JsonArray;
            return a != null ? a.Count : 0;
        }

        private static object Read(JsonObject o, string path)
        {
            JsonNode n = Node(o, path);
            if (n == null) return null;
            try { return n.GetValue<object>(); }
            catch { return n.ToString(); }
        }

        private static JsonNode Node(JsonObject o, string path)
        {
            if (o == null) return null;
            string[] parts = path.Split('.');
            JsonNode cur = o;
            foreach (string p in parts)
            {
                JsonObject co = cur as JsonObject;
                if (co == null) return null;
                cur = co[p];
                if (cur == null) return null;
            }
            return cur;
        }
    }
}
