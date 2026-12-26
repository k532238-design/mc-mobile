using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 덱 빌딩 화면 — 왼쪽 카드 풀(성향 탭·필터·검색), 오른쪽 내 덱(영웅·비용 곡선·자원 분포·목록).
    /// v1.8.1 — 해금된 영웅만 · 영웅을 골라야 편집 가능 · 재판 카드 통합 · 고유 카드는 왼쪽 풀에 표시.
    /// </summary>
    public sealed partial class MainWindow
    {
        private DeckDefinition _deck;
        /// <summary>게임 시작 화면의 '나의 덱'에서 고른 저장된 덱.</summary>
        private SavedDeck _savedDeck;
        private Faction _deckAspectTab = Faction.Justice;
        private string _deckTypeFilter = "전체";
        private string _deckCostFilter = "전체";
        /// <summary>자원 필터 — 정신/육체/에너지/만능(v1.8.3).</summary>
        private string _deckResFilter = "전체";
        private static readonly string[] ResFilters = { "전체", "정신", "육체", "에너지", "만능" };
        private string _deckSearch = "";
        /// <summary>웨이브 필터(전체 / Wave1 ~ Wave11).</summary>
        private string _deckWaveFilter = "전체";
        private static readonly string[] WaveFilters =
        {
            "전체", "Wave1", "Wave2", "Wave3", "Wave4", "Wave5", "Wave6",
            "Wave7", "Wave8", "Wave9", "Wave10", "Wave11"
        };
        private bool _showSignature;
        /// <summary>숙적세트 보기 — 고유카드 보기와 상호 배타.</summary>
        private bool _showNemesis;
        /// <summary>덱 빌딩 첫 화면(내 덱 목록)인지 — 편집 화면과 구분한다.</summary>
        private bool _deckListMode = true;

        // 다시 그릴 때마다 갱신하는 조각들
        private WrapPanel _poolPanel;
        private StackPanel _deckRows;
        private StackPanel _curvePanel;
        private StackPanel _resPanel;
        private TextBlock _deckTotalText;
        /// <summary>v1.9.0 — 스파이더우먼 두 성향 장수 균형 표시.</summary>
        private TextBlock _deckBalanceText;
        private TextBlock _deckListHeader;
        private Border _signatureToggle;
        private Border _nemesisToggle;
        private TextBox _deckNameBox;
        private string _deckSavedPath = "";

        private static readonly string[] TypeFilters = { "전체", "동료", "업그레이드", "서포트", "이벤트", "자원" };
        private static readonly string[] CostFilters = { "전체", "0", "1", "2", "3+" };

        /// <summary>
        /// 필터 버튼 한 칸 — v1.8.4. 예전에는 선택 상태를 만들 때만 칠하고 끝내서, 버튼을 눌러도
        /// (풀만 다시 그러므로) 하이라이트가 바뀌지 않았다. 칸을 들고 있다가 클릭 때 다시 칠한다.
        /// </summary>
        private sealed class FilterChip
        {
            public Border Box;
            public TextBlock Label;
            public Func<bool> IsSelected;
            public Brush Accent;
        }

        private static FilterChip FilterButton(string text, Func<bool> isSelected, Brush accent, bool wide)
        {
            return FilterButton(text, null, isSelected, accent, wide);
        }

        /// <summary>
        /// v1.9.6 — 필터 칩도 8각 모따기(ChamferButton)로 통일. 자원 칩은 확정 아이콘(res_*.png)을 앞에 붙인다.
        /// </summary>
        private static FilterChip FilterButton(string text, string iconRel, Func<bool> isSelected, Brush accent, bool wide)
        {
            var label = Theme.Txt(text, 13, Theme.Dim, true);
            UIElement child = label;
            if (!string.IsNullOrEmpty(iconRel))
            {
                Image icon = UiAssets.Icon(iconRel, 14);
                if (icon != null)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    icon.Margin = new Thickness(0, 0, 5, 0);
                    icon.VerticalAlignment = VerticalAlignment.Center;
                    row.Children.Add(icon);
                    row.Children.Add(label);
                    child = row;
                }
            }
            var box = new ChamferButton
            {
                Background = Theme.Alpha(Theme.PanelBg2, 0.8),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1.4),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(wide ? 14 : 11, 6, wide ? 14 : 11, 6),
                Margin = new Thickness(wide ? 0 : 6, 0, wide ? 6 : 0, 0),
                Cursor = Cursors.Hand,
                Child = child
            };
            return new FilterChip { Box = box, Label = label, IsSelected = isSelected, Accent = accent };
        }

        /// <summary>v1.8.5 — 필터 묶음(비용 전체·자원 전체)을 감싸는 박스 — 어디까지가 한 묶음인지 보이게.</summary>
        private static Border FilterGroup(UIElement inner)
        {
            return new ChamferButton
            {
                Background = Theme.Alpha(Theme.Ink, 0.32),
                BorderBrush = Theme.Alpha(Theme.Line, 0.95),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = inner
            };
        }

        /// <summary>필터 버튼 전부를 지금 선택 상태로 다시 칠한다(테두리 2.5 + 색 배경).</summary>
        private static void ApplyFilterChipVisuals(List<FilterChip> chips)
        {
            if (chips == null) return;
            foreach (FilterChip c in chips)
            {
                bool sel = c.IsSelected != null && c.IsSelected();
                c.Box.Background = sel ? Theme.Alpha(c.Accent, 0.34) : Theme.Alpha(Theme.PanelBg2, 0.8);
                c.Box.BorderBrush = sel ? c.Accent : Theme.Line;
                c.Box.BorderThickness = new Thickness(sel ? 2.5 : 1);
                c.Label.Foreground = sel ? Theme.Text : Theme.Dim;
            }
        }

        private static Faction FactionFromKo(string ko)
        {
            switch (ko)
            {
                case "정의": return Faction.Justice;
                case "지휘": return Faction.Leadership;
                case "공격": return Faction.Aggression;
                case "보호": return Faction.Protection;
                case "Pool": case "pool": return Faction.Pool;   // v3.16.3 — 'Pool 성향
                default: return Faction.Basic;
            }
        }

        private static Brush FactionBrush(Faction f)
        {
            switch (f)
            {
                case Faction.Justice: return Theme.Justice;
                case Faction.Leadership: return Theme.Blue;
                case Faction.Aggression: return Theme.Red;
                case Faction.Protection: return Theme.Green;
                case Faction.Pool: return Theme.Pool;   // v3.16.3 — 'Pool 성향(분홍)
                case Faction.Basic: return Theme.Dim;
                default: return Theme.Dim;
            }
        }

        /// <summary>
        /// v1.9.9 — 덱의 성향(이중 요원은 두 개).
        ///   · 스파이더우먼처럼 영웅이 두 성향("공격+정의")을 쓰면 그 두 개를 순서대로 쓴다.
        ///     (고유 카드에 다른 성향 카드가 섞여 있어 '담긴 카드'로 세면 네 개가 나온다.)
        ///   · 일반 영웅은 덱에 담긴 성향을 쓰고, 공용뿐이면 영웅의 성향으로 물러난다.
        /// </summary>
        private static List<Faction> AspectsOf(DeckDefinition deck, HeroDeckInfo hero)
        {
            var list = new List<Faction>();
            string ko = hero != null ? hero.Faction : "";
            if (!string.IsNullOrEmpty(ko) && ko.Contains("+"))
            {
                foreach (string part in ko.Split('+'))
                {
                    Faction f = FactionFromKo(part.Trim());
                    if (f != Faction.Basic && !list.Contains(f)) list.Add(f);
                }
                if (list.Count > 0) return list;
            }
            Faction aspect = deck != null && deck.Aspect != Faction.Basic ? deck.Aspect : FactionFromKo(ko);
            if (aspect != Faction.Basic) list.Add(aspect);
            return list;
        }

        /// <summary>v1.9.9 — 성향 목록으로 만드는 테두리 색 — 두 개면 세로 반반.</summary>
        private static Brush AspectBorder(List<Faction> aspects)
        {
            if (aspects == null || aspects.Count == 0) return Theme.Line;
            if (aspects.Count >= 2) return Theme.Split2(FactionBrush(aspects[0]), FactionBrush(aspects[1]));
            return FactionBrush(aspects[0]);
        }

        /// <summary>v1.9.9 — 성향 표기("보호" / "공격+정의").</summary>
        private static string AspectLabel(List<Faction> aspects)
        {
            if (aspects == null || aspects.Count == 0) return DeckRules.FactionKo(Faction.Basic);
            return string.Join("+", aspects.Select(DeckRules.FactionKo));
        }

        /// <summary>v1.9.9 — 성향 글자 색 — 두 개면 글자도 세로 반반으로 나른다.</summary>
        private static Brush AspectTextBrush(List<Faction> aspects)
        {
            if (aspects == null || aspects.Count == 0) return Theme.Dim;
            if (aspects.Count >= 2) return Theme.Split2(FactionBrush(aspects[0]), FactionBrush(aspects[1]));
            return FactionBrush(aspects[0]);
        }

        private string TypeFilterName(CardType t)
        {
            switch (t)
            {
                case CardType.Ally: return "동료";
                case CardType.Upgrade: return "업그레이드";
                case CardType.Support: return "서포트";
                case CardType.Event: return "이벤트";
                case CardType.Resource: return "자원";
                default: return "";
            }
        }

        // ────────────────────────────────────────── 화면

        /// <summary>덱 빌딩 진입 — 먼저 내 덱 목록(+ 빈칸 카드)을 보여 준다(v1.8.2).</summary>
        private void ShowDeckBuilder()
        {
            CardHover.InGame = false;   // 인게임이 아님 — 영웅 상세 두 면 모두 활성
            CardHover.CurrentForm = null;
            CardHover.LiveGame = null;
            // 데드풀 미해금이면 'Pool 탭 자체를 숨기므로, 선택돼 있던 탭도 되돌린다.
            if (_deckAspectTab == Faction.Pool && (_progress == null || !_progress.IsHeroUnlocked("deadpool")))
                _deckAspectTab = Faction.Justice;
            if (_deckListMode) { ShowDeckListScreen(); return; }
            ShowDeckEditor();
        }

        /// <summary>내 덱 목록 화면 — 덱 카드를 누르면 편집, 쓰레기통 아이콘으로 삭제, NEW DECK 칸으로 새 덱.</summary>
        private void ShowDeckListScreen()
        {
            RemoveMenu();
            if (_progress == null) _progress = Progress.CreateNew();
            _nav.Go(MenuScreen.DeckBuilder);

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // v1.9.6 — 상단 바(모따기 9-슬라이스) + BACK 하나로 통일.
            // v1.9.7 — 제목은 영어로(DECK BUILDER).
            var bar = MenuChrome.TopBar("DECK BUILDER", Theme.Gold, MenuChrome.Back(NavBack, Theme.Gold, true));
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            var wrap = new WrapPanel();
            foreach (SavedDeck sd in DeckStore.List())
                wrap.Children.Add(MyDeckTile(sd));
            wrap.Children.Add(NewDeckTile());

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = wrap
            };
            var panel = MenuChrome.Panel(scroll, new Thickness(0, 12, 0, 0));
            Grid.SetRow(panel, 1);
            root.Children.Add(panel);

            layer.Children.Add(root);
            BringHoverToFront();
        }

        /// <summary>v1.9.10 — 타일 바깥 폭 = 영웅 카드 크기(196). 좌우는 테두리만큼 — 카드가 타일 폭을 꽉 채운다.</summary>
        private const double MyDeckTileW = 196;
        private const double MyDeckTilePadY = 8;                                  // 위아래 여백
        private const double MyDeckTileCardW = MyDeckTileW - 4;                   // 테두리 2px×2
        private const double MyDeckTileTextInset = 6;                             // 글자만 안쪽으로 살짝

        /// <summary>내 덱 한 칸 — 영웅 카드 + [이름 / 성향 / 장수] + 삭제 버튼.</summary>
        private UIElement MyDeckTile(SavedDeck sd)
        {
            HeroDeckInfo hero = CardDatabase.HeroDeck(sd.Deck != null ? sd.Deck.HeroKey : "");
            var sp = new StackPanel { Width = MyDeckTileCardW };

            // v1.9.9 — 카드·타일 테두리를 성향 색으로. 성향이 둘이면 세로 절반씩 나눈다.
            List<Faction> aspects = AspectsOf(sd.Deck, hero);
            Brush frame = AspectBorder(aspects);

            if (hero != null)
            {
                var cv = new CardView(new Card(CardDatabase.Get(hero.Hero)), MyDeckTileCardW, false, true, CardCrop.Hand)
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    OverlayZoom = true,
                    BorderBrushOverride = frame,       // v1.9.9 — 히어로 카드 테두리도 성향 색
                    BorderThickness = new Thickness(2.5)
                };
                cv.RefreshVisual();
                cv.Hovered += v =>
                {
                    CardHover.InGame = false;
                    CardHover.LiveGame = null;   // v1.9.13 — 게임 밖에서는 보드 수치를 쓰지 않는다
                    CardHover.CurrentForm = null;   // 덱 빌더 상세 — 일상·히어로 모두 활성 표시
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(hero.Hero)), v);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                cv.Clicked += v => OpenSavedDeck(sd);
                sp.Children.Add(cv);
            }

            // v1.9.9 — 세 줄(덱 명칭 / 성향 / 장수)을 모두 좌측 정렬(타일 안쪽 왼쪽 끝).
            var nameText = Theme.Txt(string.IsNullOrWhiteSpace(sd.Name) ? "내 덱" : sd.Name, 15.5, Theme.Text, true);
            nameText.HorizontalAlignment = HorizontalAlignment.Left;
            nameText.TextAlignment = TextAlignment.Left;
            nameText.TextWrapping = TextWrapping.NoWrap;
            nameText.TextTrimming = TextTrimming.CharacterEllipsis;
            nameText.MaxWidth = MyDeckTileCardW - MyDeckTileTextInset * 2;
            nameText.Margin = new Thickness(MyDeckTileTextInset, 10, MyDeckTileTextInset, 0);
            sp.Children.Add(nameText);

            var aspectText = Theme.Txt(AspectLabel(aspects), 13.5, AspectTextBrush(aspects), true);
            aspectText.HorizontalAlignment = HorizontalAlignment.Left;
            aspectText.TextAlignment = TextAlignment.Left;
            aspectText.Margin = new Thickness(MyDeckTileTextInset, 3, MyDeckTileTextInset, 0);
            sp.Children.Add(aspectText);

            // v1.9.9 — 장수는 보호(초록)와 구분되는 중립 회백색. 잘못된 덱만 빨강.
            bool valid = sd.Check != null && sd.Check.Valid;
            var countText = Theme.Num(sd.Total + "장", 12.5, valid ? Theme.Hex("#D6DCE8") : Theme.Red);
            countText.HorizontalAlignment = HorizontalAlignment.Left;
            countText.TextAlignment = TextAlignment.Left;
            countText.Margin = new Thickness(MyDeckTileTextInset, 2, MyDeckTileTextInset, 0);
            sp.Children.Add(countText);

            var b = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.9),
                BorderBrush = frame,                       // v1.9.9 — 타일 테두리도 성향 색
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(0, MyDeckTilePadY, 0, MyDeckTilePadY),
                Margin = new Thickness(0),
                // v1.9.10 — WrapPanel 이 줄 높이에 맞춰 타일을 늘리지 않게 한다('40장' 아래 빈 공간 제거).
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseEnter += (s2, e) => b.BorderBrush = Theme.Gold;
            b.MouseLeave += (s2, e) => b.BorderBrush = frame;
            b.MouseLeftButtonUp += (s2, e) =>
            {
                Audio.Play(SoundKind.Click);
                OpenSavedDeck(sd);
            };

            // v1.9.7 — 삭제 버튼: '×' 글자 → 쓰레기통 아이콘. 카드(박스) 경계 안쪽에 둔다.
            var del = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(8),
                Background = Theme.Alpha(Theme.Ink, 0.92),
                BorderBrush = Theme.Alpha(Theme.Red, 0.85),
                BorderThickness = new Thickness(1.6),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 8, 8, 0),   // 타일 테두리 안쪽
                Cursor = Cursors.Hand,
                ToolTip = Theme.Tip("덱 삭제", "이 덱을 지웁니다.", Theme.Red),
                Child = Theme.TrashIcon(16, Theme.Red)
            };
            del.MouseLeftButtonUp += (s2, e) =>
            {
                e.Handled = true;
                Audio.Play(SoundKind.Click);
                ShowConfirm("덱 삭제", Josa.Eul((string.IsNullOrWhiteSpace(sd.Name) ? "내 덱" : sd.Name)) + " 삭제할까요?",
                    "삭제", () =>
                    {
                        try { DeckStore.Delete(sd.Path); } catch { }
                        ShowDeckListScreen();
                    });
            };

            // v1.9.10 — 바깥 여백은 host 가 갖고, b 는 여백 없이 host 를 꽉 채운다.
            //   (예전에는 b 의 오른쪽 Margin 16 때문에 host 가 16px 넓어져 쓰레기통이 테두리 밖으로 4px 삐져나갔다.)
            var host = new Grid
            {
                Margin = new Thickness(0, 0, 16, 16),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            host.Children.Add(b);
            Panel.SetZIndex(del, 5);   // 영웅 카드 이미지보다 앞에 보이게
            host.Children.Add(del);   // 타일 안쪽 오른쪽 위(여백 8) — 테두리 밖으로 나가지 않는다
            return host;
        }

        /// <summary>덱 빌딩 + 빈칸 — 항상 영웅 선택부터 새로 시작한다.</summary>
        private UIElement NewDeckTile()
        {
            var sp = new StackPanel { Width = MyDeckTileCardW, VerticalAlignment = VerticalAlignment.Center };
            var plus = Theme.Txt("+", 64, Theme.Dim, true);
            plus.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(plus);
            var label = Theme.Txt("NEW DECK", 17, Theme.Dim, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(label);

            var b = new Border
            {
                Width = MyDeckTileW,
                Height = MyDeckTileCardW * (324.0 / 300.0) + 88,   // 덱 타일과 같은 높이
                VerticalAlignment = VerticalAlignment.Top,
                Background = Theme.Alpha(Theme.PanelBg, 0.55),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 16, 16),
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseEnter += (s, e) => b.BorderBrush = Theme.Blue;
            b.MouseLeave += (s, e) => b.BorderBrush = Theme.Line;
            b.MouseLeftButtonUp += (s, e) =>
            {
                Audio.Play(SoundKind.Click);
                StartNewDeck();
            };
            return b;
        }

        /// <summary>새 덱 — 이전 작업 상태 없이 영웅 선택부터 초기화.</summary>
        private void StartNewDeck()
        {
            _deck = NewEmptyDeck();
            _deckSavedPath = "";
            _deckAspectTab = Faction.Justice;
            _showSignature = false;
            _showNemesis = false;
            _deckListMode = false;
            ShowDeckBuilder();
        }

        private void OpenSavedDeck(SavedDeck sd)
        {
            if (sd == null || sd.Deck == null) return;
            _deck = sd.Deck;
            _deckSavedPath = sd.Path;
            _deckAspectTab = sd.Deck.Aspect == Faction.Basic ? Faction.Justice : sd.Deck.Aspect;
            _showSignature = false;
            _showNemesis = false;
            _deckListMode = false;
            ShowDeckBuilder();
        }

        private void ShowDeckEditor()
        {
            RemoveMenu();
            if (_deck == null) _deck = NewEmptyDeck();
            _nav.Go(MenuScreen.DeckBuilder);

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // ── 상단 바 — 아래 두 창의 양끝과 가로 폭 일치. 오른쪽 버튼 순서: BACK → MarvelCDB → NEW → SAVE
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            // v1.9.7 — BACK·NEW 를 눈에 띄게(테두리 색 + 굵게 + 바깥 광택).
            Border back = MenuChrome.Back(BackToDeckList, Theme.Gold, true);
            buttons.Children.Add(back);
            buttons.Children.Add(MenuChrome.BarButton("MarvelCDB", ShowMarvelCdbDialog, Theme.Blue));
            buttons.Children.Add(MenuChrome.BarButton("NEW", StartNewDeck, Theme.Sky, true));
            buttons.Children.Add(MenuChrome.BarButton("SAVE", SaveDeckClicked, Theme.Gold));

            var bar = MenuChrome.TopBar("DECK BUILDER", Theme.Gold, buttons);
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            // ── 본문 (왼쪽 카드 풀 / 오른쪽 내 덱) — 오른쪽 창을 좁히고 왼쪽을 넓힌다.
            var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(350) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            var pool = BuildPoolPanel();
            Grid.SetColumn(pool, 0);
            body.Children.Add(pool);
            var side = BuildDeckPanel();
            Grid.SetColumn(side, 1);
            body.Children.Add(side);

            layer.Children.Add(root);
            BringHoverToFront();

            RefreshPool();
            RefreshDeckPanel();
        }

        /// <summary>편집기를 나가 내 덱 목록으로.</summary>
        private void BackToDeckList()
        {
            _deckListMode = true;
            ShowDeckListScreen();
        }

        /// <summary>새 덱 — 영웅은 아직 고르지 않은 빈 상태로 시작한다(영웅을 골라야 편집 가능).</summary>
        private DeckDefinition NewEmptyDeck()
        {
            return new DeckDefinition { Name = "새 덱", HeroKey = "" };
        }

        private bool DeckHeroChosen
        {
            get
            {
                if (_deck == null || string.IsNullOrEmpty(_deck.HeroKey)) return false;
                HeroDeckInfo hd = CardDatabase.HeroDeck(_deck.HeroKey);
                return hd != null && hd.Key == _deck.HeroKey;      // HeroDeck 는 못 찾으면 첫 영웅을 돌려주므로 키를 확인한다
            }
        }

        // ────────────────────────────────────────── 왼쪽: 카드 풀

        /// <summary>v1.9.6 — 자원 이름 → 확정 아이콘(res_*.png).</summary>
        private static string ResIcon(string ko)
        {
            switch (ko)
            {
                case "정신": return "res/res_mental.png";
                case "육체": return "res/res_physical.png";
                case "에너지": return "res/res_energy.png";
                case "만능": return "res/res_wild.png";
                default: return null;
            }
        }

        /// <summary>v1.9.6 — 자원 색: 정신=파랑 · 육체=빨강 · 에너지=노랑 · 만능=초록.</summary>
        private static Brush ResBrush(string ko)
        {
            switch (ko)
            {
                case "정신": return Theme.Blue;
                case "육체": return Theme.Red;
                case "에너지": return Theme.Gold;
                case "만능": return Theme.Green;
                default: return Theme.Gold;
            }
        }

        private FrameworkElement BuildPoolPanel()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // 성향 탭 — 뒤의 색깔 괄호 없이 이름만. v1.9.6 — 모따기 칩
            var aspectTabs = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (Faction f in DeckRules.Aspects)
            {
                // 'Pool 성향은 데드풀 영웅 팩 해금 후에만 탭을 보여 준다.
                if (f == Faction.Pool && (_progress == null || !_progress.IsHeroUnlocked("deadpool")))
                    continue;
                Faction fac = f;
                bool sel = _deckAspectTab == fac;
                Brush c = FactionBrush(fac);
                var tab = new ChamferButton
                {
                    Background = sel ? Theme.Alpha(c, 0.30) : Theme.Alpha(c, 0.10),
                    BorderBrush = sel ? c : Theme.Alpha(c, 0.55),
                    BorderThickness = new Thickness(sel ? 2 : 1.4),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(20, 10, 20, 10),
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand,
                    Child = Theme.Txt(DeckRules.FactionKo(fac), 15.5, sel ? Theme.Text : Theme.Alpha(c, 0.92), true)
                };
                tab.MouseLeftButtonUp += (s, e) =>
                {
                    Audio.Play(SoundKind.Click);
                    // 2026-12-26 — 다른 성향 탭을 누르면 확인창을 띄우고, 수락하면
                    // 기존 성향 카드를 빼고 성향을 바꾼다. 취소하면 탭도 덱도 그대로다.
                    int removes = DeckRules.AspectSwitchRemoveCount(_deck, fac);
                    if (removes > 0)
                    {
                        ShowConfirm("성향 변경",
                            $"성향을 {DeckRules.FactionKo(fac)}으로 변경하시겠습니까?\n기존 성향 카드 {removes}장이 제거됩니다.",
                            "변경한다", () =>
                            {
                                DeckRules.SwitchAspect(_deck, fac);
                                _deckAspectTab = fac;
                                _showSignature = false;
                                _showNemesis = false;
                                ShowDeckBuilder();
                            });
                        return;
                    }
                    _deckAspectTab = fac;
                    _showSignature = false;
            _showNemesis = false;
                    ShowDeckBuilder();
                };
                aspectTabs.Children.Add(tab);
            }
            Grid.SetRow(aspectTabs, 0);
            g.Children.Add(aspectTabs);

            // 필터 줄 — v1.8.4: 두 줄로 나누고(넘치면 줄바꿈), 지금 고른 버튼을 확실히 칠한다.
            var filters = new StackPanel { Margin = new Thickness(0, 12, 0, 10) };
            var chips = new List<FilterChip>();

            // ① 종류(전체 · 동료 ~ 자원) + 검색 — 한 줄
            var filterRow1 = new Grid();
            filterRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var types = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (string t in TypeFilters)
            {
                string val = t;
                var chip = FilterButton(val, () => _deckTypeFilter == val, Theme.Blue, true);
                chip.Box.MouseLeftButtonUp += (s, e) =>
                {
                    _deckTypeFilter = val;
                    Audio.Play(SoundKind.Click);
                    ApplyFilterChipVisuals(chips);
                    RefreshPool();
                };
                types.Children.Add(chip.Box);
                chips.Add(chip);
            }
            Grid.SetColumn(types, 0);
            filterRow1.Children.Add(types);

            // 검색
            var searchBox = new Grid { Width = 220, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var tb = new TextBox
            {
                Text = _deckSearch,
                Background = Theme.Alpha(Theme.Ink, 0.6),
                Foreground = Theme.Text,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 10, 7),
                FontSize = 14,
                FontFamily = Theme.Font,
                CaretBrush = Theme.Text
            };
            var watermark = Theme.Txt("검색", 14, Theme.Dim);
            watermark.Margin = new Thickness(11, 0, 0, 0);
            watermark.IsHitTestVisible = false;
            watermark.VerticalAlignment = VerticalAlignment.Center;
            watermark.Visibility = string.IsNullOrEmpty(_deckSearch) ? Visibility.Visible : Visibility.Collapsed;
            tb.TextChanged += (s, e) =>
            {
                _deckSearch = tb.Text ?? "";
                watermark.Visibility = string.IsNullOrEmpty(_deckSearch) ? Visibility.Visible : Visibility.Collapsed;
                RefreshPool();
            };
            searchBox.Children.Add(tb);
            searchBox.Children.Add(watermark);
            Grid.SetColumn(searchBox, 1);
            filterRow1.Children.Add(searchBox);
            filters.Children.Add(filterRow1);

            // ② 비용 · 자원 — 다음 줄(간격을 두고 분리)
            var filterRow2 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };

            var costs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            costs.Children.Add(Theme.Txt("비용", 13, Theme.Dim));
            foreach (string t in CostFilters)
            {
                string val = t;
                var chip = FilterButton(val, () => _deckCostFilter == val, Theme.Gold, false);
                chip.Box.MouseLeftButtonUp += (s, e) =>
                {
                    _deckCostFilter = val;
                    Audio.Play(SoundKind.Click);
                    ApplyFilterChipVisuals(chips);
                    RefreshPool();
                };
                costs.Children.Add(chip.Box);
                chips.Add(chip);
            }
            filterRow2.Children.Add(FilterGroup(costs));

            // 자원 필터 — 전체 / 정신 / 육체 / 에너지 / 만능 (확정 아이콘 + 자원 색)
            var resources = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            resources.Children.Add(Theme.Txt("자원", 13, Theme.Dim));
            foreach (string t in ResFilters)
            {
                string val = t;
                Brush rc = ResBrush(val);
                var chip = FilterButton(val, ResIcon(val), () => _deckResFilter == val, rc, false);
                chip.Box.MouseLeftButtonUp += (s2, e2) =>
                {
                    _deckResFilter = val;
                    Audio.Play(SoundKind.Click);
                    ApplyFilterChipVisuals(chips);
                    RefreshPool();
                };
                resources.Children.Add(chip.Box);
                chips.Add(chip);
            }
            filterRow2.Children.Add(FilterGroup(resources));

            filters.Children.Add(filterRow2);

            // 웨이브 필터 — 전체 + 해금된 웨이브만(카드팩 코드 기준). 칩이 최대 12개라 전용 줄에
            // 콤팩트하게(작은 글자·좁은 여백) 한 줄로 배치한다.
            var unlockedWaves = DeckRules.UnlockedWaves(_progress);
            if (_deckWaveFilter != "전체" &&
                (!_deckWaveFilter.StartsWith("Wave") ||
                 !int.TryParse(_deckWaveFilter.Substring(4), out int selectedWave) ||
                 !unlockedWaves.Contains(selectedWave)))
                _deckWaveFilter = "전체";
            var filterRow3 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var waves = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            waves.Children.Add(Theme.Txt("웨이브", 13, Theme.Dim));
            foreach (string t in WaveFilters.Where(t => t == "전체" ||
                         (int.TryParse(t.Substring(4), out int wave) && unlockedWaves.Contains(wave))))
            {
                string val = t;
                var chip = FilterButton(val, () => _deckWaveFilter == val, Theme.Purple, false);
                chip.Label.FontSize = 11.5;
                chip.Box.Padding = new Thickness(6, 4, 6, 4);
                chip.Box.Margin = new Thickness(3, 0, 0, 0);
                chip.Box.MouseLeftButtonUp += (s2, e2) =>
                {
                    _deckWaveFilter = val;
                    Audio.Play(SoundKind.Click);
                    ApplyFilterChipVisuals(chips);
                    RefreshPool();
                };
                waves.Children.Add(chip.Box);
                chips.Add(chip);
            }
            filterRow3.Children.Add(FilterGroup(waves));
            filters.Children.Add(filterRow3);

            ApplyFilterChipVisuals(chips);   // 첫 그리기에도 선택 상태를 칠한다

            Grid.SetRow(filters, 1);
            g.Children.Add(filters);

            _poolPanel = new WrapPanel { Orientation = Orientation.Horizontal };
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _poolPanel,
                Padding = new Thickness(0, 2, 6, 2)
            };
            Grid.SetRow(scroll, 2);
            g.Children.Add(scroll);

            // v1.9.6 — 창도 9-슬라이스 모따기 패널(대각선 안쪽에서 내용 시작).
            return MenuChrome.Panel(g, new Thickness(0, 0, 12, 0), new Thickness(34, 30, 34, 22));
        }

        private void RefreshPool()
        {
            if (_poolPanel == null) return;
            UiTree.Clear(_poolPanel);

            if (!DeckHeroChosen)
            {
                var pick = Theme.Txt("영웅을 먼저 선택하세요.", 16, Theme.Dim, true);
                pick.Margin = new Thickness(14);
                _poolPanel.Children.Add(pick);
                return;
            }

            string q = (_deckSearch ?? "").Trim();

            // 숙적세트 보기 — 의무 → 숙적 하수인 → 부가 음모 → 배신 순. 가로 카드는 원래 방향으로 옆 카드와 너비를 맞춘다.
            if (_showNemesis)
            {
                foreach (DeckEntry e in NemesisEntries())
                {
                    if (!CardDatabase.All.ContainsKey(e.Code)) continue;
                    _poolPanel.Children.Add(PoolTile(CardDatabase.Get(e.Code), true, "숙적세트 (읽기 전용)", true));
                }
                if (_poolPanel.Children.Count == 0)
                {
                    var none = Theme.Txt("숙적세트가 없습니다.", 13, Theme.Dim);
                    none.Margin = new Thickness(10);
                    _poolPanel.Children.Add(none);
                }
                return;
            }

            // 고유 카드 보기 — 왼쪽 카드 풀에 그 영웅의 고유 카드를 보여 준다.
            if (_showSignature)
            {
                foreach (DeckEntry e in DeckRules.Signature(_deck.HeroKey))
                {
                    if (!CardDatabase.All.ContainsKey(e.Code)) continue;
                    _poolPanel.Children.Add(PoolTile(CardDatabase.Get(e.Code), true));
                }
                if (_poolPanel.Children.Count == 0)
                {
                    var none = Theme.Txt("고유 카드가 없습니다.", 13, Theme.Dim);
                    none.Margin = new Thickness(10);
                    _poolPanel.Children.Add(none);
                }
                return;
            }

            List<CardDef> pool = DeckRules.Pool(_progress);
            foreach (CardDef d in pool.OrderBy(d => d.Cost < 0 ? 99 : d.Cost).ThenBy(d => d.Ko))
            {
                // v3.13.11 — 영웅 고유 카드는 그 영웅의 덱에 자동으로 들어간다(다른 영웅은 쓸 수 없다).
                // 예전에는 스파이더우먼의 성향 이벤트 4장(04035~04038)이 모든 영웅의 풀에 보였다.
                if (DeckRules.IsIdentitySpecific(d)) continue;

                // 성향 탭은 그 성향 카드만 — 공용 카드는 '공용' 탭에서만 보인다.
                // v3.12 — 사이클롭스는 [[엑스맨]] 동료를 성향과 무관하게 넣을 수 있어 모든 탭에 보여 준다.
                bool cyclopsXM = DeckRules.IsCyclops(_deck.HeroKey) && DeckRules.IsAnyAspectXMenAlly(d);
                if (d.Faction != _deckAspectTab && !cyclopsXM) continue;

                if (_deckTypeFilter != "전체" && TypeFilterName(d.Kind) != _deckTypeFilter) continue;

                if (_deckCostFilter != "전체")
                {
                    if (d.Cost < 0) continue;
                    switch (_deckCostFilter)
                    {
                        case "0": if (d.Cost != 0) continue; break;
                        case "1": if (d.Cost != 1) continue; break;
                        case "2": if (d.Cost != 2) continue; break;
                        case "3+": if (d.Cost < 3) continue; break;
                    }
                }
                if (_deckResFilter != "전체")
                {
                    string want = _deckResFilter == "정신" ? "mental" : _deckResFilter == "육체" ? "physical"
                        : _deckResFilter == "에너지" ? "energy" : "wild";
                    if (!d.Res.Contains(want)) continue;
                }
                // Wave1 ~ Wave11 필터(카드팩 코드 기준)
                if (_deckWaveFilter != "전체" && _deckWaveFilter.Length > 4)
                {
                    int wantWave;
                    if (int.TryParse(_deckWaveFilter.Substring(4), out wantWave) &&
                        DeckRules.WaveOf(d) != wantWave) continue;
                }
                // 검색은 이름·본문뿐 아니라 특성(테크/Tech)·키워드까지 본다(2026-12-26).
                if (q.Length > 0 && !DeckRules.SearchMatches(d, q)) continue;
                _poolPanel.Children.Add(PoolTile(d, false));
            }
            if (_poolPanel.Children.Count == 0)
            {
                var empty = Theme.Txt("조건에 맞는 카드가 없습니다.", 13, Theme.Dim);
                empty.Margin = new Thickness(10);
                _poolPanel.Children.Add(empty);
            }
        }

        /// <summary>이 영웅의 의무 + 숙적세트 — 의무 → 숙적 하수인 → 부가 음모 → 배신 → 나머지 순.</summary>
        private List<DeckEntry> NemesisEntries()
        {
            var list = new List<DeckEntry>();
            if (!DeckHeroChosen) return list;
            HeroDeckInfo h = CardDatabase.HeroDeck(_deck.HeroKey);
            if (h == null) return list;
            var codes = new List<string>();
            if (!string.IsNullOrEmpty(h.Obligation)) codes.Add(h.Obligation);
            foreach (string code in CardDatabase.NemesisSet(_deck.HeroKey))
                if (!codes.Contains(code)) codes.Add(code);
            int Rank(string code)
            {
                if (code == h.Obligation) return 0;
                if (!CardDatabase.All.TryGetValue(code, out CardDef d)) return 9;
                if (code == h.NemesisMinion) return 1;
                if (d.Kind == CardType.Obligation) return 2;
                if (d.Kind == CardType.Minion) return 3;
                if (code == h.NemesisScheme) return 4;
                if (d.Kind == CardType.SideScheme) return 5;
                if (d.Kind == CardType.Treachery) return 6;
                if (d.Kind == CardType.Attachment) return 7;
                return 8;
            }
            foreach (string code in codes.OrderBy(Rank).ThenBy(c => c, StringComparer.Ordinal))
                list.Add(new DeckEntry { Code = code, Count = 1 });
            return list;
        }

        private FrameworkElement PoolTile(CardDef d, bool signature, string readOnlyTip = null, bool landscapeFull = false)
        {
            int have = _deck.CountOf(d.Code);
            int limit = DeckRules.LimitOf(d);
            string block = signature ? null : DeckRules.AddBlockReason(_deck, d.Code, _progress);
            Brush c = FactionBrush(d.Faction);

            // 핸드 크롭으로 컴팩트하게 — 카드 위에 현재 덱 매수 배지
            var sp = new StackPanel { Width = 132 };
            // 숙적세트 가로 카드(부가 음모 등)는 원래 방향 전체 면을 옆 세로 카드와 같은 너비(126)로 보여 준다.
            bool landscape = landscapeFull && CardView.IsLandscape(d.Code);
            var cv = landscape
                ? new CardView(new Card(d), 126, false, true, CardCrop.Full)
                : new CardView(new Card(d), 126, false, true, CardCrop.Hand);
            cv.HorizontalAlignment = HorizontalAlignment.Center;
            cv.VerticalAlignment = VerticalAlignment.Center;
            cv.OverlayZoom = true;
            cv.Clicked += v =>
            {
                if (signature) return;
                AddDeckCard(d.Code);
            };
            cv.RightClicked += v =>
            {
                if (signature) return;
                RemoveDeckCard(d.Code);
            };
            cv.Hovered += v =>
            {
                CardHover.CurrentForm = null;
                if (CardHover.Host != null) CardHover.Host.Show(new Card(d), cv);
            };
            cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };

            var cardHost = new Grid();
            // 숙적세트에서는 가로 카드도 세로 카드와 같은 칸 높이에 가운데 정렬해 이름 위치를 맞춘다.
            if (landscapeFull) cardHost.Height = 126 * 324.0 / 300.0;
            cardHost.Children.Add(cv);
            if (!signature)
            {
                var badge = new Border
                {
                    Background = Theme.Alpha(Theme.Ink, 0.9),
                    BorderBrush = have > 0 ? c : Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(7, 1, 7, 1),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 4, 4, 0),
                    IsHitTestVisible = false,
                    Child = Theme.Num(have + "/" + limit + (d.Unique ? " ◆" : ""), 11, have > 0 ? c : Theme.Dim)
                };
                cardHost.Children.Add(badge);
            }
            sp.Children.Add(cardHost);

            var name = Theme.Txt(d.Ko + (d.Unique ? " ◆" : ""), 11.5, Theme.Text, true);
            name.TextAlignment = TextAlignment.Center;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 5, 0, 0);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            sp.Children.Add(name);

            var tile = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg2, 0.9),
                BorderBrush = have > 0 ? c : Theme.Alpha(Theme.Line, 0.9),
                BorderThickness = new Thickness(have > 0 ? 2 : 1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = signature ? Cursors.Arrow : Cursors.Hand,
                Opacity = block != null ? 0.5 : 1.0,
                Child = sp,
                ToolTip = Theme.Tip(d.Ko, signature ? (readOnlyTip ?? "영웅 고유 카드 (자동 포함)") : (block ?? (d.TypeName + (d.Cost >= 0 ? " · 비용 " + d.Cost : ""))), c)
            };
            return tile;
        }

        private void ShowPoolHover(CardDef d, FrameworkElement anchor)
        {
            if (CardHover.Host == null) return;
            CardHover.CurrentForm = null;
            CardHover.Host.Show(new Card(d), anchor);
        }

        // ────────────────────────────────────────── 오른쪽: 내 덱

        /// <summary>고유카드/숙적세트 보기 토글 버튼 한 개.</summary>
        private Border ViewToggle(bool on, string showLabel, string hideLabel, Action toggle)
        {
            var b = new Border
            {
                Background = on ? Theme.Alpha(Theme.Gold, 0.2) : Theme.Alpha(Theme.PanelBg2, 0.9),
                BorderBrush = on ? Theme.Gold : Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(4, 6, 4, 6),
                Cursor = Cursors.Hand,
                Child = Theme.Txt(on ? hideLabel : showLabel, 11, on ? Theme.Gold : Theme.Dim, true)
            };
            var label = (TextBlock)b.Child;
            label.TextAlignment = TextAlignment.Center;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            b.MouseLeftButtonUp += (s, e) =>
            {
                Audio.Play(SoundKind.Click);
                toggle();
                RefreshPool();
                RefreshDeckPanel();
            };
            return b;
        }

        /// <summary>토글 버튼 두 개의 선택 상태 표시를 현재 모드에 맞춘다(패널 재구성 없이).</summary>
        private void RefreshToggleVisuals()
        {
            void Paint(Border b, bool on, string showLabel, string hideLabel)
            {
                if (b == null) return;
                b.Background = on ? Theme.Alpha(Theme.Gold, 0.2) : Theme.Alpha(Theme.PanelBg2, 0.9);
                b.BorderBrush = on ? Theme.Gold : Theme.Line;
                if (b.Child is TextBlock t)
                {
                    t.Text = on ? hideLabel : showLabel;
                    t.Foreground = on ? Theme.Gold : Theme.Dim;
                }
            }
            Paint(_signatureToggle, _showSignature, "고유카드 보기", "고유카드 닫기");
            Paint(_nemesisToggle, _showNemesis, "숙적세트 보기", "숙적세트 닫기");
        }

        private FrameworkElement BuildDeckPanel()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // 덱 이름
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // 영웅 슬롯
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });   // 목록 헤더
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });  // 목록

            // 덱 이름
            _deckNameBox = new TextBox
            {
                Text = _deck.Name,
                Background = Theme.Alpha(Theme.Ink, 0.6),
                Foreground = Theme.Text,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 16,
                FontFamily = Theme.Font,
                FontWeight = FontWeights.Bold,
                CaretBrush = Theme.Text,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _deckNameBox.TextChanged += (s, e) => { _deck.Name = _deckNameBox.Text ?? ""; };
            // 기본값 '새 덱'만 지운다 — 플레이어가 입력한 이름은 유지(v1.8.3).
            _deckNameBox.GotKeyboardFocus += (s, e) =>
            {
                if ((_deckNameBox.Text ?? "").Trim() == "새 덱") _deckNameBox.Text = "";
            };
            _deckNameBox.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if ((_deckNameBox.Text ?? "").Trim() == "새 덱")
                {
                    _deckNameBox.Text = "";
                    _deckNameBox.CaretIndex = 0;
                }
            };
            Grid.SetRow(_deckNameBox, 0);
            g.Children.Add(_deckNameBox);

            // 영웅 슬롯 — 비어 있으면 가운데 "영웅 선택", 고르면 컴팩트 영웅 카드
            var heroBox = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg2, 0.92),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var heroGrid = new Grid();
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var heroCol = new StackPanel { Width = 116 };
            if (DeckHeroChosen)
            {
                HeroDeckInfo heroInfo = CardDatabase.HeroDeck(_deck.HeroKey);
                var heroCv = new CardView(new Card(CardDatabase.Get(heroInfo.Hero)), 112, false, true, CardCrop.Hand)
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    OverlayZoom = true
                };
                heroCv.Clicked += v => ShowHeroPicker();
                heroCv.Hovered += v =>
                {
                    CardHover.CurrentForm = null;   // 덱 빌더 상세 — 일상·히어로 모두 활성 표시
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(heroInfo.Hero)), heroCv);
                };
                heroCv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                heroCol.Children.Add(heroCv);
            }
            else
            {
                var empty = new Border
                {
                    Width = 112,
                    Height = 112 * 0.6587 * 419.0 / 300.0,
                    Background = Theme.Alpha(Theme.Ink, 0.35),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(10),
                    Cursor = Cursors.Hand,
                    Child = Theme.Txt("영웅 선택", 15, Theme.Dim, true)
                };
                ((TextBlock)empty.Child).HorizontalAlignment = HorizontalAlignment.Center;
                ((TextBlock)empty.Child).TextAlignment = TextAlignment.Center;
                ((TextBlock)empty.Child).VerticalAlignment = VerticalAlignment.Center;
                empty.MouseLeftButtonUp += (s, e) => ShowHeroPicker();
                heroCol.Children.Add(empty);
            }

            heroGrid.Children.Add(heroCol);

            var stats = new StackPanel { Margin = new Thickness(12, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            _curvePanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            stats.Children.Add(_curvePanel);
            _resPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            stats.Children.Add(_resPanel);
            Grid.SetColumn(stats, 1);
            heroGrid.Children.Add(stats);

            // 고유카드/숙적세트 보기 버튼은 영웅 영역 아래에 나란히 둔다.
            var toggleRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            toggleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _signatureToggle = ViewToggle(_showSignature, "고유카드 보기", "고유카드 닫기", () =>
            {
                _showSignature = !_showSignature;
                if (_showSignature) _showNemesis = false;
            });
            toggleRow.Children.Add(_signatureToggle);
            _nemesisToggle = ViewToggle(_showNemesis, "숙적세트 보기", "숙적세트 닫기", () =>
            {
                _showNemesis = !_showNemesis;
                if (_showNemesis) _showSignature = false;
            });
            Grid.SetColumn(_nemesisToggle, 2);
            toggleRow.Children.Add(_nemesisToggle);
            Grid.SetRow(toggleRow, 1);
            Grid.SetColumnSpan(toggleRow, 2);
            heroGrid.Children.Add(toggleRow);
            heroGrid.HorizontalAlignment = HorizontalAlignment.Center;   // v1.9.6 — 창 안 좌우 가운데 정렬
            heroBox.Child = heroGrid;
            Grid.SetRow(heroBox, 1);
            g.Children.Add(heroBox);

            // 목록 헤더
            var header = new Grid { Margin = new Thickness(2, 2, 2, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _deckListHeader = Theme.Txt("내 덱", 14, Theme.Blue, true);
            _deckBalanceText = Theme.Num("", 12.5, Theme.Gold);
            _deckBalanceText.VerticalAlignment = VerticalAlignment.Center;
            _deckBalanceText.Margin = new Thickness(10, 1, 0, 0);
            var headLeft = new StackPanel { Orientation = Orientation.Horizontal };
            headLeft.Children.Add(_deckListHeader);
            headLeft.Children.Add(_deckBalanceText);
            header.Children.Add(headLeft);
            Grid.SetColumn(_deckBalanceText, 0);
            _deckTotalText = Theme.Num("0장", 15, Theme.Dim);
            _deckTotalText.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(_deckTotalText, 1);
            header.Children.Add(_deckTotalText);
            Grid.SetRow(header, 2);
            g.Children.Add(header);

            // 목록
            _deckRows = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _deckRows,
                Padding = new Thickness(0, 0, 6, 0)
            };
            Grid.SetRow(scroll, 3);
            g.Children.Add(scroll);

            // v1.9.6 — 오른쪽 내 덱 창도 모따기 패널. 폭은 344(예전 400)로 줄여 왼쪽 카드 풀을 넓혔다.
            var panel = MenuChrome.Panel(g, null, new Thickness(30, 28, 30, 22));
            panel.Width = 350;
            return panel;
        }

        /// <summary>
        /// 편성 카드 성향 순위 — 고유(히어로) → 영웅 성향 → 나머지 성향 → 공용.
        /// 각 성향 안에서는 코스트 오름차순으로 정렬한다(RefreshDeckPanel).
        /// </summary>
        private static int DeckCardRank(CardDef d, List<Faction> aspects)
        {
            if (d.Faction == Faction.Hero) return 0;
            if (d.Faction == Faction.Basic) return 99;
            int i = aspects != null ? aspects.IndexOf(d.Faction) : -1;
            if (i >= 0) return 1 + i;
            Faction[] rest = { Faction.Justice, Faction.Leadership, Faction.Aggression, Faction.Protection, Faction.Pool };
            int j = Array.IndexOf(rest, d.Faction);
            return 10 + (j >= 0 ? j : 9);
        }

        private void RefreshDeckPanel()
        {
            if (_deck == null) return;
            if (_deckRows == null) return;

            // 총 장수 — 40~50장이면 초록, 아니면 빨강
            DeckCheck chk = DeckRules.Check(_deck, _progress);
            if (_deckTotalText != null)
            {
                _deckTotalText.Text = _deck.Total + "장";
                _deckTotalText.Foreground = chk.Valid ? Theme.Green : Theme.Red;
            }

            if (_deckBalanceText != null)
            {
                if (_deck.IsDoubleAgent)
                {
                    List<Faction> used = _deck.AspectsUsed;
                    var parts = new List<string>();
                    foreach (Faction f in used) parts.Add(DeckRules.FactionKo(f) + " " + _deck.AspectCount(f));
                    bool balanced = used.Count == 2 && _deck.AspectCount(used[0]) == _deck.AspectCount(used[1]);
                    _deckBalanceText.Text = used.Count == 0 ? "성향 두 개를 고르세요"
                        : string.Join(" · ", parts) + (balanced ? " ✓" : " (장수를 맞추세요)");
                    _deckBalanceText.Foreground = balanced ? Theme.Green : Theme.Gold;
                }
                else _deckBalanceText.Text = "";
            }

            // 비용 곡선 + 자원 분포
            RefreshCurve();
            RefreshResources();

            // 목록
            _deckRows.Children.Clear();
            RefreshToggleVisuals();
            if (_deckListHeader != null) _deckListHeader.Text = _showNemesis ? "숙적세트" : _showSignature ? "영웅 고유 카드" : "내 덱";

            // v3.13.11 — '고유카드 보기' 중에는 오른쪽 목록도 영웅 고유 카드를 코스트 → 이름 순으로 보여 준다.
            //  (+/− 버튼 없는 읽기 전용 — 고유 카드는 덱에 자동으로 들어간다.)
            bool signatureList = _showSignature && DeckHeroChosen;
            bool nemesisList = _showNemesis && DeckHeroChosen;
            // 편성 정렬 — 성향순(고유 → 영웅 성향 → 나머지 성향 → 공용)으로 묶고,
            // 각 성향 안에서는 코스트 오름차순(같으면 이름순). 숙적세트 순서는 그대로 둔다.
            List<Faction> aspects = DeckHeroChosen
                ? AspectsOf(_deck, CardDatabase.HeroDeck(_deck.HeroKey))
                : new List<Faction>();
            List<DeckEntry> entries = nemesisList
                ? NemesisEntries().Where(e => CardDatabase.All.ContainsKey(e.Code)).ToList()
                : (signatureList
                    ? DeckRules.Signature(_deck.HeroKey).Where(e => CardDatabase.All.ContainsKey(e.Code))
                    : _deck.Cards.Where(e => CardDatabase.All.ContainsKey(e.Code)))
                    .OrderBy(e => signatureList ? 0 : DeckCardRank(CardDatabase.Get(e.Code), aspects))
                    .ThenBy(e => CardDatabase.Get(e.Code).Cost < 0 ? 99 : CardDatabase.Get(e.Code).Cost)
                    .ThenBy(e => CardDatabase.Get(e.Code).Ko)
                    .ToList();
            if (entries.Count == 0)
            {
                var hint = Theme.Txt(!DeckHeroChosen
                    ? "영웅을 먼저 선택하세요."
                    : nemesisList ? "숙적세트가 없습니다."
                    : signatureList ? "고유 카드가 없습니다."
                    : "왼쪽 카드 풀에서 카드를 클릭해 담으세요.", 13, Theme.Dim);
                hint.Margin = new Thickness(4, 10, 0, 0);
                _deckRows.Children.Add(hint);
                return;
            }
            foreach (DeckEntry e in entries) _deckRows.Children.Add(DeckRow(e, signatureList || nemesisList));
        }

        private void RefreshCurve()
        {
            if (_curvePanel == null) return;
            _curvePanel.Children.Clear();
            var counts = new int[4];
            var all = new List<DeckEntry>();
            if (DeckHeroChosen) foreach (DeckEntry e in DeckRules.Signature(_deck.HeroKey)) all.Add(e);
            foreach (DeckEntry e in _deck.Cards) all.Add(e);
            foreach (DeckEntry e in all)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                if (d.Cost < 0) continue;
                int idx = d.Cost == 0 ? 0 : d.Cost == 1 ? 1 : d.Cost == 2 ? 2 : 3;
                counts[idx] += e.Count;
            }
            int max = Math.Max(1, counts.Max());
            string[] labels = { "0", "1", "2", "3+" };

            var grid = new Grid { Height = 66, HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < 4; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });

                var num = Theme.Num(counts[i].ToString(), 11, counts[i] > 0 ? Theme.Text : Theme.Dim);
                num.HorizontalAlignment = HorizontalAlignment.Center;
                num.VerticalAlignment = VerticalAlignment.Top;
                Grid.SetColumn(num, i);
                grid.Children.Add(num);

                var bar = new Border
                {
                    Width = 18,
                    Height = Math.Max(3, 30.0 * counts[i] / max),
                    Background = counts[i] > 0 ? Theme.Alpha(Theme.Blue, 0.85) : Theme.Alpha(Theme.Line, 0.8),
                    CornerRadius = new CornerRadius(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 14)
                };
                Grid.SetColumn(bar, i);
                grid.Children.Add(bar);

                var lab = Theme.Num(labels[i], 10, Theme.Dim);
                lab.HorizontalAlignment = HorizontalAlignment.Center;
                lab.VerticalAlignment = VerticalAlignment.Bottom;
                Grid.SetColumn(lab, i);
                grid.Children.Add(lab);
            }
            _curvePanel.Children.Add(grid);
        }

        private void RefreshResources()
        {
            if (_resPanel == null) return;
            _resPanel.Children.Clear();
            int physical = 0, mental = 0, energy = 0, wild = 0;
            var all = new List<DeckEntry>();
            if (DeckHeroChosen) foreach (DeckEntry e in DeckRules.Signature(_deck.HeroKey)) all.Add(e);
            foreach (DeckEntry e in _deck.Cards) all.Add(e);
            foreach (DeckEntry e in all)
            {
                if (!CardDatabase.All.TryGetValue(e.Code, out CardDef d)) continue;
                foreach (string r in d.Res)
                {
                    if (r == "physical") physical += e.Count;
                    else if (r == "mental") mental += e.Count;
                    else if (r == "energy") energy += e.Count;
                    else if (r == "wild") wild += e.Count;
                }
            }
            var row1 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row1.Children.Add(ResPill("육체", "res_physical.png", physical, Theme.Red));
            row1.Children.Add(ResPill("정신", "res_mental.png", mental, Theme.Blue));
            var row2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            row2.Children.Add(ResPill("에너지", "res_energy.png", energy, Theme.Gold));
            row2.Children.Add(ResPill("만능", "res_wild.png", wild, Theme.Green));   // v1.9.6 — 만능은 초록
            _resPanel.Children.Add(row1);
            _resPanel.Children.Add(row2);
        }

        /// <summary>v1.9.6 — 자원 분포 한 칸: 확정 자원 아이콘 + 이름 + 장수(자원 색).</summary>
        private static Border ResPill(string name, string iconRel, int count, Brush color)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            Image icon = UiAssets.Icon("res/" + iconRel, 12);
            if (icon != null)
            {
                icon.Margin = new Thickness(0, 0, 4, 0);
                icon.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(icon);
            }
            var t = Theme.Num(name + " " + count, 11, color, true);
            row.Children.Add(t);
            return new Border
            {
                Background = Theme.Alpha(color, 0.18),
                BorderBrush = Theme.Alpha(color, 0.55),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(5, 2, 6, 2),
                Margin = new Thickness(0, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = row
            };
        }

        private FrameworkElement DeckRow(DeckEntry entry, bool signature)
        {
            CardDef d = CardDatabase.Get(entry.Code);
            Brush c = FactionBrush(d.Faction);
            var row = new Grid { Margin = new Thickness(0, 0, 0, 3), Height = 30 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 코스트 원 — 성향 색 테두리, 공용은 회색
            var circle = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                BorderBrush = c,
                BorderThickness = new Thickness(1.5),
                Background = Theme.Alpha(c, 0.12),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = Theme.Num(d.Cost >= 0 ? d.Cost.ToString() : "–", 12, c)
            };
            ((TextBlock)circle.Child).HorizontalAlignment = HorizontalAlignment.Center;
            ((TextBlock)circle.Child).TextAlignment = TextAlignment.Center;
            ((TextBlock)circle.Child).VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(circle);

            // 우측 덱 리스트 이름 색상(2026-12-17) — 공용·고유·숙적은 흰색(Theme.Text),
            // 성향 카드는 성향 색. signature 인자는 고유·숙적 목록에서 모두 true 다.
            Brush nameBrush = signature || d.Faction == Faction.Basic || d.Faction == Faction.Hero
                || d.Faction == Faction.Encounter || d.Faction == Faction.Campaign
                ? Theme.Text : FactionBrush(d.Faction);
            var name = Theme.Txt(d.Ko + (d.Unique ? " ◆" : ""), 13, nameBrush, false);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(2, 0, 0, 0);
            Grid.SetColumn(name, 1);
            row.Children.Add(name);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!signature)   // v3.13.11 — 고유 카드 줄은 읽기 전용(자동 포함)이라 장수만 보여 준다.
            {
                right.Children.Add(MiniButton("+", () => AddDeckCard(entry.Code), entry.Count < DeckRules.LimitOf(d)));
                right.Children.Add(MiniButton("−", () => RemoveDeckCard(entry.Code), true));
            }
            var count = Theme.Num("×" + entry.Count, 12.5, Theme.Dim);
            count.Margin = new Thickness(4, 0, 2, 0);
            count.VerticalAlignment = VerticalAlignment.Center;
            right.Children.Add(count);
            Grid.SetColumn(right, 2);
            row.Children.Add(right);

            var host = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg2, 0.55),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(3, 1, 3, 1),
                Child = row
            };
            host.MouseEnter += (s, e) => ShowPoolHover(d, host);
            host.MouseLeave += (s, e) => HideCardDetail();
            return host;
        }

        private Border MiniButton(string label, Action onClick, bool enabled)
        {
            var t = Theme.Num(label, 13, enabled ? Theme.Text : Theme.Dim);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.TextAlignment = TextAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(2, 0, 0, 0),
                CornerRadius = new CornerRadius(6),
                Background = Theme.Alpha(Theme.PanelBg2, 0.95),
                BorderBrush = enabled ? Theme.Line : Theme.Alpha(Theme.Line, 0.4),
                BorderThickness = new Thickness(1),
                Cursor = enabled ? Cursors.Hand : Cursors.Arrow,
                Opacity = enabled ? 1.0 : 0.4,
                Child = t
            };
            if (enabled) b.MouseLeftButtonUp += (s, e) => { Audio.Play(SoundKind.Click); onClick(); };
            return b;
        }

        // ────────────────────────────────────────── 담기 / 빼기

        private void AddDeckCard(string code)
        {
            if (_deck == null) return;
            if (!DeckHeroChosen) return;
            code = CardDatabase.Canonical(code);
            if (!CardDatabase.All.TryGetValue(code, out CardDef d)) return;
            string block = DeckRules.AddBlockReason(_deck, code);
            if (block != null)
            {
                if (!string.IsNullOrEmpty(block) && block.Contains("성향을 바꿔야"))
                {
                    Faction target = d.Faction;
                    ShowConfirm("성향 변경", $"성향을 {DeckRules.FactionKo(target)}으로 변경하시겠습니까?\n기존 성향 카드가 제거됩니다.",
                        "변경한다", () =>
                        {
                            DeckRules.SwitchAspect(_deck, target);
                            _deck.Set(code, _deck.CountOf(code) + 1);
                            _deckAspectTab = target;
                            ShowDeckBuilder();
                        });
                    return;
                }
                Audio.Play(SoundKind.Deny);
                ShowInfo("담을 수 없음", block);
                return;
            }
            _deck.Set(code, _deck.CountOf(code) + 1);
            Audio.Play(SoundKind.DeckAdd);
            RefreshPool();
            RefreshDeckPanel();
        }

        private void RemoveDeckCard(string code)
        {
            if (_deck == null) return;
            code = CardDatabase.Canonical(code);
            int have = _deck.CountOf(code);
            if (have <= 0) return;
            if (have <= 1) _deck.Set(code, 0);          // 0장이 되면 목록에서 사라진다
            else _deck.Set(code, have - 1);
            Audio.Play(SoundKind.DeckRemove);
            RefreshPool();
            RefreshDeckPanel();
        }

        // ────────────────────────────────────────── 영웅 선택

        /// <summary>
        /// 영웅 선택 창 — 해금된 영웅만, 위아래로 스크롤되는 그리드에 크게 배치한다.
        /// 카드에는 이름·성향 글자를 두지 않고, 마우스를 올리면 두 면의 효과가 뜬다.
        /// </summary>
        private void ShowHeroPicker()
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.78), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(22),
                Width = 1120,
                MaxHeight = 900,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 26, 0.32)
            };
            var sp = new StackPanel();
            var title = Theme.Txt("영웅 선택", 28, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                HeroDeckInfo hero = h;
                if (_progress != null && !_progress.IsHeroUnlocked(hero.Key)) continue;   // 잠긴 영웅은 숨김
                bool sel = _deck.HeroKey == hero.Key;

                var cv = new CardView(new Card(CardDatabase.Get(hero.Hero)), 182, false, true, CardCrop.Hand)
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    OverlayZoom = true
                };
                cv.Clicked += v =>
                {
                    Audio.Play(SoundKind.Click);
                    _deck.HeroKey = hero.Key;
                    if (_deck.Cards.Count == 0) { _deck.AspectKey = ""; _deckAspectTab = FactionFromKo(hero.Faction) == Faction.Basic ? Faction.Justice : FactionFromKo(hero.Faction); }
                    CloseModal(layer);
                    ShowDeckBuilder();
                };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = null;   // 덱 빌더 상세 — 일상·히어로 모두 활성 표시
                    if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(hero.Hero)), cv);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };

                var card = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.9),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 3 : 1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(8),
                    Margin = new Thickness(0, 0, 12, 12),
                    Cursor = Cursors.Hand,
                    Child = cv
                };
                card.MouseLeftButtonUp += (s, e) =>
                {
                    Audio.Play(SoundKind.Click);
                    _deck.HeroKey = hero.Key;
                    if (_deck.Cards.Count == 0) { _deck.AspectKey = ""; _deckAspectTab = FactionFromKo(hero.Faction) == Faction.Basic ? Faction.Justice : FactionFromKo(hero.Faction); }
                    CloseModal(layer);
                    ShowDeckBuilder();
                };
                wrap.Children.Add(card);
            }

            sp.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 700,
                Content = wrap
            });

            var close = Theme.BigButton("닫기", () => CloseModal(layer), Theme.Line);
            close.HorizontalAlignment = HorizontalAlignment.Center;
            close.Margin = new Thickness(0, 16, 0, 0);
            sp.Children.Add(close);
            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
            BringHoverToFront();
        }

        // ────────────────────────────────────────── 저장 / 불러오기

        private void SaveDeckClicked()
        {
            if (_deck == null) return;
            if (!DeckHeroChosen)
            {
                Audio.Play(SoundKind.Deny);
                ShowInfo("영웅 선택", "덱을 저장하려면 먼저 영웅을 선택하세요.");
                return;
            }
            if (string.IsNullOrWhiteSpace(_deck.Name)) _deck.Name = "새 덱";
            DeckCheck chk = DeckRules.Check(_deck, _progress);
            if (!chk.Valid)
            {
                ShowConfirm("덱 저장", "지금 덱은 플레이 가능한 덱이 아닙니다.\n" + chk.Summary + "\n\n그래도 저장할까요?",
                    "그래도 저장", () => DoSaveDeck());
                return;
            }
            DoSaveDeck();
        }

        private void DoSaveDeck()
        {
            try
            {
                _deckSavedPath = DeckStore.Save(_deck, null, _deckSavedPath);
                Audio.Play(SoundKind.Win);
                // v2.0.1 — 덱 선택 화면에서 들어왔으면 저장한 덱을 그 자리에서 골라 두고 덱 선택으로 돌아간다.
                // (전에는 무조건 메인 메뉴로 나가서, 시나리오를 고른 뒤 덱을 만들면 처음부터 다시 골라야 했다.)
                if (_nav.BackTarget == MenuScreen.DeckSetup)
                {
                    SavedDeck saved = DeckStore.List().FirstOrDefault(d => d.Path == _deckSavedPath);
                    if (saved != null)
                    {
                        if (_duoSetup)
                        {
                            for (int i = 0; i < 2; i++)
                            {
                                string key = i == 0 ? _setup.HeroKey : _setup.HeroKey2;
                                if (saved.Deck != null && saved.Deck.HeroKey == key)
                                {
                                    _duoUseRec[i] = false;
                                    _duoSaved[i] = saved;
                                }
                            }
                        }
                        else
                        {
                            _savedDeck = saved;
                            _useRecommendedDeck = false;
                        }
                    }
                    _deckListMode = true;
                    if (_nav.Current == MenuScreen.DeckBuilder) _nav.Back();
                    ShowDeckSetup();
                    return;
                }
                ShowMainMenu();
            }
            catch (Exception ex)
            {
                ShowInfo("저장 실패", "덱을 저장하지 못했습니다: " + ex.Message);
            }
        }

        private void ShowLoadDeckDialog()
        {
            List<SavedDeck> decks = DeckStore.List();
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.75), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Blue,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(22),
                Width = 560,
                MaxHeight = 620,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Blue, 24, 0.3)
            };
            var sp = new StackPanel();
            var title = Theme.Txt("저장된 덱 불러오기", 24, Theme.Blue, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);

            var list = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            if (decks.Count == 0)
            {
                var none = Theme.Txt("저장된 덱이 없습니다.", 15, Theme.Dim);
                none.HorizontalAlignment = HorizontalAlignment.Center;
                none.Margin = new Thickness(0, 10, 0, 10);
                list.Children.Add(none);
            }
            foreach (SavedDeck sd in decks)
            {
                SavedDeck saved = sd;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var name = Theme.Txt(saved.Name, 16, Theme.Text, true);
                row.Children.Add(name);
                var meta = Theme.Num($"{saved.Title} · {saved.Total}장", 12.5, saved.Check != null && saved.Check.Valid ? Theme.Green : Theme.Red);
                Grid.SetColumn(meta, 1);
                row.Children.Add(meta);
                var b = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg2, 0.9),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Cursor = Cursors.Hand,
                    Child = row
                };
                b.MouseEnter += (s, e) => b.BorderBrush = Theme.Blue;
                b.MouseLeave += (s, e) => b.BorderBrush = Theme.Line;
                b.MouseLeftButtonUp += (s, e) =>
                {
                    Audio.Play(SoundKind.Click);
                    try
                    {
                        _deck = DeckStore.Load(saved.Path);
                        _deckSavedPath = saved.Path;
                        _deckAspectTab = _deck.Aspect == Faction.Basic ? Faction.Justice : _deck.Aspect;
                        CloseModal(layer);
                        ShowDeckBuilder();
                    }
                    catch (Exception ex)
                    {
                        ShowInfo("불러오기 실패", "덱을 불러오지 못했습니다: " + ex.Message);
                    }
                };
                list.Children.Add(b);
            }
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, MaxHeight = 420, Content = list };
            sp.Children.Add(scroll);

            var close = Theme.BigButton("닫기", () => CloseModal(layer), Theme.Line);
            close.HorizontalAlignment = HorizontalAlignment.Center;
            close.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(close);
            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
        }

        // ────────────────────────────────────────── MarvelCDB 불러오기

        private void ShowMarvelCdbDialog()
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.75), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Blue,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                Width = 660,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Blue, 24, 0.3)
            };
            var sp = new StackPanel();
            var title = Theme.Txt("MarvelCDB 덱 불러오기", 24, Theme.Blue, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);
            var note = Theme.Txt("덱 주소(marvelcdb.com/decklist/view/… 또는 /deck/view/…)나 덱 ID 숫자를 붙여넣으세요.", 13, Theme.Dim);
            note.Margin = new Thickness(0, 6, 0, 0);
            note.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(note);

            var input = new TextBox
            {
                Text = "",
                Background = Theme.Alpha(Theme.Ink, 0.6),
                Foreground = Theme.Text,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 9, 10, 9),
                FontSize = 15,
                FontFamily = Theme.Font,
                CaretBrush = Theme.Text,
                Margin = new Thickness(0, 14, 0, 0)
            };
            sp.Children.Add(input);

            var status = Theme.Txt("", 13, Theme.Dim);
            status.Margin = new Thickness(0, 10, 0, 0);
            status.TextWrapping = TextWrapping.Wrap;
            status.MaxWidth = 600;
            sp.Children.Add(status);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            Border ok = Theme.BigButton("불러오기", () =>
            {
                int? id = MarvelCdb.ParseDeckId(input.Text);
                if (id == null)
                {
                    status.Foreground = Theme.Red;
                    status.Text = "주소나 덱 ID를 확인해 주세요. 예: https://marvelcdb.com/decklist/view/12345/name 또는 12345";
                    return;
                }
                status.Foreground = Theme.Dim;
                status.Text = "MarvelCDB에서 불러오는 중…";
                FetchMarvelCdb(id.Value, status, layer);
            }, Theme.Blue);
            buttons.Children.Add(ok);
            var closeBtn = Theme.BigButton("닫기", () => CloseModal(layer), Theme.Line);
            closeBtn.Margin = new Thickness(0);
            buttons.Children.Add(closeBtn);
            sp.Children.Add(buttons);

            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
            input.Focus();
        }

        private static readonly HttpClient Http = CreateHttp();

        private static HttpClient CreateHttp()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            c.DefaultRequestHeaders.Add("User-Agent", "MarvelChampionsPC/1.8.3");
            return c;
        }

        /// <summary>MarvelCDB 덱을 내려받아 덱 빌더에 반영한다.</summary>
        private async void FetchMarvelCdb(int id, TextBlock status, Grid layer)
        {
            string json = null;
            string error = null;
            try
            {
                json = await Http.GetStringAsync(MarvelCdb.ApiUrl(id));
            }
            catch (Exception)
            {
                try
                {
                    json = await Http.GetStringAsync(MarvelCdb.ApiUrlFallback(id));
                }
                catch (Exception ex2)
                {
                    error = ex2.Message;
                }
            }
            if (json == null)
            {
                status.Foreground = Theme.Red;
                status.Text = "불러오지 못했습니다. 인터넷 연결과 덱 주소를 확인해 주세요. (" + (error ?? "응답 없음") + ")";
                return;
            }

            DeckImportResult result;
            try
            {
                result = MarvelCdb.Import(MarvelCdb.Parse(json), _progress);
            }
            catch (Exception ex)
            {
                status.Foreground = Theme.Red;
                status.Text = "응답을 해석하지 못했습니다: " + ex.Message;
                return;
            }

            if (!result.Ok)
            {
                status.Foreground = Theme.Red;
                status.Text = result.Message;
                return;
            }

            _deck = result.Deck;
            _deckSavedPath = "";
            _deckAspectTab = _deck.Aspect == Faction.Basic ? Faction.Justice : _deck.Aspect;
            _showSignature = false;
            _showNemesis = false;
            CloseModal(layer);
            ShowDeckBuilder();
            ShowInfo("MarvelCDB 불러오기", result.Message);
        }
    }
}
