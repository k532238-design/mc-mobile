using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MarvelChampionsPC.Ui
{
    /// <summary>스크롤바 없이 좌클릭 드래그로 좌우 스크롤.</summary>
    public static class DragScroll
    {
        public static void Attach(ScrollViewer sv)
        {
            if (sv == null) return;
            Point start = new Point();
            Point last = new Point();
            bool dragging = false;

            sv.PreviewMouseLeftButtonDown += (s, e) =>
            {
                start = e.GetPosition(sv);
                last = start;
                dragging = false;
            };
            sv.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed) return;
                Point p = e.GetPosition(sv);
                if (!dragging && Math.Abs(p.X - start.X) > 9)
                {
                    dragging = true;
                    sv.CaptureMouse();
                    sv.Cursor = Cursors.SizeWE;
                }
                if (!dragging) return;
                double dx = p.X - last.X;
                last = p;
                sv.ScrollToHorizontalOffset(Math.Max(0, sv.HorizontalOffset - dx));
                e.Handled = true;
            };
            sv.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (!dragging) return;
                dragging = false;
                sv.ReleaseMouseCapture();
                sv.Cursor = Cursors.Arrow;
                e.Handled = true;      // 드래그였으면 카드 클릭으로 이어지지 않게
            };
            sv.LostMouseCapture += (s, e) =>
            {
                dragging = false;
                sv.Cursor = Cursors.Arrow;
            };
        }
    }

    /// <summary>
    /// v1.8.4 — 버려지는 카드 컨트롤을 시각 트리에서 떼기 전에 뒷정리한다.
    /// WPF 는 무한 반복(RepeatBehavior.Forever) 애니메이션 시계를 개체가 사라진 뒤에도 계속 굴리기 때문에,
    /// Refresh 마다 카드를 새로 만들면 시계·렌더 표면이 쌓여 플레이가 길어질수록 느려진다.
    /// </summary>
    public static class UiTree
    {
        /// <summary>패널을 비우기 전에 자식 카드들의 애니메이션·이벤트를 모두 끊는다.</summary>
        public static void Clear(Panel panel)
        {
            if (panel == null) return;
            Release(panel);
            panel.Children.Clear();
        }

        /// <summary>한 개체와 그 자손에 붙은 애니메이션을 정지하고 이벤트 연결을 놓는다.</summary>
        public static void Release(DependencyObject root)
        {
            if (root == null) return;
            try
            {
                CardView cv = root as CardView;
                if (cv != null) cv.Detach();
                int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
                for (int i = 0; i < n; i++)
                    Release(System.Windows.Media.VisualTreeHelper.GetChild(root, i));
            }
            catch { }   // 비주얼이 아닌 개체·이미 끊긴 트리 — 그냥 넘어간다
        }
    }

    /// <summary>이미지 도구 — 흑백(멀리건 선택) 등.</summary>
    public static class ImageTools
    {
        private static readonly Dictionary<string, BitmapSource> GrayCache = new Dictionary<string, BitmapSource>();

        /// <summary>캐시가 무한정 커지지 않게 두는 상한 — 넘으면 비운다(다시 만들면 그만).</summary>
        private const int GrayCacheLimit = 400;

        public static BitmapSource Gray(BitmapSource src)
        {
            return Gray(src, null);
        }

        /// <summary>
        /// 흑백 변환. key 가 있으면 그 키로 캐시한다 — 예전에는 개체 해시코드를 키로 써서,
        /// 갱신마다 새로 만들어지는 카드 조각마다 항목이 하나씩 늘어나는 누수가 있었다(v1.8.4).
        /// key 가 없으면 캐시하지 않는다(일회용 개체를 영원히 붙잡지 않는다).
        /// </summary>
        public static BitmapSource Gray(BitmapSource src, string key)
        {
            if (src == null) return null;
            bool cache = !string.IsNullOrEmpty(key);
            if (cache)
            {
                BitmapSource hit;
                if (GrayCache.TryGetValue(key, out hit)) return hit;
            }
            try
            {
                var conv = new FormatConvertedBitmap();
                conv.BeginInit();
                conv.Source = src;
                conv.DestinationFormat = PixelFormats.Gray8;
                conv.EndInit();
                conv.Freeze();
                if (cache)
                {
                    if (GrayCache.Count >= GrayCacheLimit) GrayCache.Clear();
                    GrayCache[key] = conv;
                }
                return conv;
            }
            catch { return src; }
        }
    }
}
