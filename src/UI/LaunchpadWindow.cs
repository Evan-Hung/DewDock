using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DewDock.Core;
using Path = System.IO.Path;

namespace DewDock.UI
{
    /// <summary>
    /// macOS Launchpad + iOS App Library hybrid launcher:
    /// - New Pending Apps ("新装软件 · 待分类", auto-shown when newly installed apps exist)
    /// - Common Apps ("常用软件", 1:1 live-synced with Dock bar order)
    /// - Unlimited Custom User Groups (create via "+ 新建分组", Shift+Drag icon onto icon like iPhone, or right-click)
    /// - Archive Box ("不常用软件收纳箱", drag directly into Common/Group to promote into Dock)
    /// - Desktop Folders ("桌面文件夹", auto-discovered and drag-reorderable)
    /// </summary>
    public class LaunchpadWindow : Window
    {
        private readonly DockWindow _dock;
        private StackPanel _sectionsHost;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Border _tabsContainer;
        private TextBlock _countBadge;

        private string _activeFilter = "ALL"; // ALL, COMMON, GROUPS, ARCHIVE, FOLDER
        private string _searchQuery = "";
        private bool _closing = false;
        private bool _suppressAutoClose = false;

        private Point _dragStartPt;
        private string _dragCat = null;
        private string _dragName = null;
        private bool _wasDragged = false;

        public LaunchpadWindow(DockWindow dock)
        {
            _dock = dock;
            Title = "DewDock 应用启动台";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = AppleTheme.FontCN;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Width = Math.Max(820, Math.Min(1164, sw - 90));
            Height = Math.Max(560, Math.Min(800, sh - 104));

            BuildUI();
            RebuildSections();

            KeyDown += (s, e) => { if (e.Key == Key.Escape) SafeClose(); };
            Deactivated += (s, e) => { if (!_suppressAutoClose) SafeClose(); };
        }

        public void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            try { Close(); } catch { }
        }

