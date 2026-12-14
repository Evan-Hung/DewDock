using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace DewDock.Core
{
    public static class NativeWin32
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_HOTKEY = 0x0312;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOSIZE = 0x0001;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_SHIFT = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd, hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string cls, string title);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("shell32.dll")]
        public static extern uint SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        private const int SW_SHOWMAXIMIZED = 3;
        private const int SW_SHOWMINNOACTIVE = 7;
        private const int SW_RESTORE = 9;
        private const uint GW_OWNER = 4;
        private static readonly List<Tuple<IntPtr, bool>> _zenHiddenWindows = new List<Tuple<IntPtr, bool>>();

        /// <summary>
        /// Toggles Zen Clear-Screen mode: minimizes all open app windows (without closing anything!)
        /// while keeping DewDock, Desktop Clock, and Fly Island visible; press again to restore all windows intact.
        /// Returns true if windows were cleared, false if windows were restored.
        /// </summary>
        public static bool ToggleZenClearScreen(params IntPtr[] excludeHwnds)
        {
            var stillValid = new List<Tuple<IntPtr, bool>>();
            bool anyStillIconic = false;
            foreach (var pair in _zenHiddenWindows)
            {
                if (IsWindow(pair.Item1))
                {
                    stillValid.Add(pair);
                    if (IsIconic(pair.Item1)) anyStillIconic = true;
                }
            }

            if (stillValid.Count > 0 && anyStillIconic)
            {
                for (int i = stillValid.Count - 1; i >= 0; i--)
                {
                    IntPtr h = stillValid[i].Item1;
                    bool wasMax = stillValid[i].Item2;
                    if (IsIconic(h)) ShowWindowAsync(h, wasMax ? SW_SHOWMAXIMIZED : SW_RESTORE);
                }
                _zenHiddenWindows.Clear();
                return false;
            }

            _zenHiddenWindows.Clear();
            var excludeSet = new HashSet<IntPtr>(excludeHwnds ?? new IntPtr[0]);
            uint myPid = (uint)Process.GetCurrentProcess().Id;

            EnumWindows((h, l) =>
            {
                if (excludeSet.Contains(h)) return true;
                if (!IsWindowVisible(h) || IsIconic(h)) return true;

                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == myPid) return true;

                long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
                if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;

                int cloaked = 0;
                try { DwmGetWindowAttribute(h, 14, out cloaked, 4); } catch { }
                if (cloaked != 0) return true;

                var clsSb = new StringBuilder(64);
                GetClassName(h, clsSb, 64);
                string cls = clsSb.ToString();
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" ||
                    cls == "Shell_SecondaryTrayWnd" || cls == "Windows.UI.Core.CoreWindow" ||
                    cls == "NotifyIconOverflowWindow" || cls == "TopLevelWindowForOverflowXamlIsland")
                    return true;

                try
                {
                    using (var proc = Process.GetProcessById((int)pid))
                    {
                        string pn = (proc.ProcessName ?? "").ToLowerInvariant();
                        if (pn.Contains("fly-island") || pn.Contains("flyisland") || pn.Contains("rainmeter"))
                            return true;
                    }
                }
                catch { }

                var titleSb = new StringBuilder(128);
                GetWindowText(h, titleSb, 128);
                if (titleSb.Length == 0) return true;

                _zenHiddenWindows.Add(Tuple.Create(h, IsZoomed(h)));
                ShowWindowAsync(h, SW_SHOWMINNOACTIVE);
                return true;
            }, IntPtr.Zero);

            return _zenHiddenWindows.Count > 0;
        }

        public static void PinWindowToDesktopBottom(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static void SetClickThrough(IntPtr hwnd, bool clickThrough)
        {
            if (hwnd == IntPtr.Zero) return;
            long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            style |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            if (clickThrough) style |= WS_EX_TRANSPARENT;
            else style &= ~WS_EX_TRANSPARENT;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
        }

        public static void SetTaskbarAutoHide(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3", true))
                {
                    if (key != null)
                    {
                        byte[] bytes = key.GetValue("Settings") as byte[];
                        if (bytes != null && bytes.Length > 8)
                        {
                            bytes[8] = enable ? (byte)3 : (byte)2;
                            key.SetValue("Settings", bytes, RegistryValueKind.Binary);
                        }
                    }
                }
            }
            catch { }

            try
            {
                var abd = new APPBARDATA
                {
                    cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA)),
                    hWnd = FindWindow("Shell_TrayWnd", null),
                    lParam = (IntPtr)(enable ? 1 : 0)
                };
                SHAppBarMessage(0x0000000A, ref abd); // ABM_SETSTATE
            }
            catch { }
        }

        public static bool AreDesktopIconsHidden()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("HideIcons");
                        if (v != null && Convert.ToInt32(v) == 1) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void SetDesktopIconsHidden(bool hide)
        {
            bool currentlyHidden = AreDesktopIconsHidden();
            if (currentlyHidden == hide) return;

            IntPtr defView = IntPtr.Zero;
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero) defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                EnumWindows((hWnd, lParam) =>
                {
                    IntPtr p = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (p != IntPtr.Zero) { defView = p; return false; }
                    return true;
                }, IntPtr.Zero);
            }
            if (defView != IntPtr.Zero)
            {
                // Instant toggle without restarting Explorer!
                SendMessage(defView, 0x0111, (IntPtr)0x7402, IntPtr.Zero);
                return;
            }
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", true))
                {
                    if (key != null) key.SetValue("HideIcons", hide ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static string GetLiveDesktopPath()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", false))
                {
                    if (key != null)
                    {
                        string raw = key.GetValue("Desktop") as string;
                        if (!string.IsNullOrWhiteSpace(raw))
                        {
                            string expanded = Environment.ExpandEnvironmentVariables(raw.Trim());
                            if (Directory.Exists(expanded)) return expanded;
                        }
                    }
                }
            }
            catch { }
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        public static bool IsAutoStartEnabled()
        {
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return File.Exists(Path.Combine(startup, "DewDock.lnk"));
        }

        public static void SetAutoStart(bool enable, string exePath)
        {
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string lnkPath = Path.Combine(startup, "DewDock.lnk");
                if (!enable)
                {
                    if (File.Exists(lnkPath)) File.Delete(lnkPath);
                    return;
                }
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic sc = shell.CreateShortcut(lnkPath);
                sc.TargetPath = exePath;
                sc.WorkingDirectory = Path.GetDirectoryName(exePath);
                sc.Description = "DewDock Floating Reflection Dock & Desktop Clock";
                sc.Save();
            }
            catch { }
        }

        public static void EnsureFirstRunBackup(string backupDir)
        {
            try
            {
                Directory.CreateDirectory(backupDir);
                string layoutReg = Path.Combine(backupDir, "OriginalDesktopLayout.reg");
                if (!File.Exists(layoutReg))
                {
                    var psi = new ProcessStartInfo("reg.exe", "export \"HKCU\\Software\\Microsoft\\Windows\\Shell\\Bags\\1\\Desktop\" \"" + layoutReg + "\" /y")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi)) { if (p != null) p.WaitForExit(3000); }
                }
                string stateFile = Path.Combine(backupDir, "OriginalState.txt");
                if (!File.Exists(stateFile))
                {
                    bool hidden = AreDesktopIconsHidden();
                    File.WriteAllText(stateFile, "HideIcons=" + (hidden ? "1" : "0") + "\r\nTaskbarAutoHide=0\r\n");
                }
            }
            catch { }
        }
    }
}
