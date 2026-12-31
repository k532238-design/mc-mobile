using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>메인 화면 — 보드 직접 조작·호버 팝업·연출·사운드.</summary>
    public sealed partial class MainWindow : Window, IUi, IBatchBoostUi
    {
        private Game _game;
        /// <summary>보드 렌더러(Refresh*)가 읽는 창 — 로컬은 _game 래퍼, 멀티(호스트·게스트)는 호스트 스냅샷(BoardView.cs).</summary>
        private BoardView _bv;

        // 메뉴 상태
        private Grid _menuLayer;
        private GameSetup _setup = new GameSetup();

        // 상단
        private TextBlock _roundText, _phaseText, _statusText;
        /// <summary>히어로 패널의 덱 / 버린 카드 버튼.</summary>
        private Border _btnDeck, _btnDiscard;
        /// <summary>열린 버린 카드 더미 팝업 레이어.</summary>
        private Grid _discardLayer;

        // 히어로
        private StackPanel _heroStack;
        private Border _btnFlip, _btnEnd;

        // 보드
        private StackPanel _boardStack;

        // 손패
        private StackPanel _handStack;
        private Grid _handBox;

        // 레이어
        private Grid _content;
        private Grid _overlay;
        private Canvas _ghostLayer;
        private CardHoverLayer _hover;
        private Grid _bannerLayer;
        private TextBlock _banner, _bannerSub;
        private Border _logPanel;
        private TextBlock _logText;
        private ScrollViewer _logScroll;

        // 결제 바 / 선택 바
        private Border _payBar;
        private TextBlock _payRemain, _paySub;
        // 조직 지원(50014) 결제 — 가운데 창에 본체·소진 후보를 카드 모습으로 나열(2026-12-26).
        private WrapPanel _payOrgCards;
        private readonly List<CardView> _payOrgViews = new List<CardView>();
        private Border _btnPay, _btnPayCancel;
        private Border _choiceBar;
        private TextBlock _choiceTitle, _choiceHint, _choiceDefense, _choiceKeywords;
        private StackPanel _choiceBoostPanel;
        private Border _btnChoiceCancel, _btnTakeHit;

        private readonly Dictionary<string, CardView> _views = new Dictionary<string, CardView>();
        /// <summary>v1.8.7 — 보드 위쪽 고정 줄(빌런·메인 음모·부가 음모·하수인). 스크롤 영역 밖이라 위가 잘리지 않는다.</summary>
        private StackPanel _boardTop;
        private ZoomFx _zoom;
        private readonly List<PendingAnim> _pending = new List<PendingAnim>();
        private readonly TranslateTransform _screenShift = new TranslateTransform();

        private bool _engineBusy;
        private bool _logOpen;
        /// <summary>상단 바 오른쪽 버튼 두 개 — 멀티 보드에서는 문구·동작을 바꾼다(전투 로그 / 방 나가기).</summary>
        private Border _btnTopLog, _btnTopMenu;
        private bool _handDown;
        private bool _handDownPrev;
        private bool _startDraw;          // 게임 시작 손패 — 받은 뒤 한 번에 날아오게
        private bool _suppressDrawAnim;   // 메뉴·멀리건 준비 중에는 날아오는 연출을 미룬다
        /// <summary>손패 입장 연출이 시작되는 가로 위치(오른쪽 화면 밖). 카드는 이 위치에서 생성된다(v1.8.8).</summary>
        private const double HandEnterX = 680;
        /// <summary>v1.8.8 — '처음부터'로 판을 리셋할 때는 이전 판 카드가 사라지는 연출을 돌리지 않는다(즉시 리셋).</summary>
        private bool _suppressDiscardAnim;
        private string _attackerUid;
        private HashSet<string> _lastHandIds = new HashSet<string>();
        /// <summary>아직 손패로 날아오는 연출을 하지 않은 카드 — Refresh가 여러 번 돌아도 유지된다.</summary>
        private readonly HashSet<string> _flyIn = new HashSet<string>();
        /// <summary>화면에 한 번이라도 등장 연출을 한 하수인 — 새로 나온 하수인만 슬라이드로 들어오게 한다(v1.8.5).</summary>
        private readonly HashSet<string> _knownMinions = new HashSet<string>();
        /// <summary>드로우 연출을 이미 시작한 카드 — 갱신이 겹쳐도 한 번만 날아오게 한다(v1.8.2).</summary>
        private readonly Dictionary<string, DateTime> _drawStamp = new Dictionary<string, DateTime>();
        /// <summary>공격 연출이 끝나는 시각 — 갱신이 연출 도중에 들어와도 카드를 걷지 않는다.</summary>
        private DateTime _fxUntil = DateTime.MinValue;

        // ── 타격감(하스스톤식) 상태
        /// <summary>적 돌진이 대상에 닿아 피해 연출(Damage/ToughBreak)을 기다리는 중 — 충돌 순간 동기화용.</summary>
        private sealed class PendingStrike
        {
            public string TargetUid;
            public int Dmg;
            public bool Heavy;
            public Rect TargetRect;
            public Action ReturnGhost;   // 공격자 고스트를 제자리로 돌려보낸다(한 번만)
            public bool Fired;
        }
        private PendingStrike _pendingStrike;
        /// <summary>최근 타격 방향(공격자→대상) — 피해 연출의 넉백 방향에 쓴다.</summary>
        private readonly Dictionary<string, Tuple<double, double, DateTime>> _impactDir =
            new Dictionary<string, Tuple<double, double, DateTime>>();
        /// <summary>격파 연출을 이미 재생한 카드 — Refresh 의 버림 페이드와 겹치지 않게 막는다.</summary>
        private readonly HashSet<string> _defeatedUids = new HashSet<string>();
        /// <summary>같은 카드 격파 연출 중복 방지(빌런 위임 경로 등).</summary>
        private readonly Dictionary<string, DateTime> _defeatStamp = new Dictionary<string, DateTime>();

        // 행동 대기 중인 동료(붕 떠 있는 상태)
        private Card _armedAlly;
        private CardView _armedView;
        private bool _armedHero;

        // v1.8.9 — 효과를 해결하는 동안 필드 왼쪽 위에 남겨 두는 조우/부스트 카드
        private Grid _focusLayer;
        private CardView _focusView;
        private string _focusCode;

        // 대기(엔진이 UI 응답을 기다리는 동안)
        private DispatcherFrame _frame;
        private ChoicePrompt _choice;
        private Dictionary<string, int> _choiceMap;
        private PaySession _pay;
        private Grid _gameOverLayer;
        /// <summary>이번 판 승리의 진행도 결과(승리창에 기록·해금을 함께 보여 준다).</summary>
        private VictoryReport _victoryReport;

        /// <summary>
        /// v3.7 (1-3) — '처음부터'로 리셋하는 사이 예전 판 엔진의 호출이 새 화면에
        /// 부스트 창·조우 창 같은 오버레이를 다시 띄우지 않게 막는 스위치.
        /// </summary>
        private bool _restarting;
        private bool _suppressOverlays;

        /// <summary>v3.8 — 새 판을 시작하는 중인가. [게임 시작]·[다음 →] 연타로 StartGame 이 겹치면
        ///  멀리건 대기가 두 번 열려 먼저 열린 대기가 풀리지 않는다(게임이 멈춘 것처럼 보인다).</summary>
        /// <summary>
        /// 화면 세대 — ResetGameplayUi 마다 1씩 오른다. 판마다 Game 에 넘기는 UI 게이트와
        /// 연출 타이머가 이 값을 붙잡고, 세대가 바뀐 뒤 도착한 옛 판의 호출·타이머를 버린다.
        /// (Uid 가 판마다 c1 부터 다시 매겨져 옛 연출이 새 판 카드에 얹히던 문제의 차단막.)
        /// </summary>
        private int _uiGen;
        private bool _startingGame;
        /// <summary>시작(멀리건 대기) 도중 '처음부터'로 판을 버려 재시작이 겹친 경우,
        /// 지금 시작이 조용히 끝난 뒤 이어서 시작할 셋업. 연타(판이 안 버려진 경우)는 큐에 넣지 않는다.</summary>
        private GameSetup _pendingStartSetup;
        /// <summary>v3.8 — 멀리건 창이 이미 열려 있는가(겹침 방지).</summary>
        private bool _mulliganOpen;

        /// <summary>v3.7 — 지금은 새 판을 준비하는 중이라 예전 판의 오버레이를 띄우면 안 되는가.</summary>
        private bool OverlaysBlocked => _restarting || _suppressOverlays;

        private sealed class PendingAnim
        {
            public AnimKind Kind;
            public string Uid;
            public string Text;
            /// <summary>큐에 들어간 시각 — 즉시 재생한 연출을 Refresh 뒤 새 뷰에 다시 얹을지 판단한다.</summary>
            public DateTime At = DateTime.UtcNow;
        }

        /// <summary>
        /// 판 전용 UI 게이트 — Game 은 이 게이트를 통해서만 화면을 만진다.
        /// '처음부터'로 세대가 바뀌면 옛 Game 의 Refresh·Animate·조우 공개·결제·대기가
        /// 전부 여기서 끊긴다(엔진 스택이 Pump 해제 뒤에 늦게 깨어나도 새 판을 못 건드린다).
        /// </summary>
        private sealed class GameUiGate : IUi, IBatchBoostUi
        {
            private readonly MainWindow _w;
            private readonly int _gen;
            public GameUiGate(MainWindow w, int gen) { _w = w; _gen = gen; }
            private bool Live => _gen == _w._uiGen;
            public int Choose(ChoicePrompt prompt) => Live ? _w.Choose(prompt) : -1;
            public PaymentResult Pay(PaymentRequest request) =>
                Live ? _w.Pay(request) : new PaymentResult { Cancelled = true };
            public void Refresh() { if (Live) _w.Refresh(); }
            public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null)
            { if (Live) _w.Animate(kind, targetUid, text, attackerUid); }
            public void Sound(SoundKind kind) { if (Live) _w.Sound(kind); }
            public void GameOver(bool win, string reason) { if (Live) _w.GameOver(win, reason); }
            public void Pause(int milliseconds) { if (Live) _w.Pause(milliseconds); }
            public void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons)
            { if (Live) _w.ShowBoost(boost, icons, kind, baseValue, totalIcons); }
            public void ShowBoosts(IList<Card> boosts, BoostKind kind, int baseValue, int totalIcons)
            { if (Live) _w.ShowBoosts(boosts, kind, baseValue, totalIcons); }
            public void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption)
            { if (Live) _w.ShowPhaseChange(newVillain, extraCodes, caption); }
            public void ShowSchemeAdvance(Card newScheme, string caption)
            { if (Live) _w.ShowSchemeAdvance(newScheme, caption); }
            public void ShowBigCard(Card card, string caption)
            { if (Live) _w.ShowBigCard(card, caption); }
            public void Notify(string title, string message, string cardCode = null)
            { if (Live) _w.Notify(title, message, cardCode); }
            public void RevealTaken(IList<Card> cards, string caption = null)
            { if (Live) _w.RevealTaken(cards, caption); }
            public void ShowVictoryProgress(VictoryReport report)
            { if (Live) _w.ShowVictoryProgress(report); }
            public void FocusPlayer(int index) { if (Live) _w.FocusPlayer(index); }
        }

        private sealed class PaySession
        {
            public PaymentRequest Req;
            // 선택 순서 보존 — 마지막으로 고른 카드가 버린 더미 맨 위에 온다(2026-12-24).
            public readonly List<string> Selected = new List<string>();
            public PaymentResult Result;
            public int Need;
            public bool Physical;
            public string Mix;
            // v2.0.1 — Discount 필드를 없앴다: 결제 창에서 클릭해 비용을 깎는 경로(헬리캐리어)가 사라졌다.
            /// <summary>정해진 비용 없이 원하는 만큼 내는 결제(에너지 채널).</summary>
            public bool Open;
        }

        public MainWindow()
        {
            Title = "마블 챔피언스";
            Width = 1540;
            Height = 980;
            MinWidth = 1300;
            MinHeight = 820;
            Background = Theme.Bg;
            try
            {
                BitmapImage screenBg = UiAssets.Load("bg/screen_bg.png");
                if (screenBg != null)
                {
                    var brush = new ImageBrush(screenBg) { Stretch = Stretch.UniformToFill };
                    brush.Freeze();
                    Background = brush;
                }
            }
            catch { }
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Theme.Font;
            UseLayoutRounding = true;

            BuildLayout();

            // v3.17.7 — 카드 이미지 다운로드가 끝나면 게임 화면을 다시 그린다.
            CardView.OnImageDownloaded = () =>
            {
                if (_guestBoardLayer != null) { try { RenderGuestBoard(); } catch { } return; }
                if (_game != null && _menuLayer == null && !_game.GameEnded) Refresh();
            };

            _game = new Game(new GameUiGate(this, _uiGen));

            // 진행도(progress.json) — 실행 파일 옆에 영구 저장한다.
            try
            {
                _progress = ProgressStore.Load();
                _progress.AutoSave = true;
                // 첫 실행이면 최초 상태(라이노만 해금)를 바로 파일로 남긴다.
                if (!File.Exists(ProgressStore.DefaultPath) || _progress.ReconciledOnLoad)
                    ProgressStore.Save(_progress);
            }
            catch (Exception)
            {
                _progress = Progress.CreateNew();
            }
            _game.Progress = _progress;

            // v3.17.20 — PC 설정(settings.json) — 실행 파일 옆에서 볼륨·전체화면을 불러와 바로 적용한다.
            // (전에는 설정을 파일에 남기지 않아 껐다 켜면 볼륨 100%·창모드로 되돌아갔다.)
            try
            {
                SettingsStore.Load();
                Audio.SetMasterVolume(SettingsStore.Current.Volume / 100.0);
                if (SettingsStore.Current.Fullscreen) SetFullscreen(true, false);
            }
            catch { }

            // 시작 고지(저작권 안내)가 끝날 때까지 입력을 막는다 — 스플래시 완료 뒤 메인 화면·BGM 시작.
            _splashActive = true;

            Loaded += (s, e) =>
            {
                try
                {
                    CardHover.Host = _hover;
                    CardHover.Main = _hover;
                    ShowDisclaimerSplash(() =>
                    {
                        ShowMainMenu();
                        Audio.StartBgm();
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "시작 중 오류: " + ex.Message, "오류");
                }
            };

            // 변경 즉시 저장은 각 조작부(볼륨 슬라이더·전체화면 토글)에서 하고, 종료 때 한 번 더 남긴다.
            Closing += (s, e) => SettingsStore.Save();

            PreviewKeyDown += OnKey;
            PreviewMouseRightButtonUp += OnRightClick;
        }

        /// <summary>현재 전체화면(테두리 없음 + 최대화) 상태인지.</summary>
        public bool IsFullscreen { get; private set; }

        /// <summary>전체화면 ↔ 창모드 전환. 창모드로 돌아오면 기본 크기(1540×980)로 화면 가운데에 놓는다.</summary>
        public void ToggleFullscreen()
        {
            SetFullscreen(!IsFullscreen);
        }

        /// <summary>
        /// 전체화면 상태를 지정한다(옵션의 토글과 시작 시 복원이 함께 쓴다).
        /// persist=true 면 바꾼 즉시 settings.json 에 저장한다 — 시작 복원(persist=false)은 다시 쓰지 않는다.
        /// </summary>
        private void SetFullscreen(bool on, bool persist = true)
        {
            if (on)
            {
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
                IsFullscreen = true;
            }
            else
            {
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.SingleBorderWindow;
                ResizeMode = ResizeMode.CanResize;
                MinWidth = 1300;
                MinHeight = 820;
                Width = 1540;
                Height = 980;
                Rect work = SystemParameters.WorkArea;
                Left = work.Left + Math.Max(0, (work.Width - Width) / 2);
                Top = work.Top + Math.Max(0, (work.Height - Height) / 2);
                IsFullscreen = false;
            }
            if (persist) SettingsStore.SetFullscreen(on);
        }

        // ──────────────────────────────────────────── 레이아웃

        private void BuildLayout()
        {
            var outer = new Grid();
            _content = new Grid { RenderTransform = _screenShift };
            outer.Children.Add(_content);

            _content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
            _content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(214) });
            _content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });

            // ── 상단 바 — 확정 패널 프레임(top_bar)을 9-슬라이스로 깔고 그 위에 내용
            var top = new Grid();
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mid = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _roundText = Theme.Txt("라운드 1", 17, Theme.Text, true);
            _phaseText = Theme.Txt("플레이어 단계", 15, Theme.Green, true);
            _phaseText.Margin = new Thickness(16, 0, 0, 0);
            mid.Children.Add(_roundText);
            mid.Children.Add(_phaseText);
            Grid.SetColumn(mid, 1);
            topGrid.Children.Add(mid);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            // 멀티 보드에서는 같은 버튼 자리가 [전투 로그](스냅샷 로그) / [방 나가기] 로 바뀐다(GuestBoardView.cs).
            _btnTopLog = Theme.Button("전투 로그", ToggleLog, Theme.Blue, 13);
            _btnTopMenu = Theme.Button("메뉴", OnTopMenuClick, Theme.Gold, 13);
            right.Children.Add(_btnTopLog);
            right.Children.Add(_btnTopMenu);
            Grid.SetColumn(right, 2);
            topGrid.Children.Add(right);

            BitmapSource topArt = UiAssets.Load("panels/top_bar.png");
            if (topArt != null) top.Children.Add(UiAssets.NineSlice(topArt, 18, 3));
            top.Children.Add(new Border { Padding = new Thickness(18, 0, 18, 0), Child = topGrid });
            Grid.SetRow(top, 0);
            _content.Children.Add(top);

            // ── 본문
            var body = new Grid { Margin = new Thickness(12, 16, 12, 4) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(318) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // v1.9.5 — 영역 프레임은 확정 패널 PNG(hero_panel)를 9-슬라이스로 깐다.
            var heroPanel = new Grid { Margin = new Thickness(0, 0, 10, 0) };
            // v1.8.6 — 히어로 카드 창의 세로 스크롤바는 보이지 않게 한다(휠·드래그 스크롤은 그대로).
            var heroScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly
            };
            _heroStack = new StackPanel();
            heroScroll.Content = _heroStack;
            // v2.0 P4 — 듀오 매트 전환 줄(`◀ P1 P2 ▶`)을 히어로 카드 위에 둔다(1인에서는 숨김).
            var heroInner = new Grid();
            heroInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var matBar = BuildMatBar();
            Grid.SetRow(matBar, 0);
            heroInner.Children.Add(matBar);
            Grid.SetRow(heroScroll, 1);
            heroInner.Children.Add(heroScroll);
            BitmapSource heroArt = UiAssets.Load("panels/hero_panel.png");
            if (heroArt != null) heroPanel.Children.Add(UiAssets.NineSlice(heroArt, 24, 3));
            heroPanel.Children.Add(new Border { Padding = new Thickness(10), Child = heroInner });
            Grid.SetColumn(heroPanel, 0);
            body.Children.Add(heroPanel);

            // v1.9.5 — 보드 패널도 확정 프레임(board_panel)을 9-슬라이스로 깐다.
            var boardPanel = new Grid { ClipToBounds = true };
            // v1.8.7 — 빌런·메인 음모·부가 음모·하수인 줄은 스크롤 영역 밖에 고정한다.
            // (스크롤 영역 안에 있으면 조금만 스크롤해도 카드 윗부분이 패널 경계에 걸려 잘렸다.)
            var boardGrid = new Grid();
            boardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            boardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _boardTop = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            Grid.SetRow(_boardTop, 0);
            boardGrid.Children.Add(_boardTop);

            // v1.9.5 — 플레이 영역(동료·업그레이드·서포트 창)은 남은 공간의 세로 가운데에 두어
            //           위·아래 빈 간격을 같게 만든다. 작은 창에서 내용이 넘치면 이 때만 스크롤한다.
            _boardStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var playCenter = new Grid();
            playCenter.Children.Add(_boardStack);
            var playScroll = new ScrollViewer
            {
                // v1.9.12 — 동료·업그레이드·서포트 칸의 스크롤바는 보이지 않게 한다(휠 스크롤은 그대로).
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                Content = playCenter
            };
            var playArea = new Grid();
            playArea.Children.Add(playScroll);
            playArea.SizeChanged += (s, e) => playCenter.MinHeight = Math.Max(0, playArea.ActualHeight - 2);
            Grid.SetRow(playArea, 1);
            boardGrid.Children.Add(playArea);
            BitmapSource boardArt = UiAssets.Load("panels/board_panel.png");
            if (boardArt != null) boardPanel.Children.Add(UiAssets.NineSlice(boardArt, 28, 3));
            boardPanel.Children.Add(new Border { Padding = new Thickness(14, 12, 14, 6), Child = boardGrid });
            Grid.SetColumn(boardPanel, 1);
            body.Children.Add(boardPanel);

            Grid.SetRow(body, 1);
            _content.Children.Add(body);

            // ── 손패 (덱 UI 는 두지 않는다 — 카드는 화면 오른쪽 밖에서 날아온다)
            // v1.9.5 — 확정 손패 프레임(hand_panel) + 카드를 창 안에서 세로 가운데 정렬.
            // v2.0.1 — 매트 전환 화살표를 히어로 패널에서 손패 양옆으로 옮긴다(오른쪽 = Tab).
            var handRow = new Grid();
            handRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            handRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            handRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var arrowPrev = MatArrowPrev();
            arrowPrev.VerticalAlignment = VerticalAlignment.Center;
            arrowPrev.Margin = new Thickness(2, 0, 8, 0);
            Grid.SetColumn(arrowPrev, 0);
            handRow.Children.Add(arrowPrev);
            var arrowNext = MatArrowNext();
            arrowNext.VerticalAlignment = VerticalAlignment.Center;
            arrowNext.Margin = new Thickness(8, 0, 2, 0);
            Grid.SetColumn(arrowNext, 2);
            handRow.Children.Add(arrowNext);

            _handBox = new Grid { Margin = new Thickness(0) };
            var handScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                ClipToBounds = false
            };
            _handStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            handScroll.Content = _handStack;

            BitmapSource handArt = UiAssets.Load("panels/hand_panel.png");
            if (handArt != null) _handBox.Children.Add(UiAssets.NineSlice(handArt, 22, 3));
            _handBox.Children.Add(new Border { Padding = new Thickness(6), Child = handScroll });
            Grid.SetColumn(_handBox, 1);
            handRow.Children.Add(_handBox);
            Grid.SetRow(handRow, 2);
            _content.Children.Add(handRow);

            // ── 상태바
            var statusBar = new Border { Padding = new Thickness(18, 0, 18, 0) };
            _statusText = Theme.Txt("", 11.5, Theme.Dim);
            statusBar.Child = _statusText;
            Grid.SetRow(statusBar, 3);
            _content.Children.Add(statusBar);

            // ── 오버레이 레이어
            _overlay = new Grid { Background = null };
            outer.Children.Add(_overlay);

            _ghostLayer = new Canvas { IsHitTestVisible = false };
            _overlay.Children.Add(_ghostLayer);

            _bannerLayer = new Grid
            {
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 140)
            };
            var bannerStack = new StackPanel();
            _banner = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 52,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Gold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = 0,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 0, Opacity = 0.9 }
            };
            _bannerSub = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Text,
                HorizontalAlignment = HorizontalAlignment.Center,
                Opacity = 0
            };
            bannerStack.Children.Add(_banner);
            bannerStack.Children.Add(_bannerSub);
            _bannerLayer.Children.Add(bannerStack);
            _overlay.Children.Add(_bannerLayer);

            BuildPayBar();
            BuildChoiceBar();
            BuildLogPanel();

            _hover = new CardHoverLayer();
            _overlay.Children.Add(_hover);
            Panel.SetZIndex(_hover, 9000);   // 어떤 팝업 위에서도 상세가 앞에 보이게(v1.8.3)
            CardHover.Host = _hover;

            Content = outer;
        }

        private void BuildPayBar()
        {
            _payBar = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.96),
                BorderBrush = Theme.Justice,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 10, 18, 12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 70, 0, 0),
                Visibility = Visibility.Collapsed,
                Effect = Theme.Glow(Theme.Justice, 26, 0.35)
            };
            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            _payRemain = Theme.Num("비용 0/0", 26, Theme.Gold);
            head.Children.Add(_payRemain);
            sp.Children.Add(head);
            _paySub = Theme.Txt("", 12, Theme.Dim);
            _paySub.HorizontalAlignment = HorizontalAlignment.Center;
            _paySub.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(_paySub);
            _payOrgCards = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            sp.Children.Add(_payOrgCards);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            _btnPay = Theme.Button("지불하기", PaymentConfirm, Theme.Green, 13);
            _btnPayCancel = Theme.Button("취소", () => PaymentCancel(), Theme.Line, 13);
            _btnPayCancel.Margin = new Thickness(0);
            buttons.Children.Add(_btnPay);
            buttons.Children.Add(_btnPayCancel);
            sp.Children.Add(buttons);
            _payBar.Child = sp;
            _overlay.Children.Add(_payBar);
        }

        private void BuildChoiceBar()
        {
            _choiceBar = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.96),
                BorderBrush = Theme.Red,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 10, 18, 12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 70, 0, 0),
                Visibility = Visibility.Collapsed,
                Effect = Theme.Glow(Theme.Red, 26, 0.35)
            };
            var sp = new StackPanel();
            _choiceTitle = Theme.Txt("", 22, Theme.Red, true);
            _choiceTitle.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(_choiceTitle);
            _choiceDefense = Theme.Txt("", 14, Theme.Green, true);
            _choiceDefense.HorizontalAlignment = HorizontalAlignment.Center;
            _choiceDefense.Margin = new Thickness(0, 2, 0, 0);
            _choiceDefense.Visibility = Visibility.Collapsed;
            sp.Children.Add(_choiceDefense);
            _choiceHint = Theme.Txt("", 12, Theme.Dim);
            _choiceHint.HorizontalAlignment = HorizontalAlignment.Center;
            _choiceHint.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(_choiceHint);
            // 방어 창 전용 — 공격 키워드 줄(관통 · 원거리 등, 키워드별 색)과 ★ 부스트 내용.
            _choiceKeywords = Theme.Txt("", 12, Theme.Text, true);
            _choiceKeywords.HorizontalAlignment = HorizontalAlignment.Center;
            _choiceKeywords.TextAlignment = TextAlignment.Center;
            _choiceKeywords.Margin = new Thickness(0, 2, 0, 0);
            _choiceKeywords.Visibility = Visibility.Collapsed;
            sp.Children.Add(_choiceKeywords);
            _choiceBoostPanel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            sp.Children.Add(_choiceBoostPanel);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            _btnTakeHit = Theme.Button("그냥 맞기", ChoiceTakeHit, Theme.Red, 13);
            _btnChoiceCancel = Theme.Button("취소", ChoiceCancel, Theme.Line, 13);
            _btnChoiceCancel.Margin = new Thickness(0);
            buttons.Children.Add(_btnTakeHit);
            buttons.Children.Add(_btnChoiceCancel);
            sp.Children.Add(buttons);
            _choiceBar.Child = sp;
            _overlay.Children.Add(_choiceBar);
        }

        private static void SetButtonText(Border button, string text)
        {
            if (button == null) return;
            // v3.8 — 덱 버튼처럼 글자 앞에 카드 뒷면 그림을 붙인 버튼도 있다(묶음 안의 첫 글자를 찾는다).
            var tb = FirstText(button.Child);
            if (tb != null) tb.Text = text;
        }

        /// <summary>v3.8 — 요소 안(패널·테두리·내용 컨트롤)에서 첫 글자(TextBlock)를 찾는다.</summary>
        private static TextBlock FirstText(DependencyObject node)
        {
            if (node == null) return null;
            var t = node as TextBlock;
            if (t != null) return t;
            var panel = node as Panel;
            if (panel != null)
            {
                foreach (UIElement child in panel.Children)
                {
                    TextBlock hit = FirstText(child);
                    if (hit != null) return hit;
                }
                return null;
            }
            var border = node as Border;
            if (border != null) return FirstText(border.Child);
            var content = node as ContentControl;
            if (content != null) return FirstText(content.Content as DependencyObject);
            return null;
        }

        /// <summary>
        /// v3.8 피드백 — 조우 덱 장수 표시만 하는 작은 알약. 뒷면 더미 그림은 넣지 않는다.
        /// 카드 줄 왼쪽 위에 겹쳐 두어 플레이매트 카드 자리를 밀지 않는다(클릭도 가로채지 않는다).
        /// </summary>
        private static UIElement BuildEncounterDeckBadge(int count, string topName = null)
        {
            // 웨이브5 재검사 — 구역 스캔(29008): 이번 라운드 조우 덱 맨 위를 볼 수 있다.
            var label = Theme.Txt("조우 덱 " + count + (topName != null ? " · 맨 위: " + topName : ""), 11, Theme.Encounter, true);
            var badge = new Border
            {
                Background = Theme.Alpha(Theme.Ink, 0.55),
                BorderBrush = Theme.Alpha(Theme.Encounter, 0.55),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(4, 2, 0, 0),
                IsHitTestVisible = false,
                Opacity = 0.9,
                Child = label
            };
            return badge;
        }

        /// <summary>
        /// 승리 영역은 카드들을 보드에 늘어놓지 않고 조우 덱 오른쪽의 숫자 버튼으로 접어 둔다.
        /// 누르면 승리 영역 카드 목록 창이 열린다.
        /// </summary>
        /// <summary>게임에서 제거 영역 표시 — 누를 수 없는 장수 배지(확인 버튼을 만들지 않는다).</summary>
        private static UIElement BuildRemovedAreaBadge(int count)
        {
            var label = Theme.Txt("제거 " + count, 11, Theme.Dim, true);
            return new Border
            {
                Background = Theme.Alpha(Theme.Ink, 0.55),
                BorderBrush = Theme.Alpha(Theme.Dim, 0.55),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6, 2, 0, 0),
                IsHitTestVisible = false,
                Opacity = 0.9,
                Child = label
            };
        }

        private UIElement BuildVictoryDisplayButton(int count)
        {
            var button = Theme.Button("승리 " + count, OpenVictoryDisplay, Theme.Gold, 11);
            button.BorderThickness = new Thickness(1);
            button.CornerRadius = new CornerRadius(9);
            button.Padding = new Thickness(8, 2, 8, 2);
            button.Margin = new Thickness(6, 2, 0, 0);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.VerticalAlignment = VerticalAlignment.Top;
            button.ToolTip = Theme.Tip("승리", "누르면 승리 영역에 있는 카드를 볼 수 있습니다.", Theme.Gold);
            return button;
        }

        private void BuildLogPanel()
        {
            _logPanel = new Border
            {
                Width = 470,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Theme.Alpha(Theme.Bg, 0.97),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1, 0, 0, 0),
                Padding = new Thickness(14),
                Visibility = Visibility.Collapsed
            };
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var head = new Grid();
            head.Children.Add(Theme.Txt("전투 로그", 16, Theme.Blue, true));
            var close = Theme.Button("닫기", ToggleLog, Theme.Line, 13);
            close.Margin = new Thickness(0);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(close);
            g.Children.Add(head);
            _logText = new TextBlock
            {
                FontFamily = Theme.Font,
                FontSize = 12,
                Foreground = Theme.Text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0),
                LineHeight = 18
            };
            _logScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _logText };
            Grid.SetRow(_logScroll, 1);
            g.Children.Add(_logScroll);
            _logPanel.Child = g;
            _overlay.Children.Add(_logPanel);
        }

        // ──────────────────────────────────────────── 새 게임 / 멀리건

        private void NewGameFlow()
        {
            if (_engineBusy || _pay != null || _choice != null) return;
            DisarmAlly();
            CloseDiscardPile();
            if (_gameOverLayer != null)
            {
                _overlay.Children.Remove(_gameOverLayer);
                _gameOverLayer = null;
            }
            StartGame(_setup ?? new GameSetup());
        }

        /// <summary>
        /// 멀리건 창(딤 + 가운데 패널 + 140px 카드 줄 + [시작]) — 로컬 ShowMulligan 과 멀티 보드(호스트 로컬·게스트)가
        /// <b>같은 메서드</b>를 쓴다. 카드를 누르면 빨간 테두리·흑백으로 고르고, [시작]으로 확정한다.
        /// </summary>
        private Grid BuildMulliganOverlay(IList<Card> hand, int seatIndex, HashSet<string> selectedUids, Action<List<Card>> onConfirm)
        {
            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.66), IsHitTestVisible = true };

            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Blue,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Blue, 36, 0.35)
            };
            var outer = new StackPanel();
            panel.Child = outer;

            if (seatIndex >= 0)
            {
                // 듀오 — 지금 어느 플레이어의 손패를 고르는지 제목 옆에 번호로만 붙인다.
                var head = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                head.Children.Add(Theme.Txt("멀리건", 24, Theme.Blue, true));
                var who = Theme.Num(" · P" + (seatIndex + 1), 20, Theme.Gold);
                who.Margin = new Thickness(6, 0, 0, 0);
                head.Children.Add(who);
                outer.Children.Add(head);
            }
            else
            {
                outer.Children.Add(Theme.Txt("멀리건", 24, Theme.Blue, true));
            }

            var wrap = new WrapPanel { Margin = new Thickness(0, 14, 0, 0), MaxWidth = 1400 };
            foreach (Card c in hand)
            {
                var cv = new CardView(c, 140, false, true, CardCrop.Hand);
                var cell = new Border
                {
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(2),
                    Child = cv
                };
                Card card = c;
                CardView view = cv;
                if (selectedUids != null && selectedUids.Contains(card.Uid))
                {
                    cell.BorderBrush = Theme.Red;
                    view.SetGrayscale(true);
                }
                cv.Clicked += v =>
                {
                    if (selectedUids.Contains(card.Uid)) selectedUids.Remove(card.Uid);
                    else selectedUids.Add(card.Uid);
                    bool on = selectedUids.Contains(card.Uid);
                    cell.BorderBrush = on ? Theme.Red : Brushes.Transparent;
                    view.SetGrayscale(on);          // 교체할 카드는 흑백으로
                    Audio.Play(SoundKind.CardSnap);   // 카드 클릭음(2026-12-29)
                };
                wrap.Children.Add(cell);
            }
            outer.Children.Add(wrap);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var startBtn = Theme.BigButton("시작", () =>
            {
                if (onConfirm == null) return;
                var picked = new List<Card>();
                foreach (Card c in hand) if (selectedUids != null && selectedUids.Contains(c.Uid)) picked.Add(c);
                onConfirm(picked);
            }, Theme.Green);
            startBtn.Margin = new Thickness(0);
            startBtn.MinWidth = 180;
            buttons.Children.Add(startBtn);
            outer.Children.Add(buttons);

            var root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(panel);
            return root;
        }

        /// <summary>멀리건 — 메인 창의 최상위 오버레이에 띄운다. 호버 확대가 창 경계에 잘리지 않는다.</summary>
        private List<Card> ShowMulligan(PlayerState player = null)
        {
            var selected = new List<Card>();
            // v3.8 — 멀리건 창은 한 번에 하나만. (두 번 열리면 먼저 열린 대기가 영원히 남는다.)
            if (_mulliganOpen || OverlaysBlocked) return selected;
            _mulliganOpen = true;
            try
            {
                var picked = new HashSet<string>();
                IList<Card> hand = player != null ? player.Hand : _game.Hand;
                Grid root = BuildMulliganOverlay(hand, player != null ? player.Index : -1, picked, list =>
                {
                    selected = list;
                    Release();
                });
                _overlay.Children.Add(root);
                BringHoverToFront();
                CardHover.Host = _hover;
                CardHover.CurrentForm = Form.AlterEgo;
                Audio.Play(SoundKind.Reveal);

                Pump();

                _overlay.Children.Remove(root);
                if (_hover != null) _hover.Hide();
                CardHover.Host = _hover;
                return selected;
            }
            finally
            {
                _mulliganOpen = false;
            }
        }

        // ──────────────────────────────────────────── 새로 그리기

        public void Refresh()
        {
            _bv = BoardView.Live(_game);   // 보드 렌더러는 _bv 만 본다(로컬은 _game 래퍼, 멀티는 스냅샷 — BoardView.cs)
            CardHover.InGame = true;      // 인게임 — 지금 폼 효과만 컬러로
            CardHover.LiveGame = _game;   // v1.9.13 — 카드 상세가 보드의 실제 수치(아이언맨 손패 등)를 읽는다
            // v2.0 P4 — 카드 상세도 '보고 있는 플레이어' 기준으로 읽는다(1인이면 -1 = Active).
            CardHover.LiveViewIndex = IsDuo ? ViewIndex : -1;
            // 카드가 다시 그려지므로 남아 있는 호버 팝업은 닫는다.
            if (_hover != null) _hover.Hide();
            // v1.8.9 — 플레이매트를 벗어난 카드(버림·덱·제거)가 낡은 카운터·상태이상·임시 버프를 들고 있지 않게 한다.
            if (_game != null) _game.NormalizeOffFieldCards();
            // 날아가던 이동 비주얼은 원본 카드를 복원하고 걷어 낸다(카드 번식 방지).
            // 단, 연출이 아직 진행 중이면 그대로 두어 애니메이션이 끊기지 않게 한다(v1.8.2).
            // v1.8.8 — '처음부터' 리셋 중이면 진행 중이든 말든 즉시 걷어 낸다.
            if (_suppressDiscardAnim)
            {
                ClearTravelFx();
                ClearAllGhosts();
                _pending.Clear();
                _fxUntil = DateTime.MinValue;
                _flyIn.Clear();
                _drawStamp.Clear();
            }
            else ClearTravelFxIfIdle();
            HideZoom();
            // 사라지는 카드(장착물·하수인·이벤트 등)를 위한 위치 기록
            var before = new List<Snap>();
            // v1.8.8 — 리셋 중에는 이전 판 카드를 '사라지는 카드'로 잡지 않는다(버려짐 연출·대기 없이 싹 바로).
            if (!_suppressDiscardAnim)
            {
                // v1.9.7 — 위치를 기록하기 전에 레이아웃을 확정한다. 갱신이 겹치면 아직 배치가 끝나지 않은
                // 카드의 좌표가 (0,0)/이전 위치로 남아, 그 자리에서 사라지는 연출이 나던 문제를 막는다.
                try { if (_overlay != null) _overlay.UpdateLayout(); } catch { }
                foreach (KeyValuePair<string, CardView> kv in _views)
                {
                    Snap s = Snapshot(kv.Value);
                    if (s != null) before.Add(s);
                }
            }

            _views.Clear();
            _refreshErrors.Clear();

            // v1.9.8 — 구역별로 따로 감싼다.
            //  (예전에는 한 try 안에 전부 들어 있어서, 카드 한 장을 그리다 예외가 나면 그 뒤 구역
            //   (보드·핸드)이 아예 그려지지 않았다. 그 상태로 아래 PlayDestroyed 가 돌면서
            //   '화면에 없는 카드 = 사라진 카드'로 오해해 보드·핸드 카드를 전부 날려 버렸다 —
            //   야간 간호사·하이드라 폭파병 뒤에 플레이 매트와 손패가 통째로 날아가던 증상.)
            //
            // v2.0 P4 — 듀오에서는 **보고 있는 플레이어** 기준으로 그린다(8.1 D-6).
            // 그리는 동안에만 Active 를 그 플레이어로 옮기고, 끝나면 엔진이 쓰던 값으로 반드시 되돌린다.
            // (엔진의 Hand·Play·Identity·Form 같은 호환 프로퍼티가 그대로 그 플레이어의 것이 된다.)
            int savedActiveIndex = _game != null && _game.Players.Count > 0 ? _game.ActiveIndex : 0;
            _actingIndex = savedActiveIndex;   // v2.0 P4 — 턴 종료 라벨은 '진짜 차례' 기준
            bool viewScoped = _game != null && _game.PlayerCount > 1 && ViewIndex != savedActiveIndex;
            if (viewScoped)
            {
                _game.ActiveIndex = ViewIndex;
                _inViewScope = true;
                CardHover.CurrentForm = _game.Form;
            }
            try
            {
                SafeRefresh(RefreshTop, "상단");
                SafeRefresh(RefreshHero, "영웅");
                SafeRefresh(RefreshMatBar, "매트");
                SafeRefresh(RefreshBoard, "보드");
                SafeRefresh(RefreshHand, "손패");
                SafeRefresh(RefreshLog, "로그");
                SafeRefresh(RefreshPileButtons, "더미");
                SafeRefresh(ApplyPendingAnims, "연출");
                SafeRefresh(ReapplyArmed, "행동 대기");
                SafeRefresh(RefreshFocusCard, "조우 카드");
                SafeRefresh(() => { if (_pay != null) ApplyPaymentHighlights(); }, "결제");
                SafeRefresh(() => { if (_choice != null) ApplyChoiceHighlights(); }, "선택");
            }
            finally
            {
                if (viewScoped)
                {
                    _game.ActiveIndex = savedActiveIndex;
                    _inViewScope = false;
                }
            }

            if (_refreshErrors.Count > 0)
            {
                // 갱신이 실패한 상태에서 '사라진 카드' 연출을 돌리면 멀쩡한 카드까지 전부
                // 날아가 버린다. 실패했을 때는 버림 연출을 생략하고 오류만 남긴다.
                string err = string.Join(" / ", _refreshErrors);
                if (_statusText != null) _statusText.Text = "화면 갱신 오류: " + err;
                // 같은 오류를 매번 로그에 쌓지 않는다 — 바뀔 때만 한 줄 남겨 전투 로그에서 확인할 수 있게.
                if (_game != null && !string.Equals(err, _lastRefreshError, StringComparison.Ordinal))
                {
                    _lastRefreshError = err;
                    _game.Log.Add("[화면] 갱신 오류 — " + err);
                }
            }
            else
            {
                _lastRefreshError = null;
                // 버림 연출 자체의 예외도 화면 전체를 막지 않게 따로 감싼다.
                try { PlayDestroyed(before); }
                catch (Exception ex) { if (_statusText != null) _statusText.Text = "버림 연출 오류: " + ex.Message; }
            }
        }

        /// <summary>v1.9.8 — 마지막으로 전투 로그에 남긴 화면 갱신 오류(같은 오류 반복 기록 방지).</summary>
        private string _lastRefreshError;

        /// <summary>v1.9.8 — 갱신 한 구역을 따로 실행한다. 한 구역이 실패해도 나머지는 그대로 그린다.</summary>
        private readonly List<string> _refreshErrors = new List<string>();

        private void SafeRefresh(Action step, string label)
        {
            if (step == null) return;
            try { step(); }
            catch (Exception ex)
            {
                _refreshErrors.Add(label + ": " + ex.Message);
            }
        }

        /// <summary>
        /// v1.9.8 — 카드 하나를 만들다 실패해도 그 카드만 빠지고 나머지 카드·패널은 그대로 그린다.
        /// (카운터 토큰처럼 카드 한 장에서 나는 예외가 보드 전체를 지우지 않게 한다.)
        /// </summary>
        private void TryCard(Action build, string label)
        {
            if (build == null) return;
            try { build(); }
            catch (Exception ex)
            {
                _refreshErrors.Add(label + ": " + ex.Message);
            }
        }

        private sealed class Snap
        {
            public string Uid;
            public string Code;
            public Rect Bounds;
        }

        private Snap Snapshot(CardView v)
        {
            if (v == null || v.Card == null || _overlay == null) return null;
            if (v.ActualWidth <= 0 || v.ActualHeight <= 0) return null;
            try
            {
                Point p = v.TranslatePoint(new Point(0, 0), _overlay);
                // v1.9.7 — 화면 밖/미배치(NaN·음수) 좌표는 버린다. 그런 좌표로 사라지는 연출을 그리면
                //          0,0(히어로 카드 옆)에서 카드가 사라지는 것처럼 보였다.
                if (double.IsNaN(p.X) || double.IsNaN(p.Y)) return null;
                double ow = _overlay.ActualWidth > 1 ? _overlay.ActualWidth : Width;
                double oh = _overlay.ActualHeight > 1 ? _overlay.ActualHeight : Height;
                // 인게임 카드는 항상 창 여백(14/10) 안쪽에 그려진다 — (0,0) 부근은 미배치/탈부착된 뷰다.
                if (p.X < 2 || p.Y < 2 || p.X > ow || p.Y > oh) return null;
                return new Snap { Uid = v.Card.Uid, Code = v.Card.Def.Code, Bounds = new Rect(p, new Size(v.ActualWidth, v.ActualHeight)) };
            }
            catch { return null; }
        }

        /// <summary>이번 갱신에서 사라진 카드에 페이드/축소 연출을 얹는다.</summary>
        private void PlayDestroyed(List<Snap> before)
        {
            int handFlown = 0;
            foreach (Snap s in before)
            {
                // 격파 연출(부서짐)을 이미 재생한 카드는 버림 페이드를 겹치지 않는다.
                if (_defeatedUids.Contains(s.Uid)) continue;
                if (_views.ContainsKey(s.Uid)) continue;
                if (IsInHandArea(s.Bounds))
                {
                    // v1.8.7 — 손패에서 버려지는 카드는 '손패에서 날아가 사라지는' 연출을 보여 준다.
                    GhostFlyFromHand(s.Code, s.Bounds, handFlown++);
                }
                else
                {
                    GhostFade(s.Code, s.Bounds);
                }
            }
            // 날아가는 연출이 끝난 뒤에 다음 단계로 넘어가도록 잠깐 기다린다.
            // (결제 중 카드 소모는 손패에서 빠지는 것이 당연하므로 기다리지 않는다.)
            _defeatedUids.Clear();   // 이번 갱신에서 판정이 끝났다 — 다음 판/같은 uid 재등장에 남기지 않는다
            if (handFlown > 0 && _pay == null && _choice == null && (_game == null || !_game.PayingCost))
                PauseRaw(Math.Min(760, 520 + handFlown * 60));
        }

        /// <summary>이 카드가 손패 영역(화면 아래 카드 줄)에 있던 것인가.</summary>
        private bool IsInHandArea(Rect r)
        {
            try
            {
                if (_handBox == null || _overlay == null || _handBox.ActualHeight < 8) return false;
                Point p = _handBox.TranslatePoint(new Point(0, 0), _overlay);
                var hand = new Rect(p, new Size(Math.Max(1, _handBox.ActualWidth), Math.Max(1, _handBox.ActualHeight)));
                return hand.Contains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            }
            catch { return false; }
        }

        /// <summary>
        /// v1.8.7 — 손패 카드가 버려질 때: 잠깐 떠오른 뒤 아래쪽 버린 카드 더미로 날아가며 사라진다.
        /// (예전에는 제자리에서 흐려지기만 해서 '카드가 버려졌다'는 것이 잘 보이지 않았다.)
        /// </summary>
        private void GhostFlyFromHand(string code, Rect r, int index)
        {
            try
            {
                BitmapSource bmp = CardView.LoadImage(code);
                if (bmp == null || r.Width <= 4) return;
                var ghost = new Image
                {
                    Source = bmp,
                    Width = r.Width,
                    Height = r.Height,
                    Stretch = Stretch.UniformToFill,
                    IsHitTestVisible = false,
                    Opacity = 0.98
                };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                var sc = new ScaleTransform(1, 1);
                var tr = new TranslateTransform(0, 0);
                var rot = new RotateTransform(0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                group.Children.Add(tr);
                ghost.RenderTransform = group;
                ghost.RenderTransformOrigin = new Point(0.5, 0.5);
                ghost.Effect = Theme.Glow(Theme.Gold, 18, 0.35);
                Canvas.SetLeft(ghost, r.X);
                Canvas.SetTop(ghost, r.Y);
                Panel.SetZIndex(ghost, 820);
                _ghostLayer.Children.Add(ghost);

                // 1) 살짝 떠오르며 기울고 → 2) 손패에서 위로 날아가 작아지며 사라진다.
                //    (손패는 화면 맨 아래라 아래로 보내면 순식간에 화면 밖으로 사라져 보이지 않는다.)
                double hoverY = -26 - index * 10;
                var rise = new DoubleAnimationUsingKeyFrames();
                rise.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                rise.KeyFrames.Add(new EasingDoubleKeyFrame(hoverY, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                rise.KeyFrames.Add(new EasingDoubleKeyFrame(hoverY - 150, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(560)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
                tr.BeginAnimation(TranslateTransform.YProperty, rise);

                var tilt = new DoubleAnimation(0, -9, TimeSpan.FromMilliseconds(170)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                rot.BeginAnimation(RotateTransform.AngleProperty, tilt);

                var shrink = new DoubleAnimationUsingKeyFrames();
                shrink.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                shrink.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
                shrink.KeyFrames.Add(new EasingDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(560)))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);

                var fade = new DoubleAnimationUsingKeyFrames();
                fade.KeyFrames.Add(new EasingDoubleKeyFrame(0.98, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                fade.KeyFrames.Add(new EasingDoubleKeyFrame(0.98, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(330))));
                fade.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600))));
                fade.Completed += (s2, e2) => _ghostLayer.Children.Remove(ghost);
                ghost.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        private void GhostFade(string code, Rect r)
        {
            try
            {
                BitmapSource bmp = CardView.LoadImage(code);
                if (bmp == null || r.Width <= 4) return;
                var ghost = new Image
                {
                    Source = bmp,
                    Width = r.Width,
                    Height = r.Height,
                    Stretch = Stretch.UniformToFill,
                    IsHitTestVisible = false,
                    Opacity = 0.95
                };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                var sc = new ScaleTransform(1, 1);
                var tr = new TranslateTransform(0, 0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(tr);
                ghost.RenderTransform = group;
                ghost.RenderTransformOrigin = new Point(0.5, 0.5);
                Canvas.SetLeft(ghost, r.X);
                Canvas.SetTop(ghost, r.Y);
                _ghostLayer.Children.Add(ghost);

                var fade = new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                var shrink = new DoubleAnimation(1.0, 0.6, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                var up = new DoubleAnimation(0, -26, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                fade.Completed += (s, e) => _ghostLayer.Children.Remove(ghost);
                ghost.BeginAnimation(OpacityProperty, fade);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
                tr.BeginAnimation(TranslateTransform.YProperty, up);
            }
            catch { }
        }

        private void RefreshTop()
        {
            if (_bv == null || _bv.MainScheme == null) return;
            if (_bv.GameEnded)
            {
                _roundText.Text = "라운드 " + _bv.Round;
                _phaseText.Text = _bv.PlayerWon ? "승리!" : "패배";
                _phaseText.Foreground = _bv.PlayerWon ? Theme.Gold : Theme.Red;
                return;
            }
            _roundText.Text = "라운드 " + _bv.Round;
            bool player = _bv.Phase == Phase.Player;
            _phaseText.Text = player ? "플레이어 단계" : "빌런 단계";
            _phaseText.Foreground = player ? Theme.Green : Theme.Red;
            if (_bv.Log.Count > 0) _statusText.Text = RichText.Plain(_bv.Log[_bv.Log.Count - 1]);
        }

        private void RefreshHero()
        {
            UiTree.Clear(_heroStack);
            // v3.5 — 진행도 초기화 등 게임이 아직/더 이상 없는 상태에서의 null 참조 방지.
            if (_bv == null || _bv.Identity == null || _bv.HeroDef == null || _bv.AlterDef == null) return;

            bool hero = _bv.Form == Form.Hero;
            string code = hero ? _bv.HeroDef.Code : _bv.AlterDef.Code;
            var def = CardDatabase.Get(code);
            var identityCard = new Card(def)
            {
                Uid = _bv.Identity.Uid,
                MaxHp = def.Hp,
                Damage = _bv.Identity.Damage,
                Exhausted = _bv.Identity.Exhausted,
                Status = _bv.Identity.Status,
                Counters = _bv.Identity.Counters,
                StunCards = _bv.Identity.StunCards,
                ConfuseCards = _bv.Identity.ConfuseCards,
                Zone = Zone.Play
            };
            var view = new CardView(identityCard, 214, false, true, CardCrop.Hand) { HorizontalAlignment = HorizontalAlignment.Center };
            Panel.SetZIndex(view, 10);      // 확대/부유 시 아래 영웅 이름 위로 올라오게
            view.Clicked += OnCardClicked;
            view.Hovered += v => TiltArmedToward(v);
            view.Unhovered += v => UntiltArmed();
            _heroStack.Children.Add(view);
            _views[identityCard.Uid] = view;

            // v3.13.3 — 영웅(아이덴티티)에게 장착된 **업그레이드**(명예 어벤져 03025 · 위대한 거미줄의 전사 30029 등)는
            //  영웅 카드 밑이 아니라 플레이 영역의 '업그레이드' 칸에 보여 준다(오상 님 요청: "업글칸에 있어야지").
            //  동료에게 붙은 장착 카드는 그 동료 밑 탭으로 그대로 남는다.
            //  업그레이드가 아닌 아이덴티티 장착 카드가 있으면 예전처럼 영웅 카드 아래에 보여 준다.
            var nonUpgradeAttach = _bv.Identity.Attachments.Where(a => a.Def == null || a.Def.Kind != CardType.Upgrade).ToList();
            // 구간16 P5 — 복종의 물약·독은 "아무 플레이어나" 해제할 수 있어, 다른 플레이어
            // 아이덴티티에 붙어 있어도 내 턴에 눌러 해제할 수 있게 함께 보여 준다.
            foreach (var other in _bv.Players)
            {
                if (other == null || other == _bv.Active || other.Identity == null) continue;
                foreach (Card a in other.Identity.Attachments)
                    if (_bv.IsAnyPlayerRemovableAttachment(a) && !nonUpgradeAttach.Contains(a))
                        nonUpgradeAttach.Add(a);
            }
            if (nonUpgradeAttach.Count > 0)
            {
                var heroAttach = new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 6, 0, 0)
                };
                foreach (Card a in nonUpgradeAttach)
                {
                    var av = new CardView(a, 66, false, true, CardCrop.Tight) { Margin = new Thickness(2, 0, 2, 2) };
                    av.Clicked += OnCardClicked;
                    AttachHover(av);
                    heroAttach.Children.Add(av);
                    _views[a.Uid] = av;
                }
                _heroStack.Children.Add(heroAttach);
            }

            // v3.8 — 아이덴티티 위에 뒷면으로 놓인 부스트 카드(베놈 '우리 좀 내버려 둬!') — 주황 뒷면으로
            if (_bv.Active.SmIdentityBoosts.Count > 0)
            {
                var identityBoosts = new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                foreach (Card b in _bv.Active.SmIdentityBoosts)
                {
                    Border plate = CardView.BackPlate(true, 30, 30 / 0.7161, 4);
                    plate.Margin = new Thickness(2, 0, 2, 2);
                    identityBoosts.Children.Add(plate);
                }
                _heroStack.Children.Add(identityBoosts);
            }

            // v1.8.3 — 카드 밑 이름 텍스트는 표시하지 않는다.

            int max = _bv.Identity.MaxHp;
            int dmg = _bv.Identity.Damage;
            int hp = max - dmg;
            // v1.9.5 — 영웅 체력바는 영웅 카드 가로폭(214)에 딱 맞춰 바로 아래에 붙인다(확정 스펙).
            double ratio = max > 0 ? Math.Max(0, (double)hp / max) : 0;
            var bar = Theme.BarStretch(24, ratio, 0, Theme.HealthBar, Theme.ShieldBar, hp + " / " + max);
            bar.Width = 214;
            bar.HorizontalAlignment = HorizontalAlignment.Center;
            bar.Margin = new Thickness(0, 6, 0, 0);
            Panel.SetZIndex(bar, 20);
            _heroStack.Children.Add(bar);

            // v1.9.5 — 체력바 아래 보정 배지(공 → 저 → 방).
            //   배지가 없어도 높이 24 자리를 늘 비워 두어 아래 버튼이 밀리지 않는다.
            {
                int batk, bthw, bdef;
                HeroBonuses(out batk, out bthw, out bdef);
                var bonusSlot = new Grid { Height = 24, Margin = new Thickness(0, 2, 0, 0) };
                UIElement badges = BonusBadges(batk, bthw, bdef);
                if (badges != null) bonusSlot.Children.Add(badges);
                _heroStack.Children.Add(bonusSlot);
            }

            // 상태 (아이콘 위에 마우스를 대면 효과 설명)
            // v1.8.5 — 소진·상태이상이 생겨도 아래 버튼이 밀리지 않게 '고정 높이' 칸을 늘 둔다(경계선은 보이지 않게).
            var stats = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), Height = 34, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            // 기절·혼란·강인함은 카드 위 상단 오른쪽 토큰으로 보여 준다(v1.9.5) — 여기서는 중복 표시하지 않는다.
            // v3.15.1 — [[비행]] 특성은 하늘색 알약으로 소진·상태 알약과 같은 줄에 붙인다.
            //  기본 특성(스펙트럼 21001a)과 카드로 얻은 특성(묠니르 06009 · 레비테이션 망토 09009 · 스카이 사이클 04015 ·
            //  코스믹 플라이트 01017 등 → Aerial 프로퍼티)을 모두 포함한다.
            {
                bool flying = _bv.Identity != null &&
                    (_bv.HasTrait(_bv.Identity, "Aerial") || (_bv.Active != null && _bv.Active.Aerial));
                if (flying)
                {
                    var fly = Theme.Pill("비행", Theme.Sky);
                    fly.Margin = new Thickness(0, 0, 4, 4);
                    fly.ToolTip = Theme.Tip("비행", "[[비행]] 특성을 가진 상태입니다.", Theme.Sky);
                    ToolTipService.SetInitialShowDelay(fly, 100);
                    ToolTipService.SetShowDuration(fly, 20000);
                    stats.Children.Add(fly);
                }
            }
            // 명예 어벤져 등으로 얻은 특성
            foreach (string tr in _bv.Identity.GrantedTraits)
            {
                // v3.15.1 — [[비행]] 은 위의 하늘색 알약으로만 보여 준다(금색 알약과 중복 금지).
                if (string.Equals(tr, "Aerial", StringComparison.OrdinalIgnoreCase)) continue;
                var pill = Theme.Pill(Game.TraitNameKo(tr), Theme.Gold);
                pill.Margin = new Thickness(0, 0, 4, 4);
                pill.ToolTip = Theme.Tip("획득 특성", $"다른 카드의 효과로 [[{Game.TraitNameKo(tr)}]] 특성을 얻었습니다.", Theme.Gold);
                stats.Children.Add(pill);
            }
            if (_bv.Identity.Exhausted) stats.Children.Add(Theme.Pill("소진", Theme.Dim));
            // v3.1 — 워 머신 탄약 · 비전 밀도 형태 · 발키리 죽음의 빛
            if (_bv.IsWarMachine)
            {
                var ammo = Theme.Pill("탄약 " + _bv.WmAmmo, Theme.Gold);
                ammo.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(ammo);
            }
            if (_bv.IsVision)
            {
                var dens = Theme.Pill(_bv.VisionDense ? "밀집" : "비실체", Theme.Sky);
                dens.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(dens);
            }
            // v3.9 — 섀도우캣 질량 형태 · 콜로서스 강인함 장수
            if (_bv.IsShadowcat)
            {
                var mass = Theme.Pill(_bv.W6Phased ? "위상 상태" : "고체 상태", Theme.Sky);
                mass.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(mass);
            }
            if (_bv.IsPhoenix && _bv.W63ForceFront != null)   // v3.12 피닉스 포스 — 억제/해방 + 파워 카운터
            {
                var pf = Theme.Pill((_bv.W63Unleashed ? "해방 " : "억제 ") + _bv.W63ForceFront.Counters, Theme.Gold);
                pf.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(pf);
            }
            if (_bv.IsColossus && _bv.Identity != null && _bv.Identity.ToughCards > 1)
            {
                var tpill = Theme.Pill("강인함 " + _bv.Identity.ToughCards, Theme.Gold);
                tpill.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(tpill);
            }
            // v3.4 — 아이언하트 진척 카운터 · 스파이더햄 카툰 카운터
            if (_bv.IsIronheart)
            {
                var pg = Theme.Pill("진척 " + _bv.W5FProgress, Theme.Gold);
                pg.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(pg);
            }
            if (_bv.IsSpiderHam)
            {
                var tn = Theme.Pill("카툰 " + _bv.W5FToon, Theme.Gold);
                tn.Margin = new Thickness(0, 0, 4, 4);
                stats.Children.Add(tn);
            }
            // v1.8.5 — 상태가 없어도 같은 높이의 빈 칸을 둔다(버튼이 위아래로 움직이지 않는다).
            _heroStack.Children.Add(stats);
            // v3.13 — 스톰: 지금 날씨와 날씨 덱 상태를 한 줄로(설명 없이 이름만).
            if (_bv.IsStorm) _heroStack.Children.Add(WeatherStrip());

            // 행동 — 히어로 카드를 클릭해 보드에서 직접 조작한다. 변신·회복·고유 능력은 버튼.
            // v2.0 P4 — 듀오에서 다른 플레이어의 매트를 보고 있으면 그 플레이어의 버튼은 쓸 수 없다.
            bool playerPhase = _bv.Phase == Phase.Player && !_bv.GameEnded && ViewingActive;
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };

            if (_bv.IsGuest)
            {
                // ── 멀티(PC 호스트 로컬 · PC 게스트) — 같은 ActionButton·같은 자리. 누르면 엔진 대신 호스트로 명령이 간다.
                bool usedForm = _bv.FormChangedThisRound;
                _btnFlip = ActionButton("변신", GuestHeroFlip, Theme.Purple, usedForm, playerPhase && !usedForm);
                _btnFlip.ToolTip = Theme.Tip("변신",
                    "이번 라운드에 한 번만 형태를 바꿀 수 있습니다.", Theme.Purple);
                actions.Children.Add(_btnFlip);
                // 고유 능력 — 이름은 스냅샷이 지금 폼 본문에서 뽑아 준 이름(heroPowerName).
                if (_bv.GuestPowerAvailable)
                {
                    string label = !string.IsNullOrEmpty(_bv.GuestPowerName) ? _bv.GuestPowerName : (hero ? "영능" : "일상 능력");
                    bool usedPower = _bv.GuestPowerUsed;
                    var abtn = ActionButton(label, () => GuestSendCmd(hero ? "heroAbility" : "alterAbility"), Theme.Sky, usedPower, playerPhase && !usedPower);
                    actions.Children.Add(abtn);
                }
                if (!hero)
                {
                    bool canHeal = playerPhase && !_bv.Identity.Exhausted && _bv.Identity.Damage > 0;
                    var heal = ActionButton("회복", () => GuestSendCmd("recover"), Theme.Green, false, canHeal);
                    heal.ToolTip = Theme.Tip("회복", $"피해를 {_bv.HeroRec}점 치료합니다. (회복력 {_bv.HeroRec}, 일상 형태)", Theme.Green);
                    actions.Children.Add(heal);
                }
            }
            else if (_bv.IsThreeForm)
            {
                // v1.9.2 — 3면 영웅(앤트맨·와스프): 현재 면을 뺀 나머지 2개 버튼만 보여 준다.
                bool usedForm = _bv.FormChangedThisRound;
                if (_bv.Form == Form.AlterEgo || _bv.Size == HeroSize.Tiny)
                {
                    var giantBtn = ActionButton("자이언트", () => Do(() => _game.ChangeHeroForm(true)), Theme.Purple,
                        false, playerPhase && !usedForm);
                    giantBtn.ToolTip = Theme.Tip("자이언트", "자이언트 히어로 형태로 전환합니다. (턴당 1회)", Theme.Purple);
                    actions.Children.Add(giantBtn);
                }
                if (_bv.Form == Form.AlterEgo || _bv.Size == HeroSize.Giant)
                {
                    var tinyBtn = ActionButton("타이니", () => Do(() => _game.ChangeHeroForm(false)), Theme.Purple,
                        false, playerPhase && !usedForm);
                    tinyBtn.ToolTip = Theme.Tip("타이니", "타이니 히어로 형태로 전환합니다. (턴당 1회)", Theme.Purple);
                    actions.Children.Add(tinyBtn);
                }
                if (_bv.Form == Form.Hero)
                {
                    var alterBtn = ActionButton("일상", () => Do(() => _game.ChangeToAlterEgo()), Theme.Blue,
                        false, playerPhase && !usedForm);
                    alterBtn.ToolTip = Theme.Tip("일상", "일상 형태로 전환합니다. (턴당 1회)", Theme.Blue);
                    actions.Children.Add(alterBtn);
                }
                _btnFlip = null;
            }
            else if (_bv.IsAngelThreeForm)
            {
                // v3.16.2 — 엔젤(일상 / 엔젤 / 아크엔젤): 현재 면을 뺀 나머지 두 면 버튼만 보여 준다.
                bool usedForm = _bv.FormChangedThisRound;
                string now = _bv.Form == Form.AlterEgo ? "alter"
                    : _bv.HeroDef != null && _bv.HeroDef.Code == "42001c" ? "archangel" : "angel";
                if (now != "angel")
                {
                    var angelBtn = ActionButton("엔젤", () => Do(() => _game.ChangeAngelForm("angel")), Theme.Purple,
                        false, playerPhase && !usedForm);
                    angelBtn.ToolTip = Theme.Tip("엔젤", "엔젤 히어로 형태로 전환합니다. (턴당 1회)", Theme.Purple);
                    actions.Children.Add(angelBtn);
                }
                if (now != "archangel")
                {
                    var archBtn = ActionButton("아크엔젤", () => Do(() => _game.ChangeAngelForm("archangel")), Theme.Purple,
                        false, playerPhase && !usedForm);
                    archBtn.ToolTip = Theme.Tip("아크엔젤", "아크엔젤 히어로 형태로 전환합니다. (턴당 1회)", Theme.Purple);
                    actions.Children.Add(archBtn);
                }
                if (now != "alter")
                {
                    var alterBtn = ActionButton("일상", () => Do(() => _game.ChangeAngelForm("alter")), Theme.Blue,
                        false, playerPhase && !usedForm);
                    alterBtn.ToolTip = Theme.Tip("일상", "일상 형태로 전환합니다. (턴당 1회)", Theme.Blue);
                    actions.Children.Add(alterBtn);
                }
                _btnFlip = null;
            }
            else
            {
                _btnFlip = ActionButton("변신", () => Do(() => _game.FlipForm()), Theme.Purple,
                    _bv.FormChangedThisRound, playerPhase && !_bv.FormChangedThisRound);
                _btnFlip.ToolTip = Theme.Tip("변신",
                    "이번 라운드에 한 번만 형태를 바꿀 수 있습니다.", Theme.Purple);
                actions.Children.Add(_btnFlip);
            }

            if (!_bv.IsGuest)
            {
                // 고유 능력 — 폼별로 버튼을 자동으로 붙인다(v1.8.2에서 누락된 영웅 능력 버튼 전수 연결).
                foreach (var ab in AbilityButtons(hero))
                {
                    var btn = ActionButton(ab.Label, ab.Action, ab.Accent, ab.Used, playerPhase && !ab.Used);
                    actions.Children.Add(btn);
                }
                if (!hero)
                {
                    // 회복 — 일상 형태일 때만 나타난다(클릭하면 회복).
                    bool canHeal = playerPhase && !_bv.Identity.Exhausted && _bv.Identity.Damage > 0;
                    var heal = ActionButton("회복", () => Do(() => _game.Recover()), Theme.Green, false, canHeal);
                    heal.ToolTip = Theme.Tip("회복", $"피해를 {_bv.HeroRec}점 치료합니다. (회복력 {_bv.HeroRec}, 일상 형태)", Theme.Green);
                    actions.Children.Add(heal);
                }
            }
            _heroStack.Children.Add(actions);

            _btnEnd = Theme.Button(TurnEndLabel(), OnEndTurnClick, Theme.Gold, 16);
            _btnEnd.Margin = new Thickness(0, 10, 0, 0);
            _btnEnd.Padding = new Thickness(16, 12, 16, 12);
            _heroStack.Children.Add(_btnEnd);

            // 덱 | 버린 카드 — 턴 종료 버튼 바로 밑에 반씩 나눠 둔다(v1.8.2)
            var piles = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            piles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            piles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _btnDeck = Theme.Button("덱 (" + _bv.DeckCount + ")", OpenDeckPile, Theme.Line, 14);
            _btnDeck.Margin = new Thickness(0, 0, 4, 0);
            // v3.8 피드백 — 덱 버튼 앞의 파란 뒷면 썸네일은 넣지 않는다(예전의 깔끔한 버튼 그대로).
            piles.Children.Add(_btnDeck);
            _btnDiscard = Theme.Button("버린 카드 (" + _bv.DiscardCount + ")", OpenDiscardPileList, Theme.Line, 14);
            _btnDiscard.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(_btnDiscard, 1);
            piles.Children.Add(_btnDiscard);
            _heroStack.Children.Add(piles);
            // v3.16.9 — 매직: "덱 맨 위 카드를 앞면으로 두고 플레이한다"를 화면에 보여 준다.
            if (_bv.HasMagikTop && _bv.MagikTopCard != null)
            {
                var topRow = new StackPanel
                {
                    Margin = new Thickness(0, 10, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                var topTitle = Theme.Txt("덱 맨 위", 12.5, Theme.Blue, true);
                topTitle.HorizontalAlignment = HorizontalAlignment.Center;
                topRow.Children.Add(topTitle);
                var topView = new CardView(_bv.MagikTopCard, 96, false, true, CardCrop.Tight)
                {
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                AttachHover(topView);
                topRow.Children.Add(topView);
                _views[_bv.MagikTopCard.Uid] = topView;
                _heroStack.Children.Add(topRow);
            }
            // v1.8.5 — 닥터 스트레인지의 [[인보케이션]] 덱은 '덱 | 버린 카드' 밑에 둔다(설명 없이 제목 + 카드 이미지만).
            // v1.8.6 — 인보케이션 덱은 가운데 정렬. 버린 더미는 보드에 따로 띄우지 않고
            //          '버린 카드' 창의 '인보케이션 버린 더미' 칸에서 본다.
            // v3.7 (0-21) — 발키리 '죽음의 빛'처럼 덱 밖에 따로 놓는 특수 카드도 같은 자리에 그린다.
            var outOfDeck = _bv.OutOfDeckPlayerCards;
            if (_bv.InvocationTop != null || _bv.InvocationDiscard.Count > 0 || outOfDeck.Count > 0)
            {
                var inv = new StackPanel
                {
                    Margin = new Thickness(0, 10, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                if (_bv.InvocationTop != null || _bv.InvocationDiscard.Count > 0)
                {
                    var invTitle = Theme.Txt("인보케이션 덱", 12.5, Theme.Blue, true);
                    invTitle.HorizontalAlignment = HorizontalAlignment.Center;
                    inv.Children.Add(invTitle);
                }
                var invRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                if (_bv.InvocationTop != null)
                {
                    var iv = new CardView(_bv.InvocationTop, 96, false, true, CardCrop.Tight)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    AttachHover(iv);
                    invRow.Children.Add(iv);
                    _views[_bv.InvocationTop.Uid] = iv;
                }
                foreach (Card special in outOfDeck)
                {
                    var sv = new CardView(special, 96, false, true, CardCrop.Tight)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    AttachHover(sv);
                    invRow.Children.Add(sv);
                    _views[special.Uid] = sv;
                }
                inv.Children.Add(invRow);
                _heroStack.Children.Add(inv);
            }

            Theme.Enable(_btnEnd, playerPhase);
        }

        private sealed class AbilityButton
        {
            public string Label;
            public Action Action;
            public Brush Accent;
            public bool Used;
        }

        /// <summary>지금 폼에서 쓸 수 있는 고유 능력 버튼 목록 — 설명 없이 이름만.</summary>
        private List<AbilityButton> AbilityButtons(bool heroForm)
        {
            var list = new List<AbilityButton>();
            if (heroForm)
            {
                switch (_game.HeroDef.Code)
                {
                    case "01010a": list.Add(new AbilityButton { Label = "재충전", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                    // v3.13.8 — 호크아이(04001a) '쾌속 사격'(소진 → 활 준비). 버튼이 없어 쓸 수 없었다.
                    case "04001a": list.Add(new AbilityButton { Label = "쾌속 사격", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky, Used = _game.Identity != null && _game.Identity.Exhausted }); break;
                    case "03001a": list.Add(new AbilityButton { Label = "하루 종일!", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                    case "09001a": list.Add(new AbilityButton { Label = "주문 숙련", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                    // v3.0 — 아담 워록 전투 마법사
                    // v3.7 (4-1) — 스펙트럼 '에너지 변환'은 히어로 면으로 전환할 때 강제 반응으로 1번만 발동한다.
                    //  (수동 버튼으로 무한히 형태를 바꾸지 못하게 버튼을 없앤다.)
                    case "21031a": list.Add(new AbilityButton { Label = "전투 마법사", Action = () => Do(() => _game.MtsBattleMage()), Accent = Theme.Sky, Used = _game.Active.BattleMageUsed }); break;
                    // v3.1 — 비전 밀도 조작 · 발키리 죽음의 감지
                    case "26001a": list.Add(new AbilityButton { Label = "밀도 조작", Action = () => Do(() => _game.VisionFlipDensity("밀도 조작")), Accent = Theme.Sky, Used = _game.Active.VisionDensityUsed }); break;
                    // v3.12 — 사이클롭스 옵틱 블래스트(라운드 1회)
                    case "33001a": list.Add(new AbilityButton { Label = "옵틱 블래스트", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky, Used = _game.W63OpticBlastUsed }); break;
                    // v3.13 — 스톰 날씨 제어(라운드 1회)
                    case "36001a": list.Add(new AbilityButton { Label = "날씨 제어", Action = () => Do(() => _game.W64WeatherControlAbility()), Accent = Theme.Sky, Used = _game.W64WeatherUsed }); break;
                    // v3.14 — 갬빗 카드 충전(라운드 1회) · 로그 피부 접촉(라운드 1회)
                    case "37001a": list.Add(new AbilityButton { Label = "카드 충전", Action = () => Do(() => _game.W65ChargeDeCard()), Accent = Theme.Sky, Used = _game.W65ChargeUsed }); break;
                    case "38001a": list.Add(new AbilityButton { Label = "피부 접촉", Action = () => Do(() => _game.W65SkinContact()), Accent = Theme.Sky, Used = _game.W65SkinContactUsed }); break;
                    // v3.16.9 — 매직: 덱 맨 위 카드를 손에 있는 것처럼 플레이(단계당 1회, 비용 -1).
                    case "45030a":
                        list.Add(new AbilityButton
                        {
                            Label = "덱 맨 위 플레이",
                            Action = () => Do(() => _game.W82MagikPlayTop()),
                            Accent = Theme.Purple,
                            Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("45030a", "top-play"), _game.Identity, _game.Active)
                        });
                        break;
                    // v3.16.11 — 나이트크롤러 빠른 순간이동 · 매그니토 자기 끌어당기기
                    case "48001a":
                        list.Add(new AbilityButton
                        {
                            Label = "빠른 순간이동",
                            Action = () => Do(() => _game.W84RapidTeleport()),
                            Accent = Theme.Purple,
                            Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("48001a", "teleport"), _game.Identity, _game.Active)
                        });
                        break;
                    case "49001a":
                        list.Add(new AbilityButton
                        {
                            Label = "자기 끌어당기기",
                            Action = () => Do(() => _game.W84MagneticPull()),
                            Accent = Theme.Purple,
                            Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("49001a", "pull"), _game.Identity, _game.Active)
                        });
                        break;
                    case "25001a": list.Add(new AbilityButton { Label = "죽음의 감지", Action = () => Do(() => _game.ValkyrieSenseDeath()), Accent = Theme.Sky }); break;
                    // 구간48 E10 — 마리아 힐 재배치(50001a, 라운드당 1회). 버튼이 없어 PC에서 쓸 수 없었다.
                    case "50001a":
                        list.Add(new AbilityButton
                        {
                            Label = "재배치",
                            Action = () => Do(() => _game.HeroSpecial()),
                            Accent = Theme.Sky,
                            Used = _game.W91ReassignmentRound.TryGetValue(_game.Active, out int rr) && rr == _game.Round
                        });
                        break;
                    // v3.3 — 스파이더맨(마일즈)의 베놈 블라스트·스파이더 위장은 '특수' 능력이다.
                    //  v3.7 (5-1) — 다른 카드의 지시로만 발동하므로 직접 쓰는 버튼을 두지 않는다.
                    case "27030a":
                        break;
                    // v3.4 — 아이언하트 레벨 업 · (버전 3) 최고 효율
                    case "29001a":
                    case "29002a":
                        list.Add(new AbilityButton { Label = "레벨 업!", Action = () => Do(() => _game.IronheartLevelUp()), Accent = Theme.Purple, Used = _game.W5FProgress < 6 });
                        break;
                    case "29003a":
                        list.Add(new AbilityButton { Label = "레벨 업!", Action = () => Do(() => _game.IronheartLevelUp()), Accent = Theme.Purple, Used = true });
                        list.Add(new AbilityButton { Label = "최고 효율", Action = () => Do(() => _game.IronheartMaximumEfficiency()), Accent = Theme.Sky, Used = _game.W5FProgress <= 0 });
                        break;
                    // UI 버튼 전수 점검(2026-12-26) — 도미노 카드 교환(40037a)·데어데블 초인적인 감각(60001a).
                    // 엔진 처리기(W71HeroSpecial·W111HeroSpecial)는 있었으나 PC 버튼이 없어 쓸 수 없었다.
                    case "40037a": list.Add(new AbilityButton { Label = "카드 교환", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky }); break;
                    case "60001a": list.Add(new AbilityButton { Label = "초인적인 감각", Action = () => Do(() => _game.HeroSpecial()), Accent = Theme.Sky }); break;
                }
                return list;
            }
            switch (_game.AlterDef.Code)
            {
                case "01001b": list.Add(new AbilityButton { Label = "과학자", Action = OnScientistClick, Accent = Theme.Blue, Used = _game.ScientistUsed }); break;
                case "01010b": list.Add(new AbilityButton { Label = "사령관", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                // v3.13.4 — 호크아이(클린트 바튼) 일상 고유 행동 '애착 무기'(04001b). 버튼이 없어 쓸 수 없었다.
                case "04001b": list.Add(new AbilityButton { Label = "애착 무기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.WeaponOfChoiceUsed }); break;
                // v3.13.8 — 스파이더우먼 '이중 요원'(04031b) · 와스프 'G.I.R.L.'(13001b) ·
                //  퀵실버/스칼렛 위치 '초능력 남매'(14001b·15001b) — 구현이 없거나 버튼이 없던 일상 행동.
                case "04031b": list.Add(new AbilityButton { Label = "이중 요원", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.Wave2PhaseUsed }); break;
                case "13001b": list.Add(new AbilityButton { Label = "G.I.R.L.", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.WspGirlUsed }); break;
                case "14001b":
                case "15001b": list.Add(new AbilityButton { Label = "초능력 남매", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W2SiblingsUsed }); break;
                // v3.16.11 — 주빌리 몰 타운 · 나이트크롤러 밤프! 찾기
                case "47001b":
                    list.Add(new AbilityButton
                    {
                        Label = "몰 타운",
                        Action = () => Do(() => _game.W84MallRat()),
                        Accent = Theme.Purple,
                        Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("47001b", "mallrat"), _game.Identity, _game.Active)
                    });
                    break;
                case "48001b":
                    list.Add(new AbilityButton
                    {
                        Label = "밤프! 찾기",
                        Action = () => Do(() => _game.W84KurtSearchBamf()),
                        Accent = Theme.Purple,
                        Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("48001b", "search"), _game.Identity, _game.Active)
                    });
                    break;
                case "01029b": list.Add(new AbilityButton { Label = "퓨처리스트", Action = () => Do(() => _game.Futurist()), Accent = Theme.Sky, Used = _game.FuturistUsed }); break;
                case "05001b": list.Add(new AbilityButton { Label = "십 대의 기운", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                // v3.16.2 — 사일록 '사이오닉 현현'(41001b) · 엔젤 '재생'(42001b)
                case "41001b": list.Add(new AbilityButton { Label = "사이오닉 현현", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "42001b": list.Add(new AbilityButton { Label = "재생", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "06001b": list.Add(new AbilityButton { Label = "자격", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.OdinsonUsed }); break;
                case "09001b": list.Add(new AbilityButton { Label = "타고난 재능", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.Wave1BPhaseUsed }); break;
                case "10001b": list.Add(new AbilityButton { Label = "실험 연구", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.BannerResearchUsed }); break;
                // v2.8 — 스타로드(피터 퀼) · 가모라
                case "17001b": list.Add(new AbilityButton { Label = "능청스러운 말솜씨", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                case "18001b": list.Add(new AbilityButton { Label = "전술 판단", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                // v3.7 (3-1) — 그루트 급성장 · 로켓 만지작거리기 (버튼이 없어 일상 행동을 쓸 수 없었다)
                case "16001b": list.Add(new AbilityButton { Label = "급성장", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                case "16029b": list.Add(new AbilityButton { Label = "만지작거리기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.HeroAbilityUsed }); break;
                case "21031b": list.Add(new AbilityButton { Label = "생명의 화신", Action = () => Do(() => _game.MtsWarlockCleanse()), Accent = Theme.Sky }); break;
                // v3.1 — 제임스 로즈(워 머신) · 오늘은 아니야(발키리)
                case "23001b": list.Add(new AbilityButton { Label = "제임스 로즈", Action = () => Do(() => _game.WmAlterAction()), Accent = Theme.Sky, Used = _game.Active.WmAlterUsed }); break;
                case "25001b": list.Add(new AbilityButton { Label = "오늘은 아니야", Action = () => Do(() => _game.ValkyrieNotToday()), Accent = Theme.Sky }); break;
                // v3.3 — 그웬 스테이시: 버린 더미의 멀티버스행 티켓 / 조지 스테이시 준비
                case "27001b": list.Add(new AbilityButton { Label = "멀티버스", Action = () => Do(() => _game.SmGhostSpiderAlterAbility()), Accent = Theme.Sky }); break;
                // v3.4 — 노바 · 아이언하트 · SP//dr 일상 행동
                case "28001b": list.Add(new AbilityButton { Label = "샘 알렉산더", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "29001b":
                case "29002b":
                case "29003b": list.Add(new AbilityButton { Label = "어린 천재", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W5FOnceThisRound("ironheart-child") }); break;
                case "31002a": list.Add(new AbilityButton { Label = "정비", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                // v3.9 — 키티 프라이드 '위상 제어'(질량 형태 뒤집기, 라운드당 1회)
                case "32030b": list.Add(new AbilityButton { Label = "위상 제어", Action = () => Do(() => _game.W6PhaseControl()), Accent = Theme.Sky, Used = _game.W6PhaseControlUsed }); break;
                // v3.12 — 스콧 서머스 끊임없는 훈련(라운드 1회)
                case "33001b": list.Add(new AbilityButton { Label = "끊임없는 훈련", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W63TrainingUsed }); break;
                // v3.14 — 갬빗 레미 르보 '뛰어난 도둑'
                case "37001b": list.Add(new AbilityButton { Label = "뛰어난 도둑", Action = () => Do(() => _game.W65ThiefExtraordinaire()), Accent = Theme.Sky, Used = _game.Identity != null && _game.Identity.Exhausted }); break;
                // 구간48 E10 — 마리아 힐 일상 탐색(50001b, 소진) · 닉 퓨리 잠입(50034b).
                case "50001b": list.Add(new AbilityButton { Label = "탐색", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.Identity != null && _game.Identity.Exhausted }); break;
                case "50034b": list.Add(new AbilityButton { Label = "잠입", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W91InStealth(_game.Active) }); break;
                // 구간51 E11 — 슈리 발명가(51001b, 소진·라운드당 1회) · 신디 문 행동(52001b, 라운드당 1회).
                case "51001b": list.Add(new AbilityButton { Label = "발명가", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = (_game.Identity != null && _game.Identity.Exhausted) || _game.W95InventorRound == _game.Round }); break;
                case "52001b": list.Add(new AbilityButton { Label = "끼워 넣은 카드 버리기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W96CindyActionRound.TryGetValue(_game.Active, out int cindyRound) && cindyRound == _game.Round }); break;
                // 구간60 E17 — 헤라클레스 일상 행동 '헤라클레스의 새로운 과업'(59001b). 버튼이 없어 PC에서 쓸 수 없었다.
                case "59001b": list.Add(new AbilityButton { Label = "헤라클레스의 새로운 과업", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                // 구간52 E2 — 샘 윌슨 같은 깃털의 새들(53001b, 라운드당 1회). 버튼이 없어 PC에서 쓸 수 없었다.
                case "53001b":
                    list.Add(new AbilityButton
                    {
                        Label = "같은 깃털의 새들",
                        Action = () => Do(() => _game.AlterEgoSpecial()),
                        Accent = Theme.Sky,
                        Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("53001b", "birds-of-a-feather"), _game.Identity, _game.Active)
                    });
                    break;
                // 구간53 E1 — 버키 반스 사이버네틱 강화(54001b, 아무 자원 1 소비).
                // 버튼이 없어 PC에서 쓸 수 없었다. 팔이 이미 플레이 영역에 있거나
                // 덱·버린 더미에 없으면 사용 완료로 어둡게 표시한다(A5 현행 차단과 동일).
                case "54001b":
                    list.Add(new AbilityButton
                    {
                        Label = "사이버네틱 강화",
                        Action = () => Do(() => _game.AlterEgoSpecial()),
                        Accent = Theme.Sky,
                        Used = _game.W98BuckyActionUnavailable(_game.Active)
                    });
                    break;
                // 구간55 E10 — 그리어 넬슨 잠복 근무(56001b) · 테디 알트먼
                // 형태 변환자(56029b, 라운드당 1회). 버튼이 없어 PC에서 쓸 수 없었다.
                case "56001b":
                    list.Add(new AbilityButton
                    {
                        Label = "잠복 근무",
                        Action = () => Do(() => _game.AlterEgoSpecial()),
                        Accent = Theme.Sky,
                        Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56001b", "undercover-work"), _game.Identity, _game.Active)
                    });
                    break;
                case "56029b":
                    list.Add(new AbilityButton
                    {
                        Label = "형태 변환자",
                        Action = () => Do(() => _game.AlterEgoSpecial()),
                        Accent = Theme.Sky,
                        Used = !_game.LimitUsage.CanUse(MarvelChampionsPC.Engine.Cards.LimitRegistry.ForAbility("56029b", "shape-changer"), _game.Identity, _game.Active)
                    });
                    break;
                // UI 버튼 전수 점검(2026-12-26) — 니나 서먼 카드 교환(40037b)·로라 키니(43001b)·
                // 웨이드 윌슨 네 번째 벽 부수기(44001b)·제시카 존스 잠행 모드(61001b)·
                // 루크 케이지 버스타인 프로세스 찾기(62001b)·대니 랜드 명상(64001b).
                // 엔진 처리기는 있었으나 PC 버튼이 없어 일상 행동을 쓸 수 없었다.
                case "40037b": list.Add(new AbilityButton { Label = "카드 교환", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "43001b": list.Add(new AbilityButton { Label = "버린 더미 섞기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "44001b": list.Add(new AbilityButton { Label = "네 번째 벽 부수기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "61001b": list.Add(new AbilityButton { Label = "잠행 모드", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "62001b": list.Add(new AbilityButton { Label = "버스타인 프로세스 찾기", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky }); break;
                case "64001b": list.Add(new AbilityButton { Label = "명상", Action = () => Do(() => _game.AlterEgoSpecial()), Accent = Theme.Sky, Used = _game.W117MeditationUsed(_game.Active) }); break;   // 구간65 E6 사용 표시
            }
            return list;
        }

        /// <summary>히어로 패널 행동 버튼 — 높이·패딩을 통일하고, 이번 라운드에 쓴 버튼은 '사용 완료'로 어둡게.</summary>
        private Border ActionButton(string label, Action onClick, Brush accent, bool used, bool enabled)
        {
            // 이번 라운드에 쓴 버튼은 이름 그대로 두고 어둡게만 보여 준다(사용 완료 문구 없음).
            var b = Theme.Button(label, onClick, accent, 13);
            b.Height = 34;
            b.MinWidth = 104;
            b.Padding = new Thickness(10, 0, 10, 0);
            b.Margin = new Thickness(0, 0, 6, 6);
            var tb = b.Child as TextBlock;
            if (tb != null)
            {
                tb.TextAlignment = TextAlignment.Center;
                tb.HorizontalAlignment = HorizontalAlignment.Center;
                tb.VerticalAlignment = VerticalAlignment.Center;
            }
            if (used)
            {
                b.Background = Theme.Alpha(Theme.Ink, 0.9);
                b.BorderBrush = Theme.Alpha(accent, 0.3);
                if (tb != null) tb.Foreground = Theme.Alpha(Theme.Dim, 0.9);
                b.IsEnabled = false;
                b.Opacity = 0.55;
                b.Cursor = Cursors.Arrow;
            }
            else
            {
                Theme.Enable(b, enabled);
            }
            return b;
        }

        /// <summary>과학자 — 결제 중이면 정신 자원 1개로 선택/해제하고, 아니면 안내만 한다.</summary>
        private void OnScientistClick()
        {
            if (_game.ScientistUsed || !_game.ScientistAvailable)
            {
                Audio.Play(SoundKind.Deny);
                return;
            }
            if (_pay != null)
            {
                PaymentToggle(_game.Identity);
                return;
            }
            Audio.Play(SoundKind.Click);
            _statusText.Text = "과학자: 카드 비용을 지불할 때 정신 자원 1개로 쓸 수 있습니다. (라운드당 1회)";
        }

        /// <summary>효과 설명 툴팁이 달린 상태 표시.</summary>
        private static Border ThemedPill(string label, string kind, Brush color)
        {
            var pill = Theme.Pill(label, color);
            pill.ToolTip = Theme.Tip(label, RichText.Describe(label), color);
            ToolTipService.SetInitialShowDelay(pill, 100);
            ToolTipService.SetShowDuration(pill, 20000);
            return pill;
        }

        private void RefreshBoard()
        {
            UiTree.Clear(_boardStack);
            if (_boardTop != null) UiTree.Clear(_boardTop);
            // v3.5 — 게임/아이덴티티가 없는 상태(진행도 초기화 등)에서는 그릴 것이 없다.
            if (_bv == null || _bv.Identity == null) return;

            // ── 카드 줄 — 오른쪽부터 순서 고정: 빌런(+장착물) ← 메인 음모 ← 부가 음모 ← 하수인
            // 카드가 늘거나 줄어도 기존 카드(특히 빌런·메인 음모)는 제자리를 지킨다.
            var topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // 0: 남는 공간
            // v1.8.5 — 하수인 칸도 남는 공간을 나눠 가진다(한 줄에 3장 제한 해제).
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });   // 1: 하수인
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // 2: 부가 음모
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // 3: 메인 음모
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // 4: 빌런 장착물
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // 5: 빌런

            // v3.8 피드백 — 조우 덱은 뒷면 더미 그림 대신 **장수만 작은 알약**으로 왼쪽 위에 표시한다.
            //  (플레이매트 카드들을 가리지 않게, 칸 폭을 차지하지 않고 그 위에 겹쳐 놓는다.)
            // 구간52 A1 — 팔콘 앞면 공개도 구역 스캔과 같은 배지로 맨 위를 보여 준다.
            string sectorTop = (_bv.Players.Any(p => p.SectorScanThisRound) || _bv.W97EncounterTopFaceUp()) && _bv.EncounterDeck.Count > 0
                ? _bv.EncounterDeck[0].Name : null;
            var deckBadges = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            deckBadges.Children.Add(BuildEncounterDeckBadge(_bv.EncounterDeck.Count, sectorTop));
            // 승리 영역은 환경 카드 옆에 카드를 늘어놓지 않고, 조우 덱 오른쪽 숫자 버튼으로 접어 둔다.
            if (_bv.VictoryDisplay.Count > 0)
                deckBadges.Children.Add(BuildVictoryDisplayButton(_bv.VictoryDisplay.Count));
            // 구간11 근사5 — 게임에서 제거 영역: 장수만 보여 주는 표시(확인 버튼 없음, 사용자 결정).
            if (_bv.RemovedFromGame.Count > 0)
                deckBadges.Children.Add(BuildRemovedAreaBadge(_bv.RemovedFromGame.Count));
            Grid.SetColumn(deckBadges, 0);
            topRow.Children.Add(deckBadges);

            // ── 빌런 체력바는 빌런 카드 아래에 살짝 걸치게 붙는다(v1.8.2).


            // ── 빌런 카드 (맨 오른쪽) — 렉킹 크루·네 기사는 4명, 타워 디펜스는 빌런 2명 + 메인 음모 2장을 한 줄로
            //   네 기사(four_horsemen)는 기사별 연결 음모가 없어 체력바·장착물·활성 표시만 같은 칸에 그린다.
            if (_bv.IsWreckingCrew || _bv.IsTowerDefense || _bv.IsSinisterSix || _bv.IsFourHorsemen)
            {
                // v1.9.11 — 렉킹 크루 전용 배치.
                //   빌런 4명을 한 줄로 세우고, 각 빌런 '바로 아래'에 자기 체력바 · 자기 장착 카드 ·
                //   자기 부가 음모(+위협바)를 묶어 한 칸으로 보여 준다. 누구 체력/장착물인지 한눈에 보이게.
                //   (전에는 체력바가 위쪽 띠에 따로 모여 있고 장착 카드가 왼쪽 칸에 뭉쳐 있었다.)
                // v3.3 — 시니스터 식스는 6명이라 칸 폭을 줄인다(가로 스크롤 없이 한 줄).
                double crewCell = _bv.IsSinisterSix ? 122 : 160;
                double CrewInner = crewCell - 16;   // 카드·바 폭(테두리 2 + 여백 3 + 좌우 간격)
                var crewBox = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 2, 0, 6)
                };
                var crewRow = new Grid { HorizontalAlignment = HorizontalAlignment.Right };
                int crewCells = _bv.IsTowerDefense
                    ? Math.Max(_bv.CrewVillains.Count, _bv.TdSchemes.Count)
                    : _bv.IsWreckingCrew
                        ? Math.Max(_bv.CrewVillains.Count, _bv.CrewSchemes.Count)
                        : _bv.CrewVillains.Count;
                for (int i = 0; i < crewCells; i++)
                    crewRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(crewCell) });

                for (int i = 0; i < _bv.CrewVillains.Count; i++)
                {
                    Card v = _bv.CrewVillains[i];
                    // 연결 음모는 렉킹 크루(CrewSchemes)·타워 디펜스(TdSchemes)만 — 시니스터 식스·네 기사는 없음.
                    Card scheme = _bv.IsTowerDefense
                        ? (i < _bv.TdSchemes.Count ? _bv.TdSchemes[i] : null)
                        : _bv.IsWreckingCrew && i < _bv.CrewSchemes.Count ? _bv.CrewSchemes[i] : null;
                    bool active = v == _bv.ActiveCrewVillain;
                    double inner = CrewInner;

                    var stack = new StackPanel();

                    // 1) 빌런 카드 (+ 활성 표시)
                    var cv = new CardView(v, inner, false, true, CardCrop.Villain);
                    cv.Clicked += OnCardClicked;
                    AttachHover(cv);
                    var cardHost = new Grid();
                    cardHost.Children.Add(cv);
                    // 익스트림 — A 아래 B가 있으면 오른쪽 위에 B 배지.
                    if (i < _bv.CrewUnderVillains.Count && _bv.CrewUnderVillains[i] != null)
                    {
                        var underPill = Theme.Pill("B", Theme.Red, 10);
                        underPill.HorizontalAlignment = HorizontalAlignment.Right;
                        underPill.VerticalAlignment = VerticalAlignment.Top;
                        underPill.Margin = new Thickness(0, 3, 3, 0);
                        underPill.IsHitTestVisible = false;
                        cardHost.Children.Add(underPill);
                    }
                    if (active)
                    {
                        var star = Theme.Pill("★ 활성", Theme.Gold, 10);
                        star.HorizontalAlignment = HorizontalAlignment.Left;
                        star.VerticalAlignment = VerticalAlignment.Top;
                        star.Margin = new Thickness(3, 3, 0, 0);
                        star.IsHitTestVisible = false;
                        cardHost.Children.Add(star);
                    }
                    stack.Children.Add(cardHost);
                    _views[v.Uid] = cv;

                    // 2) 자기 체력바 — 카드 바로 아래
                    int max = v.MaxHp;
                    int hp = Math.Max(0, max - v.Damage);
                    var hpBar = Theme.Bar(inner, 18, v.NoHitPoints ? 1 : (max > 0 ? (double)hp / max : 0), Theme.HealthBar, v.NoHitPoints ? "∞" : hp + " / " + max, Theme.Text);
                    hpBar.Margin = new Thickness(0, 3, 0, 0);
                    stack.Children.Add(hpBar);

                    // v3.8 — 이 빌런 위에 뒷면으로 쌓인 부스트 카드 — 주황 뒷면으로 보여 준다.
                    if (v.FacedownBoosts.Count > 0)
                    {
                        var boostRow = new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Margin = new Thickness(0, 3, 0, 0)
                        };
                        foreach (Card b in v.FacedownBoosts)
                        {
                            Border plate = CardView.BackPlate(true, 26, 26 / 0.7161, 4);
                            plate.Margin = new Thickness(0, 0, 3, 0);
                            boostRow.Children.Add(plate);
                        }
                        stack.Children.Add(boostRow);
                    }

                    // 3) 자기 장착 카드 — 자기 체력바 아래. 칸 폭(inner) 안에서 겹쳐 한 줄 유지(줄바꿈으로 칸이 길어지지 않게).
                    if (v.Attachments.Count > 0)
                    {
                        var att = BuildAttachmentShelf(v.Attachments, inner, 46, 2, 0, false);
                        att.Margin = new Thickness(0, 3, 0, 0);
                        stack.Children.Add(att);
                    }

                    // 4) 자기 부가 음모 — 빌런과 이어져 있음을 얇은 선으로 보여 주고 카드+위협바를 붙인다.
                    if (scheme != null)
                    {
                        var link = new Border
                        {
                            Width = 2,
                            Height = 9,
                            Background = Theme.Alpha(active ? Theme.Gold : Theme.Line, 0.9),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Margin = new Thickness(0, 4, 0, 2)
                        };
                        stack.Children.Add(link);
                        var sv = new CardView(scheme, inner, false, true, CardCrop.Scheme);
                        sv.Clicked += OnCardClicked;
                        AttachHover(sv);
                        // 타워 디펜스 — 가속 토큰 배지는 토큰이 놓인 음모 카드에만 붙인다.
                        if (_bv.IsTowerDefense && _bv.TdAccelOf(scheme) > 0)
                        {
                            var hostGrid = new Grid();
                            hostGrid.Children.Add(sv);
                            // v3.13.3 — 카드 위쪽 가운데 큰 금색 배지(가시성 보강).
                            var accelPill = Theme.Pill("가속 +" + _bv.TdAccelOf(scheme), Theme.Gold, 15);
                            accelPill.Background = Theme.Hex("#FA10121A");
                            accelPill.BorderBrush = Theme.Gold;
                            accelPill.BorderThickness = new Thickness(2);
                            accelPill.Padding = new Thickness(10, 2, 10, 2);
                            accelPill.HorizontalAlignment = HorizontalAlignment.Center;
                            accelPill.VerticalAlignment = VerticalAlignment.Top;
                            accelPill.Margin = new Thickness(0, 5, 0, 0);
                            accelPill.IsHitTestVisible = false;
                            hostGrid.Children.Add(accelPill);
                            stack.Children.Add(hostGrid);
                        }
                        else
                        {
                            stack.Children.Add(sv);
                        }
                        _views[scheme.Uid] = sv;
                        // 원작: 이 음모는 위협이 10 이상일 때만 강타자 계열 효과가 발동하고 3만 남는다.
                        int threatMax = _bv.IsTowerDefense ? _bv.TdSchemeCap : Game.CrewHardHitterThreshold;
                        int threatNow = _bv.IsTowerDefense && i == 0 ? _bv.Threat : scheme.Threat;
                        var sbar = Theme.Bar(inner, 18, threatMax > 0 ? (double)threatNow / threatMax : 0, Theme.ThreatBar,
                            threatNow + " / " + threatMax, Theme.Text);
                        sbar.Margin = new Thickness(0, 3, 0, 0);
                        sbar.ToolTip = Theme.Tip("부가 음모 위협", "위협 10 이상이면 강타자 계열 효과가 발동합니다.", Theme.ThreatBar);
                        stack.Children.Add(sbar);
                        // 부가 음모 장착 카드(인질 등) — 클릭해 히어로 행동으로 해제할 수 있게 그린다.
                        // 칸 폭(inner) 안에서 겹쳐 한 줄 유지(줄바꿈으로 칸이 길어지지 않게).
                        if (scheme.Attachments.Count > 0)
                        {
                            var satt = BuildAttachmentShelf(scheme.Attachments, inner, 46, 2, 0, false);
                            satt.Margin = new Thickness(0, 3, 0, 0);
                            stack.Children.Add(satt);
                        }
                    }

                    var group = new Border
                    {
                        BorderBrush = active ? Theme.Gold : Theme.Alpha(Theme.Line, 0.9),
                        BorderThickness = new Thickness(active ? 2 : 1),
                        CornerRadius = new CornerRadius(10),
                        Background = active ? Theme.Alpha(Theme.Gold, 0.10) : Theme.Alpha(Theme.PanelBg2, 0.35),
                        Padding = new Thickness(3),
                        Margin = new Thickness(i == 0 ? 0 : 5, 0, 0, 0),
                        Child = stack
                    };
                    Grid.SetColumn(group, i);
                    crewRow.Children.Add(group);
                }
                crewBox.Children.Add(crewRow);

                // v1.9.12 — 렉킹 크루의 하수인은 이제 '메인 음모 왼쪽' 하수인 칸(1열)에 그린다.
                //   (전에는 빌런 칸 아래에 붙였는데, 빌런마다 붙는 정보가 많아 칸이 길어졌다.)

                Grid.SetColumn(crewBox, 5);
                topRow.Children.Add(crewBox);
            }
            else
            {
                var villainCol = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 2, 0, 6)
                };

                // v2.0 P5 (D-3) — 캉 시간대 분리 중에는 지금 보고 있는 시간대만 한 줄로 알린다(부가 설명 없음).
                if (_bv.KangTimeSplit)
                {
                    TextBlock zoneLine = BuildKangZoneLine();
                    if (zoneLine != null) villainCol.Children.Add(zoneLine);
                }

                // 빌런 카드 — 영웅 카드와 같은 크기(214)의 컴팩트 크롭(하단 특성 글자 밑에서 자른다)
                var villainView = new CardView(_bv.Villain, 214, false, true, CardCrop.Villain)
                {
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                villainView.Clicked += OnCardClicked;
                AttachHover(villainView);
                villainCol.Children.Add(villainView);
                _views[_bv.Villain.Uid] = villainView;

                // 빌런 체력바 — 카드 바로 아래에 붙여 카드 폭 214 에 딱 맞춘다(확정 스펙).
                var vBar = new Border
                {
                    Width = 214,
                    Background = Brushes.Transparent,
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 5, 0, 6),
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                Panel.SetZIndex(vBar, 30);
                vBar.Child = BuildVillainBar();
                villainCol.Children.Add(vBar);

                // v3.8 — 빌런 위에 뒷면으로 쌓인 부스트 카드(폭력적 성향 등) — 주황 뒷면으로 보여 준다.
                if (_bv.Villain.FacedownBoosts.Count > 0)
                {
                    var boostRow = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 4, 0, 0)
                    };
                    foreach (Card b in _bv.Villain.FacedownBoosts)
                    {
                        Border plate = CardView.BackPlate(true, 30, 30 / 0.7161, 4);
                        plate.Margin = new Thickness(0, 0, 3, 0);
                        boostRow.Children.Add(plate);
                    }
                    villainCol.Children.Add(boostRow);
                }

                // ── 빌런 장착 카드 — 빌런 카드 밑 고정 높이 선반(장착이 생겨도 아래 창이 밀리지 않는다)
                // v2.0.1 — 전에는 장착 카드가 생길 때마다 이 줄이 자라며 아래 동료~서포트 창을 밀어냈다.
                //  지금은 장착이 없어도 같은 높이의 선반을 늘 비워 두어 아래 영역이 움직이지 않는다.
                {
                    // 폭 214 안에서 카드가 많으면 가로로 겹쳐 한 줄 유지(오른쪽 정렬 · 선반 높이 고정).
                    // 전에는 ScrollViewer 안 가로 StackPanel이라 넘치는 카드가 잘려 클릭할 수 없었다.
                    var shelf = BuildAttachmentShelf(_bv.Villain.Attachments, 214, VillainAttachW, 4,
                        VillainAttachShelfH, true, (a, av) =>
                        {
                            if (a.Def.Code == "01098") av.ShowHpBar = false;
                            if (_bv.IsRemovableAttachment(a))
                            {
                                av.SetActionable(true);
                                av.ToolTip = Theme.Tip(a.Name + " 해제",
                                    "히어로 형태에서 " + _bv.AttachmentRequirement(a) + "를 소모해 버립니다.", Theme.Gold);
                                ToolTipService.SetInitialShowDelay(av, 120);
                                ToolTipService.SetShowDuration(av, 20000);
                            }
                        });
                    shelf.Margin = new Thickness(0, 4, 0, 0);
                    shelf.VerticalAlignment = VerticalAlignment.Top;
                    villainCol.Children.Add(shelf);
                }

                Grid.SetColumn(villainCol, 5);
                topRow.Children.Add(villainCol);
            }

            // ── 메인 음모 (빌런 왼쪽) — 모든 메인 음모는 가로형 원본 그대로(Full)
            // v1.9.5 — 위협바는 카드 '아래'에 카드 가로 길이(240)에 딱 맞춰 붙인다(주황 연속 바).
            if (_bv.IsTowerDefense)
            {
                // v3.0 — 타워 디펜스: 메인 음모 2장은 각 빌런 칸에 있으므로, 이 자리에는 어벤져스 타워를 둔다.
                var towerCell = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 2, 8, 6)
                };
                if (_bv.TdTower != null)
                {
                    var tv = new CardView(_bv.TdTower, 240, false, true, CardCrop.Scheme)
                    {
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    tv.Clicked += OnCardClicked;
                    AttachHover(tv);
                    towerCell.Children.Add(tv);
                    _views[_bv.TdTower.Uid] = tv;
                    int cap = _bv.TdTowerCap;
                    int dmg = _bv.TdTower.Damage;
                    var tb = Theme.Bar(240, 24, cap > 0 ? (double)dmg / cap : 0, Theme.HealthBar,
                        dmg + " / " + cap, Theme.Text);
                    tb.Margin = new Thickness(0, 4, 0, 0);
                    towerCell.Children.Add(tb);
                }
                Grid.SetColumn(towerCell, 3);
                topRow.Children.Add(towerCell);
            }
            else
            {
            var schemeCell = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 8, 6)
            };
            var schemeView = new CardView(_bv.MainScheme, 240, false, true, CardCrop.Full)
            {
                HorizontalAlignment = HorizontalAlignment.Right
            };
            schemeView.Clicked += OnCardClicked;
            AttachHover(schemeView);
            // v3.7 — 조우 덱을 다시 섞어 쌓인 **가속 토큰**을 메인 음모 카드 위에 배지로 보여 준다.
            UIElement schemeHost = schemeView;
            if (_bv.MainAccel > 0)
            {
                var hostGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Right };
                hostGrid.Children.Add(schemeView);
                // v3.13.3 — 가속은 메인 음모의 위협 증가라 놓치면 안 된다. 카드 위쪽 가운데에
                //  큰 금색 배지로 띄운다(거의 불투명한 남검정 + 2px 금색 테두리 + 굵은 글씨).
                var accel = Theme.Pill("가속 +" + _bv.MainAccel, Theme.Gold, 16);
                accel.Background = Theme.Hex("#FA10121A");
                accel.BorderBrush = Theme.Gold;
                accel.BorderThickness = new Thickness(2);
                accel.Padding = new Thickness(12, 3, 12, 3);
                accel.HorizontalAlignment = HorizontalAlignment.Center;
                accel.VerticalAlignment = VerticalAlignment.Top;
                accel.Margin = new Thickness(0, 7, 0, 0);
                // v3.13.3 — 가속 = 빌런 단계마다 메인 음모 위협 +N. 카드 위쪽 가운데의 큰 배지로 보여 준다.
                accel.IsHitTestVisible = false;
                hostGrid.Children.Add(accel);
                schemeHost = hostGrid;
            }
            schemeCell.Children.Add(schemeHost);
            double msRatio = _bv.MainSchemeMax > 0 ? (double)_bv.Threat / _bv.MainSchemeMax : 0;
            var msBar = Theme.Bar(240, 24, msRatio, Theme.ThreatBar,
                _bv.Threat + " / " + _bv.MainSchemeMax, Theme.Text);
            msBar.Margin = new Thickness(0, 4, 0, 0);
            msBar.ToolTip = Theme.Tip("메인 음모 위협", "0이 되면 승리합니다.", Theme.ThreatBar);
            schemeCell.Children.Add(msBar);

            // 결정8(2026-12-24) — 캉 시간의 지배자(2B) 실물 카드를 메인 음모 칸에
            // 함께 그린다. 중앙 영역 메인 음모라 자기 시간대 3B와 나란히 있고,
            // 위협(—)은 쌓이지 않으며 다른 음모로 갈 가속 토큰만 이곳에 모인다.
            Card kang2b = _bv.Kang2BCardInPlay();
            if (kang2b != null)
            {
                var kangCell = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                var kangView = new CardView(kang2b, 152, false, true, CardCrop.Scheme)
                {
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                kangView.Clicked += OnCardClicked;
                AttachHover(kangView);
                kangCell.Children.Add(kangView);
                var kangBar = Theme.Bar(152, 20, 0, Theme.ThreatBar,
                    "위협 " + kang2b.Threat + " · 가속 " + _bv.Kang2BAccel, Theme.Text);
                kangBar.Margin = new Thickness(0, 3, 0, 0);
                kangBar.ToolTip = Theme.Tip("시간의 지배자 (2B)",
                    "중앙 영역 메인 음모입니다. 다른 음모에 놓일 가속 토큰이 대신 이곳에 놓입니다.",
                    Theme.ThreatBar);
                kangCell.Children.Add(kangBar);
                schemeCell.Children.Add(kangCell);
                _views[kang2b.Uid] = kangView;
            }

            // v3.15.1 — 앞에 놓인 뒷면 조우 카드(스타로드의 무모한 계획 등)는 메인 음모 아래 '고정 높이 선반'에 보여 준다.
            //  · 예전에는 동료/서포트 줄 아래 추가 영역 줄에 쌓여 있어 플레이매트가 위로 밀렸다.
            //  · 빌런 칸(카드 184 + 체력바 35 + 장착 선반 48 ≈ 279)과 메인 음모 칸(카드 172 + 위협바 28 ≈ 200)의
            //    남는 높이(≈ 70px) 안에서만 쓰므로, 장수가 늘어도 _boardTop 높이가 커지지 않는다(동료/서포트 줄 고정).
            //  · 한 줄 가로 배치 — 폭을 넘치면 오른쪽을 기준으로 겹쳐 놓는다.
            {
                int fdCount = _bv.Active != null ? _bv.Active.FacedownEncounters.Count : 0;
                if (fdCount > 0)
                {
                    var fdShelf = new Canvas
                    {
                        Width = 240,
                        Height = FacedownShelfH,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 6, 0, 0),
                        ClipToBounds = true
                    };
                    double fdStep = fdCount > 1
                        ? Math.Min(FacedownPlateW + FacedownPlateGap, (240 - FacedownPlateW) / (fdCount - 1))
                        : 0;
                    double fdLeft = Math.Max(0, 240 - (FacedownPlateW + fdStep * Math.Max(0, fdCount - 1)));
                    for (int i = 0; i < fdCount; i++)
                    {
                        Border plate = CardView.BackPlate(true, FacedownPlateW, FacedownPlateW / 0.7161, 5);
                        Canvas.SetLeft(plate, fdLeft + fdStep * i);
                        Canvas.SetTop(plate, 0);
                        fdShelf.Children.Add(plate);
                    }
                    schemeCell.Children.Add(fdShelf);
                }
            }

            // v3.13.7 — 메인 음모에 장착된 카드(감시 아래 06031 등)를 메인 음모 아래에 보여 준다.
            if (_bv.MainScheme != null && _bv.MainScheme.Attachments.Count > 0)
            {
                var msAttachWrap = new WrapPanel
                {
                    MaxWidth = 240,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                foreach (Card att in _bv.MainScheme.Attachments)
                {
                    var av = new CardView(att, 64, false, false, CardCrop.Full);
                    av.Margin = new Thickness(0, 0, 4, 4);
                    av.Clicked += OnCardClicked;
                    AttachHover(av);
                    msAttachWrap.Children.Add(av);
                    _views[att.Uid] = av;
                }
                schemeCell.Children.Add(msAttachWrap);
            }

            // v1.9.12 — 렉킹 크루: 크루 전용 4종 외에 '추가 부가 음모'가 나오면 메인 음모 '아래'에 붙인다.
            //   (빌런 칸(오른쪽)에 붙는 자기 부가 음모 4장과 섞이지 않게 메인 음모 아래 한 칸으로 둔다.)
            if (_bv.IsWreckingCrew)
            {
                var extraSchemes = _bv.SideSchemes.Where(s => !_bv.CrewSchemes.Contains(s)).ToList();
                if (extraSchemes.Count > 0)
                {
                    var extraWrap = new WrapPanel
                    {
                        MaxWidth = 240,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 8, 0, 6)
                    };
                    foreach (Card sc in extraSchemes)
                    {
                        TryCard(() =>
                        {
                            var sv = new CardView(sc, 152, false, true, CardCrop.Scheme)
                            {
                                VerticalAlignment = VerticalAlignment.Top
                            };
                            sv.Clicked += OnCardClicked;
                            AttachHover(sv);
                            var cell = new StackPanel { Margin = new Thickness(0, 0, 8, 6) };
                            cell.Children.Add(sv);
                            int baseThreat = _bv.SideSchemeBaseThreat(sc);   // 웨이브1 검수 A — 인당 시작 위협이면 분모도 인원 곱한 총량
                            double r = baseThreat > 0 ? (double)sc.Threat / baseThreat : 0;
                            var bar = Theme.Bar(152, 20, r, Theme.ThreatBar, sc.Threat + " / " + baseThreat, Theme.Text);
                            bar.Margin = new Thickness(0, 3, 0, 0);
                            bar.ToolTip = Theme.Tip("부가 음모 위협", "이 음모를 격파하면 카드가 버려집니다.", Theme.ThreatBar);
                            cell.Children.Add(bar);
                            extraWrap.Children.Add(cell);
                            _views[sc.Uid] = sv;
                        }, "부가 음모 " + sc.Def.Code);
                    }
                    schemeCell.Children.Add(extraWrap);
                }
            }
            Grid.SetColumn(schemeCell, 3);
            topRow.Children.Add(schemeCell);
            _views[_bv.MainScheme.Uid] = schemeView;
            }

            // ── 부가 음모 (메인 음모 왼쪽, 넘치면 다음 줄로)
            // v1.9.11 — 렉킹 크루의 부가 음모 4장은 각 빌런 칸(오른쪽)에 붙여 그린다.
            // v1.9.12 — 렉킹 크루의 '추가 부가 음모'는 메인 음모 아래에 그린다(위 crew 분기).
            // v3.7 (2-1 확정 규칙) — 해결 전까지 필드에 남는 의무 카드(11018~11021 · 세상의 무게 등)도
            //  이 **부가 음모 칸**에 함께 놓는다.
            var obligationCards = _bv.Play.Where(c => c.Def.Kind == CardType.Obligation).ToList();
            if ((!_bv.IsWreckingCrew && _bv.SideSchemes.Count > 0) || obligationCards.Count > 0)
            {
                var sideWrap = new WrapPanel
                {
                    MaxWidth = 340,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                foreach (Card ob in obligationCards)
                {
                    var ov = new CardView(ob, 152, false, true, CardCrop.Tight)
                    {
                        VerticalAlignment = VerticalAlignment.Top
                    };
                    ov.Clicked += OnCardClicked;
                    AttachHover(ov);
                    var obCell = new StackPanel { Margin = new Thickness(0, 0, 8, 6) };
                    obCell.Children.Add(ov);
                    sideWrap.Children.Add(obCell);
                    _views[ob.Uid] = ov;
                }
                foreach (Card sc in _bv.SideSchemes)
                {
                    if (sc == _bv.MainScheme) continue;   // 구간11 근사6 — 목록에 든 자기 시간대 3B는 메인 음모 칸에 이미 있다(다른 시간대 3B는 여기 보인다)
                    if (_bv.IsWreckingCrew && _bv.CrewSchemes.Contains(sc)) continue;   // 크루 음모는 빌런 칸에
                    var sv = new CardView(sc, 152, false, true, CardCrop.Scheme)
                    {
                        VerticalAlignment = VerticalAlignment.Top
                    };
                    sv.Clicked += OnCardClicked;
                    AttachHover(sv);

                    // v1.9.5 — 부가 음모도 카드 아래에 같은 주황 위협바(카드 폭 152)를 붙인다.
                    var cell = new StackPanel { Margin = new Thickness(0, 0, 8, 6) };
                    cell.Children.Add(sv);
                    // v1.9.11 — 부가 음모 위협바: 렉킹 크루 크루 음모는 최대 10 기준
                    //   (인쇄 위협을 최대값으로 쓰면 5~6에서 이미 꽉 차 10을 넘기는 것이 보이지 않았다.)
                    int baseThreat = _bv.SideSchemeBaseThreat(sc);   // 웨이브1 검수 A — 인당 시작 위협이면 분모도 인원 곱한 총량
                    bool crewScheme = _bv.IsWreckingCrew && _bv.CrewSchemes.Contains(sc);
                    int barMax = crewScheme ? Game.CrewHardHitterThreshold : baseThreat;
                    double r = barMax > 0 ? (double)sc.Threat / barMax : 0;
                    string barText = crewScheme ? sc.Threat + " / " + Game.CrewHardHitterThreshold : sc.Threat.ToString();
                    var bar = Theme.Bar(152, 20, r, Theme.ThreatBar, barText, Theme.Text);
                    bar.Margin = new Thickness(0, 3, 0, 0);
                    bar.ToolTip = Theme.Tip("부가 음모 위협", "이 음모를 격파하면 카드가 버려집니다.", Theme.ThreatBar);
                    cell.Children.Add(bar);

                    sideWrap.Children.Add(cell);
                    _views[sc.Uid] = sv;
                }
                Grid.SetColumn(sideWrap, 2);
                topRow.Children.Add(sideWrap);
            }

            // ── 하수인 (메인 음모 왼쪽)
            // v1.9.12 — 렉킹 크루도 하수인을 여기(메인 음모 왼쪽)에 그린다(예전에는 빌런 칸 아래).
            if (_bv.Minions.Count > 0)
            {
                var minionCol = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                var head = Theme.Txt("하수인", 11.5, Theme.Encounter, true);
                head.Margin = new Thickness(2, 0, 0, 6);   // v1.8.7 — 카드와 겹치지 않게 위 여백
                head.HorizontalAlignment = HorizontalAlignment.Right;
                minionCol.Children.Add(head);
                // v1.8.5 — 한 줄에 더 많이 놓이도록 폭을 넓게 쓰고(빈칸까지 채운다), 새 하수인은 오른쪽 밖에서 들어온다.
                var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
                foreach (Card m in _bv.Minions)
                {
                    var mv = new CardView(m, 118, false, true, CardCrop.Hand) { ShowHpBar = true };
                    mv.RefreshVisual();
                    mv.Clicked += OnCardClicked;
                    AttachHover(mv);
                    if (_knownMinions.Add(m.Uid))
                    {
                        var fresh = mv;
                        fresh.Shift.X = 900;
                        fresh.Opacity = 0;
                        Dispatcher.BeginInvoke(new Action(() => { if (fresh.IsVisible) fresh.SlideIn(60); }),
                            System.Windows.Threading.DispatcherPriority.Loaded);
                    }
                    // v1.8.7 — 하수인 아래에도 현재 더해진 능력치 배지(공 → 저 → 방).
                    UIElement minionBadges = null;
                    {
                        // v3.13 — 인쇄 공격력이 X(-1)인 하수인은 -(-1)이 +1 배지로 새지 않게 한다.
                        int matk = m.Def.Atk < 0 ? _bv.MinionAtk(m) : Math.Max(0, _bv.MinionAtk(m) - m.Def.Atk);
                        minionBadges = BonusBadges(matk, m.TempThw, m.TempDef);
                    }
                    if (m.Attachments.Count > 0 || minionBadges != null)
                    {
                        // 부착물(스파이더 추적기 등)은 동료 장비처럼 카드 밑에 살짝 보이게 — 마우스를 올리면 효과.
                        var cell = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 8, 8) };
                        cell.Children.Add(mv);
                        if (minionBadges != null) cell.Children.Add(minionBadges);
                        if (m.Attachments.Count > 0) cell.Children.Add(BuildAttachmentTabs(m, 118));
                        wrap.Children.Add(cell);
                    }
                    else
                    {
                        mv.Margin = new Thickness(0, 0, 8, 8);
                        wrap.Children.Add(mv);
                    }
                    _views[m.Uid] = mv;
                }
                minionCol.Children.Add(wrap);
                Grid.SetColumn(minionCol, 1);
                topRow.Children.Add(minionCol);
            }

            if (_boardTop != null) _boardTop.Children.Add(topRow);
            else _boardStack.Children.Add(topRow);

            // 이번 갱신에 사라진 하수인은 기억에서 지운다(다시 등장하면 슬라이드 연출을 새로 한다).
            var liveMinions = new HashSet<string>(_bv.Minions.Select(m => m.Uid));
            foreach (string uid in _knownMinions.Where(u => !liveMinions.Contains(u)).ToList()) _knownMinions.Remove(uid);

            // ── 플레이 영역: 동료 / 업그레이드 / 서포트 칸 분리
            _boardStack.Children.Add(BuildPlayZones());
        }

        // v3.15.1 — 메인 음모 아래 뒷면 조우 카드 선반(고정 높이 · 한 줄 가로 배치).
        private const double FacedownPlateW = 42;
        private const double FacedownShelfH = 59;
        private const double FacedownPlateGap = 4;
        // v1.9.5 — 플레이 영역 확정 치수(카드 폭 · 창 안쪽 여백 · 창 높이).
        private const double AllyCardW = 130;
        // v2.0.1 — 빌런 장착 카드 선반(고정 높이) — 장착이 생겨도 아래 창이 밀리지 않는다.
        private const double VillainAttachW = 54;
        private const double VillainAttachShelfH = 48;
        // v3.15.2 — 빌런 장착 카드 선반의 카운터 토큰은 좁은 카드에 비해 너무 컸다(48px). 75%로 줄인다.
        private const double VillainAttachCounterScale = 0.75;
        // v1.9.7 — 업그레이드·서포트 카드를 플레이 매트 위에서 키웠다(96 → 128). 창 크기는 그대로다.
        private const double TightCardW = 128;
        private const double ZonePad = 6;
        private const double ZoneGap = 6;
        private const double ZoneFrameH = 214;

        private UIElement BuildPlayZones()
        {
            // 플레이 영역 — [동료 | 업그레이드 | 서포트] 를 가로 한 줄에 나란히.
            // v2.0.1 — 빌런 장착 선반만큼 전체를 조금 내리고(밑으로 조금 조정), 위 여백도 조금 준다.
            var row = new Grid { Margin = new Thickness(0, 10, 0, 0) };

            // 동료 창: 기본 동료 최대 3명이 겹치지 않고 들어가는 최소 고정 폭.
            double allyW = 3 * AllyCardW + 2 * ZoneGap + 2 * ZonePad + 2;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(allyW) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            // 남은 가로 공간은 업그레이드·서포트가 반반(같은 Star)으로 나눠 갖는다.
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var allies = BuildZoneRow("동료", Theme.Red,
                _bv.Play.Where(c => c.Def.Kind == CardType.Ally), AllyCardW, true);
            // v3.13.3 — 아이덴티티에 장착된 업그레이드(명예 어벤져 등)도 업그레이드 칸에 함께 놓는다.
            var upgradeCards = _bv.Play.Where(c => c.Def.Kind == CardType.Upgrade &&
                    !(c.FaceDown && (Game.IsDensityForm(c.Def.Code) || Game.IsMassForm(c.Def.Code) || Game.IsPhoenixForceCard(c.Def.Code))))
                .Concat(_bv.Identity != null
                    ? _bv.Identity.Attachments.Where(a => a.Def != null && a.Def.Kind == CardType.Upgrade)
                    : Enumerable.Empty<Card>());
            var upgrades = BuildZoneRow("업그레이드", Theme.Blue, upgradeCards, TightCardW, false);
            var supports = BuildZoneRow("서포트", Theme.Green,
                _bv.Play.Where(c => c.Def.Kind == CardType.Support), TightCardW, false);

            Grid.SetColumn(allies, 0);
            Grid.SetColumn(upgrades, 2);
            Grid.SetColumn(supports, 4);
            row.Children.Add(allies);
            row.Children.Add(upgrades);
            row.Children.Add(supports);

            // 환경 카드(울트론 드론 등) · 수집품 · 덱 밖 특수 카드
            // (승리 영역은 조우 덱 오른쪽 숫자 버튼으로 접어 둔다.)
            // v3.7 (0-19) — 이런 추가 영역 카드는 세로로 따로 쌓지 않고 **환경 카드가 놓이는 한 줄에
            //  왼쪽 정렬로 나란히** 놓는다.
            // UI 버튼 전수 점검(2026-12-26) — 환경 카드는 공개된 플레이어 영역에 들어가므로
            // 활성 플레이어 영역만 보면 2인 게임에서 상대 턴에 환경 카드가 화면에서 사라지고
            // 행동 있는 환경(네뷸라의 함선 등)을 상대가 쓸 수 없었다. 전 영역에서 모은다.
            var envs = _bv.AllPlay.Where(c => c.Def.Kind == CardType.Environment).Distinct().ToList();
            var outer = new StackPanel();
            outer.Children.Add(row);
            // v3.15.1 — 뒷면 조우 카드는 이제 메인 음모 아래(고정 높이 선반)에 놓는다.
            //  메인 음모 칸이 없는 배치(렌킹 크루 · 타워 디펜스 · 시니스터 식스)에서만 예전처럼 이 줄에 남긴다.
            bool showFacedownHere = _bv.IsWreckingCrew || _bv.IsTowerDefense || _bv.IsSinisterSix;
            var extraPanel = BuildExtraAreaRow(envs, showFacedownHere);
            if (extraPanel != null) outer.Children.Add(extraPanel);
            return outer;
        }

        /// <summary>
        /// v3.7 (0-19) — 환경·수집품·스톤 등 **추가 영역 카드 한 줄**(좌우 가로 배치, 왼쪽 정렬).
        /// 수집품은 환경 카드와 같은 줄에 있어 플레이 중인 카드로 오해하기 쉬우므로 구역 이름표를 앞에 붙인다.
        /// 승리 영역은 이 줄에 늘어놓지 않고 조우 덱 오른쪽 '승리 영역 숫자' 버튼으로 본다.
        /// </summary>
        private UIElement BuildExtraAreaRow(List<Card> envs, bool showFacedown)
        {
            var line = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 8, 0, 0)
            };
            // 0) 앞에 놓인 뒷면 조우 카드(스타로드·도서관 미궁 등) — v3.15.1 부터는 메인 음모 아래 선반이 기본이고,
            //    메인 음모 칸이 없는 배치(크루·타워·시니스터 식스)에서만 이 자리에 남긴다.
            if (showFacedown)
            {
                foreach (Card f in _bv.Active.FacedownEncounters)
                {
                    Border plate = CardView.BackPlate(true, 54, 54 / 0.7161, 6);
                    plate.Margin = new Thickness(0, 0, 6, 6);
                    line.Children.Add(plate);
                }
            }
            // 1) 환경 카드(+붙은 장착물)
            foreach (Card env in envs)
            {
                var ev = new CardView(env, 86, false, true, CardCrop.Tight) { Margin = new Thickness(0, 0, 6, 6) };
                // 네뷸라의 함선·무법 함선처럼 '첫 번째 플레이어 행동'이 적힌 환경 카드는 직접 눌러 쓴다.
                ev.Clicked += OnCardClicked;
                AttachHover(ev);
                line.Children.Add(ev);
                _views[env.Uid] = ev;
                foreach (Card a in env.Attachments)
                {
                    var av = new CardView(a, 70, false, true, CardCrop.Tight) { Margin = new Thickness(0, 0, 6, 6) };
                    av.Clicked += OnCardClicked;
                    AttachHover(av);
                    if (_bv.IsRemovableAttachment(a))
                    {
                        av.SetActionable(true);
                        av.ToolTip = Theme.Tip(a.Name + " 해제",
                            "히어로 형태에서 " + _bv.AttachmentRequirement(a) + "를 소모해 버립니다.", Theme.Gold);
                    }
                    line.Children.Add(av);
                    _views[a.Uid] = av;
                }
            }
            // 2) 수집품(컬렉션) — v2.7 갤럭시의 수배자들. 카드를 누르면 1B 히어로 행동.
            if (_bv.Collection.Count > 0) line.Children.Add(ExtraAreaLabel("수집품", line.Children.Count > 0));
            foreach (Card c in _bv.Collection)
            {
                var v = new CardView(c, 70, false, true, CardCrop.Tight) { Margin = new Thickness(0, 0, 6, 6) };
                Card captured = c;
                if (_bv.GmwCollectionActionAvailable)
                {
                    v.SetActionable(true);
                    v.ToolTip = Theme.Tip("수집품에서 버리기", "히어로를 소진해 이 카드를 소유자의 버린 더미로 보냅니다. (플레이어당 라운드 1회)", Theme.Gold);
                    v.Clicked += _ => { _bv.GmwCollectionAction(captured); Refresh(); };
                }
                AttachHover(v);
                line.Children.Add(v);
            }
            // 3) 캠페인 임무 지역(구간45 8절) — 임무 지역 동료·감독관·아포칼립스의 요원은
            //    Play/Minions 밖에 따로 있어 전에는 화면에 안 보였다. 수집품과 같은
            //    이름표 + 카드 한 줄로, 체력바와 붙은 카드까지 함께 그린다.
            //    임무 동료는 플레이어 통제 밖이라 클릭해도 조준이 시작되지 않고
            //    (Play에 없음), 임무 하수인도 Enemies 밖이라 공격 대상으로 잡히지 않는다.
            var missionCards = _bv.W83MissionAllies.Concat(_bv.W83MissionMinions).ToList();
            if (missionCards.Count > 0)
                line.Children.Add(ExtraAreaLabel("임무 지역", line.Children.Count > 0));
            foreach (Card c in missionCards)
            {
                var v = new CardView(c, 96, false, true, CardCrop.Hand)
                {
                    Margin = new Thickness(0, 0, 6, 6),
                    ShowHpBar = true
                };
                v.RefreshVisual();
                v.Clicked += OnCardClicked;
                AttachHover(v);
                line.Children.Add(v);
                _views[c.Uid] = v;
                foreach (Card a in c.Attachments)
                {
                    var av = new CardView(a, 70, false, true, CardCrop.Tight) { Margin = new Thickness(0, 0, 6, 6) };
                    av.Clicked += OnCardClicked;
                    AttachHover(av);
                    line.Children.Add(av);
                    _views[a.Uid] = av;
                }
            }
            if (line.Children.Count == 0) return null;
            return line;
        }

        /// <summary>추가 영역 줄의 구역 이름표(수집품·임무 지역). 앞 묶음이 있으면 간격을 벌려 가른다.</summary>
        private static Border ExtraAreaLabel(string text, bool separated)
        {
            var pill = Theme.Pill(text, Theme.Gold, 11.5);
            pill.VerticalAlignment = VerticalAlignment.Center;
            pill.Margin = new Thickness(separated ? 12 : 0, 0, 6, 6);
            pill.IsHitTestVisible = false;
            return pill;
        }

        /// <summary>
        /// v1.8.7 — 캐릭터 아래에 붙는 '현재 더해진 능력치' 배지. 공격 → 저지 → 방어 순서.
        /// v1.9.9 — 표기를 `공격/저지/방어 +N` 으로 풀어 쓰고 글자를 키웠다. 0 이면 표시하지 않는다.
        /// (공 빨강 · 저 파랑 · 방 초록, 줄어든 값(디버프)은 회색으로 그대로 보여 준다.)
        /// </summary>
        private static UIElement BonusBadges(int atk, int thw, int def)
        {
            var wrap = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0)
            };
            if (atk != 0) wrap.Children.Add(BonusPill("공격" + Signed(atk), atk > 0 ? Theme.Red : Theme.Dim, $"공격력 {Signed(atk)}"));
            if (thw != 0) wrap.Children.Add(BonusPill("저지" + Signed(thw), thw > 0 ? Theme.Blue : Theme.Dim, $"저지력 {Signed(thw)}"));
            if (def != 0) wrap.Children.Add(BonusPill("방어" + Signed(def), def > 0 ? Theme.Green : Theme.Dim, $"방어력 {Signed(def)}"));
            return wrap.Children.Count == 0 ? null : wrap;
        }

        /// <summary>+2 / -1 처럼 부호를 붙인 수치.</summary>
        private static string Signed(int n)
        {
            return n > 0 ? "+" + n : n.ToString();
        }

        private static Border BonusPill(string text, Brush color, string tip)
        {
            var pill = Theme.Pill(text, color, 12.5);   // v1.9.9 — 9.5 → 12.5 (이름을 풀어 쓴 만큼 키운다)
            pill.Padding = new Thickness(7, 2, 7, 2);
            pill.Margin = new Thickness(1.5, 0, 1.5, 0);
            pill.ToolTip = Theme.Tip("능력치 보정", tip, color);
            ToolTipService.SetInitialShowDelay(pill, 250);
            return pill;
        }

        /// <summary>영웅(현재 형태)의 인쇄된 능력치 대비 보정. 줄어든 값도 음수로 돌려준다.</summary>
        private void HeroBonuses(out int atk, out int thw, out int def)
        {
            atk = 0; thw = 0; def = 0;
            if (_bv == null || _bv.HeroDef == null) return;
            atk = _bv.HeroAtk - _bv.HeroDef.Atk;
            thw = _bv.HeroThw - _bv.HeroDef.Thw;
            def = _bv.HeroDef_ - _bv.HeroDef.Def;
        }

        /// <summary>
        /// 장착 카드 한 줄 선반 — BuildZoneRow(업그레이드·서포트)와 같은 겹침 방식.
        /// · availW 안에서 카드가 적으면 gap 간격으로, 많으면 간격을 줄여 가로로 겹쳐 한 줄을 유지한다
        ///   (스크롤·줄바꿈·잘림 없음 — step 하한을 두지 않아 장수가 아무리 많아도 availW를 넘지 않는다).
        /// · 오른쪽 카드가 위에 오므로(ZIndex 증가) 각 카드는 왼쪽 띠(step 폭)가 드러나 클릭·호버·툴팁이 닿는다.
        /// · rightAlign이면 오른쪽 끝, 아니면 가운데 정렬(기존 크루 칸 배치 유지).
        /// · shelfH &gt; 0이면 그 높이 고정(카드가 없어도 선반 유지), 0이면 가장 높은 카드 높이(+1).
        /// </summary>
        private Canvas BuildAttachmentShelf(IEnumerable<Card> cards, double availW, double cardW, double gap,
            double shelfH, bool rightAlign, Action<Card, CardView> configure = null)
        {
            var list = cards.ToList();
            var views = new List<CardView>();
            double maxH = 0;
            foreach (Card a in list)
            {
                var av = new CardView(a, cardW, false, true, CardCrop.Tight, VillainAttachCounterScale);
                av.Clicked += OnCardClicked;
                AttachHover(av);
                if (configure != null) configure(a, av);
                _views[a.Uid] = av;
                views.Add(av);
                if (av.Height > maxH) maxH = av.Height;
            }

            int n = views.Count;
            double step = n > 1 ? Math.Min(cardW + gap, (availW - cardW) / (n - 1)) : 0;
            double totalW = n > 0 ? cardW + step * (n - 1) : 0;
            double left0 = rightAlign ? Math.Max(0, availW - totalW) : Math.Max(0, (availW - totalW) / 2);

            var shelf = new Canvas
            {
                Width = availW,
                Height = shelfH > 0 ? shelfH : maxH + 1,
                HorizontalAlignment = rightAlign ? HorizontalAlignment.Right : HorizontalAlignment.Center
                // ClipToBounds는 켜지 않는다 — 선택 가능 표시(떠오름·글로우)가 선반 밖으로 살짝 나가도 잘리지 않게.
            };
            for (int i = 0; i < n; i++)
            {
                Canvas.SetLeft(views[i], left0 + step * i);
                Canvas.SetTop(views[i], 0);
                Panel.SetZIndex(views[i], i);
                shelf.Children.Add(views[i]);
            }
            return shelf;
        }

        /// <summary>
        /// v1.9.5 — 카드 수와 무관하게 크기가 고정된 카드 창.
        /// · 창 안에서 카드는 세로 가운데 정렬(위아래 간격 동일) + 가로 왼쪽 정렬.
        /// · 자리가 모자라면 카드끼리 가로로 자연스럽게 겹쳐 한 줄을 유지하고(아래로 밀리지 않음),
        ///   카드가 줄어들면 다시 간격이 벌어진다.
        /// </summary>
        private UIElement BuildZoneRow(string name, Brush accent, IEnumerable<Card> cards, double width, bool allyRow)
        {
            var list = cards.OrderByDescending(c => c.Exhausted).ThenBy(c => c.Def.Ko).ToList();

            var inner = new Grid { ClipToBounds = false };   // v1.9.7 — 선택 가능 표시(떠오름)가 창 밖으로 살짝 나가도 잘리지 않게
            var items = new List<FrameworkElement>();
            var tops = new List<double>();                   // v2.0.1 — 카드마다 고정 위쪽 여백
            double topPad = Math.Max(0, (ZoneFrameH - 2 * ZonePad) / 2 - 60);   // 첫 카드 높이를 알기 전 기본값

            foreach (Card c in list)
            {
                // v1.9.8 — 카드 한 장을 만들다 실패해도 그 카드만 빠지게 한다(보드 전체를 지우지 않는다).
                FrameworkElement item = null;
                double cardH = 0;
                TryCard(() =>
                {
                var cv = new CardView(c, width, false, true, allyRow ? CardCrop.Hand : CardCrop.Tight)
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    ShowHpBar = allyRow
                };
                cardH = cv.Height;
                if (cv.ShowHpBar) cv.RefreshVisual();
                cv.Clicked += OnCardClicked;
                AttachHover(cv);
                _views[c.Uid] = cv;

                // v1.8.5 — 동료뿐 아니라 서포트·업그레이드 밑에 붙은 카드(브루노 카렐리 보관 카드 등)도
                // 카드 밑에 살짝 삐져나오는 탭으로 보여 주고, 마우스를 올리면 상세를 띄운다.
                // v1.8.7 — 캐릭터(동료) 아래에 현재 더해진 능력치 배지를 붙인다(공 → 저 → 방).
                UIElement allyBadges = null;
                if (allyRow)
                {
                    int aatk = Math.Max(0, _bv.AllyAtk(c) - c.Def.Atk);
                    int athw = Math.Max(0, _bv.AllyThw(c) - c.Def.Thw);
                    allyBadges = BonusBadges(aatk, athw, 0);
                }

                if (c.Attachments.Count > 0 || allyBadges != null)
                {
                    var cell = new StackPanel
                    {
                        Orientation = Orientation.Vertical,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top
                    };
                    cell.Children.Add(cv);
                    if (allyBadges != null) cell.Children.Add(allyBadges);
                    // v2.0.1 — 공·저지 보너스 수치가 떠 있을 때는 장착 카드 탭을 그 아래로 내린다(겹침 제거).
                    if (c.Attachments.Count > 0) cell.Children.Add(BuildAttachmentTabs(c, width, allyBadges != null ? 3 : -10));
                    item = cell;
                }
                else item = cv;
                }, c.Def.Kind + " " + c.Def.Code);

                if (item == null) continue;

                item.HorizontalAlignment = HorizontalAlignment.Left;
                // v2.0.1 — 장착 카드·버프가 붙어도 카드 자체는 제자리(같은 높이)에 둔다.
                //  칸 높이를 기준으로 카드 위치를 고정하고, 덧붙는 표시는 그 아래로만 자라게 한다.
                item.VerticalAlignment = VerticalAlignment.Top;
                if (cardH > 0) topPad = Math.Max(0, (ZoneFrameH - 2 * ZonePad - cardH) / 2);
                item.Margin = new Thickness(0, topPad, 0, 0);
                inner.Children.Add(item);
                items.Add(item);
                tops.Add(topPad);
            }

            // v1.9.7 — 빈 칸에는 '없음' 글자를 두지 않는다(테두리만 남는다).

            // 창 폭이 바뀔 때마다 겹침 간격을 다시 계산한다(카드가 적으면 한 장씩, 많으면 겹쳐서).
            Action relayout = () =>
            {
                int n = items.Count;
                double avail = inner.ActualWidth;
                if (n <= 1 || avail < 8) return;
                double step = Math.Min(width + ZoneGap, (avail - width) / (n - 1));
                double floor = width * 0.34;                       // 너무 많이 겹쳐 카드가 안 보이지 않게
                if (step < floor) step = Math.Min(floor, Math.Max(8, (avail - width) / (n - 1)));
                for (int i = 0; i < n; i++) items[i].Margin = new Thickness(i * step, tops[i], 0, 0);
            };
            inner.SizeChanged += (s, e) => relayout();

            var frame = new ChamferButton
            {
                Height = ZoneFrameH,
                Background = Theme.Alpha(accent, 0.05),
                BorderBrush = Theme.Alpha(accent, 0.55),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(ZonePad, ZonePad, ZonePad, ZonePad),
                Child = inner,
                Cursor = Cursors.Arrow
            };

            var host = new Grid();
            host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ZoneFrameH) });
            var head = Theme.Txt(name, 11.5, accent, true);
            head.Margin = new Thickness(2, 0, 0, 3);
            host.Children.Add(head);
            Grid.SetRow(frame, 1);
            host.Children.Add(frame);
            return host;
        }

        /// <summary>동료 카드 아래쪽에 살짝 겹치는 장착 카드 이름 탭 — 탭에 마우스를 올리면 그 카드의 상세 팝업.</summary>
        /// <param name="topOffset">카드 아래로부터의 간격(음수면 카드에 살짝 겹침).</param>
        private UIElement BuildAttachmentTabs(Card host, double width, double topOffset = -10)
        {
            var sp = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, topOffset, 0, 0),
                IsHitTestVisible = true
            };
            Panel.SetZIndex(sp, 50);
            double font = Math.Max(8.5, width * 0.085);
            foreach (Card a in host.Attachments)
            {
                Card attach = a;
                var label = Theme.Txt(a.Name, font, Theme.Text, true);
                var tab = new Border
                {
                    Background = Theme.Alpha(Theme.Ink, 0.95),
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 0, 2),
                    Cursor = Cursors.Hand,
                    Child = label
                    // v3.7 (0-23) — '동료에게 장착된 카드입니다…' 같은 불필요한 툴팁은 없앴다.
                    //  (마우스를 올리면 카드 상세는 그대로 뜬다.)
                };
                tab.MouseEnter += (s, e) => ShowCardDetail(attach, tab);
                tab.MouseLeave += (s, e) => HideCardDetail();
                // 웨이브2 재검사 — 14027 진동 저항은 아발란체(하수인)에 붙으면 탭으로만 보이므로,
                // 탭 클릭으로 히어로 행동(히어로 소진 → 버리기)을 발동할 수 있게 한다.
                // UI 버튼 전수 점검(2026-12-26) — 동료·하수인·서포트·업그레이드 밑 탭으로만
                // 보이는 장착 카드 중 행동이 있는 것(스카이 사이클 04015 동료 장착 행동,
                // 속박 21083·삼각관계 55062·핸드 카타나 63031 해제 행동 등)은 14027만
                // 클릭 발동되고 나머지는 상세만 떠서 PC에서 쓸 수 없었다. 발동 가능한
                // 탭은 전부 클릭으로 발동하고, 상세는 호버로 본다(선반 카드와 같은 방식).
                tab.MouseLeftButtonUp += (s, e) =>
                {
                    if (_bv.IsGuest)
                    {
                        if (attach.Def != null && _bv.CanActivate(attach)) GuestSendCmd("activate", GuestUidArg(attach.Uid));
                        else ShowCardDetail(attach, tab);
                    }
                    else if (attach.Def != null && _bv.CanActivate(attach) &&
                        _bv.Phase == Phase.Player && !_engineBusy && !_bv.GameEnded &&
                        _pay == null && _choice == null)
                        Do(() => _game.ActivateCard(attach));
                    else
                        ShowCardDetail(attach, tab);
                };
                sp.Children.Add(tab);
            }
            return sp;
        }

        /// <summary>빌런 체력바 — 빌런 카드 위에 붙는 형태(이름 텍스트 없이 상태 표시 + 체력/방어막).</summary>
        private UIElement BuildVillainBar()
        {
            int max = _bv.Villain.MaxHp;
            int hp = Math.Max(0, max - _bv.Villain.Damage);

            var sp = new StackPanel();

            var pills = new WrapPanel();
            // 보복 등 인쇄 키워드 — 빌런 보드에도 표시한다(v1.8.3)
            int ret = _bv.VillainRetaliate;
            if (ret > 0)
            {
                var rp = Theme.Pill("보복 " + ret, Theme.Red, 11);
                rp.Margin = new Thickness(0, 0, 4, 4);
                rp.ToolTip = Theme.Tip("보복 " + ret, RichText.Describe("보복"), Theme.Red);
                ToolTipService.SetInitialShowDelay(rp, 100);
                ToolTipService.SetShowDuration(rp, 20000);
                pills.Children.Add(rp);
            }
            // 기절·혼란·강인함은 빌런 카드 위 상단 오른쪽 토큰으로 보인다(v1.9.5).
            if (pills.Children.Count > 0)
            {
                pills.HorizontalAlignment = HorizontalAlignment.Center;
                pills.Margin = new Thickness(0, 0, 0, 4);
                sp.Children.Add(pills);
            }

            double hpRatio = _bv.Villain.NoHitPoints ? 1 : (max > 0 ? (double)hp / max : 0);
            string hpLabel = _bv.Villain.NoHitPoints ? "∞" : hp + " / " + max;

            // v1.9.5 — 피해 흡수 장착(강화 라이노 슈트 01098 · 크로스본즈의 방어구 04065)이 있으면
            //   체력바를 140 으로 줄이고 오른쪽에 방어막바 68 을 나란히 놓아 합이 빌런 카드 폭 214 가 되게 한다.
            List<Card> shields = _bv.Villain.Attachments
                .Where(a => a.Def.Code == "01098" || a.Def.Code == "04065").ToList();
            if (shields.Count > 0)
            {
                int cur = 0, cap = 0;
                foreach (Card shield in shields)
                {
                    cur += Math.Max(0, Game.RhinoSuitMax - shield.Damage);
                    cap += Game.RhinoSuitMax;
                }
                var bars = new Grid { Width = 214, Height = 24 };
                bars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });     // 체력
                bars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });       // 간격
                bars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });      // 방어막
                var hpBar = Theme.Bar(140, 24, hpRatio, Theme.HealthBar, hpLabel, Theme.Text);
                var sb = Theme.Bar(68, 24, cap > 0 ? (double)cur / cap : 0, Theme.ShieldBar, cur.ToString(), Theme.Text);
                Grid.SetColumn(sb, 2);
                bars.Children.Add(hpBar);
                bars.Children.Add(sb);
                sp.Children.Add(bars);
            }
            else
            {
                sp.Children.Add(Theme.Bar(214, 24, hpRatio, Theme.HealthBar, hpLabel, Theme.Text));
            }
            return sp;
        }


        /// <summary>
        /// v1.8.9 — 조우/부스트 카드의 효과를 해결하는 동안 선택 창이 떠 있어도
        /// 그 카드를 필드 왼쪽 위에 작게 남겨 둔다(TODO-4). 효과가 끝나면 엔진이 FocusCard 를 비우고,
        /// 다음 갱신에서 사라지며 버림 연출이 붙는다.
        /// </summary>
        private void RefreshFocusCard()
        {
            // v1.9.7 — 필드 왼쪽 위에 남기는 카드는 '선택 창이 떠 있는 동안'에만 보여 준다.
            // (전에는 피해 연출·공격 애니메이션 중에도 남아 있어, 히어로가 맞을 때 왼쪽 위에 카드가
            //  갑자기 뜬 것처럼 보였다.)
            // v1.9.8 — 방어 선택 창(＝적의 공격이 진행 중)에서는 **그 공격에 실제로 쓰인 부스트 카드만** 남긴다.
            //  하수인 공격은 ① 빌런 단계의 하수인 활성화 ② 배반 카드가 유발한 즉시 공격(하이드라 만세!·
            //  꼬리 휘두르기·오래된 원한 …) 두 경로가 있는데, ②에서는 그 배반 카드가 FocusCard 로 남아
            //  있는 채 방어 창이 열려 (12,12) — 영웅 카드 바로 옆 — 에 카드가 떠 보였다.
            //  빌런 공격의 부스트 카드는 "아직 효과를 처리 중"이라 예전처럼 보여 준다(v1.8.9 요청).
            bool choosing = _choice != null || _pay != null;
            Card f = choosing && _game != null && !_game.GameEnded && _menuLayer == null && _gameOverLayer == null && _discardLayer == null
                     ? _game.FocusCard : null;
            if (f != null && _choice != null && _choice.Mode == ChoiceMode.Defense && !ReferenceEquals(f, _game.BoostCard))
                f = null;
            // v2.0.1 — 방어 창에서 옆 매트로 넘겨 보면 그 부스트 카드가 이 화면 왼쪽 위에 찌꺼기처럼 남았다.
            //  창이 가리키는 플레이어가 지금 보는 매트와 다르면 왼쪽 위 카드를 걷어 낸다.
            if (f != null && _choice != null && _choice.PlayerIndex >= 0 && _choice.PlayerIndex != ViewIndex)
                f = null;
            if (f == null)
            {
                if (_focusLayer != null) _focusLayer.Visibility = Visibility.Collapsed;
                _focusCode = null;
                _focusView = null;
                return;
            }
            if (_focusLayer == null)
            {
                _focusLayer = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(12, 12, 0, 0),
                    IsHitTestVisible = false
                };
                _overlay.Children.Add(_focusLayer);
                Panel.SetZIndex(_focusLayer, 600);
            }
            _focusLayer.Visibility = Visibility.Visible;
            if (_focusCode == f.Def.Code && _focusView != null) return;
            _focusCode = f.Def.Code;
            _focusLayer.Children.Clear();
            bool land = CardView.IsLandscape(f.Def.Code);
            var cv = new CardView(f, land ? 186 : 112, false, true, land ? CardCrop.Full : CardCrop.Tight)
            {
                IsHitTestVisible = false,
                Opacity = 0.97
            };
            _focusView = cv;
            _focusLayer.Children.Add(cv);
        }

        private void RefreshHand()
        {
            UiTree.Clear(_handStack);
            if (_bv == null || _bv.Identity == null) return;
            _handDown = _bv.Phase == Phase.Villain && !_bv.GameEnded;
            bool animate = _handDown != _handDownPrev;
            // v2.0 P4 — 다른 플레이어의 매트를 보는 동안에는 그 손패를 어둡게 표시한다(8.1 D-6).
            bool dimHand = IsDuo && !ViewingActive;

            var fresh = new List<CardView>();
            var freshDelay = new List<int>();
            var seen = new HashSet<string>();
            HashSet<string> prev = _lastHandIds;
            foreach (Card c in _bv.Hand)
            {
                var cv = new CardView(c, 150, false, true, CardCrop.Hand) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
                cv.Clicked += OnCardClicked;
                // v1.8.6 — 손패 카드에 마우스를 올리면 다른 카드와 똑같이 카드 상세(이미지 + 설명)를 띄운다.
                // (v1.8.5 에서 확대 연출로 바꾸면서 상세 창이 사라졌던 문제를 되돌린다.)
                cv.OverlayZoom = true;
                AttachHover(cv);

                // _flyIn 에 남아 있는 카드는 아직 연출을 못 한 것이다.
                // v1.8.8 — 입장 연출은 '카드 뷰를 만드는 그 순간' 시작한다.
                //  · 예전에는 이 Refresh 가 카드를 정위치에 먼저 그려 놓고, Dispatcher.BeginInvoke(Loaded) 로
                //    뒤늦게 날아오는 애니메이션을 걸어서 '핸드에 카드가 먼저 생겼다가 뒤늦게 움직이는' 현상이 있었다
                //    (멀리건이 끝난 직후에 특히 두드러졌다). 이제는 생성 시점에 밖+투명으로 두고 바로 애니메이션한다.
                //  · 연출 도중 Refresh 가 다시 돌아 뷰가 새로 만들어져도(continuing) 제자리로 튀지 않고,
                //    이미 지나온 만큼을 반영한 위치에서 이어서 날아온다.
                DateTime stamp;
                bool alreadyFlying = _drawStamp.TryGetValue(c.Uid, out stamp) &&
                                     (DateTime.UtcNow - stamp).TotalMilliseconds < 1500;
                bool isNew = !_suppressDrawAnim && !alreadyFlying &&
                             (_startDraw || !prev.Contains(c.Uid));
                bool continuing = !_suppressDrawAnim && alreadyFlying;
                bool interrupt = CanInterrupt(c);
                double target = (_handDown && !interrupt) ? 76 : 0;
                if (isNew || continuing)
                {
                    _flyIn.Add(c.Uid);
                    double frac = 0;
                    if (isNew) _drawStamp[c.Uid] = DateTime.UtcNow;
                    else frac = Math.Max(0, Math.Min(1, (DateTime.UtcNow - stamp).TotalMilliseconds / 360.0));
                    // 컨테이너에 붙이기 전에 오른쪽 화면 밖 + 투명 상태로 세팅해 두어야 깜박이지 않는다.
                    cv.Shift.X = HandEnterX * (1 - frac);
                    cv.Shift.Y = target;
                    cv.Opacity = frac;
                    fresh.Add(cv);
                    freshDelay.Add(isNew ? 0 : -1);   // -1 = 이어서 날아오는 카드(지연 없이)
                }
                else
                {
                    if (cv.Shift.X > 2) cv.Shift.X = 0;      // 이미 연출이 끝난 카드는 제자리에
                    cv.Shift.Y = animate ? (_handDownPrev ? 76 : 0) : target;
                    if (animate) AnimateShift(cv.Shift, target);
                }
                if (_handDown && interrupt) cv.SetHighlight(HighlightKind.Interrupt);

                _handStack.Children.Add(cv);
                _views[c.Uid] = cv;
                seen.Add(c.Uid);
            }

            if (_bv.Hand.Count == 0)
            {
                var none = Theme.Txt("손패가 없습니다.", 12, Theme.Dim);
                none.Margin = new Thickness(10);
                _handStack.Children.Add(none);
            }
            _handDownPrev = _handDown;
            _lastHandIds = seen;
            // 손패 묶음 전체를 흐리게 — 입장 연출(Opacity 애니메이션)과 곱해져도 그대로 흐리다.
            _handStack.Opacity = dimHand ? 0.42 : 1.0;
            // 손패를 떠난 카드의 연출 기록은 지운다(다시 들어오면 새로 날아오게).
            foreach (string uid in _drawStamp.Keys.ToList())
                if (!seen.Contains(uid)) _drawStamp.Remove(uid);

            // 이번 갱신에서 손패를 떠난 카드가 있으면(버리기·사용) 그 연출이 끝난 뒤에 새 카드가 날아오게 한다.
            bool leftHand = false;
            foreach (string uid in prev) if (!seen.Contains(uid)) { leftHand = true; break; }
            int baseDelay = leftHand && fresh.Count > 0 && !_startDraw ? 380 : 0;

            // v1.8.8 — 레이아웃을 기다리지 않고 '만든 즉시' 입장 연출을 시작한다.
            // TranslateTransform/Opacity 애니메이션은 레이아웃과 무관하게 다음 렌더 프레임부터 적용되므로,
            // BeginInvoke(Loaded) 로 미룰 이유가 없다. 미루면 카드가 정위치에 한 번 보였다가 뒤늦게 움직인다.
            for (int i = 0; i < fresh.Count; i++)
            {
                CardView cv = fresh[i];
                string uid = cv.Card.Uid;
                // 새로 시작한 카드만 55ms 씩 늘어놓는다(이어서 날아오는 카드는 바로).
                int delay = freshDelay[i] >= 0 ? baseDelay + i * 55 : 0;
                cv.SlideIn(delay, freshDelay[i] < 0);
                int flyGen = _uiGen;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay + 460) };
                timer.Tick += (s2, e2) =>
                {
                    timer.Stop();
                    if (flyGen != _uiGen) return;   // 옛 판 타이머가 새 판 같은 Uid 표시를 지우지 않게
                    // v1.8.5 — 그 사이 뷰가 다시 그려졌더라도 표시는 반드시 지운다.
                    _flyIn.Remove(uid);
                };
                timer.Start();
            }
            _startDraw = false;
        }

        /// <summary>빌런 페이즈에도 쓸 수 있는 난입 카드.</summary>
        private static bool CanInterrupt(Card c)
        {
            return c.Def.Code == "01003" || c.Def.Code == "01061" || c.Def.Code == "01085" ||
                   c.Def.Code == "01052" || c.Def.Code == "01077" || c.Def.Code == "01078";
        }

        private static void AnimateShift(TranslateTransform t, double to)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(280)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            t.BeginAnimation(TranslateTransform.YProperty, a);
        }

        // 로그 카드 태그(2026-12-17) — 이름으로 찾지 않는다. 엔진이 로그 줄마다
        // 실제로 쓰인 카드 참조(LogRefs)를 실어 보내고, 여기서는 그 자리만 링크로 그린다.
        // 버려졌거나 격파된 카드, 동명 카드도 실제 쓰인 카드 그대로 열린다.

        private void RefreshLog()
        {
            // v1.8.4 — 로그는 '추가된 줄만' 붙인다.
            // 예전에는 갱신(엔진에 146곳)마다 최근 200줄을 전부 Inlines 로 다시 만들고 카드명을 정규식으로
            // 다시 찾아 링크 Run + 클로저를 수백 개씩 새로 만들었다 — 플레이가 길어질수록 가장 무거운 병목이었다.
            List<string> log = _game.Log;
            bool sameTail = _logSynced > 0 && _logSynced <= log.Count && ReferenceEquals(log[_logSynced - 1], _logTail);
            if (sameTail)
            {
                if (log.Count == _logSynced) { _logScroll.ScrollToEnd(); return; }   // 새 줄 없음 — 손댈 필요 없음
            }
            else
            {
                // 되감기(선택 취소 롤백)·판 시작 등 줄이 바뀌었으면 처음부터 다시 그린다.
                _logText.Inlines.Clear();
                _logLineInlines.Clear();
                _logSynced = Math.Max(0, log.Count - LogShownLines);
            }

            for (int i = _logSynced; i < log.Count; i++)
            {
                int before = _logText.Inlines.Count;
                string line = log[i];
                if (line.StartsWith("──")) _logText.Inlines.Add(new LineBreak());
                AppendLogLine(i, line);
                _logText.Inlines.Add(new LineBreak());
                _logLineInlines.Enqueue(_logText.Inlines.Count - before);
            }
            _logSynced = log.Count;
            _logTail = log.Count > 0 ? log[log.Count - 1] : null;

            // 화면에는 최근 LogShownLines 줄만 남긴다(오래된 줄은 앞에서부터 덜어 낸다).
            while (_logLineInlines.Count > LogShownLines)
            {
                int n = _logLineInlines.Dequeue();
                for (int i = 0; i < n && _logText.Inlines.FirstInline != null; i++)
                    _logText.Inlines.Remove(_logText.Inlines.FirstInline);
            }
            _logScroll.ScrollToEnd();
        }

        /// <summary>로그에 화면에 남기는 최대 줄 수.</summary>
        private const int LogShownLines = 160;

        /// <summary>지금까지 Inlines 에 그린 로그 줄 수(게임 로그 인덱스 기준).</summary>
        private int _logSynced;
        /// <summary>마지막으로 그린 로그 줄 — 되감기(롤백) 판별용 참조.</summary>
        private string _logTail;
        /// <summary>그린 줄마다 Inlines 에 추가된 개수(앞에서부터 덜어 낼 때 쓴다).</summary>
        private readonly Queue<int> _logLineInlines = new Queue<int>();

        /// <summary>로그 한 줄 — 엔진이 실어 보낸 카드 참조 자리만 파란 밑줄 링크로 그린다.</summary>
        private void AppendLogLine(int index, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            // 단계 전환 줄(2026-12-17) — 다른 글씨보다 조금 크게, 플레이어 단계 초록·그 외(빌런 쪽) 빨강.
            if (line.StartsWith("──") && (line.Contains("단계") || line.Contains("빌런 페이즈")))
            {
                _logText.Inlines.Add(new Run(line)
                {
                    FontSize = 14.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = line.Contains("플레이어 단계") ? Theme.Green : Theme.Red
                });
                return;
            }
            int pos = 0;
            foreach (LogCardRef r in _game.LogRefsAt(index).OrderBy(x => x.Start))
            {
                if (r.Start < pos || r.Start + r.Length > line.Length) continue;
                if (r.Start > pos)
                    _logText.Inlines.Add(new Run(line.Substring(pos, r.Start - pos)));
                string name = line.Substring(r.Start, r.Length);
                string code = r.Code;
                var link = new Run(name)
                {
                    Foreground = Theme.Blue,
                    TextDecorations = TextDecorations.Underline,
                    Cursor = Cursors.Hand
                };
                link.MouseEnter += (s2, e2) =>
                {
                    // 상세는 호버 레이어(z9000)라 로그 패널보다 앞에 뜬다.
                    ShowCardDetail(new Card(CardDatabase.Get(code)), _logText);
                };
                link.MouseLeave += (s2, e2) => HideCardDetail();
                link.MouseLeftButtonUp += (s2, e2) => ShowCardDetail(new Card(CardDatabase.Get(code)), _logText);
                _logText.Inlines.Add(link);
                pos = r.Start + r.Length;
            }
            if (pos < line.Length) _logText.Inlines.Add(new Run(line.Substring(pos)));
        }

        private void ToggleLog()
        {
            if (_guestBoardLayer != null) { ToggleGuestLog(); return; }
            _logOpen = !_logOpen;
            _logPanel.Visibility = _logOpen ? Visibility.Visible : Visibility.Collapsed;
            if (_logOpen) _logScroll.ScrollToEnd();
        }

        /// <summary>상단 [메뉴] 버튼 — 멀티 보드에서는 [방 나가기]로 바뀌어 확인 창을 띄운다.</summary>
        private void OnTopMenuClick()
        {
            if (_guestBoardLayer != null) { RequestGuestLeave(); return; }
            ShowGameMenu();
        }

        // v1.8.5 — 상단 '소리' 버튼은 없어졌다. 소리는 인게임 [메뉴] → 설정에서 켜고 끈다.

        // ──────────────────────────────────────────── 카드 클릭

        private void OnCardClicked(CardView view)
        {
            if (view == null || view.Card == null) return;
            // 멀티 보드(PC 호스트 로컬 · PC 게스트) — 같은 카드 클릭을 호스트 명령으로 보낸다(GuestBoardView.cs).
            if (_guestBoardLayer != null) { GuestOnCardClicked(view); return; }

            // 1) 결제 중
            if (_pay != null)
            {
                PaymentToggle(view.Card);
                return;
            }
            // 2) 대상/방어/난입 선택 중
            if (_choice != null)
            {
                HandleChoiceClick(view);
                return;
            }
            if (_engineBusy || _game.GameEnded) return;

            // v2.0 P4 — 다른 플레이어의 매트를 보는 동안에는 그 매트의 카드를 조작하지 않는다(8.1 D-6).
            // v3.6 — 단, 내 턴에 다른 플레이어의 [행동] 카드(서포트·업그레이드)는 쓸 수 있다(원작 룰).
            // (선택·결제 창이 떠 있을 때는 위에서 먼저 처리되므로 이 검사에 걸리지 않는다.)
            if (IsDuo && !ViewingActive && _game.Phase == Phase.Player && !_game.CanHelpActivate(view.Card)) return;

            Card c = view.Card;

            // 3) 동료/히어로가 행동 대기 중 — 적을 클릭하면 공격, 음모를 클릭하면 저지
            if (_armedAlly != null)
            {
                if (ReferenceEquals(c, _armedAlly))
                {
                    // 능력이 있는 동료(헬캣·워 머신)를 두 번 클릭하면 그 능력을 쓴다.
                    if (!_armedHero && IsAllyActivatable(_armedAlly) && !_armedAlly.Exhausted)
                    {
                        Card actor = _armedAlly;
                        DisarmAlly();
                        Do(() => _game.ActivateCard(actor));
                        return;
                    }
                    DisarmAlly();
                    return;
                }
                if (_game.Enemies.Contains(c))
                {
                    Card actor = _armedAlly;
                    bool hero = _armedHero;
                    DisarmAlly();
                    if (hero) Do(() => _game.HeroAttackTarget(c));
                    else Do(() => _game.AllyAttack(actor, c));
                    return;
                }
                if (c == _game.MainScheme || _game.SideSchemes.Contains(c))
                {
                    Card actor = _armedAlly;
                    bool hero = _armedHero;
                    DisarmAlly();
                    if (hero) Do(() => _game.HeroThwartTarget(c));
                    else Do(() => _game.AllyThwart(actor, c));
                    return;
                }
                DisarmAlly();
                if (c.Zone != Zone.Hand) return;   // 손패 카드면 대기를 풀고 그대로 사용
            }

            if (_game.Phase != Phase.Player) return;

            if (c.Uid == _game.Identity.Uid)
            {
                OnHeroCardClicked(view);
                return;
            }
            if (c.Def.Kind == CardType.Attachment && _game.IsRemovableAttachment(c))
            {
                // UI 버튼 전수 점검(2026-12-26) — 일상 행동으로 버리는 장착물(동력 흡수 21029·
                // 얼어붙음 21158·유혹 25032 등)과 형태 무관 행동(억제 목걸이 40092·제거 대상
                // 지정 32107)까지 히어로 형태를 요구해 일상 형태에서는 PC에서 버릴 수 없었다.
                // 형태 판정은 엔진 ActivateAttachment가 카드별로 한다.
                Audio.Play(SoundKind.CardSnap);
                Do(() => _game.ActivateAttachment(c));
                return;
            }
            if (c.Zone == Zone.Hand)
            {
                PlayHandCard(c);
                return;
            }
            // v3.7 (0-16) — 다중 빌런 전투: 보드에서 빌런을 직접 눌러 그 빌런을 공격한다.
            //  (전에는 공격 버튼의 대상 목록으로만 고를 수 있었다.)
            if (c.Def.Kind == CardType.Villain && _game.CrewVillains.Contains(c) && !ReferenceEquals(c, _game.ActiveCrewVillain))
            {
                Do(() => _game.HeroAttackTarget(c));
                return;
            }
            if (c.Def.Kind == CardType.Ally && _game.Play.Contains(c))
            {
                // v1.8.9 — 비전처럼 '행동' 능력이 있는 동료는, 이미 소진되어 공격/저지도 못 하는 상태라면
                // 클릭만으로 능력을 쓴다(두 번 클릭을 기다리지 않는다).
                if (c.Exhausted && IsAllyActivatable(c))
                {
                    Audio.Play(SoundKind.CardSnap);
                    Do(() => _game.ActivateCard(c));
                    return;
                }
                ArmAlly(view);
                return;
            }
            if (_game.CanActivate(c) || IsActivatable(c))
            {
                // v3.6 — 다른 플레이어의 카드면 소유자를 밝혀 발동한다.
                Audio.Play(SoundKind.CardSnap);   // 업그레이드·서포트 등 보드 카드 클릭음(2026-12-29)
                bool help = _game.CanHelpActivate(c);
                Do(() => { if (help) _game.ActivateHelpCard(c); else _game.ActivateCard(c); });
                return;
            }
            view.PlayPulse();
        }

        private static bool IsActivatable(Card c)
        {
            return c.Def.Code == "01006" || c.Def.Code == "01064" || c.Def.Code == "01091" ||
                   c.Def.Code == "01092" || c.Def.Code == "01093" || c.Def.Code == "01015" ||
                   c.Def.Code == "01018" || c.Def.Code == "01068" ||
                   c.Def.Code == "01056" || c.Def.Code == "01080" ||   // 전술공격팀 · 의료팀
                   c.Def.Code == "01035" || c.Def.Code == "01037" ||   // 아크 원자로 · 마크 V 헬멧
                   c.Def.Code == "01038" || c.Def.Code == "01039" ||   // 동력 건틀릿 · 로켓 부츠
                   c.Def.Code == "01026" || c.Def.Code == "01027" ||   // 초인 법무 부서 · 집중된 분노
                   c.Def.Code == "01045" || c.Def.Code == "01034" ||   // 황금 도시 · 스타크 타워
                   // v1.8.0
                   c.Def.Code == "06017" || c.Def.Code == "09008" ||   // 영웅의 전당 · 생텀 생토럼
                   c.Def.Code == "08005" || c.Def.Code == "09009" ||   // 제29 안전가옥 · 레비테이션 망토
                   c.Def.Code == "08015" || c.Def.Code == "08016" ||   // 심문실 · 감시팀
                   c.Def.Code == "09018" || c.Def.Code == "09019" ||   // 의료팀 · 야간 간호사
                   c.Def.Code == "10024" || c.Def.Code == "10029" ||   // 헬리캐리어 · 순경
                   c.Def.Code == "09025" || c.Def.Code == "06025" ||   // 어벤져스 맨션(신규 코드)
                   c.Def.Code == "10023" || c.Def.Code == "05022" ||
                   c.Def.Code == "06007";                              // 아스가르드(안내)
        }

        /// <summary>클릭해서 능력을 쓰는 동료(다른 동료는 클릭하면 공격/저지 대기).</summary>
        /// <remarks>v1.8.9 — 화이트리스트(01020·01030·09002)를 엔진의 CanActivate 로 바꿔
        /// 비전(01068)처럼 목록에 빠진 동료의 능력을 쓸 수 없던 문제를 없앴다.</remarks>
        private bool IsAllyActivatable(Card c)
        {
            return c != null && c.Def.Kind == CardType.Ally && _game.CanActivate(c);
        }

        private void PlayHandCard(Card c)
        {
            Audio.Play(SoundKind.CardSnap);   // 손패 카드 클릭음(2026-12-29)
            // v3.5 — 21185 시스템 충격: 손에서 클릭하면 일상 행동(자원을 내고 게임에서 제거).
            if (c.Def != null && c.Def.Code == "21185")
            {
                Do(() => _game.ActivateCard(c));
                return;
            }
            Card played = c;
            int cost = _game.ComputeCost(c.Def);
            bool left = false;
            Do(() =>
            {
                _game.PlayCard(played);
                left = !_game.Hand.Contains(played);
            });
            // 실제로 냈을 때만 떨어지는 모션(취소했는데 카드가 떨어지던 버그 수정)
            if (left && _views.TryGetValue(played.Uid, out CardView v))
            {
                v.PlayDrop(cost >= 3);
                if (cost >= 3) ShakeScreen(9 + Math.Min(8, cost));
            }
        }

        // ──────────────────────────────────────────── 동료/히어로 행동 대기

        private void ArmAlly(CardView view)
        {
            if (view == null || view.Card == null) return;
            if (view.Card.Exhausted)
            {
                Audio.Play(SoundKind.Deny);
                _statusText.Text = Josa.Eun(view.Card.Name) + " 이미 소진되었습니다.";
                return;
            }
            DisarmAlly();
            _armedAlly = view.Card;
            _armedView = view;
            _armedHero = false;
            view.PlayFloat(true);
            HighlightAttackables(true);
            _statusText.Text = IsAllyActivatable(_armedAlly)
                ? $"{_armedAlly.Name} 행동 대기 — 빛나는 적을 클릭하면 공격, 음모를 클릭하면 저지, 같은 카드를 다시 클릭하면 능력 (우클릭으로 취소)"
                : $"{_armedAlly.Name} 행동 대기 — 빛나는 적을 클릭하면 공격, 음모를 클릭하면 저지 (우클릭으로 취소)";
            Audio.Play(SoundKind.CardSnap);   // 동료 카드 클릭음(2026-12-29)
        }

        /// <summary>히어로 카드 클릭 — 히어로는 붕 떠서 공격/저지 대기, 일상은 아무 것도 하지 않는다(회복은 버튼만).</summary>
        private void OnHeroCardClicked(CardView view)
        {
            if (_game.Form != Form.Hero)
            {
                // 일상 형태에서는 카드를 클릭해도 회복이 발동하지 않는다 — 회복은 [회복] 버튼으로만.
                if (_game.Identity.Exhausted)
                {
                    Audio.Play(SoundKind.Deny);
                    _statusText.Text = $"{Josa.Iga(_game.AlterName)} 이미 소진되었습니다.";
                }
                else
                {
                    _statusText.Text = "일상 형태입니다. 회복은 [회복] 버튼으로, 변신은 [변신!] 버튼으로 합니다.";
                    Audio.Play(SoundKind.CardSnap);   // 영웅 카드 클릭음(2026-12-29)
                }
                if (view != null) view.PlayPulse();
                return;
            }
            if (_game.Identity.Exhausted)
            {
                Audio.Play(SoundKind.Deny);
                _statusText.Text = $"{Josa.Iga(_game.HeroName)} 이미 소진되었습니다.";
                return;
            }
            DisarmAlly();
            _armedAlly = _game.Identity;
            _armedView = view;
            _armedHero = true;
            view.PlayFloat(true);
            HighlightAttackables(true);
            _statusText.Text = $"{_game.HeroName} 행동 대기 — 빛나는 적을 클릭하면 공격, 음모를 클릭하면 저지 (우클릭으로 취소)";
            Audio.Play(SoundKind.CardSnap);   // 영웅 카드 클릭음(2026-12-29)
        }

        private void DisarmAlly()
        {
            bool was = _armedAlly != null;
            if (_armedView != null)
            {
                _armedView.PlayFloat(false);
                _armedView.TiltToward(0);
            }
            _armedAlly = null;
            _armedView = null;
            _armedHero = false;
            if (was) HighlightAttackables(false);
        }

        /// <summary>공격/저지 대기 중인 히어로·동료가 때릴 수 있는 대상을 눈에 띄게 표시한다.</summary>
        private void HighlightAttackables(bool on)
        {
            if (_views == null) return;
            foreach (KeyValuePair<string, CardView> kv in _views)
            {
                Card c = kv.Value != null ? kv.Value.Card : null;
                if (c == null) continue;
                if (_armedAlly != null && ReferenceEquals(c, _armedAlly)) continue;
                bool enemy = _game.Enemies.Contains(c);
                bool scheme = ReferenceEquals(c, _game.MainScheme) || _game.SideSchemes.Contains(c);
                if (enemy || scheme) kv.Value.SetHighlight(on ? HighlightKind.Target : HighlightKind.None);
            }
        }

        /// <summary>갱신으로 카드가 새로 그려져도 떠 있는 상태를 유지한다.</summary>
        private void ReapplyArmed()
        {
            if (_armedAlly == null) return;
            bool alive = _armedHero ? !_game.Identity.Exhausted && _game.Form == Form.Hero
                                    : _game.Play.Contains(_armedAlly) && !_armedAlly.Exhausted;
            if (!alive)
            {
                _armedAlly = null;
                _armedView = null;
                _armedHero = false;
                return;
            }
            CardView v;
            if (_views.TryGetValue(_armedAlly.Uid, out v))
            {
                _armedView = v;
                v.PlayFloat(true);
            }
            HighlightAttackables(true);
        }

        private void TiltArmedToward(CardView target)
        {
            if (_armedView == null || target == null || target == _armedView) return;
            try
            {
                Point a = _armedView.TranslatePoint(new Point(_armedView.ActualWidth / 2, _armedView.ActualHeight / 2), _overlay);
                Point t = target.TranslatePoint(new Point(target.ActualWidth / 2, target.ActualHeight / 2), _overlay);
                double dx = t.X - a.X;
                double angle = dx >= 0 ? 14 : -14;
                if (Math.Abs(dx) < 40) angle = 0;
                _armedView.TiltToward(angle);
            }
            catch { }
        }

        private void UntiltArmed()
        {
            if (_armedView != null) _armedView.TiltToward(0);
        }

        // ──────────────────────────────────────────── 엔진 호출 래퍼

        private void Do(Action action)
        {
            if (_engineBusy) return;
            _engineBusy = true;
            Game acting = _game;
            var before = new HashSet<string>(_game.Hand.Select(c => c.Uid));
            try
            {
                action();
            }
            catch (GameAbandonedException)
            {
                // '처음부터'로 판을 버렸다 — 진행 중이던 루프만 조용히 끝낸다.
            }
            catch (Exception ex)
            {
                if (_statusText != null) _statusText.Text = "오류: " + ex.Message;
            }
            finally
            {
                _engineBusy = false;
                // 도중에 '처음부터'로 판이 바뀌었으면 옛 행동의 마무리가 새 판을 다시 그리지 않는다.
                if (ReferenceEquals(_game, acting))
                {
                    // v2.0 P4 — 턴이 넘어갔거나 빌런 단계로 들어가면 대상 플레이어의 매트로 따라간다(8.1 D-7).
                    if (IsDuo && _choice == null) FollowActive();
                    Refresh();
                    AnimateDraw(-1, before);
                }
            }
        }

        /// <summary>덱에서 손패로 날아오는 연출 — 경신 시 RefreshHand 가 직접 처리한다.</summary>
        private void AnimateDraw(int count, HashSet<string> before = null)
        {
            // RefreshHand 에서 새 카드를 미리 화면 밖에 두고 SlideIn 으로 처리하므로 추가 작업이 없다.
        }

        private Point DeckCenter()
        {
            // 덱은 화면에 두지 않는다 — 카드는 오른쪽 화면 밖에서 날아온다.
            double w = _overlay != null && _overlay.ActualWidth > 0 ? _overlay.ActualWidth : Width;
            double h = _overlay != null && _overlay.ActualHeight > 0 ? _overlay.ActualHeight : Height;
            return new Point(w + 150, h * 0.66);
        }

        // ──────────────────────────────────────────── IUi

        public int Choose(ChoicePrompt prompt)
        {
            if (prompt == null || OverlaysBlocked) return -1;
            LocalizePrompt(prompt);   // v1.8.4 — 선택 창에 [mental] 같은 영문 태그를 그대로 내보내지 않는다
            // v2.0 P4 — 이 창이 특정 플레이어를 대상으로 하면(방어·조우 공개 등) 그 매트로 자동 전환한다(D-4).
            if (IsDuo && prompt.PlayerIndex >= 0 && prompt.PlayerIndex < _game.PlayerCount && prompt.PlayerIndex != _viewIndex)
            {
                _viewIndex = prompt.PlayerIndex;
                Refresh();
            }
            int result;
            switch (prompt.Mode)
            {
                case ChoiceMode.EncounterReveal: result = ShowEncounterReveal(prompt); break;
                case ChoiceMode.Defense: result = ShowDefenseChoice(prompt); break;
                case ChoiceMode.Interrupt:
                    {
                        // v2.0.1 — 난입은 어떤 카드든 '손패에서 난입 가능' 방식(카드를 직접 눌러 발동)으로 통일한다.
                        //  · 선택지가 모두 카드(손패·플레이 영역)를 가리키면 인라인 강조 + [넘어간다].
                        //  · 플레이 영역의 업그레이드/서포트 난입도 테이블에서 그 카드를 눌러 발동한다(중복 창 없음).
                        //  · 카드가 아닌 선택지가 섞여 있을 때만 예전 목록 창/다중 선택 창을 쓴다.
                        var enabled = prompt.Options.Where(o => o != null && o.Enabled).ToList();
                        bool allCards = enabled.Count > 0 && enabled.All(o => o.Tag is Card);
                        bool anyVisible = allCards && enabled.Any(o => ((Card)o.Tag) != null && _views.ContainsKey(((Card)o.Tag).Uid));
                        if (anyVisible)
                        {
                            result = ShowInterruptChoice(prompt);
                            break;
                        }
                        if (prompt.AllowMulti && !allCards) { result = ShowInterruptWindow(prompt); break; }
                        // v3.17.20(2026-12-31) — 선택지가 카드 여러 장으로 묶인 창(부스트 조정·
                        // 반응 여러 장·레이스 부스트 취소 등)은 버튼 목록 대신 핸드컷 카드
                        // 가로 나열 창(모바일 시안 v3와 같은 UX). 카드 1장·텍스트 선택지는 기존 창.
                        if (IsMultiCardChoice(prompt)) { result = ShowMultiCardChoice(prompt); break; }
                        result = ShowReactionChoice(prompt);
                        break;
                    }
                case ChoiceMode.TargetEnemy:
                case ChoiceMode.TargetScheme:
                case ChoiceMode.TargetHand:
                case ChoiceMode.TargetCharacter: result = PickOnBoard(prompt); break;
                default:
                    // v1.8.2 — 카드 고르기는 카드를 직접 클릭하는 창, 나머지 반응·선택은 제목과 버튼만 있는 창.
                    // 단, 덱 탐색처럼 본 카드를 확인시켜야 하는 창(ForceCardChoice)은
                    // 조건에 맞는 카드가 없어 전 옵션이 비활성이어도 카드 창으로 보여 준다.
                    result = prompt.ForceCardChoice || prompt.Options.Any(o => o.Enabled && DefOf(o) != null) ? ShowCardChoice(prompt) : ShowReactionChoice(prompt);
                    break;
            }
            // v2.0 P4 — 고른 선택지가 플레이어를 가리키면 그 매트로 따라간다(ChooseOnePlayer 등).
            if (IsDuo && result >= 0 && result < prompt.Options.Count)
            {
                int pi = prompt.Options[result].PlayerIndex;
                if (pi >= 0 && pi < _game.PlayerCount) _viewIndex = pi;
            }
            // 창이 끝나면 □ 로 접어 둔 상태도 끝난다(빌런 단계 전환 잠금이 풀린 채로 남지 않게).
            _peekHidden = 0;
            return result;
        }

        /// <summary>
        /// 선택 창에 보일 문구의 영문 자원 태그를 한국어로 바꾼다(v1.8.4).
        /// 엔진 곳곳에서 "[energy] 자원을 소모합니다" 같은 문구를 쓰기 때문에 표시 직전에 한 번에 정리한다.
        /// </summary>
        private static void LocalizePrompt(ChoicePrompt prompt)
        {
            if (prompt == null) return;
            prompt.Title = Game.Ko(prompt.Title);
            prompt.Message = Game.Ko(prompt.Message);
            prompt.CancelLabel = Game.Ko(prompt.CancelLabel);
            if (prompt.Options == null) return;
            foreach (Choice o in prompt.Options)
            {
                if (o == null) continue;
                o.Label = Game.Ko(o.Label);
                o.Detail = Game.Ko(o.Detail);
            }
        }

        public PaymentResult Pay(PaymentRequest request)
        {
            // 결제 창 문구도 같은 규칙으로 정리한다(v1.8.4).
            if (request != null)
            {
                request.Title = Game.Ko(request.Title);
                request.Message = Game.Ko(request.Message);
                request.CancelLabel = Game.Ko(request.CancelLabel);
                request.ConfirmLabel = Game.Ko(request.ConfirmLabel);
            }
            var session = new PaySession
            {
                Req = request,
                Physical = request.RequirePhysical,
                Mix = request.RequireMix,
                Open = request.OpenAmount,
                Need = request.RequirePhysical ? request.PhysicalNeeded : request.Cost
            };
            _pay = session;
            BuildPayOrgCards(request);
            _payBar.Visibility = Visibility.Visible;
            SetButtonText(_btnPay, string.IsNullOrEmpty(request.ConfirmLabel) ? "지불하기" : request.ConfirmLabel);
            // 취소 불가 결제(음파 폭발 등)는 취소 버튼 자체를 숨긴다(2026-12-18).
            if (_btnPayCancel != null)
            {
                SetButtonText(_btnPayCancel, string.IsNullOrEmpty(request.CancelLabel) ? "취소" : request.CancelLabel);
                _btnPayCancel.Visibility = request.Cancelable ? Visibility.Visible : Visibility.Collapsed;
            }
            // v3.6 — 2인 대납: 상대 손패 카드로 낼 수 있으면 매트 전환 안내를 붙인다(부가 설명 없이 한 줄).
            bool helpSuffix = request != null && request.Options.Any(o => o.Source == "help" && o.Value > 0);
            SetPaymentRequirement(request, helpSuffix);
            ApplyPaymentHighlights();
            UpdatePayText();

            Pump();

            // v3.6 — 결제를 기다리는 동안 '처음부터'/'진행도 초기화'가 들어오면 ResetGameplayUi 가
            //   _pay 를 null 로 지우고 Pump 를 풀어 준다. 그때 _pay.Result 를 그대로 읽으면
            //   NullReferenceException 이 난다(실기 제보). 지워졌으면 안전하게 '취소'로 돌려준다.
            PaymentResult result;
            if (_pay == null || !ReferenceEquals(_pay, session))
            {
                result = new PaymentResult { Cancelled = true };
            }
            else
            {
                result = _pay.Result ?? new PaymentResult { Cancelled = true };
                _pay = null;
            }
            if (_payBar != null) _payBar.Visibility = Visibility.Collapsed;
            if (_views != null)
                foreach (CardView v in _views.Values) v.SetHighlight(HighlightKind.None);
            return result;
        }

        private static string SaveSub(PaymentRequest r)
        {
            string s = r.CardKo;
            if (r.DiscountInfo > 0) s += "  (헬리캐리어 -" + r.DiscountInfo + ")";   // 표시 전용 — Need(=Cost)에 이미 반영됨
            return s;
        }

        /// <summary>
        /// 결제 창의 '무엇을 내는지' 줄 — 부가 설명 없이 자원 표기만(자원 0/2 바로 밑).
        /// 자원 요구는 '육체 ×2'로 접지 않고 아이콘을 개수만큼 나란히 보여 준다(2026-12-15).
        /// </summary>
        private void SetPaymentRequirement(PaymentRequest r, bool helpSuffix)
        {
            string suffix = helpSuffix ? "   ·   ◀▶ 상대 대납" : "";
            string markup = PaymentRequirementMarkup(r);
            if (markup != null)
            {
                // 토큰마다 확정 아이콘 + 자원명이 인라인으로 그려진다(RichText.Fill).
                RichText.Fill(_paySub, markup + suffix, 14, Theme.Dim);
                _paySub.TextAlignment = TextAlignment.Center;
                return;
            }
            _paySub.FontSize = 12;
            _paySub.Text = PaymentRequirementLine(r) + suffix;
        }

        /// <summary>자원 요구를 토큰 마크업으로 — 정신·육체·육체면 "[mental] · [physical] · [physical]". 요구가 아니면 null.</summary>
        private static string PaymentRequirementMarkup(PaymentRequest r)
        {
            if (r == null) return null;
            if (!string.IsNullOrEmpty(r.RequireMix))
            {
                var parts = new List<string>();
                foreach (char ch in r.RequireMix)
                {
                    // 구간62 E6 — 종류 무관('a')·만능('w') 칸도 표시한다.
                    string tok = ch == 'e' ? "[energy]" : ch == 'm' ? "[mental]" : ch == 'p' ? "[physical]"
                        : ch == 'a' ? "종류 무관" : ch == 'w' ? "[wild]" : null;
                    if (tok != null) parts.Add(tok);
                }
                return parts.Count > 0 ? string.Join(" · ", parts) : null;
            }
            if (r.RequirePhysical)
            {
                int n = Math.Max(0, r.PhysicalNeeded);
                if (n == 0) return null;
                var parts = new List<string>();
                for (int i = 0; i < n; i++) parts.Add("[physical]");
                return string.Join(" · ", parts);
            }
            return null;
        }

        private static string PaymentRequirementLine(PaymentRequest r)
        {
            if (r == null) return "";
            if (!string.IsNullOrEmpty(r.RequireMix)) return PaymentRules.Describe(r.RequireMix);
            if (r.RequirePhysical) return CardText.IconsKo("physical", Math.Max(0, r.PhysicalNeeded));
            if (r.OpenAmount) return r.Message ?? "";
            return SaveSub(r);
        }

        public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null)
        {
            switch (kind)
            {
                case AnimKind.Banner:
                case AnimKind.BigBanner:
                    ShowBanner(text ?? "", kind == AnimKind.BigBanner ? Theme.Red : Theme.Gold, kind == AnimKind.BigBanner);
                    return;
                // v1.8.6 — 기절!/혼란! 을 화면 가운데에 크게 띄운다.
                // (v1.8.3 에서 엔진은 이 연출을 요청했지만 UI 스위치에 처리기가 없어 아무것도 안 보였다.)
                case AnimKind.Status:
                    {
                        string label = string.IsNullOrEmpty(text) ? "상태!" : text;
                        ShowBanner(label, label.Contains("기절") ? Theme.Purple : Theme.Blue, true);
                        return;
                    }
                // v1.9.10 — 단계가 넘어갈 때(플레이어 ↔ 빌런) 가운데에 '단계전환!' 을 약 1초 크게 띄운다.
                case AnimKind.PhaseChange:
                    {
                        string label = string.IsNullOrEmpty(text) ? "단계전환!" : text;
                        ShowBanner(label, Theme.Gold, true, 1000);
                        return;
                    }
                case AnimKind.Charge:
                    _attackerUid = targetUid;
                    PlayCharge(targetUid);
                    return;
                case AnimKind.Strike:
                case AnimKind.HeroStrike:
                    PlayStrike(kind, targetUid, text, attackerUid);
                    return;
                case AnimKind.Destroy:
                    PlayDestroyByCode(targetUid, text);
                    return;
                // 타격감 — 피해/강인함/격파는 충돌 순간에 맞춰 즉시 재생한다(Refresh 를 기다리지 않는다).
                // 숫자·파편 고스트는 Refresh 뒤에도 남고, 흔들림/번쩍임만 pending 으로 새 뷰에 이어 얹는다.
                case AnimKind.Damage:
                    PlayDamageFx(targetUid, text);
                    return;
                case AnimKind.ToughBreak:
                    PlayToughBreakFx(targetUid, text);
                    return;
                case AnimKind.Defeat:
                    PlayDefeatFx(targetUid, text);
                    return;
                default:
                    _pending.Add(new PendingAnim { Kind = kind, Uid = targetUid, Text = text });
                    return;
            }
        }

        public void ShowVictoryProgress(VictoryReport report)
        {
            if (report == null) return;
            // 해금·기록은 승리창 안에서 바로 보여 준다(승리 배너에 가려지지 않도록 배너는 따로 띄우지 않는다).
            _victoryReport = report;
        }

        public void Sound(SoundKind kind)
        {
            Audio.Play(kind);
        }

        public void GameOver(bool win, string reason)
        {
            // v1.8.6 — 승리를 결정한 마지막 공격의 연출(파티클·비행·복귀)이 끝난 뒤에 승리 화면을 띄운다.
            // 연출 도중에 화면을 덮으면 공격이 잘린 것처럼 보였다.
            TimeSpan wait = _fxUntil - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                int overGen = _uiGen;
                var timer = new DispatcherTimer { Interval = wait + TimeSpan.FromMilliseconds(220) };
                timer.Tick += (s2, e2) =>
                {
                    timer.Stop();
                    if (overGen != _uiGen) return;   // 새 판 위에 옛 승패 화면을 띄우지 않는다
                    ShowGameOverScreen(win, reason);
                };
                timer.Start();
                return;
            }
            ShowGameOverScreen(win, reason);
        }

        /// <summary>승리/패배 화면 — 연출이 끝난 뒤에 그린다.</summary>
        private void ShowGameOverScreen(bool win, string reason)
        {
            int overGen = _uiGen;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (overGen != _uiGen) return;
                ShowBanner(win ? "승리!" : "패배...", win ? Theme.Gold : Theme.Red, true);
                VictoryReport rep = _victoryReport ?? (win ? _game.LastVictory : null);

                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.72) };
                var panel = new Border
                {
                    Background = Theme.PanelBg,
                    BorderBrush = win ? Theme.Gold : Theme.Red,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(20),
                    Padding = new Thickness(40, 32, 40, 30),
                    MinWidth = 560,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(win ? Theme.Gold : Theme.Red, 34, 0.4)
                };
                var sp = new StackPanel();

                var t = Theme.Txt(win ? "승리!" : "패배", 46, win ? Theme.Gold : Theme.Red, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(t);

                if (win && rep != null)
                {
                    if (rep.HasUnlock)
                    {
                        var sc = Theme.Txt("새 시나리오 해금!", 24, Theme.Green, true);
                        sc.HorizontalAlignment = HorizontalAlignment.Center;
                        sc.Margin = new Thickness(0, 10, 0, 0);
                        sp.Children.Add(sc);
                    }
                    if (rep.UnlockedHeroes.Count > 0 || rep.HeroChoicePending)
                    {
                        var hero = Theme.Txt("새 영웅 해금!", 24, Theme.Green, true);
                        hero.HorizontalAlignment = HorizontalAlignment.Center;
                        hero.Margin = new Thickness(0, 6, 0, 0);
                        sp.Children.Add(hero);
                    }

                    // v1.8.5 — 턴수 문구는 작게, 볼드 없이.
                    var line = Theme.Txt($"{rep.HeroKo} x {rep.ScenarioKo} {rep.DifficultyName} {rep.Turns}턴", 14.5, Theme.Dim, false);
                    line.HorizontalAlignment = HorizontalAlignment.Center;
                    line.Margin = new Thickness(0, 16, 0, 0);
                    sp.Children.Add(line);
                }
                else
                {
                    var msg = Theme.Txt(reason, 16, Theme.Text);
                    msg.Margin = new Thickness(0, 12, 0, 0);
                    msg.TextAlignment = TextAlignment.Center;
                    msg.HorizontalAlignment = HorizontalAlignment.Center;
                    sp.Children.Add(msg);
                    string infoText = (rep != null ? rep.HeroKo + " x " + rep.ScenarioKo + " · " : "") + "라운드 " + _game.Round;
                    var info = Theme.Txt(infoText, 13, Theme.Dim);
                    info.Margin = new Thickness(0, 8, 0, 0);
                    info.HorizontalAlignment = HorizontalAlignment.Center;
                    sp.Children.Add(info);
                }

                // v3.16.11 — 사용자 요청: 캠페인 시나리오에서 패배해도 잠그지 않고 같은 시나리오부터
                //   바로 다시 도전할 수 있다. 그래서 [처음부터] 버튼을 막지 않는다.
                bool campaignLocked = false;

                var grid = new Grid();
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 0, 0) };
                // v1.8.4 — 패배 팝업에도 [처음부터]. 메인 메뉴를 거치지 않고 같은 설정으로 바로 재도전.
                if (!win && !campaignLocked)
                {
                    var retry = Theme.BigButton("처음부터", () =>
                    {
                        _overlay.Children.Remove(grid);
                        if (_gameOverLayer == grid) _gameOverLayer = null;
                        RestartCurrentGame();
                    }, Theme.Blue);
                    retry.MinWidth = 200;
                    retry.Margin = new Thickness(0, 0, 8, 0);
                    buttons.Children.Add(retry);
                }
                var ok = Theme.BigButton(win ? "확인" : "메인 메뉴", () =>
                {
                    _overlay.Children.Remove(grid);
                    if (_gameOverLayer == grid) _gameOverLayer = null;
                    if (win) ShowVictoryRewards(rep);
                    else ShowMainMenu();
                }, win ? Theme.Gold : Theme.Red);
                ok.Margin = new Thickness(0);
                ok.MinWidth = win ? 240 : 200;
                buttons.Children.Add(ok);
                sp.Children.Add(buttons);

                panel.Child = sp;

                grid.Children.Add(dim);
                grid.Children.Add(panel);
                // 패배 창 아래에도 게임 중 창들과 같은 플레이매트 보기(□) 버튼을 붙인다.
                // 별도 버튼이 아니라 AddPeekToggle 의 그 버튼/동작 그대로다 — 누르면
                // 패배 창과 dim 이 숨고 플레이 매트가 보이며, 다시 누르면 돌아온다.
                if (!win) AddPeekToggle(grid, panel);

                if (_gameOverLayer != null) _overlay.Children.Remove(_gameOverLayer);
                _gameOverLayer = grid;
                _overlay.Children.Add(grid);
            }));
        }

        /// <summary>
        /// 승리 뒤 보상을 차례로 보여 준다 — ① 새 시나리오 해금(빌런 카드) → ② 영웅 해금(카드를 직접 선택).
        /// 각 화면은 클릭하면 다음으로 넘어간다(v1.8.1).
        /// </summary>
        private void ShowVictoryRewards(VictoryReport rep)
        {
            if (rep == null || (!rep.HasUnlock && !(rep.HeroChoicePending && PendingHeroCandidates(out string _).Count > 0)))
            {
                ShowMainMenu();
                return;
            }

            if (rep.HasUnlock)
            {
                var host = new Grid { Background = Theme.Alpha(Colors.Black, 0.82), IsHitTestVisible = true };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg, 0.99),
                    BorderBrush = Theme.Green,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(20),
                    Padding = new Thickness(36, 28, 36, 26),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Green, 34, 0.42)
                };
                var sp = new StackPanel();
                var title = Theme.Txt("새 시나리오 해금!", 38, Theme.Green, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(title);

                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
                foreach (string key in rep.UnlockedScenarios)
                {
                    ScenarioInfo sc = CardDatabase.Scenario(key);
                    if (sc == null) continue;
                    string code = sc.Villains(rep.Difficulty).FirstOrDefault() ?? "";
                    if (string.IsNullOrEmpty(code) || !CardDatabase.All.ContainsKey(code)) continue;
                    var cv = new CardView(new Card(CardDatabase.Get(code)), 214, false, true, CardCrop.Hand)
                    {
                        Margin = new Thickness(0, 0, 14, 0),
                        IsHitTestVisible = false
                    };
                    row.Children.Add(cv);
                }
                sp.Children.Add(row);

                panel.Child = sp;
                host.Children.Add(panel);
                AddPeekToggle(host, panel);
                _overlay.Children.Add(host);
                Audio.Play(SoundKind.Impact);

                host.MouseLeftButtonUp += (s, e) =>
                {
                    CloseModal(host);
                    var next = new VictoryReport
                    {
                        HeroKey = rep.HeroKey, HeroKo = rep.HeroKo,
                        ScenarioKey = rep.ScenarioKey, ScenarioKo = rep.ScenarioKo,
                        Difficulty = rep.Difficulty, Turns = rep.Turns,
                        HeroChoicePending = rep.HeroChoicePending
                    };
                    ShowVictoryRewards(next);
                };
                return;
            }

            // 새 영웅 해금 — 자동 확정(마지막 1명)이라도 반드시 카드를 띄워 알려 준다(v1.8.3).
            if (rep.UnlockedHeroes != null && rep.UnlockedHeroes.Count > 0)
            {
                var got = rep.UnlockedHeroes;
                var host = new Grid { Background = Theme.Alpha(Colors.Black, 0.82), IsHitTestVisible = true };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg, 0.99),
                    BorderBrush = Theme.Green,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(20),
                    Padding = new Thickness(36, 28, 36, 26),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Green, 34, 0.42)
                };
                var sp = new StackPanel();
                var title = Theme.Txt("새 영웅 해금!", 38, Theme.Green, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(title);
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
                foreach (string key in got)
                {
                    HeroDeckInfo hd = CardDatabase.HeroDecks.FirstOrDefault(h => h.Key == key);
                    if (hd == null) continue;
                    var cv = new CardView(new Card(CardDatabase.Get(hd.Hero)), 214, false, true, CardCrop.Hand)
                    {
                        Margin = new Thickness(0, 0, 14, 0),
                        IsHitTestVisible = false
                    };
                    row.Children.Add(cv);
                }
                sp.Children.Add(row);
                panel.Child = sp;
                host.Children.Add(panel);
                AddPeekToggle(host, panel);
                _overlay.Children.Add(host);
                Audio.Play(SoundKind.Win);

                host.MouseLeftButtonUp += (s2, e2) =>
                {
                    CloseModal(host);
                    var next = new VictoryReport
                    {
                        HeroKey = rep.HeroKey, HeroKo = rep.HeroKo,
                        ScenarioKey = rep.ScenarioKey, ScenarioKo = rep.ScenarioKo,
                        Difficulty = rep.Difficulty, Turns = rep.Turns,
                        HeroChoicePending = rep.HeroChoicePending
                    };
                    ShowVictoryRewards(next);
                };
                return;
            }

            // 영웅 해금 — 후보 카드를 직접 눌러 고른다.
            List<string> candidates = PendingHeroCandidates(out string pack);
            if (candidates.Count > 0 && !string.IsNullOrEmpty(pack))
            {
                ShowHeroChoicePopup(pack, candidates,
                    key => pack == Progress.Wave1Pack ? _progress.ChooseWave1Hero(key) : _progress.ChooseWave1bHero(key),
                    () =>
                    {
                        try { ProgressStore.Save(_progress); } catch { }
                        // 다른 팩의 보상이 아직 남아 있으면 이어서 보여 준다.
                        VictoryReport more = new VictoryReport { HeroChoicePending = true };
                        if (PendingHeroCandidates(out string next).Count > 0) ShowVictoryRewards(more);
                        else ShowMainMenu();
                    });
                return;
            }

            ShowMainMenu();
        }

        /// <summary>아직 해금되지 않은 택1 후보 영웅과 그 팩.</summary>
        private List<string> PendingHeroCandidates(out string pack)
        {
            pack = "";
            var list = new List<string>();
            if (_progress == null) return list;
            if (_progress.PendingHeroChoices(Progress.Wave1Pack) > 0 && _progress.LockedWave1Heroes().Count > 0)
            {
                pack = Progress.Wave1Pack;
                list.AddRange(_progress.LockedWave1Heroes());
                return list;
            }
            if (_progress.PendingHeroChoices(Progress.Wave1bPack) > 0 && _progress.LockedWave1bHeroes().Count > 0)
            {
                pack = Progress.Wave1bPack;
                list.AddRange(_progress.LockedWave1bHeroes());
            }
            return list;
        }

        /// <summary>
        /// v1.8.8 — 전역 최소 대기(AnimBeatMs)를 없앴다.
        /// 엔진이 요청한 시간 그대로만 기다린다. 예전에는 모든 Pause 에 0.9초(그 다음 0.5초)를 강제로 걸어
        /// 작은 동작들까지 뚝뚝 끊기고 서로 엉켰다 — 연출이 실제로 겹치는 곳(핸드 버림·신속 공격)만
        /// 각자 필요한 만큼 기다린다.
        /// 테스트(StubUi)의 Pause 는 아무것도 하지 않으므로 단위 테스트는 그대로 빠르게 돈다.
        /// </summary>
        public void Pause(int milliseconds)
        {
            if (milliseconds <= 0) return;
            PauseRaw(milliseconds);
        }

        /// <summary>최소 텀을 강제하지 않는 대기(연출이 끝나기를 기다릴 때).</summary>
        private void PauseRaw(int milliseconds)
        {
            if (milliseconds <= 0) return;
            try
            {
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    frame.Continue = false;
                };
                timer.Start();
                // Pause 대기 프레임도 _pumps 에 등록한다 — 전에는 등록이 없어 '처음부터'를 눌러도
                // 이 대기가 안 풀렸고, 60ms 뒤 새 판 시작이 옛 엔진 Pause 안에서 재진입으로 돌았다.
                // 그 뒤 옛 엔진이 깨어나 새 판 위에 조우 공개·피해 연출을 얹던 것이 잔여 버그의 본체다.
                _pumps.Add(frame);
                try { Dispatcher.PushFrame(frame); }
                finally { _pumps.Remove(frame); }
            }
            catch { }
        }

        // ──────────────────────────────────────────── 부스트 / 2페이즈 / 알림

        public void ShowBoost(Card boost, int icons, BoostKind kind, int baseValue, int totalIcons)
        {
            // 2026-12-30 — 부스트는 한 장씩 순차 누적 공개: baseValue=직전 누적, totalIcons=이번 카드 몫.
            // 식은 "직전 누적 + 이번 부스트 = 새 누적"(3+0=3 → 3+1=4 → 4+2=6).
            if (boost == null || OverlaysBlocked) return;
            try
            {
                bool attack = kind == BoostKind.Attack;
                Brush accent = attack ? Theme.Red : Theme.Blue;
                int total = baseValue + totalIcons;

                // v1.8.6 — 음모·환경처럼 가로형 카드는 잘라 줄이지 않고 카드 상세와 같은 크기로 보여 준다.
                // v1.8.9 — 어느 카드든 같은 높이가 되도록 높이를 먼저 정하고 폭을 비율로 구한다(TODO-10).
                const double boostCardH = 246;
                bool landscape = CardView.IsLandscape(boost.Def.Code);
                CardCrop crop = landscape ? CardCrop.Full : CardCrop.Tight;
                double cardW = boostCardH / Math.Max(0.2, CardView.CropRatio(boost.Def.Code, crop));
                double panelW = landscape ? cardW + 290 + 16 + 4 + 32 : Math.Max(520, cardW + 290 + 16 + 4 + 32);

                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.55), IsHitTestVisible = false };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.98),
                    BorderBrush = accent,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(16, 14, 16, 12),
                    MaxWidth = 1200,
                    Width = panelW,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(accent, 30, 0.4)
                };

                var body = new StackPanel { Orientation = Orientation.Horizontal };
                var img = new CardView(boost, cardW, false, true, crop)
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 0, 4, 0)
                };

                // v1.8.4 — 부스트 창의 카드에 마우스를 올리면 '★ 부스트' 효과까지 보여 준다.
                // (예전에는 일반 본문 효과만 나오고 부스트 문구가 빠졌다.)
                img.Hovered += v =>
                {
                    CardHover.ShowBoostSection = true;
                    CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                    ShowCardDetail(boost, v);
                };
                img.Unhovered += v =>
                {
                    HideCardDetail();
                    CardHover.ShowBoostSection = false;
                };
                body.Children.Add(img);

                var info = new StackPanel { Width = 290, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };

                // 이번 부스트가 공격인지 암약인지 — 맨 위에 크게
                var title = Theme.Txt(attack ? "공격 부스트!" : "암약 부스트!", 28, accent, true);
                info.Children.Add(title);

                // 직전 누적 + 이번 부스트 = 새 누적 — 박스 없이 바로 합산만 보여 준다.
                var math = new TextBlock { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, FontFamily = Theme.Font };
                math.Inlines.Add(new Run((attack ? "공격 " : "암약 ") + baseValue) { Foreground = Theme.Text, FontWeight = FontWeights.Bold });
                math.Inlines.Add(new Run(" + ") { Foreground = Theme.Dim });
                math.Inlines.Add(new Run("부스트 " + totalIcons) { Foreground = Theme.Gold, FontWeight = FontWeights.Bold });
                math.Inlines.Add(new Run(" = ") { Foreground = Theme.Dim });
                math.Inlines.Add(new Run(attack ? "총 피해 " + total : "총 위협 +" + total)
                {
                    Foreground = accent,
                    FontWeight = FontWeights.Bold,
                    FontSize = 23
                });
                math.FontSize = 17;
                info.Children.Add(math);

                // ★ 부스트 — 노란 볼드체 제목 + 효과문(본문과 분리된 boostText)
                string star = Game.HasBoostStarEffect(boost.Def) ? boost.Def.BoostText : "";
                if (!string.IsNullOrEmpty(star))
                {
                    var head = Theme.Txt("★ 부스트", 16, Theme.Gold, true);
                    head.Margin = new Thickness(0, 12, 0, 0);
                    info.Children.Add(head);
                    var tb = new TextBlock { Margin = new Thickness(0, 4, 0, 0) };
                    RichText.Fill(tb, star, 15, Theme.Text, Theme.Gold, _game.Form);
                    info.Children.Add(tb);
                }

                body.Children.Add(info);

                var grid = new StackPanel();
                grid.Children.Add(body);
                panel.Child = grid;

                var root = new Grid();
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                Audio.Play(SoundKind.Reveal);

                // 사용자가 확인할 때까지 멈춰 있는다.
                root.IsHitTestVisible = true;
                root.Cursor = Cursors.Hand;
                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                _overlay.Children.Remove(root);
                CardHover.ShowBoostSection = false;
                HideCardDetail();
            }
            catch { }
        }

        /// <summary>
        /// 부스트 카드 여러 장을 한 화면에 나란히 — 각 카드의 아이콘과 이번 활성화 총합을 함께 보여 준다(v1.8.3).
        /// </summary>
        public void ShowBoosts(IList<Card> boosts, BoostKind kind, int baseValue, int totalIcons)
        {
            if (boosts == null || boosts.Count == 0 || OverlaysBlocked) return;
            try
            {
                bool attack = kind == BoostKind.Attack;
                Brush accent = attack ? Theme.Red : Theme.Blue;

                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.62), IsHitTestVisible = false };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.985),
                    BorderBrush = accent,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(16, 14, 16, 12),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 1400,
                    Effect = Theme.Glow(accent, 30, 0.4)
                };
                var col = new StackPanel();
                var head = Theme.Txt(attack ? "공격 부스트!" : "암약 부스트!", 26, accent, true);
                head.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(head);

                var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
                foreach (Card boost in boosts)
                {
                    // v1.8.6 — 가로형(음모·환경) 부스트 카드는 잘라 줄이지 않고 상세 보기와 같은 비율로.
                    // v1.8.9 — 모든 부스트 카드의 높이를 같게 맞춘다(TODO-10).
                    bool land = CardView.IsLandscape(boost.Def.Code);
                    CardCrop bcrop = land ? CardCrop.Full : CardCrop.Tight;
                    double bw = 246 / Math.Max(0.2, CardView.CropRatio(boost.Def.Code, bcrop));
                    var cell = new StackPanel { Width = bw + 12, Margin = new Thickness(6, 0, 6, 0) };
                    var img = new CardView(boost, bw, false, true, bcrop)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    // v1.8.4 — 여러 장 부스트 창에서도 호버 시 부스트 효과가 보이게
                    Card bc = boost;
                    img.Hovered += v =>
                    {
                        CardHover.ShowBoostSection = true;
                        CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                        ShowCardDetail(bc, v);
                    };
                    img.Unhovered += v =>
                    {
                        HideCardDetail();
                        CardHover.ShowBoostSection = false;
                    };
                    cell.Children.Add(img);
                    var icons = Theme.Txt("부스트 +" + boost.Def.Boost, 17, Theme.Gold, true);
                    icons.HorizontalAlignment = HorizontalAlignment.Center;
                    icons.Margin = new Thickness(0, 6, 0, 0);
                    cell.Children.Add(icons);
                    string star = Game.HasBoostStarEffect(boost.Def) ? boost.Def.BoostText : "";
                    if (!string.IsNullOrEmpty(star))
                    {
                        var tb = new TextBlock { Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
                        RichText.Fill(tb, star, 12.5, Theme.Text, Theme.Gold, _game != null ? _game.Form : (Form?)null);
                        cell.Children.Add(tb);
                    }
                    row.Children.Add(cell);
                }
                col.Children.Add(row);

                int total = baseValue + totalIcons;
                var math = Theme.Txt(
                    (attack ? "공격 " : "암약 ") + baseValue + " + 부스트 " + totalIcons + " (카드 " + boosts.Count + "장) = " +
                    (attack ? "총 피해 " + total : "총 위협 +" + total),
                    22, accent, true);
                math.HorizontalAlignment = HorizontalAlignment.Center;
                math.Margin = new Thickness(0, 14, 0, 0);
                col.Children.Add(math);

                panel.Child = col;

                var root = new Grid { IsHitTestVisible = true, Cursor = Cursors.Hand };
                root.Children.Add(dim);
                root.Children.Add(panel);
                _overlay.Children.Add(root);
                Audio.Play(SoundKind.Reveal);
                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                _overlay.Children.Remove(root);
                CardHover.ShowBoostSection = false;
                HideCardDetail();
            }
            catch { }
        }

        /// <summary>카드 효과문에서 ★(부스트 별표) 효과만 뽑아낸다.</summary>
        private static string StarEffect(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int idx = text.IndexOf("★", StringComparison.Ordinal);
            if (idx < 0) idx = text.IndexOf("[star]", StringComparison.Ordinal);
            if (idx < 0) return "";
            string s = text.Substring(idx);
            if (s.StartsWith("[star]")) s = "★" + s.Substring(6);
            return s.Trim();
        }

        /// <summary>
        /// 메인 음모 단계 전환 알림(v1.8.4) — 새 음모 카드와 임계치를 보여 주고 확인을 기다린다.
        /// 울트론의 1B→2A(NORAD 공격)·2B→3A 처럼 음모만 넘어가는 경우에도 화면이 바뀜을 알린다.
        /// </summary>
        public void ShowSchemeAdvance(Card newScheme, string caption)
        {
            if (OverlaysBlocked) return;
            try
            {
                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.7), IsHitTestVisible = true };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.985),
                    BorderBrush = Theme.Blue,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(22),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Blue, 38, 0.42)
                };
                var outer = new StackPanel();
                var title = Theme.Txt(string.IsNullOrEmpty(caption) ? "음모 진행!" : caption, 38, Theme.Blue, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                outer.Children.Add(title);

                if (newScheme != null && newScheme.Def != null)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
                    var cv = new CardView(new Card(newScheme.Def) { Uid = newScheme.Uid }, 300, false, true, CardCrop.Scheme)
                    {
                        ShowThreatBar = true,
                        ThreatCur = 0,
                        ThreatMax = Math.Max(1, newScheme.Def.BaseThreat),
                        ThreatCurrentOnly = true,
                        IsHitTestVisible = false
                    };
                    cv.RefreshVisual();
                    row.Children.Add(cv);
                    outer.Children.Add(row);

                    var name = Theme.Txt(newScheme.Def.Ko + " · 임계치 " + _game.MainSchemeMax, 18, Theme.Text, true);
                    name.HorizontalAlignment = HorizontalAlignment.Center;
                    name.Margin = new Thickness(0, 12, 0, 0);
                    outer.Children.Add(name);
                }

                panel.Child = outer;
                var root = new Grid();
                // v1.9.11 — 창을 root 에 먼저 넣고 □ 버튼을 붙인다.
                //   (버튼 부착이 창을 세로 묶음으로 감싸므로, 순서가 뒤바뀌면 '이미 다른 부모가 있다' 예외로
                //    창이 아예 뜨지 않았다 — try/catch 에 가려 조용히 실패했다.)
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                Audio.Play(SoundKind.Phase);

                root.IsHitTestVisible = true;
                root.Cursor = Cursors.Hand;
                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                _overlay.Children.Remove(root);
            }
            catch { }
        }

        /// <summary>
        /// 카드 한 장을 화면 중앙에 크게 보여 준다(v1.9.3) — 캉 2단계 '시간의 지배자(2B)' 연출.
        /// 제목은 카드 이름만 적는다(부가 설명 금지 원칙).
        /// </summary>
        public void ShowBigCard(Card card, string caption)
        {
            if (card == null || card.Def == null || OverlaysBlocked) return;
            try
            {
                bool landscape = card.Def.Kind == CardType.MainScheme || card.Def.Kind == CardType.SideScheme || card.Def.Kind == CardType.PlayerSideScheme;
                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.72), IsHitTestVisible = true };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.98),
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(20, 18, 20, 18),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Gold, 44, 0.5)
                };
                var outer = new StackPanel();
                var title = Theme.Txt(string.IsNullOrEmpty(caption) ? card.Def.Ko : caption, 34, Theme.Gold, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                title.Margin = new Thickness(0, 0, 0, 12);
                outer.Children.Add(title);

                var cv = new CardView(card, landscape ? 520 : 400, false, true,
                    landscape ? CardCrop.Scheme : (card.Def.Kind == CardType.Villain ? CardCrop.Villain : CardCrop.Full))
                {
                    IsHitTestVisible = false,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                cv.RefreshVisual();
                outer.Children.Add(cv);
                panel.Child = outer;

                var root = new Grid { IsHitTestVisible = true, Cursor = Cursors.Hand };
                // v1.9.11 — 창을 root 에 먼저 넣고 □ 버튼을 붙인다(순서가 뒤바뀌면 창이 뜨지 않는다).
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                Audio.Play(SoundKind.Reveal);

                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                _overlay.Children.Remove(root);
            }
            catch { }
        }

        public void ShowPhaseChange(Card newVillain, IList<string> extraCodes, string caption)
        {
            if (OverlaysBlocked) return;
            try
            {
                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.7), IsHitTestVisible = true };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.985),
                    BorderBrush = Theme.Red,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(18),
                    Padding = new Thickness(22),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Red, 40, 0.45)
                };
                var outer = new StackPanel();
                var title = Theme.Txt(string.IsNullOrEmpty(caption) ? "2페이즈!" : caption, 38, Theme.Red, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                outer.Children.Add(title);

                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                if (newVillain != null)
                {
                    // TODO-1 — 단계 전환 팝업의 빌런 카드도 빌런 크롭(v1.8.3)
                    row.Children.Add(new CardView(new Card(newVillain.Def) { Uid = newVillain.Uid, MaxHp = newVillain.MaxHp }, 230, false, true, CardCrop.Villain)
                    {
                        Margin = new Thickness(0, 0, 14, 0),
                        IsHitTestVisible = false
                    });
                }
                outer.Children.Add(row);

                foreach (string code in extraCodes ?? new List<string>())
                {
                    if (!CardDatabase.All.ContainsKey(code)) continue;
                    var def = CardDatabase.Get(code);
                    bool landscape = def.Kind == CardType.MainScheme || def.Kind == CardType.SideScheme || def.Kind == CardType.PlayerSideScheme;
                    var extraCard = new Card(def) { MaxHp = def.Hp };
                    extraCard.Threat = _game.SideSchemeBaseThreat(extraCard);   // 웨이브1 검수 A — 등장 팝업도 인당 시작 위협 총량
                    var extraView = new CardView(extraCard, landscape ? 280 : 210, false, true,
                        landscape ? CardCrop.Scheme : (def.Hp > 0 ? CardCrop.Hand : CardCrop.Tight))
                    {
                        Margin = new Thickness(0, 0, 14, 0),
                        ShowThreatBar = landscape,
                        ThreatCur = extraCard.Threat,
                        ThreatMax = extraCard.Threat,
                        IsHitTestVisible = false
                    };
                    if (landscape) extraView.RefreshVisual();
                    row.Children.Add(extraView);
                }

                panel.Child = outer;
                var root = new Grid();
                // v1.9.11 — 창을 root 에 먼저 넣고 □ 버튼을 붙인다.
                //   (버튼 부착이 창을 세로 묶음으로 감싸므로, 순서가 뒤바뀌면 '이미 다른 부모가 있다' 예외로
                //    창이 아예 뜨지 않았다 — try/catch 에 가려 조용히 실패했다.)
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                // 단계가 넘어갈 때 콰앙 하는 강한 타격음 + 화면 흔들림
                Audio.Play(SoundKind.Impact);
                ShakeScreen(26);

                root.IsHitTestVisible = true;
                root.Cursor = Cursors.Hand;
                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                _overlay.Children.Remove(root);
            }
            catch { }
        }

        public void RevealTaken(IList<Card> cards, string caption = null)
        {
            if (cards == null || cards.Count == 0 || OverlaysBlocked) return;
            try
            {
                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.55) };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.98),
                    BorderBrush = Theme.Blue,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(16),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = Theme.Glow(Theme.Blue, 26, 0.35)
                };

                // 카드만 깔끔하게 보여 주고, 사용자가 클릭하면 닫힌다(가져온 카드는 이미 손패로 들어가 있다).
                var title = Theme.Txt("카드 확인!", 26, Theme.Gold, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                title.Margin = new Thickness(0, 0, 0, 12);
                var col = new StackPanel();
                col.Children.Add(title);
                // v1.9.9 — 카드가 적어도 확인 창의 카드 목록이 가운데에 모인다.
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (Card c in cards)
                {
                    // v1.8.7 — 확인 창에서도 카드에 마우스를 올리면 상세 팝업이 창 위로 뜬다.
                    var cv = new CardView(c, 140, false, true, CardCrop.Hand) { Margin = new Thickness(5, 0, 5, 0) };
                    Card shown = c;
                    cv.MouseEnter += (s2, e2) => ShowCardDetail(shown, cv);
                    cv.MouseLeave += (s2, e2) => HideCardDetail();
                    row.Children.Add(cv);
                }
                col.Children.Add(row);
                // v1.8.6 — 버린 카드에 따라 효과가 달라지는 카드는 실제 적용되는 효과를 카드 아래에 적는다.
                if (!string.IsNullOrEmpty(caption))
                {
                    var cap = Theme.Txt(caption, 15.5, Theme.Gold, true);
                    cap.HorizontalAlignment = HorizontalAlignment.Center;
                    cap.TextAlignment = TextAlignment.Center;
                    cap.TextWrapping = TextWrapping.Wrap;
                    cap.MaxWidth = 720;
                    cap.Margin = new Thickness(0, 12, 0, 0);
                    col.Children.Add(cap);
                }
                panel.Child = col;

                var root = new Grid { IsHitTestVisible = true, Cursor = Cursors.Hand };
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                // v1.8.7 — 모달 위에서도 카드 상세 팝업이 가려지지 않도록 호버 레이어를 맨 위로 올린다.
                BringHoverToFront();
                Audio.Play(SoundKind.Reveal);

                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                HideCardDetail();
                _overlay.Children.Remove(root);
            }
            catch { }
        }

        public void Notify(string title, string message, string cardCode = null)
        {
            // v3.7 (0-24) — 버린 카드 알림은 한 장씩 띄우지 않고 **한 번에 모아** 보여 준다.
            //  여러 장이면 모달 창으로 모아 보여 주고 마우스 클릭을 기다린다(클릭 뒤 게임 재개).
            if (title == "버린 카드" && !string.IsNullOrEmpty(cardCode))
            {
                _discardBatch.Add(new NoticeJob { Title = title, Message = message, Code = cardCode });
                if (!_discardBatchScheduled)
                {
                    _discardBatchScheduled = true;
                    int batchGen = _uiGen;
                    Dispatcher.BeginInvoke(new Action(() => { if (batchGen == _uiGen) FlushDiscardBatch(); }),
                        System.Windows.Threading.DispatcherPriority.Background);
                }
                return;
            }
            if (_discardBatch.Count > 0) FlushDiscardBatch();
            _noticeQueue.Enqueue(new NoticeJob { Title = title, Message = message, Code = cardCode });
            PumpNotices();
        }

        private readonly List<NoticeJob> _discardBatch = new List<NoticeJob>();
        private bool _discardBatchScheduled;

        /// <summary>v3.7 (0-24) — 모아 둔 버린 카드 알림을 한 번에 보여 준다.</summary>
        private void FlushDiscardBatch()
        {
            _discardBatchScheduled = false;
            if (_discardBatch.Count == 0) return;
            var batch = new List<NoticeJob>(_discardBatch);
            _discardBatch.Clear();
            if (OverlaysBlocked) return;
            if (batch.Count == 1)
            {
                _noticeQueue.Enqueue(batch[0]);
                PumpNotices();
                return;
            }
            try
            {
                var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.55) };
                var panel = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.98),
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(18, 14, 18, 16),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MaxWidth = 1100,
                    Effect = Theme.Glow(Theme.Gold, 26, 0.35)
                };
                var col = new StackPanel();
                var title = Theme.Txt("버린 카드 " + batch.Count + "장", 24, Theme.Gold, true);
                title.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(title);
                var line = new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 12, 0, 0)
                };
                foreach (NoticeJob job in batch)
                {
                    CardDef def = null;
                    try { def = CardDatabase.Get(job.Code); } catch { }
                    if (def != null)
                    {
                        var cv = new CardView(new Card(def), 110, false, true, CardCrop.Hand) { Margin = new Thickness(4, 0, 4, 4) };
                        Card shown = cv.Card;
                        cv.MouseEnter += (s2, e2) => ShowCardDetail(shown, cv);
                        cv.MouseLeave += (s2, e2) => HideCardDetail();
                        line.Children.Add(cv);
                    }
                }
                col.Children.Add(line);
                panel.Child = col;
                var root = new Grid { IsHitTestVisible = true, Cursor = Cursors.Hand };
                root.Children.Add(dim);
                root.Children.Add(panel);
                AddPeekToggle(root, panel);
                _overlay.Children.Add(root);
                BringHoverToFront();
                Audio.Play(SoundKind.Reveal);
                root.MouseLeftButtonUp += (s, e) => Release();
                Pump();
                HideCardDetail();
                _overlay.Children.Remove(root);
            }
            catch { }
        }

        private sealed class NoticeJob
        {
            public string Title, Message, Code;
        }

        private readonly Queue<NoticeJob> _noticeQueue = new Queue<NoticeJob>();
        private bool _noticeShowing;

        /// <summary>알림을 하나씩 띄운다 — 앞의 알림이 사라진 뒤 다음 알림이 나온다(최대 6개만 대기).</summary>
        private void PumpNotices()
        {
            if (_noticeShowing || _noticeQueue.Count == 0) return;
            NoticeJob job = _noticeQueue.Dequeue();
            _noticeShowing = true;
            int noticeGen = _uiGen;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (noticeGen != _uiGen) return;   // 옛 판 알림을 새 판에 띄우지 않는다
                try
                {
                    var panel = new Border
                    {
                        Background = Theme.Alpha(Theme.PanelBg, 0.98),
                        BorderBrush = Theme.Gold,
                        BorderThickness = new Thickness(1.5),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(14, 10, 16, 10),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 0, 250),
                        Effect = Theme.Glow(Theme.Gold, 22, 0.35),
                        IsHitTestVisible = false,
                        Opacity = 0
                    };
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    if (!string.IsNullOrEmpty(job.Code))
                    {
                        var img = new Image { Source = CardView.LoadImage(job.Code), Width = 54, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 10, 0) };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        if (img.Source != null) row.Children.Add(img);
                    }
                    var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    sp.Children.Add(Theme.Txt(job.Title, 13.5, Theme.Gold, true));
                    var m = Theme.Txt(job.Message, 12, Theme.Text);
                    m.MaxWidth = 420;
                    m.Margin = new Thickness(0, 3, 0, 0);
                    sp.Children.Add(m);
                    row.Children.Add(sp);
                    panel.Child = row;
                    _overlay.Children.Add(panel);

                    panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                    // v1.9.12 — 버린 카드 목록처럼 긴 알림은 읽을 시간을 조금 더 준다(최대 1.5초 → 4초).
                    int holdMs = 1500 + (job.Message != null && job.Message.Length > 40
                        ? Math.Min(2500, (job.Message.Length - 40) * 25) : 0);
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(holdMs) };
                    timer.Tick += (s2, e2) =>
                    {
                        timer.Stop();
                        if (noticeGen != _uiGen) return;
                        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
                        fade.Completed += (s3, e3) =>
                        {
                            _overlay.Children.Remove(panel);
                            _noticeShowing = false;
                            PumpNotices();
                        };
                        panel.BeginAnimation(OpacityProperty, fade);
                    };
                    timer.Start();
                    panel.MouseLeftButtonUp += (s4, e4) => { timer.Stop(); _overlay.Children.Remove(panel); _noticeShowing = false; PumpNotices(); };
                }
                catch
                {
                    _noticeShowing = false;
                    PumpNotices();
                }
            }));
        }

        // ──────────────────────────────────────────── 버린 카드 더미

        /// <summary>덱 / 버린 카드 버튼의 숫자를 갱신한다.</summary>
        private void RefreshPileButtons()
        {
            if (_bv == null) return;
            if (_btnDeck != null) SetButtonText(_btnDeck, "덱 (" + _bv.DeckCount + ")");
            if (_btnDiscard != null)
            {
                SetButtonText(_btnDiscard, "버린 카드 (" + _bv.DiscardCount + ")");
                bool playable = _bv.CanPlayLockjawFromDiscard;
                _btnDiscard.BorderBrush = playable ? Theme.Gold : Theme.Line;
                _btnDiscard.BorderThickness = new Thickness(playable ? 1.5 : 1);
            }
        }


        /// <summary>호버 확대 레이어를 항상 맨 위로 — 어떤 팝업 위에서도 잘리거나 가려지지 않게.</summary>
        private void BringHoverToFront()
        {
            if (_hover == null) return;
            if (_overlay.Children.Contains(_hover)) _overlay.Children.Remove(_hover);
            _overlay.Children.Add(_hover);
        }

        /// <summary>엔진이 아직 응답 대기 중이면 잠깐 미루고 새 게임을 시작한다.</summary>
        private void RetryNewGame(int tries)
        {
            if (tries > 25) return;
            if (_engineBusy || _pay != null || _choice != null)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    RetryNewGame(tries + 1);
                };
                t.Start();
                return;
            }
            NewGameFlow();
        }

        private readonly List<DispatcherFrame> _pumps = new List<DispatcherFrame>();

        /// <summary>
        /// v3.13.8 — 대기창(Pump)의 자동 타임아웃을 없앴다.
        /// 사용자 제보: "시간 지나면 확인창 같은 거 넘어가거든? 멀리건도 그렇고? 타임아웃제도 없애줘, 고민 좀 하는데 넘어가버림".
        /// 예전에는 25초짜리 감시 타이머가 있어 멀리건·선택창·확인창·결제창이 저절로 닫혔다.
        /// 이제는 사용자가 직접 버튼을 누를 때까지 무한정 기다린다.
        /// 대기 중 예외로 프레임이 남는 문제는 전역 예외 처리기(Program.cs)의 <see cref="AbortPumps"/> 가 풀어 준다.
        /// </summary>
        private void Pump()
        {
            var frame = new DispatcherFrame();
            _pumps.Add(frame);
            _frame = frame;
            try
            {
                Dispatcher.PushFrame(frame);
            }
            finally
            {
                _pumps.Remove(frame);
                _frame = _pumps.Count > 0 ? _pumps[_pumps.Count - 1] : null;
            }
        }

        /// <summary>
        /// v3.8 — 모든 대기(Pump)를 푼다. 전역 예외 처리기(Program.cs)가 부른다 —
        /// 대기 중 예외가 나면 그 대기창의 [시작]/[사용] 버튼 핸들러가 실행되지 않아 프레임이 영원히 남기 때문이다.
        /// </summary>
        public void AbortPumps()
        {
            try { ReleaseAllPumps(); } catch { }
        }

        private void Release()
        {
            if (_frame != null) _frame.Continue = false;
        }

        /// <summary>
        /// v2.0.1 — 겹쳐 열린 대기(부스트 창·멀리건·선택 창 …)를 모두 깨운다.
        /// '처음부터'로 판을 버릴 때 예전 판의 창이 닫힌 채 새 판 위에 남지 않게 한다.
        /// </summary>
        private void ReleaseAllPumps()
        {
            for (int i = 0; i < _pumps.Count; i++) _pumps[i].Continue = false;
            if (_frame != null) _frame.Continue = false;
        }

        // ──────────────────────────────────────────── 대상 선택 (보드 직접 클릭)

        private int PickOnBoard(ChoicePrompt prompt)
        {
            if (OverlaysBlocked) return -1;
            _choiceResult = -1;
            _choice = prompt;
            _choiceMap = new Dictionary<string, int>();
            for (int i = 0; i < prompt.Options.Count; i++)
            {
                if (!prompt.Options[i].Enabled) continue;
                Card c = prompt.Options[i].Tag as Card;
                if (c != null) _choiceMap[c.Uid] = i;
            }
            // 후보 카드가 전부 보드에서 직접 클릭 가능할 때만 보드 클릭 방식으로 고른다.
            // 덱·버린 더미·따로 놓은 카드처럼 클릭할 수 없는 후보가 하나라도 섞이면
            // 그 후보를 영영 고를 수 없으므로 카드 목록 창으로 대신한다(2026-12-30 전수조사 표 3:
            // 43021 특수 훈련·45169a 실종 뮤턴트 수색·49020 신병 모집의 SetAside 후보,
            // 매직 히어로 형태에서 덱 맨 위 후보가 _views에 있으나 클릭 핸들러가 없는 경우 포함).
            // 카드가 아닌 선택지(건너뛰기 등)는 이 판정에 넣지 않는다 — 기존처럼 취소 버튼이 맡는다.
            bool anyCard = false;
            bool allClickable = true;
            foreach (Choice o in prompt.Options)
            {
                if (o == null || !o.Enabled) continue;
                Card cc = o.Tag as Card;
                if (cc == null) continue;
                anyCard = true;
                if (!IsPickBoardClickable(cc)) allClickable = false;
            }
            if (anyCard && allClickable && IsDuo &&
                !_choiceMap.Keys.Any(k => _views.ContainsKey(k)))
            {
                // v2.0 P4 — 후보가 전부 다른 플레이어의 매트에 있으면 그 매트로 옮겨 직접 고르게 한다(8.1 D-8).
                int target = -1;
                foreach (Choice o in prompt.Options)
                {
                    if (o == null || !o.Enabled) continue;
                    Card cc = o.Tag as Card;
                    if (cc == null) continue;
                    int oi = OwnerIndex(cc);
                    if (oi >= 0 && oi != ViewIndex) { target = oi; break; }
                }
                if (target >= 0)
                {
                    _viewIndex = target;
                    Refresh();
                }
            }
            if (!anyCard || !allClickable)
            {
                _choice = null;
                _choiceMap = null;
                // 화면에 없는 카드라도 카드 창/반응 창으로 보여 준다(설명 문구 없이 카드만).
                if (prompt.Options.Any(o => o.Enabled && DefOf(o) != null)) return ShowCardChoice(prompt);
                return ShowReactionChoice(prompt);
            }
            // 효과 출처 — 대상 선택 바 맨 위에 "카드 이름!"과 효과 설명(2026-12-17).
            bool hasFx = !string.IsNullOrEmpty(prompt.EffectSource) &&
                (prompt.Title == null || !prompt.Title.Contains(prompt.EffectSource));
            _choiceTitle.Text = hasFx ? prompt.EffectSource + "! " + prompt.Title : prompt.Title;
            _choiceTitle.Foreground = Theme.Target;
            bool progress = IsProgressText(prompt.Message);
            string fxMsg = !string.IsNullOrEmpty(prompt.EffectSummary) ? prompt.EffectSummary
                : (!string.IsNullOrEmpty(prompt.EffectSource) ? prompt.Message : "");
            _choiceHint.Text = progress ? prompt.Message : (fxMsg ?? "");
            _choiceHint.FontSize = progress || !string.IsNullOrEmpty(_choiceHint.Text) ? 17 : 12;
            _choiceHint.FontWeight = progress ? FontWeights.Bold : FontWeights.Normal;
            _choiceHint.Foreground = progress || !string.IsNullOrEmpty(_choiceHint.Text) ? Theme.Text : Theme.Dim;
            _choiceHint.MaxWidth = prompt.Mode == ChoiceMode.TargetHand ? 620 : double.PositiveInfinity;
            _btnTakeHit.Visibility = Visibility.Collapsed;
            SetButtonText(_btnChoiceCancel, string.IsNullOrEmpty(prompt.CancelLabel) ? "취소" : prompt.CancelLabel);
            Theme.Enable(_btnChoiceCancel, prompt.Cancelable);
            _btnChoiceCancel.Visibility = prompt.Cancelable ? Visibility.Visible : Visibility.Collapsed;
            _choiceBar.BorderBrush = Theme.Target;
            _choiceBar.Visibility = Visibility.Visible;
            _choiceDefense.Visibility = Visibility.Collapsed;
            ClearChoiceExtras();
            ApplyChoiceHighlights();
            Audio.Play(SoundKind.Click);

            Pump();

            int result = _choiceResult;
            _choice = null;
            _choiceMap = null;
            _choiceBar.Visibility = Visibility.Collapsed;
            _choiceHint.MaxWidth = double.PositiveInfinity;
            foreach (CardView v in _views.Values) v.SetHighlight(HighlightKind.None);
            return result;
        }

        /// <summary>
        /// 이 후보를 보드에서 직접 클릭해 고를 수 있는가.
        /// _views에 있어도 클릭 핸들러(OnCardClicked)가 붙지 않는 표시 전용 뷰가 세 곳 있다 —
        /// 매직 덱 맨 위(RefreshHero), 인보케이션 덱 맨 위, 덱 밖 특수 카드(SetAside 중
        /// 플레이어 카드). 이 셋은 보이는 것과 달리 클릭해도 선택이 되지 않으므로 제외한다.
        /// 나머지 _views 뷰는 전부 OnCardClicked가 붙어 HandleChoiceClick으로 선택된다.
        /// 듀오에서 다른 플레이어 매트의 손패·플레이 영역·아이덴티티 카드는 선택 중
        /// 매트 전환(CanSwitchMat)이 가능하므로 클릭 가능으로 본다.
        /// </summary>
        private bool IsPickBoardClickable(Card c)
        {
            if (c == null) return false;
            // 보드·손패에 있는 카드만 직접 클릭할 수 있다. 덱·버린 더미·따로 놓은 카드 등은
            // 표시 전용 뷰가 있어도(아래 세 곳) 클릭 선택이 되지 않는다. 듀오에서 보고 있는
            // 매트가 행동 플레이어와 다를 때도 이 구역 판정이 표시 전용 뷰를 걸러 낸다.
            if (c.Zone != Zone.Play && c.Zone != Zone.Hand) return false;
            if (_bv != null)
            {
                if (_bv.HasMagikTop && _bv.MagikTopCard != null && _bv.MagikTopCard.Uid == c.Uid) return false;
                if (_bv.InvocationTop != null && _bv.InvocationTop.Uid == c.Uid) return false;
                if (_bv.OutOfDeckPlayerCards.Any(x => x != null && x.Uid == c.Uid)) return false;
            }
            if (_views.ContainsKey(c.Uid)) return true;
            return IsDuo && OwnerIndex(c) >= 0;
        }

        /// <summary>v1.9.7 — "1/3 — 남은 피해 2점" 처럼 진행률로 시작하는 문구인가.</summary>
        private static bool IsProgressText(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int slash = s.IndexOf('/');
            if (slash <= 0) return false;
            for (int i = 0; i < slash; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        /// <summary>난입 기회 — 손패의 난입 카드가 빨갛게 빛나고, 클릭하면 곧바로 발동한다.</summary>
        private int ShowInterruptChoice(ChoicePrompt prompt)
        {
            _choiceResult = -1;
            _choice = prompt;
            _choiceMap = new Dictionary<string, int>();
            for (int i = 0; i < prompt.Options.Count; i++)
            {
                if (!prompt.Options[i].Enabled) continue;
                Card c = prompt.Options[i].Tag as Card;
                if (c != null) _choiceMap[c.Uid] = i;
            }
            _choiceTitle.Text = string.IsNullOrEmpty(prompt.Title) ? ReactionTitle() : prompt.Title;
            _choiceTitle.Foreground = Theme.Red;
            _choiceHint.Text = prompt.ShowBoostMath
                ? $"{prompt.AttackWord} {prompt.BaseAmount} + 부스트 {prompt.BoostIcons} = {prompt.Amount}"
                : "";
            _choiceHint.FontSize = prompt.ShowBoostMath ? 20 : 12;
            _choiceHint.FontWeight = FontWeights.Normal;
            _choiceHint.Foreground = Theme.Dim;
            _choiceHint.MaxWidth = 620;
            _btnTakeHit.Visibility = Visibility.Collapsed;
            SetButtonText(_btnChoiceCancel, string.IsNullOrEmpty(prompt.CancelLabel) ? "난입 안 함" : prompt.CancelLabel);
            Theme.Enable(_btnChoiceCancel, prompt.Cancelable);
            _btnChoiceCancel.Visibility = prompt.Cancelable ? Visibility.Visible : Visibility.Collapsed;
            _choiceBar.BorderBrush = Theme.Target;
            _choiceBar.Visibility = Visibility.Visible;
            _choiceDefense.Visibility = Visibility.Collapsed;
            ClearChoiceExtras();

            foreach (KeyValuePair<string, CardView> kv in _views)
            {
                bool usable = _choiceMap.ContainsKey(kv.Key);
                kv.Value.SetHighlight(usable ? HighlightKind.Interrupt : HighlightKind.None);
                kv.Value.SetInterruptBadge(usable && kv.Value.Card != null && kv.Value.Card.Zone == Zone.Hand);
            }
            Audio.Play(SoundKind.Reveal);
            Pump();

            int result = _choiceResult;
            _choice = null;
            _choiceMap = null;
            _choiceBar.Visibility = Visibility.Collapsed;
            _choiceHint.MaxWidth = double.PositiveInfinity;
            foreach (CardView v in _views.Values)
            {
                v.SetHighlight(HighlightKind.None);
                v.SetInterruptBadge(false);
            }
            return result;
        }

        private int _choiceResult = -1;

        /// <summary>v1.8.5 — 반응 창 제목: 지금 단계 이름 + '반응!' (조우 단계 반응! / 빌런 단계 반응! …).</summary>
        private string ReactionTitle()
        {
            string stage = _game != null && !string.IsNullOrEmpty(_game.StageLabel) ? _game.StageLabel : "플레이어 단계";
            return stage + " 반응!";
        }

        private void ApplyChoiceHighlights()
        {
            if (_choice == null) return;
            // v2.0 P4 — 방어 창은 매트를 바꿔도 그 매트에서 막을 수 있는 대상이 계속 빛나게 한다(8.1 D-8).
            if (_choice.Mode == ChoiceMode.Defense) { HighlightDefenders(_choice); return; }
            if (_choiceMap == null) return;
            foreach (KeyValuePair<string, CardView> kv in _views)
            {
                if (_choiceMap.ContainsKey(kv.Key)) kv.Value.SetHighlight(HighlightKind.Target);
                else kv.Value.SetHighlight(HighlightKind.None);
            }
        }

        /// <summary>
        /// 방어 창의 대상 표시 — 지금 보고 있는 매트의 영웅·동료 중 막을 수 있는 것을 띄운다.
        /// 다른 플레이어의 매트로 넘어갔을 때는 그 플레이어의 교차 방어 선택지(crosshero/crossally)로 판정한다.
        /// </summary>
        private void HighlightDefenders(ChoicePrompt p)
        {
            if (p == null) return;
            int hero = p.IndexOfTag("hero");
            int ally = p.IndexOfTag("ally");
            int backflip = p.IndexOfTag("backflip");
            bool backEnabled = backflip >= 0 && p.Options[backflip].Enabled;
            // 이 공격을 받는 플레이어 — 화면이 잠시 다른 플레이어를 보고 있어도 흐트러지지 않게 프롬프트 기준.
            int defenderIndex = p.PlayerIndex >= 0 ? p.PlayerIndex : _game.ActiveIndex;

            foreach (KeyValuePair<string, CardView> kv in _views)
            {
                Card c = kv.Value.Card;
                if (c == null) continue;
                bool defender = false;
                int owner = OwnerIndex(c);
                bool mine = owner < 0 || owner == defenderIndex;

                if (c.Def != null && c.Def.Kind == CardType.Ally && c.Zone == Zone.Play && !c.Exhausted)
                {
                    int tag = mine ? ally : p.IndexOfTag("crossally:" + owner);
                    defender = tag >= 0 && p.Options[tag].Enabled;
                }
                else if (IsIdentityCardOf(c, defenderIndex))
                {
                    int tag = mine ? hero : p.IndexOfTag("crosshero:" + owner);
                    defender = tag >= 0 && p.Options[tag].Enabled;
                }
                else if (backEnabled && mine && c.Zone == Zone.Hand && c.Def.Code == "01003")
                {
                    defender = true;
                }

                kv.Value.SetHighlight(defender ? HighlightKind.Target : HighlightKind.None);
                kv.Value.SetInterruptBadge(backEnabled && mine && c.Zone == Zone.Hand && c.Def.Code == "01003");
                kv.Value.SetDefendHint(defender);
                if (defender) kv.Value.PlayFloat(true);
            }
        }

        /// <summary>이 카드가 그 플레이어의 아이덴티티 카드인가.</summary>
        private bool IsIdentityCardOf(Card c, int playerIndex)
        {
            if (c == null || _game == null) return false;
            if (playerIndex < 0 || playerIndex >= _game.PlayerCount) return false;
            PlayerState p = _game.Players[playerIndex];
            return p.Identity != null && p.Identity.Uid == c.Uid;
        }

        private void HandleChoiceClick(CardView view)
        {
            if (_choice == null) return;
            if (_choiceMap != null)
            {
                int idx;
                if (_choiceMap.TryGetValue(view.Card.Uid, out idx))
                {
                    Audio.Play(SoundKind.CardSnap);   // 선택 대상 카드 클릭(2026-12-29)
                    _choiceResult = idx;
                    Release();
                }
            }
            else
            {
                ResolveDefenseClick(view);
            }
        }

        private void ChoiceCancel()
        {
            if (_choice == null) return;
            _choiceResult = -1;
            Release();
        }

        private void ChoiceTakeHit()
        {
            if (_choice == null) return;
            int idx = _choice.IndexOfTag("none");
            if (idx < 0) idx = 0;
            _choiceResult = idx;
            Release();
        }

        // ──────────────────────────────────────────── 방어 선택

        /// <summary>방어 창 전용 줄(공격 키워드·★ 부스트)을 비우고 숨긴다 — 다른 선택 창에 남지 않게.</summary>
        private void ClearChoiceExtras()
        {
            if (_choiceKeywords != null)
            {
                _choiceKeywords.Inlines.Clear();
                _choiceKeywords.Visibility = Visibility.Collapsed;
            }
            if (_choiceBoostPanel != null)
            {
                _choiceBoostPanel.Children.Clear();
                _choiceBoostPanel.Visibility = Visibility.Collapsed;
            }
        }

        private int ShowDefenseChoice(ChoicePrompt prompt)
        {
            _choice = prompt;
            _choiceMap = null;
            _choiceResult = -1;

            _choiceTitle.Text = string.IsNullOrEmpty(prompt.AttackTitle) ? "빌런 공격!" : prompt.AttackTitle;
            _choiceTitle.Foreground = Theme.Red;
            _choiceHint.Text = prompt.ShowBoostMath
                ? $"{prompt.AttackWord} {prompt.BaseAmount} + 부스트 {prompt.BoostIcons} = {prompt.Amount}!"
                : "피해 " + prompt.Amount + "!";
            double hintSize = prompt.ShowBoostMath ? 26 : 34;
            _choiceHint.FontSize = hintSize;
            _choiceHint.FontWeight = FontWeights.Bold;
            _choiceHint.Foreground = Theme.Text;
            _choiceHint.MaxWidth = double.PositiveInfinity;

            // v3.16.37 — 관통 등 방어 전에 알아야 할 경고(Message)를 피해량 아래에 함께 보여 준다.
            // v3.16.38 — Message는 "관통 · 원거리 · 압살" 같은 짧은 키워드 나열이다.
            // 키워드 줄은 지금까지의 크기보다 2포인트 작게(피해량 줄 26/34 → 24/32,
            // 키워드가 많아 전체를 20으로 줄이던 경우 → 18), 키워드마다 카드 본문과 같은
            // 강조색(RichText.KeywordBrush)을 입힌다. 피해량 줄은 원래 크기를 유지한다.
            ClearChoiceExtras();
            if (!string.IsNullOrEmpty(prompt.Message))
            {
                double keywordSize = (prompt.Message.Length > 24 ? 20 : hintSize) - 2;
                string[] keywords = prompt.Message.Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < keywords.Length; i++)
                {
                    if (i > 0)
                        _choiceKeywords.Inlines.Add(new Run(" · ")
                        {
                            FontSize = keywordSize,
                            FontWeight = FontWeights.Bold,
                            Foreground = Theme.Dim
                        });
                    string kw = keywords[i].Trim();
                    _choiceKeywords.Inlines.Add(new Run(kw)
                    {
                        FontSize = keywordSize,
                        FontWeight = FontWeights.Bold,
                        Foreground = RichText.KeywordBrush(kw)
                    });
                }
                _choiceKeywords.Visibility = keywords.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            // 부스트 카드에 ★ 능력이 있으면 그 내용도 공격 창에 함께 적는다.
            // 글자 크기는 카드 상세(CardHover) 본문(15.5)과 같게 맞춘다.
            if (prompt.BoostStars != null && prompt.BoostStars.Count > 0)
            {
                foreach (BoostStarNote note in prompt.BoostStars)
                {
                    var head = Theme.Txt("★ 부스트 — " + note.CardName, 15.5, Theme.Gold, true);
                    head.HorizontalAlignment = HorizontalAlignment.Center;
                    head.TextAlignment = TextAlignment.Center;
                    head.Margin = new Thickness(0, _choiceBoostPanel.Children.Count > 0 ? 8 : 0, 0, 0);
                    _choiceBoostPanel.Children.Add(head);
                    var body = new TextBlock
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextAlignment = TextAlignment.Center,
                        MaxWidth = 620,
                        Margin = new Thickness(0, 2, 0, 0)
                    };
                    RichText.Fill(body, note.Text, 15.5, Theme.Text, Theme.Gold,
                        _game != null ? _game.Form : (Form?)null);
                    body.TextAlignment = TextAlignment.Center;
                    _choiceBoostPanel.Children.Add(body);
                }
                _choiceBoostPanel.Visibility = Visibility.Visible;
            }

            int none = prompt.IndexOfTag("none");
            int hero = prompt.IndexOfTag("hero");
            int ally = prompt.IndexOfTag("ally");
            int backflip = prompt.IndexOfTag("backflip");
            bool heroEnabled = hero >= 0 && prompt.Options[hero].Enabled;

            // 이미 소진된 히어로는 방어할 수 없다 — '방어: X' 도 띄우지 않는다(v1.8.3).
            if (prompt.Defense > 0 && heroEnabled)
            {
                _choiceDefense.Text = "방어: " + prompt.Defense;
                _choiceDefense.Visibility = Visibility.Visible;
            }
            else _choiceDefense.Visibility = Visibility.Collapsed;

            _btnTakeHit.Visibility = none >= 0 ? Visibility.Visible : Visibility.Collapsed;
            Theme.Enable(_btnTakeHit, none >= 0 && prompt.Options[none].Enabled);
            _btnChoiceCancel.Visibility = Visibility.Collapsed;
            _choiceBar.BorderBrush = Theme.Red;
            _choiceBar.Visibility = Visibility.Visible;

            // 방어할 수 있는 대상들이 위로 부웅 떠오른다.
            HighlightDefenders(prompt);
            // v2.0 P4 — 반대편 매트에 막을 수 있는 것이 있으면 화살표를 바로 밝힌다(8.1 D-8).
            RefreshMatBar();

            Audio.Play(SoundKind.Reveal);
            Pump();

            int result = _choiceResult;
            _choice = null;
            _choiceBar.Visibility = Visibility.Collapsed;
            foreach (CardView v in _views.Values)
            {
                v.SetDefendHint(false);
                v.SetHighlight(HighlightKind.None);
                v.SetInterruptBadge(false);
                v.PlayFloat(false);
            }
            RefreshMatBar();   // v2.0 P4 — 화살표 점등을 걷는다
            return result;
        }

        private void ResolveDefenseClick(CardView view)
        {
            ChoicePrompt p = _choice;
            if (p == null) return;
            Card c = view.Card;

            // v2.0 P4 — 다른 플레이어의 매트에서 누른 영웅·동료는 교차 방어 선택지로 넘긴다(8.1 D-8).
            string crossTag = DefenseTagFor(c);
            if (crossTag != null)
            {
                int ci = p.IndexOfTag(crossTag);
                if (ci >= 0 && p.Options[ci].Enabled)
                {
                    Audio.Play(SoundKind.CardSnap);   // 방어 카드 클릭(2026-12-29)
                    if (c.Def != null && c.Def.Kind == CardType.Ally) p.PickedCard = c;
                    _choiceResult = ci;
                    int owner = OwnerIndex(c);
                    if (owner >= 0) _viewIndex = owner;   // 이 공격의 대상이 그 플레이어로 바뀤다
                    Release();
                }
                return;
            }

            // 히어로를 클릭하면 확인 창 없이 그대로 방어한다.
            if (c.Uid == _game.Identity.Uid)
            {
                int i = p.IndexOfTag("hero");
                if (i >= 0 && p.Options[i].Enabled)
                {
                    Audio.Play(SoundKind.CardSnap);
                    _choiceResult = i;
                    Release();
                    return;
                }
                // v1.8.9 — 소진된 영웅(방어 불가)을 클릭하면 '그냥 맞기'로 진행한다.
                int none = p.IndexOfTag("none");
                if (none >= 0 && p.Options[none].Enabled)
                {
                    Audio.Play(SoundKind.CardSnap);
                    _choiceResult = none;
                    Release();
                }
                return;
            }
            if (c.Zone == Zone.Hand && c.Def.Code == "01003")
            {
                int i = p.IndexOfTag("backflip");
                if (i >= 0 && p.Options[i].Enabled) { Audio.Play(SoundKind.CardSnap); _choiceResult = i; Release(); }
                return;
            }
            if (c.Def.Kind == CardType.Ally && _game.Play.Contains(c))
            {
                int i = p.IndexOfTag("ally");
                if (i >= 0 && p.Options[i].Enabled && !c.Exhausted)
                {
                    Audio.Play(SoundKind.CardSnap);
                    p.PickedCard = c;
                    _choiceResult = i;
                    Release();
                }
            }
        }

        // ──────────────────────────────────────────── 조우 카드 공개

        private int ShowEncounterReveal(ChoicePrompt prompt)
        {
            if (OverlaysBlocked) return 0;
            Card card = prompt.PickedCard;
            if (card == null) return 0;

            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.6) };

            var image = new Image { Stretch = Stretch.Uniform, Width = 280 };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var bmp = CardView.LoadImage(card.Def.Code);
            image.Source = bmp;
            image.Visibility = bmp == null ? Visibility.Collapsed : Visibility.Visible;

            var info = new StackPanel { Width = 400, Margin = new Thickness(bmp != null ? 18 : 0, 0, 0, 0) };
            var title = Theme.Txt(card.Def.Ko, 26, Theme.Gold, true);
            info.Children.Add(title);
            string sub = card.Def.TypeName;
            if (card.Def.Atk > 0) sub += " · 공격 " + card.Def.Atk;
            if (card.Def.Sch > 0) sub += " · 암약 " + card.Def.Sch;
            if (card.Def.Hp > 0) sub += " · HP " + card.Def.Hp;
            if (card.Def.BaseThreat > 0) sub += " · 위협 " + card.Def.BaseThreat;
            var subT = Theme.Txt(sub, 13, Theme.Dim);
            subT.Margin = new Thickness(0, 4, 0, 0);
            info.Children.Add(subT);

            // v3.17.20 — 인쇄 아이콘(수렁·위기·가속·증폭)이 있으면 공개 창에도 이름과 키워드 설명을 붙인다.
            var revealIcons = CardIcons.Names(card.Def);
            if (card.Def.Code == "40109")
            {
                if (_game.W72PurePowerCrisis() && !revealIcons.Contains("위기")) revealIcons.Add("위기");
                if (_game.W72PurePowerAmplify() > 0 && !revealIcons.Contains("증폭")) revealIcons.Add("증폭");
            }
            if (revealIcons.Count > 0)
            {
                var iconLine = new TextBlock { Margin = new Thickness(0, 6, 0, 0) };
                iconLine.Inlines.Add(new Run("아이콘  ") { Foreground = Theme.Dim, FontSize = 13, FontWeight = FontWeights.Bold });
                iconLine.Inlines.Add(new Run(string.Join(" · ", revealIcons)) { Foreground = Theme.Purple, FontSize = 14, FontWeight = FontWeights.Bold });
                info.Children.Add(iconLine);
            }

            var effect = new TextBlock { Margin = new Thickness(0, 14, 0, 0), MaxWidth = 400 };
            // 일상/히어로로 나뉜 효과는 이 카드를 받는 플레이어의 지금 폼 쪽만 선명하게,
            // 다른 쪽은 영웅 카드 비활성 폼처럼 흐리게 보여 준다(RichText.Fill 의 폼 구간 처리).
            // 받는 플레이어는 prompt.PlayerIndex 가 가리킨다(듀오에서 Active 와 다를 수 있어 명시한다).
            Form revealForm = _game.Form;
            if (prompt.PlayerIndex >= 0 && prompt.PlayerIndex < _game.Players.Count)
                revealForm = _game.Players[prompt.PlayerIndex].Form;
            RichText.Fill(effect, card.Def.Text, 16, Theme.Text, Theme.Gold, revealForm);
            info.Children.Add(effect);

            var fl = RichText.FlavorBlock(card.Def.Flavor, 12.5);
            if (fl != null) info.Children.Add(fl);

            var revealKeys = RichText.KeywordsOf(card.Def.Text);
            foreach (string rk in revealIcons) if (!revealKeys.Contains(rk)) revealKeys.Add(rk);
            var kb = RichText.KeywordBlock(revealKeys, 13);
            if (kb != null)
            {
                var box = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg2, 0.95),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 14, 0, 0),
                    Child = kb
                };
                info.Children.Add(box);
            }

            var body = new StackPanel { Orientation = Orientation.Horizontal };
            body.Children.Add(image);
            body.Children.Add(info);

            var panel = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.98),
                BorderBrush = Theme.Encounter,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(22),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = body,
                Effect = Theme.Glow(Theme.Encounter, 34, 0.45)
            };

            // 카드 위에 빨간 공개 멘트 — 조우 카드가 공개됐다는 걸 바로 알 수 있게(v1.8.3)
            // 조우 단계에서는 `조우카드 공개! (1/3)` 처럼 순번/전체 장수를,
            // 수렁·쇄도 추가분은 `조우카드 공개! (3/3) - 수렁` 처럼 사유를 함께 보여 준다.
            var encounterTag = new TextBlock
            {
                Text = prompt.EncounterTotal > 0 && prompt.EncounterIndex > 0
                    ? $"조우카드 공개! ({prompt.EncounterIndex}/{prompt.EncounterTotal})" +
                      (string.IsNullOrEmpty(prompt.EncounterReason) ? "" : $" - {prompt.EncounterReason}")
                    : "조우카드 공개!",
                FontFamily = Theme.Font,
                FontSize = 32,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Red,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.9 }
            };
            var encounterCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            encounterCol.Children.Add(encounterTag);
            encounterCol.Children.Add(panel);

            var holder = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            holder.Children.Add(encounterCol);
            var holderScale = new ScaleTransform(1, 1);
            var holderMove = new TranslateTransform(0, 0);
            var holderRot = new RotateTransform(0);
            var tg = new TransformGroup();
            tg.Children.Add(holderScale);
            tg.Children.Add(holderRot);
            tg.Children.Add(holderMove);
            holder.RenderTransform = tg;
            holder.RenderTransformOrigin = new Point(0.5, 0.5);

            var root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(holder);
            AddPeekToggle(root, holder);
            _overlay.Children.Add(root);

            // 빌런 쪽에서 날아와 뒤집히며 등장
            Point from = new Point(0, -220);
            if (_views.TryGetValue(_game.Villain.Uid, out CardView vv))
            {
                try
                {
                    Point p = vv.TranslatePoint(new Point(vv.ActualWidth / 2, vv.ActualHeight / 2), _overlay);
                    var c = new Point(_overlay.ActualWidth / 2, _overlay.ActualHeight / 2);
                    from = new Point(p.X - c.X, p.Y - c.Y);
                }
                catch { }
            }
            holderMove.X = from.X;
            holderMove.Y = from.Y;
            holderScale.ScaleX = 0.05;
            holderScale.ScaleY = 0.85;
            holderRot.Angle = -12;

            var moveX = new DoubleAnimation(from.X, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            var moveY = new DoubleAnimation(from.Y, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            var flip = new DoubleAnimation(0.05, 1.0, TimeSpan.FromMilliseconds(260));
            var rot = new DoubleAnimation(-12, 0, TimeSpan.FromMilliseconds(300));
            holderMove.BeginAnimation(TranslateTransform.XProperty, moveX);
            holderMove.BeginAnimation(TranslateTransform.YProperty, moveY);
            holderScale.BeginAnimation(ScaleTransform.ScaleXProperty, flip);
            holderScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.85, 1.0, TimeSpan.FromMilliseconds(300)));
            holderRot.BeginAnimation(RotateTransform.AngleProperty, rot);

            Audio.Play(SoundKind.Reveal);
            Pause(360);

            bool closed = false;
            root.IsHitTestVisible = true;
            root.Cursor = Cursors.Hand;
            root.MouseLeftButtonUp += (s, e) =>
            {
                closed = true;
                Release();
            };

            if (!closed) Pump();

            _overlay.Children.Remove(root);
            return 0;
        }

        // ◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀◀ 결제

        /// <summary>조직 지원(50014) 결제면 창을 화면 가운데로 옮기고 본체·소진 후보를
        /// 카드 모습으로 나열한다(2026-12-26 사용자 요청). 후보는 본체를 먼저 골라야
        /// 선택 가능해지는 기존 규칙(PaymentToggle·W91OrgOptionSelectable) 그대로다.</summary>
        private void BuildPayOrgCards(PaymentRequest request)
        {
            _payOrgViews.Clear();
            if (_payOrgCards != null) _payOrgCards.Children.Clear();
            var orgOpts = request != null && request.Options != null
                ? request.Options.Where(o => o != null && o.Source == "w91org" && o.Card != null && o.Value > 0).ToList()
                : new List<ResourceOption>();
            bool orgPay = orgOpts.Count > 0;
            _payBar.VerticalAlignment = orgPay ? VerticalAlignment.Center : VerticalAlignment.Top;
            _payBar.Margin = orgPay ? new Thickness(0) : new Thickness(0, 70, 0, 0);
            if (_payOrgCards == null) return;
            _payOrgCards.Visibility = orgPay ? Visibility.Visible : Visibility.Collapsed;
            if (!orgPay) return;
            var cards = new List<Card>();
            ResourceOption body = request.Options.FirstOrDefault(o => o != null && o.Source == "hand" &&
                o.Card != null && o.Card.Def != null && o.Card.Def.Code == "50014" && o.Value > 0);
            if (body != null) cards.Add(body.Card);
            foreach (ResourceOption o in orgOpts)
                if (!cards.Contains(o.Card)) cards.Add(o.Card);
            foreach (Card c in cards)
            {
                var view = new CardView(c, 96, false, true, CardCrop.Hand);
                view.Clicked += v => PaymentToggle(v.Card);
                _payOrgViews.Add(view);
                // 본체·후보 모두 카드 아래에 생성 자원(인쇄 자원)을 같은 방식으로 표시한다.
                var cell = new StackPanel { Margin = new Thickness(4, 0, 4, 0) };
                cell.Children.Add(view);
                var tag = new TextBlock { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
                var resOpts = request.Options.Where(o => o != null && o.Card != null &&
                    o.Card.Uid == c.Uid && o.Value > 0 &&
                    (o.Source == "w91org" || o.Source == "hand")).ToList();
                string markup = string.Join(" ", resOpts.SelectMany(o =>
                    Enumerable.Repeat("[" + o.Type + "]", Math.Max(1, o.Value))));
                if (markup.Length > 0) RichText.Fill(tag, markup, 13, Theme.Dim);
                cell.Children.Add(tag);
                _payOrgCards.Children.Add(cell);
            }
        }

        private int EffectiveNeed()
        {
            if (_pay == null) return 0;
            if (_pay.Open) return Math.Max(1, _pay.Req.MinAmount);
            if (_pay.Physical) return _pay.Need;
            return Math.Max(0, _pay.Req.Cost);   // v2.0.1 — 화면에서 깎는 할인 없음(엔진이 비용에 이미 반영)
        }

        /// <summary>혼합 자원 요구(에너지·정신·육체 각 1)를 채웠는가 — 만능은 한 칸에만 배분한다(v1.8.5).</summary>
        private bool MixSatisfied()
        {
            if (_pay == null || string.IsNullOrEmpty(_pay.Mix)) return true;
            return PaymentRules.Satisfied(_pay.Mix, SelectedOptions());
        }

        private List<ResourceOption> SelectedOptions()
        {
            var list = new List<ResourceOption>();
            if (_pay == null) return list;
            foreach (string id in _pay.Selected)
            {
                ResourceOption o = _pay.Req.Options.FirstOrDefault(x => x.Id == id);
                if (o != null) list.Add(o);
            }
            return list;
        }

        private int MixScore()
        {
            if (_pay == null) return 0;
            return PaymentRules.Score(_pay.Mix, SelectedOptions());
        }

        private void ApplyPaymentHighlights()
        {
            if (_pay == null) return;
            foreach (CardView v in _views.Values) v.SetHighlight(HighlightKind.None);
            var byCard = new Dictionary<string, bool>();
            var doubleCard = new Dictionary<string, bool>();
            foreach (ResourceOption o in _pay.Req.Options)
            {
                if (o.Card == null) continue;
                string uid = o.Card.Uid;
                if (_pay.Selected.Contains(o.Id)) byCard[uid] = true;
                if (o.Value >= 2) doubleCard[uid] = true;
            }
            var selectedOpts = SelectedOptions();
            foreach (ResourceOption o in _pay.Req.Options)
            {
                if (o.Card == null || o.Value <= 0) continue;
                // 항목18 — 조직 지원 소진 후보는 본체(50014)를 먼저 골라야
                // 선택 가능하게 표시한다(3장 다 골랐으면 새 후보도 표시 안 함).
                if (o.Source == "w91org" &&
                    !MarvelChampionsPC.Engine.Game.W91OrgOptionSelectable(selectedOpts, o))
                    continue;
                CardView v;
                if (!_views.TryGetValue(o.Card.Uid, out v)) continue;
                if (byCard.ContainsKey(o.Card.Uid)) v.SetHighlight(HighlightKind.Selected);
                else if (doubleCard.ContainsKey(o.Card.Uid)) v.SetHighlight(HighlightKind.Double);
                else v.SetHighlight(HighlightKind.Payable);
            }

            // 조직 지원 후보 카드 줄 — 선택/선택 가능 표시를 보드 하이라이트와 맞춘다.
            foreach (CardView ov in _payOrgViews)
            {
                if (ov.Card == null) continue;
                var cardOpts = _pay.Req.Options.Where(o => o.Card != null && o.Card.Uid == ov.Card.Uid && o.Value > 0).ToList();
                bool sel = cardOpts.Any(o => _pay.Selected.Contains(o.Id));
                bool selectable = cardOpts.Any(o =>
                    MarvelChampionsPC.Engine.Game.W91OrgOptionSelectable(selectedOpts, o));
                ov.SetHighlight(sel ? HighlightKind.Selected
                    : selectable ? HighlightKind.Payable : HighlightKind.None);
                ov.Opacity = sel || selectable ? 1.0 : 0.38;
            }

            // v2.0.1 — 헬리캐리어는 결제 창에서 클릭해 쓰지 않는다. 카드의 [행동]으로만 발동한다.
            //  (엔진에 미리 걸어 둔 비용 감소(HelicarrierBonus)는 요청값으로 그대로 반영된다.)
        }

        /// <summary>
        /// v2.0.1 — 테이블에서 클릭해 결제 비용을 깎는 경로는 없앴다(헬리캐리어 01092 도 [행동]으로만).
        /// 결제 창의 할인은 항상 0이다.
        /// </summary>
        private bool DiscountAvailable()
        {
            return false;
        }

        private void PaymentToggle(Card card)
        {
            if (_pay == null) return;
            var opts = _pay.Req.Options.Where(o => o.Card != null && o.Card.Uid == card.Uid && o.Value > 0).ToList();
            if (opts.Count == 0) return;   // v2.0.1 — 결제 중 카드 클릭으로 비용을 깎는 경로 없음
            bool selected = opts.Any(o => _pay.Selected.Contains(o.Id));
            if (selected)
            {
                foreach (ResourceOption o in opts) _pay.Selected.Remove(o.Id);
                // 항목18 — 조직 지원 본체를 풀면 소진 후보 선택도 함께 푼다.
                // 후보만 남아 합계는 차 보이는데 확정은 안 되는 상태를 막는다.
                if (opts.Any(o => o.Source == "hand" && o.Card != null && o.Card.Def != null &&
                                  o.Card.Def.Code == "50014"))
                    foreach (ResourceOption o in _pay.Req.Options)
                        if (o.Source == "w91org") _pay.Selected.Remove(o.Id);
            }
            else
            {
                // 항목18 — 소진 후보는 본체를 먼저 골랐고 3장 미만일 때만 고를 수 있다.
                // 같은 카드에 다른 자원 옵션이 있으면 그쪽만 골라진다.
                var selectedOpts = SelectedOptions();
                var addable = opts.Where(o =>
                    MarvelChampionsPC.Engine.Game.W91OrgOptionSelectable(selectedOpts, o)).ToList();
                if (addable.Count == 0) return;
                foreach (ResourceOption o in addable) _pay.Selected.Add(o.Id);
            }
            Audio.Play(SoundKind.CardSnap);   // 결제 카드 클릭/토글(2026-12-29)
            ApplyPaymentHighlights();
            UpdatePayText();
        }

        private int PaymentTotal()
        {
            int t = 0;
            foreach (ResourceOption o in _pay.Req.Options) if (_pay.Selected.Contains(o.Id)) t += o.Value;
            return t;
        }

        private int PaymentPhysical()
        {
            int t = 0;
            foreach (ResourceOption o in _pay.Req.Options)
                if (_pay.Selected.Contains(o.Id) && (o.Type == "physical" || o.Type == "wild")) t += o.Value;
            return t;
        }

        private void UpdatePayText()
        {
            if (_pay == null) return;
            if (!string.IsNullOrEmpty(_pay.Mix))
            {
                int score = MixScore();
                bool mixOk = MixSatisfied() &&
                    MarvelChampionsPC.Engine.Game.W91OrgSelectionValid(SelectedOptions());
                _payRemain.Text = "자원 " + score + "/" + _pay.Mix.Length;
                _payRemain.Foreground = mixOk ? Theme.Green : Theme.Gold;
                Theme.Enable(_btnPay, mixOk);
                return;
            }
            int have = _pay.Physical ? PaymentPhysical() : PaymentTotal();
            int need = EffectiveNeed();
            // 구간48 A1 — 조직 지원 소진은 본체 동반·최대 3장 제한을 지켜야 확정된다.
            bool orgOk = MarvelChampionsPC.Engine.Game.W91OrgSelectionValid(SelectedOptions());
            _payRemain.Text = _pay.Open ? ("에너지 " + have + "개") : ("비용 " + Math.Min(have, need) + "/" + need);
            _payRemain.Foreground = have >= need && orgOk ? Theme.Green : Theme.Gold;
            Theme.Enable(_btnPay, have >= need && orgOk);
        }

        private void PaymentConfirm()
        {
            if (_pay == null) return;
            if (!string.IsNullOrEmpty(_pay.Mix))
            {
                if (!MixSatisfied()) return;
                if (!MarvelChampionsPC.Engine.Game.W91OrgSelectionValid(SelectedOptions())) return;
                var mixRes = new PaymentResult();
                mixRes.Used.AddRange(SelectedOptions());
                _pay.Result = mixRes;
                Audio.Play(SoundKind.Click);
                Release();
                return;
            }
            int have = _pay.Physical ? PaymentPhysical() : PaymentTotal();
            if (have < EffectiveNeed()) return;
            if (!MarvelChampionsPC.Engine.Game.W91OrgSelectionValid(SelectedOptions())) return;
            var res = new PaymentResult();
            res.Used.AddRange(SelectedOptions());
            _pay.Result = res;
            Audio.Play(SoundKind.Click);
            Release();
        }

        private void PaymentCancel(bool force = false)
        {
            if (_pay == null) return;
            // 취소 불가 결제는 버튼·Esc·우클릭으로 취소되지 않는다.
            // 재시작(ArmRestart)만 force로 풀어 준다.
            if (!force && _pay.Req != null && !_pay.Req.Cancelable) return;
            _pay.Result = new PaymentResult { Cancelled = true };
            Audio.Play(SoundKind.Click);
            Release();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            // 시작 고지(스플래시) 중에는 어떤 키도 받지 않는다 — 스킵 불가(Space·Enter·Esc·Tab 등 전부).
            if (_splashActive) { e.Handled = true; return; }
            // v3.17.20 — 멀티 화면(로비·방·게스트 보드)이 떠 있으면 멀티 키 처리(Esc/Tab)만 한다.
            if ((_multiLayer != null || _guestBoardLayer != null) && OnMultiKey(e)) return;
            // v2.0.1 — Tab = 매트 전환 오른쪽 화살표(2인). Shift+Tab 은 왼쪽.
            //  메뉴·덱 빌딩·결과창이 떠 있을 때는 건드리지 않는다(다른 창의 Tab 포커스 이동 보존).
            if (e.Key == Key.Tab && IsDuo && _menuLayer == null && _gameOverLayer == null)
            {
                bool back = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                ShiftView(back ? -1 : +1);
                e.Handled = true;
                return;
            }
            if (e.Key != Key.Escape) return;

            // 메뉴·덱 빌딩·보상창에서는 Esc 로 팝업 닫기 / 한 단계 뒤로.
            if (_menuLayer != null)
            {
                if (IsMultiSetupScreen()) { HandleMultiSetupEscape(); e.Handled = true; return; }
                e.Handled = EscapeMenu();
                return;
            }
            // v1.8.5 — 인게임에서는 Esc 로 메뉴(처음부터 / 설정 / 메인 메뉴)를 연다.
            if (_game != null && !_game.GameEnded && _esc.Count == 0 && _choice == null && _pay == null && _discardLayer == null)
            {
                ShowGameMenu();
                e.Handled = true;
                return;
            }
            // 결제·선택 중에는 Esc 로 그 단계만 취소한다.
            if (_esc.Count > 0) { if (EscapePopup()) { e.Handled = true; return; } }
            if (_discardLayer != null) { CloseDiscardPile(); e.Handled = true; return; }
            if (_pay != null) { PaymentCancel(); e.Handled = true; return; }
            if (_choice != null && _choice.Mode != ChoiceMode.EncounterReveal && _choice.Cancelable)
            {
                ChoiceCancel();
                e.Handled = true;
                return;
            }
        }

        /// <summary>인게임 우클릭 — 공격/저지/타겟팅/결제 등 선택을 한 단계씩 취소한다.</summary>
        private void OnRightClick(object sender, MouseButtonEventArgs e)
        {
            if (_splashActive) { e.Handled = true; return; }               // 시작 고지 중에는 우클릭도 막는다
            if (_multiLayer != null || _guestBoardLayer != null) return;   // v3.17.20 — 멀티 화면에서는 우클릭을 쓰지 않는다
            if (_menuLayer != null) return;          // 메뉴에서는 우클릭을 쓰지 않는다
            if (_esc.Count > 0) { if (EscapePopup()) { e.Handled = true; return; } }
            if (_discardLayer != null) { CloseDiscardPile(); e.Handled = true; return; }
            if (_pay != null) { PaymentCancel(); e.Handled = true; return; }
            if (_choice != null && _choice.Mode != ChoiceMode.EncounterReveal && _choice.Cancelable)
            {
                ChoiceCancel();
                e.Handled = true;
                return;
            }
            if (_armedAlly != null)
            {
                DisarmAlly();
                _statusText.Text = "행동을 취소했습니다.";
                e.Handled = true;
            }
        }

        // ──────────────────────────────────────────── 애니메이션

        private void ApplyPendingAnims()
        {
            if (_pending.Count == 0) return;
            foreach (PendingAnim pa in _pending)
            {
                ApplyAnim(pa.Kind, pa.Uid, pa.Text, pa.At);
            }
            _pending.Clear();
        }

        private void ApplyAnim(AnimKind kind, string uid, string text, DateTime at = default(DateTime))
        {
            switch (kind)
            {
                // 타격감 — 즉시 재생한 피해/강인함 연출의 흔들림·번쩍임을 Refresh 로 새로 그려진
                // 뷰에 이어 얹는다. Refresh 가 늦었으면(옛 뷰에서 이미 다 재생됨) 다시 하지 않는다.
                case AnimKind.Damage:
                case AnimKind.ToughBreak:
                    {
                        if (at != default(DateTime) && (DateTime.UtcNow - at).TotalMilliseconds > 340) break;
                        CardView v;
                        if (uid != null && _views.TryGetValue(uid, out v))
                        {
                            int dmg = 0;
                            int.TryParse((text ?? "").TrimStart('!'), out dmg);
                            if (kind == AnimKind.Damage)
                            {
                                double dx, dy;
                                ImpactDirOf(uid, out dx, out dy);
                                v.PlayKnockback(dx, dy, dmg + ((text ?? "").StartsWith("!") ? 4 : 0));
                                v.PlayFlash();
                                if (_game != null && _game.Identity != null && uid == _game.Identity.Uid) v.PlayBlink(2);
                            }
                            else
                            {
                                v.PlayShake(3);
                                v.PlayFlash(Theme.Shield);
                            }
                        }
                        break;
                    }
                case AnimKind.Shake:
                    {
                        CardView v;
                        if (uid != null && _views.TryGetValue(uid, out v))
                        {
                            bool heavy = text != null && text.StartsWith("!");
                            int dmg = 0;
                            int.TryParse((text ?? "").TrimStart('!'), out dmg);
                            v.PlayShake(dmg + (heavy ? 4 : 0));
                            v.PlayFlash();
                            // DealDamage 를 거치지 않는 피해(타워 등)도 숫자가 뜨게 한다.
                            if (dmg > 0) ShowFloatNumber(v, dmg, false, heavy || dmg >= 5);
                            {
                                double sdx, sdy;
                                ImpactDirOf(uid, out sdx, out sdy);
                                ShakeScreen(ScreenShakeFor(dmg, heavy), sdx, sdy);
                            }
                        }
                        break;
                    }
                case AnimKind.Flash:
                    {
                        CardView v;
                        if (uid != null && _views.TryGetValue(uid, out v))
                        {
                            // 위협·카운터 증감(+N / -N, 2026-12-26 2차) — 엔진 RemoveThreat/PlaceThreat 가
                            // 숫자를 실어 보내면 푸른 별모양 배지로 그린다(별 크기는 피해 별과 같은 곡선).
                            string ft = (text ?? "").Trim();
                            if (ft.Length >= 2 && (ft[0] == '+' || ft[0] == '-'))
                            {
                                int tv;
                                if (int.TryParse(ft.Substring(1), out tv) && tv > 0)
                                {
                                    Rect fr = BoundsOf(v);
                                    if (!fr.IsEmpty) ShowDamageBurst(fr, tv, true, ft.Substring(0, 1));
                                }
                            }
                            v.PlayFlash();
                            // v1.8.5 — 히어로가 맞으면 카드가 깜불임한다(v1.9.9 — 끝나면 반드시 제자리 투명도로).
                            if (_game != null && _game.Identity != null && uid == _game.Identity.Uid) v.PlayBlink(3);
                        }
                        break;
                    }
                case AnimKind.Attach:
                    {
                        CardView host;
                        if (uid != null && _views.TryGetValue(uid, out host)) ShowAttachLand(host, text);
                        break;
                    }
                case AnimKind.Transform:
                    ShowBanner("변신!", Theme.Purple, true);
                    break;
            }
        }

        private Rect BoundsOf(CardView v)
        {
            try
            {
                if (v == null || !v.IsVisible) return Rect.Empty;
                // v1.9.8 — 아직 배치되지 않은(ActualWidth 0) 뷰는 TranslatePoint 가 '부모 원점'을 돌려준다 —
                //  그 값은 보드 패널의 왼쪽 위(＝영웅 카드 바로 옆)라, 공격 고스트가 엉뚱하게 그 자리에 떴다.
                //  한 번 레이아웃을 확정한 뒤 다시 재고, 그래도 크기가 없으면 아예 그리지 않는다.
                if (v.ActualWidth <= 1 || v.ActualHeight <= 1)
                {
                    try { if (_overlay != null) _overlay.UpdateLayout(); } catch { }
                    if (v.ActualWidth <= 1 || v.ActualHeight <= 1) return Rect.Empty;
                }
                Point p = v.TranslatePoint(new Point(0, 0), _overlay);
                if (double.IsNaN(p.X) || double.IsNaN(p.Y)) return Rect.Empty;
                return new Rect(p, new Size(v.ActualWidth, v.ActualHeight));
            }
            catch { return Rect.Empty; }
        }

        /// <summary>
        /// v1.9.8 — 공격 연출이 시작되면 필드 왼쪽 위에 남아 있던 조우/부스트 카드를 즉시 감춘다.
        /// RefreshFocusCard 는 Refresh 때만 상태를 바꾸므로, 선택 창이 닫힌 뒤 다음 Refresh 까지
        /// 그 카드가 남아 공격 연출 내내 영웅 카드 옆에 떠 있는 것처럼 보였다.
        /// </summary>
        private void HideFocusCardNow()
        {
            if (_focusLayer == null) return;
            _focusLayer.Visibility = Visibility.Collapsed;
            _focusCode = null;
            _focusView = null;
        }

        /// <summary>공격 예고 — 공격자가 무엇보다 위 레이어에서 부웅 떠오른다.</summary>
        private void PlayCharge(string attackerUid)
        {
            CardView v;
            if (attackerUid == null || !_views.TryGetValue(attackerUid, out v)) return;
            HideFocusCardNow();   // v1.9.8 — 공격이 시작되면 왼쪽 위 카드는 걷어 낸다
            Rect r = BoundsOf(v);
            if (r.IsEmpty) return;
            try
            {
                BitmapSource bmp = CardView.LoadImage(v.Card.Def.Code);
                var ghost = new Image { Source = bmp, Width = r.Width, Height = r.Height, Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                ghost.Effect = new DropShadowEffect { Color = Colors.Red, BlurRadius = 40, ShadowDepth = 0, Opacity = 0.95 };
                var tr = new TranslateTransform(0, 0);
                var sc = new ScaleTransform(1, 1);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(tr);
                ghost.RenderTransform = group;
                ghost.RenderTransformOrigin = new Point(0.5, 0.5);
                Canvas.SetLeft(ghost, r.X);
                Canvas.SetTop(ghost, r.Y);
                Panel.SetZIndex(ghost, 500);
                _ghostLayer.Children.Add(ghost);

                var up = new DoubleAnimation(0, -46, TimeSpan.FromMilliseconds(240)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                var pop = new DoubleAnimation(1.0, 1.18, TimeSpan.FromMilliseconds(240)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                var fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(260)) { BeginTime = TimeSpan.FromMilliseconds(380) };
                fade.Completed += (s, e) => _ghostLayer.Children.Remove(ghost);
                tr.BeginAnimation(TranslateTransform.YProperty, up);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                ghost.BeginAnimation(OpacityProperty, fade);

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                timer.Tick += (s, e) => { timer.Stop(); _ghostLayer.Children.Remove(ghost); };
                timer.Start();
            }
            catch { }
        }

        // ──────────────────────────────────────────── 보드 카드 확대(칸 밖으로 튀어나오게)

        private sealed class ZoomFx
        {
            public FrameworkElement Visual;
            public CardView Source;
        }

        /// <summary>보드 카드의 호버 — 깨지는 복제 확대 대신, 창 경계 안으로 자동 보정되는 고해상도 상세 팝업을 띄운다.</summary>
        private void AttachHover(CardView cv)
        {
            if (cv == null) return;
            cv.OverlayZoom = true;   // CardView 자체 팝업은 끄고 아래 상세 팝업을 쓴다
            cv.Hovered += v =>
            {
                ShowCardDetail(v.Card, v);
                TiltArmedToward(v);
            };
            cv.Unhovered += v =>
            {
                HideCardDetail();
                UntiltArmed();
            };
        }

        /// <summary>카드 상세 팝업 — 고화질 카드 이미지 + 설명, 화면 경계(상/하/좌/우)를 넘지 않게 자동 보정.</summary>
        private void ShowCardDetail(Card card, FrameworkElement anchor)
        {
            if (card == null || anchor == null || _hover == null) return;
            BringHoverToFront();
            CardHover.Host = _hover;
            CardHover.CurrentForm = _bv != null ? _bv.Form : (Form?)null;
            // v3.7 (4-7) — 비전 밀도 형태는 마우스를 올리면 두 면을 함께 보여 준다.
            CardHover.PairCard = null;
            if (_bv != null && card.Def != null && Game.IsDensityForm(card.Def.Code))
            {
                string other = card.Def.Code == "26002" ? "26002b" : "26002";
                CardHover.PairCard = _bv.Play.FirstOrDefault(x => x.Def != null && x.Def.Code == other) ?? new Card(CardDatabase.Get(other));
            }
            // v3.9 — 섀도우캣 질량 형태도 두 면을 함께 보여 준다.
            if (_bv != null && card.Def != null && Game.IsMassForm(card.Def.Code))
            {
                string other = card.Def.Code == "32031a" ? "32031b" : "32031a";
                CardHover.PairCard = _bv.Play.FirstOrDefault(x => x.Def != null && x.Def.Code == other) ?? new Card(CardDatabase.Get(other));
            }
            // v3.12 — 피닉스 포스(억제/해방)도 두 면을 함께 보여 준다.
            if (_bv != null && card.Def != null && Game.IsPhoenixForceCard(card.Def.Code))
            {
                string other = card.Def.Code == "34002a" ? "34002b" : "34002a";
                CardHover.PairCard = _bv.Play.FirstOrDefault(x => x.Def != null && x.Def.Code == other) ?? new Card(CardDatabase.Get(other));
            }
            _hover.Show(card, anchor);
        }

        private void HideCardDetail()
        {
            if (_hover != null) _hover.Hide();
        }

        /// <summary>카드의 현재 자리 위에 같은 카드를 크게 띄운다(클릭은 원본으로 통과 — IsHitTestVisible=false).</summary>
        private void ShowZoom(CardView view)
        {
            HideZoom();
            if (view == null || view.Card == null || _ghostLayer == null) return;
            Rect r = BoundsOf(view);
            if (r.IsEmpty || r.Width < 10 || r.Height < 10) return;

            double availW = _overlay != null && _overlay.ActualWidth > 0 ? _overlay.ActualWidth : Width;
            double availH = _overlay != null && _overlay.ActualHeight > 0 ? _overlay.ActualHeight : Height;
            double factor = Math.Max(1.55, Math.Min(2.0, 280.0 / r.Width));
            if (r.Width * factor > availW * 0.55) factor = Math.Max(1.2, availW * 0.55 / r.Width);
            if (r.Height * factor > availH * 0.8) factor = Math.Max(1.2, availH * 0.8 / r.Height);

            var ghost = MakeTravelGhost(view, r.Width, r.Height);
            if (ghost == null) return;
            ghost.Effect = Theme.Glow(Theme.Gold, 30, 0.55);
            var sc = new ScaleTransform(1.0, 1.0);
            ghost.RenderTransformOrigin = new Point(0.5, 0.5);
            ghost.RenderTransform = sc;

            // 확대된 카드가 창 밖으로 나가지 않게 위치를 보정한다(중심 기준 확대).
            double cx = r.X + r.Width / 2;
            double cy = r.Y + r.Height / 2;
            double halfW = r.Width * factor / 2;
            double halfH = r.Height * factor / 2;
            double left = Math.Max(2, Math.Min(availW - r.Width - 2, cx - r.Width / 2));
            double top = Math.Max(2, Math.Min(availH - r.Height - 2, cy - r.Height / 2));
            if (left + r.Width / 2 - halfW < 2) left = 2 - (r.Width / 2 - halfW);
            if (left + r.Width / 2 + halfW > availW - 2) left = availW - 2 - (r.Width / 2 + halfW);
            if (top + r.Height / 2 - halfH < 2) top = 2 - (r.Height / 2 - halfH);
            if (top + r.Height / 2 + halfH > availH - 2) top = availH - 2 - (r.Height / 2 + halfH);

            Canvas.SetLeft(ghost, left);
            Canvas.SetTop(ghost, top);
            Panel.SetZIndex(ghost, 760);
            _ghostLayer.Children.Add(ghost);
            _zoom = new ZoomFx { Visual = ghost, Source = view };

            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, factor, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, factor, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });
        }

        /// <summary>
        /// v1.8.5 — 손패 카드 호버: 손패 영역(스크롤 뷰어)은 내용을 잘라내므로,
        /// 카드 원본을 최상위 레이어에 크게 다시 그려 창 밖으로 넘칠 수 있게 한다(비트맵 확대가 아니라 선명하게).
        /// </summary>
        private void ShowHandZoom(CardView view)
        {
            HideZoom();
            if (view == null || view.Card == null || _ghostLayer == null) return;
            Rect r = BoundsOf(view);
            if (r.IsEmpty) return;

            double w = 300;
            double h = w * CardView.CropRatio(view.Card.Def.Code, CardCrop.Hand);
            var big = new CardView(view.Card, w, false, true, CardCrop.Hand)
            {
                IsHitTestVisible = false,
                Opacity = 0.99
            };
            big.Effect = Theme.Glow(Theme.Gold, 26, 0.5);
            Panel.SetZIndex(big, 780);

            double availW = _overlay != null && _overlay.ActualWidth > 0 ? _overlay.ActualWidth : Width;
            double availH = _overlay != null && _overlay.ActualHeight > 0 ? _overlay.ActualHeight : Height;
            // 손패 카드 위쪽으로 띄운다 — 하단 손패 영역에 가리지 않게.
            double left = r.X + r.Width / 2 - w / 2;
            double top = r.Y - h - 14;
            if (top < 8) top = 8;
            if (left < 8) left = 8;
            if (left + w > availW - 8) left = Math.Max(8, availW - w - 8);
            if (top + h > availH - 8) top = Math.Max(8, availH - h - 8);

            Canvas.SetLeft(big, left);
            Canvas.SetTop(big, top);
            _ghostLayer.Children.Add(big);
            _zoom = new ZoomFx { Visual = big, Source = view };
        }

        private void HideZoom()
        {
            if (_zoom == null) return;
            try
            {
                if (_zoom.Visual != null && _ghostLayer != null && _ghostLayer.Children.Contains(_zoom.Visual))
                    _ghostLayer.Children.Remove(_zoom.Visual);
            }
            catch { }
            _zoom = null;
        }

        /// <summary>
        /// 공격/저지 연출.
        /// 아군(히어로·동료)이 때리면 카드를 날리지 않고 제자리에서 살짝 확대했다 돌아오며,
        /// 대상 위에 큰 피해/위협 감소 숫자가 떠올랐다 사라진다. 빌런·하수인의 공격만 대상에게 날아간다.
        /// </summary>
        private void PlayStrike(AnimKind kind, string targetUid, string text, string attackerUid)
        {
            CardView target;
            if (targetUid == null || !_views.TryGetValue(targetUid, out target)) return;

            string srcUid = kind == AnimKind.HeroStrike ? _game.Identity.Uid : (attackerUid ?? _attackerUid ?? (_game.Villain != null ? _game.Villain.Uid : null));
            CardView attacker = null;
            if (srcUid != null) _views.TryGetValue(srcUid, out attacker);

            int dmg = 0;
            int.TryParse((text ?? "").TrimStart('!'), out dmg);
            bool heavy = (text ?? "").StartsWith("!") || dmg >= 5;
            bool schemeTarget = target.Card != null &&
                (target.Card.Def.Kind == CardType.MainScheme || target.Card.Def.Kind == CardType.SideScheme || target.Card.Def.Kind == CardType.PlayerSideScheme);

            bool playerAttacker = kind == AnimKind.HeroStrike ||
                (attacker != null && attacker.Card != null &&
                 (attacker.Card.Def.Kind == CardType.Ally || attacker.Card.Uid == _game.Identity.Uid));

            if (playerAttacker)
            {
                // 적을 때리는 공격 — 피해량 5단계(DamageTier 1:1~2 · 2:3~4 · 3:5~7 · 4:8~11 · 5:12+)로 연출한다.
                if (!schemeTarget && dmg > 0)
                {
                    PlayTieredAttack(attacker, target, dmg);
                    return;
                }

                // 저지 — 기존처럼 간결하게: 제자리 확대 → 복귀. 위협 숫자(푸른 별 -N)는
                // 실제로 제거된 뒤 엔진 RemoveThreat 가 보내는 Flash("-N")를 받아 그린다(2026-12-26 2차 —
                // 예전엔 여기서 저지력 값을 미리 띄워 막힌 저지에도 숫자가 떴고, 이제 실제 제거량만 뜬다).
                double tdx = 0, tdy = 1;
                if (attacker != null)
                {
                    Rect ar = BoundsOf(attacker), tr = BoundsOf(target);
                    if (!ar.IsEmpty && !tr.IsEmpty)
                    {
                        tdx = (tr.X + tr.Width / 2) - (ar.X + ar.Width / 2);
                        tdy = (tr.Y + tr.Height / 2) - (ar.Y + ar.Height / 2);
                    }
                }
                if (target.Card != null) RecordImpactDir(target.Card.Uid, tdx, tdy);
                if (attacker != null) attacker.PlayScalePop(heavy ? 1.22 : 1.15);
                target.PlayShake(heavy ? 12 : Math.Max(3, dmg));
                target.PlayFlash(schemeTarget ? Theme.Blue : null);
                Rect thr = BoundsOf(target);
                if (!thr.IsEmpty && thr.Width > 4) SpawnImpactBurst(thr, dmg, tdx, tdy);
                ShakeScreen(ScreenShakeFor(dmg, heavy), tdx, tdy);
                Audio.Play(heavy ? SoundKind.HitHeavy : SoundKind.HitLight);
                return;
            }

            Rect a = attacker != null ? BoundsOf(attacker) : Rect.Empty;
            Rect t = BoundsOf(target);
            HideFocusCardNow();   // v1.9.8 — 공격 연출 중에는 왼쪽 위 조우/부스트 카드를 남기지 않는다
            if (attacker == null || a.IsEmpty || t.IsEmpty)
            {
                // 공격자 카드를 못 찾아도 숫자·넉백은 곧이어 오는 Damage 연출이 낸다(이중 재생 방지).
                RecordImpactDir(targetUid, 0, 1);
                return;
            }

            double dx = (t.X + t.Width / 2) - (a.X + a.Width / 2);
            double dy = (t.Y + t.Height / 2) - (a.Y + a.Height / 2);

            // 카드의 머리(위쪽)가 대상을 향하도록 하는 회전각 — WPF는 시계 방향이 +각도.
            double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI + 90.0;

            try
            {
                ClearTravelFx();   // 앞서 떠 있던 이동 비주얼을 먼저 걷어 낸다(원본 복원 포함)

                var ghost = MakeTravelGhost(attacker, a.Width, a.Height);
                if (ghost != null)
                {
                    // 원본은 부모를 바꾸지 않고 그 자리에서 옅게만 한다 — Refresh가 언제 돌아도 카드가 늘지 않는다.
                    // v1.8.5 — 완전 투명(0)이면 카드가 잠깐 사라진 것처럼 보인다.
                    attacker.Opacity = 0.28;

                    var fx = new TravelFx { Ghost = ghost, Source = attacker };
                    _travelFx.Add(fx);

                    Canvas.SetLeft(ghost, a.X);
                    Canvas.SetTop(ghost, a.Y);
                    Panel.SetZIndex(ghost, 900);
                    _ghostLayer.Children.Add(ghost);

                    // 하스스톤식 동기화 — 대상까지 돌진해 붙어 있다가, 실제 피해가 들어가는
                    // 순간(Damage/ToughBreak 연출)에 숫자·넉백·화면 흔들림과 함께 복귀한다.
                    // 예전에는 충돌 콜백과 DealDamage 가 각각 숫자·흔들림을 내 이중으로 재생됐다.
                    RecordImpactDir(targetUid, dx, dy);
                    Action returnGhost = PlayTravelFxHold(fx, angle, dx, dy, heavy, dmg);
                    var ps = new PendingStrike
                    {
                        TargetUid = targetUid,
                        Dmg = dmg,
                        Heavy = heavy,
                        TargetRect = t,
                        ReturnGhost = returnGhost
                    };
                    _pendingStrike = ps;
                    // 피해가 전부 방지돼 Damage 연출이 오지 않으면 고스트만 조용히 복귀시킨다.
                    int strikeGen = _uiGen;
                    var timeout = new DispatcherTimer { Interval = Ms(2000) };
                    timeout.Tick += (s2, e2) =>
                    {
                        timeout.Stop();
                        if (strikeGen != _uiGen) return;
                        if (_pendingStrike == ps && !ps.Fired)
                        {
                            ps.Fired = true;
                            _pendingStrike = null;
                            try { returnGhost(); } catch { }
                        }
                    };
                    timeout.Start();
                }
            }
            catch { }
        }

        // ──────────────────────────────────────────── 공격 연출 3단계(1~4 / 5~9 / 10+)

        private static readonly Random _fxRng = new Random();

        private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms));

        private void RemoveFx(FrameworkElement el)
        {
            try
            {
                if (el != null && _ghostLayer != null && _ghostLayer.Children.Contains(el))
                    _ghostLayer.Children.Remove(el);
            }
            catch { }
        }

        /// <summary>
        /// 아군이 적을 때리는 연출 — 하스스톤식 5단계 돌진(피해량 DamageTier: 1~2 / 3~4 / 5~7 / 8~11 / 12+).
        /// ① 예비동작(뒤로 당김·들어올림·확대·기울기) → ② 곡선 가속 돌진 →
        /// ③ 타격 순간 충격 폭발(AttackImpact) → 히트스톱(피해량 비례 30~75ms) → ④ 반동·탄성 복귀.
        /// </summary>
        private void PlayTieredAttack(CardView attacker, CardView target, int dmg)
        {
            int tier = DamageTier(dmg);   // 1:1~2 2:3~4 3:5~7 4:8~11 5:12+
            HideFocusCardNow();   // v1.9.8 — 공격 연출 중 왼쪽 위 카드 제거
            if (attacker == null) { SimpleImpact(target, dmg, tier); return; }

            Rect a = BoundsOf(attacker);
            Rect t = BoundsOf(target);
            if (a.IsEmpty || t.IsEmpty || a.Width < 8 || t.Width < 8) { SimpleImpact(target, dmg, tier); return; }

            double cdx = (t.X + t.Width / 2) - (a.X + a.Width / 2);
            double cdy = (t.Y + t.Height / 2) - (a.Y + a.Height / 2);
            double dist = Math.Max(1, Math.Sqrt(cdx * cdx + cdy * cdy));
            double nx = cdx / dist, ny = cdy / dist;
            // 카드의 머리(위쪽)가 대상을 향하도록 하는 회전각 — WPF는 시계 방향이 +각도.
            double angle = Math.Atan2(cdy, cdx) * 180.0 / Math.PI + 90.0;
            // 충돌 직후 오는 Damage 연출이 이 방향으로 대상을 밀어낸다.
            if (target.Card != null) RecordImpactDir(target.Card.Uid, cdx, cdy);

            double liftMs = 190;     // ① 예비동작 (돌진 속도 A: 125 → 190)
            double lungeMs = 155;    // ② 곡선 돌진 (92 → 155)
            double backMs = 360;     // ④ 반동·스프링 복귀 (280 → 360)
            double holdMs = Math.Min(78, 26 + dmg * 4.1);   // ③ 히트스톱 — 가벼운 타격 ~30ms, 12+ ~75ms
            double tImpact = liftMs + lungeMs;
            double tHold = tImpact + holdMs;
            double tEnd = tHold + backMs;

            // 단계별 확대율 — 1~2 피해는 가볍게, 큰 피해일수록 크게 부풀렸다 내리찍는다.
            double liftScale = tier == 1 ? 1.10 : tier == 2 ? 1.16 : tier == 3 ? 1.22 : tier == 4 ? 1.26 : 1.30;
            double hitScale = tier == 1 ? 1.06 : tier == 2 ? 1.11 : tier == 3 ? 1.17 : tier == 4 ? 1.22 : 1.26;
            double lk = 0.8 + tier * 0.07;   // 1~2단계는 뒤로 덜 당긴다
            double pull = 22, liftY = 16;    // 돌진 속도 A(살짝 묵직): 당김 30→22, 들어올림 20→16
            double lx1 = -nx * (pull * 0.85) * lk, ly1 = -ny * (pull * 0.85) * lk - liftY * 0.85;
            double lx2 = -nx * pull * lk, ly2 = -ny * pull * lk - liftY;
            double tiltDeg = Math.Max(-14, Math.Min(14, nx * 17));   // ±28°(nx*34) → ±14°(nx*17)
            double curveSign = cdx < -10 ? 1.0 : (cdx > 10 ? -1.0 : 0.6);   // 왼쪽 적을 칠 때 살짝 휘어 돈다
            double hitK = Math.Max(0.55, Math.Min(0.94, (dist - 46) / dist));
            double hitX = cdx * hitK, hitY = cdy * hitK;
            double arcX = hitX * 0.42 + (-ny) * 16 * curveSign;   // 휘어짐 34/20 → 16/10
            double arcY = hitY * 0.42 + nx * 10 * curveSign;

            FrameworkElement aura = null;
            try
            {
                ClearTravelFx();   // 앞서 떠 있던 이동 비주얼을 먼저 걷어 낸다(원본 복원 포함)

                var ghost = MakeTravelGhost(attacker, a.Width, a.Height);
                if (ghost == null) { SimpleImpact(target, dmg, tier); return; }

                // 원본은 부모를 바꾸지 않고 그 자리에서 숨기기만 한다 — Refresh가 언제 돌아도 카드가 늘지 않는다.
                attacker.Opacity = 0;
                var fx = new TravelFx { Ghost = ghost, Source = attacker };
                _travelFx.Add(fx);

                Canvas.SetLeft(ghost, a.X);
                Canvas.SetTop(ghost, a.Y);
                Panel.SetZIndex(ghost, tier >= 4 ? 960 : 900);
                _ghostLayer.Children.Add(ghost);

                var tr = new TranslateTransform(0, 0);
                var rot = new RotateTransform(0);
                var sc = new ScaleTransform(1, 1);
                ghost.RenderTransformOrigin = new Point(0.5, 0.5);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                group.Children.Add(tr);
                ghost.RenderTransform = group;

                // ⑤ 아주 강한 타격(8+)은 기 모으기 발광 테두리
                if (tier >= 4)
                {
                    aura = ShowChargeAura(a, liftMs);
                    var glow = new DropShadowEffect
                    {
                        Color = Color.FromRgb(0xFF, 0xD2, 0x4A),
                        BlurRadius = 10,
                        ShadowDepth = 0,
                        Opacity = 0.95
                    };
                    ghost.Effect = glow;
                    glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty,
                        new DoubleAnimation(10, 48, Ms(liftMs)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
                }

                // ① 예비동작 — 뒤로 살짝 당기며 들어올림(0.65 지점에서 한 번 눌렀다가 끝까지 당김)
                double tArc = tImpact - lungeMs * 0.5;
                double bx = hitX * 0.65 - nx * 24, by = hitY * 0.65 - ny * 24;
                double tBack1 = tHold + backMs * 0.3, tBack2 = tHold + backMs * 0.72;

                var mx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                mx.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(lx1, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(lx2, Ms(liftMs), new SineEase { EasingMode = EasingMode.EaseOut }));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(arcX, Ms(tArc), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(hitX, Ms(tImpact), new CubicEase { EasingMode = EasingMode.EaseIn }));
                mx.KeyFrames.Add(new LinearDoubleKeyFrame(hitX, Ms(tHold)));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(bx, Ms(tBack1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(-nx * 6, Ms(tBack2), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                mx.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(tEnd), new QuadraticEase { EasingMode = EasingMode.EaseOut }));

                var my = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                my.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(ly1, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(ly2, Ms(liftMs), new SineEase { EasingMode = EasingMode.EaseOut }));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(arcY, Ms(tArc), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(hitY, Ms(tImpact), new CubicEase { EasingMode = EasingMode.EaseIn }));
                my.KeyFrames.Add(new LinearDoubleKeyFrame(hitY, Ms(tHold)));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(by, Ms(tBack1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(-ny * 6, Ms(tBack2), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                my.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(tEnd), new QuadraticEase { EasingMode = EasingMode.EaseOut }));

                // ② 머리가 적을 향해 돌아간다 — 예비동작에서는 뒤로 젖혔다가 돌진하며 기울여 찍는다
                var ra = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                ra.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.35 - tiltDeg * 0.5, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.45 - tiltDeg * 0.65, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.9 + tiltDeg * 0.3, Ms(tArc), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                ra.KeyFrames.Add(new LinearDoubleKeyFrame(angle, Ms(tHold)));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.7 - tiltDeg * 0.3, Ms(tBack1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.25 + tiltDeg * 0.12, Ms(tBack2), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                ra.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(tEnd), new QuadraticEase { EasingMode = EasingMode.EaseOut }));

                // 확대 — 찍는 순간 살짝 납작해지고(hitScale, hitScale*0.91), 스프링처럼 돌아온다
                var sx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.97, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.98, Ms(tArc), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sx.KeyFrames.Add(new LinearDoubleKeyFrame(hitScale, Ms(tHold)));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.93, Ms(tBack1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.76, Ms(tBack2), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, Ms(tEnd), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                var sy = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.97, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.98, Ms(tArc), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.91, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sy.KeyFrames.Add(new LinearDoubleKeyFrame(hitScale * 0.91, Ms(tHold)));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.93, Ms(tBack1), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.76, Ms(tBack2), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                sy.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, Ms(tEnd), new QuadraticEase { EasingMode = EasingMode.EaseOut }));

                tr.BeginAnimation(TranslateTransform.XProperty, mx);
                tr.BeginAnimation(TranslateTransform.YProperty, my);
                rot.BeginAnimation(RotateTransform.AngleProperty, ra);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);

                int fxGen = _uiGen;
                var impact = new DispatcherTimer { Interval = Ms(Math.Max(60, tImpact)) };
                impact.Tick += (s, e) =>
                {
                    impact.Stop();
                    if (fxGen != _uiGen) return;   // 옛 판 충돌 연출을 새 판에 얹지 않는다
                    if (aura != null) { RemoveFx(aura); aura = null; }
                    AttackImpact(target, t, dmg, tier);
                };
                impact.Start();

                _fxUntil = DateTime.UtcNow.AddMilliseconds(tEnd + 260);
                var finish = new DispatcherTimer { Interval = Ms(Math.Max(160, tEnd + 40)) };
                finish.Tick += (s, e) =>
                {
                    finish.Stop();
                    if (fxGen != _uiGen) return;
                    if (aura != null) { RemoveFx(aura); aura = null; }
                    FinishTravelFx(fx);
                };
                finish.Start();
                // v1.9.9 — 투명해진 히어로·동료 카드가 숨은 채 남지 않게 한 번 더 되돌린다.
                StartSourceOpacityGuard(fx, tEnd + 900);

                // 타격 순간까지 기다린다 — 엔진의 피해 처리(숫자·흔들림·사운드)가
                // 카드가 실제로 적에게 닿는 순간에 일어나게 한다. 복귀(슈웅~)는 그 뒤에 이어진다.
                Pause((int)Math.Min(900, tImpact));
            }
            catch
            {
                if (aura != null) RemoveFx(aura);
                attacker.Opacity = 1.0;
            }
        }

        /// <summary>공격자 없이 수치만 알려 온 경우 — 타격 연출만 한다.</summary>
        private void SimpleImpact(CardView target, int dmg, int tier)
        {
            if (target == null) return;
            AttackImpact(target, BoundsOf(target), dmg, tier);
        }

        /// <summary>타격 순간 — 충격 폭발(붉은 블룸·하늘색 충격파 링·뾰족한 스파크) + 타격음.</summary>
        private void AttackImpact(CardView target, Rect t, int dmg, int tier)
        {
            if (target == null) return;
            // 흔들림·피해 숫자·타격음은 곧이어 엔진의 DealDamage 가 낸다(중복 방지).
            // 여기서는 공격 단계에서만 보이는 충격 효과만 더한다.
            // 타격 순간에 타격음을 확실히 낸다(엔진 피해 사운드와 0.3초 내 중복은 Audio 가 걸러 준다).
            Audio.Play(tier >= 2 ? SoundKind.HitHeavy : SoundKind.HitLight);
            if (!t.IsEmpty && t.Width > 4)
            {
                double dx, dy;
                ImpactDirOf(target.Card != null ? target.Card.Uid : null, out dx, out dy);
                SpawnImpactBurst(t, dmg, dx, dy);
                if (tier >= 4) FlashScreen();   // 8+ 아주 강한 타격만 화면 번쩍
            }
        }

        // ── 하스스톤식 타격감 — 빨간 별 배지 · 충격파 링 · 뾰족한 스파크 ──────────────

        /// <summary>하스스톤 프로토타입 별모양(120×120) — 바깥 별 / 안쪽 별.</summary>
        private static readonly Geometry HsStarOuter = Geometry.Parse(
            "M60,4 L72,33 L102,16 L86,45 L117,56 L88,69 L108,97 L75,85 L68,116 L54,87 L26,108 L38,76 L6,70 L33,52 L14,24 L47,36 Z");
        private static readonly Geometry HsStarInner = Geometry.Parse(
            "M60,14 L69,37 L92,24 L80,47 L104,56 L82,66 L96,87 L72,78 L66,102 L55,79 L34,94 L43,70 L19,66 L40,51 L25,31 L50,41 Z");
        /// <summary>뾰족한 스파크(4각 별)와 파편 조각 — 둥근 먼지 원 대신.</summary>
        private static readonly Geometry HsSparkGeo = Geometry.Parse("M0,-1 L0.24,-0.24 L1,0 L0.24,0.24 L0,1 L-0.24,0.24 L-1,0 L-0.24,-0.24 Z");
        private static readonly Geometry HsShardGeo = Geometry.Parse("M-0.9,-0.35 L0.95,-0.5 L0.55,0.9 L-0.7,0.45 Z");

        /// <summary>
        /// 하스스톤식 충격 폭발 — 붉은 블룸(바깥) + 하늘색/흰 충격파(안쪽) 링 + 뾰족한 스파크·파편.
        /// 둥근 먼지 원은 내지 않는다. 피해량(DamageTier)에 따라 크기·개수가 커진다.
        /// </summary>
        private void SpawnImpactBurst(Rect r, int dmg, double dirX, double dirY)
        {
            if (_ghostLayer == null || r.IsEmpty || r.Width < 4) return;
            try
            {
                Point c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                double scale = Math.Min(1.65, 0.72 + dmg * 0.07);
                // 1) 붉은 블룸 — 색 rgba(255,58,36,0.9) · 채움 rgba(255,36,20,0.5) · 두께 16×scale
                SpawnHsRing(c, 14, 92 * scale, 280, Color.FromRgb(0xFF, 0x3A, 0x24), Color.FromRgb(0xFF, 0x24, 0x14), 0.5, 16 * scale);
                // 2) 하늘색/흰 충격파 — rgba(220,245,255,0.95) · 채움 rgba(180,232,255,0.45) · 두께 8×scale
                SpawnHsRing(c, 8, 68 * scale, 220, Color.FromRgb(220, 245, 255), Color.FromRgb(180, 232, 255), 0.45, 8 * scale);
                // 3) 뾰족한 스파크·파편
                SpawnHsSparks(c, dmg, DamageTier(dmg), scale);
            }
            catch { }
        }

        /// <summary>충격파 링 하나 — 중심에서 r0 → r1 로 퍼지며 테두리가 가늘어지고 사라진다.</summary>
        private void SpawnHsRing(Point c, double r0, double r1, double durMs, Color strokeColor, Color fillColor, double fillAlpha, double lineW)
        {
            try
            {
                if (_ghostLayer == null) return;
                double lw = Math.Max(1.5, lineW);
                var ring = new System.Windows.Shapes.Ellipse
                {
                    Width = r0 * 2,
                    Height = r0 * 2,
                    Stroke = new SolidColorBrush(strokeColor),
                    StrokeThickness = lw,
                    Fill = Theme.Alpha(fillColor, fillAlpha),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(ring, c.X - r0);
                Canvas.SetTop(ring, c.Y - r0);
                Panel.SetZIndex(ring, 935);
                _ghostLayer.Children.Add(ring);

                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var w = new DoubleAnimation(r0 * 2, r1 * 2, Ms(durMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop };
                var h = new DoubleAnimation(r0 * 2, r1 * 2, Ms(durMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop };
                var l = new DoubleAnimation(c.X - r0, c.X - r1, Ms(durMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop };
                var t = new DoubleAnimation(c.Y - r0, c.Y - r1, Ms(durMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop };
                var st = new DoubleAnimation(lw, 1.0, Ms(durMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop };
                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.72, Ms(durMs * 0.45)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(durMs)));
                fade.Completed += (s, e) => RemoveFx(ring);
                ring.BeginAnimation(FrameworkElement.WidthProperty, w);
                ring.BeginAnimation(FrameworkElement.HeightProperty, h);
                ring.BeginAnimation(Canvas.LeftProperty, l);
                ring.BeginAnimation(Canvas.TopProperty, t);
                ring.BeginAnimation(System.Windows.Shapes.Shape.StrokeThicknessProperty, st);
                ring.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        /// <summary>뾰족한 스파크(4각 별)·파편 조각이 사방으로 튀어 오른다. 둥근 먼지 원 없음.</summary>
        private void SpawnHsSparks(Point c, int dmg, int tier, double scale)
        {
            if (_ghostLayer == null) return;
            bool strong = tier >= 4;
            int count = (int)Math.Round((strong ? 30 : 16) * Math.Min(1.4, scale));
            if (tier >= 5) count = (int)Math.Round(36 * Math.Min(1.4, scale));
            for (int i = 0; i < count; i++)
            {
                try
                {
                    double ang = _fxRng.NextDouble() * Math.PI * 2;
                    double spd = (170 + _fxRng.NextDouble() * 320) * scale;
                    bool shard = strong && i % 2 == 0;
                    double size = shard ? 8 + _fxRng.NextDouble() * 8 : 5 + _fxRng.NextDouble() * 6;
                    Brush fill = shard
                        ? (i % 4 == 0 ? Theme.Hex("#f7d26a") : Theme.Hex("#4a6e82"))
                        : (i % 2 == 0 ? Theme.Hex("#fff5be") : Theme.Hex("#ff6b2b"));
                    var p = new System.Windows.Shapes.Path
                    {
                        Data = shard ? HsShardGeo : HsSparkGeo,
                        Width = size,
                        Height = size,
                        Stretch = Stretch.Fill,
                        Fill = fill,
                        Stroke = shard ? Theme.Hex("#1b0f05") : null,
                        StrokeThickness = 1.5,
                        IsHitTestVisible = false
                    };
                    var rt = new RotateTransform(_fxRng.Next(0, 360));
                    var tr = new TranslateTransform(0, 0);
                    var grp = new TransformGroup();
                    grp.Children.Add(rt);
                    grp.Children.Add(tr);
                    p.RenderTransform = grp;
                    Canvas.SetLeft(p, c.X - size / 2);
                    Canvas.SetTop(p, c.Y - size / 2);
                    Panel.SetZIndex(p, 940);
                    _ghostLayer.Children.Add(p);

                    double vx = Math.Cos(ang) * spd * 0.42;
                    double vy = Math.Sin(ang) * spd * 0.42 - 12;
                    double dur = 320 + _fxRng.NextDouble() * 300;

                    var mx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    mx.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                    mx.KeyFrames.Add(new EasingDoubleKeyFrame(vx * 0.62, Ms(dur * 0.55), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                    mx.KeyFrames.Add(new LinearDoubleKeyFrame(vx, Ms(dur)));
                    var my = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    my.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                    my.KeyFrames.Add(new EasingDoubleKeyFrame(vy * 0.62, Ms(dur * 0.55), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                    my.KeyFrames.Add(new EasingDoubleKeyFrame(vy + 46, Ms(dur), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                    var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, Ms(dur * 0.55)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(dur)));
                    fade.Completed += (s, e) => RemoveFx(p);
                    tr.BeginAnimation(TranslateTransform.XProperty, mx);
                    tr.BeginAnimation(TranslateTransform.YProperty, my);
                    rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, (_fxRng.NextDouble() - 0.5) * 560, Ms(dur)));
                    p.BeginAnimation(OpacityProperty, fade);
                }
                catch { }
            }
        }

        /// <summary>하스스톤식 별모양 배지(-N / +N) — 프로토타입과 같은 별·스프링 팝(760ms).
        /// threat=false: 빨간 별(피해 -N) · threat=true: 푸른 별(위협·카운터, sign "-" 감소 / "+" 증가).</summary>
        private void ShowDamageBurst(Rect r, int amount, bool threat = false, string sign = "-")
        {
            if (_ghostLayer == null || r.Width < 4) return;
            try
            {
                const double box = 120;
                amount = Math.Max(1, amount);
                // 별 크기 곡선(2026-12-26 2차) — -1 이 기존(0.89)의 50%(0.45), 숫자가 1 커질 때마다 0.07씩,
                // 16+ 는 1.48 상한. 1:0.45 · 2:0.52 · 4:0.66 · 6:0.80 · 8:0.94 · 12:1.22 · 16+:1.48 (모바일 burstScale 과 같은 식).
                double mult = Math.Min(1.48, 0.45 + (amount - 1) * 0.07);
                var host = new Grid
                {
                    Width = box,
                    Height = box,
                    IsHitTestVisible = false,
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                // 별 두 겹 — 피해는 바깥 #c91812 테두리 #450503(둥근 선잇기)·안쪽 #ff4938,
                // 위협·카운터는 바깥 #125dc9 테두리 #061c45·안쪽 #49a4ff
                host.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = HsStarOuter,
                    Stretch = Stretch.Fill,
                    Width = box,
                    Height = box,
                    Fill = Theme.Hex(threat ? "#125dc9" : "#c91812"),
                    Stroke = Theme.Hex(threat ? "#061c45" : "#450503"),
                    StrokeThickness = 5.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    IsHitTestVisible = false,
                    Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 8, ShadowDepth = 5, Opacity = 0.55 }
                });
                host.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = HsStarInner,
                    Stretch = Stretch.Fill,
                    Width = box,
                    Height = box,
                    Fill = Theme.Hex(threat ? "#49a4ff" : "#ff4938"),
                    IsHitTestVisible = false
                });
                // 흰 -N(+N) + 외곽선 — 글자 모양을 도형으로 만들어 외곽선(뒤)과 흰 채움(앞)을 겹친다
                // (외곽선: 피해 #1e0b02 · 위협 #08142b)
                var ft = new FormattedText((sign ?? "-") + amount, System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(Theme.Font, FontStyles.Normal, FontWeights.Black, FontStretches.Normal),
                    40, Brushes.White, 1.0);
                Geometry numGeo = ft.BuildGeometry(new Point(0, 0));
                Rect nb = numGeo.Bounds;
                if (nb.Width > 1 && nb.Height > 1)
                {
                    var numCanvas = new Canvas
                    {
                        Width = nb.Width,
                        Height = nb.Height,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        IsHitTestVisible = false
                    };
                    var outline = new System.Windows.Shapes.Path
                    {
                        Data = numGeo,
                        Fill = null,
                        Stroke = Theme.Hex(threat ? "#08142b" : "#1e0b02"),
                        StrokeThickness = 7,
                        StrokeLineJoin = PenLineJoin.Round,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(outline, -nb.X);
                    Canvas.SetTop(outline, -nb.Y);
                    numCanvas.Children.Add(outline);
                    var fillPath = new System.Windows.Shapes.Path
                    {
                        Data = numGeo,
                        Fill = Brushes.White,
                        IsHitTestVisible = false,
                        Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 2, ShadowDepth = 4, Opacity = 0.6 }
                    };
                    Canvas.SetLeft(fillPath, -nb.X);
                    Canvas.SetTop(fillPath, -nb.Y);
                    numCanvas.Children.Add(fillPath);
                    host.Children.Add(numCanvas);
                }

                var sc = new ScaleTransform(0.18, 0.18);
                var rot = new RotateTransform(-14);
                var tr = new TranslateTransform(0, 0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                group.Children.Add(tr);
                host.RenderTransform = group;

                double cx = r.X + r.Width / 2 + (_fxRng.NextDouble() - 0.5) * 18;
                double cy = r.Y + r.Height / 2 - 8;
                Canvas.SetLeft(host, cx - box / 2);
                Canvas.SetTop(host, cy - box / 2);
                Panel.SetZIndex(host, 966);
                _ghostLayer.Children.Add(host);

                // 760ms 스프링 팝: 0.18 → 1.26m → 0.96m → 1.04m → 0.75m(위로 18px) · 회전 -14° → 6° → -2° → 0° → 4°
                var pop = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                pop.KeyFrames.Add(new LinearDoubleKeyFrame(0.18, Ms(0)));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.26 * mult, Ms(152), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(0.96 * mult, Ms(274), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.04 * mult, Ms(517), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(0.75 * mult, Ms(760), new QuadraticEase { EasingMode = EasingMode.EaseIn }));

                var spin = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                spin.KeyFrames.Add(new LinearDoubleKeyFrame(-14, Ms(0)));
                spin.KeyFrames.Add(new EasingDoubleKeyFrame(6, Ms(152), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                spin.KeyFrames.Add(new EasingDoubleKeyFrame(-2, Ms(274), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                spin.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(517), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                spin.KeyFrames.Add(new EasingDoubleKeyFrame(4, Ms(760), new QuadraticEase { EasingMode = EasingMode.EaseIn }));

                var rise = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                rise.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                rise.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(517)));
                rise.KeyFrames.Add(new EasingDoubleKeyFrame(-18, Ms(760), new QuadraticEase { EasingMode = EasingMode.EaseIn }));

                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(517)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(760)));
                fade.Completed += (s, e) => RemoveFx(host);

                sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                rot.BeginAnimation(RotateTransform.AngleProperty, spin);
                tr.BeginAnimation(TranslateTransform.YProperty, rise);
                host.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        /// <summary>기 모으기 테두리 — 공격자 주위에서 금빛 고리가 맥동하며 커진다.</summary>
        private FrameworkElement ShowChargeAura(Rect a, double chargeMs)
        {
            try
            {
                double size = Math.Max(90, Math.Min(a.Width, a.Height) * 1.08);
                var ring = new System.Windows.Shapes.Ellipse
                {
                    Width = size,
                    Height = size,
                    Stroke = Theme.Gold,
                    StrokeThickness = 4,
                    IsHitTestVisible = false,
                    Effect = Theme.Glow(Theme.Gold, 34, 0.9),
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                var sc = new ScaleTransform(0.65, 0.65);
                ring.RenderTransform = sc;
                Canvas.SetLeft(ring, a.X + a.Width / 2 - size / 2);
                Canvas.SetTop(ring, a.Y + a.Height / 2 - size / 2);
                Panel.SetZIndex(ring, 880);
                _ghostLayer.Children.Add(ring);

                var grow = new DoubleAnimation(0.65, 1.3, Ms(chargeMs)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                var pulse = new DoubleAnimation(0.35, 1.0, Ms(170)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                ring.BeginAnimation(OpacityProperty, pulse);
                return ring;
            }
            catch { return null; }
        }

        /// <summary>타격 지점에서 돌덩이·스파크가 사방으로 튀어 오른다.</summary>
        private void SpawnDebris(Rect r, int count, bool strong)
        {
            if (_ghostLayer == null || count <= 0) return;
            Point c = new Point(r.X + r.Width / 2, r.Y + r.Height * 0.45);
            for (int i = 0; i < count; i++)
            {
                try
                {
                    double size = 5 + _fxRng.NextDouble() * (strong ? 13 : 9);
                    FrameworkElement p;
                    if (_fxRng.NextDouble() < 0.45)
                    {
                        var rect = new System.Windows.Shapes.Rectangle
                        {
                            Width = size,
                            Height = size * (0.6 + _fxRng.NextDouble() * 0.8),
                            Fill = DebrisBrush(strong),
                            RadiusX = 1.5,
                            RadiusY = 1.5,
                            IsHitTestVisible = false
                        };
                        p = rect;
                    }
                    else
                    {
                        p = new System.Windows.Shapes.Ellipse
                        {
                            Width = size * 0.75,
                            Height = size * 0.75,
                            Fill = DebrisBrush(strong),
                            IsHitTestVisible = false
                        };
                    }

                    var rt = new RotateTransform(_fxRng.Next(0, 360));
                    var tr = new TranslateTransform(0, 0);
                    var grp = new TransformGroup();
                    grp.Children.Add(rt);
                    grp.Children.Add(tr);
                    p.RenderTransformOrigin = new Point(0.5, 0.5);
                    p.RenderTransform = grp;

                    double x = c.X + (_fxRng.NextDouble() - 0.5) * r.Width * 0.5;
                    double y = c.Y + (_fxRng.NextDouble() - 0.5) * r.Height * 0.4;
                    Canvas.SetLeft(p, x);
                    Canvas.SetTop(p, y);
                    Panel.SetZIndex(p, 940);
                    _ghostLayer.Children.Add(p);

                    double dx = (_fxRng.NextDouble() - 0.5) * (strong ? 380 : 230);
                    double up = -(40 + _fxRng.NextDouble() * (strong ? 130 : 75));
                    double down = (strong ? 190 : 115) + _fxRng.NextDouble() * 90;
                    double dur = (strong ? 720 : 560) + _fxRng.NextDouble() * 260;

                    var mx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    mx.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                    mx.KeyFrames.Add(new EasingDoubleKeyFrame(dx, Ms(dur), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                    var my = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    my.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                    my.KeyFrames.Add(new EasingDoubleKeyFrame(up, Ms(dur * 0.35), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                    my.KeyFrames.Add(new EasingDoubleKeyFrame(down, Ms(dur), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                    var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(dur * 0.55)));
                    fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(dur)));
                    fade.Completed += (s2, e2) => RemoveFx(p);
                    var spin = new DoubleAnimation(_fxRng.Next(-420, 420), Ms(dur));

                    tr.BeginAnimation(TranslateTransform.XProperty, mx);
                    tr.BeginAnimation(TranslateTransform.YProperty, my);
                    rt.BeginAnimation(RotateTransform.AngleProperty, spin);
                    p.BeginAnimation(OpacityProperty, fade);
                }
                catch { }
            }
        }

        private static Brush DebrisBrush(bool strong)
        {
            int r = _fxRng.Next(100);
            if (strong && r < 45)
            {
                if (r < 20) return Theme.Gold;
                if (r < 32) return Theme.Hex("#FF9B3D");
                return Theme.Hex("#FFF0A8");
            }
            switch (r % 3)
            {
                case 0: return Theme.Hex("#8A8F99");
                case 1: return Theme.Hex("#6B7078");
                default: return Theme.Hex("#C3C9D6");
            }
        }

        /// <summary>초강력 타격의 충격파 링.</summary>
        private void SpawnShockwave(Rect r)
        {
            try
            {
                double size = 40;
                var ring = new System.Windows.Shapes.Ellipse
                {
                    Width = size,
                    Height = size,
                    Stroke = Theme.Gold,
                    StrokeThickness = 7,
                    IsHitTestVisible = false,
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                var sc = new ScaleTransform(0.3, 0.3);
                ring.RenderTransform = sc;
                Canvas.SetLeft(ring, r.X + r.Width / 2 - size / 2);
                Canvas.SetTop(ring, r.Y + r.Height / 2 - size / 2);
                Panel.SetZIndex(ring, 930);
                _ghostLayer.Children.Add(ring);

                double target = Math.Max(r.Width, r.Height) * 2.4 / size;
                var grow = new DoubleAnimation(0.3, target, Ms(520)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
                var fade = new DoubleAnimation(1.0, 0.0, Ms(520)) { FillBehavior = FillBehavior.Stop };
                fade.Completed += (s, e) => RemoveFx(ring);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                ring.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        /// <summary>화면 전체가 번쩍 — 초강력 타격의 충격.</summary>
        private void FlashScreen()
        {
            try
            {
                if (_ghostLayer == null) return;
                var flash = new System.Windows.Shapes.Rectangle
                {
                    Fill = Brushes.White,
                    IsHitTestVisible = false,
                    Opacity = 0,
                    Width = _ghostLayer.ActualWidth > 1 ? _ghostLayer.ActualWidth : Width,
                    Height = _ghostLayer.ActualHeight > 1 ? _ghostLayer.ActualHeight : Height
                };
                Canvas.SetLeft(flash, 0);
                Canvas.SetTop(flash, 0);
                Panel.SetZIndex(flash, 990);
                _ghostLayer.Children.Add(flash);

                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.5, Ms(50)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(260)));
                fade.Completed += (s, e) => RemoveFx(flash);
                flash.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        // ──────────────────────────────────────────── 타격감(하스스톤식) 본체

        /// <summary>피해량 단계 — 1:1~2 2:3~4 3:5~7 4:8~11 5:12+ (숫자 크기·팝·화면 흔들림 공통 기준).</summary>
        private static int DamageTier(int dmg)
        {
            if (dmg >= 12) return 5;
            if (dmg >= 8) return 4;
            if (dmg >= 5) return 3;
            if (dmg >= 3) return 2;
            return 1;
        }

        /// <summary>피해량별 화면 흔들림 세기 — 작은 피해는 거의 없고 큰 피해만 쿵 흔들린다.</summary>
        private static double ScreenShakeFor(int dmg, bool heavy)
        {
            int tier = DamageTier(dmg);
            double s = tier == 1 ? 2 : tier == 2 ? 5 : tier == 3 ? 11 : tier == 4 ? 18 : 26;
            return heavy ? s + 5 : s;
        }

        private void RecordImpactDir(string targetUid, double dx, double dy)
        {
            if (targetUid == null) return;
            _impactDir[targetUid] = Tuple.Create(dx, dy, DateTime.UtcNow);
        }

        private void ImpactDirOf(string uid, out double dx, out double dy)
        {
            dx = 0; dy = 1;
            Tuple<double, double, DateTime> t;
            if (uid != null && _impactDir.TryGetValue(uid, out t) &&
                (DateTime.UtcNow - t.Item3).TotalMilliseconds < 2000)
            {
                dx = t.Item1; dy = t.Item2;
            }
        }

        /// <summary>
        /// 적 돌진이 닿은 순간 피해 연출과 동기화한다 — 충격 폭발(링·스파크) + 고스트 복귀.
        /// 숫자·흔들림·번쩍임·화면 흔들림은 Damage/ToughBreak 쪽이 한 번만 낸다(이중 재생 방지).
        /// </summary>
        private void FirePendingStrike(string targetUid)
        {
            PendingStrike ps = _pendingStrike;
            if (ps == null || ps.Fired || ps.TargetUid != targetUid) return;
            ps.Fired = true;
            _pendingStrike = null;
            int tier = DamageTier(ps.Dmg);
            double dx, dy;
            ImpactDirOf(targetUid, out dx, out dy);
            if (!ps.TargetRect.IsEmpty && ps.TargetRect.Width > 4)
            {
                SpawnImpactBurst(ps.TargetRect, ps.Dmg, dx, dy);
                if (tier >= 4) FlashScreen();
            }
            try { if (ps.ReturnGhost != null) ps.ReturnGhost(); } catch { }
        }

        /// <summary>같은 카드에 앞서 큐잉된 번쩍임(강인함 소모 등)을 걷어 낸다 — 한 타격에 한 번만 번쩍인다.</summary>
        private void DropPendingFlash(string uid)
        {
            if (uid == null) return;
            _pending.RemoveAll(pa => pa.Uid == uid && pa.Kind == AnimKind.Flash);
        }

        /// <summary>
        /// 실제 피해가 들어간 순간 — 피해 숫자 배지 팝업 + 넉백 + 붉은 번쩍임 + 화면 흔들림.
        /// 모든 피해 경로(아군 공격·비공격 피해·결과 피해·이동 피해)가 여기로 모인다.
        /// </summary>
        private void PlayDamageFx(string uid, string text)
        {
            bool heavy = (text ?? "").StartsWith("!");
            int dmg = 0;
            int.TryParse((text ?? "").TrimStart('!'), out dmg);
            if (dmg < 0) return;
            DropPendingFlash(uid);
            FirePendingStrike(uid);   // 적 돌진 고스트를 이 순간에 복귀시킨다
            CardView v = null;
            if (uid != null) _views.TryGetValue(uid, out v);
            Rect r = v != null ? BoundsOf(v) : Rect.Empty;
            if (!r.IsEmpty) ShowDamageBadge(r, dmg, false, heavy);
            double dx, dy;
            ImpactDirOf(uid, out dx, out dy);
            if (v != null)
            {
                v.PlayKnockback(dx, dy, dmg + (heavy ? 4 : 0));
                v.PlayFlash();
                if (_game != null && _game.Identity != null && uid == _game.Identity.Uid) v.PlayBlink(2);
            }
            // 방향성 카메라 셰이크 — 공격 벡터(attacker→target) 방향으로, DamageTier 단계 비례로.
            ShakeScreen(ScreenShakeFor(dmg, heavy), dx, dy);
            // Refresh 가 곧바로 뷰를 갈아 끼우면 흔들림이 끊기므로, 새 뷰에 이어 얹을 몫을 큐에 남긴다.
            _pending.Add(new PendingAnim { Kind = AnimKind.Damage, Uid = uid, Text = text });
        }

        /// <summary>
        /// 강인함이 피해를 막은 순간 — 방패가 깨지는 연출 + "0" + "강인함" 표시.
        /// 일반 피격(붉은 숫자·넉백)과 확실히 구분된다.
        /// </summary>
        private void PlayToughBreakFx(string uid, string text)
        {
            int blocked = 0;
            int.TryParse((text ?? "").TrimStart('!'), out blocked);
            DropPendingFlash(uid);
            FirePendingStrike(uid);
            CardView v = null;
            if (uid != null) _views.TryGetValue(uid, out v);
            Rect r = v != null ? BoundsOf(v) : Rect.Empty;
            if (!r.IsEmpty) ShowShieldBreak(r, blocked);
            if (v != null)
            {
                v.PlayShake(3);
                v.PlayFlash(Theme.Shield);
            }
            Audio.Play(SoundKind.HitLight);
            _pending.Add(new PendingAnim { Kind = AnimKind.ToughBreak, Uid = uid, Text = text });
        }

        /// <summary>
        /// 격파된 순간 — 카드가 하얗게 번쩍였다 부서지며(파편+균열 고스트) 사라진다.
        /// 버리기 페이드와 구분되며, Refresh 의 사라짐 연출과 겹치지 않게 표시를 남긴다.
        /// </summary>
        private void PlayDefeatFx(string uid, string code)
        {
            if (uid == null) return;
            DateTime last;
            if (_defeatStamp.TryGetValue(uid, out last) &&
                (DateTime.UtcNow - last).TotalMilliseconds < 900) return;   // 위임 경로 중복 방지
            _defeatStamp[uid] = DateTime.UtcNow;
            _defeatedUids.Add(uid);
            DropPendingFlash(uid);
            CardView v = null;
            _views.TryGetValue(uid, out v);
            Rect r = v != null ? BoundsOf(v) : Rect.Empty;
            string cardCode = code ?? (v != null && v.Card != null && v.Card.Def != null ? v.Card.Def.Code : null);
            if (v != null) v.Opacity = 0;   // 원본은 즉시 숨기고 부서짐 고스트가 대신 사라진다
            if (!r.IsEmpty && r.Width > 4)
            {
                ShatterCard(cardCode, r);
                SpawnDebris(r, 30, true);
                SpawnShockwave(r);
                ShakeScreen(16);
                _fxUntil = DateTime.UtcNow.AddMilliseconds(820);
            }
        }

        /// <summary>격파 고스트 — 번쩍임 → 기울며 갈라지듯 축소·페이드 + 균열선.</summary>
        private void ShatterCard(string code, Rect r)
        {
            try
            {
                BitmapSource bmp = code != null ? CardView.LoadImage(code) : null;
                if (bmp == null || _ghostLayer == null) return;
                var ghost = new Image
                {
                    Source = bmp,
                    Width = r.Width,
                    Height = r.Height,
                    Stretch = Stretch.UniformToFill,
                    IsHitTestVisible = false,
                    Opacity = 1.0,
                    Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 34, ShadowDepth = 0, Opacity = 0.95 }
                };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                var sc = new ScaleTransform(1.06, 1.06);
                var rot = new RotateTransform(0);
                var tr = new TranslateTransform(0, 0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                group.Children.Add(tr);
                ghost.RenderTransform = group;
                ghost.RenderTransformOrigin = new Point(0.5, 0.5);
                Canvas.SetLeft(ghost, r.X);
                Canvas.SetTop(ghost, r.Y);
                Panel.SetZIndex(ghost, 945);
                _ghostLayer.Children.Add(ghost);

                double tilt = (_fxRng.NextDouble() < 0.5 ? -1 : 1) * (5 + _fxRng.NextDouble() * 6);
                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(150)));
                fade.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, Ms(720), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                fade.Completed += (s, e) => RemoveFx(ghost);
                var shrink = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                shrink.KeyFrames.Add(new LinearDoubleKeyFrame(1.06, Ms(0)));
                shrink.KeyFrames.Add(new EasingDoubleKeyFrame(1.12, Ms(140), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                shrink.KeyFrames.Add(new EasingDoubleKeyFrame(0.55, Ms(720), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                var spin = new DoubleAnimation(0, tilt, Ms(720)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                var sink = new DoubleAnimation(0, 34, Ms(720)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                ghost.BeginAnimation(OpacityProperty, fade);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
                rot.BeginAnimation(RotateTransform.AngleProperty, spin);
                tr.BeginAnimation(TranslateTransform.YProperty, sink);

                // 균열선 — 중심에서 사방으로 갈라지는 흰 선이 번쩍였다 사라진다.
                Point c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
                for (int i = 0; i < 7; i++)
                {
                    double ang = _fxRng.NextDouble() * Math.PI * 2;
                    double len = Math.Max(r.Width, r.Height) * (0.42 + _fxRng.NextDouble() * 0.3);
                    var line = new System.Windows.Shapes.Line
                    {
                        X1 = c.X, Y1 = c.Y,
                        X2 = c.X + Math.Cos(ang) * len,
                        Y2 = c.Y + Math.Sin(ang) * len,
                        Stroke = Brushes.White,
                        StrokeThickness = 2.4,
                        IsHitTestVisible = false,
                        Effect = Theme.Glow(Theme.Gold, 16, 0.9)
                    };
                    Panel.SetZIndex(line, 950);
                    _ghostLayer.Children.Add(line);
                    var lf = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    lf.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, Ms(0)));
                    lf.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, Ms(120)));
                    lf.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(430)));
                    lf.Completed += (s, e) => RemoveFx(line);
                    line.BeginAnimation(OpacityProperty, lf);
                }
            }
            catch { }
        }

        /// <summary>방패 깨짐 — 푸른 방패가 번쩍이며 링 파편으로 흩어지고 "0 · 강인함"이 뜬다.</summary>
        private void ShowShieldBreak(Rect r, int blocked)
        {
            if (_ghostLayer == null || r.Width < 4) return;
            try
            {
                double cx = r.X + r.Width / 2;
                double cy = r.Y + r.Height * 0.42;
                double size = Math.Max(54, Math.Min(r.Width, r.Height) * 0.62);

                // 방패 실루엣(위쪽이 넓고 아래가 뾰족한 오각형)
                var pts = new PointCollection
                {
                    new Point(0.5, 0.0), new Point(0.95, 0.14), new Point(0.9, 0.55),
                    new Point(0.5, 1.0), new Point(0.1, 0.55), new Point(0.05, 0.14)
                };
                var shield = new System.Windows.Shapes.Polygon
                {
                    Points = pts,
                    Width = size,
                    Height = size * 1.12,
                    Stretch = Stretch.Fill,
                    Fill = Theme.Alpha(Theme.Shield, 0.34),
                    Stroke = Theme.Sky,
                    StrokeThickness = 3.5,
                    IsHitTestVisible = false,
                    Effect = Theme.Glow(Theme.Shield, 30, 0.95),
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
                var sc = new ScaleTransform(0.55, 0.55);
                var rot = new RotateTransform(0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                shield.RenderTransform = group;
                Canvas.SetLeft(shield, cx - size / 2);
                Canvas.SetTop(shield, cy - size * 0.56);
                Panel.SetZIndex(shield, 955);
                _ghostLayer.Children.Add(shield);

                // 쾅 커졌다가 갈라지며(기울며) 사라진다.
                var pop = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                pop.KeyFrames.Add(new LinearDoubleKeyFrame(0.55, Ms(0)));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.22, Ms(130), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.05, Ms(240)));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.35, Ms(620), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(260)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(640)));
                fade.Completed += (s, e) => RemoveFx(shield);
                var crack = new DoubleAnimation(0, _fxRng.NextDouble() < 0.5 ? -9 : 9, Ms(640))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                rot.BeginAnimation(RotateTransform.AngleProperty, crack);
                shield.BeginAnimation(OpacityProperty, fade);

                // 링 파편 — 푸른 조각이 사방으로 튄다.
                for (int i = 0; i < 14; i++)
                {
                    double ang = i / 14.0 * Math.PI * 2 + _fxRng.NextDouble() * 0.3;
                    double dist = size * (0.55 + _fxRng.NextDouble() * 0.55);
                    double ps = 4 + _fxRng.NextDouble() * 7;
                    var shard = new System.Windows.Shapes.Rectangle
                    {
                        Width = ps,
                        Height = ps * 0.55,
                        Fill = i % 3 == 0 ? Theme.Sky : Theme.Shield,
                        IsHitTestVisible = false,
                        RenderTransformOrigin = new Point(0.5, 0.5)
                    };
                    var srt = new RotateTransform(_fxRng.Next(0, 360));
                    var str = new TranslateTransform(0, 0);
                    var sgrp = new TransformGroup();
                    sgrp.Children.Add(srt);
                    sgrp.Children.Add(str);
                    shard.RenderTransform = sgrp;
                    Canvas.SetLeft(shard, cx - ps / 2);
                    Canvas.SetTop(shard, cy - ps / 2);
                    Panel.SetZIndex(shard, 954);
                    _ghostLayer.Children.Add(shard);
                    double dur = 480 + _fxRng.NextDouble() * 220;
                    var mx = new DoubleAnimation(0, Math.Cos(ang) * dist, Ms(dur))
                    { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                    var my = new DoubleAnimation(0, Math.Sin(ang) * dist + 46, Ms(dur))
                    { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                    var sf = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                    sf.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                    sf.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(dur * 0.5)));
                    sf.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(dur)));
                    sf.Completed += (s, e) => RemoveFx(shard);
                    str.BeginAnimation(TranslateTransform.XProperty, mx);
                    str.BeginAnimation(TranslateTransform.YProperty, my);
                    srt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(_fxRng.Next(-360, 360), Ms(dur)));
                    shard.BeginAnimation(OpacityProperty, sf);
                }

                // "0" + 강인함 라벨 — 피해가 들어가지 않았음을 숫자로도 보여 준다.
                ShowBadgeText(r, "0", "강인함", Theme.Shield, 46, 0.16);
            }
            catch { }
        }

        /// <summary>대상 위에 큰 `-3` 같은 피해/위협 감소 숫자를 띄웠다가 사라지게 한다.</summary>
        private void ShowFloatNumber(CardView target, int amount, bool threat, bool heavy)
        {
            if (target == null || amount <= 0) return;
            Rect r = BoundsOf(target);
            if (r.IsEmpty || r.Width < 4) return;
            ShowDamageBadge(r, amount, threat, heavy);
        }

        /// <summary>
        /// 하스스톤식 피해·위협 숫자 배지 — 피해는 빨간 별모양, 위협 감소도 푸른 별모양(2026-12-26 2차).
        /// </summary>
        private void ShowDamageBadge(Rect r, int amount, bool threat, bool heavy)
        {
            // 위협 감소(저지)도 피해와 같은 별모양·같은 크기 곡선의 푸른 별(-N)로 그린다.
            // (기존의 둥근 파란 배지는 없앴다. 위협·카운터 증감은 엔진의 Flash "+N"/"-N" 을 받아
            //  ApplyAnim 에서 바로 ShowDamageBurst(..., true, 부호) 로 그린다.)
            ShowDamageBurst(r, amount, threat, "-");
        }

        private void ShowBadgeText(Rect r, string text, string sub, Brush fill, double font, double yFrac,
            Brush edge = null, int tier = 2)
        {
            if (_ghostLayer == null || r.Width < 4) return;
            try
            {
                var stack = new StackPanel { IsHitTestVisible = false };
                var tb = new TextBlock
                {
                    Text = text,
                    FontFamily = Theme.Font,
                    FontSize = font,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 2, Opacity = 0.9 }
                };
                stack.Children.Add(tb);
                if (!string.IsNullOrEmpty(sub))
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = sub,
                        FontFamily = Theme.Font,
                        FontSize = Math.Max(15, font * 0.42),
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, -font * 0.18, 0, 0)
                    });
                }
                var badge = new Border
                {
                    Background = fill,
                    BorderBrush = edge ?? Theme.Sky,
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(Math.Max(12, font * 0.42)),
                    Padding = new Thickness(font * 0.34, font * 0.05, font * 0.34, font * 0.1),
                    Child = stack,
                    IsHitTestVisible = false,
                    Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.75 }
                };
                badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double w = Math.Max(1, badge.DesiredSize.Width);
                double h = Math.Max(1, badge.DesiredSize.Height);
                double tilt = (_fxRng.NextDouble() - 0.5) * (tier >= 4 ? 10 : 6);
                var sc = new ScaleTransform(0.4, 0.4);
                var rot = new RotateTransform(tilt);
                var tr = new TranslateTransform(0, 0);
                var group = new TransformGroup();
                group.Children.Add(sc);
                group.Children.Add(rot);
                group.Children.Add(tr);
                badge.RenderTransformOrigin = new Point(0.5, 0.5);
                badge.RenderTransform = group;
                Canvas.SetLeft(badge, r.X + r.Width / 2 - w / 2);
                Canvas.SetTop(badge, r.Y + r.Height * yFrac - h / 2);
                Panel.SetZIndex(badge, 965);
                _ghostLayer.Children.Add(badge);

                double overshoot = tier >= 4 ? 1.38 : tier == 3 ? 1.3 : 1.22;
                double dur = tier >= 4 ? 1250 : 1050;
                var pop = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                pop.KeyFrames.Add(new LinearDoubleKeyFrame(0.4, Ms(0)));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(overshoot, Ms(130), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
                pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, Ms(300), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
                pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(dur)));
                var rise = new DoubleAnimation(0, -(52 + tier * 13), Ms(dur))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(dur * 0.55)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, Ms(dur)));
                fade.Completed += (s, e) => RemoveFx(badge);
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                tr.BeginAnimation(TranslateTransform.YProperty, rise);
                badge.BeginAnimation(OpacityProperty, fade);
            }
            catch { }
        }

        // ──────────────────────────────────────────── 이동용 비주얼(_fx)

        private sealed class TravelFx
        {
            public FrameworkElement Ghost;
            public CardView Source;
        }

        private readonly List<TravelFx> _travelFx = new List<TravelFx>();

        /// <summary>날아가는 카드의 복제본 — 카드 화면을 그대로 담는다(원본은 건드리지 않는다).</summary>
        private FrameworkElement MakeTravelGhost(FrameworkElement source, double w, double h)
        {
            if (source == null || w < 4 || h < 4) return null;
            BitmapSource snap = null;
            try
            {
                var rtb = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(source);
                rtb.Freeze();
                snap = rtb;
            }
            catch { snap = null; }

            if (snap == null)
            {
                var cv = source as CardView;
                snap = cv != null ? CardView.LoadImage(cv.Card.Def.Code) : null;
            }
            if (snap == null) return null;

            return new Image
            {
                Source = snap,
                Width = w,
                Height = h,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 16, ShadowDepth = 4, Opacity = 0.55 }
            };
        }

        /// <summary>연출이 진행 중이면 걷지 않는다.</summary>
        private void ClearTravelFxIfIdle()
        {
            if (_travelFx.Count == 0) return;
            if (DateTime.UtcNow < _fxUntil) return;
            ClearTravelFx();
        }

        /// <summary>_fx 에 남은 이동 비주얼을 모두 걷고 원본 카드를 다시 보이게 한다(Refresh 마다).</summary>
        private void ClearTravelFx()
        {
            _pendingStrike = null;
            if (_travelFx.Count == 0) return;
            foreach (TravelFx fx in _travelFx.ToList())
            {
                try
                {
                    if (fx.Ghost != null && _ghostLayer != null && _ghostLayer.Children.Contains(fx.Ghost))
                        _ghostLayer.Children.Remove(fx.Ghost);
                }
                catch { }
                if (fx.Source != null) fx.Source.Opacity = 1.0;
            }
            _travelFx.Clear();
        }

        /// <summary>v1.8.8 — 화면 위에 떠 있던 연출용 복제 카드·파티클을 모두 지운다('처음부터' 즉시 리셋).</summary>
        private void ClearAllGhosts()
        {
            try
            {
                if (_ghostLayer != null) _ghostLayer.Children.Clear();
            }
            catch { }
            _zoom = null;
        }

        /// <summary>
        /// v2.0.1 — '처음부터'/'게임 시작' 앞에서 인게임에 떠 있던 것들을 전부 걷어 낸다.
        /// 이전 판의 부스트 창·카드 창·선택 막대·대기 입력·연출 큐가 새 판 위에 남지 않게 한다.
        /// (상단 바·손패·보드 같은 상시 요소는 _overlay 밖에 있어 건드리지 않는다.)
        /// </summary>
        private void ResetGameplayUi()
        {
            // 세대 교체 — 옛 판 게이트·연출 타이머가 뒤늦게 도착해도 전부 버려진다.
            _uiGen++;
            // 열려 있던 대기(겹친 것 포함)를 모두 깨운다.
            ReleaseAllPumps();
            // 선택·결제 상태
            _choice = null;
            _choiceMap = null;
            _choiceResult = -1;
            _pay = null;
            if (_choiceBar != null) _choiceBar.Visibility = Visibility.Collapsed;
            if (_payBar != null) _payBar.Visibility = Visibility.Collapsed;
            _peekHidden = 0;
            // 메뉴·팝업 Esc 스택
            _esc.Clear();
            _menuLayer = null;
            _discardLayer = null;
            _gameOverLayer = null;
            // 연출·임시 상태
            _pending.Clear();
            _pendingStrike = null;
            _defeatedUids.Clear();
            _defeatStamp.Clear();
            _impactDir.Clear();
            _flyIn.Clear();
            _drawStamp.Clear();
            _noticeQueue.Clear();
            _noticeShowing = false;
            _discardBatch.Clear();
            _discardBatchScheduled = false;
            _bannerQueue.Clear();
            _bannerBusy = false;
            // Uid 키 캐시 — Uid 가 판마다 c1 부터 다시 매겨지므로 남기면 옛 판 기록이
            // 새 판 카드에 그대로 얹힌다(손패 수·하수인 등장·격파 연출 오판).
            _views.Clear();
            _attackerUid = null;
            _lastHandIds.Clear();
            _knownMinions.Clear();
            _fxUntil = DateTime.MinValue;
            _handDown = false;
            _handDownPrev = false;
            _startDraw = false;
            _actingIndex = 0;
            _lastRefreshError = null;
            _refreshErrors.Clear();
            // 전투 로그 동기화 상태 — 새 판 로그는 짧아서 옛 인덱스가 남으면 첫 줄들이 안 그려진다.
            _logSynced = 0;
            _logTail = null;
            _logLineInlines.Clear();
            try { if (_logText != null) _logText.Inlines.Clear(); } catch { }
            // 화면 흔들림 잔여 오프셋
            try
            {
                _screenShift.BeginAnimation(TranslateTransform.XProperty, null);
                _screenShift.BeginAnimation(TranslateTransform.YProperty, null);
                _screenShift.X = 0;
                _screenShift.Y = 0;
            }
            catch { }
            _armedAlly = null;
            _armedView = null;
            _armedHero = false;
            _suppressDrawAnim = false;
            _suppressDiscardAnim = false;
            _engineBusy = false;
            _inViewScope = false;
            try { ClearTravelFx(); } catch { }
            ClearAllGhosts();
            try { if (_frame != null) _frame.Continue = false; } catch { }
            // 배너·카드 상세·부스트 효과 표시
            try
            {
                if (_banner != null) _banner.BeginAnimation(OpacityProperty, null);
                if (_banner != null) _banner.Opacity = 0;
                if (_bannerSub != null) _bannerSub.BeginAnimation(OpacityProperty, null);
                if (_bannerSub != null) _bannerSub.Opacity = 0;
            }
            catch { }
            CardHover.ShowBoostSection = false;
            try { if (CardHover.Host != null) CardHover.Host.Hide(); } catch { }
            try { if (_hover != null) _hover.Hide(); } catch { }
            if (_focusLayer != null) { _focusLayer.Visibility = Visibility.Collapsed; _focusLayer.Children.Clear(); }
            _focusCode = null;
            _focusView = null;
            // 보드·영웅·손패 상시 컨테이너도 비운다 — 새 판 셋업 도중 선택창이 먼저 떠도
            // 직전 판 영웅·손패가 그 뒤에 남아 보이지 않게 한다(스파이더우먼 선택 시 그루트 잔상).
            // 다음 Refresh 가 새 판 기준으로 전부 다시 그린다.
            try { UiTree.Clear(_heroStack); } catch { }
            try { UiTree.Clear(_boardStack); } catch { }
            try { if (_boardTop != null) UiTree.Clear(_boardTop); } catch { }
            try { UiTree.Clear(_handStack); } catch { }
            try { if (_matBar != null) _matBar.Visibility = Visibility.Hidden; } catch { }
            try { if (_roundText != null) _roundText.Text = ""; } catch { }
            try { if (_phaseText != null) _phaseText.Text = ""; } catch { }
            try { if (_statusText != null) _statusText.Text = ""; } catch { }
            CardHover.InGame = false;
            CardHover.LiveGame = null;
            CardHover.CurrentForm = null;
            // _overlay 위에 뜬 임시 창(부스트·조우 공개·카드 창·알림 등)을 전부 걷어 낸다.
            if (_overlay != null)
            {
                for (int i = _overlay.Children.Count - 1; i >= 0; i--)
                {
                    UIElement ch = _overlay.Children[i];
                    if (ReferenceEquals(ch, _ghostLayer) || ReferenceEquals(ch, _bannerLayer) ||
                        ReferenceEquals(ch, _hover) || ReferenceEquals(ch, _payBar) ||
                        ReferenceEquals(ch, _choiceBar) || ReferenceEquals(ch, _logPanel) ||
                        ReferenceEquals(ch, _focusLayer)) continue;
                    _overlay.Children.RemoveAt(i);
                }
            }
            BringHoverToFront();
        }

        /// <summary>이동 비주얼을 대상까지 날렸다가 각도를 되돌리며 제자리로 돌려놓는다.</summary>
        /// <summary>
        /// 적 돌진 — 하스스톤식 5단계: ① 예비동작 → ② 곡선 가속 돌진 → 대상 앞에 붙어 대기.
        /// 반환된 액션을 부르면(피해 연출 순간) ③ 히트스톱만큼 멈췄다가 ④ 반동·탄성 복귀한다.
        /// 돌진 도착 시각은 엔진의 공격 Pause(260/330ms)에 맞췄다.
        /// </summary>
        private Action PlayTravelFxHold(TravelFx fx, double angle, double dx, double dy, bool heavy, int dmg = 0)
        {
            int tier = DamageTier(dmg > 0 ? dmg : (heavy ? 5 : 2));
            double dist = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            double nx = dx / dist, ny = dy / dist;
            double dash = heavy ? 300 : 230;
            double liftMs = 190;   // 돌진 속도 A: 125 → 190 (도착 시각은 엔진 Pause 260/330 유지)
            double lungeMs = Math.Max(70, dash - liftMs);       // 70 / 110
            double hitstopMs = Math.Min(78, 26 + (dmg > 0 ? dmg : 3) * 4.1);
            double backMs = 360;   // 280 → 360
            double hitX = dx * 0.94, hitY = dy * 0.94;
            double tiltDeg = Math.Max(-14, Math.Min(14, nx * 17));
            double curveSign = dx < -10 ? 1.0 : (dx > 10 ? -1.0 : 0.6);
            double arcX = hitX * 0.42 + (-ny) * 16 * curveSign;
            double arcY = hitY * 0.42 + nx * 10 * curveSign;
            double liftScale = tier >= 4 ? 1.26 : tier == 3 ? 1.22 : tier == 2 ? 1.16 : 1.10;
            double hitScale = tier >= 4 ? 1.22 : tier == 3 ? 1.17 : tier == 2 ? 1.11 : 1.06;
            double lk = 0.8 + tier * 0.07;
            double pull = 22, liftY = 16;   // 돌진 속도 A: 당김 30→22, 들어올림 20→16
            double lx1 = -nx * (pull * 0.85) * lk, ly1 = -ny * (pull * 0.85) * lk - liftY * 0.85;
            double lx2 = -nx * pull * lk, ly2 = -ny * pull * lk - liftY;
            double tImpact = liftMs + lungeMs;

            var tr = new TranslateTransform(0, 0);
            var rot = new RotateTransform(0);
            var sc = new ScaleTransform(1, 1);
            fx.Ghost.RenderTransformOrigin = new Point(0.5, 0.5);
            var group = new TransformGroup();
            group.Children.Add(sc);
            group.Children.Add(rot);
            group.Children.Add(tr);
            fx.Ghost.RenderTransform = group;

            var mx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            mx.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(lx1, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(lx2, Ms(liftMs), new SineEase { EasingMode = EasingMode.EaseOut }));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(arcX, Ms(tImpact - lungeMs * 0.5), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(hitX, Ms(tImpact), new CubicEase { EasingMode = EasingMode.EaseIn }));
            var my = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            my.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(ly1, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(ly2, Ms(liftMs), new SineEase { EasingMode = EasingMode.EaseOut }));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(arcY, Ms(tImpact - lungeMs * 0.5), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(hitY, Ms(tImpact), new CubicEase { EasingMode = EasingMode.EaseIn }));
            var ra = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            ra.KeyFrames.Add(new LinearDoubleKeyFrame(0, Ms(0)));
            ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.35 - tiltDeg * 0.5, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.45 - tiltDeg * 0.65, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.9 + tiltDeg * 0.3, Ms(tImpact - lungeMs * 0.5), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            ra.KeyFrames.Add(new EasingDoubleKeyFrame(angle, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            var sx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.97, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.98, Ms(tImpact - lungeMs * 0.5), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            sx.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            var sy = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, Ms(0)));
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.97, Ms(liftMs * 0.65), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale, Ms(liftMs), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(liftScale * 0.98, Ms(tImpact - lungeMs * 0.5), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            sy.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.91, Ms(tImpact), new QuadraticEase { EasingMode = EasingMode.EaseOut }));

            tr.BeginAnimation(TranslateTransform.XProperty, mx);
            tr.BeginAnimation(TranslateTransform.YProperty, my);
            rot.BeginAnimation(RotateTransform.AngleProperty, ra);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);

            _fxUntil = DateTime.UtcNow.AddMilliseconds(dash + 700);
            StartSourceOpacityGuard(fx, dash + 1600);

            bool returned = false;
            return () =>
            {
                if (returned) return;
                returned = true;
                try
                {
                    // ③ 히트스톱 — 대상 앞에 잠깐 멈췄다가 ④ 반동·탄성 복귀
                    var hold = new DispatcherTimer { Interval = Ms(hitstopMs) };
                    hold.Tick += (s, e) =>
                    {
                        hold.Stop();
                        try
                        {
                            double bx = hitX * 0.65 - nx * 24, by = hitY * 0.65 - ny * 24;
                            double t1 = backMs * 0.3, t2 = backMs * 0.72;
                            var oOut = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                            var oInOut = new QuadraticEase { EasingMode = EasingMode.EaseInOut };
                            var bxm = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                            bxm.KeyFrames.Add(new LinearDoubleKeyFrame(hitX, Ms(0)));
                            bxm.KeyFrames.Add(new EasingDoubleKeyFrame(bx, Ms(t1), oOut));
                            bxm.KeyFrames.Add(new EasingDoubleKeyFrame(-nx * 6, Ms(t2), oInOut));
                            bxm.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(backMs), oOut));
                            var bym = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                            bym.KeyFrames.Add(new LinearDoubleKeyFrame(hitY, Ms(0)));
                            bym.KeyFrames.Add(new EasingDoubleKeyFrame(by, Ms(t1), oOut));
                            bym.KeyFrames.Add(new EasingDoubleKeyFrame(-ny * 6, Ms(t2), oInOut));
                            bym.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(backMs), oOut));
                            var brm = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                            brm.KeyFrames.Add(new LinearDoubleKeyFrame(angle, Ms(0)));
                            brm.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.7 - tiltDeg * 0.3, Ms(t1), oOut));
                            brm.KeyFrames.Add(new EasingDoubleKeyFrame(angle * 0.25 + tiltDeg * 0.12, Ms(t2), oInOut));
                            brm.KeyFrames.Add(new EasingDoubleKeyFrame(0, Ms(backMs), oOut));
                            var bxs = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                            bxs.KeyFrames.Add(new LinearDoubleKeyFrame(hitScale, Ms(0)));
                            bxs.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.93, Ms(t1), oOut));
                            bxs.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.76, Ms(t2), oInOut));
                            bxs.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, Ms(backMs), oOut));
                            var bys = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
                            bys.KeyFrames.Add(new LinearDoubleKeyFrame(hitScale * 0.91, Ms(0)));
                            bys.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.93, Ms(t1), oOut));
                            bys.KeyFrames.Add(new EasingDoubleKeyFrame(hitScale * 0.76, Ms(t2), oInOut));
                            bys.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, Ms(backMs), oOut));
                            brm.Completed += (s2, e2) => FinishTravelFx(fx);
                            tr.BeginAnimation(TranslateTransform.XProperty, bxm);
                            tr.BeginAnimation(TranslateTransform.YProperty, bym);
                            rot.BeginAnimation(RotateTransform.AngleProperty, brm);
                            sc.BeginAnimation(ScaleTransform.ScaleXProperty, bxs);
                            sc.BeginAnimation(ScaleTransform.ScaleYProperty, bys);
                            _fxUntil = DateTime.UtcNow.AddMilliseconds(backMs + 140);
                            StartSourceOpacityGuard(fx, backMs + 400);
                        }
                        catch { FinishTravelFx(fx); }
                    };
                    hold.Start();
                }
                catch { FinishTravelFx(fx); }
            };
        }

        private void FinishTravelFx(TravelFx fx)
        {
            if (fx == null) return;
            try
            {
                if (fx.Ghost != null && _ghostLayer != null && _ghostLayer.Children.Contains(fx.Ghost))
                    _ghostLayer.Children.Remove(fx.Ghost);
            }
            catch { }
            if (fx.Source != null) fx.Source.Opacity = 1.0;
            _travelFx.Remove(fx);
        }

        /// <summary>
        /// v1.9.9 — 이동 연출이 도중에 끊기면(예외·화면 다시 그리기·게임 종료) 원본 카드가
        /// 숨은 채로 남을 수 있다. 같은 시간 뒤 한 번 더 원래 투명도로 돌려놓는다.
        /// </summary>
        private void StartSourceOpacityGuard(TravelFx fx, double ms)
        {
            if (fx == null || fx.Source == null) return;
            try
            {
                var t = new DispatcherTimer { Interval = Ms(Math.Max(120, ms)) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    if (fx.Source != null) fx.Source.RestoreOpacity();
                };
                t.Start();
            }
            catch { }
        }

        private void PlayDestroyByCode(string uid, string code)
        {
            CardView v;
            if (uid != null && _views.TryGetValue(uid, out v))
            {
                GhostFade(v.Card.Def.Code, BoundsOf(v));
                return;
            }
            if (!string.IsNullOrEmpty(code))
            {
                // 코드로만 알려 온 경우 — 화면에서 그 카드를 찾아 흔적을 남긴다.
                foreach (CardView cv in _views.Values)
                {
                    if (cv.Card != null && cv.Card.Def.Code == code)
                    {
                        GhostFade(code, BoundsOf(cv));
                        return;
                    }
                }
            }
        }

        /// <summary>장착 카드가 빌런 카드에서 체력바 밑의 실제 자리로 날아가 착지한다.</summary>
        private void ShowAttachLand(CardView host, string code)
        {
            try
            {
                if (host == null || string.IsNullOrEmpty(code)) return;
                CardView slot = null;
                foreach (CardView cv in _views.Values)
                {
                    if (cv.Card == null) continue;
                    if (cv.Card.Def.Code == code && cv.Card.Host != null && cv.Card.Host == host.Card)
                    {
                        slot = cv;
                        break;
                    }
                }
                host.PlayPulse();
                Audio.Play(SoundKind.PlayCard);
                if (slot == null) return;
                double cw = slot.ActualWidth > 1 ? slot.ActualWidth : slot.Width;
                double ch = slot.ActualHeight > 1 ? slot.ActualHeight : slot.Height;
                Point s = slot.TranslatePoint(new Point(cw / 2, ch / 2), _overlay);
                Point h = host.TranslatePoint(new Point(host.ActualWidth / 2, host.ActualHeight / 2), _overlay);
                slot.FlyIn(h.X - s.X, h.Y - s.Y, 0);
            }
            catch { }
        }

        private void ShowAttachGhost(string code, CardView host)
        {
            try
            {
                var ghost = new Image { Source = CardView.LoadImage(code), Width = 130, Opacity = 0.95, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                ghost.Effect = Theme.Glow(Theme.Encounter, 20, 0.6);
                var tr = new TranslateTransform();
                ghost.RenderTransform = tr;
                _ghostLayer.Children.Add(ghost);

                Point start = host.TranslatePoint(new Point(host.ActualWidth / 2, host.ActualHeight / 2), _overlay);
                Canvas.SetLeft(ghost, start.X - 300);
                Canvas.SetTop(ghost, start.Y - 60);

                var x = new DoubleAnimation(0, 300, TimeSpan.FromMilliseconds(380)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                var y = new DoubleAnimation(0, 40, TimeSpan.FromMilliseconds(380));
                var fade = new DoubleAnimation(0.95, 0.0, TimeSpan.FromMilliseconds(200)) { BeginTime = TimeSpan.FromMilliseconds(260) };
                var rot = new DoubleAnimation(-18, 0, TimeSpan.FromMilliseconds(380));
                tr.BeginAnimation(TranslateTransform.XProperty, x);
                tr.BeginAnimation(TranslateTransform.YProperty, y);
                ghost.BeginAnimation(OpacityProperty, fade);
                var rt = new RotateTransform(-18, 65, 90);
                ghost.RenderTransform = new TransformGroup { Children = { rt, tr } };
                rt.BeginAnimation(RotateTransform.AngleProperty, rot);

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(520) };
                timer.Tick += (s, e) => { timer.Stop(); _ghostLayer.Children.Remove(ghost); };
                timer.Start();
                host.PlayPulse();
            }
            catch { }
        }

        private void ShakeScreen(double strength)
        {
            ShakeScreen(strength, 0, 1);
        }

        /// <summary>
        /// 방향성 화면 흔들림 — 공격 벡터(attacker→target) 방향으로 쿵 밀었다가 수직으로 떨며 잦아든다.
        /// 세기는 기존 DamageTier 기준(ScreenShakeFor: 2 / 5 / 11 / 18 / 26)을 그대로 받는다.
        /// </summary>
        private void ShakeScreen(double strength, double dirX, double dirY)
        {
            if (strength <= 0) return;
            double amp = Math.Min(40, strength);
            double len = Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.001) { dirX = 0; dirY = 1; len = 1; }
            dirX /= len; dirY /= len;
            double px = -dirY, py = dirX;   // 공격 벡터의 수직 성분 — 옆으로 떠는 흔들림
            double[] along = { 0, 1.0, -0.52, 0.34, -0.2, 0.1, 0 };
            double[] perp = { 0, 0.0, 0.38, -0.3, 0.22, -0.12, 0 };
            double[] at = { 0, 0.12, 0.3, 0.48, 0.66, 0.82, 1.0 };
            double dur = 190 + Math.Min(26, strength) * 7.5;   // 2 → 205ms … 26 → 385ms
            var kx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            var ky = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            for (int i = 0; i < along.Length; i++)
            {
                double ms = dur * at[i];
                double x = (dirX * along[i] + px * perp[i]) * amp;
                double y = (dirY * along[i] + py * perp[i]) * amp;
                var ease = new QuadraticEase { EasingMode = i == 1 ? EasingMode.EaseOut : EasingMode.EaseInOut };
                kx.KeyFrames.Add(new EasingDoubleKeyFrame(x, TimeSpan.FromMilliseconds(ms), ease));
                ky.KeyFrames.Add(new EasingDoubleKeyFrame(y, TimeSpan.FromMilliseconds(ms), ease));
            }
            _screenShift.BeginAnimation(TranslateTransform.XProperty, kx);
            _screenShift.BeginAnimation(TranslateTransform.YProperty, ky);
        }

        private void ShowBanner(string text, Brush color, bool big)
        {
            ShowBanner(text, color, big, 0);
        }

        /// <summary>v1.9.10 — holdMs 를 주면 그만큼 화면에 붙잡아 둔다('단계전환!' 1초 표시).</summary>
        private void ShowBanner(string text, Brush color, bool big, int holdMs)
        {
            if (string.IsNullOrEmpty(text)) return;
            // v1.8.4 — 연출 사이에 텀이 없어 앞 배너가 다음 배너에 덮여 사라지는(스킵되는) 문제.
            // 배너가 아직 화면에 남아 있으면 줄을 세워 두고, 최소 표시 시간이 지난 뒤 차례로 보여 준다.
            if (_bannerBusy)
            {
                if (_bannerQueue.Count >= 2) _bannerQueue.Dequeue();   // 너무 밀리면 오래된 것부터 버린다
                _bannerQueue.Enqueue(new BannerJob { Text = text, Color = color, Big = big, HoldMs = holdMs });
                return;
            }
            ApplyBanner(text, color, big, holdMs);
        }

        private sealed class BannerJob
        {
            public string Text;
            public Brush Color;
            public bool Big;
            public int HoldMs;
        }

        private readonly Queue<BannerJob> _bannerQueue = new Queue<BannerJob>();
        private bool _bannerBusy;

        /// <summary>배너를 띄우고, 최소 표시 시간이 지나면 대기 중인 다음 배너를 보여 준다.</summary>
        private void ApplyBanner(string text, Brush color, bool big, int holdMs = 0)
        {
            _bannerBusy = true;
            ShowBannerNow(text, color, big, holdMs);
            int visible = holdMs > 0 ? holdMs : (big ? 620 : 460);
            int bannerGen = _uiGen;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(visible) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                if (bannerGen != _uiGen) return;   // 옛 배너 타이머가 새 판 배너 큐를 건드리지 않게
                _bannerBusy = false;
                if (_bannerQueue.Count > 0)
                {
                    BannerJob next = _bannerQueue.Dequeue();
                    ApplyBanner(next.Text, next.Color, next.Big, next.HoldMs);
                }
            };
            timer.Start();
        }

        private void ShowBannerNow(string text, Brush color, bool big, int holdMs = 0)
        {
            _banner.Text = text;
            _banner.Foreground = color;
            _banner.FontSize = big ? 56 : 40;
            _bannerSub.Text = "";
            // v1.9.10 — holdMs 를 주면 그 시간 동안 그대로 보여 준다(단계전환! = 1초).
            double hold = holdMs > 0 ? holdMs : (big ? 900 : 620);
            double fadeOut = holdMs > 0 ? hold + 260 : (big ? 1300 : 940);
            var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(0)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(130)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(hold)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(fadeOut)));
            _banner.BeginAnimation(OpacityProperty, fade);

            var sc = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            sc.KeyFrames.Add(new LinearDoubleKeyFrame(0.82, TimeSpan.FromMilliseconds(0)));
            sc.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, TimeSpan.FromMilliseconds(170), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sc.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(320)));
            var st = new ScaleTransform(1, 1);
            _banner.RenderTransformOrigin = new Point(0.5, 0.5);
            _banner.RenderTransform = st;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        // ──────────────────────────────────────────── 규칙

        private void ShowRules()
        {
            var text =
"■ 승리 조건\n" +
"· 빌런의 모든 단계(Normal I→II, Expert II→III)를 쓰러뜨리면 승리!\n" +
"· 메인 음모 위협이 임계치에 도달하거나 히어로 HP가 0이면 패배.\n" +
"   (클로는 「지하 거래」가 끝나면 다음 음모로 넘어가고, 「비밀 회동」이 끝나면 패배)\n\n" +
"■ 플레이어 단계\n" +
"· 손패 카드를 클릭 → 위쪽의 비용 0/N 을 보며 자원 카드를 클릭 → [지불하기].\n" +
"· 히어로/동료를 클릭하면 카드가 떠오릅니다. 그 상태에서 적을 클릭하면 공격, 음모를 클릭하면 저지.\n" +
"· 일상 형태에서는 [회복]과 고유 능력 버튼(과학자 · 사령관 · 퓨처리스트)을 씁니다. 형태 전환은 라운드당 1회.\n" +
"· 헬캣·워 머신처럼 능력이 있는 동료는 카드를 두 번 클릭하면 능력을 씁니다(한 번 클릭은 공격/저지 대기).\n" +
"· 동료는 공격/저지 후 카드에 적힌 결과 피해를 입습니다 (기본 1, 블랙 캣 공격 0).\n" +
"· 플레이어마다 1장 제한·고유·적마다 1장 제한 카드는 이미 있으면 낼 수 없습니다.\n" +
"· 빌런 장착 카드(금빛 테두리)를 클릭하면 자원을 지불해 버릴 수 있습니다.\n\n" +
"■ 턴 종료\n" +
"모든 카드를 준비시키고 손패 상한까지 뽑은 뒤 빌런 단계로 넘어갑니다.\n\n" +
"■ 빌런 단계\n" +
"1. 메인 음모에 위협 (위험 증가 + 가속).\n" +
"2. 빌런 활성화 — 부스트 카드를 공개하고(클로는 2장), 히어로면 공격 / 일상이면 암약.\n" +
"   기절은 공격만 취소합니다(일상 폼의 암약은 기절과 무관하게 진행).\n" +
"2-1. 교전 중인 모든 하수인 활성화 — 히어로면 공격 / 일상이면 암약 (부스트 없음).\n" +
"   공격받으면 떠오른 방어 카드(히어로·동료·공중제비·코스믹 플라이트)를 클릭.\n" +
"   암약에는 비상사태(난입)로 위협을 1 줄일 수 있습니다.\n" +
"3. 조우 카드 1장(+수렁)을 공개하고 처리. 수렁은 아이콘 1개마다 선 플레이어부터 한 명에게 1장씩 더 줍니다.\n" +
"4. 라운드 종료 — 닉 퓨리 퇴장, 라운드 증가. (드로우/준비 없음)\n\n" +
"■ 키워드\n" +
"· 기절: 다음 공격 불가(암약은 막지 않음) · 혼란: 빌런은 다음 암약, 아군은 다음 저지 불가 · 강인함: 피해 1회 방지\n" +
"· 경호: 이 하수인이 있으면 빌런 공격 불가 · 위기: 플레이어 카드로는 메인 음모 위협 제거 불가(조우 카드 능력은 가능)\n" +
"· 압살: 동료가 받은 초과 피해가 플레이어에게 · 가속: 플레이 영역의 가속 아이콘마다 빌런 단계 위협 +1 · 수렁: 수렁 아이콘마다 플레이어 한 명에게 조우 카드 +1장(선 플레이어부터)\n" +
"· 쇄도: 조우 카드를 1장 더 공개 · 보복: 공격받은 뒤 공격자에게 피해\n\n" +
"■ 울트론\n" +
"· 덱 맨 위 카드가 뒷면 드론(1/1/1)이 되어 교전합니다. 격파하면 원래 주인의 버린 더미로 돌아갑니다.\n" +
"· (I) 공격 후 위협 1 또는 드론 · (II) 공격 시 드론을 놓고 드론 수만큼 공격력 +1 · (III) 드론이 있는 동안 피해 면역.\n" +
"· 「종말의 카운트다운」 3B는 위협을 제거할 수 없고, 완료되면 패배합니다.\n\n" +
"";

            var dlg = new Window
            {
                Owner = this,
                Title = "규칙",
                Width = 660,
                Height = 720,
                Background = Theme.PanelBg,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = Theme.Font
            };
            var sp = new StackPanel { Margin = new Thickness(20) };
            sp.Children.Add(Theme.Txt("게임 규칙 요약", 20, Theme.Gold, true));
            var body = Theme.Txt(text, 13, Theme.Text);
            body.Margin = new Thickness(0, 10, 0, 10);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = body };
            sp.Children.Add(scroll);
            var close = Theme.Button("닫기", () => dlg.Close(), Theme.Gold);
            close.Margin = new Thickness(0);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            sp.Children.Add(close);
            dlg.Content = sp;
            dlg.ShowDialog();
        }
    }
}
