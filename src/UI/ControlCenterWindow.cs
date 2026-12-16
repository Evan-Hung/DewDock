using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DewDock.UI
{
    public class ControlCenterWindow : Window
    {
        private readonly DockWindow _dock;
        private bool _closing = false;

        public ControlCenterWindow(DockWindow dock)
        {
            _dock = dock;
            Title = "DewDock 控制中心";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;

            BuildUI();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) SafeClose(); };
            Deactivated += (s, e) => SafeClose();
        }

        private void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            try { Close(); } catch { }
        }

        public void PositionAboveDock(double dockRightX, double dockTopY)
        {
            UpdateLayout();
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double w = ActualWidth > 10 ? ActualWidth : 370;
            double h = ActualHeight > 10 ? ActualHeight : 640;
            Left = Math.Max(16, Math.Min(sw - w - 16, dockRightX - w + 10));
            Top = Math.Max(20, Math.Min(sh - h - 20, dockTopY - h - 8));
        }

        private void BuildUI()
        {
            var outer = new Border
            {
                Width = 368,
                CornerRadius = new CornerRadius(18),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                Padding = new Thickness(14, 12, 14, 14),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Opacity = 0.52, Color = Colors.Black }
            };

            var stack = new StackPanel();

            // Header with Brand + Theme pill + Close X
            var header = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = AppleTheme.AppleBlue, Margin = new Thickness(0, 1, 8, 0) });
            titleStack.Children.Add(new TextBlock
            {
                Text = "DewDock 控制中心", FontFamily = AppleTheme.FontCN,
                FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary
            });
            Grid.SetColumn(titleStack, 0);
            header.Children.Add(titleStack);

            var closeBtn = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Color.FromArgb(65, 160, 170, 185)),
                Cursor = Cursors.Hand, ToolTip = "关闭控制中心 (Esc)",
                Child = new TextBlock { Text = "✕", FontSize = 12, Foreground = AppleTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseEnter += (s, e) => { closeBtn.Background = AppleTheme.AppleRed; ((TextBlock)closeBtn.Child).Foreground = Brushes.White; };
            closeBtn.MouseLeave += (s, e) => { closeBtn.Background = new SolidColorBrush(Color.FromArgb(65, 160, 170, 185)); ((TextBlock)closeBtn.Child).Foreground = AppleTheme.TextPrimary; };
            closeBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            Grid.SetColumn(closeBtn, 1);
            header.Children.Add(closeBtn);
            stack.Children.Add(header);

            // Card 1: Dock Geometry & Sliders
            var card1 = MakeCard();
            var c1 = new StackPanel();
            var hHeader = new Grid { Margin = new Thickness(2, 0, 2, 4) };
            hHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hValText = new TextBlock { Text = ((int)Math.Round(_dock.Config.BottomOffset)) + " px", FontFamily = new FontFamily("Segoe UI"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.AppleBlue };
            hHeader.Children.Add(new TextBlock { Text = "Dock 悬空高度（支持滑块微调）", FontFamily = AppleTheme.FontCN, FontSize = 11.5, Foreground = AppleTheme.TextSecondary });
            Grid.SetColumn(hValText, 1); hHeader.Children.Add(hValText);
            c1.Children.Add(hHeader);

            var heightSlider = new Slider { Minimum = 12, Maximum = 360, Value = Math.Max(12, Math.Min(360, _dock.Config.BottomOffset)), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
            bool syncH = false;
            heightSlider.ValueChanged += (s, e) =>
            {
                if (syncH) return;
                hValText.Text = ((int)Math.Round(e.NewValue)) + " px";
                _dock.SetBottomOffset(Math.Round(e.NewValue), false);
            };
            heightSlider.PreviewMouseLeftButtonUp += (s, e) => _dock.SaveConfigPublic();
            c1.Children.Add(heightSlider);

            double curH = _dock.Config.BottomOffset;
            double snapH = (curH < 58) ? 38.0 : (curH < 106 ? 78.0 : (curH < 178 ? 135.0 : 220.0));
            c1.Children.Add(AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("贴底", 38.0), Tuple.Create("标准", 78.0), Tuple.Create("较高", 135.0), Tuple.Create("中下", 220.0)
            }, snapH, v => { syncH = true; heightSlider.Value = v; hValText.Text = ((int)v) + " px"; syncH = false; _dock.SetBottomOffset(v, true); }));

            c1.Children.Add(MakeLabel("图标尺寸 & 首屏数量", topMargin: 8));
            var twoCol = new Grid();
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            double curS = _dock.Config.IconSize;
            var segSize = AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("44", 44.0), Tuple.Create("52", 52.0), Tuple.Create("60", 60.0)
            }, (curS < 48 ? 44.0 : (curS < 56 ? 52.0 : 60.0)), v => _dock.SetIconSize(v));
            var segCnt = AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("10", 10), Tuple.Create("12", 12), Tuple.Create("14", 14), Tuple.Create("16", 16)
            }, _dock.Config.VisibleCount, v => _dock.SetVisibleCount(v));
            Grid.SetColumn(segSize, 0); Grid.SetColumn(segCnt, 2);
            twoCol.Children.Add(segSize); twoCol.Children.Add(segCnt);
            c1.Children.Add(twoCol);

            // Scrollbar Drag Sensitivity Slider + 4 Quick Presets
            var sHeader = new Grid { Margin = new Thickness(2, 9, 2, 3) };
            sHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            double curSens = Math.Max(0.25, Math.Min(2.50, _dock.Config.ScrollBarSensitivity));
            var sValText = new TextBlock { Text = curSens.ToString("F2") + "x", FontFamily = new FontFamily("Segoe UI"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.AppleBlue };
            sHeader.Children.Add(new TextBlock { Text = "滚动条拖动灵敏度", FontFamily = AppleTheme.FontCN, FontSize = 11.5, Foreground = AppleTheme.TextSecondary });
            Grid.SetColumn(sValText, 1); sHeader.Children.Add(sValText);
            c1.Children.Add(sHeader);

            var sensSlider = new Slider { Minimum = 0.25, Maximum = 2.50, SmallChange = 0.05, LargeChange = 0.20, TickFrequency = 0.05, IsSnapToTickEnabled = true, Value = curSens, Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand };
            bool syncS = false;
            sensSlider.ValueChanged += (s, e) =>
            {
                if (syncS) return;
                double nv = Math.Round(e.NewValue, 2);
                sValText.Text = nv.ToString("F2") + "x";
                _dock.SetScrollBarSensitivity(nv, false);
            };
            sensSlider.PreviewMouseLeftButtonUp += (s, e) => _dock.SaveConfigPublic();
            c1.Children.Add(sensSlider);

            double snapS = (curSens < 0.55) ? 0.40 : (curSens < 0.85 ? 0.70 : (curSens < 1.30 ? 1.00 : 1.60));
            c1.Children.Add(AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("精细", 0.40), Tuple.Create("舒适", 0.70), Tuple.Create("标准", 1.00), Tuple.Create("疾速", 1.60)
            }, snapS, v => { syncS = true; sensSlider.Value = v; sValText.Text = v.ToString("F2") + "x"; syncS = false; _dock.SetScrollBarSensitivity(v, true); }));

            card1.Child = c1;
            stack.Children.Add(card1);

            // Card 2: Built-in Native Desktop Clock Controls (Zero Rainmeter!)
            var cardClock = MakeCard();
            var cc = new StackPanel();
            cc.Children.Add(MakeToggleRow("内置桌面大时钟与日期", _dock.Config.ShowClock, v => _dock.SetShowClock(v)));
            cc.Children.Add(MakeDivider());
            cc.Children.Add(MakeLabel("时钟字重 & 日期语言", topMargin: 4));
            var clkGrid = new Grid();
            clkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            clkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            clkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var segWeight = AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("极细", "Light"), Tuple.Create("常规", "Regular"), Tuple.Create("加粗", "Bold")
            }, _dock.Config.ClockWeight, v => _dock.SetClockWeight(v));
            var segLang = AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("英文", "EN"), Tuple.Create("中文", "ZH")
            }, _dock.Config.ClockDateLocale, v => _dock.SetClockLocale(v));
            Grid.SetColumn(segWeight, 0); Grid.SetColumn(segLang, 2);
            clkGrid.Children.Add(segWeight); clkGrid.Children.Add(segLang);
            cc.Children.Add(clkGrid);
            cc.Children.Add(MakeToggleRow("锁定时钟不可拖动（防误触）", _dock.Config.ClockLocked, v => _dock.SetClockLocked(v), topPad: 6));
            cc.Children.Add(MakeDivider());
            cc.Children.Add(AppleTheme.MakeActionRow("⌖", "时钟位置居中复位", "", () => _dock.ResetClockPosition()));
            cardClock.Child = cc;
            stack.Children.Add(cardClock);

            // Card 3: General Apple Toggles (Focus / Drag / AutoStart / Frequent / Backdrop / Theme)
            var card2 = MakeCard(padV: 6);
            var c2 = new StackPanel();
            c2.Children.Add(MakeToggleRow("点击已运行软件切回窗口（Shift 多开）", _dock.Config.FocusRunningApp, v => _dock.SetFocusRunningApp(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("允许直接拖动整个 Dock 位置", _dock.Config.AllowFreeDrag, v => _dock.SetAllowFreeDrag(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("开机自动启动 DewDock", _dock.IsAutoStartEnabled(), v => _dock.SetAutoStart(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("仅显示首屏常用（关闭滚轮）", _dock.Config.FrequentOnly, v => _dock.SetFrequentOnly(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("微磨砂玻璃底座", _dock.Config.ShowBackdropPill, v => _dock.SetBackdropPill(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("浅色苹果玻璃主题（浅 / 深）", AppleTheme.IsLight, v => { _dock.SetLightTheme(v); SafeClose(); _dock.ToggleControlCenter(); }));
            card2.Child = c2;
            stack.Children.Add(card2);

            // Card 4: Order Manager & Quick Controls
            var card3 = MakeCard(padH: 5, padV: 5);
            var c3 = new StackPanel();
            int newCnt = _dock.NewAppCount;
            string orderTitle = (newCnt > 0) ? ("自定义图标顺序（" + newCnt + " 个新软件待排）...") : "自定义图标顺序与隐藏（支持拖拽）...";
            c3.Children.Add(AppleTheme.MakeActionRow("⊞", "打开应用启动台（三分类/拖拽分组）", "Alt+Shift+L", () => { SafeClose(); _dock.ToggleLaunchpad(); }, accent: true));
            c3.Children.Add(AppleTheme.MakeActionRow("✦", "一键清屏 / 原地恢复所有窗口", "Alt+Shift+C", () => { SafeClose(); _dock.ToggleZenClearScreen(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("★", orderTitle, "", () => { SafeClose(); _dock.OpenOrderManager(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("↻", "刷新桌面图标与路径（兼容 OneDrive）", "", () => { SafeClose(); _dock.RefreshDesktopApps(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("⌖", "Dock 水平居中复位", "", () => _dock.ResetHorizontalCenter()));
            c3.Children.Add(AppleTheme.MakeActionRow("⊞", "切换显示 / 隐藏桌面原有图标", "", () => { SafeClose(); _dock.ToggleDesktopIcons(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("👁", "暂时隐藏 Dock（随时快捷键召回）", "Alt+Shift+H", () => { SafeClose(); _dock.ToggleDockVisibilityOnly(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("↩", "一键切换 ⇄ 原始原生桌面", "Alt+Shift+D", () => { SafeClose(); _dock.ToggleMinimalVsOriginalMode(); }, accent: true));
            c3.Children.Add(MakeDivider());
            c3.Children.Add(AppleTheme.MakeActionRow("✕", "关闭此控制面板", "Esc", () => SafeClose()));
            c3.Children.Add(AppleTheme.MakeActionRow("⏻", "彻底退出 DewDock", "", () => { SafeClose(); _dock.ShutdownCompletely(); }, danger: true));
            card3.Child = c3;
            stack.Children.Add(card3);

            stack.Children.Add(new TextBlock
            {
                Text = "快捷键：Alt+Shift+C 清屏 · Alt+Shift+L 启动台 · Alt+Shift+D 切原桌面 · 兼容 Fly Island",
                FontFamily = AppleTheme.FontCN, FontSize = 10, Foreground = AppleTheme.TextSecondary,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 4, 0)
            });

            var sv = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(520, SystemParameters.PrimaryScreenHeight - 100)
            };
            outer.Child = sv;
            Content = outer;
        }

        private Border MakeCard(double padH = 11, double padV = 9)
        {
            return new Border
            {
                Background = AppleTheme.CardBg, CornerRadius = new CornerRadius(13),
                Padding = new Thickness(padH, padV, padH, padV),
                BorderBrush = AppleTheme.SubtleLine, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private TextBlock MakeLabel(string text, double topMargin = 0)
        {
            return new TextBlock { Text = text, FontFamily = AppleTheme.FontCN, FontSize = 11.5, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(2, topMargin, 0, 5) };
        }

        private Grid MakeToggleRow(string label, bool initial, Action<bool> onChanged, double topPad = 4)
        {
            var g = new Grid { Margin = new Thickness(0, topPad, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 12.2, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            var sw = AppleTheme.MakeAppleToggle(initial, onChanged);
            Grid.SetColumn(tb, 0); Grid.SetColumn(sw, 1);
            g.Children.Add(tb); g.Children.Add(sw);
            return g;
        }

        private Rectangle MakeDivider()
        {
            return new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(4, 2, 4, 2) };
        }

        public void RenderStandalonePreview(string outPng)
        {
            var fe = (FrameworkElement)Content;
            Content = null;
            fe.Measure(new Size(420, 1100));
            fe.Arrange(new Rect(0, 0, fe.DesiredSize.Width, fe.DesiredSize.Height));
            fe.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(fe.DesiredSize.Width), (int)Math.Ceiling(fe.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(fe);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(outPng)) enc.Save(fs);
        }
    }
}
