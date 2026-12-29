using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DewDock.Core;
using Path = System.IO.Path;
using Forms = System.Windows.Forms;

namespace DewDock.UI
{
    public class DockWindow : Window
    {
        private readonly string _appRootDir;
        private readonly string _dataDir;
        private readonly string _customAppsDir;
        private readonly string _launchpadAppsDir;
        private readonly string _backupDir;
        private readonly string _configPath;
        private readonly string _orderPath;
        private readonly string _hiddenPath;
        private readonly string _newPath;
        private readonly string _archiveOrderPath;
        private readonly string _folderOrderPath;
        private readonly string _groupsPath;
        private readonly string _aliasesPath;

        public AppConfig Config;
        private List<string> _customOrder = new List<string>();
        private List<string> _archiveOrder = new List<string>();
        private List<string> _folderOrder = new List<string>();
        private List<LaunchpadGroup> _groups = new List<LaunchpadGroup>();
        private Dictionary<string, string> _aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _hiddenApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _newApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<DockItemData> _allDiscoveredApps = new List<DockItemData>();
        private List<DockItemData> _visibleScrollApps = new List<DockItemData>();
        private List<DockItemData> _cachedArchiveApps = null;
        private List<DockItemData> _cachedDesktopFolders = null;
        private bool _archiveDirty = true;
        private bool _foldersDirty = true;
        private string _activePinnedSlot2Name = "";
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly object _pendingLock = new object();
        private readonly HashSet<string> _pendingIconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DispatcherTimer _watchDebounce;
        private DispatcherTimer _delayedIconRetry;
        private string _watchedDesktopDir = "";
        private int _watchdogTicks = 0;

        public int NewAppCount { get { return _newApps.Count; } }

        private ClockWindow _clockWindow;
        private DesktopWidgetsWindow _widgetsWindow;
        private MiniStatusBarWindow _miniStatusBar;
        private DispatcherTimer _runningTimer;
        private int _runningScanBusy = 0;
        private readonly Dictionary<string, Tuple<Border, string, string>> _runningDots = new Dictionary<string, Tuple<Border, string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FrameworkElement> _slotAnchors = new Dictionary<string, FrameworkElement>(StringComparer.OrdinalIgnoreCase);
        private ControlCenterWindow _activeControlCenter;
        private LaunchpadWindow _activeLaunchpad;
        private Forms.NotifyIcon _trayIcon;

        private ScrollViewer _scroller;
        private StackPanel _scrollPanel;
        private StackPanel _leftPanel;
        private StackPanel _rightPanel;
        private Canvas _tooltipCanvas;
        private Border _tooltipBorder;
        private TextBlock _tooltipText;
        private Border _scrollHitArea;
        private Border _scrollTrack;
        private Border _scrollThumb;
        private bool _draggingScrollBar = false;
        private double _scrollDragStartX = 0;
        private double _scrollDragStartOffset = 0;
        private Button _btnLeft;
        private Button _btnRight;
        private StackPanel _divLeft;
        private StackPanel _divRight;
        private Border _outerShell;

        private bool _inOriginalMode = false;
        private bool _userHiddenDockOnly = false;
        private bool _reallyExiting = false;
        private readonly bool _isPreviewOnly = false;
        private int _iconHydrateGen = 0;

        private double _targetOffset = 0;
        private double _currentOffset = 0;
        private bool _animatingScroll = false;

        private Point _dragStartPoint;
        private string _draggingAppName = null;
        private bool _wasDragged = false;

        private const int HK_TOGGLE_MODE    = 9101; // Alt+Shift+D
        private const int HK_TOGGLE_DOCK    = 9102; // Alt+Shift+H
        private const int HK_OPEN_PANEL     = 9103; // Alt+Shift+S
        private const int HK_OPEN_LAUNCHPAD = 9104; // Alt+Shift+L
        private const int HK_ZEN_CLEAR      = 9105; // Alt+Shift+C
        private readonly uint _wakeMsg = NativeWin32.RegisterWindowMessage("DewDock_WakeAndShow");

        public DockWindow(string appRootDir, bool previewOnly = false)
        {
            _isPreviewOnly = previewOnly;
            _appRootDir = appRootDir;
            _dataDir = Path.Combine(appRootDir, "data");
            _customAppsDir = Path.Combine(appRootDir, "custom_apps");
            _launchpadAppsDir = Path.Combine(appRootDir, "launchpad_apps");
            _backupDir = Path.Combine(appRootDir, "backup");
            Directory.CreateDirectory(_dataDir);
            Directory.CreateDirectory(_customAppsDir);
            Directory.CreateDirectory(_launchpadAppsDir);

            _configPath = Path.Combine(_dataDir, "config.ini");
            _orderPath = Path.Combine(_dataDir, "order.txt");
            _hiddenPath = Path.Combine(_dataDir, "hidden.txt");
            _newPath = Path.Combine(_dataDir, "new_apps.txt");
            _archiveOrderPath = Path.Combine(_dataDir, "archive_order.txt");
            _folderOrderPath = Path.Combine(_dataDir, "folder_order.txt");
            _groupsPath = Path.Combine(_dataDir, "groups.txt");
            _aliasesPath = Path.Combine(_dataDir, "aliases.txt");

            Config = AppConfig.Load(_configPath);
            AppleTheme.CurrentStyle = AppleTheme.NormalizeStyle(Config.Theme);
            AppleTheme.FontPreset = string.IsNullOrWhiteSpace(Config.FontPreset) ? "Soft" : Config.FontPreset;
            AppleTheme.ApplySoftTypography(this);
            _customOrder = ListFileStore.ReadLines(_orderPath);
            _archiveOrder = ListFileStore.ReadLines(_archiveOrderPath);
            _folderOrder = ListFileStore.ReadLines(_folderOrderPath);
            _groups = GroupFileStore.Load(_groupsPath);
            _aliases = AliasFileStore.Load(_aliasesPath);
            _hiddenApps = new HashSet<string>(ListFileStore.ReadLines(_hiddenPath), StringComparer.OrdinalIgnoreCase);
            _newApps = new HashSet<string>(ListFileStore.ReadLines(_newPath), StringComparer.OrdinalIgnoreCase);

            Title = "DewDock";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = false;
            ShowActivated = false;
            AllowDrop = true;

            BuildUI();
            PopulateItems();
            PositionWindow();

            if (previewOnly) return;

            // Back up user's original desktop layout BEFORE changing anything!
            NativeWin32.EnsureFirstRunBackup(_backupDir);

            // Launch built-in native ClockWindow (Zero Rainmeter needed!)
            _clockWindow = new ClockWindow(Config, SaveConfigPublic);
            if (Config.ShowClock) _clockWindow.Show();

            // Launch v1.3.1 Desktop Widgets (Independent Freely Draggable Weather + Analog Clock) & Top-Right Mini Status Bar
            _widgetsWindow = new DesktopWidgetsWindow(Config, SaveConfigPublic, false, PromptWeatherCity);
            if (Config.ShowWeatherWidget || Config.ShowAnalogClockWidget) _widgetsWindow.Show();
            _miniStatusBar = new MiniStatusBarWindow(this);
            if (Config.ShowMiniStatusBar) _miniStatusBar.Show();

            // Background-thread check for running app indicator dots (0 ms UI-thread blocking)
            _runningTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3.5) };
            _runningTimer.Tick += (s, e) => UpdateRunningDots();
            _runningTimer.Start();
            UpdateRunningDots();

            // Delayed non-blocking startup update check (8s after launch)
            if (Config.AutoCheckUpdates)
            {
                var upTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
                upTimer.Tick += (s, e) => { upTimer.Stop(); CheckUpdatesInternal(manual: false); };
                upTimer.Start();
            }

            // Apply initial minimalist desktop preferences
            if (Config.AutoHideTaskbar) NativeWin32.SetTaskbarAutoHide(true);
            if (Config.HideDesktopIcons) NativeWin32.SetDesktopIconsHidden(true);

