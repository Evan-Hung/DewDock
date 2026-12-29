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

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int awareness);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch { }
            try { if (SetProcessDpiAwareness(2) == 0) return; } catch { }
            try { SetProcessDPIAware(); } catch { }
        }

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
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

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

        private static string GetProcessExePath(uint pid)
        {
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
                if (hProc != IntPtr.Zero)
                {
                    var sb = new StringBuilder(1024);
                    int len = sb.Capacity;
                    if (QueryFullProcessImageName(hProc, 0, sb, ref len) && len > 0)
                        return sb.ToString();
                }
            }
            catch { }
            finally { if (hProc != IntPtr.Zero) CloseHandle(hProc); }
            return null;
        }

        private static string ParseSquirrelProcessStart(string args)
        {
            if (string.IsNullOrWhiteSpace(args)) return null;
            int idx = args.IndexOf("--processStart", StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
            string rest = args.Substring(idx + 14).TrimStart();
            if (string.IsNullOrEmpty(rest)) return null;
            if (rest.StartsWith("\""))
            {
                int endQ = rest.IndexOf('"', 1);
                return (endQ > 1) ? rest.Substring(1, endQ - 1) : rest.Trim('"');
            }
            int sp = rest.IndexOf(' ');
            return (sp > 0) ? rest.Substring(0, sp) : rest;
        }

        public static bool BringWindowToFront(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return false;
            try
            {
                if (IsIconic(hWnd)) ShowWindow(hWnd, SW_RESTORE);
                AllowSetForegroundWindow(-1);

                IntPtr fg = GetForegroundWindow();
                if (fg == hWnd) return true;

                uint dummy;
                uint curTid = GetCurrentThreadId();
                uint fgTid = (fg != IntPtr.Zero) ? GetWindowThreadProcessId(fg, out dummy) : 0;
                uint tgtTid = GetWindowThreadProcessId(hWnd, out dummy);
                bool attFg = false, attTgt = false;
                try
                {
                    if (fgTid != 0 && fgTid != curTid) attFg = AttachThreadInput(curTid, fgTid, true);
                    if (tgtTid != 0 && tgtTid != curTid && tgtTid != fgTid) attTgt = AttachThreadInput(curTid, tgtTid, true);
                    BringWindowToTop(hWnd);
                    SetForegroundWindow(hWnd);
                }
                finally
                {
                    if (attTgt) AttachThreadInput(curTid, tgtTid, false);
                    if (attFg) AttachThreadInput(curTid, fgTid, false);
                }
                return true;
            }
            catch { return false; }
        }

        private static bool AreInRelatedAppFolder(string pathA, string pathB)
        {
            try
            {
                string dirA = (Path.GetDirectoryName(pathA) ?? "").TrimEnd('\\');
                string dirB = (Path.GetDirectoryName(pathB) ?? "").TrimEnd('\\');
                if (string.IsNullOrEmpty(dirA) || string.IsNullOrEmpty(dirB)) return false;
                if (string.Equals(dirA, dirB, StringComparison.OrdinalIgnoreCase)) return true;
                if (dirA.StartsWith(dirB + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                if (dirB.StartsWith(dirA + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                string parentA = Path.GetDirectoryName(dirA);
                string parentB = Path.GetDirectoryName(dirB);
                if (!string.IsNullOrEmpty(parentA) && string.Equals(parentA, parentB, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Searches for an existing visible/minimized top-level window matching the target app and brings it to front.
        /// Returns true if an existing window was activated; returns false if the app is not open (or hidden in tray).
        /// </summary>
        public static bool TryFocusRunningApp(string resolvedExePath, string targetArgs, string appName, bool matchExplorerWindow = false)
        {
            IntPtr h = FindRunningAppWindow(resolvedExePath, targetArgs, appName, matchExplorerWindow);
            return (h != IntPtr.Zero) && BringWindowToFront(h);
        }

        public static IntPtr FindRunningAppWindow(string resolvedExePath, string targetArgs, string appName, bool matchExplorerWindow = false)
        {
            uint myPid = (uint)Process.GetCurrentProcess().Id;

            if (matchExplorerWindow)
            {
                IntPtr explorerHwnd = IntPtr.Zero;
                EnumWindows((h, l) =>
                {
                    if (!IsWindowVisible(h)) return true;
                    long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                    if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
                    if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                    int cloaked = 0;
                    try { DwmGetWindowAttribute(h, 14, out cloaked, 4); } catch { }
                    if (cloaked != 0) return true;
                    var clsSb = new StringBuilder(64);
                    GetClassName(h, clsSb, 64);
                    if (clsSb.ToString() == "CabinetWClass")
                    {
                        explorerHwnd = h;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
                return explorerHwnd;
            }

            string targetFull = "";
            string targetExeFile = "";
            bool isLauncherStub = false;
            var candidateProcNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(resolvedExePath))
            {
                targetFull = resolvedExePath.Trim().Trim('"');
                targetExeFile = Path.GetFileName(targetFull) ?? "";
                string procNoExt = Path.GetFileNameWithoutExtension(targetFull) ?? "";

                if (string.Equals(targetExeFile, "Update.exe", StringComparison.OrdinalIgnoreCase))
                {
                    string squirrelExe = ParseSquirrelProcessStart(targetArgs);
                    if (!string.IsNullOrEmpty(squirrelExe))
                    {
                        targetExeFile = Path.GetFileName(squirrelExe);
                        procNoExt = Path.GetFileNameWithoutExtension(squirrelExe);
                        targetFull = ""; // Squirrel runs from versioned app-x.y.z subfolder
                        isLauncherStub = true;
                    }
                }
                else if (string.Equals(targetExeFile, "explorer.exe", StringComparison.OrdinalIgnoreCase))
                {
                    // Shell/UWP shortcut via explorer.exe: never match generic File Explorer windows
                    targetFull = "";
                    targetExeFile = "";
                    procNoExt = "";
                }

                if (!string.IsNullOrEmpty(procNoExt))
                {
                    candidateProcNames.Add(procNoExt);
                    if (procNoExt.EndsWith("Launcher", StringComparison.OrdinalIgnoreCase) && procNoExt.Length > 8)
                    {
                        candidateProcNames.Add(procNoExt.Substring(0, procNoExt.Length - 8));
                        isLauncherStub = true;
                    }
                }
            }

            bool hasRealTargetFile = !string.IsNullOrEmpty(targetFull) && File.Exists(targetFull);
            IntPtr exactPathMatch = IntPtr.Zero;
            IntPtr procNameMatch = IntPtr.Zero;
            IntPtr uwpMatch = IntPtr.Zero;

            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;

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
                    cls == "Shell_SecondaryTrayWnd" || cls == "NotifyIconOverflowWindow" ||
                    cls == "TopLevelWindowForOverflowXamlIsland")
                    return true;

                var titleSb = new StringBuilder(256);
                GetWindowText(h, titleSb, 256);
                string title = titleSb.ToString();
                if (string.IsNullOrWhiteSpace(title)) return true;

                string procPath = GetProcessExePath(pid);
                string procName = !string.IsNullOrEmpty(procPath) ? Path.GetFileNameWithoutExtension(procPath) : "";
                if (string.IsNullOrEmpty(procName))
                {
                    try { using (var p = Process.GetProcessById((int)pid)) procName = p.ProcessName ?? ""; }
                    catch { }
                }

                // Priority 1: Exact full executable path match (distinguishes side-by-side versions!)
                if (exactPathMatch == IntPtr.Zero && !string.IsNullOrEmpty(targetFull) && !string.IsNullOrEmpty(procPath) &&
                    string.Equals(procPath, targetFull, StringComparison.OrdinalIgnoreCase))
                {
                    exactPathMatch = h;
                    return false; // Highest-Z-order exact match found!
                }

                // Priority 2: Executable / process name match (safe for shims, Squirrel, launchers)
                if (procNameMatch == IntPtr.Zero && !string.IsNullOrEmpty(procName) && candidateProcNames.Contains(procName))
                {
                    bool allowNameMatch = !hasRealTargetFile || string.IsNullOrEmpty(procPath) || isLauncherStub || AreInRelatedAppFolder(procPath, targetFull);
                    if (allowNameMatch) procNameMatch = h;
                }

                // Priority 3: UWP / MSIX apps hosted inside ApplicationFrameWindow
                if (uwpMatch == IntPtr.Zero && cls == "ApplicationFrameWindow")
                {
                    bool childHit = false;
                    if (candidateProcNames.Count > 0)
                    {
                        EnumChildWindows(h, (ch, cl) =>
                        {
                            uint cpid;
                            GetWindowThreadProcessId(ch, out cpid);
                            if (cpid != 0 && cpid != pid)
                            {
                                string cp = GetProcessExePath(cpid);
                                string cnm = !string.IsNullOrEmpty(cp) ? Path.GetFileNameWithoutExtension(cp) : "";
                                if (!string.IsNullOrEmpty(cnm) && candidateProcNames.Contains(cnm))
                                {
                                    childHit = true;
                                    return false;
                                }
                            }
                            return true;
                        }, IntPtr.Zero);
                    }
                    if (childHit || (candidateProcNames.Count == 0 && !string.IsNullOrWhiteSpace(appName) &&
                        title.IndexOf(appName.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        uwpMatch = h;
                    }
                }

                return true;
            }, IntPtr.Zero);

            IntPtr winner = (exactPathMatch != IntPtr.Zero) ? exactPathMatch : ((procNameMatch != IntPtr.Zero) ? procNameMatch : uwpMatch);
            return winner;
        }

        /// <summary>
        /// Fast single-pass enumeration of all visible/minimized top-level window executable names (for Dock running indicator dots).
        /// </summary>
        public static HashSet<string> GetRunningTopLevelProcNames(out bool hasExplorerWindow)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasExp = false;
            uint myPid = (uint)Process.GetCurrentProcess().Id;
            try
            {
                EnumWindows((h, l) =>
                {
                    if (!IsWindowVisible(h)) return true;
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid == 0 || pid == myPid) return true;
                    long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
                    if ((ex & WS_EX_TOOLWINDOW) != 0) return true;
                    if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                    int cloaked = 0;
                    try { DwmGetWindowAttribute(h, 14, out cloaked, 4); } catch { }
                    if (cloaked != 0) return true;
                    var clsSb = new StringBuilder(64);
                    GetClassName(h, clsSb, 64);
                    string cls = clsSb.ToString();
                    if (cls == "CabinetWClass") { hasExp = true; return true; }
                    if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
                    var titleSb = new StringBuilder(128);
                    GetWindowText(h, titleSb, 128);
                    if (string.IsNullOrWhiteSpace(titleSb.ToString())) return true;
                    string p = GetProcessExePath(pid);
                    string nm = !string.IsNullOrEmpty(p) ? Path.GetFileNameWithoutExtension(p) : "";
                    if (!string.IsNullOrEmpty(nm)) set.Add(nm);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            hasExplorerWindow = hasExp;
            return set;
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
                    // ABS_AUTOHIDE (1) | ABS_ALWAYSONTOP (2) = 3; keeping ABS_ALWAYSONTOP prevents Win11 taskbar from dropping behind maximized windows!
                    lParam = (IntPtr)(enable ? 3 : 2)
                };
                SHAppBarMessage(0x0000000A, ref abd); // ABM_SETSTATE
                // Win11 multi-monitor fix: ensure every secondary taskbar keeps HWND_TOPMOST so bottom-edge hover slides it out over maximized windows!
                IntPtr sec = IntPtr.Zero;
                while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                {
                    SetWindowPos(sec, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCTW
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperationW(ref SHFILEOPSTRUCTW lpFileOp);

        private const uint FO_DELETE = 0x0003;
        private const ushort FOF_SILENT = 0x0004;
        private const ushort FOF_NOCONFIRMATION = 0x0010;
        private const ushort FOF_ALLOWUNDO = 0x0040;

        /// <summary>
        /// Safely moves a shortcut file or folder to the Windows Recycle Bin (fully recoverable).
        /// Does not use FOF_NOERRORUI so protected Public Desktop paths can raise UAC if needed.
        /// </summary>
        public static bool MovePathToRecycleBin(string path, IntPtr ownerHwnd, out string errorMsg)
        {
            errorMsg = "";
            try
            {
                if (string.IsNullOrWhiteSpace(path)) { errorMsg = "路径为空"; return false; }
                bool exists = File.Exists(path) || Directory.Exists(path);
                if (!exists) { errorMsg = "文件或文件夹不存在"; return false; }
                var op = new SHFILEOPSTRUCTW
                {
                    hwnd = ownerHwnd,
                    wFunc = FO_DELETE,
                    pFrom = path + "\0\0",
                    pTo = null,
                    fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT),
                    fAnyOperationsAborted = false,
                    hNameMappings = IntPtr.Zero,
                    lpszProgressTitle = null
                };
                int res = SHFileOperationW(ref op);
                if (op.fAnyOperationsAborted) { errorMsg = "操作已取消"; return false; }
                if (res != 0) { errorMsg = "错误码: " + res; return false; }
                if (File.Exists(path) || Directory.Exists(path)) { errorMsg = "文件仍存在（可能被占用或无权限）"; return false; }
                return true;
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (rk != null && rk.GetValue("DewDock") != null) return true;
                }
            }
            catch { }
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN \"DewDock_FastBoot\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null) { p.WaitForExit(1500); if (p.ExitCode == 0) return true; }
                }
            }
            catch { }
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return File.Exists(Path.Combine(startup, "DewDock.lnk"));
        }

        public static void SetAutoStart(bool enable, string exePath)
        {
            try
            {
                string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string lnkPath = Path.Combine(startup, "DewDock.lnk");
                // Remove slow legacy Startup folder shortcut (always runs last after Windows serialization delay)
                try { if (File.Exists(lnkPath)) File.Delete(lnkPath); } catch { }

                if (!enable)
                {
                    try
                    {
                        using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                        {
                            if (rk != null) rk.DeleteValue("DewDock", false);
                        }
                    }
                    catch { }
                    RunHidden("schtasks.exe", "/Delete /F /TN \"DewDock_FastBoot\"", 2000);
                    return;
                }

                // 1) Zero-delay Task Scheduler logon task (launches immediately at logon ahead of Startup folder)
                bool taskOk = RunHidden("schtasks.exe", "/Create /F /TN \"DewDock_FastBoot\" /SC ONLOGON /TR \"\\\"" + exePath + "\\\"\"", 3000);

                // 2) HKCU\Run fallback (only if scheduled task creation failed, so DewDock never double-spawns)
                try
                {
                    using (var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (rk != null)
                        {
                            if (taskOk) rk.DeleteValue("DewDock", false);
                            else rk.SetValue("DewDock", "\"" + exePath + "\"");
                        }
                    }
                }
                catch { }
            }
            catch { }
        }

        private static bool RunHidden(string file, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p != null) { p.WaitForExit(timeoutMs); return p.ExitCode == 0; }
                }
            }
            catch { }
            return false;
        }

        public static bool TryPinToStartMenu(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
                Type shType = Type.GetTypeFromProgID("Shell.Application");
                if (shType == null) return false;
                dynamic sh = Activator.CreateInstance(shType);
                dynamic ns = sh.NameSpace(Path.GetDirectoryName(filePath));
                if (ns == null) return false;
                dynamic item = ns.ParseName(Path.GetFileName(filePath));
                if (item == null) return false;
                foreach (dynamic v in item.Verbs())
                {
                    string name = ((string)v.Name ?? "").Replace("&", "");
                    if (name.IndexOf("开始", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("Pin to Start", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        v.DoIt();
                        return true;
                    }
                }
            }
            catch { }
            return false;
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
