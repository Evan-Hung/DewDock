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
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DewDock.Core;

namespace DewDock.UI
{
    /// <summary>
    /// Top-right Liquid Glass Desktop Widgets: Live Weather Card + Apple-style Analog Clock.
    /// Zero API keys required (Open-Meteo + automatic IP city lookup), zero Rainmeter, ~0% idle CPU.
    /// </summary>
    public class DesktopWidgetsWindow : Window
    {
        private readonly AppConfig _cfg;
        private readonly Action _onConfigChanged;
        private readonly bool _previewOnly;

        private StackPanel _rootStack;
        private Border _weatherCard;
        private Border _clockCard;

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

        // Cached weather data
        private string _displayCity = "北京";
        private double _curTemp = 12;
        private double _hiTemp = 16;
        private double _loTemp = 4;
        private int _weatherCode = 0;
        private bool _isDay = true;
        private bool _weatherLoaded = false;

        public DesktopWidgetsWindow(AppConfig cfg, Action onConfigChanged, bool previewOnly = false)
        {
            _cfg = cfg;
            _onConfigChanged = onConfigChanged;
            _previewOnly = previewOnly;

            Title = "DewDock_Widgets";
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

            if (previewOnly)
            {
                _displayCity = "杭州";
                _curTemp = 12;
                _hiTemp = 16;
                _loTemp = 5;
                _weatherCode = 0;
                _isDay = true;
                _weatherLoaded = true;
            }

            RebuildUI();
            UpdateAnalogHands();

            if (previewOnly) return;

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) =>
            {
                PositionWindow();
                ApplyClickThrough();
                NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
            };

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) =>
            {
                UpdateAnalogHands();
                if (IsVisible)
                {
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
                }
            };
            _clockTimer.Start();

            _weatherTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            _weatherTimer.Tick += (s, e) => RefreshWeatherAsync();
            _weatherTimer.Start();

