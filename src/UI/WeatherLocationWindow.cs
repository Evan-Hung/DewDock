using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DewDock.Core;

namespace DewDock.UI
{
    /// <summary>
    /// Native WPF Interactive Online Map + Real-Time Place Search Weather Location Picker.
    /// Zero WebView2 / zero dependencies: loads live Amap Chinese XYZ tiles with drag-pan, wheel-zoom,
    /// click-to-pin + Nominatim forward/reverse geocoding for exact district-level weather accuracy.
    /// </summary>
    public class WeatherLocationWindow : Window
    {
        public string SelectedCity { get; private set; }
        public double SelectedLat { get; private set; }
        public double SelectedLon { get; private set; }
        public bool Confirmed { get; private set; }

        private const double MapW = 540.0;
        private const double MapH = 310.0;

        private int _zoom = 5;
        private double _centerLat = 31.2;
        private double _centerLon = 108.5;
        private double _pinLat = 0;
        private double _pinLon = 0;
        private bool _hasPin = false;

        private Canvas _mapCanvas;
        private Border _pinVisual;
        private TextBox _searchBox;
        private StackPanel _resultsPanel;
        private Border _resultsBox;
        private TextBlock _statusTb;
        private TextBlock _zoomTb;

        private bool _dragging = false;
        private bool _movedDuringDrag = false;
        private Point _dragStart;
        private double _dragStartXTile;
        private double _dragStartYTile;

        private static readonly Dictionary<string, BitmapSource> _tileCache = new Dictionary<string, BitmapSource>();
        private static readonly HashSet<string> _tileInFlight = new HashSet<string>();
        private static readonly object _tileLock = new object();

        private class GeoResult
        {
            public string ShortName;
            public string FullName;
            public double Lat;
            public double Lon;
        }

        public WeatherLocationWindow(string initCity, double initLat, double initLon)
        {
            SelectedCity = string.IsNullOrWhiteSpace(initCity) ? "Auto" : initCity.Trim();
            SelectedLat = initLat;
            SelectedLon = initLon;

            if (Math.Abs(initLat) > 0.01 && Math.Abs(initLon) > 0.01)
            {
                _centerLat = initLat;
                _centerLon = initLon;
                _pinLat = initLat;
                _pinLon = initLon;
                _hasPin = true;
                _zoom = 10;
            }

            Title = "选择天气位置";
            Width = 600;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            ShowInTaskbar = false;
            FontFamily = AppleTheme.FontCN;
            AppleTheme.ApplySoftTypography(this);

            BuildUI();
            Loaded += (s, e) => { RenderMap(); _searchBox.Focus(); };
        }

        private void BuildUI()
        {
            var outer = new Border
            {
                CornerRadius = new CornerRadius(20),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                Padding = new Thickness(18, 15, 18, 16),
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = AppleTheme.IsLight ? 0.22 : 0.52, Color = Colors.Black }
            };

            var root = new StackPanel();

