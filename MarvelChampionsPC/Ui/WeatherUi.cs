using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// v3.13 — 스톰의 날씨 덱 표시. 지금 날씨와 날씨 덱 3장을 한 줄로 보여 준다.
    /// 부가 설명 없이 이름만, 스크롤 없이 고정 높이.
    /// </summary>
    public sealed partial class MainWindow
    {
        private UIElement WeatherStrip()
        {
            var row = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 6, 0, 0),
                Height = 24,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            row.Children.Add(Theme.Pill("날씨", Theme.Dim));
            var inPlay = _game.W64WeatherInPlay;
            string now = inPlay != null && inPlay.Def != null ? inPlay.Def.Code : "";
            foreach (string code in Game.W64WeatherCodes)
            {
                bool active = code == now;
                var pill = Theme.Pill(Game.W64WeatherName(code), active ? Theme.Sky : Theme.Dim);
                if (!active) pill.Opacity = 0.55;
                row.Children.Add(pill);
            }
            int left = _game.W64WeatherDeck != null ? _game.W64WeatherDeck.Count : 0;
            row.Children.Add(Theme.Pill("덱 " + left, Theme.Dim));
            return row;
        }
    }
}