        private void BuildUI()
        {
            var outer = new Border
            {
                CornerRadius = new CornerRadius(24),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(16),
                Padding = new Thickness(24, 18, 24, 18),
                Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 10, Opacity = 0.56, Color = Colors.Black }
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // --- Row 0: Top Header ---
            var header = new Grid { Margin = new Thickness(2, 0, 2, 12), Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Brand + Count Badge (Left)
            var leftTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftTitle.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = AppleTheme.AppleBlue, Margin = new Thickness(0, 1, 9, 0) });
            leftTitle.Children.Add(new TextBlock
            {
                Text = "应用启动台", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center
            });
            _countBadge = new TextBlock
            {
                Text = "", FontSize = 11.5, Foreground = AppleTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 2, 0, 0)
            };
            leftTitle.Children.Add(_countBadge);
            Grid.SetColumn(leftTitle, 0);
            header.Children.Add(leftTitle);

            // Spotlight-style Search Pill (Center)
            var searchBorder = new Border
            {
                Width = 310, Height = 34, CornerRadius = new CornerRadius(17),
                Background = AppleTheme.CardBg, BorderBrush = AppleTheme.SubtleLine, BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var searchGrid = new Grid();
            _searchPlaceholder = new TextBlock
            {
                Text = "搜索全部软件、分组、仅启动台或文件夹...", FontSize = 12.2, Foreground = AppleTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            _searchBox = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = AppleTheme.TextPrimary, CaretBrush = AppleTheme.AppleBlue,
                FontFamily = AppleTheme.FontCN, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += (s, e) =>
            {
                _searchQuery = (_searchBox.Text ?? "").Trim();
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
                RebuildSections();
            };
            searchBorder.MouseLeftButtonDown += (s, e) => { _searchBox.Focus(); e.Handled = true; };
            searchGrid.Children.Add(_searchPlaceholder);
            searchGrid.Children.Add(_searchBox);
            searchBorder.Child = searchGrid;
            Grid.SetColumn(searchBorder, 1);
            header.Children.Add(searchBorder);

            // Right Action Buttons (+ 新建分组, + 添加软件, Close X)
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var newGrpBtn = MakeMiniPillButton("+ 新建分组", () =>
            {
                string name = PromptGroupName("新建软件分组", "", null);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    _dock.CreateGroup(name);
                    RebuildSections();
                }
            }, accent: true);
            newGrpBtn.Margin = new Thickness(0, 0, 8, 0);
            rightBtns.Children.Add(newGrpBtn);

            Border addBtn = null;
            addBtn = MakeMiniPillButton("+ 添加软件 ▾", () => ShowAddSoftwareMenu(addBtn));
            addBtn.Margin = new Thickness(0, 0, 10, 0);
            rightBtns.Children.Add(addBtn);

            var closeBtn = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(Color.FromArgb(65, 160, 170, 185)),
                Cursor = Cursors.Hand, ToolTip = "关闭启动台 (Esc)",
                Child = new TextBlock { Text = "✕", FontSize = 12.5, Foreground = AppleTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseEnter += (s, e) => { closeBtn.Background = AppleTheme.AppleRed; ((TextBlock)closeBtn.Child).Foreground = Brushes.White; };
            closeBtn.MouseLeave += (s, e) => { closeBtn.Background = new SolidColorBrush(Color.FromArgb(65, 160, 170, 185)); ((TextBlock)closeBtn.Child).Foreground = AppleTheme.TextPrimary; };
            closeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            closeBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            rightBtns.Children.Add(closeBtn);
            Grid.SetColumn(rightBtns, 2);
            header.Children.Add(rightBtns);

            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Handled || e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
                DependencyObject cur = e.OriginalSource as DependencyObject;
                while (cur != null && cur != header)
                {
                    if (cur == rightBtns || cur == searchBorder) return;
                    cur = (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D)
                        ? VisualTreeHelper.GetParent(cur)
                        : LogicalTreeHelper.GetParent(cur);
                }
                try { DragMove(); } catch { }
            };

            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // --- Row 1: Category Filter Bar + Drag Tip ---
            var tabRow = new Grid { Margin = new Thickness(2, 0, 2, 12) };
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _tabsContainer = new Border { Width = 544 };
            Grid.SetColumn(_tabsContainer, 0);
            tabRow.Children.Add(_tabsContainer);

            var hintText = new TextBlock
            {
                Text = "直接拖拽调序/跨区归类 · 按住 Shift 拖到另一图标上可像 iPhone 一样叠放建组",
                FontSize = 11.2, Foreground = AppleTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 2, 0)
            };
            Grid.SetColumn(hintText, 1);
            tabRow.Children.Add(hintText);

            Grid.SetRow(tabRow, 1);
            root.Children.Add(tabRow);

            // --- Row 2: Scrollable Multi-Category Grid ---
            _sectionsHost = new StackPanel { Margin = new Thickness(0, 2, 4, 8) };
            var scroller = new ScrollViewer
            {
                Content = _sectionsHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly
            };
            Grid.SetRow(scroller, 2);
            root.Children.Add(scroller);

            outer.Child = root;
            Content = outer;
        }

        private Border MakeMiniPillButton(string label, Action onClick, bool accent = false, bool danger = false)
        {
            Brush normalBg = accent
                ? new SolidColorBrush(Color.FromArgb(AppleTheme.IsLight ? (byte)32 : (byte)58, 10, 132, 255))
                : AppleTheme.CardBg;
            Brush fg = danger ? AppleTheme.AppleRed : (accent ? (AppleTheme.IsLight ? AppleTheme.AppleBlue : new SolidColorBrush(Color.FromRgb(135, 200, 255))) : AppleTheme.TextPrimary);
            var btn = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = normalBg,
                BorderBrush = accent ? new SolidColorBrush(Color.FromArgb(120, 10, 132, 255)) : AppleTheme.SubtleLine,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 5, 11, 5),
                Cursor = Cursors.Hand,
                Child = new TextBlock { Text = label, FontSize = 11.5, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal, Foreground = fg }
            };
            btn.MouseEnter += (s, e) => btn.Background = AppleTheme.HoverBg;
            btn.MouseLeave += (s, e) => btn.Background = normalBg;
            btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            btn.MouseLeftButtonUp += (s, e) => { if (onClick != null) onClick(); e.Handled = true; };
            return btn;
        }

        private void ShowAddSoftwareMenu(FrameworkElement anchor)
        {
            _suppressAutoClose = true;
            var pop = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight
            };
            bool closed = false;
            Action closePop = () =>
            {
                if (!closed)
                {
                    closed = true;
                    try { pop.Close(); } catch { }
                    _suppressAutoClose = false;
                }
            };

            var card = new Border
            {
                Width = 304, CornerRadius = new CornerRadius(15), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(12), Padding = new Thickness(6),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = 0.55, Color = Colors.Black }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "选择添加软件的方式", FontFamily = AppleTheme.FontCN, FontSize = 11.5,
                Foreground = AppleTheme.TextSecondary, Margin = new Thickness(10, 4, 10, 6)
            });
            sp.Children.Add(AppleTheme.MakeActionRow("⊞", "仅添加到启动台（不上 Dock）", "launchpad_apps", () =>
            {
                closePop(); SafeClose(); _dock.OpenLaunchpadAppsFolder();
            }, accent: true));
            sp.Children.Add(AppleTheme.MakeActionRow("⭐", "添加到 Dock 与启动台", "custom_apps", () =>
            {
                closePop(); SafeClose(); _dock.OpenCustomAppsFolder();
            }));
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
            sp.Children.Add(AppleTheme.MakeActionRow("📦", "打开不常用软件收纳箱", "archive_apps", () =>
            {
                closePop(); SafeClose(); _dock.OpenArchiveAppsFolder();
            }));

            card.Child = sp;
            pop.Content = card;
            pop.Deactivated += (s, e) => closePop();
            pop.KeyDown += (s, e) => { if (e.Key == Key.Escape) closePop(); };
            pop.Show();

            double targetLeft = Left + Width - pop.ActualWidth - 28;
            double targetTop = Top + 66;
            if (anchor != null && anchor.IsLoaded)
            {
                try
                {
                    Point pt = anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight));
                    PresentationSource src = PresentationSource.FromVisual(this);
                    double dpiX = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
                    double dpiY = (src != null && src.CompositionTarget != null) ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                    targetLeft = (pt.X / dpiX) - pop.ActualWidth + 14;
                    targetTop = (pt.Y / dpiY) - 4;
                }
                catch { }
            }
            pop.Left = Math.Max(16, Math.Min(SystemParameters.PrimaryScreenWidth - pop.ActualWidth - 16, targetLeft));
            pop.Top = Math.Max(20, Math.Min(SystemParameters.PrimaryScreenHeight - pop.ActualHeight - 20, targetTop));
            pop.Activate();
        }

        public void RebuildSections()
        {
            var allCommon = _dock.GetLaunchpadCommonApps();
            var newPending = _dock.GetLaunchpadNewPendingApps();
            var groups = _dock.GetLaunchpadGroups();
            var groupedSet = _dock.GetAllGroupedAppNames();
            var allLookup = _dock.GetAllKnownAppsLookup();
            var commonSet = new HashSet<string>(allCommon.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);

            // Archive items that haven't already been promoted into Common/Dock
            var archiveApps = _dock.GetLaunchpadArchiveApps().Where(a => !commonSet.Contains(a.Name)).ToList();
            var desktopFolders = _dock.GetLaunchpadDesktopFolders();

            int totalAll = allCommon.Count + archiveApps.Count + desktopFolders.Count;
            _countBadge.Text = string.Format("共 {0} 项 · {1} 个自定义分组", totalAll, groups.Count);

            _tabsContainer.Child = AppleTheme.MakeSegmentedControl(new[]
            {
                Tuple.Create("全部", "ALL"),
                Tuple.Create("常用 (" + allCommon.Count + ")", "COMMON"),
                Tuple.Create("分组 (" + groups.Count + ")", "GROUPS"),
                Tuple.Create("仅启动台 (" + archiveApps.Count + ")", "ARCHIVE"),
                Tuple.Create("文件夹 (" + desktopFolders.Count + ")", "FOLDER")
            }, _activeFilter, v => { _activeFilter = v; RebuildSections(); });

            _sectionsHost.Children.Clear();
            string q = _searchQuery;
            Func<DockItemData, bool> match = it => string.IsNullOrEmpty(q)
                || (it.Name != null && it.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (it.Label != null && it.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            int visibleSections = 0;

            // --- Section 0: Newly Installed / Pending Classification (Auto-appears when new apps exist!) ---
            if ((_activeFilter == "ALL" || _activeFilter == "COMMON") && newPending.Count > 0)
            {
                var filteredNew = newPending.Where(match).ToList();
                if (filteredNew.Count > 0)
                {
                    AddCategorySection(
                        catId: "NEW",
                        title: "新装软件 · 待分类",
                        subtitle: "检测到新安装的软件，可直接拖到下方「常用软件」或任意自定义分组完成归类",
                        dotColor: AppleTheme.AppleBlue,
                        items: filteredNew,
                        rightButtons: new[] { MakeMiniPillButton("全部标为已归类", () => { _dock.ClearAllNewAppFlags(); RebuildSections(); }) },
                        emptyHint: "",
                        highlightCard: true
                    );
                    visibleSections++;
                }
            }

            // --- Section 1: Common Apps (100% exact 1:1 full order sync with Dock — Page 1 + ALL following pages!) ---
            if (_activeFilter == "ALL" || _activeFilter == "COMMON")
            {
                var filtered = allCommon.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    AddCategorySection(
                        catId: "COMMON",
                        title: "常用软件 · 与 Dock 全量同步",
                        subtitle: "首屏与后续全部页顺序 1:1 严格同步 · 拖到下方「仅启动台」区或右键即可从 Dock 隐藏",
                        dotColor: AppleTheme.AppleBlue,
                        items: filtered,
                        rightButtons: new[] { MakeMiniPillButton("排序列表...", () => { SafeClose(); _dock.OpenOrderManager(); }) },
                        emptyHint: "暂无匹配的常用软件"
                    );
                    visibleSections++;
                }
            }

            // --- Section 2: Custom User App Groups (iPhone / macOS Folder Style!) ---
            if (_activeFilter == "ALL" || _activeFilter == "GROUPS")
            {
                if (groups.Count == 0 && _activeFilter == "GROUPS")
                {
                    AddCategorySection(
                        catId: "GROUPS_EMPTY",
                        title: "自定义软件分组",
                        subtitle: "按专业或场景归类（如：仿真计算、海工设计、建筑设计、代码 AI）",
                        dotColor: new SolidColorBrush(Color.FromRgb(175, 82, 222)),
                        items: new List<DockItemData>(),
                        rightButtons: new[] { MakeMiniPillButton("+ 立即新建分组", () =>
                        {
                            string nm = PromptGroupName("新建软件分组", "", null);
                            if (!string.IsNullOrWhiteSpace(nm)) { _dock.CreateGroup(nm); RebuildSections(); }
                        }, accent: true) },
                        emptyHint: "还没有自定义分组：点击右上角「+ 新建分组」，或者按住 Shift 直接把一个软件拖到另一个软件上叠放建组！"
                    );
                    visibleSections++;
                }
                else
                {
                    Color[] palette =
                    {
                        Color.FromRgb(175, 82, 222), // Apple Purple
                        Color.FromRgb(90, 200, 250), // Apple Teal
                        Color.FromRgb(255, 55, 95),  // Apple Pink
                        Color.FromRgb(255, 159, 10), // Apple Orange
                        Color.FromRgb(48, 209, 88)   // Apple Green
                    };
                    for (int gi = 0; gi < groups.Count; gi++)
                    {
                        var grp = groups[gi];
                        string gName = grp.Name;
                        var grpItems = new List<DockItemData>();
                        foreach (var appName in grp.Apps)
                        {
                            DockItemData found;
                            if (allLookup.TryGetValue(appName, out found)) grpItems.Add(found);
                        }
                        var filtered = grpItems.Where(match).ToList();
                        if (filtered.Count == 0 && !string.IsNullOrEmpty(q)) continue;

                        var btnRename = MakeMiniPillButton("重命名", () =>
                        {
                            string newNm = PromptGroupName("重命名分组", gName, null);
                            if (!string.IsNullOrWhiteSpace(newNm)) { _dock.RenameGroup(gName, newNm); RebuildSections(); }
                        });
                        btnRename.Margin = new Thickness(0, 0, 6, 0);
                        var btnDel = MakeMiniPillButton("解散", () => { _dock.DeleteGroup(gName); RebuildSections(); }, danger: true);

                        AddCategorySection(
                            catId: "GROUP:" + gName,
                            title: gName,
                            subtitle: "自定义分组（" + grpItems.Count + " 个应用）· 支持常用与仅启动台软件混合归类，不强行上 Dock",
                            dotColor: new SolidColorBrush(palette[gi % palette.Length]),
                            items: filtered,
                            rightButtons: new[] { btnRename, btnDel },
                            emptyHint: "分组内暂无软件：直接从「常用软件」或「仅启动台」把图标拖到这张卡片里即可归类！"
                        );
                        visibleSections++;
                    }
                }
            }

            // --- Section 3: Launchpad-Only & Archive Box (Stays OFF Dock — drag UP to promote!) ---
            if (_activeFilter == "ALL" || _activeFilter == "ARCHIVE")
            {
                var filtered = archiveApps.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    var btnAddLp = MakeMiniPillButton("+ 仅添加到启动台", () => { SafeClose(); _dock.OpenLaunchpadAppsFolder(); }, accent: true);
                    btnAddLp.Margin = new Thickness(0, 0, 6, 0);
                    var btnOpenArch = MakeMiniPillButton("打开收纳箱", () => { SafeClose(); _dock.OpenArchiveAppsFolder(); });

                    AddCategorySection(
                        catId: "ARCHIVE",
                        title: "仅启动台显示 · 不常用收纳箱",
                        subtitle: "仅在启动台显示、不占 Dock（放进 launchpad_apps 或直接拖入）· 右键可显示到 Dock",
                        dotColor: new SolidColorBrush(Color.FromRgb(255, 159, 10)),
                        items: filtered,
                        rightButtons: new[] { btnAddLp, btnOpenArch },
                        emptyHint: "暂无仅启动台软件：可把快捷方式放入 launchpad_apps（或 archive_apps）文件夹，或在 Dock 图标右键选「仅在启动台显示（从 Dock 隐藏）」"
                    );
                    visibleSections++;
                }
            }

            // --- Section 4: Desktop Folders ---
            if (_activeFilter == "ALL" || _activeFilter == "FOLDER")
            {
                var filtered = desktopFolders.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    AddCategorySection(
                        catId: "FOLDER",
                        title: "桌面文件夹",
                        subtitle: "自动汇总桌面文件夹与目录快捷方式 · 拖拽可自由排布，单击直达资源管理器",
                        dotColor: AppleTheme.AppleGreen,
                        items: filtered,
                        rightButtons: new[] { MakeMiniPillButton("打开桌面目录", () => { SafeClose(); _dock.OpenLiveDesktopFolder(); }) },
                        emptyHint: "当前桌面未检测到文件夹"
                    );
                    visibleSections++;
                }
            }

            if (visibleSections == 0)
            {
                _sectionsHost.Children.Add(new TextBlock
                {
                    Text = "未找到包含 \"" + q + "\" 的软件或文件夹",
                    FontSize = 14, Foreground = AppleTheme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 64, 0, 0)
                });
            }
        }

        private void AddCategorySection(string catId, string title, string subtitle, Brush dotColor, List<DockItemData> items, UIElement[] rightButtons, string emptyHint, bool highlightCard = false)
        {
            bool acceptsDrop = (catId == "COMMON" || catId == "ARCHIVE" || catId.StartsWith("GROUP:"));
            Brush baseBg = highlightCard
                ? new SolidColorBrush(AppleTheme.IsLight ? Color.FromArgb(26, 10, 132, 255) : Color.FromArgb(46, 10, 132, 255))
                : AppleTheme.CardBg;
            Brush baseBorder = highlightCard ? new SolidColorBrush(Color.FromArgb(140, 10, 132, 255)) : AppleTheme.SubtleLine;
            Brush dropBorder = (catId == "ARCHIVE") ? new SolidColorBrush(Color.FromRgb(255, 159, 10)) : AppleTheme.AppleBlue;

            var card = new Border
            {
                Background = baseBg,
                BorderBrush = baseBorder,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(16, 12, 16, 14),
                Margin = new Thickness(0, 0, 0, 14),
                AllowDrop = acceptsDrop
            };

            if (acceptsDrop)
            {
                card.DragEnter += (s, e) =>
                {
                    if (CanDropAppOnCard(e, catId))
                    {
                        card.BorderBrush = dropBorder;
                        e.Effects = DragDropEffects.Move;
                    }
                };
                card.DragLeave += (s, e) => card.BorderBrush = baseBorder;
                card.Drop += (s, e) =>
                {
                    card.BorderBrush = baseBorder;
                    if (catId == "ARCHIVE" && e.Data.GetDataPresent(DataFormats.FileDrop))
                    {
                        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                        if (_dock.ImportFilesToLaunchpadOnly(files)) RebuildSections();
                        e.Handled = true;
                        return;
                    }
                    if (!CanDropAppOnCard(e, catId)) return;
                    string srcCat = e.Data.GetData("DewLP_Cat") as string;
                    string srcName = e.Data.GetData("DewLP_Name") as string;
                    var srcItem = e.Data.GetData("DewLP_Item") as DockItemData;
                    if (string.IsNullOrEmpty(srcName)) return;

                    if (catId == "COMMON")
                    {
                        if (srcCat == "ARCHIVE") _dock.PromoteArchiveItemToDock(srcItem);
                        else if (srcCat != null && srcCat.StartsWith("GROUP:"))
                        {
                            if (!_dock.IsShownOnDock(srcName)) _dock.PromoteArchiveItemToDock(srcItem);
                            _dock.RemoveAppFromAllGroups(srcName);
                        }
                        else if (srcCat == "NEW") _dock.ClearNewAppFlag(srcName);
                        RebuildSections();
                    }
                    else if (catId == "ARCHIVE")
                    {
                        _dock.DemoteCommonItemToArchive(srcItem, removeFromGroups: (srcCat != null && srcCat.StartsWith("GROUP:")));
                        RebuildSections();
                    }
                    else if (catId.StartsWith("GROUP:"))
                    {
                        string targetGrp = catId.Substring(6);
                        _dock.AssignAppToGroup(srcName, targetGrp);
                        RebuildSections();
                    }
                    e.Handled = true;
                };
            }

            var sp = new StackPanel();

            // Section Header
            var hdr = new Grid { Margin = new Thickness(4, 0, 4, 10) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleRow = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dotEl = new Ellipse { Width = 8, Height = 8, Fill = dotColor, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var ttlEl = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            var subEl = new TextBlock { Text = "  " + subtitle, FontSize = 11.2, Foreground = AppleTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(dotEl, 0); Grid.SetColumn(ttlEl, 1); Grid.SetColumn(subEl, 2);
            titleRow.Children.Add(dotEl); titleRow.Children.Add(ttlEl); titleRow.Children.Add(subEl);
            Grid.SetColumn(titleRow, 0);
            hdr.Children.Add(titleRow);

            if (rightButtons != null && rightButtons.Length > 0)
            {
                var btnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                foreach (var b in rightButtons) btnRow.Children.Add(b);
                Grid.SetColumn(btnRow, 1);
                hdr.Children.Add(btnRow);
            }
            sp.Children.Add(hdr);

            if (items.Count == 0)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = emptyHint, FontSize = 12, Foreground = AppleTheme.TextSecondary,
                    Margin = new Thickness(8, 10, 8, 10), TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
                bool allowDrag = string.IsNullOrEmpty(_searchQuery);
                for (int i = 0; i < items.Count; i++)
                {
                    bool isDockFirstPage = (catId == "COMMON" && allowDrag && i < _dock.Config.VisibleCount);
                    bool isNew = (catId == "NEW") || (catId == "COMMON" && _dock.IsNewApp(items[i].Name));
                    bool isLaunchpadOnlyBadge = catId.StartsWith("GROUP:") && !_dock.IsShownOnDock(items[i].Name);
                    wrap.Children.Add(CreateTile(catId, items[i], isDockFirstPage, isNew, isLaunchpadOnlyBadge, allowDrag));
                }
                sp.Children.Add(wrap);
            }

            card.Child = sp;
            _sectionsHost.Children.Add(card);
        }

        private static bool CanDropAppOnCard(DragEventArgs e, string targetCat)
        {
            if (targetCat == "ARCHIVE" && e.Data.GetDataPresent(DataFormats.FileDrop)) return true;
            if (!e.Data.GetDataPresent("DewLP_Cat")) return false;
            string srcCat = e.Data.GetData("DewLP_Cat") as string;
            if (string.IsNullOrEmpty(srcCat) || srcCat == "FOLDER") return false;
            return !string.Equals(srcCat, targetCat, StringComparison.OrdinalIgnoreCase);
        }

        private UIElement CreateTile(string catId, DockItemData item, bool isDockFirstPage, bool isNew, bool isLaunchpadOnlyBadge, bool allowDrag)
        {
            var tileBg = new Border
            {
                Width = 140, Height = 118, Margin = new Thickness(4, 4, 4, 4),
                CornerRadius = new CornerRadius(16),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1.8),
                Cursor = Cursors.Hand,
                AllowDrop = allowDrag
            };

            var rootGrid = new Grid();

            var content = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 4, 6, 4)
            };

            var scale = new ScaleTransform(1.0, 1.0);
            var shift = new TranslateTransform(0, 0);
            var tg = new TransformGroup(); tg.Children.Add(scale); tg.Children.Add(shift);

            var img = new Image
            {
                Source = item.Icon, Width = 56, Height = 56, Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.36, Color = Colors.Black }
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            content.Children.Add(img);

            content.Children.Add(new TextBlock
            {
                Text = item.Label,
                FontSize = 11.8,
                Foreground = AppleTheme.TextPrimary,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 34,
                Width = 124,
                Margin = new Thickness(0, 7, 0, 0)
            });

            rootGrid.Children.Add(content);

            // Overlay hint shown when Shift+dragging over this tile (iPhone stack-to-group indicator!)
            var mergeHint = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(228, 175, 82, 222)),
                Padding = new Thickness(7, 2, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false,
                Child = new TextBlock { Text = "松手叠放建组", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }
            };
            rootGrid.Children.Add(mergeHint);

            if (isNew)
            {
                var nb = new Border
                {
                    CornerRadius = new CornerRadius(6), Background = AppleTheme.AppleBlue,
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 5, 6, 0), IsHitTestVisible = false,
                    Child = new TextBlock { Text = "NEW", FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
                };
                rootGrid.Children.Add(nb);
            }
            else if (isLaunchpadOnlyBadge)
            {
                var lb = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(AppleTheme.IsLight ? Color.FromArgb(34, 255, 149, 0) : Color.FromArgb(60, 255, 159, 10)),
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 5, 6, 0), IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "仅启动台", FontSize = 8.4, FontWeight = FontWeights.SemiBold,
                        Foreground = AppleTheme.IsLight ? new SolidColorBrush(Color.FromRgb(185, 102, 0)) : new SolidColorBrush(Color.FromRgb(255, 200, 105))
                    }
                };
                rootGrid.Children.Add(lb);
            }
            else if (isDockFirstPage)
            {
                var pb = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(AppleTheme.IsLight ? Color.FromArgb(35, 10, 132, 255) : Color.FromArgb(62, 10, 132, 255)),
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 5, 6, 0), IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "首屏", FontSize = 8.8, FontWeight = FontWeights.SemiBold,
                        Foreground = AppleTheme.IsLight ? AppleTheme.AppleBlue : new SolidColorBrush(Color.FromRgb(135, 200, 255))
                    }
                };
                rootGrid.Children.Add(pb);
            }

            tileBg.Child = rootGrid;

            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            var durIn = TimeSpan.FromMilliseconds(120);
            var durOut = TimeSpan.FromMilliseconds(160);

            tileBg.MouseEnter += (s, e) =>
            {
                tileBg.Background = AppleTheme.HoverBg;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.11, durIn) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.11, durIn) { EasingFunction = ease });
                shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-3.0, durIn) { EasingFunction = ease });
            };
            tileBg.MouseLeave += (s, e) =>
            {
                tileBg.Background = Brushes.Transparent;
                tileBg.BorderBrush = Brushes.Transparent;
                mergeHint.Visibility = Visibility.Collapsed;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, durOut) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, durOut) { EasingFunction = ease });
                shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, durOut) { EasingFunction = ease });
            };

            if (allowDrag)
            {
                tileBg.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    _dragStartPt = e.GetPosition(this);
                    _dragCat = catId;
                    _dragName = item.Name;
                    _wasDragged = false;
                };
                tileBg.PreviewMouseMove += (s, e) =>
                {
                    if (e.LeftButton == MouseButtonState.Pressed && _dragCat == catId && _dragName == item.Name)
                    {
                        var cur = e.GetPosition(this);
                        if (Math.Abs(cur.X - _dragStartPt.X) > 9 || Math.Abs(cur.Y - _dragStartPt.Y) > 9)
                        {
                            _wasDragged = true;
                            _suppressAutoClose = true;
                            var payload = new DataObject();
                            payload.SetData("DewLP_Cat", catId);
                            payload.SetData("DewLP_Name", item.Name);
                            payload.SetData("DewLP_Item", item);
                            DragDrop.DoDragDrop(tileBg, payload, DragDropEffects.Move);
                            _dragCat = null; _dragName = null;
                            _suppressAutoClose = false;
                        }
                    }
                };
                tileBg.DragOver += (s, e) =>
                {
                    if (!e.Data.GetDataPresent("DewLP_Cat")) { e.Effects = DragDropEffects.None; return; }
                    string srcCat = e.Data.GetData("DewLP_Cat") as string;
                    string srcName = e.Data.GetData("DewLP_Name") as string;
                    if (string.Equals(srcName, item.Name, StringComparison.OrdinalIgnoreCase) && srcCat == catId)
                    {
                        e.Effects = DragDropEffects.None; return;
                    }
                    bool isFolderDrag = (srcCat == "FOLDER" || catId == "FOLDER");
                    if (isFolderDrag && srcCat != catId) { e.Effects = DragDropEffects.None; return; }

                    bool shiftMerge = !isFolderDrag && ((e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey);
                    if (shiftMerge && !catId.StartsWith("GROUP:"))
                    {
                        tileBg.BorderBrush = new SolidColorBrush(Color.FromRgb(175, 82, 222));
                        tileBg.Background = new SolidColorBrush(Color.FromArgb(62, 175, 82, 222));
                        mergeHint.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        tileBg.BorderBrush = AppleTheme.AppleBlue;
                        tileBg.Background = new SolidColorBrush(Color.FromArgb(48, 10, 132, 255));
                        mergeHint.Visibility = Visibility.Collapsed;
                    }
                    e.Effects = DragDropEffects.Move;
                    e.Handled = true;
                };
                tileBg.DragLeave += (s, e) =>
                {
                    tileBg.BorderBrush = Brushes.Transparent;
                    tileBg.Background = Brushes.Transparent;
                    mergeHint.Visibility = Visibility.Collapsed;
                };
                tileBg.Drop += (s, e) =>
                {
                    tileBg.BorderBrush = Brushes.Transparent;
                    tileBg.Background = Brushes.Transparent;
                    mergeHint.Visibility = Visibility.Collapsed;
                    if (!e.Data.GetDataPresent("DewLP_Cat")) return;

                    string srcCat = e.Data.GetData("DewLP_Cat") as string;
                    string srcName = e.Data.GetData("DewLP_Name") as string;
                    var srcItem = e.Data.GetData("DewLP_Item") as DockItemData;
                    if (string.IsNullOrEmpty(srcName)) return;
                    if (string.Equals(srcName, item.Name, StringComparison.OrdinalIgnoreCase) && srcCat == catId) return;

                    bool isFolderDrag = (srcCat == "FOLDER" || catId == "FOLDER");
                    if (isFolderDrag && srcCat != catId) return;

                    bool shiftMerge = !isFolderDrag && ((e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey);

                    if (shiftMerge && !catId.StartsWith("GROUP:"))
                    {
                        // iPhone-style stack-to-create-folder (preserves Dock vs Launchpad-only visibility!)
                        string newGrp = PromptGroupName("叠放新建软件分组", "", srcName + " + " + item.Name);
                        if (!string.IsNullOrWhiteSpace(newGrp))
                        {
                            _dock.CreateGroup(newGrp, new[] { item.Name, srcName });
                            RebuildSections();
                        }
                        e.Handled = true;
                        return;
                    }

                    // Same category reorder
                    if (srcCat == catId)
                    {
                        if (catId == "COMMON") _dock.ReorderCommonFromLaunchpad(srcName, item.Name);
                        else if (catId == "ARCHIVE") _dock.ReorderArchiveItem(srcName, item.Name);
                        else if (catId == "FOLDER") _dock.ReorderFolderItem(srcName, item.Name);
                        else if (catId.StartsWith("GROUP:")) _dock.ReorderInsideGroup(catId.Substring(6), srcName, item.Name);
                        RebuildSections();
                        e.Handled = true;
                        return;
                    }

                    // Cross-category drop onto specific tile!
                    if (catId == "COMMON")
                    {
                        if (srcCat == "ARCHIVE" || !_dock.IsShownOnDock(srcName))
                        {
                            if (srcCat != null && srcCat.StartsWith("GROUP:")) _dock.RemoveAppFromAllGroups(srcName);
                            _dock.PromoteArchiveItemToDock(srcItem, insertBeforeApp: item.Name);
                        }
                        else
                        {
                            if (srcCat != null && srcCat.StartsWith("GROUP:")) _dock.RemoveAppFromAllGroups(srcName);
                            if (srcCat == "NEW") _dock.ClearNewAppFlag(srcName);
                            _dock.ReorderCommonFromLaunchpad(srcName, item.Name);
                        }
                        RebuildSections();
                    }
                    else if (catId == "ARCHIVE")
                    {
                        _dock.DemoteCommonItemToArchive(srcItem, insertBeforeApp: item.Name, removeFromGroups: (srcCat != null && srcCat.StartsWith("GROUP:")));
                        RebuildSections();
                    }
                    else if (catId.StartsWith("GROUP:"))
                    {
                        string targetGrp = catId.Substring(6);
                        _dock.AssignAppToGroup(srcName, targetGrp, null, insertBeforeApp: item.Name);
                        RebuildSections();
                    }
                    e.Handled = true;
                };
            }

            tileBg.MouseLeftButtonUp += (s, e) =>
            {
                if (_wasDragged) { _wasDragged = false; return; }
                _dragCat = null; _dragName = null;
                bool asAdmin = (catId != "FOLDER") && ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift));
                bool forceNew = (catId != "FOLDER") && !asAdmin && ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift);
                SafeClose();
                _dock.LaunchExternalItem(item, asAdmin, forceNew);
                e.Handled = true;
            };

            tileBg.MouseRightButtonUp += (s, e) =>
            {
                ShowTilePopover(catId, item, e.GetPosition(this));
                e.Handled = true;
            };

            return tileBg;
        }

        private string PromptGroupName(string title, string initialValue, string subHint)
        {
            _suppressAutoClose = true;
            string result = null;

            var dlg = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
                SizeToContent = SizeToContent.WidthAndHeight, FontFamily = AppleTheme.FontCN
            };

            var card = new Border
            {
                Width = 390, CornerRadius = new CornerRadius(18), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(16), Padding = new Thickness(20, 16, 20, 18),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Opacity = 0.60, Color = Colors.Black }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary });
            if (!string.IsNullOrEmpty(subHint))
                sp.Children.Add(new TextBlock { Text = "将合并：" + subHint, FontSize = 11.5, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });

            var inputBox = new TextBox
            {
                Text = initialValue ?? "", FontFamily = AppleTheme.FontCN, FontSize = 13.5,
                Foreground = AppleTheme.TextPrimary, CaretBrush = AppleTheme.AppleBlue,
                Background = AppleTheme.CardBg, BorderBrush = AppleTheme.AppleBlue, BorderThickness = new Thickness(1.2),
                Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 12, 0, 10)
            };
            sp.Children.Add(inputBox);

            // Quick preset category chips (1 click to fill!)
            sp.Children.Add(new TextBlock { Text = "快捷常用分类（点击填入，也可自由输入）：", FontSize = 11, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 6) });
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (var preset in new[] { "仿真计算", "海工设计", "建筑设计", "代码与 AI", "科研写作", "办公与影音" })
            {
                string captured = preset;
                var chip = MakeMiniPillButton(captured, () => { inputBox.Text = captured; inputBox.CaretIndex = captured.Length; inputBox.Focus(); });
                chip.Margin = new Thickness(0, 0, 6, 6);
                chips.Children.Add(chip);
            }
            sp.Children.Add(chips);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = MakeMiniPillButton("取消", () => dlg.Close());
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            var okBtn = MakeMiniPillButton("确定", () =>
            {
                string v = (inputBox.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(v)) { result = v; dlg.Close(); }
            }, accent: true);
            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(okBtn);
            sp.Children.Add(btnRow);

            card.Child = sp;
            dlg.Content = card;
            dlg.Loaded += (s, e) => { inputBox.Focus(); inputBox.SelectAll(); };
            dlg.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) dlg.Close();
                else if (e.Key == Key.Enter)
                {
                    string v = (inputBox.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(v)) { result = v; dlg.Close(); }
                }
            };
            dlg.ShowDialog();
            _suppressAutoClose = false;
            return result;
        }

        private void ShowTilePopover(string catId, DockItemData item, Point clickPt)
        {
            _suppressAutoClose = true;
            var pop = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight
            };
            bool closed = false;
            Action closePop = () =>
            {
                if (!closed)
                {
                    closed = true;
                    try { pop.Close(); } catch { }
                    _suppressAutoClose = false;
                }
            };

            var card = new Border
            {
                Width = 266, CornerRadius = new CornerRadius(15), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(12), Padding = new Thickness(6),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = 0.55, Color = Colors.Black }
            };
            var sp = new StackPanel();
            var hdr = new Grid { Margin = new Thickness(8, 4, 6, 6) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.Children.Add(new TextBlock { Text = item.Label, FontFamily = AppleTheme.FontCN, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var xBtn = new TextBlock { Text = "✕", FontSize = 11, Foreground = AppleTheme.TextSecondary, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            xBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            xBtn.MouseLeftButtonUp += (s, e) => closePop();
            Grid.SetColumn(xBtn, 1); hdr.Children.Add(xBtn);
            sp.Children.Add(hdr);
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 0, 6, 4) });

            sp.Children.Add(AppleTheme.MakeActionRow("▶", catId == "FOLDER" ? "打开文件夹" : (_dock.Config.FocusRunningApp ? "打开 / 切回窗口" : "打开应用"), "", () =>
            {
                closePop(); SafeClose(); _dock.LaunchExternalItem(item, false, false);
            }));

            if (catId != "FOLDER")
            {
                sp.Children.Add(AppleTheme.MakeActionRow("＋", "新开窗口 / 新实例", "Shift", () =>
                {
                    closePop(); SafeClose(); _dock.LaunchExternalItem(item, false, true);
                }));
                sp.Children.Add(AppleTheme.MakeActionRow("🛡", "以管理员身份运行", "Ctrl+Shift", () =>
                {
                    closePop(); SafeClose(); _dock.LaunchExternalItem(item, true, true);
                }, accent: true));
            }

            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });

            if (catId != "NEW")
            {
                sp.Children.Add(AppleTheme.MakeActionRow("⤒", "置顶到本组第 1 位", "", () =>
                {
                    closePop();
                    if (catId == "COMMON") _dock.MoveCommonAppToTopFromLaunchpad(item.Name);
                    else if (catId == "ARCHIVE") _dock.MoveArchiveItemToTop(item.Name);
                    else if (catId == "FOLDER") _dock.MoveFolderItemToTop(item.Name);
                    else if (catId.StartsWith("GROUP:")) _dock.MoveAppToTopInGroup(catId.Substring(6), item.Name);
                    RebuildSections();
                }));
            }

            if (catId != "FOLDER")
            {
                bool onDock = _dock.IsShownOnDock(item.Name);

                // Group assignment shortcuts (works for BOTH Dock and Launchpad-only apps!)
                var groups = _dock.GetLaunchpadGroups();
                foreach (var g in groups.Take(5))
                {
                    string gName = g.Name;
                    if (catId == "GROUP:" + gName) continue;
                    sp.Children.Add(AppleTheme.MakeActionRow("🏷", "归入分组：" + gName, "", () =>
                    {
                        closePop();
                        _dock.AssignAppToGroup(item.Name, gName);
                        RebuildSections();
                    }));
                }
                sp.Children.Add(AppleTheme.MakeActionRow("＋", "归入新建分组...", "", () =>
                {
                    closePop();
                    string newGrp = PromptGroupName("新建分组并放入「" + item.Label + "」", "", null);
                    if (!string.IsNullOrWhiteSpace(newGrp))
                    {
                        _dock.CreateGroup(newGrp, new[] { item.Name });
                        RebuildSections();
                    }
                }));

                if (catId.StartsWith("GROUP:"))
                {
                    sp.Children.Add(AppleTheme.MakeActionRow("↩", onDock ? "移出此分组（保留在常用）" : "移出此分组（保留在仅启动台区）", "", () =>
                    {
                        closePop();
                        _dock.RemoveAppFromAllGroups(item.Name);
                        RebuildSections();
                    }));
                }

                if (!onDock)
                {
                    sp.Children.Add(AppleTheme.MakeActionRow("⬆", "显示到 Dock 栏", "", () =>
                    {
                        closePop();
                        _dock.PromoteArchiveItemToDock(item);
                        RebuildSections();
                    }, accent: true));
                }
                else
                {
                    sp.Children.Add(AppleTheme.MakeActionRow("⬇", "仅在启动台显示（从 Dock 隐藏）", "", () =>
                    {
                        closePop();
                        _dock.DemoteCommonItemToArchive(item, removeFromGroups: false);
                        RebuildSections();
                    }));
                }
            }

            if (!string.IsNullOrEmpty(item.FullPath))
            {
                sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
                sp.Children.Add(AppleTheme.MakeActionRow("✎", "重命名显示名称...", "", () =>
                {
                    closePop();
                    _suppressAutoClose = true;
                    if (_dock.PromptRenameItem(item, this)) RebuildSections();
                    _suppressAutoClose = false;
                }));
                sp.Children.Add(AppleTheme.MakeActionRow("📂", "打开文件位置", "", () =>
                {
                    closePop(); SafeClose();
                    try { Process.Start("explorer.exe", "/select,\"" + item.FullPath + "\""); } catch { }
                }));
            }

            card.Child = sp;
            pop.Content = card;
            pop.Deactivated += (s, e) => closePop();
            pop.KeyDown += (s, e) => { if (e.Key == Key.Escape) closePop(); };
            pop.Show();
            pop.Left = Math.Max(16, Math.Min(SystemParameters.PrimaryScreenWidth - pop.ActualWidth - 16, Left + clickPt.X - 40));
            pop.Top = Math.Max(20, Math.Min(SystemParameters.PrimaryScreenHeight - pop.ActualHeight - 20, Top + clickPt.Y - 20));
            pop.Activate();
        }

        public void RenderStandalonePreview(string outPng)
        {
            var fe = (FrameworkElement)Content;
            Content = null;
            int w = (int)Math.Ceiling(Width), h = (int)Math.Ceiling(Height);
            var host = new Grid { Width = w, Height = h, Background = Brushes.Transparent };
            host.Children.Add(fe);
            host.Measure(new Size(w, h));
            host.Arrange(new Rect(0, 0, w, h));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(outPng)) enc.Save(fs);
        }
    }
}
