using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>카드 그림을 어떻게 잘라 보여 줄지.</summary>
    public enum CardCrop
    {
        /// <summary>원본 전체.</summary>
        Full,
        /// <summary>핸드용 — 일러스트(이름·스탯 포함) 아래 효과칸을 잘라내고 맨 아래 자원 아이콘 줄만 붙인다.</summary>
        Hand,
        /// <summary>음모용 — 플레이버/하단을 잘라내고 제목과 효과 영역만.</summary>
        Scheme,
        /// <summary>타이트 — 체력이 없는 카드(업그레이드·서포트·장착·모듈러·부스트)용. 일러스트와 이름만.</summary>
        Tight,
        /// <summary>빌런용 — 하단 특성 글자 바로 밑에서 자른다(효과문은 확대해서 본다).</summary>
        Villain
    }

    public enum HighlightKind { None, Payable, Double, Selected, Target, Interrupt }

    /// <summary>카드 한 장을 그리는 컨트롤 (이미지 + 게이지 + 상태 토큰 + 애니메이션).</summary>
    public sealed class CardView : Border
    {
        private static readonly Dictionary<string, BitmapSource> ImageCache = new Dictionary<string, BitmapSource>();

        // 원본 카드 픽셀 기준 잘라낼 위치 (300x419 카드)
        // ArtEnd — 일러스트(이름 띠·좌측 스탯·우하단 체력 원)까지. 동료 체력이 잘리지 않게 조금 길게 잡는다.
        private const double ArtEnd = 276.0 / 419.0;
        private const double IconStart = 371.0 / 419.0;   // 맨 아래 자원 아이콘 줄 시작
        private const double SchemeEnd = 0.90;            // 음모: 제목+효과 영역까지만(하단 푸터 제외)
        private const double TightEnd = 0.585;            // 타이트: 일러스트(이름 띠 포함)까지만 — 효과칸은 자른다
        private const double VillainEnd = 0.616;          // 빌런: 하단 특성 글자 바로 밑
        // 소진 카드 투명도 — 0.58은 준비 상태와 차이가 적다는 지적(2026-12-17)으로 강화.
        // 모바일 theme.css 소진 밝기 0.42와 같은 수준으로 맞춘다.
        private const double ExhaustedOpacity = 0.38;

        public Card Card { get; private set; }
        public CardDef Def => Card != null ? Card.Def : null;
        public double CardWidth { get; private set; }
        public CardCrop Crop { get; private set; }

        /// <summary>확대를 카드 자신의 ScaleTransform 대신 최상위 레이어에서 처리한다(칸 경계에 잘리지 않도록).</summary>
        public bool OverlayZoom { get; set; }

        /// <summary>
        /// v3.15.2 — 카운터 토큰(아이콘 + 개수 배지)의 크기 배율. 기본 1.0.
        /// 빌런 아래 장착 카드 선반처럼 카드가 좁은 곳에서는 0.75 로 줄여 단다(상태 토큰·심벌은 그대로).
        /// </summary>
        public double CounterScale { get; set; } = 1.0;

        /// <summary>
        /// v1.9.9 — 테두리 색을 밖에서 지정한다(성향 색 · 이중 성향 분할 등).
        /// null 이면 예전처럼 카드 성향(Faction)으로 고른다.
        /// </summary>
        public Brush BorderBrushOverride { get; set; }

        /// <summary>카드 위 체력바(가운데 1/3).</summary>
        public bool ShowHpBar { get; set; }
        /// <summary>카드 위 위협바(가운데 0/7).</summary>
        public bool ShowThreatBar { get; set; }
        public int ThreatCur { get; set; }
        public int ThreatMax { get; set; }
        /// <summary>위협 임계치 표시 문구 — 동적 임계치일 때 "14 (11+3)" 처럼 보여 준다.</summary>
        public string ThreatMaxLabel { get; set; }
        /// <summary>최대치 없이 현재 위협만 보여 준다(부가 음모, v1.8.3).</summary>
        public bool ThreatCurrentOnly { get; set; }

        public event Action<CardView> Clicked;
        public event Action<CardView> RightClicked;
        public event Action<CardView> Hovered;
        public event Action<CardView> Unhovered;

        private readonly Grid _root;
        private readonly Panel _tokens;
        /// <summary>v1.9.10 — 가속·증폭·수렁·위기 심볼과 경호를 모아 그리는 카드 정중앙 묶음.</summary>
        private readonly StackPanel _center;
        private readonly WrapPanel _symbolRow;
        private readonly Grid _bars;
        private readonly Border _flash;
        private readonly Border _pulse;
        private readonly Border _glowEdge;
        private readonly ScaleTransform _scale = new ScaleTransform(1, 1);
        private readonly RotateTransform _tilt = new RotateTransform(0);
        private readonly TranslateTransform _lift = new TranslateTransform(0, 0);
        private readonly TranslateTransform _shift = new TranslateTransform();
        private UIElement _topOverlay;
        private bool _floating;
        private readonly List<Image> _imgs = new List<Image>();
        private readonly List<BitmapSource> _origSrc = new List<BitmapSource>();
        private readonly List<string> _imgKeys = new List<string>();
        private bool _gray;
        private Border _interruptBadge;
        private Border _defendBadge;

        public TranslateTransform Shift { get { return _shift; } }
        public TranslateTransform Lift { get { return _lift; } }
        public ScaleTransform ScaleT { get { return _scale; } }
        public RotateTransform TiltT { get { return _tilt; } }
        public Rect LastBounds { get; set; }

        public CardView(Card card, double width, bool showCost = false, bool showName = true, CardCrop crop = CardCrop.Full,
                        double counterScale = 1.0)
        {
            Card = card;
            CardWidth = width;
            Crop = crop;
            CounterScale = counterScale > 0 ? counterScale : 1.0;   // v3.15.2 — 카운터 토큰 배율

            double height = Width0(width, crop, card != null && card.Def != null ? card.Def.Code : null);
            Width = width;
            Height = height;

            CornerRadius = new CornerRadius(crop == CardCrop.Full ? 10 : 7);
            BorderThickness = new Thickness(2);
            BorderBrush = Accent();
            Background = Theme.PanelBg2;
            Cursor = Cursors.Hand;
            RenderTransformOrigin = new Point(0.5, 0.5);
            var group = new TransformGroup();
            group.Children.Add(_scale);
            group.Children.Add(_tilt);
            group.Children.Add(_lift);
            group.Children.Add(_shift);
            RenderTransform = group;
            SnapsToDevicePixels = true;

            _root = new Grid { ClipToBounds = true };
            Child = _root;

            BitmapSource bmp = LoadImage(card.Def.Code);
            if (bmp != null)
            {
                string code = card != null && card.Def != null ? card.Def.Code : null;
                if (crop == CardCrop.Hand)
                {
                    // 일러스트 + 하단 아이콘 줄만 이어 붙인다.
                    var parts = new Grid();
                    parts.RowDefinitions.Add(new RowDefinition { Height = new GridLength(width * ArtEnd * 419.0 / 300.0) });
                    parts.RowDefinitions.Add(new RowDefinition { Height = new GridLength(width * (1.0 - IconStart) * 419.0 / 300.0) });
                    var top = new Image { Source = Region(code, bmp, 0, ArtEnd), Stretch = Stretch.Fill };
                    RenderOptions.SetBitmapScalingMode(top, BitmapScalingMode.HighQuality);
                    Register(top, code, 0, ArtEnd);
                    parts.Children.Add(top);
                    var bottom = new Image { Source = Region(code, bmp, IconStart, 1.0), Stretch = Stretch.Fill };
                    RenderOptions.SetBitmapScalingMode(bottom, BitmapScalingMode.HighQuality);
                    Register(bottom, code, IconStart, 1.0);
                    Grid.SetRow(bottom, 1);
                    parts.Children.Add(bottom);
                    _root.Children.Add(parts);
                }
                else if (crop == CardCrop.Tight)
                {
                    var img = new Image { Source = Region(code, bmp, 0, TightEnd), Stretch = Stretch.Fill };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Register(img, code, 0, TightEnd);
                    _root.Children.Add(img);
                }
                else if (crop == CardCrop.Villain)
                {
                    var img = new Image { Source = Region(code, bmp, 0, VillainEnd), Stretch = Stretch.Fill };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Register(img, code, 0, VillainEnd);
                    _root.Children.Add(img);
                }
                else if (crop == CardCrop.Scheme)
                {
                    var img = new Image { Source = Region(code, bmp, 0, SchemeEnd), Stretch = Stretch.Fill };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Register(img, code, 0, SchemeEnd);
                    _root.Children.Add(img);
                }
                else
                {
                    var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    Register(img, code, 0, 1.0);
                    _root.Children.Add(img);
                }
            }
            else
            {
                var fallback = new StackPanel { Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
                fallback.Children.Add(Theme.Txt(card.Def.Ko, Math.Max(9, width * 0.11), Theme.Text, true));
                fallback.Children.Add(Theme.Txt(card.Def.TypeName, Math.Max(7, width * 0.07), Theme.Dim));
                fallback.Children.Add(new Border { Height = 6 });
                fallback.Children.Add(Theme.Txt(RichText.Plain(card.Def.Text), Math.Max(7, width * 0.066), Theme.Dim));
                _root.Children.Add(fallback);
            }

            // v3.8 — 뒷면 카드는 실제 공용 카드 뒷면(플레이어 파랑 / 조우 주황)으로 덮는다.
            //  (v3.0 ~ 3.7 은 어두운 판에 '?' 만 그렸다.)
            if (card.FaceDown)
            {
                var back = new Border
                {
                    Background = BackBrush(IsEncounterCard(card.Def)),
                    CornerRadius = new CornerRadius(crop == CardCrop.Full ? 10 : 7),
                    IsHitTestVisible = false,
                    SnapsToDevicePixels = true
                };
                if (LoadBackImage(IsEncounterCard(card.Def)) == null)
                {
                    // 뒷면 그림이 없으면(구버전 덮어쓰기) 예전처럼 어두운 판만 남긴다.
                    var mark = Theme.Txt("?", Math.Max(14, width * 0.34), Theme.Alpha(Theme.Gold, 0.85), true);
                    mark.HorizontalAlignment = HorizontalAlignment.Center;
                    mark.VerticalAlignment = VerticalAlignment.Center;
                    back.Child = mark;
                }
                _root.Children.Add(back);
            }

            // 게이지(체력/위협)
            _bars = new Grid
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 3)
            };
            _root.Children.Add(_bars);

            // 상태 토큰 — 기절·혼란·강인함·카운터는 카드 위 '상단 오른쪽' 정렬.
            _tokens = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2, 2, 2, 0)
            };
            _root.Children.Add(_tokens);

            // v1.9.10 — 가속·증폭·수렁·위기 심볼은 상단 오른쪽이 아니라 '카드 정중앙'에 크게 모아 그린다.
            //   경호 토큰도 같은 묶음에 세로로 이어 붙여 서로 가리지 않게 한다(둘이 같이 있어도 잘리지 않음).
            _symbolRow = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Width = Math.Max(40, width - 6)
            };
            _center = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Width = Math.Max(40, width - 6)
            };
            _center.Children.Add(_symbolRow);
            _root.Children.Add(_center);

            // v3.7 (1-3) — 수렁(Hazard) 아이콘은 카드 정중앙이 아니라 **왼쪽에서 3/4 지점**에 따로 그린다.
            // v3.12.1 — 가속 · 위기 · 증폭도 같은 3/4 지점으로 옮겨 네 아이콘을 한 묶음으로 정렬한다.
            //  (다시 그릴 때마다 지우기 쉽도록 참조를 들고 있는다.)
            _symbolColumn = null;

            // 피격 플래시
            _flash = new Border
            {
                Background = Theme.Red,
                Opacity = 0,
                CornerRadius = this.CornerRadius,
                IsHitTestVisible = false
            };
            _root.Children.Add(_flash);

            // 대상/결제 하이라이트 테두리
            _glowEdge = new Border
            {
                BorderBrush = Theme.Target,
                BorderThickness = new Thickness(3),
                CornerRadius = this.CornerRadius,
                Opacity = 0,
                IsHitTestVisible = false
            };
            // 그림자 효과는 대상/난입 하이라이트 때만 붙인다 — 늘 붙여 두면 카드마다 렌더 표면이 하나씩
            // 더 잡혀 프레임 비용이 계속 늘어난다(v1.8.4).
            _root.Children.Add(_glowEdge);

            _pulse = new Border
            {
                BorderBrush = Theme.Target,
                BorderThickness = new Thickness(3),
                CornerRadius = this.CornerRadius,
                Opacity = 0,
                IsHitTestVisible = false
            };
            _root.Children.Add(_pulse);

            MouseEnter += (s, e) => OnEnter();
            MouseLeave += (s, e) => OnLeave();
            MouseLeftButtonUp += (s, e) =>
            {
                if (Clicked != null) Clicked(this);
            };
            MouseRightButtonUp += (s, e) =>
            {
                if (RightClicked != null)
                {
                    RightClicked(this);
                    e.Handled = true;
                }
            };

            RefreshVisual();
        }

        private void Register(Image img, string code, double y0, double y1)
        {
            _imgs.Add(img);
            _origSrc.Add(img.Source as BitmapSource);
            _imgKeys.Add(code + "|" + y0.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) +
                "|" + y1.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
            if (_gray) img.Source = ImageTools.Gray(_origSrc[_origSrc.Count - 1], _imgKeys[_imgKeys.Count - 1]);
        }

        /// <summary>
        /// 이 카드를 버리기 전 호출 — 무한 반복 애니메이션과 이벤트 연결을 끊는다(v1.8.4).
        /// 남겨 두면 WPF 가 버려진 카드의 애니메이션 시계를 계속 돌려 플레이가 길어질수록 느려진다.
        /// </summary>
        public void Detach()
        {
            try
            {
                _pulse.BeginAnimation(OpacityProperty, null);
                _pulse.Opacity = 0;
                _glowEdge.BeginAnimation(OpacityProperty, null);
                _glowEdge.Opacity = 0;
                _glowEdge.Effect = null;
                _flash.BeginAnimation(OpacityProperty, null);
                BeginAnimation(OpacityProperty, null);
                if (_opacityGuard != null) { _opacityGuard.Stop(); _opacityGuard = null; }
                _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _lift.BeginAnimation(TranslateTransform.XProperty, null);
                _lift.BeginAnimation(TranslateTransform.YProperty, null);
                _shift.BeginAnimation(TranslateTransform.XProperty, null);
                _shift.BeginAnimation(TranslateTransform.YProperty, null);
                _tilt.BeginAnimation(RotateTransform.AngleProperty, null);
                if (_topOverlay != null) { _root.Children.Remove(_topOverlay); _topOverlay = null; }
                Clicked = null;
                RightClicked = null;
                Hovered = null;
                Unhovered = null;
            }
            catch { }
        }

        /// <summary>빌런 공격 중 손패의 난입 카드 위에 '난입 가능' 배지를 달았다 뗀다.</summary>
        public void SetInterruptBadge(bool on)
        {
            if (on)
            {
                if (_interruptBadge == null)
                {
                    var label = Theme.Txt("난입 가능", Math.Max(9, CardWidth * 0.085), Theme.Text, true);
                    label.HorizontalAlignment = HorizontalAlignment.Center;
                    _interruptBadge = new Border
                    {
                        Background = Theme.Alpha(Theme.Red, 0.95),
                        BorderBrush = Theme.Text,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(5, 1, 5, 1),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 4, 0, 0),
                        IsHitTestVisible = false,
                        Child = label
                    };
                    Grid.SetZIndex(_interruptBadge, 70);
                    _root.Children.Add(_interruptBadge);
                }
                _interruptBadge.Visibility = Visibility.Visible;
            }
            else if (_interruptBadge != null)
            {
                _interruptBadge.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>빌런의 공격을 이 카드로 막을 수 있을 때 — 초록 테두리와 가운데 "방어" 글자.</summary>
        public void SetDefendHint(bool on)
        {
            if (on)
            {
                if (_defendBadge == null)
                {
                    var label = Theme.Txt("방어", Math.Max(13, CardWidth * 0.19), Theme.Text, true);
                    label.HorizontalAlignment = HorizontalAlignment.Center;
                    label.TextAlignment = TextAlignment.Center;
                    label.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.95 };
                    _defendBadge = new Border
                    {
                        Background = Theme.Alpha(Theme.Green, 0.55),
                        BorderBrush = Theme.Green,
                        BorderThickness = new Thickness(3),
                        CornerRadius = this.CornerRadius,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        IsHitTestVisible = false,
                        Child = label
                    };
                    Grid.SetZIndex(_defendBadge, 80);
                    _root.Children.Add(_defendBadge);
                }
                _defendBadge.Visibility = Visibility.Visible;
                BorderBrush = Theme.Green;
                BorderThickness = new Thickness(4);
                Effect = Theme.Glow(Theme.Green, 26, 0.75);
            }
            else
            {
                if (_defendBadge != null) _defendBadge.Visibility = Visibility.Collapsed;
                if (HighlightState == HighlightKind.None)
                {
                    BorderBrush = Accent();
                    BorderThickness = new Thickness(2);
                    Effect = null;
                }
            }
        }

        /// <summary>클릭해서 쓸 수 있는 카드(빌런 장착 해제 등)에 금빛 테두리 힌트.</summary>
        public void SetActionable(bool on)
        {
            if (on)
            {
                BorderBrush = Theme.Gold;
                BorderThickness = new Thickness(2.5);
                Effect = Theme.Glow(Theme.Gold, 14, 0.45);
            }
            else
            {
                Effect = null;
            }
        }

        /// <summary>멀리건 선택처럼 교체할 카드를 흑백으로 보여 준다.</summary>
        public void SetGrayscale(bool on)
        {
            _gray = on;
            for (int i = 0; i < _imgs.Count; i++)
            {
                BitmapSource src = i < _origSrc.Count ? _origSrc[i] : null;
                string key = i < _imgKeys.Count ? _imgKeys[i] : null;
                _imgs[i].Source = on ? ImageTools.Gray(src, key) : src;
            }
        }

        /// <summary>원본 카드 이미지가 가로형(419×300)인가 — 음모·환경 등.</summary>
        public static bool IsLandscape(string code)
        {
            BitmapSource bmp = LoadImage(code);
            return bmp != null && bmp.PixelWidth > bmp.PixelHeight;
        }

        /// <summary>
        /// 잘라 보여 줄 구간의 '높이/폭' 비율 — 원본 픽셀 비율에서 계산한다.
        /// v1.8.5 — 가로형 원본을 세로 비율로 그리면 위아래로 찌그러졌다(적대적 인수·압도 등).
        /// 이미지가 없으면 예전 고정값을 쓴다.
        /// </summary>
        public static double CropRatio(string code, CardCrop crop)
        {
            BitmapSource bmp = LoadImage(code);
            if (bmp == null || bmp.PixelWidth <= 0 || bmp.PixelHeight <= 0)
            {
                switch (crop)
                {
                    case CardCrop.Hand: return (ArtEnd * 419.0 + (1.0 - IconStart) * 419.0) / 300.0;
                    case CardCrop.Scheme: return (300.0 * SchemeEnd) / 419.0;
                    case CardCrop.Tight: return (TightEnd * 419.0) / 300.0;
                    case CardCrop.Villain: return (VillainEnd * 419.0) / 300.0;
                    default: return 1.0 / 0.7161;
                }
            }
            double w = bmp.PixelWidth;
            double h = bmp.PixelHeight;
            switch (crop)
            {
                case CardCrop.Hand: return (ArtEnd * h + (1.0 - IconStart) * h) / w;
                case CardCrop.Scheme: return (h * SchemeEnd) / w;
                case CardCrop.Tight: return (h * TightEnd) / w;
                case CardCrop.Villain: return (h * VillainEnd) / w;
                default: return h / w;
            }
        }

        private static double Width0(double width, CardCrop crop, string code)
        {
            return width * CropRatio(code, crop);
        }

        public Brush Accent()
        {
            if (BorderBrushOverride != null) return BorderBrushOverride;   // v1.9.9 — 성향 색/분할 테두리
            switch (Card.Def.Faction)
            {
                case Faction.Justice: return Theme.Justice;
                case Faction.Pool: return Theme.Pool;   // v3.16.3 — 'Pool 성향
                case Faction.Encounter: return Theme.Encounter;
                case Faction.Hero: return Theme.Blue;
                default: return Theme.Line;
            }
        }

        /// <summary>
        /// v1.9.9 — 마우스를 올렸을 때·방어 표시 때 쓰는 테두리 색.
        /// 지정한 색이 그라데이션(이중 성향)이어도 깨지지 않게 그대로 돌려준다.
        /// </summary>
        private Brush StrongAccent()
        {
            if (BorderBrushOverride != null) return BorderBrushOverride;
            return Theme.Alpha(Accent(), 1.0);
        }

        private void OnEnter()
        {
            if (HighlightState != HighlightKind.None)
            {
                BorderThickness = new Thickness(4);
            }
            else
            {
                BorderBrush = StrongAccent();
                BorderThickness = new Thickness(3);
            }
            Panel.SetZIndex(this, 200);
            // v1.9.10 — 하이라이트 중에는 그 배율을 유지한다(마우스를 올렸다고 줄어들지 않게).
            if (!_floating && !OverlayZoom && HighlightState == HighlightKind.None)
            {
                _scale.ScaleX = 1.02;
                _scale.ScaleY = 1.02;
            }
            // OverlayZoom 카드는 호스트가 최상위 레이어에 확대 카드를 띄우므로 상세 팝업은 겹치지 않게 생략한다.
            if (CardHover.Host != null && !OverlayZoom) CardHover.Host.Show(Card, this);
            if (Hovered != null) Hovered(this);
        }

        private void OnLeave()
        {
            BorderThickness = new Thickness(HighlightState == HighlightKind.None ? 2 : 3);
            BorderBrush = HighlightBrush(HighlightState);
            Panel.SetZIndex(this, 0);
            if (!_floating)
            {
                double back = HighlightScaleOf(HighlightState);
                _scale.ScaleX = back;
                _scale.ScaleY = back;
            }
            if (CardHover.Host != null && !OverlayZoom) CardHover.Host.Hide();
            if (Unhovered != null) Unhovered(this);
        }

        // ────────────────────────────────────────── 하이라이트

        public HighlightKind HighlightState { get; private set; }

        private Brush HighlightBrush(HighlightKind kind)
        {
            switch (kind)
            {
                case HighlightKind.Payable: return Theme.Green;
                case HighlightKind.Double: return Theme.Sky;
                case HighlightKind.Selected: return Theme.Gold;
                case HighlightKind.Target: return Theme.Target;
                case HighlightKind.Interrupt: return Theme.Red;
                default: return Accent();
            }
        }

        /// <summary>
        /// v1.9.10 — 하이라이트 배율. 카드를 위로 띄우지 않고(칸 밖으로 잘리던 원인) 제자리에서만 살짝 키운다.
        /// </summary>
        private static double HighlightScaleOf(HighlightKind kind)
        {
            switch (kind)
            {
                case HighlightKind.Payable: return 1.03;
                case HighlightKind.Double: return 1.04;
                case HighlightKind.Selected: return 1.05;
                // 대상(빌런·메인 음모)은 보드 위쪽 끝에 붙어 있어 확대분이 칸 밖으로 나가지 않게 1.04로 둔다.
                case HighlightKind.Target: return 1.04;
                case HighlightKind.Interrupt: return 1.04;
                default: return 1.0;
            }
        }

        public void SetHighlight(HighlightKind kind)
        {
            bool wasNone = HighlightState == HighlightKind.None;
            HighlightState = kind;
            BorderBrush = HighlightBrush(kind);
            BorderThickness = new Thickness(kind == HighlightKind.None ? 2 : (kind == HighlightKind.Target ? 4 : 3));

            // v1.9.10 — 위로 올라가던 이동을 완전히 없앤다. 창·패널 밖으로 카드가 잘리지 않게
            //   제자리에서 카드 중심 기준으로만 살짝 확대한다(ScaleTransform 1.03~1.05).
            _lift.BeginAnimation(TranslateTransform.YProperty, null);
            _lift.Y = 0;

            double scaleTo = HighlightScaleOf(kind);
            double from = _scale.ScaleX;
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            // 기준값을 먼저 옮겨 두고(애니메이션 종료 시 이 값으로 돌아온다) 그 값까지 애니메이션한다.
            _scale.ScaleX = scaleTo;
            _scale.ScaleY = scaleTo;
            var sc = new DoubleAnimation(from, scaleTo, TimeSpan.FromMilliseconds(wasNone ? 160 : 120))
            {
                EasingFunction = ease,
                FillBehavior = FillBehavior.Stop
            };
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);

            if (kind == HighlightKind.Target || kind == HighlightKind.Interrupt || kind == HighlightKind.Selected ||
                kind == HighlightKind.Payable || kind == HighlightKind.Double)
            {
                _pulse.BorderBrush = HighlightBrush(kind);
                _pulse.BorderThickness = new Thickness(kind == HighlightKind.Target ? 4 : 3);
                _pulse.BeginAnimation(OpacityProperty, PulseAnim(kind == HighlightKind.Selected ? 0.55 : 0.9));
            }
            else
            {
                _pulse.BeginAnimation(OpacityProperty, null);
                _pulse.Opacity = 0;
            }

            if (kind == HighlightKind.Target || kind == HighlightKind.Interrupt)
            {
                _glowEdge.BorderBrush = HighlightBrush(kind);
                _glowEdge.Effect = Theme.Glow(HighlightBrush(kind), 30, 0.95);
                _glowEdge.BeginAnimation(OpacityProperty, PulseAnim(0.95));
            }
            else
            {
                _glowEdge.BeginAnimation(OpacityProperty, null);
                _glowEdge.Opacity = 0;
                _glowEdge.Effect = null;   // 하이라이트가 끝나면 그림자 효과도 떼어 낸다(v1.8.4)
            }
        }

        private static DoubleAnimationUsingKeyFrames PulseAnim(double max)
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(900), RepeatBehavior = RepeatBehavior.Forever };
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, TimeSpan.FromMilliseconds(0)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(max, TimeSpan.FromMilliseconds(450)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, TimeSpan.FromMilliseconds(900)));
            return a;
        }

        // ────────────────────────────────────────── 상태 갱신

        public void RefreshVisual()
        {
            BorderBrush = HighlightBrush(HighlightState);
            if (Card == null) return;

            _bars.Children.Clear();
            // v1.9.5 — 바는 카드 가로 길이에 딱 맞춘다(카드 테두리 2px 안쪽 = CardWidth - 4).
            //   체력=빨강, 위협=주황(주요·부가 음모 동일 디자인), 방어막=파랑.
            if (ShowHpBar && Card.NoHitPoints)
            {
                _bars.Children.Add(Theme.Bar(CardWidth - 4, Math.Max(15, Math.Min(22, CardWidth * 0.12)),
                    1, Theme.HealthBar, "∞", Theme.Text));
            }
            else if (ShowHpBar && Card.MaxHp > 0)
            {
                int hp = Math.Max(0, Card.MaxHp - Card.Damage);
                double r = (double)hp / Card.MaxHp;
                _bars.Children.Add(Theme.Bar(CardWidth - 4, Math.Max(15, Math.Min(22, CardWidth * 0.12)),
                    r, Theme.HealthBar, hp + "/" + Card.MaxHp, Theme.Text));
            }
            else if (ShowThreatBar && (ThreatMax > 0 || ThreatCurrentOnly))
            {
                double r = ThreatMax > 0 ? (double)ThreatCur / ThreatMax : 0;
                string maxText = string.IsNullOrEmpty(ThreatMaxLabel) ? ThreatMax.ToString() : ThreatMaxLabel;
                string label = ThreatCurrentOnly ? ThreatCur.ToString() : ThreatCur + "/" + maxText;
                _bars.Children.Add(Theme.Bar(CardWidth - 4, Math.Max(16, Math.Min(24, CardWidth * 0.11)),
                    r, Theme.ThreatBar, label, Theme.Text));
            }

            RebuildTokens();

            if (Card.Exhausted)
            {
                _tilt.Angle = -14;
                Opacity = ExhaustedOpacity;
            }
            else
            {
                _tilt.Angle = 0;
                Opacity = 1.0;
            }

            if (_topOverlay != null)
            {
                _root.Children.Remove(_topOverlay);
                _topOverlay = null;
            }
            BuildTrackerBadge();
        }

        /// <summary>
        /// v1.9.5 — 상태이상·경호·카운터 토큰과 가속·증폭·수렁·위기 심볼을 카드 위 상단 오른쪽에 모아 보여 준다.
        /// 토큰은 확정 원본 이미지(src_tokens/tok_*.png)를 그대로 쓴다.
        /// </summary>
        private void RebuildTokens()
        {
            _tokens.Children.Clear();
            _symbolRow.Children.Clear();
            // v1.9.10 — 경호 토큰은 카드 정중앙 묶음에 따로 그린다 — 다시 그릴 때마다 앞의 것을 먼지 없다.
            // v3.17.20 (2026-12-30) — 순찰 토큰도 같은 묶음에 그린다(둘이 함께면 나란히).
            if (_centerMarks != null)
            {
                try { _center.Children.Remove(_centerMarks); } catch { }
                _centerMarks = null;
            }
            _guardToken = null;
            _patrolToken = null;
            // v1.9.10 — 토큰 크기를 v1.9.9 의 2배로 키운다(상태·카운터·강인함 모두). 테두리·판은 없앴다.
            double s = Math.Max(48, Math.Min(68, CardWidth * 0.34));
            // 배치 안전망 — 토큰이 3개 이상이면 카드 폭 안에 들어오도록만 줄인다(1~2개는 그대로 2배).
            // v3.16.14 — 다목적 카운터(서포트)와 슈트 위협(50035)도 토큰으로 센다.
            int w91AllPurpose = CardHover.LiveGame != null ? CardHover.LiveGame.W91AllPurposeCount(Card) : 0;
            bool w91SuitThreat = Card.Def != null && (Card.Def.Code == "50035a" || Card.Def.Code == "50035b") &&
                                 Card.Threat > 0 && Card.Zone == Zone.Play;
            int tokenCount = (Card.Stunned ? 1 : 0) + (Card.Confused ? 1 : 0) + (Card.Tough ? 1 : 0) +
                ((Card.Counters > 0 || Card.BombCounters > 0) && Card.Zone == Zone.Play ? 1 : 0) +
                (w91AllPurpose > 0 && Card.Zone == Zone.Play ? 1 : 0) +
                (w91SuitThreat ? 1 : 0);
            if (tokenCount > 1)
            {
                double fit = (CardWidth - 8.0) / tokenCount - 4.0;
                if (fit < s) s = Math.Max(20, fit);
            }

            // v1.9.8 — 토큰 하나를 만들다 실패해도 카드 자체는 그대로 그린다.
            // (토큰 예외가 카드 생성 → 구역 → 화면 갱신을 연쇄로 막아 플레이 매트가 비어 버리던 문제 방지)
            SafeToken(() => AddSymbols(s));

            if (Card.Stunned)
                SafeToken(() => _tokens.Children.Add(Token("stun", s,
                    Card.StunCards > 1 ? "기절 " + Card.StunCards : "기절", RichText.Describe("기절"),
                    Card.StunCards > 1 ? Card.StunCards : 0)));   // 구간15 P10 — 여러 장이면 장수 표시
            if (Card.Confused)
                SafeToken(() => _tokens.Children.Add(Token("confuse", s,
                    Card.ConfuseCards > 1 ? "혼란 " + Card.ConfuseCards : "혼란", RichText.Describe("혼란"),
                    Card.ConfuseCards > 1 ? Card.ConfuseCards : 0)));
            // v3.0 — 침착(Steady): 같은 종류 1장만 있으면 '1/2'로 보여 준다(아직 상태는 아니다).
            if (!Card.Stunned && Card.StunCards > 0)
                SafeToken(() => _tokens.Children.Add(Token("stun", s * 0.8, "기절 1/2", "침착 — 기절 카드 1장 / 2장이어야 기절", 1)));
            if (!Card.Confused && Card.ConfuseCards > 0)
                SafeToken(() => _tokens.Children.Add(Token("confuse", s * 0.8, "혼란 1/2", "침착 — 혼란 카드 1장 / 2장이어야 혼란", 1)));
            if (Card.Tough)
                SafeToken(() => _tokens.Children.Add(Token("tough", s,
                    Card.ToughCards > 1 ? "강인함 " + Card.ToughCards : "강인함",
                    RichText.Describe("강인함"),
                    Card.ToughCards > 1 ? Card.ToughCards : 0)));   // v3.5 — 여러 장이면 장수 표시
            // v1.9.9 — 경호는 상단 목록이 아니라 카드 정중앙에 크게 따로 그린다(AddGuardToken).
            // 인쇄 경호뿐 아니라 동적 부여(방어 프로그래밍 장착·환경·음모 등)도 엔진 단일 판정으로 표시하고,
            // 경호 상실(사냥당함) 시에는 마크를 지운다. 게임 밖 미리보기는 인쇄 경호만 본다.
            // 구간45 — 임무 지역 하수인(아포칼립스의 요원 등)은 경호가 작동하지 않으므로
            // 인쇄 경호 마크를 띄우지 않는다.
            bool inMissionArea = CardHover.LiveGame != null &&
                CardHover.LiveGame.W83MissionMinions.Contains(Card);
            bool hasGuard = !inMissionArea &&
                (CardHover.LiveGame != null && CardHover.LiveGame.Minions.Contains(Card)
                    ? CardHover.LiveGame.MinionHasGuard(Card)
                    : Card.Def != null && Card.Def.Guard);
            // v3.17.20 (2026-12-30) — 순찰(Patrol)도 경호와 같은 방식으로 표시한다.
            // 인쇄 키워드뿐 아니라 동적 부여(제닉스·아이스-테로이드 M·게이트키퍼·퍼플맨 III·호위 차량·경찰 저지선·심비오트 환경)까지
            // 엔진 단일 판정(Game.MinionHasPatrol)으로 보이고, 임무 지역 하수인은 띄우지 않는다.
            bool hasPatrol = !inMissionArea &&
                (CardHover.LiveGame != null && CardHover.LiveGame.Minions.Contains(Card)
                    ? CardHover.LiveGame.MinionHasPatrol(Card)
                    : Card.Def != null && Card.Def.PatrolKeyword);
            if (hasGuard || hasPatrol)
                SafeToken(() => AddCenterMarks(hasGuard, hasPatrol));

            // 카운터 — 플레이 영역에 있는 카드에만, 토큰 1개 + 개수 숫자(v1.8.5 의 '개수 표시' 유지).
            // v3.7 (0-6) — 마우스를 올렸을 때 '웹 카운터 1개 남음' 같은 설명 툴팁은 띄우지 않는다.
            if ((Card.Counters > 0 || Card.BombCounters > 0) && Card.Zone == Zone.Play)
            {
                // v3.15.2 — 좁은 카드(빌런 장착 선반)에서는 CounterScale 만큼 카운터만 줄인다.
                double counterSize = s * CounterScale;
                SafeToken(() => _tokens.Children.Add(Token("counter", counterSize,
                    Card.BombCounters > 0 ? "폭탄 카운터 " + Card.BombCounters : "", "", Card.Counters + Card.BombCounters)));
            }
            // v3.16.14 — 다목적 카운터는 인쇄 카운터와 구분해 따로 보여 준다.
            if (w91AllPurpose > 0 && Card.Zone == Zone.Play)
            {
                double counterSize = s * CounterScale;
                SafeToken(() => _tokens.Children.Add(Token("counter", counterSize, "다목적 카운터 " + w91AllPurpose, "서포트 위에 놓인 다목적 카운터입니다.", w91AllPurpose)));
            }
            // v3.16.14 — 닉 퓨리 슈트 형태 위협.
            if (w91SuitThreat)
            {
                double counterSize = s * CounterScale;
                SafeToken(() => _tokens.Children.Add(Token("counter", counterSize, "슈트 위협 " + Card.Threat, "슈트 형태 업그레이드 위에 놓인 위협입니다.", Card.Threat)));
            }
        }

        /// <summary>
        /// v1.9.10 — 경호(Guard) 토큰은 카드 정중앙에 크게(v1.9.9 의 2배) — 심볼과 같은 가운데 묶음에 세로로 붙인다.
        /// v3.17.20 (2026-12-30) — 순찰(Patrol) 토큰을 같은 자리에 함께 놓는다. 둘 다 있으면
        /// 카드 폭 안에 나란히 들어가도록 절반 크기로 줄여 두 방패가 겹쳐 가려지지 않게 한다.
        /// </summary>
        private void AddCenterMarks(bool hasGuard, bool hasPatrol)
        {
            double size = Math.Max(92, Math.Min(152, CardWidth * 0.68));
            if (hasGuard && hasPatrol)
                size = Math.Min(size, Math.Max(40, (CardWidth - 14.0) / 2.0));
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            if (hasGuard)
            {
                Border g = Token("guard", size, "경호", RichText.Describe("경호"));
                g.HorizontalAlignment = HorizontalAlignment.Center;
                _guardToken = g;
                row.Children.Add(g);
            }
            if (hasPatrol)
            {
                Border p = Token("patrol", size, "순찰", RichText.Describe("순찰"));
                p.HorizontalAlignment = HorizontalAlignment.Center;
                _patrolToken = p;
                row.Children.Add(p);
            }
            _centerMarks = row;
            _center.Children.Add(row);
        }

        /// <summary>v1.9.10 — 카드 정중앙 묶음의 경호 토큰(카드마다 하나).</summary>
        private Border _guardToken;
        /// <summary>v3.17.20 — 카드 정중앙 묶음의 순찰 토큰.</summary>
        private Border _patrolToken;
        /// <summary>v3.17.20 — 경호·순찰 토큰을 담는 가운데 줄(하나면 기존처럼 가운데, 둘이면 나란히).</summary>
        private StackPanel _centerMarks;

        /// <summary>v1.9.8 — 토큰 생성 하나를 따로 감싼다(토큰 예외가 카드를 통째로 막지 않게).</summary>
        private void SafeToken(Action build)
        {
            try { build(); }
            catch { }
        }

        /// <summary>v3.17.20 (2026-12-29) — 카드 위 아이콘 배지 크기 배율(사용자 요청 1.35배).</summary>
        private const double SymbolScale = 1.35;

        /// <summary>가속 · 증폭 · 수렁 · 위기 — 공식 흑백 심볼(사진에서 추출한 sym_*.png)을 카드 위에 직접 띄운다.</summary>
        private void AddSymbols(double size)
        {
            if (Card == null || Card.Def == null) return;
            CardDef d = Card.Def;
            string text = d.Text ?? "";
            bool encounterSide = d.Kind == CardType.Villain || d.Kind == CardType.MainScheme ||
                d.Kind == CardType.SideScheme || d.Kind == CardType.Environment ||
                d.Kind == CardType.Attachment || d.Kind == CardType.Treachery || d.Kind == CardType.Minion;

            // v1.9.10 — 심볼은 카드 상단 오른쪽이 아니라 큰 크기로 그린다.
            // v3.12.1 — 위치는 수렁과 같은 **왼쪽에서 3/4 지점**(세로 가운데 = 우측 중간) 한 묶음으로 통일한다.
            // v3.17.20 — 데이터 필드 + 코드 보정(CardIcons — 40086·40093·40202 증폭 / 40087·40168a·40168b 위기)을
            //  합쳐 읽고, 조건부 40109(순수한 힘)도 현재 판에서 판정한다. 보드·상세가 같은 카드를 보여 준다.
            var icons = new List<string>();
            var tips = new Dictionary<string, string>();
            bool purePower = d.Code == "40109" && CardHover.LiveGame != null;
            bool purePowerCrisis = purePower && CardHover.LiveGame.W72PurePowerCrisis();
            bool purePowerAmplify = purePower && CardHover.LiveGame.W72PurePowerAmplify() > 0;
            if (CardIcons.Accel(d) > 0 || text.IndexOf("{{accel}}", StringComparison.Ordinal) >= 0)
            { icons.Add("sym_acceleration.png"); tips["sym_acceleration.png"] = "가속"; }
            if (CardIcons.Crisis(d) > 0 || purePowerCrisis || text.IndexOf("{{crisis}}", StringComparison.Ordinal) >= 0)
            { icons.Add("sym_crisis.png"); tips["sym_crisis.png"] = "위기"; }
            // v3.8.2 — 증폭은 인쇄 아이콘 데이터(`amplify`)로도 그린다. v3.8까지는 본문에 '증폭' 글자가
            //  있어야만 떴는데, 실제 카드 본문에는 그 글자가 없어 14장이 모두 아이콘 없이 보였다.
            if (CardIcons.Amplify(d) > 0 || purePowerAmplify ||
                (encounterSide && (text.IndexOf("증폭", StringComparison.Ordinal) >= 0 || text.IndexOf("Amplify", StringComparison.OrdinalIgnoreCase) >= 0)))
            { icons.Add("sym_amplify.png"); tips["sym_amplify.png"] = "증폭"; }
            // v2.0.1 — 수렁은 cards.json 의 `hazard` 값(또는 {{hazard}} 표기)으로도 표시한다.
            //  전에는 본문에 '수렁'이라는 글자가 있어야만 아이콘이 떴다.
            // v3.7 (1-3) — 수렁은 정중앙이 아니라 왼쪽에서 3/4 지점에 크게 놓는다.
            //  전에는 center 묶음에 들어가 다른 심볼과 함께 가운데에 겹쳤다.
            if (CardIcons.Hazard(d) > 0 || text.IndexOf("{{hazard}}", StringComparison.Ordinal) >= 0 ||
                (encounterSide && (text.IndexOf("수렁", StringComparison.Ordinal) >= 0 || text.IndexOf("Quagmire", StringComparison.OrdinalIgnoreCase) >= 0)))
            { icons.Add("sym_quagmire.png"); tips["sym_quagmire.png"] = "수렁"; }

            // v3.12.1 — 아이콘 네 종을 수렁과 같은 위치(왼쪽에서 3/4 지점)에 **세로 한 묶음**으로 그린다.
            //   여러 개면 카드 높이에 맞게 크기를 줄여 서로 겹치지 않게 한다.
            // v3.17.20 — 크기를 1.35배(SymbolScale) 키워 가시성을 올린다. 카드 폭 밖으로 잘리지 않게
            //   중심이 3/4 지점이나 오른쪽 끝을 넘으면 왼쪽으로 당긴다.
            if (_symbolColumn != null)
            {
                try { _root.Children.Remove(_symbolColumn); } catch { }
                _symbolColumn = null;
            }
            if (icons.Count > 0)
            {
                double iconSize = size * SymbolScale;
                double avail = Math.Max(48, Height * 0.82);
                double needed = icons.Count * (iconSize + 4);
                if (needed > avail) iconSize = Math.Max(16, avail / icons.Count - 4);
                double left = Math.Min(CardWidth * 0.75 - iconSize / 2, CardWidth - iconSize - 4);
                if (left < 2) left = 2;
                var col = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(left, 0, 0, 0)
                };
                foreach (string f in icons)
                {
                    string tip = tips.ContainsKey(f) ? tips[f] : "";
                    col.Children.Add(Symbol(f, tip, RichText.Describe(tip), iconSize));
                }
                _symbolColumn = col;
                _root.Children.Add(col);
            }
        }

        /// <summary>v3.7/v3.12.1 — 왼쪽에서 3/4 지점에 그리는 심볼 묶음(가속·위기·증폭·수렁). 다시 그릴 때 지운다.</summary>
        private StackPanel _symbolColumn;

        private Border Symbol(string file, string tip, string desc, double size)
        {
            var b = new Border
            {
                Width = size,
                Height = size,
                Margin = new Thickness(2, 2, 2, 2),
                Background = Brushes.Transparent,
                ToolTip = Theme.Tip(tip, desc, Theme.Text),
                IsHitTestVisible = true
            };
            Image icon = UiAssets.Icon("symbols/" + file, size * 0.96);
            if (icon != null) b.Child = icon;
            ToolTipService.SetInitialShowDelay(b, 120);
            ToolTipService.SetShowDuration(b, 20000);
            return b;
        }

        /// <summary>확정 토큰 이미지(기절·혼란·강인함·경호·카운터) — 이미지가 없으면 기존 벡터로 물러난다.</summary>
        private Border Token(string kind, double size, string tip, string desc, int number = 0)
        {
            // v3.7 (0-6) — tip/desc 가 비면 툴팁을 붙이지 않는다(카운터 토큰).
            var b = new Border
            {
                Width = size,
                Height = size,
                Background = Brushes.Transparent,
                Margin = new Thickness(2, 0, 2, 0)
            };
            if (!string.IsNullOrEmpty(tip))
            {
                b.ToolTip = Theme.Tip(tip, desc, Theme.Gold);
                ToolTipService.SetInitialShowDelay(b, 120);
                ToolTipService.SetShowDuration(b, 20000);
            }

            // v1.9.8 — 토큰 안쪽 그림은 '아직 부모가 없는 상태'로 들고 있다가 마지막에 한 번만 붙인다.
            //  (예전에는 b.Child 로 먼저 붙여 둔 그림을 wrap.Children.Add(b.Child) 로 다시 옮겼는데,
            //   이미 b 의 논리 자식인 요소를 다른 패널에 넣으면 WPF 가 InvalidOperationException
            //   ('지정한 요소가 이미 다른 요소의 논리 자식입니다')을 던졌다. 카운터가 2개 이상인 카드
            //   (야간 간호사 3개 등)가 플레이 영역에 들어오는 순간 RefreshBoard 가 통째로 실패해
            //   플레이 매트가 비어 버린 원인이다.)
            UIElement inner = null;
            Image icon = UiAssets.Icon("tokens/tok_" + kind + ".png", size * 0.84);   // 판이 없어졌으니 그림이 토큰 크기의 84%
            if (icon != null) inner = icon;
            else
            {
                // 확정 에셋이 없는 폴더(구버전 덮어쓰기)에서도 화면이 비지 않게만 한다.
                var fallback = Theme.StatusIcon(kind == "guard" || kind == "patrol" ? "tough" : kind, size * 0.84, Theme.Sky);
                var host = new Grid { Width = size, Height = size };
                if (fallback != null) host.Children.Add(fallback);
                inner = host;
            }

            if (number > 1)
            {
                var badge = new Border
                {
                    Background = Theme.Alpha(Theme.Ink, 0.95),
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(3, 0, 3, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    IsHitTestVisible = false,
                    Child = Theme.Txt(number.ToString(), Math.Max(9, size * 0.42), Theme.Text, true)
                };
                var wrap = new Grid { Width = size, Height = size };
                if (inner != null) wrap.Children.Add(inner);   // 부모가 없는 상태에서 붙인다
                wrap.Children.Add(badge);
                b.Child = wrap;
            }
            else if (inner != null) b.Child = inner;
            return b;
        }

        /// <summary>스파이더 추적기·부여된 특성 등이 붙어 있다는 표시 — 카드 아래쪽에 작은 띠.</summary>
        private void BuildTrackerBadge()
        {
            if (Card == null) return;
            var granted = Card.GrantedTraits;
            if (granted == null || granted.Count == 0) return;

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };

            // v1.8.5 — '추적' 배지는 없앴다(장착 카드가 카드 밑 탭으로 보인다).

            if (granted != null)
            {
                foreach (string t in granted)
                {
                    var badge = new Border
                    {
                        Background = Theme.Alpha(Theme.Gold, 0.92),
                        BorderBrush = Theme.Alpha(Theme.Text, 0.5),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(3),
                        Padding = new Thickness(5, 1, 5, 1),
                        Margin = new Thickness(0, 0, 3, 0),
                        IsHitTestVisible = false,
                        ToolTip = Theme.Tip("획득 특성", "다른 카드의 효과로 [[" + Game.TraitNameKo(t) + "]] 특성을 얻었습니다.", Theme.Gold),
                        Child = Theme.Txt(Game.TraitNameKo(t), 9, Theme.Ink, true)
                    };
                    row.Children.Add(badge);
                }
            }

            var host = new Border
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3, 0, 0, ShowHpBar ? Math.Max(15, CardWidth * 0.13) + 7 : 4),
                IsHitTestVisible = false,
                Child = row
            };
            Grid.SetZIndex(host, 60);
            _root.Children.Insert(_root.Children.Count, host);
            _topOverlay = host;
        }

        // ────────────────────────────────────────── 카드 뒷면

        /// <summary>
        /// v3.8 — 이 카드가 조우 카드인가. 뒷면을 파랑(플레이어 카드)으로 둘지 주황(조우 카드)으로 둘지 고른다.
        /// </summary>
        public static bool IsEncounterCard(CardDef d)
        {
            if (d == null) return false;
            if (d.Faction == Faction.Encounter) return true;
            switch (d.Kind)
            {
                case CardType.Villain:
                case CardType.MainScheme:
                case CardType.SideScheme:
                case CardType.Minion:
                case CardType.Treachery:
                case CardType.Attachment:
                case CardType.Environment:
                case CardType.Obligation:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 공용 카드 뒷면 그림. 정리1D — 뒷면 2종도 card_image_sources.json 의
        /// back_player/back_encounter 항목으로 기기 캐시에서 받는다(HoH 갤러리).
        /// 아직 안 받았으면 어두운 판 폴백이 보이고, 다운로드가 끝나면 갱신된다.
        /// </summary>
        public static BitmapSource LoadBackImage(bool encounter)
        {
            return LoadImage(encounter ? "back_encounter" : "back_player");
        }

        /// <summary>v3.8 — 카드 뒷면 그림을 채우는 브러시(없으면 어두운 판). 한 번 만들어 둔다(보드 갱신마다 새로 만들지 않게).</summary>
        private static Brush _backBlue, _backOrange;

        private static Brush BackBrush(bool encounter)
        {
            if (encounter && _backOrange != null) return _backOrange;
            if (!encounter && _backBlue != null) return _backBlue;
            BitmapSource bmp = LoadBackImage(encounter);
            if (bmp == null) return Theme.Alpha(Theme.Ink, 0.94);
            var brush = new ImageBrush(bmp)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            brush.Freeze();
            if (encounter) _backOrange = brush; else _backBlue = brush;
            return brush;
        }

        /// <summary>
        /// v3.8 — 카드 뒷면 판(둥근 모서리 · 테두리). 덱 더미·뒷면 카드 자리에서 같은 그림을 그대로 쓴다.
        /// </summary>
        public static Border BackPlate(bool encounter, double width, double height, double radius = 6, Brush border = null)
        {
            return new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(radius),
                Background = BackBrush(encounter),
                BorderBrush = border ?? Theme.Alpha(encounter ? Theme.Encounter : Theme.Blue, 0.75),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
        }

        // ────────────────────────────────────────── 이미지

        /// <summary>
        /// v3.17.7 — 카드 이미지 기기 캐시 전환. 다운로드가 끝나면 호출되는 콜백
        /// (MainWindow가 화면 갱신으로 연결한다). 다운로드 중에는 텍스트 폴백이 보인다.
        /// </summary>
        public static Action OnImageDownloaded;

        private static readonly HashSet<string> Downloading = new HashSet<string>();

        public static BitmapSource LoadImage(string code)
        {
            if (code == null) return null;
            if (ImageCache.TryGetValue(code, out BitmapSource cached)) return cached;
            BitmapSource bmp = LoadFromDisk(code);
            // v3.4 — 이미지가 없는 카드의 B면은 A면 이미지로 대체(실물 스캔이 빠진 면).
            if (bmp == null && code.Length > 1 && code.EndsWith("b", StringComparison.Ordinal))
                bmp = LoadFromDisk(code.Substring(0, code.Length - 1) + "a");
            if (bmp == null) QueueDownload(code);
            ImageCache[code] = bmp;
            return bmp;
        }

        /// <summary>
        /// 기기 캐시 → 기존 실행 폴더 Assets/Cards(호환 읽기) 순으로 찾는다.
        /// v3.17.8 — HoH 카드일 때만 로드 직후 흰 스캔 테두리를 자동으로 잘라낸다.
        /// 원본 캐시 파일은 그대로 두고(모바일 초상화 좌표가 원본 기준), 화면 표시용 BitmapSource 만 자른다.
        /// </summary>
        private static BitmapSource LoadFromDisk(string code)
        {
            bool trimHoh = CardImageCache.IsHohSource(code);
            string cachedPath = CardImageCache.TryGetCachedPath(code);
            if (cachedPath != null)
            {
                BitmapSource fromCache = LoadBitmap(cachedPath, trimHoh);
                if (fromCache != null) return fromCache;
            }
            string[] exts = { ".png", ".jpg", ".webp" };
            foreach (string ext in exts)
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Cards", code + ext);
                if (!File.Exists(path)) continue;
                BitmapSource bmp = LoadBitmap(path, trimHoh);
                if (bmp != null) return bmp;
            }
            return null;
        }

        private static BitmapSource LoadBitmap(string path, bool trimHoh)
        {
            try
            {
                // 확장자와 실제 바이트가 어긋나도(MarvelCDB .png에 JPEG) WPF 디코더가
                // 내용으로 판정하게 스트림으로 읽는다.
                byte[] bytes = File.ReadAllBytes(path);
                BitmapSource bmp = IsWebP(path, bytes)
                    ? DecodeWebP(bytes) ?? DecodeBitmapImage(bytes)   // 코덱 없는 Windows 대비 순수 관리 디코더
                    : DecodeBitmapImage(bytes);
                if (bmp == null) return null;
                if (trimHoh)
                {
                    BitmapSource trimmed = TrimWhiteBorder(bmp);
                    if (trimmed != null) return trimmed;
                }
                return bmp;
            }
            catch { return null; }
        }

        /// <summary>일반 PNG/JPG(GIF 포함) — 기존 WPF BitmapImage 디코더 그대로.</summary>
        private static BitmapSource DecodeBitmapImage(byte[] bytes)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = new MemoryStream(bytes);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        /// <summary>
        /// 2027-01-01 — 파일 확장자가 .webp 이거나 매직 바이트가 RIFF....WEBP 이면 WebP 로 판정.
        /// 캐시 파일은 바이트로 확장자를 정하므로(드론 = drone.webp) 둘 다 확인한다.
        /// </summary>
        private static bool IsWebP(string path, byte[] bytes)
        {
            if (path != null && path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)) return true;
            return bytes != null && bytes.Length >= 12 &&
                   bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                   bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50;
        }

        /// <summary>
        /// 2027-01-01 — WebP(손실 VP8·무손실 VP8L)를 순수 관리 코드 ImageSharp 으로 디코딩해
        /// WPF BitmapSource 로 만든다. Windows 에 "WebP 이미지 확장" 코덱이 없어도 동작한다.
        /// 실패하면 null(호출부가 BitmapImage 폴백 → 텍스트 폴백).
        /// </summary>
        private static BitmapSource DecodeWebP(byte[] bytes)
        {
            try
            {
                using (SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Bgra32> img =
                       SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Bgra32>(bytes))
                {
                    int w = img.Width;
                    int h = img.Height;
                    if (w <= 0 || h <= 0) return null;
                    byte[] pixels = new byte[w * h * 4];
                    img.CopyPixelDataTo(pixels);
                    BitmapSource bmp = BitmapSource.Create(w, h, 96, 96,
                        PixelFormats.Bgra32, null, pixels, w * 4);
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        /// <summary>
        /// v3.17.8 — HoH 카드 스캔의 흰 테두리를 자동으로 잘라낸다.
        /// 픽셀 판정·탐색 규칙은 Engine 의 CardImageCache.ComputeWhiteBorderTrim 하나를 공유한다.
        /// </summary>
        private static BitmapSource TrimWhiteBorder(BitmapSource src)
        {
            if (src == null) return null;
            try
            {
                var conv = new FormatConvertedBitmap();
                conv.BeginInit();
                conv.Source = src;
                conv.DestinationFormat = PixelFormats.Bgra32;
                conv.EndInit();
                conv.Freeze();
                int w = conv.PixelWidth;
                int h = conv.PixelHeight;
                if (w <= 0 || h <= 0) return src;
                int stride = w * 4;
                byte[] pixels = new byte[stride * h];
                conv.CopyPixels(pixels, stride, 0);
                int left, top, right, bottom;
                CardImageCache.ComputeWhiteBorderTrim(pixels, w, h, out left, out top, out right, out bottom);
                if (left == 0 && top == 0 && right == 0 && bottom == 0) return src;
                int nw = w - left - right;
                int nh = h - top - bottom;
                if (nw <= 0 || nh <= 0) return src;
                var crop = new CroppedBitmap(conv, new Int32Rect(left, top, nw, nh));
                crop.Freeze();
                return crop;
            }
            catch { return src; }
        }

        private static void QueueDownload(string code)
        {
            lock (Downloading)
            {
                if (!Downloading.Add(code)) return;
            }
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    string path = await CardImageCache.GetOrDownloadAsync(code).ConfigureAwait(false);
                    if (path == null) return;
                    var dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;
                    if (dispatcher == null) return;
                    dispatcher.BeginInvoke(new Action(() =>
                    {
                        ImageCache.Remove(code);
                        RegionCache.Clear();
                        if (OnImageDownloaded != null) OnImageDownloaded();
                    }));
                }
                catch { /* 오프라인이면 텍스트 폴백 유지 */ }
                finally
                {
                    lock (Downloading) Downloading.Remove(code);
                }
            });
        }

        /// <summary>캐시 비우기 후 메모리 이미지 캐시도 함께 비운다.</summary>
        public static void ClearImageCaches()
        {
            ImageCache.Clear();
            RegionCache.Clear();
            _backBlue = null;
            _backOrange = null;
        }

        /// <summary>원본 카드에서 세로 구간(0~1)만 잘라 낸다 — 예전 호출부 호환용.</summary>
        public static BitmapSource Region(BitmapSource src, double y0, double y1)
        {
            if (src == null) return null;
            return CropVert(src, y0, y1);
        }

        // 카드 코드 + 구간별 크롭 캐시 — 갱신마다 CroppedBitmap 을 새로 만들지 않는다(v1.8.4).
        private static readonly Dictionary<string, BitmapSource> RegionCache = new Dictionary<string, BitmapSource>();
        private const int RegionCacheLimit = 1200;

        /// <summary>
        /// 카드 코드와 구간으로 크롭을 가져온다. 같은 카드·같은 구간은 한 번만 잘라 캐시를 쓴다.
        /// (예전에는 Refresh 마다(엔진에 146곳) 카드마다 새 CroppedBitmap 을 만들어 원본 픽셀을 복사했고,
        ///  이것들이 GC 파이널라이저를 타면서 렉이 쌓였다.)
        /// </summary>
        public static BitmapSource Region(string code, BitmapSource src, double y0, double y1)
        {
            if (src == null) return null;
            if (string.IsNullOrEmpty(code)) return CropVert(src, y0, y1);
            string key = code + "|" +
                y0.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                y1.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            BitmapSource hit;
            if (RegionCache.TryGetValue(key, out hit)) return hit;
            BitmapSource made = CropVert(src, y0, y1);
            if (made == null) return null;
            if (RegionCache.Count >= RegionCacheLimit) RegionCache.Clear();   // 상한을 둔다
            RegionCache[key] = made;
            return made;
        }

        private static BitmapSource CropVert(BitmapSource src, double y0, double y1)
        {
            int h = src.PixelHeight, w = src.PixelWidth;
            int top = (int)Math.Round(Math.Max(0, Math.Min(1, y0)) * h);
            int bottom = (int)Math.Round(Math.Max(0, Math.Min(1, y1)) * h);
            int height = Math.Max(1, bottom - top);
            if (top + height > h) height = h - top;
            var cb = new CroppedBitmap(src, new Int32Rect(0, top, w, height));
            cb.Freeze();
            return cb;
        }

        // ────────────────────────────────────────── 애니메이션

        /// <summary>
        /// 하스스톤식 피격 반응 — 맞은 방향 반대쪽으로 확 밀렸다가 흔들리며 제자리로 돌아온다.
        /// dirX/dirY 는 공격자가 날아온 방향(공격자→대상 단위벡터). 0이면 아래쪽으로 밀린다.
        /// </summary>
        public void PlayKnockback(double dirX, double dirY, int strength = 4)
        {
            double len = Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.01) { dirX = 0; dirY = 1; len = 1; }
            dirX /= len; dirY /= len;
            double amp = 7 + Math.Min(26, strength * 2.4);          // 피해 클수록 멀리 밀린다
            double dur = 230 + Math.Min(120, strength * 10);
            // 밀림 → 반동 → 잔흔들림 → 복귀
            double[] seq = { 0, 1, -0.42, 0.24, -0.1, 0 };
            double[] at = { 0, 0.12, 0.38, 0.6, 0.82, 1 };
            var ax = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            var ay = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            for (int i = 0; i < seq.Length; i++)
            {
                var t = TimeSpan.FromMilliseconds(dur * at[i]);
                ax.KeyFrames.Add(new EasingDoubleKeyFrame(seq[i] * amp * dirX, t,
                    new QuadraticEase { EasingMode = i == 1 ? EasingMode.EaseOut : EasingMode.EaseInOut }));
                ay.KeyFrames.Add(new EasingDoubleKeyFrame(seq[i] * amp * dirY, t,
                    new QuadraticEase { EasingMode = i == 1 ? EasingMode.EaseOut : EasingMode.EaseInOut }));
            }
            _shift.BeginAnimation(TranslateTransform.XProperty, ax);
            _shift.BeginAnimation(TranslateTransform.YProperty, ay);
            // 맞은 쪽으로 살짝 기울었다 돌아온다(수평 성분이 클수록 크게).
            double tiltAmp = Math.Max(-7, Math.Min(7, dirX * (3 + Math.Min(5, strength * 0.6))));
            if (Math.Abs(tiltAmp) > 0.4)
            {
                var ra = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                for (int i = 0; i < seq.Length; i++)
                    ra.KeyFrames.Add(new LinearDoubleKeyFrame(seq[i] * tiltAmp, TimeSpan.FromMilliseconds(dur * at[i])));
                _tilt.BeginAnimation(RotateTransform.AngleProperty, ra);
            }
            // 찌그러짐 — 순간적으로 살짝 눌렸다 펴진다.
            double squash = 1.0 - Math.Min(0.09, 0.02 + strength * 0.008);
            var sc = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            sc.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(0)));
            sc.KeyFrames.Add(new EasingDoubleKeyFrame(squash, TimeSpan.FromMilliseconds(dur * 0.16),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sc.KeyFrames.Add(new EasingDoubleKeyFrame(1.02, TimeSpan.FromMilliseconds(dur * 0.5),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            sc.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(dur)));
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        public void PlayShake(int strength = 4)
        {
            double amp = 3 + Math.Min(12, strength * 1.1);
            var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            double[] frames = { 0, amp, -amp, amp * 0.7, -amp * 0.7, amp * 0.4, -amp * 0.4, 0 };
            for (int i = 0; i < frames.Length; i++)
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(frames[i], TimeSpan.FromMilliseconds(i * 42)));
            _shift.BeginAnimation(TranslateTransform.XProperty, anim);
            var animY = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            for (int i = 0; i < frames.Length; i++)
                animY.KeyFrames.Add(new LinearDoubleKeyFrame(-frames[i] * 0.45, TimeSpan.FromMilliseconds(i * 42)));
            _shift.BeginAnimation(TranslateTransform.YProperty, animY);
        }

        /// <summary>
        /// v1.9.9 — 피격 깜불임. 사라졌다 나타나기를 여러 번 반복하고,
        /// 끝나면 반드시 원래 투명도(소진 카드는 ExhaustedOpacity)로 돌아온다.
        /// (예전에는 애니메이션 도중 화면을 다시 그리면 투명도가 낮은 값에 멈춰
        ///  영웅 카드가 사라진 것처럼 보였다 — 종료 시 복원 + 안전 타이머로 막는다.)
        /// </summary>
        public void PlayBlink(int times = 3)
        {
            double baseOpacity = Card != null && Card.Exhausted ? ExhaustedOpacity : 1.0;
            try
            {
                BeginAnimation(OpacityProperty, null);   // 앞서 돌던 투명도 애니메이션을 먼저 걼어 낸다
                Opacity = baseOpacity;

                int n = Math.Max(1, times);
                var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                for (int i = 0; i < n; i++)
                {
                    anim.KeyFrames.Add(new LinearDoubleKeyFrame(baseOpacity, TimeSpan.FromMilliseconds(i * 240)));
                    anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.12, TimeSpan.FromMilliseconds(i * 240 + 80)));
                    anim.KeyFrames.Add(new LinearDoubleKeyFrame(baseOpacity, TimeSpan.FromMilliseconds(i * 240 + 190)));
                }
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(baseOpacity, TimeSpan.FromMilliseconds(n * 240 + 40)));
                anim.Completed += (s, e) => RestoreOpacity();
                BeginAnimation(OpacityProperty, anim);

                // 안전망 — 도중에 화면이 다시 그려져 애니메이션이 끝나지 않아도 투명도가 남지 않는다.
                StartOpacityGuard(n * 240 + 320);
            }
            catch
            {
                Opacity = baseOpacity;
            }
        }

        /// <summary>v1.9.9 — 투명도 애니메이션을 지우고 지금 상태에 맞는 값으로 돌려놓는다.</summary>
        public void RestoreOpacity()
        {
            try
            {
                BeginAnimation(OpacityProperty, null);
                Opacity = Card != null && Card.Exhausted ? ExhaustedOpacity : 1.0;
            }
            catch { Opacity = 1.0; }
        }

        private System.Windows.Threading.DispatcherTimer _opacityGuard;

        /// <summary>v1.9.9 — 정해진 시간이 지나면 무조건 RestoreOpacity 를 부르는 안전 타이머.</summary>
        private void StartOpacityGuard(int ms)
        {
            try
            {
                if (_opacityGuard != null) _opacityGuard.Stop();
                _opacityGuard = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(Math.Max(60, ms))
                };
                System.Windows.Threading.DispatcherTimer t = _opacityGuard;
                t.Tick += (s, e) => { t.Stop(); RestoreOpacity(); };
                t.Start();
            }
            catch { }
        }

        public void PlayFlash(Brush color = null)
        {
            _flash.Background = color ?? Theme.Red;
            var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.78, TimeSpan.FromMilliseconds(60)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(420)));
            _flash.BeginAnimation(OpacityProperty, anim);
        }

        public void PlayPulse()
        {
            var anim = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.14, TimeSpan.FromMilliseconds(110)));
            anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(320)));
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        /// <summary>카드가 낼 때 — 저코스트는 툭, 고코스트는 쾅.</summary>
        public void PlayDrop(bool heavy)
        {
            _shift.BeginAnimation(TranslateTransform.YProperty, null);
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);

            var y = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            y.KeyFrames.Add(new LinearDoubleKeyFrame(heavy ? -70 : -36, TimeSpan.FromMilliseconds(0)));
            y.KeyFrames.Add(new EasingDoubleKeyFrame(heavy ? 16 : 8, TimeSpan.FromMilliseconds(heavy ? 260 : 190), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            y.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(heavy ? 180 : 120)));
            _shift.BeginAnimation(TranslateTransform.YProperty, y);

            var sc = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            sc.KeyFrames.Add(new LinearDoubleKeyFrame(heavy ? 1.35 : 1.12, TimeSpan.FromMilliseconds(0)));
            sc.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(heavy ? 380 : 240)));
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);

            if (heavy) PlayFlash(Theme.Gold);
        }

        /// <summary>제자리에서 살짝 커졌다 돌아오는 공격 모션 — 카드가 칸을 벗어나지 않는다.</summary>
        public void PlayScalePop(double factor)
        {
            if (factor <= 1.0) factor = 1.12;
            var pop = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(0)));
            pop.KeyFrames.Add(new EasingDoubleKeyFrame(factor, TimeSpan.FromMilliseconds(110), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(factor, TimeSpan.FromMilliseconds(200)));
            pop.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(170), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
            PlayFlash(Theme.Gold);
        }

        /// <summary>동료가 행동 대상으로 선택됐음을 보여 준다(공격/저지 대상 선택 대기).</summary>
        public void PlayFloat(bool on)
        {
            _floating = on;
            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            // v1.9.10 — 위로 떠오르지 않는다(카드가 칸 밖으로 잘리던 원인). 제자리에서 중심 기준으로만 살짝 확대한다.
            _lift.BeginAnimation(TranslateTransform.YProperty, null);
            _lift.Y = 0;
            double target = on ? 1.05 : HighlightScaleOf(HighlightState);
            var sc = new DoubleAnimation(_scale.ScaleX, target, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = ease,
                FillBehavior = FillBehavior.Stop
            };
            _scale.ScaleX = target;
            _scale.ScaleY = target;
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
            Panel.SetZIndex(this, on ? 260 : 0);
            if (on)
            {
                BorderBrush = Theme.Target;
                BorderThickness = new Thickness(4);
                _glowEdge.BorderBrush = Theme.Target;
                _glowEdge.Effect = new DropShadowEffect { Color = Colors.Gold, BlurRadius = 34, ShadowDepth = 0, Opacity = 0.95 };
                _glowEdge.BeginAnimation(OpacityProperty, PulseAnim(0.95));
            }
            else
            {
                BorderBrush = HighlightBrush(HighlightState);
                BorderThickness = new Thickness(HighlightState == HighlightKind.None ? 2 : 3);
                _glowEdge.BeginAnimation(OpacityProperty, null);
                _glowEdge.Opacity = 0;
            }
        }

        /// <summary>행동 대기 중인 동료가 대상 쪽으로 살짝 기울어 방향을 향한다.</summary>
        public void TiltToward(double angle)
        {
            var a = new DoubleAnimation(angle, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            _tilt.BeginAnimation(RotateTransform.AngleProperty, a);
        }

        /// <summary>카드가 직접 날아가 대상에게 부딪혔다 돌아오는 모션(실제 카드 이동).</summary>
        public void PlayTravel(double dx, double dy, bool heavy, Action onImpact, Action done = null)
        {
            int travel = heavy ? 210 : 250;
            var mx = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            mx.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(0)));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(dx * 0.96, TimeSpan.FromMilliseconds(travel), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(dx * 0.96, TimeSpan.FromMilliseconds(travel + 110)));
            mx.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(travel + 320), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            var my = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            my.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(0)));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(dy * 0.96, TimeSpan.FromMilliseconds(travel), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(dy * 0.96, TimeSpan.FromMilliseconds(travel + 110)));
            my.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(travel + 320), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            my.Completed += (s, e) => { if (done != null) done(); };

            var pop = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(0)));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(heavy ? 1.2 : 1.1, TimeSpan.FromMilliseconds(travel)));
            pop.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, TimeSpan.FromMilliseconds(travel + 320)));

            _lift.BeginAnimation(TranslateTransform.XProperty, mx);
            _lift.BeginAnimation(TranslateTransform.YProperty, my);
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

            if (onImpact != null)
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(60, travel - 10)) };
                t.Tick += (s, e) => { t.Stop(); onImpact(); };
                t.Start();
            }
        }

        public void ResetTravel()
        {
            _lift.BeginAnimation(TranslateTransform.XProperty, null);
            _lift.BeginAnimation(TranslateTransform.YProperty, null);
            _lift.X = 0;
            _lift.Y = 0;
        }

        /// <summary>오른쪽 화면 밖에서 손패로 슬라이드-인 한다(초기 위치는 RefreshHand 에서 미리 세팅).</summary>
        /// <param name="continuing">이미 날아오던 카드가 다시 그려진 경우 — 현재 위치/투명도에서 이어서(축소 없이) 들어온다.</param>
        public void SlideIn(int delayMs = 0, bool continuing = false)
        {
            double fromX = _shift.X;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var x = new DoubleAnimation(fromX, 0, TimeSpan.FromMilliseconds(360))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            _shift.BeginAnimation(TranslateTransform.XProperty, x);

            var fade = new DoubleAnimation(Opacity, 1.0, TimeSpan.FromMilliseconds(220))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs)
            };
            fade.Completed += (s, e) => { BeginAnimation(OpacityProperty, null); Opacity = 1.0; };
            BeginAnimation(OpacityProperty, fade);

            var sc = new DoubleAnimation(continuing ? 1.0 : 0.82, 1.0, TimeSpan.FromMilliseconds(320))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        /// <summary>덱 위치에서 손패로 날아 들어오는 연출.</summary>
        public void FlyIn(double dx, double dy, int delayMs)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var x = new DoubleAnimation(dx, 0, TimeSpan.FromMilliseconds(320))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            var y = new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(320))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            _shift.BeginAnimation(TranslateTransform.XProperty, x);
            _shift.BeginAnimation(TranslateTransform.YProperty, y);

            var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220)) { BeginTime = TimeSpan.FromMilliseconds(delayMs) };
            var sc = new DoubleAnimation(0.72, 1.0, TimeSpan.FromMilliseconds(300))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = ease
            };
            BeginAnimation(OpacityProperty, fade);
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        /// <summary>사라지는 연출 — 페이드 + 축소.</summary>
        public void PlayVanish(Action done = null)
        {
            var fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            var shrink = new DoubleAnimation(1.0, 0.55, TimeSpan.FromMilliseconds(360)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            fade.Completed += (s, e) => { if (done != null) done(); };
            BeginAnimation(OpacityProperty, fade);
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
        }
    }
}
