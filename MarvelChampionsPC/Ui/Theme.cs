using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Shapes;

namespace MarvelChampionsPC.Ui
{
    /// <summary>색/폰트/공용 컨트롤 모음.</summary>
    public static class Theme
    {
        /// <summary>
        /// v1.9.5 — 전체 UI 폰트는 Pretendard.
        /// 실행 파일 옆 Assets/Fonts/Pretendard-*.ttf 를 파일 URI 로 직접 읽는다(설치 불필요).
        /// 파일이 없으면(구버전 폴더에 덮어쓰기만 한 경우) 맑은 고딕으로 물러난다.
        /// </summary>
        public static readonly FontFamily Font = LoadPretendard();
        public static readonly FontFamily NumFont = Font;

        private static FontFamily LoadPretendard()
        {
            try
            {
                string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");
                if (File.Exists(System.IO.Path.Combine(dir, "Pretendard-Regular.ttf")))
                {
                    var uri = new Uri(dir + System.IO.Path.DirectorySeparatorChar);
                    return new FontFamily(uri, "./#Pretendard");
                }
            }
            catch { }
            return new FontFamily("Malgun Gothic, Segoe UI, Arial");
        }

        public static readonly Brush Bg = Hex("#0E1016");
        public static readonly Brush PanelBg = Hex("#171A23");
        public static readonly Brush PanelBg2 = Hex("#1E2230");
        public static readonly Brush Line = Hex("#2C3242");
        public static readonly Brush Text = Hex("#E8EBF2");
        public static readonly Brush Dim = Hex("#98A0B3");
        public static readonly Brush Gold = Hex("#F2C14E");
        public static readonly Brush Blue = Hex("#4EA3F2");
        public static readonly Brush Red = Hex("#E2545C");
        public static readonly Brush Green = Hex("#57BE8C");
        public static readonly Brush Purple = Hex("#A57BE0");
        public static readonly Brush Justice = Hex("#E9C349");
        /// <summary>v3.16.3 — 'Pool 성향(분홍) 테두리·탭 색.</summary>
        public static readonly Brush Pool = Hex("#E86FA6");
        public static readonly Brush Encounter = Hex("#B06BD6");
        /// <summary>방어막(피해 방지) 파란색.</summary>
        public static readonly Brush Shield = Hex("#3FA9F5");
        /// <summary>자원 2개를 주는 카드 하이라이트(하늘색).</summary>
        public static readonly Brush Sky = Hex("#7FD8FF");
        /// <summary>선택 대상 하이라이트.</summary>
        public static readonly Brush Target = Hex("#FFD24A");
        public static readonly Brush Ink = Hex("#0B0D12");

        // v1.9.5 — 확정 게이지 시트(preview_assets/bars)의 색.
        /// <summary>체력바 빨강.</summary>
        public static readonly Brush HealthBar = Hex("#D8404A");
        /// <summary>방어막바 파랑.</summary>
        public static readonly Brush ShieldBar = Hex("#2C7BE5");
        /// <summary>음모 위협바 주황.</summary>
        public static readonly Brush ThreatBar = Hex("#ED8A2C");
        /// <summary>버튼 기본 채움(확정 버튼 시트 #0F121A).</summary>
        public static readonly Brush ButtonBg = Hex("#0F121A");

        public static Color ColorOf(Brush brush)
        {
            var sc = brush as SolidColorBrush;
            return sc != null ? sc.Color : Colors.White;
        }

