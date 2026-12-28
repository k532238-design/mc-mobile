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
    /// 멀티모드 PC WPF 게스트(M-2) — 타이틀 MULTI → CREATE/JOIN · 방 화면 · 네트 모달(버전 불일치/재접속/대체됨/복구).
    ///  · 기존 PC 토큰(Theme·MenuChrome·CardView)만 그대로 쓴다 — 새 디자인 언어를 만들지 않는다.
    ///  · 순수 상태 기계(MultiLobbyState)와 릴레이 클라이언트(RelayWsClient)는 Multi/ 의 별 파일.
    ///  · 화면은 상태가 바뀔 때마다(Changed) 다시 그린다(모바일 render 와 같은 방식).
    /// </summary>
    public sealed partial class MainWindow
    {
        // ── 런타임
        private MultiLobbyState _multiState;
        private RelayWsClient _multiClient;
        private bool _multiRuntimeReady;
        private bool _multiSuppressRender;

        // ── 레이어 ( _overlay 안 · hover 9000 아래)
        private Grid _multiLayer;         // 로비 · 방 화면
        private Grid _multiModalLayer;    // 버전 불일치 · 재접속 · 재시작 · 복구 · 토스트 (게스트 보드 위에도)

        // ── 토스트
        private string _multiToastMessage = "";
        private DateTime _multiToastUntil = DateTime.MinValue;

        // ── 타이머 · 동적 텍스트
        private DispatcherTimer _multiTick;
        private TextBlock _multiNetCountdown;

        // ── 화면 다시 그리기 키 — 같은 화면이면 입력칸 포커스를 잃지 않게 동적 부분만 맞춘다
        private string _multiScreenKey = "";
        private Border _multiJoinGoButton;

        // ── 로비 입력 상태
        private const string DefaultMultiRelayUrl = "wss://marvel-champions-relay.onrender.com/ws";
        private bool _multiRelayEdit;
        private string _multiRelayUrl = DefaultMultiRelayUrl;
        private string _multiRelayDraft = "";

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

        private void SaveMultiRelayUrl(string url)
        {
            try { File.WriteAllText(MultiRelayConfigPath(), url ?? ""); } catch { }
        }

        /// <summary>타이틀 MULTI 클릭 — 타이틀 메뉴를 걷고 멀티 로비를 연다.</summary>
        private void OnTitleMulti()
        {
            EnsureMultiRuntime();
            RemoveMenu();
            CardHover.LiveGame = null;
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            _multiRelayEdit = false;
            _multiState.OpenMultiFromMenu("");
        }

        /// <summary>메인 메뉴로 돌아갈 때(ShowMainMenu 후킹) 멀티 레이어를 걷는다.</summary>
        private void CloseMultiUiForMainMenu()
        {
            if (!_multiRuntimeReady || _multiState == null) return;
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
        }

        private void RemoveMultiScreenLayers()
        {
            if (_multiLayer != null) { try { _overlay.Children.Remove(_multiLayer); } catch { } _multiLayer = null; }
            RemoveGuestBoardScreen();
            if (_multiModalLayer != null) { _multiModalLayer.Children.Clear(); }
            _multiNetCountdown = null;
            _multiScreenKey = "";
            _multiJoinGoButton = null;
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
            if (phase == MultiLobbyState.PhaseTitle)
            {
                bool wasOpen = _multiLayer != null || _guestBoardLayer != null;
                RemoveMultiScreenLayers();
                StopMultiTick();
                if (wasOpen) ShowMainMenu();
                return;
            }
            if (phase == MultiLobbyState.PhasePlaying || phase == MultiLobbyState.PhaseEnded)
            {
                ShowGuestBoardScreen();
                UpdateMultiNetModal();
                StartMultiTick();
                return;
            }
            ShowMultiMenuScreen();
        }

        private void ShowMultiMenuScreen()
        {
            RemoveGuestBoardScreen();
            if (_multiLayer == null)
            {
                _multiLayer = new Grid { Background = Theme.Bg };
                Panel.SetZIndex(_multiLayer, 60);
                _overlay.Children.Add(_multiLayer);
                _multiScreenKey = "";
            }
            string key = MultiScreenKey();
            if (key != _multiScreenKey)
            {
                _multiScreenKey = key;
                _multiJoinGoButton = null;
                RenderMultiScreen(_multiLayer);
            }
            else
            {
                SyncMultiDynamic();
            }
            UpdateMultiNetModal();
            StartMultiTick();
        }

        private string MultiSeatSig()
        {
            if (_multiState == null || _multiState.Seats == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (MultiSeatInfo s in _multiState.Seats) sb.Append(s.Seat).Append(s.Connected ? "1" : "0").Append(s.Occupied ? "1" : "0");
            return sb.ToString();
        }

        /// <summary>지금 상태를 그대로 그리면 되는지 가르는 키 — 값이 바뀔 때만 화면을 다시 만든다.</summary>
        private string MultiScreenKey()
        {
            MultiLobbyState s = _multiState;
            if (s == null) return "";
            string phase = s.Phase;
            if (phase == MultiLobbyState.PhaseLobbyMenu) return "menu|" + (_multiRelayEdit ? 1 : 0) + "|" + (_multiRelayUrl ?? "");
            if (phase == MultiLobbyState.PhaseJoinInput) return "join.input";
            if (phase == MultiLobbyState.PhaseJoinError) return "join.error|" + s.JoinError;
            if (phase == MultiLobbyState.PhaseJoinConnecting) return "join.connecting";
            if (phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired)
                return "create|" + phase + "|" + s.RoomId + "|" + s.ErrorCode + "|" + MultiSeatSig();
            if (phase == MultiLobbyState.PhaseRoom || phase == MultiLobbyState.PhaseStarting)
            {
                string setupJson = s.Setup != null ? s.Setup.ToJson().ToJsonString() : "";
                return "room|" + s.Seat + "|" + MultiSeatSig() + "|" + setupJson + "|" + string.Join(",", MultiModeToggles());
            }
            return phase;
        }

        private List<string> MultiModeToggles()
        {
            var list = new List<string>();
            if (_multiState == null || _multiState.Setup == null) return list;
            // 모듈러 다중 선택은 setup JSON 에 이미 들어간다 — 여기는 개수 표시용 자리
            list.Add((_multiState.Setup.Modules != null ? _multiState.Setup.Modules.Count : 0).ToString());
            return list;
        }

        private void SyncMultiDynamic()
        {
            if (_multiState == null) return;
            if (_multiJoinGoButton != null)
            {
                Theme.Enable(_multiJoinGoButton,
                    _multiState.Phase == MultiLobbyState.PhaseJoinInput && _multiState.JoinInput.Length >= MultiRules.CodeMin);
            }
        }

        private void RenderMultiScreen(Grid host)
        {
            if (_multiState == null) return;
            host.Children.Clear();
            MenuChrome.AddBackground(host);
            string phase = _multiState.Phase;
            if (phase == MultiLobbyState.PhaseLobbyMenu) RenderMultiLobbyMenu(host);
            else if (phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired) RenderMultiCreateScreen(host);
            else if (phase == MultiLobbyState.PhaseJoinInput || phase == MultiLobbyState.PhaseJoinConnecting || phase == MultiLobbyState.PhaseJoinError) RenderMultiJoinScreen(host);
            else RenderMultiRoomScreen(host);
            BringHoverToFront();
        }

        private Grid MultiFrame(string title, Action onBack, UIElement right, UIElement body, UIElement foot)
        {
            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            if (foot != null) root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            UIElement backBtn = onBack != null ? (UIElement)MenuChrome.Back(onBack) : null;
            Grid bar = right != null ? MenuChrome.TopBar(title, Theme.Gold, backBtn, right) : MenuChrome.TopBar(title, Theme.Gold, backBtn);
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            if (foot != null) { Grid.SetRow(foot, 2); root.Children.Add(foot); }
            return root;
        }

        private static Border MultiRoomCodeTag(string roomId)
        {
            Border pill = Theme.Pill("#" + (string.IsNullOrEmpty(roomId) ? "----" : roomId), Theme.Gold, 15);
            pill.Margin = new Thickness(0);
            pill.Padding = new Thickness(12, 4, 12, 4);
            return pill;
        }

        // ────────────────────────────────────────── 화면 A — MULTI (CREATE / JOIN)

        private void RenderMultiLobbyMenu(Grid host)
        {
            var body = new Grid();
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            var title = Theme.Txt("MULTI", 44, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);

            // 릴레이 주소 줄
            string shown = string.IsNullOrEmpty(_multiRelayUrl) ? "릴레이 주소 없음" : _multiRelayUrl;
            var relayRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            var relayTxt = Theme.Txt(shown, 13, string.IsNullOrEmpty(_multiRelayUrl) ? Theme.Red : Theme.Dim);
            relayTxt.VerticalAlignment = VerticalAlignment.Center;
            relayRow.Children.Add(relayTxt);
            Border editBtn = Theme.Button("릴레이", () =>
            {
                _multiRelayEdit = !_multiRelayEdit;
                _multiRelayDraft = _multiRelayEdit ? (_multiRelayUrl ?? "") : "";
                RenderMultiScreen(_multiLayer);
            }, Theme.Line, 13);
            editBtn.Margin = new Thickness(10, 0, 0, 0);
            relayRow.Children.Add(editBtn);
            sp.Children.Add(relayRow);

            if (_multiRelayEdit)
            {
                var box = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
                var input = new TextBox
                {
                    Width = 420, FontSize = 14, FontFamily = Theme.Font, Padding = new Thickness(8, 5, 8, 5),
                    Background = Theme.PanelBg2, Foreground = Theme.Text, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
                    CaretBrush = Theme.Text, Text = _multiRelayDraft ?? "",
                };
                input.TextChanged += (s, e) => { _multiRelayDraft = input.Text; };
                box.Children.Add(input);
                Border save = Theme.Button("저장", () =>
                {
                    string v = MultiRules.NormalizeRelayUrl(_multiRelayDraft);
                    _multiRelayUrl = v;
                    if (_multiClient != null) { _multiClient.RelayUrl = v; _multiClient.RelayUrlRaw = v; }
                    SaveMultiRelayUrl(v);
                    _multiRelayEdit = false;
                    ShowMultiToast(string.IsNullOrEmpty(v) ? "릴레이 비움" : "릴레이 저장");
                    RenderMultiScreen(_multiLayer);
                }, Theme.Gold, 13);
                save.Margin = new Thickness(8, 0, 0, 0);
                box.Children.Add(save);
                Border off = Theme.Button("비움", () =>
                {
                    _multiRelayUrl = "";
                    if (_multiClient != null) { _multiClient.RelayUrl = ""; _multiClient.RelayUrlRaw = ""; }
                    SaveMultiRelayUrl("");
                    _multiRelayEdit = false;
                    ShowMultiToast("릴레이 비움");
                    RenderMultiScreen(_multiLayer);
                }, Theme.Line, 13);
                off.Margin = new Thickness(8, 0, 0, 0);
                box.Children.Add(off);
                sp.Children.Add(box);
            }

            var btnCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 0) };
            Border create = Theme.BigButton("CREATE", () => _multiState.UiCreate(), Theme.Gold);
            create.MinWidth = 300;
            create.Margin = new Thickness(0, 0, 0, 10);
            btnCol.Children.Add(create);
            Border join = Theme.BigButton("JOIN", () => _multiState.UiJoinOpen(), Theme.Blue);
            join.MinWidth = 300;
            join.Margin = new Thickness(0, 0, 0, 0);
            btnCol.Children.Add(join);
            sp.Children.Add(btnCol);

            var ver = Theme.Txt("v" + AppVersion.Display, 12, Theme.Dim);
            ver.HorizontalAlignment = HorizontalAlignment.Center;
            ver.Margin = new Thickness(0, 18, 0, 0);
            sp.Children.Add(ver);

            body.Children.Add(sp);
            host.Children.Add(MultiFrame("MULTI", () => _multiState.UiBackTitle(), null, body, null));
        }

        // ────────────────────────────────────────── 화면 B — 방 생성 (CREATE)

        private void RenderMultiCreateScreen(Grid host)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            string phase = _multiState.Phase;
            if (phase == MultiLobbyState.PhaseCreateConnecting)
            {
                var t = Theme.Txt("방 만드는 중…", 24, Theme.Text, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(t);
            }
            else if (phase == MultiLobbyState.PhaseCreateWaiting)
            {
                var t = Theme.Txt("ROOM CODE", 16, Theme.Dim, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(t);
                var code = Theme.Num(_multiState.RoomId, 64, Theme.Gold, true);
                code.HorizontalAlignment = HorizontalAlignment.Center;
                code.Margin = new Thickness(0, 6, 0, 6);
                sp.Children.Add(code);
                var wait = Theme.Txt("참가자 기다리는 중…", 16, Theme.Text, true);
                wait.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(wait);
                sp.Children.Add(BuildMultiSeatStrip());
            }
            else
            {
                var t = Theme.Txt("방을 만들지 못했습니다", 24, Theme.Red, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(t);
                var err = Theme.Txt(string.IsNullOrEmpty(_multiState.ErrorCode) ? "연결 실패" : _multiState.ErrorCode, 14, Theme.Dim);
                err.HorizontalAlignment = HorizontalAlignment.Center;
                err.Margin = new Thickness(0, 8, 0, 0);
                sp.Children.Add(err);
            }
            Border cancel = Theme.BigButton("취소", () => _multiState.UiCancelCreate(), Theme.Line);
            cancel.HorizontalAlignment = HorizontalAlignment.Center;
            cancel.MinWidth = 220;
            cancel.Margin = new Thickness(0, 24, 0, 0);
            sp.Children.Add(cancel);
            host.Children.Add(MultiFrame("ROOM", () => _multiState.UiCancelCreate(), null, sp, null));
        }

        // ────────────────────────────────────────── 화면 C — 방 입장 (JOIN)

        private void RenderMultiJoinScreen(Grid host)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var label = Theme.Txt("ROOM CODE", 16, Theme.Dim, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(label);

            string phase = _multiState.Phase;
            var input = new TextBox
            {
                Width = 300, FontSize = 40, FontFamily = Theme.NumFont, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center, MaxLength = MultiRules.CodeMax,
                CharacterCasing = CharacterCasing.Upper,
                Background = Theme.PanelBg2, Foreground = Theme.Gold, BorderBrush = Theme.Line, BorderThickness = new Thickness(1.5),
                CaretBrush = Theme.Gold, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 8, 0, 0),
                Text = _multiState.JoinInput ?? "",
                IsEnabled = phase != MultiLobbyState.PhaseJoinConnecting,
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
                var t = Theme.Txt("접속 중…", 15, Theme.Text, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.Margin = new Thickness(0, 12, 0, 0);
                sp.Children.Add(t);
            }
            else if (phase == MultiLobbyState.PhaseJoinError && !string.IsNullOrEmpty(_multiState.JoinError))
            {
                var t = Theme.Txt(_multiState.JoinError, 15, Theme.Red, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.Margin = new Thickness(0, 12, 0, 0);
                sp.Children.Add(t);
            }

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            Border go = Theme.BigButton("JOIN", () => _multiState.UiJoin(), Theme.Gold);
            go.MinWidth = 200;
            Theme.Enable(go, phase == MultiLobbyState.PhaseJoinInput && _multiState.JoinInput.Length >= MultiRules.CodeMin);
            _multiJoinGoButton = go;
            row.Children.Add(go);
            Border backL = Theme.BigButton("BACK", () => _multiState.UiBackLobby(), Theme.Line);
            backL.MinWidth = 160;
            backL.Margin = new Thickness(10, 0, 0, 0);
            row.Children.Add(backL);
            sp.Children.Add(row);

            var hint = Theme.Txt("4~6자 · I L O 0 1 제외", 12, Theme.Dim);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Margin = new Thickness(0, 12, 0, 0);
            sp.Children.Add(hint);

            host.Children.Add(MultiFrame("JOIN", () => _multiState.UiBackLobby(), null, sp, null));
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

        private static string MultiDiffLabel(string scenarioKey, string d)
        {
            if (d == "low") return scenarioKey == "loki" ? "ROOKIE" : "SKIRMISH";
            if (d == "expert") return "EXPERT";
            if (d == "heroic") return "HEROIC";
            if (d == "extreme") return "EXTREME";
            return "STANDARD";
        }

        // ────────────────────────────────────────── 방 화면 (ROOM)

        private void RenderMultiRoomScreen(Grid host)
        {
            MultiSetup setup = _multiState.Setup;
            string roomId = _multiState.RoomId;
            if (setup == null)
            {
                var wait = Theme.Txt(_multiState.Role == "host" ? "방 준비 중…" : "호스트를 기다리는 중…", 22, Theme.Text, true);
                wait.HorizontalAlignment = HorizontalAlignment.Center;
                wait.VerticalAlignment = VerticalAlignment.Center;
                host.Children.Add(MultiFrame("ROOM", () => _multiState.UiLeaveRoom(), MultiRoomCodeTag(roomId), wait, null));
                return;
            }
            MultiCatalog d = _multiState.Catalog ?? new MultiCatalog();
            int seat = _multiState.Seat == 1 ? 1 : 0;
            bool isHost = seat == 0;
            MultiScenario sc = d.ScenarioOf(setup.ScenarioKey);

            var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ── 왼쪽: SCENARIO (방장 조작 / 게스트는 P1 잠금 표시 + 읽기 전용)
            UIElement scenPanel = BuildMultiScenarioPanel(setup, sc, d, isHost);
            Grid.SetColumn(scenPanel, 0);
            body.Children.Add(scenPanel);

            // ── 오른쪽: HERO (각자 자기 영웅·덱만)
            UIElement heroPanel = BuildMultiHeroPanel(setup, sc, d, seat);
            Grid.SetColumn(heroPanel, 2);
            body.Children.Add(heroPanel);

            // ── 아래: 역할(뮤턴트 제네시스) + 준비 상태 + 버튼
            var foot = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            if (sc != null && MultiSetupRules.IsMutGen(sc)) foot.Children.Add(BuildMultiRoleRow(setup, sc, seat));
            foot.Children.Add(BuildMultiRoomFoot(setup, sc, d, seat, isHost));

            host.Children.Add(MultiFrame("ROOM", () => _multiState.UiLeaveRoom(), MultiRoomCodeTag(roomId), body, foot));
        }

        private UIElement BuildMultiScenarioPanel(MultiSetup setup, MultiScenario sc, MultiCatalog d, bool isHost)
        {
            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Theme.Txt("SCENARIO", 20, Theme.Gold, true));
            if (!isHost)
            {
                Border lockPill = Theme.Pill("P1", Theme.Blue, 12);
                lockPill.Margin = new Thickness(8, 0, 0, 0);
                head.Children.Add(lockPill);
            }
            // 6단계 — 캠페인 토글(방장·캠페인 시나리오일 때) / 캠페인 배지(게스트). 모바일 menu.js campHead.
            bool campOn = setup.Campaign;
            if (isHost && sc != null && sc.Campaign)
            {
                Border campTog = Theme.Button("캠페인", () => { _multiState.SetupCampaign(!campOn); }, campOn ? Theme.Gold : Theme.Line, 13);
                campTog.Margin = new Thickness(10, 0, 0, 0);
                if (campOn) campTog.Background = Theme.Alpha(Theme.Gold, 0.20);
                head.Children.Add(campTog);
            }
            else if (!isHost && campOn)
            {
                Border campBadge = Theme.Pill("캠페인", Theme.Gold, 12);
                campBadge.Margin = new Thickness(8, 0, 0, 0);
                head.Children.Add(campBadge);
            }
            sp.Children.Add(head);
            // 6단계 — 캠페인 스테이지 문구("팩 이름 · 1/5"). 모바일 ml-campinfo.
            string campStageText = MultiSetupRules.CampStageText(setup, sc, d);
            if (!string.IsNullOrEmpty(campStageText))
            {
                var campInfo = Theme.Txt(campStageText, 13, Theme.Gold, true);
                campInfo.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(campInfo);
            }

            // 난이도
            var diffRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 6) };
            List<string> opts = MultiSetupRules.DiffOptions(sc);
            foreach (string dkey in opts)
            {
                string k = dkey;
                bool sel = setup.Difficulty == k;
                Border b = Theme.Button(MultiDiffLabel(setup.ScenarioKey, k), () => { _multiState.SetupDifficulty(k); }, sel ? Theme.Gold : Theme.Line, 13);
                b.Margin = new Thickness(0, 0, 6, 6);
                if (!isHost) Theme.Enable(b, false);
                else if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                diffRow.Children.Add(b);
            }
            sp.Children.Add(diffRow);

            // 시나리오 목록 (해금된 것만)
            var scenWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
            foreach (MultiScenario item in d.Scenarios)
            {
                if (!item.Open || item.CampDone) continue;
                MultiScenario it = item;
                bool sel = it.Key == setup.ScenarioKey;
                Border b = Theme.Button(it.Ko, () => { _multiState.SetupScenario(it.Key); }, sel ? Theme.Gold : Theme.Line, 13);
                b.Margin = new Thickness(0, 0, 6, 6);
                if (!isHost) Theme.Enable(b, false);
                else if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                scenWrap.Children.Add(b);
            }
            sp.Children.Add(scenWrap);

            // 시빌 워 메인 음모 선택 (리더 시나리오 · 방장 전용)
            if (sc != null && sc.HasCwMain)
            {
                sp.Children.Add(Theme.Txt("메인 음모", 13, Theme.Dim, true));
                var row1 = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                foreach (MultiCwOption o in sc.CwStage1)
                {
                    string code = o.Code;
                    string label = CardLabelKo(code);
                    Border b = Theme.Button(label, () => { _multiState.SetupMainScheme(1, code); }, setup.MainScheme1 == code ? Theme.Gold : Theme.Line, 12);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    if (!isHost) Theme.Enable(b, false);
                    row1.Children.Add(b);
                }
                sp.Children.Add(row1);
                var row2 = new WrapPanel { Margin = new Thickness(0, 0, 0, 0) };
                foreach (MultiCwOption o in sc.CwStage2)
                {
                    string code = o.Code;
                    string label = CardLabelKo(code);
                    Border b = Theme.Button(label, () => { _multiState.SetupMainScheme(2, code); }, setup.MainScheme2 == code ? Theme.Gold : Theme.Line, 12);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    if (!isHost) Theme.Enable(b, false);
                    row2.Children.Add(b);
                }
                sp.Children.Add(row2);
            }

            // 모듈러
            var modHead = Theme.Txt("모듈러", 13, Theme.Dim, true);
            modHead.Margin = new Thickness(0, 8, 0, 4);
            sp.Children.Add(modHead);
            var modWrap = new WrapPanel();
            if (sc != null && sc.Fixed != null && sc.Fixed.Count > 0)
            {
                var names = new List<string>();
                foreach (string mk in sc.Fixed) names.Add(ModuleLabelKo(mk));
                modWrap.Children.Add(Theme.Txt(string.Join(" · ", names), 14, Theme.Text));
            }
            else if (sc != null && sc.NoMods)
            {
                modWrap.Children.Add(Theme.Txt("모듈러 없음", 13, Theme.Dim));
            }
            else if (sc != null && MultiSetupRules.IsMultiMod(sc))
            {
                int need = MultiSetupRules.MultiNeed(sc, 2);
                var cnt = Theme.Txt("선택 " + (setup.Modules != null ? setup.Modules.Count : 0) + " / " + need, 12, Theme.Dim);
                cnt.HorizontalAlignment = HorizontalAlignment.Right;
                modWrap.Children.Add(cnt);
                foreach (MultiModule m in MultiSetupRules.MultiPool(sc, d))
                {
                    MultiModule mm = m;
                    bool sel = setup.Modules != null && setup.Modules.Contains(mm.Key);
                    Border b = Theme.Button(mm.Ko, () => { _multiState.SetupModToggle(mm.Key); }, sel ? Theme.Gold : Theme.Line, 13);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    if (!isHost) Theme.Enable(b, false);
                    else if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                    modWrap.Children.Add(b);
                }
            }
            else if (sc != null)
            {
                foreach (MultiModule m in MultiSetupRules.ModulesFor(sc, d))
                {
                    MultiModule mm = m;
                    bool sel = setup.Module == mm.Key;
                    Border b = Theme.Button(mm.Ko, () => { _multiState.SetupModule(mm.Key); }, sel ? Theme.Gold : Theme.Line, 13);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    if (!isHost) Theme.Enable(b, false);
                    else if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                    modWrap.Children.Add(b);
                }
            }
            sp.Children.Add(modWrap);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = sp,
            };
            return MenuChrome.Panel(scroll, new Thickness(0), new Thickness(24, 22, 24, 18));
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

        private UIElement BuildMultiHeroPanel(MultiSetup setup, MultiScenario sc, MultiCatalog d, int seat)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Theme.Txt("HERO", 20, Theme.Gold, true));
            string h0 = HeroKoOf(setup.Seats[0].HeroKey, d);
            string h1 = HeroKoOf(setup.Seats[1].HeroKey, d);
            Border p1 = Theme.Pill("P1 " + (string.IsNullOrEmpty(h0) ? "—" : h0), Theme.Blue, 12);
            p1.Margin = new Thickness(10, 0, 4, 0);
            head.Children.Add(p1);
            Border p2 = Theme.Pill("P2 " + (string.IsNullOrEmpty(h1) ? "—" : h1), Theme.Red, 12);
            p2.Margin = new Thickness(0);
            head.Children.Add(p2);
            // 6단계 — 캠페인 추가 카드 유지 라벨(자동 영웅 좌석). 모바일 ml-campkeep.
            if (setup.Campaign && setup.CampHeroAuto != null && seat >= 0 && seat < 2 && !string.IsNullOrEmpty(setup.CampHeroAuto[seat]))
            {
                var keep = Theme.Txt(MultiSetupRules.CampaignKeepLabel, 12, Theme.Gold, true);
                keep.Margin = new Thickness(10, 0, 0, 0);
                keep.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(keep);
            }
            Grid.SetRow(head, 0);
            root.Children.Add(head);

            // 영웅 타일 (자기 좌석만 조작 · 상대가 고른 영웅은 P1/P2 배지 + 잠금)
            string myHero = setup.Seats[seat].HeroKey;
            string otherHero = setup.Seats[1 - seat].HeroKey;
            bool campFixed = setup.CampHeroAuto != null && seat >= 0 && seat < 2 && !string.IsNullOrEmpty(setup.CampHeroAuto[seat]);
            var wrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Top };
            foreach (MultiHero mh in d.Heroes)
            {
                MultiHero hero = mh;
                bool isMine = myHero == hero.Key;
                bool isOther = otherHero == hero.Key;
                if (!hero.Unlocked && !isMine && !isOther) continue;      // 잠긴 영웅은 아예 보이지 않는다(PC 메뉴와 같다)
                if (isOther) continue;                                     // 상대가 고른 영웅은 타일 대신 위 좌석 칩으로 보여 준다
                wrap.Children.Add(BuildMultiHeroTile(hero, isMine, campFixed, seat));
            }
            var heroScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = wrap,
            };
            Grid.SetRow(heroScroll, 1);
            root.Children.Add(heroScroll);

            // 덱 선택 (내 영웅의 추천 기본 덱 + 저장한 덱)
            var deckArea = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var deckHead = new StackPanel { Orientation = Orientation.Horizontal };
            deckHead.Children.Add(Theme.Txt("덱", 13, Theme.Dim, true));
            if (!string.IsNullOrEmpty(myHero))
            {
                var hn = Theme.Txt(HeroKoOf(myHero, d), 13, Theme.Text, true);
                hn.Margin = new Thickness(8, 0, 0, 0);
                deckHead.Children.Add(hn);
            }
            deckArea.Children.Add(deckHead);
            var deckWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            bool recSel = string.IsNullOrEmpty(setup.Seats[seat].DeckPath);
            Border recBtn = Theme.Button("추천 기본 덱", () => { _multiState.SetupDeck(""); }, recSel ? Theme.Gold : Theme.Line, 13);
            recBtn.Margin = new Thickness(0, 0, 6, 6);
            if (recSel) recBtn.Background = Theme.Alpha(Theme.Gold, 0.20);
            if (string.IsNullOrEmpty(myHero)) Theme.Enable(recBtn, false);
            deckWrap.Children.Add(recBtn);
            foreach (MultiDeck dk in d.Decks)
            {
                if (dk.HeroKey != myHero) continue;
                MultiDeck deck = dk;
                bool sel = setup.Seats[seat].DeckPath == deck.Path;
                Border b = Theme.Button(string.IsNullOrEmpty(deck.Name) ? Path.GetFileNameWithoutExtension(deck.Path) : deck.Name,
                    () => { _multiState.SetupDeck(deck.Path); }, sel ? Theme.Gold : Theme.Line, 13);
                b.Margin = new Thickness(0, 0, 6, 6);
                if (sel) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                deckWrap.Children.Add(b);
            }
            deckArea.Children.Add(deckWrap);
            Grid.SetRow(deckArea, 2);
            root.Children.Add(deckArea);

            return MenuChrome.Panel(root, new Thickness(0), new Thickness(24, 22, 24, 18));
        }

        private UIElement BuildMultiHeroTile(MultiHero hero, bool selected, bool campFixed, int seat)
        {
            const double W = 92;
            var cell = new Grid { Margin = new Thickness(4), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var cardHost = new Grid { Width = W, VerticalAlignment = VerticalAlignment.Top };
            double cardH = 128;
            CardView cv = null;
            try
            {
                cv = new CardView(new Card(CardDatabase.Get(hero.Key)), W, false, true, CardCrop.Hand) { OverlayZoom = true };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = null;
                    CardHover.InGame = false;
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(hero.Key)), cv);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                cardH = cv.Height;
                cardHost.Children.Add(cv);
            }
            catch
            {
                cardHost.Children.Add(new Border
                {
                    Width = W, Height = cardH, Background = Theme.PanelBg2, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
                    Child = Theme.Txt(hero.Ko, 12, Theme.Text, true),
                });
            }
            cardHost.Height = cardH;

            if (selected)
            {
                cardHost.Children.Add(new Border
                {
                    BorderBrush = Theme.Gold, BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(7),
                    Background = Theme.Alpha(Theme.Gold, 0.10), IsHitTestVisible = false, Effect = Theme.Glow(Theme.Gold, 16, 0.5),
                });
            }
            if (!hero.Unlocked)
            {
                cardHost.Children.Add(new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.72), CornerRadius = new CornerRadius(7), IsHitTestVisible = false,
                    Child = Theme.Txt("잠김", 12, Theme.Dim, true),
                });
            }
            if (campFixed && !selected)
            {
                cardHost.Children.Add(new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.72), CornerRadius = new CornerRadius(7), IsHitTestVisible = false,
                    Child = Theme.Txt("고정", 12, Theme.Dim, true),
                });
            }
            Grid.SetRow(cardHost, 0);
            cell.Children.Add(cardHost);

            var name = Theme.Txt(hero.Ko, 11.5, selected ? Theme.Gold : Theme.Text, selected);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.TextAlignment = TextAlignment.Center;
            name.Margin = new Thickness(0, 3, 0, 0);
            Grid.SetRow(name, 1);
            cell.Children.Add(name);

            cell.MouseLeftButtonUp += (s, e) =>
            {
                if (!hero.Unlocked) return;
                _multiState.SetupHero(hero.Key);
                e.Handled = true;
            };
            return cell;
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
                Border b = Theme.Button(label + (who == 0 ? "  P1" : (who == 1 ? "  P2" : "")), () => { _multiState.SetupRole(key); }, mine ? Theme.Gold : Theme.Line, 13);
                b.Margin = new Thickness(0, 0, 6, 0);
                if (mine) b.Background = Theme.Alpha(Theme.Gold, 0.20);
                if (locked) Theme.Enable(b, false);
                row.Children.Add(b);
            }
            sp.Children.Add(row);
            return sp;
        }

        private UIElement BuildMultiRoomFoot(MultiSetup setup, MultiScenario sc, MultiCatalog d, int seat, bool isHost)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel seats = BuildMultiSeatStrip();
            seats.HorizontalAlignment = HorizontalAlignment.Left;
            seats.Margin = new Thickness(0, 0, 0, 0);
            seats.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(seats, 0);
            row.Children.Add(seats);

            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (isHost && setup.Stage == "scenario")
            {
                // 2026-12-28 — 종료 뒤 [시나리오 선택]으로 돌아온 상태: 모바일 호스트의 [다음 →] 자리.
                // 누르면 setup.stage:"deck" 로비 스냅샷이 나가 모바일 게스트가 DECK 화면으로 넘어간다.
                Border next = Theme.BigButton("다음 →", () => _multiState.SetupStage("deck"), Theme.Gold);
                next.MinWidth = 190;
                Theme.Enable(next, MultiSetupRules.CanProceedScenario(setup, d));
                acts.Children.Add(next);
            }
            else if (isHost)
            {
                Border start = Theme.BigButton("게임 시작", () => _multiState.UiStart(), Theme.Gold);
                start.MinWidth = 190;
                Theme.Enable(start, MultiSetupRules.CanStart(setup, d));
                acts.Children.Add(start);
            }
            else
            {
                bool ready = setup.Seats[1].Ready;
                bool canPress = !string.IsNullOrEmpty(setup.Seats[1].HeroKey);
                Border rb = Theme.BigButton(ready ? "준비 취소" : "준비", () => _multiState.SetupReady(!ready), ready ? Theme.Gold : Theme.Blue);
                rb.MinWidth = 190;
                Theme.Enable(rb, canPress);
                if (ready && canPress) rb.Background = Theme.Alpha(Theme.Gold, 0.20);
                acts.Children.Add(rb);
            }
            Border leave = Theme.BigButton("방 나가기", () => _multiState.UiLeaveRoom(), Theme.Line);
            leave.MinWidth = 140;
            leave.Margin = new Thickness(10, 0, 0, 0);
            acts.Children.Add(leave);
            Grid.SetColumn(acts, 2);
            row.Children.Add(acts);
            return row;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  네트 모달 · 토스트 (게스트 보드 위에도 공통)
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

        /// <summary>멀티 화면(로비·방·게스트 보드)에서의 Esc / Tab — MainWindow.OnKey 에서 먼저 부른다.</summary>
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
                if (phase == MultiLobbyState.PhaseJoinInput || phase == MultiLobbyState.PhaseJoinError) _multiState.UiBackLobby();
                else if (phase == MultiLobbyState.PhaseLobbyMenu) _multiState.UiBackTitle();
                else if (phase == MultiLobbyState.PhaseCreateConnecting || phase == MultiLobbyState.PhaseCreateWaiting || phase == MultiLobbyState.PhaseCreateExpired) _multiState.UiCancelCreate();
                e.Handled = true;
                return true;
            }
            return false;
        }
    }
}
