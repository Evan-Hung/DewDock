using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DewDock.Core;

namespace DewDock.UI
{
    /// <summary>
    /// Controller for two independent, freely draggable & lockable Liquid Glass Desktop Widgets:
    /// 1) Live Weather Card (0 ticks/sec, click city to change location)
    /// 2) Apple-style Analog Clock (zero DropShadowEffect + cached dial face for ultra-low CPU)
    /// </summary>
    public class DesktopWidgetsWindow
    {
        private readonly AppConfig _cfg;
        private readonly Action _onConfigChanged;
        private readonly Action _onRequestCityPicker;
        private readonly bool _previewOnly;

        private WidgetHostWindow _weatherWin;
        private WidgetHostWindow _clockWin;

        // Weather elements
        private TextBlock _cityTb;
        private TextBlock _tempTb;
        private TextBlock _condTb;
        private TextBlock _hiLoTb;
        private Canvas _weatherIconCanvas;
        private Ellipse _tempDot;

        // Analog clock hands
        private RotateTransform _hourRot;
        private RotateTransform _minRot;
        private RotateTransform _secRot;

        private DispatcherTimer _clockTimer;
        private DispatcherTimer _weatherTimer;

        private string _displayCity = "北京";
        private double _curTemp = 12;
        private double _hiTemp = 16;
        private double _loTemp = 4;
        private int _weatherCode = 0;
        private bool _isDay = true;
        private bool _weatherLoaded = false;

        public DesktopWidgetsWindow(AppConfig cfg, Action onConfigChanged, bool previewOnly = false, Action onRequestCityPicker = null)
        {
            _cfg = cfg;
            _onConfigChanged = onConfigChanged;
            _onRequestCityPicker = onRequestCityPicker;
            _previewOnly = previewOnly;

            if (previewOnly)
            {
                _displayCity = "杭州";
                _curTemp = 12;
                _hiTemp = 16;
                _loTemp = 5;
                _weatherCode = 0;
                _isDay = true;
                _weatherLoaded = true;
                return;
            }

            _weatherWin = new WidgetHostWindow("DewDock_WeatherWidget", () => _cfg.WidgetsLocked, OnWeatherMoved, OpenWidgetContextMenu);
            _clockWin = new WidgetHostWindow("DewDock_AnalogClockWidget", () => _cfg.WidgetsLocked, OnClockMoved, OpenWidgetContextMenu);

            RebuildUI();

            _clockTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) =>
            {
                if (_clockWin != null && _clockWin.IsVisible)
                {
                    UpdateAnalogHands();
                    if (_clockWin.WindowState == WindowState.Minimized)
                    {
                        _clockWin.WindowState = WindowState.Normal;
                        _clockWin.PinToBottom();
                    }
                }
            };
            _clockTimer.Start();

            _weatherTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(30) };
            _weatherTimer.Tick += (s, e) => RefreshWeatherAsync();
            _weatherTimer.Start();

