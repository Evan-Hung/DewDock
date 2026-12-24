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
        private bool _suppressDeactivateClose = false;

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

            BuildUnifiedUI();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) SafeClose(); };
            Deactivated += (s, e) => { if (!_suppressDeactivateClose) SafeClose(); };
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
            double w = ActualWidth > 10 ? ActualWidth : 380;
            double h = ActualHeight > 10 ? ActualHeight : 760;
            Left = Math.Max(16, Math.Min(sw - w - 16, dockRightX - w + 10));
            Top = Math.Max(20, Math.Min(sh - h - 20, dockTopY - h - 8));
        }

        // All 7 UI styles share this exact compact, one-screen, zero-scroll layout & size!
        private void BuildUnifiedUI()
        {
            string st = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            bool isLight = AppleTheme.IsLight;
            var ink = AppleTheme.TextPrimary;
            var muted = AppleTheme.TextSecondary;
            var accent = AppleTheme.Accent;
            var accentSoft = AppleTheme.AccentSoftBg;
            var accentFg = AppleTheme.AccentText;
            var cardBg = AppleTheme.CardBg;
            var cardBorder = AppleTheme.CardBorderForSection("COMMON", 0);
            bool noInnerBorders = (st == "MaterialYou");

            Brush tileBg = isLight ? Brushes.White : new SolidColorBrush(Color.FromArgb(88, 38, 42, 62));
            Brush tileBorder = AppleTheme.AccentBorder;
            Brush circBg = isLight ? Brushes.White : new SolidColorBrush(Color.FromArgb(120, 56, 62, 86));
            Brush circBorder = isLight ? new SolidColorBrush(Color.FromArgb(40, 40, 40, 72)) : new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));
            Brush xBg = isLight ? new SolidColorBrush(Color.FromArgb(24, 40, 34, 76)) : new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));

            var outer = new Border
            {
                Width = 380,
                CornerRadius = new CornerRadius(22),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(st == "LiquidGlass" || st == "IrisMist" ? 1.2 : 1.0),
                Margin = new Thickness(14),
                Padding = new Thickness(16, 14, 16, 12),
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 7, Opacity = isLight ? 0.18 : 0.48, Color = Colors.Black }
            };

            var stack = new StackPanel();

            // Top Tinted Banner Pill
            var banner = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = accentSoft,
                BorderBrush = noInnerBorders ? Brushes.Transparent : AppleTheme.SubtleLine,
                BorderThickness = new Thickness(noInnerBorders ? 0 : 1),
                Padding = new Thickness(12, 9, 8, 9),
                Margin = new Thickness(0, 0, 0, 11)
            };
            var bg = new Grid();
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dot = new Ellipse { Width = 10, Height = 10, Fill = accent, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            var bt = new TextBlock { Text = "DewDock 控制中心", FontFamily = AppleTheme.FontCN, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
            var xBtn = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand,
                Background = xBg,
                Child = new TextBlock { Text = "✕", FontSize = 10.5, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            xBtn.MouseEnter += (s, e) => { xBtn.Background = AppleTheme.AppleRed; ((TextBlock)xBtn.Child).Foreground = Brushes.White; };
            xBtn.MouseLeave += (s, e) => { xBtn.Background = xBg; ((TextBlock)xBtn.Child).Foreground = ink; };
            xBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            xBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            Grid.SetColumn(dot, 0); Grid.SetColumn(bt, 1); Grid.SetColumn(xBtn, 2);
            bg.Children.Add(dot); bg.Children.Add(bt); bg.Children.Add(xBtn);
            banner.Child = bg;
            stack.Children.Add(banner);

            // 3-Column Outlined Quick Action Tiles (启动台 / 清屏 / 原桌面)
            var tileRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            tileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Func<string, string, Action, Border> makeQuickTile = (glyph, lbl, act) =>
            {
                var t = new Border
                {
                    CornerRadius = new CornerRadius(14), Background = tileBg,
                    BorderBrush = tileBorder, BorderThickness = new Thickness(1.1),
                    Padding = new Thickness(6, 9, 6, 8), Cursor = Cursors.Hand
                };
                var ts = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                ts.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Noto Sans SC"), FontSize = 15, Foreground = accentFg, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
                ts.Children.Add(new TextBlock { Text = lbl, FontFamily = AppleTheme.FontCN, FontSize = 11.4, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center });
                t.Child = ts;
                t.MouseEnter += (s, e) => t.Background = AppleTheme.HoverBg;
                t.MouseLeave += (s, e) => t.Background = tileBg;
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

            // Bare Section Header + Tonal Box helpers
            Func<string, double, TextBlock> secHdr = (txt, top) => new TextBlock
            {
                Text = txt, FontFamily = AppleTheme.FontCN, FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = ink, Margin = new Thickness(4, top, 4, 5)
            };
            Func<double, Border> tonalBox = (padV) => new Border
            {
                Background = cardBg, CornerRadius = new CornerRadius(15),
                BorderBrush = noInnerBorders ? Brushes.Transparent : cardBorder,
                BorderThickness = new Thickness(noInnerBorders ? 0 : 1),
                Padding = new Thickness(12, padV, 12, padV), Margin = new Thickness(0, 0, 0, 4)
            };

            // Section 1: 外观
            stack.Children.Add(secHdr("外观", 0));
            var cStyle = tonalBox(8);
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

            // Section 2: Dock (Compact Inline Steppers + Size/Count)
            stack.Children.Add(secHdr("Dock", 9));
            Func<string, string, Func<string>, Func<string>, Grid> makeStepperRow = (label, initVal, onMinus, onPlus) =>
            {
                var r = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
                r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var lb = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 12.1, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
                var valTb = new TextBlock { Text = initVal, FontFamily = AppleTheme.FontCN, FontSize = 11.8, FontWeight = FontWeights.SemiBold, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                Func<string, Action, Border> circ = (sym, onClick) =>
                {
                    var b = new Border
                    {
                        Width = 25, Height = 25, CornerRadius = new CornerRadius(12.5),
                        Background = circBg, BorderBrush = circBorder, BorderThickness = new Thickness(1),
                        Cursor = Cursors.Hand,
                        Child = new TextBlock { Text = sym, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) }
                    };
                    b.MouseEnter += (s, e) => b.Background = accentSoft;
                    b.MouseLeave += (s, e) => b.Background = circBg;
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

            var cDock = tonalBox(7);
            var ds = new StackPanel();
            ds.Children.Add(makeStepperRow("悬空高度", ((int)Math.Round(_dock.Config.BottomOffset)) + " px",
                () => { double nv = Math.Max(12, Math.Round(_dock.Config.BottomOffset) - 10); _dock.SetBottomOffset(nv, true); return ((int)nv) + " px"; },
                () => { double nv = Math.Min(360, Math.Round(_dock.Config.BottomOffset) + 10); _dock.SetBottomOffset(nv, true); return ((int)nv) + " px"; }));
            ds.Children.Add(new Border { Height = 3 });
            ds.Children.Add(makeStepperRow("滚动灵敏度", _dock.Config.ScrollBarSensitivity.ToString("F2") + "x",
                () => { double nv = Math.Max(0.25, Math.Round(_dock.Config.ScrollBarSensitivity - 0.15, 2)); _dock.SetScrollBarSensitivity(nv, true); return nv.ToString("F2") + "x"; },
                () => { double nv = Math.Min(2.50, Math.Round(_dock.Config.ScrollBarSensitivity + 0.15, 2)); _dock.SetScrollBarSensitivity(nv, true); return nv.ToString("F2") + "x"; }));
            var scRow = new Grid { Margin = new Thickness(0, 7, 0, 2) };
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            scRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            double curS = _dock.Config.IconSize;
            var segSize = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("44", 44.0), Tuple.Create("52", 52.0), Tuple.Create("60", 60.0) }, (curS < 48 ? 44.0 : (curS < 56 ? 52.0 : 60.0)), v => _dock.SetIconSize(v));
            var segCnt = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("10", 10), Tuple.Create("12", 12), Tuple.Create("14", 14), Tuple.Create("16", 16) }, _dock.Config.VisibleCount, v => _dock.SetVisibleCount(v));
            Grid.SetColumn(segSize, 0); Grid.SetColumn(segCnt, 2);
            scRow.Children.Add(segSize); scRow.Children.Add(segCnt);
            ds.Children.Add(scRow);

            var reflRow = new Grid { Margin = new Thickness(0, 6, 0, 1) };
            reflRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            reflRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            reflRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var reflLbl = new TextBlock { Text = "倒影", FontFamily = AppleTheme.FontCN, FontSize = 12, Foreground = muted, VerticalAlignment = VerticalAlignment.Center };
            string curRefl = string.Equals(_dock.Config.ReflectionStyle, "Soft", StringComparison.OrdinalIgnoreCase) ? "Soft" : "Crisp";
            var segRefl = AppleTheme.MakeSegmentedControl(new[] { Tuple.Create("清晰", "Crisp"), Tuple.Create("虚化", "Soft") }, curRefl, v => _dock.SetReflectionStyle(v));
            Grid.SetColumn(reflLbl, 0); Grid.SetColumn(segRefl, 2);
            reflRow.Children.Add(reflLbl); reflRow.Children.Add(segRefl);
            ds.Children.Add(reflRow);
            cDock.Child = ds;
            stack.Children.Add(cDock);

            // Section 3: 桌面时钟
            stack.Children.Add(secHdr("桌面时钟", 7));
            var cClk = tonalBox(6);
            var ck = new StackPanel();
            var clkToggleGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 3) };
            clkToggleGrid.Children.Add(MakeToggleRow("显示时钟", _dock.Config.ShowClock, v => _dock.SetShowClock(v), topPad: 1));
            var lockClkRow = MakeToggleRow("锁定时钟", _dock.Config.ClockLocked, v => _dock.SetClockLocked(v), topPad: 1);
            lockClkRow.Margin = new Thickness(10, 1, 0, 3);
            clkToggleGrid.Children.Add(lockClkRow);
            ck.Children.Add(clkToggleGrid);
            ck.Children.Add(makeStepperRow("时钟大小", ((int)Math.Round(_dock.Config.ClockFontSize)) + " px",
                () => { double nv = Math.Max(48, Math.Round(_dock.Config.ClockFontSize) - 8); _dock.SetClockFontSize(nv); return ((int)nv) + " px"; },
                () => { double nv = Math.Min(140, Math.Round(_dock.Config.ClockFontSize) + 8); _dock.SetClockFontSize(nv); return ((int)nv) + " px"; }));

            // Clock Color Swatches (White / Black / Curated + Native Custom Color Picker)
            var colorRow = new Grid { Margin = new Thickness(0, 4, 0, 2) };
            colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            colorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var colLbl = new TextBlock { Text = "文字颜色", FontFamily = AppleTheme.FontCN, FontSize = 12.1, Foreground = ink, VerticalAlignment = VerticalAlignment.Center };
            var swatchWrap = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var presets = new[]
            {
                Tuple.Create("#FFFFFF", "纯白"),
                Tuple.Create("#141418", "纯黑"),
                Tuple.Create("#FFE394", "暖金"),
                Tuple.Create("#BDE3FF", "晴蓝"),
                Tuple.Create("#C7F2D4", "翠雾"),
                Tuple.Create("#E0D4FF", "柔紫"),
            };
            string curHex = (string.IsNullOrWhiteSpace(_dock.Config.ClockColor) ? "#FFFFFF" : _dock.Config.ClockColor.Trim()).ToUpperInvariant();
            if (!curHex.StartsWith("#")) curHex = "#" + curHex;
            var swatchRings = new System.Collections.Generic.List<Tuple<string, Border>>();
            Action<string> highlightHex = (activeHex) =>
            {
                bool matchedPreset = false;
                foreach (var pair in swatchRings)
                {
                    if (pair.Item1 == "__CUSTOM__") continue;
                    bool on = string.Equals(pair.Item1, activeHex, StringComparison.OrdinalIgnoreCase);
                    if (on) matchedPreset = true;
                    pair.Item2.BorderBrush = on ? accent : Brushes.Transparent;
                    pair.Item2.BorderThickness = new Thickness(on ? 2.0 : 1.0);
                }
                foreach (var pair in swatchRings)
                {
                    if (pair.Item1 == "__CUSTOM__")
                    {
                        pair.Item2.BorderBrush = matchedPreset ? Brushes.Transparent : accent;
                        pair.Item2.BorderThickness = new Thickness(matchedPreset ? 1.0 : 2.0);
                    }
                }
            };
            foreach (var p in presets)
            {
                string hex = p.Item1;
                Color pc = ClockWindow.ParseClockColor(hex);
                var ring = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(2), Margin = new Thickness(0, 0, 5, 0),
                    Cursor = Cursors.Hand, ToolTip = p.Item2 + " (" + hex + ")",
                    Background = Brushes.Transparent
                };
                var dotFill = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = new SolidColorBrush(pc),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(65, 110, 110, 128)),
                    BorderThickness = new Thickness(0.9)
                };
                ring.Child = dotFill;
                ring.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                ring.MouseLeftButtonUp += (s, e) => { _dock.SetClockColor(hex); highlightHex(hex); e.Handled = true; };
                swatchRings.Add(Tuple.Create(hex, ring));
                swatchWrap.Children.Add(ring);
            }
            var customRing = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                Padding = new Thickness(2), Cursor = Cursors.Hand, ToolTip = "自定义颜色...",
                Background = Brushes.Transparent
            };
            var customBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(1, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(255, 95, 109), 0.0),
                    new GradientStop(Color.FromRgb(255, 195, 113), 0.35),
                    new GradientStop(Color.FromRgb(86, 204, 242), 0.70),
                    new GradientStop(Color.FromRgb(142, 84, 233), 1.0)
                }
            };
            var customInner = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = customBrush,
                Child = new TextBlock { Text = "+", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) }
            };
            customRing.Child = customInner;
            customRing.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            customRing.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                _suppressDeactivateClose = true;
                try
                {
                    using (var dlg = new System.Windows.Forms.ColorDialog())
                    {
                        Color curC = ClockWindow.ParseClockColor(_dock.Config.ClockColor);
                        dlg.Color = System.Drawing.Color.FromArgb(curC.R, curC.G, curC.B);
                        dlg.FullOpen = true;
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            string picked = string.Format("#{0:X2}{1:X2}{2:X2}", dlg.Color.R, dlg.Color.G, dlg.Color.B);
                            _dock.SetClockColor(picked);
                            customInner.Background = new SolidColorBrush(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
                            highlightHex(picked);
                        }
                    }
                }
                catch { }
                finally { _suppressDeactivateClose = false; try { Activate(); } catch { } }
            };
            swatchRings.Add(Tuple.Create("__CUSTOM__", customRing));
            swatchWrap.Children.Add(customRing);
            highlightHex(curHex);

            Grid.SetColumn(colLbl, 0); Grid.SetColumn(swatchWrap, 2);
            colorRow.Children.Add(colLbl); colorRow.Children.Add(swatchWrap);
            ck.Children.Add(colorRow);

            var cg = new Grid { Margin = new Thickness(0, 5, 0, 2) };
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

            // Section 4: 工具与小组件 (2-Column Compact Toggle Chips — Zero Scrollbar)
            stack.Children.Add(secHdr("工具与小组件", 8));
            var cOpt = tonalBox(5);
            var chipGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            Func<string, bool, Action<bool>, Border> makeToggleChip = (label, initial, onChanged) =>
            {
                bool state = initial;
                var chip = new Border
                {
                    Height = 26,
                    CornerRadius = new CornerRadius(9),
                    Margin = new Thickness(2),
                    Padding = new Thickness(8, 0, 7, 0),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1)
                };
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var chipDot = new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                var lbl = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 11.4, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(chipDot, 0); Grid.SetColumn(lbl, 1);
                row.Children.Add(chipDot); row.Children.Add(lbl);
                chip.Child = row;
                Color accC = (accent is SolidColorBrush) ? ((SolidColorBrush)accent).Color : Color.FromRgb(103, 80, 164);
                Action applyVisual = () =>
                {
                    if (state)
                    {
                        chip.Background = accentSoft;
                        chip.BorderBrush = new SolidColorBrush(Color.FromArgb(90, accC.R, accC.G, accC.B));
                        chipDot.Fill = accent;
                        lbl.Foreground = accentFg;
                        lbl.FontWeight = FontWeights.SemiBold;
                    }
                    else
                    {
                        chip.Background = circBg;
                        chip.BorderBrush = circBorder;
                        chipDot.Fill = new SolidColorBrush(Color.FromArgb(90, 140, 145, 160));
                        lbl.Foreground = muted;
                        lbl.FontWeight = FontWeights.Normal;
                    }
                };
                applyVisual();
                chip.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                chip.MouseLeftButtonUp += (s, e) => { state = !state; applyVisual(); onChanged(state); e.Handled = true; };
                return chip;
            };
            chipGrid.Children.Add(makeToggleChip("天气卡片", _dock.Config.ShowWeatherWidget, v => _dock.SetShowWeatherWidget(v)));
            chipGrid.Children.Add(makeToggleChip("表盘时钟", _dock.Config.ShowAnalogClockWidget, v => _dock.SetShowAnalogClockWidget(v)));
            chipGrid.Children.Add(makeToggleChip("右上状态栏", _dock.Config.ShowMiniStatusBar, v => _dock.SetShowMiniStatusBar(v)));
            chipGrid.Children.Add(makeToggleChip("锁定小组件", _dock.Config.WidgetsLocked, v => _dock.SetWidgetsLocked(v)));
            chipGrid.Children.Add(makeToggleChip("神奇吸入", _dock.Config.EnableGenieAnimation, v => _dock.SetEnableGenieAnimation(v)));
            chipGrid.Children.Add(makeToggleChip("运行圆点", _dock.Config.ShowRunningDots, v => _dock.SetShowRunningDots(v)));
            chipGrid.Children.Add(makeToggleChip("点击切回", _dock.Config.FocusRunningApp, v => _dock.SetFocusRunningApp(v)));
            chipGrid.Children.Add(makeToggleChip("拖动 Dock", _dock.Config.AllowFreeDrag, v => _dock.SetAllowFreeDrag(v)));
            chipGrid.Children.Add(makeToggleChip("开机自启", _dock.IsAutoStartEnabled(), v => _dock.SetAutoStart(v)));
            chipGrid.Children.Add(makeToggleChip("自动查更新", _dock.Config.AutoCheckUpdates, v => _dock.SetAutoCheckUpdates(v)));
            chipGrid.Children.Add(makeToggleChip("隐藏任务栏", _dock.Config.AutoHideTaskbar, v => _dock.SetAutoHideTaskbar(v)));
            chipGrid.Children.Add(makeToggleChip("隐藏桌标", _dock.Config.HideDesktopIcons, v => _dock.SetHideDesktopIcons(v)));
            chipGrid.Children.Add(makeToggleChip("仅显首屏", _dock.Config.FrequentOnly, v => _dock.SetFrequentOnly(v)));
            chipGrid.Children.Add(makeToggleChip("玻璃底座", _dock.Config.ShowBackdropPill, v => _dock.SetBackdropPill(v)));
            cOpt.Child = chipGrid;
            stack.Children.Add(cOpt);

            // Section 5: 快捷行
            var cAct = tonalBox(4);
            var ac = new StackPanel();
            int newCnt = _dock.NewAppCount;
            string orderTitle = (newCnt > 0) ? ("图标排序 · " + newCnt + " 项") : "图标排序与隐藏";
            string cityLabel = string.IsNullOrWhiteSpace(_dock.Config.WeatherCity) || string.Equals(_dock.Config.WeatherCity, "Auto", StringComparison.OrdinalIgnoreCase) ? "自动" : _dock.Config.WeatherCity;
            ac.Children.Add(AppleTheme.MakeActionRow("★", orderTitle, "›", () => { SafeClose(); _dock.OpenOrderManager(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("☁", "天气城市 · " + cityLabel, "›", () => { SafeClose(); _dock.PromptWeatherCity(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("⌖", "Dock 与时钟居中", "", () => { _dock.ResetHorizontalCenter(); _dock.ResetClockPosition(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("👁", "隐藏 Dock", "Alt+Shift+H", () => { SafeClose(); _dock.ToggleDockVisibilityOnly(); }));
            ac.Children.Add(AppleTheme.MakeActionRow("↑", "检查更新 · v" + DewDock.Core.AppConfig.AppVersion, "", () => { SafeClose(); _dock.ManualCheckUpdates(); }, accent: true));
            cAct.Child = ac;
            stack.Children.Add(cAct);

            // Compact Bottom Footer (退出 | 刷新 | 启动台 ›)
            var footer = new Grid { Margin = new Thickness(4, 8, 4, 2) };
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
                fb.MouseEnter += (s, e) => fb.Background = cardBg;
                fb.MouseLeave += (s, e) => fb.Background = Brushes.Transparent;
                fb.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                fb.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
                return fb;
            };
            var fExit = footBtn("⏻", "退出", AppleTheme.AppleRed, () => { SafeClose(); _dock.ShutdownCompletely(); });
            var fRef = footBtn("↻", "刷新", muted, () => { SafeClose(); _dock.RefreshDesktopApps(); });
            fRef.Margin = new Thickness(10, 0, 0, 0);
            var fLp = footBtn("⊞", "启动台 ›", accentFg, () => { SafeClose(); _dock.ToggleLaunchpad(); });
            Grid.SetColumn(fExit, 0); Grid.SetColumn(fRef, 1); Grid.SetColumn(fLp, 3);
            footer.Children.Add(fExit); footer.Children.Add(fRef); footer.Children.Add(fLp);
            stack.Children.Add(footer);

            var sv = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(540, SystemParameters.PrimaryScreenHeight - 60)
            };
            AppleTheme.ApplyThinScrollbar(sv);
            outer.Child = sv;
            Content = outer;
        }

        private Grid MakeToggleRow(string label, bool initial, Action<bool> onChanged, double topPad = 4)
        {
            var g = new Grid { Margin = new Thickness(0, topPad, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tb = new TextBlock { Text = label, FontFamily = AppleTheme.FontCN, FontSize = 12.1, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            var sw = AppleTheme.MakeAppleToggle(initial, onChanged);
            Grid.SetColumn(tb, 0); Grid.SetColumn(sw, 1);
            g.Children.Add(tb); g.Children.Add(sw);
            return g;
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
