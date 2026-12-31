using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// C# 엔진(<see cref="Game"/>)과 화면(WKWebVew 의 JS) 사이의 다리.
    ///
    /// 구조
    ///  · 게임 하나 = <see cref="Session"/> 하나. 세션마다 자기 작업 스레드에서만 게임을 만진다.
    ///  · 화면(JS)에서 온 명령은 <c>SendCommand</c> 로 들어와 그 세션의 큐에 쌓이고,
    ///    세션 스레드가 하나씩 실행한다(엔진이 스레드에 안전하지 않기 때문).
    ///  · 엔진이 <see cref="IUi.Choose"/>·<see cref="IUi.Pay"/> 로 물으면 세션 스레드는 답이 올 때까지
    ///    기다린다. 답은 화면(메인 스레드)에서 <c>SubmitAnswer</c>·<c>SubmitPayment</c> 로 들어와
    ///    기다리던 스레드를 깨운다. 그래서 UI 가 멈추지 않고 엔진은 '동기 호출' 그대로 쓸 수 있다.
    ///  · 엔진이 그리는 모든 것(Refresh/Animate/Notify/…)은 JSON 메시지가 되어 화면으로 간다.
    ///
    /// 이 클래스는 iOS 타입을 하나도 쓰지 않는다 — 리눅스에서도 엔진 DLL 만 참조해 그대로 컴파일·실행해
    /// 볼 수 있고(tools/mobile_bridge), 그래서 브릿지의 엔진 호출이 실제 시그니처와 맞는지 여기서 검증한다.
    /// </summary>
    public sealed class EngineBridge
    {
        private readonly IWebPresenter _web;
        private readonly object _gate = new object();
        private Session _session;
        private MultiHostState _multi;

        /// <summary>멀티 호스트 전송을 붙인다(null 이면 해제). 게스트 스냅샷 방송·창 주인 분기가 켜진다.</summary>
        public void AttachMultiHost(IMultiTransport transport)
        {
            _multi = transport == null ? null : new MultiHostState { Transport = transport };
            if (_multi != null) Refresh(_session);
        }
        public bool MultiHostActive { get { return _multi != null && _multi.Active; } }
        private int _catalogSent;

        // ── W-1 PC 호스트 주입 지점(2026-12-28) — PC 앱이 이 브리지를 호스트 엔진으로 쓸 때
        //    진행도·덱 저장 위치가 모바일(MobileStore)과 달라서 바깥에서 갈아 끼운다.
        //    모바일은 아무것도 설정하지 않으므로 기존 경로 그대로다.
        /// <summary>진행도 저장 훅. 설정하면 MobileStore 대신 이쪽으로 저장한다(PC: ProgressStore.Save).</summary>
        public Action<Progress> ProgressSaver;
        /// <summary>저장 덱 찾기 훅(경로 기준). 설정하면 MobileStore 목록보다 먼저 본다(PC: DeckStore).</summary>
        public Func<string, SavedDeck> DeckFinder;

        /// <summary>바깥(PC)이 들고 있는 진행도 객체를 그대로 쓴다(호스트 기록이 PC 진행도에 남게).</summary>
        public void SetHostProgress(Progress progress)
        {
            if (progress == null) return;
            lock (_menuLock) { _progress = progress; }
        }

        // ── 메뉴·덱 빌딩(게임 밖 화면) — 진행도와 편집 중인 덱을 여기서 들고 있다.
        private Progress _progress;
        private readonly object _menuLock = new object();
        private DeckDefinition _deck;
        private string _deckSavedPath = "";
        private bool _unlockAll;

        public EngineBridge(IWebPresenter web)
        {
            if (web == null) throw new ArgumentNullException("web");
            _web = web;
            CardImageCache.DownloadAllProgressChanged += PostImageCacheProgress;
        }

        /// <summary>엔진이 읽은 카드 수(데이터가 실제로 번들에 실렸는지 확인용).</summary>
        public int CardCount
        {
            get
            {
                try { return CardDatabase.All.Count; }
                catch { return -1; }
            }
        }

        public bool Running
        {
            get { Session s = _session; return s != null && !s.Dead; }
        }

        /// <summary>지금 엔진이 화면의 답을 기다리고 있는가(선택 창·결제 창·부스트 확인).</summary>
        public bool WaitingForAnswer
        {
            get
            {
                Session s = _session;
                if (s == null) return false;
                return !string.IsNullOrEmpty(s.PendingKind) || s.PendingBoostId >= 0;
            }
        }

        /// <summary>세션 큐에 남은 명령 수(검증 하네스가 '쉬는 중'을 판단할 때 쓴다).</summary>
        public int QueueCount
        {
            get
            {
                Session s = _session;
                if (s == null) return 0;
                try { return s.Queue.Count + Volatile.Read(ref s.Busy); } catch { return 0; }
            }
        }

        // ─────────────────────────────────────────── 화면 → 엔진

        /// <summary>화면(JS)이 보낸 명령 한 건. 어느 스레드에서 불러도 된다.</summary>
        public void SendCommand(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            JsonObject o;
            try { o = JsonNode.Parse(json) as JsonObject; }
            catch { return; }
            if (o == null) return;
            string cmd = Str(o, "cmd");

            // 시작 화면 명령은 세션이 없어도 된다.
            if (cmd == "hello") { Hello(); return; }
            if (cmd == "start") { StartGame(o); return; }
            if (cmd == "restart") { StartGame(LastSetup ?? new JsonObject()); return; }

            // 메뉴·덱 빌딩 — PC판 Ui/Menu.cs · Ui/DeckBuilder.cs 가 하는 일을 JSON 으로 옮긴 것.
            if (cmd == "menu") { PostMenu(Str(o, "hero")); return; }
            if (cmd == "scenarios") { PostScenarios(Str(o, "hero")); return; }
            if (cmd == "campaign") { PostCampaign(Str(o, "hero"), Str(o, "scenario")); return; }
            if (cmd == "deckList") { PostDecks(); return; }
            if (cmd == "deckNew") { DeckNew(Str(o, "hero")); return; }
            if (cmd == "deckOpen") { DeckOpen(Str(o, "path")); return; }
            if (cmd == "deckSetHero") { DeckSetHero(Str(o, "hero")); return; }
            if (cmd == "deckSetAspect") { DeckSetAspect(Str(o, "aspect")); return; }
            if (cmd == "deckName") { DeckRename(Str(o, "name")); return; }
            if (cmd == "deckAdd") { DeckAdd(Str(o, "code"), o); return; }
            if (cmd == "deckRemove") { DeckRemove(Str(o, "code"), o); return; }
            if (cmd == "deckSave") { DeckSave(); return; }
            if (cmd == "deckDelete") { DeckDelete(Str(o, "path")); return; }
            if (cmd == "deckImport") { DeckImportStart(Str(o, "input")); return; }
            if (cmd == "deck") { PostDeck(o); return; }
            if (cmd == "campaignBuy") { CampaignBuy(Str(o, "hero"), Str(o, "code"), Int(o, "player")); return; }
            if (cmd == "campaignRefund") { CampaignRefund(Str(o, "hero"), Str(o, "code"), Int(o, "player")); return; }
            if (cmd == "campaignRole") { CampaignRole(Str(o, "hero"), Int(o, "player"), Str(o, "role")); return; }
            if (cmd == "campaignReset") { CampaignReset(Str(o, "hero"), Str(o, "scenario"), Int(o, "order")); return; }
            if (cmd == "chooseHero") { ChooseHeroReward(Str(o, "pack"), Str(o, "hero")); return; }
            if (cmd == "unlockAll") { UnlockAll(); return; }
            if (cmd == "resetProgress") { ResetProgress(); return; }
            if (cmd == "quit") { QuitToMenu(); return; }
            if (cmd == "multiHostOn") { AttachMultiHost(new JsMultiTransport(_web)); return; }
            if (cmd == "multiHostOff") { AttachMultiHost(null); return; }
            if (cmd == "multiGuestAction") { OnGuestAction(o["payload"] as JsonObject); return; }
            if (cmd == "multiGuestFrame") { OnMultiFrame(Str(o, "type"), o["payload"] as JsonObject, MultiHostState.GuestSeat); return; }
            if (cmd == "multiHostFrame") { OnMultiFrame(Str(o, "type"), o["payload"] as JsonObject, MultiHostState.HostSeat); return; }
            if (cmd == "multiResync") { if (_multi != null) { _multi.LastGuestSnapshot = ""; Refresh(_session); } return; }
            if (cmd == "multiPeer") { if (_multi != null) { _multi.PeerOnline = Bool(o, "online"); _multi.LastGuestSnapshot = ""; Refresh(_session); } return; }
            // v3.17.7 — 카드 이미지 기기 캐시 비우기 / 백그라운드 전체 다운로드(이어받기).
            if (cmd == "clearImageCache") { CardImageCache.ClearCache(); return; }
            if (cmd == "downloadAllImages") { CardImageCache.StartDownloadAll(); return; }
            if (cmd == "cancelDownloadAllImages") { CardImageCache.CancelDownloadAll(); return; }
            if (cmd == "imageCacheStatus") { PostImageCacheProgress(CardImageCache.GetDownloadAllStatus()); return; }

            Session s = _session;
            if (s == null) return;

            if (cmd == "answer") { SubmitAnswer(Int(o, "id"), Int(o, "index")); return; }
            if (cmd == "answerMulti")
            {
                List<int> idx = new List<int>();
                JsonArray a = o["indexes"] as JsonArray;
                if (a != null) foreach (JsonNode n in a) { try { idx.Add((int)n); } catch { } }
                SubmitAnswerMulti(Int(o, "id"), idx);
                return;
            }
            if (cmd == "cancel") { SubmitCancel(Int(o, "id")); return; }
            if (cmd == "boostAck") { SubmitBoostAck(Int(o, "id"), MultiHostState.HostSeat); return; }
            if (cmd == "helpRequest") { SubmitHelpRequest(Int(o, "id"), MultiHostState.HostSeat); return; }
            if (cmd == "pay") { SubmitPayment(Int(o, "id"), IntArray(o, "indexes")); return; }
            if (cmd == "payAuto") { SubmitPaymentAuto(Int(o, "id")); return; }

            // 나머지는 게임 스레드에서 실행한다(엔진은 스레드 안전하지 않다).
            string uid = Str(o, "uid");
            // 동료 조준 대상(적·음모) — PC판처럼 대상을 직접 넘긴다. 전에는
            // 대상을 버리고 뒤이어 뜨는 선택 창에 자동 응답했는데, 보정 제안
            // 창이 먼저 뜨면 자동 응답이 버려져 조준한 음모가 저지되지 않았다
            // (렉킹 크루 빌런별 음모, 2026-12-19).
            string targetUid = Str(o, "targetUid");
            Enqueue(s, () =>
            {
                Game g = s.Game;
                if (g == null) return;
                switch (cmd)
                {
                    case "mulligan":
                        if (o["picks"] is JsonArray picks) MulliganPerPlayer(g, s, picks);
                        else Mulligan(g, s, IntArray(o, "indexes"), StrArray(o, "uids"));
                        break;
                    case "play": { Card c = FindCard(g, uid); if (c != null) g.PlayCard(c); break; }
                    case "playFromDiscard": { Card c = FindCard(g, uid); if (c != null && g.CanPlayFromDiscard(c)) g.PlayFromDiscard(c); break; }
                    case "activate": { Card c = FindCard(g, uid); if (c != null) g.ActivateCard(c); break; }
                    case "allyAttack": { Card c = FindCard(g, uid); if (c != null) g.AllyAttack(c, FindCard(g, targetUid)); break; }
                    case "allyThwart": { Card c = FindCard(g, uid); if (c != null) g.AllyThwart(c, FindCard(g, targetUid)); break; }
                    case "attack": g.HeroBasicAttack(); break;
                    case "attackTarget": { Card c = FindCard(g, uid); if (c != null) g.HeroAttackTarget(c); break; }
                    case "thwart": g.HeroBasicThwart(); break;
                    case "thwartTarget": { Card c = FindCard(g, uid); if (c != null) g.HeroThwartTarget(c); break; }
                    case "recover": g.Recover(); break;
                    case "flip": if (g.IsAngelThreeForm) g.ChooseAngelFormVoluntary(); else g.FlipForm(); break;   // 구간41 — 엔젤 3면 선택
                    case "heroAbility": g.HeroSpecial(); break;
                    case "alterAbility": g.AlterEgoSpecial(); break;
                    case "endTurn": g.EndPlayerPhase(); break;
                    case "pick": PickByUid(s, Int(o, "id"), uid); break;
                    case "log": break;
                    default: break;
                }
            });
        }

        private void Enqueue(Session s, Action a)
        {
            if (s == null || s.Dead) return;
            try { s.Queue.Add(a); } catch (InvalidOperationException) { }
        }

        // ─────────────────────────────────────────── 시작

        private JsonObject LastSetup;

        private sealed class Session
        {
            public Game Game;
            public readonly BlockingCollection<Action> Queue = new BlockingCollection<Action>();
            public Thread Worker;
            public volatile bool Dead;
            public bool MulliganOpen;
            // 멀티 — 좌석별 멀리건 확정 여부(양쪽 다 확정해야 셋업 능력으로 넘어간다).
            public readonly bool[] MulliganDoneSeats = new bool[2];

            public int Seq;
            public int PendingId = -1;
            public string PendingKind = "";       // "choice" / "pay"
            public int PendingOwner = -1;         // 멀티: 창 주인 좌석(-1 = 로컬/공용)
            public ChoicePrompt Prompt;
            public PaymentRequest Pay;
            public int ChoiceResult = -1;
            public readonly List<int> Multi = new List<int>();
            public bool MultiAnswered;   // answerMulti(확정 버튼)로 답했는가 — 빈 선택도 확정이다
            public PaymentResult PayResult;
            public readonly ManualResetEventSlim Answer = new ManualResetEventSlim(false);
            public int PendingBoostId = -1;   // 부스트 화면 확인(탭) 대기 중인 id
            public int PendingBoostOwner = -1; // 멀티 M-13 — 확인 창을 넘길 차례 플레이어
            public bool HelpRequested;        // 멀티 M-7 — 결제 중 [요청하기] 신호
            public readonly ManualResetEventSlim BoostAnswer = new ManualResetEventSlim(false);
            public readonly object AnswerLock = new object();
            public int Busy;   // 지금 실행 중인 명령 수(0 = 쉬는 중)

            public string LastSnapshot = "";
        }

        /// <summary>진행도(progress.json) — 처음 쓸 때 한 번 불러온다.</summary>
        public Progress Progress
        {
            get
            {
                lock (_menuLock)
                {
                    if (_progress == null) _progress = MobileStore.LoadProgress();
                    return _progress;
                }
            }
        }

        public void Hello()
        {
            JsonObject o = new JsonObject();
            o["t"] = "ready";
            o["engine"] = 1;
            o["cardCount"] = CardCount;
            _web.Post(o.ToJsonString());
            TrySendCatalog();
        }

        private void TrySendCatalog()
        {
            if (Interlocked.Exchange(ref _catalogSent, 1) == 1) return;
            try { _web.Post(BoardSnapshot.Catalog().ToJsonString()); }
            catch (Exception ex) { PostError("카드 목록을 읽지 못했습니다: " + ex.Message); }
        }

        /// <summary>새 게임을 시작한다(진행 중인 판은 버린다).</summary>
        public void StartGame(JsonObject req)
        {
            LastSetup = req;
            // PC판의 시작 검사(잠긴 영웅·시나리오·캠페인 규칙·덱 검증)를 그대로 한다.
            string problem = ValidateSetup(req);
            if (!string.IsNullOrEmpty(problem))
            {
                JsonObject f = new JsonObject();
                f["t"] = "startFail";
                f["message"] = problem;
                _web.Post(f.ToJsonString());
                return;
            }
            KillSession();

            GameSetup setup = BuildSetup(req);
            Session s = new Session();
            _session = s;
            Thread t = new Thread(() => RunSession(s, setup));
            t.IsBackground = true;
            t.Name = "MarvelChampions.Engine";
            s.Worker = t;
            t.Start();
        }

        /// <summary>화면이 고른 설정 → 엔진 GameSetup. 저장된 덱(내 덱)이 있으면 그 카드 목록을 쓴다.</summary>
        private GameSetup BuildSetup(JsonObject req)
        {
            GameSetup setup = new GameSetup();
            setup.ScenarioKey = Str(req, "scenario");
            if (string.IsNullOrEmpty(setup.ScenarioKey)) setup.ScenarioKey = "rhino";
            setup.HeroKey = Str(req, "hero");
            if (string.IsNullOrEmpty(setup.HeroKey)) setup.HeroKey = "spider-man";
            string diffReq = Str(req, "difficulty");
            // 시나리오 전용 난이도(익스트림·스커미시/루키·히로익)는 해당 시나리오에서만 쓴다.
            setup.Difficulty = DifficultyRules.Normalize(setup.ScenarioKey,
                diffReq == "expert" ? Difficulty.Expert
                : diffReq == "extreme" ? Difficulty.Extreme
                : diffReq == "low" ? Difficulty.Low
                : diffReq == "heroic" ? Difficulty.Heroic
                : Difficulty.Normal);
            setup.ModuleKey = Str(req, "module");
            // 시빌 워 메인 음모 선택(1단계/2단계 코드) — 잘못된 코드는 엔진이 무시한다.
            setup.MainSchemeStage1 = Str(req, "mainScheme1") ?? "";
            setup.MainSchemeStage2 = Str(req, "mainScheme2") ?? "";

            // 결정 사안 4 — 개수 밖 추가 세트(호프·롱샷). 엔진이 유효한 것만 남긴다.
            List<string> extraModules = StrArray(req, "extraModules");
            if (extraModules != null) setup.ExtraModules = new List<string>(extraModules);

            // 결정 사안 13 — 대체 세트 토글(표준 II·전문가 II, 모듈러 개수 차지 없음).
            setup.StandardII = Bool(req, "standardII");
            setup.ExpertII = Bool(req, "expertII");

            // 다중 모듈러(더 후드 7종 · 모조매니아 장르 모듈러 등). 화면이 여러 개를 보내면 그대로 셋업에 넣는다.
            List<string> modules = StrArray(req, "modules");
            ScenarioInfo scen = null;
            try { scen = CardDatabase.Scenario(setup.ScenarioKey); } catch { }
            if (modules != null && modules.Count > 0)
            {
                if (scen != null && scen.Pack == "hood") setup.HoodModules = new List<string>(modules);
                else setup.MultiModules = new List<string>(modules);
                if (string.IsNullOrEmpty(setup.ModuleKey) || !modules.Contains(setup.ModuleKey)) setup.ModuleKey = modules[0];
            }
            if (string.IsNullOrEmpty(setup.ModuleKey))
            {
                ScenarioInfo si = CardDatabase.Scenario(setup.ScenarioKey);
                if (si != null) setup.ModuleKey = si.Recommend;
            }
            int players = Int(req, "players");
            setup.MultiHostSession = IsMultiStartRequest(req);
            if (players >= 2)
            {
                setup.PlayerCount = 2;
                setup.HeroKey2 = Str(req, "hero2");
                if (string.IsNullOrEmpty(setup.HeroKey2)) setup.HeroKey2 = FirstOtherHero(setup.HeroKey);
            }

            // 내 덱(저장한 덱) — 없으면 추천 기본 덱.
            List<string> deckPaths = StrArray(req, "decks");
            for (int i = 0; i < 2; i++)
            {
                string path = deckPaths != null && deckPaths.Count > i ? deckPaths[i] : "";
                if (string.IsNullOrEmpty(path)) continue;
                SavedDeck sd = FindDeck(path);
                if (sd == null || sd.Deck == null) continue;
                // 고른 영웅을 덱의 영웅으로 덮어쓰지 않는다 — 영웅이 다르면 그 덱은 쓰지 않는다
                // (ValidateSetup 이 이미 막지만, 직전 판 영웅이 새 선택을 덮는 경로를 여기서도 끊는다).
                string expectHero = i == 0 ? setup.HeroKey : setup.HeroKey2;
                if (sd.Deck.HeroKey != expectHero) continue;
                if (i == 0)
                {
                    setup.CustomDeck = sd.Deck.Expand();
                    setup.CustomDeckName = sd.Name;
                }
                else
                {
                    setup.CustomDeck2 = sd.Deck.Expand();
                    setup.CustomDeck2Name = sd.Name;
                }
            }
            // 멀티 M-4/M-5a — 게스트 자기 덱 JSON이 오면 호스트 기기의 덱 경로보다 우선한다.
            // 캠페인 추가 카드는 덱에 섞지 않고 캠페인 기록에서 셋업 때 따로 얹는다.
            string guestDeckJson = GuestDeckJson(req);
            if (setup.PlayerCount >= 2 && !string.IsNullOrWhiteSpace(guestDeckJson))
            {
                DeckCheck chk = DeckStore.ParseGuestDeckJson(guestDeckJson, out DeckDefinition guestDeck, setup.HeroKey2);
                if (chk.Valid && guestDeck != null)
                {
                    setup.CustomDeck2 = guestDeck.Expand();
                    setup.CustomDeck2Name = guestDeck.Name;
                }
            }
            return setup;
        }

        private string FirstOtherHero(string except)
        {
            Progress p = Progress;
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                if (h.Key != except && p.IsHeroUnlocked(h.Key)) return h.Key;
            return except;
        }

        /// <summary>저장된 덱 찾기(경로 기준).</summary>
        private SavedDeck FindDeck(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (DeckFinder != null)
            {
                try { SavedDeck hit = DeckFinder(path); if (hit != null) return hit; } catch { }
            }
            foreach (SavedDeck sd in MobileStore.Decks())
                if (sd != null && string.Equals(sd.Path, path, StringComparison.Ordinal)) return sd;
            return null;
        }

        /// <summary>
        /// PC판이 [게임 시작]·[다음 →] 에서 확인하는 것을 그대로 확인한다:
        /// 잠긴 영웅·시나리오·모듈러, 둘이 같은 영웅인 듀오, 캠페인 규칙(클리어한 캠페인·1인/듀오 충돌),
        /// 그리고 고른 내 덱이 지금 플레이 가능한 덱인가.
        /// </summary>
        private string ValidateSetup(JsonObject req)
        {
            Progress p = Progress;
            ResetCompletedCampaignsNow();   // 2026-12-26 — 완료 캠페인은 자동 초기화 후 검사한다
            ScenarioInfo sc = null;
            try { sc = CardDatabase.Scenario(Str(req, "scenario")); } catch { }
            if (sc == null) return "시나리오를 고를 수 없습니다.";

            string hero = Str(req, "hero");
            HeroDeckInfo hd = MenuState.SafeHero(hero);
            if (hd == null || hd.Key != hero) return "영웅을 골라 주세요.";
            if (!p.IsHeroUnlocked(hero)) return "아직 열리지 않은 영웅입니다.";

            int players = Int(req, "players");
            bool duo = players >= 2;
            bool multi = IsMultiStartRequest(req);
            string hero2 = Str(req, "hero2");
            if (duo)
            {
                HeroDeckInfo hd2 = MenuState.SafeHero(hero2);
                if (hd2 == null || hd2.Key != hero2) return "두 번째 플레이어의 영웅을 골라 주세요.";
                if (hero2 == hero && string.IsNullOrEmpty(DeckPathOf(req, 1))) return "두 플레이어는 서로 다른 영웅을 골라 주세요.";
                // 멀티 M-18 — 게스트 해금은 게스트 본인 기준이라 호스트 진행도로 막지 않는다.
                if (!multi && !p.IsHeroUnlocked(hero2)) return "아직 열리지 않은 영웅(2P)입니다.";
            }

            bool open;
            if (sc.IsCampaign)
            {
                open = false;
                try { open = p.IsCampaignScenarioOpen(hero, sc); } catch { }
                if (!open) return "이 시나리오는 아직 열리지 않았습니다.\n" + MenuState.LockReason(p, hero, sc);
                try { if (p.IsCampaignCompleted(hero, sc.CampaignKey)) return "이미 클리어한 캠페인입니다."; } catch { }
                bool conflict = false;
                try { conflict = p.CampaignModeConflict(hero, sc, duo); } catch { }
                // 멀티 M-5a — 캠페인 진행도는 호스트만 저장하므로 게스트 슬롯 충돌은 보지 않는다.
                if (!conflict && duo && !multi && !string.IsNullOrEmpty(hero2))
                {
                    try { conflict = p.CampaignModeConflict(hero2, sc, true); } catch { }
                }
                if (conflict)
                    return duo
                        ? "이 영웅은 1인 캠페인을 진행 중입니다. 듀오 모드로는 이어서 할 수 없습니다."
                        : "이 영웅은 듀오 캠페인을 진행 중입니다. 1인 모드로는 이어서 할 수 없습니다.";
                // v3.17.21 (2026-12-31) — 로컬 듀오 캠페인은 1P 기준으로 저장된 듀오 영웅 쌍
                // (CampaignDuoHeroPair)이 있으면 2P 영웅이 그 짝이어야 한다. 다르면 시작을 막는다
                // (멀티는 로비가 campHeroAuto 로 자동 고정하고, 로컬 듀오에는 그 잠금이 없었다).
                if (duo && !multi && !string.IsNullOrEmpty(hero2))
                {
                    List<string> pair = null;
                    try { pair = p.CampaignDuoHeroPair(sc.CampaignKey, hero); } catch { }
                    if (pair != null && pair.Count == 2 && pair[0] == hero && pair[1] != hero2)
                    {
                        HeroDeckInfo ph = MenuState.SafeHero(pair[1]);
                        return "듀오 캠페인은 1P 기준으로 2P 영웅이 고정되어 있습니다.\n" +
                               "2P는 '" + (ph != null ? ph.Ko : pair[1]) + "'(으)로 이어서 해야 합니다.";
                    }
                }
            }
            else
            {
                open = false;
                try { open = p.IsScenarioUnlocked(sc.Key); } catch { }
                if (!open) return "아직 열리지 않은 시나리오입니다.\n" + SafeRequirement(p, sc.Key);
            }

            // 내 덱 검증
            for (int i = 0; i < (duo ? 2 : 1); i++)
            {
                if (i == 1)
                {
                    string guestDeckJson = GuestDeckJson(req);
                    if (!string.IsNullOrWhiteSpace(guestDeckJson))
                    {
                        // 게스트 본인 해금 기준은 호스트가 알 수 없어 progress 없이 검증한다.
                        DeckCheck guestChk = DeckStore.ParseGuestDeckJson(guestDeckJson, out _, hero2);
                        if (!guestChk.Valid)
                            return "게스트 덱을 사용할 수 없습니다.\n" + guestChk.Summary;
                        continue;
                    }
                }
                string path = DeckPathOf(req, i);
                if (string.IsNullOrEmpty(path)) continue;
                SavedDeck sd = FindDeck(path);
                if (sd == null || sd.Deck == null) return "고른 덱을 읽을 수 없습니다.";
                DeckCheck chk = null;
                try { chk = DeckRules.Check(sd.Deck, p); } catch { }
                if (chk == null || !chk.Valid)
                    return (duo ? (i + 1) + "P " : "") + Josa.QEun(sd.Name) + " 지금 플레이할 수 없는 덱입니다.\n" +
                           (chk != null ? chk.Summary : "");
                string deckHero = sd.Deck.HeroKey;
                string expect = i == 0 ? hero : hero2;
                if (!string.IsNullOrEmpty(deckHero) && deckHero != expect)
                    return "덱의 영웅과 고른 영웅이 다릅니다.";
            }
            return null;
        }

        private static string DeckPathOf(JsonObject req, int index)
        {
            List<string> list = StrArray(req, "decks");
            return list != null && list.Count > index ? list[index] : "";
        }

        private bool IsMultiStartRequest(JsonObject req)
        {
            return (_multi != null && _multi.Active) || Bool(req, "multi") || Bool(req, "multiHost");
        }

        /// <summary>게스트 덱 JSON — 문자열 또는 객체 그대로 받을 수 있다(guestDeckJson/deckJson2).</summary>
        private static string GuestDeckJson(JsonObject req)
        {
            if (req == null) return "";
            JsonNode node = req["guestDeckJson"] ?? req["deckJson2"];
            if (node == null) return "";
            JsonObject obj = node as JsonObject;
            if (obj != null) return obj.ToJsonString();
            try { return node.GetValue<string>() ?? ""; }
            catch { return ""; }
        }

        private static string SafeRequirement(Progress p, string scenarioKey)
        {
            try { return p.UnlockRequirementText(scenarioKey); } catch { return ""; }
        }

        // ─────────────────────────────────────────── 메뉴·덱(게임 밖 화면)

        private void Post(JsonObject o)
        {
            if (o != null) _web.Post(o.ToJsonString());
        }

        private void PostImageCacheProgress(CardImageCache.DownloadAllProgress p)
        {
            Post(new JsonObject
            {
                ["t"] = "imageCacheProgress",
                ["running"] = p.Running,
                ["canceled"] = p.Canceled,
                ["done"] = p.Done,
                ["total"] = p.Total,
                ["failed"] = p.Failed
            });
        }

        private void SaveProgressNow()
        {
            try
            {
                if (ProgressSaver != null && _progress != null) ProgressSaver(_progress);
                else MobileStore.SaveProgress(_progress);
            }
            catch { }
        }

        /// <summary>
        /// 2026-12-26 — 완료된 캠페인 슬롯을 자동 초기화하고 저장한다.
        /// 메뉴를 만들거나 시작 검사를 하기 전에 불러, 완료 상태가
        /// 시나리오 선택을 막지 않게 한다(클리어 기록은 남는다).
        /// </summary>
        private void ResetCompletedCampaignsNow()
        {
            try
            {
                if (Progress.ResetCompletedCampaigns() > 0) SaveProgressNow();
            }
            catch { }
        }

        /// <summary>메인 메뉴·새 게임 화면 상태를 보낸다.</summary>
        public void PostMenu(string heroKey)
        {
            lock (_menuLock)
            {
                ResetCompletedCampaignsNow();
                Progress p = Progress;
                JsonObject o;
                try { o = MenuState.Menu(p, heroKey); }
                catch (Exception ex)
                {
                    PostError("메뉴를 만들지 못했습니다: " + ex.Message);
                    return;
                }
                o["unlockAll"] = _unlockAll;
                // 영웅 해금 창이 뜬 상태로 비정상 종료되면 다음 실행 때 첫 번째
                // 후보가 자동 해금되도록, 창을 보여 주기 전에 예약하고 저장한다.
                try
                {
                    JsonArray pending = (o["progress"] as JsonObject)?["pendingChoices"] as JsonArray;
                    if (pending != null && pending.Count > 0 && p.ArmPendingAutoPick()) SaveProgressNow();
                }
                catch { }
                Post(o);
            }
        }

        /// <summary>영웅을 바꿨을 때 — 그 영웅 기준 시나리오 잠금 상태만 다시 보낸다.</summary>
        private void PostScenarios(string heroKey)
        {
            lock (_menuLock)
            {
                ResetCompletedCampaignsNow();
                JsonObject o = new JsonObject();
                o["t"] = "scenarios";
                try
                {
                    string hero = string.IsNullOrEmpty(heroKey) ? MenuState.FirstUnlockedHero(Progress) : heroKey;
                    HeroDeckInfo hd = MenuState.SafeHero(hero);
                    o["hero"] = hd != null ? hd.Key : hero;
                    o["scenarios"] = MenuState.ScenariosFor(Progress, hero);
                }
                catch (Exception ex) { PostError("시나리오 목록을 만들지 못했습니다: " + ex.Message); return; }
                Post(o);
            }
        }

        private void PostCampaign(string heroKey, string scenarioKey)
        {
            lock (_menuLock)
            {
                try
                {
                    string hero2 = "";
                    try
                    {
                        if (LastSetup != null && Int(LastSetup, "players") >= 2) hero2 = Str(LastSetup, "hero2");
                    }
                    catch { }
                    Post(MenuState.Campaign(heroKey, scenarioKey, Progress, hero2));
                }
                catch (Exception ex) { PostError("캠페인 정보를 읽지 못했습니다: " + ex.Message); }
            }
        }

        private void PostDecks()
        {
            lock (_menuLock)
            {
                JsonObject o = new JsonObject();
                o["t"] = "decks";
                try { o["items"] = MenuState.Decks(Progress); } catch { o["items"] = new JsonArray(); }
                Post(o);
            }
        }

        private void DeckNew(string heroKey)
        {
            lock (_menuLock)
            {
                _deck = new DeckDefinition { Name = "새 덱", HeroKey = heroKey ?? "" };
                _deckSavedPath = "";
                if (!string.IsNullOrEmpty(heroKey))
                {
                    HeroDeckInfo hd = MenuState.SafeHero(heroKey);
                    if (hd != null && hd.Key == heroKey)
                    {
                        Faction f = DeckDefinition.AspectFromKey(AspectKeyFromKo(hd.Faction));
                        _deck.AspectKey = "";
                        PostDeckInternal(new MenuState.DeckFilter { Aspect = AspectKeyOf(f == Faction.Basic ? Faction.Justice : f) });
                        return;
                    }
                }
                PostDeckInternal(new MenuState.DeckFilter());
            }
        }

        private static string AspectKeyFromKo(string ko)
        {
            switch ((ko ?? "").Trim())
            {
                case "정의": return "justice";
                case "지휘": return "leadership";
                case "공격": return "aggression";
                case "보호": return "protection";
                case "Pool": case "pool": return "pool";
                default: return "";
            }
        }

        private static string AspectKeyOf(Faction f) { return DeckDefinition.AspectKeyOf(f); }

        private void DeckOpen(string path)
        {
            lock (_menuLock)
            {
                SavedDeck sd = FindDeck(path);
                if (sd == null || sd.Deck == null) { PostError("덱을 읽을 수 없습니다."); return; }
                _deck = sd.Deck;
                _deckSavedPath = sd.Path;
                Faction fac = Faction.Basic;
                try { fac = sd.Deck.Aspect; } catch { }
                PostDeckInternal(new MenuState.DeckFilter
                {
                    Aspect = AspectKeyOf(fac == Faction.Basic ? Faction.Justice : fac)
                });
            }
        }

        private void DeckSetHero(string heroKey)
        {
            lock (_menuLock)
            {
                EnsureDeck();
                HeroDeckInfo hd = MenuState.SafeHero(heroKey);
                if (hd == null || hd.Key != heroKey) { PostDeckInternal(null); return; }
                _deck.HeroKey = heroKey;
                if (_deck.Cards.Count == 0)
                {
                    _deck.AspectKey = "";
                    Faction f = DeckDefinition.AspectFromKey(AspectKeyFromKo(hd.Faction));
                    PostDeckInternal(new MenuState.DeckFilter { Aspect = AspectKeyOf(f == Faction.Basic ? Faction.Justice : f) });
                    return;
                }
                PostDeckInternal(null);
            }
        }

        private void DeckSetAspect(string aspectKey)
        {
            lock (_menuLock)
            {
                EnsureDeck();
                Faction target = DeckDefinition.AspectFromKey(aspectKey);
                if (target == Faction.Basic) { PostDeckInternal(new MenuState.DeckFilter { Aspect = "basic" }); return; }
                var filter = new MenuState.DeckFilter { Aspect = AspectKeyOf(target) };
                // PC판 — 성향을 바꾸면 기존 성향 카드는 덱에서 빠진다(공용·고유·예외 카드는 남는다).
                DeckRules.SwitchAspect(_deck, target);
                PostDeckInternal(filter);
            }
        }

        private void DeckRename(string name)
        {
            lock (_menuLock)
            {
                EnsureDeck();
                _deck.Name = string.IsNullOrWhiteSpace(name) ? "새 덱" : name.Trim();
                PostDeckInternal(null);
            }
        }

        private void DeckAdd(string code, JsonObject req)
        {
            lock (_menuLock)
            {
                EnsureDeck();
                if (string.IsNullOrEmpty(_deck.HeroKey)) { PostDeckInternal(FilterOf(req)); return; }
                code = CardDatabase.Canonical(code);
                CardDef d = null;
                try { d = CardDatabase.Get(code); } catch { }
                if (d == null) { PostDeckInternal(FilterOf(req)); return; }
                string block = null;
                try { block = DeckRules.AddBlockReason(_deck, code); } catch { }
                if (!string.IsNullOrEmpty(block))
                {
                    JsonObject o = new JsonObject();
                    o["t"] = "deckBlock";
                    o["message"] = block;
                    o["code"] = code;
                    o["faction"] = d.FactionName;
                    o["factionKey"] = AspectKeyOf(d.Faction);
                    o["canSwitch"] = block.Contains("성향을 바꿔야");
                    Post(o);
                    // 덱 상태를 뒤이어 보내면 화면 재렌더가 방금 띄운 확인창을 지운다
                    // (성향 변경 확인창이 뜨자마자 사라져 바꿀 수 없던 원인, 2026-12-26).
                    // 차단 시 덱은 변하지 않았으므로 다시 보낼 필요가 없다.
                    return;
                }
                int limit = 99;
                try { limit = DeckRules.LimitOf(d); } catch { }
                int have = _deck.CountOf(code);
                if (have >= limit) { PostDeckInternal(FilterOf(req)); return; }
                _deck.Set(code, have + 1);
                PostDeckInternal(FilterOf(req));
            }
        }

        private void DeckRemove(string code, JsonObject req)
        {
            lock (_menuLock)
            {
                EnsureDeck();
                code = CardDatabase.Canonical(code);
                int have = _deck.CountOf(code);
                if (have <= 0) { PostDeckInternal(FilterOf(req)); return; }
                _deck.Set(code, have - 1);
                PostDeckInternal(FilterOf(req));
            }
        }

        private void DeckSave()
        {
            lock (_menuLock)
            {
                EnsureDeck();
                HeroDeckInfo hd = MenuState.SafeHero(_deck.HeroKey);
                if (hd == null || hd.Key != _deck.HeroKey)
                {
                    PostError("덱을 저장하려면 먼저 영웅을 골라 주세요.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(_deck.Name)) _deck.Name = "새 덱";
                try
                {
                    _deckSavedPath = DeckStore.Save(_deck, MobileStore.DeckDir, _deckSavedPath);
                }
                catch (Exception ex)
                {
                    PostError("덱을 저장하지 못했습니다: " + ex.Message);
                    return;
                }
                JsonObject o = new JsonObject();
                o["t"] = "deckSaved";
                o["path"] = _deckSavedPath;
                o["items"] = MenuState.Decks(Progress);
                Post(o);
                PostDeckInternal(null);
            }
        }

        private void DeckDelete(string path)
        {
            lock (_menuLock)
            {
                try { if (!string.IsNullOrEmpty(path) && FileExists(path)) DeckStore.Delete(path); }
                catch { }
                if (string.Equals(path, _deckSavedPath, StringComparison.Ordinal)) _deckSavedPath = "";
                PostDecks();
            }
        }

        private static bool FileExists(string path)
        {
            try { return System.IO.File.Exists(path); } catch { return false; }
        }

        /// <summary>
        /// MarvelCDB 덱 가져오기 — 주소/ID 면 API 에서 내려받고(백그라운드), 덱 텍스트면 바로 파싱한다.
        /// 결과는 deck(편집 화면) + deckImport(안내문) 두 메시지로 돌려준다.
        /// </summary>
        private void DeckImportStart(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                PostImport(false, "덱 주소나 덱 텍스트를 넣어 주세요.", 0);
                return;
            }
            string text = input.Trim();
            bool url = DeckImport.LooksLikeUrl(text);
            Thread t = new Thread(() =>
            {
                DeckImportResult result;
                try
                {
                    Progress p = Progress;
                    result = url ? DeckImport.FromUrl(text, p) : DeckImport.FromText(text, p);
                }
                catch (Exception ex)
                {
                    PostImport(false, "가져오지 못했습니다: " + ex.Message, 0);
                    return;
                }
                if (result == null || !result.Ok || result.Deck == null)
                {
                    PostImport(false, result != null ? result.Message : "덱을 읽지 못했습니다.", 0);
                    return;
                }
                lock (_menuLock)
                {
                    _deck = result.Deck;
                    _deckSavedPath = "";
                    PostImport(true, result.Message, result.Deck.Total);
                    PostDeckInternal(null);
                }
            });
            t.IsBackground = true;
            t.Name = "MarvelCDB.Import";
            t.Start();
        }

        private void PostImport(bool ok, string message, int total)
        {
            JsonObject o = new JsonObject();
            o["t"] = "deckImport";
            o["ok"] = ok;
            o["message"] = message ?? "";
            o["total"] = total;
            Post(o);
        }

        /// <summary>가면의 캠페인 마켓 — 유닛을 써서 마켓 카드를 산다(PC판 GMW 마켓 창과 같은 엔진 호출).</summary>
        private void CampaignBuy(string heroKey, string code, int player)
        {
            lock (_menuLock)
            {
                Progress p = Progress;
                string hk = string.IsNullOrEmpty(heroKey) ? MenuState.FirstUnlockedHero(p) : heroKey;
                string playerKey = null;
                if (player >= 1)
                {
                    string h2 = LastSetup != null ? Str(LastSetup, "hero2") : "";
                    playerKey = string.IsNullOrEmpty(h2) ? null : (h2 == hk ? h2 + "#2" : h2);
                }
                bool ok = false;
                try { ok = p.GmwBuyMarket(hk, code, playerKey); } catch (Exception ex) { PostError("마켓에서 사지 못했습니다: " + ex.Message); }
                if (ok) SaveProgressNow();
                PostCampaign(hk, Str(LastSetup ?? new JsonObject(), "scenario"));
            }
        }

        /// <summary>마켓 롤백 — 이번 단계 구매분만 취소·환불.</summary>
        private void CampaignRefund(string heroKey, string code, int player)
        {
            lock (_menuLock)
            {
                Progress p = Progress;
                string hk = string.IsNullOrEmpty(heroKey) ? MenuState.FirstUnlockedHero(p) : heroKey;
                string playerKey = null;
                if (player >= 1)
                {
                    string h2 = LastSetup != null ? Str(LastSetup, "hero2") : "";
                    playerKey = string.IsNullOrEmpty(h2) ? null : (h2 == hk ? h2 + "#2" : h2);
                }
                bool ok = false;
                try { ok = p.GmwRefundMarket(hk, code, playerKey); } catch (Exception ex) { PostError("구매를 취소하지 못했습니다: " + ex.Message); }
                if (ok) SaveProgressNow();
                PostCampaign(hk, Str(LastSetup ?? new JsonObject(), "scenario"));
            }
        }

        /// <summary>뮤턴트 제네시스 캠페인 — 플레이어 역할(브롤러·커맨더·디펜더·피스키퍼) 선택.</summary>
        private void CampaignRole(string heroKey, int player, string role)
        {
            lock (_menuLock)
            {
                Progress p = Progress;
                string hk = string.IsNullOrEmpty(heroKey) ? MenuState.FirstUnlockedHero(p) : heroKey;
                try
                {
                    W6Campaign w6 = p.FindW6(hk);
                    if (w6 != null && !string.IsNullOrEmpty(role))
                    {
                        w6.Roles[player] = role;
                        SaveProgressNow();
                    }
                }
                catch (Exception ex) { PostError("역할을 저장하지 못했습니다: " + ex.Message); }
                PostCampaign(hk, Str(LastSetup ?? new JsonObject(), "scenario"));
            }
        }

        /// <summary>
        /// v3.17.21 (2026-12-31) — 캠페인 초기화 / 단계 롤백. PC판 Menu.cs 의 초기화·롤백과 같은
        /// Progress API 를 쓴다(order = 되돌릴 시나리오 순서, 0·1 이면 캠페인을 처음부터(0단계)로).
        /// 해당 영웅의 그 캠페인 진행도와 듀오 영웅 쌍(CampaignDuoHeroes)을 함께 지우고,
        /// 진행도를 저장한 뒤 시나리오 목록을 다시 보내 메뉴를 갱신한다.
        /// </summary>
        private void CampaignReset(string heroKey, string scenarioKey, int order)
        {
            lock (_menuLock)
            {
                Progress p = Progress;
                string hk = string.IsNullOrEmpty(heroKey) ? MenuState.FirstUnlockedHero(p) : heroKey;
                ScenarioInfo sc = null;
                try
                {
                    string sk = string.IsNullOrEmpty(scenarioKey)
                        ? Str(LastSetup ?? new JsonObject(), "scenario") : scenarioKey;
                    sc = CardDatabase.Scenario(sk);
                }
                catch { }
                bool ok = false;
                if (sc != null && sc.IsCampaign)
                {
                    string campKey = sc.CampaignKey;
                    int target = order > 0 ? order : 1;   // 1 이면 처음부터
                    try
                    {
                        if (campKey == Progress.GmwCampaignKey) { p.RollbackGmw(hk, target); ok = true; }
                        else if (campKey == Progress.MtsCampaignKey) { p.RollbackMts(hk, target); ok = true; }
                        else if (campKey == Progress.SmCampaignKey) { p.RollbackSm(hk, target); ok = true; }
                        else if (campKey == Progress.W6CampaignKey) { p.RollbackW6(hk, target); ok = true; }
                        else if (campKey == Progress.NeCampaignKey) { ok = p.NeRollback(hk, target); }
                        else if (campKey == Progress.AoACampaignKey) { ok = p.AoARollback(hk, target); }
                        else if (campKey == Progress.AoSCampaignKey) { ok = p.AoSRollback(hk, target); }
                        else if (campKey == Progress.FneCampaignKey) { ok = p.FneRollback(hk, target); }
                        else if (campKey == Progress.MojoCampaignKey) { p.RollbackMojo(hk, target); ok = true; }
                        else { p.RollbackCampaign(hk, target); ok = true; }
                    }
                    catch (Exception ex) { PostError("캠페인을 초기화하지 못했습니다: " + ex.Message); }
                    if (target <= 1)
                    {
                        // 듀오 영웅 쌍(CampaignDuoHeroes)도 반드시 지운다 — 롤백 함수 중 일부
                        // (Ne·AoA·AoS·Fne)는 쌍을 지우지 않으므로 여기서 한 번 더 보장한다.
                        try { p.ClearCampaignDuoHeroes(campKey, hk); } catch { }
                    }
                    if (ok) SaveProgressNow();
                }
                JsonObject o = new JsonObject();
                o["t"] = "campaignReset";
                o["ok"] = ok;
                o["hero"] = hk;
                o["scenario"] = sc != null ? sc.Key : "";
                Post(o);
                PostScenarios(hk);
            }
        }

        private void EnsureDeck()
        {
            if (_deck == null) _deck = new DeckDefinition { Name = "새 덱", HeroKey = "" };
        }

        private void PostDeck(JsonObject req) { lock (_menuLock) PostDeckInternal(FilterOf(req)); }

        private static MenuState.DeckFilter FilterOf(JsonObject req)
        {
            var f = new MenuState.DeckFilter();
            if (req == null) return f;
            f.Aspect = NonEmpty(Str(req, "aspect"), f.Aspect);
            f.Type = NonEmpty(Str(req, "type"), f.Type);
            f.Cost = NonEmpty(Str(req, "cost"), f.Cost);
            f.Res = NonEmpty(Str(req, "res"), f.Res);
            f.Wave = NonEmpty(Str(req, "wave"), f.Wave);
            f.View = NonEmpty(Str(req, "view"), f.View);
            JsonNode q = req["q"];
            if (q != null) { try { f.Query = q.GetValue<string>() ?? ""; } catch { } }
            return f;
        }

        private static string NonEmpty(string v, string fallback)
        {
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        private void PostDeckInternal(MenuState.DeckFilter filter)
        {
            if (filter == null)
            {
                // 지금 덱에 맞는 성향 탭을 유지한다.
                Faction fac = Faction.Basic;
                try { if (_deck != null) fac = _deck.Aspect; } catch { }
                filter = new MenuState.DeckFilter
                {
                    Aspect = AspectKeyOf(fac == Faction.Basic ? Faction.Justice : fac)
                };
            }
            EnsureDeck();
            try { Post(MenuState.DeckState(_deck, _deckSavedPath, Progress, filter)); }
            catch (Exception ex) { PostError("덱 화면을 만들지 못했습니다: " + ex.Message); }
        }

        /// <summary>영웅 해금 택1 보상 선택(PC판 '영웅 해금!' 팝업).</summary>
        private void ChooseHeroReward(string pack, string heroKey)
        {
            lock (_menuLock)
            {
                bool ok = false;
                try { ok = Progress.ChooseHero(pack, heroKey); } catch { }
                if (ok) SaveProgressNow();
                JsonObject o = new JsonObject();
                o["t"] = "heroChoice";
                o["ok"] = ok;
                Post(o);
                PostMenu(heroKey);
            }
        }

        /// <summary>
        /// 연습용 전체 해금 — 모바일 설정에서만 쓴다(PC판에는 없는 버튼).
        /// 모든 영웅·시나리오를 열고, 택1 보상 횟수를 채워 다시 잠기지 않게 한다.
        /// </summary>
        private void UnlockAll()
        {
            lock (_menuLock)
            {
                Progress p = Progress;
                try
                {
                    ProgressData d = p.Data;
                    foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                        if (!d.UnlockedHeroes.Contains(h.Key)) d.UnlockedHeroes.Add(h.Key);
                    foreach (ScenarioInfo s in CardDatabase.Scenarios)
                        if (!d.UnlockedScenarios.Contains(s.Key)) d.UnlockedScenarios.Add(s.Key);
                    d.HeroChoices.Clear();   // 남은 택1 팝업은 띄우지 않는다
                    d.Wave1ChoiceGrants = 99;
                    d.Wave1bChoiceGrants = 99;
                    d.Wave2ChoiceGrants = 99;
                    d.Wave3ChoiceGrants = 99;
                    d.Wave4ChoiceGrants = 99;
                    d.Wave5ChoiceGrants = 99;
                    d.Wave6ChoiceGrants = 99;
                    d.Wave7ChoiceGrants = 99;
                    d.Wave8ChoiceGrants = 99;
                    d.Wave9ChoiceGrants = 99;
                    d.Wave10ChoiceGrants = 99;
                    d.Wave11ChoiceGrants = 99;
                    d.PendingAutoPick = false;
                    _unlockAll = true;
                    SaveProgressNow();
                }
                catch (Exception ex) { PostError("해금하지 못했습니다: " + ex.Message); }
                PostMenu("");
            }
        }

        /// <summary>진행도 초기화 — 코어만 열린 최초 상태로 되돌린다(PC판 progress.json 삭제와 같다).</summary>
        private void ResetProgress()
        {
            lock (_menuLock)
            {
                MobileStore.DeleteProgress();
                _progress = Progress.CreateNew();
                _progress.AutoSave = false;
                _unlockAll = false;
                SaveProgressNow();
                PostMenu("");
            }
        }

        /// <summary>인게임 메뉴 → 메인 메뉴. 진행 중인 판은 버린다(PC판 ShowMainMenu 와 같다).</summary>
        private void QuitToMenu()
        {
            KillSession();
            SaveProgressNow();
            JsonObject o = new JsonObject();
            o["t"] = "quit";
            _web.Post(o.ToJsonString());
            PostMenu("");
        }

        private void KillSession()
        {
            Session old = _session;
            if (old == null) return;
            // 진행 중이던 판: 답을 기다리는 엔진을 깨워 빠져나가게 하고, 세션을 죽인다.
            old.Dead = true;
            try { if (old.Game != null) old.Game.Abandoned = true; } catch { }
            lock (old.AnswerLock) { old.Answer.Set(); old.BoostAnswer.Set(); }
            try { old.Queue.CompleteAdding(); } catch { }
            _session = null;
        }

        private void RunSession(Session s, GameSetup setup)
        {
            try
            {
                Game g = new Game(new SessionUi(this, s));
                g.Progress = Progress;
                s.Game = g;
                g.NewGame(setup, true);              // 멀리건(15단계) 뒤에 셋업 능력(16단계)을 해결한다.
                if (!s.Dead) g.SmApplyPendingSetupThreat();
                s.MulliganOpen = !s.Dead && !g.GameEnded;
                Refresh(s);
            }
            catch (Exception ex)
            {
                PostError("게임을 시작하지 못했습니다: " + ex.Message);
                return;
            }

            try
            {
                foreach (Action a in s.Queue.GetConsumingEnumerable())
                {
                    if (s.Dead) break;
                    Interlocked.Increment(ref s.Busy);
                    try
                    {
                        a();
                    }
                    catch (GameAbandonedException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        PostError("엔진 오류: " + ex.GetType().Name + " — " + ex.Message + "\n" + (ex.StackTrace ?? ""));
                    }
                    finally
                    {
                        Interlocked.Decrement(ref s.Busy);
                    }
                    if (!s.Dead) Refresh(s);
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            s.Dead = true;
        }

        private void PostError(string message)
        {
            JsonObject o = new JsonObject();
            o["t"] = "error";
            o["message"] = message ?? "";
            _web.Post(o.ToJsonString());
        }

        // ─────────────────────────────────────────── 답 전달(메인 스레드에서 불린다)

        /// <summary>
        /// 화면의 '취소'는 선택 창과 결제 창이 같은 명령(cmd="cancel")을 쓴다.
        /// 기다리는 종류(PendingKind)를 보고 맞는 답으로 바꿔 준다 — 결제 대기 중에
        /// SubmitAnswer 만 부르면 종류가 달라 그냥 돌아가 엔진 스레드가 영원히 기다린다(먹통).
        /// id 가 안 맞거나 기다리는 게 없으면 무시한다.
        /// </summary>
        private void SubmitCancel(int id)
        {
            Session s = _session;
            if (s == null) return;
            string kind;
            lock (s.AnswerLock)
            {
                if (s.PendingId != id) return;
                kind = s.PendingKind;
            }
            // 답을 세팅하기 전에는 PendingKind/PendingId 가 바뀌지 않고,
            // Submit* 쪽에서도 id·종류를 다시 확인하므로 경합이 있어도 안전하다.
            if (kind == "pay") SubmitPayment(id, new List<int>());   // 빈 목록 = Cancelled=true
            else if (kind == "choice") SubmitAnswer(id, -1);
        }

        /// <summary>부스트 화면을 탭해 확인했다는 답 — 기다리던 엔진 스레드를 깨운다.</summary>
        private void SubmitBoostAck(int id, int fromSeat = -1)
        {
            Session s = _session;
            if (s == null) return;
            lock (s.AnswerLock)
            {
                if (s.PendingBoostId != id) return;
                // 멀티 M-13 — 공개 확인 창은 그 차례 플레이어만 넘긴다.
                if (_multi != null && _multi.Active && fromSeat >= 0
                    && s.PendingBoostOwner >= 0 && s.PendingBoostOwner != fromSeat) return;
                s.BoostAnswer.Set();
            }
        }

        /// <summary>멀티 M-7 — 결제 창 주인의 [요청하기]. Pay 루프를 깨워 지원자 부분 결제로 넘긴다.</summary>
        private bool SubmitHelpRequest(int id, int fromSeat)
        {
            Session s = _session;
            if (s == null) return false;
            lock (s.AnswerLock)
            {
                if (s.PendingKind != "pay") return false;
                if (id > 0 && s.PendingId != id) return false;
                if (s.PendingOwner != fromSeat) return false;
                if (s.Pay == null || !s.Pay.HelpRequestAllowed) return false;
                s.HelpRequested = true;
                s.Answer.Set();
                return true;
            }
        }

        private void SubmitAnswer(int id, int index)
        {
            Session s = _session;
            if (s == null) return;
            lock (s.AnswerLock)
            {
                if (s.PendingKind != "choice" || s.PendingId != id) return;
                s.ChoiceResult = index;
                s.Answer.Set();
            }
        }

        private void SubmitAnswerMulti(int id, List<int> indexes)
        {
            Session s = _session;
            if (s == null) return;
            lock (s.AnswerLock)
            {
                if (s.PendingKind != "choice" || s.PendingId != id) return;
                s.Multi.Clear();
                s.MultiAnswered = true;
                if (indexes != null) s.Multi.AddRange(indexes);
                s.ChoiceResult = s.Multi.Count > 0 ? s.Multi[0] : -1;
                s.Answer.Set();
            }
        }

        private void SubmitPayment(int id, List<int> indexes)
        {
            Session s = _session;
            if (s == null) return;
            lock (s.AnswerLock)
            {
                if (s.PendingKind != "pay" || s.PendingId != id) return;
                PaymentResult r = new PaymentResult();
                if (indexes == null || indexes.Count == 0) r.Cancelled = true;
                else
                {
                    foreach (int i in indexes)
                    {
                        if (s.Pay == null) continue;
                        if (i < 0 || i >= s.Pay.Options.Count) continue;
                        r.Used.Add(s.Pay.Options[i]);
                    }
                }
                s.PayResult = r;
                s.Answer.Set();
            }
        }

        private void SubmitPaymentAuto(int id)
        {
            Session s = _session;
            if (s == null) return;
            lock (s.AnswerLock)
            {
                if (s.PendingKind != "pay" || s.PendingId != id) return;
                s.PayResult = AutoPay(s.Pay);
                s.Answer.Set();
            }
        }

        // ─────────────────────────────────────────── 엔진 → 화면

        private void Refresh(Session s)
        {
            if (s == null || s.Dead) return;
            JsonObject o;
            try
            {
                MultiHostState m = _multi;
                if (m != null && m.Active && s.Game != null)
                {
                    // W-2(2026-12-28) — 멀티 호스트 본인 화면도 net/help/pending 등 멀티 블록이
                    // 실린 HostLocal 스냅샷으로 보낸다. Local(Build)이면 화면이 멀티 인게임으로
                    // 인식하지 못해 대납·배지·재시작·종료 버튼이 전부 꺼진다.
                    o = BoardSnapshot.BuildFor(s.Game, ViewerMode.HostLocal, MultiHostState.HostSeat,
                        s.PendingId, s.MulliganOpen, MakeSnapshotContext(m, s, "host", m.StateVersion));
                }
                else o = BoardSnapshot.Build(s.Game, s.PendingId, s.MulliganOpen);
            }
            catch (Exception ex)
            {
                PostError("화면 상태를 만들지 못했습니다: " + ex.Message);
                return;
            }
            string json = o.ToJsonString();
            if (json != s.LastSnapshot)
            {
                s.LastSnapshot = json;
                _web.Post(json);
            }
            BroadcastGuestSnapshot(s);
        }

        /// <summary>호스트/게스트 스냅샷 공용 컨텍스트 — 역할(net.role)만 시점 기준으로 갈린다.</summary>
        private static SnapshotViewerContext MakeSnapshotContext(MultiHostState m, Session s, string role, int stateVersion)
        {
            return new SnapshotViewerContext
            {
                StateVersion = stateVersion,
                PendingOwner = s.PendingOwner >= 0 ? (int?)s.PendingOwner : null,
                PendingKind = s.PendingKind ?? "",
                MulliganDone = s.MulliganDoneSeats,
                Help = new SnapshotHelpState
                {
                    Phase = m.HelpPhase, Requester = m.HelpRequester, Helper = m.HelpHelper,
                    Title = m.HelpTitle, Need = m.HelpNeed, Paid = m.HelpPaid, Seq = m.HelpSeq,
                    Options = m.HelpOptions, Available = m.HelpAvailable,
                    Result = m.HelpResult, Picked = m.HelpPicked,
                },
                RestartRequest = new SnapshotRestartRequest
                {
                    State = m.RestartState, From = m.RestartFrom, Seq = m.RestartSeq,
                },
                Net = new SnapshotNetState
                {
                    Role = role,
                    PeerOnline = m.PeerOnline,
                    SeatConnected = new[] { true, m.PeerOnline },
                },
            };
        }

        private void RefreshNow()
        {
            Refresh(_session);
        }

        /// <summary>게스트 시점(GuestNet) 스냅샷을 릴레이로 방송한다. 바뀔 때만 보낸다.</summary>
        private void BroadcastGuestSnapshot(Session s)
        {
            MultiHostState m = _multi;
            if (m == null || !m.Active || s == null || s.Dead || s.Game == null) return;
            try
            {
                // 게스트 시점 스냅샷의 net.role 은 받는 쪽 기준 "guest" 다(W-1 완료 기준).
                var ctx = MakeSnapshotContext(m, s, "guest", m.StateVersion + 1);
                JsonObject o = BoardSnapshot.BuildFor(s.Game, ViewerMode.GuestNet, MultiHostState.GuestSeat, s.PendingId, s.MulliganOpen, ctx);
                string json = o.ToJsonString();
                if (json == m.LastGuestSnapshot) return;
                m.LastGuestSnapshot = json;
                m.StateVersion++;
                m.SendSnapshot(o);
            }
            catch (Exception ex) { PostError("게스트 스냅샷을 만들지 못했습니다: " + ex.Message); }
        }

        /// <summary>
        /// 게스트 action 수신 — 답(선택·결제·취소·확인)은 창 주인이 게스트일 때만,
        /// 행동 명령은 게스트 차례일 때만 엔진에 넣는다. 나머지는 ack 로 거절한다.
        /// </summary>
        public void OnGuestAction(JsonObject ap)
        {
            MultiHostState m = _multi;
            if (m == null || ap == null) return;
            string kind = Str(ap, "kind");
            string actionId = Str(ap, "actionId");
            Session s = _session;
            if (s == null || s.Game == null) { m.SendAck(actionId, false, "no-game"); return; }
            int id = Int(ap, "id");
            bool ownerGuest;
            lock (s.AnswerLock) ownerGuest = s.PendingOwner == MultiHostState.GuestSeat;
            switch (kind)
            {
                case "answer":
                    if (!ownerGuest) { m.SendAck(actionId, false, "not-owner"); return; }
                    if (ap["indexes"] is JsonArray) SubmitAnswerMulti(id, IntArray(ap, "indexes"));
                    else SubmitAnswer(id, Int(ap, "index"));
                    break;
                case "pay":
                    if (!ownerGuest) { m.SendAck(actionId, false, "not-owner"); return; }
                    if (Bool(ap, "auto")) SubmitPaymentAuto(id);
                    else SubmitPayment(id, IntArray(ap, "indexes"));
                    break;
                case "cancel":
                    if (!ownerGuest) { m.SendAck(actionId, false, "not-owner"); return; }
                    SubmitCancel(id);
                    break;
                case "ack":
                    SubmitBoostAck(id, MultiHostState.GuestSeat);
                    break;
                case "help":
                    if (!OnHelpFrame(ap, MultiHostState.GuestSeat))
                    { m.SendAck(actionId, false, "help-not-pending"); return; }
                    break;
                case "restart":
                    OnRestartFrame(ap, MultiHostState.GuestSeat);
                    break;
                case "action":
                    {
                        string cmd = Str(ap, "cmd");
                        if (cmd == "mulligan")
                        {
                            Enqueue(s, () =>
                            {
                                Game g = s.Game;
                                if (g == null) return;
                                JsonArray picks = ap["picks"] as JsonArray;
                                // 게스트 멀리건만 반영하고 호스트는 그대로 유지한다.
                                var guestPicks = new JsonArray();
                                if (picks != null) foreach (JsonNode n in picks)
                                {
                                    JsonObject po = n as JsonObject;
                                    if (po != null && Int(po, "player") == MultiHostState.GuestSeat) guestPicks.Add(po.DeepClone());
                                }
                                MulliganPerPlayer(g, s, guestPicks);
                            });
                            break;
                        }
                        if (s.Game.ActiveIndex != MultiHostState.GuestSeat)
                        { m.SendAck(actionId, false, "not-your-turn"); return; }
                        string uid = Str(ap, "uid");
                        string targetUid = Str(ap, "targetUid");
                        Enqueue(s, () =>
                        {
                            Game g = s.Game;
                            if (g == null || g.ActiveIndex != MultiHostState.GuestSeat) return;
                            switch (cmd)
                            {
                                case "play": { Card c = FindCard(g, uid); if (c != null && g.Players[1].Hand.Contains(c)) g.PlayCard(c); break; }
                                case "playFromDiscard": { Card c = FindCard(g, uid); if (c != null && g.CanPlayFromDiscard(c)) g.PlayFromDiscard(c); break; }
                                case "activate": { Card c = FindCard(g, uid); if (c != null) g.ActivateCard(c); break; }
                                case "allyAttack": { Card c = FindCard(g, uid); if (c != null) g.AllyAttack(c, FindCard(g, targetUid)); break; }
                                case "allyThwart": { Card c = FindCard(g, uid); if (c != null) g.AllyThwart(c, FindCard(g, targetUid)); break; }
                                case "attack": g.HeroBasicAttack(); break;
                                case "attackTarget": { Card c = FindCard(g, uid); if (c != null) g.HeroAttackTarget(c); break; }
                                case "thwart": g.HeroBasicThwart(); break;
                                case "thwartTarget": { Card c = FindCard(g, uid); if (c != null) g.HeroThwartTarget(c); break; }
                                case "recover": g.Recover(); break;
                                case "flip": if (g.IsAngelThreeForm) g.ChooseAngelFormVoluntary(); else g.FlipForm(); break;
                                case "heroAbility": g.HeroSpecial(); break;
                                case "alterAbility": g.AlterEgoSpecial(); break;
                                case "endTurn": g.EndPlayerPhase(); break;
                                case "pick": PickByUid(s, Int(ap, "id"), uid); break;
                            }
                        });
                        break;
                    }
                default:
                    m.SendAck(actionId, false, "unknown-kind");
                    return;
            }
            m.SendAck(actionId, true, "");
        }

        /// <summary>릴레이 help/restart 프레임 수신(게스트→호스트 JS 경유, 또는 호스트 로컬 UI).</summary>
        public void OnMultiFrame(string type, JsonObject payload, int fromSeat)
        {
            if (payload == null) return;
            if (type == "help") OnHelpFrame(payload, fromSeat);
            else if (type == "restart") OnRestartFrame(payload, fromSeat);
        }

        private bool OnHelpFrame(JsonObject ap, int fromSeat)
        {
            string phase = Str(ap, "phase");
            if (phase == "requested")
                return SubmitHelpRequest(Int(ap, "id"), fromSeat);
            if (phase == "returned")
            {
                Session s = _session;
                if (s == null) return false;
                int pendingId, owner;
                lock (s.AnswerLock) { pendingId = s.PendingId; owner = s.PendingOwner; }
                if (owner != fromSeat) return false;
                // picked = 지원 부분 결제 옵션 인덱스. 빈 목록/return = 그대로 반환(취소).
                List<int> picked = IntArray(ap, "picked");
                if (Str(ap, "result") == "return" || picked.Count == 0)
                    SubmitPayment(pendingId, new List<int>());
                else
                    SubmitPayment(pendingId, picked);
                return true;
            }
            return false;
        }

        private void OnRestartFrame(JsonObject ap, int fromSeat)
        {
            MultiHostState m = _multi;
            if (m == null || !m.Active) return;
            string decision = Str(ap, "decision");
            if (decision == "request")
            {
                if (m.RestartState == "asked") return;
                m.RestartState = "asked"; m.RestartFrom = fromSeat; m.RestartSeq++;
            }
            else if (decision == "accept")
            {
                if (m.RestartState != "asked" || m.RestartFrom == fromSeat) return;
                m.RestartState = "accepted";
                RelayRestartFrame(m, ap, fromSeat);
                Refresh(_session);
                // 양쪽 동의 — 같은 셋업으로 새 판. 재시작 상태는 새 판에서 초기화한다.
                m.RestartState = "none"; m.RestartFrom = -1;
                if (LastSetup != null) StartGame((JsonObject)LastSetup.DeepClone());
                return;
            }
            else if (decision == "decline")
            {
                if (m.RestartState != "asked" || m.RestartFrom == fromSeat) return;
                m.RestartState = "declined";
            }
            else if (decision == "cancel")
            {
                if (m.RestartFrom != fromSeat) return;
                m.RestartState = "none"; m.RestartFrom = -1;
            }
            else return;
            RelayRestartFrame(m, ap, fromSeat);
            Refresh(_session);
        }

        /// <summary>재시작 프레임을 반대쪽 화면에 반영한다(게스트 발신은 호스트 JS로, 호스트 발신은 릴레이로).</summary>
        private void RelayRestartFrame(MultiHostState m, JsonObject ap, int fromSeat)
        {
            JsonObject payload = (JsonObject)ap.DeepClone();
            payload["by"] = fromSeat;
            if (fromSeat == MultiHostState.GuestSeat)
            {
                JsonObject o = new JsonObject();
                o["t"] = "multi"; o["kind"] = "frame";
                o["frame"] = new JsonObject { ["type"] = "restart", ["payload"] = payload };
                _web.Post(o.ToJsonString());
            }
            else m.SendFrame("restart", payload);
        }

        /// <summary>uid 로 아무 구역의 카드나 찾는다.</summary>
        public static Card FindCard(Game g, string uid)
        {
            if (g == null || string.IsNullOrEmpty(uid)) return null;
            foreach (PlayerState p in g.Players)
            {
                Card hit = SearchZones(uid, p.Hand, p.Deck, p.Discard, p.Play);
                if (hit != null) return hit;
                if (p.Identity != null && p.Identity.Uid == uid) return p.Identity;
                // 구간38 E14 — 아이덴티티·플레이 카드 장착물(억제 목걸이 등)도 찾는다.
                if (p.Identity != null)
                {
                    Card ia = SearchZones(uid, p.Identity.Attachments);
                    if (ia != null) return ia;
                }
                foreach (Card pc in p.Play)
                {
                    Card pa = SearchZones(uid, pc.Attachments);
                    if (pa != null) return pa;
                }
            }
            Card v = SearchZones(uid, g.Minions, g.SideSchemes, g.EncounterDeck, g.EncounterDiscard, g.SetAside, g.VictoryDisplay);
            if (v != null) return v;
            foreach (Card m in g.Minions) { Card ma = SearchZones(uid, m.Attachments); if (ma != null) return ma; }
            foreach (Card s in g.SideSchemes) { Card sa = SearchZones(uid, s.Attachments); if (sa != null) return sa; }
            if (g.Villain != null)
            {
                if (g.Villain.Uid == uid) return g.Villain;
                Card a = SearchZones(uid, g.Villain.Attachments, g.Villain.FacedownBoosts);
                if (a != null) return a;
            }
            // 다중 빌런(렉킹 크루·타워 디펜스·시니스터 식스)의 비활성 빌런과
            // 빌런별 음모, 타워 디펜스 두 번째 메인 음모, 베놈 고블린 메인
            // 음모 3장 — 활성 빌런/메인 음모만 찾으면 조준 대상이 null이 돼
            // 공격·저지가 조용히 무효가 된다(2026-12-19).
            if (g.CrewVillains != null)
                foreach (Card cv in g.CrewVillains)
                {
                    if (cv == null) continue;
                    if (cv.Uid == uid) return cv;
                    Card a = SearchZones(uid, cv.Attachments, cv.FacedownBoosts);
                    if (a != null) return a;
                }
            Card extra = SearchZones(uid, g.CrewSchemes, g.TdSchemes, g.SmMains);
            if (extra != null) return extra;
            if (g.MainScheme != null && g.MainScheme.Uid == uid) return g.MainScheme;
            return null;
        }

        /// <summary>한 플레이어의 멀리건 교체 카드 — uid 목록(없으면 자리 번호).</summary>
        private static List<Card> PicksOf(PlayerState p, List<string> uids, List<int> indexes)
        {
            List<Card> picks = new List<Card>();
            if (p == null) return picks;
            if (uids != null && uids.Count > 0)
            {
                foreach (string uid in uids)
                    foreach (Card c in p.Hand)
                        if (c.Uid == uid) { picks.Add(c); break; }
            }
            else if (indexes != null && indexes.Count > 0)
            {
                foreach (int i in indexes)
                    if (i >= 0 && i < p.Hand.Count) picks.Add(p.Hand[i]);
            }
            return picks;
        }

        /// <summary>
        /// 듀오 멀리건 — 플레이어마다 따로 교체한다(PC판은 각자 손패를 본다).
        /// picks: [{ player:0, uids:[…] }, { player:1, uids:[…] }] — 빠진 플레이어는 그대로 유지.
        /// </summary>
        private void MulliganPerPlayer(Game g, Session s, JsonArray picks)
        {
            Dictionary<int, List<string>> want = new Dictionary<int, List<string>>();
            if (picks != null)
            {
                foreach (JsonNode n in picks)
                {
                    JsonObject o = n as JsonObject;
                    if (o == null) continue;
                    int pi = Int(o, "player");
                    want[pi] = StrArray(o, "uids");
                }
            }
            if (want.Count == 0)
            {
                Mulligan(g, s, new List<int>(), new List<string>());
                return;
            }
            bool multi = _multi != null && _multi.Active;
            for (int i = 0; i < g.PlayerCount; i++)
            {
                PlayerState q = g.Players[i];
                if (q == null) continue;
                List<string> uids;
                bool has = want.TryGetValue(i, out uids);
                // 멀티에서는 확정(picks 에 실린 좌석)한 쪽만 교체한다 — 먼저 확정한 쪽이
                // 상대 멀리건을 '그대로 유지'로 닫아 버리지 않게 양쪽 확정을 기다린다.
                if (multi && !has) continue;
                if (multi && i < s.MulliganDoneSeats.Length && s.MulliganDoneSeats[i]) continue;
                List<Card> picks2 = has ? PicksOf(q, uids, null) : new List<Card>();
                if (i == g.Players.IndexOf(g.Active))
                    g.Mulligan(picks2.Count > 0 ? picks2 : null);
                else
                    g.MulliganFor(q, picks2.Count > 0 ? picks2 : null);
                if (i < s.MulliganDoneSeats.Length) s.MulliganDoneSeats[i] = true;
            }
            bool allDone = true;
            for (int i = 0; i < g.PlayerCount && i < s.MulliganDoneSeats.Length; i++)
                if (!s.MulliganDoneSeats[i]) allDone = false;
            if (!multi || allDone)
            {
                g.ResolvePlayerSetupAbilities();
                g.SmApplyPendingSetupThreat();
                s.MulliganOpen = false;
            }
            SaveProgressNow();
            Refresh(s);
        }

        private static Card SearchZones(string uid, params List<Card>[] lists)
        {
            foreach (List<Card> list in lists)
            {
                if (list == null) continue;
                foreach (Card c in list)
                {
                    if (c == null) continue;
                    if (c.Uid == uid) return c;
                    if (c.Attachments.Count > 0)
                    {
                        foreach (Card a in c.Attachments) if (a != null && a.Uid == uid) return a;
                    }
                }
            }
            return null;
        }

        /// <summary>보드에서 카드를 탭했을 때 — 지금 떠 있는 선택 창에서 그 카드의 선택지 번호를 찾아 답한다.</summary>
        private void PickByUid(Session s, int id, string uid)
        {
            ChoicePrompt p = s.Prompt;
            if (p == null || s.PendingId != id) return;
            if (!string.IsNullOrEmpty(uid))
            {
                for (int i = 0; i < p.Options.Count; i++)
                {
                    Card c = p.Options[i].Tag as Card;
                    if (c == null && p.Options[i].Data is Card dc) c = dc;
                    if (c != null && c.Uid == uid)
                    {
                        SubmitAnswer(id, i);
                        return;
                    }
                }
            }
            // 못 찾으면 보드 클릭을 UI 가 직접 넘긴 것으로 보고 엔진에 알린다(PickedCard).
            Card picked = FindCard(s.Game, uid);
            if (picked != null) p.PickedCard = picked;
            SubmitAnswer(id, -1);
        }

        private void Mulligan(Game g, Session s, List<int> indexes, List<string> uids)
        {
            List<Card> picks = new List<Card>();
            PlayerState p = g.Active;
            if (p != null)
            {
                picks = PicksOf(p, uids, indexes);
            }
            g.Mulligan(picks.Count > 0 ? picks : null);
            // 듀오 — 나머지 플레이어도 멀리건을 마쳐야 셋업 능력(16단계)으로 넘어간다.
            //  (화면에는 지금 플레이어 손패만 보이므로, 다른 플레이어는 '그대로 유지'로 둔다.)
            try
            {
                if (g.PlayerCount > 1)
                {
                    for (int i = 0; i < g.PlayerCount; i++)
                    {
                        PlayerState q = g.Players[i];
                        if (q == null || q == p) continue;
                        g.MulliganFor(q, null);
                    }
                }
            }
            catch { }
            g.ResolvePlayerSetupAbilities();
            g.SmApplyPendingSetupThreat();
            s.MulliganOpen = false;
            SaveProgressNow();
            Refresh(s);
        }

        // ─────────────────────────────────────────── 자동 지불

        /// <summary>
        /// '자동 지불' — 요구 자원을 먼저 채우고 남은 비용을 채운다.
        /// (수동 결제 화면을 쓰지 않을 때, 그리고 혼합 요구(RequireMix) 요청에서 안전한 길.)
        /// </summary>
        public static PaymentResult AutoPay(PaymentRequest req)
        {
            PaymentResult res = new PaymentResult();
            if (req == null) { res.Cancelled = true; return res; }
            List<ResourceOption> pool = new List<ResourceOption>();
            foreach (ResourceOption o in req.Options) if (o != null && o.Value > 0) pool.Add(o);

            Dictionary<ResourceOption, int> left = new Dictionary<ResourceOption, int>();
            foreach (ResourceOption o in pool) left[o] = o.Value;

            Action<ResourceOption> take = o =>
            {
                left[o] = left[o] - 1;
                if (!res.Used.Contains(o)) res.Used.Add(o);
            };
            // 구간48 A1 — 조직 지원 소진 옵션은 본체(50014)를 이미 골랐고
            // 소진 카드가 3장 미만일 때만 자동 지불이 집는다.
            Func<ResourceOption, bool> orgOkToTake = o =>
            {
                if (o.Source != "w91org") return true;
                bool hasOrg = res.Used.Any(u => u.Source == "hand" && u.Card != null &&
                                                u.Card.Def != null && u.Card.Def.Code == "50014");
                if (!hasOrg) return false;
                var cards = new HashSet<Card>();
                foreach (ResourceOption u in res.Used)
                    if (u.Source == "w91org" && u.Card != null) cards.Add(u.Card);
                return cards.Contains(o.Card) || cards.Count < 3;
            };
            Func<string, ResourceOption> pickType = type =>
            {
                foreach (ResourceOption o in pool)
                    if (o.Type == type && left[o] > 0 && orgOkToTake(o)) return o;
                foreach (ResourceOption o in pool)
                    if (o.Type == "wild" && left[o] > 0 && orgOkToTake(o)) return o;
                return null;
            };

            if (req.RequireMix != null && req.RequireMix.Length > 0)
            {
                foreach (char ch in req.RequireMix)
                {
                    string type = ch == 'e' ? "energy" : ch == 'm' ? "mental" : "physical";
                    ResourceOption o = pickType(type);
                    if (o == null) { res.Cancelled = true; return res; }
                    take(o);
                }
            }
            if (req.RequirePhysical)
            {
                int need = req.PhysicalNeeded, have = 0;
                foreach (ResourceOption o in res.Used)
                    if (o.Type == "physical" || o.Type == "wild") have += o.Value;
                foreach (ResourceOption o in pool)
                {
                    if (have >= need) break;
                    if (left[o] <= 0 || !orgOkToTake(o)) continue;
                    if (o.Type != "physical" && o.Type != "wild") continue;
                    int can = Math.Min(left[o], need - have);
                    for (int i = 0; i < can; i++) take(o);
                    have += can;
                }
                if (have < need) { res.Cancelled = true; return res; }
            }
            if (req.RequireEnergy)
            {
                if (!res.HasType("energy"))
                {
                    ResourceOption o = pickType("energy");
                    if (o == null) { res.Cancelled = true; return res; }
                    take(o);
                }
            }

            int need2 = req.OpenAmount ? Math.Max(1, req.MinAmount) : req.Cost;
            // 이미 낸 양(Value 합)을 센다 — 같은 카드의 여유 자원은 다시 쓰지 않는다.
            int paid = 0;
            foreach (KeyValuePair<ResourceOption, int> kv in left) paid += (kv.Key.Value - kv.Value);
            // 혼합 요구는 요구 칸을 채운 것이 곧 지불이므로 총액 기준으로 모자란 만큼만 더 낸다.
            foreach (ResourceOption o in pool)
            {
                if (paid >= need2) break;
                if (left[o] <= 0 || !orgOkToTake(o)) continue;
                int can = Math.Min(left[o], need2 - paid);
                for (int i = 0; i < can; i++) take(o);
                paid += can;
            }
            if (paid < need2) { res.Cancelled = true; return res; }
            if (req.DiscountAllowed && req.Discount > 0) res.Discount = req.Discount;
            return res;
        }

        // ─────────────────────────────────────────── IUi 구현

        private sealed class SessionUi : IUi, IBatchBoostUi
        {
            private readonly EngineBridge B;
            private readonly Session S;

            public SessionUi(EngineBridge b, Session s) { B = b; S = s; }

            public int Choose(ChoicePrompt p)
            {
                if (S.Dead) return -1;
                int id;
                lock (S.AnswerLock)
                {
                    id = ++S.Seq;
                    S.PendingId = id;
                    S.PendingKind = "choice";
                    S.PendingOwner = p.PlayerIndex >= 0 ? p.PlayerIndex : (S.Game != null ? S.Game.ActiveIndex : -1);
                    S.Prompt = p;
                    S.ChoiceResult = -1;
                    S.Multi.Clear();
                    S.MultiAnswered = false;
                    S.Answer.Reset();
                }
                B.Refresh(S);   // 셋업 중 선택창이면 새 판 보드를 먼저 보내 직전 판 잔상을 지운다
                // 잔존 근사 14 — 쉬는 시간(44046) 타이머 창은 창을 띄운 시점부터
                // [회복한다]를 누를 때까지의 경과를 브리지가 재서 돌려준다.
                DateTime breakStarted = DateTime.UtcNow;
                B.PostPrompt(id, p);
                S.Answer.Wait();
                if (p.BreakTimer)
                    p.TimerElapsedSeconds = (int)(DateTime.UtcNow - breakStarted).TotalSeconds;
                lock (S.AnswerLock)
                {
                    S.PendingId = -1;
                    S.PendingKind = "";
                    S.PendingOwner = -1;
                    S.Prompt = null;
                    if (p.AllowMulti && S.MultiAnswered)
                    {
                        // 아무것도 고르지 않고 [선택완료]를 눌러도 확정이다(역할 빌딩).
                        p.MultiAnswered = true;
                        p.MultiPicked.Clear();
                        foreach (int k in S.Multi) p.MultiPicked.Add(k);
                    }
                    int r = S.ChoiceResult;
                    S.Multi.Clear();
                    return r;
                }
            }

            public PaymentResult Pay(PaymentRequest r)
            {
                if (S.Dead) { PaymentResult c = new PaymentResult(); c.Cancelled = true; return c; }
                PaymentResult res = WaitPay(r);
                // 멀티 M-7 — [요청하기] 신호면 지원자 부분 결제 → 남은 결제 순으로 이어 간다.
                // 소비는 엔진 ApplyPayment 한 번뿐이라, 지원 뒤 요청자가 취소하면 전체 취소다.
                if (res == null && B._multi != null && B._multi.Active && r.HelpRequestAllowed)
                {
                    int helper = 1 - r.PlayerIndex;
                    PaymentRequest sub = S.Game != null ? S.Game.MakeHelpSubRequest(r, helper) : null;
                    if (sub != null)
                    {
                        MultiHostState m = B._multi;
                        m.HelpPhase = "helperTurn"; m.HelpRequester = r.PlayerIndex; m.HelpHelper = helper;
                        m.HelpTitle = r.Title ?? ""; m.HelpNeed = r.Cost; m.HelpPaid = 0; m.HelpSeq++;
                        // W-3 — 지원 후보를 스냅샷 help.options 와 helperTurn 프레임 양쪽에 싣는다.
                        // i 는 지원 부분 결제(sub.Options) 인덱스 그대로라 [지원] picked 가 바로 결제 인덱스가 된다.
                        m.HelpOptions = HelpOptionsOf(sub);
                        m.HelpAvailable = true; m.HelpResult = ""; m.HelpPicked = new List<int>();
                        JsonObject hf = new JsonObject
                        {
                            ["phase"] = "helperTurn", ["requester"] = r.PlayerIndex,
                            ["helper"] = helper, ["need"] = r.Cost, ["title"] = r.Title ?? "",
                            ["options"] = HelpOptionsJson(m.HelpOptions), ["available"] = true
                        };
                        if (helper == MultiHostState.GuestSeat) m.SendFrame("help", hf);
                        else B.PostMultiFrameToWeb("help", hf);
                        B.Refresh(S);
                        PaymentResult help = WaitPay(sub);
                        if (help == null) { help = new PaymentResult(); help.Cancelled = true; }
                        int helped = help.Cancelled ? 0 : help.HelpTotal;
                        m.HelpPhase = "returned"; m.HelpPaid = helped; m.HelpSeq++;
                        m.HelpResult = helped <= 0 ? "return" : (helped >= r.Cost ? "all" : "some");
                        m.HelpPicked = HelpPickedOf(sub, help);
                        var pickedArr = new JsonArray();
                        foreach (int pi in m.HelpPicked) pickedArr.Add(pi);
                        JsonObject rf = new JsonObject
                        {
                            ["phase"] = "returned", ["requester"] = r.PlayerIndex, ["helper"] = helper,
                            ["result"] = m.HelpResult, ["picked"] = pickedArr,
                            ["need"] = r.Cost, ["title"] = r.Title ?? ""
                        };
                        if (r.PlayerIndex == MultiHostState.GuestSeat) m.SendFrame("help", rf);
                        else B.PostMultiFrameToWeb("help", rf);
                        PaymentRequest rest = S.Game.RemainingRequestAfterHelp(r, help);
                        PaymentResult final = WaitPay(rest);
                        m.HelpPhase = final != null && !final.Cancelled ? "settled" : "cancelled";
                        m.HelpSeq++;
                        B.Refresh(S);
                        if (final == null || final.Cancelled)
                        {
                            PaymentResult c = new PaymentResult(); c.Cancelled = true; return c;
                        }
                        if (!help.Cancelled) final.Used.AddRange(help.Used);
                        return final;
                    }
                    res = WaitPay(r);   // 지원할 자원이 없으면 원래 결제로 복귀
                }
                if (res == null) { res = new PaymentResult(); res.Cancelled = true; }
                return res;
            }

            /// <summary>결제 창 하나를 띄우고 답을 기다린다. [요청하기] 신호면 null.</summary>
            private PaymentResult WaitPay(PaymentRequest r)
            {
                int id;
                lock (S.AnswerLock)
                {
                    id = ++S.Seq;
                    S.PendingId = id;
                    S.PendingKind = "pay";
                    S.PendingOwner = r.PlayerIndex >= 0 ? r.PlayerIndex : (S.Game != null ? S.Game.ActiveIndex : -1);
                    S.Pay = r;
                    S.PayResult = null;
                    S.HelpRequested = false;
                    S.Answer.Reset();
                }
                B.Refresh(S);
                B.PostPay(id, r);
                S.Answer.Wait();
                lock (S.AnswerLock)
                {
                    S.PendingId = -1;
                    S.PendingKind = "";
                    S.PendingOwner = -1;
                    S.Pay = null;
                    if (S.HelpRequested) { S.HelpRequested = false; return null; }
                    PaymentResult res = S.PayResult;
                    S.PayResult = null;
                    return res;
                }
            }

            public void Refresh() { B.RefreshNow(); }

            public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null)
            {
                if (S.Dead) return;
                JsonObject o = new JsonObject();
                o["t"] = "anim";
                o["kind"] = kind.ToString();
                o["target"] = targetUid ?? "";
                o["text"] = text ?? "";
                o["attacker"] = attackerUid ?? "";
                B._web.Post(o.ToJsonString());
            }

            public void Sound(SoundKind kind)
            {
                if (S.Dead) return;
                JsonObject o = new JsonObject();
                o["t"] = "sfx";
                o["kind"] = kind.ToString();
                B._web.Post(o.ToJsonString());
            }

            public void GameOver(bool win, string reason)
            {
                if (S.Dead) return;
                // 엔진이 승리를 진행도에 반영했으므로 여기서 파일로 저장한다(PC판 progress.json 과 같은 형식).
                B.SaveProgressNow();
                JsonObject o = new JsonObject();
                o["t"] = "gameover";
                o["win"] = win;
                o["reason"] = reason ?? "";
                // 승리 화면 해금 안내 — 이번 승리로 실제 해금됐을 때만 true(PC판과 같은 판정).
                VictoryReport rep = win && S.Game != null ? S.Game.LastVictory : null;
                o["unlockScenario"] = rep != null && rep.HasUnlock;
                o["unlockHero"] = rep != null && (rep.UnlockedHeroes.Count > 0 || rep.HeroChoicePending);
                B._web.Post(o.ToJsonString());
                B.RefreshNow();
            }

            public void Pause(int milliseconds)
            {
                int ms = milliseconds;
                if (ms > 900) ms = 900;      // 화면 연출을 기다려 주되 길게 붙잡지는 않는다
                if (ms > 0 && !S.Dead)
                {
                    try { Thread.Sleep(ms); } catch { }
                }
            }

            // 확인 창(부스트·음모 진행·빌런 단계 전환·카드 확인 등)은 PC판 Pump()와
            // 같다 — 플레이어가 화면을 탭해 확인할 때까지 엔진 스레드가 여기서 멈춘다.
            // 저절로 다음으로 넘어가는 창은 없다(2026-12-18).
            private void PostAndWaitAck(JsonObject o)
            {
                int id;
                int owner = S.Game != null ? S.Game.ActiveIndex : -1;
                lock (S.AnswerLock)
                {
                    id = ++S.Seq;
                    S.PendingBoostId = id;
                    S.PendingBoostOwner = owner;
                    S.BoostAnswer.Reset();
                }
                try
                {
                    o["boostId"] = id;
                    o["owner"] = owner;
                    // 멀티 M-13 — 차례가 게스트면 게스트가 넘긴다. 호스트 화면은 대기 표시만.
                    MultiHostState m = B._multi;
                    if (m != null && m.Active && owner == MultiHostState.GuestSeat)
                    {
                        m.SendPrompt(o);
                        JsonObject w = new JsonObject();
                        w["t"] = "multiWaiting";
                        w["owner"] = owner;
                        w["title"] = o["caption"] != null ? o["caption"].DeepClone() : "";
                        B._web.Post(w.ToJsonString());
                    }
                    else B._web.Post(o.ToJsonString());
                    S.BoostAnswer.Wait();
                }
                finally
                {
                    lock (S.AnswerLock)
                    {
                        if (S.PendingBoostId == id) { S.PendingBoostId = -1; S.PendingBoostOwner = -1; }
                    }
                }
            }

            public void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons)
            {
                if (S.Dead || boost == null) return;
                // 예전에는 메시지만 보내고 바로 진행해서, 암약으로 게임이 끝나면
                // 부스트 화면이 종료 화면에 덮여 버리고 탭할 새도 없이 넘어갔다(2026-12-17).
                {
                    JsonObject o = new JsonObject();
                    o["t"] = "bigcard";
                    o["caption"] = (kind == BoostKind.Attack ? "공격 부스트" : "암약 부스트");
                    // 2026-12-30 — 한 장씩 순차 누적 공개: baseValue=직전 누적, totalIcons=이번 카드 몫, icons=이번 카드 아이콘.
                    // 앱은 "(공격|암약) baseValue + totalIcons = 합"으로 그린다(3+0=3 → 3+1=4 → 4+2=6).
                    o["boostKind"] = kind == BoostKind.Attack ? "attack" : "scheme";
                    o["baseValue"] = baseValue;
                    o["totalIcons"] = totalIcons;
                    o["icons"] = icons;
                    // ★ 문구는 실제 ★ 부스트 효과가 있을 때만(동료·업그레이드의
                    // 필드 ★를 부스트 효과처럼 보여 주지 않는다 — PC판과 같은 판정).
                    bool star = boost.Def != null && Game.HasBoostStarEffect(boost.Def);
                    o["hasBoostStar"] = star;
                    JsonObject c = BoardSnapshot.Card(boost, S.Game, "boost");
                    if (c != null)
                    {
                        c["stats"] = new JsonArray { icons + " 아이콘" };   // 이번 카드가 더하는 몫(★ 보정 포함)
                        // 부스트 창에는 ★ 부스트 효과만 — 일반 본문은 보여 주지 않는다.
                        c["text"] = star ? (boost.Def.BoostText ?? "") : "";
                        c["boostText"] = c["text"].DeepClone();
                    }
                    o["card"] = c;
                    PostAndWaitAck(o);
                }
            }

            public void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption)
            {
                if (S.Dead) return;
                PostBigCard(newVillain, caption, extraCodes);
            }

            public void ShowSchemeAdvance(Card newScheme, string caption)
            {
                if (S.Dead) return;
                PostBigCard(newScheme, caption, null);
            }

            public void ShowBigCard(Card card, string caption)
            {
                if (S.Dead) return;
                PostBigCard(card, caption, null);
            }

            private void PostBigCard(Card card, string caption, IList<string> extraCodes)
            {
                JsonObject o = new JsonObject();
                o["t"] = "bigcard";
                o["caption"] = Game.Ko(caption ?? "");
                o["card"] = card != null ? BoardSnapshot.Card(card, S.Game, "reveal") : null;
                if (extraCodes != null && extraCodes.Count > 0)
                {
                    JsonArray a = new JsonArray();
                    foreach (string code in extraCodes)
                    {
                        CardDef d = null;
                        try { d = CardDatabase.Get(code); } catch { }
                        if (d == null) continue;
                        JsonObject e = new JsonObject
                        {
                            ["code"] = d.Code,
                            ["name"] = d.Ko,
                            ["type"] = d.TypeName,
                            ["icon"] = BoardSnapshot.IconOf(d),
                            ["color"] = BoardSnapshot.ColorOf(d)
                        };
                        a.Add(e);
                    }
                    o["extra"] = a;
                }
                // 음모 진행·빌런 단계 전환·큰 카드 공개 — 탭할 때까지 멈춘다.
                PostAndWaitAck(o);
            }

            public void Notify(string title, string message, string cardCode = null)
            {
                if (S.Dead) return;
                JsonObject o = new JsonObject();
                o["t"] = "notice";
                o["title"] = Game.Ko(title ?? "");
                o["message"] = Game.Ko(message ?? "");
                o["code"] = cardCode ?? "";
                // 버린 카드 확인 창에 카드 이름을 함께 보여 주기 위해 코드로 조회해 싣는다.
                string cardName = "";
                if (!string.IsNullOrEmpty(cardCode))
                {
                    try { cardName = CardDatabase.Get(cardCode).Ko ?? ""; } catch { }
                }
                o["name"] = cardName;
                // 동료 부제(일반 이름) — 버린 카드 확인 창 이름 아래 표시용.
                string cardSub = "";
                if (!string.IsNullOrEmpty(cardCode))
                {
                    try { cardSub = BoardSnapshot.SubOf(CardDatabase.Get(cardCode)); } catch { }
                }
                o["sub"] = cardSub;
                B._web.Post(o.ToJsonString());
            }

            public void RevealTaken(IList<Card> cards, string caption = null)
            {
                if (S.Dead || cards == null || cards.Count == 0) return;
                JsonObject o = new JsonObject();
                o["t"] = "reveal";
                o["caption"] = Game.Ko(caption ?? "");
                JsonArray a = new JsonArray();
                foreach (Card c in cards)
                {
                    JsonObject co = BoardSnapshot.Card(c, S.Game, "reveal");
                    if (co != null) a.Add(co);
                }
                o["cards"] = a;
                // 카드 확인 창 — 탭할 때까지 멈춘다.
                PostAndWaitAck(o);
            }

            public void ShowVictoryProgress(VictoryReport report)
            {
                if (S.Dead || report == null) return;
                JsonObject o = new JsonObject();
                o["t"] = "victoryProgress";
                o["hero"] = report.HeroKo ?? report.HeroKey ?? "";
                o["scenario"] = report.ScenarioKo ?? report.ScenarioKey ?? "";
                o["turns"] = report.Turns;
                B._web.Post(o.ToJsonString());
            }

            public void ShowBoosts(IList<Card> boosts, BoostKind kind, int baseValue, int totalIcons)
            {
                if (S.Dead || boosts == null || boosts.Count == 0) return;
                foreach (Card b in boosts) ShowBoost(b, b != null && b.Def != null ? b.Def.Boost : 0, kind, baseValue, totalIcons);
            }

            public void FocusPlayer(int index) { }
        }

        private JsonObject PostPrompt(int id, ChoicePrompt p)
        {
            if (p == null) return null;
            JsonObject o = new JsonObject();
            o["t"] = "prompt";
            o["id"] = id;
            o["mode"] = p.Mode.ToString();
            // PC판 LocalizePrompt와 같다 — [mental] 같은 영문 자원 태그를
            // 화면에 그대로 내보내지 않는다.
            o["title"] = Game.Ko(p.Title ?? "");
            o["message"] = Game.Ko(p.Message ?? "");
            o["cancelable"] = p.Cancelable;
            o["cancelLabel"] = Game.Ko(p.CancelLabel ?? "취소");
            o["allowMulti"] = p.AllowMulti;
            o["tabbedCards"] = p.TabbedCards;
            o["groupPickLimit"] = p.GroupPickLimit;
            o["handCards"] = p.HandCards;
            o["breakTimer"] = p.BreakTimer;   // 잔존 근사 14 — 쉬는 시간 타이머 창
            // 덱 탐색처럼 본 카드를 확인시켜야 하는 창 — 전 옵션이 비활성이어도
            // 카드 그림 창으로 보여 준다(PC판 ShowCardChoice 강제).
            o["forceCardChoice"] = p.ForceCardChoice;
            o["confirmLabel"] = Game.Ko(p.ConfirmLabel ?? "");
            o["emptyConfirmLabel"] = Game.Ko(p.EmptyConfirmLabel ?? "");
            o["multiMinPick"] = p.MultiMinPick;
            o["amount"] = p.Amount;
            o["defense"] = p.Defense;
            o["baseAmount"] = p.BaseAmount;
            o["boostIcons"] = p.BoostIcons;
            o["boostCardCount"] = p.BoostCardCount;
            o["attackWord"] = p.AttackWord ?? "";
            o["attackTitle"] = Game.Ko(p.AttackTitle ?? "");
            o["attackerCode"] = p.AttackerCode ?? "";
            o["attackerName"] = p.AttackerName ?? "";
            o["sourceName"] = p.SourceName ?? "";
            o["effectSource"] = p.EffectSource ?? "";
            o["effectSourceCode"] = p.EffectSourceCode ?? "";
            // 출처 카드는 코드로 연결한다(이름 매칭 금지) — 보드에 없어도
            // 롱프레스 상세를 띄울 수 있게 종류·본문을 함께 실어 보낸다.
            CardDef srcDef = null;
            if (!string.IsNullOrEmpty(p.EffectSourceCode))
            {
                try { srcDef = CardDatabase.Get(p.EffectSourceCode); } catch { }
            }
            o["effectSourceType"] = srcDef != null ? (srcDef.TypeName ?? "") : "";
            o["effectSourceSub"] = BoardSnapshot.SubOf(srcDef);
            o["effectSourceText"] = srcDef != null ? (srcDef.Text ?? "") : "";
            o["effectSourceTraits"] = BoardSnapshot.TraitsKo(srcDef);
            o["effectSourceAtkBonus"] = BoardSnapshot.AtkBonusOf(srcDef);
            o["effectSourceSchBonus"] = BoardSnapshot.SchBonusOf(srcDef);
            // v3.17.20 — 공개 창의 아이콘 이름·키워드 설명용 인쇄 아이콘(보드에 아직 없는 카드도 데이터로 읽는다).
            o["effectSourceHazard"] = CardIcons.Hazard(srcDef);
            o["effectSourceCrisis"] = CardIcons.Crisis(srcDef) > 0;
            o["effectSourceAccel"] = CardIcons.Accel(srcDef);
            o["effectSourceAmplify"] = CardIcons.Amplify(srcDef);
            o["effectSummary"] = Game.Ko(p.EffectSummary ?? "");
            o["playerIndex"] = p.PlayerIndex;
            o["playerLabel"] = p.PlayerLabel ?? "";
            o["encounterIndex"] = p.EncounterIndex;
            o["encounterTotal"] = p.EncounterTotal;
            o["encounterReason"] = p.EncounterReason ?? "";
            o["afterGame"] = p.AfterGame;
            // 조우 공개처럼 PreviewCode 가 비어 있어도 PickedCard 가 있으면 그 카드 그림을 보여 준다.
            string previewCode = !string.IsNullOrEmpty(p.PreviewCode) ? p.PreviewCode
                : (p.PickedCard != null && p.PickedCard.Def != null ? p.PickedCard.Def.Code : "");
            o["previewUid"] = previewCode;
            CardDef previewDef = null;
            if (!string.IsNullOrEmpty(previewCode)) { try { previewDef = CardDatabase.Get(previewCode); } catch { } }
            if (previewDef == null && p.PickedCard != null) previewDef = p.PickedCard.Def;
            o["previewName"] = previewDef != null ? (previewDef.Ko ?? "") : "";
            o["previewType"] = previewDef != null ? (previewDef.TypeName ?? "") : "";
            o["previewSub"] = BoardSnapshot.SubOf(previewDef);
            o["previewText"] = previewDef != null ? (previewDef.Text ?? "") : "";
            o["previewBoostText"] = previewDef != null ? (previewDef.BoostText ?? "") : "";
            o["previewTraits"] = BoardSnapshot.TraitsKo(previewDef);
            o["previewAtkBonus"] = BoardSnapshot.AtkBonusOf(previewDef);
            o["previewSchBonus"] = BoardSnapshot.SchBonusOf(previewDef);
            o["previewHazard"] = CardIcons.Hazard(previewDef);
            o["previewCrisis"] = CardIcons.Crisis(previewDef) > 0;
            o["previewAccel"] = CardIcons.Accel(previewDef);
            o["previewAmplify"] = CardIcons.Amplify(previewDef);
            JsonArray opts = new JsonArray();
            for (int i = 0; i < p.Options.Count; i++)
            {
                Choice ch = p.Options[i];
                JsonObject co = new JsonObject();
                co["i"] = i;
                co["enabled"] = ch.Enabled;
                co["playerIndex"] = ch.PlayerIndex;
                // 옵션 카드 코드 — Tag(Card) → CardCode → ReactionOffer(Data/Tag)
                // 순으로 찾는다. 반응 목록은 카드가 Tag에 없을 때 offer가
                // Code/Card를 들고 있어, 여기서 채우지 않으면 그림·상세가 빠진다.
                Card tag = ch.Tag as Card;
                ReactionOffer offer = (ch.Data as ReactionOffer) ?? (ch.Tag as ReactionOffer);
                Card optCard = tag ?? (offer != null ? offer.Card : null);
                string code = optCard != null && optCard.Def != null ? optCard.Def.Code : (ch.CardCode ?? "");
                if (string.IsNullOrEmpty(code) && offer != null) code = offer.Code ?? "";
                string detail = ch.Detail ?? "";
                // 덱 탐색 등은 Detail에 카드 코드를 실어 보낸다 — 코드 숫자를
                // 설명 문구로 노출하지 말고 카드 연결로만 쓴다.
                if (!string.IsNullOrEmpty(detail) && CardDatabase.All.ContainsKey(detail.Trim()))
                {
                    if (string.IsNullOrEmpty(code)) code = detail.Trim();
                    detail = "";
                }
                CardDef def = optCard != null ? optCard.Def : null;
                if (def == null && !string.IsNullOrEmpty(code))
                {
                    try { def = CardDatabase.Get(code); } catch { }
                }
                co["label"] = Game.Ko(ch.Label ?? "");
                co["group"] = ch.Group ?? "";
                co["subGroup"] = ch.SubGroup ?? "";
                co["detail"] = Game.Ko(detail);
                co["uid"] = optCard != null ? optCard.Uid : "";
                co["code"] = code ?? "";
                co["name"] = def != null ? (def.Ko ?? "") : (offer != null ? (offer.Name ?? "") : "");
                // 동명 카드 구분·롱프레스 상세용 — 보드에 없는 카드(덱 탐색·
                // 버린 더미)도 종류와 본문으로 구분할 수 있게 실어 보낸다.
                co["type"] = def != null ? (def.TypeName ?? "") : "";
                co["sub"] = BoardSnapshot.SubOf(def);
                co["text"] = def != null ? (def.Text ?? "") : "";
                // 2026-12-31 — ★ 부스트 효과(조우 카드의 별 문구)도 롱프레스 상세에 보여 준다.
                co["boostText"] = def != null ? (def.BoostText ?? "") : "";
                co["traits"] = BoardSnapshot.TraitsKo(def);
                co["atkBonus"] = BoardSnapshot.AtkBonusOf(def);
                co["schBonus"] = BoardSnapshot.SchBonusOf(def);
                co["hazard"] = CardIcons.Hazard(def);
                co["crisis"] = CardIcons.Crisis(def) > 0;
                co["accel"] = CardIcons.Accel(def);
                co["amplify"] = CardIcons.Amplify(def);
                opts.Add(co);
            }
            o["options"] = opts;
            JsonArray stars = new JsonArray();
            foreach (BoostStarNote n in p.BoostStars)
            {
                if (n == null) continue;
                stars.Add(new JsonObject { ["card"] = n.CardName ?? "", ["text"] = n.Text ?? "" });
            }
            o["boostStars"] = stars;
            RoutePrompt(o, p.PlayerIndex);
            return o;
        }

        /// <summary>W-3 — 지원 부분 결제 옵션 → 스냅샷 help.options 항목(i = 결제 인덱스).</summary>
        private static List<SnapshotHelpOption> HelpOptionsOf(PaymentRequest sub)
        {
            var list = new List<SnapshotHelpOption>();
            if (sub == null) return list;
            for (int i = 0; i < sub.Options.Count; i++)
            {
                ResourceOption ro = sub.Options[i];
                if (ro == null) continue;
                list.Add(new SnapshotHelpOption
                {
                    I = i,
                    Uid = ro.Card != null ? ro.Card.Uid : "",
                    Code = ro.Card != null && ro.Card.Def != null ? ro.Card.Def.Code : "",
                    Name = ro.Card != null && ro.Card.Def != null ? ro.Card.Def.Ko : "",
                    Type = ro.Type ?? "wild",
                    Value = ro.Value,
                    Source = ro.Source ?? "help",
                    Label = Game.Ko(ro.Label ?? ""),
                });
            }
            return list;
        }

        private static JsonArray HelpOptionsJson(List<SnapshotHelpOption> options)
        {
            var arr = new JsonArray();
            if (options != null)
                foreach (SnapshotHelpOption op in options)
                {
                    if (op == null) continue;
                    arr.Add(new JsonObject
                    {
                        ["i"] = op.I, ["uid"] = op.Uid ?? "", ["code"] = op.Code ?? "",
                        ["name"] = op.Name ?? "", ["type"] = op.Type ?? "", ["value"] = op.Value,
                        ["source"] = op.Source ?? "", ["label"] = op.Label ?? ""
                    });
                }
            return arr;
        }

        /// <summary>지원자가 실제로 낸 옵션의 인덱스 목록(취소면 빈 목록).</summary>
        private static List<int> HelpPickedOf(PaymentRequest sub, PaymentResult help)
        {
            var picked = new List<int>();
            if (sub == null || help == null || help.Cancelled) return picked;
            foreach (ResourceOption used in help.Used)
            {
                int idx = sub.Options.IndexOf(used);
                if (idx >= 0 && !picked.Contains(idx)) picked.Add(idx);
            }
            picked.Sort();
            return picked;
        }

        private void PostMultiFrameToWeb(string type, JsonObject payload)
        {
            JsonObject o = new JsonObject();
            o["t"] = "multi"; o["kind"] = "frame";
            o["frame"] = new JsonObject { ["type"] = type, ["payload"] = payload.DeepClone() };
            _web.Post(o.ToJsonString());
        }

        /// <summary>창 주인 분기 — 게스트 창은 릴레이 prompt 로, 호스트 창은 로컬 화면으로.</summary>
        private void RoutePrompt(JsonObject o, int owner)
        {
            MultiHostState m = _multi;
            if (m != null && m.Active && owner == MultiHostState.GuestSeat)
            {
                m.SendPrompt(o);
                JsonObject w = new JsonObject();
                w["t"] = "multiWaiting";
                w["owner"] = owner;
                w["title"] = o["title"] != null ? o["title"].DeepClone() : "";
                _web.Post(w.ToJsonString());
            }
            else _web.Post(o.ToJsonString());
        }

        private JsonObject PostPay(int id, PaymentRequest r)
        {
            if (r == null) return null;
            JsonObject o = new JsonObject();
            o["t"] = "pay";
            o["id"] = id;
            // PC판 결제 창과 같은 태그 정리([mental] 등).
            o["title"] = Game.Ko(r.Title ?? "");
            o["message"] = Game.Ko(r.Message ?? "");
            o["cardKo"] = r.CardKo ?? "";
            o["cost"] = r.Cost;
            o["discount"] = r.Discount;
            // 표시 전용 할인액(헬리캐리어) — Cost에 이미 반영돼 있어 또 빼면 안 된다.
            o["discountInfo"] = r.DiscountInfo;
            o["printedCost"] = r.Card != null ? r.Card.Cost : -1;
            o["openAmount"] = r.OpenAmount;
            o["minAmount"] = r.MinAmount;
            o["requirePhysical"] = r.RequirePhysical;
            o["physicalNeeded"] = r.PhysicalNeeded;
            o["requireEnergy"] = r.RequireEnergy;
            o["energyNeeded"] = r.EnergyNeeded;
            o["requireMix"] = r.RequireMix ?? "";
            o["confirmLabel"] = Game.Ko(r.ConfirmLabel ?? "지불하기");
            o["cancelable"] = r.Cancelable;
            o["cancelLabel"] = Game.Ko(r.CancelLabel ?? "취소");
            o["playingUid"] = r.PlayingCard != null ? r.PlayingCard.Uid : "";
            // 멀티 M-7 — 결제 창 주인·[요청하기] 가능 여부(요청형 대납 UI용).
            o["playerIndex"] = r.PlayerIndex;
            o["helpRequestAllowed"] = r.HelpRequestAllowed;
            JsonArray opts = new JsonArray();
            for (int i = 0; i < r.Options.Count; i++)
            {
                ResourceOption ro = r.Options[i];
                JsonObject co = new JsonObject();
                co["i"] = i;
                co["id"] = ro.Id ?? "";
                co["label"] = Game.Ko(ro.Label ?? "");
                co["type"] = ro.Type ?? "wild";
                co["value"] = ro.Value;
                co["source"] = ro.Source ?? "hand";
                co["uid"] = ro.Card != null ? ro.Card.Uid : "";
                co["code"] = ro.Card != null && ro.Card.Def != null ? ro.Card.Def.Code : "";
                co["name"] = ro.Card != null && ro.Card.Def != null ? ro.Card.Def.Ko : "";
                co["traits"] = ro.Card != null ? BoardSnapshot.TraitsKo(ro.Card.Def) : "";
                co["atkBonus"] = ro.Card != null ? BoardSnapshot.AtkBonusOf(ro.Card.Def) : 0;
                co["schBonus"] = ro.Card != null ? BoardSnapshot.SchBonusOf(ro.Card.Def) : 0;
                co["hazard"] = ro.Card != null ? CardIcons.Hazard(ro.Card.Def) : 0;
                co["crisis"] = ro.Card != null && CardIcons.Crisis(ro.Card.Def) > 0;
                co["accel"] = ro.Card != null ? CardIcons.Accel(ro.Card.Def) : 0;
                co["amplify"] = ro.Card != null ? CardIcons.Amplify(ro.Card.Def) : 0;
                co["typeName"] = ro.Card != null && ro.Card.Def != null ? (ro.Card.Def.TypeName ?? "") : "";
                co["sub"] = ro.Card != null ? BoardSnapshot.SubOf(ro.Card.Def) : "";
                co["text"] = ro.Card != null && ro.Card.Def != null ? (ro.Card.Def.Text ?? "") : "";
                // 2026-12-31 — ★ 부스트 효과도 롱프레스 상세에 보여 준다.
                co["boostText"] = ro.Card != null && ro.Card.Def != null ? (ro.Card.Def.BoostText ?? "") : "";
                // 대납은 어느 플레이어의 자원인지 구분해서 보여 준다.
                co["helpFromIndex"] = ro.HelpFromIndex;
                co["helpFromLabel"] = ro.HelpFrom != null ? (ro.HelpFrom.Label ?? "") : "";
                opts.Add(co);
            }
            o["options"] = opts;
            RoutePrompt(o, r.PlayerIndex);
            return o;
        }

        // ─────────────────────────────────────────── JSON 도우미

        private static string Str(JsonObject o, string key)
        {
            JsonNode n = o[key];
            if (n == null) return "";
            try { return n.GetValue<string>() ?? ""; }
            catch { return n.ToString(); }
        }

        private static bool Bool(JsonObject o, string key)
        {
            JsonNode n = o[key];
            if (n == null) return false;
            try { return n.GetValue<bool>(); }
            catch { bool v; return bool.TryParse(n.ToString(), out v) && v; }
        }

        private static int Int(JsonObject o, string key)
        {
            JsonNode n = o[key];
            if (n == null) return 0;
            try { return n.GetValue<int>(); }
            catch { int v; return int.TryParse(n.ToString(), out v) ? v : 0; }
        }

        private static List<int> IntArray(JsonObject o, string key)
        {
            List<int> list = new List<int>();
            JsonArray a = o[key] as JsonArray;
            if (a == null) return list;
            foreach (JsonNode n in a)
            {
                if (n == null) continue;
                try { list.Add(n.GetValue<int>()); } catch { }
            }
            return list;
        }

        private static List<string> StrArray(JsonObject o, string key)
        {
            List<string> list = new List<string>();
            JsonArray a = o[key] as JsonArray;
            if (a == null) return list;
            foreach (JsonNode n in a)
            {
                if (n == null) continue;
                try { list.Add(n.GetValue<string>()); } catch { }
            }
            return list;
        }
    }
}
