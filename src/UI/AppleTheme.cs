using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace DewDock.UI
{
    public static class AppleTheme
    {
        public static bool IsLight = false;

        public static SolidColorBrush PanelBg { get { return IsLight ? new SolidColorBrush(Color.FromArgb(238, 245, 247, 252)) : new SolidColorBrush(Color.FromArgb(236, 26, 28, 35)); } }
        public static SolidColorBrush CardBg { get { return IsLight ? new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(142, 44, 48, 60)); } }
        public static SolidColorBrush SegTrackBg { get { return IsLight ? new SolidColorBrush(Color.FromArgb(165, 224, 228, 236)) : new SolidColorBrush(Color.FromArgb(142, 14, 16, 22)); } }
        public static SolidColorBrush HoverBg { get { return IsLight ? new SolidColorBrush(Color.FromArgb(145, 218, 226, 240)) : new SolidColorBrush(Color.FromArgb(182, 62, 68, 84)); } }
        public static SolidColorBrush BorderRim { get { return IsLight ? new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(62, 255, 255, 255)); } }
        public static SolidColorBrush SubtleLine { get { return IsLight ? new SolidColorBrush(Color.FromArgb(30, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)); } }
        public static SolidColorBrush TextPrimary { get { return IsLight ? new SolidColorBrush(Color.FromArgb(240, 22, 26, 34)) : new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)); } }
        public static SolidColorBrush TextSecondary { get { return IsLight ? new SolidColorBrush(Color.FromArgb(170, 72, 82, 98)) : new SolidColorBrush(Color.FromArgb(168, 225, 232, 245)); } }

        public static readonly SolidColorBrush AppleBlue = new SolidColorBrush(Color.FromRgb(10, 132, 255));
        public static readonly SolidColorBrush AppleGreen = new SolidColorBrush(Color.FromRgb(48, 209, 88));
        public static readonly SolidColorBrush AppleRed = new SolidColorBrush(Color.FromRgb(255, 69, 58));
        public static readonly FontFamily FontCN = new FontFamily("Microsoft YaHei UI, Segoe UI");

        public static Border MakeAppleToggle(bool initialState, Action<bool> onChanged)
        {
            bool state = initialState;
            var offBg = IsLight ? new SolidColorBrush(Color.FromArgb(180, 195, 200, 212)) : new SolidColorBrush(Color.FromArgb(120, 120, 125, 140));
            var track = new Border
            {
                Width = 40, Height = 22, CornerRadius = new CornerRadius(11),
                Background = state ? AppleGreen : offBg,
                Cursor = Cursors.Hand, Padding = new Thickness(2)
            };
            var knob = new Ellipse
            {
                Width = 18, Height = 18, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(state ? 18 : 0, 0),
                Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = 0.35, Color = Colors.Black }
            };
            track.Child = knob;
            track.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            track.MouseLeftButtonUp += (s, e) =>
            {
                state = !state;
                track.Background = state ? AppleGreen : offBg;
                ((TranslateTransform)knob.RenderTransform).BeginAnimation(
                    TranslateTransform.XProperty,
                    new DoubleAnimation(state ? 18 : 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                onChanged(state);
                e.Handled = true;
            };
            return track;
        }

        public static Border MakeSegmentedControl<T>(Tuple<string, T>[] options, T current, Action<T> onSelect)
        {
            var outer = new Border
            {
                Background = SegTrackBg, CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2.5), BorderBrush = SubtleLine, BorderThickness = new Thickness(1)
            };
            var grid = new UniformGrid { Rows = 1, Columns = options.Length };
            var pills = new List<Border>();

            Action<int> highlight = (activeIdx) =>
            {
                for (int i = 0; i < pills.Count; i++)
                {
                    bool active = (i == activeIdx);
                    pills[i].Background = active ? AppleBlue : Brushes.Transparent;
                    ((TextBlock)pills[i].Child).Foreground = active ? Brushes.White : TextSecondary;
                    ((TextBlock)pills[i].Child).FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                }
            };

            int initActive = 0;
            for (int i = 0; i < options.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(options[i].Item2, current)) initActive = i;
                int idx = i;
                var val = options[i].Item2;
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(7), Padding = new Thickness(5, 4.5, 5, 4.5), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = options[i].Item1, FontFamily = FontCN, FontSize = 11.5, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                pill.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                pill.MouseLeftButtonUp += (s, e) => { highlight(idx); onSelect(val); e.Handled = true; };
                pills.Add(pill);
                grid.Children.Add(pill);
            }
            highlight(initActive);
            outer.Child = grid;
            return outer;
        }

        public static Border MakeActionRow(string iconGlyph, string label, string shortcut, Action onClick, bool danger = false, bool accent = false)
        {
            var accentBg = IsLight ? new SolidColorBrush(Color.FromArgb(30, 10, 132, 255)) : new SolidColorBrush(Color.FromArgb(48, 10, 132, 255));
            var row = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7.5, 10, 7.5), Margin = new Thickness(0, 1.5, 0, 1.5),
                Background = accent ? accentBg : Brushes.Transparent, Cursor = Cursors.Hand
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var ic = new TextBlock
            {
                Text = iconGlyph, FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Microsoft YaHei UI"), FontSize = 13,
                Foreground = danger ? AppleRed : (accent ? AppleBlue : TextPrimary), VerticalAlignment = VerticalAlignment.Center
            };
            var txt = new TextBlock
            {
                Text = label, FontFamily = FontCN, FontSize = 12.5,
                FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = danger ? AppleRed : TextPrimary, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(ic, 0); Grid.SetColumn(txt, 1);
            g.Children.Add(ic); g.Children.Add(txt);

            if (!string.IsNullOrEmpty(shortcut))
            {
                var sc = new Border
                {
                    Background = IsLight ? new SolidColorBrush(Color.FromArgb(30, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)),
                    CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1.5, 6, 1.5), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = shortcut, FontFamily = new FontFamily("Segoe UI"), FontSize = 10.5, Foreground = TextSecondary }
                };
                Grid.SetColumn(sc, 2);
                g.Children.Add(sc);
            }

            row.Child = g;
            var normalBg = row.Background;
            row.MouseEnter += (s, e) => row.Background = danger ? new SolidColorBrush(Color.FromArgb(42, 255, 69, 58)) : HoverBg;
            row.MouseLeave += (s, e) => row.Background = normalBg;
            row.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            row.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return row;
        }
    }
}