        public static Brush Hex(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Alpha(Brush brush, double a)
        {
            var sc = brush as SolidColorBrush;
            Color c = sc != null ? sc.Color : Colors.White;
            var b = new SolidColorBrush(Color.FromArgb((byte)(Math.Max(0, Math.Min(1, a)) * 255), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        /// <summary>
        /// v1.9.9 — 테두리를 세로 가운데(0.5)에서 딱 잘라 두 색으로 나누는 브러시.
        /// 성향이 두 개인 덱(스파이더우먼)의 카드·타일 테두리에 쓴다.
        /// Border 는 테두리를 요소 전체 크기에 브러시로 칠하므로, 이 브러시를 그대로 넣으면
        /// 왼쪽 절반은 첫 성향 색, 오른쪽 절반은 두 번째 성향 색이 된다.
        /// </summary>
        public static Brush Split2(Brush left, Brush right)
        {
            Color a = ColorOf(left);
            Color b = ColorOf(right);
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            g.GradientStops.Add(new GradientStop(a, 0.0));
            g.GradientStops.Add(new GradientStop(a, 0.5));      // 0.5 지점에서 즉시 바뀐다(하드 스톱)
            g.GradientStops.Add(new GradientStop(b, 0.5));
            g.GradientStops.Add(new GradientStop(b, 1.0));
            g.Freeze();
            return g;
        }

        public static SolidColorBrush Alpha(Color c, double a)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(Math.Max(0, Math.Min(1, a)) * 255), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        public static TextBlock Txt(string text, double size, Brush fg = null, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = Font,
                FontSize = size,
                Foreground = fg ?? Text,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        /// <summary>숫자용(자간이 고른) 텍스트.</summary>
        public static TextBlock Num(string text, double size, Brush fg = null, bool bold = true)
        {
            var t = Txt(text, size, fg, bold);
            t.FontFamily = NumFont;
            return t;
        }

        // 버튼 크기 기준(2026-12-23 전수 통일) — 창·메뉴 글자 버튼은 두 단계만 쓴다.
        //   작은 버튼 Button: 글자 13 · 여백 12,7 · 오른쪽 간격 8 (높이 약 34)
        //   창 액션 BigButton: 글자 17 · 여백 22,13 · 최소 높이 50 · 간격 8
        // 호출부에서 글자 크기·여백을 따로 덮어쓰지 않는다. 너비(MinWidth)만 창에 맞춘다.
        // 예외: 타이틀 메뉴·다음/게임 시작(전용 디자인), 상단 바(14), 필터 칩·탭(밀집 배치),
        // 카드 모양 선택·아이콘 버튼·보드 HUD.
        /// <summary>
        /// v1.9.5 — 8각 모따기 버튼(글자는 Pretendard TextBlock, 모서리 45° 고정).
        /// 테두리 색이 곧 강조색이다. 가로로 길어져도 대각선 길이는 그대로다.
        /// </summary>
        public static Border Button(string text, Action onClick, Brush accent = null, double fontSize = 13)
        {
            accent = accent ?? Line;
            var label = Txt(text, fontSize, Text, true);
            label.TextAlignment = TextAlignment.Center;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var b = new ChamferButton
            {
                Background = ButtonBg,
                BorderBrush = accent,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 7, 12, 7),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                Child = label,
                Tag = onClick
            };
            b.MouseEnter += (s, e) => { if (b.IsEnabled) b.Background = Alpha(accent, 0.22); };
            b.MouseLeave += (s, e) => { if (b.IsEnabled) b.Background = ButtonBg; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                if (!b.IsEnabled) return;
                // 버튼 클릭은 여기서 끝낸다 — 부모(모달·보드)로 번지면 선택지를
                // 고른 클릭이 다음 대상 선택을 취소하는 쪽으로 새어 나갈 수 있다
                // (2026-12-21 눈에 띄지 않기 남은 제거량 제보).
                e.Handled = true;
                Action a = b.Tag as Action;
                if (a != null) a();
            };
            return b;
        }

        /// <summary>메뉴·선택 화면용 큰 버튼(인게임 제외) — 글씨와 여백을 키운다.</summary>
        public static Border BigButton(string text, Action onClick, Brush accent = null, double fontSize = 17)
        {
            var b = Button(text, onClick, accent, fontSize);
            b.Padding = new Thickness(22, 13, 22, 13);
            b.CornerRadius = new CornerRadius(10);
            b.MinHeight = 50;
            var label = b.Child as TextBlock;
            if (label != null)
            {
                label.TextAlignment = TextAlignment.Center;
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.VerticalAlignment = VerticalAlignment.Center;
            }
            return b;
        }

        public static void Enable(Border button, bool enabled)
        {
            if (button == null) return;
            button.IsEnabled = enabled;
            button.Opacity = enabled ? 1.0 : 0.38;
            button.Cursor = enabled ? Cursors.Hand : Cursors.Arrow;
            if (enabled) button.Background = ButtonBg;
        }

        public static Border Pill(string text, Brush fg, double size = 11)
        {
            var t = Txt(text, size, fg, true);
            return new Border
            {
                Background = Alpha(fg, 0.18),
                BorderBrush = Alpha(fg, 0.55),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 4, 0),
                Child = t,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static Border Panel(UIElement child, Brush border = null, double radius = 12)
        {
            return new Border
            {
                Background = PanelBg,
                BorderBrush = border ?? Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Child = child
            };
        }

        public static DropShadowEffect Glow(Brush color, double blur = 18, double opacity = 0.55)
        {
            var e = new DropShadowEffect
            {
                Color = ((SolidColorBrush)color).Color,
                BlurRadius = blur,
                ShadowDepth = 0,
                Opacity = opacity
            };
            // 변하지 않는 효과는 얼려 둔다 — WPF 가 변경 추적·복사를 하지 않아 프레임 비용이 준다(v1.8.4).
            try { e.Freeze(); } catch { }
            return e;
        }

        /// <summary>체력/위협/방어막 공용 게이지 바 — 확정 게이지 시트와 같은 도형·색.</summary>
        public static Grid Bar(double width, double height, double ratio, Brush fill, string text, Brush textFg, double radius = 9)
        {
            var g = new Grid { Width = width, Height = height };
            g.Children.Add(new GaugeBar { Ratio = ratio, Fill = ColorOf(fill) });
            if (!string.IsNullOrEmpty(text))
            {
                var t = Num(text, Math.Max(9, height * 0.66), textFg ?? Brushes.White, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.TextAlignment = TextAlignment.Center;
                t.VerticalAlignment = VerticalAlignment.Center;
                t.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 3, ShadowDepth = 0, Opacity = 0.9 };
                g.Children.Add(t);
            }
            return g;
        }

        /// <summary>폭에 맞춰 늘어나는 게이지 바(빌런 체력 + 방어막).</summary>
        public static Grid BarStretch(double height, double fillRatio, double shieldRatio, Brush fill, Brush shield, string text, double radius = 10)
        {
            var g = new Grid { Height = height, HorizontalAlignment = HorizontalAlignment.Stretch };
            double f = Math.Max(0, Math.Min(1, fillRatio));
            double s = Math.Max(0, Math.Min(1, shieldRatio));

            if (s > 0.001)
            {
                var cols = new Grid();
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1 - s), GridUnitType.Star) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, s), GridUnitType.Star) });
                var hp = new GaugeBar { Ratio = f, Fill = ColorOf(fill) };
                var sb = new GaugeBar { Ratio = 1, Fill = ColorOf(shield) };
                Grid.SetColumn(hp, 0);
                Grid.SetColumn(sb, 2);
                cols.Children.Add(hp);
                cols.Children.Add(sb);
                g.Children.Add(cols);
            }
            else
            {
                g.Children.Add(new GaugeBar { Ratio = f, Fill = ColorOf(fill) });
            }