            RefreshWeatherAsync();
        }

        public void RebuildUI()
        {
            _rootStack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(10) };

            if (_cfg.ShowWeatherWidget)
            {
                _weatherCard = BuildWeatherCard();
                _weatherCard.Margin = new Thickness(0, 0, 0, _cfg.ShowAnalogClockWidget ? 12 : 0);
                _rootStack.Children.Add(_weatherCard);
            }
            else _weatherCard = null;

            if (_cfg.ShowAnalogClockWidget)
            {
                _clockCard = BuildAnalogClockCard();
                _rootStack.Children.Add(_clockCard);
            }
            else _clockCard = null;

            _rootStack.MouseLeftButtonDown += (s, e) =>
            {
                if (!_cfg.WidgetsLocked && e.ButtonState == MouseButtonState.Pressed)
                {
                    try
                    {
                        DragMove();
                        double sw = Math.Max(1.0, SystemParameters.PrimaryScreenWidth);
                        _cfg.WidgetsRightMargin = Math.Max(8, Math.Min(sw - 180, sw - (Left + ActualWidth)));
                        _cfg.WidgetsTopMargin = Math.Max(8, Math.Min(SystemParameters.PrimaryScreenHeight - 180, Top));
                        if (_onConfigChanged != null) _onConfigChanged();
                        NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
                    }
                    catch { }
                }
            };

            Content = _rootStack;
            ApplyWeatherVisual();
            UpdateAnalogHands();
            if (!_previewOnly)
            {
                PositionWindow();
                ApplyClickThrough();
            }
        }

        public void PositionWindow()
        {
            UpdateLayout();
            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            double w = ActualWidth > 10 ? ActualWidth : 176;
            double h = ActualHeight > 10 ? ActualHeight : 344;
            Left = Math.Max(8, Math.Min(sw - w - 8, sw - w - _cfg.WidgetsRightMargin));
            Top = Math.Max(8, Math.Min(sh - h - 8, _cfg.WidgetsTopMargin));
        }

        public void ApplyClickThrough()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                NativeWin32.SetClickThrough(hwnd, _cfg.WidgetsLocked);
                Cursor = _cfg.WidgetsLocked ? Cursors.Arrow : Cursors.SizeAll;
            }
        }

        private Border MakeLiquidCard()
        {
            string st = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            Brush bg;
            Brush rim;
            if (st == "MaterialYou")
            {
                bg = new LinearGradientBrush(Color.FromArgb(165, 52, 42, 92), Color.FromArgb(182, 32, 26, 62), 55);
                rim = new LinearGradientBrush(Color.FromArgb(140, 232, 222, 255), Color.FromArgb(52, 180, 165, 240), 45);
            }
            else if (st == "Light" || st == "PastelBento" || st == "MonoCoral")
            {
                bg = new LinearGradientBrush(Color.FromArgb(175, 42, 46, 62), Color.FromArgb(192, 26, 30, 44), 55);
                rim = new LinearGradientBrush(Color.FromArgb(130, 255, 255, 255), Color.FromArgb(46, 255, 255, 255), 45);
            }
            else
            {
                bg = new LinearGradientBrush(Color.FromArgb(168, 30, 34, 54), Color.FromArgb(192, 18, 20, 34), 55);
                rim = new LinearGradientBrush(Color.FromArgb(135, 255, 255, 255), Color.FromArgb(42, 210, 220, 255), 45);
            }

            return new Border
            {
                Width = 156,
                Height = 156,
                CornerRadius = new CornerRadius(24),
                Background = bg,
                BorderBrush = rim,
                BorderThickness = new Thickness(1.15),
                Padding = new Thickness(14, 12, 14, 12),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.34, Color = Colors.Black }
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

            // Top row: city + vector sky glyph
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _cityTb = new TextBlock
            {
                Text = _displayCity,
                FontFamily = AppleTheme.FontCN,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(242, 255, 255, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            _weatherIconCanvas = new Canvas { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(_cityTb, 0); Grid.SetColumn(_weatherIconCanvas, 1);
            top.Children.Add(_cityTb); top.Children.Add(_weatherIconCanvas);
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

            var dialCanvas = new Canvas { Width = 132, Height = 132, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            // Clean crisp white Apple-style circular watch face
            var face = new Ellipse
            {
                Width = 130, Height = 130,
                Fill = new SolidColorBrush(Color.FromArgb(245, 248, 249, 252)),
                Stroke = new SolidColorBrush(Color.FromArgb(45, 0, 0, 0)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(face, 1); Canvas.SetTop(face, 1);
            dialCanvas.Children.Add(face);

            double cx = 66, cy = 66;
            // Subtle 60 minute ticks
            for (int i = 0; i < 60; i++)
            {
                bool major = (i % 5 == 0);
                double ang = (i * 6.0 - 90.0) * Math.PI / 180.0;
                double rOuter = 61.0;
                double rInner = major ? 56.0 : 58.2;
                var tick = new Line
                {
                    X1 = cx + Math.Cos(ang) * rInner,
                    Y1 = cy + Math.Sin(ang) * rInner,
                    X2 = cx + Math.Cos(ang) * rOuter,
                    Y2 = cy + Math.Sin(ang) * rOuter,
                    Stroke = new SolidColorBrush(major ? Color.FromArgb(150, 32, 36, 48) : Color.FromArgb(72, 60, 66, 80)),
                    StrokeThickness = major ? 1.5 : 0.85
                };
                dialCanvas.Children.Add(tick);
            }

            // Crisp 1-12 numerals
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
                dialCanvas.Children.Add(tb);
            }

            // Hour hand
            _hourRot = new RotateTransform(0, cx, cy);
            var hourHand = new Line
            {
                X1 = cx, Y1 = cy + 6, X2 = cx, Y2 = cy - 30,
                Stroke = new SolidColorBrush(Color.FromRgb(24, 26, 32)),
                StrokeThickness = 3.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _hourRot
            };
            dialCanvas.Children.Add(hourHand);

            // Minute hand
            _minRot = new RotateTransform(0, cx, cy);
            var minHand = new Line
            {
                X1 = cx, Y1 = cy + 8, X2 = cx, Y2 = cy - 44,
                Stroke = new SolidColorBrush(Color.FromRgb(28, 30, 38)),
                StrokeThickness = 2.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _minRot
            };
            dialCanvas.Children.Add(minHand);

            // Signature Orange second hand
            _secRot = new RotateTransform(0, cx, cy);
            var secHand = new Line
            {
                X1 = cx, Y1 = cy + 12, X2 = cx, Y2 = cy - 50,
                Stroke = new SolidColorBrush(Color.FromRgb(255, 136, 0)),
                StrokeThickness = 1.35, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransform = _secRot
            };
            dialCanvas.Children.Add(secHand);

            // Center cap
            var cap = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(255, 136, 0)) };
            Canvas.SetLeft(cap, cx - 3.5); Canvas.SetTop(cap, cy - 3.5);
            dialCanvas.Children.Add(cap);
            var pin = new Ellipse { Width = 2.6, Height = 2.6, Fill = Brushes.White };
            Canvas.SetLeft(pin, cx - 1.3); Canvas.SetTop(pin, cy - 1.3);
            dialCanvas.Children.Add(pin);

            card.Child = dialCanvas;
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
                    var sun = new Ellipse
                    {
                        Width = 18, Height = 18,
                        Fill = new LinearGradientBrush(Color.FromRgb(255, 224, 92), Color.FromRgb(255, 168, 42), 45),
                        Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Opacity = 0.65, Color = Color.FromRgb(255, 200, 60) }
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
                        var drop = new Line { X1 = 10 + i * 5, Y1 = 23, X2 = 8.5 + i * 5, Y2 = 27.5, Stroke = new SolidColorBrush(Color.FromRgb(120, 210, 255)), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                        _weatherIconCanvas.Children.Add(drop);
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
                    else
                    {
                        resolvedCity = cityPref;
                        string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(cityPref) + "&count=1&language=zh&format=json";
                        string geoJson = HttpGet(geoUrl, 6000);
                        double la, lo;
                        if (ExtractJsonNum(geoJson, "latitude", out la) && ExtractJsonNum(geoJson, "longitude", out lo))
                        {
                            lat = la; lon = lo;
                            string n = ExtractJsonStr(geoJson, "name");
                            if (!string.IsNullOrEmpty(n)) resolvedCity = n;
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

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _displayCity = resolvedCity;
                        _curTemp = curT;
                        _hiTemp = hiT;
                        _loTemp = loT;
                        _weatherCode = (int)Math.Round(wCode);
                        _isDay = (isDayNum >= 0.5);
                        _weatherLoaded = true;
                        ApplyWeatherVisual();
                    }));
                }
                catch { }
            });
        }

        private static string HttpGet(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "DewDock/1.3.0";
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

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeWin32.SetClickThrough(hwnd, _cfg.WidgetsLocked);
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

        public void RenderStandalonePreview(string outPng)
        {
            var fe = (FrameworkElement)Content;
            Content = null;
            fe.Measure(new Size(300, 600));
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
