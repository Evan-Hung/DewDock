using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DewDock.Core;

namespace DewDock.UI
{
    /// <summary>
    /// Native GPU-accelerated Desktop Clock & Date (Zero Rainmeter dependency!).
    /// Click-through locked behind all app windows, live-configurable from Control Center.
    /// </summary>
    public class ClockWindow : Window
    {
        private readonly AppConfig _cfg;
        private readonly Action _onPositionChanged;
        private TextBlock _timeText;
        private TextBlock _dateText;
        private DispatcherTimer _timer;

        public ClockWindow(AppConfig cfg, Action onPositionChanged, bool previewOnly = false)
        {
            _cfg = cfg;
            _onPositionChanged = onPositionChanged;

            Title = "DewDock_Clock";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;
            ShowActivated = false;

            BuildUI();
            ApplySettings();
            UpdateClockText();

            if (previewOnly) return;

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) =>
            {
                ApplyClickThrough();
                NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
            };

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) =>
            {
                UpdateClockText();
                if (IsVisible && WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                    NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
                }
            };
            _timer.Start();
        }

        private void BuildUI()
        {
            var sp = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0))
            };

            _timeText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromArgb(250, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.58, Color = Colors.Black }
            };

            _dateText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromArgb(238, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, -10, 0, 0),
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.62, Color = Colors.Black }
            };

            sp.Children.Add(_timeText);
            sp.Children.Add(_dateText);

            sp.MouseLeftButtonDown += (s, e) =>
            {
                if (!_cfg.ClockLocked && e.ButtonState == MouseButtonState.Pressed)
                {
                    try
                    {
                        DragMove();
                        double sw = Math.Max(1.0, SystemParameters.PrimaryScreenWidth);
                        double sh = Math.Max(1.0, SystemParameters.PrimaryScreenHeight);
                        _cfg.ClockCenterXPercent = Math.Max(0.02, Math.Min(0.98, (Left + Width / 2.0) / sw));
                        _cfg.ClockTopPercent = Math.Max(0.0, Math.Min(0.95, Top / sh));
                        if (_onPositionChanged != null) _onPositionChanged();
                        NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
                    }
                    catch { }
                }
            };

            Content = sp;
        }

        public void ApplySettings()
        {
            FontWeight timeW = FontWeights.Bold;
            FontWeight dateW = FontWeights.SemiBold;
            string fontFace = "Segoe UI";
            if (string.Equals(_cfg.ClockWeight, "Light", StringComparison.OrdinalIgnoreCase))
            {
                fontFace = "Segoe UI Light";
                timeW = FontWeights.Light;
                dateW = FontWeights.Normal;
            }
            else if (string.Equals(_cfg.ClockWeight, "Regular", StringComparison.OrdinalIgnoreCase))
            {
                fontFace = "Segoe UI";
                timeW = FontWeights.Normal;
                dateW = FontWeights.Normal;
            }

            double sz = Math.Max(48, Math.Min(140, _cfg.ClockFontSize));
            _timeText.FontFamily = new FontFamily(fontFace);
            _timeText.FontSize = sz;
            _timeText.FontWeight = timeW;

            _dateText.FontFamily = new FontFamily(_cfg.ClockDateLocale == "ZH" ? "Microsoft YaHei UI" : fontFace);
            _dateText.FontSize = Math.Max(12, Math.Round(sz * 0.175));
            _dateText.FontWeight = dateW;
            _dateText.Margin = new Thickness(0, -Math.Round(sz * 0.10), 0, 0);

            Color col = ParseClockColor(_cfg.ClockColor);
            _timeText.Foreground = new SolidColorBrush(Color.FromArgb(250, col.R, col.G, col.B));
            _dateText.Foreground = new SolidColorBrush(Color.FromArgb(238, col.R, col.G, col.B));
            double luma = 0.299 * col.R + 0.587 * col.G + 0.114 * col.B;
            if (luma < 110.0)
            {
                _timeText.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.55, Color = Colors.White };
                _dateText.Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Opacity = 0.58, Color = Colors.White };
            }
            else
            {
                _timeText.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.58, Color = Colors.Black };
                _dateText.Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.62, Color = Colors.Black };
            }

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Width = Math.Min(sw - 40, Math.Max(420, sz * 4.8));
            Height = sz * 1.85 + 34;
            double cx = sw * Math.Max(0.02, Math.Min(0.98, _cfg.ClockCenterXPercent));
            Left = Math.Max(8, Math.Min(sw - Width - 8, cx - Width / 2.0));
            Top = Math.Max(8, Math.Min(sh - Height - 8, sh * Math.Max(0.0, Math.Min(0.95, _cfg.ClockTopPercent))));

            UpdateClockText();
            ApplyClickThrough();
        }

        public static Color ParseClockColor(string hex)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    string s = hex.Trim();
                    if (!s.StartsWith("#")) s = "#" + s;
                    object obj = ColorConverter.ConvertFromString(s);
                    if (obj is Color) return (Color)obj;
                }
            }
            catch { }
            return Colors.White;
        }

        public void UpdateClockText()
        {
            DateTime now = DateTime.Now;
            _timeText.Text = now.ToString("HH:mm");
            if (string.Equals(_cfg.ClockDateLocale, "ZH", StringComparison.OrdinalIgnoreCase))
            {
                string[] weekdays = { "星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六" };
                _dateText.Text = string.Format("{0}年{1}月{2}日  {3}", now.Year, now.Month, now.Day, weekdays[(int)now.DayOfWeek]);
            }
            else
            {
                _dateText.Text = now.ToString("dddd, dd MMMM yyyy.", CultureInfo.GetCultureInfo("en-US"));
            }
        }

        public void ApplyClickThrough()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                NativeWin32.SetClickThrough(hwnd, _cfg.ClockLocked);
                Cursor = _cfg.ClockLocked ? Cursors.Arrow : Cursors.SizeAll;
            }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeWin32.SetClickThrough(hwnd, _cfg.ClockLocked);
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
