using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DewDock.Core
{
    public class AppConfig
    {
        public const string AppVersion = "1.3.5";

        // Dock settings
        public double IconSize = 52.0;
        public double BottomOffset = 78.0;
        public double HorizontalOffset = 0.0;
        public bool AllowFreeDrag = false;
        public int VisibleCount = 12;
        public bool FrequentOnly = false;
        public bool ShowBackdropPill = false;
        public double ReflectionOpacity = 0.76;
        public string ReflectionStyle = "Crisp";    // "Crisp" (classic sharp mirror) or "Soft" (Gaussian feathered)
        public double ScrollBarSensitivity = 0.70; // 0.25 ~ 2.50 (lower = finer control)
        public string LeftPinnedApp2 = "";         // Optional shortcut path or app name replacing Task Manager on left slot 2

        // Built-in Desktop Clock settings (zero Rainmeter dependency!)
        public bool ShowClock = true;
        public double ClockCenterXPercent = 0.50; // 50% = horizontally centered on primary screen
        public double ClockTopPercent = 0.15;     // 15% from top of primary screen
        public double ClockFontSize = 92.0;       // 48 ~ 140
        public string ClockColor = "#FFFFFF";     // Hex "#RRGGBB" (white/black/custom)
        public string ClockWeight = "Bold";       // "Light", "Regular", "Bold"
        public string ClockDateLocale = "EN";     // "EN" or "ZH"
        public bool ClockLocked = true;           // true = click-through & immovable!

        // Theme & Typography ("MaterialYou", "LiquidGlass", "MonoCoral", "PastelBento", "IrisMist", "Dark", "Light")
        public string Theme = "MaterialYou";
        public string FontPreset = "Soft";        // "Soft" (Noto/DengXian), "Rounded" (YouYuan), "Classic" (YaHei)

        // General behavior
        public bool FocusRunningApp = true;       // true = click focuses existing window (Shift+Click opens new); false = always launch new
        public bool AutoHideTaskbar = true;
        public bool HideDesktopIcons = true;
        public bool IncludePublicDesktop = true;
        public bool ExcludeFolderShortcuts = true;
        public string ArchiveAppsDir = "";        // Optional folder for archived/infrequent apps (default: <appRoot>\archive_apps)

        // v1.3.0 Desktop Widgets, Mini Status Bar, Genie Animation, Running Dots & Auto-Update
        public bool ShowWeatherWidget = true;
        public bool ShowAnalogClockWidget = true;
        public bool ShowMiniStatusBar = true;
        public string WeatherCity = "Auto";
        public double WeatherLat = 0.0;
        public double WeatherLon = 0.0;
        public bool WidgetsLocked = false;
        public double WidgetsRightMargin = 22.0;
        public double WidgetsTopMargin = 46.0;
        public double WeatherLeft = -1.0;
        public double WeatherTop = -1.0;
        public double AnalogClockLeft = -1.0;
        public double AnalogClockTop = -1.0;
        public bool EnableGenieAnimation = true;
        public bool ShowRunningDots = true;
        public bool AutoCheckUpdates = true;
        public string IgnoredUpdateVersion = "";

        public static AppConfig Load(string path)
        {
            var cfg = new AppConfig();
            try
            {
                if (!File.Exists(path)) return cfg;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    var parts = line.Split(new[] { '=' }, 2);
                    if (parts.Length != 2) continue;
                    string k = parts[0].Trim(), v = parts[1].Trim();
                    switch (k)
                    {
                        case "IconSize": double.TryParse(v, out cfg.IconSize); break;
                        case "BottomOffset": double.TryParse(v, out cfg.BottomOffset); break;
                        case "HorizontalOffset": double.TryParse(v, out cfg.HorizontalOffset); break;
                        case "AllowFreeDrag": bool.TryParse(v, out cfg.AllowFreeDrag); break;
                        case "VisibleCount": int.TryParse(v, out cfg.VisibleCount); break;
                        case "FrequentOnly": bool.TryParse(v, out cfg.FrequentOnly); break;
                        case "ShowBackdropPill": bool.TryParse(v, out cfg.ShowBackdropPill); break;
                        case "ReflectionOpacity": double.TryParse(v, out cfg.ReflectionOpacity); break;
                        case "ReflectionStyle": if (!string.IsNullOrWhiteSpace(v)) cfg.ReflectionStyle = v.Trim(); break;
                        case "ScrollBarSensitivity": double.TryParse(v, out cfg.ScrollBarSensitivity); break;
                        case "LeftPinnedApp2": cfg.LeftPinnedApp2 = v; break;
                        case "ShowClock": bool.TryParse(v, out cfg.ShowClock); break;
                        case "ClockCenterXPercent": double.TryParse(v, out cfg.ClockCenterXPercent); break;
                        case "ClockTopPercent": double.TryParse(v, out cfg.ClockTopPercent); break;
                        case "ClockFontSize": double.TryParse(v, out cfg.ClockFontSize); break;
                        case "ClockColor": if (!string.IsNullOrWhiteSpace(v)) cfg.ClockColor = v.Trim(); break;
                        case "ClockWeight": cfg.ClockWeight = v; break;
                        case "ClockDateLocale": cfg.ClockDateLocale = v; break;
                        case "ClockLocked": bool.TryParse(v, out cfg.ClockLocked); break;
                        case "Theme": cfg.Theme = v; break;
                        case "FontPreset": cfg.FontPreset = v; break;
                        case "FocusRunningApp": bool.TryParse(v, out cfg.FocusRunningApp); break;
                        case "AutoHideTaskbar": bool.TryParse(v, out cfg.AutoHideTaskbar); break;
                        case "HideDesktopIcons": bool.TryParse(v, out cfg.HideDesktopIcons); break;
                        case "IncludePublicDesktop": bool.TryParse(v, out cfg.IncludePublicDesktop); break;
                        case "ExcludeFolderShortcuts": bool.TryParse(v, out cfg.ExcludeFolderShortcuts); break;
                        case "ArchiveAppsDir": cfg.ArchiveAppsDir = v; break;
                        case "ShowWeatherWidget": bool.TryParse(v, out cfg.ShowWeatherWidget); break;
                        case "ShowAnalogClockWidget": bool.TryParse(v, out cfg.ShowAnalogClockWidget); break;
                        case "ShowMiniStatusBar": bool.TryParse(v, out cfg.ShowMiniStatusBar); break;
                        case "WeatherCity": if (!string.IsNullOrWhiteSpace(v)) cfg.WeatherCity = v.Trim(); break;
                        case "WeatherLat": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cfg.WeatherLat); break;
                        case "WeatherLon": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cfg.WeatherLon); break;
                        case "WidgetsLocked": bool.TryParse(v, out cfg.WidgetsLocked); break;
                        case "WidgetsRightMargin": double.TryParse(v, out cfg.WidgetsRightMargin); break;
                        case "WidgetsTopMargin": double.TryParse(v, out cfg.WidgetsTopMargin); break;
                        case "WeatherLeft": double.TryParse(v, out cfg.WeatherLeft); break;
                        case "WeatherTop": double.TryParse(v, out cfg.WeatherTop); break;
                        case "AnalogClockLeft": double.TryParse(v, out cfg.AnalogClockLeft); break;
                        case "AnalogClockTop": double.TryParse(v, out cfg.AnalogClockTop); break;
                        case "EnableGenieAnimation": bool.TryParse(v, out cfg.EnableGenieAnimation); break;
                        case "ShowRunningDots": bool.TryParse(v, out cfg.ShowRunningDots); break;
                        case "AutoCheckUpdates": bool.TryParse(v, out cfg.AutoCheckUpdates); break;
                        case "IgnoredUpdateVersion": cfg.IgnoredUpdateVersion = v; break;
                    }
                }
            }
            catch { }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var sb = new StringBuilder();
                sb.AppendLine("# DewDock Configuration (Human & AI-DIY Friendly)");
                sb.AppendLine("IconSize=" + IconSize);
                sb.AppendLine("BottomOffset=" + BottomOffset);
                sb.AppendLine("HorizontalOffset=" + HorizontalOffset);
                sb.AppendLine("AllowFreeDrag=" + AllowFreeDrag);
                sb.AppendLine("VisibleCount=" + VisibleCount);
                sb.AppendLine("FrequentOnly=" + FrequentOnly);
                sb.AppendLine("ShowBackdropPill=" + ShowBackdropPill);
                sb.AppendLine("ReflectionOpacity=" + ReflectionOpacity);
                sb.AppendLine("ReflectionStyle=" + (string.IsNullOrWhiteSpace(ReflectionStyle) ? "Crisp" : ReflectionStyle));
                sb.AppendLine("ScrollBarSensitivity=" + ScrollBarSensitivity.ToString("F2"));
                sb.AppendLine("LeftPinnedApp2=" + (LeftPinnedApp2 ?? ""));
                sb.AppendLine("ShowClock=" + ShowClock);
                sb.AppendLine("ClockCenterXPercent=" + ClockCenterXPercent.ToString("F3"));
                sb.AppendLine("ClockTopPercent=" + ClockTopPercent.ToString("F3"));
                sb.AppendLine("ClockFontSize=" + ClockFontSize);
                sb.AppendLine("ClockColor=" + (string.IsNullOrWhiteSpace(ClockColor) ? "#FFFFFF" : ClockColor));
                sb.AppendLine("ClockWeight=" + ClockWeight);
                sb.AppendLine("ClockDateLocale=" + ClockDateLocale);
                sb.AppendLine("ClockLocked=" + ClockLocked);
                sb.AppendLine("Theme=" + (Theme ?? "MaterialYou"));
                sb.AppendLine("FontPreset=" + (FontPreset ?? "Soft"));
                sb.AppendLine("FocusRunningApp=" + FocusRunningApp);
                sb.AppendLine("AutoHideTaskbar=" + AutoHideTaskbar);
                sb.AppendLine("HideDesktopIcons=" + HideDesktopIcons);
                sb.AppendLine("IncludePublicDesktop=" + IncludePublicDesktop);
                sb.AppendLine("ExcludeFolderShortcuts=" + ExcludeFolderShortcuts);
                sb.AppendLine("ArchiveAppsDir=" + (ArchiveAppsDir ?? ""));
                sb.AppendLine("ShowWeatherWidget=" + ShowWeatherWidget);
                sb.AppendLine("ShowAnalogClockWidget=" + ShowAnalogClockWidget);
                sb.AppendLine("ShowMiniStatusBar=" + ShowMiniStatusBar);
                sb.AppendLine("WeatherCity=" + (string.IsNullOrWhiteSpace(WeatherCity) ? "Auto" : WeatherCity));
                sb.AppendLine("WeatherLat=" + WeatherLat.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("WeatherLon=" + WeatherLon.ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("WidgetsLocked=" + WidgetsLocked);
                sb.AppendLine("WidgetsRightMargin=" + WidgetsRightMargin.ToString("F1"));
                sb.AppendLine("WidgetsTopMargin=" + WidgetsTopMargin.ToString("F1"));
                sb.AppendLine("WeatherLeft=" + WeatherLeft.ToString("F1"));
                sb.AppendLine("WeatherTop=" + WeatherTop.ToString("F1"));
                sb.AppendLine("AnalogClockLeft=" + AnalogClockLeft.ToString("F1"));
                sb.AppendLine("AnalogClockTop=" + AnalogClockTop.ToString("F1"));
                sb.AppendLine("EnableGenieAnimation=" + EnableGenieAnimation);
                sb.AppendLine("ShowRunningDots=" + ShowRunningDots);
                sb.AppendLine("AutoCheckUpdates=" + AutoCheckUpdates);
                sb.AppendLine("IgnoredUpdateVersion=" + (IgnoredUpdateVersion ?? ""));
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    public static class ListFileStore
    {
        public static List<string> ReadLines(string path)
        {
            try
            {
                if (!File.Exists(path)) return new List<string>();
                return File.ReadAllLines(path, Encoding.UTF8)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith("#"))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch { return new List<string>(); }
        }

        public static void WriteLines(string path, string headerComment, IEnumerable<string> items)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string> { "# " + headerComment };
                lines.AddRange(items);
                File.WriteAllLines(path, lines, new UTF8Encoding(true));
            }
            catch { }
        }
    }

    public class LaunchpadGroup
    {
        public string Name;
        public List<string> Apps = new List<string>();
    }

    public static class GroupFileStore
    {
        public static List<LaunchpadGroup> Load(string path)
        {
            var result = new List<LaunchpadGroup>();
            try
            {
                if (!File.Exists(path)) return result;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    var parts = line.Split('|');
                    if (parts.Length == 0) continue;
                    string gName = parts[0].Trim();
                    if (string.IsNullOrEmpty(gName)) continue;
                    var grp = new LaunchpadGroup { Name = gName };
                    for (int i = 1; i < parts.Length; i++)
                    {
                        string app = parts[i].Trim();
                        if (!string.IsNullOrEmpty(app) && !grp.Apps.Any(x => string.Equals(x, app, StringComparison.OrdinalIgnoreCase)))
                            grp.Apps.Add(app);
                    }
                    result.Add(grp);
                }
            }
            catch { }
            return result;
        }

        public static void Save(string path, List<LaunchpadGroup> groups)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string> { "# DewDock Custom Launchpad Groups (Format: GroupName|App1|App2|...)" };
                foreach (var g in groups)
                {
                    if (string.IsNullOrWhiteSpace(g.Name)) continue;
                    string safeName = g.Name.Trim().Replace("|", "-");
                    var apps = g.Apps.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim().Replace("|", "-"));
                    lines.Add(safeName + "|" + string.Join("|", apps));
                }
                File.WriteAllLines(path, lines, new UTF8Encoding(true));
            }
            catch { }
        }
    }

    public static class AliasFileStore
    {
        public static Dictionary<string, string> Load(string path)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(path)) return dict;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        dict[k] = v;
                }
            }
            catch { }
            return dict;
        }

        public static void Save(string path, Dictionary<string, string> aliases)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var lines = new List<string> { "# DewDock Display Name Aliases (Non-destructive; format: OriginalName=CustomName)" };
                foreach (var kv in aliases.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                        lines.Add(kv.Key.Trim() + "=" + kv.Value.Trim());
                }
                File.WriteAllLines(path, lines, new UTF8Encoding(true));
            }
            catch { }
        }
    }
}
