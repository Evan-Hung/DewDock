using System;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DewDock.Core;
using Forms = System.Windows.Forms;

namespace DewDock.UI
{
    /// <summary>
    /// Compact top-right liquid-glass Mini Status Bar (stays strictly top-right, away from centered Fly Island, no duplicate clock!).
    /// Features: Network status, Volume scroll/mute, Auto-hidden Battery (laptops only), Launchpad, Quick Search, Control Center.
    /// </summary>
    public class MiniStatusBarWindow : Window
    {
        private const int WM_APPCOMMAND = 0x0319;
        private const int APPCOMMAND_VOLUME_MUTE = 0x80000;
        private const int APPCOMMAND_VOLUME_DOWN = 0x90000;
        private const int APPCOMMAND_VOLUME_UP = 0xA0000;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageW(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly DockWindow _dock;
        private readonly bool _previewOnly;
        private TextBlock _netIcon;
        private TextBlock _batText;
        private Border _batPill;
        private DispatcherTimer _pollTimer;

        public MiniStatusBarWindow(DockWindow dock, bool previewOnly = false)
        {
            _dock = dock;
            _previewOnly = previewOnly;

            Title = "DewDock_MiniStatusBar";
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

            RebuildUI();

            if (previewOnly) return;

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) =>
            {
                PositionTopRight();
                NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
            };
            _pollTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
            _pollTimer.Tick += (s, e) =>
            {
                UpdateLiveStatus();
                if (IsVisible && WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                    NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle);
                }
            };
            _pollTimer.Start();
            UpdateLiveStatus();
        }

        public void RebuildUI()
        {
            string st = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            Brush pillBg = (st == "MaterialYou")
                ? new SolidColorBrush(Color.FromArgb(178, 46, 36, 82))
                : new SolidColorBrush(Color.FromArgb(172, 24, 28, 44));
            Brush pillRim = new SolidColorBrush(Color.FromArgb(115, 242, 238, 255));
            Brush fg = new SolidColorBrush(Color.FromArgb(242, 255, 255, 255));
            Brush hoverBg = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));

            var shell = new Border
            {
                CornerRadius = new CornerRadius(15),
                Background = pillBg,
                BorderBrush = pillRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(4),
                Padding = new Thickness(8, 3, 8, 3)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Func<string, string, Action, Border> makeBtn = (glyph, tip, onClick) =>
            {
                var tb = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Segoe UI"),
                    FontSize = 12.5,
                    Foreground = fg,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                var b = new Border
                {
                    MinWidth = 26, Height = 24,
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(5, 0, 5, 0),
                    Margin = new Thickness(1, 0, 1, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = tip,
                    Child = tb
                };
                b.MouseEnter += (s, e) => b.Background = hoverBg;
                b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
                b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                b.MouseLeftButtonUp += (s, e) => { if (onClick != null) onClick(); e.Handled = true; };
                return b;
            };

            // Battery (auto-hidden on desktops with no battery!)
            _batText = new TextBlock { Text = "100%", FontSize = 11.2, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
            _batPill = new Border
            {
                Height = 24, CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(1, 0, 1, 0),
                Background = Brushes.Transparent, ToolTip = "电池电量",
                Child = _batText,
                Visibility = Visibility.Collapsed
            };
            row.Children.Add(_batPill);

            // Network status
            var netBtn = makeBtn("📶", "网络状态（点击打开网络设置）", () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:network") { UseShellExecute = true }); } catch { }
            });
            _netIcon = (TextBlock)netBtn.Child;
            row.Children.Add(netBtn);

            // Volume button (Click = Mute/Unmute, Mouse Wheel = Volume Up/Down!)
            var volBtn = makeBtn("🔊", "音量（滚轮调节 · 点击静音）", () => SendVolumeCommand(APPCOMMAND_VOLUME_MUTE));
            volBtn.PreviewMouseWheel += (s, e) =>
            {
                SendVolumeCommand(e.Delta > 0 ? APPCOMMAND_VOLUME_UP : APPCOMMAND_VOLUME_DOWN);
                e.Handled = true;
            };
            row.Children.Add(volBtn);

            // Launchpad 9-dot
            row.Children.Add(makeBtn("⊞", "应用启动台 (Alt+Shift+L)", () => { if (_dock != null) _dock.ToggleLaunchpad(); }));

            // Quick Search (opens Launchpad ready to type)
            row.Children.Add(makeBtn("🔍", "快速搜索应用", () => { if (_dock != null) _dock.ToggleLaunchpad(); }));

            // Control Center
            row.Children.Add(makeBtn("⚙", "DewDock 控制中心 (Alt+Shift+S)", () => { if (_dock != null) _dock.ToggleControlCenter(); }));

            shell.Child = row;
            Content = shell;
            if (!_previewOnly) PositionTopRight();
        }

        public void PositionTopRight()
        {
            UpdateLayout();
            double sw = SystemParameters.PrimaryScreenWidth;
            double w = ActualWidth > 10 ? ActualWidth : 186;
            Left = Math.Max(8, sw - w - 12);
            Top = 4;
        }

        private void SendVolumeCommand(int cmd)
        {
            try
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                if (h != IntPtr.Zero) SendMessageW(h, WM_APPCOMMAND, h, new IntPtr(cmd));
            }
            catch { }
        }

        private void UpdateLiveStatus()
        {
            try
            {
                bool netOk = NetworkInterface.GetIsNetworkAvailable();
                if (_netIcon != null) _netIcon.Opacity = netOk ? 1.0 : 0.42;

                var ps = Forms.SystemInformation.PowerStatus;
                bool hasBattery = (ps.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery) == 0;
                if (_batPill != null)
                {
                    if (hasBattery)
                    {
                        int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                        bool charging = ps.PowerLineStatus == Forms.PowerLineStatus.Online;
                        _batText.Text = (charging ? "⚡" : "") + pct + "%";
                        _batPill.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        _batPill.Visibility = Visibility.Collapsed;
                    }
                }
                PositionTopRight();
            }
            catch { }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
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
            fe.Measure(new Size(400, 80));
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