            if (!string.IsNullOrEmpty(text))
            {
                var t = Num(text, Math.Max(12, height * 0.60), Brushes.White, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                t.TextAlignment = TextAlignment.Center;
                t.VerticalAlignment = VerticalAlignment.Center;
                t.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 0, Opacity = 0.9 };
                g.Children.Add(t);
            }
            return g;
        }

        // ────────────────────────────────────────── 아이콘/툴팁

        private static Geometry Geo(string data)
        {
            var g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        private static readonly Geometry StunGeo = Geo("M50,4 L60,36 L92,46 L60,56 L50,90 L40,56 L8,46 L40,36 Z");
        private static readonly Geometry ToughGeo = Geo("M50,6 L88,22 L88,52 C88,74 70,90 50,96 C30,90 12,74 12,52 L12,22 Z");
        private static readonly Geometry ConfuseGeo = Geo("M50,10 A40,40 0 1 0 50,90 A30,30 0 1 1 50,30 A20,20 0 1 0 50,70 A10,10 0 1 1 50,50");
        private static readonly Geometry CounterGeo = Geo("M50,8 L86,50 L50,92 L14,50 Z");
        private static readonly Geometry WebGeo = Geo("M50,8 A42,42 0 1 0 50,92 A42,42 0 1 0 50,8 M8,50 L92,50 M20,22 L80,78 M80,22 L20,78 M50,8 L50,92 M30,12 L30,88 M70,12 L70,88");
        private static readonly Geometry StarGeo = Geo("M50,6 L61,39 L95,39 L67,59 L78,92 L50,72 L22,92 L33,59 L5,39 L39,39 Z");

        /// <summary>상태이상 아이콘(기절·혼란·강인함 등)을 그린다.</summary>
        public static UIElement StatusIcon(string kind, double size, Brush color)
        {
            var host = new Grid { Width = size, Height = size, IsHitTestVisible = false };
            Geometry geo;
            bool strokeOnly = false;
            switch (kind)
            {
                case "stun": geo = StunGeo; break;
                case "confuse": geo = ConfuseGeo; strokeOnly = true; break;
                case "tough": geo = ToughGeo; break;
                case "counter": geo = CounterGeo; break;
                case "web": geo = WebGeo; strokeOnly = true; break;
                case "star": geo = StarGeo; break;
                default: geo = CounterGeo; break;
            }
            var shape = new System.Windows.Shapes.Path
            {
                Data = geo,
                Stretch = Stretch.Uniform,
                Width = size * 0.74,
                Height = size * 0.74,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = strokeOnly ? Brushes.Transparent : color,
                Stroke = color,
                StrokeThickness = strokeOnly ? 8 : 0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = true
            };
            host.Children.Add(shape);
            return host;
        }

        /// <summary>
        /// v1.9.7 — 쓰레기통 아이콘(벡터). 뚜껑·몸통·세로선 2개만 그린 깔끔한 심볼.
        /// 덱 삭제 버튼이 '×' 글자 대신 이것을 쓴다.
        /// </summary>
        public static UIElement TrashIcon(double size, Brush color)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geo("M3.2,5.2 H16.8 M7.8,5.2 V2.6 H12.2 V5.2 M4.8,5.2 L5.8,18 H14.2 L15.2,5.2 M8.2,8 V15 M11.8,8 V15"),
                Stroke = color,
                StrokeThickness = 1.7,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            var host = new Grid { Width = size, Height = size, IsHitTestVisible = false };
            host.Children.Add(path);
            return host;
        }

        /// <summary>두 줄짜리 테마 툴팁(제목 + 설명).</summary>
        public static ToolTip Tip(string title, string desc, Brush accent = null)
        {
            var sp = new StackPanel();
            sp.Children.Add(Txt(title, 12.5, accent ?? Gold, true));
            if (!string.IsNullOrEmpty(desc))
            {
                var d = Txt(desc, 11.5, Text);
                d.Margin = new Thickness(0, 3, 0, 0);
                d.MaxWidth = 240;
                sp.Children.Add(d);
            }
            var tip = new ToolTip
            {
                Content = sp,
                Background = Alpha(PanelBg, 0.98),
                BorderBrush = accent ?? Line,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 7, 9, 7),
                FontFamily = Font,
                HasDropShadow = true
            };
            return tip;
        }
    }
}
