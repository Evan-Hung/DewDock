using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DewDock.UI
{
    public class DockItemData
    {
        public string Name;
        public string DisplayName;
        public string Label { get { return !string.IsNullOrWhiteSpace(DisplayName) ? DisplayName : Name; } }
        public string FullPath;
        public string SpecialAction;
        public BitmapSource Icon;
    }

    internal class OrderEntry
    {
        public string Name;
        public string Label;
        public BitmapSource Icon;
        public bool Visible;
        public bool IsNew;
    }

    public class OrderManagerWindow : Window
    {
        private readonly List<OrderEntry> _entries;
        private readonly int _firstPageCount;
        private readonly Action<List<string>, HashSet<string>> _onApply;
        private ListBox _listBox;
        private Point _rowDragStart;
        private int _draggedRowIdx = -1;

        public OrderManagerWindow(List<DockItemData> allApps, HashSet<string> hiddenSet, HashSet<string> newSet, int firstPageCount, Action<List<string>, HashSet<string>> onApply)
        {
            _firstPageCount = firstPageCount;
            _onApply = onApply;
            _entries = allApps.Select(a => new OrderEntry
            {
                Name = a.Name,
                Label = a.Label,
                Icon = a.Icon,
                Visible = !hiddenSet.Contains(a.Name),
                IsNew = newSet != null && newSet.Contains(a.Name)
            }).ToList();

            Title = "DewDock · 自定义图标顺序";
            Width = 540;
            Height = 650;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = AppleTheme.FontCN;
            Topmost = true;

            BuildUI();
            RefreshList(0);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        private void BuildUI()
        {
            var outer = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                Padding = new Thickness(18, 14, 18, 16),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Opacity = 0.55, Color = Colors.Black }
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // macOS Traffic-light Draggable Header
            var titleBar = new Grid { Margin = new Thickness(0, 0, 0, 12), Background = Brushes.Transparent };

            var lights = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            var redDot = new Ellipse { Width = 12, Height = 12, Fill = AppleTheme.AppleRed, Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, ToolTip = "关闭窗口 (Esc)" };
            redDot.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            redDot.MouseLeftButtonUp += (s, e) => { Close(); e.Handled = true; };
            lights.Children.Add(redDot);
            lights.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(Color.FromRgb(255, 214, 10)), Margin = new Thickness(0, 0, 8, 0), Opacity = 0.8 });
            lights.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = AppleTheme.AppleGreen, Opacity = 0.8 });
            titleBar.Children.Add(lights);
            titleBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Handled || e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
                DependencyObject cur = e.OriginalSource as DependencyObject;
                while (cur != null && cur != titleBar)
                {
                    if (cur == lights) return;
                    cur = (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D)
                        ? VisualTreeHelper.GetParent(cur)
                        : LogicalTreeHelper.GetParent(cur);
                }
                try { DragMove(); } catch { }
            };

            titleBar.Children.Add(new TextBlock
            {
                Text = "自定义 Dock 图标顺序",
                FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            var tip = new TextBlock
            {
                Text = "前 " + _firstPageCount + " 个勾选软件显示在首屏 · 取消勾选即「仅在启动台显示（从 Dock 隐藏）」· 支持直接上下拖拽排序",
                Foreground = AppleTheme.TextSecondary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 12)
            };
            Grid.SetRow(tip, 1);
            root.Children.Add(tip);

            var mid = new Grid();
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(114) });

            var listBorder = new Border
            {
                Background = AppleTheme.CardBg, CornerRadius = new CornerRadius(12),
                BorderBrush = AppleTheme.SubtleLine, BorderThickness = new Thickness(1), Padding = new Thickness(4)
            };
            _listBox = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = AppleTheme.TextPrimary };
            listBorder.Child = _listBox;
            Grid.SetColumn(listBorder, 0);
            mid.Children.Add(listBorder);

            var btnCol = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            btnCol.Children.Add(MakePillBtn("置顶 (第1位)", () => MoveSelectedTo(0)));
            btnCol.Children.Add(MakePillBtn("上移 ↑", () => MoveSelectedBy(-1)));
            btnCol.Children.Add(MakePillBtn("下移 ↓", () => MoveSelectedBy(+1)));
            btnCol.Children.Add(MakePillBtn("置底", () => MoveSelectedTo(_entries.Count - 1)));
            btnCol.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(4, 8, 4, 12) });
            btnCol.Children.Add(MakePillBtn("全部勾选显示", () => { foreach (var e in _entries) e.Visible = true; RefreshList(_listBox.SelectedIndex); }));
            Grid.SetColumn(btnCol, 1);
            mid.Children.Add(btnCol);

            Grid.SetRow(mid, 2);
            root.Children.Add(mid);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var btnCancel = MakePillBtn("取消", () => Close());
            btnCancel.Width = 88;
            btnCancel.Margin = new Thickness(0, 0, 10, 0);
            var btnSave = MakePillBtn("保存并生效", () =>
            {
                var order = _entries.Select(e => e.Name).ToList();
                var hidden = new HashSet<string>(_entries.Where(e => !e.Visible).Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
                _onApply(order, hidden);
                Close();
            }, accent: true);
            btnSave.Width = 116;
            btnSave.Margin = new Thickness(0);
            footer.Children.Add(btnCancel);
            footer.Children.Add(btnSave);
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            outer.Child = root;
            Content = outer;
        }

        private Border MakePillBtn(string text, Action onClick, bool accent = false)
        {
            var bd = new Border
            {
                Height = 32, CornerRadius = new CornerRadius(9),
                Background = accent ? AppleTheme.AppleBlue : AppleTheme.CardBg,
                BorderBrush = accent ? AppleTheme.AppleBlue : AppleTheme.SubtleLine,
                BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text, FontSize = 12, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = accent ? Brushes.White : AppleTheme.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            bd.MouseEnter += (s, e) => bd.Opacity = 0.85;
            bd.MouseLeave += (s, e) => bd.Opacity = 1.0;
            bd.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return bd;
        }

        private void RefreshList(int selectIdx)
        {
            _listBox.Items.Clear();
            int visibleRank = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (entry.Visible) visibleRank++;
                bool inFirstPage = entry.Visible && visibleRank <= _firstPageCount;

                var rowHost = new Border
                {
                    CornerRadius = new CornerRadius(8), Padding = new Thickness(4, 4, 6, 4),
                    Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(0, 2, 0, 0), AllowDrop = true, Cursor = Cursors.Hand
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new TextBlock { Text = "⋮⋮", FontSize = 12, Foreground = AppleTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 7, 0) });

                var cb = new CheckBox { IsChecked = entry.Visible, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                int capturedIdx = i;
                cb.Click += (s, e) => { _entries[capturedIdx].Visible = (cb.IsChecked == true); RefreshList(capturedIdx); };
                row.Children.Add(cb);

                row.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1.5, 6, 1.5), Margin = new Thickness(0, 0, 8, 0),
                    Background = inFirstPage ? new SolidColorBrush(Color.FromArgb(48, 48, 209, 88)) : new SolidColorBrush(Color.FromArgb(36, 130, 140, 160)),
                    Child = new TextBlock
                    {
                        Text = entry.Visible ? (inFirstPage ? string.Format("首屏 {0:D2}", visibleRank) : string.Format("#{0:D2}", visibleRank)) : "仅启动台",
                        FontSize = 10.5, Width = 46, TextAlignment = TextAlignment.Center,
                        Foreground = inFirstPage ? AppleTheme.AppleGreen : AppleTheme.TextSecondary
                    }
                });

                var img = new Image { Source = entry.Icon, Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                row.Children.Add(img);

                row.Children.Add(new TextBlock
                {
                    Text = entry.Label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = entry.Visible ? AppleTheme.TextPrimary : AppleTheme.TextSecondary
                });

                if (entry.IsNew)
                {
                    row.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(8, 0, 0, 0),
                        Background = AppleTheme.AppleBlue, VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock { Text = "NEW", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                    });
                }

                rowHost.Child = row;
                rowHost.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    if (e.OriginalSource is CheckBox) return;
                    _rowDragStart = e.GetPosition(_listBox);
                    _draggedRowIdx = capturedIdx;
                };
                rowHost.PreviewMouseMove += (s, e) =>
                {
                    if (e.LeftButton == MouseButtonState.Pressed && _draggedRowIdx == capturedIdx)
                    {
                        if (Math.Abs(e.GetPosition(_listBox).Y - _rowDragStart.Y) > 7)
                        {
                            DragDrop.DoDragDrop(rowHost, new DataObject("DewOrderRowIdx", capturedIdx), DragDropEffects.Move);
                            _draggedRowIdx = -1;
                        }
                    }
                };
                rowHost.DragEnter += (s, e) =>
                {
                    if (e.Data.GetDataPresent("DewOrderRowIdx"))
                    {
                        rowHost.BorderBrush = AppleTheme.AppleBlue;
                        rowHost.Background = new SolidColorBrush(Color.FromArgb(40, 10, 132, 255));
                        e.Effects = DragDropEffects.Move;
                        e.Handled = true;
                    }
                };
                rowHost.DragLeave += (s, e) => { rowHost.BorderBrush = Brushes.Transparent; rowHost.Background = Brushes.Transparent; };
                rowHost.Drop += (s, e) =>
                {
                    rowHost.BorderBrush = Brushes.Transparent; rowHost.Background = Brushes.Transparent;
                    if (e.Data.GetDataPresent("DewOrderRowIdx"))
                    {
                        int srcIdx = (int)e.Data.GetData("DewOrderRowIdx");
                        if (srcIdx >= 0 && srcIdx < _entries.Count && srcIdx != capturedIdx)
                        {
                            var moved = _entries[srcIdx];
                            _entries.RemoveAt(srcIdx);
                            _entries.Insert(capturedIdx, moved);
                            RefreshList(capturedIdx);
                        }
                        e.Handled = true;
                    }
                };
                _listBox.Items.Add(rowHost);
            }

            if (selectIdx >= 0 && selectIdx < _listBox.Items.Count)
            {
                _listBox.SelectedIndex = selectIdx;
                _listBox.ScrollIntoView(_listBox.SelectedItem);
            }
        }

        private void MoveSelectedBy(int delta)
        {
            int idx = _listBox.SelectedIndex;
            int next = idx + delta;
            if (idx < 0 || next < 0 || next >= _entries.Count) return;
            var item = _entries[idx];
            _entries.RemoveAt(idx);
            _entries.Insert(next, item);
            RefreshList(next);
        }

        private void MoveSelectedTo(int target)
        {
            int idx = _listBox.SelectedIndex;
            if (idx < 0 || target < 0 || target >= _entries.Count || idx == target) return;
            var item = _entries[idx];
            _entries.RemoveAt(idx);
            _entries.Insert(target, item);
            RefreshList(target);
        }
    }
}
