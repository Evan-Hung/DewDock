using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DewDock.Core;

namespace DewDock.UI
{
    /// <summary>
    /// Native WPF 24-slice Bezier Genie Funnel Animator (0% idle CPU, mid-flight reversible!).
    /// Captures the target window via PrintWindow and smoothly warps it into/out of its Dock icon.
    /// </summary>
    public static class GenieAnimator
    {
        private const int Slices = 24;
        private const double DurationSec = 0.28;
        private const uint PW_RENDERFULLCONTENT = 0x00000002;

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private class ActiveGenie
        {
            public IntPtr TargetHwnd;
            public Window Overlay;
            public Canvas Stage;
            public List<Image> StripImages = new List<Image>();
            public Rect WinDipRect;
            public Point IconDipCenter;
            public double IconSize;
            public double Progress;      // 0 = full window, 1 = inside Dock icon
            public int Direction;        // +1 = minimizing into Dock, -1 = restoring from Dock
            public Stopwatch Clock = new Stopwatch();
            public long LastTicks;
            public Action OnFinishedMinimize;
            public Action OnFinishedRestore;
            public bool Disposed;
        }

        private static readonly Dictionary<IntPtr, ActiveGenie> _active = new Dictionary<IntPtr, ActiveGenie>();
        private static readonly Dictionary<IntPtr, BitmapSource> _lastSnapshots = new Dictionary<IntPtr, BitmapSource>();
        private static readonly Dictionary<IntPtr, Rect> _lastWinRects = new Dictionary<IntPtr, Rect>();

        public static bool IsAnimating(IntPtr hwnd) { return _active.ContainsKey(hwnd); }

        /// <summary>
        /// If this window is currently mid-Genie animation, reverses it instantaneously!
        /// </summary>
        public static bool TryReverseActive(IntPtr hwnd, Action onFinishedMinimize, Action onFinishedRestore)
        {
            ActiveGenie g;
            if (!_active.TryGetValue(hwnd, out g) || g.Disposed) return false;
            g.Direction = -g.Direction;
            if (onFinishedMinimize != null) g.OnFinishedMinimize = onFinishedMinimize;
            if (onFinishedRestore != null) g.OnFinishedRestore = onFinishedRestore;
            return true;
        }

        public static bool AnimateMinimizeToDock(IntPtr hwnd, Point iconDipCenter, double iconSize, Action onDone)
        {
            if (TryReverseActive(hwnd, onDone, null)) return true;

            Rect winDip;
            var bmp = CaptureWindowBitmap(hwnd, out winDip);
            if (bmp == null || winDip.Width < 40 || winDip.Height < 40)
            {
                if (onDone != null) onDone();
                return false;
            }
            _lastSnapshots[hwnd] = bmp;
            _lastWinRects[hwnd] = winDip;

            // Hide real window cleanly right before animation starts so there's zero double ghost!
            NativeWin32.ShowWindowAsync(hwnd, 6 /* SW_MINIMIZE */);
            StartGenie(hwnd, bmp, winDip, iconDipCenter, iconSize, startProgress: 0.0, direction: +1, onMin: onDone, onRest: () => NativeWin32.BringWindowToFront(hwnd));
            return true;
        }

        public static bool AnimateRestoreFromDock(IntPtr hwnd, Point iconDipCenter, double iconSize, Action onDone)
        {
            if (TryReverseActive(hwnd, null, onDone)) return true;

            BitmapSource bmp;
            Rect winDip;
            if (!_lastSnapshots.TryGetValue(hwnd, out bmp) || !_lastWinRects.TryGetValue(hwnd, out winDip) || bmp == null)
            {
                if (onDone != null) onDone();
                return false;
            }

            StartGenie(hwnd, bmp, winDip, iconDipCenter, iconSize, startProgress: 1.0, direction: -1, onMin: () => NativeWin32.ShowWindowAsync(hwnd, 6), onRest: onDone);
            return true;
        }

        private static void StartGenie(IntPtr hwnd, BitmapSource bmp, Rect winDip, Point iconDip, double iconSize,
            double startProgress, int direction, Action onMin, Action onRest)
        {
            var stage = new Canvas { Background = Brushes.Transparent, IsHitTestVisible = false };
            var ov = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                Left = SystemParameters.VirtualScreenLeft,
                Top = SystemParameters.VirtualScreenTop,
                Width = SystemParameters.VirtualScreenWidth,
                Height = SystemParameters.VirtualScreenHeight,
                Content = stage
            };
            ov.SourceInitialized += (s, e) =>
            {
                IntPtr h = new WindowInteropHelper(ov).Handle;
                NativeWin32.SetClickThrough(h, true);
            };

            var g = new ActiveGenie
            {
                TargetHwnd = hwnd,
                Overlay = ov,
                Stage = stage,
                WinDipRect = winDip,
                IconDipCenter = iconDip,
                IconSize = iconSize,
                Progress = startProgress,
                Direction = direction,
                OnFinishedMinimize = onMin,
                OnFinishedRestore = onRest
            };

            int pw = bmp.PixelWidth, ph = bmp.PixelHeight;
            for (int i = 0; i < Slices; i++)
            {
                int y0 = (int)Math.Floor(i * (double)ph / Slices);
                int y1 = (int)Math.Ceiling((i + 1) * (double)ph / Slices);
                int sh = Math.Max(1, Math.Min(ph - y0, y1 - y0));
                var crop = new CroppedBitmap(bmp, new Int32Rect(0, y0, pw, sh));
                crop.Freeze();
                var img = new Image { Source = crop, Stretch = Stretch.Fill, IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.LowQuality);
                stage.Children.Add(img);
                g.StripImages.Add(img);
            }