            // Header
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock { Text = "联网地图选点 · 天气位置", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary });
            var closeBtn = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = AppleTheme.CardBg, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "✕", FontSize = 11.5, Foreground = AppleTheme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseLeftButtonUp += (s, e) => Close();
            Grid.SetColumn(titleStack, 0); Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(titleStack); hdr.Children.Add(closeBtn);
            hdr.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { } };
            root.Children.Add(hdr);

            // Search bar
            var searchGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _searchBox = new TextBox
            {
                Text = (SelectedCity == "Auto") ? "" : SelectedCity,
                FontSize = 13, Padding = new Thickness(10, 6, 10, 6),
                Background = AppleTheme.CardBg, Foreground = AppleTheme.TextPrimary,
                BorderBrush = AppleTheme.AccentBorder, BorderThickness = new Thickness(1),
                ToolTip = "输入省/市/区县名，例如：北京朝阳、杭州西湖、深圳南山"
            };
            var searchBtn = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 6, 14, 6),
                Background = AppleTheme.Accent, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "联网搜索", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center }
            };
            searchBtn.MouseLeftButtonUp += (s, e) => RunPlaceSearchAsync(_searchBox.Text);
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { RunPlaceSearchAsync(_searchBox.Text); e.Handled = true; }
                else if (e.Key == Key.Escape) Close();
            };
            Grid.SetColumn(_searchBox, 0); Grid.SetColumn(searchBtn, 2);
            searchGrid.Children.Add(_searchBox); searchGrid.Children.Add(searchBtn);
            root.Children.Add(searchGrid);

            // Search candidate dropdown box (collapsed until search returns)
            _resultsPanel = new StackPanel();
            _resultsBox = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = AppleTheme.CardBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed,
                Child = _resultsPanel
            };
            root.Children.Add(_resultsBox);

            // Quick cities row
            var quickWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var presets = new[]
            {
                Tuple.Create("自动定位", "Auto", 0.0, 0.0),
                Tuple.Create("北京", "北京", 39.9042, 116.4074),
                Tuple.Create("上海", "上海", 31.2304, 121.4737),
                Tuple.Create("广州", "广州", 23.1291, 113.2644),
                Tuple.Create("深圳", "深圳", 22.5431, 114.0579),
                Tuple.Create("杭州", "杭州", 30.2741, 120.1551),
                Tuple.Create("成都", "成都", 30.5728, 104.0668),
                Tuple.Create("武汉", "武汉", 30.5928, 114.3055),
                Tuple.Create("重庆", "重庆", 29.5630, 106.5516)
            };
            foreach (var p in presets)
            {
                string cName = p.Item2; double la = p.Item3; double lo = p.Item4;
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 3.5, 9, 3.5),
                    Margin = new Thickness(0, 0, 5, 4), Cursor = Cursors.Hand,
                    Background = AppleTheme.CardBg, BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = p.Item1, FontSize = 11.2, Foreground = AppleTheme.TextPrimary }
                };
                chip.MouseLeftButtonUp += (s, e) =>
                {
                    if (cName == "Auto")
                    {
                        SelectedCity = "Auto"; SelectedLat = 0; SelectedLon = 0;
                        Confirmed = true; Close();
                    }
                    else
                    {
                        SelectCoordinate(cName, la, lo, 10);
                    }
                };
                quickWrap.Children.Add(chip);
            }
            root.Children.Add(quickWrap);

            // Interactive Slippy Map Container
            var mapFrame = new Border
            {
                Width = MapW, Height = MapH,
                CornerRadius = new CornerRadius(14),
                ClipToBounds = true,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(226, 232, 240))
            };
            var mapGrid = new Grid();
            _mapCanvas = new Canvas { Width = MapW, Height = MapH, Background = Brushes.Transparent, ClipToBounds = true, Cursor = Cursors.Cross };
            _mapCanvas.MouseLeftButtonDown += OnMapMouseDown;
            _mapCanvas.MouseMove += OnMapMouseMove;
            _mapCanvas.MouseLeftButtonUp += OnMapMouseUp;
            _mapCanvas.MouseWheel += OnMapMouseWheel;
            mapGrid.Children.Add(_mapCanvas);

            // Pin visual overlay (drawn on top of tiles)
            _pinVisual = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                Background = AppleTheme.Accent,
                BorderBrush = Brushes.White, BorderThickness = new Thickness(2.5),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            Panel.SetZIndex(_pinVisual, 99);
            _mapCanvas.Children.Add(_pinVisual);

            // Floating map controls (+ / - zoom + hint)
            var zoomStack = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 10, 10) };
            Func<string, Action, Border> zBtn = (sym, act) =>
            {
                var b = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(Color.FromArgb(228, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(90, 80, 90, 110)),
                    BorderThickness = new Thickness(1), Margin = new Thickness(0, 3, 0, 0),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = sym, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(30, 34, 48)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) }
                };
                b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                b.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
                return b;
            };
            _zoomTb = new TextBlock { Text = "Z" + _zoom, FontSize = 10, Foreground = new SolidColorBrush(Color.FromRgb(50, 56, 72)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
            zoomStack.Children.Add(zBtn("+", () => SetZoom(_zoom + 1)));
            zoomStack.Children.Add(zBtn("−", () => SetZoom(_zoom - 1)));
            zoomStack.Children.Add(_zoomTb);
            mapGrid.Children.Add(zoomStack);

            var mapHint = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(10, 0, 0, 10), Padding = new Thickness(8, 3, 8, 3),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(185, 22, 26, 40)),
                IsHitTestVisible = false,
                Child = new TextBlock { Text = "拖动平移 · 滚轮缩放 · 点击任意位置打点定位", FontSize = 10.5, Foreground = Brushes.White }
            };
            mapGrid.Children.Add(mapHint);

            mapFrame.Child = mapGrid;
            root.Children.Add(mapFrame);

            // Bottom status + Confirm buttons
            var bot = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusTb = new TextBlock
            {
                Text = _hasPin ? FormatSelectedStatus() : "在上方搜索地名，或直接在地图上点击定位",
                FontSize = 12, Foreground = AppleTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            var bCancel = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 7, 14, 7),
                Background = AppleTheme.CardBg, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = "取消", FontSize = 12, Foreground = AppleTheme.TextPrimary }
            };
            var bOk = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 7, 16, 7),
                Background = AppleTheme.Accent, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "确定使用此位置", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }
            };
            bCancel.MouseLeftButtonUp += (s, e) => Close();
            bOk.MouseLeftButtonUp += (s, e) =>
            {
                if (_hasPin)
                {
                    SelectedLat = Math.Round(_pinLat, 4);
                    SelectedLon = Math.Round(_pinLon, 4);
                    Confirmed = true;
                    Close();
                }
                else
                {
                    string q = (_searchBox.Text ?? "").Trim();
                    if (string.IsNullOrEmpty(q) || string.Equals(q, "Auto", StringComparison.OrdinalIgnoreCase))
                    {
                        SelectedCity = "Auto"; SelectedLat = 0; SelectedLon = 0;
                        Confirmed = true; Close();
                    }
                    else
                    {
                        RunPlaceSearchAsync(q);
                    }
                }
            };
            btnRow.Children.Add(bCancel); btnRow.Children.Add(bOk);
            Grid.SetColumn(_statusTb, 0); Grid.SetColumn(btnRow, 1);
            bot.Children.Add(_statusTb); bot.Children.Add(btnRow);
            root.Children.Add(bot);

            outer.Child = root;
            Content = outer;
        }

        private string FormatSelectedStatus()
        {
            return string.Format(CultureInfo.InvariantCulture, "已选：{0} ({1:F3}°N, {2:F3}°E)", SelectedCity, _pinLat, _pinLon);
        }

        private void SelectCoordinate(string label, double lat, double lon, int targetZoom)
        {
            SelectedCity = label;
            _pinLat = lat; _pinLon = lon; _hasPin = true;
            _centerLat = lat; _centerLon = lon;
            if (targetZoom > 0) _zoom = Math.Max(3, Math.Min(13, targetZoom));
            _resultsBox.Visibility = Visibility.Collapsed;
            _statusTb.Text = FormatSelectedStatus();
            RenderMap();
        }

        private void SetZoom(int newZoom)
        {
            int nz = Math.Max(3, Math.Min(13, newZoom));
            if (nz == _zoom) return;
            _zoom = nz;
            RenderMap();
        }

        // Web Mercator helpers
        private static double LonToTileX(double lon, int z) { return (lon + 180.0) / 360.0 * (1 << z); }
        private static double LatToTileY(double lat, int z)
        {
            double rad = Math.Max(-85.0, Math.Min(85.0, lat)) * Math.PI / 180.0;
            return (1.0 - Math.Log(Math.Tan(rad) + 1.0 / Math.Cos(rad)) / Math.PI) / 2.0 * (1 << z);
        }
        private static double TileXToLon(double tx, int z) { return tx / (1 << z) * 360.0 - 180.0; }
        private static double TileYToLat(double ty, int z)
        {
            double n = Math.PI - 2.0 * Math.PI * ty / (1 << z);
            return 180.0 / Math.PI * Math.Atan(0.5 * (Math.Exp(n) - Math.Exp(-n)));
        }

        private void RenderMap()
        {
            if (_mapCanvas == null) return;
            if (_zoomTb != null) _zoomTb.Text = "Z" + _zoom;

            // Remove old tile images while preserving _pinVisual
            for (int i = _mapCanvas.Children.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_mapCanvas.Children[i], _pinVisual))
                    _mapCanvas.Children.RemoveAt(i);
            }

            double cxTile = LonToTileX(_centerLon, _zoom);
            double cyTile = LatToTileY(_centerLat, _zoom);
            double topLeftTileX = cxTile - (MapW / 2.0) / 256.0;
            double topLeftTileY = cyTile - (MapH / 2.0) / 256.0;

            int minX = (int)Math.Floor(topLeftTileX);
            int maxX = (int)Math.Floor(topLeftTileX + MapW / 256.0);
            int minY = (int)Math.Floor(topLeftTileY);
            int maxY = (int)Math.Floor(topLeftTileY + MapH / 256.0);
            int maxIdx = (1 << _zoom) - 1;

            for (int ty = minY; ty <= maxY; ty++)
            {
                if (ty < 0 || ty > maxIdx) continue;
                for (int tx = minX; tx <= maxX; tx++)
                {
                    int wx = ((tx % (1 << _zoom)) + (1 << _zoom)) % (1 << _zoom);
                    double px = (tx - topLeftTileX) * 256.0;
                    double py = (ty - topLeftTileY) * 256.0;
                    string key = _zoom + "/" + wx + "/" + ty;

                    BitmapSource bmp = null;
                    lock (_tileLock) { _tileCache.TryGetValue(key, out bmp); }

                    if (bmp != null)
                    {
                        var img = new Image { Source = bmp, Width = 256, Height = 256, IsHitTestVisible = false };
                        Canvas.SetLeft(img, px);
                        Canvas.SetTop(img, py);
                        _mapCanvas.Children.Add(img);
                    }
                    else
                    {
                        FetchTileAsync(_zoom, wx, ty, key);
                    }
                }
            }

            if (_hasPin)
            {
                double pinPx = (LonToTileX(_pinLon, _zoom) - topLeftTileX) * 256.0;
                double pinPy = (LatToTileY(_pinLat, _zoom) - topLeftTileY) * 256.0;
                Canvas.SetLeft(_pinVisual, pinPx - 9);
                Canvas.SetTop(_pinVisual, pinPy - 9);
                _pinVisual.Visibility = Visibility.Visible;
            }
            else
            {
                _pinVisual.Visibility = Visibility.Collapsed;
            }
        }

        private void FetchTileAsync(int z, int x, int y, string key)
        {
            lock (_tileLock)
            {
                if (_tileCache.ContainsKey(key) || _tileInFlight.Contains(key)) return;
                _tileInFlight.Add(key);
            }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    int srv = ((x + y) & 3) + 1;
                    string url = string.Format("https://webrd0{0}.is.autonavi.com/appmaptile?lang=zh_cn&size=1&scale=1&style=8&x={1}&y={2}&z={3}", srv, x, y, z);
                    byte[] data = DownloadBytes(url, 6000);
                    if (data == null || data.Length < 100)
                    {
                        url = string.Format("https://tile.openstreetmap.org/{0}/{1}/{2}.png", z, x, y);
                        data = DownloadBytes(url, 6000);
                    }
                    if (data != null && data.Length >= 100)
                    {
                        using (var ms = new MemoryStream(data))
                        {
                            var bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.StreamSource = ms;
                            bi.EndInit();
                            bi.Freeze();
                            lock (_tileLock) { _tileCache[key] = bi; }
                        }
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (IsLoaded && _zoom == z) RenderMap();
                        }), DispatcherPriority.Background);
                    }
                }
                catch { }
                finally
                {
                    lock (_tileLock) { _tileInFlight.Remove(key); }
                }
            });
        }

        private void OnMapMouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragging = true;
            _movedDuringDrag = false;
            _dragStart = e.GetPosition(_mapCanvas);
            _dragStartXTile = LonToTileX(_centerLon, _zoom);
            _dragStartYTile = LatToTileY(_centerLat, _zoom);
            _mapCanvas.CaptureMouse();
            e.Handled = true;
        }

        private void OnMapMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Point cur = e.GetPosition(_mapCanvas);
            double dx = cur.X - _dragStart.X;
            double dy = cur.Y - _dragStart.Y;
            if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) _movedDuringDrag = true;
            if (_movedDuringDrag)
            {
                _centerLon = Math.Max(-179.5, Math.Min(179.5, TileXToLon(_dragStartXTile - dx / 256.0, _zoom)));
                _centerLat = Math.Max(-80.0, Math.Min(80.0, TileYToLat(_dragStartYTile - dy / 256.0, _zoom)));
                RenderMap();
            }
        }

        private void OnMapMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            _mapCanvas.ReleaseMouseCapture();
            if (!_movedDuringDrag)
            {
                // Click-to-pin! Convert clicked pixel -> exact (lat, lon)
                Point pt = e.GetPosition(_mapCanvas);
                double cxTile = LonToTileX(_centerLon, _zoom);
                double cyTile = LatToTileY(_centerLat, _zoom);
                double clickTileX = cxTile + (pt.X - MapW / 2.0) / 256.0;
                double clickTileY = cyTile + (pt.Y - MapH / 2.0) / 256.0;
                _pinLon = TileXToLon(clickTileX, _zoom);
                _pinLat = TileYToLat(clickTileY, _zoom);
                _hasPin = true;
                SelectedCity = string.Format(CultureInfo.InvariantCulture, "{0:F2}°, {1:F2}°", _pinLat, _pinLon);
                _statusTb.Text = "正在反查该点地名...";
                RenderMap();
                ReverseGeocodeAsync(_pinLat, _pinLon);
            }
            e.Handled = true;
        }

        private void OnMapMouseWheel(object sender, MouseWheelEventArgs e)
        {
            SetZoom(_zoom + (e.Delta > 0 ? 1 : -1));
            e.Handled = true;
        }

        private void RunPlaceSearchAsync(string query)
        {
            string q = (query ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return;
            _statusTb.Text = "正在联网搜索 \"" + q + "\" ...";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var list = new List<GeoResult>();
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    string url = "https://nominatim.openstreetmap.org/search?format=json&accept-language=zh-CN&limit=5&q=" + Uri.EscapeDataString(q);
                    string json = DownloadString(url, 8000);
                    foreach (Match m in Regex.Matches(json, "\\{[^{}]*\"lat\"\\s*:\\s*\"(-?[0-9.]+)\"[^{}]*\"lon\"\\s*:\\s*\"(-?[0-9.]+)\"[^{}]*\\}"))
                    {
                        string obj = m.Value;
                        double la, lo;
                        if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out la)) continue;
                        if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lo)) continue;
                        string disp = ExtractJsonStr(obj, "display_name");
                        string shortNm = ExtractShortPlaceName(disp, q);
                        list.Add(new GeoResult { ShortName = shortNm, FullName = disp, Lat = la, Lon = lo });
                    }
                }
                catch { }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _resultsPanel.Children.Clear();
                    if (list.Count == 0)
                    {
                        _resultsBox.Visibility = Visibility.Collapsed;
                        _statusTb.Text = "未找到匹配地名，请尝试缩短关键词或直接在地图上点击定位";
                        return;
                    }
                    foreach (var item in list)
                    {
                        var r = item;
                        var row = new Border
                        {
                            CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 5, 9, 5),
                            Background = Brushes.Transparent, Cursor = Cursors.Hand
                        };
                        var txt = new TextBlock
                        {
                            Text = string.Format(CultureInfo.InvariantCulture, "{0}  —  {1} ({2:F2}°N, {3:F2}°E)", r.ShortName, r.FullName, r.Lat, r.Lon),
                            FontSize = 11.8, Foreground = AppleTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis
                        };
                        row.Child = txt;
                        row.MouseEnter += (s, e) => row.Background = new SolidColorBrush(Color.FromArgb(42, 118, 92, 224));
                        row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
                        row.MouseLeftButtonUp += (s, e) => SelectCoordinate(r.ShortName, r.Lat, r.Lon, 10);
                        _resultsPanel.Children.Add(row);
                    }
                    _resultsBox.Visibility = Visibility.Visible;
                    _statusTb.Text = "找到 " + list.Count + " 个匹配位置，请点击确认或继续在地图上微调";
                }));
            });
        }

        private void ReverseGeocodeAsync(double lat, double lon)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string label = string.Format(CultureInfo.InvariantCulture, "{0:F2}°, {1:F2}°", lat, lon);
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    string url = string.Format(CultureInfo.InvariantCulture,
                        "https://nominatim.openstreetmap.org/reverse?format=json&accept-language=zh-CN&zoom=10&lat={0:F5}&lon={1:F5}", lat, lon);
                    string json = DownloadString(url, 7000);
                    string c = ExtractJsonStr(json, "county");
                    if (string.IsNullOrEmpty(c)) c = ExtractJsonStr(json, "city_district");
                    if (string.IsNullOrEmpty(c)) c = ExtractJsonStr(json, "district");
                    if (string.IsNullOrEmpty(c)) c = ExtractJsonStr(json, "city");
                    if (string.IsNullOrEmpty(c)) c = ExtractJsonStr(json, "town");
                    if (string.IsNullOrEmpty(c)) c = ExtractJsonStr(json, "state");
                    if (string.IsNullOrEmpty(c))
                    {
                        string disp = ExtractJsonStr(json, "display_name");
                        if (!string.IsNullOrEmpty(disp)) c = ExtractShortPlaceName(disp, label);
                    }
                    if (!string.IsNullOrEmpty(c)) label = c;
                }
                catch { }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (Math.Abs(_pinLat - lat) < 0.001 && Math.Abs(_pinLon - lon) < 0.001)
                    {
                        SelectedCity = label;
                        _searchBox.Text = label;
                        _statusTb.Text = FormatSelectedStatus();
                    }
                }));
            });
        }

        private static string ExtractShortPlaceName(string displayName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return fallback;
            var parts = displayName.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0) return parts[0].Trim();
            return fallback;
        }

        private static string ExtractJsonStr(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!m.Success) return "";
            try { return Regex.Unescape(m.Groups[1].Value); } catch { return m.Groups[1].Value; }
        }

        private static byte[] DownloadBytes(string url, int timeoutMs)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "DewDock/1.3.3";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var s = resp.GetResponseStream())
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch { return null; }
        }

        private static string DownloadString(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "DewDock/1.3.3";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }
    }
}
