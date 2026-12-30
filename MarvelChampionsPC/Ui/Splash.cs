using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 시작 고지(저작권 안내) 스플래시 — 오상 님 확정 시안(mc_disclaimer_preview_v2.png) · 모바일 splash.js 와 같은 시안·타임라인.
    ///
    ///   · 배경 순수 검정 #000000 · 글씨 Pretendard Bold · #FAFAFA · 가운데 정렬 · 4줄.
    ///   · 1280×720 기준 설계(글씨 34px · 줄 간격 63px · 마지막 줄 앞 13px)를 Viewbox 로 창 비율에 맞춰 같은 비율로 줄인다.
    ///   · 0.0~0.6초 페이드인 → 2.5초 유지(0.6~3.1초) → 0.6초 페이드아웃(3.1~3.7초).
    ///     완전히 사라진 3.7초 시점에 onDone(메인 화면 표시 + BGM 시작)을 부른다.
    ///   · 스킵 불가 — 스플래시 동안 클릭·터치·키보드·우클릭을 전부 막는다(OnKey·OnRightClick 의 _splashActive 가드).
    ///   · 앱을 켤 때(창이 Loaded 될 때) 한 번만 — 메인 메뉴로 돌아올 때는 다시 뜨지 않는다.
    /// </summary>
    public sealed partial class MainWindow
    {
        private const double SplashDesignWidth = 1280;
        private const double SplashDesignHeight = 720;
        private const double SplashFontSize = 34;
        private const double SplashLineHeight = 63;      // 시안의 줄 간격(윗줄 글자 윗변 → 아랫줄 글자 윗변)
        private const double SplashLastLineGap = 13;     // 마지막 줄 앞 여분(시안: 63 + 13 = 76px 간격)
        // 시안은 글자 묶음 중심이 화면 정중앙보다 5.5px 아래라 StackPanel 윗 여백 11 의 절반(5.5)만큼 내린다.
        private const double SplashFadeInSeconds = 0.6;
        private const double SplashHoldUntilSeconds = 3.1;   // 0.6 페이드인 + 2.5 유지
        private const double SplashEndSeconds = 3.7;         // 3.1 + 0.6 페이드아웃

        /// <summary>시작 고지 문구 — 정확히 4줄(모바일 index.html 의 #mcSplash 와 같은 문구).</summary>
        private static readonly string[] SplashLines =
        {
            "본 게임은 비영리·비공식 팬게임으로, 원작사 및 권리자와 무관합니다.",
            "모든 캐릭터·이미지·상표의 권리는 각 원작사에 있으며,",
            "무단 재배포 및 상업적 이용을 금지합니다.",
            "권리자의 요청이 있을 경우 즉시 공유를 중단합니다."
        };

        private Grid _splashLayer;
        private StackPanel _splashText;
        private DispatcherTimer _splashTimer;
        private Stopwatch _splashClock;
        private Action _splashDone;
        /// <summary>시작 고지가 끝나기 전 — 입력(키·클릭·우클릭)을 막는다.</summary>
        private bool _splashActive;

        /// <summary>
        /// 시작 고지를 띄우고, 3.7초 뒤 완전히 사라진 시점에 onDone 을 부른다.
        /// 화면을 붙이지 못한 예상 밖 상황에서도 onDone 은 반드시 한 번 불린다(앱이 멈추지 않게).
        /// </summary>
        private void ShowDisclaimerSplash(Action onDone)
        {
            _splashDone = onDone;
            try
            {
                Brush ink = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFA));
                ink.Freeze();

                // 1280×720 설계 화면 — 창 크기에 맞춰 같은 비율로 확대·축소(Viewbox).
                var design = new Grid
                {
                    Width = SplashDesignWidth,
                    Height = SplashDesignHeight,
                    Background = Brushes.Black
                };

                var text = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    // 시안은 글자 묶음의 세로 중심이 화면 정중앙보다 5.5px 아래다 — 윗 여백 11의 절반만큼 내려간다(모바일 .mc-splash-lines top:.16em 과 같음).
                    Margin = new Thickness(0, 11, 0, 0),
                    Opacity = 0
                };
                for (int i = 0; i < SplashLines.Length; i++)
                {
                    var line = new TextBlock
                    {
                        Text = SplashLines[i],
                        FontFamily = Theme.Font,
                        FontWeight = FontWeights.Bold,
                        FontSize = SplashFontSize,
                        Foreground = ink,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextAlignment = TextAlignment.Center,
                        TextWrapping = TextWrapping.NoWrap,
                        LineHeight = SplashLineHeight,
                        LineStackingStrategy = LineStackingStrategy.BlockLineHeight
                    };
                    if (i == SplashLines.Length - 1) line.Margin = new Thickness(0, SplashLastLineGap, 0, 0);
                    text.Children.Add(line);
                }
                design.Children.Add(text);

                var layer = new Grid
                {
                    Background = Brushes.Black,
                    IsHitTestVisible = true,
                    Focusable = false,
                    ClipToBounds = true,
                    Cursor = Cursors.Arrow
                };
                // 스플래시 위의 클릭·휠을 여기서 삼킨다(아래 화면으로 새지 않게).
                layer.PreviewMouseDown += (s, e) => e.Handled = true;
                layer.PreviewMouseUp += (s, e) => e.Handled = true;
                layer.PreviewMouseWheel += (s, e) => e.Handled = true;
                layer.Children.Add(new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Child = design
                });
                Panel.SetZIndex(layer, 20000);

                var host = Content as Panel;
                if (host == null)
                {
                    // 예상 밖 구조 — 고지 없이 바로 진행.
                    FinishSplash();
                    return;
                }
                host.Children.Add(layer);
                _splashLayer = layer;
                _splashText = text;

                _splashClock = Stopwatch.StartNew();
                _splashTimer = new DispatcherTimer(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(15)
                };
                _splashTimer.Tick += (s, e) => SplashTick();
                _splashTimer.Start();
                SplashTick();
            }
            catch
            {
                FinishSplash();
            }
        }

        /// <summary>프레임마다 경과 시간으로 글씨 불투명도를 정한다 — 0.0~0.6 페이드인 · 2.5초 유지 · 3.1~3.7 페이드아웃.</summary>
        private void SplashTick()
        {
            if (!_splashActive || _splashClock == null) return;
            double t = _splashClock.Elapsed.TotalSeconds;
            if (_splashText != null)
            {
                double opacity;
                if (t < SplashFadeInSeconds) opacity = t / SplashFadeInSeconds;
                else if (t < SplashHoldUntilSeconds) opacity = 1.0;
                else opacity = Math.Max(0.0, 1.0 - (t - SplashHoldUntilSeconds) / (SplashEndSeconds - SplashHoldUntilSeconds));
                _splashText.Opacity = opacity;
            }
            if (t >= SplashEndSeconds) FinishSplash();
        }

        /// <summary>스플래시를 완전히 걷고(검은 화면도 남기지 않는다) 완료 콜백을 한 번 부른다.</summary>
        private void FinishSplash()
        {
            if (_splashTimer != null)
            {
                try { _splashTimer.Stop(); } catch { }
                _splashTimer = null;
            }
            if (_splashLayer != null)
            {
                try
                {
                    if (_splashText != null) _splashText.Opacity = 0;
                    var host = _splashLayer.Parent as Panel;
                    if (host != null) host.Children.Remove(_splashLayer);
                }
                catch { }
            }
            _splashLayer = null;
            _splashText = null;
            _splashClock = null;
            if (!_splashActive) return;      // 이미 끝났으면 콜백을 두 번 부르지 않는다
            _splashActive = false;
            Action done = _splashDone;
            _splashDone = null;
            if (done != null) done();
        }
    }
}
