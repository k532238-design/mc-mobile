using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// v1.9.5 — 확정 에셋(preview_assets) 로더.
    /// 실행 파일 옆 Assets/Ui 아래에 복사된 PNG 만 읽는다(없으면 null → 호출부가 색만으로 그린다).
    /// </summary>
    public static class UiAssets
    {
        private static readonly Dictionary<string, BitmapImage> Cache = new Dictionary<string, BitmapImage>();

        /// <summary>Assets/Ui 절대 경로.</summary>
        public static string Root
        {
            get { return Path.Combine(AppContext.BaseDirectory, "Assets", "Ui"); }
        }

        public static BitmapImage Load(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return null;
            BitmapImage hit;
            if (Cache.TryGetValue(rel, out hit)) return hit;
            BitmapImage bmp = null;
            try
            {
                string path = Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(path))
                {
                    bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path);
                    bmp.EndInit();
                    bmp.Freeze();
                }
            }
            catch { bmp = null; }
            Cache[rel] = bmp;
            return bmp;
        }

        /// <summary>정사각 이미지(토큰·심볼·자원) — 없으면 null.</summary>
        public static Image Icon(string rel, double size)
        {
            BitmapImage bmp = Load(rel);
            if (bmp == null) return null;
            var img = new Image
            {
                Source = bmp,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        /// <summary>9-슬라이스로 늘어나도 모서리가 찌그러지지 않는 패널 배경.</summary>
        public static Grid NineSlice(BitmapSource src, double slice, double scale)
        {
            var g = new Grid { IsHitTestVisible = false };
            if (src == null || src.PixelWidth < 3 || src.PixelHeight < 3) return g;

            int W = src.PixelWidth, H = src.PixelHeight;
            double s = Math.Max(2, slice);
            int sx = (int)Math.Round(s * Math.Max(1, scale));
            int sy = sx;
            if (sx * 2 >= W) { sx = Math.Max(1, W / 3); s = sx / Math.Max(1, scale); }
            if (sy * 2 >= H) { sy = Math.Max(1, H / 3); s = Math.Min(s, sy / Math.Max(1, scale)); }

            for (int i = 0; i < 3; i++)
                g.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = i == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(s)
                });
            for (int j = 0; j < 3; j++)
                g.RowDefinitions.Add(new RowDefinition
                {
                    Height = j == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(s)
                });

            int[] xs = { 0, sx, W - sx };
            int[] ws = { sx, W - 2 * sx, sx };
            int[] ys = { 0, sy, H - sy };
            int[] hs = { sy, H - 2 * sy, sy };
            for (int j = 0; j < 3; j++)
            {
                for (int i = 0; i < 3; i++)
                {
                    var rect = new Int32Rect(xs[i], ys[j], Math.Max(1, ws[i]), Math.Max(1, hs[j]));
                    BitmapSource part;
                    try
                    {
                        var crop = new CroppedBitmap(src, rect);
                        crop.Freeze();
                        part = crop;
                    }
                    catch { continue; }
                    var img = new Image
                    {
                        Source = part,
                        Stretch = Stretch.Fill,
                        SnapsToDevicePixels = true,
                        IsHitTestVisible = false
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Grid.SetRow(img, j);
                    Grid.SetColumn(img, i);
                    g.Children.Add(img);
                }
            }
            return g;
        }

        /// <summary>패널 PNG(1540 기준 3배수)를 9-슬라이스 배경으로 깔고 그 위에 내용을 얹는다.</summary>
        public static Grid Panel(string asset, double slice, double scale, Thickness padding, UIElement content)
        {
            var g = new Grid { ClipToBounds = false };
            BitmapSource bmp = Load(asset);
            if (bmp != null) g.Children.Add(NineSlice(bmp, slice, scale));
            var host = new Border { Padding = padding, Child = content };
            g.Children.Add(host);
            return g;
        }
    }

    /// <summary>
    /// v1.9.6 — 타이틀 이후 모든 메뉴 화면의 공통 틀.
    ///   · 배경: 확정 screen_bg
    ///   · 상단 바: top_bar 9-슬라이스(높이 58) — 아래 본문 창들의 양끝과 정확히 같은 폭
    ///   · 패널: board_panel 9-슬라이스 — 45° 대각선이 끝난 안쪽부터 내용이 들어간다
    ///   · 뒤로 가기: 어느 화면이든 BACK 하나로 통일
    /// </summary>
    public static class MenuChrome
    {
        /// <summary>상단 바 높이 — top_bar.png(4620x174)를 3배수로 그린 값과 같다.</summary>
        public const double TopBarH = 58;

        /// <summary>모따기 대각선(표시 27px)이 완전히 끝난 뒤 내용이 시작되는 안쪽 여백.</summary>
        public static readonly Thickness PanelPad = new Thickness(34, 32, 34, 26);

        /// <summary>화면 배경(screen_bg)을 레이어 가득 깐다.</summary>
        public static void AddBackground(Grid layer)
        {
            if (layer == null) return;
            BitmapImage bmp = UiAssets.Load("bg/screen_bg.png");
            if (bmp == null) return;
            var img = new Image
            {
                Source = bmp,
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            layer.Children.Add(img);
        }

        /// <summary>
        /// 상단 바 — top_bar 9-슬라이스를 깔고 왼쪽에 제목, 오른쪽에 버튼들을 둔다.
        /// 제목·버튼은 대각선이 끝난 안쪽(좌우 22px)부터 들어간다.
        /// </summary>
        public static Grid TopBar(string title, Brush accent, params UIElement[] right)
        {
            var bar = new Grid { Height = TopBarH, ClipToBounds = false };
            BitmapSource art = UiAssets.Load("panels/top_bar.png");
            if (art != null) bar.Children.Add(UiAssets.NineSlice(art, 18, 3));

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock t = Theme.Txt(title ?? "", 25, accent ?? Theme.Gold, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(22, 0, 0, 0);
            row.Children.Add(t);

            var rightRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 22, 0)
            };
            if (right != null)
            {
                foreach (UIElement e in right)
                {
                    if (e == null) continue;
                    rightRow.Children.Add(e);
                }
            }
            Grid.SetColumn(rightRow, 1);
            row.Children.Add(rightRow);
            bar.Children.Add(row);
            return bar;
        }

        /// <summary>
        /// board_panel 9-슬라이스 패널 — content 는 대각선 안쪽(PanelPad)부터 들어간다.
        /// margin 으로 창 사이 간격을 준다.
        /// </summary>
        public static Grid Panel(UIElement content, Thickness? margin = null, Thickness? pad = null)
        {
            var g = new Grid { Margin = margin ?? new Thickness(0) };
            BitmapSource art = UiAssets.Load("panels/board_panel.png");
            if (art != null)
            {
                // 배경 9-슬라이스는 패널 크기를 정하면 안 된다. board_panel 원본이
                // 3594×1974 라, Grid 자식으로 그냥 넣으면 가운데 조각의 원하는 높이가
                // 그대로 패널 높이가 돼 옵션 창처럼 내용보다 훨씬 길게 늘어난다.
                // Canvas 안에 넣어 측정에서 빼고, 실제 패널 크기에만 맞춰 늘린다.
                var bgHost = new Canvas { IsHitTestVisible = false };
                Grid slice = UiAssets.NineSlice(art, 30, 3);
                slice.SetBinding(FrameworkElement.WidthProperty,
                    new Binding("ActualWidth") { Source = bgHost });
                slice.SetBinding(FrameworkElement.HeightProperty,
                    new Binding("ActualHeight") { Source = bgHost });
                bgHost.Children.Add(slice);
                g.Children.Add(bgHost);
            }
            g.Children.Add(new Border { Padding = pad ?? PanelPad, Child = content });
            return g;
        }

        /// <summary>뒤로 가기 — 타이틀 이후 화면은 모두 이 BACK 버튼 하나로 돌아간다.</summary>
        /// <param name="accent">테두리 강조색(없으면 회색). v1.9.7 — 덱 빌더처럼 눈에 띄여야 하는 곳에 색을 준다.</param>
        /// <param name="strong">테두리를 굵게 + 바깥 광택으로 강조.</param>
        public static Border Back(Action onClick, Brush accent = null, bool strong = false)
        {
            Border b = Theme.Button("BACK", onClick, accent ?? Theme.Line, 14);
            b.MinWidth = 104;
            b.Padding = new Thickness(20, 8, 20, 8);
            b.Margin = new Thickness(0);
            if (strong)
            {
                b.BorderThickness = new Thickness(2.6);
                b.Effect = Theme.Glow(accent ?? Theme.Gold, 16, 0.45);
            }
            return b;
        }

        /// <summary>상단 바 오른쪽 버튼 한 칸 — BACK → (기능 버튼들) 순서로 붙인다.</summary>
        public static Border BarButton(string text, Action onClick, Brush accent, bool strong = false)
        {
            Border b = Theme.Button(text, onClick, accent, 14);
            b.MinWidth = 96;
            b.Padding = new Thickness(18, 8, 18, 8);
            b.Margin = new Thickness(8, 0, 0, 0);
            if (strong)
            {
                b.BorderThickness = new Thickness(2.6);
                b.Effect = Theme.Glow(accent, 16, 0.45);
            }
            return b;
        }
    }

    /// <summary>
    /// v1.9.5 — 8각 모따기 버튼.
    /// 확정 버튼 시트(preview_assets/buttons/btn_*.svg)와 같은 도형·색을 코드로 그린다:
    ///   · 모서리 대각선은 CHAMFER(9) 로 고정 — 버튼이 가로로 길어져도 45° 가 유지된다.
    ///   · 글자는 이미지가 아니라 Pretendard TextBlock 을 Child 로 얹는다.
    /// Border 를 상속해 기존 호출부(Background·BorderBrush·Padding·Child·CornerRadius)를 그대로 쓴다.
    /// </summary>
    public sealed class ChamferButton : Border
    {
        private const double Chamfer = 9.0;

        public ChamferButton()
        {
            Background = Theme.PanelBg2;
            BorderBrush = Theme.Line;
            BorderThickness = new Thickness(2);
            SnapsToDevicePixels = true;

            // v1.9.9 — 버튼을 누르는 순간의 짧은 클릭음.
            //   누를 수 있는 버튼만(Cursor=Hand) 낸다 — 보드 칸 테두리처럼 ChamferButton 을
            //   그릇으로만 쓰는 곳에서는 울리지 않는다. 호출부가 따로 Click 을 요청해도
            //   Audio 가 60ms 안의 중복을 막아 한 번만 들린다.
            PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (Cursor == Cursors.Hand) Audio.Play(SoundKind.Click);
            };
        }

        private static Geometry Shape(double w, double h, double c)
        {
            double cc = Math.Max(1.5, Math.Min(c, Math.Min(w, h) / 2.0));
            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(cc, 0), true, true);
                ctx.LineTo(new Point(w - cc, 0), true, false);
                ctx.LineTo(new Point(w, cc), true, false);
                ctx.LineTo(new Point(w, h - cc), true, false);
                ctx.LineTo(new Point(w - cc, h), true, false);
                ctx.LineTo(new Point(cc, h), true, false);
                ctx.LineTo(new Point(0, h - cc), true, false);
                ctx.LineTo(new Point(0, cc), true, false);
            }
            geo.Freeze();
            return geo;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (w < 2 || h < 2) { base.OnRender(dc); return; }

            double sw = Math.Max(1.2, Math.Min(BorderThickness.Left, Math.Min(w, h) / 6.0));
            double pad = sw / 2.0 + 1.6;                 // 바깥 검은 선이 잘리지 않게 안쪽으로
            double c = Math.Max(2.0, (CornerRadius.TopLeft > 0 ? CornerRadius.TopLeft : Chamfer));
            Geometry geo = Shape(Math.Max(2, w - 2 * pad), Math.Max(2, h - 2 * pad), c - pad * 0.4);

            dc.PushTransform(new TranslateTransform(pad, pad));

            Brush fill = Background ?? Brushes.Transparent;
            dc.DrawGeometry(fill, null, geo);

            // 확정 버튼 시트의 은은한 위→아래 그라데이션(채움 0.22 → 0.07).
            var accent = BorderBrush as SolidColorBrush;
            if (accent != null && accent.Color.A > 0)
            {
                Color c1 = Color.FromArgb(56, accent.Color.R, accent.Color.G, accent.Color.B);
                Color c2 = Color.FromArgb(18, accent.Color.R, accent.Color.G, accent.Color.B);
                var g = new LinearGradientBrush(c1, c2, 90);
                g.Freeze();
                dc.DrawGeometry(g, null, geo);
            }

            // 시트와 같은 2중 선 — 굵은 검은 외곽선 위에 강조색 선.
            var blackPen = new Pen(Brushes.Black, sw + 2.0);
            blackPen.Freeze();
            dc.DrawGeometry(null, blackPen, geo);

            if (accent != null)
            {
                var pen = new Pen(accent, sw);
                pen.Freeze();
                dc.DrawGeometry(null, pen, geo);
            }

            dc.Pop();
        }
    }

    /// <summary>
    /// v1.9.5 — 확정 게이지(체력·방어막·위협)를 비율에 맞춰 그리는 바.
    /// preview_assets/bars/*.svg 와 같은 도형(모서리 대각선 = 높이/2)·색·광택을 코드로 재현한다.
    /// 이미지에 채움 비율이 박혀 있어 그대로는 쓸 수 없어, 같은 스펙을 벡터로 매번 그린다.
    /// </summary>
    public sealed class GaugeBar : FrameworkElement
    {
        public double Ratio = 1.0;
        public Color Fill = Color.FromRgb(0xD8, 0x40, 0x4A);
        public double StrokeWidth = 0;   // 0 이면 높이에 맞춰 자동

        private static Color Scale(Color c, double k)
        {
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, c.R * k)),
                (byte)Math.Max(0, Math.Min(255, c.G * k)),
                (byte)Math.Max(0, Math.Min(255, c.B * k)));
        }

        private static Geometry Shape(double w, double h, double c)
        {
            double cc = Math.Max(1.0, Math.Min(c, Math.Min(w, h) / 2.0));
            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(cc, 0), true, true);
                ctx.LineTo(new Point(w - cc, 0), true, false);
                ctx.LineTo(new Point(w, cc), true, false);
                ctx.LineTo(new Point(w, h - cc), true, false);
                ctx.LineTo(new Point(w - cc, h), true, false);
                ctx.LineTo(new Point(cc, h), true, false);
                ctx.LineTo(new Point(0, h - cc), true, false);
                ctx.LineTo(new Point(0, cc), true, false);
            }
            geo.Freeze();
            return geo;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (w < 3 || h < 3) return;

            double sw = StrokeWidth > 0 ? StrokeWidth : Math.Max(1.6, Math.Min(3.2, h * 0.12));
            double iw = w - sw, ih = h - sw;
            double c = ih / 2.0;
            Geometry geo = Shape(iw, ih, c);

            Brush track = new SolidColorBrush(Scale(Fill, 0.30));
            dc.DrawGeometry(track, null, geo);

            double r = Math.Max(0, Math.Min(1, Ratio));
            double fw = iw * r;
            if (fw > 0.4)
            {
                // v1.9.7 — 채움 하이라이트/음영도 '막대 모양(모따기 8각)' 안으로 자른다.
                // (사각형 클립만 걸었을 때는 왼쪽 위 모따기 바깥에 흰 반투명 삼각형이 남아 회색 삼각형처럼 보였다.)
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, fw, ih)));
                dc.PushClip(geo);
                var grad = new LinearGradientBrush(Fill, Scale(Fill, 0.86), 90);
                grad.Freeze();
                dc.DrawGeometry(grad, null, geo);
                var hi = new SolidColorBrush(Color.FromArgb(115, 255, 255, 255));
                hi.Freeze();
                dc.DrawRectangle(hi, null, new Rect(0, 0, fw, Math.Max(1.5, ih * 0.30)));
                var lo = new SolidColorBrush(Color.FromArgb(64, 0, 0, 0));
                lo.Freeze();
                dc.DrawRectangle(lo, null, new Rect(0, ih - Math.Max(1.5, ih * 0.22), fw, Math.Max(1.5, ih * 0.22)));
                dc.Pop();
                dc.Pop();
            }

            var rim = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
            rim.Freeze();
            var inPen = new Pen(rim, 1);
            inPen.Freeze();
            dc.DrawGeometry(null, inPen, geo);

            var black = new Pen(Brushes.Black, sw);
            black.Freeze();
            dc.DrawGeometry(null, black, geo);
        }
    }
}
