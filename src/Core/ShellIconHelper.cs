using System;
using System.Collections.Generic;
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

        private struct CachedEntry<T>
        {
            public long StampTicks;
            public long FileLength;
            public T Value;
        }

        private class ShortcutMeta
        {
            public string TargetPath;
            public string IconLocation;
            public bool IsDirectoryTarget;
        }

        private static readonly object _cacheLock = new object();
        private static readonly Dictionary<string, CachedEntry<BitmapSource>> _iconCache =
            new Dictionary<string, CachedEntry<BitmapSource>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CachedEntry<ShortcutMeta>> _shortcutCache =
            new Dictionary<string, CachedEntry<ShortcutMeta>>(StringComparer.OrdinalIgnoreCase);
        [ThreadStatic]
        private static dynamic _wshShell;

        private static dynamic GetWshShell()
        {
            if (_wshShell == null)
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null) _wshShell = Activator.CreateInstance(shellType);
            }
            return _wshShell;
        }

        private static void GetFileStamp(string path, out long ticks, out long length)
        {
            ticks = 0; length = -1;
            try
            {
                if (File.Exists(path))
                {
                    var fi = new FileInfo(path);
                    ticks = fi.LastWriteTimeUtc.Ticks;
                    length = fi.Length;
                }
                else if (Directory.Exists(path))
                {
                    var di = new DirectoryInfo(path);
                    ticks = di.LastWriteTimeUtc.Ticks;
                    length = -2;
                }
            }
            catch { }
        }

        public static void InvalidateIconCache(string path = null)
        {
            lock (_cacheLock)
            {
                if (string.IsNullOrEmpty(path))
                {
                    _iconCache.Clear();
                    _shortcutCache.Clear();
                    return;
                }
                string norm = path.Trim();
                string prefix = norm + "|";
                var badIcons = _iconCache.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var k in badIcons) _iconCache.Remove(k);
                _shortcutCache.Remove(norm);
            }
        }

        private static ShortcutMeta GetShortcutMeta(string lnkPath)
        {
            if (string.IsNullOrEmpty(lnkPath) || !lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;
            long ticks, len;
            GetFileStamp(lnkPath, out ticks, out len);
            lock (_cacheLock)
            {
                CachedEntry<ShortcutMeta> hit;
                if (_shortcutCache.TryGetValue(lnkPath, out hit) && hit.StampTicks == ticks && hit.FileLength == len)
                    return hit.Value;
            }
            ShortcutMeta meta = null;
            try
            {
                dynamic shell = GetWshShell();
                if (shell != null)
                {
                    dynamic sc = shell.CreateShortcut(lnkPath);
                    string target = ((string)sc.TargetPath) ?? "";
                    string iconLoc = ((string)sc.IconLocation) ?? "";
                    bool isDir = !string.IsNullOrEmpty(target) && Directory.Exists(target);
                    meta = new ShortcutMeta { TargetPath = target, IconLocation = iconLoc, IsDirectoryTarget = isDir };
                }
            }
            catch { }
            if (meta != null)
            {
                lock (_cacheLock)
                {
                    _shortcutCache[lnkPath] = new CachedEntry<ShortcutMeta> { StampTicks = ticks, FileLength = len, Value = meta };
                }
            }
            return meta;
        }

        public static bool IsFolderShortcut(string lnkPath)
        {
            var meta = GetShortcutMeta(lnkPath);
            return meta != null && meta.IsDirectoryTarget;
        }

        private static BitmapSource TryLoadDirectIcoOrTarget(string lnkPath, out string resolvedTarget)
        {
            resolvedTarget = null;
            var meta = GetShortcutMeta(lnkPath);
            if (meta == null) return null;

            string target = meta.TargetPath;
            string iconLoc = meta.IconLocation;
            if (!string.IsNullOrEmpty(target) && (File.Exists(target) || Directory.Exists(target))) resolvedTarget = target;

            try
            {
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
            if (string.IsNullOrEmpty(path)) return CreateFallbackGlyphIcon("APP", System.Windows.Media.Color.FromRgb(75, 130, 220));

            long ticks, len;
            GetFileStamp(path, out ticks, out len);
            string cacheKey = path + "|" + pixelSize;
            lock (_cacheLock)
            {
                CachedEntry<BitmapSource> cached;
                if (_iconCache.TryGetValue(cacheKey, out cached) && cached.StampTicks == ticks && cached.FileLength == len && cached.Value != null)
                    return cached.Value;
            }

            BitmapSource result = ExtractHighResIconUncached(path, pixelSize);
            if (result != null)
            {
                if (result.CanFreeze && !result.IsFrozen) result.Freeze();
                lock (_cacheLock)
                {
                    _iconCache[cacheKey] = new CachedEntry<BitmapSource> { StampTicks = ticks, FileLength = len, Value = result };
                }
            }
            return result;
        }

        private static BitmapSource ExtractHighResIconUncached(string path, int pixelSize)
        {
            string resolvedTarget;
            BitmapSource directIco = TryLoadDirectIcoOrTarget(path, out resolvedTarget);
            if (directIco != null) return directIco;

            // Prefer target executable or folder when no explicit .ico so we avoid shortcut arrow overlays
            string queryPath = (!string.IsNullOrEmpty(resolvedTarget) &&
                (resolvedTarget.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || Directory.Exists(resolvedTarget)))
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

                // Pass 1: standard full-canvas alpha bounds (handles unbordered tiny icons)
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
                if (side < (int)(Math.Min(w, h) * 0.68))
                {
                    return CropSquareAround(fmt, w, h, minX, minY, maxX, maxY);
                }

                // Pass 2: detect Windows 11 legacy "tiny 32px icon centered inside a faint 1px 256x256 border box"
                int borderSkip = Math.Max(8, Math.Min(w, h) / 16);
                int inMinX = w, inMinY = h, inMaxX = -1, inMaxY = -1;
                int ringOpaque = 0, ringTotal = 0;
                int ringInner = Math.Max(borderSkip + 12, Math.Min(w, h) / 4);

                for (int y = borderSkip; y < h - borderSkip; y++)
                {
                    int row = y * stride;
                    bool inYRing = (y < ringInner || y >= h - ringInner);
                    for (int x = borderSkip; x < w - borderSkip; x++)
                    {
                        byte a = px[row + x * 4 + 3];
                        bool inRing = inYRing || (x < ringInner || x >= w - ringInner);
                        if (inRing)
                        {
                            ringTotal++;
                            if (a > 24) ringOpaque++;
                        }
                        if (a > 28)
                        {
                            if (x < inMinX) inMinX = x;
                            if (x > inMaxX) inMaxX = x;
                            if (y < inMinY) inMinY = y;
                            if (y > inMaxY) inMaxY = y;
                        }
                    }
                }

                if (inMaxX > inMinX && inMaxY > inMinY && ringTotal > 0)
                {
                    int inSide = Math.Max(inMaxX - inMinX + 1, inMaxY - inMinY + 1);
                    double ringDensity = (double)ringOpaque / ringTotal;
                    if (inSide < (int)(Math.Min(w, h) * 0.56) && ringDensity < 0.03)
                    {
                        return CropSquareAround(fmt, w, h, inMinX, inMinY, inMaxX, inMaxY);
                    }
                }

                // Pass 3: gentle optical margin trim for padded vector/folder icons (e.g. fill ~75%x89% vs Explorer ~88%x100%)
                int bw = maxX - minX + 1;
                int bh = maxY - minY + 1;
                int minDim = Math.Min(w, h);
                if (side <= (int)(minDim * 0.92) && Math.Min(bw, bh) <= (int)(minDim * 0.80) && side > (int)(minDim * 0.25))
                {
                    int pad = Math.Max(1, (int)(side * 0.02));
                    int cropSize = Math.Min(minDim, side + pad * 2);
                    int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
                    int x1 = Math.Max(0, Math.Min(w - cropSize, cx - cropSize / 2));
                    int y1 = Math.Max(0, Math.Min(h - cropSize, cy - cropSize / 2));
                    return new CroppedBitmap(fmt, new Int32Rect(x1, y1, cropSize, cropSize));
                }
                return src;
            }
            catch { return src; }
        }

        private static BitmapSource CropSquareAround(BitmapSource fmt, int w, int h, int minX, int minY, int maxX, int maxY)
        {
            int side = Math.Max(maxX - minX + 1, maxY - minY + 1);
            int pad = Math.Max(2, (int)(side * 0.07));
            int cropSize = Math.Min(Math.Min(w, h), side + pad * 2);
            int cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
            int x1 = Math.Max(0, Math.Min(w - cropSize, cx - cropSize / 2));
            int y1 = Math.Max(0, Math.Min(h - cropSize, cy - cropSize / 2));
            return new CroppedBitmap(fmt, new Int32Rect(x1, y1, cropSize, cropSize));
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
                    FlowDirection.LeftToRight, new Typeface(new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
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
            try
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    Icon assoc = Icon.ExtractAssociatedIcon(exePath);
                    if (assoc != null) return assoc;
                }
            }
            catch { }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var bg = new SolidBrush(System.Drawing.Color.FromArgb(255, 28, 33, 44)))
                    g.FillRectangle(bg, 2, 2, 28, 28);
                var cols = new[]
                {
                    System.Drawing.Color.FromArgb(255, 56, 189, 248),
                    System.Drawing.Color.FromArgb(255, 52, 211, 153),
                    System.Drawing.Color.FromArgb(255, 129, 140, 248),
                    System.Drawing.Color.FromArgb(255, 244, 114, 182)
                };
                for (int i = 0; i < 4; i++)
                {
                    using (var b = new SolidBrush(cols[i]))
                        g.FillRectangle(b, 5 + i * 6, 11, 4, 5);
                }
                using (var line = new SolidBrush(System.Drawing.Color.FromArgb(200, 255, 255, 255)))
                    g.FillRectangle(line, 5, 19, 22, 2);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
