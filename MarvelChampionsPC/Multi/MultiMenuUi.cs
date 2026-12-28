using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 멀티모드 PC WPF — 타이틀 MULTI → CREATE/JOIN 작은 팝업 · 기존 PC SCENARIO/DECK 화면 재사용 · 네트 모달.
    ///  · 모바일과 같은 흐름: 별도 멀티 로비/방 화면을 두지 않는다. 방 코드 팝업 하나만 띄우고
    ///    양쪽 접속(room) 즉시 Menu.cs 의 SCENARIO(영웅 | 시나리오+난이도 | 모듈러) → DECK(덱 선택) 화면을
    ///    멀티 상태에 묶어 그린다. 우하단 같은 자리에 2P 는 [준비], 1P 는 [다음 →]/[게임 시작].
    ///  · 기존 PC 토큰(Theme·MenuChrome·CardView)만 그대로 쓴다 — 새 디자인 언어를 만들지 않는다.
    ///  · 순수 상태 기계(MultiLobbyState)와 릴레이 클라이언트(RelayWsClient)는 Multi/ 의 별 파일.
    /// </summary>
    public sealed partial class MainWindow
    {
        // ── 런타임
        private MultiLobbyState _multiState;
        private RelayWsClient _multiClient;
        private bool _multiRuntimeReady;
        private bool _multiSuppressRender;
        private bool _multiUiActive;      // 멀티 화면(팝업·셋업·보드)이 화면에 떠 있는가

        // ── 레이어 ( _overlay 안 · hover 9000 아래)
        private Grid _multiLayer;         // CREATE / JOIN 작은 팝업 (타이틀 메뉴 위에 뜬다)
        private Grid _multiModalLayer;    // 버전 불일치 · 재접속 · 상대 나감 · 토스트 (어떤 화면 위에도)

        // ── 토스트
        private string _multiToastMessage = "";
        private DateTime _multiToastUntil = DateTime.MinValue;

        // ── 타이머 · 동적 텍스트
        private DispatcherTimer _multiTick;
        private TextBlock _multiNetCountdown;

        // ── 화면 다시 그리기 키 — 같은 팝업이면 입력칸 포커스를 잃지 않게 동적 부분만 맞춘다
        private string _multiScreenKey = "";
        private Border _multiJoinGoButton;

        // ── 릴레이 주소 — 기본 숨김(고정 Render 릴레이). multi_relay.txt 가 있으면 우선 적용한다.
        private const string DefaultMultiRelayUrl = "wss://marvel-champions-relay.onrender.com/ws";
        private string _multiRelayUrl = DefaultMultiRelayUrl;

        // ── 멀티 SCENARIO 화면 스크롤 기억
        private ScrollViewer _multiHeroScroll, _multiScenScroll, _multiModScroll;
        private double _multiHeroOffset, _multiScenOffset, _multiModOffset;

        private static readonly string[] MultiRoleKeys = { "brawler", "commander", "defender", "peacekeeper" };
        private static readonly string[] MultiRoleKo = { "브롤러", "커맨더", "디펜터", "피스키퍼" };

        // ══════════════════════════════════════════════════════════════════════
        //  런타임 연결
        // ══════════════════════════════════════════════════════════════════════

        private static string MultiRelayConfigPath()
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(ProgressStore.DefaultPath); } catch { }
            if (string.IsNullOrEmpty(dir)) dir = AppContext.BaseDirectory;
            return Path.Combine(dir, "multi_relay.txt");
        }

        private void LoadMultiRelayUrl()
        {
            if (string.IsNullOrEmpty(_multiRelayUrl)) _multiRelayUrl = DefaultMultiRelayUrl;
            try
            {
                string path = MultiRelayConfigPath();
                if (File.Exists(path))
                {
                    string saved = MultiRules.NormalizeRelayUrl(File.ReadAllText(path));
                    if (!string.IsNullOrEmpty(saved)) _multiRelayUrl = saved;
                }
            }
            catch { }
        }

        /// <summary>타이틀 MULTI → CREATE — 방 코드를 자동으로 만들고 작은 팝업을 띄운다(타이틀 메뉴는 그대로 뒤에 둔다).</summary>
        private void OnTitleMultiCreate()
        {
            EnsureMultiRuntime();
            CardHover.LiveGame = null;
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            _multiState.OpenMultiFromMenu("create");
        }

        /// <summary>타이틀 MULTI → JOIN — 방 코드 입력 팝업을 띄운다(타이틀 메뉴는 그대로 뒤에 둔다).</summary>
        private void OnTitleMultiJoin()
        {
            EnsureMultiRuntime();
            CardHover.LiveGame = null;
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            _multiState.OpenMultiFromMenu("join");
        }

        /// <summary>메인 메뉴로 돌아갈 때(ShowMainMenu 후킹) 멀티 레이어를 걷는다.</summary>
        private void CloseMultiUiForMainMenu()
        {
            if (!_multiRuntimeReady || _multiState == null) { _multiUiActive = false; return; }
            StopMultiHostSession();
            _multiSuppressRender = true;
            try
            {
                string phase = _multiState.Phase;
                if (phase != MultiLobbyState.PhaseTitle && phase != MultiLobbyState.PhaseLobbyMenu) _multiState.UiLeaveRoom();
            }
            finally { _multiSuppressRender = false; }
            RemoveMultiScreenLayers();
            StopMultiTick();
            _multiUiActive = false;
        }

        private void RemoveMultiScreenLayers()
        {
            if (_multiLayer != null) { try { _overlay.Children.Remove(_multiLayer); } catch { } _multiLayer = null; }
            RemoveGuestBoardScreen();
            if (_multiModalLayer != null) { _multiModalLayer.Children.Clear(); }
            _multiNetCountdown = null;
            _multiScreenKey = "";
            _multiJoinGoButton = null;
            _multiHeroScroll = null;
            _multiScenScroll = null;
            _multiModScroll = null;
        }

        private void EnsureMultiRuntime()
        {
            if (_multiRuntimeReady) return;
            LoadMultiRelayUrl();
            _multiClient = new RelayWsClient();
            _multiClient.RelayUrl = _multiRelayUrl;
            _multiClient.RelayUrlRaw = _multiRelayUrl;
            _multiClient.DefaultVersion = AppVersion.Display;
            _multiState = new MultiLobbyState(_multiClient, BuildMultiCatalog());
            _multiClient.Frame += f => DispatchMulti(() => { try { _multiState.OnFrame(f); } catch { } });
            _multiClient.Closed += code =>
            {
                bool fatal = false;
                try { fatal = _multiClient.IsFatal; } catch { }
                DispatchMulti(() => { try { _multiState.OnTransportClosed(code, fatal); } catch { } });
            };
            _multiClient.ReconnectScheduled += () => DispatchMulti(() => { try { _multiState.OnReconnectScheduled(); } catch { } });
            _multiState.Changed += () => DispatchMulti(OnMultiStateChanged);
            _multiState.ToastEvent += msg => DispatchMulti(() => ShowMultiToast(msg));
            WireMultiHostHooks();   // W-1 — PC 호스트 시작·게스트 action·본인 명령 연결

            _multiTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _multiTick.Tick += OnMultiTick;
            _multiRuntimeReady = true;
        }

        private void DispatchMulti(Action action)
        {
            if (action == null) return;
            try
            {
                if (Dispatcher.CheckAccess()) action();
                else Dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
            }
            catch { }
        }

        private void StartMultiTick()
        {
            if (_multiTick != null && !_multiTick.IsEnabled) _multiTick.Start();
        }

        private void StopMultiTick()
        {
            if (_multiTick != null && _multiTick.IsEnabled) _multiTick.Stop();
        }

        /// <summary>W-4 — 저장 덱 본문을 게스트 덱 JSON({name,hero,aspectKey,cards:[{code,n}]})으로.
        /// 게스트가 고르면 이 본문이 릴레이로 호스트에게 가고, 호스트가 엄격 검증 후 주입한다.</summary>
        private static JsonObject DeckJsonOf(SavedDeck sd)
        {
            if (sd == null || sd.Deck == null) return null;
            var cards = new JsonArray();
            foreach (DeckEntry e in sd.Deck.Cards)
            {
                if (e == null || string.IsNullOrEmpty(e.Code) || e.Count <= 0) continue;
                cards.Add(new JsonObject { ["code"] = e.Code, ["n"] = e.Count });
            }
            if (cards.Count == 0) return null;
            var o = new JsonObject
            {
                ["name"] = sd.Name ?? sd.Deck.Name ?? "",
                ["hero"] = sd.HeroKey,
                ["cards"] = cards,
            };
            if (!string.IsNullOrEmpty(sd.Deck.AspectKey)) o["aspectKey"] = sd.Deck.AspectKey;
            return o;
        }

        /// <summary>PC 엔진 데이터(CardDatabase·Progress·DeckStore) → 순수 카탈로그.</summary>
        private MultiCatalog BuildMultiCatalog()
        {
            var d = new MultiCatalog();
            d.AppVersion = AppVersion.Display;
            Progress prog = _progress ?? Progress.CreateNew();
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                d.Heroes.Add(new MultiHero { Key = h.Key, Ko = h.Ko, Unlocked = prog.IsHeroUnlocked(h.Key) });
            foreach (ModuleInfo m in CardDatabase.Modules)
            {
                d.Modules.Add(new MultiModule
                {
                    Key = m.Key, Ko = m.Ko,
                    Unlocked = ModuleCatalog.Unlocked(m, prog),
                    CampaignOnly = ModuleCatalog.IsCampaignOnly(m.Key),
                    Extra = ModuleCatalog.IsExtra(m.Key),
                    Replacement = ModuleCatalog.IsReplacementSet(m.Key),
                    HoodEligible = ModuleCatalog.IsHoodEligible(m.Key),
                });
            }
            try
            {
                foreach (SavedDeck sd in DeckStore.List())
                {
                    if (sd == null || string.IsNullOrEmpty(sd.HeroKey)) continue;
                    d.Decks.Add(new MultiDeck { Path = sd.Path ?? "", HeroKey = sd.HeroKey, Name = sd.Name ?? "", DeckJson = DeckJsonOf(sd) });
                }
            }
            catch { }
            // 멀티 M-5a — 호스트 영웅별 듀오 캠페인 영웅 쌍을 동적으로 조회한다.
            d.GetCampHeroes = (scenarioKey, hostHeroKey) =>
            {
                ScenarioInfo found = CardDatabase.Scenario(scenarioKey);
                if (found == null || !found.IsCampaign) return null;
                return prog.CampaignDuoHeroPair(found.CampaignKey, hostHeroKey);
            };
            string hostHero = _setup != null ? _setup.HeroKey : "";
            foreach (ScenarioInfo sc in CardDatabase.Scenarios)
            {
                bool open = prog.IsScenarioVisible(sc) && (sc.IsCampaign || prog.IsScenarioUnlocked(sc.Key));
                var ms = new MultiScenario
                {
                    Key = sc.Key, Ko = sc.Ko, Pack = sc.Pack ?? "", PackName = PackName(sc.Pack),
                    Open = open, Campaign = sc.IsCampaign,
                    CampDone = sc.IsCampaign && prog.IsCampaignCompleted(hostHero, sc.CampaignKey),
                    CampDuo = sc.IsCampaign && prog.IsCampaignDuo(hostHero, sc.CampaignKey),
                    CampHeroes = sc.IsCampaign
                        ? (prog.CampaignDuoHeroPair(sc.CampaignKey, hostHero) ?? new List<string>())
                        : new List<string>(),
                    VillainExpert = sc.IsCampaign && prog.CampaignVillainExpert(hostHero, sc.CampaignKey).HasValue
                        ? (prog.CampaignVillainExpert(hostHero, sc.CampaignKey).Value ? "expert" : "normal") : "",
                    Recommend = sc.Recommend ?? "",
                    Mods = new List<string>(sc.Modules ?? new List<string>()),
                    PickMods = sc.ModulesPick > 0 ? new List<string>(sc.Modules ?? new List<string>()) : new List<string>(),
                    Pick = sc.ModulesPick,
                    Hood = sc.Pack == "hood",
                    Fixed = new List<string>(sc.FixedModules ?? new List<string>()),
                    NoMods = sc.NoModules,
                    CampKey = sc.CampaignKey ?? "", CampPack = sc.Pack ?? "", Order = sc.CampaignOrder,
                    Difficulties = DifficultyRules.Available(sc.Key).Select(x => DifficultyRules.Key(x)).ToList(),
                };
                if (CivilWarMainSchemes.IsLeaderScenario(sc.Key))
                {
                    foreach (string code in CivilWarMainSchemes.Stage1Options(sc.Key))
                        ms.CwStage1.Add(new MultiCwOption { Code = code, Rec = false });
                    foreach (string code in CivilWarMainSchemes.Stage2Options(sc.Key))
                        ms.CwStage2.Add(new MultiCwOption { Code = code, Rec = false });
                }
                d.Scenarios.Add(ms);
            }
            return d;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  상태 변경 → 화면
        // ══════════════════════════════════════════════════════════════════════

        private void OnMultiStateChanged()
        {
            if (_multiSuppressRender || _multiState == null) return;
            string phase = _multiState.Phase;
            // 방을 떠났으면(로비·타이틀) PC 호스트 엔진 세션도 정리한다.
            if (phase == MultiLobbyState.PhaseTitle || phase == MultiLobbyState.PhaseLobbyMenu)
                StopMultiHostSession();
            else if (phase == MultiLobbyState.PhaseRoom && _multiState.AwaitStart)
                StopMultiHostSession();   // 2026-12-28 — [시나리오 선택]으로 돌아옴: 옛 판 엔진 세션 정리(방은 유지)
            else SyncMultiHostPeer();

            if (phase == MultiLobbyState.PhaseTitle || phase == MultiLobbyState.PhaseLobbyMenu)
            {
                // 2026-12-28 — lobby.menu 화면은 없다(팝업만). 타이틀로 돌아간다.
                bool wasOpen = _multiUiActive || _multiLayer != null || _guestBoardLayer != null;
                _multiUiActive = false;
                RemoveMultiScreenLayers();
                StopMultiTick();
                if (wasOpen) ShowMainMenu();
                return;
            }

            _multiUiActive = true;

            if (phase == MultiLobbyState.PhasePlaying || phase == MultiLobbyState.PhaseEnded)
            {
                if (_multiLayer != null) { try { _overlay.Children.Remove(_multiLayer); } catch { } _multiLayer = null; _multiScreenKey = ""; _multiJoinGoButton = null; }
                if (_menuLayer != null) RemoveMenu();   // 멀티 SCENARIO/DECK 화면은 _menuLayer 재사용 — 보드 위에 남기지 않는다
                ShowGuestBoardScreen();
                UpdateMultiNetModal();
                StartMultiTick();
                return;
            }

            if (phase == MultiLobbyState.PhaseRoom || phase == MultiLobbyState.PhaseStarting)
            {
                ShowMultiSetupScreen();
                return;
            }

            ShowMultiPopupScreen();
        }

        private void ShowMultiPopupScreen()
        {
            if (_guestBoardLayer != null) RemoveGuestBoardScreen();
            if (_multiLayer == null)
            {
                _multiLayer = new Grid { Background = Theme.Alpha(Colors.Black, 0.72) };
                Panel.SetZIndex(_multiLayer, 90);
                _overlay.Children.Add(_multiLayer);
                _multiScreenKey = "";
                _multiJoinGoButton = null;
            }
            string key = MultiPopupKey();
            if (key != _multiScreenKey)
            {
                _multiScreenKey = key;
                _multiJoinGoButton = null;
                RenderMultiPopup(_multiLayer);
            }
            else
            {
                SyncMultiPopupDynamic();
            }
            UpdateMultiNetModal();
            StartMultiTick();
        }

        private string MultiPopupKey()
        {
            MultiLobbyState s = _multiState;
            if (s == null) return "";
            string phase = s.Phase;
            if (phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired)
                return "create|" + phase + "|" + s.RoomId + "|" + s.ErrorCode;
            if (phase == MultiLobbyState.PhaseJoinInput) return "join.input";
            if (phase == MultiLobbyState.PhaseJoinConnecting) return "join.connecting";
            if (phase == MultiLobbyState.PhaseJoinError) return "join.error|" + s.JoinError;
            return phase;
        }

        private void SyncMultiPopupDynamic()
        {
            if (_multiState == null) return;
            if (_multiJoinGoButton != null)
            {
                Theme.Enable(_multiJoinGoButton,
                    _multiState.Phase == MultiLobbyState.PhaseJoinInput && _multiState.JoinInput.Length >= MultiRules.CodeMin);
            }
        }

        // ────────────────────────────────────────── CREATE / JOIN 작은 팝업

        private void RenderMultiPopup(Grid host)
        {
            host.Children.Clear();
            if (_multiState == null) return;
            string phase = _multiState.Phase;
            bool create = phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired;

            var sp = new StackPanel();
            var top = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ttl = Theme.Txt(create ? "ROOM CODE" : "JOIN", 16, Theme.Dim, true);
            ttl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ttl, 0);
            top.Children.Add(ttl);
            Border x = Theme.Button("×", () =>
            {
                if (_multiState == null) return;
                if (create) _multiState.UiCancelCreate(); else _multiState.UiBackLobby();
            }, Theme.Line, 16);
            x.Width = 36; x.Height = 32; x.Padding = new Thickness(0); x.Margin = new Thickness(0);
            Grid.SetColumn(x, 1);
            top.Children.Add(x);
            sp.Children.Add(top);

            if (create)
            {
                string code = phase == MultiLobbyState.PhaseCreateConnecting ? "····"
                    : phase == MultiLobbyState.PhaseCreateExpired ? "----"
                    : (string.IsNullOrEmpty(_multiState.RoomId) ? "····" : _multiState.RoomId);
                bool waiting = phase == MultiLobbyState.PhaseCreateWaiting;
                var codeTxt = Theme.Num(code, 52, waiting ? Theme.Gold : Theme.Dim, true);
                codeTxt.HorizontalAlignment = HorizontalAlignment.Center;
                codeTxt.Margin = new Thickness(0, 4, 0, 4);
                sp.Children.Add(codeTxt);

                string state = phase == MultiLobbyState.PhaseCreateConnecting ? "연결 중"
                    : phase == MultiLobbyState.PhaseCreateExpired ? "만료" : "대기";
                var stateTxt = Theme.Txt(state, 15, phase == MultiLobbyState.PhaseCreateExpired ? Theme.Red : Theme.Text, true);
                stateTxt.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(stateTxt);

                var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
                if (phase == MultiLobbyState.PhaseCreateExpired)
                {
                    Border again = Theme.BigButton("다시", () => { if (_multiState != null) _multiState.UiCreate(); }, Theme.Gold, 15);
                    again.MinWidth = 120; again.Margin = new Thickness(0, 0, 8, 0);
                    acts.Children.Add(again);
                }
                else
                {
                    Border copy = Theme.BigButton("복사", () =>
                    {
                        if (_multiState == null) return;
                        string rid = _multiState.RoomId ?? "";
                        if (string.IsNullOrEmpty(rid)) return;
                        try { Clipboard.SetText(rid); ShowMultiToast("복사"); } catch { }
                    }, Theme.Gold, 15);
                    copy.MinWidth = 120; copy.Margin = new Thickness(0, 0, 8, 0);
                    if (!waiting || string.IsNullOrEmpty(_multiState.RoomId)) Theme.Enable(copy, false);
                    acts.Children.Add(copy);
                }
                Border cancel = Theme.BigButton("취소", () => { if (_multiState != null) _multiState.UiCancelCreate(); }, Theme.Line, 15);
                cancel.MinWidth = 100;
                acts.Children.Add(cancel);
                sp.Children.Add(acts);
            }
            else
            {
                var input = new TextBox
                {
                    Width = 260, FontSize = 38, FontFamily = Theme.NumFont, FontWeight = FontWeights.Bold,
                    TextAlignment = TextAlignment.Center, MaxLength = MultiRules.CodeMax,
                    CharacterCasing = CharacterCasing.Upper,
                    Background = Theme.PanelBg2, Foreground = Theme.Gold, BorderBrush = Theme.Line, BorderThickness = new Thickness(1.5),
                    CaretBrush = Theme.Gold, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 4, 0, 0),
                    Text = _multiState.JoinInput ?? "",
                    IsEnabled = phase != MultiLobbyState.PhaseJoinConnecting,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                input.TextChanged += (s, e) =>
                {
                    if (_multiState == null) return;
                    string sanitized = MultiRules.SanitizeRoomCode(input.Text);
                    if (input.Text != sanitized)
                    {
                        input.Text = sanitized;
                        input.CaretIndex = sanitized.Length;
                        return;
                    }
                    if (_multiState.Phase == MultiLobbyState.PhaseJoinInput || _multiState.Phase == MultiLobbyState.PhaseJoinError)
                        _multiState.UiJoinInput(sanitized);
                };
                input.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter && _multiState != null && _multiState.Phase == MultiLobbyState.PhaseJoinInput && _multiState.JoinInput.Length >= MultiRules.CodeMin)
                    {
                        _multiState.UiJoin();
                        e.Handled = true;
                    }
                };
                sp.Children.Add(input);

                if (phase == MultiLobbyState.PhaseJoinConnecting)
                {
                    var t = Theme.Txt("접속 중…", 14, Theme.Text, true);
                    t.HorizontalAlignment = HorizontalAlignment.Center;
                    t.Margin = new Thickness(0, 10, 0, 0);
                    sp.Children.Add(t);
                }
                else if (phase == MultiLobbyState.PhaseJoinError && !string.IsNullOrEmpty(_multiState.JoinError))
                {
                    var t = Theme.Txt(_multiState.JoinError, 14, Theme.Red, true);
                    t.HorizontalAlignment = HorizontalAlignment.Center;
                    t.Margin = new Thickness(0, 10, 0, 0);
                    sp.Children.Add(t);
                }

                Border go = Theme.BigButton("참가", () => { if (_multiState != null) _multiState.UiJoin(); }, Theme.Gold, 15);
                go.MinWidth = 180;
                go.HorizontalAlignment = HorizontalAlignment.Center;
                go.Margin = new Thickness(0, 16, 0, 0);
                Theme.Enable(go, phase == MultiLobbyState.PhaseJoinInput && _multiState.JoinInput.Length >= MultiRules.CodeMin);
                _multiJoinGoButton = go;
                sp.Children.Add(go);

                var hint = Theme.Txt("4~6자 · I L O 0 1 제외", 12, Theme.Dim);
                hint.HorizontalAlignment = HorizontalAlignment.Center;
                hint.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(hint);
            }

            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99), BorderBrush = Theme.Gold, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16), Padding = new Thickness(28, 20, 28, 22), MinWidth = 360,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 26, 0.35), Child = sp,
            };
            host.Children.Add(panel);
            BringHoverToFront();
        }

        // ────────────────────────────────────────── 방 화면 → 기존 SCENARIO / DECK 화면 재사용

        private bool IsMultiSetupScreen()
        {
            return _multiState != null
                && (_multiState.Phase == MultiLobbyState.PhaseRoom || _multiState.Phase == MultiLobbyState.PhaseStarting)
                && (_multiState.Role == "host" || _multiState.Role == "guest");
        }

        private void ShowMultiSetupSafe()
        {
            try { ShowMultiGameSetup(); }
            catch (Exception ex)
            {
                try { ShowMultiToast("화면 오류: " + ex.Message); } catch { }
                if (_multiState != null && _multiState.Phase != MultiLobbyState.PhaseTitle) _multiState.UiLeaveRoomToTitle();
            }
        }

        private void ShowMultiDeckSetupSafe()
        {
            try { ShowMultiDeckSetup(); }
            catch (Exception ex)
            {
                try { ShowMultiToast("화면 오류: " + ex.Message); } catch { }
                if (_multiState != null && _multiState.Phase != MultiLobbyState.PhaseTitle) _multiState.UiLeaveRoomToTitle();
            }
        }

        private void HandleMultiSetupEscape()
        {
            if (_multiState == null || !IsMultiSetupScreen()) return;
            string stage = _multiState.Setup != null && !string.IsNullOrEmpty(_multiState.Setup.Stage) ? _multiState.Setup.Stage : "scenario";
            if (_multiState.Role == "host" && stage == "deck") _multiState.SetupStage("scenario");
        }

        private void ShowMultiSetupScreen()
        {
            if (_multiLayer != null)
            {
                try { _overlay.Children.Remove(_multiLayer); } catch { }
                _multiLayer = null;
                _multiScreenKey = "";
                _multiJoinGoButton = null;
            }
            RemoveGuestBoardScreen();
            string stage = _multiState.Setup != null && !string.IsNullOrEmpty(_multiState.Setup.Stage) ? _multiState.Setup.Stage : "scenario";
            if (stage == "deck") ShowDeckSetup(); else ShowGameSetup();
            UpdateMultiNetModal();
            StartMultiTick();
            BringHoverToFront();
        }

        private void SaveMultiSetupScroll()
        {
            try
            {
                if (_multiHeroScroll != null) _multiHeroOffset = _multiHeroScroll.VerticalOffset;
                if (_multiScenScroll != null) _multiScenOffset = _multiScenScroll.VerticalOffset;
                if (_multiModScroll != null) _multiModOffset = _multiModScroll.VerticalOffset;
            }
            catch { }
        }

        private void RestoreMultiSetupScroll()
        {
            RestoreScroll(_multiHeroScroll, _multiHeroOffset);
            RestoreScroll(_multiScenScroll, _multiScenOffset);
            RestoreScroll(_multiModScroll, _multiModOffset);
        }

        private static Difficulty MultiDifficultyOf(string d)
        {
            if (d == "low") return Difficulty.Low;
            if (d == "expert") return Difficulty.Expert;
            if (d == "heroic") return Difficulty.Heroic;
            if (d == "extreme") return Difficulty.Extreme;
            return Difficulty.Normal;
        }

        private static string MultiDiffLabel(string scenarioKey, string d)
        {
            if (d == "low") return scenarioKey == "loki" ? "ROOKIE" : "SKIRMISH";
            if (d == "expert") return "EXPERT";
            if (d == "heroic") return "HEROIC";
            if (d == "extreme") return "EXTREME";
            return "STANDARD";
        }

        // ── 멀티 SCENARIO — 기존 PC SCENARIO 화면과 같은 3패널(영웅 | 시나리오+난이도 | 모듈러)

        private void ShowMultiGameSetup()
        {
            SaveMultiSetupScroll();
            RemoveMenu();
            CardHover.LiveGame = null;
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            if (_progress == null) _progress = Progress.CreateNew();

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            MultiLobbyState s = _multiState;
            if (s == null) return;
            MultiSetup setup = s.Setup;
            MultiCatalog d = s.Catalog ?? new MultiCatalog();
            int seat = s.Seat == 1 ? 1 : 0;
            bool isHost = s.Role == "host";
            string roomId = s.RoomId ?? "";

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border roomTag = Theme.Pill("#" + (string.IsNullOrEmpty(roomId) ? "----" : roomId), Theme.Gold, 13);
            roomTag.Margin = new Thickness(0, 0, 10, 0);
            roomTag.Padding = new Thickness(12, 4, 12, 4);
            Border back = MenuChrome.Back(() => { if (_multiState != null) _multiState.UiLeaveRoom(); });
            Grid bar = MenuChrome.TopBar("SCENARIO", Theme.Gold, roomTag, back);
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            if (setup == null)
            {
                var wait = Theme.Txt("불러오는 중…", 22, Theme.Text, true);
                wait.HorizontalAlignment = HorizontalAlignment.Center;
                wait.VerticalAlignment = VerticalAlignment.Center;
                var waitHost = new Grid();
                waitHost.Children.Add(wait);
                var waitPanel = MenuChrome.Panel(waitHost, new Thickness(0, 12, 0, 0));
                Grid.SetRow(waitPanel, 1);
                root.Children.Add(waitPanel);
                layer.Children.Add(root);
                BringHoverToFront();
                return;
            }

            var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(368) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(368) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // ① 영웅 — 기존 SCENARIO 화면과 같은 2열 컴팩트 카드(각자 자기 영웅만 · P1/P2 태그)
            var heroWrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                Width = (HeroPickCardW + HeroPickGap) * 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top
            };
            string myHero = setup.Seats != null && setup.Seats.Length > seat && setup.Seats[seat] != null ? setup.Seats[seat].HeroKey : "";
            string otherHero = setup.Seats != null && setup.Seats.Length > (1 - seat) && setup.Seats[1 - seat] != null ? setup.Seats[1 - seat].HeroKey : "";
            foreach (MultiHero mh in d.Heroes)
            {
                if (mh == null) continue;
                bool isMine = mh.Key == myHero;
                bool isOther = mh.Key == otherHero;
                if (!mh.Unlocked && !isMine && !isOther) continue;
                heroWrap.Children.Add(MultiHeroPickTile(mh, setup, seat, isMine, isOther));
            }
            var heroScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = heroWrap
            };
            _multiHeroScroll = heroScroll;

            var heroHead = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
            string h0 = setup.Seats[0].HeroKey, h1 = setup.Seats[1].HeroKey;
            Border p1 = Theme.Pill("P1 " + (string.IsNullOrEmpty(h0) ? "—" : HeroKoOf(h0, d)), Theme.Blue, 12);
            p1.Margin = new Thickness(0, 0, 6, 4);
            p1.Padding = new Thickness(10, 3, 10, 3);
            heroHead.Children.Add(p1);
            Border p2 = Theme.Pill("P2 " + (string.IsNullOrEmpty(h1) ? "—" : HeroKoOf(h1, d)), Theme.Red, 12);
            p2.Margin = new Thickness(0, 0, 0, 4);
            p2.Padding = new Thickness(10, 3, 10, 3);
            heroHead.Children.Add(p2);
            bool campFixedMine = setup.Campaign && setup.CampHeroAuto != null && setup.CampHeroAuto.Length > seat && !string.IsNullOrEmpty(setup.CampHeroAuto[seat]);
            if (campFixedMine)
            {
                var keep = Theme.Txt(MultiSetupRules.CampaignKeepLabel, 12, Theme.Gold, true);
                keep.VerticalAlignment = VerticalAlignment.Center;
                keep.Margin = new Thickness(4, 0, 0, 0);
                heroHead.Children.Add(keep);
            }

            var heroGrid = new Grid();
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(heroHead, 0);
            heroGrid.Children.Add(heroHead);
            Grid.SetRow(heroScroll, 1);
            heroGrid.Children.Add(heroScroll);
            var heroPanel = MenuChrome.Panel(heroGrid, new Thickness(0, 0, 12, 0), new Thickness(32, 34, 32, 26));
            Grid.SetColumn(heroPanel, 0);
            body.Children.Add(heroPanel);

            // ② 시나리오 — 난이도(위 고정) + 팩별 빌런 카드(방장만 조작, 게스트는 읽기 전용)
            MultiScenario cur = d.ScenarioOf(setup.ScenarioKey);
            var scenTop = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            if (cur != null && cur.Campaign)
            {
                var campRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                if (isHost)
                {
                    Border campTog = Theme.Button("캠페인", () =>
                    {
                        if (_multiState == null) return;
                        Audio.Play(SoundKind.Click);
                        _multiState.SetupCampaign(!setup.Campaign);
                    }, setup.Campaign ? Theme.Gold : Theme.Line, 13);
                    if (setup.Campaign) campTog.Background = Theme.Alpha(Theme.Gold, 0.20);
                    campRow.Children.Add(campTog);
                }
                else if (setup.Campaign)
                {
                    Border campBadge = Theme.Pill("캠페인", Theme.Gold, 12);
                    campBadge.Margin = new Thickness(0, 0, 6, 0);
                    campRow.Children.Add(campBadge);
                }
                string campText = MultiSetupRules.CampStageText(setup, cur, d);
                if (!string.IsNullOrEmpty(campText))
                {
                    var ct = Theme.Txt(campText, 13, Theme.Gold, true);
                    ct.Margin = new Thickness(4, 0, 0, 0);
                    campRow.Children.Add(ct);
                }
                if (campRow.Children.Count > 0) scenTop.Children.Add(campRow);
            }
            var diffRow = new WrapPanel();
            string lockedD = cur != null && !string.IsNullOrEmpty(cur.VillainExpert) ? cur.VillainExpert : "";
            foreach (string dk in MultiSetupRules.DiffOptions(cur))
            {
                string k = dk;
                bool sel = setup.Difficulty == k;
                bool blocked = !string.IsNullOrEmpty(lockedD) && MultiSetupRules.IsExpertBase(k) != (lockedD == "expert");
                Border b = Theme.BigButton(MultiDiffLabel(setup.ScenarioKey, k), () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupDifficulty(k);
                }, sel ? Theme.Gold : Theme.Line, 15);
                b.MinWidth = DifficultyRules.HasLowHeroic(setup.ScenarioKey) ? 118 : 150;
                b.Margin = new Thickness(0, 0, 8, 6);
                b.Background = sel ? Theme.Alpha(Theme.Gold, 0.22) : Theme.Alpha(Theme.PanelBg, 0.9);
                if (!isHost || blocked) Theme.Enable(b, false);
                diffRow.Children.Add(b);
            }
            if (!string.IsNullOrEmpty(lockedD))
            {
                var note = Theme.Txt("🔒 캠페인 빌런 난이도 고정: " + (lockedD == "expert" ? "EXPERT" : "STANDARD"), 12.5, Theme.Gold);
                note.VerticalAlignment = VerticalAlignment.Center;
                note.Margin = new Thickness(0, 0, 0, 6);
                diffRow.Children.Add(note);
            }
            scenTop.Children.Add(diffRow);

            var scenBody = new StackPanel();
            foreach (string pack in ScenarioPackOrder())
            {
                List<MultiScenario> inPack = d.Scenarios
                    .Where(x => x != null && (x.Pack ?? "") == pack && x.Open && !x.CampDone)
                    .ToList();
                if (inPack.Count == 0) continue;
                scenBody.Children.Add(SectionLabel(PackName(pack)));
                var scenRow = new WrapPanel();
                foreach (MultiScenario item in inPack) scenRow.Children.Add(MultiScenarioPickCard(item, setup, isHost));
                scenBody.Children.Add(scenRow);
            }
            if (scenBody.Children.Count == 0)
            {
                var none = Theme.Txt("열린 시나리오가 없습니다.", 13, Theme.Dim);
                none.Margin = new Thickness(2, 6, 0, 0);
                scenBody.Children.Add(none);
            }
            var rightScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = scenBody
            };
            _multiScenScroll = rightScroll;

            var rightFixed = new Grid();
            rightFixed.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightFixed.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(scenTop, 0);
            rightFixed.Children.Add(scenTop);
            Grid.SetRow(rightScroll, 1);
            rightFixed.Children.Add(rightScroll);
            var scenPanel = MenuChrome.Panel(rightFixed, new Thickness(0, 0, 12, 0));
            Grid.SetColumn(scenPanel, 1);
            body.Children.Add(scenPanel);

            // ③ 모듈러 — 기존 SCENARIO 화면과 같은 대표 카드 타일(2열)
            var modInner = new StackPanel();
            if (cur != null && cur.HasCwMain)
            {
                var cwHead = Theme.Txt("메인 음모", 15, Theme.Blue, true);
                cwHead.Margin = new Thickness(2, 0, 0, 6);
                modInner.Children.Add(cwHead);
                modInner.Children.Add(BuildMultiMainSchemePicker(cur, setup, isHost, 1));
                modInner.Children.Add(BuildMultiMainSchemePicker(cur, setup, isHost, 2));
            }
            var modLabel = Theme.Txt("모듈러", 15, Theme.Blue, true);
            modLabel.Margin = new Thickness(2, cur != null && cur.HasCwMain ? 10 : 0, 0, 10);
            modInner.Children.Add(modLabel);

            if (cur == null)
            {
                var mn = Theme.Txt("시나리오 정보를 불러오지 못했습니다.", 12.5, Theme.Dim);
                mn.Margin = new Thickness(2, 4, 2, 4);
                modInner.Children.Add(mn);
            }
            else if (cur.Fixed != null && cur.Fixed.Count > 0)
            {
                var fixedSp = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
                fixedSp.Children.Add(Theme.Txt("원작 구성대로 고정됩니다", 12.5, Theme.Gold));
                foreach (string mk in cur.Fixed)
                {
                    var nm2 = Theme.Txt("· " + ModuleLabelKo(mk), 12.5, Theme.Text);
                    nm2.Margin = new Thickness(2, 3, 0, 0);
                    fixedSp.Children.Add(nm2);
                }
                modInner.Children.Add(fixedSp);
            }
            else if (cur.NoMods)
            {
                var noneMod = Theme.Txt("모듈러 사용 X", 12.5, Theme.Gold);
                noneMod.Margin = new Thickness(2, 4, 2, 4);
                modInner.Children.Add(noneMod);
            }
            else if (MultiSetupRules.IsMultiMod(cur))
            {
                int need = MultiSetupRules.MultiNeed(cur, 2);
                int have = setup.Modules != null ? setup.Modules.Count : 0;
                var cnt = Theme.Txt("선택 " + have + " / " + need, 12.5, have == need ? Theme.Gold : Theme.Dim, true);
                cnt.Margin = new Thickness(2, 0, 0, 8);
                modInner.Children.Add(cnt);
                var modWrap = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (MultiModule mm in MultiSetupRules.MultiPool(cur, d))
                {
                    MultiModule m = mm;
                    bool sel = setup.Modules != null && setup.Modules.Contains(m.Key);
                    modWrap.Children.Add(MultiModuleTile(m, sel, false, isHost, () =>
                    {
                        if (_multiState == null) return;
                        Audio.Play(SoundKind.Click);
                        _multiState.SetupModToggle(m.Key);
                    }));
                }
                modInner.Children.Add(modWrap);
            }
            else
            {
                var modWrap = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (MultiModule mm in MultiSetupRules.ModulesFor(cur, d))
                {
                    MultiModule m = mm;
                    bool sel = setup.Module == m.Key;
                    bool rec = m.Key == cur.Recommend;
                    modWrap.Children.Add(MultiModuleTile(m, sel, rec, isHost, () =>
                    {
                        if (_multiState == null) return;
                        Audio.Play(SoundKind.Click);
                        _multiState.SetupModule(m.Key);
                    }));
                }
                modInner.Children.Add(modWrap);
            }
            var modScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = modInner
            };
            _multiModScroll = modScroll;
            var modPanel = MenuChrome.Panel(modScroll, null, new Thickness(32, 34, 32, 26));
            Grid.SetColumn(modPanel, 2);
            body.Children.Add(modPanel);

            // ── 발걸음 — 우하단: 2P [준비], 1P [다음 →](2P 준비 완료 시 활성)
            var foot = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            if (cur != null && MultiSetupRules.IsMutGen(cur))
                foot.Children.Add(BuildMultiRoleRow(setup, cur, seat));

            var footRow = new Grid();
            footRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel seats = BuildMultiSeatStrip();
            seats.HorizontalAlignment = HorizontalAlignment.Left;
            seats.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(seats, 0);
            footRow.Children.Add(seats);
            Border act = BuildMultiScenarioActionButton(setup, d, isHost, seat);
            act.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(act, 2);
            footRow.Children.Add(act);
            foot.Children.Add(footRow);

            Grid.SetRow(foot, 2);
            root.Children.Add(foot);

            layer.Children.Add(root);
            BringHoverToFront();
            RestoreMultiSetupScroll();
        }

        private UIElement MultiHeroPickTile(MultiHero hero, MultiSetup setup, int seat, bool isMine, bool isOther)
        {
            HeroDeckInfo hd = CardDatabase.HeroDeck(hero.Key);
            string cardCode = hd != null && !string.IsNullOrEmpty(hd.Hero) ? hd.Hero : hero.Key;
            bool campAuto = setup.CampHeroAuto != null
                && ((setup.CampHeroAuto.Length > 0 && setup.CampHeroAuto[0] == hero.Key)
                    || (setup.CampHeroAuto.Length > 1 && setup.CampHeroAuto[1] == hero.Key));
            int owner = setup.Seats[0] != null && setup.Seats[0].HeroKey == hero.Key ? 0
                : (setup.Seats[1] != null && setup.Seats[1].HeroKey == hero.Key ? 1 : -1);
            bool sel = owner == seat;
            bool canPick = hero.Unlocked && !campAuto && owner < 0;

            CardView cv = new CardView(new Card(CardDatabase.Get(cardCode)), HeroPickCardW, false, true, CardCrop.Hand)
            {
                OverlayZoom = true,
                VerticalAlignment = VerticalAlignment.Top
            };
            cv.Hovered += v =>
            {
                CardHover.CurrentForm = null;
                CardHover.InGame = false;
                if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(cardCode)), cv);
            };
            cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };

            var cell = new Grid
            {
                Width = HeroPickCardW,
                Height = cv.Height,
                Margin = new Thickness(HeroPickGap / 2),
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = canPick ? Cursors.Hand : Cursors.Arrow,
                Background = Brushes.Transparent
            };
            cell.Children.Add(cv);

            if (sel)
            {
                cell.Children.Add(new Border
                {
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(2.5),
                    CornerRadius = new CornerRadius(7),
                    Background = Theme.Alpha(Theme.Gold, 0.10),
                    IsHitTestVisible = false,
                    Effect = Theme.Glow(Theme.Gold, 16, 0.5)
                });
            }
            if (owner >= 0)
            {
                cell.Children.Add(new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.86),
                    BorderBrush = owner == 0 ? Theme.Blue : Theme.Red,
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(5, 0, 5, 1),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(3),
                    IsHitTestVisible = false,
                    Child = Theme.Num(owner == 0 ? "P1" : "P2", 10.5, owner == 0 ? Theme.Blue : Theme.Red)
                });
            }
            if (campAuto)
            {
                cell.Children.Add(new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.72),
                    CornerRadius = new CornerRadius(7),
                    IsHitTestVisible = false,
                    Child = Theme.Txt("고정", 11, Theme.Dim, true)
                });
            }
            else if (!hero.Unlocked)
            {
                cell.Children.Add(new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.72),
                    CornerRadius = new CornerRadius(7),
                    IsHitTestVisible = false,
                    Child = Theme.Txt("잠김", 11, Theme.Dim, true)
                });
            }
            if (canPick)
            {
                string key = hero.Key;
                cell.MouseLeftButtonUp += (s, e) =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupHero(key);
                    e.Handled = true;
                };
            }
            return cell;
        }

        private UIElement MultiModuleTile(MultiModule m, bool sel, bool recommended, bool enabled, Action onClick)
        {
            ModuleInfo mi = null;
            try { mi = CardDatabase.Module(m.Key); } catch { }
            string code = RepresentativeCardCode(mi);
            var sp = new StackPanel { Width = ModuleCardW };
            if (!string.IsNullOrEmpty(code))
            {
                var box = new Grid
                {
                    Width = ModuleCardW,
                    Height = ModuleCardH,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ClipToBounds = true,
                    Background = Brushes.Transparent
                };
                var cv = new CardView(new Card(CardDatabase.Get(code)), ModuleCardW, false, true, CardCrop.Full)
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    OverlayZoom = true
                };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = null;
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(code)), cv);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                box.Children.Add(cv);
                sp.Children.Add(box);
            }
            var name = Theme.Txt(m.Ko, 12.5, sel ? Theme.Gold : Theme.Text, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.TextAlignment = TextAlignment.Center;
            name.TextWrapping = TextWrapping.Wrap;
            name.Margin = new Thickness(0, 6, 0, 0);
            sp.Children.Add(name);
            if (recommended)
            {
                var star = Theme.Pill("추천", Theme.Gold, 11);
                star.HorizontalAlignment = HorizontalAlignment.Center;
                star.Margin = new Thickness(0, 4, 0, 0);
                sp.Children.Add(star);
            }
            var b = new Border
            {
                Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                BorderBrush = sel ? Theme.Gold : Theme.Line,
                BorderThickness = new Thickness(sel ? 2.5 : 1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6),
                Margin = new Thickness(3, 3, 3, 3),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = enabled ? Cursors.Hand : Cursors.Arrow,
                Child = sp
            };
            if (!enabled) b.Opacity = sel ? 0.95 : 0.55;
            if (enabled)
            {
                b.MouseLeftButtonUp += (s, e) =>
                {
                    if (onClick != null) onClick();
                    e.Handled = true;
                };
            }
            return b;
        }

        private Border MultiScenarioPickCard(MultiScenario item, MultiSetup setup, bool isHost)
        {
            ScenarioInfo sc = null;
            try { sc = CardDatabase.Scenario(item.Key); } catch { }
            bool sel = setup.ScenarioKey == item.Key;
            Difficulty cardDiff = MultiDifficultyOf(setup.Difficulty);
            string code = sc != null ? sc.Villains(cardDiff).FirstOrDefault() : null;
            CardDef def = !string.IsNullOrEmpty(code) && CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code) : null;

            var sp = new StackPanel();
            if (def != null)
            {
                var cv = new CardView(new Card(def), 186, false, true, CardCrop.Villain) { OverlayZoom = true };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = null;
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(def), cv);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                sp.Children.Add(cv);
            }
            var nameRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 1) };
            var nameTxt = Theme.Txt(item.Ko, 13.5, sel ? Theme.Gold : Theme.Text, true);
            nameTxt.VerticalAlignment = VerticalAlignment.Center;
            nameRow.Children.Add(nameTxt);
            sp.Children.Add(nameRow);

            var b = new Border
            {
                Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg, 0.9),
                BorderBrush = sel ? Theme.Gold : Theme.Line,
                BorderThickness = new Thickness(sel ? 3 : 1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 12, 12),
                Cursor = isHost ? Cursors.Hand : Cursors.Arrow,
                Child = sp
            };
            if (isHost)
            {
                string key = item.Key;
                b.MouseLeftButtonUp += (s2, e) =>
                {
                    if (_multiState == null) return;
                    if (!sel)
                    {
                        Audio.Play(SoundKind.Click);
                        _multiState.SetupScenario(key);
                    }
                    e.Handled = true;
                };
            }
            return b;
        }

        private UIElement BuildMultiMainSchemePicker(MultiScenario cur, MultiSetup setup, bool isHost, int stage)
        {
            List<MultiCwOption> list = stage == 1 ? cur.CwStage1 : cur.CwStage2;
            string curCode = stage == 1 ? setup.MainScheme1 : setup.MainScheme2;
            var sp = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
            var lbl = Theme.Txt(stage == 1 ? "1단계" : "2단계", 12, Theme.Dim, true);
            lbl.Margin = new Thickness(2, 0, 0, 4);
            sp.Children.Add(lbl);
            var wrap = new WrapPanel();
            foreach (MultiCwOption o in list)
            {
                string code = o.Code;
                bool sel = curCode == code;
                Border b = Theme.Button(CardLabelKo(code), () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupMainScheme(stage, code);
                }, sel ? Theme.Gold : Theme.Line, 12);
                b.Margin = new Thickness(0, 0, 6, 6);
                if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                if (!isHost) Theme.Enable(b, false);
                wrap.Children.Add(b);
            }
            sp.Children.Add(wrap);
            return sp;
        }

        private Border BuildMultiScenarioActionButton(MultiSetup setup, MultiCatalog d, bool isHost, int seat)
        {
            if (isHost)
            {
                bool canNext = _multiState != null && _multiState.Phase == MultiLobbyState.PhaseRoom
                    && setup.Seats != null && setup.Seats.Length > 1 && setup.Seats[1].Ready
                    && MultiSetupRules.CanProceedScenario(setup, d);
                Border next = Theme.Button("다음 →", () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupStage("deck");
                }, Theme.Gold, 22);
                next.MinWidth = 260;
                next.Padding = new Thickness(30, 14, 30, 14);
                next.CornerRadius = new CornerRadius(11);
                next.Margin = new Thickness(0);
                Theme.Enable(next, canNext);
                return next;
            }
            bool ready = setup.Seats != null && setup.Seats.Length > 1 && setup.Seats[1].Ready;
            bool canPress = _multiState != null && _multiState.Phase == MultiLobbyState.PhaseRoom
                && setup.Seats != null && setup.Seats.Length > 1 && !string.IsNullOrEmpty(setup.Seats[1].HeroKey);
            Border rb = Theme.Button(ready ? "준비 취소" : "준비", () =>
            {
                if (_multiState == null) return;
                Audio.Play(SoundKind.Click);
                _multiState.SetupReady(!ready);
            }, ready ? Theme.Gold : Theme.Blue, 22);
            rb.MinWidth = 260;
            rb.Padding = new Thickness(30, 14, 30, 14);
            rb.CornerRadius = new CornerRadius(11);
            rb.Margin = new Thickness(0);
            if (ready && canPress) rb.Background = Theme.Alpha(Theme.Gold, 0.20);
            Theme.Enable(rb, canPress);
            return rb;
        }

        // ── 멀티 DECK — 기존 PC 덱 선택 화면 재사용(자기 덱만 선택)

        private void ShowMultiDeckSetup()
        {
            RemoveMenu();
            CardHover.LiveGame = null;
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            if (_progress == null) _progress = Progress.CreateNew();

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            MultiLobbyState s = _multiState;
            if (s == null) return;
            MultiSetup setup = s.Setup;
            MultiCatalog d = s.Catalog ?? new MultiCatalog();
            int seat = s.Seat == 1 ? 1 : 0;
            bool isHost = s.Role == "host";
            string roomId = s.RoomId ?? "";

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border roomTag = Theme.Pill("#" + (string.IsNullOrEmpty(roomId) ? "----" : roomId), Theme.Gold, 13);
            roomTag.Margin = new Thickness(0, 0, 10, 0);
            roomTag.Padding = new Thickness(12, 4, 12, 4);
            var barRight = new List<UIElement>();
            barRight.Add(roomTag);
            if (isHost) barRight.Add(MenuChrome.Back(() => { if (_multiState != null) _multiState.SetupStage("scenario"); }));
            Grid bar = MenuChrome.TopBar("덱 선택", Theme.Gold, barRight.ToArray());
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            if (setup == null)
            {
                var wait = Theme.Txt("불러오는 중…", 22, Theme.Text, true);
                wait.HorizontalAlignment = HorizontalAlignment.Center;
                wait.VerticalAlignment = VerticalAlignment.Center;
                var waitHost = new Grid();
                waitHost.Children.Add(wait);
                var waitPanel = MenuChrome.Panel(waitHost, new Thickness(0, 12, 0, 0));
                Grid.SetRow(waitPanel, 1);
                root.Children.Add(waitPanel);
                layer.Children.Add(root);
                BringHoverToFront();
                return;
            }

            string myHeroKey = setup.Seats != null && setup.Seats.Length > seat && setup.Seats[seat] != null ? setup.Seats[seat].HeroKey : "";
            HeroDeckInfo hero = CardDatabase.HeroDeck(myHeroKey);

            var bodyInner = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 8) };
            head.Children.Add(Theme.Num(seat == 0 ? "1P" : "2P", 15, Theme.Gold));
            var nm = Theme.Txt("  " + (hero != null ? hero.Ko : (myHeroKey ?? "")), 15, Theme.Text, true);
            nm.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(nm);
            bool campFixedMine = setup.Campaign && setup.CampHeroAuto != null && setup.CampHeroAuto.Length > seat && !string.IsNullOrEmpty(setup.CampHeroAuto[seat]);
            if (campFixedMine)
            {
                var keep = Theme.Txt("  " + MultiSetupRules.CampaignKeepLabel, 12.5, Theme.Gold, true);
                keep.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(keep);
            }
            bodyInner.Children.Add(head);

            if (hero == null)
            {
                var noneHero = Theme.Txt("영웅을 먼저 선택하세요.", 13, Theme.Dim);
                noneHero.Margin = new Thickness(2, 4, 0, 0);
                bodyInner.Children.Add(noneHero);
            }
            else
            {
                var deckRow = new WrapPanel();
                string picked = setup.Seats[seat].DeckPath ?? "";
                List<SavedDeck> saved = DeckStore.List()
                    .Where(x => x != null && x.Deck != null && x.Deck.HeroKey == myHeroKey)
                    .ToList();
                foreach (SavedDeck sd in saved)
                {
                    SavedDeck dk = sd;
                    bool sel = picked == (dk.Path ?? "");
                    deckRow.Children.Add(DeckChoiceCard(hero, string.IsNullOrWhiteSpace(dk.Name) ? "내 덱" : dk.Name, dk.Deck, dk.Total, sel, () =>
                    {
                        if (_multiState == null) return;
                        Audio.Play(SoundKind.Click);
                        _multiState.SetupDeck(dk.Path ?? "");
                    }));
                }
                int total = CardDatabase.DeckCards(hero.Deck).Count;
                bool recSel = string.IsNullOrEmpty(picked);
                deckRow.Children.Add(DeckChoiceCard(hero, "추천 기본 덱", null, total, recSel, () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupDeck("");
                }));
                bodyInner.Children.Add(deckRow);
            }

            var bodyScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = bodyInner
            };
            var bodyPanel = MenuChrome.Panel(bodyScroll, new Thickness(0, 12, 0, 0));
            Grid.SetRow(bodyPanel, 1);
            root.Children.Add(bodyPanel);

            var foot = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel seats = BuildMultiSeatStrip();
            seats.HorizontalAlignment = HorizontalAlignment.Left;
            seats.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(seats, 0);
            foot.Children.Add(seats);
            Border act = BuildMultiDeckActionButton(setup, d, isHost, seat);
            act.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(act, 2);
            foot.Children.Add(act);
            Grid.SetRow(foot, 2);
            root.Children.Add(foot);

            layer.Children.Add(root);
            BringHoverToFront();
        }

        private Border BuildMultiDeckActionButton(MultiSetup setup, MultiCatalog d, bool isHost, int seat)
        {
            if (isHost)
            {
                bool canStart = _multiState != null && _multiState.Phase == MultiLobbyState.PhaseRoom && MultiSetupRules.CanStart(setup, d);
                Border start = Theme.Button("게임 시작", () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.UiStart();
                }, Theme.Gold, 22);
                start.MinWidth = 260;
                start.Padding = new Thickness(30, 14, 30, 14);
                start.CornerRadius = new CornerRadius(11);
                start.Margin = new Thickness(0);
                Theme.Enable(start, canStart);
                return start;
            }
            bool ready = setup.Seats != null && setup.Seats.Length > 1 && setup.Seats[1].Ready;
            bool canPress = _multiState != null && _multiState.Phase == MultiLobbyState.PhaseRoom
                && setup.Seats != null && setup.Seats.Length > 1 && !string.IsNullOrEmpty(setup.Seats[1].HeroKey);
            Border rb = Theme.Button(ready ? "준비 취소" : "준비", () =>
            {
                if (_multiState == null) return;
                Audio.Play(SoundKind.Click);
                _multiState.SetupReady(!ready);
            }, ready ? Theme.Gold : Theme.Blue, 22);
            rb.MinWidth = 260;
            rb.Padding = new Thickness(30, 14, 30, 14);
            rb.CornerRadius = new CornerRadius(11);
            rb.Margin = new Thickness(0);
            if (ready && canPress) rb.Background = Theme.Alpha(Theme.Gold, 0.20);
            Theme.Enable(rb, canPress);
            return rb;
        }

        // ────────────────────────────────────────── 좌석 표시 (P1 / P2 · ✓ ○ ✕ —)

        private StackPanel BuildMultiSeatStrip()
        {
            var strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            MultiSetup setup = _multiState.Setup;
            bool p2Occupied = false, p2Connected = false, p2Ready = false;
            if (_multiState.Seats != null && _multiState.Seats.Count > 1)
            {
                MultiSeatInfo s1 = _multiState.Seats[1];
                p2Occupied = s1.Occupied;
                p2Connected = s1.Connected;
            }
            if (setup != null) p2Ready = setup.Seats[1].Ready;
            string p2Text;
            Brush p2Brush;
            if (!p2Occupied) { p2Text = "P2 —"; p2Brush = Theme.Dim; }
            else if (!p2Connected) { p2Text = "P2 ✕"; p2Brush = Theme.Red; }
            else if (p2Ready) { p2Text = "P2 ✓"; p2Brush = Theme.Green; }
            else { p2Text = "P2 ○"; p2Brush = Theme.Gold; }

            Border p1 = Theme.Pill("P1 ✓", Theme.Green, 15);
            p1.Margin = new Thickness(0, 0, 8, 0);
            p1.Padding = new Thickness(12, 4, 12, 4);
            strip.Children.Add(p1);
            Border p2 = Theme.Pill(p2Text, p2Brush, 15);
            p2.Margin = new Thickness(0);
            p2.Padding = new Thickness(12, 4, 12, 4);
            strip.Children.Add(p2);
            return strip;
        }

        private static string CardLabelKo(string code)
        {
            try
            {
                CardDef def = CardDatabase.Get(code);
                if (def != null && !string.IsNullOrEmpty(def.Ko)) return def.Ko;
            }
            catch { }
            return code;
        }

        private static string ModuleLabelKo(string key)
        {
            try
            {
                ModuleInfo m = CardDatabase.Module(key);
                if (m != null && !string.IsNullOrEmpty(m.Ko)) return m.Ko;
            }
            catch { }
            return key;
        }

        private static string HeroKoOf(string key, MultiCatalog d)
        {
            if (d == null || string.IsNullOrEmpty(key)) return "";
            MultiHero h = d.HeroOf(key);
            return h != null ? h.Ko : key;
        }

        private UIElement BuildMultiRoleRow(MultiSetup setup, MultiScenario sc, int seat)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Theme.Txt("역할", 13, Theme.Dim, true));
            string turnText = setup.RoleTurn == 0 ? "P1 차례" : (setup.RoleTurn == 1 ? "P2 차례" : "고정");
            var tt = Theme.Txt(turnText, 12.5, Theme.Gold, true);
            tt.Margin = new Thickness(8, 0, 0, 0);
            head.Children.Add(tt);
            sp.Children.Add(head);
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < MultiRoleKeys.Length; i++)
            {
                string key = MultiRoleKeys[i];
                string label = MultiRoleKo[i];
                int who = setup.Seats[0].Role == key ? 0 : (setup.Seats[1].Role == key ? 1 : -1);
                bool locked = who >= 0 ? who != seat : setup.RoleTurn != seat;
                bool mine = who == seat;
                Border b = Theme.Button(label + (who == 0 ? "  P1" : (who == 1 ? "  P2" : "")), () =>
                {
                    if (_multiState == null) return;
                    Audio.Play(SoundKind.Click);
                    _multiState.SetupRole(key);
                }, mine ? Theme.Gold : Theme.Line, 13);
                b.Margin = new Thickness(0, 0, 6, 0);
                if (mine) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                if (locked) Theme.Enable(b, false);
                row.Children.Add(b);
            }
            sp.Children.Add(row);
            return sp;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  네트 모달 · 토스트 (어떤 화면 위에도)
        // ══════════════════════════════════════════════════════════════════════

        private void ShowMultiToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            _multiToastMessage = msg;
            _multiToastUntil = DateTime.UtcNow.AddMilliseconds(2200);
            UpdateMultiNetModal();
        }

        private void UpdateMultiNetModal()
        {
            if (_multiModalLayer == null)
            {
                _multiModalLayer = new Grid { Background = null, IsHitTestVisible = false };
                Panel.SetZIndex(_multiModalLayer, 100);
                _overlay.Children.Add(_multiModalLayer);
            }
            _multiModalLayer.Children.Clear();
            _multiNetCountdown = null;

            MultiModal modal = _multiState != null ? _multiState.CurrentModal() : null;
            if (modal != null && !string.IsNullOrEmpty(modal.Kind))
            {
                Grid dim = BuildMultiNetModal(modal);
                if (dim != null)
                {
                    dim.IsHitTestVisible = true;
                    _multiModalLayer.Children.Add(dim);
                }
            }
            if (!string.IsNullOrEmpty(_multiToastMessage) && DateTime.UtcNow <= _multiToastUntil)
            {
                var tb = Theme.Txt(_multiToastMessage, 15, Theme.Text, true);
                var toast = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.92), BorderBrush = Theme.Gold, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 7, 14, 7),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 34), IsHitTestVisible = false, Child = tb,
                };
                _multiModalLayer.Children.Add(toast);
            }
            BringHoverToFront();
        }

        private Grid BuildMultiNetModal(MultiModal modal)
        {
            var dim = new Grid { Background = Theme.Alpha(Colors.Black, 0.72) };
            var sp = new StackPanel();
            string title = "";
            string titleBrushKey = "";
            UIElement valEl = null;
            var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };

            void AddAct(string label, Action onClick, Brush accent)
            {
                Border b = Theme.BigButton(label, onClick, accent);
                b.MinWidth = 130;
                b.Margin = new Thickness(4, 0, 4, 0);
                acts.Children.Add(b);
            }

            string k = modal.Kind;
            bool camp = _multiState != null && _multiState.IsCampaignMode();
            string restartLabel = MultiSetupRules.RestartLabel(camp);
            if (k == "versionMismatch")
            {
                title = "버전 불일치";
                var v1 = new StackPanel();
                v1.Children.Add(MultiModalRow("내 버전", "v" + (string.IsNullOrEmpty(modal.Mine) ? AppVersion.Display : modal.Mine)));
                if (!string.IsNullOrEmpty(modal.Theirs)) v1.Children.Add(MultiModalRow("상대 버전", "v" + modal.Theirs));
                valEl = v1;
                AddAct("확인", () => { _multiState.UiModalClose(); }, Theme.Gold);
            }
            else if (k == "restartAsked")
            {
                title = restartLabel;
                AddAct("동의", () => { _multiState.AcceptRestart(); }, Theme.Gold);
                AddAct("거절", () => { _multiState.DeclineRestart(); }, Theme.Line);
            }
            else if (k == "restartMine")
            {
                title = restartLabel;
                var wait = Theme.Txt("대기", 20, Theme.Dim, true);
                wait.HorizontalAlignment = HorizontalAlignment.Center;
                valEl = wait;
                AddAct("취소", () => { _multiState.CancelRestart(); }, Theme.Line);
            }
            else if (k == "peerOfflineGrace")
            {
                title = "상대 연결 끊김";
                var cd = Theme.Num(MultiMmss(_multiState.GraceRemaining()), 34, Theme.Gold, true);
                cd.HorizontalAlignment = HorizontalAlignment.Center;
                _multiNetCountdown = cd;
                valEl = cd;
                // 6단계 — 캠페인 진행 중 상대 이탈: 대기 / 방 나가기 분리
                if (camp)
                {
                    AddAct("대기", () => { _multiState.HandleNetAction("wait"); }, Theme.Line);
                    AddAct("방 나가기", () => { _multiState.HandleNetAction("leave"); }, Theme.Line);
                }
                else AddAct("나가기", () => { _multiState.HandleNetAction("leave"); }, Theme.Line);
            }
            else if (k == "peerGone")
            {
                title = "상대 나감";
                titleBrushKey = "red";
                if (camp)
                {
                    AddAct("대기", () => { _multiState.HandleNetAction("wait"); }, Theme.Line);
                    AddAct("방 나가기", () => { _multiState.HandleNetAction("leave"); }, Theme.Line);
                }
                else AddAct("방 나가기", () => { _multiState.HandleNetAction("leave"); }, Theme.Gold);
            }
            else if (k == "reconnecting")
            {
                // 6단계 — 캠페인 진행 중 끊김: '캠페인 복구 중' + 대기 / 방 나가기
                title = camp ? "캠페인 복구 중" : "재접속 중";
                var dots = Theme.Txt("…", 26, Theme.Dim, true);
                dots.HorizontalAlignment = HorizontalAlignment.Center;
                valEl = dots;
                if (camp)
                {
                    AddAct("대기", () => { _multiState.HandleNetAction("wait"); }, Theme.Gold);
                    AddAct("방 나가기", () => { _multiState.HandleNetAction("leave"); }, Theme.Line);
                }
                else AddAct("취소", () => { _multiState.HandleNetAction("cancelConnect"); }, Theme.Line);
            }
            else if (k == "replay")
            {
                title = "복구 중";
                var big = Theme.Num(modal.Done + " / " + modal.Total, 30, Theme.Text, true);
                big.HorizontalAlignment = HorizontalAlignment.Center;
                valEl = big;
            }
            else if (k == "replayFail")
            {
                title = "복구 실패";
                titleBrushKey = "red";
                AddAct("확인", () => { _multiState.HandleNetAction("close"); }, Theme.Gold);
            }
            else if (k == "replaced")
            {
                title = "다른 연결";
                titleBrushKey = "red";
                AddAct("확인", () => { _multiState.HandleNetAction("leave"); }, Theme.Gold);
            }

            Brush titleBrush = titleBrushKey == "red" ? Theme.Red : Theme.Gold;
            var t = Theme.Txt(title, 24, titleBrush, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            if (valEl != null)
            {
                if (valEl is FrameworkElement fe) fe.Margin = new Thickness(0, 12, 0, 0);
                sp.Children.Add(valEl);
            }
            if (acts.Children.Count > 0) sp.Children.Add(acts);

            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99), BorderBrush = titleBrush, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16), Padding = new Thickness(30, 24, 30, 24),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(titleBrush, 26, 0.35), Child = sp,
            };
            dim.Children.Add(panel);
            return dim;
        }

        private static UIElement MultiModalRow(string label, string value)
        {
            var row = new Grid { Width = 260, Margin = new Thickness(0, 4, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = Theme.Txt(label, 14, Theme.Dim);
            Grid.SetColumn(l, 0);
            row.Children.Add(l);
            var v = Theme.Num(value, 16, Theme.Text, true);
            v.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(v, 1);
            row.Children.Add(v);
            return row;
        }

        private static string MultiMmss(int sec)
        {
            sec = Math.Max(0, sec);
            return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        }

        // ══════════════════════════════════════════════════════════════════════
        //  타이머 · 키
        // ══════════════════════════════════════════════════════════════════════

        private void OnMultiTick(object sender, EventArgs e)
        {
            if (_multiState == null) return;
            if (_multiNetCountdown != null)
            {
                MultiModal m = _multiState.CurrentModal();
                if (m != null && m.Kind == "peerOfflineGrace") _multiNetCountdown.Text = MultiMmss(_multiState.GraceRemaining());
            }
            if (_guestBoardLayer != null) OnGuestBoardTick();
            if (!string.IsNullOrEmpty(_multiToastMessage) && DateTime.UtcNow > _multiToastUntil)
            {
                _multiToastMessage = "";
                _multiToastUntil = DateTime.MinValue;
                UpdateMultiNetModal();
            }
        }

        /// <summary>멀티 화면(팝업·게스트 보드)에서의 Esc / Tab — MainWindow.OnKey 에서 먼저 부른다.</summary>
        private bool OnMultiKey(KeyEventArgs e)
        {
            if (_multiState == null) return false;
            if (_guestBoardLayer != null)
            {
                if (e.Key == Key.Tab)
                {
                    bool back = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                    if (_multiState.SwitchMat(back ? -1 : 1)) { e.Handled = true; return true; }
                    return false;
                }
                if (e.Key == Key.Escape)
                {
                    MultiModal modal = _multiState.CurrentModal();
                    if (modal != null && (modal.Kind == "replayFail" || modal.Kind == "versionMismatch")) _multiState.HandleNetAction("close");
                    else if (_multiState.Overlay != null && _multiState.Overlay.HelpHelperTurn) { /* 지원 중에는 취소 키 없음 */ }
                    e.Handled = true;
                    return true;
                }
                return false;
            }
            if (_multiLayer != null)
            {
                if (e.Key != Key.Escape) return false;
                MultiModal modal = _multiState.CurrentModal();
                if (modal != null && modal.Kind == "versionMismatch") { _multiState.UiModalClose(); e.Handled = true; return true; }
                string phase = _multiState.Phase;
                if (phase == MultiLobbyState.PhaseJoinInput || phase == MultiLobbyState.PhaseJoinError || phase == MultiLobbyState.PhaseJoinConnecting) _multiState.UiBackLobby();
                else if (phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired) _multiState.UiCancelCreate();
                else if (phase == MultiLobbyState.PhaseLobbyMenu) _multiState.UiBackTitle();
                e.Handled = true;
                return true;
            }
            return false;
        }
    }
}