            RefreshWeatherAsync();
        }

        public void Show()
        {
            if (_previewOnly) return;
            if (_cfg.ShowWeatherWidget)
            {
                PositionWeatherWindow();
                _weatherWin.Show();
                _weatherWin.ApplyLockState(_cfg.WidgetsLocked);
                _weatherWin.PinToBottom();
            }
            else _weatherWin.Hide();

            if (_cfg.ShowAnalogClockWidget)
            {
                PositionClockWindow();
                _clockWin.Show();
                _clockWin.ApplyLockState(_cfg.WidgetsLocked);
                _clockWin.PinToBottom();
            }
            else _clockWin.Hide();
        }

        public void Hide()
        {
            if (_previewOnly) return;
            try { if (_weatherWin != null) _weatherWin.Hide(); } catch { }
            try { if (_clockWin != null) _clockWin.Hide(); } catch { }
        }

        public void Close()
        {
            if (_clockTimer != null) _clockTimer.Stop();
            if (_weatherTimer != null) _weatherTimer.Stop();
            try { if (_weatherWin != null) _weatherWin.Close(); } catch { }
            try { if (_clockWin != null) _clockWin.Close(); } catch { }
        }

        public void RebuildUI()
        {
            if (_previewOnly) return;
            _weatherWin.Content = BuildWeatherCard();
            _clockWin.Content = BuildAnalogClockCard();
            ApplyWeatherVisual();
            UpdateAnalogHands();
            PositionWeatherWindow();
            PositionClockWindow();
            ApplyClickThrough();
            Show();
        }

        public void ApplyClickThrough()
        {
            if (_previewOnly) return;
            if (_weatherWin != null) _weatherWin.ApplyLockState(_cfg.WidgetsLocked);
            if (_clockWin != null) _clockWin.ApplyLockState(_cfg.WidgetsLocked);
        }

        public void ResetPositionsToTopRight()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double rightX = Math.Round(sw - 160 - 18);
            _cfg.WeatherLeft = rightX;
            _cfg.WeatherTop = 46;
            _cfg.AnalogClockLeft = rightX;
            _cfg.AnalogClockTop = 46 + 160 + 14;
            PositionWeatherWindow();
            PositionClockWindow();
            if (_onConfigChanged != null) _onConfigChanged();
        }

        public void AlignHorizontalTopRight()
        {
            double sw = SystemParameters.PrimaryScreenWidth;
            double rightX = Math.Round(sw - 160 - 18);
            _cfg.WeatherLeft = rightX;
            _cfg.WeatherTop = 46;
            _cfg.AnalogClockLeft = rightX - 160 - 14;
            _cfg.AnalogClockTop = 46;
            PositionWeatherWindow();
            PositionClockWindow();
            if (_onConfigChanged != null) _onConfigChanged();
        }

        private void PositionWeatherWindow()
        {
            if (_weatherWin == null) return;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double defLeft = Math.Round(sw - 160 - 18);
            double defTop = 46;
            double lx = (_cfg.WeatherLeft >= 0) ? _cfg.WeatherLeft : defLeft;
            double ly = (_cfg.WeatherTop >= 0) ? _cfg.WeatherTop : defTop;
            _weatherWin.Left = Math.Max(18, Math.Min(sw - 178, lx));
            _weatherWin.Top = Math.Max(46, Math.Min(sh - 178, ly));
        }

        private void PositionClockWindow()
        {
            if (_clockWin == null) return;
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double defLeft = Math.Round(sw - 160 - 18);
            double defTop = 46 + (_cfg.ShowWeatherWidget ? 174 : 0);
            double lx = (_cfg.AnalogClockLeft >= 0) ? _cfg.AnalogClockLeft : defLeft;
            double ly = (_cfg.AnalogClockTop >= 0) ? _cfg.AnalogClockTop : defTop;
            _clockWin.Left = Math.Max(18, Math.Min(sw - 178, lx));
            _clockWin.Top = Math.Max(46, Math.Min(sh - 178, ly));
        }

        private void SnapAndClamp(Window movedWin, Window otherWin, out double finalLeft, out double finalTop)
        {
            const double cardSize = 160.0;
            const double gap = 14.0;
            const double edgeMargin = 18.0;
            const double topSafe = 46.0;
            const double snapDist = 22.0;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;

            double x = movedWin.Left;
            double y = movedWin.Top;

            // 1) Clamp inside screen safe area (never overlaps top status bar or leaves screen)
            x = Math.Max(edgeMargin, Math.Min(sw - cardSize - edgeMargin, x));
            y = Math.Max(topSafe, Math.Min(sh - cardSize - edgeMargin, y));

            // 2) Magnetic snap to screen edges & top safe line
            if (Math.Abs(x - edgeMargin) <= snapDist) x = edgeMargin;
            else if (Math.Abs(x - (sw - cardSize - edgeMargin)) <= snapDist) x = sw - cardSize - edgeMargin;
            if (Math.Abs(y - topSafe) <= snapDist) y = topSafe;
            else if (Math.Abs(y - (sh - cardSize - edgeMargin)) <= snapDist) y = sh - cardSize - edgeMargin;

            // 3) Magnetic snap to the sibling widget (align edges + exact 14px gap + prevent overlap)
            if (otherWin != null && otherWin.IsVisible)
            {
                double ox = otherWin.Left;
                double oy = otherWin.Top;

                // Edge alignment
                if (Math.Abs(x - ox) <= snapDist) x = ox;
                if (Math.Abs(y - oy) <= snapDist) y = oy;

                // Adjacent 14px docking
                double leftSlot = ox - cardSize - gap;
                double rightSlot = ox + cardSize + gap;
                double topSlot = oy - cardSize - gap;
                double botSlot = oy + cardSize + gap;

                if (Math.Abs(y - oy) <= cardSize * 0.65)
                {
                    if (Math.Abs(x - leftSlot) <= snapDist) { x = leftSlot; y = oy; }
                    else if (Math.Abs(x - rightSlot) <= snapDist) { x = rightSlot; y = oy; }
                }
                if (Math.Abs(x - ox) <= cardSize * 0.65)
                {
                    if (Math.Abs(y - topSlot) <= snapDist) { y = topSlot; x = ox; }
                    else if (Math.Abs(y - botSlot) <= snapDist) { y = botSlot; x = ox; }
                }

                // Prevent overlap: if still overlapping sibling, cleanly snap to nearest non-overlapping aligned slot
                bool overlaps = Math.Abs(x - ox) < (cardSize + 4) && Math.Abs(y - oy) < (cardSize + 4);
                if (overlaps)
                {
                    double dx = x - ox, dy = y - oy;
                    if (Math.Abs(dx) >= Math.Abs(dy))
                    {
                        x = (dx < 0 && leftSlot >= edgeMargin) ? leftSlot : (rightSlot <= sw - cardSize - edgeMargin ? rightSlot : leftSlot);
                        y = oy;
                    }
                    else
                    {
                        y = (dy < 0 && topSlot >= topSafe) ? topSlot : (botSlot <= sh - cardSize - edgeMargin ? botSlot : topSlot);
                        x = ox;
                    }
                }

                // Final safety clamp
                x = Math.Max(edgeMargin, Math.Min(sw - cardSize - edgeMargin, x));
                y = Math.Max(topSafe, Math.Min(sh - cardSize - edgeMargin, y));
            }

            finalLeft = Math.Round(x);
            finalTop = Math.Round(y);
            movedWin.Left = finalLeft;
            movedWin.Top = finalTop;
        }

        private void OnWeatherMoved(double left, double top)
        {
            double x, y;
            SnapAndClamp(_weatherWin, _clockWin, out x, out y);
            _cfg.WeatherLeft = x;
            _cfg.WeatherTop = y;
            if (_onConfigChanged != null) _onConfigChanged();
        }

        private void OnClockMoved(double left, double top)
        {
            double x, y;
            SnapAndClamp(_clockWin, _weatherWin, out x, out y);
            _cfg.AnalogClockLeft = x;
            _cfg.AnalogClockTop = y;
            if (_onConfigChanged != null) _onConfigChanged();
        }

        private void OpenWidgetContextMenu(FrameworkElement anchor)
        {
            var cm = new ContextMenu();
            var mCity = new MenuItem { Header = "切换天气城市..." };
            mCity.Click += (s, e) => { if (_onRequestCityPicker != null) _onRequestCityPicker(); };
            cm.Items.Add(mCity);

            var mRef = new MenuItem { Header = "立即刷新天气" };
            mRef.Click += (s, e) => RefreshWeatherAsync();
            cm.Items.Add(mRef);

            cm.Items.Add(new Separator());

            var mVert = new MenuItem { Header = "右上竖排对齐" };
            mVert.Click += (s, e) => ResetPositionsToTopRight();
            cm.Items.Add(mVert);

            var mHorz = new MenuItem { Header = "右上横排对齐" };
            mHorz.Click += (s, e) => AlignHorizontalTopRight();
            cm.Items.Add(mHorz);

            var mLock = new MenuItem { Header = _cfg.WidgetsLocked ? "解锁小组件拖动" : "锁定小组件位置" };
            mLock.Click += (s, e) =>
            {
                _cfg.WidgetsLocked = !_cfg.WidgetsLocked;
                ApplyClickThrough();
                if (_onConfigChanged != null) _onConfigChanged();
            };
            cm.Items.Add(mLock);

            cm.PlacementTarget = anchor;
            cm.IsOpen = true;
        }

        private Border MakeLiquidCard()
        {
            string st = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            Brush bg;
            Brush rim;
            if (st == "MaterialYou")
            {
                bg = new LinearGradientBrush(Color.FromArgb(172, 52, 42, 92), Color.FromArgb(192, 32, 26, 62), 55);
                rim = new LinearGradientBrush(Color.FromArgb(150, 232, 222, 255), Color.FromArgb(58, 180, 165, 240), 45);
            }
            else if (st == "Light" || st == "PastelBento" || st == "MonoCoral")
            {
                bg = new LinearGradientBrush(Color.FromArgb(178, 42, 46, 62), Color.FromArgb(198, 26, 30, 44), 55);
                rim = new LinearGradientBrush(Color.FromArgb(140, 255, 255, 255), Color.FromArgb(50, 255, 255, 255), 45);
            }
            else
            {
                bg = new LinearGradientBrush(Color.FromArgb(174, 30, 34, 54), Color.FromArgb(196, 18, 20, 34), 55);
                rim = new LinearGradientBrush(Color.FromArgb(145, 255, 255, 255), Color.FromArgb(48, 210, 220, 255), 45);
            }

            // Crisp outer soft-edge ring (zero DropShadowEffect CPU blur cost!)
            return new Border
            {
                Width = 156,
                Height = 156,
                CornerRadius = new CornerRadius(24),
                Background = bg,
                BorderBrush = rim,
                BorderThickness = new Thickness(1.2),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(2)
            };
        }

        private Border BuildWeatherCard()
        {
            var card = MakeLiquidCard();
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top row: clickable city badge + vector sky glyph
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _cityTb = new TextBlock
            {
                Text = _displayCity,
                FontFamily = AppleTheme.FontCN,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            var cityBtn = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(4, 2, 6, 2),
                Margin = new Thickness(-4, -2, 4, 0),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "点击切换天气城市（拖动卡片空白处可移动位置）",
                Child = _cityTb
            };
            cityBtn.MouseEnter += (s, e) => cityBtn.Background = new SolidColorBrush(Color.FromArgb(42, 255, 255, 255));
            cityBtn.MouseLeave += (s, e) => cityBtn.Background = Brushes.Transparent;
            cityBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            cityBtn.MouseLeftButtonUp += (s, e) => { if (_onRequestCityPicker != null) _onRequestCityPicker(); e.Handled = true; };

            _weatherIconCanvas = new Canvas { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(cityBtn, 0); Grid.SetColumn(_weatherIconCanvas, 1);
            top.Children.Add(cityBtn); top.Children.Add(_weatherIconCanvas);
            Grid.SetRow(top, 0); grid.Children.Add(top);

            // Middle: Big clean temperature
            _tempTb = new TextBlock
            {
                Text = "--°",
                FontFamily = new FontFamily("Segoe UI Light, Segoe UI"),
                FontSize = 44,
                FontWeight = FontWeights.Light,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(-2, -4, 0, 0)
            };
            Grid.SetRow(_tempTb, 1); grid.Children.Add(_tempTb);

            // Condition + High / Low
            var infoStack = new StackPanel { Margin = new Thickness(0, 0, 0, 5) };
            _condTb = new TextBlock
            {
                Text = "获取中...",
                FontFamily = AppleTheme.FontCN,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromArgb(228, 240, 245, 255))
            };
            _hiLoTb = new TextBlock
            {
                Text = "高 --°  低 --°",
                FontFamily = AppleTheme.FontCN,
                FontSize = 11.2,
                Foreground = new SolidColorBrush(Color.FromArgb(190, 226, 232, 246)),
                Margin = new Thickness(0, 1, 0, 0)
            };
            infoStack.Children.Add(_condTb);
            infoStack.Children.Add(_hiLoTb);
            Grid.SetRow(infoStack, 2); grid.Children.Add(infoStack);

            // Apple-style temperature range gradient bar
            var barHost = new Canvas { Height = 8, Width = 126 };
            var bar = new Border
            {
                Width = 126, Height = 4.5, CornerRadius = new CornerRadius(2.25),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(94, 198, 255), 0.0),
                        new GradientStop(Color.FromRgb(140, 230, 175), 0.45),
                        new GradientStop(Color.FromRgb(255, 214, 102), 0.78),
                        new GradientStop(Color.FromRgb(255, 148, 86), 1.0)
                    }
                }
            };
            Canvas.SetTop(bar, 1.75);
            _tempDot = new Ellipse
            {
                Width = 7.5, Height = 7.5, Fill = Brushes.White,
                Stroke = new SolidColorBrush(Color.FromArgb(160, 24, 28, 48)), StrokeThickness = 1.2
            };
            Canvas.SetLeft(_tempDot, 60);
            Canvas.SetTop(_tempDot, 0.25);
            barHost.Children.Add(bar);
            barHost.Children.Add(_tempDot);
            Grid.SetRow(barHost, 3); grid.Children.Add(barHost);

            card.Child = grid;
            return card;
        }

        private Border BuildAnalogClockCard()
        {
            var card = MakeLiquidCard();
            card.Padding = new Thickness(11);

            var rootCanvas = new Canvas { Width = 132, Height = 132, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            // Static dial face cached at 2x scale -> crisp anti-aliased numerals on 1080p/2K/4K with 0% redraw cost!
            var staticDial = new Canvas { Width = 132, Height = 132, CacheMode = new BitmapCache { RenderAtScale = 2.0, SnapsToDevicePixels = false } };
            var face = new Ellipse
            {
                Width = 130, Height = 130,
                Fill = new SolidColorBrush(Color.FromArgb(246, 248, 249, 252)),
                Stroke = new SolidColorBrush(Color.FromArgb(45, 0, 0, 0)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(face, 1); Canvas.SetTop(face, 1);
            staticDial.Children.Add(face);

            double cx = 66, cy = 66;
            for (int i = 0; i < 60; i++)
            {
                bool major = (i % 5 == 0);
                double ang = (i * 6.0 - 90.0) * Math.PI / 180.0;
                double rOuter = 61.0;
                double rInner = major ? 56.0 : 58.2;
                staticDial.Children.Add(new Line
                {
                    X1 = cx + Math.Cos(ang) * rInner,
                    Y1 = cy + Math.Sin(ang) * rInner,
                    X2 = cx + Math.Cos(ang) * rOuter,
                    Y2 = cy + Math.Sin(ang) * rOuter,
                    Stroke = new SolidColorBrush(major ? Color.FromArgb(150, 32, 36, 48) : Color.FromArgb(72, 60, 66, 80)),
                    StrokeThickness = major ? 1.5 : 0.85
                });
            }

            for (int h = 1; h <= 12; h++)
            {
                double ang = (h * 30.0 - 90.0) * Math.PI / 180.0;
                double rNum = 45.5;
                var tb = new TextBlock
                {
                    Text = h.ToString(),
                    FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(26, 28, 36)),
                    Width = 22, Height = 18,
                    TextAlignment = TextAlignment.Center
                };
                Canvas.SetLeft(tb, cx + Math.Cos(ang) * rNum - 11);
                Canvas.SetTop(tb, cy + Math.Sin(ang) * rNum - 9);
                staticDial.Children.Add(tb);
            }
            rootCanvas.Children.Add(staticDial);

            // Dynamic hands
            _hourRot = new RotateTransform(0, cx, cy);
            rootCanvas.Children.Add(new Line
            {
                X1 = cx, Y1 = cy + 6, X2 = cx, Y2 = cy - 30,
                Stroke = new SolidColorBrush(Color.FromRgb(24, 26, 32)),
                StrokeThickness = 3.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _hourRot
            });

            _minRot = new RotateTransform(0, cx, cy);
            rootCanvas.Children.Add(new Line
            {
                X1 = cx, Y1 = cy + 8, X2 = cx, Y2 = cy - 44,
                Stroke = new SolidColorBrush(Color.FromRgb(28, 30, 38)),
                StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _minRot
            });

            _secRot = new RotateTransform(0, cx, cy);
            rootCanvas.Children.Add(new Line
            {
                X1 = cx, Y1 = cy + 12, X2 = cx, Y2 = cy - 50,
                Stroke = new SolidColorBrush(Color.FromRgb(255, 136, 0)),
                StrokeThickness = 1.35, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _secRot
            });

            var cap = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(255, 136, 0)) };
            Canvas.SetLeft(cap, cx - 3.5); Canvas.SetTop(cap, cy - 3.5);
            rootCanvas.Children.Add(cap);
            var pin = new Ellipse { Width = 2.6, Height = 2.6, Fill = Brushes.White };
            Canvas.SetLeft(pin, cx - 1.3); Canvas.SetTop(pin, cy - 1.3);
            rootCanvas.Children.Add(pin);

            card.Child = rootCanvas;
            return card;
        }

        private void UpdateAnalogHands()
        {
            if (_hourRot == null || _minRot == null || _secRot == null) return;
            DateTime now = _previewOnly ? new DateTime(2026, 12, 23, 10, 10, 32) : DateTime.Now;
            double sec = now.Second;
            double min = now.Minute + sec / 60.0;
            double hr = (now.Hour % 12) + min / 60.0;
            _hourRot.Angle = hr * 30.0;
            _minRot.Angle = min * 6.0;
            _secRot.Angle = sec * 6.0;
        }

        private void ApplyWeatherVisual()
        {
            if (_cityTb == null) return;
            _cityTb.Text = string.IsNullOrWhiteSpace(_displayCity) ? "天气" : _displayCity;
            if (!_weatherLoaded)
            {
                _tempTb.Text = "--°";
                _condTb.Text = "获取中...";
                _hiLoTb.Text = "高 --°  低 --°";
            }
            else
            {
                _tempTb.Text = ((int)Math.Round(_curTemp)) + "°";
                _condTb.Text = WeatherCodeToText(_weatherCode);
                _hiLoTb.Text = string.Format("高 {0}°  低 {1}°", (int)Math.Round(_hiTemp), (int)Math.Round(_loTemp));
                double span = Math.Max(1.0, _hiTemp - _loTemp);
                double ratio = Math.Max(0.0, Math.Min(1.0, (_curTemp - _loTemp) / span));
                Canvas.SetLeft(_tempDot, ratio * (126.0 - 7.5));
            }
            DrawWeatherGlyph();
        }

        private void DrawWeatherGlyph()
        {
            if (_weatherIconCanvas == null) return;
            _weatherIconCanvas.Children.Clear();
            bool rainy = (_weatherCode >= 51 && _weatherCode <= 67) || (_weatherCode >= 80 && _weatherCode <= 82) || _weatherCode >= 95;
            bool snowy = (_weatherCode >= 71 && _weatherCode <= 77) || _weatherCode == 85 || _weatherCode == 86;
            bool cloudy = (_weatherCode >= 2 && _weatherCode <= 48) || rainy || snowy;

            if (!cloudy)
            {
                if (_isDay)
                {
                    var halo = new Ellipse { Width = 24, Height = 24, Fill = new SolidColorBrush(Color.FromArgb(65, 255, 210, 76)) };
                    Canvas.SetLeft(halo, 3); Canvas.SetTop(halo, 3);
                    _weatherIconCanvas.Children.Add(halo);
                    var sun = new Ellipse
                    {
                        Width = 18, Height = 18,
                        Fill = new LinearGradientBrush(Color.FromRgb(255, 224, 92), Color.FromRgb(255, 168, 42), 45)
                    };
                    Canvas.SetLeft(sun, 6); Canvas.SetTop(sun, 6);
                    _weatherIconCanvas.Children.Add(sun);
                }
                else
                {
                    var moon = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M 18,4 A 10,10 0 1 0 26,20 A 8,8 0 1 1 18,4 Z"),
                        Fill = new SolidColorBrush(Color.FromRgb(236, 240, 255))
                    };
                    _weatherIconCanvas.Children.Add(moon);
                }
            }
            else
            {
                if (_weatherCode == 2 && _isDay)
                {
                    var miniSun = new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(Color.FromRgb(255, 210, 76)) };
                    Canvas.SetLeft(miniSun, 15); Canvas.SetTop(miniSun, 3);
                    _weatherIconCanvas.Children.Add(miniSun);
                }
                var cloud = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 8,21 L 23,21 A 5,5 0 0 0 23,11 A 6.5,6.5 0 0 0 11,9 A 5.5,5.5 0 0 0 8,21 Z"),
                    Fill = new SolidColorBrush(Color.FromArgb(238, 242, 246, 255))
                };
                _weatherIconCanvas.Children.Add(cloud);
                if (rainy)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        _weatherIconCanvas.Children.Add(new Line { X1 = 10 + i * 5, Y1 = 23, X2 = 8.5 + i * 5, Y2 = 27.5, Stroke = new SolidColorBrush(Color.FromRgb(120, 210, 255)), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                    }
                }
                else if (snowy)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var fl = new Ellipse { Width = 3.2, Height = 3.2, Fill = Brushes.White };
                        Canvas.SetLeft(fl, 9 + i * 5.5); Canvas.SetTop(fl, 23.5);
                        _weatherIconCanvas.Children.Add(fl);
                    }
                }
            }
        }

        private static string WeatherCodeToText(int code)
        {
            if (code == 0) return "晴";
            if (code == 1 || code == 2) return "多云";
            if (code == 3) return "阴";
            if (code == 45 || code == 48) return "雾";
            if (code >= 51 && code <= 57) return "毛毛雨";
            if (code >= 61 && code <= 67) return "雨";
            if (code >= 71 && code <= 77) return "雪";
            if (code >= 80 && code <= 82) return "阵雨";
            if (code >= 85 && code <= 86) return "阵雪";
            if (code >= 95) return "雷阵雨";
            return "晴";
        }

        public void RefreshWeatherAsync()
        {
            if (_previewOnly || !_cfg.ShowWeatherWidget) return;
            string cityPref = (_cfg.WeatherCity ?? "Auto").Trim();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    double lat = 39.9042, lon = 116.4074;
                    string resolvedCity = "北京";

                    if (string.IsNullOrEmpty(cityPref) || string.Equals(cityPref, "Auto", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            string ipJson = HttpGet("http://ip-api.com/json/?lang=zh-CN&fields=status,city,lat,lon", 5000);
                            if (ipJson.Contains("\"success\""))
                            {
                                string c = ExtractJsonStr(ipJson, "city");
                                double la, lo;
                                if (ExtractJsonNum(ipJson, "lat", out la) && ExtractJsonNum(ipJson, "lon", out lo))
                                {
                                    lat = la; lon = lo;
                                    if (!string.IsNullOrEmpty(c)) resolvedCity = c;
                                }
                            }
                        }
                        catch { }
                    }
                    else if (Math.Abs(_cfg.WeatherLat) > 0.01 && Math.Abs(_cfg.WeatherLon) > 0.01)
                    {
                        // Exact pinned coordinates from interactive map / verified search!
                        lat = _cfg.WeatherLat;
                        lon = _cfg.WeatherLon;
                        resolvedCity = cityPref;
                    }
                    else
                    {
                        resolvedCity = cityPref;
                        bool found = TryGeocodeNominatim(cityPref, out lat, out lon, out resolvedCity);
                        if (!found) found = TryGeocodeCity(cityPref, out lat, out lon, out resolvedCity);
                        if (!found && (cityPref.EndsWith("市") || cityPref.EndsWith("区") || cityPref.EndsWith("县")) && cityPref.Length >= 2)
                        {
                            found = TryGeocodeCity(cityPref.Substring(0, cityPref.Length - 1), out lat, out lon, out resolvedCity);
                        }
                        if (!found)
                        {
                            // Never silently show Beijing weather under another city's name!
                            if (_weatherWin != null)
                            {
                                _weatherWin.Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    _displayCity = cityPref;
                                    _weatherLoaded = false;
                                    ApplyWeatherVisual();
                                    if (_condTb != null) _condTb.Text = "点城市名地图选点";
                                }), DispatcherPriority.Background);
                            }
                            return;
                        }
                    }

                    string wUrl = string.Format(CultureInfo.InvariantCulture,
                        "https://api.open-meteo.com/v1/forecast?latitude={0:F4}&longitude={1:F4}&current=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1",
                        lat, lon);
                    string wJson = HttpGet(wUrl, 7000);

                    double curT = 12, hiT = 16, loT = 4, wCode = 0, isDayNum = 1;
                    var curSec = Regex.Match(wJson, "\"current\"\\s*:\\s*\\{([^}]*)\\}");
                    if (curSec.Success)
                    {
                        string cs = curSec.Groups[1].Value;
                        ExtractJsonNum(cs, "temperature_2m", out curT);
                        ExtractJsonNum(cs, "weather_code", out wCode);
                        ExtractJsonNum(cs, "is_day", out isDayNum);
                    }
                    var hiM = Regex.Match(wJson, "\"temperature_2m_max\"\\s*:\\s*\\[\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
                    if (hiM.Success) double.TryParse(hiM.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out hiT);
                    var loM = Regex.Match(wJson, "\"temperature_2m_min\"\\s*:\\s*\\[\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
                    if (loM.Success) double.TryParse(loM.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out loT);

                    if (_weatherWin != null)
                    {
                        _weatherWin.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _displayCity = resolvedCity;
                            _curTemp = curT;
                            _hiTemp = hiT;
                            _loTemp = loT;
                            _weatherCode = (int)Math.Round(wCode);
                            _isDay = (isDayNum >= 0.5);
                            _weatherLoaded = true;
                            ApplyWeatherVisual();
                        }), DispatcherPriority.Background);
                    }
                }
                catch { }
            });
        }

        private static bool TryGeocodeNominatim(string query, out double lat, out double lon, out string resolvedName)
        {
            lat = 0; lon = 0; resolvedName = query;
            try
            {
                string url = "https://nominatim.openstreetmap.org/search?format=json&accept-language=zh-CN&limit=1&q=" + Uri.EscapeDataString(query);
                string json = HttpGet(url, 7000);
                var m = Regex.Match(json, "\"lat\"\\s*:\\s*\"(-?[0-9.]+)\"[^{}]*\"lon\"\\s*:\\s*\"(-?[0-9.]+)\"");
                if (m.Success &&
                    double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lat) &&
                    double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lon))
                {
                    string disp = ExtractJsonStr(json, "display_name");
                    if (!string.IsNullOrEmpty(disp))
                    {
                        var parts = disp.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length > 0) resolvedName = parts[0].Trim();
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool TryGeocodeCity(string query, out double lat, out double lon, out string resolvedName)
        {
            lat = 39.9042; lon = 116.4074; resolvedName = query;
            try
            {
                string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(query) + "&count=1&language=zh&format=json";
                string geoJson = HttpGet(geoUrl, 6000);
                double la, lo;
                if (ExtractJsonNum(geoJson, "latitude", out la) && ExtractJsonNum(geoJson, "longitude", out lo))
                {
                    lat = la; lon = lo;
                    string n = ExtractJsonStr(geoJson, "name");
                    if (!string.IsNullOrEmpty(n)) resolvedName = n;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static string HttpGet(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "DewDock/1.3.1";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        private static string ExtractJsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : "";
        }

        private static bool ExtractJsonNum(string json, string key, out double val)
        {
            val = 0;
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
        }

        public void RenderStandalonePreview(string outPng)
        {
            var sp = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(8) };
            var wc = BuildWeatherCard();
            wc.Margin = new Thickness(0, 0, 0, 12);
            sp.Children.Add(wc);
            sp.Children.Add(BuildAnalogClockCard());
            ApplyWeatherVisual();
            UpdateAnalogHands();
            sp.Measure(new Size(300, 600));
            sp.Arrange(new Rect(0, 0, sp.DesiredSize.Width, sp.DesiredSize.Height));
            sp.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(sp.DesiredSize.Width), (int)Math.Ceiling(sp.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(sp);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(outPng)) enc.Save(fs);
        }

        private class WidgetHostWindow : Window
        {
            private readonly Func<bool> _isLocked;
            private readonly Action<double, double> _onMoved;
            private readonly Action<FrameworkElement> _onRightClick;

            public WidgetHostWindow(string title, Func<bool> isLocked, Action<double, double> onMoved, Action<FrameworkElement> onRightClick)
            {
                _isLocked = isLocked;
                _onMoved = onMoved;
                _onRightClick = onRightClick;

                Title = title;
                WindowStyle = WindowStyle.None;
                AllowsTransparency = true;
                Background = Brushes.Transparent;
                ShowInTaskbar = false;
                ResizeMode = ResizeMode.NoResize;
                Topmost = false;
                ShowActivated = false;
                SizeToContent = SizeToContent.WidthAndHeight;
                FontFamily = AppleTheme.FontCN;
                AppleTheme.ApplySoftTypography(this);

                SourceInitialized += OnSourceInitialized;
                Loaded += (s, e) => { ApplyLockState(_isLocked()); PinToBottom(); };
                MouseLeftButtonDown += (s, e) =>
                {
                    if (!_isLocked() && e.ButtonState == MouseButtonState.Pressed)
                    {
                        try
                        {
                            DragMove();
                            if (_onMoved != null) _onMoved(Left, Top);
                            PinToBottom();
                        }
                        catch { }
                    }
                };
                MouseRightButtonUp += (s, e) =>
                {
                    if (!_isLocked() && _onRightClick != null)
                    {
                        _onRightClick(this);
                        e.Handled = true;
                    }
                };
            }

            public void ApplyLockState(bool locked)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    NativeWin32.SetClickThrough(hwnd, locked);
                    Cursor = locked ? Cursors.Arrow : Cursors.SizeAll;
                }
            }

            public void PinToBottom()
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero) NativeWin32.PinWindowToDesktopBottom(hwnd);
            }

            private void OnSourceInitialized(object sender, EventArgs e)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeWin32.SetClickThrough(hwnd, _isLocked());
                HwndSource src = HwndSource.FromHwnd(hwnd);
                if (src != null) src.AddHook(WndProc);
                NativeWin32.PinWindowToDesktopBottom(hwnd);
            }

            private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
            {
                if (msg == NativeWin32.WM_WINDOWPOSCHANGING)
                {
                    var wp = (NativeWin32.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(NativeWin32.WINDOWPOS));
                    wp.hwndInsertAfter = NativeWin32.HWND_BOTTOM;
                    wp.flags |= NativeWin32.SWP_NOACTIVATE;
                    Marshal.StructureToPtr(wp, lParam, true);
                }
                return IntPtr.Zero;
            }
        }
    }
}
