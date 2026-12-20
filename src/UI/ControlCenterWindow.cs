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
            FontFamily = AppleTheme.FontCN;
            AppleTheme.ApplySoftTypography(this);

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
            double w = ActualWidth > 10 ? ActualWidth : 376;
            double h = ActualHeight > 10 ? ActualHeight : 660;
            Left = Math.Max(16, Math.Min(sw - w - 16, dockRightX - w + 10));
            Top = Math.Max(20, Math.Min(sh - h - 20, dockTopY - h - 8));
        }

        private void BuildUI()
        {
            // Google Material You (Chrome M3 Expressive) dedicated clean panel layout
            if (AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou")
            {
                BuildMaterialYouUI();
                return;
            }

            var outer = new Border
            {
                Width = 384,
                CornerRadius = new CornerRadius(20),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1.1),
                Margin = new Thickness(14),
                Padding = new Thickness(14, 12, 14, 14),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Opacity = AppleTheme.IsLight ? 0.24 : 0.50, Color = Colors.Black }
            };

            var stack = new StackPanel();

            // Header
            var header = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = AppleTheme.Accent, Margin = new Thickness(0, 1, 8, 0) });
            titleStack.Children.Add(new TextBlock
            {
                Text = "DewDock 控制中心", FontFamily = AppleTheme.FontCN,
                FontSize = 14.2, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary
            });
            Grid.SetColumn(titleStack, 0);
            header.Children.Add(titleStack);

            var closeBtn = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = AppleTheme.IsLight ? new SolidColorBrush(Color.FromArgb(24, 24, 30, 44)) : new SolidColorBrush(Color.FromArgb(56, 175, 182, 200)),
                Cursor = Cursors.Hand, ToolTip = "关闭控制中心 (Esc)",
                Child = new TextBlock { Text = "✕", FontSize = 11.8, Foreground = AppleTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseEnter += (s, e) => { closeBtn.Background = AppleTheme.AppleRed; ((TextBlock)closeBtn.Child).Foreground = Brushes.White; };
            closeBtn.MouseLeave += (s, e) => { closeBtn.Background = AppleTheme.IsLight ? new SolidColorBrush(Color.FromArgb(24, 24, 30, 44)) : new SolidColorBrush(Color.FromArgb(56, 175, 182, 200)); ((TextBlock)closeBtn.Child).Foreground = AppleTheme.TextPrimary; };
            closeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            closeBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            Grid.SetColumn(closeBtn, 1);
            header.Children.Add(closeBtn);
            stack.Children.Add(header);

            // Card 0: All 7 UI Styles (Chrome circular swatches!) + All 3 Fonts
            var cardStyle = MakeCard();
            var cs = new StackPanel();
            cs.Children.Add(MakeLabel("界面风格"));
            cs.Children.Add(AppleTheme.MakeThemeSwatchRow(AppleTheme.CurrentStyle, v => { _dock.SetUiStyle(v); SafeClose(); _dock.ToggleControlCenter(); }));

            cs.Children.Add(MakeLabel("字体风格", topMargin: 8));
            cs.Children.Add(AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("柔和", "Soft"),
                Tuple.Create("圆润", "Rounded"),
                Tuple.Create("雅黑", "Classic")
            }, AppleTheme.FontPreset ?? "Soft", v => { _dock.SetFontPreset(v); SafeClose(); _dock.ToggleControlCenter(); }));
            cardStyle.Child = cs;
            stack.Children.Add(cardStyle);

            // Card 1: Dock Geometry & Sliders
            var card1 = MakeCard();
            var c1 = new StackPanel();
            var hHeader = new Grid { Margin = new Thickness(2, 0, 2, 4) };
            hHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hValText = new TextBlock { Text = ((int)Math.Round(_dock.Config.BottomOffset)) + " px", FontFamily = AppleTheme.FontCN, FontSize = 11.4, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.AccentText };
            hHeader.Children.Add(new TextBlock { Text = "悬空高度", FontFamily = AppleTheme.FontCN, FontSize = 11.4, Foreground = AppleTheme.TextSecondary });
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

            c1.Children.Add(MakeLabel("图标大小与数量", topMargin: 8));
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

            var sHeader = new Grid { Margin = new Thickness(2, 9, 2, 3) };
            sHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            double curSens = Math.Max(0.25, Math.Min(2.50, _dock.Config.ScrollBarSensitivity));
            var sValText = new TextBlock { Text = curSens.ToString("F2") + "x", FontFamily = AppleTheme.FontCN, FontSize = 11.4, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.AccentText };
            sHeader.Children.Add(new TextBlock { Text = "滚动灵敏度", FontFamily = AppleTheme.FontCN, FontSize = 11.4, Foreground = AppleTheme.TextSecondary });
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

            // Card 2: Clock
            var cardClock = MakeCard();
            var cc = new StackPanel();
            cc.Children.Add(MakeToggleRow("桌面时钟", _dock.Config.ShowClock, v => _dock.SetShowClock(v)));
            cc.Children.Add(MakeDivider());
            cc.Children.Add(MakeLabel("字重与语言", topMargin: 4));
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
            cc.Children.Add(MakeToggleRow("锁定时钟", _dock.Config.ClockLocked, v => _dock.SetClockLocked(v), topPad: 6));
            cc.Children.Add(MakeDivider());
            cc.Children.Add(AppleTheme.MakeActionRow("⌖", "时钟居中", "", () => _dock.ResetClockPosition()));
            cardClock.Child = cc;
            stack.Children.Add(cardClock);

            // Card 3: Toggles
            var card2 = MakeCard(padV: 6);
            var c2 = new StackPanel();
            c2.Children.Add(MakeToggleRow("点击切回已有窗口", _dock.Config.FocusRunningApp, v => _dock.SetFocusRunningApp(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("自由拖动 Dock", _dock.Config.AllowFreeDrag, v => _dock.SetAllowFreeDrag(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("开机自启", _dock.IsAutoStartEnabled(), v => _dock.SetAutoStart(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("仅显示首屏", _dock.Config.FrequentOnly, v => _dock.SetFrequentOnly(v)));
            c2.Children.Add(MakeDivider());
            c2.Children.Add(MakeToggleRow("玻璃底座", _dock.Config.ShowBackdropPill, v => _dock.SetBackdropPill(v)));
            card2.Child = c2;
            stack.Children.Add(card2);

            // Card 4: Actions
            var card3 = MakeCard(padH: 5, padV: 5);
            var c3 = new StackPanel();
            int newCnt = _dock.NewAppCount;
            string orderTitle = (newCnt > 0) ? ("图标排序 · " + newCnt + " 项待整理") : "图标排序与隐藏";
            c3.Children.Add(AppleTheme.MakeActionRow("⊞", "应用启动台", "Alt+Shift+L", () => { SafeClose(); _dock.ToggleLaunchpad(); }, accent: true));
            c3.Children.Add(AppleTheme.MakeActionRow("✦", "一键清屏", "Alt+Shift+C", () => { SafeClose(); _dock.ToggleZenClearScreen(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("★", orderTitle, "", () => { SafeClose(); _dock.OpenOrderManager(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("↻", "刷新图标", "", () => { SafeClose(); _dock.RefreshDesktopApps(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("⌖", "Dock 居中", "", () => _dock.ResetHorizontalCenter()));
            c3.Children.Add(AppleTheme.MakeActionRow("⊞", "桌面原图标", "", () => { SafeClose(); _dock.ToggleDesktopIcons(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("👁", "隐藏 Dock", "Alt+Shift+H", () => { SafeClose(); _dock.ToggleDockVisibilityOnly(); }));
            c3.Children.Add(AppleTheme.MakeActionRow("↩", "切回原桌面", "Alt+Shift+D", () => { SafeClose(); _dock.ToggleMinimalVsOriginalMode(); }, accent: true));
            c3.Children.Add(MakeDivider());
            c3.Children.Add(AppleTheme.MakeActionRow("✕", "关闭面板", "Esc", () => SafeClose()));
            c3.Children.Add(AppleTheme.MakeActionRow("⏻", "退出程序", "", () => { SafeClose(); _dock.ShutdownCompletely(); }, danger: true));
            card3.Child = c3;
            stack.Children.Add(card3);

            stack.Children.Add(new TextBlock
            {
                Text = "Alt+Shift+C 清屏 · L 启动台 · D 原桌面",
                FontFamily = AppleTheme.FontCN, FontSize = 10, Foreground = AppleTheme.TextSecondary,
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 4, 0)
            });

            var sv = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(540, SystemParameters.PrimaryScreenHeight - 100)
            };
            AppleTheme.ApplyThinScrollbar(sv);
            outer.Child = sv;
            Content = outer;
        }

        private void BuildMaterialYouUI()
        {
            var lavenderBg = new SolidColorBrush(Color.FromRgb(233, 224, 252));
            var tonalCard = new SolidColorBrush(Color.FromRgb(242, 239, 248));
            var outlinePen = new SolidColorBrush(Color.FromRgb(210, 198, 244));
            var ink = new SolidColorBrush(Color.FromRgb(31, 28, 42));
            var muted = new SolidColorBrush(Color.FromRgb(94, 88, 118));
            var violet = new SolidColorBrush(Color.FromRgb(102, 74, 212));

            var outer = new Border
            {
                Width = 380, CornerRadius = new CornerRadius(22),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(228, 224, 240)), BorderThickness = new Thickness(1),
                Margin = new Thickness(14), Padding = new Thickness(16, 14, 16, 12),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Opacity = 0.16, Color = Color.FromRgb(40, 30, 75) }
            };

            var stack = new StackPanel();

            // Top Chrome-style soft lavender banner pill
            var banner = new Border
            {
                CornerRadius = new CornerRadius(14), Background = lavenderBg,
                Padding = new Thickness(12, 9, 8, 9), Margin = new Thickness(0, 0, 0, 12)
            };
            var bg = new Grid();
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dot = new Ellipse { Width = 10, Height = 10, Fill = violet, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            var bt = new TextBlock { Text = "DewDock 控制中心", FontFamily = AppleTheme.FontCN, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
            var xBtn = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(24, 48, 34, 96)),
                Child = new TextBlock { Text = "✕", FontSize = 10.5, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            xBtn.MouseEnter += (s, e) => { xBtn.Background = AppleTheme.AppleRed; ((TextBlock)xBtn.Child).Foreground = Brushes.White; };
            xBtn.MouseLeave += (s, e) => { xBtn.Background = new SolidColorBrush(Color.FromArgb(24, 48, 34, 96)); ((TextBlock)xBtn.Child).Foreground = ink; };
            xBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            xBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            Grid.SetColumn(dot, 0); Grid.SetColumn(bt, 1); Grid.SetColumn(xBtn, 2);
            bg.Children.Add(dot); bg.Children.Add(bt); bg.Children.Add(xBtn);
            banner.Child = bg;
            stack.Children.Add(banner);

            // 3-Column Outlined Quick Action Tiles (Chrome's signature New Tab / Window / Incognito row!)
            var tileRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Func<string, string, Action, Border> makeQuickTile = (glyph, lbl, act) =>
            {
                var t = new Border
                {
                    CornerRadius = new CornerRadius(14), Background = Brushes.White,
                    BorderBrush = outlinePen, BorderThickness = new Thickness(1.2),
                    Padding = new Thickness(6, 10, 6, 9), Cursor = Cursors.Hand
                };
                var ts = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                ts.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Noto Sans SC"), FontSize = 15.5, Foreground = violet, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
                ts.Children.Add(new TextBlock { Text = lbl, FontFamily = AppleTheme.FontCN, FontSize = 11.4, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center });
                t.Child = ts;
                t.MouseEnter += (s, e) => t.Background = tonalCard;
                t.MouseLeave += (s, e) => t.Background = Brushes.White;
                t.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                t.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
                return t;
            };
            var qt1 = makeQuickTile("⊞", "启动台", () => { SafeClose(); _dock.ToggleLaunchpad(); });
            var qt2 = makeQuickTile("✦", "清屏", () => { SafeClose(); _dock.ToggleZenClearScreen(); });
            var qt3 = makeQuickTile("↩", "原桌面", () => { SafeClose(); _dock.ToggleMinimalVsOriginalMode(); });
            Grid.SetColumn(qt1, 0); Grid.SetColumn(qt2, 2); Grid.SetColumn(qt3, 4);
            tileRow.Children.Add(qt1); tileRow.Children.Add(qt2); tileRow.Children.Add(qt3);
            stack.Children.Add(tileRow);

            // Bare section header helper (authentic Chrome M3 style)
            Func<string, double, TextBlock> secHdr = (txt, top) => new TextBlock
            {
                Text = txt, FontFamily = AppleTheme.FontCN, FontSize = 12.2, FontWeight = FontWeights.SemiBold,
                Foreground = ink, Margin = new Thickness(4, top, 4, 6)
            };
            Func<double, Border> tonalBox = (padV) => new Border
            {
                Background = tonalCard, CornerRadius = new CornerRadius(15),
                Padding = new Thickness(12, padV, 12, padV), Margin = new Thickness(0, 0, 0, 4)
            };

            // Section 1: 外观（Chrome 标志性三色圆饼主题色块）
            stack.Children.Add(secHdr("外观", 0));
            var cStyle = tonalBox(9);
            var cs = new StackPanel();
            cs.Children.Add(AppleTheme.MakeThemeSwatchRow(AppleTheme.CurrentStyle, v => { _dock.SetUiStyle(v); SafeClose(); _dock.ToggleControlCenter(); }));
            var fontRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var fLbl = new TextBlock { Text = "字体", FontFamily = AppleTheme.FontCN, FontSize = 12, Foreground = muted, VerticalAlignment = VerticalAlignment.Center };
            var fSeg = AppleTheme.MakeSegmentedControl(new[] {
                Tuple.Create("柔和", "Soft"), Tuple.Create("圆润", "Rounded"), Tuple.Create("雅黑", "Classic")
            }, AppleTheme.FontPreset ?? "Soft", v => { _dock.SetFontPreset(v); SafeClose(); _dock.ToggleControlCenter(); });
            Grid.SetColumn(fLbl, 0); Grid.SetColumn(fSeg, 2);
            fontRow.Children.Add(fLbl); fontRow.Children.Add(fSeg);
            cs.Children.Add(fontRow);
            cStyle.Child = cs;
            stack.Children.Add(cStyle);

            // Section 2: Dock (Chrome zoom-style "- 78 +" inline steppers!)
            stack.Children.Add(secHdr("Dock", 10));
            Func<string, string, Func<string>, Func<string>, Grid> makeStepperRow = (label, initVal, onMinus, onPlus) =>
            {
                var r = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var lb = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 12.2, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
                var valTb = new TextBlock { Text = initVal, FontFamily = AppleTheme.FontCN, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Func<string, Action, Border> circ = (sym, onClick) =>
                {
                    var b = new Border
                    {
                        Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                        Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(220, 214, 236)), BorderThickness = new Thickness(1),
                        Cursor = Cursors.Hand,
                        Child = new TextBlock { Text = sym, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) }
                    };
                    b.MouseEnter += (s, e) => b.Background = lavenderBg;
                    b.MouseLeave += (s, e) => b.Background = Brushes.White;
                    b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                    b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
                    return b;
                };
                var bm = circ("−", () => { valTb.Text = onMinus(); });
                var bp = circ("+", () => { valTb.Text = onPlus(); });
                Grid.SetColumn(lb, 0); Grid.SetColumn(bm, 1); Grid.SetColumn(valTb, 2); Grid.SetColumn(bp, 3);
                r.Children.Add(lb); r.Children.Add(bm); r.Children.Add(valTb); r.Children.Add(bp);
                return r;
            };

            var cDock = tonalBox(8);
            var ds = new StackPanel();
            ds.Children.Add(makeStepperRow("悬空高度", ((int)Math.Round(_dock.Config.BottomOffset)) + " px",
                () => { double nv = Math.Max(12, Math.Round(_dock.Config.BottomOffset) - 10); _dock.SetBottomOffset(nv, true); return ((int)nv) + " px"; },
                () => { double nv = Math.Min(360, Math.Round(_dock.Config.BottomOffset) + 10); _dock.SetBottomOffset(nv, true); return ((int)nv) + " px"; }));
            ds.Children.Add(new Border { Height = 4 });
            ds.Children.Add(makeStepperRow("滚动灵敏度", _dock.Config.ScrollBarSensitivity.ToString("F2") + "x",
                () => { double nv = Math.Max(0.25, Math.Round(_dock.Config.ScrollBarSensitivity - 0.15, 2)); _dock.SetScrollBarSensitivity(nv, true); return nv.ToString("F2") + "x"; },
                () => { double nv = Math.Min(2.50, Math.Round(_dock.Config.ScrollBarSensitivity + 0.15, 2)); _dock.SetScrollBarSensitivity(nv, true); return nv.ToString("F2") + "x"; }));
            var scRow = new Grid { Margin = new Thickness(0, 8, 0, 2) };
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            double curS = _dock.Config.IconSize;
            var segSize = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("44", 44.0), Tuple.Create("52", 52.0), Tuple.Create("60", 60.0) }, (curS < 48 ? 44.0 : (curS < 56 ? 52.0 : 60.0)), v => _dock.SetIconSize(v));
            var segCnt = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("10", 10), Tuple.Create("12", 12), Tuple.Create("14", 14), Tuple.Create("16", 16) }, _dock.Config.VisibleCount, v => _dock.SetVisibleCount(v));
            Grid.SetColumn(segSize, 0); Grid.SetColumn(segCnt, 2);
            scRow.Children.Add(segSize); scRow.Children.Add(segCnt);
            ds.Children.Add(scRow);
            cDock.Child = ds;
            stack.Children.Add(cDock);

            // Section 3: 桌面时钟
            stack.Children.Add(secHdr("桌面时钟", 10));
            var cClk = tonalBox(7);
            var ck = new StackPanel();
            ck.Children.Add(MakeToggleRow("显示时钟", _dock.Config.ShowClock, v => _dock.SetShowClock(v), topPad: 2));
            ck.Children.Add(MakeToggleRow("锁定时钟", _dock.Config.ClockLocked, v => _dock.SetClockLocked(v), topPad: 3));
            var cg = new Grid { Margin = new Thickness(0, 5, 0, 3) };
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sw = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("极细", "Light"), Tuple.Create("常规", "Regular"), Tuple.Create("加粗", "Bold") }, _dock.Config.ClockWeight, v => _dock.SetClockWeight(v));
            var sl = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("英文", "EN"), Tuple.Create("中文", "ZH") }, _dock.Config.ClockDateLocale, v => _dock.SetClockLocale(v));
            Grid.SetColumn(sw, 0); Grid.SetColumn(sl, 2);
            cg.Children.Add(sw); cg.Children.Add(sl);
            ck.Children.Add(cg);
            cClk.Child = ck;
            stack.Children.Add(cClk);

            // Section 4: 选项与工具
            stack.Children.Add(secHdr("工具与选项", 10));
            var cOpt = tonalBox(6);
            var op = new StackPanel();
            op.Children.Add(MakeToggleRow("点击切回窗口", _dock.Config.FocusRunningApp, v => _dock.SetFocusRunningApp(v), topPad: 2));
            op.Children.Add(MakeToggleRow("自由拖动 Dock", _dock.Config.AllowFreeDrag, v => _dock.SetAllowFreeDrag(v), topPad: 2));
            op.Children.Add(MakeToggleRow("开机自启", _dock.IsAutoStartEnabled(), v => _dock.SetAutoStart(v), topPad: 2));
            op.Children.Add(MakeToggleRow("仅显示首屏", _dock.Config.FrequentOnly, v => _dock.SetFrequentOnly(v), topPad: 2));
            op.Children.Add(MakeToggleRow("玻璃底座", _dock.Config.ShowBackdropPill, v => _dock.SetBackdropPill(v), topPad: 2));
            cOpt.Child = op;
            stack.Children.Add(cOpt);

            // Section 5: 快捷行
            var cAct = tonalBox(4);
            var ac = new StackPanel();
            int newCnt = _dock.NewAppCount;
            string orderTitle = (newCnt > 0) ? ("图标排序 · " + newCnt + " 项") : "图标排序与隐藏";
            ac.Children.Add(AppleTheme.MakeActionRow("★", orderTitle, "›", () => { SafeClose(); _dock.OpenOrderManager(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("⌖", "Dock 与时钟居中", "", () => { _dock.ResetHorizontalCenter(); _dock.ResetClockPosition(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("⊞", "桌面原图标", "", () => { SafeClose(); _dock.ToggleDesktopIcons(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("👁", "隐藏 Dock", "Alt+Shift+H", () => { SafeClose(); _dock.ToggleDockVisibilityOnly(); }));
            cAct.Child = ac;
            stack.Children.Add(cAct);

            // Bottom flat Chrome-style footer (退出 | 刷新 | 启动台)
            var footer = new Grid { Margin = new Thickness(4, 10, 4, 2) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Func<string, string, Brush, Action, Border> footBtn = (ic, txt, fg, act) =>
            {
                var fb = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 5, 8, 5), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                var fs = new StackPanel { Orientation = Orientation.Horizontal };
                fs.Children.Add(new TextBlock { Text = ic, FontSize = 12, Foreground = fg, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
                fs.Children.Add(new TextBlock { Text = txt, FontFamily = AppleTheme.FontCN, FontSize = 11.8, Foreground = fg, VerticalAlignment = VerticalAlignment.Center });
                fb.Child = fs;
                fb.MouseEnter += (s, e) => fb.Background = tonalCard;
                fb.MouseLeave += (s, e) => fb.Background = Brushes.Transparent;
                fb.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                fb.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
                return fb;
            };
            var fExit = footBtn("⏻", "退出", AppleTheme.AppleRed, () => { SafeClose(); _dock.ShutdownCompletely(); });
            var fRef = footBtn("↻", "刷新", muted, () => { SafeClose(); _dock.RefreshDesktopApps(); });
            fRef.Margin = new Thickness(10, 0, 0, 0);
            var fLp = footBtn("⊞", "启动台 ›", violet, () => { SafeClose(); _dock.ToggleLaunchpad(); });
            Grid.SetColumn(fExit, 0); Grid.SetColumn(fRef, 1); Grid.SetColumn(fLp, 3);
            footer.Children.Add(fExit); footer.Children.Add(fRef); footer.Children.Add(fLp);
            stack.Children.Add(footer);

            var sv = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(540, SystemParameters.PrimaryScreenHeight - 90)
            };
            AppleTheme.ApplyThinScrollbar(sv);
            outer.Child = sv;
            Content = outer;
        }

        private Border MakeCard(double padH = 11, double padV = 9)
        {
            return new Border
            {
                Background = AppleTheme.CardBg, CornerRadius = new CornerRadius(14),
                Padding = new Thickness(padH, padV, padH, padV),
                BorderBrush = AppleTheme.CardBorderForSection("COMMON", 0), BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private TextBlock MakeLabel(string text, double topMargin = 0)
        {
            return new TextBlock { Text = text, FontFamily = AppleTheme.FontCN, FontSize = 11.4, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(2, topMargin, 0, 5) };
        }

        private Grid MakeToggleRow(string label, bool initial, Action<bool> onChanged, double topPad = 4)
        {
            var g = new Grid { Margin = new Thickness(0, topPad, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 12.1, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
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
            AppleTheme.ApplySoftTypography(fe);
            fe.Measure(new Size(430, 1280));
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
