using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>엔진의 선택지를 띄우는 모달 창(대상 선택 외의 일반 선택).</summary>
    public sealed class ChoiceDialog : Window
    {
        public int Result = -1;

        public ChoiceDialog(Window owner, ChoicePrompt prompt)
        {
            Owner = owner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            SizeToContent = SizeToContent.Height;
            Width = 620;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new Grid { Margin = new Thickness(18) };
            var panel = new Border
            {
                Background = Theme.PanelBg,
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20),
                Effect = Theme.Glow(Theme.Gold, 30, 0.35)
            };
            root.Children.Add(panel);

            var outer = new StackPanel();
            panel.Child = outer;

            // 효과 출처 — 맨 위에 "카드 이름!"과 무슨 일이 일어나는지(2026-12-17).
            if (!string.IsNullOrEmpty(prompt.EffectSource) &&
                (prompt.Title == null || !prompt.Title.Contains(prompt.EffectSource)))
                outer.Children.Add(Theme.Txt(prompt.EffectSource + "!", 20, Theme.Gold, true));
            outer.Children.Add(Theme.Txt(prompt.Title, 20, Theme.Gold, true));
            if (!string.IsNullOrEmpty(prompt.EffectSummary) &&
                (prompt.Message == null || !prompt.Message.Contains(prompt.EffectSummary)))
            {
                var sum = Theme.Txt(prompt.EffectSummary, 14, Theme.Text);
                sum.Margin = new Thickness(0, 8, 0, 0);
                outer.Children.Add(sum);
            }
            if (!string.IsNullOrEmpty(prompt.Message))
            {
                var msg = Theme.Txt(prompt.Message, 14, Theme.Text);
                msg.Margin = new Thickness(0, 8, 0, 0);
                outer.Children.Add(msg);
            }

            var body = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outer.Children.Add(body);

            if (!string.IsNullOrEmpty(prompt.PreviewCode))
            {
                var def = CardDatabase.All.ContainsKey(prompt.PreviewCode) ? CardDatabase.Get(prompt.PreviewCode) : null;
                if (def != null)
                {
                    bool landscape = def.Kind == CardType.MainScheme || def.Kind == CardType.SideScheme || def.Kind == CardType.PlayerSideScheme;
                    // 카드 이름 아래에 전체 효과 설명이 또 나오지 않도록, 효과칸을 잘라낸 컴팩트 카드만 보여 준다.
                    var preview = new CardView(new Card(def), landscape ? 200 : 240, false, true, landscape ? CardCrop.Scheme : CardCrop.Hand)
                    {
                        VerticalAlignment = VerticalAlignment.Top,
                        IsHitTestVisible = false
                    };
                    preview.Margin = new Thickness(0, 0, 16, 0);
                    body.Children.Insert(0, preview);
                    Grid.SetColumn(preview, 0);
                }
            }

            var options = new StackPanel();
            // v3.7 (3-2) — 선택지가 많을 때 창이 화면 밖으로 자라 카드가 잘리던 문제.
            //  선택지 목록만 높이를 묶고(스크롤바 없이 휠/드래그), 카드와 제목은 그대로 둔다.
            var optionsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 520,
                Content = options
            };
            Grid.SetColumn(optionsScroll, 1);
            body.Children.Add(optionsScroll);

            for (int i = 0; i < prompt.Options.Count; i++)
            {
                int index = i;
                Choice opt = prompt.Options[i];
                var label = Theme.Txt((i + 1) + ". " + opt.Label, 14, opt.Enabled ? Theme.Text : Theme.Dim, true);
                var sp = new StackPanel();
                sp.Children.Add(label);
                if (!string.IsNullOrEmpty(opt.Detail))
                {
                    var d = Theme.Txt(opt.Detail, 11, Theme.Dim);
                    d.Margin = new Thickness(18, 1, 0, 0);
                    sp.Children.Add(d);
                }
                var b = new Border
                {
                    Background = Theme.PanelBg2,
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 8),
                    Cursor = opt.Enabled ? Cursors.Hand : Cursors.Arrow,
                    Child = sp,
                    Opacity = opt.Enabled ? 1 : 0.4
                };
                if (!opt.Enabled)
                {
                    b.ToolTip = Theme.Tip("선택할 수 없음", "지금은 이 선택지를 고를 수 없습니다.", Theme.Red);
                }
                b.MouseEnter += (s, e) => { if (opt.Enabled) b.Background = Theme.Alpha(Theme.Gold, 0.22); };
                b.MouseLeave += (s, e) => { if (opt.Enabled) b.Background = Theme.PanelBg2; };
                b.MouseLeftButtonUp += (s, e) =>
                {
                    if (!opt.Enabled) return;
                    Result = index;
                    Close();
                };
                options.Children.Add(b);
            }

            if (ChoiceUi.ShowCancel(prompt))
            {
                var cancel = Theme.BigButton(prompt.CancelLabel, () => { Result = -1; Close(); }, Theme.Line, 17);
                cancel.HorizontalAlignment = HorizontalAlignment.Right;
                cancel.Margin = new Thickness(0, 6, 0, 0);
                outer.Children.Add(cancel);
            }

            MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height * 0.92);
            Content = root;
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && prompt.Cancelable) { Result = -1; Close(); }
                else
                {
                    int n = (int)e.Key - (int)Key.D1;
                    if (n >= 0 && n < prompt.Options.Count && prompt.Options[n].Enabled)
                    {
                        Result = n;
                        Close();
                    }
                }
            };
        }

        public static int Show(Window owner, ChoicePrompt prompt)
        {
            var dlg = new ChoiceDialog(owner, prompt);
            dlg.ShowDialog();
            return dlg.Result;
        }
    }
}
