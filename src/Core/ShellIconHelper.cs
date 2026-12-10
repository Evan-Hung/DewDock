using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DewDock.Core
{
    public static class ShellIconHelper
    {
        [ComImport]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage([In, MarshalAs(UnmanagedType.Struct)] SIZE size, [In] int flags, [Out] out IntPtr phbm);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx; public int cy; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath, IntPtr pbc,
            [In] ref Guid riid, [Out, MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private const int SIIGBF_BIGGERSIZEOK = 0x01;
        private const int SIIGBF_ICONONLY = 0x04;

        public static bool IsFolderShortcut(string lnkPath)
        {
            if (!lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic sc = shell.CreateShortcut(lnkPath);
                string target = (string)sc.TargetPath;
                if (!string.IsNullOrEmpty(target) && Directory.Exists(target)) return true;
            }
            catch { }
            return false;
        }

        private static BitmapSource TryLoadDirectIcoOrTarget(string lnkPath, out string resolvedTarget)
        {
            resolvedTarget = null;
            if (!lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return null;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic sc = shell.CreateShortcut(lnkPath);
                string iconLoc = (string)sc.IconLocation;
                string target = (string)sc.TargetPath;
                if (!string.IsNullOrEmpty(target) && File.Exists(target)) resolvedTarget = target;

                if (!string.IsNullOrEmpty(iconLoc))
                {
                    int comma = iconLoc.LastIndexOf(',');
                    string iconFile = (comma > 0) ? iconLoc.Substring(0, comma).Trim() : iconLoc.Trim();
                    iconFile = Environment.ExpandEnvironmentVariables(iconFile);
                    if (!string.IsNullOrEmpty(iconFile) && iconFile.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(iconFile))
                    {
                        using (var fs = File.OpenRead(iconFile))
                        {
                            var dec = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                            BitmapFrame best = dec.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).FirstOrDefault();
                            if (best != null) { best.Freeze(); return best; }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static BitmapSource GetHighResIcon(string path, int pixelSize = 256)
        {
            string resolvedTarget;
            BitmapSource directIco = TryLoadDirectIcoOrTarget(path, out resolvedTarget);
            if (directIco != null) return directIco;

            // Prefer target executable when no explicit .ico so we avoid shortcut arrow overlays
            string queryPath = (!string.IsNullOrEmpty(resolvedTarget) && resolvedTarget.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                ? resolvedTarget : path;

            BitmapSource img = QueryShellImage(queryPath, pixelSize);
            if (img != null) return img;
            if (queryPath != path)
            {
                img = QueryShellImage(path, pixelSize);
                if (img != null) return img;
            }

            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(path))
                {
                    if (ico != null)
                    {
                        BitmapSource bs = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bs.Freeze();
                        return bs;
                    }
                }
            }
            catch { }
            return CreateFallbackGlyphIcon("APP", System.Windows.Media.Color.FromRgb(75, 130, 220));
        }

        private static BitmapSource QueryShellImage(string path, int pixelSize)
        {
            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
                IShellItemImageFactory factory;
                int hr = SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory);
                if (hr == 0 && factory != null)
                {
                    SIZE sz = new SIZE { cx = pixelSize, cy = pixelSize };
                    hr = factory.GetImage(sz, SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, out hBitmap);
                    if (hr != 0 || hBitmap == IntPtr.Zero) hr = factory.GetImage(sz, SIIGBF_BIGGERSIZEOK, out hBitmap);
                    Marshal.ReleaseComObject(factory);
                    if (hr == 0 && hBitmap != IntPtr.Zero)
                    {
                        BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(
                            hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bs = AutoTrimTinyLegacyIcon(bs);
                        bs.Freeze();
                        return bs;
                    }
                }
            }
            catch { }
            finally { if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap); }
            return null;
        }

        private static BitmapSource AutoTrimTinyLegacyIcon(BitmapSource src)
        {
            try
            {
                var fmt = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
                int w = fmt.PixelWidth, h = fmt.PixelHeight;
                if (w < 64 || h < 64) return src;
                int stride = w * 4;
                byte[] px = new byte[stride * h];
                fmt.CopyPixels(px, stride, 0);

                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        if (px[row + x * 4 + 3] > 20)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
                if (maxX <= minX || maxY <= minY) return src;
                int side = Math.Max(maxX - minX + 1, maxY - minY + 1);
                if (side >= (int)(Math.Min(w, h) * 0.68)) return src;

                int pad = Math.Max(2, (int)(side * 0.08));
                int cropSize = Math.Min(Math.Min(w, h), side + pad * 2);
                int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
                int x1 = Math.Max(0, Math.Min(w - cropSize, cx - cropSize / 2));
                int y1 = Math.Max(0, Math.Min(h - cropSize, cy - cropSize / 2));
                return new CroppedBitmap(fmt, new Int32Rect(x1, y1, cropSize, cropSize));
            }
            catch { return src; }
        }

        public static BitmapSource CreateFallbackGlyphIcon(string label, System.Windows.Media.Color bg)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var brush = new LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(230, bg.R, bg.G, bg.B),
                    System.Windows.Media.Color.FromArgb(245, (byte)(bg.R * 0.7), (byte)(bg.G * 0.7), (byte)(bg.B * 0.7)), 90);
                dc.DrawRoundedRectangle(brush, new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 255, 255, 255)), 2), new Rect(12, 12, 104, 104), 24, 24);
                var ft = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, new Typeface(new System.Windows.Media.FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    34, System.Windows.Media.Brushes.White, 1.0);
                dc.DrawText(ft, new System.Windows.Point(64 - ft.Width / 2, 64 - ft.Height / 2));
            }
            var rtb = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static BitmapSource CreateSettingsToggleIcon()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var white = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 255, 255, 255));
                var dark = new SolidColorBrush(System.Windows.Media.Color.FromArgb(178, 22, 26, 34));
                var border = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(95, 255, 255, 255)), 2.5);
                dc.DrawRoundedRectangle(dark, border, new Rect(10, 10, 108, 108), 26, 26);
                dc.DrawRoundedRectangle(white, null, new Rect(30, 38, 68, 16), 8, 8);
                dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 45, 55)), null, new System.Windows.Point(40, 46), 5.5, 5.5);
                dc.DrawRoundedRectangle(white, null, new Rect(30, 74, 68, 16), 8, 8);
                dc.DrawEllipse(new SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 45, 55)), null, new System.Windows.Point(88, 82), 5.5, 5.5);
            }
            var rtb = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static BitmapSource CreateLaunchpadIcon()
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(
                    System.Windows.Media.Color.FromArgb(228, 56, 72, 98),
                    System.Windows.Media.Color.FromArgb(242, 28, 38, 54), 90);
                var border = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 255, 255, 255)), 2.5);
                dc.DrawRoundedRectangle(bg, border, new Rect(10, 10, 108, 108), 26, 26);
                var dot = new SolidColorBrush(System.Windows.Media.Color.FromArgb(242, 255, 255, 255));
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        dc.DrawRoundedRectangle(dot, null, new Rect(31 + c * 24, 31 + r * 24, 16, 16), 4, 4);
            }
            var rtb = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static Icon CreateTrayIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var br = new SolidBrush(System.Drawing.Color.FromArgb(255, 10, 132, 255)))
                    g.FillEllipse(br, 2, 2, 28, 28);
                using (var w = new SolidBrush(System.Drawing.Color.White))
                {
                    g.FillRectangle(w, 8, 11, 16, 3);
                    g.FillRectangle(w, 8, 18, 16, 3);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