            _active[hwnd] = g;
            UpdateSlices(g);
            ov.Show();

            g.Clock.Start();
            g.LastTicks = g.Clock.ElapsedTicks;

            EventHandler onFrame = null;
            onFrame = (s, e) =>
            {
                if (g.Disposed)
                {
                    CompositionTarget.Rendering -= onFrame;
                    return;
                }
                long now = g.Clock.ElapsedTicks;
                double dt = (now - g.LastTicks) / (double)Stopwatch.Frequency;
                g.LastTicks = now;
                if (dt > 0.06) dt = 0.06;

                g.Progress += g.Direction * (dt / DurationSec);
                if (g.Progress >= 1.0 && g.Direction > 0)
                {
                    g.Progress = 1.0;
                    UpdateSlices(g);
                    CompositionTarget.Rendering -= onFrame;
                    FinishGenie(g, minimized: true);
                    return;
                }
                if (g.Progress <= 0.0 && g.Direction < 0)
                {
                    g.Progress = 0.0;
                    UpdateSlices(g);
                    CompositionTarget.Rendering -= onFrame;
                    FinishGenie(g, minimized: false);
                    return;
                }
                UpdateSlices(g);
            };
            CompositionTarget.Rendering += onFrame;
        }

        private static void FinishGenie(ActiveGenie g, bool minimized)
        {
            if (g.Disposed) return;
            g.Disposed = true;
            _active.Remove(g.TargetHwnd);
            try { g.Overlay.Close(); } catch { }
            if (minimized)
            {
                if (g.OnFinishedMinimize != null) g.OnFinishedMinimize();
            }
            else
            {
                if (g.OnFinishedRestore != null) g.OnFinishedRestore();
            }
        }

        private static void UpdateSlices(ActiveGenie g)
        {
            double p = Math.Max(0.0, Math.Min(1.0, g.Progress));
            // Smooth cubic ease-in-out
            double ep = p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2.0;

            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double wx = g.WinDipRect.Left - vLeft;
            double wy = g.WinDipRect.Top - vTop;
            double ww = g.WinDipRect.Width;
            double wh = g.WinDipRect.Height;

            double tx = g.IconDipCenter.X - vLeft;
            double ty = g.IconDipCenter.Y - vTop;
            double targetW = Math.Max(14.0, g.IconSize * 0.52);

            // Genie magic: bottom slices pinch inward first (phase 0..0.65), then whole column slides down into Dock (phase 0.20..1.0)
            double slide = Math.Max(0.0, Math.Min(1.0, (ep - 0.14) / 0.86));
            double curTop = wy + (ty - wy) * slide;
            double curBot = (wy + wh) + (ty - (wy + wh)) * Math.Min(1.0, ep * 1.18);
            double curH = Math.Max(4.0, curBot - curTop);

            for (int i = 0; i < Slices; i++)
            {
                double u0 = i / (double)Slices;
                double u1 = (i + 1) / (double)Slices;
                double uMid = (u0 + u1) * 0.5;

                // S-curve funnel pinch: bottom (uMid=1) pinches hardest, top (uMid=0) trails gracefully
                double pinch = Math.Max(0.0, Math.Min(1.0, ep * 1.42 - (1.0 - uMid) * 0.45));
                double sPinch = pinch * pinch * (3.0 - 2.0 * pinch);

                double leftEdge = wx + (tx - targetW * 0.5 - wx) * sPinch;
                double rightEdge = (wx + ww) + (tx + targetW * 0.5 - (wx + ww)) * sPinch;
                double sliceW = Math.Max(2.0, rightEdge - leftEdge);
                double sliceTop = curTop + u0 * curH;
                double sliceH = Math.Max(1.5, (u1 - u0) * curH + 0.8);

                var img = g.StripImages[i];
                Canvas.SetLeft(img, leftEdge);
                Canvas.SetTop(img, sliceTop);
                img.Width = sliceW;
                img.Height = sliceH;
                img.Opacity = Math.Max(0.08, 1.0 - Math.Pow(ep, 2.4) * 0.85);
            }
        }

        private static BitmapSource CaptureWindowBitmap(IntPtr hwnd, out Rect winDipRect)
        {
            winDipRect = Rect.Empty;
            try
            {
                RECT rc;
                if (!GetWindowRect(hwnd, out rc)) return null;
                int pw = rc.Right - rc.Left;
                int ph = rc.Bottom - rc.Top;
                if (pw < 60 || ph < 60 || pw > 6000 || ph > 4000) return null;

                double dpiX = 1.0, dpiY = 1.0;
                try
                {
                    using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    {
                        dpiX = g.DpiX / 96.0;
                        dpiY = g.DpiY / 96.0;
                    }
                }
                catch { }
                winDipRect = new Rect(rc.Left / dpiX, rc.Top / dpiY, pw / dpiX, ph / dpiY);

                using (var bmp = new System.Drawing.Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        bool ok = PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT);
                        if (!ok) ok = PrintWindow(hwnd, hdc, 0);
                        g.ReleaseHdc(hdc);
                        if (!ok)
                        {
                            try { g.CopyFromScreen(rc.Left, rc.Top, 0, 0, new System.Drawing.Size(pw, ph)); }
                            catch { return null; }
                        }
                    }
                    IntPtr hBmp = bmp.GetHbitmap();
                    try
                    {
                        var src = Imaging.CreateBitmapSourceFromHBitmap(hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        return src;
                    }
                    finally { DeleteObject(hBmp); }
                }
            }
            catch { return null; }
        }
    }
}
