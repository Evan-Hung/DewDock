using System;
using System.Diagnostics;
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
using DewDock.UI;

namespace DewDock.Core
{
    public class UpdateInfo
    {
        public string TagName = "";
        public string Version = "";
        public string Title = "";
        public string Notes = "";
        public string HtmlUrl = "https://github.com/Evan-Hung/DewDock/releases/latest";
        public string ExeDownloadUrl = "";
    }

    /// <summary>
    /// Lightweight background GitHub release checker & safe in-place updater (zero external dependencies).
    /// </summary>
    public static class UpdateService
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/Evan-Hung/DewDock/releases/latest";
        private const string LatestReleaseWeb = "https://github.com/Evan-Hung/DewDock/releases/latest";

        public static void CheckForUpdatesAsync(string currentVersion, Action<UpdateInfo, string> onCompleted)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    UpdateInfo info = null;
                    string lastErr = "";

                    // 1) Try GitHub REST API (gives full release notes when IP is not rate-limited)
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApi);
                        req.UserAgent = "DewDock/" + currentVersion;
                        req.Accept = "application/vnd.github+json";
                        req.Timeout = 6000;
                        req.ReadWriteTimeout = 6000;
                        using (var resp = (HttpWebResponse)req.GetResponse())
                        using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        {
                            info = ParseReleaseJson(sr.ReadToEnd());
                        }
                    }
                    catch (Exception ex) { lastErr = ex.Message; }

                    // 2) Fallback: Web 302 redirect on /releases/latest (immune to 60/hr shared-proxy 403 rate limit!)
                    if (info == null || string.IsNullOrEmpty(info.Version))
                    {
                        try
                        {
                            info = CheckViaWebRedirect(currentVersion);
                        }
                        catch (Exception ex2)
                        {
                            if (string.IsNullOrEmpty(lastErr)) lastErr = ex2.Message;
                        }
                    }

                    if (info == null || string.IsNullOrEmpty(info.Version))
                    {
                        if (onCompleted != null) onCompleted(null, "检查更新失败：" + (string.IsNullOrEmpty(lastErr) ? "未获取到版本信息" : lastErr));
                        return;
                    }

                    if (CompareVersions(info.Version, currentVersion) > 0)
                    {
                        if (onCompleted != null) onCompleted(info, "");
                    }
                    else
                    {
                        if (onCompleted != null) onCompleted(null, "当前已是最新版本 v" + currentVersion);
                    }
                }
                catch (Exception ex)
                {
                    if (onCompleted != null) onCompleted(null, "检查更新失败：" + ex.Message);
                }
            });
        }

        private static UpdateInfo CheckViaWebRedirect(string currentVersion)
        {
            var req = (HttpWebRequest)WebRequest.Create(LatestReleaseWeb);
            req.UserAgent = "DewDock/" + currentVersion;
            req.AllowAutoRedirect = false;
            req.Timeout = 7000;
            req.ReadWriteTimeout = 7000;
            string location = "";
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                location = resp.Headers["Location"] ?? "";
                if (string.IsNullOrEmpty(location) && resp.ResponseUri != null)
                    location = resp.ResponseUri.ToString();
            }
            var m = Regex.Match(location, "/releases/tag/([^/?#\\s]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string tag = m.Groups[1].Value.Trim();
            string ver = tag.TrimStart('v', 'V');
            return new UpdateInfo
            {
                TagName = tag,
                Version = ver,
                Title = "DewDock " + tag,
                Notes = "检测到新版本 " + tag + "。\n点击下方「一键更新并重启」将自动下载最新版 DewDock.exe 并原地替换重启。",
                HtmlUrl = "https://github.com/Evan-Hung/DewDock/releases/tag/" + tag,
                ExeDownloadUrl = "https://github.com/Evan-Hung/DewDock/releases/download/" + tag + "/DewDock.exe"
            };
        }

        public static int CompareVersions(string a, string b)
        {
            int[] va = ParseVerParts(a);
            int[] vb = ParseVerParts(b);
            for (int i = 0; i < 3; i++)
            {
                if (va[i] != vb[i]) return va[i].CompareTo(vb[i]);
            }
            return 0;
        }

        private static int[] ParseVerParts(string v)
        {
            int[] res = { 0, 0, 0 };
            if (string.IsNullOrWhiteSpace(v)) return res;
            string clean = v.Trim().TrimStart('v', 'V');
            int dash = clean.IndexOf('-');
            if (dash > 0) clean = clean.Substring(0, dash);
            string[] parts = clean.Split('.');
            for (int i = 0; i < Math.Min(3, parts.Length); i++)
            {
                int n;
                if (int.TryParse(parts[i], out n)) res[i] = n;
            }
            return res;
        }

        private static UpdateInfo ParseReleaseJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            string tag = MatchJsonString(json, "tag_name");
            if (string.IsNullOrEmpty(tag)) return null;
            var info = new UpdateInfo
            {
                TagName = tag,
                Version = tag.Trim().TrimStart('v', 'V'),
                Title = MatchJsonString(json, "name"),
                Notes = CleanMarkdown(MatchJsonString(json, "body")),
                HtmlUrl = MatchJsonString(json, "html_url")
            };
            if (string.IsNullOrEmpty(info.HtmlUrl))
                info.HtmlUrl = "https://github.com/Evan-Hung/DewDock/releases/latest";

            // Find DewDock.exe browser_download_url
            var m = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"(https://[^\"]+/DewDock\\.exe)\"", RegexOptions.IgnoreCase);
            if (m.Success) info.ExeDownloadUrl = UnescapeJson(m.Groups[1].Value);
            return info;
        }

        private static string MatchJsonString(string json, string key)
        {
            var m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return m.Success ? UnescapeJson(m.Groups[1].Value) : "";
        }

        private static string UnescapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char c = s[++i];
                    if (c == 'n') sb.Append('\n');
                    else if (c == 'r') { }
                    else if (c == 't') sb.Append("  ");
                    else if (c == '"') sb.Append('"');
                    else if (c == '\\') sb.Append('\\');
                    else if (c == '/') sb.Append('/');
                    else if (c == 'u' && i + 4 < s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                    }
                    else sb.Append(c);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static string CleanMarkdown(string md)
        {
            if (string.IsNullOrWhiteSpace(md)) return "包含体验优化与问题修复。";
            string s = Regex.Replace(md, @"(?m)^#{1,4}\s*", "");
            s = s.Replace("**", "").Replace("`", "");
            var lines = s.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            int kept = 0;
            foreach (var raw in lines)
            {
                string ln = raw.Trim();
                if (string.IsNullOrEmpty(ln)) continue;
                if (ln.StartsWith("下载说明")) break;
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(ln);
                kept++;
                if (kept >= 6) break;
            }
            return sb.Length > 0 ? sb.ToString() : "包含体验优化与问题修复。";
        }

        public static void ShowUpdateDialog(UpdateInfo info, string currentVersion, string currentExePath, Action<string> onSkipVersion, Action onBeforeExit)
        {
            var win = new Window
            {
                Title = "DewDock 发现新版本",
                Width = 420,
                SizeToContent = SizeToContent.Height,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Topmost = true,
                ShowInTaskbar = false,
                ResizeMode = ResizeMode.NoResize,
                FontFamily = AppleTheme.FontCN
            };
            AppleTheme.ApplySoftTypography(win);

            var card = new Border
            {
                CornerRadius = new CornerRadius(20),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                Padding = new Thickness(18, 16, 18, 16),
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 7, Opacity = AppleTheme.IsLight ? 0.20 : 0.50, Color = Colors.Black }
            };
            var sp = new StackPanel();

            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.Children.Add(new TextBlock
            {
                Text = "发现新版本  v" + currentVersion + " → v" + info.Version,
                FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            var closeX = new TextBlock { Text = "✕", FontSize = 12, Foreground = AppleTheme.TextSecondary, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            closeX.MouseLeftButtonUp += (s, e) => win.Close();
            Grid.SetColumn(closeX, 1); hdr.Children.Add(closeX);
            sp.Children.Add(hdr);

            var notesBox = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = AppleTheme.CardBg,
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            notesBox.Child = new TextBlock
            {
                Text = info.Notes,
                FontSize = 12.2, Foreground = AppleTheme.TextPrimary,
                TextWrapping = TextWrapping.Wrap, LineHeight = 19
            };
            sp.Children.Add(notesBox);

            var statusTb = new TextBlock
            {
                Text = "",
                FontSize = 11.5, Foreground = AppleTheme.AccentText,
                Margin = new Thickness(2, 0, 2, 8), Visibility = Visibility.Collapsed
            };
            sp.Children.Add(statusTb);

            var btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Func<string, bool, Action, Border> makeBtn = (txt, primary, act) =>
            {
                var b = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(13, 7, 13, 7),
                    Cursor = Cursors.Hand,
                    Background = primary ? AppleTheme.Accent : AppleTheme.CardBg,
                    Child = new TextBlock
                    {
                        Text = txt, FontSize = 12.2, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = primary ? Brushes.White : AppleTheme.TextPrimary
                    }
                };
                b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                b.MouseLeftButtonUp += (s, e) => { act(); e.Handled = true; };
                return b;
            };

            var bSkip = makeBtn("跳过此版本", false, () =>
            {
                if (onSkipVersion != null) onSkipVersion(info.Version);
                win.Close();
            });
            var bWeb = makeBtn("查看更新", false, () =>
            {
                try { Process.Start(new ProcessStartInfo(info.HtmlUrl) { UseShellExecute = true }); } catch { }
                win.Close();
            });
            bool downloading = false;
            var bUp = makeBtn("一键更新并重启", true, () =>
            {
                if (downloading) return;
                if (string.IsNullOrEmpty(info.ExeDownloadUrl) || string.IsNullOrEmpty(currentExePath) || !File.Exists(currentExePath))
                {
                    try { Process.Start(new ProcessStartInfo(info.HtmlUrl) { UseShellExecute = true }); } catch { }
                    win.Close();
                    return;
                }
                downloading = true;
                statusTb.Text = "正在下载新版 DewDock.exe...";
                statusTb.Visibility = Visibility.Visible;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string err;
                    bool ok = DownloadAndStageUpdate(info.ExeDownloadUrl, currentExePath, out err);
                    win.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!ok)
                        {
                            downloading = false;
                            statusTb.Text = "下载失败：" + err;
                            statusTb.Foreground = AppleTheme.AppleRed;
                            return;
                        }
                        statusTb.Text = "下载完成，正在自动替换并重启...";
                        win.Close();
                        if (onBeforeExit != null) onBeforeExit();
                    }));
                });
            });

            Grid.SetColumn(bSkip, 0);
            Grid.SetColumn(bWeb, 2);
            Grid.SetColumn(bUp, 4);
            btnRow.Children.Add(bSkip);
            btnRow.Children.Add(bWeb);
            btnRow.Children.Add(bUp);
            sp.Children.Add(btnRow);

            card.Child = sp;
            win.Content = card;
            win.KeyDown += (s, e) => { if (e.Key == Key.Escape) win.Close(); };
            card.MouseLeftButtonDown += (s, e) => { try { win.DragMove(); } catch { } };
            win.Show();
            win.Activate();
        }

        private static bool DownloadAndStageUpdate(string downloadUrl, string currentExePath, out string err)
        {
            err = "";
            try
            {
                string dir = Path.GetDirectoryName(currentExePath);
                string exeName = Path.GetFileName(currentExePath);
                string newExePath = Path.Combine(dir, "DewDock_update_new.exe");
                string batPath = Path.Combine(dir, "dewdock_auto_update.bat");

                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "DewDock-Updater");
                    wc.DownloadFile(downloadUrl, newExePath);
                }
                var fi = new FileInfo(newExePath);
                if (!fi.Exists || fi.Length < 100000)
                {
                    err = "下载文件异常（体积过小）";
                    try { File.Delete(newExePath); } catch { }
                    return false;
                }
                byte[] magic = new byte[2];
                using (var fs = File.OpenRead(newExePath)) fs.Read(magic, 0, 2);
                if (magic[0] != (byte)'M' || magic[1] != (byte)'Z')
                {
                    err = "下载文件不是有效的 Windows 程序";
                    try { File.Delete(newExePath); } catch { }
                    return false;
                }

                // Pure ASCII CRLF self-updating batch script (zero Chinese encoding issues!)
                string bat = string.Join("\r\n", new[]
                {
                    "@echo off",
                    "setlocal",
                    "cd /d \"%~dp0\"",
                    "timeout /t 1 /nobreak >nul",
                    "taskkill /F /IM \"" + exeName + "\" >nul 2>&1",
                    "timeout /t 1 /nobreak >nul",
                    "move /Y \"DewDock_update_new.exe\" \"" + exeName + "\" >nul",
                    "if errorlevel 1 (",
                    "    timeout /t 2 /nobreak >nul",
                    "    move /Y \"DewDock_update_new.exe\" \"" + exeName + "\" >nul",
                    ")",
                    "start \"\" \"%~dp0" + exeName + "\"",
                    "del \"%~f0\" >nul 2>&1",
                    ""
                });
                File.WriteAllText(batPath, bat, Encoding.ASCII);
                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + batPath + "\"")
                {
                    WorkingDirectory = dir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
        }
    }
}
