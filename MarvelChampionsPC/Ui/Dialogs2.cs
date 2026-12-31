using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 선택 창의 공통 판단(v1.8.6).
    /// 강제 선택(넘어간다 선택지가 없는 창)에는 취소/넘어간다 버튼을 띄우지 않는다.
    /// </summary>
    internal static class ChoiceUi
    {
        private static readonly string[] SkipLabels =
            { "넘어간다", "취소", "사용하지 않는다", "그만둔다", "그냥 둔다", "그냥 받는다", "그냥 맞는다", "건너뛴다" };

        /// <summary>
        /// v2.0.1 — 이 선택지가 '아무 것도 하지 않기'인가.
        /// '그냥 받는다 (피해 5)' 처럼 꼬리표가 붙은 변형도 같은 선택지로 본다.
        /// </summary>
        public static bool IsSkipChoice(Choice o)
        {
            if (o == null) return false;
            string lab = (o.Label ?? "").Trim();
            if (lab.Length == 0) return false;
            foreach (string s in SkipLabels)
            {
                if (lab == s) return true;
                if (lab.StartsWith(s, StringComparison.Ordinal) && lab.Length > s.Length)
                {
                    char next = lab[s.Length];
                    if (next == ' ' || next == '(' || next == ':' || next == '—' || next == '-') return true;
                }
            }
            return false;
        }

        /// <summary>이 창에 '아무 것도 하지 않기' 선택지가 이미 들어 있는가.</summary>
        public static bool HasSkipOption(ChoicePrompt prompt)
        {
            if (prompt == null) return false;
            foreach (Choice o in prompt.Options)
                if (o.Enabled && IsSkipChoice(o)) return true;
            return false;
        }

        /// <summary>선택지에 '그만두기' 선택지가 들어 있는가.</summary>
        public static bool OffersSkip(ChoicePrompt prompt)
        {
            return HasSkipOption(prompt);
        }

        /// <summary>
        /// 이 창에 취소 버튼을 붙일지 — 강제 선택에는 붙이지 않는다.
        /// v2.0.1 — 선택지에 이미 '그냥 받는다 (피해 N)' 같은 거절 선택지가 있으면
        /// 아래에 같은 뜻의 취소 버튼을 한 칸 더 붙이지 않는다(중복 제거).
        /// </summary>
        public static bool ShowCancel(ChoicePrompt prompt)
        {
            if (prompt == null || !prompt.Cancelable) return false;
            if (HasSkipOption(prompt)) return false;
            string lab = (prompt.CancelLabel ?? "").Trim();
            if (lab.Length > 0 && lab != "취소") return true;   // 취소 문구를 직접 정한 창은 그대로 둔다
            return false;
        }
    }

    /// <summary>
    /// v1.8.2 — 인게임 팝업 모음.
    /// · 메뉴(처음부터 / 설정 / 메인 메뉴)
    /// · 반응 창(카드 + 넘어간다/취소, 설명 문구 없음)
    /// · 카드 선택 창(카드를 직접 클릭·마우스오버 상세)
    /// · 플레이매트 보기 토글(□)
    /// · 덱 / 버린 카드 목록
    /// </summary>
    public sealed partial class MainWindow
    {
        // ────────────────────────────────────────── 메뉴

        /// <summary>인게임 상단 [메뉴] — 처음부터 / 설정 / 메인 메뉴.</summary>
        private void ShowGameMenu()
        {
            Audio.Play(SoundKind.Click);
            var layer = new Grid { Background = Theme.Alpha(Colors.Black, 0.62), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(26, 22, 26, 22),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 28, 0.35)
            };
            var sp = new StackPanel();
            Border restart = Theme.BigButton("처음부터", () =>
            {
                CloseModal(layer);
                RestartCurrentGame();
            }, Theme.Blue);
            restart.Margin = new Thickness(0, 0, 0, 8);
            restart.MinWidth = 260;
            sp.Children.Add(restart);

            Border options = Theme.BigButton("설정", () =>
            {
                CloseModal(layer);
                ShowOptions();
            }, Theme.Line);
            options.Margin = new Thickness(0, 0, 0, 8);
            options.MinWidth = 260;
            sp.Children.Add(options);

            Border main = Theme.BigButton("메인 메뉴", () =>
            {
                CloseModal(layer);
                ShowMainMenu();
            }, Theme.Gold);
            main.Margin = new Thickness(0);
            main.MinWidth = 260;
            sp.Children.Add(main);

            panel.Child = sp;
            layer.Children.Add(panel);
            layer.MouseLeftButtonUp += (s, e) => { if (ReferenceEquals(e.OriginalSource, layer)) CloseModal(layer); };
            _overlay.Children.Add(layer);
            PushModal(layer, () => CloseModal(layer));
            BringHoverToFront();
        }

        /// <summary>지금 설정 그대로 판을 처음부터 다시 시작한다.</summary>
        private void RestartCurrentGame()
        {
            if (_setup == null) { ShowMainMenu(); return; }
            ArmRestart();
        }

        private void ArmRestart()
        {
            // 진행 중인 빌런 루프·타이머를 완전히 끊는다(v1.8.3).
            if (_game != null) _game.Abandoned = true;
            // v3.7 (1-3) — 리셋하는 동안 예전 엔진 호출이 새 화면에 부스트 창 같은 오버레이를 다시 띄우지 않게 막는다.
            _restarting = true;
            _suppressOverlays = true;
            if (_pay != null) { PaymentCancel(force: true); }
            if (_choice != null) { _choiceResult = -1; Release(); }
            // v2.0.1 — 부스트 창·카드 창처럼 Pump 로 기다리는 창이 겹쳐 있으면 모두 깨워 닫는다.
            ReleaseAllPumps();
            DisarmAlly();
            CloseDiscardPile();
            if (_gameOverLayer != null) { _overlay.Children.Remove(_gameOverLayer); _gameOverLayer = null; }
            ResetGameplayUi();   // v2.0.1 — 이전 판의 창·연출·대기 입력을 전부 걷어 낸다
            int restartGen = _uiGen;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                if (restartGen != _uiGen) return;   // 그 사이 메인 메뉴 등으로 또 리셋됐으면 시작하지 않는다
                // v3.7 (1-3) — 듀오로 하던 판은 듀오 그대로 다시 시작한다.
                //  (전에는 1P 영웅만 넣은 GameSetup 을 만들어 1인 모드로 바뀌었다.)
                var again = new GameSetup(_setup.ScenarioKey, _setup.Difficulty, _setup.ModuleKey, _setup.HeroKey)
                {
                    CustomDeck = _setup.CustomDeck,
                    CustomDeckName = _setup.CustomDeckName
                };
                _setup.CopySelectionTo(again);
                if (!string.IsNullOrEmpty(_setup.HeroKey2))
                {
                    again.HeroKey2 = _setup.HeroKey2;
                    again.PlayerCount = 2;
                    again.CustomDeck2 = _setup.CustomDeck2;
                    again.CustomDeck2Name = _setup.CustomDeck2Name;
                }
                StartGame(again);
            };
            t.Start();
        }

        // ────────────────────────────────────────── 플레이매트 보기 토글

        /// <summary>
        /// 창 아래 왼쪽의 글씨 없는 □ 버튼 — 창을 숨겨 플레이매트를 볼 수 있게 한다.
        /// v1.8.3 — 화면 전체 좌하단이 아니라 그 창의 아래 왼쪽에 붙이고, 숨긴 동안에는
        /// 보드 카드에 마우스를 올려 상세를 볼 수 있게 한다.
        /// v1.9.12 — 좌표 계산(Canvas + TransformToAncestor)을 버리고 **2행 Grid** 로 묶었다.
        ///   0행 = 창, 1행 = □ 버튼(좌측 정렬, Margin(0,6,0,0)). 두 요소가 한 묶음으로 배치되므로
        ///   창이 화면 가운데로 오든 크기가 바뀌든 버튼은 언제나 창 아래 왼쪽에 1px 오차 없이 붙는다.
        ///   창을 숨길 때는 Visibility.Collapsed 대신 **Opacity = 0 + IsHitTestVisible = false** 로
        ///   처리해 자리(레이아웃)는 그대로 두고 그림만 지운다 — 묶음이 줄어들며 버튼이 튀지 않는다.
        ///   (dim 등 나머지 배경 요소는 예전처럼 Visibility 로 숨긴다.)
        /// </summary>
        private void AddPeekToggle(Grid layer, FrameworkElement window)
        {
            if (layer == null || window == null) return;
            if (layer.Background == null) layer.Background = Brushes.Transparent;

            // v1.8.6 — '확인' 버튼처럼 커 보이던 크기를 줄인 작은 토글.
            var box = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(7),
                Background = Theme.Alpha(Theme.PanelBg, 0.96),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 6, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = Theme.Tip("플레이매트 보기", "창을 숨겨 플레이매트를 봅니다.", Theme.Gold),
                Child = new Border
                {
                    Width = 11,
                    Height = 11,
                    BorderBrush = Theme.Gold,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(2),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            box.MouseEnter += (s, e) => box.Background = Theme.Alpha(Theme.Gold, 0.22);
            box.MouseLeave += (s, e) => box.Background = Theme.Alpha(Theme.PanelBg, 0.96);

            // 창 + □ 버튼을 2행 Grid 하나로 묶는다(창이 0행, 버튼이 1행).
            if (layer.Children.Contains(window)) layer.Children.Remove(window);
            var stack = new Grid
            {
                HorizontalAlignment = window.HorizontalAlignment == HorizontalAlignment.Stretch
                    ? HorizontalAlignment.Stretch : HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            window.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(window, 0);
            stack.Children.Add(window);
            Grid.SetRow(box, 1);
            stack.Children.Add(box);
            layer.Children.Add(stack);
            Panel.SetZIndex(stack, 500);

            // 숨길 때 함께 감출 배경 요소(dim 등) — 창과 묶음(stack)만 남긴다.
            var hidden = new List<UIElement>();
            foreach (UIElement child in layer.Children)
                if (!ReferenceEquals(child, stack)) hidden.Add(child);
            bool shown = true;

            box.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                shown = !shown;
                // 창은 자리를 그대로 둔 채 '보이기/지우기'만 한다(Opacity + 히트테스트).
                window.Opacity = shown ? 1 : 0;
                window.IsHitTestVisible = shown;
                foreach (UIElement child in hidden)
                    child.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
                // 숨긴 동안에는 빈 곳의 마우스를 보드로 통과시켜 카드 상세(호버)가 보이게 한다.
                layer.Background = shown ? Brushes.Transparent : null;
                // v2.0 P4 — 창을 집은 동안에만 듀오 매트를 넘겨 볼 수 있다(8.1 D-4).
                SetPeekHidden(!shown);
                Audio.Play(SoundKind.Click);
            };
            Grid.SetZIndex(box, 500);
        }

        /// <summary>강제 반응/강제 난입 창인가 — 효과 본문(Message)을 함께 표시할 창.</summary>
        private static bool IsForcedReactionPrompt(ChoicePrompt prompt)
        {
            if (prompt == null || string.IsNullOrEmpty(prompt.Message)) return false;
            return (prompt.Title != null && prompt.Title.Contains("강제")) ||
                   prompt.Message.Contains("강제 반응") || prompt.Message.Contains("강제 난입");
        }

        // ────────────────────────────────────────── 반응 창

        /// <summary>
        /// 반응 창 — 카드(또는 제목)만 보여 주고 [넘어간다]로 넘긴다.
        /// 옵션이 여럿이면 카드 아래에 짧은 버튼으로 나열한다(설명 문구 없음).
        /// </summary>
        private int ShowReactionChoice(ChoicePrompt prompt)
        {
            int result = -1;
            _choiceResult = -1;
            string code = prompt.PreviewCode;
            CardDef def = !string.IsNullOrEmpty(code) && CardDatabase.All.ContainsKey(code) ? CardDatabase.Get(code) : null;

            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.74), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 30, 0.35)
            };
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CardView card = null;
            if (def != null)
            {
                card = new CardView(new Card(def), 300, false, true, def.Kind == CardType.Minion || def.Hp > 0 ? CardCrop.Hand : CardCrop.Tight)
                {
                    Margin = new Thickness(0, 0, 18, 0),
                    OverlayZoom = true,
                    VerticalAlignment = VerticalAlignment.Top
                };
                card.Hovered += v =>
                {
                    CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                    CardHover.InGame = true;
                    // v1.8.4 — 부스트 카드(예: 안드로이드의 효율성)를 띄운 창에서는 부스트 효과까지 보여 준다.
                    CardHover.ShowBoostSection = def != null && Game.HasBoostStarEffect(def);
                    if (CardHover.Host != null) CardHover.Host.Show(v.Card, v);
                };
                card.Unhovered += v =>
                {
                    if (CardHover.Host != null) CardHover.Host.Hide();
                    CardHover.ShowBoostSection = false;
                };
                body.Children.Add(card);
            }

            // v1.8.6 — 반응 카드 목록은 이름 + 효과가 길어서 버튼 칸을 넓게 잡는다.
            bool offerList = prompt.Options.Any(o => o.Enabled && o.Tag is ReactionOffer);
            var side = new StackPanel { Width = offerList ? 430 : 300, VerticalAlignment = VerticalAlignment.Center };
            string titleText = string.IsNullOrEmpty(prompt.Title) ? "반응!" : prompt.Title;
            if (titleText == "반응" || titleText == "반응 기회" || titleText == "반응!") titleText = ReactionTitle();
            var title = Theme.Txt(titleText, 26, Theme.Gold, true);
            title.Margin = new Thickness(0, 0, 0, 12);
            side.Children.Add(title);

            // 잔존 근사 14(2026-12-26) — 쉬는 시간(44046) 타이머 창: 경과 시간과
            // 현재 회복량(1분당 1)을 실시간으로 보여 주고 [회복한다]만 둔다.
            TextBlock breakTimerText = null;
            DispatcherTimer breakTimer = null;
            var breakStarted = DateTime.UtcNow;
            if (prompt.BreakTimer)
            {
                breakTimerText = Theme.Txt("경과 0:00 · 회복 0", 20, Theme.Text, true);
                breakTimerText.Margin = new Thickness(0, 0, 0, 12);
                side.Children.Add(breakTimerText);
                breakTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                breakTimer.Tick += (sender, e) =>
                {
                    int sec = (int)(DateTime.UtcNow - breakStarted).TotalSeconds;
                    breakTimerText.Text = $"경과 {sec / 60}:{sec % 60:00} · 회복 {sec / 60}";
                };
                breakTimer.Start();
            }

            // 강제 반응 창은 효과 내용을 함께 보여 준다(태스크마스터 알림창 등).
            // 예전에는 제목·카드·버튼만 떠서 무슨 효과인지 창만 보고 알 수 없었다.
            if (IsForcedReactionPrompt(prompt))
            {
                var effect = Theme.Txt(prompt.Message, 14.5, Theme.Text);
                effect.TextWrapping = TextWrapping.Wrap;
                effect.MaxWidth = offerList ? 430 : 300;
                effect.Margin = new Thickness(0, 0, 0, 12);
                side.Children.Add(effect);
            }

            // 방어 선택 — 첫 줄 "공격 2", 둘째 줄 빨간 "부스터 x장"(뒷면 부스트 장수).
            if (prompt.Mode == ChoiceMode.Defense)
            {
                var math = Theme.Txt($"{prompt.AttackWord} {prompt.BaseAmount}", 19, Theme.Text, true);
                math.Margin = new Thickness(0, -4, 0, 0);
                side.Children.Add(math);
                var boostLine = Theme.Txt($"부스터 {prompt.BoostCardCount}장", 19, Theme.Red, true);
                boostLine.Margin = new Thickness(0, 0, 0, 12);
                side.Children.Add(boostLine);
            }
            else if (prompt.ShowBoostMath)
            {
                var math = Theme.Txt($"{prompt.AttackWord} {prompt.BaseAmount} + 부스트 {prompt.BoostIcons} = {prompt.Amount}", 19, Theme.Text, true);
                math.Margin = new Thickness(0, -4, 0, 12);
                side.Children.Add(math);
            }

            // '넘어간다' 같은 건 취소 버튼이 대신한다 — 선택지에서는 뺀다.
            // v2.0.1 — 선택지 자체가 거절('그냥 받는다 (피해 N)' 등)이면 취소 버튼을 붙이지 않고
            //   그 선택지를 그대로 한 칸으로 보여 준다(같은 뜻이 두 칸으로 보이던 문제).
            bool showCancelRow = ChoiceUi.ShowCancel(prompt);
            var usable = new List<int>();
            for (int i = 0; i < prompt.Options.Count; i++)
            {
                Choice o = prompt.Options[i];
                if (!o.Enabled) continue;
                string lab = (o.Label ?? "").Trim();
                if (showCancelRow && (lab == "넘어간다" || lab == "취소" || lab == "사용하지 않는다" || lab == "그만둔다")) continue;
                usable.Add(i);
            }

            var options = new StackPanel();
            for (int k = 0; k < usable.Count; k++)
            {
                int idx = usable[k];
                Choice opt = prompt.Options[idx];
                // 강제 반응 알림창의 [확인]은 그대로 확인으로 보여 준다.
                string label = prompt.BreakTimer ? opt.Label
                    : usable.Count == 1 && opt.Label != "확인" ? "사용한다" : opt.Label;
                Border b = Theme.BigButton(label, () =>
                {
                    if (prompt.BreakTimer)
                        prompt.TimerElapsedSeconds = (int)(DateTime.UtcNow - breakStarted).TotalSeconds;
                    result = idx;
                    _choiceResult = idx;
                    CloseModal((Grid)dim.Parent);
                    Release();
                }, Theme.Gold);
                b.Margin = new Thickness(0, 0, 0, 8);
                b.MinWidth = offerList ? 430 : 300;
                if (offerList)
                {
                    // 카드 이름 + 효과가 한 줄을 넘으면 두 줄로 접는다.
                    var lbl = b.Child as TextBlock;
                    if (lbl != null) { lbl.TextWrapping = TextWrapping.Wrap; lbl.MaxWidth = 380; }
                }
                CardDef od = DefOf(opt) ?? InterruptOptionCard(opt);   // v3.15.5 — ReactionOffer 목록도 카드 미리보기
                if (od != null)
                {
                    b.ToolTip = Theme.Tip(od.Ko, "", Theme.Gold);
                    AttachOptionCardHover(b, od);   // v3.15.5 — 올리면 카드 상세 미리보기
                }
                options.Children.Add(b);
            }
            side.Children.Add(options);

            // v1.8.5 — 반드시 골라야 하는 선택(Cancelable=false)에는 '넘어간다'를 두지 않는다.
            // v1.8.6 — 넘어간다 선택지가 없는 강제 선택에도 취소 버튼을 띄우지 않는다.
            if (showCancelRow)
            {
                Border cancel = Theme.BigButton(string.IsNullOrEmpty(prompt.CancelLabel) || prompt.CancelLabel == "취소" ? "넘어간다" : prompt.CancelLabel, () =>
                {
                    result = -1;
                    _choiceResult = -1;
                    CloseModal((Grid)dim.Parent);
                    Release();
                }, Theme.Line);
                cancel.Margin = new Thickness(0);
                cancel.MinWidth = offerList ? 430 : 300;
                side.Children.Add(cancel);
            }

            if (def != null) Grid.SetColumn(side, 1);
            body.Children.Add(side);
            // v3.7 (3-2) — 선택지가 많아 창이 화면보다 커지면 카드 아래가 잘렸다.
            //  창 높이를 화면 안으로 묶고, 넘치는 부분은 스크롤(바 없이)로 본다.
            double availH = _overlay != null && _overlay.ActualHeight > 200 ? _overlay.ActualHeight : 900;
            panel.MaxHeight = Math.Max(320, availH * 0.92);
            panel.Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = body
            };

            var root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(panel);
            _overlay.Children.Add(root);
            AddPeekToggle(root, panel);
            PushModal(root, () =>
            {
                result = -1;
                _choiceResult = -1;
                CloseModal(root);
                Release();
            });

            // 카드를 클릭해도 첫 선택지를 고른 것으로 본다.
            if (card != null && usable.Count > 0)
            {
                card.Clicked += v =>
                {
                    int i = usable[0];
                    if (i < 0) return;
                    Audio.Play(SoundKind.CardSnap);   // 카드 클릭 선택(2026-12-29)
                    if (prompt.BreakTimer)
                        prompt.TimerElapsedSeconds = (int)(DateTime.UtcNow - breakStarted).TotalSeconds;
                    result = i;
                    _choiceResult = i;
                    CloseModal(root);
                    Release();
                };
            }

            Audio.Play(SoundKind.Reveal);
            Pump();
            if (breakTimer != null) breakTimer.Stop();
            CloseModal(root);
            return result;
        }

        // ────────────────────────────────────────── 난입! 창 (v1.9.9)

        /// <summary>
        /// v1.9.9 — 난입! 창.
        /// 쓸 수 있는 난입 카드를 한 창에 늘어놓고, 카드를 클릭하면 골랐다/풀렸다(토글) 된다.
        /// [사용] 한 번으로 고른 카드를 모두 쓰고, [넘어간다]로 그냥 지나간다.
        /// (예전에는 한 장씩 “사용할까요?” 를 물었고, 여러 장을 모아 쓸 수 없었다.)
        /// </summary>
        private int ShowInterruptWindow(ChoicePrompt prompt)
        {
            int result = -1;
            _choiceResult = -1;
            var picked = new List<int>();
            var cells = new Dictionary<int, Border>();
            var checks = new Dictionary<int, Border>();

            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.70), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(22),
                MaxWidth = 1500,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 30, 0.35)
            };
            var col = new StackPanel();

            string titleText = string.IsNullOrEmpty(prompt.Title) ? "난입!" : prompt.Title;
            var title = Theme.Txt(titleText, 30, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.TextAlignment = TextAlignment.Center;
            col.Children.Add(title);

            // 받으려는 피해·위협 수 같은 안내(있을 때만) — 카드 아래에 두지 않고 제목 밑에 한 줄.
            if (!string.IsNullOrEmpty(prompt.Message))
            {
                var msg = Theme.Txt(prompt.Message, 15.5, Theme.Text);
                msg.HorizontalAlignment = HorizontalAlignment.Center;
                msg.TextAlignment = TextAlignment.Center;
                msg.Margin = new Thickness(0, 6, 0, 0);
                col.Children.Add(msg);
            }

            var wrap = new WrapPanel
            {
                Margin = new Thickness(0, 16, 0, 0),
                MaxWidth = 1400,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            // 고른 장수 표시 + [사용] 버튼 동작을 한 곳에서 관리한다.
            var countText = Theme.Num("", 16, Theme.Dim);
            countText.HorizontalAlignment = HorizontalAlignment.Center;
            countText.Margin = new Thickness(0, 12, 0, 0);
            Border useBtn = null;

            Action refresh = () =>
            {
                foreach (KeyValuePair<int, Border> kv in cells)
                {
                    bool on = picked.Contains(kv.Key);
                    kv.Value.BorderBrush = on ? Theme.Gold : Brushes.Transparent;
                    kv.Value.Background = on ? Theme.Alpha(Theme.Gold, 0.14) : Brushes.Transparent;
                    Border check;
                    // 역할 빌딩(탭 카드 선택)은 체크 배지 없이 테두리·배경 색으로만 표기한다.
                    if (checks.TryGetValue(kv.Key, out check))
                        check.Visibility = on && !prompt.TabbedCards ? Visibility.Visible : Visibility.Collapsed;
                }
                // v3.15.5 — 안내 문구 제거(UI 원칙: 제목만). 고른 장수만 보여 준다.
                countText.Text = picked.Count == 0 ? "" : picked.Count + "장";
                countText.Foreground = picked.Count == 0 ? Theme.Dim : Theme.Gold;
                if (useBtn != null)
                {
                    Theme.Enable(useBtn, picked.Count > 0);
                    useBtn.Cursor = picked.Count > 0 ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow;
                }
            };

            for (int i = 0; i < prompt.Options.Count; i++)
            {
                Choice opt = prompt.Options[i];
                if (opt == null) continue;
                int idx = i;
                CardDef def = InterruptOptionCard(opt);

                // 카드 그림이 없는 선택지(예: 비상사태 폴백)는 이름판으로 대신 보여 준다.
                FrameworkElement art;
                if (def != null)
                {
                    var cv = new CardView(new Card(def), 156, false, true,
                        def.Hp > 0 || def.Kind == CardType.Minion ? CardCrop.Hand : CardCrop.Tight)
                    {
                        IsHitTestVisible = false,
                        Opacity = opt.Enabled ? 1.0 : 0.42
                    };
                    cv.Hovered += v =>
                    {
                        CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                        CardHover.InGame = true;
                        if (CardHover.Host != null) CardHover.Host.Show(v.Card, v);
                    };
                    cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                    art = cv;
                }
                else
                {
                    var nameBox = new Border
                    {
                        Width = 156,
                        Height = 156 * 0.66,
                        Background = Theme.Alpha(Theme.PanelBg2, 0.95),
                        BorderBrush = Theme.Line,
                        BorderThickness = new Thickness(1.5),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(10),
                        Child = Theme.Txt(opt.Label ?? "", 13, Theme.Text, true)
                    };
                    art = nameBox;
                }

                var check = new Border
                {
                    Width = 26,
                    Height = 26,
                    CornerRadius = new CornerRadius(13),
                    Background = Theme.Alpha(Theme.Gold, 0.95),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 6, 6, 0),
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false,
                    Child = Theme.Txt("✓", 15, Theme.Ink, true)
                };
                var checkLabel = check.Child as TextBlock;
                if (checkLabel != null)
                {
                    checkLabel.HorizontalAlignment = HorizontalAlignment.Center;
                    checkLabel.TextAlignment = TextAlignment.Center;
                }

                var body = new Grid();
                body.Children.Add(art);
                body.Children.Add(check);

                var cell = new Border
                {
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(3),
                    Margin = new Thickness(4),
                    Cursor = opt.Enabled ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow,
                    Child = body
                };
                if (!opt.Enabled)
                {
                    cell.ToolTip = Theme.Tip("지금은 쓸 수 없음", opt.Detail, Theme.Red);
                }
                AttachOptionCardHover(cell, def);   // v3.15.5 — 카드 그림 위에 올리면 상세 미리보기(못 쓰는 선택지도)
                cell.MouseLeftButtonUp += (s, e) =>
                {
                    if (!opt.Enabled) return;
                    Audio.Play(SoundKind.CardSnap);   // 난입 창 카드 선택(2026-12-29)
                    if (picked.Contains(idx)) picked.Remove(idx);
                    else picked.Add(idx);
                    refresh();
                };
                cells[idx] = cell;
                checks[idx] = check;
                wrap.Children.Add(cell);
            }

            col.Children.Add(wrap);
            col.Children.Add(countText);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var root = new Grid();

            Action close = () =>
            {
                prompt.MultiPicked.Clear();
                foreach (int idx in picked) prompt.MultiPicked.Add(idx);
                result = picked.Count > 0 ? picked[0] : -1;
                _choiceResult = result;
                CloseModal(root);
                Release();
            };

            useBtn = Theme.BigButton("사용", () =>
            {
                if (picked.Count == 0) return;
                close();
            }, Theme.Gold);
            useBtn.MinWidth = 200;
            buttons.Children.Add(useBtn);

            var skip = Theme.BigButton(string.IsNullOrEmpty(prompt.CancelLabel) ? "넘어간다" : prompt.CancelLabel, () =>
            {
                picked.Clear();
                prompt.MultiPicked.Clear();
                result = -1;
                _choiceResult = -1;
                CloseModal(root);
                Release();
            }, Theme.Line);
            skip.Margin = new Thickness(0);
            skip.MinWidth = 200;
            buttons.Children.Add(skip);

            col.Children.Add(buttons);
            panel.Child = col;
            root.Children.Add(dim);
            root.Children.Add(panel);
            _overlay.Children.Add(root);
            AddPeekToggle(root, panel);
            BringHoverToFront();
            PushModal(root, () =>
            {
                picked.Clear();
                prompt.MultiPicked.Clear();
                result = -1;
                _choiceResult = -1;
                CloseModal(root);
                Release();
            });

            refresh();
            Audio.Play(SoundKind.Reveal);
            Pump();
            HideCardDetail();
            if (_overlay.Children.Contains(root)) _overlay.Children.Remove(root);
            _esc.RemoveAll(en => en.Layer == root);
            return result;
        }

        // ────────────────────────────────────────── 다중 카드 선택지 창 (2026-12-31)

        /// <summary>
        /// v3.17.20(2026-12-31) — 이 창이 '다중 카드 선택지'인가: 선택 옵션 중 카드가
        /// 2장 이상 묶여 있고, 나머지 옵션이 건너뛰기('넘어간다' 등)뿐인 경우.
        /// 대상: 부스트 조정(스칼렛 위치의 문장·혼돈 통제 순서), 난입·반응 여러 장,
        /// 레이스 부스트 효과 취소 등. 카드가 없거나 1장짜리 창, 손패 버림(HandCards),
        /// 역할 빌딩(TabbedCards), 덱 탐색(ForceCardChoice), 방어·조우 공개는 제외한다.
        /// 같은 카드 코드가 두 번 이상 나오면(한 카드에 선택지가 여러 개) 카드만으로는
        /// 구별할 수 없으므로 false — 기존 텍스트 버튼 창으로 둔다(2026-12-31).
        /// (모바일 app.js renderPromptSheet의 multiCard 판정과 같은 기준 — PC·모바일 공통)
        /// </summary>
        private static bool IsMultiCardChoice(ChoicePrompt prompt)
        {
            if (prompt == null) return false;
            if (prompt.HandCards || prompt.TabbedCards || prompt.ForceCardChoice || prompt.BreakTimer) return false;
            if (prompt.Mode == ChoiceMode.EncounterReveal || prompt.Mode == ChoiceMode.Defense) return false;
            int cards = 0;
            var seenCodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (Choice o in prompt.Options)
            {
                if (o == null) continue;
                CardDef d = DefOf(o) ?? InterruptOptionCard(o);
                if (d != null)
                {
                    // 동일 카드 코드 중복 — 카드만 보여 주면 구별이 안 되므로 카드 나열을 쓰지 않는다.
                    if (!string.IsNullOrEmpty(d.Code) && !seenCodes.Add(d.Code)) return false;
                    cards++;
                    continue;
                }
                if (o.Enabled && !ChoiceUi.IsSkipChoice(o)) return false;   // 텍스트 선택지가 섞이면 기존 창
            }
            return cards >= 2;
        }

        /// <summary>
        /// v3.17.20(2026-12-31) — 다중 카드 선택지 창(사용자 확정 시안 v3, 모바일과 같은 UX).
        /// 노란 제목 하나만 두고 가운데에 핸드컷 카드(CardCrop.Hand, 폭 99)를 가로로 나열한다.
        /// 카드 아래 이름·부가 설명 문구 없음. 한 번 클릭=금색 포커스(Selected 테두리 강조),
        /// 같은 카드를 450ms 안에 두 번째 클릭(더블클릭)=그 카드로 확정, 마우스 오버=CardHover
        /// 상세(기존 카드 선택 창과 같음). 건너뛰기는 오른쪽 아래 [넘어간다] 버튼 하나.
        /// 기존 프롬프트 창처럼 보드 보기 토글(눈 버튼)을 달고, 클릭은 Pump 로 기다린다.
        /// </summary>
        private int ShowMultiCardChoice(ChoicePrompt prompt)
        {
            int result = -1;
            _choiceResult = -1;
            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.74), IsHitTestVisible = true };
            // 패널은 MinWidth 없이 내용에 맞춰 커진다(2026-12-31) — 카드 2장이면 카드 2장+패딩만큼만
            // 감싸고, 카드가 늘면 같이 넓어지다 MaxWidth 를 넘으면 WrapPanel 이 줄을 바꾼다(모바일과 같은 원칙).
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 16, 20, 14),
                MaxWidth = 1400,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 28, 0.35)
            };
            var col = new StackPanel();

            // 노란 제목은 "사용할 카드 선택"으로 통일 — 우측 '부스트' 같은 중복 라벨·안내 문구는 두지 않는다.
            var title = Theme.Txt("사용할 카드 선택", 24, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.TextAlignment = TextAlignment.Left;
            title.TextWrapping = TextWrapping.Wrap;
            col.Children.Add(title);

            // 핸드컷 카드 가로 나열 — 이름·설명 없이 카드 그림만(넘치면 줄바꿈).
            var wrap = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            var cardByIndex = new Dictionary<int, CardView>();
            int focused = -1;         // 지금 금색 테두리로 강조된 카드(한 번 클릭=포커스)
            int lastClickIndex = -1;
            long lastClickTick = 0;
            Grid root = null;

            Action<int> finish = idx =>
            {
                result = idx;
                _choiceResult = idx;
                CloseModal(root);
                Release();
            };

            for (int i = 0; i < prompt.Options.Count; i++)
            {
                Choice opt = prompt.Options[i];
                if (opt == null) continue;
                CardDef def = DefOf(opt) ?? InterruptOptionCard(opt);
                if (def == null) continue;
                int idx = i;
                var cv = new CardView(new Card(def), 99, false, true, CardCrop.Hand)
                {
                    Margin = new Thickness(5),
                    OverlayZoom = true,
                    Opacity = opt.Enabled ? 1.0 : 0.45,
                    VerticalAlignment = VerticalAlignment.Center
                };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                    CardHover.InGame = true;
                    CardHover.ShowBoostSection = Game.HasBoostStarEffect(def);
                    if (CardHover.Host != null) CardHover.Host.Show(v.Card, v);
                };
                cv.Unhovered += v =>
                {
                    if (CardHover.Host != null) CardHover.Host.Hide();
                    CardHover.ShowBoostSection = false;
                };
                cv.Clicked += v =>
                {
                    if (!opt.Enabled) return;
                    long now = Environment.TickCount64;
                    // 같은 카드를 450ms 안에 두 번 클릭(더블클릭)하면 그 카드로 확정한다.
                    if (lastClickIndex == idx && now - lastClickTick <= 450)
                    {
                        Audio.Play(SoundKind.CardSnap);
                        finish(idx);
                        return;
                    }
                    // 한 번 클릭 = 금색 포커스(선택 테두리 강조) — 전송하지 않는다.
                    lastClickIndex = idx;
                    lastClickTick = now;
                    if (focused >= 0 && cardByIndex.ContainsKey(focused) && focused != idx)
                        cardByIndex[focused].SetHighlight(HighlightKind.None);
                    focused = idx;
                    v.SetHighlight(HighlightKind.Selected);
                    Audio.Play(SoundKind.CardSnap);
                };
                cardByIndex[idx] = cv;
                wrap.Children.Add(cv);
            }
            col.Children.Add(wrap);

            // 오른쪽 아래 — 건너뛰기 버튼. 선택지 안에 '넘어간다' 같은 거절 선택지가 있으면
            // 그 라벨 그대로(그 선택지 번호를 보냄), 없으면 취소(CancelLabel)를 보낸다.
            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            bool hasSkipOption = false;
            for (int i = 0; i < prompt.Options.Count; i++)
            {
                Choice o = prompt.Options[i];
                if (o == null || !o.Enabled) continue;
                if ((DefOf(o) ?? InterruptOptionCard(o)) != null) continue;
                if (!ChoiceUi.IsSkipChoice(o)) continue;
                hasSkipOption = true;
                int si = i;
                Border sb = Theme.BigButton(o.Label, () => finish(si), Theme.Line);
                sb.MinWidth = 104;
                sb.Margin = new Thickness(4, 0, 0, 0);
                footer.Children.Add(sb);
            }
            if (!hasSkipOption && prompt.Cancelable)
            {
                Border cancel = Theme.BigButton(string.IsNullOrEmpty(prompt.CancelLabel) ? "취소" : prompt.CancelLabel,
                    () => finish(-1), Theme.Line);
                cancel.MinWidth = 104;
                footer.Children.Add(cancel);
            }
            if (footer.Children.Count > 0) col.Children.Add(footer);

            panel.Child = col;
            root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(panel);
            _overlay.Children.Add(root);
            AddPeekToggle(root, panel);
            BringHoverToFront();
            PushModal(root, () =>
            {
                result = -1;
                _choiceResult = -1;
                CloseModal(root);
                Release();
            });

            Audio.Play(SoundKind.Reveal);
            Pump();
            HideCardDetail();
            if (_overlay.Children.Contains(root)) _overlay.Children.Remove(root);
            _esc.RemoveAll(en => en.Layer == root);
            return result;
        }

        /// <summary>
        /// v3.15.5 — 선택지(버튼·카드 테두리)에 마우스를 올리면 그 카드의 상세 미리보기를 띄운다.
        /// 난입 창의 카드 그림은 클릭을 받는 테두리(cell)가 덮고 있고 CardView 자체는 IsHitTestVisible=false 라
        /// CardView.Hovered 가 발동하지 않았다(빌런 단계 난입·반응 창에서 카드 미리보기가 안 뜽 원인).
        /// </summary>
        private void AttachOptionCardHover(FrameworkElement el, CardDef def)
        {
            if (el == null || def == null) return;
            var card = new Card(def);
            el.MouseEnter += (s, e) =>
            {
                CardHover.InGame = true;
                CardHover.ShowBoostSection = Game.HasBoostStarEffect(def);
                ShowCardDetail(card, el);
            };
            el.MouseLeave += (s, e) =>
            {
                HideCardDetail();
                CardHover.ShowBoostSection = false;
            };
        }

        /// <summary>
        /// v1.9.9 — 난입 창 선택지의 카드. 반응 목록은 카드 대신 ReactionOffer(코드·카드)를 들고 있다.
        /// </summary>
        private static CardDef InterruptOptionCard(Choice opt)
        {
            if (opt == null) return null;
            ReactionOffer ro = opt.Tag as ReactionOffer;
            if (ro != null)
            {
                if (ro.Card != null) return ro.Card.Def;
                if (!string.IsNullOrEmpty(ro.Code) && CardDatabase.All.ContainsKey(ro.Code)) return CardDatabase.Get(ro.Code);
                return null;
            }
            return DefOf(opt);
        }

        // ────────────────────────────────────────── 카드 선택 창

        /// <summary>카드 선택 창 — 옵션의 카드를 직접 클릭해 고르고, 마우스오버로 상세를 본다.</summary>
        private int ShowCardChoice(ChoicePrompt prompt)
        {
            int result = -1;
            _choiceResult = -1;
            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.74), IsHitTestVisible = true };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(20),
                MaxWidth = 1500,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 30, 0.35)
            };
            var col = new StackPanel();
            // 효과 출처 — 맨 위에 "카드 이름!"(2026-12-17). 손패 버림은 출처가 없다.
            if (!string.IsNullOrEmpty(prompt.EffectSource) && !prompt.HandCards &&
                (prompt.Title == null || !prompt.Title.Contains(prompt.EffectSource)))
            {
                var fx = Theme.Txt(prompt.EffectSource + "!", 26, Theme.Gold, true);
                fx.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(fx);
            }
            var title = Theme.Txt(string.IsNullOrEmpty(prompt.Title) ? "카드 확인!" : prompt.Title, 26, Theme.Gold, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            col.Children.Add(title);

            // 강제 반응 창은 효과 내용을 함께 보여 준다.
            // 손패 버림 창은 안내문 없이 제목·카드·버튼만(초과 버림만 메시지 있음).
            if (!string.IsNullOrEmpty(prompt.EffectSummary) && !prompt.HandCards)
            {
                var sum = Theme.Txt(prompt.EffectSummary, 15, Theme.Text);
                sum.HorizontalAlignment = HorizontalAlignment.Center;
                sum.TextAlignment = TextAlignment.Center;
                sum.TextWrapping = TextWrapping.Wrap;
                sum.MaxWidth = 900;
                sum.Margin = new Thickness(0, 8, 0, 0);
                col.Children.Add(sum);
            }
            if ((IsForcedReactionPrompt(prompt) || prompt.HandCards || prompt.TabbedCards) && !string.IsNullOrEmpty(prompt.Message))
            {
                var effect = Theme.Txt(prompt.Message, 15, Theme.Text);
                effect.HorizontalAlignment = HorizontalAlignment.Center;
                effect.TextAlignment = TextAlignment.Center;
                effect.TextWrapping = TextWrapping.Wrap;
                effect.MaxWidth = 900;
                effect.Margin = new Thickness(0, 8, 0, 0);
                col.Children.Add(effect);
            }
            // 고를 수 있는 카드가 하나도 없는 확인 창(덱 탐색에서 조건에 맞는 카드가 없을 때 등)은
            // 왜 못 고르는지 안내 문구를 함께 보여 준다 — 카드만 흐리게 뜨면 이유를 알 수 없다.
            else if (!prompt.Options.Any(o => o.Enabled) && !string.IsNullOrEmpty(prompt.Message))
            {
                var note = Theme.Txt(prompt.Message, 15, Theme.Text);
                note.HorizontalAlignment = HorizontalAlignment.Center;
                note.TextAlignment = TextAlignment.Center;
                note.TextWrapping = TextWrapping.Wrap;
                note.MaxWidth = 900;
                note.Margin = new Thickness(0, 8, 0, 0);
                col.Children.Add(note);
            }
            // v1.9.7 — 간접 피해처럼 진행률(`1/3`)이 있는 창은 그 수치를 함께 보여 준다.
            else if (IsProgressText(prompt.Message))
            {
                var prog = Theme.Num(prompt.Message, 18, Theme.Text);
                prog.HorizontalAlignment = HorizontalAlignment.Center;
                prog.TextAlignment = TextAlignment.Center;
                prog.Margin = new Thickness(0, 4, 0, 0);
                col.Children.Add(prog);
            }

            // 다중 선택(손패 버림) — 카드를 토글해 고르고 아래 버튼 한 번으로 확정한다.
            // 고른 카드가 있으면 [버린다], 없으면 [넘기기]. 초과 버림은 최소 장수를 채워야 눌린다.
            var picked = new List<int>();
            var cells = new Dictionary<int, Border>();
            var checks = new Dictionary<int, Border>();
            // 탭 카드 선택(역할 빌딩) — 탭 이름 순서와 지금 탭, 칸별 탭.
            var tabGroups = new List<string>();
            if (prompt.TabbedCards)
                foreach (Choice o in prompt.Options)
                    if (!string.IsNullOrEmpty(o.Group) && !tabGroups.Contains(o.Group)) tabGroups.Add(o.Group);
            string activeTab = tabGroups.Count > 0 ? tabGroups[0] : "";
            // 탭 아래 성향 필터 탭(역할 빌딩 — 브롤러면 공격·보호).
            var subGroups = new List<string>();
            if (prompt.TabbedCards)
                foreach (Choice o in prompt.Options)
                    if (!string.IsNullOrEmpty(o.SubGroup) && !subGroups.Contains(o.SubGroup)) subGroups.Add(o.SubGroup);
            string activeSub = subGroups.Count > 0 ? subGroups[0] : "";
            var cellGroup = new Dictionary<int, string>();
            var cellSub = new Dictionary<int, string>();
            var tabButtons = new Dictionary<string, Border>();
            var subButtons = new Dictionary<string, Border>();
            Action applyTabFilter = () =>
            {
                foreach (KeyValuePair<int, Border> kv in cells)
                {
                    bool show = true;
                    if (tabGroups.Count > 0)
                        show = cellGroup.TryGetValue(kv.Key, out string cg) && cg == activeTab;
                    if (show && subGroups.Count > 1)
                        show = cellSub.TryGetValue(kv.Key, out string cs) && cs == activeSub;
                    kv.Value.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            Border confirmBtn = null;
            Action refreshPicked = () =>
            {
                foreach (KeyValuePair<int, Border> kv in cells)
                {
                    bool on = picked.Contains(kv.Key);
                    kv.Value.BorderBrush = on ? Theme.Gold : Brushes.Transparent;
                    kv.Value.Background = on ? Theme.Alpha(Theme.Gold, 0.14) : Brushes.Transparent;
                    Border check;
                    // 역할 빌딩(탭 카드 선택)은 체크 배지 없이 테두리·배경 색으로만 표기한다.
                    if (checks.TryGetValue(kv.Key, out check))
                        check.Visibility = on && !prompt.TabbedCards ? Visibility.Visible : Visibility.Collapsed;
                }
                if (confirmBtn != null)
                {
                    var label = confirmBtn.Child as TextBlock;
                    if (label != null)
                        label.Text = picked.Count > 0
                            ? (string.IsNullOrEmpty(prompt.ConfirmLabel) ? "확인" : prompt.ConfirmLabel)
                            : (string.IsNullOrEmpty(prompt.EmptyConfirmLabel)
                                ? (string.IsNullOrEmpty(prompt.ConfirmLabel) ? "확인" : prompt.ConfirmLabel)
                                : prompt.EmptyConfirmLabel);
                    Theme.Enable(confirmBtn, picked.Count >= prompt.MultiMinPick);
                }
                foreach (KeyValuePair<string, Border> kv in tabButtons)
                {
                    var tabLabel = kv.Value.Child as TextBlock;
                    if (tabLabel == null) continue;
                    bool hasPick = picked.Any(idx => idx >= 0 && idx < prompt.Options.Count &&
                                                     prompt.Options[idx].Group == kv.Key);
                    tabLabel.Text = kv.Key;
                    tabLabel.Foreground = hasPick ? Theme.Gold : Theme.Text;
                    kv.Value.Background = kv.Key == activeTab
                        ? Theme.Alpha(Theme.Gold, 0.28)
                        : hasPick ? Theme.Alpha(Theme.Gold, 0.14) : Theme.Alpha(Theme.PanelBg, 0.6);
                    kv.Value.BorderBrush = kv.Key == activeTab || hasPick ? Theme.Gold : Theme.Line;
                }
                foreach (KeyValuePair<string, Border> kv in subButtons)
                {
                    var subLabel = kv.Value.Child as TextBlock;
                    if (subLabel == null) continue;
                    bool hasPick = picked.Any(idx => idx >= 0 && idx < prompt.Options.Count &&
                                                     prompt.Options[idx].Group == activeTab &&
                                                     prompt.Options[idx].SubGroup == kv.Key);
                    subLabel.Text = kv.Key;
                    subLabel.Foreground = hasPick ? Theme.Gold : Theme.Text;
                    kv.Value.Background = kv.Key == activeSub
                        ? Theme.Alpha(Theme.Gold, 0.28)
                        : hasPick ? Theme.Alpha(Theme.Gold, 0.14) : Theme.Alpha(Theme.PanelBg, 0.6);
                    kv.Value.BorderBrush = kv.Key == activeSub || hasPick ? Theme.Gold : Theme.Line;
                }
            };

            if (tabGroups.Count > 1)
            {
                var tabRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 14, 0, 0)
                };
                foreach (string group in tabGroups)
                {
                    string g = group;
                    Border tab = Theme.BigButton(g, () =>
                    {
                        activeTab = g;
                        applyTabFilter();
                        refreshPicked();
                    }, Theme.Line);
                    tab.MinWidth = 150;
                    tab.Margin = new Thickness(4, 0, 4, 0);
                    tabButtons[g] = tab;
                    tabRow.Children.Add(tab);
                }
                col.Children.Add(tabRow);
            }
            if (subGroups.Count > 1)
            {
                var subRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                foreach (string subGroup in subGroups)
                {
                    string sg = subGroup;
                    Border subTab = Theme.BigButton(sg, () =>
                    {
                        activeSub = sg;
                        applyTabFilter();
                        refreshPicked();
                    }, Theme.Line);
                    subTab.MinWidth = 110;
                    subTab.Margin = new Thickness(4, 0, 4, 0);
                    subButtons[sg] = subTab;
                    subRow.Children.Add(subTab);
                }
                col.Children.Add(subRow);
            }

            var wrap = new WrapPanel { Margin = new Thickness(0, 16, 0, 0), MaxWidth = 1440, HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < prompt.Options.Count; i++)
            {
                Choice opt = prompt.Options[i];
                Card card = opt.Tag as Card;
                CardDef def = card != null ? card.Def
                    : (!string.IsNullOrEmpty(opt.CardCode) && CardDatabase.All.ContainsKey(opt.CardCode) ? CardDatabase.Get(opt.CardCode) : null);
                if (def == null) continue;
                int idx = i;
                // 손패 버림은 손패에 있는 카드 모양 그대로 — 손패와 같은 폭(150)·같은 잘라내기(Hand)로
                // 통일한다. 예전에는 동료(체력 있음)만 Hand 라 길고, 나머지 카드는 Tight 라 짧아
                // 같은 창 안에서 카드 크기가 서로 달랐다.
                // 탭 카드 선택(역할 빌딩)은 덱빌딩 풀 타일과 같은 폭 126·Hand 크롭.
                var cv = new CardView(new Card(def),
                    prompt.TabbedCards ? 126 : prompt.HandCards ? 150 : 168, false, true,
                    prompt.TabbedCards || prompt.HandCards ? CardCrop.Hand
                    : def.Hp > 0 || def.Kind == CardType.Minion ? CardCrop.Hand : CardCrop.Tight)
                {
                    Margin = new Thickness(5),
                    OverlayZoom = true,
                    Opacity = opt.Enabled ? 1.0 : 0.45
                };
                cv.Hovered += v =>
                {
                    CardHover.CurrentForm = _game != null ? _game.Form : (Form?)null;
                    CardHover.InGame = true;
                    if (CardHover.Host != null) CardHover.Host.Show(v.Card, v);
                };
                cv.Unhovered += v => { if (CardHover.Host != null) CardHover.Host.Hide(); };
                cv.Clicked += v =>
                {
                    if (!opt.Enabled) return;
                    Audio.Play(SoundKind.CardSnap);   // 카드 선택 클릭(2026-12-29)
                    if (prompt.AllowMulti)
                    {
                        if (picked.Contains(idx)) picked.Remove(idx);
                        else
                        {
                            // 탭마다 최대 장수(역할 빌딩 1장) — 같은 탭에서 새로 고르면 교체된다.
                            if (prompt.GroupPickLimit > 0 && !string.IsNullOrEmpty(opt.Group))
                            {
                                var sameGroup = picked.Where(k => k >= 0 && k < prompt.Options.Count &&
                                                                  prompt.Options[k].Group == opt.Group).ToList();
                                while (sameGroup.Count >= prompt.GroupPickLimit)
                                {
                                    picked.Remove(sameGroup[0]);
                                    sameGroup.RemoveAt(0);
                                }
                            }
                            picked.Add(idx);
                        }
                        refreshPicked();
                        return;
                    }
                    result = idx;
                    _choiceResult = idx;
                    CloseModal((Grid)dim.Parent);
                    Release();
                };
                if (prompt.AllowMulti)
                {
                    var check = new Border
                    {
                        Width = 26,
                        Height = 26,
                        CornerRadius = new CornerRadius(13),
                        Background = Theme.Alpha(Theme.Gold, 0.95),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 6, 6, 0),
                        Visibility = Visibility.Collapsed,
                        IsHitTestVisible = false,
                        Child = Theme.Txt("✓", 15, Theme.Ink, true)
                    };
                    var checkLabel = check.Child as TextBlock;
                    if (checkLabel != null)
                    {
                        checkLabel.HorizontalAlignment = HorizontalAlignment.Center;
                        checkLabel.TextAlignment = TextAlignment.Center;
                    }
                    var body = new Grid();
                    body.Children.Add(cv);
                    body.Children.Add(check);
                    var cell = new Border
                    {
                        BorderBrush = Brushes.Transparent,
                        BorderThickness = new Thickness(3),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(3),
                        Margin = new Thickness(2),
                        Child = body
                    };
                    cells[idx] = cell;
                    checks[idx] = check;
                    cellGroup[idx] = opt.Group ?? "";
                    cellSub[idx] = opt.SubGroup ?? "";
                    if ((tabGroups.Count > 0 && cellGroup[idx] != activeTab) ||
                        (subGroups.Count > 1 && cellSub[idx] != activeSub))
                        cell.Visibility = Visibility.Collapsed;
                    wrap.Children.Add(cell);
                }
                else
                {
                    wrap.Children.Add(cv);
                }
            }
            col.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 780,
                Content = wrap
            });

            if (prompt.AllowMulti)
            {
                confirmBtn = Theme.BigButton(
                    string.IsNullOrEmpty(prompt.EmptyConfirmLabel) ? "넘기기" : prompt.EmptyConfirmLabel, () =>
                {
                    if (picked.Count < prompt.MultiMinPick) return;
                    prompt.MultiPicked.Clear();
                    foreach (int idx in picked) prompt.MultiPicked.Add(idx);
                    prompt.MultiAnswered = true;
                    result = picked.Count > 0 ? picked[0] : -1;
                    _choiceResult = result;
                    CloseModal((Grid)dim.Parent);
                    Release();
                }, Theme.Gold);
                // 탭 카드 선택(역할 빌딩)은 아래 가운데 선택완료 버튼.
                confirmBtn.HorizontalAlignment = prompt.TabbedCards
                    ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                confirmBtn.Margin = new Thickness(0, 14, 0, 0);
                confirmBtn.MinWidth = 180;
                col.Children.Add(confirmBtn);
                refreshPicked();
            }
            else if (ChoiceUi.ShowCancel(prompt))
            {
                Border cancel = Theme.BigButton(string.IsNullOrEmpty(prompt.CancelLabel) ? "취소" : prompt.CancelLabel, () =>
                {
                    result = -1;
                    _choiceResult = -1;
                    CloseModal((Grid)dim.Parent);
                    Release();
                }, Theme.Line);
                cancel.HorizontalAlignment = HorizontalAlignment.Right;
                cancel.Margin = new Thickness(0, 14, 0, 0);
                cancel.MinWidth = 180;
                col.Children.Add(cancel);
            }

            panel.Child = col;
            var root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(panel);
            _overlay.Children.Add(root);
            AddPeekToggle(root, panel);
            PushModal(root, () =>
            {
                result = -1;
                _choiceResult = -1;
                CloseModal(root);
                Release();
            });
            Audio.Play(SoundKind.Reveal);
            Pump();
            CloseModal(root);
            return result;
        }

        // ────────────────────────────────────────── 덱 / 버린 카드 목록

        private void CloseDiscardPile()
        {
            if (_discardLayer == null) return;
            _overlay.Children.Remove(_discardLayer);
            _discardLayer = null;
        }

        /// <summary>덱 (N장) — 고유카드 → 성향 → 공용, 각 그룹 안에서 종류 → 코스트 순.</summary>
        private void OpenDeckPile()
        {
            if (_guestBoardLayer != null)
            {
                // 멀티 보드 — 상대 덱은 비공개, 내 덱도 호스트만 안다(장수만 보여 준다).
                if (_bv == null) return;
                Audio.Play(SoundKind.Click);
                ShowCardPile($"덱 ({_bv.DeckCount}장)", new List<Card>(), false);
                return;
            }
            if (_game == null) return;
            Audio.Play(SoundKind.Click);
            // v2.0 P4 — 보고 있는 플레이어의 덱을 보여 준다.
            InView(() =>
            {
                var cards = _game.Deck.ToList();
                List<Card> sorted = SortDeckForList(cards);
                ShowCardPile($"덱 ({cards.Count}장)", sorted, false);
                return 0;
            });
        }

        /// <summary>버린 카드 (N장) — 카드 목록만. 인보케이션 버린 더미는 아래 칸으로 붙는다(v1.8.6).</summary>
        private void OpenDiscardPileList()
        {
            if (_guestBoardLayer != null)
            {
                if (_bv == null) return;
                Audio.Play(SoundKind.Click);
                var gsections = new List<KeyValuePair<string, List<Card>>>();
                if (_bv.InvocationDiscard.Count > 0)
                    gsections.Add(new KeyValuePair<string, List<Card>>(
                        $"인보케이션 버린 더미 ({_bv.InvocationDiscard.Count}장)",
                        _bv.InvocationDiscard.ToList()));
                ShowCardPile($"버린 카드 ({_bv.DiscardCount}장)", _bv.Discard.ToList(), false, gsections);
                return;
            }
            if (_game == null) return;
            Audio.Play(SoundKind.Click);
            // v2.0 P4 — 보고 있는 플레이어의 버린 더미를 보여 준다.
            InView(() =>
            {
                var sections = new List<KeyValuePair<string, List<Card>>>();
                if (_game.InvocationDiscard.Count > 0)
                    sections.Add(new KeyValuePair<string, List<Card>>(
                        $"인보케이션 버린 더미 ({_game.InvocationDiscard.Count}장)",
                        _game.InvocationDiscard.ToList()));
                ShowCardPile($"버린 카드 ({_game.Discard.Count}장)", _game.Discard.ToList(), true, sections);
                return 0;
            });
        }

        /// <summary>승리 (N장) — 조우 덱 오른쪽 숫자 버튼으로 여는 카드 목록(보기 전용).</summary>
        private void OpenVictoryDisplay()
        {
            if (_guestBoardLayer != null)
            {
                if (_bv == null) return;
                Audio.Play(SoundKind.Click);
                ShowCardPile($"승리 ({_bv.VictoryDisplay.Count}장)", _bv.VictoryDisplay.ToList(), false);
                return;
            }
            if (_game == null) return;
            Audio.Play(SoundKind.Click);
            ShowCardPile($"승리 ({_game.VictoryDisplay.Count}장)", _game.VictoryDisplay.ToList(), false);
        }

        private List<Card> SortDeckForList(List<Card> cards)
        {
            List<string> signature = new List<string>();
            if (_game != null && _game.HeroDeck != null)
            {
                foreach (DeckEntry e in DeckRules.Signature(_game.Setup != null ? _game.Setup.HeroKey : _game.HeroDeck.Key))
                    signature.Add(e.Code);
            }
            HashSet<string> sig = new HashSet<string>(signature);
            return cards
                .OrderBy(c => sig.Contains(c.Def.Code) ? 0 : (c.Def.Faction == Faction.Basic ? 2 : 1))
                .ThenBy(c => TypeOrder(c.Def.Kind))
                .ThenBy(c => c.Def.Cost < 0 ? 99 : c.Def.Cost)
                .ThenBy(c => c.Def.Ko)
                .ToList();
        }

        private static int TypeOrder(CardType kind)
        {
            switch (kind)
            {
                case CardType.Ally: return 0;
                case CardType.Upgrade: return 1;
                case CardType.Support: return 2;
                case CardType.Event: return 3;
                case CardType.Resource: return 4;
                default: return 5;
            }
        }

        /// <summary>카드 목록 창 — 제목 + 카드만. 카드를 누르면 상세(툴팁)만 본다.</summary>
        /// <param name="sections">제목 아래에 덧붙일 칸(예: 인보케이션 버린 더미).</param>
        private void ShowCardPile(string title, List<Card> cards, bool allowPlay,
                                  List<KeyValuePair<string, List<Card>>> sections = null)
        {
            CloseDiscardPile();
            CardHover.Host = _hover;
            var dim = new Border { Background = Theme.Alpha(Colors.Black, 0.74), IsHitTestVisible = true };
            dim.MouseLeftButtonUp += (s, e) => CloseDiscardPile();

            var panel = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.985),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(18),
                Width = 1160,
                MaxHeight = 840,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = Theme.Glow(Theme.Gold, 30, 0.35)
            };
            panel.MouseLeftButtonUp += (s, e) => { e.Handled = true; };

            var outer = new StackPanel();
            var titleText = Theme.Txt(title, 24, Theme.Gold, true);
            titleText.HorizontalAlignment = HorizontalAlignment.Center;   // v1.9.9 — 제목도 가운데
            outer.Children.Add(titleText);

            // v1.9.9 — 카드가 몇 장이든 목록이 창 가운데에 모인다(WrapPanel 이 내용 폭만큼만 차지하게).
            var wrap = new WrapPanel
            {
                Margin = new Thickness(0, 14, 0, 0),
                MaxWidth = 1120,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (Card c in cards)
            {
                Card card = c;
                bool playable = allowPlay && _game.CanPlayFromDiscard(card);
                var cv = new CardView(card, 118, false, true, CardCrop.Hand) { Margin = new Thickness(0, 0, 8, 10) };
                if (playable)
                {
                    cv.SetActionable(true);
                    cv.ToolTip = Theme.Tip(card.Name, "클릭하면 비용을 지불하고 플레이합니다.", Theme.Gold);
                }
                cv.Clicked += v =>
                {
                    if (!playable || !_game.CanPlayFromDiscard(card)) return;
                    Audio.Play(SoundKind.CardSnap);   // 버린 더미 카드 클릭 사용(2026-12-29)
                    CloseDiscardPile();
                    Do(() => _game.PlayFromDiscard(card));
                };
                AttachHover(cv);
                wrap.Children.Add(cv);
            }
            if (cards.Count == 0)
                wrap.Children.Add(Theme.Txt("—", 16, Theme.Dim));

            // v1.8.6 — 인보케이션 버린 더미 같은 추가 칸은 같은 창 아래에 이어서 붙인다.
            var body = new StackPanel();
            body.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = sections != null && sections.Count > 0 ? 380 : 700,
                Content = wrap
            });
            if (sections != null)
            {
                foreach (KeyValuePair<string, List<Card>> sec in sections)
                {
                    if (sec.Value == null || sec.Value.Count == 0) continue;
                    var head = Theme.Txt(sec.Key, 16, Theme.Blue, true);
                    head.Margin = new Thickness(0, 12, 0, 0);
                    head.HorizontalAlignment = HorizontalAlignment.Center;
                    body.Children.Add(head);
                    var secWrap = new WrapPanel
                    {
                        Margin = new Thickness(0, 8, 0, 0),
                        MaxWidth = 1120,
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    foreach (Card c in sec.Value)
                    {
                        var cv = new CardView(c, 118, false, true, CardCrop.Hand) { Margin = new Thickness(0, 0, 8, 10) };
                        AttachHover(cv);
                        secWrap.Children.Add(cv);
                    }
                    body.Children.Add(new ScrollViewer
                    {
                        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                        MaxHeight = 300,
                        Content = secWrap
                    });
                }
            }
            outer.Children.Add(body);

            panel.Child = outer;
            var root = new Grid { IsHitTestVisible = true };
            root.Children.Add(dim);
            root.Children.Add(panel);
            AddPeekToggle(root, panel);
            _overlay.Children.Add(root);
            _discardLayer = root;
        }

        // ────────────────────────────────────────── 공용 카드 한 장

        /// <summary>옵션의 카드 목록을 모달 그리드로 보여 주는 보조(카드 확인).</summary>
        internal static CardDef DefOf(Choice opt)
        {
            Card card = opt != null ? opt.Tag as Card : null;
            if (card != null) return card.Def;
            if (opt != null && !string.IsNullOrEmpty(opt.CardCode) && CardDatabase.All.ContainsKey(opt.CardCode))
                return CardDatabase.Get(opt.CardCode);
            return null;
        }
    }
}
