using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 메인 메뉴 → ① 영웅 · 시나리오(난이도) · 모듈러 → ② 덱 선택 → 게임 시작.
    /// 진행도(progress.json)의 해금·영웅별 클리어 기록을 화면에 반영한다.
    /// </summary>
    public sealed partial class MainWindow
    {
        // 메뉴 네비게이션 — 덱 빌딩에서 돌아올 출발점을 기억한다.
        private readonly MenuNavigation _nav = new MenuNavigation();
        /// <summary>진행도(progress.json) — 실행 파일 옆에 저장된다.</summary>
        private Progress _progress;
        private readonly Random _moduleRng = new Random();

        /// <summary>미해금 시나리오를 눌렀을 때 보여 줄 개방 조건 안내.</summary>
        private string _lockedHint = "";

        // ── v2.0 P4 — 듀오(2인) 셋업 UI
        /// <summary>지금 셋업이 듀오인가(타이틀 DUO 로 들어왔는가).</summary>
        private bool _duoSetup;
        /// <summary>듀오 셋업에서 영웅을 고르는 대상 플레이어(0 = 1P, 1 = 2P).</summary>
        private int _setupPlayer;
        /// <summary>플레이어별 덱 선택 상태 — 추천 기본 덱을 쓰는가, 저장한 덱을 쓰는가.</summary>
        private readonly bool[] _duoUseRec = { true, true };
        private readonly SavedDeck[] _duoSaved = new SavedDeck[2];
        /// <summary>타이틀의 SOLO / DUO 두 줄( START GAME 을 누르면 펼쳐진다 ).</summary>
        private StackPanel _modeCol;
        /// <summary>타이틀의 CREATE / JOIN 두 줄( MULTI 를 누르면 펼쳐진다 — 2026-12-28 모바일과 통일 ).</summary>
        private StackPanel _multiCol;
        private const double StartItemW = 330;

        // v1.8.4 — 영웅·시나리오·모듈러를 클릭할 때마다 화면을 다시 그리면서 스크롤이 맨 위로 튀었다.
        // 다시 그리기 전 위치를 기억해 두었다가 새 스크롤에 되돌린다.
        private ScrollViewer _setupHeroScroll, _setupListScroll, _setupModuleScroll;
        private double _setupHeroOffset, _setupListOffset, _setupModuleOffset;
        /// <summary>2단계 덱 선택 — 추천 기본 덱을 쓸지, 저장한 덱을 쓸지.</summary>
        private bool _useRecommendedDeck = true;
        /// <summary>v1.8.5 — 2단계에 처음 들어올 때 '목록 맨 위 덱'을 기본 선택으로 한 번만 적용한다.</summary>
        private bool _deckDefaultApplied;

        // ── Esc 로 닫는 팝업 스택(v1.8.1) — 메뉴·덱 빌딩에서는 Esc 로 뒤로/닫기.
        private sealed class EscEntry
        {
            public Grid Layer;
            public Action Close;
        }
        private readonly List<EscEntry> _esc = new List<EscEntry>();

        /// <summary>Esc 로 닫을 팝업을 등록한다(팝업을 만들 때 호출).</summary>
        private void PushModal(Grid layer, Action close)
        {
            if (layer == null) return;
            _esc.Add(new EscEntry { Layer = layer, Close = close });
        }

        /// <summary>팝업을 닫고 Esc 목록에서도 뺀다.</summary>
        private void CloseModal(Grid layer)
        {
            if (layer == null) return;
            _overlay.Children.Remove(layer);
            _esc.RemoveAll(e => e.Layer == layer);
        }

        /// <summary>가장 위 팝업을 Esc 로 닫는다(닫았으면 true).</summary>
        private bool EscapePopup()
        {
            if (_esc.Count == 0) return false;
            EscEntry top = _esc[_esc.Count - 1];
            _esc.RemoveAt(_esc.Count - 1);
            if (top.Close != null) top.Close();
            else _overlay.Children.Remove(top.Layer);
            return true;
        }

        /// <summary>메뉴에서 Esc — 팝업이 열려 있으면 닫고, 아니면 한 단계 뒤로.</summary>
        private bool EscapeMenu()
        {
            if (EscapePopup()) return true;
            if (_menuLayer == null) return false;
            if (_nav.Current == MenuScreen.MainMenu) return false;
            NavBack();
            return true;
        }

        // ────────────────────────────────────────── 화면 이동

        private void ShowScreen(MenuScreen screen)
        {
            switch (screen)
            {
                case MenuScreen.GameSetup: ShowGameSetup(); return;
                case MenuScreen.DeckSetup: ShowDeckSetup(); return;
                case MenuScreen.DeckBuilder: ShowDeckBuilder(); return;
                default: ShowMainMenu(); return;
            }
        }

        /// <summary>한 단계 뒤로 — 덱 빌딩은 들어온 출발점(덱 선택/메인 메뉴)으로 돌아간다.</summary>
        private void NavBack()
        {
            // 편집기에서 뒤로 → 먼저 내 덱 목록으로(v1.8.2)
            if (_nav.Current == MenuScreen.DeckBuilder && !_deckListMode)
            {
                _deckListMode = true;
                ShowDeckListScreen();
                return;
            }
            ShowScreen(_nav.Back());
        }

        // ────────────────────────────────────────── 메인 메뉴

        private void ShowMainMenu()
        {
            // 판 도중 메인 메뉴로 나가면 옛 판을 버린다 — 안 그러면 빌런 단계 대기가
            // 메뉴 아래에서 계속 돌다가 다음 판 위에 조우 공개·연출을 얹는다.
            if (_game != null && _game.Scenario != null)
            {
                _game.Abandoned = true;
                ResetGameplayUi();
            }
            RemoveMenu();
            CloseMultiUiForMainMenu();   // v3.17.20 — 멀티(M-2) 레이어 정리
            _nav.Reset(MenuScreen.MainMenu);
            _lockedHint = "";
            CardHover.LiveGame = null;   // v1.9.13 — 메뉴에서는 보드 수치를 쓰지 않는다
            CardHover.InGame = false;    // 인게임이 아님 — 영웅 상세 일상·히어로 모두 활성 표시
            CardHover.CurrentForm = null;

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);

            // v1.9.6 — 확정 타이틀 배경(코어박스 아트 4방향 페이드 + 로고 자리 스포트라이트).
            BitmapImage titleBg = UiAssets.Load("title/mc_title_bg_1540x980.png");
            if (titleBg != null)
            {
                var bg = new Image
                {
                    Source = titleBg,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                RenderOptions.SetBitmapScalingMode(bg, BitmapScalingMode.HighQuality);
                layer.Children.Add(bg);
            }
            else
            {
                var deco = new System.Windows.Shapes.Rectangle
                {
                    Fill = new LinearGradientBrush(((SolidColorBrush)Theme.Hex("#101320")).Color, ((SolidColorBrush)Theme.Hex("#0A0B10")).Color, 90)
                };
                layer.Children.Add(deco);
            }

            // 로고 상단 ~ END GAME 하단 전체 묶음이 창의 세로 정중앙에 온다.
            // (모형 mc_title_preview_final.png 와 같은 수치: 로고 폭 545 · 글자 30 · 줄 간격 58 · 로고→첫 줄 74)
            var sp = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 18, 0, 0)
            };

            BitmapImage logoImg = UiAssets.Load("title/mc_logo_clean.png");
            if (logoImg != null)
            {
                var logo = new Image
                {
                    Source = logoImg,
                    Width = 545,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 56),
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
                sp.Children.Add(logo);
            }

            // v2.0 P4 — START GAME 을 누르면 바로 옆에 SOLO / DUO 가 세로 두 줄로 펼쳐진다(8.1 D-9).
            //   · 펼침이 다른 줄을 밀지 않도록 Canvas 로 겹쳐 둔다(START GAME 자리는 움직이지 않는다).
            _modeCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _modeCol.Children.Add(TitleMenuItem("SOLO", () => BeginGameSetup(false), false, 22, 34, 96, 6));
            _modeCol.Children.Add(TitleMenuItem("DUO", () => BeginGameSetup(true), true, 22, 34, 96, 6));

            var startRow = new Canvas { Height = 58, Width = StartItemW, HorizontalAlignment = HorizontalAlignment.Center };
            var startItem = TitleMenuItem("START GAME", ToggleModeMenu, true, 30, 58, StartItemW);
            startRow.Children.Add(startItem);
            Canvas.SetLeft(startItem, 0);
            Canvas.SetTop(startItem, 0);
            startRow.Children.Add(_modeCol);
            Canvas.SetLeft(_modeCol, StartItemW + 2);
            Canvas.SetTop(_modeCol, -5);
            sp.Children.Add(startRow);

            // 2026-12-28 — 모바일과 통일: START GAME 옆에 SOLO/DUO 가 펼쳐지듯 MULTI 옆에 CREATE / JOIN 두 줄이 펼쳐진다.
            //  · 펼침이 다른 줄을 밀지 않도록 Canvas 로 겹쳐 둔다.
            //  · 두 펼침(START GAME / MULTI)은 서로 배타적으로 토글된다.
            _multiCol = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _multiCol.Children.Add(TitleMenuItem("CREATE", OnTitleMultiCreate, true, 22, 34, 96, 6));
            _multiCol.Children.Add(TitleMenuItem("JOIN", OnTitleMultiJoin, false, 22, 34, 96, 6));

            var multiRow = new Canvas { Height = 58, Width = StartItemW, HorizontalAlignment = HorizontalAlignment.Center };
            var multiItem = TitleMenuItem("MULTI", ToggleMultiMenu, false, 30, 58, StartItemW);
            multiRow.Children.Add(multiItem);
            Canvas.SetLeft(multiItem, 0);
            Canvas.SetTop(multiItem, 0);
            multiRow.Children.Add(_multiCol);
            Canvas.SetLeft(_multiCol, StartItemW + 2);
            Canvas.SetTop(_multiCol, -5);
            sp.Children.Add(multiRow);
            sp.Children.Add(TitleMenuItem("DECK BUILDER", OpenDeckBuilderFromMenu, false));
            sp.Children.Add(TitleMenuItem("OPTIONS", ShowOptions, false));
            sp.Children.Add(TitleMenuItem("END GAME", () => Application.Current.Shutdown(), false));

            layer.Children.Add(sp);

            ShowWave1ChoiceIfPending();
        }

        /// <summary>
        /// v1.9.6 — 타이틀 메뉴 한 줄. 버튼 박스 없이 그림자만 들어간 영어 글자.
        /// 마우스를 올리면 금색 글로우로 밝아진다.
        /// v2.0 P4 — 글자 크기·높이·폭을 지정할 수 있게 넓혔다(SOLO / DUO 두 줄은 작게).
        /// </summary>
        private Border TitleMenuItem(string label, Action onClick, bool primary,
                                     double fontSize = 30, double height = 58, double width = 0, double padX = 64)
        {
            double size = fontSize;
            Brush normal = Theme.Hex(primary ? "#FFF3D6" : "#E0DCD2");
            Brush hover = Theme.Hex("#FFF8E2");

            var host = new Grid();

            var shadow = new TextBlock
            {
                Text = label,
                FontFamily = Theme.Font,
                FontSize = size,
                FontWeight = FontWeights.Bold,
                Foreground = Theme.Alpha(Colors.Black, 0.9),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(0, 2, 0, 0)
            };
            shadow.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.85 };
            host.Children.Add(shadow);

            var main = new TextBlock
            {
                Text = label,
                FontFamily = Theme.Font,
                FontSize = size,
                FontWeight = FontWeights.Bold,
                Foreground = normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            host.Children.Add(main);

            // 58px 줄 간격은 이 칸 높이로 고정한다(모형과 같은 리듬).
            var b = new Border
            {
                Height = height,
                Background = Brushes.Transparent,
                Padding = new Thickness(padX, 0, padX, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = host
            };
            if (width > 0) b.Width = width;
            b.MouseEnter += (s, e) =>
            {
                main.Foreground = hover;
                main.Effect = Theme.Glow(Theme.Gold, 26, 0.9);
            };
            b.MouseLeave += (s, e) =>
            {
                main.Foreground = normal;
                main.Effect = null;
            };
            b.MouseLeftButtonUp += (s, e) =>
            {
                Audio.Play(SoundKind.Click);
                if (onClick != null) onClick();
            };
            return b;
        }

        /// <summary>영웅 택1 해금 팝업 — 코어 빌런 보상(Wave 1)과 그린 고블린·렉킹 크루 보상(v1.8.0)을 차례로 보여 준다.</summary>
        private void ShowWave1ChoiceIfPending()
        {
            if (_progress == null) return;
            if (_progress.HasPendingWave1Choice && _progress.LockedWave1Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave1Pack, _progress.LockedWave1Heroes(),
                    key => _progress.ChooseWave1Hero(key), ShowMainMenu);
                return;
            }
            if (_progress.HasPendingWave1bChoice && _progress.LockedWave1bHeroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave1bPack, _progress.LockedWave1bHeroes(),
                    key => _progress.ChooseWave1bHero(key), ShowMainMenu);
                return;
            }
            // v1.9.0 — 레드 스컬 익스 클리어 보상(호크아이·스파이더우먼)
            if (_progress.HasPendingWave2Choice && _progress.LockedWave2Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave2Pack, _progress.LockedWave2Heroes(),
                    key => _progress.ChooseWave2Hero(key), ShowMainMenu);
                return;
            }
            // v2.6 — 갤럭시의 수배자들 익스 클리어 보상(스타로드·가모라·드랙스·베놈)
            if (_progress.HasPendingWave3Choice && _progress.LockedWave3Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave3Pack, _progress.LockedWave3Heroes(),
                    key => _progress.ChooseWave3Hero(key), ShowMainMenu);
                return;
            }
            // v2.9 — 매드 타이탄의 그림자·더 후드 익스 클리어 보상(네뷸라·워 머신·발키리·비전)
            if (_progress.HasPendingWave4Choice && _progress.LockedWave4Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave4Pack, _progress.LockedWave4Heroes(),
                    key => _progress.ChooseWave4Hero(key), ShowMainMenu);
                return;
            }
            // v3.2 — 사악한 동기 익스 클리어 보상(노바·아이언하트·스파이더햄·SP//dr)
            if (_progress.HasPendingWave5Choice && _progress.LockedWave5Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave5Pack, _progress.LockedWave5Heroes(),
                    key => _progress.ChooseWave5Hero(key), ShowMainMenu);
                return;
            }
            // v3.12 — 뮤턴트 제네시스 익스 클리어 보상(사이클롭스·피닉스)
            if (_progress.HasPendingWave6Choice && _progress.LockedWave6Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave6Pack, _progress.LockedWave6Heroes(),
                    key => _progress.ChooseWave6Hero(key), ShowMainMenu);
                return;
            }
            // v3.16.3 — 넥스트 에볼루션 익스 클리어 보상(사일록·엔젤·X-23·데드풀)
            if (_progress.HasPendingWave7Choice && _progress.LockedWave7Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave7Pack, _progress.LockedWave7Heroes(),
                    key => _progress.ChooseWave7Hero(key), ShowMainMenu);
                return;
            }
            // v3.16.11 — 에이지 오브 아포칼립스 익스 클리어 보상(주빌리·나이트크롤러·매그니토)
            if (_progress.HasPendingWave8Choice && _progress.LockedWave8Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave8Pack, _progress.LockedWave8Heroes(),
                    key => _progress.ChooseWave8Hero(key), ShowMainMenu);
                return;
            }
            // Wave 9 — 에이전트 오브 S.H.I.E.L.D. 익스 클리어 보상(블랙 팬서(슈리)·실크·팔콘·윈터 솔저)
            if (_progress.HasPendingWave9Choice && _progress.LockedWave9Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave9Pack, _progress.LockedWave9Heroes(),
                    key => _progress.ChooseWave9Hero(key), ShowMainMenu);
                return;
            }
            // Wave 10 — 시빌 워·신서조이드 스맥다운 익스 클리어 보상(원더맨·헤라클레스)
            if (_progress.HasPendingWave10Choice && _progress.LockedWave10Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave10Pack, _progress.LockedWave10Heroes(),
                    key => _progress.ChooseWave10Hero(key), ShowMainMenu);
                return;
            }
            // Wave 11 — 악을 두려워 말라 익스 클리어 보상(제시카 존스·루크 케이지·엘렉트라·아이언 피스트)
            if (_progress.HasPendingWave11Choice && _progress.LockedWave11Heroes().Count > 0)
            {
                ShowHeroChoicePopup(Progress.Wave11Pack, _progress.LockedWave11Heroes(),
                    key => _progress.ChooseWave11Hero(key), ShowMainMenu);
                return;
            }
        }

        /// <summary>
        /// 영웅 해금 보상 — 후보 영웅의 컴팩트 카드만 크게 띄우고, 카드를 직접 눌러 해금한다.
        /// 카드 아래에는 얼터에고 이름만 남긴다(v1.8.1).
        /// </summary>
        private void ShowHeroChoicePopup(string pack, List<string> list, Func<string, bool> choose, Action onDone)
        {
            if (list.Count == 0) return;
            // 이 창에서 비정상 종료되면 다음 실행 때 첫 번째 후보가 자동 해금되도록 예약·저장.
            try { if (_progress.ArmPendingAutoPick()) ProgressStore.Save(_progress); } catch { }

            var dim = new Grid { Background = Theme.Alpha(Colors.Black, 0.82), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(30),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 34, 0.45)
            };
            var sp = new StackPanel();
            var title = Theme.Txt("영웅 해금!", 40, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(title);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
            foreach (string key in list)
            {
                HeroDeckInfo h = CardDatabase.HeroDeck(key);
                if (h == null) continue;
                string ko = key;
                row.Children.Add(RewardHeroCard(h, () =>
                {
                    if (!choose(ko)) return;
                    try { ProgressStore.Save(_progress); } catch (Exception ex) { ShowInfo("저장 오류", ex.Message); }
                    Audio.Play(SoundKind.Win);
                    CloseModal(dim);
                    if (onDone != null) onDone();
                }));
            }
            sp.Children.Add(row);
            panel.Child = sp;
            dim.Children.Add(panel);
            AddPeekToggle(dim, panel);
            _overlay.Children.Add(dim);
            BringHoverToFront();
        }

        /// <summary>보상용 영웅 카드 — 컴팩트 카드 + 얼터에고 이름만. 마우스를 올리면 상세.</summary>
        private Border RewardHeroCard(HeroDeckInfo h, Action pick)
        {
            bool done = false;
            Action once = () => { if (done) return; done = true; pick(); };

            var sp = new StackPanel { Width = 210 };
            var cv = new CardView(new Card(CardDatabase.Get(h.Hero)), 196, false, true, CardCrop.Hand)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                OverlayZoom = true
            };
            cv.Clicked += v => once();
            cv.Hovered += v =>
            {
                CardHover.CurrentForm = null;   // 인게임 아님 — 일상·히어로 모두 활성
                CardHover.InGame = false;
                if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(h.Hero)), cv);
            };
            cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
            sp.Children.Add(cv);

            CardDef alter = CardDatabase.All.ContainsKey(h.Alter) ? CardDatabase.Get(h.Alter) : null;
            var name = Theme.Txt(alter != null ? alter.Ko : h.Ko, 15, Theme.Text, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(name);

            var b = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg2, 0.95),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 16, 0),
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseEnter += (s, e) => b.BorderBrush = Theme.Gold;
            b.MouseLeave += (s, e) => b.BorderBrush = Theme.Line;
            b.MouseLeftButtonUp += (s, e) => once();
            return b;
        }

        private void OpenDeckBuilderFromMenu()
        {
            _deckListMode = true;
            _nav.Go(MenuScreen.DeckBuilder);
            ShowDeckBuilder();
        }

        private void GoGameSetup()
        {
            _nav.Go(MenuScreen.GameSetup);
            ShowGameSetup();
        }

        /// <summary>
        /// v2.0 P4 — 타이틀의 START GAME 옆에서 SOLO / DUO 를 펼치고 접는다(8.1 D-9).
        /// </summary>
        private void ToggleModeMenu()
        {
            if (_modeCol == null) return;
            bool show = _modeCol.Visibility != Visibility.Visible;
            if (show && _multiCol != null) { _multiCol.Visibility = Visibility.Collapsed; _multiCol.IsHitTestVisible = false; }
            _modeCol.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _modeCol.IsHitTestVisible = show;
            if (!show) return;
            _modeCol.Opacity = 0;
            _modeCol.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130)));
            var slide = _modeCol.RenderTransform as TranslateTransform;
            if (slide == null) { slide = new TranslateTransform(-10, 0); _modeCol.RenderTransform = slide; }
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
        }

        /// <summary>
        /// 2026-12-28 — 타이틀의 MULTI 옆에서 CREATE / JOIN 두 줄을 펼치고 접는다(START GAME 의 SOLO/DUO 와 같은 방식).
        /// START GAME 펼침과는 서로 배타적이다 — 하나를 열면 다른 쪽은 접힌다.
        /// </summary>
        private void ToggleMultiMenu()
        {
            if (_multiCol == null) return;
            bool show = _multiCol.Visibility != Visibility.Visible;
            if (show && _modeCol != null) { _modeCol.Visibility = Visibility.Collapsed; _modeCol.IsHitTestVisible = false; }
            _multiCol.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _multiCol.IsHitTestVisible = show;
            if (!show) return;
            _multiCol.Opacity = 0;
            _multiCol.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130)));
            var slide = _multiCol.RenderTransform as TranslateTransform;
            if (slide == null) { slide = new TranslateTransform(-10, 0); _multiCol.RenderTransform = slide; }
            slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
        }

        /// <summary>
        /// v2.0 P4 — 1인(SOLO) / 2인(DUO) 셋업으로 들어간다.
        /// 두 모드는 같은 화면(영웅 · 시나리오 · 모듈러 → 덱)을 쓰고, DUO 일 때만 플레이어별 선택이 붙는다.
        /// </summary>
        private void BeginGameSetup(bool duo)
        {
            _duoSetup = duo;
            _setupPlayer = 0;
            _setup.PlayerCount = duo ? 2 : 1;
            if (duo)
            {
                EnsureDuoHeroes();
            }
            else
            {
                _setup.HeroKey2 = "";
                _setup.CustomDeck = null;
                _setup.CustomDeckName = "";
                _setup.CustomDeck2 = null;
                _setup.CustomDeck2Name = "";
                _duoUseRec[0] = _duoUseRec[1] = true;
                _duoSaved[0] = _duoSaved[1] = null;
            }
            Audio.Play(SoundKind.Click);
            GoGameSetup();
        }

        /// <summary>
        /// 듀오 셋업의 두 영웅을 해금 상태에 맞춰 채운다 — 비어 있거나 잠겼거나 서로 같으면 다시 고른다.
        /// </summary>
        private void EnsureDuoHeroes()
        {
            if (_progress == null) _progress = Progress.CreateNew();
            List<HeroDeckInfo> open = CardDatabase.HeroDecks.Where(h => _progress.IsHeroUnlocked(h.Key)).ToList();
            if (open.Count == 0) return;
            bool ok1 = open.Any(h => h.Key == _setup.HeroKey);
            if (!ok1) _setup.HeroKey = open[0].Key;
            bool ok2 = open.Any(h => h.Key == _setup.HeroKey2);
            if (!ok2 || _setup.HeroKey2 == _setup.HeroKey)
            {
                HeroDeckInfo pick = open.FirstOrDefault(h => h.Key != _setup.HeroKey);
                _setup.HeroKey2 = pick != null ? pick.Key : _setup.HeroKey;
            }
        }

        private void ShowMenuNotice(string what)
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.7), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(26),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 28, 0.35)
            };
            var sp = new StackPanel();
            var t = Theme.Txt(what + " 준비 중", 22, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var m = Theme.Txt("준비 중인 기능입니다.", 14, Theme.Text);
            m.HorizontalAlignment = HorizontalAlignment.Center;
            m.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(m);
            var ok = Theme.BigButton("확인", () => CloseModal(layer), Theme.Gold);
            ok.Margin = new Thickness(0, 18, 0, 0);
            ok.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(ok);
            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
        }

        private void ShowOptions()
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.7), IsHitTestVisible = true };

            // v1.9.6 — 둥근 팝업 대신 9-슬라이스 모따기 패널.
            var sp = new StackPanel { Width = 300 };
            var t = Theme.Txt("옵션", 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);

            // 볼륨 — 라벨 + 슬라이더 + 퍼센트. BGM·효과음 공통 마스터 볼륨.
            var volRow = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });

            var volLabel = Theme.Txt("볼륨", 14, Theme.Text, true);
            volLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(volLabel, 0);
            volRow.Children.Add(volLabel);

            var volPct = Theme.Txt(Math.Round(Audio.MasterVolume * 100) + "%", 14, Theme.Gold, true);
            volPct.HorizontalAlignment = HorizontalAlignment.Right;
            volPct.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(volPct, 2);
            volRow.Children.Add(volPct);

            var vol = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = Math.Round(Audio.MasterVolume * 100),
                Margin = new Thickness(12, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Theme.Gold,
                Background = Theme.Line,
                BorderBrush = Theme.Line,
                IsSnapToTickEnabled = true,
                TickFrequency = 1
            };
            vol.ValueChanged += (s, e) =>
            {
                Audio.SetMasterVolume(e.NewValue / 100.0);
                volPct.Text = Math.Round(e.NewValue) + "%";
                // v3.17.20 — 바꾼 즉시 settings.json 에 저장(다음 실행 때 이 값으로 복원).
                SettingsStore.SetVolume((int)Math.Round(e.NewValue));
            };
            Grid.SetColumn(vol, 1);
            volRow.Children.Add(vol);
            sp.Children.Add(volRow);

            // 화면 모드 전환 + 닫기 — 세로 배치(위: 창모드/전체화면, 아래: 닫기).
            var btnCol = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };

            // Theme.Button이 MouseLeftButtonUp에서 e.Handled=true로 클릭을 끝내므로
            // 뒤에 핸들러를 또 붙이면 실행되지 않는다(2026-12-23 전체화면 안 됨 보고).
            // 동작은 버튼 생성 때 onClick으로 넘긴다.
            Border screen = null;
            screen = Theme.BigButton(IsFullscreen ? "창모드" : "전체화면", () =>
            {
                ToggleFullscreen();
                SetButtonText(screen, IsFullscreen ? "창모드" : "전체화면");
            }, Theme.Line);
            screen.Margin = new Thickness(0);
            screen.HorizontalAlignment = HorizontalAlignment.Stretch;
            btnCol.Children.Add(screen);

            // v3.17.7 — 카드 이미지 전체 백그라운드 다운로드(이어받기 + 진행률).
            TextBlock dlStatus = new TextBlock
            {
                Foreground = Theme.Dim,
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            Border dlAll = null;

            string FormatProgress(CardImageCache.DownloadAllProgress p)
            {
                if (p.Total <= 0) return "";
                int pct = Math.Min(100, (p.Done * 100) / p.Total);
                string s = $"{p.Done:N0} / {p.Total:N0} ({pct}%)";
                if (!p.Running && p.Done >= p.Total && p.Failed == 0) s = "완료 " + s;
                else if (!p.Running && p.Canceled) s = "중지 " + s;
                if (p.Failed > 0) s += $" · 실패 {p.Failed:N0}";
                if (p.Running) s += CardImageCache.GetDownloadAllPhaseText();
                return s;
            }

            void ApplyProgress(CardImageCache.DownloadAllProgress p)
            {
                if (dlAll != null) SetButtonText(dlAll, p.Running ? "다운로드 중지" : "카드 전부 받기");
                dlStatus.Text = FormatProgress(p);
                // 진행률 문구가 없을 때는 줄 자체를 접어 버튼 간격이 벌어지지 않게 한다.
                dlStatus.Visibility = string.IsNullOrEmpty(dlStatus.Text) ? Visibility.Collapsed : Visibility.Visible;
            }

            Action<CardImageCache.DownloadAllProgress> onProgress = p =>
            {
                Dispatcher.InvokeAsync(() => ApplyProgress(p));
            };
            CardImageCache.DownloadAllProgressChanged += onProgress;
            layer.Unloaded += (_, __) => CardImageCache.DownloadAllProgressChanged -= onProgress;

            dlAll = Theme.BigButton("카드 전부 받기", () =>
            {
                if (CardImageCache.GetDownloadAllStatus().Running)
                    CardImageCache.CancelDownloadAll();
                else
                    CardImageCache.StartDownloadAll();
            }, Theme.Line);
            dlAll.Margin = new Thickness(0, 8, 0, 0);
            dlAll.HorizontalAlignment = HorizontalAlignment.Stretch;
            btnCol.Children.Add(dlAll);
            btnCol.Children.Add(dlStatus);
            ApplyProgress(CardImageCache.GetDownloadAllStatus());

            // v3.17.7 — 카드 이미지 기기 캐시 삭제(제목만).
            var clearCache = Theme.BigButton("캐시 삭제", () =>
            {
                CardImageCache.ClearCache();
                CardView.ClearImageCaches();
            }, Theme.Line);
            clearCache.Margin = new Thickness(0, 8, 0, 0);
            clearCache.HorizontalAlignment = HorizontalAlignment.Stretch;
            btnCol.Children.Add(clearCache);

            var close = Theme.BigButton("닫기", () => CloseModal(layer), Theme.Gold);
            close.Margin = new Thickness(0, 8, 0, 0);
            close.HorizontalAlignment = HorizontalAlignment.Stretch;
            btnCol.Children.Add(close);
            sp.Children.Add(btnCol);

            var panel = MenuChrome.Panel(sp, null, new Thickness(28, 22, 28, 22));
            panel.Width = 360;
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Center;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
        }

        // ────────────────────────────────────────── 1단계: 영웅 + 시나리오 + 모듈러

        private void ShowGameSetup()
        {
            // 2026-12-28 — 멀티 방(room/starting)에서는 같은 SCENARIO 화면을 멀티 상태에 묶어 재사용한다.
            if (IsMultiSetupScreen()) { ShowMultiSetupSafe(); return; }
            // v3.8 — 셋업 화면을 그리다 예외가 나면 반쯤 그려진 화면(어두운 단이 위를 덮은 채)만 남아
            //  '게임 스타트 → 솔로에서 멈춘다'처럼 보인다. 그 경우 메인 메뉴로 돌아가고 이유를 알린다.
            try
            {
                ShowGameSetupCore();
            }
            catch (Exception ex)
            {
                try
                {
                    if (_menuLayer != null) { _overlay.Children.Remove(_menuLayer); _menuLayer = null; }
                }
                catch { }
                ShowMainMenu();
                ShowInfo("화면 오류", "시나리오 선택 화면을 열지 못했습니다.\n" + ex.Message);
            }
        }

        private void ShowGameSetupCore()
        {
            // 다시 그리기 전에 지금 스크롤 위치를 기억한다(v1.8.4).
            SaveSetupScroll();
            RemoveMenu();
            CardHover.LiveGame = null;   // v1.9.13 — 설정 화면의 카드 상세는 정적 수치
            CardHover.InGame = false;    // 영웅 선택 상세 — 일상·히어로 모두 활성 표시
            CardHover.CurrentForm = null;
            _setup = _setup ?? new GameSetup();
            if (_progress == null) _progress = Progress.CreateNew();
            EnsureSetupValid();

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ── 상단 바 — 아래 세 창의 양끝과 정확히 같은 폭. 제목 앞의 단계 동그라미는 없다.
            // v1.9.7 — 제목은 영어(SCENARIO).
            var bar = MenuChrome.TopBar("SCENARIO", Theme.Gold, MenuChrome.Back(ShowMainMenu));
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            // ── 본문: 영웅 | 시나리오 | 모듈러 — 셋 다 9-슬라이스 모따기 패널
            var body = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(368) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(368) });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // ① 영웅 — 해금된 영웅만, 컴팩트 카드 이미지로(이름·성향 글자 없음)
            // v1.9.7 — 카드끼리 간격을 좀 더 좁혔다(카드 124→132, 칸을 카드 폭에 맞춰 딱 붙인다).
            // v1.9.10 — 위아래로 벌어지던 원인(UniformGrid 가 스크롤 영역 높이만큼 늘어나 행 높이를 나눠 갖던 것)을 막는다.
            //   VerticalAlignment=Top 이면 행 높이가 카드 높이로 딱 맞고, 칸마다 HeroPickGap/2 여백을 주어
            //   위아래·좌우 모두 6px 씩 고르게 띄운다.
            var heroWrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                Width = (HeroPickCellW + HeroPickGap) * 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top
            };
            foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
            {
                if (!_progress.IsHeroUnlocked(h.Key)) continue;      // 잠긴 영웅은 아예 보이지 않는다
                heroWrap.Children.Add(HeroPickCard(h));
            }
            // v2.0 P4 — 듀오는 "어느 플레이어의 영웅을 고르는 중인가"를 영웅 목록 위에 두 줄로 보여 준다.
            // v3.7 (0-5) — 그 `1P xxx · 2P xxx` 줄은 영웅 목록을 스크롤해도 **위에 고정**된다.
            //  (스크롤 영역 안에 넣으면 카드와 함께 밀려 올라가 사라졌다.)
            var heroScroll = new ScrollViewer
            {
                // v1.9.7 — 스크롤바는 보이지 않게(휠·드래그 스크롤은 그대로 동작한다).
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = heroWrap
            };
            // v3.8.1 — heroWrap 은 heroScroll.Content 로 이미 부모가 정해졌다. 솔로에서 heroWrap 을
            //  다시 패널에 넣으면 "지정한 요소가 이미 다른 요소의 논리 자식입니다" 예외로 셋업 화면이 뜨지 않았다.
            //  솔로는 스크롤 영역 자체를, 듀오는 고정 탭 줄 + 스크롤 영역을 담은 Grid 를 패널 내용으로 쓴다.
            UIElement heroPanelContent;
            if (_duoSetup)
            {
                var duoGrid = new Grid();
                duoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                duoGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                var tabs = DuoHeroTabs();
                tabs.HorizontalAlignment = HorizontalAlignment.Center;
                tabs.Margin = new Thickness(0, 0, 0, 6);
                Grid.SetRow(tabs, 0);
                duoGrid.Children.Add(tabs);
                Grid.SetRow(heroScroll, 1);
                duoGrid.Children.Add(heroScroll);
                heroPanelContent = duoGrid;
            }
            else
            {
                heroPanelContent = heroScroll;
            }
            _setupHeroScroll = heroScroll;
            var heroPanel = MenuChrome.Panel(heroPanelContent, new Thickness(0, 0, 12, 0),
                new Thickness(32, 34, 32, 26));
            Grid.SetColumn(heroPanel, 0);
            body.Children.Add(heroPanel);

            // ② 시나리오 — 난이도(스탠다드/익스퍼트)는 스크롤 밖에 고정 → 팩별 구획 → 빌런 카드
            ScenarioInfo current = CardDatabase.Scenario(_setup.ScenarioKey);

            // v3.16.40 — 캠페인 빌런 난이도는 처음 정한 값으로 고정한다.
            //   이미 고정된 캠페인을 고른 상태면 선택 난이도를 고정값으로 맞추고 버튼을 잠근다.
            Difficulty? lockedDiff = LockedCampaignVillainDifficulty(current);
            // 캠페인 고정 구성과 반대쪽 난이도만 고정값으로 맞춘다.
            // 맨션 어택·로키의 스커미시/루키(표준 구성)·히로익(전문가 구성)은 같은 쪽이면 유지한다.
            if (lockedDiff.HasValue &&
                DifficultyRules.IsExpertBase(_setup.Difficulty) != (lockedDiff.Value == Difficulty.Expert))
                _setup.Difficulty = lockedDiff.Value;
            // 시나리오 전용 난이도는 해당 시나리오를 고를 때만 남는다.
            _setup.Difficulty = DifficultyRules.Normalize(current != null ? current.Key : "", _setup.Difficulty);

            // v1.9.7 — 난이도 버튼 줄은 스크롤 영역 밖에 두어 아래로 내려도 위에 고정된다.
            // 결정 사안 5·6 — 맨션 어택·로키는 스탠/익스 양옆에 스커미시·루키/히로익 버튼이 붙는다.
            var diffRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            foreach (Difficulty d in DifficultyRules.Available(current != null ? current.Key : ""))
                diffRow.Children.Add(DifficultyButton(d, DifficultyRules.LabelEn(current != null ? current.Key : "", d)));
            if (current != null && current.IsCampaign)
            {
                var diffNote = Theme.Txt(lockedDiff.HasValue
                    ? "🔒 캠페인 빌런 난이도 고정: " + (lockedDiff.Value == Difficulty.Expert ? "EXPERT" : "STANDARD")
                    : "캠페인 시작 때 빌런 난이도가 고정됩니다",
                    12.5, lockedDiff.HasValue ? Theme.Gold : Theme.Dim);
                diffNote.VerticalAlignment = VerticalAlignment.Center;
                diffNote.Margin = new Thickness(0);
                diffRow.Children.Add(diffNote);
            }

            var scenBody = new StackPanel();

            // 팩별로 묶어 구획한다(v1.8.4) — 코어(라이노·클로·울트론) / 그린 고블린 / 렉킹 크루.
            foreach (string pack in ScenarioPackOrder())
            {
                List<ScenarioInfo> inPack = CardDatabase.Scenarios
                    .Where(sc => (sc.Pack ?? "") == pack && _progress.IsScenarioVisible(sc))
                    .ToList();
                if (inPack.Count == 0) continue;
                scenBody.Children.Add(SectionLabel(PackName(pack)));
                var scenRow = new WrapPanel();
                foreach (ScenarioInfo sc in inPack) scenRow.Children.Add(ScenarioPickCard(sc));
                scenBody.Children.Add(scenRow);
            }

            if (!string.IsNullOrEmpty(_lockedHint))
            {
                var hint = Theme.Txt("🔒 " + _lockedHint, 13, Theme.Red, true);
                hint.Margin = new Thickness(2, 8, 0, 0);
                scenBody.Children.Add(hint);
            }

            var rightScroll = new ScrollViewer
            {
                // v1.9.7 — 스크롤바는 보이지 않게(휠 스크롤 유지).
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = scenBody
            };
            _setupListScroll = rightScroll;
            var rightFixed = new Grid();
            rightFixed.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightFixed.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rightFixed.Children.Add(diffRow);
            Grid.SetRow(rightScroll, 1);
            rightFixed.Children.Add(rightScroll);
            var scenPanel = MenuChrome.Panel(rightFixed, new Thickness(0, 0, 12, 0));
            Grid.SetColumn(scenPanel, 1);
            body.Children.Add(scenPanel);

            // ③ 모듈러 — 대표 카드 + 이름(+ 추천 배지)
            var modHead = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            modHead.Children.Add(Theme.Txt("모듈러", 15, Theme.Blue, true));
            // v3.7 (3-2 · 5-2) — 캠페인 시나리오면 마켓·평판·기술을 볼 수 있는 창을 연다.
            // v3.17.21 (2026-12-31) — GMW 는 시나리오 이름 옆 '마켓' 버튼이 같은 캠페인 창을 열어
            // 버튼이 중복이었고, 사용자가 이 중복 버튼을 지워 달라고 했다. GMW 에서는 머리말
            // '캠페인' 버튼을 두지 않는다(마켓 버튼·캠페인 진행 기능은 그대로).
            if (current != null && current.IsCampaign && current.CampaignKey != Progress.GmwCampaignKey)
            {
                ScenarioInfo campScen = current;
                var camp = Theme.Button("캠페인", () => ShowCampaignPanel(campScen), Theme.Gold, 13);
                camp.HorizontalAlignment = HorizontalAlignment.Right;
                camp.MinWidth = 84;
                camp.Margin = new Thickness(0, 0, 92, 0);
                modHead.Children.Add(camp);
            }
            var rand = Theme.Button("랜덤", RandomModule, Theme.Purple, 13);
            rand.HorizontalAlignment = HorizontalAlignment.Right;
            rand.MinWidth = 84;
            rand.Margin = new Thickness(0);
            modHead.Children.Add(rand);
            var modInner = new StackPanel();
            // 시빌 워 리더 — 메인 음모 1단계/2단계 선택을 모듈러보다 위에 둔다(사전 구성=추천).
            UIElement cwMainPicker = CivilWarMainSchemePicker(current);
            if (cwMainPicker != null) modInner.Children.Add(cwMainPicker);
            modInner.Children.Add(modHead);

            if (current != null && current.HasFixedModules)
            {
                // v1.9.0 — 원작 조우 덱 구성이 정해진 시나리오(레드 스컬의 부상)
                var fixedSp = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
                var fixedNote = Theme.Txt("원작 구성대로 고정됩니다", 12.5, Theme.Gold);
                fixedSp.Children.Add(fixedNote);
                foreach (string mk in current.FixedModules)
                {
                    ModuleInfo fm = CardDatabase.Module(mk);
                    var nm = Theme.Txt("· " + (fm != null ? fm.Ko : mk), 12.5, Theme.Text);
                    nm.Margin = new Thickness(2, 3, 0, 0);
                    fixedSp.Children.Add(nm);
                }
                modInner.Children.Add(fixedSp);
            }
            else if (current != null && current.Pack == "hood")
            {
                // 결정 사안 10 — 더 후드: 전체 모듈러 풀에서 정확히 7종을 고른다.
                modInner.Children.Add(HoodModulePicker(current));
            }
            else if (current != null && current.ModulesPick > 0)
            {
                // v3.15 — 모조매니아: 장르 모듈러 6종 중 마고그 1 · 스파이럴 3 · 모조 1+인원을 고른다.
                modInner.Children.Add(MultiModulePicker(current));
            }
            else if (current != null && current.NoModules)
            {
                var fixedNote = Theme.Txt("모듈러 사용 X", 12.5, Theme.Gold);
                fixedNote.Margin = new Thickness(2, 4, 2, 4);
                modInner.Children.Add(fixedNote);
            }
            else
            {
                // v1.8.6 — 모듈러 목록도 세로 두 줄(2열).
                var modWrap = new System.Windows.Controls.Primitives.UniformGrid
                {
                    Columns = 2,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                foreach (ModuleOrderEntry e in ModuleCatalog.Order(current, CardDatabase.Modules))
                {
                    if (!ModuleCatalog.Unlocked(e.Module, _progress)) continue;   // 해당 팩을 해금해야 오픈
                    modWrap.Children.Add(ModuleCard(e, current));
                }
                modInner.Children.Add(modWrap);
            }
            // 결정 사안 4 — 요구 개수를 채운 뒤 호프·롱샷을 개수 밖으로 추가(모듈러 사용 X 제외).
            if (current != null && !current.NoModules)
                modInner.Children.Add(ExtraModulePicker(current));
            // 결정 사안 13 — 모듈러 목록 맨 밑 대체 세트 토글(표준 II·전문가 II, 개수 차지 없음).
            if (current != null && !current.NoModules)
                modInner.Children.Add(ReplacementModulePicker(current));
            var modScroll = new ScrollViewer
            {
                // v1.9.7 — 스크롤바는 보이지 않게(휠 스크롤 유지).
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = modInner
            };
            _setupModuleScroll = modScroll;
            var modPanel = MenuChrome.Panel(modScroll, null, new Thickness(32, 34, 32, 26));
            Grid.SetColumn(modPanel, 2);
            body.Children.Add(modPanel);

            // ── 발걸음 — 오른쪽 아래 '다음 →'
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var next = Theme.Button("다음 →", GoDeckSetup, Theme.Gold, 22);
            next.MinWidth = 260;
            next.Padding = new Thickness(30, 14, 30, 14);
            next.CornerRadius = new CornerRadius(11);
            next.Margin = new Thickness(0);
            foot.Children.Add(next);
            Grid.SetRow(foot, 2);
            root.Children.Add(foot);

            layer.Children.Add(root);
            BringHoverToFront();
            RestoreSetupScroll();
        }

        /// <summary>다시 그리기 직전의 스크롤 위치를 기억한다(v1.8.4).</summary>
        private void SaveSetupScroll()
        {
            try
            {
                if (_setupHeroScroll != null) _setupHeroOffset = _setupHeroScroll.VerticalOffset;
                if (_setupListScroll != null) _setupListOffset = _setupListScroll.VerticalOffset;
                if (_setupModuleScroll != null) _setupModuleOffset = _setupModuleScroll.VerticalOffset;
            }
            catch { }
        }

        /// <summary>새로 그린 스크롤에 기억한 위치를 되돌린다 — 레이아웃이 잡힌 뒤에 적용해야 먹는다.</summary>
        private void RestoreSetupScroll()
        {
            RestoreScroll(_setupHeroScroll, _setupHeroOffset);
            RestoreScroll(_setupListScroll, _setupListOffset);
            RestoreScroll(_setupModuleScroll, _setupModuleOffset);
        }

        private void RestoreScroll(ScrollViewer sv, double offset)
        {
            if (sv == null || offset <= 0.5) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { sv.ScrollToVerticalOffset(offset); }
                catch { }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>설정이 해금 상태와 어긋나지 않게 맞춘다(첫 실행·초기화·해금 변경 후).</summary>
        private void EnsureSetupValid()
        {
            // 2026-12-26 — 완료된 캠페인은 선택 화면에 들어올 때 자동 초기화한다.
            //  (완료 직후·예전 세이브 모두 여기서 1단계가 다시 열린다. 클리어 기록은 남는다.)
            try
            {
                if (_progress.ResetCompletedCampaigns() > 0)
                    ProgressStore.Save(_progress);
            }
            catch { }
            ScenarioInfo sc = CardDatabase.Scenario(_setup.ScenarioKey);
            bool ScenarioOpen(ScenarioInfo x) => x != null && (x.IsCampaign
                ? _progress.IsCampaignScenarioOpen(_setup.HeroKey, x)
                : _progress.IsScenarioUnlocked(x.Key));
            bool ok = sc != null && sc.Key == _setup.ScenarioKey && ScenarioOpen(sc);
            if (!ok)
            {
                ScenarioInfo pick = null;
                // 2026-12-26 — 지금 가리키는 캠페인 시나리오가 닫혔으면 그 캠페인의
                //  다음 차례(완료 후 초기화됐으면 1단계)를 먼저 고른다.
                if (sc != null && sc.IsCampaign)
                {
                    int curStage = _progress.CampaignStageFor(_setup.HeroKey, sc.CampaignKey);
                    ScenarioInfo cand = Progress.CampaignScenario(sc.CampaignKey, curStage + 1);
                    if (ScenarioOpen(cand)) pick = cand;
                }
                // v3.15.3 — 진행 중인 캠페인이 있으면 그 영웅이 이어서 할 **다음 단계**를 기본으로 고른다.
                //   재플레이 잠금으로 클리어한 단계가 닫히므로, 클리어 직후 화면이 그 단계를 가리키면 여기서 넘어간다.
                //   (레드 스컬·GMW 만 다음 단계로 넘겨 주던 것을 다섯 캠페인 모두로 넓혔다.)
                if (pick == null)
                    foreach (string campKey in new[]
                    {
                        Progress.RedSkullCampaign, Progress.GmwCampaignKey,
                        Progress.MtsCampaignKey, Progress.SmCampaignKey, Progress.W6CampaignKey,
                        Progress.NeCampaignKey, Progress.AoACampaignKey, Progress.AoSCampaignKey,
                        Progress.FneCampaignKey
                    })
                    {
                        int campStage = _progress.CampaignStageFor(_setup.HeroKey, campKey);
                        if (campStage <= 0 || campStage >= 5) continue;
                        ScenarioInfo cand = Progress.CampaignScenario(campKey, campStage + 1);
                        if (ScenarioOpen(cand)) { pick = cand; break; }
                    }
                if (!ScenarioOpen(pick))
                {
                    pick = null;
                    foreach (ScenarioInfo s in CardDatabase.Scenarios)
                        if (ScenarioOpen(s)) { pick = s; break; }
                }
                if (pick == null) pick = CardDatabase.Scenarios[0];
                _setup.ScenarioKey = pick.Key;
                _setup.ModuleKey = pick.Recommend;
            }

            HeroDeckInfo hd = CardDatabase.HeroDeck(_setup.HeroKey);
            if (hd == null || hd.Key != _setup.HeroKey || !_progress.IsHeroUnlocked(hd.Key))
            {
                foreach (HeroDeckInfo h in CardDatabase.HeroDecks)
                    if (_progress.IsHeroUnlocked(h.Key)) { _setup.HeroKey = h.Key; break; }
                _useRecommendedDeck = true;
                _savedDeck = null;
            }
            if (string.IsNullOrEmpty(_setup.ModuleKey)) _setup.ModuleKey = CardDatabase.Scenario(_setup.ScenarioKey).Recommend;
            ModuleInfo mod = CardDatabase.Module(_setup.ModuleKey);
            // 결정 사안 18·4·13 — 캠페인 전용/개수 밖 추가/대체 세트 모듈러가 예전 단일 선택으로 남아 있으면 추천으로 되돌린다.
            if (mod != null && (ModuleCatalog.IsCampaignOnly(mod.Key) || ModuleCatalog.IsExtra(mod.Key) || ModuleCatalog.IsReplacementToggle(mod.Key)))
            {
                ScenarioInfo sc3 = CardDatabase.Scenario(_setup.ScenarioKey);
                _setup.ModuleKey = sc3 != null ? sc3.Recommend : _setup.ModuleKey;
                mod = CardDatabase.Module(_setup.ModuleKey);
            }
            if (mod != null && !ModuleCatalog.Unlocked(mod, _progress))
            {
                ScenarioInfo sc2 = CardDatabase.Scenario(_setup.ScenarioKey);
                _setup.ModuleKey = sc2 != null ? sc2.Recommend : _setup.ModuleKey;
            }
            // v2.0 P4 — 듀오는 두 번째 영웅도 해금 상태에 맞추고, 둘이 겹치지 않게 한다.
            if (_duoSetup) EnsureDuoHeroes();
            // v3.17.21 (2026-12-31) — 진행 중인 듀오 캠페인의 2P 영웅은 1P 기준으로 저장된 짝으로
            // 고정한다(멀티 로비 campHeroAuto 와 같은 규칙). 다르면 여기서 바로 맞춘다.
            string lockedDuo2 = LockedDuoCampaignHero2(CardDatabase.Scenario(_setup.ScenarioKey));
            if (!string.IsNullOrEmpty(lockedDuo2) && _setup.HeroKey2 != lockedDuo2)
            {
                _setup.HeroKey2 = lockedDuo2;
                _duoUseRec[1] = true;
                _duoSaved[1] = null;
            }
        }

        /// <summary>
        /// v3.17.21 (2026-12-31) — 로컬 듀오 캠페인에서 1P 기준으로 고정되는 2P 영웅.
        /// 저장된 듀오 영웅 짝(CampaignDuoHeroPair)이 있고 1P 가 그 슬롯의 영웅이면 그 짝을 돌려준다
        /// (없으면 null). 2P 를 바꾸려 하면 이 값으로 막고 안내한다.
        /// </summary>
        private string LockedDuoCampaignHero2(ScenarioInfo sc)
        {
            if (!_duoSetup || sc == null || !sc.IsCampaign || _progress == null) return null;
            if (string.IsNullOrEmpty(_setup.HeroKey)) return null;
            List<string> pair = null;
            try { pair = _progress.CampaignDuoHeroPair(sc.CampaignKey, _setup.HeroKey); } catch { }
            if (pair == null || pair.Count != 2 || pair[0] != _setup.HeroKey || string.IsNullOrEmpty(pair[1])) return null;
            return pair[1];
        }

        /// <summary>왼쪽 영웅 목록 — 컴팩트 카드 이미지만(마우스를 올리면 두 면의 효과 팝업).</summary>
        /// <summary>
        /// v1.9.9 — 영웅 카드 한 칸의 폭 = 잘라 낸 영웅 카드 폭과 정확히 같다(여백 없이).
        /// 선택 테두리는 칸을 키우지 않고 카드 위에 그린다(HeroPickCard).
        /// </summary>
        private const double HeroPickCardW = 132;
        private const double HeroPickCellW = HeroPickCardW;
        /// <summary>v1.9.10 — 영웅 칸 사이 간격(위아래·좌우 동일). 딱 붙지 않게 조금씩 띄운다.</summary>
        private const double HeroPickGap = 6;

        private Grid HeroPickCard(HeroDeckInfo h)
        {
            // v2.0 P4 — 듀오에서는 지금 고르는 플레이어(_setupPlayer)의 영웅이 선택 상태다.
            string current = _duoSetup
                ? (_setupPlayer == 0 ? _setup.HeroKey : _setup.HeroKey2)
                : _setup.HeroKey;
            string opposite = _duoSetup
                ? (_setupPlayer == 0 ? _setup.HeroKey2 : _setup.HeroKey)
                : null;
            bool sel = current == h.Key;
            var cv = new CardView(new Card(CardDatabase.Get(h.Hero)), HeroPickCardW, false, true, CardCrop.Hand)
            {
                OverlayZoom = true,
                VerticalAlignment = VerticalAlignment.Top
            };
            cv.Hovered += v =>
            {
                if (CardHover.Host != null)
                {
                    CardHover.CurrentForm = null;   // 영웅 선택 상세 — 일상·히어로 모두 활성 표시
                    CardHover.InGame = false;
                    CardHover.Host.Show(new Card(CardDatabase.Get(h.Hero)), cv);
                }
            };
            cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };

            // v1.9.9 — 칸 크기 = 카드 크기. 선택 표시는 같은 칸 안에 테두리로 덮어 그린다.
            var cell = new Grid
            {
                Width = HeroPickCardW,
                Height = cv.Height,
                Margin = new Thickness(HeroPickGap / 2),
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            cell.Children.Add(cv);

            if (sel)
            {
                var mark = new Border
                {
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(2.5),
                    CornerRadius = new CornerRadius(7),
                    Background = Theme.Alpha(Theme.Gold, 0.10),
                    IsHitTestVisible = false,
                    Effect = Theme.Glow(Theme.Gold, 16, 0.5)
                };
                cell.Children.Add(mark);
            }
            // 다른 플레이어가 이미 고른 영웅 — 작은 번호표만 붙인다(부가 설명 없음).
            if (!sel && !string.IsNullOrEmpty(opposite) && opposite == h.Key)
            {
                var tag = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.86),
                    BorderBrush = Theme.Blue,
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(5, 0, 5, 1),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(3),
                    IsHitTestVisible = false,
                    Child = Theme.Num(_setupPlayer == 0 ? "P2" : "P1", 10.5, Theme.Blue)
                };
                cell.Children.Add(tag);
            }

            cell.MouseLeftButtonUp += (s, e) =>
            {
                if (_duoSetup)
                {
                    // v3.17.21 — 듀오 캐페인의 2P 영웅은 1P 기준으로 고정이라 바꿀 수 없다(안내만).
                    string lockedDuo2 = LockedDuoCampaignHero2(CardDatabase.Scenario(_setup.ScenarioKey));
                    if (_setupPlayer == 1 && !string.IsNullOrEmpty(lockedDuo2) && h.Key != lockedDuo2)
                    {
                        Audio.Play(SoundKind.Deny);
                        HeroDeckInfo fixedHd = CardDatabase.HeroDeck(lockedDuo2);
                        ShowInfo("캠페인", "듀오 캠페인은 1P 기준으로 2P 영웅이 고정되어 있습니다.\n\n2P는 '" +
                            (fixedHd != null ? fixedHd.Ko : lockedDuo2) + "'(으)로 이어서 해야 합니다.");
                        return;
                    }
                    // 다른 플레이어의 영웅을 고르면 둘을 맞바꾼다(같은 영웅이 될 수 없다).
                    if (h.Key == opposite)
                    {
                        if (_setupPlayer == 0) { _setup.HeroKey = h.Key; _setup.HeroKey2 = current; }
                        else { _setup.HeroKey2 = h.Key; _setup.HeroKey = current; }
                    }
                    else if (current != h.Key)
                    {
                        if (_setupPlayer == 0) _setup.HeroKey = h.Key; else _setup.HeroKey2 = h.Key;
                    }
                    if (current != h.Key)
                    {
                        _duoUseRec[_setupPlayer] = true;
                        _duoSaved[_setupPlayer] = null;
                    }
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                    return;
                }
                if (_setup.HeroKey != h.Key)
                {
                    // v1.9.13 — 캠페인 진행 중에도 다른 영웅을 골라 플레이할 수 있다.
                    //   (엔진은 영웅별로 캠페인 슬롯을 따로 저장하므로, 돌아오면 그 영웅의 진도에서 이어진다.)
                    _setup.HeroKey = h.Key;
                    _useRecommendedDeck = true;
                    _savedDeck = null;
                }
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            };
            return cell;
        }

        /// <summary>
        /// v2.0 P4 — 듀오 셋업의 플레이어 탭( 1P / 2P ). 누르면 그 플레이어의 영웅을 고른다.
        /// 고른 영웅 이름만 함께 적는다(설명 문구 없음).
        /// </summary>
        private Grid DuoHeroTabs()
        {
            var row = new Grid { Width = (HeroPickCellW + HeroPickGap) * 2, Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 2; i++)
            {
                bool on = _setupPlayer == i;
                HeroDeckInfo hd = CardDatabase.HeroDeck(i == 0 ? _setup.HeroKey : _setup.HeroKey2);
                var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                var num = Theme.Num(i == 0 ? "1P" : "2P", 13, on ? Theme.Gold : Theme.Dim);
                num.Margin = new Thickness(0, 0, 6, 0);
                sp.Children.Add(num);
                sp.Children.Add(Theme.Txt(hd != null ? hd.Ko : "", 13, on ? Theme.Text : Theme.Dim, true));
                var cell = new Border
                {
                    Background = on ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = on ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(on ? 2 : 1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 7, 12, 7),
                    Margin = new Thickness(4, 0, 4, 0),
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                int idx = i;
                cell.MouseLeftButtonUp += (s, e) =>
                {
                    if (_setupPlayer == idx) return;
                    _setupPlayer = idx;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                Grid.SetColumn(cell, i);
                row.Children.Add(cell);
            }
            return row;
        }

        /// <summary>이 설정의 시나리오를 지금 시작할 수 있는가(캠페인은 영웅별 순차 해금).</summary>
        private bool IsScenarioOpenForSetup(ScenarioInfo sc)
        {
            if (sc == null || sc.Key != _setup.ScenarioKey) return false;
            return sc.IsCampaign
                ? _progress.IsCampaignScenarioOpen(_setup.HeroKey, sc)
                : _progress.IsScenarioUnlocked(sc.Key);
        }

        /// <summary>
        /// v3.15.3 — 캠페인 단계가 잠긴 까닭(한 줄). 재플레이 잠금·패배 잠금·아직 차례 아님을 구분한다.
        /// </summary>
        private string CampaignLockText(ScenarioInfo sc)
        {
            if (sc == null || !sc.IsCampaign) return "";
            // v3.16.11 — 패배는 잠그지 않는다(같은 시나리오부터 재도전).
            if (_progress.IsCampaignStageCleared(_setup.HeroKey, sc))
                return "이미 클리어한 단계입니다 (초기화 후 재도전).";
            return $"캠페인 {sc.CampaignOrder}번째 — {sc.CampaignOrder - 1}번째 시나리오를 먼저 클리어해야 열립니다.";
        }

        /// <summary>잠긴 시나리오 안내 문구.</summary>
        private string LockedScenarioMessage(ScenarioInfo sc)
        {
            if (sc == null) return "";
            if (sc.IsCampaign)
            {
                int stage = _progress.CampaignStageFor(_setup.HeroKey, sc.CampaignKey);
                GmwCampaign gmw = sc.CampaignKey == Progress.GmwCampaignKey ? _progress.FindGmw(_setup.HeroKey) : null;
                string why;
                if (_progress.IsCampaignStageCleared(_setup.HeroKey, sc))
                    why = "이미 클리어한 단계입니다 — 초기화 전까지 다시 플레이할 수 없습니다.\n이름 옆 [초기화]로 그 단계부터 되돌리면 다시 도전할 수 있습니다.";
                else
                    why = $"{sc.CampaignOrder - 1}번째 시나리오까지 클리어해야 열립니다.";
                return $"'{sc.Ko}'는 캠페인 {sc.CampaignOrder}번째 시나리오입니다.\n" +
                       $"{CardDatabase.HeroDeck(_setup.HeroKey).Ko}의 진행은 {stage}/5 — {why}" +
                       (gmw == null ? "" : $"\n유닛 {gmw.Units} · 마켓 {gmw.Market.Count}장");
            }
            return $"'{sc.Ko}'는 아직 열리지 않았습니다.\n{Josa.Eul(_progress.UnlockRequirementText(sc.Key))} 먼저 달성해 주세요.";
        }

        // v1.9.13 — CampaignHeroInProgress() 잠금을 없앴다.
        //   캠페인은 영웅별 슬롯(Progress.HeroProgress.Campaign)으로 저장되므로 영웅을 바꿔 플레이해도
        //   각자의 진도가 그대로 남고, 돌아오면 그 단계에서 이어진다.

        /// <summary>오른쪽 시나리오 카드 — 컴팩트 크롭한 빌런 카드. 미해금이면 흑백 + 개방 조건.</summary>
        private Border ScenarioPickCard(ScenarioInfo sc)
        {
            // v1.9.0 — 캠페인 시나리오는 '영웅별' 순차 해금이다(목록에는 5개가 모두 보인다).
            bool unlocked = sc.IsCampaign
                ? _progress.IsCampaignScenarioOpen(_setup.HeroKey, sc)
                : _progress.IsScenarioUnlocked(sc.Key);
            bool sel = _setup.ScenarioKey == sc.Key;

            // v3.16.40 — 캠페인 카드는 그 캠페인의 고정 빌런 난이도로 빌런 면을 보여 준다.
            Difficulty cardDiff = LockedCampaignVillainDifficulty(sc) ?? _setup.Difficulty;
            string code = sc.Villains(cardDiff).FirstOrDefault() ?? "";
            CardDef def = !string.IsNullOrEmpty(code) && CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code) : null;

            var sp = new StackPanel();
            // v1.9.9 — 클리어 기록 배지는 이름 밑이 아니라 빌런 카드 위(아래쪽 가운데)에 건다.
            // v1.9.13 — 캠페인 전용 배지(`캠페인 N/5` · `클리어` · `다음`)를 없앴다.
            //   캠페인 시나리오도 일반 시나리오와 똑같이 클리어 턴 배지(`스탠 N턴` · `익스 N턴`)만 보여 준다.
            StackPanel recordBadges = null;
            if (unlocked)
            {
                ScenarioClearRecord rec = _progress.FindRecord(_setup.HeroKey, sc.Key);
                if (rec != null && rec.AnyClear)
                {
                    // 결정 사안 5·6 공통 — 클리어 기록은 상위 2개 난이도만 표시한다.
                    recordBadges = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                    foreach (var top in rec.TopTwoRecords())
                    {
                        string label = DifficultyRules.BadgeKo(sc.Key, top.Difficulty) +
                                       (top.BestTurns > 0 ? " " + top.BestTurns + "턴" : "");
                        Brush color = top.Difficulty == Difficulty.Low ? Theme.Sky :
                                      top.Difficulty == Difficulty.Expert ? Theme.Red :
                                      top.Difficulty == Difficulty.Heroic ? Theme.Gold :
                                      top.Difficulty == Difficulty.Extreme ? Theme.Purple : Theme.Green;
                        recordBadges.Children.Add(RecordBadge(label, color));
                    }
                }
            }

            if (def != null)
            {
                // TODO-1 — 시나리오 선택의 빌런 카드도 빌런 크롭으로 통일(v1.8.3)
                var cv = new CardView(new Card(def), 186, false, true, CardCrop.Villain) { OverlayZoom = true };
                if (!unlocked) cv.SetGrayscale(true);
                // v1.9.13 — 미해금 빌런 카드는 호버 상세(CardHover.Host.Show)를 띄우지 않는다.
                if (unlocked)
                {
                    cv.Hovered += v =>
                    {
                        CardHover.CurrentForm = null;
                        if (CardHover.Host != null) CardHover.Host.Show(new Card(def), cv);
                    };
                    cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                }

                if (recordBadges == null)
                {
                    sp.Children.Add(cv);
                }
                else
                {
                    // 카드 위 아래쪽 가운데 — 여러 배지는 가로 일렬로 놓고 전체를 가운데 정렬한다.
                    // v1.9.10 — 배지를 감싸던 반투명 띠/창은 없앤다. 글자에 그림자만 주어 카드 그림 위에서도 읽히게.
                    var box = new Grid();
                    box.Children.Add(cv);
                    recordBadges.HorizontalAlignment = HorizontalAlignment.Center;
                    recordBadges.VerticalAlignment = VerticalAlignment.Bottom;
                    recordBadges.Margin = new Thickness(0, 0, 0, 7);
                    recordBadges.IsHitTestVisible = false;
                    box.Children.Add(recordBadges);
                    sp.Children.Add(box);
                }
            }
            else if (recordBadges != null)
            {
                // 빌런 카드 그림이 없는 시나리오 — 배지만 이름 아래에 남긴다.
                recordBadges.Margin = new Thickness(0, 2, 0, 2);
                sp.Children.Add(recordBadges);
            }

            // 이름 줄 — 캠페인 시나리오는 이름 옆에 작은 초기화 버튼을 둔다(v1.9.0).
            // v3.15.3 — **이미 클리어한 단계 카드**에 초기화 버튼을 보여 준다.
            //  · 끝까지 깬 캠페인뿐 아니라 **진행 중인 캠페인**에서도 보인다(그 단계부터 되돌리기).
            //  · 재플레이 잠금으로 클리어한 단계가 잠기므로, 그 카드의 [초기화]가 다시 도전하는 길이 된다.
            //  (그 캠페인의 자기 슬롯을 읽는다 — MTS·SM 이 레드 스컬 슬롯을 읽어 전체 클리어처럼 보이던 문제 수정.)
            var nameRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 1) };
            var nameTxt = Theme.Txt(sc.Ko, 13.5, sel && unlocked ? Theme.Gold : Theme.Text, true);
            nameTxt.VerticalAlignment = VerticalAlignment.Center;
            nameRow.Children.Add(nameTxt);
            if (sc.IsCampaign && _progress.IsCampaignStageCleared(_setup.HeroKey, sc))
            {
                int order = sc.CampaignOrder;   // 이 빌런 = 캠페인 order 단계
                var reset = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg2, 0.95),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = Theme.Txt("초기화", 10.5, Theme.Red)
                };
                reset.MouseLeftButtonUp += (s2, e2) =>
                {
                    e2.Handled = true;
                    string heroKey = _setup.HeroKey;
                    string campKey = sc.CampaignKey;
                    bool hasSnap = order <= 1 || HasCampaignSnapshot(heroKey, campKey, order - 1);
                    // v3.7 (0-1) — 확인창은 `x단계 ~ 되돌립니다.`까지만 보여 준다.
                    string head = order <= 1
                        ? $"{order}단계 {sc.Ko} 이후 진행을 초기화하고 캠페인을 처음 상태로 되돌립니다.\n(캠페인 모드와 빌런 난이도도 처음부터 다시 정합니다.)"
                        : $"{order}단계 {sc.Ko} 이후 진행을 초기화하고 {order - 1}단계 클리어 상태로 되돌립니다.";
                    ShowConfirm("캠페인 초기화", head, "초기화", () =>
                    {
                        // v3.7 — 초기화도 그 캠페인의 자기 슬롯을 되돌린다(MTS·SM 포함).
                        if (campKey == Progress.GmwCampaignKey) _progress.RollbackGmw(heroKey, order);
                        else if (campKey == Progress.MtsCampaignKey) _progress.RollbackMts(heroKey, order);
                        else if (campKey == Progress.SmCampaignKey) _progress.RollbackSm(heroKey, order);
                        else if (campKey == Progress.W6CampaignKey) _progress.RollbackW6(heroKey, order);
                        else if (campKey == Progress.NeCampaignKey) _progress.NeRollback(heroKey, order);
                        else if (campKey == Progress.AoACampaignKey) _progress.AoARollback(heroKey, order);   // v3.16.10
                        else if (campKey == Progress.AoSCampaignKey) _progress.AoSRollback(heroKey, order);   // v3.16.14
                        else if (campKey == Progress.FneCampaignKey) _progress.FneRollback(heroKey, order);   // Wave 11
                        else if (campKey == Progress.MojoCampaignKey) _progress.RollbackMojo(heroKey, order);   // 모조매니아
                        else _progress.RollbackCampaign(heroKey, order);
                        try { ProgressStore.Save(_progress); } catch (Exception) { }
                        // 이 빌런(order번)을 다시 고르게 맞춘다.
                        ScenarioInfo again = CardDatabase.Scenario(sc.Key);
                        if (again != null) { _setup.ScenarioKey = again.Key; _setup.ModuleKey = again.Recommend; }
                        Audio.Play(SoundKind.Click);
                        ShowGameSetup();
                    });
                };
                nameRow.Children.Add(reset);
            }
            // GMW 시나리오는 이름 옆 '마켓' 버튼으로 시나리오 사이사이 바로 마켓을 연다.
            if (sc.CampaignKey == Progress.GmwCampaignKey)
            {
                ScenarioInfo marketScen = sc;
                var market = new Border
                {
                    Background = Theme.Alpha(Theme.Gold, 0.18),
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = Theme.Txt("마켓", 10.5, Theme.Gold, true),
                    ToolTip = Theme.Tip("마켓", "갤럭시의 수배자들 마켓을 엽니다. 보유 유닛으로 카드를 살 수 있습니다.", Theme.Gold)
                };
                market.MouseLeftButtonUp += (s2, e2) =>
                {
                    e2.Handled = true;   // 시나리오 선택으로 번지지 않게
                    Audio.Play(SoundKind.Click);
                    ShowCampaignPanel(marketScen);
                };
                nameRow.Children.Add(market);
            }
            sp.Children.Add(nameRow);

            if (!unlocked)
            {
                string tip = sc.IsCampaign
                    ? CampaignLockText(sc)
                    : _progress.UnlockRequirementText(sc.Key);
                var req = Theme.Txt("🔒", 13, Theme.Red);
                req.HorizontalAlignment = HorizontalAlignment.Center;
                req.TextAlignment = TextAlignment.Center;
                req.ToolTip = Theme.Tip("잠김", tip, Theme.Red);
                sp.Children.Add(req);
            }
            // v1.9.9 — 클리어 기록·캠페인 배지는 빌런 카드 위(아래쪽 가운데)로 옮겼다(recordBadges).

            var b = new Border
            {
                Background = sel && unlocked ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg, 0.9),
                BorderBrush = sel && unlocked ? Theme.Gold : Theme.Line,
                BorderThickness = new Thickness(sel && unlocked ? 3 : 1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 12, 12),
                Cursor = Cursors.Hand,
                Child = sp
            };

            b.MouseLeftButtonUp += (s2, e) =>
            {
                if (!unlocked)
                {
                    _lockedHint = sc.IsCampaign
                        ? CampaignLockText(sc)
                        : _progress.UnlockRequirementText(sc.Key);
                    Audio.Play(SoundKind.Deny);
                    ShowGameSetup();
                    return;
                }
                _lockedHint = "";
                if (_setup.ScenarioKey != sc.Key)
                {
                    _setup.ScenarioKey = sc.Key;
                    _setup.ModuleKey = sc.Recommend;
                    _setup.MainSchemeStage1 = "";
                    _setup.MainSchemeStage2 = "";
                    // 다른 시나리오로 옮기면 전용 난이도 버튼이 사라지고 선택은 스탠다드로 이동한다.
                    _setup.Difficulty = DifficultyRules.Normalize(sc.Key, _setup.Difficulty);
                }
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            };
            return b;
        }

        private static string PackName(string pack)
        {
            switch (pack)
            {
                case "":
                case null:
                case "core": return "코어";   // v1.8.4 — '코어팩' → '코어'
                case "gob": return "그린 고블린";
                case "twc": return "렉킹 크루";
                case "trors": return "레드 스컬의 부상";
                case "toafk": return "과거와 미래의 캉";
                case "gmw": return "갤럭시의 수배자들";
                case "mts": return "매드 타이탄의 그림자";
                case "hood": return "더 후드";
                case "sm": return "사악한 동기";
                case "wave1b": return "Wave 1 영웅";
                case "wave1": return "Wave 1";
                case "ant": return "앤트맨";
                case "wsp": return "와스프";
                case "qsv": return "퀵실버";
                case "scw": return "스칼렛 위치";
                case "stld": return "스타로드";
                case "gam": return "가모라";
                case "drax": return "드랙스";
                case "vnm": return "베놈";
                case "nebu": return "네뷸라";
                case "warm": return "워 머신";
                case "valk": return "발키리";
                case "vision": return "비전";
                case "nova": return "노바";
                case "ironheart": return "아이언하트";
                case "spiderham": return "스파이더햄";
                case "spdr": return "SP//dr";
                case "mut_gen": return "뮤턴트 제네시스";
                case "cyclops": return "사이클롭스";
                case "phoenix": return "피닉스";
                case "wolverine": return "울버린";
                case "storm": return "스톰";
                case "gambit": return "갬빗";
                case "rogue": return "로그";
                case "mojo": return "모조매니아";
                case "next_evol": return "넥스트 에볼루션";   // v3.16 — Wave 7
                case "psylocke": return "사일록";             // v3.16.2 — Wave 7-3
                case "angel": return "엔젤";
                case "x23": return "X-23";                  // v3.16.3 — Wave 7-4
                case "deadpool": return "데드풀";
                case "iceman": return "아이스맨";        // Wave 8
                case "aoa": return "에이지 오브 아포칼립스";   // v3.16.9 — Wave 8-2 (v3.16.10 시나리오 포함)
                case "bishop": return "비숍";
                case "magik": return "매직";
                case "jubilee": return "주빌리";          // v3.16.11 — Wave 8-4
                case "ncrawler": return "나이트크롤러";
                case "magneto": return "매그니토";
                case "aos": return "에이전트 오브 S.H.I.E.L.D.";   // v3.16.14 — Wave 9
                case "bp": return "블랙 팬서 (슈리)";     // Wave 9 코드 51
                case "black-panther-shuri": return "블랙 팬서 (슈리)";   // Wave 9 코드 51
                case "silk": return "실크";              // Wave 9 코드 52
                case "falcon": return "팔콘";              // Wave 9 코드 53
                case "winter": return "윈터 솔저";         // Wave 9 코드 54
                case "winter-soldier": return "윈터 솔저";
                case "tt": return "트릭스터 테이크오버";   // Wave 9 코드 55
                case "cw": return "시빌 워";              // Wave 10 코드 56
                case "synthezoid": return "신서조이드 스맥다운";   // Wave 10 코드 57
                case "wonder_man": return "원더맨";        // Wave 10 코드 58(herodecks pack)
                case "wonder-man": return "원더맨";        // Wave 10 코드 58(PackOwner)
                case "hercules": return "헤라클레스";      // Wave 10 코드 59
                case "fne": return "악을 두려워 말라";   // Wave 11 코드 60
                case "daredevil": return "데어데블";
                case "echo": return "에코";
                case "jessica_jones": return "제시카 존스";   // Wave 11 코드 61(herodecks pack)
                case "jessica-jones": return "제시카 존스";   // Wave 11 코드 61(PackOwner)
                case "luke_cage": return "루크 케이지";       // Wave 11 코드 62(herodecks pack)
                case "luke-cage": return "루크 케이지";       // Wave 11 코드 62(PackOwner)
                case "elektra": return "엘렉트라";            // Wave 11 코드 63
                case "iron_fist": return "아이언 피스트";     // Wave 11 코드 64(herodecks pack)
                case "iron-fist": return "아이언 피스트";     // Wave 11 코드 64(PackOwner)
                case "tigra": return "티그라";
                case "hulkling": return "헐클링";
                case "maria-hill": return "마리아 힐";
                case "nick-fury": return "닉 퓨리";
                default: return pack;
            }
        }

        /// <summary>시나리오 선택의 팩 순서 — 코어 먼저, 그다음 확장팩(v1.8.4).</summary>
        private static List<string> ScenarioPackOrder()
        {
            var order = new List<string> { "core", "gob", "twc", "trors" };
            foreach (ScenarioInfo sc in CardDatabase.Scenarios)
            {
                string p = sc.Pack ?? "";
                if (!order.Contains(p)) order.Add(p);
            }
            return order;
        }

        /// <summary>
        /// v3.16.40 — 지금 영웅·그 캠페인에 고정된 빌런 난이도(null = 아직 정하지 않음/캠페인 아님).
        /// </summary>
        private Difficulty? LockedCampaignVillainDifficulty(ScenarioInfo sc)
        {
            if (sc == null || !sc.IsCampaign || _progress == null) return null;
            bool? locked = _progress.CampaignVillainExpert(_setup.HeroKey, sc.CampaignKey);
            if (!locked.HasValue) return null;
            return locked.Value ? Difficulty.Expert : Difficulty.Normal;
        }

        /// <summary>난이도 버튼 — 캠페인 고정 구성과 반대쪽은 잠긴다(v3.16.40).
        /// 스커미시/루키는 표준 쪽, 히로익은 전문가 쪽이라 같은 쪽 버튼은 함께 열린다.</summary>
        private Border DifficultyButton(Difficulty d, string label)
        {
            bool sel = _setup.Difficulty == d;
            Difficulty? lockedDiff = LockedCampaignVillainDifficulty(CardDatabase.Scenario(_setup.ScenarioKey));
            bool blocked = lockedDiff.HasValue &&
                           DifficultyRules.IsExpertBase(d) != (lockedDiff.Value == Difficulty.Expert);
            var b = Theme.BigButton(label, () =>
            {
                if (blocked)
                {
                    Audio.Play(SoundKind.Deny);
                    ShowInfo("캠페인 빌런 난이도",
                        "이 캠페인의 빌런 난이도는 처음 정한 " +
                        (lockedDiff.Value == Difficulty.Expert ? "EXPERT" : "STANDARD") +
                        "로 고정되어 있어 중간에 바꿀 수 없습니다.\n캠페인을 초기화하면 처음부터 다시 정할 수 있습니다.");
                    return;
                }
                if (_setup.Difficulty == d) return;
                _setup.Difficulty = d;
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            }, sel ? Theme.Gold : Theme.Line);
            // 난이도 4개(맨션 어택·로키)일 때는 캠페인 고정 안내까지 한 줄에 들어가게 좁힌다.
            b.MinWidth = DifficultyRules.HasLowHeroic(_setup.ScenarioKey) ? 118 : 150;
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Background = sel ? Theme.Alpha(Theme.Gold, 0.22) : Theme.Alpha(Theme.PanelBg, 0.9);
            if (blocked) b.Opacity = 0.35;
            return b;
        }

        private void GoDeckSetup()
        {
            ScenarioInfo sc = CardDatabase.Scenario(_setup.ScenarioKey);
            if (!IsScenarioOpenForSetup(sc))
            {
                ShowInfo("잠긴 시나리오", LockedScenarioMessage(sc));
                return;
            }
            // v3.7 (0-1 고정 규칙) — 이미 끝까지 깬 캠페인은 초기화하기 전까지 다시 선택할 수 없다.
            if (sc != null && sc.IsCampaign && _progress.IsCampaignCompleted(_setup.HeroKey, sc.CampaignKey))
            {
                Audio.Play(SoundKind.Deny);
                ShowInfo("캠페인", "이미 클리어한 캠페인입니다.");
                return;
            }
            // v3.7 (0-9) — 1인 캠페인 진행 중인 영웅으로 듀오를(반대도) 시작할 수 없다.
            if (sc != null && sc.IsCampaign &&
                (_progress.CampaignModeConflict(_setup.HeroKey, sc, _duoSetup) ||
                 (_duoSetup && _progress.CampaignModeConflict(_setup.HeroKey2, sc, true))))
            {
                Audio.Play(SoundKind.Deny);
                ShowInfo("캠페인", _duoSetup
                    ? "이 영웅은 1인 캠페인을 진행 중입니다. 듀오 모드로는 이어서 할 수 없습니다."
                    : "이 영웅은 듀오 캠페인을 진행 중입니다. 1인 모드로는 이어서 할 수 없습니다.");
                return;
            }
            // v3.17.21 (2026-12-31) — 듀오 캠페인의 2P 영웅은 1P 기준으로 고정된다.
            // 저장된 찍과 2P 가 다르면 시작하지 않고 안내한다(모바일 EngineBridge.ValidateSetup 과 같은 규칙).
            if (sc != null && sc.IsCampaign && _duoSetup)
            {
                string lockedDuo2 = LockedDuoCampaignHero2(sc);
                if (!string.IsNullOrEmpty(lockedDuo2) && _setup.HeroKey2 != lockedDuo2)
                {
                    Audio.Play(SoundKind.Deny);
                    HeroDeckInfo ph = CardDatabase.HeroDeck(lockedDuo2);
                    ShowInfo("캠페인", "듀오 캠페인은 1P 기준으로 2P 영웅이 고정되어 있습니다.\n\n2P는 '" +
                        (ph != null ? ph.Ko : lockedDuo2) + "'(으)로 이어서 해야 합니다.");
                    return;
                }
            }
            if (sc != null && sc.Pack == "hood" &&
                (_setup.HoodModules == null || _setup.HoodModules.Count != 7))
            {
                ShowInfo("모듈러", "더 후드는 전체 모듈러 중 정확히 7종을 골라야 합니다.");
                return;
            }
            _nav.Go(MenuScreen.DeckSetup);
            _deckDefaultApplied = false;   // v1.8.5 — 들어올 때마다 맨 위 덱을 기본 선택
            ShowDeckSetup();
        }

        /// <summary>v3.7 — 그 캠페인의 (단계) 클리어 스냅샷이 저장돼 있는가.</summary>
        private bool HasCampaignSnapshot(string heroKey, string campaignKey, int stage)
        {
            if (string.IsNullOrEmpty(campaignKey)) return false;
            if (campaignKey == Progress.GmwCampaignKey)
            {
                GmwCampaign g = _progress.FindGmw(heroKey);
                return g != null && g.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.MtsCampaignKey)
            {
                MtsCampaign m = _progress.FindMts(heroKey);
                return m != null && m.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.SmCampaignKey)
            {
                SmCampaign s = _progress.FindSm(heroKey);
                return s != null && s.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.W6CampaignKey)
            {
                W6Campaign w = _progress.FindW6(heroKey);
                return w != null && w.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.NeCampaignKey) return false;   // v3.16.1 — 스냅샷 없음
            if (campaignKey == Progress.AoACampaignKey) return false;  // v3.16.10 — 스냅샷 없음
            if (campaignKey == Progress.AoSCampaignKey)   // v3.16.14
            {
                AoSCampaign a = _progress.FindAoS(heroKey);
                return a != null && a.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.FneCampaignKey)   // Wave 11
            {
                FneCampaign a = _progress.FindFne(heroKey);
                return a != null && a.Snapshots.ContainsKey(stage);
            }
            if (campaignKey == Progress.MojoCampaignKey)
            {
                MojoCampaign a = _progress.FindMojo(heroKey);
                return a != null && a.Snapshots.ContainsKey(stage);
            }
            CampaignSave c = _progress.FindCampaign(heroKey);
            return c != null && c.Snapshots.ContainsKey(stage);
        }

        /// <summary>
        /// v1.8.5 — 2단계 진입 시 기본 선택은 '목록 맨 위 덱'이다.
        /// 저장한 덱이 있으면 그 첫 덱, 없으면 추천 기본 덱.
        /// </summary>
        private void SelectTopDeckByDefault()
        {
            HeroDeckInfo hero = CardDatabase.HeroDeck(_setup.HeroKey);
            List<SavedDeck> saved = DeckStore.List()
                .Where(d => d.Deck != null && d.Deck.HeroKey == (hero != null ? hero.Key : _setup.HeroKey))
                .ToList();
            if (saved.Count > 0)
            {
                _useRecommendedDeck = false;
                _savedDeck = saved[0];
            }
            else
            {
                _useRecommendedDeck = true;
                _savedDeck = null;
            }
        }

        // ────────────────────────────────────────── 2단계: 덱 선택

        private void ShowDeckSetup()
        {
            // 2026-12-28 — 멀티 DECK 화면도 기존 덱 선택 화면을 멀티 상태에 묶어 재사용한다.
            if (IsMultiSetupScreen()) { ShowMultiDeckSetupSafe(); return; }
            RemoveMenu();
            CardHover.LiveGame = null;   // v1.9.13 — 덱 선택 화면의 카드 상세는 정적 수치
            CardHover.InGame = false;
            CardHover.CurrentForm = null;
            if (_progress == null) _progress = Progress.CreateNew();
            EnsureSetupValid();
            // v1.8.5 — 화면에 들어올 때마다 '목록 맨 위 덱'을 기본 선택으로 맞춘다(처음 진입에만).
            if (!_deckDefaultApplied)
            {
                if (_duoSetup) SelectTopDeckForDuo();
                else SelectTopDeckByDefault();
                _deckDefaultApplied = true;
            }

            var layer = new Grid { Background = Theme.Bg };
            _menuLayer = layer;
            _overlay.Children.Add(layer);
            MenuChrome.AddBackground(layer);

            var root = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            HeroDeckInfo hero = CardDatabase.HeroDeck(_setup.HeroKey);

            // ── 상단 바 — 아래 창과 양끝 일치, 제목 앞 단계 동그라미 없음
            var bar = MenuChrome.TopBar("덱 선택", Theme.Gold, MenuChrome.Back(NavBack));
            Grid.SetRow(bar, 0);
            root.Children.Add(bar);

            // ── 덱 카드 줄: 내가 만든 덱 → 추천 기본 덱 → 빈칸(덱 빌딩)
            var bodyInner = new StackPanel();
            if (_duoSetup)
            {
                // v2.0 P4 — 듀오는 플레이어별로 자기 영웅의 덱을 고른다(두 구역).
                for (int i = 0; i < 2; i++)
                {
                    HeroDeckInfo dh = CardDatabase.HeroDeck(i == 0 ? _setup.HeroKey : _setup.HeroKey2);
                    if (dh == null) continue;
                    var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, i == 0 ? 0 : 14, 0, 8) };
                    head.Children.Add(Theme.Num((i + 1) + "P", 15, Theme.Gold));
                    var nm = Theme.Txt("  " + dh.Ko, 15, Theme.Text, true);
                    nm.VerticalAlignment = VerticalAlignment.Center;
                    head.Children.Add(nm);
                    bodyInner.Children.Add(head);

                    var dr = new WrapPanel();
                    List<SavedDeck> mine = DeckStore.List()
                        .Where(d => d.Deck != null && d.Deck.HeroKey == dh.Key)
                        .ToList();
                    foreach (SavedDeck sd in mine) dr.Children.Add(DuoSavedDeckCard(i, sd));
                    dr.Children.Add(DuoRecommendedDeckCard(i, dh));
                    dr.Children.Add(EmptyDeckCard());
                    bodyInner.Children.Add(dr);
                }
            }
            else
            {
                var deckRow = new WrapPanel();
                List<SavedDeck> saved = DeckStore.List()
                    .Where(d => d.Deck != null && d.Deck.HeroKey == hero.Key)
                    .ToList();
                foreach (SavedDeck sd in saved) deckRow.Children.Add(SavedDeckCard(sd));
                deckRow.Children.Add(RecommendedDeckCard(hero));
                deckRow.Children.Add(EmptyDeckCard());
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

            // ── 발걸음
            var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var start = Theme.Button("게임 시작", StartFromDeckSetup, Theme.Gold, 22);
            start.MinWidth = 260;
            start.Padding = new Thickness(30, 14, 30, 14);
            start.CornerRadius = new CornerRadius(11);
            start.Margin = new Thickness(0);
            foot.Children.Add(start);
            Grid.SetRow(foot, 2);
            root.Children.Add(foot);

            layer.Children.Add(root);
            BringHoverToFront();
        }

        /// <summary>
        /// v2.0 P4 — 듀오 2단계 진입 시 기본 선택은 각자의 '목록 맨 위 덱'(없으면 추천 기본 덱).
        /// </summary>
        private void SelectTopDeckForDuo()
        {
            for (int i = 0; i < 2; i++)
            {
                HeroDeckInfo hd = CardDatabase.HeroDeck(i == 0 ? _setup.HeroKey : _setup.HeroKey2);
                if (hd == null) { _duoUseRec[i] = true; _duoSaved[i] = null; continue; }
                List<SavedDeck> mine = DeckStore.List()
                    .Where(d => d.Deck != null && d.Deck.HeroKey == hd.Key)
                    .ToList();
                if (mine.Count > 0) { _duoUseRec[i] = false; _duoSaved[i] = mine[0]; }
                else { _duoUseRec[i] = true; _duoSaved[i] = null; }
            }
        }

        /// <summary>v2.0 P4 — 듀오 덱 타일: 그 플레이어의 선택 상태로 그린다.</summary>
        private Border DuoSavedDeckCard(int pi, SavedDeck sd)
        {
            bool sel = !_duoUseRec[pi] && _duoSaved[pi] != null && _duoSaved[pi].Path == sd.Path;
            HeroDeckInfo hero = CardDatabase.HeroDeck(sd.Deck != null ? sd.Deck.HeroKey : "");
            if (hero == null) hero = CardDatabase.HeroDeck(pi == 0 ? _setup.HeroKey : _setup.HeroKey2);
            return (Border)DeckChoiceCard(hero, string.IsNullOrWhiteSpace(sd.Name) ? "내 덱" : sd.Name,
                sd.Deck, sd.Total, sel, () =>
            {
                _duoUseRec[pi] = false;
                _duoSaved[pi] = sd;
                Audio.Play(SoundKind.Click);
                ShowDeckSetup();
            });
        }

        /// <summary>v2.0 P4 — 듀오 덱 타일: 그 플레이어의 추천 기본 덱.</summary>
        private Border DuoRecommendedDeckCard(int pi, HeroDeckInfo hero)
        {
            bool sel = _duoUseRec[pi] || _duoSaved[pi] == null;
            // v3.13.12 — 추천 기본 덱 목록은 고유 15장을 이미 포함한 40장이다(고유 15장을 또 더해 55장으로 보였다).
            int total = CardDatabase.DeckCards(hero.Deck).Count;
            return (Border)DeckChoiceCard(hero, "추천 기본 덱", null, total, sel, () =>
            {
                _duoUseRec[pi] = true;
                _duoSaved[pi] = null;
                Audio.Play(SoundKind.Click);
                ShowDeckSetup();
            });
        }

        /// <summary>
        /// 결정 사안 10 — 더 후드 모듈러 선택 — 전체 모듈러 풀에서 정확히 7종을 고른다.
        /// 그중 무작위 1종이 조우 덱에 들어가고 나머지 6종은 따로 놓인다. '무작위'는 7종을 새로 뽑는다.
        /// </summary>
        private UIElement HoodModulePicker(ScenarioInfo scen)
        {
            var wrapRoot = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
            if (_setup.HoodModules == null) _setup.HoodModules = new List<string>();
            _setup.HoodModules = _setup.HoodModules
                .Where(k => ModuleCatalog.IsHoodEligible(k)).Distinct().Take(7).ToList();
            // 처음 열 때(비어 있음)는 무작위 7종으로 채운다. 6종 이하로 빼 둔 상태는 그대로 둔다(교체 중).
            if (_setup.HoodModules.Count == 0) _setup.HoodModules = RandomHoodModules();

            var head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            var note = Theme.Txt($"{_setup.HoodModules.Count}/7 선택 — 전체 모듈러 중 7종", 12.5, Theme.Gold);
            head.Children.Add(note);
            var rnd = Theme.Button("무작위", () =>
            {
                _setup.HoodModules = RandomHoodModules();
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            }, Theme.Purple, 13);
            rnd.HorizontalAlignment = HorizontalAlignment.Right;
            rnd.MinWidth = 84;
            rnd.Margin = new Thickness(0);
            head.Children.Add(rnd);
            wrapRoot.Children.Add(head);

            var wrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (ModuleInfo m in HoodModulePool())
            {
                string key = m.Key;
                if (m == null) continue;
                bool sel = _setup.HoodModules.Contains(key);
                string code = RepresentativeCardCode(m);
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
                    box.Children.Add(new CardView(new Card(CardDatabase.Get(code)), ModuleCardW, false, true, CardCrop.Full)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Top,
                        OverlayZoom = true
                    });
                    sp.Children.Add(box);
                }
                var name = Theme.Txt(m.Ko, 12.5, sel ? Theme.Gold : Theme.Text, true);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                name.TextAlignment = TextAlignment.Center;
                name.TextWrapping = TextWrapping.Wrap;
                name.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(name);

                string pick = key;
                var b = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 2.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                b.MouseLeftButtonUp += (o, e) =>
                {
                    var list = new List<string>(_setup.HoodModules);
                    if (list.Contains(pick)) list.Remove(pick);
                    else
                    {
                        if (list.Count >= 7)
                        {
                            ShowInfo("모듈러", "더 후드는 정확히 7종을 골라야 합니다. 고른 세트를 먼저 빼세요.");
                            return;
                        }
                        list.Add(pick);
                    }
                    _setup.HoodModules = list;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                wrap.Children.Add(b);
            }
            wrapRoot.Children.Add(wrap);
            return wrapRoot;
        }

        /// <summary>v3.15 — 모조매니아가 고르는 모듈러 수(마고그 1 · 스파이럴 3 · 모조 1+인원).</summary>
        private int MultiModuleNeed(ScenarioInfo scen)
        {
            if (scen == null) return 1;
            if (scen.Key == "mojo") return 1 + Math.Max(1, _setup.PlayerCount);
            if (scen.Key == "thunderbolts") return 1 + Math.Max(1, _setup.PlayerCount);   // v3.16.14 — 1+인원 세트
            return Math.Max(1, scen.ModulesPick);
        }

        /// <summary>v3.15 — 장르 모듈러 6종 중 필요한 수만큼 무작위로 고른다.</summary>
        private List<string> MultiModulePool(ScenarioInfo scen)
        {
            // v3.16.14 — 썬더볼츠는 정예 썬더볼트 모듈러 10종에서 고른다(구간10).
            if (scen != null && scen.Key == "thunderbolts")
                return new List<string>(Game.W93ThunderboltModuleKeys);
            return new List<string>(Game.W66ModularKeys);
        }

        private List<string> RandomMultiModules(ScenarioInfo scen, int need)
        {
            var pool = MultiModulePool(scen);
            // 모조매니아 캠페인 — 체크된 장르는 남은 세트가 모자랄 때만 뒤에서 채운다.
            if (scen != null && scen.Pack == "mojo" && _progress != null)
            {
                MojoCampaign save = _progress.FindMojo(_setup.HeroKey);
                if (save != null && save.CheckedModules.Count > 0)
                {
                    var fresh = pool.Where(k => !save.CheckedModules.Contains(k)).ToList();
                    var used = pool.Where(k => save.CheckedModules.Contains(k)).ToList();
                    for (int i = fresh.Count - 1; i > 0; i--)
                    {
                        int j = _moduleRng.Next(i + 1);
                        string t = fresh[i]; fresh[i] = fresh[j]; fresh[j] = t;
                    }
                    for (int i = used.Count - 1; i > 0; i--)
                    {
                        int j = _moduleRng.Next(i + 1);
                        string t = used[i]; used[i] = used[j]; used[j] = t;
                    }
                    fresh.AddRange(used);
                    return fresh.Take(Math.Min(need, fresh.Count)).ToList();
                }
            }
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _moduleRng.Next(i + 1);
                string t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            return pool.Take(Math.Min(need, pool.Count)).ToList();
        }

        /// <summary>
        /// v3.15 — 모조매니아 모듈러 선택 — 장르 6종 중 필요한 수만큼 고른다.
        /// 첫 번째로 고른 세트가 첫 무대(마고그는 조우 덱)가 된다.
        /// </summary>
        private UIElement MultiModulePicker(ScenarioInfo scen)
        {
            int need = MultiModuleNeed(scen);
            var wrapRoot = new StackPanel { Margin = new Thickness(2, 4, 2, 4) };
            if (_setup.MultiModules == null) _setup.MultiModules = new List<string>();
            if (_setup.MultiModules.Count != need || _setup.MultiModules.Any(k => !MultiModulePool(scen).Contains(k))) _setup.MultiModules = RandomMultiModules(scen, need);
            // 모조매니아 캠페인 — 체크된 장르가 골라져 있으면(남은 세트 부족 허용분 제외) 다시 고른다.
            List<string> mojoChecked = new List<string>();
            bool mojoAllowChecked = false;
            if (scen != null && scen.Pack == "mojo" && _progress != null)
            {
                MojoCampaign save = _progress.FindMojo(_setup.HeroKey);
                if (save != null) mojoChecked = save.CheckedModules
                    .Where(k => Game.W66ModularKeys.Contains(k)).ToList();
                mojoAllowChecked = need > Game.W66ModularKeys.Count(k => !mojoChecked.Contains(k));
                int checkedPicked = _setup.MultiModules.Count(k => mojoChecked.Contains(k));
                int allowedPicked = mojoAllowChecked
                    ? need - Game.W66ModularKeys.Count(k => !mojoChecked.Contains(k)) : 0;
                if (checkedPicked > allowedPicked) _setup.MultiModules = RandomMultiModules(scen, need);
            }

            var head = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            var note = Theme.Txt($"{_setup.MultiModules.Count}/{need} 선택 — {(scen != null && scen.Key == "thunderbolts" ? "썬더볼트 모듈러" : "장르 모듈러")}", 12.5, Theme.Gold);
            head.Children.Add(note);
            var rnd = Theme.Button("무작위", () =>
            {
                _setup.MultiModules = RandomMultiModules(scen, need);
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            }, Theme.Purple, 13);
            rnd.HorizontalAlignment = HorizontalAlignment.Right;
            rnd.MinWidth = 84;
            rnd.Margin = new Thickness(0);
            head.Children.Add(rnd);
            wrapRoot.Children.Add(head);

            var wrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (string key in MultiModulePool(scen))
            {
                ModuleInfo m = CardDatabase.Module(key);
                if (m == null) continue;
                bool sel = _setup.MultiModules.Contains(key);
                string code = RepresentativeCardCode(m);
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
                    box.Children.Add(new CardView(new Card(CardDatabase.Get(code)), ModuleCardW, false, true, CardCrop.Full)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Top,
                        OverlayZoom = true
                    });
                    sp.Children.Add(box);
                }
                bool genreChecked = mojoChecked.Contains(key);
                var name = Theme.Txt(m.Ko + (genreChecked ? " (사용함)" : ""), 12.5,
                    sel ? Theme.Gold : genreChecked ? Theme.Dim : Theme.Text, true);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                name.TextAlignment = TextAlignment.Center;
                name.TextWrapping = TextWrapping.Wrap;
                name.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(name);

                string pick = key;
                var b = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 2.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                b.MouseLeftButtonUp += (o, e) =>
                {
                    if (genreChecked && !sel && !mojoAllowChecked)
                    {
                        ShowInfo("장르 모듈러", "캠페인 로그에서 체크된 장르 세트는 고를 수 없습니다.");
                        return;
                    }
                    var list = new List<string>(_setup.MultiModules);
                    if (list.Contains(pick))
                    {
                        if (list.Count <= need)
                        {
                            ShowInfo("모듈러", $"{need}종을 골라야 합니다. 빼려면 다른 세트를 먼저 넣으세요.");
                            return;
                        }
                        list.Remove(pick);
                    }
                    else
                    {
                        if (list.Count >= need)
                        {
                            ShowInfo("모듈러", $"{need}종만 고를 수 있습니다. 빼려면 고른 세트를 먼저 누르세요.");
                            return;
                        }
                        list.Add(pick);
                    }
                    _setup.MultiModules = list;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                wrap.Children.Add(b);
            }
            wrapRoot.Children.Add(wrap);
            return wrapRoot;
        }

        /// <summary>더 후드 선택 풀 — 전체 모듈러 중 해금된 것(캠페인 전용·대체·추가 세트 제외).</summary>
        private List<ModuleInfo> HoodModulePool()
        {
            return ModuleCatalog.HoodPool(CardDatabase.Modules)
                .Where(m => ModuleCatalog.Unlocked(m, _progress)).ToList();
        }

        /// <summary>더 후드 모듈러 7종을 전체 풀에서 무작위로 고른다.</summary>
        private List<string> RandomHoodModules()
        {
            var pool = HoodModulePool().Select(m => m.Key).ToList();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = _moduleRng.Next(i + 1);
                string t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            return pool.Take(7).ToList();
        }

        /// <summary>
        /// 결정 사안 4 — 개수 밖 추가 세트(호프 서머스·롱샷) 토글.
        /// 요구 모듈러 선택 아래에 따로 두고, 이미 고정 구성에 든 세트는 보여 주지 않는다.
        /// 넥스트 에볼루션 박스 시나리오는 호프가 전용 셋업으로 이미 나오므로 호프 토글을 숨긴다.
        /// </summary>
        private UIElement ExtraModulePicker(ScenarioInfo scen)
        {
            if (_setup.ExtraModules == null) _setup.ExtraModules = new List<string>();
            _setup.ExtraModules = _setup.ExtraModules
                .Where(k => ModuleCatalog.IsExtra(k)).Distinct().ToList();
            var keys = new List<string>();
            foreach (string key in new[] { "hope_summers", "longshot" })
            {
                if (scen != null && scen.FixedModules.Contains(key)) continue;
                if (key == "hope_summers" && scen != null && scen.Pack == "next_evol") continue;
                // 모조매니아 미니 캠페인 — 롱샷은 캠페인 지시가 결정하므로 토글을 숨긴다.
                if (key == "longshot" && scen != null && scen.Pack == "mojo") continue;
                ModuleInfo m = CardDatabase.Module(key);
                if (m == null || !ModuleCatalog.Unlocked(m, _progress)) continue;
                keys.Add(key);
            }
            var root = new StackPanel { Margin = new Thickness(2, 14, 2, 4) };
            if (keys.Count == 0) return root;
            var head = Theme.Txt("개수 밖 추가", 13.5, Theme.Blue, true);
            head.Margin = new Thickness(0, 0, 0, 6);
            root.Children.Add(head);
            var wrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (string key in keys)
            {
                ModuleInfo m = CardDatabase.Module(key);
                bool sel = _setup.ExtraModules.Contains(key);
                string code = RepresentativeCardCode(m);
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
                string pick = key;
                var b = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 2.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                b.MouseLeftButtonUp += (o, e) =>
                {
                    var list = new List<string>(_setup.ExtraModules);
                    if (list.Contains(pick)) list.Remove(pick); else list.Add(pick);
                    _setup.ExtraModules = list;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                wrap.Children.Add(b);
            }
            root.Children.Add(wrap);
            return root;
        }

        /// <summary>
        /// 결정 사안 13 — 대체 세트 토글(표준 II·전문가 II). 모듈러 목록 맨 밑에 따로 두고,
        /// 켜면 조우 덱의 표준/전문가 세트 카드가 교체돼 들어간다(요구 개수 차지 없음).
        /// 스탠다드 III 시나리오는 III가 우선이라 표준 II 토글을 보여 주지 않는다.
        /// </summary>
        private UIElement ReplacementModulePicker(ScenarioInfo scen)
        {
            var keys = new List<string>();
            foreach (string key in new[] { "standard_ii", "expert_ii" })
            {
                if (key == "standard_ii" && scen != null && scen.Standard3) continue;
                ModuleInfo m = CardDatabase.Module(key);
                if (m == null || m.Key != key || !ModuleCatalog.Unlocked(m, _progress)) continue;
                keys.Add(key);
            }
            var root = new StackPanel { Margin = new Thickness(2, 14, 2, 4) };
            if (keys.Count == 0) return root;
            var head = Theme.Txt("대체 세트", 13.5, Theme.Blue, true);
            head.Margin = new Thickness(0, 0, 0, 6);
            root.Children.Add(head);
            var wrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (string key in keys)
            {
                ModuleInfo m = CardDatabase.Module(key);
                bool sel = key == "standard_ii" ? _setup.StandardII : _setup.ExpertII;
                string code = RepresentativeCardCode(m);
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
                var sub = Theme.Txt(key == "standard_ii" ? "표준 교체" : "전문가 교체", 11, Theme.Dim);
                sub.HorizontalAlignment = HorizontalAlignment.Center;
                sub.TextAlignment = TextAlignment.Center;
                sub.Margin = new Thickness(0, 2, 0, 0);
                sp.Children.Add(sub);
                string pick = key;
                var b = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 2.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                b.MouseLeftButtonUp += (o, e) =>
                {
                    if (pick == "standard_ii") _setup.StandardII = !_setup.StandardII;
                    else _setup.ExpertII = !_setup.ExpertII;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                wrap.Children.Add(b);
            }
            root.Children.Add(wrap);
            return root;
        }

        private void RandomModule()
        {
            ScenarioInfo scen = CardDatabase.Scenario(_setup.ScenarioKey);
            // v3.7 (4-5) — 더 후드의 '랜덤'은 모듈러 7종을 새로 뽑는다.
            if (scen != null && scen.Pack == "hood")
            {
                _setup.HoodModules = RandomHoodModules();
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
                return;
            }
            if (scen != null && scen.ModulesPick > 0)
            {
                _setup.MultiModules = RandomMultiModules(scen, MultiModuleNeed(scen));
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
                return;
            }
            List<ModuleOrderEntry> ordered = ModuleCatalog.Order(scen, CardDatabase.Modules)
                .Where(e => ModuleCatalog.Unlocked(e.Module, _progress)).ToList();
            ModuleInfo pick = ModuleCatalog.RandomPick(_moduleRng, ordered, _setup.ModuleKey);
            if (pick == null) return;
            _setup.ModuleKey = pick.Key;
            Audio.Play(SoundKind.Click);
            ShowGameSetup();
        }

        /// <summary>v1.9.10 — 덱 타일 바깥 폭 = 영웅 카드 크기(196), 안쪽 카드는 여백만큼 줄인다.</summary>
        private const double DeckTileW = 196;
        private const double DeckTilePadY = 8;                                  // 위아래 여백(글자 띄우기)
        private const double DeckTileCardW = DeckTileW - 4;                     // 좌우는 테두리 2px×2 만 — 카드가 타일 폭을 꽉 채운다
        private const double DeckTileTextInset = 6;                             // 글자만 안쪽으로 살짝

        /// <summary>
        /// 덱 카드 — 영웅 컴팩트 이미지 + 세 줄(덱 명칭 / 성향 / 장수).
        /// v1.9.9 — 성향색 테두리(이중 성향은 세로 반반) · 세 줄 모두 좌측 정렬.
        /// v1.9.10 — 타일 폭 196 · 40장 문구 아래로 절단.
        /// </summary>
        private UIElement DeckChoiceCard(HeroDeckInfo hero, string deckName, DeckDefinition deck, int total, bool sel, Action onClick)
        {
            List<Faction> aspects = AspectsOf(deck, hero);
            Brush frame = AspectBorder(aspects);

            var cv = new CardView(new Card(CardDatabase.Get(hero.Hero)), DeckTileCardW, false, true, CardCrop.Hand)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                OverlayZoom = true,
                BorderBrushOverride = AspectBorderOrNull(aspects),
                BorderThickness = new Thickness(2.5)
            };
            cv.RefreshVisual();
            cv.Hovered += v =>
            {
                CardHover.CurrentForm = null;   // 인게임 아님 — 일상·히어로 모두 활성
                CardHover.InGame = false;
                if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(hero.Hero)), cv);
            };
            cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };

            var sp = new StackPanel { Width = DeckTileCardW };
            sp.Children.Add(cv);

            // v1.9.9 — 카드 아래 세 줄. 장수는 보호(초록)와 구분되는 중립 회백색.
            var nameTxt = Theme.Txt(string.IsNullOrEmpty(deckName) ? "내 덱" : deckName, 14.5, Theme.Text, true);
            nameTxt.HorizontalAlignment = HorizontalAlignment.Left;
            nameTxt.TextAlignment = TextAlignment.Left;
            nameTxt.TextWrapping = TextWrapping.NoWrap;
            nameTxt.TextTrimming = TextTrimming.CharacterEllipsis;
            nameTxt.MaxWidth = DeckTileCardW - DeckTileTextInset * 2;
            nameTxt.Margin = new Thickness(DeckTileTextInset, 10, DeckTileTextInset, 0);
            sp.Children.Add(nameTxt);

            var aspectTxt = Theme.Txt(AspectLabel(aspects), 13.5, AspectTextBrush(aspects), true);
            aspectTxt.HorizontalAlignment = HorizontalAlignment.Left;
            aspectTxt.TextAlignment = TextAlignment.Left;
            aspectTxt.Margin = new Thickness(DeckTileTextInset, 3, DeckTileTextInset, 0);
            sp.Children.Add(aspectTxt);

            var countTxt = Theme.Num(total + "장", 12.5, Theme.Hex("#D6DCE8"));
            countTxt.HorizontalAlignment = HorizontalAlignment.Left;
            countTxt.TextAlignment = TextAlignment.Left;
            countTxt.Margin = new Thickness(DeckTileTextInset, 2, DeckTileTextInset, 0);
            sp.Children.Add(countTxt);

            // v1.8.4 — 영웅 사진·덱 이름 아래의 클리어 턴수 문구는 표시하지 않는다(2단계 덱 선택).

            var b = new Border
            {
                Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg, 0.9),
                BorderBrush = sel ? Theme.Gold : frame,
                BorderThickness = new Thickness(sel ? 3 : 2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(0, DeckTilePadY, 0, DeckTilePadY),
                Margin = new Thickness(0, 0, 14, 14),
                // v1.9.10 — WrapPanel 이 줄 높이에 맞춰 늘리지 않게 한다.
                //   늘어나면 '40장' 아래로 빈 공간이 생겨 칸이 커 보였다.
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseLeftButtonUp += (s, e) => onClick();
            return b;
        }

        /// <summary>v1.9.9 — 카드 테두리에 성향 색을 덜어쓸 때. 성향이 없으면 기본(비우기).</summary>
        private static Brush AspectBorderOrNull(List<Faction> aspects)
        {
            return aspects == null || aspects.Count == 0 ? null : AspectBorder(aspects);
        }

        /// <summary>
        /// 클리어 기록 배지 — v1.9.11: 배지 '각각'에 테두리를 두른다(스탠=초록 / 익스=빨강).
        /// 배지들을 감싸는 바깥 띠·컨테이너 테두리는 두지 않는다 — 두 개가 나란히 있어도
        /// 각 배지의 테두리만 보이고 그 둘을 한 번 더 감싸는 테두리는 없다.
        /// v1.9.12: 카드 그림 위에서도 또렷하게 읽히도록 테두리는 그대로 두고
        /// 안쪽에 어두운 반투명 배경(Theme.PanelBg 85%)을 채웠다(전에는 색 10% 라 그림에 묻혔다).
        /// </summary>
        private static Border RecordBadge(string text, Brush color)
        {
            var label = Theme.Num(text, 12.5, color);
            label.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 0, Opacity = 0.95 };
            var b = new Border
            {
                BorderBrush = color,
                BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 1, 8, 1),
                Margin = new Thickness(0, 0, 6, 0),
                Background = Theme.Alpha(Theme.PanelBg, 0.85),
                Child = label
            };
            return b;
        }

        private Border RecommendedDeckCard(HeroDeckInfo hero)
        {
            bool sel = _useRecommendedDeck;
            // v1.9.9 — 추천 기본 덱의 장수를 같이 보여 준다.
            // v3.13.12 — 이 목록은 고유 15장을 이미 포함한 40장이다(고유 15장을 또 더해 55장으로 보였다).
            int total = CardDatabase.DeckCards(hero.Deck).Count;
            return (Border)DeckChoiceCard(hero, "추천 기본 덱", null, total, sel, () =>
            {
                _useRecommendedDeck = true;
                _savedDeck = null;
                Audio.Play(SoundKind.Click);
                ShowDeckSetup();
            });
        }

        private Border SavedDeckCard(SavedDeck sd)
        {
            bool sel = !_useRecommendedDeck && _savedDeck != null && _savedDeck.Path == sd.Path;
            HeroDeckInfo hero = CardDatabase.HeroDeck(sd.Deck.HeroKey);
            if (hero == null) hero = CardDatabase.HeroDeck(_setup.HeroKey);
            return (Border)DeckChoiceCard(hero, string.IsNullOrWhiteSpace(sd.Name) ? "내 덱" : sd.Name,
                sd.Deck, sd.Total, sel, () =>
            {
                _useRecommendedDeck = false;
                _savedDeck = sd;
                _setup.HeroKey = sd.Deck.HeroKey;
                Audio.Play(SoundKind.Click);
                ShowDeckSetup();
            });
        }

        /// <summary>맨 끝의 빈칸 카드 — 덱 빌딩으로 들어간다.</summary>
        private Border EmptyDeckCard()
        {
            var sp = new StackPanel { Width = DeckTileCardW, VerticalAlignment = VerticalAlignment.Center };
            var plus = Theme.Txt("+", 64, Theme.Dim, true);
            plus.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(plus);
            var label = Theme.Txt("덱 빌딩", 17, Theme.Dim, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(label);

            var b = new Border
            {
                Width = DeckTileW,
                // 덱 타일과 같은 높이(카드 세로 + 이름/성향/장수 세 줄 + 여백).
                Height = DeckTileCardW * (324.0 / 300.0) + 88,
                VerticalAlignment = VerticalAlignment.Top,
                Background = Theme.Alpha(Theme.PanelBg, 0.55),
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 14, 14),
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseEnter += (s, e) => b.BorderBrush = Theme.Blue;
            b.MouseLeave += (s, e) => b.BorderBrush = Theme.Line;
            b.MouseLeftButtonUp += (s, e) =>
            {
                Audio.Play(SoundKind.Click);
                _deckListMode = true;
                _nav.Go(MenuScreen.DeckBuilder);
                ShowDeckBuilder();
            };
            return b;
        }

        /// <summary>모듈러 대표 카드 박스 — 가로형 부가음모 한 장이 들어가는 크기로 통일한다(v1.8.7).</summary>
        private const double ModuleCardW = 118;
        private const double ModuleCardH = 84.5;      // 가로형 원본(419x300) 비율

        /// <summary>
        /// 모듈러의 대표 카드 — 부가음모가 있으면 그 카드(가로형), 없으면(고블린 대소동) 첫 카드.
        /// </summary>
        private static string RepresentativeCardCode(ModuleInfo m)
        {
            if (m == null) return null;
            string scheme = m.Cards.FirstOrDefault(c =>
                CardDatabase.All.ContainsKey(c) && CardDatabase.All[c].Kind == CardType.SideScheme);
            if (!string.IsNullOrEmpty(scheme)) return scheme;
            return m.Cards.FirstOrDefault(c => CardDatabase.All.ContainsKey(c));
        }

        /// <summary>모듈러 카드 — 대표 카드 1장 + 이름(+ 추천 배지).</summary>
        private Border ModuleCard(ModuleOrderEntry entry, ScenarioInfo scen)
        {
            ModuleInfo m = entry.Module;
            bool sel = _setup.ModuleKey == m.Key;
            bool recommended = entry.Tier == ModuleTier.Recommended;

            // v1.9.6 — 모듈러 대표 카드 크기·비율 통일.
            //  · 가로형 부가음모: 118 x 84.5 박스에 그대로 들어간다.
            //  · 고블린 대소동(고블린 글라이더, 세로 카드): 다른 모듈러와 '같은 가로 크기'로 맞추고
            //    세로를 쪼그리지 않는다 — 아래쪽 글자(효과문) 부분만 잘라 낸다.
            string code = RepresentativeCardCode(m);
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
                HorizontalAlignment = HorizontalAlignment.Center,   // v1.8.6 — 2열 격자에서 카드 폭에 맞춘다
                Cursor = Cursors.Hand,
                Child = sp
            };
            b.MouseLeftButtonUp += (s, e) =>
            {
                if (_setup.ModuleKey == m.Key) return;
                _setup.ModuleKey = m.Key;
                Audio.Play(SoundKind.Click);
                ShowGameSetup();
            };
            return b;
        }

        /// <summary>
        /// 시빌 워 메인 음모 선택 — 같은 진영 1단계 4종·2단계 4종에서 각각 하나를 고른다.
        /// 리더별 사전 구성 항목에는 '추천' 배지가 붙고 기본 선택도 그쪽이다.
        /// 시빌 워 리더가 아니면 null(다른 시나리오 화면은 그대로).
        /// </summary>
        private UIElement CivilWarMainSchemePicker(ScenarioInfo scen)
        {
            if (scen == null || !CivilWarMainSchemes.IsLeaderScenario(scen.Key)) return null;
            string rec1 = scen.Main.Count > 0 ? scen.Main[0].Code : "";
            string rec2 = scen.Main.Count > 1 ? scen.Main[1].Code : "";
            string[] stage1 = CivilWarMainSchemes.Stage1Options(scen.Key);
            string[] stage2 = CivilWarMainSchemes.Stage2Options(scen.Key);
            if (Array.IndexOf(stage1, _setup.MainSchemeStage1 ?? "") < 0) _setup.MainSchemeStage1 = rec1;
            if (Array.IndexOf(stage2, _setup.MainSchemeStage2 ?? "") < 0) _setup.MainSchemeStage2 = rec2;

            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            root.Children.Add(MainSchemeStagePicker("메인 음모 1단계", stage1, rec1, true));
            root.Children.Add(MainSchemeStagePicker("메인 음모 2단계", stage2, rec2, false));
            return root;
        }

        private UIElement MainSchemeStagePicker(string title, string[] codes, string recCode, bool firstStage)
        {
            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var head = Theme.Txt(title, 15, Theme.Blue, true);
            head.Margin = new Thickness(2, 0, 2, 8);
            root.Children.Add(head);
            var wrap = new System.Windows.Controls.Primitives.UniformGrid
            {
                Columns = 2,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (string code in codes)
            {
                CardDef def = CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code) : null;
                bool sel = (firstStage ? _setup.MainSchemeStage1 : _setup.MainSchemeStage2) == code;
                bool recommended = code == recCode;
                var sp = new StackPanel { Width = ModuleCardW };
                var box = new Grid
                {
                    Width = ModuleCardW,
                    Height = ModuleCardH,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ClipToBounds = true,
                    Background = Brushes.Transparent
                };
                if (def != null)
                {
                    var cv = new CardView(new Card(def), ModuleCardW, false, true, CardCrop.Full)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Top,
                        OverlayZoom = true
                    };
                    string hoverCode = code;
                    cv.Hovered += v =>
                    {
                        CardHover.CurrentForm = null;
                        if (CardHover.Host != null) CardHover.Host.Show(new Card(CardDatabase.Get(hoverCode)), cv);
                    };
                    cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                    box.Children.Add(cv);
                }
                sp.Children.Add(box);
                var name = Theme.Txt(def != null ? def.Ko : code, 12.5, sel ? Theme.Gold : Theme.Text, true);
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
                string pick = code;
                var b = new Border
                {
                    Background = sel ? Theme.Alpha(Theme.Gold, 0.16) : Theme.Alpha(Theme.PanelBg2, 0.85),
                    BorderBrush = sel ? Theme.Gold : Theme.Line,
                    BorderThickness = new Thickness(sel ? 2.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Margin = new Thickness(3),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Cursor = Cursors.Hand,
                    Child = sp
                };
                b.MouseLeftButtonUp += (s2, e) =>
                {
                    if (firstStage) _setup.MainSchemeStage1 = pick;
                    else _setup.MainSchemeStage2 = pick;
                    Audio.Play(SoundKind.Click);
                    ShowGameSetup();
                };
                wrap.Children.Add(b);
            }
            root.Children.Add(wrap);
            return root;
        }

        private void StartFromDeckSetup()
        {
            ScenarioInfo sc = CardDatabase.Scenario(_setup.ScenarioKey);
            if (!IsScenarioOpenForSetup(sc))
            {
                ShowInfo("잠긴 시나리오", LockedScenarioMessage(sc));
                return;
            }
            // v3.7 — 덱 선택 화면에서 시작할 때도 같은 캠페인 규칙을 다시 확인한다.
            if (sc != null && sc.IsCampaign)
            {
                if (_progress.IsCampaignCompleted(_setup.HeroKey, sc.CampaignKey))
                {
                    ShowInfo("캠페인", "이미 클리어한 캠페인입니다.");
                    return;
                }
                if (_progress.CampaignModeConflict(_setup.HeroKey, sc, _duoSetup))
                {
                    ShowInfo("캠페인", _duoSetup
                        ? "이 영웅은 1인 캠페인을 진행 중입니다. 듀오 모드로는 이어서 할 수 없습니다."
                        : "이 영웅은 듀오 캠페인을 진행 중입니다. 1인 모드로는 이어서 할 수 없습니다.");
                    return;
                }
                // v3.17.21 — 듀오 캠페인은 1P 기준으로 2P 영웅이 고정된다.
                if (_duoSetup)
                {
                    string lockedDuo2 = LockedDuoCampaignHero2(sc);
                    if (!string.IsNullOrEmpty(lockedDuo2) && _setup.HeroKey2 != lockedDuo2)
                    {
                        HeroDeckInfo ph = CardDatabase.HeroDeck(lockedDuo2);
                        ShowInfo("캠페인", "듀오 캠페인은 1P 기준으로 2P 영웅이 고정되어 있습니다.\n\n2P는 '" +
                            (ph != null ? ph.Ko : lockedDuo2) + "'(으)로 이어서 해야 합니다.");
                        return;
                    }
                }
            }
            // v2.0 P4 — 듀오: 두 플레이어의 영웅·덱으로 2인 게임을 만든다.
            if (_duoSetup)
            {
                if (_setup.HeroKey == _setup.HeroKey2)
                {
                    ShowInfo("영웅 선택", "두 플레이어는 서로 다른 영웅을 골라 주세요.");
                    return;
                }
                var duo = new GameSetup(_setup.ScenarioKey, _setup.Difficulty, _setup.ModuleKey, _setup.HeroKey, _setup.HeroKey2);
                _setup.CopySelectionTo(duo);
                for (int i = 0; i < 2; i++)
                {
                    SavedDeck sd = _duoSaved[i];
                    if (_duoUseRec[i] || sd == null) continue;
                    if (sd.Deck == null || sd.Deck.HeroKey != (i == 0 ? _setup.HeroKey : _setup.HeroKey2))
                    {
                        ShowInfo("덱 선택", $"{i + 1}P 고른 영웅과 덱의 영웅이 다릅니다. 덱을 다시 골라 주세요.");
                        return;
                    }
                    DeckCheck chk = DeckRules.Check(sd.Deck, _progress);
                    if (!chk.Valid)
                    {
                        ShowInfo("사용할 수 없는 덱",
                            $"{i + 1}P {Josa.QEun(sd.Name)} 지금 바로 플레이할 수 없는 덱입니다.\n{chk.Summary}\n\n미해금 팩 카드는 그 영웅·시나리오를 해금한 뒤 쓸 수 있습니다.");
                        return;
                    }
                    if (i == 0) { duo.CustomDeck = sd.Deck.Expand(); duo.CustomDeckName = sd.Name; }
                    else { duo.CustomDeck2 = sd.Deck.Expand(); duo.CustomDeck2Name = sd.Name; }
                }
                StartGame(duo);
                return;
            }
            // v1.9.13 — 캠페인 진행 중에도 다른 영웅으로 플레이할 수 있다(영웅별 캠페인 슬롯).
            var setup = new GameSetup(_setup.ScenarioKey, _setup.Difficulty, _setup.ModuleKey, _setup.HeroKey);
            _setup.CopySelectionTo(setup);
            if (!_useRecommendedDeck)
            {
                if (_savedDeck == null)
                {
                    ShowInfo("덱 선택", "게임에 쓸 덱을 골라 주세요.");
                    return;
                }
                DeckCheck chk = DeckRules.Check(_savedDeck.Deck, _progress);
                if (!chk.Valid)
                {
                    ShowInfo("사용할 수 없는 덱",
                        $"{Josa.QEun(_savedDeck.Name)} 지금 바로 플레이할 수 없는 덱입니다.\n{chk.Summary}\n\n미해금 팩 카드는 그 영웅·시나리오를 해금한 뒤 쓸 수 있습니다.");
                    return;
                }
                // 고른 영웅과 덱의 영웅이 다르면 덱 쪽으로 영웅을 덮어쓰지 않는다(직전 판 영웅 잔상 방지).
                if (_savedDeck.Deck.HeroKey != _setup.HeroKey)
                {
                    ShowInfo("덱 선택", "고른 영웅과 덱의 영웅이 다릅니다. 덱을 다시 골라 주세요.");
                    return;
                }
                setup.CustomDeck = _savedDeck.Deck.Expand();
                setup.CustomDeckName = _savedDeck.Name;
            }
            StartGame(setup);
        }

        // ────────────────────────────────────────── 시작 / 공용

        private void StartGame(GameSetup setup)
        {
            // v3.8 — 게임 시작은 한 번에 하나만. [게임 시작] 연타로 이 메서드가 겹치면
            //  멀리건 대기가 두 번 열려 먼저 열린 대기가 풀리지 않는다(='멈춤' 현상).
            if (_startingGame)
            {
                // 시작 도중(멀리건·셋업 선택 대기) Esc 메뉴에서 '처음부터'를 누르면
                // ArmRestart 가 지금 판을 버리고 60ms 뒤 여기로 다시 들어온다.
                // 그냥 거부하면 재시작 의도가 사라지고, 풀린 멀리건 대기가 버려진 판에
                // Mulligan→Say 를 불러 GameAbandonedException 이 전역 오류 창으로 떴다.
                // 버려진 판일 때만 큐에 넣어 지금 시작이 끝난 뒤 이어서 시작한다.
                // (판이 멀쩡한 연타는 기존처럼 거부 — 멀리건이 두 번 열리는 것 방지.)
                if (_game != null && _game.Abandoned)
                {
                    _pendingStartSetup = setup;
                    return;
                }
                Audio.Play(SoundKind.Deny);
                return;
            }
            _startingGame = true;
            try
            {
                StartGameCore(setup);
            }
            catch (GameAbandonedException)
            {
                // 시작 도중 판을 버렸다(메인 메뉴·처음부터) — 오류가 아니라 조용히 끝낸다.
                _suppressDrawAnim = false;
                _suppressDiscardAnim = false;
                _restarting = false;
                _suppressOverlays = false;
                if (_handBox != null) _handBox.Visibility = Visibility.Visible;
            }
            finally
            {
                _startingGame = false;
                if (_pendingStartSetup != null)
                {
                    GameSetup pending = _pendingStartSetup;
                    _pendingStartSetup = null;
                    StartGame(pending);
                }
            }
        }

        private void StartGameCore(GameSetup setup)
        {
            RemoveMenu();
            if (_gameOverLayer != null)
            {
                _overlay.Children.Remove(_gameOverLayer);
                _gameOverLayer = null;
            }
            // v2.0.1 — 새 판을 그리기 전에 이전 판의 창·연출·대기 입력을 싹 걷어 낸다.
            // ('처음부터' 뒤에 부스트 창 같은 예전 오버레이가 새 판 위에 남던 문제)
            ResetGameplayUi();
            _setup = setup;
            // v1.8.5 — '처음부터' 뒤에 폼·손패·연출 상태가 남지 않도록 화면 상태를 확실히 초기화한다.
            // (새 Game 은 항상 일상 형태로 시작한다 — 엔진 NewGame 이 Form=AlterEgo 로 되돌린다.)
            _lastHandIds.Clear();
            _flyIn.Clear();
            _drawStamp.Clear();
            _knownMinions.Clear();
            _handDown = false;
            _handDownPrev = false;
            _startDraw = false;
            _armedAlly = null;
            _armedView = null;
            _armedHero = false;
            _viewIndex = 0;      // v2.0 P4 — 새 판은 P1 매트부터
            _peekHidden = 0;
            CardHover.CurrentForm = Form.AlterEgo;
            _victoryReport = null;
            // 이전 판이 빌런 페이즈 도중이었다면 폐기하고 완전히 새 Game 으로 시작한다(v1.8.3).
            if (_game != null) _game.Abandoned = true;
            _game = new Game(new GameUiGate(this, _uiGen)) { Progress = _progress };
            // 셋업 도중 선택창이 떠도 직전 판이 아니라 새 판(고른 영웅) 기준으로 상세를 보여 준다.
            CardHover.InGame = true;
            CardHover.LiveGame = _game;
            CardHover.CurrentForm = Form.AlterEgo;
            _engineBusy = false;
            // v3.7 (1-3) — 리셋 구간이 끝났다. 새 판의 창은 정상적으로 띄운다.
            _restarting = false;
            _suppressOverlays = false;
            _pay = null;
            _choice = null;
            // v1.8.8 — '처음부터' 는 이전 판 카드가 사라지는 연출 없이 곧바로 리셋한다.
            _suppressDiscardAnim = true;
            try
            {
                // 시작 손패는 멀리건 뒤에 한 번에 날아오게 한다(멀리건 화면 뒤에서 미리 움직이지 않도록).
                _suppressDrawAnim = true;
                // v3.15.18 — 항목 C(RRG Appendix II): 플레이어 셋업 능력(16단계)은 멀리건(15단계)
                //   뒤다. 연기해 두고 아래 멀리건 적용이 끝난 뒤 ResolvePlayerSetupAbilities()를
                //   부른다 — 셋업으로 손에 넣은 카드(캡틴 방패 등)를 멀리건으로 버릴 수 없다.
                _game.NewGame(setup, deferPlayerSetupAbilities: true);
            }
            catch (GameAbandonedException)
            {
                // 셋업 선택 대기 중 판을 버렸다 — 시작 실패가 아니므로 창 없이 끝낸다.
                _suppressDrawAnim = false;
                _suppressDiscardAnim = false;
                _restarting = false;
                _suppressOverlays = false;
                return;
            }
            catch (Exception ex)
            {
                _suppressDrawAnim = false;
                _suppressDiscardAnim = false;
                // v3.7 (1-3) — 시작에 실패해도 오버레이 차단 스위치를 반드시 풀어 둔다.
                _restarting = false;
                _suppressOverlays = false;
                MessageBox.Show(this, "게임을 시작할 수 없습니다: " + ex.Message, "오류");
                ShowMainMenu();
                return;
            }
            // v1.8.8 — 멀리건 동안에는 손패 영역을 아예 비워 둔다.
            //  (예전에는 핸드를 정위치에 먼저 그린 뒤 멀리건을 띄우고, 끝난 뒤에 뒤늦게 날아오게 했다.)
            _handBox.Visibility = Visibility.Collapsed;
            try
            {
                Refresh();                      // 이전 판 카드 연출 없이 바로 새 화면
            }
            finally
            {
                _suppressDiscardAnim = false;
            }
            // 사악한 동기 평판 5 노드 — 메인 음모 위협 1은 시작 위협 배치 뒤에 놓는다.
            _game.SmApplyPendingSetupThreat();
            // v2.0 P4 — 듀오는 플레이어마다 자기 손패로 멀리건을 고른다(1인은 예전과 같다).
            // 사악한 동기 평판 5 노드에서는 추가 멀리건을 1회 더 한다.
            int players = _game.PlayerCount;
            int mulliganRounds = _game.SmExtraMulliganAvailable ? 2 : 1;
            int drawn = 0;
            for (int round = 0; round < mulliganRounds; round++)
            {
                if (round > 0) _game.Say("평판 5: 추가 멀리건을 합니다.");
                var picks = new List<List<Card>>();
                _handBox.Visibility = Visibility.Collapsed;
                try
                {
                    for (int i = 0; i < players; i++)
                    {
                        _viewIndex = i;
                        List<Card> pick = players > 1 ? ShowMulligan(_game.Players[i]) : ShowMulligan();
                        picks.Add(pick);
                        drawn += pick != null ? pick.Count : 0;
                    }
                }
                finally
                {
                    _handBox.Visibility = Visibility.Visible;
                    _viewIndex = 0;
                }
                // 멀리건 대기 중 Esc 메뉴로 판을 버렸으면 여기서 조용히 끝낸다.
                // (그대로 Mulligan 을 부르면 Say 가 GameAbandonedException 을 던져
                //  난독화 스택만 보이는 전역 오류 창이 떴다 — 2026-12-21 보고.)
                if (_game.Abandoned)
                {
                    _suppressDrawAnim = false;
                    _suppressDiscardAnim = false;
                    return;
                }
                // v1.8.9 — 멀리건으로 덱에 돌아간 카드가 '버려지는 카드'처럼 날아가던 연출을 막는다.
                // (Game.Mulligan 내부에서 Ui.Refresh 를 부르는데, 그 순간 손패 뷰가 사라지며 버림 연출이 붙었다.)
                _suppressDiscardAnim = true;
                try
                {
                    if (players > 1)
                    {
                        for (int i = 0; i < players; i++) _game.MulliganFor(_game.Players[i], picks[i]);
                    }
                    else _game.Mulligan(picks.Count > 0 ? picks[0] : null);
                }
                finally
                {
                    _suppressDiscardAnim = false;
                }
            }
            _suppressDiscardAnim = true;
            try
            {
                // v3.15.18 — 항목 C: 멀리건(15단계)이 끝났으니 플레이어 셋업 능력(16단계)을
                //   해결한다. 솔로·2인 모두 여기서 한 번만 부른다(엔진이 플레이어 루프를 돈다).
                //   멀리건을 안 골랐어도(pick 이 비어도) 반드시 해결된다.
                _game.ResolvePlayerSetupAbilities();
                _game.SmApplyPendingSetupThreat();   // 안전망(보통은 위에서 이미 놓였다)
            }
            finally
            {
                _suppressDiscardAnim = false;
            }
            FollowActive();          // v2.0 P4 — 새 판은 선 플레이어(P1) 매트로 시작
            _suppressDrawAnim = false;
            _startDraw = true;      // 시작 손패가 오른쪽 화면 밖에서 손패로 날아온다
            Refresh();              // 카드 생성과 동시에 입장 연출이 시작된다(v1.8.8)
            if (drawn > 0) AnimateDraw(drawn);
            ShowBanner("게임 시작!", Theme.Gold, true);
        }

        private void RemoveMenu()
        {
            if (_hover != null) _hover.Hide();
            _esc.Clear();
            if (_menuLayer != null)
            {
                _overlay.Children.Remove(_menuLayer);
                _menuLayer = null;
            }
        }

        /// <summary>메뉴·팝업 공용 정보창. Esc 로도 닫힌다.</summary>
        /// <summary>
        /// v3.7 (3-2 · 5-2) — 캠페인 정보 창.
        ///  · 갤럭시의 수배자들(GMW): 보유 유닛과 마켓 카드 구매.
        ///  · 사악한 동기(SM): S.H.I.E.L.D. 평판 트랙과 기술 업그레이드 선택.
        ///  · 매드 타이탄의 그림자(MTS): 진행 단계와 캠페인 풀.
        /// </summary>
        private void ShowCampaignPanel(ScenarioInfo sc)
        {
            if (sc == null || string.IsNullOrEmpty(sc.CampaignKey)) return;
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.78), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                Width = 760,
                MaxHeight = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 26, 0.3)
            };
            var root = new StackPanel();
            var head = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            var headLeft = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
            var title = Theme.Txt("캠페인", 22, Theme.Gold, true);
            headLeft.Children.Add(title);
            // GMW 마켓: 왼쪽 상단에 보유 유닛을 '유닛 비용: X' 로 한눈에 보여 준다(아래 GMW 분기에서 채운다).
            var unitCost = Theme.Txt("", 15, Theme.Gold, true);
            unitCost.Margin = new Thickness(0, 2, 0, 0);
            unitCost.Visibility = Visibility.Collapsed;
            headLeft.Children.Add(unitCost);
            head.Children.Add(headLeft);
            // 2026-12-29 — 마켓 카드는 누르면 바로 사지 않고 선택만 하고, [닫기] 옆 [구매] 버튼으로 확정한다
            // (모바일 마켓과 같은 방식). 선택 상태는 이 패널을 다시 그릴 때(구매·닫기·재열기) 초기화된다.
            string selCode = null, selPlayerKey = null;
            bool selCan = false;
            var marketCards = new List<(Border Btn, string Code, string PlayerKey, bool Can)>();
            Border gmwBuyBtn = null;
            Action refreshMarketSel = () =>
            {
                foreach (var mc in marketCards)
                {
                    bool on = selCode != null && mc.Code == selCode && mc.PlayerKey == selPlayerKey;
                    mc.Btn.BorderBrush = on ? Theme.Gold : (mc.Can ? Theme.Green : Theme.Line);
                    mc.Btn.BorderThickness = new Thickness(on ? 3 : 2);
                    mc.Btn.Opacity = on ? 1 : (mc.Can ? 1 : 0.45);
                }
                if (gmwBuyBtn != null)
                {
                    bool enable = selCode != null && selCan;
                    gmwBuyBtn.IsEnabled = enable;
                    gmwBuyBtn.Opacity = enable ? 1 : 0.45;
                    gmwBuyBtn.Cursor = enable ? Cursors.Hand : Cursors.Arrow;
                }
            };
            gmwBuyBtn = Theme.Button("구매", () =>
            {
                if (selCode == null || !selCan) { Audio.Play(SoundKind.Deny); return; }
                string buyCode = selCode;
                string buyPlayer = selPlayerKey;
                if (_progress.GmwBuyMarket(_setup.HeroKey, buyCode, buyPlayer))
                {
                    try { ProgressStore.Save(_progress); } catch { }
                    Audio.Play(SoundKind.DeckAdd);
                    if (_hover != null) _hover.Hide();
                    CloseModal(layer);
                    ShowCampaignPanel(sc);
                }
                else Audio.Play(SoundKind.Deny);
            }, Theme.Gold, 13);
            gmwBuyBtn.MinWidth = 84;
            gmwBuyBtn.Margin = new Thickness(0, 0, 8, 0);
            gmwBuyBtn.IsEnabled = false;
            gmwBuyBtn.Opacity = 0.45;
            gmwBuyBtn.Cursor = Cursors.Arrow;
            gmwBuyBtn.Visibility = Visibility.Collapsed;
            var headRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            headRight.Children.Add(gmwBuyBtn);
            var close = Theme.Button("닫기", () => { if (_hover != null) _hover.Hide(); CloseModal(layer); }, Theme.Line, 13);
            close.MinWidth = 84;
            close.Margin = new Thickness(0);
            headRight.Children.Add(close);
            head.Children.Add(headRight);
            root.Children.Add(head);

            var body = new StackPanel();

            // v3.15.3 — 이 캠페인이 어느 모드로 진행 중인지 한 줄로 보여 준다.
            bool? campMode = _progress.CampaignExpert(_setup.HeroKey, sc.CampaignKey);
            var modeLine = Theme.Txt(campMode.HasValue
                ? "캠페인 모드: " + (campMode.Value ? "익스퍼트 (체력 이월 · 패널티를 받고 회복)" : "스탠다드 (시나리오마다 인쇄 체력으로 시작)")
                : "캠페인 모드: 1단계 시작 때 정합니다",
                12.5, campMode.HasValue && campMode.Value ? Theme.Red : Theme.Dim);
            modeLine.Margin = new Thickness(0, 0, 0, 4);
            modeLine.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(modeLine);
            // v3.16.40 — 빌런 난이도 고정값도 함께 보여 준다.
            bool? villainMode = _progress.CampaignVillainExpert(_setup.HeroKey, sc.CampaignKey);
            var villainLine = Theme.Txt(villainMode.HasValue
                ? "빌런 난이도: " + (villainMode.Value ? "EXPERT" : "STANDARD") + " (캠페인 내내 고정)"
                : "빌런 난이도: 캠페인 시작 때 정해 고정됩니다",
                12.5, villainMode.HasValue && villainMode.Value ? Theme.Red : Theme.Dim);
            villainLine.Margin = new Thickness(0, 0, 0, 8);
            villainLine.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(villainLine);

            if (sc.CampaignKey == Progress.GmwCampaignKey)
            {
                GmwCampaign g = _progress.FindGmw(_setup.HeroKey);
                if (g == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    gmwBuyBtn.Visibility = Visibility.Visible;
                    body.Children.Add(Theme.Txt($"{g.Stage}/5 단계" + (g.Completed ? " · 완료" : ""), 13, Theme.Dim));
                    // 마켓 한도는 캠페인 그룹 전체 각 카드 1장 — 누가 보유했든 구매 목록에서 뺀다.
                    // (보유 표시는 아래에서 자기 것만 보여 준다.)
                    var groupOwnedCodes = new HashSet<string>();
                    if (g.Market != null)
                        foreach (string code in g.Market) groupOwnedCodes.Add(code);
                    foreach (GmwPlayerRecord r in g.Players.Values)
                        if (r != null && r.Market != null)
                            foreach (string code in r.Market) groupOwnedCodes.Add(code);
                    // 유닛·마켓은 플레이어마다 따로 — 2인 셋업이면 각자 섹션을 보여 준다.
                    int seats = _setup.PlayerCount > 1 && !string.IsNullOrEmpty(_setup.HeroKey2) ? 2 : 1;
                    // 왼쪽 상단 보유 유닛 표기 — 1인은 '유닛 비용: X', 2인은 좌석별로 나란히.
                    {
                        var parts = new List<string>();
                        for (int seat = 0; seat < seats; seat++)
                        {
                            string pk = _setup.HeroKeyFor(seat);
                            if (seat == 1 && pk == _setup.HeroKeyFor(0)) pk += "#2";
                            GmwPlayerRecord r0 = g.FindRecord(pk);
                            int u0 = r0 != null ? r0.Units : (seat == 0 ? g.Units : 0);
                            parts.Add(seats > 1 ? $"{seat + 1}P {u0}" : u0.ToString());
                        }
                        unitCost.Text = "유닛 비용: " + string.Join(" · ", parts);
                        unitCost.Visibility = Visibility.Visible;
                    }
                    for (int seat = 0; seat < seats; seat++)
                    {
                        string playerKey = _setup.HeroKeyFor(seat);
                        if (seat == 1 && playerKey == _setup.HeroKeyFor(0)) playerKey += "#2";
                        GmwPlayerRecord rec = g.FindRecord(playerKey);
                        int units = rec != null ? rec.Units : (seat == 0 ? g.Units : 0);
                        var ownedCodes = rec != null ? rec.Market : (seat == 0 ? g.Market : new List<string>());
                        string who = seats > 1 ? $"{seat + 1}P {DeckStore.HeroName(_setup.HeroKeyFor(seat))} · " : "";
                        var head2 = Theme.Txt($"{who}유닛 {units}", 18, Theme.Text, true);
                        head2.Margin = new Thickness(0, 10, 0, 0);
                        body.Children.Add(head2);
                        var owned = new List<string>();
                        foreach (string code in ownedCodes)
                            owned.Add(CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code).Ko : code);
                        if (owned.Count > 0)
                        {
                            var own = Theme.Txt("보유: " + string.Join(", ", owned), 12.5, Theme.Gold);
                            own.Margin = new Thickness(0, 8, 0, 0);
                            own.TextWrapping = TextWrapping.Wrap;
                            body.Children.Add(own);
                        }
                        var list = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
                        foreach (string code in Progress.GmwMarketPool())
                        {
                            int cost = Progress.GmwMarketCost(code);
                            if (cost <= 0) continue;
                            if (groupOwnedCodes.Contains(code)) continue;
                            bool can = units >= cost;
                            string label = CardDatabase.All.ContainsKey(code)
                                ? $"{CardDatabase.Get(code).Ko} · 유닛 {cost}"
                                : code + " · 유닛 " + cost;
                            string buyKey = playerKey;
                            string marketCode = code;
                            bool canBuy = can;
                            var b = Theme.Button(label, () =>
                            {
                                // 2026-12-29 — 카드를 누르면 바로 사지 않고 선택만 한다(모바일 마켓과 같음).
                                // 구매는 헤더 [닫기] 옆 [구매] 버튼으로 확정한다. 구매 불가 카드도
                                // IsEnabled=false 로 두지 않는다 — 마우스오버 상세가 막히기 때문.
                                // 어둡게만 표시하고, 선택은 되되 [구매]가 비활성으로 남는다.
                                if (selCode == marketCode && selPlayerKey == buyKey)
                                {
                                    selCode = null; selPlayerKey = null; selCan = false;
                                }
                                else
                                {
                                    selCode = marketCode; selPlayerKey = buyKey; selCan = canBuy;
                                }
                                Audio.Play(SoundKind.Click);
                                refreshMarketSel();
                            }, can ? Theme.Green : Theme.Line, 13);
                            marketCards.Add((b, marketCode, buyKey, canBuy));
                            b.Margin = new Thickness(0, 0, 8, 8);
                            b.MinWidth = 170;
                            b.Opacity = can ? 1 : 0.45;   // 구매 가능만 밝게, 불가는 어둡게(상세는 그대로)
                            b.Cursor = can ? Cursors.Hand : Cursors.Arrow;
                            // 구매 가능 여부와 상관없이 마우스오버 카드 상세 툴팁 유지.
                            b.MouseEnter += (s2, e2) =>
                            {
                                if (CardHover.Host == null || !CardDatabase.All.ContainsKey(marketCode)) return;
                                CardHover.CurrentForm = null;
                                CardHover.InGame = false;
                                BringHoverToFront();
                                CardHover.Host.Show(new Card(CardDatabase.Get(marketCode)), b);
                            };
                            b.MouseLeave += (s2, e2) => { if (_hover != null) _hover.Hide(); };
                            list.Children.Add(b);
                        }
                        body.Children.Add(list);
                    }
                }
            }
            else if (sc.CampaignKey == Progress.SmCampaignKey)
            {
                SmCampaign sm = _progress.FindSm(_setup.HeroKey);
                if (sm == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    sm.LoadReputationRecords();
                    body.Children.Add(Theme.Txt($"평판 {sm.Reputation}", 18, Theme.Text, true));
                    body.Children.Add(Theme.Txt($"{sm.Stage}/5 단계" + (sm.Completed ? " · 완료" : ""), 13, Theme.Dim));
                    // 평판 트랙 상자 — 노드 1·5·9·13·17·21·25
                    var track = Theme.Txt(
                        "평판 트랙:  1 ─ S.H.I.E.L.D. 기술 선택·오스본 기술 기록   5 ─ 추가 멀리건·메인 음모 위협 1   " +
                        "9 ─ 성향 우대·하수인 교전   13 ─ 기술 개량·오스본 기술 기록   " +
                        "17 ─ Planning Ahead·부가 음모 공개   21 ─ 헬리캐리어·오스본 기술 기록   " +
                        "25 ─ 심비오트 슈트·뒷면 조우 1장", 12.5, Theme.Dim);
                    track.Margin = new Thickness(0, 8, 0, 0);
                    track.TextWrapping = TextWrapping.Wrap;
                    body.Children.Add(track);

                    // 기록된 평판 보상 — 선택은 노드에 도달한 승리 시점에 무작위 3장 중 하나로 한다.
                    for (int i = 0; i < Math.Max(1, _setup.PlayerCount); i++)
                    {
                        string cur;
                        sm.ShieldTech.TryGetValue(i, out cur);
                        string curName = !string.IsNullOrEmpty(cur) && CardDatabase.All.ContainsKey(cur)
                            ? CardDatabase.Get(cur).Ko
                            : (sm.Reputation >= 1 ? "다음 셋업에서 무작위 3장 중 선택" : "평판 1 노드 도달 후 선택");
                        var line = Theme.Txt($"{(i == 0 ? "1P" : "2P")} S.H.I.E.L.D. 기술: {curName}", 13, Theme.Text, true);
                        line.Margin = new Thickness(0, 10, 0, 4);
                        line.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(line);
                        string aspect = i < sm.AspectFavor.Count ? sm.AspectFavor[i] : null;
                        string plan = i < sm.PlanningAhead.Count ? sm.PlanningAhead[i] : null;
                        var rec = new List<string>();
                        if (!string.IsNullOrEmpty(aspect) && CardDatabase.All.ContainsKey(aspect))
                            rec.Add("성향 우대: " + CardDatabase.Get(aspect).Ko);
                        if (!string.IsNullOrEmpty(plan) && CardDatabase.All.ContainsKey(plan))
                            rec.Add("Planning Ahead: " + CardDatabase.Get(plan).Ko);
                        if (rec.Count > 0)
                        {
                            var t = Theme.Txt(string.Join("   ", rec), 12.5, Theme.Gold);
                            t.TextWrapping = TextWrapping.Wrap;
                            body.Children.Add(t);
                        }
                    }
                    if (sm.OsbornTech.Count > 0)
                    {
                        var osborn = Theme.Txt("기록한 오스본 기술: " + string.Join(", ",
                            sm.OsbornTech.Select(c => CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)),
                            12.5, Theme.Gold);
                        osborn.Margin = new Thickness(0, 8, 0, 0);
                        osborn.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(osborn);
                    }
                    body.Children.Add(Theme.Txt(
                        "기록한 기술은 다음 게임 준비 때 플레이 영역에 놓이고, 오스본 기술은 조우 덱에 섞입니다.",
                        11.5, Theme.Dim));
                }
            }
            else if (sc.CampaignKey == Progress.W6CampaignKey)
            {
                W6Campaign w6 = _progress.FindW6(_setup.HeroKey);
                if (w6 == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{w6.Stage}/5 단계" + (w6.Completed ? " · 완료" : ""), 18, Theme.Text, true));
                    // 역할 — 플레이어마다 하나, 서로 달라야 한다.
                    for (int i = 0; i < Math.Max(1, _setup.PlayerCount); i++)
                    {
                        int pi = i;
                        string cur;
                        w6.Roles.TryGetValue(pi, out cur);
                        var line = Theme.Txt($"{(pi == 0 ? "1P" : "2P")} 역할: {Progress.W6RoleName(cur)}", 13, Theme.Text, true);
                        line.Margin = new Thickness(0, 10, 0, 4);
                        body.Children.Add(line);
                        var roles = new WrapPanel();
                        foreach (string role in Progress.W6RoleKeys)
                        {
                            string pick = role;
                            bool sel = cur == role;
                            bool used = Enumerable.Range(0, Math.Max(1, _setup.PlayerCount))
                                .Any(k => k != pi && w6.Roles.TryGetValue(k, out string r) && r == role);
                            var b = Theme.Button(Progress.W6RoleName(role), () =>
                            {
                                if (used) { Audio.Play(SoundKind.Deny); return; }
                                w6.Roles[pi] = pick;
                                try { ProgressStore.Save(_progress); } catch { }
                                Audio.Play(SoundKind.Click);
                                CloseModal(layer);
                                ShowCampaignPanel(sc);
                            }, sel ? Theme.Gold : Theme.Line, 13);
                            b.Margin = new Thickness(0, 0, 8, 8);
                            b.MinWidth = 110;
                            b.IsEnabled = !used;
                            b.Opacity = used ? 0.45 : 1;
                            roles.Children.Add(b);
                        }
                        body.Children.Add(roles);
                    }
                    // 캠페인 기록 — 격파한 부가 음모·미래의 과거·쥬빌리·포로.
                    var log = new List<string>();
                    foreach (string key in w6.SideSchemesDefeated)
                    {
                        ScenarioInfo sk = CardDatabase.Scenario(key);
                        log.Add((sk != null ? sk.Ko : key) + " 격파");
                    }
                    if (w6.FuturePast.Count > 0)
                        log.Add("미래의 과거: " + string.Join(", ", w6.FuturePast.Select(c => CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (w6.Jubilee) log.Add("쥬빌리");
                    ScenarioInfo nextSc = CardDatabase.Scenarios
                        .FirstOrDefault(x => x.CampaignKey == Progress.W6CampaignKey && x.CampaignOrder == w6.Stage + 1);
                    if (nextSc != null && _progress.W6RoleUpgradeEarned(_setup.HeroKey, nextSc))
                        log.Add("보상: 역할 업그레이드");
                    if (w6.Captives.Count > 0)
                        log.Add("포로: " + string.Join(", ", w6.Captives.Select(c => CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (log.Count > 0)
                    {
                        var t = Theme.Txt("캠페인 기록: " + string.Join(" · ", log), 12.5, Theme.Gold);
                        t.Margin = new Thickness(0, 10, 0, 0);
                        t.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(t);
                    }
                    if (w6.Completed)
                    {
                        var reset = Theme.Button("캠페인 초기화", () =>
                        {
                            _progress.ResetW6(_setup.HeroKey);
                            try { ProgressStore.Save(_progress); } catch { }
                            Audio.Play(SoundKind.Click);
                            CloseModal(layer);
                            ShowCampaignPanel(sc);
                        }, Theme.Red, 13);
                        reset.Margin = new Thickness(0, 12, 0, 0);
                        body.Children.Add(reset);
                    }
                }
            }
            else if (sc.CampaignKey == Progress.FneCampaignKey)
            {
                // Wave 11 — 악을 두려워 말라 캠페인: 단계·시나리오 결과·진행 마크.
                FneCampaign fn = _progress.FindFne(_setup.HeroKey);
                if (fn == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{fn.Stage}/6 단계" + (fn.Completed ? " · 완료" : "") +
                        (fn.Failed ? " · 실패(초기화 필요)" : ""), 18, Theme.Text, true));
                    var log = new List<string>();
                    foreach (var kv in fn.Results)
                    {
                        ScenarioInfo rsc = CardDatabase.Scenario(kv.Key);
                        log.Add($"{(rsc != null ? rsc.Ko : kv.Key)} — " + (kv.Value == "completed" ? "완료" : "실패"));
                    }
                    foreach (var kv in fn.ProgressMarks)
                        if (kv.Value > 0)
                        {
                            ScenarioInfo msc = CardDatabase.Scenario(kv.Key);
                            log.Add($"{(msc != null ? msc.Ko : kv.Key)} 진행 마크 {kv.Value}/3");
                        }
                    if (fn.TrustEstablished) log.Add("신뢰 구축됨(타이포이드 메리 사용 가능)");
                    if (fn.MaryDefeated) log.Add("타이포이드 메리 격파됨");
                    if (fn.DeckCards.Count > 0)
                        log.Add("캠페인 덱 카드: " + string.Join(", ", fn.DeckCards.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (fn.CampaignAllies.Count > 0)
                        log.Add("획득 동료: " + string.Join(", ", fn.CampaignAllies.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    foreach (string line in log)
                        body.Children.Add(Theme.Txt(line, 13, Theme.Dim));
                }
            }
            else if (sc.CampaignKey == Progress.AoSCampaignKey)
            {
                // v3.16.14 — 에이전트 오브 S.H.I.E.L.D. 캠페인: 단계·증거·이사.
                AoSCampaign ao = _progress.FindAoS(_setup.HeroKey);
                if (ao == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{ao.Stage}/5 단계" + (ao.Completed ? " · 완료" : "") +
                        (ao.Failed ? " · 실패(초기화 필요)" : ""), 18, Theme.Text, true));
                    var log = new List<string>();
                    if (ao.GainedEvidence.Count > 0)
                        log.Add("획득한 증거: " + string.Join(", ", ao.GainedEvidence.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.BoardFlipped.Count > 0)
                        log.Add("뒤집힌 이사: " + string.Join(", ", ao.BoardFlipped.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.DeckCards.Count > 0)
                        log.Add("캠페인 덱 카드: " + string.Join(", ", ao.DeckCards.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.CampaignAllies.Count > 0)
                        log.Add("획득 동료: " + string.Join(", ", ao.CampaignAllies.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    foreach (string line in log)
                        body.Children.Add(Theme.Txt(line, 13, Theme.Dim));
                }
            }
            else if (sc.CampaignKey == Progress.AoACampaignKey)
            {
                // v3.16.10 — 에이지 오브 아포칼립스 캠페인: 단계·임무·감독관.
                AoACampaign ao = _progress.FindAoA(_setup.HeroKey);
                if (ao == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{ao.Stage}/5 단계" + (ao.Completed ? " · 완료" : "") +
                        (ao.Failed ? " · 실패(초기화 필요)" : ""), 18, Theme.Text, true));
                    var log = new List<string>();
                    foreach (string r in ao.MissionResults)
                    {
                        int i = r.IndexOf(':');
                        if (i <= 0) continue;
                        string code = r.Substring(0, i);
                        string name = CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code).Ko : code;
                        log.Add($"{name} — " + (r.EndsWith(":defeated") ? "격파" : "실패"));
                    }
                    if (ao.StruckOverseers.Count > 0)
                        log.Add("격파한 감독관: " + string.Join(", ", ao.StruckOverseers.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.DeckCards.Count > 0)
                        log.Add("캠페인 덱 카드: " + string.Join(", ", ao.DeckCards.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.EncounterCards.Count > 0)
                        log.Add("조우 덱 카드: " + string.Join(", ", ao.EncounterCards.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ao.CampaignAllies.Count > 0)
                        log.Add("획득 동료: " + string.Join(", ", ao.CampaignAllies.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    foreach (string line in log)
                        body.Children.Add(Theme.Txt(line, 13, Theme.Dim));
                }
            }
            else if (sc.CampaignKey == Progress.NeCampaignKey)
            {
                // v3.16.1 — 넥스트 에볼루션 캠페인: 단계·캠페인 로그.
                W72Campaign ne = _progress.FindNe(_setup.HeroKey);
                if (ne == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{ne.Stage}/5 단계" + (ne.Completed ? " · 완료" : "") +
                        (ne.Failed ? " · 실패(초기화 필요)" : ""), 18, Theme.Text, true));
                    var log = new List<string>();
                    if (ne.MaraudersDefeated.Count > 0)
                        log.Add("격파한 약탈자: " + string.Join(", ", ne.MaraudersDefeated.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    if (ne.MorlocksSaved > 0) log.Add($"구한 몰록 {ne.MorlocksSaved}명");
                    foreach (var kv in ne.HopeDamage.OrderBy(k => k.Key))
                        log.Add($"시나리오 {kv.Key} 호프 피해 {kv.Value}");
                    if (ne.Earned.Count > 0)
                        log.Add("획득 환경: " + string.Join(", ", ne.Earned.Select(c =>
                            CardDatabase.All.ContainsKey(c) ? CardDatabase.Get(c).Ko : c)));
                    foreach (var kv in ne.Chosen.OrderBy(k => k.Key))
                        if (CardDatabase.All.ContainsKey(kv.Value))
                            log.Add($"시나리오 {kv.Key}: {CardDatabase.Get(kv.Value).Ko}");
                    if (log.Count > 0)
                    {
                        var t = Theme.Txt("캠페인 기록: " + string.Join(" · ", log), 12.5, Theme.Gold);
                        t.Margin = new Thickness(0, 10, 0, 0);
                        t.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(t);
                    }
                    if (ne.Completed || ne.Failed || ne.Stage > 0)
                    {
                        string heroKeyReset = _setup.HeroKey;
                        var reset = Theme.Button("캠페인 초기화", () =>
                        {
                            _progress.NeRollback(heroKeyReset, 1);
                            _progress.FindNe(heroKeyReset).Stage = 0;
                            _progress.FindNe(heroKeyReset).Chosen.Clear();
                            _progress.FindNe(heroKeyReset).Earned.Clear();
                            _progress.FindNe(heroKeyReset).EncounterCards.Clear();
                            try { ProgressStore.Save(_progress); } catch { }
                            Audio.Play(SoundKind.Click);
                            CloseModal(layer);
                            ShowCampaignPanel(sc);
                        }, Theme.Red, 13);
                        reset.Margin = new Thickness(0, 12, 0, 0);
                        body.Children.Add(reset);
                    }
                }
            }
            else if (sc.CampaignKey == Progress.MtsCampaignKey)
            {
                MtsCampaign m = _progress.FindMts(_setup.HeroKey);
                if (m == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{m.Stage}/5 단계" + (m.Completed ? " · 완료" : ""), 18, Theme.Text, true));
                    if (m.Pool.Count > 0)
                    {
                        var names = m.Pool.Select(c => Progress.MtsPoolName(c)).ToList();
                        var pool = Theme.Txt("캠페인 풀: " + string.Join(", ", names), 12.5, Theme.Gold);
                        pool.Margin = new Thickness(0, 8, 0, 0);
                        pool.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(pool);
                    }
                }
            }
            else if (sc.CampaignKey == Progress.MojoCampaignKey)
            {
                MojoCampaign mc = _progress.FindMojo(_setup.HeroKey);
                if (mc == null) body.Children.Add(Theme.Txt("진행 기록 없음", 13, Theme.Dim));
                else
                {
                    body.Children.Add(Theme.Txt($"{mc.Stage}/3 단계" + (mc.Completed ? " · 완료" : ""), 18, Theme.Text, true));
                    var lines = new List<string>();
                    lines.Add("롱샷: " + (mc.Stage == 0 ? "마고그 셋업 때 조우 덱에 섞습니다"
                        : mc.LongshotInPlay ? "지난 시나리오 끝에 플레이 영역에 있었습니다 (공개 가능)"
                        : "지난 시나리오 끝에 플레이 영역에 없었습니다 (조우 덱에 섞음)"));
                    lines.Add("체크된 장르: " + (mc.CheckedModules.Count > 0
                        ? string.Join(", ", mc.CheckedModules.Select(k =>
                            CardDatabase.Module(k) != null ? CardDatabase.Module(k).Ko : k))
                        : "없음"));
                    foreach (var kv in mc.RecordedCards.OrderBy(kv => kv.Key))
                        if (kv.Value.Count > 0)
                            lines.Add($"{kv.Key + 1}P 기록: " + string.Join(", ", kv.Value.Select(code =>
                                CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code).Ko : code)));
                    if (mc.PartyHp.Count > 0)
                        lines.Add("이월 체력: " + string.Join(" · ", mc.PartyHp));
                    foreach (string line in lines)
                    {
                        var t = Theme.Txt(line, 12.5, Theme.Gold);
                        t.Margin = new Thickness(0, 8, 0, 0);
                        t.TextWrapping = TextWrapping.Wrap;
                        body.Children.Add(t);
                    }
                }
            }
            root.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 620,
                Content = body
            });
            panel.Child = root;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => { if (_hover != null) _hover.Hide(); CloseModal(layer); });
            BringHoverToFront();   // 마켓 카드 마우스오버 상세가 패널 위에 보이게
        }

        private void ShowInfo(string title, string message)
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.72), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                MaxWidth = 640,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 24, 0.3)
            };
            var sp = new StackPanel();
            var t = Theme.Txt(title, 22, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            if (!string.IsNullOrEmpty(message))
            {
                var m = Theme.Txt(message, 14, Theme.Text);
                m.Margin = new Thickness(0, 12, 0, 0);
                m.MaxWidth = 580;
                sp.Children.Add(m);
            }
            var ok = Theme.BigButton("확인", () => CloseModal(layer), Theme.Gold);
            ok.HorizontalAlignment = HorizontalAlignment.Center;
            ok.Margin = new Thickness(0, 18, 0, 0);
            sp.Children.Add(ok);
            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
        }

        private void ShowConfirm(string title, string message, string okLabel, Action onOk)
        {
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.72), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                MaxWidth = 600,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 24, 0.3)
            };
            var sp = new StackPanel();
            var t = Theme.Txt(title, 22, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var m = Theme.Txt(message, 14, Theme.Text);
            m.Margin = new Thickness(0, 12, 0, 0);
            m.MaxWidth = 540;
            sp.Children.Add(m);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            row.Children.Add(Theme.BigButton(okLabel, () => { CloseModal(layer); onOk(); }, Theme.Gold));
            var cancelBtn = Theme.BigButton("취소", () => CloseModal(layer), Theme.Line);
            cancelBtn.Margin = new Thickness(0);
            row.Children.Add(cancelBtn);
            sp.Children.Add(row);
            panel.Child = sp;
            layer.Children.Add(panel);
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
        }

        private static Border SectionLabel(string text)
        {
            // 팩 구획 — 위 여백을 넉넉히 두어 앞 팩 카드들과 확실히 나뉘게 한다(v1.8.4).
            var b = new Border { Margin = new Thickness(0, 16, 0, 10) };
            b.Child = Theme.Txt(text, 18, Theme.Blue, true);
            return b;
        }
    }
}