            SetupTrayIcon();
            SetupFileWatchers();
            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) => { PositionWindow(); UpdateScrollIndicators(); PinBottom(); };
            Closing += (s, e) =>
            {
                if (!_reallyExiting) { e.Cancel = true; ToggleDockVisibilityOnly(); return; }
                CleanupResources();
            };

            var watchdog = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3.0) };
            watchdog.Tick += (s, e) =>
            {
                if (!_inOriginalMode && !_userHiddenDockOnly && WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                    PinBottom();
                }
                _watchdogTicks++;
                if (_watchdogTicks % 2 == 0)
                {
                    string liveDesk = NativeWin32.GetLiveDesktopPath();
                    if (!string.Equals(liveDesk, _watchedDesktopDir, StringComparison.OrdinalIgnoreCase))
                        RefreshDesktopApps();
                }
            };
            watchdog.Start();
        }

        private void SetupTrayIcon()
        {
            try
            {
                _trayIcon = new Forms.NotifyIcon
                {
                    Icon = ShellIconHelper.CreateTrayIcon(),
                    Text = "DewDock 极简桌面 (Alt+Shift+D 切原桌面 / S 面板)",
                    Visible = true
                };
            }
            catch
            {
                _trayIcon = new Forms.NotifyIcon { Text = "DewDock", Visible = true };
            }
            var m = new Forms.ContextMenuStrip();
            m.Items.Add("应用启动台", null, (s, e) => Dispatcher.Invoke(new Action(ToggleLaunchpad)));
            m.Items.Add("一键清屏", null, (s, e) => Dispatcher.Invoke(new Action(ToggleZenClearScreen)));
            m.Items.Add("控制中心", null, (s, e) => Dispatcher.Invoke(new Action(ToggleControlCenter)));
            m.Items.Add("显示 / 隐藏 Dock", null, (s, e) => Dispatcher.Invoke(new Action(ToggleDockVisibilityOnly)));
            m.Items.Add("切换原始桌面", null, (s, e) => Dispatcher.Invoke(new Action(ToggleMinimalVsOriginalMode)));
            m.Items.Add(new Forms.ToolStripSeparator());
            m.Items.Add("图标排序...", null, (s, e) => Dispatcher.Invoke(new Action(OpenOrderManager)));
            m.Items.Add("刷新图标", null, (s, e) => Dispatcher.Invoke(new Action(RefreshDesktopApps)));
            m.Items.Add("检查更新 (v" + AppConfig.AppVersion + ")", null, (s, e) => Dispatcher.Invoke(new Action(ManualCheckUpdates)));
            m.Items.Add("自定义目录 · Dock", null, (s, e) => { try { Directory.CreateDirectory(_customAppsDir); Process.Start("explorer.exe", "\"" + _customAppsDir + "\""); } catch { } });
            m.Items.Add("仅启动台目录", null, (s, e) => { try { Directory.CreateDirectory(_launchpadAppsDir); Process.Start("explorer.exe", "\"" + _launchpadAppsDir + "\""); } catch { } });
            m.Items.Add(new Forms.ToolStripSeparator());
            m.Items.Add("退出程序", null, (s, e) => Dispatcher.Invoke(new Action(ShutdownCompletely)));
            _trayIcon.ContextMenuStrip = m;
            _trayIcon.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Dispatcher.Invoke(new Action(ToggleControlCenter)); };
        }

        private void CleanupResources()
        {
            foreach (var w in _watchers) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch { } }
            _watchers.Clear();
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    NativeWin32.UnregisterHotKey(hwnd, HK_TOGGLE_MODE);
                    NativeWin32.UnregisterHotKey(hwnd, HK_TOGGLE_DOCK);
                    NativeWin32.UnregisterHotKey(hwnd, HK_OPEN_PANEL);
                    NativeWin32.UnregisterHotKey(hwnd, HK_OPEN_LAUNCHPAD);
                    NativeWin32.UnregisterHotKey(hwnd, HK_ZEN_CLEAR);
                }
            }
            catch { }
            if (_activeLaunchpad != null) { try { _activeLaunchpad.ForceClose(); } catch { } _activeLaunchpad = null; }
            if (_delayedIconRetry != null) { _delayedIconRetry.Stop(); _delayedIconRetry = null; }
            if (_runningTimer != null) { _runningTimer.Stop(); _runningTimer = null; }
            if (_clockWindow != null) { try { _clockWindow.Close(); } catch { } _clockWindow = null; }
            if (_widgetsWindow != null) { try { _widgetsWindow.Close(); } catch { } _widgetsWindow = null; }
            if (_miniStatusBar != null) { try { _miniStatusBar.Close(); } catch { } _miniStatusBar = null; }
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
        }

        private void SetupFileWatchers()
        {
            if (_watchDebounce == null)
            {
                _watchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
                _watchDebounce.Tick += (s, e) => { _watchDebounce.Stop(); OnWatchedFoldersChanged(); };
            }
            if (_delayedIconRetry == null)
            {
                _delayedIconRetry = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3200) };
                _delayedIconRetry.Tick += (s, e) =>
                {
                    _delayedIconRetry.Stop();
                    ShellIconHelper.InvalidateIconCache(null);
                    _archiveDirty = true; _foldersDirty = true;
                    PopulateItems(true);
                    InvalidateLaunchpad();
                };
            }
            foreach (var old in _watchers) { try { old.EnableRaisingEvents = false; old.Dispose(); } catch { } }
            _watchers.Clear();

            _watchedDesktopDir = NativeWin32.GetLiveDesktopPath();
            var dirs = new List<string> { _watchedDesktopDir, _customAppsDir, _launchpadAppsDir };
            string archDir = GetResolvedArchiveDir();
            if (!string.IsNullOrEmpty(archDir) && Directory.Exists(archDir)) dirs.Add(archDir);
            if (Config.IncludePublicDesktop) dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

            foreach (var d in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                try
                {
                    var w = new FileSystemWatcher(d) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                    FileSystemEventHandler handler = (s, e) =>
                    {
                        string fp = e.FullPath ?? "";
                        string ext = Path.GetExtension(fp).ToLowerInvariant();
                        if (ext == ".lnk" || ext == ".exe" || ext == ".url" || ext == ".ico" || Directory.Exists(fp) || e.ChangeType == WatcherChangeTypes.Deleted)
                        {
                            lock (_pendingLock) { if (!string.IsNullOrEmpty(fp)) _pendingIconPaths.Add(fp); }
                            Dispatcher.BeginInvoke(new Action(() => { _watchDebounce.Stop(); _watchDebounce.Start(); }));
                        }
                    };
                    w.Created += handler; w.Deleted += handler; w.Changed += handler;
                    w.Renamed += (s, e) =>
                    {
                        lock (_pendingLock)
                        {
                            if (!string.IsNullOrEmpty(e.OldFullPath)) _pendingIconPaths.Add(e.OldFullPath);
                            if (!string.IsNullOrEmpty(e.FullPath)) _pendingIconPaths.Add(e.FullPath);
                        }
                        Dispatcher.BeginInvoke(new Action(() => { _watchDebounce.Stop(); _watchDebounce.Start(); }));
                    };
                    w.EnableRaisingEvents = true;
                    _watchers.Add(w);
                }
                catch { }
            }
        }

        private void InvalidateLaunchpad()
        {
            if (_activeLaunchpad != null) _activeLaunchpad.InvalidateData();
        }

        public void RefreshDesktopApps()
        {
            ShellIconHelper.InvalidateIconCache(null);
            _archiveDirty = true;
            _foldersDirty = true;
            SetupFileWatchers();
            PopulateItems(true);
            InvalidateLaunchpad();
        }

        private void OnWatchedFoldersChanged()
        {
            List<string> changedPaths;
            lock (_pendingLock)
            {
                changedPaths = _pendingIconPaths.ToList();
                _pendingIconPaths.Clear();
            }
            foreach (var p in changedPaths) ShellIconHelper.InvalidateIconCache(p);
            _archiveDirty = true;
            _foldersDirty = true;

            var prevKnown = new HashSet<string>(_customOrder, StringComparer.OrdinalIgnoreCase);
            var newlyFound = new List<string>();
            var latest = DiscoverApps(prevKnown, newlyFound);
            if (newlyFound.Count > 0)
            {
                int insertPos = Math.Min(Config.VisibleCount, _customOrder.Count);
                foreach (var nm in newlyFound)
                {
                    _newApps.Add(nm);
                    _customOrder.RemoveAll(x => string.Equals(x, nm, StringComparison.OrdinalIgnoreCase));
                    _customOrder.Insert(insertPos, nm);
                    insertPos++;
                }
                SaveLists();
                PopulateItems(true);
                InvalidateLaunchpad();
                // Re-fetch icons 3.2s later in case an installer finished flushing target .exe icons after creating the .lnk
                if (_delayedIconRetry != null) { _delayedIconRetry.Stop(); _delayedIconRetry.Start(); }
                if (_trayIcon != null)
                    _trayIcon.ShowBalloonTip(3200, "发现新应用", string.Join("、", newlyFound.Take(3)) + " 已收录", Forms.ToolTipIcon.Info);
            }
            else if (latest.Count != _allDiscoveredApps.Count || changedPaths.Count > 0)
            {
                PopulateItems(true);
                InvalidateLaunchpad();
            }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeWin32.SetClickThrough(hwnd, false);
            NativeWin32.RegisterHotKey(hwnd, HK_TOGGLE_MODE,    NativeWin32.MOD_ALT | NativeWin32.MOD_SHIFT, (uint)'D');
            NativeWin32.RegisterHotKey(hwnd, HK_TOGGLE_DOCK,    NativeWin32.MOD_ALT | NativeWin32.MOD_SHIFT, (uint)'H');
            NativeWin32.RegisterHotKey(hwnd, HK_OPEN_PANEL,     NativeWin32.MOD_ALT | NativeWin32.MOD_SHIFT, (uint)'S');
            NativeWin32.RegisterHotKey(hwnd, HK_OPEN_LAUNCHPAD, NativeWin32.MOD_ALT | NativeWin32.MOD_SHIFT, (uint)'L');
            NativeWin32.RegisterHotKey(hwnd, HK_ZEN_CLEAR,      NativeWin32.MOD_ALT | NativeWin32.MOD_SHIFT, (uint)'C');
            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);
            PinBottom();
        }

        private void PinBottom() { NativeWin32.PinWindowToDesktopBottom(new WindowInteropHelper(this).Handle); }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeWin32.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HK_TOGGLE_MODE) ToggleMinimalVsOriginalMode();
                else if (id == HK_TOGGLE_DOCK) ToggleDockVisibilityOnly();
                else if (id == HK_OPEN_PANEL) ToggleControlCenter();
                else if (id == HK_OPEN_LAUNCHPAD) ToggleLaunchpad();
                else if (id == HK_ZEN_CLEAR) ToggleZenClearScreen();
                handled = true;
            }
            else if (_wakeMsg != 0 && (uint)msg == _wakeMsg)
            {
                _inOriginalMode = false;
                _userHiddenDockOnly = false;
                if (Config.AutoHideTaskbar) NativeWin32.SetTaskbarAutoHide(true);
                if (Config.HideDesktopIcons) NativeWin32.SetDesktopIconsHidden(true);
                Visibility = Visibility.Visible;
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                PositionWindow();
                PinBottom();
                if (_clockWindow != null && Config.ShowClock) { _clockWindow.ApplySettings(); _clockWindow.Show(); }
                ToggleControlCenter();
                handled = true;
            }
            else if (msg == NativeWin32.WM_WINDOWPOSCHANGING)
            {
                var wp = (NativeWin32.WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(NativeWin32.WINDOWPOS));
                wp.hwndInsertAfter = NativeWin32.HWND_BOTTOM;
                wp.flags |= NativeWin32.SWP_NOACTIVATE;
                Marshal.StructureToPtr(wp, lParam, true);
            }
            return IntPtr.Zero;
        }

        // --- Public Control Center Hooks ---
        public void SaveConfigPublic() { Config.Save(_configPath); }
        private void SaveLists()
        {
            ListFileStore.WriteLines(_orderPath, "DewDock Custom Order (First " + Config.VisibleCount + " appear on page 1)", _customOrder);
            ListFileStore.WriteLines(_hiddenPath, "DewDock Hidden Apps (Original shortcuts stay untouched)", _hiddenApps.OrderBy(s => s));
            ListFileStore.WriteLines(_newPath, "Newly Detected Apps", _newApps.OrderBy(s => s));
            if (_activeLaunchpad != null && !_activeLaunchpad.IsVisible) _activeLaunchpad.InvalidateData();
        }

        public void SetBottomOffset(double v, bool saveNow = true) { Config.BottomOffset = Math.Max(8, Math.Min(450, v)); if (saveNow) SaveConfigPublic(); PositionWindow(); }
        public void SetAllowFreeDrag(bool v) { Config.AllowFreeDrag = v; SaveConfigPublic(); }
        public void ResetHorizontalCenter() { Config.HorizontalOffset = 0; SaveConfigPublic(); PositionWindow(); }
        public void SetIconSize(double v) { Config.IconSize = v; SaveConfigPublic(); PopulateItems(true); }
        public void SetVisibleCount(int v) { Config.VisibleCount = v; SaveConfigPublic(); PopulateItems(true); }
        public void SetFrequentOnly(bool v) { Config.FrequentOnly = v; SaveConfigPublic(); PopulateItems(false); }
        public void SetBackdropPill(bool v) { Config.ShowBackdropPill = v; SaveConfigPublic(); ApplyBackdropStyle(); }
        public void SetScrollBarSensitivity(double v, bool saveNow = true) { Config.ScrollBarSensitivity = Math.Max(0.25, Math.Min(2.50, Math.Round(v, 2))); if (saveNow) SaveConfigPublic(); }
        public void SetFocusRunningApp(bool v) { Config.FocusRunningApp = v; SaveConfigPublic(); }
        public void SetLightTheme(bool isLight) { SetUiStyle(isLight ? "Light" : "Dark"); }
        public void SetUiStyle(string style)
        {
            string norm = AppleTheme.NormalizeStyle(style);
            Config.Theme = norm;
            AppleTheme.CurrentStyle = norm;
            SaveConfigPublic();
            PopulateItems(true);
            InvalidateLaunchpad();
            if (_widgetsWindow != null) _widgetsWindow.RebuildUI();
            if (_miniStatusBar != null) _miniStatusBar.RebuildUI();
        }
        public void SetFontPreset(string preset)
        {
            string p = (string.Equals(preset, "Rounded", StringComparison.OrdinalIgnoreCase) || string.Equals(preset, "Classic", StringComparison.OrdinalIgnoreCase)) ? preset : "Soft";
            Config.FontPreset = p;
            AppleTheme.FontPreset = p;
            if (_tooltipText != null) _tooltipText.FontFamily = AppleTheme.FontCN;
            SaveConfigPublic();
            InvalidateLaunchpad();
        }
        public void ApplyPreviewStyle(string style)
        {
            string norm = AppleTheme.NormalizeStyle(style);
            Config.Theme = norm;
            AppleTheme.CurrentStyle = norm;
            PopulateItems(false);
        }
        public void ApplyPreviewPin2(string pin2)
        {
            Config.LeftPinnedApp2 = pin2 ?? "";
            PopulateItems(false);
        }
        public void SetLeftPinnedApp2(string pathOrName)
        {
            Config.LeftPinnedApp2 = pathOrName ?? "";
            SaveConfigPublic();
            PopulateItems(true);
            InvalidateLaunchpad();
        }
        public void ToggleDesktopIcons() { NativeWin32.SetDesktopIconsHidden(!NativeWin32.AreDesktopIconsHidden()); }
        public void SetAutoHideTaskbar(bool hide)
        {
            Config.AutoHideTaskbar = hide;
            NativeWin32.SetTaskbarAutoHide(hide);
            SaveConfigPublic();
        }
        public void SetHideDesktopIcons(bool hide)
        {
            Config.HideDesktopIcons = hide;
            NativeWin32.SetDesktopIconsHidden(hide);
            SaveConfigPublic();
        }
        public void SetReflectionStyle(string style)
        {
            Config.ReflectionStyle = string.Equals(style, "Soft", StringComparison.OrdinalIgnoreCase) ? "Soft" : "Crisp";
            SaveConfigPublic();
            PopulateItems(false);
        }
        public bool IsAutoStartEnabled() { return NativeWin32.IsAutoStartEnabled(); }
        public void SetAutoStart(bool enable) { NativeWin32.SetAutoStart(enable, Process.GetCurrentProcess().MainModule.FileName); }

        public void SetShowClock(bool show)
        {
            Config.ShowClock = show;
            SaveConfigPublic();
            if (_clockWindow == null) return;
            if (show && !_inOriginalMode) { _clockWindow.ApplySettings(); _clockWindow.Show(); }
            else _clockWindow.Hide();
        }
        public void SetClockFontSize(double sz) { Config.ClockFontSize = Math.Max(48, Math.Min(140, Math.Round(sz))); SaveConfigPublic(); if (_clockWindow != null) _clockWindow.ApplySettings(); }
        public void SetClockColor(string hex) { Config.ClockColor = string.IsNullOrWhiteSpace(hex) ? "#FFFFFF" : hex.Trim(); SaveConfigPublic(); if (_clockWindow != null) _clockWindow.ApplySettings(); }
        public void SetClockWeight(string w) { Config.ClockWeight = w; SaveConfigPublic(); if (_clockWindow != null) _clockWindow.ApplySettings(); }
        public void SetClockLocale(string loc) { Config.ClockDateLocale = loc; SaveConfigPublic(); if (_clockWindow != null) _clockWindow.ApplySettings(); }
        public void SetClockLocked(bool locked) { Config.ClockLocked = locked; SaveConfigPublic(); if (_clockWindow != null) _clockWindow.ApplyClickThrough(); }
        public void ResetClockPosition()
        {
            Config.ClockCenterXPercent = 0.500;
            Config.ClockTopPercent = 0.150;
            SaveConfigPublic();
            if (_clockWindow != null) _clockWindow.ApplySettings();
        }

        public void SetShowWeatherWidget(bool show)
        {
            Config.ShowWeatherWidget = show; SaveConfigPublic(); SyncWidgetsVisibility();
            if (show && _widgetsWindow != null) _widgetsWindow.RefreshWeatherAsync();
        }
        public void SetShowAnalogClockWidget(bool show) { Config.ShowAnalogClockWidget = show; SaveConfigPublic(); SyncWidgetsVisibility(); }
        public void SetWidgetsLocked(bool locked) { Config.WidgetsLocked = locked; SaveConfigPublic(); if (_widgetsWindow != null) _widgetsWindow.ApplyClickThrough(); }
        public void SetShowMiniStatusBar(bool show)
        {
            Config.ShowMiniStatusBar = show; SaveConfigPublic();
            if (_miniStatusBar == null) return;
            if (show && !_inOriginalMode) { _miniStatusBar.RebuildUI(); _miniStatusBar.Show(); }
            else _miniStatusBar.Hide();
        }
        public void SetEnableGenieAnimation(bool v) { Config.EnableGenieAnimation = v; SaveConfigPublic(); }
        public void SetShowRunningDots(bool v) { Config.ShowRunningDots = v; SaveConfigPublic(); UpdateRunningDots(); }
        public void SetAutoCheckUpdates(bool v) { Config.AutoCheckUpdates = v; SaveConfigPublic(); }

        private void SyncWidgetsVisibility()
        {
            if (_widgetsWindow == null) return;
            if ((Config.ShowWeatherWidget || Config.ShowAnalogClockWidget) && !_inOriginalMode)
            {
                _widgetsWindow.RebuildUI();
                _widgetsWindow.Show();
            }
            else _widgetsWindow.Hide();
        }

        public void PromptWeatherCity()
        {
            var dlg = new WeatherLocationWindow(Config.WeatherCity, Config.WeatherLat, Config.WeatherLon);
            dlg.ShowDialog();
            if (dlg.Confirmed)
            {
                Config.WeatherCity = string.IsNullOrWhiteSpace(dlg.SelectedCity) ? "Auto" : dlg.SelectedCity.Trim();
                Config.WeatherLat = dlg.SelectedLat;
                Config.WeatherLon = dlg.SelectedLon;
                SaveConfigPublic();
                if (_widgetsWindow != null) _widgetsWindow.RefreshWeatherAsync();
            }
        }

        public void ManualCheckUpdates() { CheckUpdatesInternal(manual: true); }

        private void CheckUpdatesInternal(bool manual)
        {
            UpdateService.CheckForUpdatesAsync(AppConfig.AppVersion, (info, msg) =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (info != null)
                    {
                        if (!manual && string.Equals(Config.IgnoredUpdateVersion, info.Version, StringComparison.OrdinalIgnoreCase))
                            return;
                        string curExe = "";
                        try { curExe = Process.GetCurrentProcess().MainModule.FileName; } catch { }
                        UpdateService.ShowUpdateDialog(info, AppConfig.AppVersion, curExe,
                            skipVer => { Config.IgnoredUpdateVersion = skipVer; SaveConfigPublic(); },
                            () => ShutdownCompletely());
                    }
                    else if (manual && !string.IsNullOrEmpty(msg))
                    {
                        if (_trayIcon != null) _trayIcon.ShowBalloonTip(2500, "DewDock 检查更新", msg, Forms.ToolTipIcon.Info);
                        else MessageBox.Show(msg, "DewDock 检查更新", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }));
            });
        }

        private string ResolveProcHint(DockItemData item)
        {
            try
            {
                if (item == null || string.IsNullOrEmpty(item.FullPath)) return "";
                string target = item.FullPath;
                if (target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                {
                    string resolved, args;
                    if (ShellIconHelper.TryResolveShortcut(target, out resolved, out args) && !string.IsNullOrEmpty(resolved))
                        target = resolved;
                }
                string fn = Path.GetFileNameWithoutExtension(target) ?? "";
                if (string.Equals(fn, "explorer", StringComparison.OrdinalIgnoreCase)) return "";
                return fn;
            }
            catch { return ""; }
        }

        private void UpdateRunningDots()
        {
            if (_runningDots.Count == 0) return;
            if (!Config.ShowRunningDots)
            {
                foreach (var kv in _runningDots)
                {
                    if (kv.Value.Item1.Visibility != Visibility.Collapsed)
                        kv.Value.Item1.Visibility = Visibility.Collapsed;
                }
                return;
            }
            if (System.Threading.Interlocked.CompareExchange(ref _runningScanBusy, 1, 0) != 0) return;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    bool hasExp;
                    var running = NativeWin32.GetRunningTopLevelProcNames(out hasExp);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            if (!Config.ShowRunningDots) return;
                            foreach (var kv in _runningDots)
                            {
                                var dot = kv.Value.Item1;
                                string proc = kv.Value.Item2;
                                string special = kv.Value.Item3;
                                bool isRunning = (special == "EXPLORER") ? hasExp : (!string.IsNullOrEmpty(proc) && running.Contains(proc));
                                Visibility want = isRunning ? Visibility.Visible : Visibility.Collapsed;
                                if (dot.Visibility != want) dot.Visibility = want;
                                if (isRunning && dot.Background != AppleTheme.Accent) dot.Background = AppleTheme.Accent;
                            }
                        }
                        catch { }
                    }), DispatcherPriority.Background);
                }
                catch { }
                finally { System.Threading.Interlocked.Exchange(ref _runningScanBusy, 0); }
            });
        }

        private Point GetIconScreenDipCenter(DockItemData item)
        {
            FrameworkElement fe;
            if (item != null && !string.IsNullOrEmpty(item.Name) && _slotAnchors.TryGetValue(item.Name, out fe) && fe != null)
            {
                try
                {
                    var ptPx = fe.PointToScreen(new Point(fe.ActualWidth * 0.5, IconTopPad + Config.IconSize * 0.5));
                    var src = PresentationSource.FromVisual(this);
                    double sx = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformFromDevice.M11 : 1.0;
                    double sy = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformFromDevice.M22 : 1.0;
                    return new Point(ptPx.X * sx, ptPx.Y * sy);
                }
                catch { }
            }
            return new Point(Left + Width * 0.5, Top + Height * 0.5);
        }

        private bool TryToggleOrFocusWithGenie(DockItemData item, string runFile, string runArgs, bool matchExplorerWindow)
        {
            IntPtr hwnd = NativeWin32.FindRunningAppWindow(runFile, runArgs, item.Name, matchExplorerWindow);
            if (hwnd == IntPtr.Zero) return false;

            Point iconCenter = GetIconScreenDipCenter(item);
            if (GenieAnimator.IsAnimating(hwnd))
            {
                GenieAnimator.TryReverseActive(hwnd, null, () => NativeWin32.BringWindowToFront(hwnd));
                return true;
            }

            if (Config.EnableGenieAnimation)
            {
                bool isMin = NativeWin32.IsIconic(hwnd);
                IntPtr fg = NativeWin32.GetForegroundWindow();
                if (!isMin && fg == hwnd)
                {
                    GenieAnimator.AnimateMinimizeToDock(hwnd, iconCenter, Config.IconSize, null);
                    return true;
                }
                if (isMin)
                {
                    GenieAnimator.AnimateRestoreFromDock(hwnd, iconCenter, Config.IconSize, () => NativeWin32.BringWindowToFront(hwnd));
                    return true;
                }
            }
            return NativeWin32.BringWindowToFront(hwnd);
        }

        public void ToggleDockVisibilityOnly()
        {
            if (_inOriginalMode) { ToggleMinimalVsOriginalMode(); return; }
            _userHiddenDockOnly = !_userHiddenDockOnly;
            Visibility = _userHiddenDockOnly ? Visibility.Hidden : Visibility.Visible;
            if (!_userHiddenDockOnly) PinBottom();
            else if (_trayIcon != null) _trayIcon.ShowBalloonTip(2000, "DewDock 已隐藏", "按 Alt+Shift+H 或点右下角蓝色图标即可召回！", Forms.ToolTipIcon.Info);
        }

        public void ToggleMinimalVsOriginalMode()
        {
            _inOriginalMode = !_inOriginalMode;
            if (_inOriginalMode)
            {
                Visibility = Visibility.Hidden;
                _userHiddenDockOnly = false;
                if (_clockWindow != null) _clockWindow.Hide();
                if (_widgetsWindow != null) _widgetsWindow.Hide();
                if (_miniStatusBar != null) _miniStatusBar.Hide();
                NativeWin32.SetTaskbarAutoHide(false);
                NativeWin32.SetDesktopIconsHidden(false);
                if (_trayIcon != null) _trayIcon.ShowBalloonTip(2500, "已切换回原始原生桌面", "随时再按 Alt+Shift+D 立刻回到 DewDock 极简模式！", Forms.ToolTipIcon.Info);
            }
            else
            {
                if (Config.AutoHideTaskbar) NativeWin32.SetTaskbarAutoHide(true);
                if (Config.HideDesktopIcons) NativeWin32.SetDesktopIconsHidden(true);
                _userHiddenDockOnly = false;
                Visibility = Visibility.Visible;
                PinBottom();
                if (_clockWindow != null && Config.ShowClock) { _clockWindow.ApplySettings(); _clockWindow.Show(); }
                SyncWidgetsVisibility();
                if (_miniStatusBar != null && Config.ShowMiniStatusBar) { _miniStatusBar.RebuildUI(); _miniStatusBar.Show(); }
            }
        }

        public void ShutdownCompletely()
        {
            // Restore native desktop nicely before exiting if user didn't already
            NativeWin32.SetTaskbarAutoHide(false);
            NativeWin32.SetDesktopIconsHidden(false);
            _reallyExiting = true;
            CleanupResources();
            Application.Current.Shutdown();
        }

        public void ToggleControlCenter()
        {
            if (_activeControlCenter != null && _activeControlCenter.IsVisible) { _activeControlCenter.Close(); _activeControlCenter = null; return; }
            _activeControlCenter = new ControlCenterWindow(this);
            _activeControlCenter.Closed += (s, e) => _activeControlCenter = null;
            _activeControlCenter.Show();
            double rx = (Visibility == Visibility.Visible) ? (Left + Width) : (SystemParameters.PrimaryScreenWidth - 28);
            double ty = (Visibility == Visibility.Visible) ? Top : (SystemParameters.PrimaryScreenHeight - 60);
            _activeControlCenter.PositionAboveDock(rx, ty);
            _activeControlCenter.Activate();
        }

        public void ToggleZenClearScreen()
        {
            if (_activeControlCenter != null && _activeControlCenter.IsVisible) { _activeControlCenter.Close(); _activeControlCenter = null; }
            if (_activeLaunchpad != null && _activeLaunchpad.IsVisible) { _activeLaunchpad.SafeClose(); _activeLaunchpad = null; }
            IntPtr myHwnd = new WindowInteropHelper(this).Handle;
            IntPtr clkHwnd = (_clockWindow != null) ? new WindowInteropHelper(_clockWindow).Handle : IntPtr.Zero;
            NativeWin32.ToggleZenClearScreen(myHwnd, clkHwnd);
            if (!_inOriginalMode && !_userHiddenDockOnly)
            {
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                PinBottom();
                if (_clockWindow != null && Config.ShowClock)
                {
                    if (_clockWindow.WindowState == WindowState.Minimized) _clockWindow.WindowState = WindowState.Normal;
                    NativeWin32.PinWindowToDesktopBottom(clkHwnd);
                }
            }
        }

        public void ToggleLaunchpad()
        {
            if (_activeLaunchpad != null && _activeLaunchpad.IsVisible) { _activeLaunchpad.SafeClose(); return; }
            if (_activeControlCenter != null && _activeControlCenter.IsVisible) { _activeControlCenter.Close(); _activeControlCenter = null; }
            HideTooltip();
            if (_activeLaunchpad == null)
                _activeLaunchpad = new LaunchpadWindow(this);
            _activeLaunchpad.PrepareAndShow();
        }

        public bool IsNewApp(string name) { return _newApps.Contains(name); }
        public bool IsShownOnDock(string appName)
        {
            return !string.IsNullOrWhiteSpace(appName)
                && !_hiddenApps.Contains(appName)
                && _allDiscoveredApps.Any(a => string.Equals(a.Name, appName, StringComparison.OrdinalIgnoreCase));
        }
        public void OpenCustomAppsFolder() { try { Directory.CreateDirectory(_customAppsDir); Process.Start("explorer.exe", "\"" + _customAppsDir + "\""); } catch { } }
        public void OpenLaunchpadAppsFolder() { try { Directory.CreateDirectory(_launchpadAppsDir); Process.Start("explorer.exe", "\"" + _launchpadAppsDir + "\""); } catch { } }
        public void OpenLiveDesktopFolder() { try { Process.Start("explorer.exe", "\"" + NativeWin32.GetLiveDesktopPath() + "\""); } catch { } }

        public bool ImportFilesToLaunchpadOnly(string[] files)
        {
            if (files == null || files.Length == 0) return false;
            try
            {
                Directory.CreateDirectory(_launchpadAppsDir);
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                bool any = false;
                foreach (var f in files)
                {
                    if (!File.Exists(f)) continue;
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    string baseName = Path.GetFileNameWithoutExtension(f);
                    if (ext == ".lnk" || ext == ".url")
                    {
                        File.Copy(f, Path.Combine(_launchpadAppsDir, baseName + ext), true);
                        any = true;
                    }
                    else if (ext == ".exe" || ext == ".bat")
                    {
                        dynamic sc = shell.CreateShortcut(Path.Combine(_launchpadAppsDir, baseName + ".lnk"));
                        sc.TargetPath = f; sc.WorkingDirectory = Path.GetDirectoryName(f) ?? ""; sc.Save();
                        any = true;
                    }
                }
                return any;
            }
            catch { return false; }
        }

        private string GetResolvedArchiveDir()
        {
            if (!string.IsNullOrWhiteSpace(Config.ArchiveAppsDir))
            {
                string exp = Environment.ExpandEnvironmentVariables(Config.ArchiveAppsDir.Trim());
                if (Directory.Exists(exp)) return exp;
            }
            return Path.Combine(_appRootDir, "archive_apps");
        }

        public void OpenArchiveAppsFolder()
        {
            try
            {
                string dir = GetResolvedArchiveDir();
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch { }
        }

        private static void EnsureItemIcon(DockItemData item)
        {
            if (item != null && item.Icon == null && !string.IsNullOrEmpty(item.FullPath))
                item.Icon = ShellIconHelper.GetHighResIcon(item.FullPath, 256);
        }

        public List<DockItemData> GetLaunchpadCommonApps()
        {
            var list = _allDiscoveredApps.Where(a => !_hiddenApps.Contains(a.Name)).ToList();
            foreach (var a in list) EnsureItemIcon(a);
            return list;
        }

        public List<DockItemData> GetLaunchpadArchiveApps()
        {
            if (!_archiveDirty && _cachedArchiveApps != null) return _cachedArchiveApps;
            var dict = new Dictionary<string, DockItemData>(StringComparer.OrdinalIgnoreCase);
            var scanDirs = new List<string> { _launchpadAppsDir, GetResolvedArchiveDir() };
            foreach (var dir in scanDirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".lnk" && ext != ".exe" && ext != ".url") continue;
                    string baseName = Path.GetFileNameWithoutExtension(file);
                    if (dict.ContainsKey(baseName)) continue;
                    dict[baseName] = new DockItemData { Name = baseName, DisplayName = GetAlias(baseName), FullPath = file, Icon = ShellIconHelper.GetHighResIcon(file, 256) };
                }
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    try
                    {
                        var attr = File.GetAttributes(sub);
                        if ((attr & FileAttributes.Hidden) != 0 || (attr & FileAttributes.System) != 0) continue;
                        string nm = Path.GetFileName(sub);
                        if (string.IsNullOrEmpty(nm) || dict.ContainsKey(nm)) continue;
                        dict[nm] = new DockItemData { Name = nm, DisplayName = GetAlias(nm), FullPath = sub, Icon = ShellIconHelper.GetHighResIcon(sub, 256) };
                    }
                    catch { }
                }
            }
            foreach (var a in _allDiscoveredApps)
            {
                if (_hiddenApps.Contains(a.Name) && !dict.ContainsKey(a.Name))
                    dict[a.Name] = a;
            }
            var ordered = new List<DockItemData>();
            foreach (var name in _archiveOrder) { if (dict.ContainsKey(name)) { ordered.Add(dict[name]); dict.Remove(name); } }
            foreach (var kv in dict.OrderBy(k => k.Key, StringComparer.CurrentCultureIgnoreCase)) ordered.Add(kv.Value);
            _archiveOrder = ordered.Select(x => x.Name).ToList();
            _cachedArchiveApps = ordered;
            _archiveDirty = false;
            return _cachedArchiveApps;
        }

        public List<DockItemData> GetLaunchpadDesktopFolders()
        {
            if (!_foldersDirty && _cachedDesktopFolders != null) return _cachedDesktopFolders;
            var dict = new Dictionary<string, DockItemData>(StringComparer.OrdinalIgnoreCase);
            var dirs = new List<string> { NativeWin32.GetLiveDesktopPath() };
            if (Config.IncludePublicDesktop) dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

            foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    try
                    {
                        var attr = File.GetAttributes(sub);
                        if ((attr & FileAttributes.Hidden) != 0 || (attr & FileAttributes.System) != 0) continue;
                        string nm = Path.GetFileName(sub);
                        if (string.IsNullOrEmpty(nm) || dict.ContainsKey(nm)) continue;
                        dict[nm] = new DockItemData { Name = nm, DisplayName = GetAlias(nm), FullPath = sub, Icon = ShellIconHelper.GetHighResIcon(sub, 256) };
                    }
                    catch { }
                }
                foreach (var file in Directory.GetFiles(dir, "*.lnk"))
                {
                    if (!ShellIconHelper.IsFolderShortcut(file)) continue;
                    string baseName = Path.GetFileNameWithoutExtension(file);
                    if (dict.ContainsKey(baseName)) continue;
                    dict[baseName] = new DockItemData { Name = baseName, DisplayName = GetAlias(baseName), FullPath = file, Icon = ShellIconHelper.GetHighResIcon(file, 256) };
                }
            }
            var ordered = new List<DockItemData>();
            foreach (var name in _folderOrder) { if (dict.ContainsKey(name)) { ordered.Add(dict[name]); dict.Remove(name); } }
            foreach (var kv in dict.OrderBy(k => k.Key, StringComparer.CurrentCultureIgnoreCase)) ordered.Add(kv.Value);
            _folderOrder = ordered.Select(x => x.Name).ToList();
            _cachedDesktopFolders = ordered;
            _foldersDirty = false;
            return _cachedDesktopFolders;
        }

        public void ReorderCommonFromLaunchpad(string srcName, string dstName) { ReorderApp(srcName, dstName); }
        public void MoveCommonAppToTopFromLaunchpad(string appName) { MoveAppToTop(appName); }

        public void ReorderArchiveItem(string srcName, string dstName)
        {
            int s = _archiveOrder.FindIndex(n => string.Equals(n, srcName, StringComparison.OrdinalIgnoreCase));
            int d = _archiveOrder.FindIndex(n => string.Equals(n, dstName, StringComparison.OrdinalIgnoreCase));
            if (s < 0 || d < 0 || s == d) return;
            string it = _archiveOrder[s]; _archiveOrder.RemoveAt(s); _archiveOrder.Insert(d, it);
            ListFileStore.WriteLines(_archiveOrderPath, "DewDock Archive Apps Order", _archiveOrder);
            _archiveDirty = true;
        }

        public void MoveArchiveItemToTop(string name)
        {
            int s = _archiveOrder.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            if (s <= 0) return;
            string it = _archiveOrder[s]; _archiveOrder.RemoveAt(s); _archiveOrder.Insert(0, it);
            ListFileStore.WriteLines(_archiveOrderPath, "DewDock Archive Apps Order", _archiveOrder);
            _archiveDirty = true;
        }

        public void ReorderFolderItem(string srcName, string dstName)
        {
            int s = _folderOrder.FindIndex(n => string.Equals(n, srcName, StringComparison.OrdinalIgnoreCase));
            int d = _folderOrder.FindIndex(n => string.Equals(n, dstName, StringComparison.OrdinalIgnoreCase));
            if (s < 0 || d < 0 || s == d) return;
            string it = _folderOrder[s]; _folderOrder.RemoveAt(s); _folderOrder.Insert(d, it);
            ListFileStore.WriteLines(_folderOrderPath, "DewDock Desktop Folders Order", _folderOrder);
            _foldersDirty = true;
        }

        public void MoveFolderItemToTop(string name)
        {
            int s = _folderOrder.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            if (s <= 0) return;
            string it = _folderOrder[s]; _folderOrder.RemoveAt(s); _folderOrder.Insert(0, it);
            ListFileStore.WriteLines(_folderOrderPath, "DewDock Desktop Folders Order", _folderOrder);
            _foldersDirty = true;
        }

        public void PromoteArchiveItemToDock(DockItemData item, string insertBeforeApp = null)
        {
            if (item == null) return;
            try
            {
                bool alreadyInDesktop = _allDiscoveredApps.Any(a => string.Equals(a.Name, item.Name, StringComparison.OrdinalIgnoreCase));
                if (!alreadyInDesktop && !string.IsNullOrEmpty(item.FullPath))
                {
                    Directory.CreateDirectory(_customAppsDir);
                    string ext = Path.GetExtension(item.FullPath).ToLowerInvariant();
                    string dst = Path.Combine(_customAppsDir, item.Name + (ext == ".url" ? ".url" : ".lnk"));
                    if (ext == ".lnk" || ext == ".url")
                    {
                        File.Copy(item.FullPath, dst, true);
                    }
                    else
                    {
                        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        dynamic sc = shell.CreateShortcut(dst);
                        sc.TargetPath = item.FullPath;
                        sc.WorkingDirectory = Path.GetDirectoryName(item.FullPath) ?? "";
                        sc.Save();
                    }
                }
                _hiddenApps.Remove(item.Name);
                _newApps.Remove(item.Name);
                _customOrder.RemoveAll(x => string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
                int idx = -1;
                if (!string.IsNullOrEmpty(insertBeforeApp))
                    idx = _customOrder.FindIndex(x => string.Equals(x, insertBeforeApp, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _customOrder.Insert(idx, item.Name);
                else _customOrder.Insert(Math.Min(Config.VisibleCount, _customOrder.Count), item.Name);
                _archiveDirty = true;
                SaveLists();
                PopulateItems(true);
            }
            catch { }
        }

        public bool PromptDeleteItem(DockItemData item, Window owner = null)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.FullPath)) return false;
            string fp = item.FullPath;
            bool isDir = Directory.Exists(fp);
            bool isFile = File.Exists(fp);
            if (!isDir && !isFile)
            {
                MessageBox.Show(owner, "找不到对应文件：\n" + fp, "删除图标", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }

            string msg = isDir
                ? ("确定将文件夹「" + item.Label + "」移入回收站？\n内含文件会一并进入回收站，随时可恢复。\n\n" + fp)
                : ("确定删除「" + item.Label + "」图标？\n快捷方式会移入回收站（不卸载软件），随时可恢复。\n\n" + fp);

            var choice = owner != null
                ? MessageBox.Show(owner, msg, isDir ? "移入回收站" : "删除图标", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
                : MessageBox.Show(msg, isDir ? "移入回收站" : "删除图标", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (choice != MessageBoxResult.Yes) return false;

            IntPtr hwnd = owner != null ? new WindowInteropHelper(owner).Handle : IntPtr.Zero;
            string err;
            if (!NativeWin32.MovePathToRecycleBin(fp, hwnd, out err))
            {
                if (err != "操作已取消")
                    MessageBox.Show(owner, "未能移入回收站：" + err, "删除图标", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            ShellIconHelper.InvalidateIconCache(fp);
            _hiddenApps.Remove(item.Name);
            _newApps.Remove(item.Name);
            _customOrder.RemoveAll(x => string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
            _archiveOrder.RemoveAll(x => string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
            _folderOrder.RemoveAll(x => string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
            _aliases.Remove(item.Name);
            RemoveAppFromAllGroups(item.Name);
            _archiveDirty = true;
            _foldersDirty = true;
            ListFileStore.WriteLines(_archiveOrderPath, "DewDock Archive Apps Order", _archiveOrder);
            ListFileStore.WriteLines(_folderOrderPath, "DewDock Desktop Folders Order", _folderOrder);
            AliasFileStore.Save(_aliasesPath, _aliases);
            SaveLists();
            PopulateItems(true);
            InvalidateLaunchpad();
            return true;
        }

        public void DemoteCommonItemToArchive(DockItemData item, string insertBeforeApp = null, bool removeFromGroups = false)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name)) return;
            try
            {
                // If this item was previously promoted from launchpad_apps or ArchiveAppsDir into custom_apps, clean up the duplicate copy cleanly
                if (!string.IsNullOrEmpty(item.FullPath) &&
                    item.FullPath.StartsWith(_customAppsDir, StringComparison.OrdinalIgnoreCase))
                {
                    var lpDirs = new[] { _launchpadAppsDir, GetResolvedArchiveDir() };
                    bool existsInLpOnly = lpDirs.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Any(d =>
                        Directory.GetFiles(d).Any(f => string.Equals(Path.GetFileNameWithoutExtension(f), item.Name, StringComparison.OrdinalIgnoreCase))
                        || Directory.GetDirectories(d).Any(sd => string.Equals(Path.GetFileName(sd), item.Name, StringComparison.OrdinalIgnoreCase)));
                    if (existsInLpOnly)
                    {
                        try { File.Delete(item.FullPath); } catch { }
                    }
                }

                _hiddenApps.Add(item.Name);
                _newApps.Remove(item.Name);
                if (removeFromGroups) RemoveAppFromAllGroups(item.Name);

                _archiveOrder.RemoveAll(x => string.Equals(x, item.Name, StringComparison.OrdinalIgnoreCase));
                int idx = -1;
                if (!string.IsNullOrEmpty(insertBeforeApp))
                    idx = _archiveOrder.FindIndex(x => string.Equals(x, insertBeforeApp, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _archiveOrder.Insert(idx, item.Name);
                else _archiveOrder.Insert(0, item.Name);

                ListFileStore.WriteLines(_archiveOrderPath, "DewDock Archive Apps Order", _archiveOrder);
            _archiveDirty = true;
                SaveLists();
                PopulateItems(true);
            }
            catch { }
        }

        // --- Custom Launchpad Groups (iOS / macOS Folder Style) ---
        public List<LaunchpadGroup> GetLaunchpadGroups() { return _groups; }

        public List<DockItemData> GetLaunchpadNewPendingApps()
        {
            return _allDiscoveredApps.Where(a => !_hiddenApps.Contains(a.Name) && _newApps.Contains(a.Name)).ToList();
        }

        public void ClearNewAppFlag(string appName)
        {
            if (_newApps.Remove(appName)) SaveLists();
        }

        public void ClearAllNewAppFlags()
        {
            if (_newApps.Count > 0) { _newApps.Clear(); SaveLists(); }
        }

        public Dictionary<string, DockItemData> GetAllKnownAppsLookup()
        {
            var map = new Dictionary<string, DockItemData>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in _allDiscoveredApps) if (!map.ContainsKey(a.Name)) map[a.Name] = a;
            foreach (var a in GetLaunchpadArchiveApps()) if (!map.ContainsKey(a.Name)) map[a.Name] = a;
            return map;
        }

        public HashSet<string> GetAllGroupedAppNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in _groups) foreach (var a in g.Apps) set.Add(a);
            return set;
        }

        public bool CreateGroup(string groupName, IEnumerable<string> initialApps = null)
        {
            string nm = (groupName ?? "").Trim().Replace("|", "-");
            if (string.IsNullOrEmpty(nm)) return false;
            var existing = _groups.FirstOrDefault(g => string.Equals(g.Name, nm, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new LaunchpadGroup { Name = nm };
                _groups.Add(existing);
            }
            if (initialApps != null)
            {
                foreach (var app in initialApps)
                {
                    if (string.IsNullOrWhiteSpace(app)) continue;
                    foreach (var other in _groups) other.Apps.RemoveAll(x => string.Equals(x, app, StringComparison.OrdinalIgnoreCase));
                    existing.Apps.Add(app);
                    _newApps.Remove(app);
                }
            }
            GroupFileStore.Save(_groupsPath, _groups);
            SaveLists();
            return true;
        }

        public void RenameGroup(string oldName, string newName)
        {
            string nm = (newName ?? "").Trim().Replace("|", "-");
            if (string.IsNullOrEmpty(nm)) return;
            var g = _groups.FirstOrDefault(x => string.Equals(x.Name, oldName, StringComparison.OrdinalIgnoreCase));
            if (g == null) return;
            g.Name = nm;
            GroupFileStore.Save(_groupsPath, _groups);
        }

        public void DeleteGroup(string groupName)
        {
            _groups.RemoveAll(x => string.Equals(x.Name, groupName, StringComparison.OrdinalIgnoreCase));
            GroupFileStore.Save(_groupsPath, _groups);
        }

        public void AssignAppToGroup(string appName, string targetGroupName, DockItemData promoteSourceIfArchive = null, string insertBeforeApp = null)
        {
            if (string.IsNullOrWhiteSpace(appName) || string.IsNullOrWhiteSpace(targetGroupName)) return;
            var target = _groups.FirstOrDefault(x => string.Equals(x.Name, targetGroupName, StringComparison.OrdinalIgnoreCase));
            if (target == null) return;

            // Keep Launchpad-only / Archive apps strictly off the Dock when assigned to a custom group!
            // (GetAllKnownAppsLookup() resolves them directly from launchpad_apps / archive_apps / _hiddenApps.)
            foreach (var g in _groups) g.Apps.RemoveAll(x => string.Equals(x, appName, StringComparison.OrdinalIgnoreCase));
            int idx = -1;
            if (!string.IsNullOrEmpty(insertBeforeApp))
                idx = target.Apps.FindIndex(x => string.Equals(x, insertBeforeApp, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) target.Apps.Insert(idx, appName);
            else target.Apps.Add(appName);

            _newApps.Remove(appName);
            GroupFileStore.Save(_groupsPath, _groups);
            SaveLists();
        }

        public void RemoveAppFromAllGroups(string appName)
        {
            bool changed = false;
            foreach (var g in _groups)
            {
                if (g.Apps.RemoveAll(x => string.Equals(x, appName, StringComparison.OrdinalIgnoreCase)) > 0)
                    changed = true;
            }
            if (changed) GroupFileStore.Save(_groupsPath, _groups);
        }

        public void ReorderInsideGroup(string groupName, string srcApp, string dstApp)
        {
            var g = _groups.FirstOrDefault(x => string.Equals(x.Name, groupName, StringComparison.OrdinalIgnoreCase));
            if (g == null) return;
            int s = g.Apps.FindIndex(x => string.Equals(x, srcApp, StringComparison.OrdinalIgnoreCase));
            int d = g.Apps.FindIndex(x => string.Equals(x, dstApp, StringComparison.OrdinalIgnoreCase));
            if (s < 0 || d < 0 || s == d) return;
            string it = g.Apps[s]; g.Apps.RemoveAt(s); g.Apps.Insert(d, it);
            GroupFileStore.Save(_groupsPath, _groups);
        }

        public void MoveAppToTopInGroup(string groupName, string appName)
        {
            var g = _groups.FirstOrDefault(x => string.Equals(x.Name, groupName, StringComparison.OrdinalIgnoreCase));
            if (g == null) return;
            int s = g.Apps.FindIndex(x => string.Equals(x, appName, StringComparison.OrdinalIgnoreCase));
            if (s <= 0) return;
            string it = g.Apps[s]; g.Apps.RemoveAt(s); g.Apps.Insert(0, it);
            GroupFileStore.Save(_groupsPath, _groups);
        }

        public string GetAlias(string originalName)
        {
            string v;
            return (!string.IsNullOrEmpty(originalName) && _aliases.TryGetValue(originalName, out v)) ? v : null;
        }

        public void SetItemAlias(string originalName, string newDisplayName)
        {
            if (string.IsNullOrWhiteSpace(originalName)) return;
            string cleaned = (newDisplayName ?? "").Trim();
            if (string.IsNullOrEmpty(cleaned) || string.Equals(cleaned, originalName, StringComparison.Ordinal))
                _aliases.Remove(originalName);
            else
                _aliases[originalName] = cleaned;
            AliasFileStore.Save(_aliasesPath, _aliases);
            foreach (var a in _allDiscoveredApps)
                if (string.Equals(a.Name, originalName, StringComparison.OrdinalIgnoreCase))
                    a.DisplayName = GetAlias(a.Name);
            PopulateItems(true);
        }

        public bool PromptRenameItem(DockItemData item, Window owner = null)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name)) return false;
            bool changed = false;
            var dlg = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                SizeToContent = SizeToContent.WidthAndHeight, FontFamily = AppleTheme.FontCN
            };
            if (owner != null && owner.IsVisible) { dlg.Owner = owner; dlg.WindowStartupLocation = WindowStartupLocation.CenterOwner; }

            var card = new Border
            {
                Width = 368, CornerRadius = new CornerRadius(18), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(16), Padding = new Thickness(20, 16, 20, 16),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Opacity = 0.60, Color = Colors.Black }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "重命名显示名称", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary });
            sp.Children.Add(new TextBlock { Text = "原文件名：" + item.Name + "（仅改显示名，不改原文件）", FontSize = 11.2, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });

            var inputBox = new TextBox
            {
                Text = item.Label, FontFamily = AppleTheme.FontCN, FontSize = 13.5,
                Foreground = AppleTheme.TextPrimary, CaretBrush = AppleTheme.AppleBlue,
                Background = AppleTheme.CardBg, BorderBrush = AppleTheme.AppleBlue, BorderThickness = new Thickness(1.2),
                Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 12, 0, 14)
            };
            sp.Children.Add(inputBox);

            Func<string, bool, Action, Border> makeBtn = (lbl, accent, onClick) =>
            {
                Brush nBg = accent ? new SolidColorBrush(Color.FromArgb(AppleTheme.IsLight ? (byte)32 : (byte)58, 10, 132, 255)) : AppleTheme.CardBg;
                Brush fg = accent ? (AppleTheme.IsLight ? AppleTheme.AppleBlue : new SolidColorBrush(Color.FromRgb(135, 200, 255))) : AppleTheme.TextPrimary;
                var b = new Border
                {
                    CornerRadius = new CornerRadius(11), Background = nBg,
                    BorderBrush = accent ? new SolidColorBrush(Color.FromArgb(120, 10, 132, 255)) : AppleTheme.SubtleLine,
                    BorderThickness = new Thickness(1), Padding = new Thickness(12, 5, 12, 5), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = lbl, FontSize = 12, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal, Foreground = fg }
                };
                b.MouseEnter += (s, e) => b.Background = AppleTheme.HoverBg;
                b.MouseLeave += (s, e) => b.Background = nBg;
                b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
                return b;
            };

            var btnGrid = new Grid();
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var resetBtn = makeBtn("恢复原名", false, () => { SetItemAlias(item.Name, ""); changed = true; dlg.Close(); });
            resetBtn.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(resetBtn, 0); btnGrid.Children.Add(resetBtn);

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var cancelBtn = makeBtn("取消", false, () => dlg.Close());
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            var okBtn = makeBtn("确定", true, () => { SetItemAlias(item.Name, inputBox.Text); changed = true; dlg.Close(); });
            rightBtns.Children.Add(cancelBtn); rightBtns.Children.Add(okBtn);
            Grid.SetColumn(rightBtns, 1); btnGrid.Children.Add(rightBtns);
            sp.Children.Add(btnGrid);

            card.Child = sp; dlg.Content = card;
            dlg.Loaded += (s, e) => { inputBox.Focus(); inputBox.SelectAll(); };
            dlg.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) dlg.Close();
                else if (e.Key == Key.Enter) { SetItemAlias(item.Name, inputBox.Text); changed = true; dlg.Close(); }
            };
            dlg.ShowDialog();
            return changed;
        }

        public void LaunchExternalItem(DockItemData item, bool asAdmin = false, bool forceNewInstance = false) { LaunchItem(item, asAdmin, forceNewInstance); }

        private void BuildUI()
        {
            var root = new Grid { Background = Brushes.Transparent };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(20) });

            _tooltipText = new TextBlock { Foreground = Brushes.White, FontFamily = AppleTheme.FontCN, FontSize = 12.5, FontWeight = FontWeights.Medium, TextAlignment = TextAlignment.Center };
            _tooltipBorder = new Border
            {
                Child = _tooltipText,
                Background = new SolidColorBrush(Color.FromArgb(222, 22, 26, 34)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 4, 12, 4),
                Opacity = 0, IsHitTestVisible = false
            };
            _tooltipCanvas = new Canvas { Height = 36, ClipToBounds = false, IsHitTestVisible = false };
            _tooltipCanvas.Children.Add(_tooltipBorder);
            Grid.SetRow(_tooltipCanvas, 0);
            root.Children.Add(_tooltipCanvas);

            _outerShell = new Border { CornerRadius = new CornerRadius(22), Padding = new Thickness(10, 2, 10, 2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, AllowDrop = true };
            ApplyBackdropStyle();

            var dockRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            _leftPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            dockRow.Children.Add(_leftPanel);
            _divLeft = CreateVerticalDivider();
            dockRow.Children.Add(_divLeft);

            _btnLeft = CreateScrollArrow("‹", -1);
            dockRow.Children.Add(_btnLeft);

            _scrollPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            _scroller = new ScrollViewer
            {
                Content = _scrollPanel, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true
            };
            _scroller.PreviewMouseWheel += OnDockMouseWheel;
            _scroller.ScrollChanged += (s, e) => UpdateScrollIndicators();
            dockRow.Children.Add(_scroller);

            _btnRight = CreateScrollArrow("›", +1);
            dockRow.Children.Add(_btnRight);

            _divRight = CreateVerticalDivider();
            dockRow.Children.Add(_divRight);
            _rightPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            dockRow.Children.Add(_rightPanel);

            _outerShell.Child = dockRow;
            _outerShell.PreviewMouseWheel += OnDockMouseWheel;
            _outerShell.MouseRightButtonUp += (s, e) => { ToggleControlCenter(); e.Handled = true; };
            _outerShell.Drop += OnExternalFilesDropped;
            _outerShell.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (Config.AllowFreeDrag || ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt))
                {
                    try
                    {
                        DragMove();
                        Config.HorizontalOffset = Math.Round((Left + Width / 2.0) - (SystemParameters.PrimaryScreenWidth / 2.0));
                        Config.BottomOffset = Math.Round(Math.Max(8, SystemParameters.PrimaryScreenHeight - Height - Top));
                        SaveConfigPublic();
                        PinBottom();
                        e.Handled = true;
                    }
                    catch { }
                }
            };

            Grid.SetRow(_outerShell, 1);
            root.Children.Add(_outerShell);

            _scrollTrack = new Border
            {
                Width = 190, Height = 5, CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(78, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _scrollThumb = new Border
            {
                Width = 52, Height = 5, CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _scrollTrack.Child = _scrollThumb;

            _scrollHitArea = new Border
            {
                Width = 212, Height = 20,
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = _scrollTrack
            };
            Action<bool> setBarExpanded = (expanded) =>
            {
                double h = expanded ? 7.5 : 5.0;
                var cr = new CornerRadius(h / 2.0);
                _scrollTrack.CornerRadius = cr;
                _scrollThumb.CornerRadius = cr;
                _scrollTrack.BeginAnimation(HeightProperty, new DoubleAnimation(h, TimeSpan.FromMilliseconds(110)));
                _scrollThumb.BeginAnimation(HeightProperty, new DoubleAnimation(h, TimeSpan.FromMilliseconds(110)));
                _scrollTrack.Background = new SolidColorBrush(expanded ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(78, 255, 255, 255));
                _scrollThumb.Background = new SolidColorBrush(expanded ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(225, 255, 255, 255));
            };
            _scrollHitArea.MouseEnter += (s, e) => setBarExpanded(true);
            _scrollHitArea.MouseLeave += (s, e) => { if (!_draggingScrollBar) setBarExpanded(false); };
            _scrollHitArea.PreviewMouseWheel += OnDockMouseWheel;
            _scrollHitArea.MouseLeftButtonDown += (s, e) =>
            {
                double max = _scroller.ScrollableWidth;
                if (max <= 0) return;
                _draggingScrollBar = true;
                HideTooltip();
                setBarExpanded(true);
                _scrollHitArea.CaptureMouse();

                double localX = e.GetPosition(_scrollTrack).X;
                double thumbLeft = _scrollThumb.Margin.Left;
                double thumbW = Math.Max(26, _scrollThumb.Width);
                bool hitThumb = (localX >= thumbLeft - 8 && localX <= thumbLeft + thumbW + 8);
                if (hitThumb)
                {
                    _scrollDragStartX = localX;
                    _scrollDragStartOffset = _scroller.HorizontalOffset;
                }
                else
                {
                    double usable = Math.Max(1.0, _scrollTrack.Width - thumbW);
                    double frac = Math.Max(0.0, Math.Min(1.0, (localX - thumbW / 2.0) / usable));
                    double jumpOffset = max * frac;
                    _scrollDragStartX = localX;
                    _scrollDragStartOffset = jumpOffset;
                    SmoothScrollTo(jumpOffset);
                }
                e.Handled = true;
            };
            _scrollHitArea.MouseMove += (s, e) =>
            {
                if (_draggingScrollBar && e.LeftButton == MouseButtonState.Pressed)
                {
                    ScrubScrollBarRelative(e.GetPosition(_scrollTrack).X);
                    e.Handled = true;
                }
            };
            _scrollHitArea.MouseLeftButtonUp += (s, e) =>
            {
                if (_draggingScrollBar)
                {
                    _draggingScrollBar = false;
                    _scrollHitArea.ReleaseMouseCapture();
                    if (!_scrollHitArea.IsMouseOver) setBarExpanded(false);
                    e.Handled = true;
                }
            };
            _scrollHitArea.LostMouseCapture += (s, e) =>
            {
                if (_draggingScrollBar)
                {
                    _draggingScrollBar = false;
                    if (!_scrollHitArea.IsMouseOver) setBarExpanded(false);
                }
            };
            Grid.SetRow(_scrollHitArea, 2);
            root.Children.Add(_scrollHitArea);

            Content = root;
        }

        private void ApplyBackdropStyle()
        {
            if (Config.ShowBackdropPill)
            {
                _outerShell.Background = new SolidColorBrush(Color.FromArgb(88, 20, 24, 34));
                _outerShell.BorderBrush = new SolidColorBrush(Color.FromArgb(72, 255, 255, 255));
                _outerShell.BorderThickness = new Thickness(1);
            }
            else
            {
                _outerShell.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
                _outerShell.BorderBrush = null;
                _outerShell.BorderThickness = new Thickness(0);
            }
        }

        private double IconTopPad { get { return Math.Ceiling(Config.IconSize * 0.24) + 10.0; } }

        private StackPanel CreateVerticalDivider()
        {
            double h = Config.IconSize * 0.72;
            var stack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(7, IconTopPad + Math.Round(Config.IconSize * 0.14), 7, 0) };
            stack.Children.Add(new Rectangle { Width = 1.3, Height = h, Fill = new SolidColorBrush(Color.FromArgb(115, 255, 255, 255)), RadiusX = 0.6, RadiusY = 0.6 });
            stack.Children.Add(new Rectangle { Width = 1.3, Height = h * 0.45, Margin = new Thickness(0, Math.Round(Config.IconSize * 0.16), 0, 0), Fill = new LinearGradientBrush(Color.FromArgb(55, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90) });
            return stack;
        }

        private Button CreateScrollArrow(string glyph, int dir)
        {
            var btn = new Button
            {
                Content = new TextBlock
                {
                    Text = glyph, FontFamily = new FontFamily("Segoe UI"), FontSize = 24, FontWeight = FontWeights.Light, Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -3, 0, 0),
                    Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.7, Color = Colors.Black }
                },
                Width = 24, Height = Config.IconSize, Margin = new Thickness(1, IconTopPad, 1, 0), VerticalAlignment = VerticalAlignment.Top,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Opacity = 0.78, Focusable = false
            };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter)); cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center); cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp); tpl.VisualTree = bd; btn.Template = tpl;
            btn.MouseEnter += (s, e) => btn.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(140)));
            btn.MouseLeave += (s, e) => btn.BeginAnimation(OpacityProperty, new DoubleAnimation(0.78, TimeSpan.FromMilliseconds(180)));
            btn.Click += (s, e) => ScrollTargetBy(dir * 4 * ItemSlotWidth);
            return btn;
        }

        private void UpdateDockChromeGeometry()
        {
            double topPad = IconTopPad;
            double sz = Config.IconSize;
            Action<StackPanel> syncDiv = (div) =>
            {
                if (div == null || div.Children.Count < 2) return;
                double h = sz * 0.72;
                div.Margin = new Thickness(7, topPad + Math.Round(sz * 0.14), 7, 0);
                var r1 = div.Children[0] as Rectangle;
                var r2 = div.Children[1] as Rectangle;
                if (r1 != null) r1.Height = h;
                if (r2 != null) { r2.Height = h * 0.45; r2.Margin = new Thickness(0, Math.Round(sz * 0.16), 0, 0); }
            };
            syncDiv(_divLeft);
            syncDiv(_divRight);
            if (_btnLeft != null) { _btnLeft.Height = sz; _btnLeft.Margin = new Thickness(1, topPad, 1, 0); }
            if (_btnRight != null) { _btnRight.Height = sz; _btnRight.Margin = new Thickness(1, topPad, 1, 0); }
        }

        private double ItemSlotWidth { get { return Config.IconSize + 14.0; } }

        private DockItemData ResolveLeftPinnedSlot2(string taskmgrExe)
        {
            string spec = (Config.LeftPinnedApp2 ?? "").Trim();
            if (!string.IsNullOrEmpty(spec) && !string.Equals(spec, "TASKMGR", StringComparison.OrdinalIgnoreCase))
            {
                string exp = Environment.ExpandEnvironmentVariables(spec);
                if (File.Exists(exp) || Directory.Exists(exp))
                {
                    string nm = Directory.Exists(exp) ? Path.GetFileName(exp.TrimEnd('\\')) : Path.GetFileNameWithoutExtension(exp);
                    _activePinnedSlot2Name = nm;
                    return new DockItemData { Name = nm, DisplayName = GetAlias(nm), FullPath = exp, SpecialAction = "PINNED2_CUSTOM", Icon = ShellIconHelper.GetHighResIcon(exp, 256) };
                }
                var match = _allDiscoveredApps.FirstOrDefault(a => string.Equals(a.Name, spec, StringComparison.OrdinalIgnoreCase))
                    ?? GetLaunchpadArchiveApps().FirstOrDefault(a => string.Equals(a.Name, spec, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    EnsureItemIcon(match);
                    _activePinnedSlot2Name = match.Name;
                    return new DockItemData { Name = match.Name, DisplayName = match.DisplayName, FullPath = match.FullPath, SpecialAction = "PINNED2_CUSTOM", Icon = match.Icon };
                }
            }
            _activePinnedSlot2Name = "";
            return new DockItemData { Name = "任务管理器", FullPath = taskmgrExe, SpecialAction = "TASKMGR", Icon = ShellIconHelper.GetHighResIcon(taskmgrExe, 256) };
        }

        public void PopulateItems(bool preserveScroll = false)
        {
            double prevOffset = _scroller.HorizontalOffset;
            _leftPanel.Children.Clear();
            _scrollPanel.Children.Clear();
            _rightPanel.Children.Clear();
            _runningDots.Clear();
            _slotAnchors.Clear();

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string explorerExe = Path.Combine(winDir, "explorer.exe");
            string taskmgrExe = Path.Combine(winDir, @"System32\Taskmgr.exe");

            _allDiscoveredApps = DiscoverApps(eagerIcons: _isPreviewOnly);
            _customOrder = _allDiscoveredApps.Select(a => a.Name).ToList();

            var pin2 = ResolveLeftPinnedSlot2(taskmgrExe);
            EnsureItemIcon(pin2);
            foreach (var it in new[] {
                new DockItemData { Name = "文件资源管理器", FullPath = explorerExe, SpecialAction = "EXPLORER", Icon = ShellIconHelper.GetHighResIcon(explorerExe, 256) },
                pin2
            }) _leftPanel.Children.Add(CreateDockIconVisual(it, false));

            var apps = _allDiscoveredApps.Where(a =>
                !_hiddenApps.Contains(a.Name) &&
                (string.IsNullOrEmpty(_activePinnedSlot2Name) || !string.Equals(a.Name, _activePinnedSlot2Name, StringComparison.OrdinalIgnoreCase))
            ).ToList();
            if (Config.FrequentOnly && apps.Count > Config.VisibleCount) apps = apps.Take(Config.VisibleCount).ToList();
            _visibleScrollApps = apps;

            // Instant startup: load icons synchronously ONLY for the first screen (+2), hydrate the rest in background!
            int eagerLimit = _isPreviewOnly ? apps.Count : Math.Min(apps.Count, Math.Max(14, Config.VisibleCount + 2));
            var lazyTargets = new List<Tuple<DockItemData, Image, Image>>();
            for (int i = 0; i < apps.Count; i++)
            {
                var it = apps[i];
                if (i < eagerLimit) EnsureItemIcon(it);
                Image mImg, rImg;
                _scrollPanel.Children.Add(CreateDockIconVisual(it, true, out mImg, out rImg));
                if (it.Icon == null) lazyTargets.Add(Tuple.Create(it, mImg, rImg));
            }
            if (!_isPreviewOnly && lazyTargets.Count > 0)
            {
                int myGen = System.Threading.Interlocked.Increment(ref _iconHydrateGen);
                var hiddenSnapshot = _allDiscoveredApps.Where(a => a.Icon == null && _hiddenApps.Contains(a.Name)).ToList();
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    foreach (var pair in lazyTargets)
                    {
                        if (_iconHydrateGen != myGen) return;
                        try
                        {
                            var ico = ShellIconHelper.GetHighResIcon(pair.Item1.FullPath, 256);
                            pair.Item1.Icon = ico;
                            var target = pair;
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (_iconHydrateGen != myGen) return;
                                if (target.Item2 != null) target.Item2.Source = ico;
                                if (target.Item3 != null) target.Item3.Source = ico;
                            }), DispatcherPriority.Background);
                        }
                        catch { }
                    }
                    foreach (var h in hiddenSnapshot)
                    {
                        if (_iconHydrateGen != myGen) return;
                        try { h.Icon = ShellIconHelper.GetHighResIcon(h.FullPath, 256); } catch { }
                    }
                });
            }

            foreach (var it in new[] {
                new DockItemData { Name = "应用启动台", SpecialAction = "LAUNCHPAD", Icon = ShellIconHelper.CreateLaunchpadIcon(Config.Theme) },
                new DockItemData { Name = "控制中心", SpecialAction = "SETTINGS", Icon = ShellIconHelper.CreateSettingsToggleIcon(Config.Theme) }
            }) _rightPanel.Children.Add(CreateDockIconVisual(it, false));

            int showCnt = Math.Min(Math.Max(6, Config.VisibleCount), Math.Max(1, apps.Count));
            _scroller.Width = showCnt * ItemSlotWidth;

            if (apps.Count > showCnt)
            {
                _scroller.OpacityMask = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(40, 255, 255, 255), 0.0), new GradientStop(Colors.White, 0.035),
                        new GradientStop(Colors.White, 0.965), new GradientStop(Color.FromArgb(40, 255, 255, 255), 1.0)
                    }
                };
            }
            else _scroller.OpacityMask = null;

            UpdateDockChromeGeometry();
            PositionWindow();
            if (preserveScroll)
            {
                _targetOffset = Math.Min(prevOffset, Math.Max(0, _scroller.ScrollableWidth));
                _currentOffset = _targetOffset;
                _scroller.ScrollToHorizontalOffset(_targetOffset);
            }
            else { _targetOffset = 0; _currentOffset = 0; _scroller.ScrollToHorizontalOffset(0); }
            UpdateScrollIndicators();
        }

        private List<DockItemData> DiscoverApps(HashSet<string> detectNewAgainst = null, List<string> outNewNames = null, bool eagerIcons = false)
        {
            var dict = new Dictionary<string, DockItemData>(StringComparer.OrdinalIgnoreCase);
            var dirs = new List<string> { _customAppsDir, NativeWin32.GetLiveDesktopPath() };
            if (Config.IncludePublicDesktop) dirs.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));

            foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".lnk" && ext != ".exe" && ext != ".url") continue;
                    if (Config.ExcludeFolderShortcuts && ShellIconHelper.IsFolderShortcut(file)) continue;
                    string baseName = Path.GetFileNameWithoutExtension(file);
                    if (dict.ContainsKey(baseName)) continue;

                    dict[baseName] = new DockItemData
                    {
                        Name = baseName,
                        DisplayName = GetAlias(baseName),
                        FullPath = file,
                        Icon = eagerIcons ? ShellIconHelper.GetHighResIcon(file, 256) : null
                    };
                    if (detectNewAgainst != null && outNewNames != null && !detectNewAgainst.Contains(baseName)) outNewNames.Add(baseName);
                }
            }

            var ordered = new List<DockItemData>();
            foreach (var name in _customOrder) { if (dict.ContainsKey(name)) { ordered.Add(dict[name]); dict.Remove(name); } }
            foreach (var kv in dict.OrderBy(k => k.Key, StringComparer.CurrentCultureIgnoreCase)) ordered.Add(kv.Value);
            return ordered;
        }

        private void OnExternalFilesDropped(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            try
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                Directory.CreateDirectory(_customAppsDir);
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                var added = new List<string>();
                foreach (var f in files)
                {
                    if (!File.Exists(f)) continue;
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    string baseName = Path.GetFileNameWithoutExtension(f);
                    string dstLnk = Path.Combine(_customAppsDir, baseName + ".lnk");
                    if (ext == ".lnk") { File.Copy(f, dstLnk, true); added.Add(baseName); }
                    else if (ext == ".exe" || ext == ".bat")
                    {
                        dynamic sc = shell.CreateShortcut(dstLnk);
                        sc.TargetPath = f; sc.WorkingDirectory = Path.GetDirectoryName(f); sc.Save();
                        added.Add(baseName);
                    }
                }
                if (added.Count > 0)
                {
                    foreach (var nm in added)
                    {
                        _newApps.Add(nm); _hiddenApps.Remove(nm);
                        if (!_customOrder.Any(x => string.Equals(x, nm, StringComparison.OrdinalIgnoreCase)))
                            _customOrder.Insert(Math.Min(Config.VisibleCount, _customOrder.Count), nm);
                    }
                    SaveLists(); PopulateItems(true);
                }
            }
            catch { }
        }

        private void ReorderApp(string srcName, string dstName)
        {
            if (string.Equals(srcName, dstName, StringComparison.OrdinalIgnoreCase)) return;
            int s = _customOrder.FindIndex(n => string.Equals(n, srcName, StringComparison.OrdinalIgnoreCase));
            int d = _customOrder.FindIndex(n => string.Equals(n, dstName, StringComparison.OrdinalIgnoreCase));
            if (s < 0 || d < 0) return;
            string item = _customOrder[s]; _customOrder.RemoveAt(s); _customOrder.Insert(d, item);
            SaveLists(); PopulateItems(true);
        }

        private void MoveVisibleAppBy(string appName, int delta)
        {
            int idx = _visibleScrollApps.FindIndex(a => string.Equals(a.Name, appName, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return;
            int target = Math.Max(0, Math.Min(_visibleScrollApps.Count - 1, idx + delta));
            if (target != idx) ReorderApp(appName, _visibleScrollApps[target].Name);
        }

        private void MoveAppToTop(string appName)
        {
            int s = _customOrder.FindIndex(n => string.Equals(n, appName, StringComparison.OrdinalIgnoreCase));
            if (s <= 0) return;
            string item = _customOrder[s]; _customOrder.RemoveAt(s); _customOrder.Insert(0, item);
            SaveLists(); PopulateItems(false);
        }

        private UIElement CreateDockIconVisual(DockItemData item, bool isScrollableApp)
        {
            Image m, r;
            return CreateDockIconVisual(item, isScrollableApp, out m, out r);
        }

        private UIElement CreateDockIconVisual(DockItemData item, bool isScrollableApp, out Image outMainImg, out Image outReflImg)
        {
            double sz = Config.IconSize;
            double reflH = Math.Round(sz * 0.56);
            double topPad = IconTopPad;

            var slot = new Grid { Width = ItemSlotWidth, Height = topPad + sz + reflH + 8, Background = Brushes.Transparent, Cursor = Cursors.Hand, ClipToBounds = false, AllowDrop = isScrollableApp };
            var stack = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, topPad, 0, 0) };

            var iconScale = new ScaleTransform(1.0, 1.0);
            var iconShift = new TranslateTransform(0, 0);
            var iconGroup = new TransformGroup(); iconGroup.Children.Add(iconScale); iconGroup.Children.Add(iconShift);
            slot.Tag = Tuple.Create(iconScale, iconShift, item.Label);

            // Zero live per-icon DropShadowEffect shader + Fant multi-tap downsampling -> razor-sharp anti-aliased icons on 24" 1080p & 2K/4K + smooth 60-144 FPS!
            var mainImg = new Image
            {
                Source = item.Icon, Width = sz, Height = sz, Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.85), RenderTransform = iconGroup
            };
            RenderOptions.SetBitmapScalingMode(mainImg, BitmapScalingMode.Fant);
            outMainImg = mainImg;
            stack.Children.Add(mainImg);

            // Subtle macOS-style running indicator pill dot (shown when app has an open window)
            var runDot = new Border
            {
                Width = 6, Height = 3.2, CornerRadius = new CornerRadius(1.6),
                Background = AppleTheme.Accent,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            stack.Children.Add(runDot);
            if (!string.IsNullOrEmpty(item.Name) && item.SpecialAction != "SETTINGS" && item.SpecialAction != "LAUNCHPAD")
            {
                string procHint = ResolveProcHint(item);
                _runningDots[item.Name] = Tuple.Create(runDot, procHint, item.SpecialAction ?? "");
                _slotAnchors[item.Name] = slot;
            }

            var reflShift = new TranslateTransform(0, 0);
            var reflGroup = new TransformGroup(); reflGroup.Children.Add(new ScaleTransform(1.0, -1.0)); reflGroup.Children.Add(reflShift);
            bool softRefl = string.Equals(Config.ReflectionStyle, "Soft", StringComparison.OrdinalIgnoreCase);
            var reflImg = new Image
            {
                Source = item.Icon, Width = sz, Height = sz, Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = reflGroup, IsHitTestVisible = false,
                Opacity = Config.ReflectionOpacity
            };
            if (softRefl)
                reflImg.Effect = new BlurEffect { Radius = 1.8, KernelType = KernelType.Gaussian };
            RenderOptions.SetBitmapScalingMode(reflImg, BitmapScalingMode.Fant);
            outReflImg = reflImg;
            Canvas.SetLeft(reflImg, 0);
            Canvas.SetTop(reflImg, 0);

            // Use Canvas (not Grid!) so WPF does NOT impose a pre-transform LayoutClip at reflH,
            // ensuring ScaleTransform(1, -1) mirrors the exact BOTTOM edge of the icon downward!
            var reflMask = new LinearGradientBrush { StartPoint = new Point(0.5, 0.0), EndPoint = new Point(0.5, 1.0) };
            if (softRefl)
            {
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(165, 255, 255, 255), 0.00));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(92, 255, 255, 255), 0.22));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(36, 255, 255, 255), 0.48));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(8, 255, 255, 255), 0.72));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.86));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.00));
            }
            else
            {
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(215, 255, 255, 255), 0.0));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(95, 255, 255, 255), 0.44));
                reflMask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
            }
            var reflClip = new Canvas
            {
                Width = sz, Height = reflH, Margin = new Thickness(0, 1, 0, 0), ClipToBounds = true, IsHitTestVisible = false,
                OpacityMask = reflMask
            };
            if (softRefl) reflClip.CacheMode = new BitmapCache { RenderAtScale = 2.0, SnapsToDevicePixels = false };
            reflClip.Children.Add(reflImg);
            stack.Children.Add(reflClip);
            slot.Children.Add(stack);

            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            var durIn = TimeSpan.FromMilliseconds(130); var durOut = TimeSpan.FromMilliseconds(170);

            slot.MouseEnter += (s, e) =>
            {
                iconScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.18, durIn) { EasingFunction = ease });
                iconScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.18, durIn) { EasingFunction = ease });
                iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6.0, durIn) { EasingFunction = ease });
                reflShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(4.0, durIn) { EasingFunction = ease });
                reflImg.BeginAnimation(OpacityProperty, new DoubleAnimation(Config.ReflectionOpacity * 0.55, durIn));
                ShowTooltip(item.Label, slot);
            };
            slot.MouseLeave += (s, e) =>
            {
                iconScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, durOut) { EasingFunction = ease });
                iconScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, durOut) { EasingFunction = ease });
                iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, durOut) { EasingFunction = ease });
                reflShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, durOut) { EasingFunction = ease });
                reflImg.BeginAnimation(OpacityProperty, new DoubleAnimation(Config.ReflectionOpacity, durOut));
                HideTooltip();
            };

            if (isScrollableApp)
            {
                slot.PreviewMouseLeftButtonDown += (s, e) => { _dragStartPoint = e.GetPosition(this); _draggingAppName = item.Name; _wasDragged = false; };
                slot.PreviewMouseMove += (s, e) =>
                {
                    if (e.LeftButton == MouseButtonState.Pressed && _draggingAppName == item.Name && !Config.AllowFreeDrag)
                    {
                        var cur = e.GetPosition(this);
                        if (Math.Abs(cur.X - _dragStartPoint.X) > 10 || Math.Abs(cur.Y - _dragStartPoint.Y) > 10)
                        {
                            _wasDragged = true;
                            ShowTooltip("拖到目标图标上松手换位: " + item.Label, slot);
                            DragDrop.DoDragDrop(slot, new DataObject("DewDockApp", item.Name), DragDropEffects.Move);
                            _draggingAppName = null; HideTooltip();
                        }
                    }
                };
                slot.DragEnter += (s, e) => { if (e.Data.GetDataPresent("DewDockApp")) { iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10.0, durIn)); e.Effects = DragDropEffects.Move; e.Handled = true; } };
                slot.DragLeave += (s, e) => iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, durOut));
                slot.Drop += (s, e) =>
                {
                    iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, durOut));
                    if (e.Data.GetDataPresent("DewDockApp")) { string src = e.Data.GetData("DewDockApp") as string; if (!string.IsNullOrEmpty(src)) ReorderApp(src, item.Name); e.Handled = true; }
                };
                slot.MouseRightButtonUp += (s, e) => { ShowAppleAppPopover(item, e.GetPosition(this)); e.Handled = true; };
            }
            else if (item.SpecialAction == "PINNED2_CUSTOM" || item.SpecialAction == "TASKMGR")
            {
                slot.MouseRightButtonUp += (s, e) => { ShowPinnedSlot2Popover(item, e.GetPosition(this)); e.Handled = true; };
            }

            slot.MouseLeftButtonUp += (s, e) =>
            {
                if (_wasDragged) { _wasDragged = false; return; }
                _draggingAppName = null;
                iconShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-2.0, -6.0, TimeSpan.FromMilliseconds(120)));
                bool asAdmin = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift);
                bool forceNew = !asAdmin && ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift);
                LaunchItem(item, asAdmin, forceNew);
                e.Handled = true;
            };
            return slot;
        }

        private void ShowPinnedSlot2Popover(DockItemData item, Point clickPt)
        {
            HideTooltip();
            var pop = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight, FontFamily = AppleTheme.FontCN };
            bool closed = false; Action closePop = () => { if (!closed) { closed = true; try { pop.Close(); } catch { } } };
            var card = new Border { Width = 250, CornerRadius = new CornerRadius(15), Background = AppleTheme.PanelBg, BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1), Margin = new Thickness(12), Padding = new Thickness(6), Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = AppleTheme.IsLight ? 0.25 : 0.55, Color = Colors.Black } };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = item.Label, FontFamily = AppleTheme.FontCN, FontSize = 12.2, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, Margin = new Thickness(10, 5, 10, 6), TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 0, 6, 4) });
            sp.Children.Add(AppleTheme.MakeActionRow("▶", Config.FocusRunningApp ? "打开 / 切回窗口" : "打开应用", "", () => { closePop(); LaunchItem(item, false, false); }));
            sp.Children.Add(AppleTheme.MakeActionRow("🛡", "以管理员身份运行", "Ctrl+Shift", () => { closePop(); LaunchItem(item, true, true); }, accent: true));
            if (item.SpecialAction == "PINNED2_CUSTOM")
                sp.Children.Add(AppleTheme.MakeActionRow("↩", "恢复为任务管理器", "", () => { closePop(); SetLeftPinnedApp2(""); }));
            card.Child = sp; pop.Content = card;
            pop.Deactivated += (s, e) => closePop();
            pop.KeyDown += (s, e) => { if (e.Key == Key.Escape) closePop(); };
            pop.Show();
            pop.Left = Math.Max(16, Math.Min(SystemParameters.PrimaryScreenWidth - pop.ActualWidth - 16, Left + clickPt.X - pop.ActualWidth / 2.0));
            pop.Top = Math.Max(24, Top - pop.ActualHeight + 24);
            pop.Activate();
        }

        private void ShowAppleAppPopover(DockItemData item, Point clickPt)
        {
            HideTooltip();
            var pop = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight };
            bool closed = false; Action closePop = () => { if (!closed) { closed = true; try { pop.Close(); } catch { } } };

            var card = new Border { Width = 264, CornerRadius = new CornerRadius(15), Background = AppleTheme.PanelBg, BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1), Margin = new Thickness(12), Padding = new Thickness(6), Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = 0.55, Color = Colors.Black } };
            var sp = new StackPanel();
            var hdr = new Grid { Margin = new Thickness(8, 4, 6, 6) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.Children.Add(new TextBlock { Text = item.Label, FontFamily = AppleTheme.FontCN, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var xBtn = new TextBlock { Text = "✕", FontSize = 11, Foreground = AppleTheme.TextSecondary, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            xBtn.MouseLeftButtonUp += (s, e) => closePop();
            Grid.SetColumn(xBtn, 1); hdr.Children.Add(xBtn);
            sp.Children.Add(hdr);
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 0, 6, 4) });
            sp.Children.Add(AppleTheme.MakeActionRow("▶", Config.FocusRunningApp ? "打开 / 切回窗口" : "打开应用", "", () => { closePop(); LaunchItem(item, false, false); }));
            sp.Children.Add(AppleTheme.MakeActionRow("＋", "新开窗口 / 新实例", "Shift", () => { closePop(); LaunchItem(item, false, true); }));
            sp.Children.Add(AppleTheme.MakeActionRow("🛡", "以管理员身份运行", "Ctrl+Shift", () => { closePop(); LaunchItem(item, true, true); }, accent: true));
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
            sp.Children.Add(AppleTheme.MakeActionRow("⤒", "置顶到第 1 位", "", () => { closePop(); MoveAppToTop(item.Name); }));
            sp.Children.Add(AppleTheme.MakeActionRow("📌", "固定到左侧常驻", "", () => { closePop(); SetLeftPinnedApp2(!string.IsNullOrEmpty(item.FullPath) ? item.FullPath : item.Name); }));
            sp.Children.Add(AppleTheme.MakeActionRow("←", "向左移一位", "", () => { closePop(); MoveVisibleAppBy(item.Name, -1); }));
            sp.Children.Add(AppleTheme.MakeActionRow("→", "向右移一位", "", () => { closePop(); MoveVisibleAppBy(item.Name, +1); }));
            sp.Children.Add(AppleTheme.MakeActionRow("★", "图标排序", "", () => { closePop(); OpenOrderManager(); }));
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
            sp.Children.Add(AppleTheme.MakeActionRow("✎", "重命名", "", () => { closePop(); PromptRenameItem(item); }));
            sp.Children.Add(AppleTheme.MakeActionRow("👁", "仅在启动台显示", "", () => { closePop(); DemoteCommonItemToArchive(item, removeFromGroups: false); }));
            if (!string.IsNullOrEmpty(item.FullPath))
            {
                sp.Children.Add(AppleTheme.MakeActionRow("⊞", "固定到「开始」菜单", "", () => { closePop(); NativeWin32.TryPinToStartMenu(item.FullPath); }));
                sp.Children.Add(AppleTheme.MakeActionRow("📂", "打开文件位置", "", () => { closePop(); try { Process.Start("explorer.exe", "/select,\"" + item.FullPath + "\""); } catch { } }));
                sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
                sp.Children.Add(AppleTheme.MakeActionRow("🗑", "删除图标", "", () => { closePop(); PromptDeleteItem(item); }, danger: true));
            }

            card.Child = sp; pop.Content = card;
            pop.Deactivated += (s, e) => closePop();
            pop.KeyDown += (s, e) => { if (e.Key == Key.Escape) closePop(); };
            pop.Show();
            pop.Left = Math.Max(16, Math.Min(SystemParameters.PrimaryScreenWidth - pop.ActualWidth - 16, Left + clickPt.X - pop.ActualWidth / 2.0));
            pop.Top = Math.Max(24, Top - pop.ActualHeight + 24);
            pop.Activate();
        }

        public void OpenOrderManager()
        {
            foreach (var a in _allDiscoveredApps) EnsureItemIcon(a);
            var dlg = new OrderManagerWindow(_allDiscoveredApps, _hiddenApps, _newApps, Config.VisibleCount, (newOrder, newHidden) =>
            {
                _customOrder = newOrder; _hiddenApps = newHidden; _newApps.Clear();
                SaveLists(); PopulateItems(false);
            });
            dlg.Show(); dlg.Activate();
        }

        private void ShowTooltip(string text, FrameworkElement anchor = null)
        {
            _tooltipText.Text = text;
            _tooltipBorder.Measure(new Size(double.PositiveInfinity, 36));
            double tipW = _tooltipBorder.DesiredSize.Width;
            double tipH = _tooltipBorder.DesiredSize.Height;
            double canvasW = (_tooltipCanvas.ActualWidth > 10) ? _tooltipCanvas.ActualWidth : Width;
            double targetLeft = (canvasW - tipW) / 2.0;

            if (anchor != null && anchor.ActualWidth > 0 && _tooltipCanvas.IsLoaded)
            {
                try
                {
                    Point center = anchor.TranslatePoint(new Point(anchor.ActualWidth / 2.0, 0), _tooltipCanvas);
                    targetLeft = center.X - tipW / 2.0;
                }
                catch { }
            }
            targetLeft = Math.Max(8, Math.Min(Math.Max(8, canvasW - tipW - 14), targetLeft));
            Canvas.SetTop(_tooltipBorder, Math.Max(0, 34 - tipH));

            double curLeft = Canvas.GetLeft(_tooltipBorder);
            if (double.IsNaN(curLeft) || _tooltipBorder.Opacity < 0.08)
            {
                _tooltipBorder.BeginAnimation(Canvas.LeftProperty, null);
                Canvas.SetLeft(_tooltipBorder, targetLeft);
            }
            else
            {
                _tooltipBorder.BeginAnimation(Canvas.LeftProperty,
                    new DoubleAnimation(curLeft, targetLeft, TimeSpan.FromMilliseconds(110))
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    });
            }
            _tooltipBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120)));
        }

        private void HideTooltip() { _tooltipBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150))); }

        private void OnDockMouseWheel(object sender, MouseWheelEventArgs e)
        {
            HideTooltip();
            ScrollTargetBy((e.Delta > 0 ? -1 : 1) * ItemSlotWidth * 2.4);
            e.Handled = true;
        }

        private void SmoothScrollTo(double offset)
        {
            double max = _scroller.ScrollableWidth;
            if (max <= 0) return;
            _targetOffset = Math.Max(0, Math.Min(max, offset));
            if (!_animatingScroll)
            {
                _animatingScroll = true;
                _currentOffset = _scroller.HorizontalOffset;
                CompositionTarget.Rendering += OnSmoothScrollFrame;
            }
        }

        private void ScrubScrollBarRelative(double curX)
        {
            double max = _scroller.ScrollableWidth;
            if (max <= 0) return;
            double thumbW = Math.Max(26, _scrollThumb.Width);
            double usable = Math.Max(1.0, _scrollTrack.Width - thumbW);
            double sens = Math.Max(0.25, Math.Min(2.50, Config.ScrollBarSensitivity));
            double dx = curX - _scrollDragStartX;
            double raw = _scrollDragStartOffset + dx * (max / usable) * sens;
            double clamped = Math.Max(0.0, Math.Min(max, raw));
            // Prevent dead-zone when reversing direction past bounds
            if (raw != clamped)
            {
                _scrollDragStartX = curX;
                _scrollDragStartOffset = clamped;
            }
            SmoothScrollTo(clamped);
        }

        private void ScrollTargetBy(double delta)
        {
            double max = _scroller.ScrollableWidth;
            if (max <= 0) return;
            SmoothScrollTo(_targetOffset + delta);
        }

        private void OnSmoothScrollFrame(object sender, EventArgs e)
        {
            double diff = _targetOffset - _currentOffset;
            if (Math.Abs(diff) < 0.6)
            {
                _currentOffset = _targetOffset; _scroller.ScrollToHorizontalOffset(_currentOffset);
                CompositionTarget.Rendering -= OnSmoothScrollFrame; _animatingScroll = false; UpdateScrollIndicators(); return;
            }
            double factor = _draggingScrollBar ? 0.42 : 0.24;
            _currentOffset += diff * factor; _scroller.ScrollToHorizontalOffset(_currentOffset); UpdateScrollIndicators();
        }

        private void UpdateScrollIndicators()
        {
            double max = _scroller.ScrollableWidth;
            if (max <= 1) { _scrollHitArea.Visibility = Visibility.Collapsed; _btnLeft.Visibility = Visibility.Collapsed; _btnRight.Visibility = Visibility.Collapsed; return; }
            _scrollHitArea.Visibility = Visibility.Visible; _btnLeft.Visibility = Visibility.Visible; _btnRight.Visibility = Visibility.Visible;
            double ratio = _scroller.ViewportWidth / Math.Max(1, _scroller.ExtentWidth);
            double thumbW = Math.Max(26, _scrollTrack.Width * ratio);
            _scrollThumb.Width = thumbW;
            _scrollThumb.Margin = new Thickness((_scrollTrack.Width - thumbW) * (_scroller.HorizontalOffset / max), 0, 0, 0);
        }

        private void PositionWindow()
        {
            UpdateLayout();
            double slotH = IconTopPad + Config.IconSize + Math.Round(Config.IconSize * 0.56) + 8;
            double totalH = 36 + (slotH + 8) + 22;
            double totalW = _scroller.Width + (4 * ItemSlotWidth) + 110;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            Width = Math.Min(sw - 40, totalW); Height = totalH;
            Left = Math.Max(12, Math.Min(sw - Width - 12, (sw - Width) / 2.0 + Config.HorizontalOffset));
            Top = Math.Max(36, Math.Min(sh - Height - 8, sh - Height - Config.BottomOffset));
        }

        private void LaunchItem(DockItemData item, bool asAdmin = false, bool forceNewInstance = false)
        {
            try
            {
                if (item.SpecialAction == "SETTINGS") { ToggleControlCenter(); return; }
                if (item.SpecialAction == "LAUNCHPAD") { ToggleLaunchpad(); return; }
                if (item.SpecialAction == "EXPLORER")
                {
                    if (Config.FocusRunningApp && !asAdmin && !forceNewInstance &&
                        TryToggleOrFocusWithGenie(item, null, null, matchExplorerWindow: true))
                        return;
                    Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
                    return;
                }
                if (item.SpecialAction == "TASKMGR")
                {
                    if (Config.FocusRunningApp && !asAdmin && !forceNewInstance &&
                        TryToggleOrFocusWithGenie(item, item.FullPath, null, matchExplorerWindow: false))
                        return;
                    Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true, Verb = asAdmin ? "runas" : "" });
                    return;
                }
                if (item.SpecialAction == "CUSTOM_DIR") { OpenCustomAppsFolder(); return; }
                if (!string.IsNullOrEmpty(item.FullPath))
                {
                    if (Directory.Exists(item.FullPath))
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + item.FullPath + "\"") { UseShellExecute = true });
                        return;
                    }
                    string targetPath = item.FullPath;
                    if (!File.Exists(targetPath))
                    {
                        // Desktop folder may have moved (e.g. OneDrive Known Folder Move): auto-rescan & self-heal!
                        RefreshDesktopApps();
                        var refreshed = _allDiscoveredApps.FirstOrDefault(a => string.Equals(a.Name, item.Name, StringComparison.OrdinalIgnoreCase));
                        if (refreshed != null && File.Exists(refreshed.FullPath))
                            targetPath = refreshed.FullPath;
                    }

                    string runFile = targetPath;
                    string runArgs = "";
                    string runWorkDir = Path.GetDirectoryName(targetPath) ?? "";
                    string ext = Path.GetExtension(targetPath).ToLowerInvariant();
                    if (ext == ".lnk")
                    {
                        try
                        {
                            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                            dynamic sc = shell.CreateShortcut(targetPath);
                            string resolved = sc.TargetPath as string;
                            if (!string.IsNullOrEmpty(resolved))
                            {
                                runFile = resolved;
                                runArgs = (sc.Arguments as string) ?? "";
                                string wd = sc.WorkingDirectory as string;
                                runWorkDir = (!string.IsNullOrEmpty(wd) && Directory.Exists(wd)) ? wd : (Path.GetDirectoryName(resolved) ?? runWorkDir);
                            }
                        }
                        catch { }
                    }

                    // Focus or Genie-toggle existing visible/minimized app window if enabled (unless Shift/Admin forces new instance, or target is .url)
                    if (Config.FocusRunningApp && !asAdmin && !forceNewInstance && ext != ".url")
                    {
                        if (TryToggleOrFocusWithGenie(item, runFile, runArgs, matchExplorerWindow: false))
                            return;
                    }

                    if (asAdmin)
                    {
                        string adminFile = (!string.IsNullOrEmpty(runFile) && File.Exists(runFile)) ? runFile : targetPath;
                        var psi = new ProcessStartInfo(adminFile, adminFile == runFile ? runArgs : "")
                        {
                            WorkingDirectory = runWorkDir,
                            UseShellExecute = true,
                            Verb = "runas"
                        };
                        Process.Start(psi);
                    }
                    else
                    {
                        Process.Start(new ProcessStartInfo(targetPath) { UseShellExecute = true });
                    }
                }
            }
            catch (System.ComponentModel.Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223) return; // User cancelled UAC prompt
                MessageBox.Show("启动失败: " + wex.Message, "DewDock");
            }
            catch (Exception ex) { MessageBox.Show("启动失败: " + ex.Message, "DewDock"); }
        }

        public void RenderHeroPreview(string wallpaperPath, string outPngPath)
        {
            // Render Dock + Built-in Bold Clock + Apple Control Center together over a clean wallpaper for README!
            var fe = (FrameworkElement)Content;
            int dw = (int)Math.Ceiling(Width), dh = (int)Math.Ceiling(Height);
            Content = null;
            var host = new Grid { Width = dw, Height = dh, Background = Brushes.Transparent };
            host.Children.Add(fe);
            host.Measure(new Size(dw, dh)); host.Arrange(new Rect(0, 0, dw, dh)); host.UpdateLayout();
            UpdateScrollIndicators(); host.UpdateLayout();
            var dockBmp = new RenderTargetBitmap(dw, dh, 96, 96, PixelFormats.Pbgra32);
            dockBmp.Render(host);

            var clk = new ClockWindow(Config, null, previewOnly: true);
            var clkFe = (FrameworkElement)clk.Content; clk.Content = null;
            int cw = (int)Math.Ceiling(clk.Width), ch = (int)Math.Ceiling(clk.Height);
            var clkHost = new Grid { Width = cw, Height = ch, Background = Brushes.Transparent };
            clkHost.Children.Add(clkFe);
            clkHost.Measure(new Size(cw, ch)); clkHost.Arrange(new Rect(0, 0, cw, ch)); clkHost.UpdateLayout();
            var clkBmp = new RenderTargetBitmap(cw, ch, 96, 96, PixelFormats.Pbgra32);
            clkBmp.Render(clkHost);

            var wall = new BitmapImage();
            wall.BeginInit(); wall.UriSource = new Uri(wallpaperPath); wall.DecodePixelWidth = 1920; wall.CacheOption = BitmapCacheOption.OnLoad; wall.EndInit();

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(wall, new Rect(0, 0, 1920, 1080));
                double scale = 1920.0 / Math.Max(1280.0, SystemParameters.PrimaryScreenWidth);
                // Draw built-in Bold Clock at configured horizontal & vertical percentages
                double pcw = cw * scale, pch = ch * scale;
                double clkLeft = Math.Max(8, Math.Min(1920.0 - pcw - 8, 1920.0 * Config.ClockCenterXPercent - pcw / 2.0));
                dc.DrawImage(clkBmp, new Rect(clkLeft, 1080.0 * Config.ClockTopPercent, pcw, pch));
                // Draw Raised Reflection Dock centered in lower meadow
                double pdw = dw * scale, pdh = dh * scale;
                dc.DrawImage(dockBmp, new Rect((1920.0 - pdw) / 2.0, 1080.0 - pdh - Config.BottomOffset * scale, pdw, pdh));
            }
            var finalBmp = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            finalBmp.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(finalBmp));
            using (var fs = File.Create(outPngPath)) enc.Save(fs);
        }

        public void RenderHoverCheckPreview(string outPngPath)
        {
            // Render max-size (60px) Dock with active 1.18x + -6px hover enlargement inside _scroller to verify 0 top clipping!
            Config.IconSize = 60;
            Config.ShowBackdropPill = false;
            PopulateItems(false);

            Action<FrameworkElement> activateHover = (el) =>
            {
                if (el == null) return;
                var tag = el.Tag as Tuple<ScaleTransform, TranslateTransform, string>;
                if (tag != null)
                {
                    tag.Item1.ScaleX = 1.18;
                    tag.Item1.ScaleY = 1.18;
                    tag.Item2.Y = -6.0;
                }
            };

            FrameworkElement hoveredScrollSlot = null;
            if (_scrollPanel.Children.Count > 0)
            {
                int idx = Math.Min(3, _scrollPanel.Children.Count - 1);
                hoveredScrollSlot = _scrollPanel.Children[idx] as FrameworkElement;
                activateHover(hoveredScrollSlot);
            }
            if (_leftPanel.Children.Count > 0)
                activateHover(_leftPanel.Children[0] as FrameworkElement);

            var fe = (FrameworkElement)Content;
            int dw = (int)Math.Ceiling(Width), dh = (int)Math.Ceiling(Height);
            Content = null;
            var host = new Grid
            {
                Width = dw + 40, Height = dh + 40,
                Background = new LinearGradientBrush(Color.FromRgb(26, 46, 78), Color.FromRgb(58, 96, 62), 90)
            };
            var dockWrap = new Grid { Width = dw, Height = dh, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            dockWrap.Children.Add(fe);
            host.Children.Add(dockWrap);
            host.Measure(new Size(dw + 40, dh + 40));
            host.Arrange(new Rect(0, 0, dw + 40, dh + 40));
            host.UpdateLayout();
            UpdateScrollIndicators();

            if (hoveredScrollSlot != null)
            {
                var tag = hoveredScrollSlot.Tag as Tuple<ScaleTransform, TranslateTransform, string>;
                if (tag != null)
                {
                    _tooltipText.Text = tag.Item3 + " (60px · 1.18x 悬停自检)";
                    _tooltipBorder.Measure(new Size(double.PositiveInfinity, 36));
                    double tipW = _tooltipBorder.DesiredSize.Width;
                    double tipH = _tooltipBorder.DesiredSize.Height;
                    Point center = hoveredScrollSlot.TranslatePoint(new Point(hoveredScrollSlot.ActualWidth / 2.0, 0), _tooltipCanvas);
                    Canvas.SetLeft(_tooltipBorder, Math.Max(8, Math.Min(dw - tipW - 14, center.X - tipW / 2.0)));
                    Canvas.SetTop(_tooltipBorder, Math.Max(0, 34 - tipH));
                    _tooltipBorder.Opacity = 1.0;
                }
            }
            host.UpdateLayout();

            var rtb = new RenderTargetBitmap(dw + 40, dh + 40, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(outPngPath)) enc.Save(fs);
        }
    }
}
