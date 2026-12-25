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
    /// Fast, warm-cached multi-style Launchpad (macOS Launchpad + iOS App Library hybrid).
    /// Supports 6 visual styles: LiquidGlass, MonoCoral, PastelBento, IrisMist, Dark, Light.
    /// Zero per-tile DropShadowEffect shaders -> instant open & smooth 60fps scrolling.
    /// </summary>
    public class LaunchpadWindow : Window
    {
        private readonly DockWindow _dock;
        private StackPanel _sectionsHost;
        private ScrollViewer _scroller;
        private TextBox _searchBox;
        private TextBlock _searchPlaceholder;
        private Border _tabsContainer;
        private StackPanel _sidebarNavHost;
        private TextBlock _countBadge;

        private string _activeFilter = "ALL"; // ALL, COMMON, GROUPS, ARCHIVE, FOLDER
        private string _searchQuery = "";
        private string _builtStyle = "";
        private string _builtFont = "";
        private bool _dataDirty = true;
        private bool _forceDestroy = false;
        private bool _suppressAutoClose = false;
        private readonly bool _previewOnly;

        private Point _dragStartPt;
        private string _dragCat = null;
        private string _dragName = null;
        private bool _wasDragged = false;

        public LaunchpadWindow(DockWindow dock, bool previewOnly = false)
        {
            _dock = dock;
            _previewOnly = previewOnly;
            Title = "DewDock 应用启动台";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            double sw = SystemParameters.PrimaryScreenWidth;
            double sh = SystemParameters.PrimaryScreenHeight;
            Width = Math.Max(860, Math.Min(1168, sw - 90));
            Height = Math.Max(580, Math.Min(804, sh - 104));

            RebuildChromeIfNeeded(force: true);
            RebuildSections();

            if (previewOnly) return;

            KeyDown += (s, e) => { if (e.Key == Key.Escape) SafeClose(); };
            Deactivated += (s, e) => { if (!_suppressAutoClose) SafeClose(); };
            Closing += (s, e) =>
            {
                if (!_forceDestroy)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
        }

        public void InvalidateData()
        {
            _dataDirty = true;
            if (IsVisible)
            {
                RebuildChromeIfNeeded(force: false);
                RebuildSections();
            }
        }

        public void PrepareAndShow()
        {
            bool chromeChanged = RebuildChromeIfNeeded(force: false);
            if (_dataDirty || chromeChanged)
            {
                RebuildSections();
            }
            if (!IsVisible)
            {
                // Keep centered nicely when reopened
                double sw = SystemParameters.PrimaryScreenWidth;
                double sh = SystemParameters.PrimaryScreenHeight;
                Left = Math.Max(16, (sw - Width) / 2.0);
                Top = Math.Max(20, (sh - Height) / 2.0);
                Show();
            }
            Activate();
        }

        public void SafeClose()
        {
            if (_previewOnly) return;
            try { Hide(); } catch { }
        }

        public void ForceClose()
        {
            _forceDestroy = true;
            try { Close(); } catch { }
        }

        private bool RebuildChromeIfNeeded(bool force)
        {
            string curStyle = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            string curFont = AppleTheme.FontPreset ?? "Soft";
            if (!force && curStyle == _builtStyle && curFont == _builtFont) return false;
            _builtStyle = curStyle;
            _builtFont = curFont;
            FontFamily = AppleTheme.FontCN;
            AppleTheme.ApplySoftTypography(this);
            _sidebarNavHost = null;
            _tabsContainer = null;

            if (AppleTheme.UseLeftSidebar || AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou")
                BuildSidebarUI(curStyle);
            else
                BuildGlassTopBarUI(curStyle);

            _dataDirty = true;
            return true;
        }

        // ============================================================
        // Layout 1: Floating Top-Bar Glass (LiquidGlass / IrisMist / Dark / Light)
        // ============================================================
        private void BuildGlassTopBarUI(string style)
        {
            double cr = (style == "LiquidGlass" || style == "IrisMist") ? 26.0 : 24.0;
            var outer = new Border
            {
                CornerRadius = new CornerRadius(cr),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(style == "LiquidGlass" || style == "IrisMist" ? 1.25 : 1.0),
                Margin = new Thickness(16),
                ClipToBounds = true,
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 6, Opacity = AppleTheme.IsLight ? 0.20 : 0.44, Color = Colors.Black }
            };

            var shellGrid = new Grid();
            if (AppleTheme.ShowAmbientOrbs) shellGrid.Children.Add(CreateAmbientOrbLayer(style, cr));

            // Specular inner top-edge light streak for LiquidGlass / IrisMist
            if (style == "LiquidGlass" || style == "IrisMist")
            {
                var rim = new Border
                {
                    CornerRadius = new CornerRadius(cr - 1),
                    BorderThickness = new Thickness(0, 1.2, 0, 0),
                    BorderBrush = new LinearGradientBrush(
                        Color.FromArgb(style == "LiquidGlass" ? (byte)115 : (byte)220, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255),
                        new Point(0, 0), new Point(0.85, 0)),
                    IsHitTestVisible = false
                };
                shellGrid.Children.Add(rim);
            }

            var root = new Grid { Margin = new Thickness(24, 18, 24, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Row 0: Header
            var header = new Grid { Margin = new Thickness(2, 0, 2, 13), Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftTitle.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = AppleTheme.Accent, Margin = new Thickness(0, 1, 9, 0) });
            leftTitle.Children.Add(new TextBlock
            {
                Text = "应用启动台", FontSize = 16.5, FontWeight = FontWeights.SemiBold,
                Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center
            });
            _countBadge = new TextBlock
            {
                Text = "", FontSize = 11.4, Foreground = AppleTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 2, 0, 0)
            };
            leftTitle.Children.Add(_countBadge);
            Grid.SetColumn(leftTitle, 0);
            header.Children.Add(leftTitle);

            var searchBorder = CreateSearchPill(318);
            Grid.SetColumn(searchBorder, 1);
            header.Children.Add(searchBorder);

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var newGrpBtn = MakeMiniPillButton("+ 新建分组", OpenNewGroupDialog, accent: true);
            newGrpBtn.Margin = new Thickness(0, 0, 8, 0);
            rightBtns.Children.Add(newGrpBtn);

            Border addBtn = null;
            addBtn = MakeMiniPillButton("+ 添加软件 ▾", () => ShowAddSoftwareMenu(addBtn));
            addBtn.Margin = new Thickness(0, 0, 10, 0);
            rightBtns.Children.Add(addBtn);

            var closeBtn = CreateCloseButton(isLight: AppleTheme.IsLight);
            rightBtns.Children.Add(closeBtn);
            Grid.SetColumn(rightBtns, 2);
            header.Children.Add(rightBtns);

            AttachSafeDragMove(header, rightBtns, searchBorder);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Row 1: Category Filter Bar + Drag Tip
            var tabRow = new Grid { Margin = new Thickness(2, 0, 2, 12) };
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _tabsContainer = new Border { Width = 548 };
            Grid.SetColumn(_tabsContainer, 0);
            tabRow.Children.Add(_tabsContainer);

            var hintText = new TextBlock
            {
                Text = "拖拽调序 · Shift 叠放建组 · 右键可仅启动台",
                FontSize = 11.2, Foreground = AppleTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 0, 2, 0)
            };
            Grid.SetColumn(hintText, 1);
            tabRow.Children.Add(hintText);
            Grid.SetRow(tabRow, 1);
            root.Children.Add(tabRow);

            // Row 2: Scrollable Multi-Category Sections
            _sectionsHost = new StackPanel { Margin = new Thickness(0, 2, 4, 8) };
            _scroller = new ScrollViewer
            {
                Content = _sectionsHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly
            };
            AppleTheme.ApplyThinScrollbar(_scroller);
            Grid.SetRow(_scroller, 2);
            root.Children.Add(_scroller);

            shellGrid.Children.Add(root);
            outer.Child = shellGrid;
            Content = outer;
        }

        // ============================================================
        // Layout 2: Modern Floating Left-Sidebar Rail (MonoCoral / PastelBento)
        // Inspired by 灯野鹿设计 (minimal charcoal rail + coral) & 跟肉肉学数据分析 (soft pastel bento)
        // ============================================================
        private void BuildSidebarUI(string style)
        {
            bool isDarkRail = (style == "MonoCoral");
            bool isM3 = (style == "MaterialYou");
            var outer = new Border
            {
                CornerRadius = new CornerRadius(24),
                Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(16),
                Padding = isM3 ? new Thickness(10, 14, 18, 14) : new Thickness(14),
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 6, Opacity = 0.18, Color = Colors.Black }
            };

            var shellGrid = new Grid();
            shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(isM3 ? 212 : 204) });
            shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // --- Left Navigation Rail (Chrome Settings flat white OR MonoCoral dark rail!) ---
            var rail = new Border
            {
                CornerRadius = new CornerRadius(isM3 ? 0 : 19),
                Background = AppleTheme.SidebarBg,
                BorderBrush = (isDarkRail || isM3) ? null : AppleTheme.SubtleLine,
                BorderThickness = (isDarkRail || isM3) ? new Thickness(0) : new Thickness(1),
                Padding = isM3 ? new Thickness(0, 8, 8, 8) : new Thickness(14, 18, 14, 14)
            };
            var railGrid = new Grid();
            railGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            railGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            railGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Brand header on rail
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 20) };
            var logoPill = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(10),
                Background = AppleTheme.Accent, Margin = new Thickness(0, 0, 10, 0),
                Child = new TextBlock { Text = "⊞", FontSize = 14, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock
            {
                Text = "DewDock", FontSize = 14.5, FontWeight = FontWeights.SemiBold,
                Foreground = AppleTheme.SidebarText
            });
            brandText.Children.Add(new TextBlock
            {
                Text = AppleTheme.StyleDisplayName + " · 启动台", FontSize = 10.2,
                Foreground = AppleTheme.SidebarSubText, Margin = new Thickness(0, 1, 0, 0)
            });
            brandRow.Children.Add(logoPill);
            brandRow.Children.Add(brandText);
            AttachSafeDragMove(brandRow);
            Grid.SetRow(brandRow, 0);
            railGrid.Children.Add(brandRow);

            // Category nav list
            _sidebarNavHost = new StackPanel { Orientation = Orientation.Vertical };
            Grid.SetRow(_sidebarNavHost, 1);
            railGrid.Children.Add(_sidebarNavHost);

            // Bottom quick action buttons inside rail
            var railFooter = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 10, 0, 0) };
            var newGrpRail = MakeRailActionButton("+ 新建分组", OpenNewGroupDialog, isDarkRail, primary: true);
            newGrpRail.Margin = new Thickness(0, 0, 0, 7);
            railFooter.Children.Add(newGrpRail);

            Border addRail = null;
            addRail = MakeRailActionButton("+ 添加软件 ▾", () => ShowAddSoftwareMenu(addRail), isDarkRail, primary: false);
            railFooter.Children.Add(addRail);
            Grid.SetRow(railFooter, 2);
            railGrid.Children.Add(railFooter);

            rail.Child = railGrid;
            Grid.SetColumn(rail, 0);
            shellGrid.Children.Add(rail);

            // --- Right Main Workspace ---
            var rightArea = new Grid();
            rightArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightArea.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new Grid { Margin = new Thickness(4, 2, 2, 14), Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var headingStack = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
            headingStack.Children.Add(new TextBlock
            {
                Text = "应用工作台", FontSize = 18.5, FontWeight = FontWeights.SemiBold,
                Foreground = AppleTheme.TextPrimary
            });
            _countBadge = new TextBlock
            {
                Text = "", FontSize = 11.4, Foreground = AppleTheme.TextSecondary,
                Margin = new Thickness(1, 2, 0, 0)
            };
            headingStack.Children.Add(_countBadge);
            Grid.SetColumn(headingStack, 0);
            header.Children.Add(headingStack);

            var searchBorder = CreateSearchPill(292);
            searchBorder.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(searchBorder, 1);
            header.Children.Add(searchBorder);

            var closeBtn = CreateCloseButton(isLight: true);
            Grid.SetColumn(closeBtn, 2);
            header.Children.Add(closeBtn);

            AttachSafeDragMove(header, searchBorder, closeBtn);
            Grid.SetRow(header, 0);
            rightArea.Children.Add(header);

            _sectionsHost = new StackPanel { Margin = new Thickness(0, 2, 4, 8) };
            _scroller = new ScrollViewer
            {
                Content = _sectionsHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly
            };
            AppleTheme.ApplyThinScrollbar(_scroller);
            Grid.SetRow(_scroller, 1);
            rightArea.Children.Add(_scroller);

            Grid.SetColumn(rightArea, 2);
            shellGrid.Children.Add(rightArea);

            outer.Child = shellGrid;
            Content = outer;
        }

        private UIElement CreateAmbientOrbLayer(string style, double cornerRadius)
        {
            var layer = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
            if (style == "LiquidGlass")
            {
                // Soft luminous dusty-rose & cool indigo glow orbs behind dark glass (zero BlurEffect cost!)
                var orb1 = new Ellipse
                {
                    Width = 520, Height = 520,
                    Fill = new RadialGradientBrush(Color.FromArgb(62, 232, 162, 168), Color.FromArgb(0, 232, 162, 168))
                };
                Canvas.SetLeft(orb1, Width - 380); Canvas.SetTop(orb1, -180);

                var orb2 = new Ellipse
                {
                    Width = 560, Height = 560,
                    Fill = new RadialGradientBrush(Color.FromArgb(52, 118, 128, 240), Color.FromArgb(0, 118, 128, 240))
                };
                Canvas.SetLeft(orb2, -140); Canvas.SetTop(orb2, Height - 360);

                var orb3 = new Ellipse
                {
                    Width = 380, Height = 380,
                    Fill = new RadialGradientBrush(Color.FromArgb(30, 180, 145, 225), Color.FromArgb(0, 180, 145, 225))
                };
                Canvas.SetLeft(orb3, Width * 0.34); Canvas.SetTop(orb3, 90);

                layer.Children.Add(orb1); layer.Children.Add(orb2); layer.Children.Add(orb3);
            }
            else if (style == "IrisMist")
            {
                var orb1 = new Ellipse
                {
                    Width = 580, Height = 580,
                    Fill = new RadialGradientBrush(Color.FromArgb(95, 194, 186, 255), Color.FromArgb(0, 194, 186, 255))
                };
                Canvas.SetLeft(orb1, Width - 420); Canvas.SetTop(orb1, -160);

                var orb2 = new Ellipse
                {
                    Width = 540, Height = 540,
                    Fill = new RadialGradientBrush(Color.FromArgb(88, 255, 206, 214), Color.FromArgb(0, 255, 206, 214))
                };
                Canvas.SetLeft(orb2, -120); Canvas.SetTop(orb2, Height - 360);

                var orb3 = new Ellipse
                {
                    Width = 420, Height = 420,
                    Fill = new RadialGradientBrush(Color.FromArgb(72, 182, 226, 255), Color.FromArgb(0, 182, 226, 255))
                };
                Canvas.SetLeft(orb3, Width * 0.25); Canvas.SetTop(orb3, -80);

                layer.Children.Add(orb1); layer.Children.Add(orb2); layer.Children.Add(orb3);
            }
            return layer;
        }

        private Border CreateSearchPill(double width)
        {
            var searchBorder = new Border
            {
                Width = width, Height = 36, CornerRadius = new CornerRadius(18),
                Background = AppleTheme.CardBg,
                BorderBrush = (AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "LiquidGlass")
                    ? new SolidColorBrush(Color.FromArgb(70, 255, 232, 236))
                    : AppleTheme.SubtleLine,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var iconEl = new TextBlock
            {
                Text = "⌕", FontSize = 15, Foreground = AppleTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(0, -1, 0, 0)
            };
            Grid.SetColumn(iconEl, 0);
            searchGrid.Children.Add(iconEl);

            var boxHost = new Grid();
            _searchPlaceholder = new TextBlock
            {
                Text = "搜索软件、分组或文件夹...", FontSize = 12.2, Foreground = AppleTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
            };
            _searchBox = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = AppleTheme.TextPrimary, CaretBrush = AppleTheme.Accent,
                FontFamily = AppleTheme.FontCN, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.Text = _searchQuery;
            _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
            _searchBox.TextChanged += (s, e) =>
            {
                _searchQuery = (_searchBox.Text ?? "").Trim();
                _searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchQuery) ? Visibility.Visible : Visibility.Collapsed;
                RebuildSections();
            };
            boxHost.Children.Add(_searchPlaceholder);
            boxHost.Children.Add(_searchBox);
            Grid.SetColumn(boxHost, 1);
            searchGrid.Children.Add(boxHost);

            searchBorder.MouseLeftButtonDown += (s, e) => { _searchBox.Focus(); e.Handled = true; };
            searchBorder.Child = searchGrid;
            return searchBorder;
        }

        private Border CreateCloseButton(bool isLight)
        {
            Brush normalBg = isLight
                ? new SolidColorBrush(Color.FromArgb(24, 24, 30, 44))
                : new SolidColorBrush(Color.FromArgb(52, 200, 206, 224));
            var closeBtn = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15),
                Background = normalBg,
                Cursor = Cursors.Hand, ToolTip = "关闭启动台 (Esc)", VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "✕", FontSize = 12.2, Foreground = AppleTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseEnter += (s, e) => { closeBtn.Background = AppleTheme.AppleRed; ((TextBlock)closeBtn.Child).Foreground = Brushes.White; };
            closeBtn.MouseLeave += (s, e) => { closeBtn.Background = normalBg; ((TextBlock)closeBtn.Child).Foreground = AppleTheme.TextPrimary; };
            closeBtn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            closeBtn.MouseLeftButtonUp += (s, e) => { SafeClose(); e.Handled = true; };
            return closeBtn;
        }

        private void AttachSafeDragMove(FrameworkElement dragSurface, params FrameworkElement[] interactiveChildren)
        {
            dragSurface.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Handled || e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
                if (interactiveChildren != null && interactiveChildren.Length > 0)
                {
                    DependencyObject cur = e.OriginalSource as DependencyObject;
                    while (cur != null && cur != dragSurface)
                    {
                        foreach (var ch in interactiveChildren)
                        {
                            if (cur == ch) return;
                        }
                        cur = (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D)
                            ? VisualTreeHelper.GetParent(cur)
                            : LogicalTreeHelper.GetParent(cur);
                    }
                }
                try { DragMove(); } catch { }
            };
        }

        private Border MakeRailActionButton(string label, Action onClick, bool isDarkRail, bool primary)
        {
            Brush normalBg = primary
                ? AppleTheme.Accent
                : (isDarkRail ? new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(16, 40, 50, 72)));
            Brush hoverBg = primary
                ? new SolidColorBrush(Color.FromArgb(225, AppleTheme.Accent.Color.R, AppleTheme.Accent.Color.G, AppleTheme.Accent.Color.B))
                : (isDarkRail ? new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(28, 40, 50, 72)));
            Brush fg = primary ? AppleTheme.AccentFgOnSolid : AppleTheme.SidebarText;

            var btn = new Border
            {
                CornerRadius = new CornerRadius(12), Background = normalBg,
                Padding = new Thickness(12, 9, 12, 9), Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = label, FontSize = 12.2, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            btn.MouseEnter += (s, e) => btn.Background = hoverBg;
            btn.MouseLeave += (s, e) => btn.Background = normalBg;
            btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            btn.MouseLeftButtonUp += (s, e) => { if (onClick != null) onClick(); e.Handled = true; };
            return btn;
        }

        private Border MakeMiniPillButton(string label, Action onClick, bool accent = false, bool danger = false)
        {
            Brush normalBg = accent ? AppleTheme.AccentSoftBg : AppleTheme.CardBg;
            Brush fg = danger ? AppleTheme.AppleRed : (accent ? AppleTheme.AccentText : AppleTheme.TextPrimary);
            Brush bd = accent ? AppleTheme.AccentBorder : AppleTheme.SubtleLine;
            var btn = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = normalBg, BorderBrush = bd, BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 5, 11, 5), Cursor = Cursors.Hand,
                Child = new TextBlock { Text = label, FontSize = 11.4, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal, Foreground = fg }
            };
            btn.MouseEnter += (s, e) => btn.Background = AppleTheme.HoverBg;
            btn.MouseLeave += (s, e) => btn.Background = normalBg;
            btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            btn.MouseLeftButtonUp += (s, e) => { if (onClick != null) onClick(); e.Handled = true; };
            return btn;
        }

        private void OpenNewGroupDialog()
        {
            string name = PromptGroupName("新建软件分组", "", null);
            if (!string.IsNullOrWhiteSpace(name))
            {
                _dock.CreateGroup(name);
                RebuildSections();
            }
        }

        private void ShowAddSoftwareMenu(FrameworkElement anchor)
        {
            _suppressAutoClose = true;
            var pop = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight, FontFamily = AppleTheme.FontCN
            };
            bool closed = false;
            Action closePop = () =>
            {
                if (!closed) { closed = true; try { pop.Close(); } catch { } _suppressAutoClose = false; }
            };

            var card = new Border
            {
                Width = 304, CornerRadius = new CornerRadius(16), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(12), Padding = new Thickness(6),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = AppleTheme.IsLight ? 0.25 : 0.55, Color = Colors.Black }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "选择添加软件的方式", FontFamily = AppleTheme.FontCN, FontSize = 11.4,
                Foreground = AppleTheme.TextSecondary, Margin = new Thickness(10, 4, 10, 6)
            });
            sp.Children.Add(AppleTheme.MakeActionRow("⊞", "仅添加到启动台", "launchpad_apps", () =>
            {
                closePop(); SafeClose(); _dock.OpenLaunchpadAppsFolder();
            }, accent: true));
            sp.Children.Add(AppleTheme.MakeActionRow("★", "添加到 Dock 与启动台", "custom_apps", () =>
            {
                closePop(); SafeClose(); _dock.OpenCustomAppsFolder();
            }));
            sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
            sp.Children.Add(AppleTheme.MakeActionRow("▤", "打开收纳箱", "archive_apps", () =>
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

        private void BuildSidebarNav(int totalAll, int commonCnt, int groupCnt, int archiveCnt, int folderCnt)
        {
            if (_sidebarNavHost == null) return;
            _sidebarNavHost.Children.Clear();
            bool isDarkRail = (AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MonoCoral");
            bool isM3 = (AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou");

            var navItems = new[]
            {
                Tuple.Create("◈", "全部应用", "ALL", totalAll),
                Tuple.Create("★", "常用软件", "COMMON", commonCnt),
                Tuple.Create("⊞", "自定义分组", "GROUPS", groupCnt),
                Tuple.Create("▤", "仅启动台", "ARCHIVE", archiveCnt),
                Tuple.Create("▣", "桌面文件夹", "FOLDER", folderCnt)
            };

            foreach (var ni in navItems)
            {
                string filterKey = ni.Item3;
                bool active = string.Equals(_activeFilter, filterKey, StringComparison.OrdinalIgnoreCase);
                Brush normalBg = active ? AppleTheme.SidebarActiveBg : Brushes.Transparent;
                Brush hoverBg = active
                    ? AppleTheme.SidebarActiveBg
                    : (isDarkRail ? new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(14, 40, 50, 72)));
                Brush textFg = active ? AppleTheme.SidebarActiveFg : AppleTheme.SidebarText;
                Brush badgeBg = active
                    ? (isDarkRail ? new SolidColorBrush(Color.FromArgb(52, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(30, AppleTheme.Accent.Color.R, AppleTheme.Accent.Color.G, AppleTheme.Accent.Color.B)))
                    : (isDarkRail ? new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(14, 40, 50, 72)));

                var row = new Border
                {
                    CornerRadius = isM3 ? new CornerRadius(0, 20, 20, 0) : new CornerRadius(12), Background = normalBg,
                    Padding = new Thickness(isM3 ? 16 : 12, 10, 12, 10), Margin = new Thickness(0, 0, isM3 ? 8 : 0, 5),
                    Cursor = Cursors.Hand
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var ic = new TextBlock { Text = ni.Item1, FontSize = 13, Foreground = textFg, VerticalAlignment = VerticalAlignment.Center };
                var lbl = new TextBlock
                {
                    Text = ni.Item2, FontSize = 12.6, FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = textFg, VerticalAlignment = VerticalAlignment.Center
                };
                var cnt = new Border
                {
                    CornerRadius = new CornerRadius(8), Background = badgeBg,
                    Padding = new Thickness(7, 1.5, 7, 1.5), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = ni.Item4.ToString(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = textFg }
                };
                Grid.SetColumn(ic, 0); Grid.SetColumn(lbl, 1); Grid.SetColumn(cnt, 2);
                g.Children.Add(ic); g.Children.Add(lbl); g.Children.Add(cnt);
                row.Child = g;

                row.MouseEnter += (s, e) => { if (!active) row.Background = hoverBg; };
                row.MouseLeave += (s, e) => { if (!active) row.Background = normalBg; };
                row.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                row.MouseLeftButtonUp += (s, e) => { _activeFilter = filterKey; RebuildSections(); e.Handled = true; };
                _sidebarNavHost.Children.Add(row);
            }

            // Helpful subtle hint card on sidebar bottom
            var tipCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = isDarkRail ? new SolidColorBrush(Color.FromArgb(18, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(10, 40, 50, 72)),
                Padding = new Thickness(11, 9, 11, 9), Margin = new Thickness(0, 14, 0, 0),
                Child = new TextBlock
                {
                    Text = "拖拽调序与归类\nShift 叠放建组\n右键切仅启动台",
                    FontSize = 10.4, LineHeight = 17, Foreground = AppleTheme.SidebarSubText
                }
            };
            _sidebarNavHost.Children.Add(tipCard);
        }

        public void RebuildSections()
        {
            _dataDirty = false;
            var allCommon = _dock.GetLaunchpadCommonApps();
            var newPending = _dock.GetLaunchpadNewPendingApps();
            var groups = _dock.GetLaunchpadGroups();
            var allLookup = _dock.GetAllKnownAppsLookup();
            var commonSet = new HashSet<string>(allCommon.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);

            var archiveApps = _dock.GetLaunchpadArchiveApps().Where(a => !commonSet.Contains(a.Name)).ToList();
            var desktopFolders = _dock.GetLaunchpadDesktopFolders();

            int totalAll = allCommon.Count + archiveApps.Count + desktopFolders.Count;
            _countBadge.Text = string.Format("共 {0} 项 · {1} 个分组", totalAll, groups.Count);

            if (AppleTheme.UseLeftSidebar || AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou")
            {
                BuildSidebarNav(totalAll, allCommon.Count, groups.Count, archiveApps.Count, desktopFolders.Count);
            }
            else if (_tabsContainer != null)
            {
                _tabsContainer.Child = AppleTheme.MakeSegmentedControl(new[]
                {
                    Tuple.Create("全部", "ALL"),
                    Tuple.Create("常用 (" + allCommon.Count + ")", "COMMON"),
                    Tuple.Create("分组 (" + groups.Count + ")", "GROUPS"),
                    Tuple.Create("仅启动台 (" + archiveApps.Count + ")", "ARCHIVE"),
                    Tuple.Create("文件夹 (" + desktopFolders.Count + ")", "FOLDER")
                }, _activeFilter, v => { _activeFilter = v; RebuildSections(); });
            }

            _sectionsHost.Children.Clear();
            string q = _searchQuery;
            Func<DockItemData, bool> match = it => string.IsNullOrEmpty(q)
                || (it.Name != null && it.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (it.Label != null && it.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            int visibleSections = 0;

            // Section 0: Newly Installed / Pending Classification
            if ((_activeFilter == "ALL" || _activeFilter == "COMMON") && newPending.Count > 0)
            {
                var filteredNew = newPending.Where(match).ToList();
                if (filteredNew.Count > 0)
                {
                    AddCategorySection(
                        catId: "NEW",
                        groupIndex: 0,
                        title: "新装待分类",
                        subtitle: "拖到常用或分组完成归类",
                        dotColor: AppleTheme.Accent,
                        items: filteredNew,
                        rightButtons: new[] { MakeMiniPillButton("全部已归类", () => { _dock.ClearAllNewAppFlags(); RebuildSections(); }) },
                        emptyHint: "",
                        highlightCard: true
                    );
                    visibleSections++;
                }
            }

            // Section 1: Common Apps (1:1 synced with Dock)
            if (_activeFilter == "ALL" || _activeFilter == "COMMON")
            {
                var filtered = allCommon.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    AddCategorySection(
                        catId: "COMMON",
                        groupIndex: 0,
                        title: "常用软件",
                        subtitle: "与 Dock 实时同步",
                        dotColor: AppleTheme.Accent,
                        items: filtered,
                        rightButtons: new[] { MakeMiniPillButton("排序列表", () => { SafeClose(); _dock.OpenOrderManager(); }) },
                        emptyHint: "暂无常用软件"
                    );
                    visibleSections++;
                }
            }

            // Section 2: Custom User Groups
            if (_activeFilter == "ALL" || _activeFilter == "GROUPS")
            {
                if (groups.Count == 0 && _activeFilter == "GROUPS")
                {
                    AddCategorySection(
                        catId: "GROUPS_EMPTY",
                        groupIndex: 0,
                        title: "自定义分组",
                        subtitle: "按场景自由归类",
                        dotColor: new SolidColorBrush(Color.FromRgb(145, 92, 232)),
                        items: new List<DockItemData>(),
                        rightButtons: new[] { MakeMiniPillButton("+ 新建分组", OpenNewGroupDialog, accent: true) },
                        emptyHint: "点击「+ 新建分组」，或按住 Shift 叠放两个图标建组"
                    );
                    visibleSections++;
                }
                else
                {
                    Color[] palette =
                    {
                        Color.FromRgb(145, 92, 232),
                        Color.FromRgb(56, 178, 226),
                        Color.FromRgb(255, 107, 61),
                        Color.FromRgb(245, 158, 11),
                        Color.FromRgb(48, 200, 118)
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
                            groupIndex: gi,
                            title: gName,
                            subtitle: grpItems.Count + " 项",
                            dotColor: new SolidColorBrush(palette[gi % palette.Length]),
                            items: filtered,
                            rightButtons: new[] { btnRename, btnDel },
                            emptyHint: "分组内暂无软件：直接从「常用软件」或「仅启动台」拖入图标即可归类！"
                        );
                        visibleSections++;
                    }
                }
            }

            // Section 3: Launchpad-Only & Archive Box
            if (_activeFilter == "ALL" || _activeFilter == "ARCHIVE")
            {
                var filtered = archiveApps.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    var btnAddLp = MakeMiniPillButton("+ 添加到启动台", () => { SafeClose(); _dock.OpenLaunchpadAppsFolder(); }, accent: true);
                    btnAddLp.Margin = new Thickness(0, 0, 6, 0);
                    var btnOpenArch = MakeMiniPillButton("打开目录", () => { SafeClose(); _dock.OpenArchiveAppsFolder(); });

                    AddCategorySection(
                        catId: "ARCHIVE",
                        groupIndex: 0,
                        title: "仅启动台",
                        subtitle: "不占 Dock 栏",
                        dotColor: new SolidColorBrush(Color.FromRgb(255, 150, 38)),
                        items: filtered,
                        rightButtons: new[] { btnAddLp, btnOpenArch },
                        emptyHint: "把快捷方式放入 launchpad_apps，或在 Dock 右键切至仅启动台"
                    );
                    visibleSections++;
                }
            }

            // Section 4: Desktop Folders
            if (_activeFilter == "ALL" || _activeFilter == "FOLDER")
            {
                var filtered = desktopFolders.Where(match).ToList();
                if (filtered.Count > 0 || string.IsNullOrEmpty(q))
                {
                    AddCategorySection(
                        catId: "FOLDER",
                        groupIndex: 0,
                        title: "桌面文件夹",
                        subtitle: "单击直达目录",
                        dotColor: AppleTheme.AppleGreen,
                        items: filtered,
                        rightButtons: new[] { MakeMiniPillButton("打开桌面", () => { SafeClose(); _dock.OpenLiveDesktopFolder(); }) },
                        emptyHint: "暂无桌面文件夹"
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

        private void AddCategorySection(string catId, int groupIndex, string title, string subtitle, Brush dotColor, List<DockItemData> items, UIElement[] rightButtons, string emptyHint, bool highlightCard = false)
        {
            bool acceptsDrop = (catId == "COMMON" || catId == "ARCHIVE" || catId.StartsWith("GROUP:"));
            Brush baseBg = highlightCard ? AppleTheme.AccentSoftBg : AppleTheme.CardBgForSection(catId, groupIndex);
            Brush baseBorder = highlightCard ? AppleTheme.AccentBorder : AppleTheme.CardBorderForSection(catId, groupIndex);
            Brush dropBorder = (catId == "ARCHIVE") ? new SolidColorBrush(Color.FromRgb(255, 150, 38)) : AppleTheme.Accent;

            var card = new Border
            {
                Background = baseBg,
                BorderBrush = baseBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(19),
                Padding = new Thickness(16, 13, 16, 14),
                Margin = new Thickness(0, 0, 0, 14),
                AllowDrop = acceptsDrop
            };
            if (AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou")
                card.BorderThickness = new Thickness(0);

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
                        _dock.AssignAppToGroup(srcName, catId.Substring(6));
                        RebuildSections();
                    }
                    e.Handled = true;
                };
            }

            var sp = new StackPanel();

            var hdr = new Grid { Margin = new Thickness(4, 0, 4, 10) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleRow = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dotEl = new Ellipse { Width = 8.5, Height = 8.5, Fill = dotColor, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var ttlEl = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };
            var subEl = new TextBlock { Text = "  " + subtitle, FontSize = 11.1, Foreground = AppleTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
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
                double tileW = (AppleTheme.UseLeftSidebar || AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle) == "MaterialYou") ? 128.0 : 140.0;
                for (int i = 0; i < items.Count; i++)
                {
                    bool isDockFirstPage = (catId == "COMMON" && allowDrag && i < _dock.Config.VisibleCount);
                    bool isNew = (catId == "NEW") || (catId == "COMMON" && _dock.IsNewApp(items[i].Name));
                    bool isLaunchpadOnlyBadge = catId.StartsWith("GROUP:") && !_dock.IsShownOnDock(items[i].Name);
                    wrap.Children.Add(CreateTile(catId, items[i], isDockFirstPage, isNew, isLaunchpadOnlyBadge, allowDrag, tileW));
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

        // Zero per-tile DropShadowEffect shader -> ultra-fast open & smooth 60fps scroll!
        private UIElement CreateTile(string catId, DockItemData item, bool isDockFirstPage, bool isNew, bool isLaunchpadOnlyBadge, bool allowDrag, double tileWidth)
        {
            string style = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
            var tileBg = new Border
            {
                Width = tileWidth, Height = 114, Margin = new Thickness(3, 3, 3, 3),
                CornerRadius = new CornerRadius(16),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                AllowDrop = allowDrag
            };

            var rootGrid = new Grid();
            var content = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(5, 4, 5, 4)
            };

            var scale = new ScaleTransform(1.0, 1.0);
            var shift = new TranslateTransform(0, 0);
            var tg = new TransformGroup(); tg.Children.Add(scale); tg.Children.Add(shift);

            var img = new Image
            {
                Source = item.Icon, Width = 54, Height = 54, Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

            // Clean icon plate for PastelBento (soft white pill behind icons makes colorful icons pop!)
            if (style == "PastelBento")
            {
                var plate = new Border
                {
                    Width = 64, Height = 64, CornerRadius = new CornerRadius(17),
                    Background = new SolidColorBrush(Color.FromArgb(228, 255, 255, 255)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(18, 40, 50, 72)),
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = img
                };
                img.Width = 46; img.Height = 46;
                content.Children.Add(plate);
            }
            else
            {
                content.Children.Add(img);
            }

            content.Children.Add(new TextBlock
            {
                Text = item.Label,
                FontSize = 11.4,
                Foreground = AppleTheme.TextPrimary,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 32,
                Width = tileWidth - 14,
                Margin = new Thickness(0, 7, 0, 0)
            });

            rootGrid.Children.Add(content);

            var mergeHint = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(232, 145, 92, 232)),
                Padding = new Thickness(7, 2, 7, 2),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed, IsHitTestVisible = false,
                Child = new TextBlock { Text = "松手叠放建组", FontSize = 9.8, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }
            };
            rootGrid.Children.Add(mergeHint);

            if (isNew)
            {
                rootGrid.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Background = AppleTheme.Accent,
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 4, 5, 0), IsHitTestVisible = false,
                    Child = new TextBlock { Text = "NEW", FontSize = 8.4, FontWeight = FontWeights.Bold, Foreground = AppleTheme.AccentFgOnSolid }
                });
            }
            else if (isLaunchpadOnlyBadge)
            {
                rootGrid.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(AppleTheme.IsLight ? Color.FromArgb(34, 255, 149, 0) : Color.FromArgb(60, 255, 159, 10)),
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 4, 5, 0), IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "仅启动台", FontSize = 8.4, FontWeight = FontWeights.SemiBold,
                        Foreground = AppleTheme.IsLight ? new SolidColorBrush(Color.FromRgb(185, 102, 0)) : new SolidColorBrush(Color.FromRgb(255, 200, 105))
                    }
                });
            }
            else if (isDockFirstPage)
            {
                rootGrid.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Background = AppleTheme.AccentSoftBg,
                    Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 4, 5, 0), IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "首屏", FontSize = 8.6, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.AccentText
                    }
                });
            }

            tileBg.Child = rootGrid;

            var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            var durIn = TimeSpan.FromMilliseconds(105);
            var durOut = TimeSpan.FromMilliseconds(135);

            tileBg.MouseEnter += (s, e) =>
            {
                tileBg.Background = AppleTheme.TileHoverBg;
                tileBg.BorderBrush = (style == "LiquidGlass" || style == "IrisMist") ? AppleTheme.SubtleLine : Brushes.Transparent;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.09, durIn) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.09, durIn) { EasingFunction = ease });
                shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-2.5, durIn) { EasingFunction = ease });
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
                    { e.Effects = DragDropEffects.None; return; }
                    bool isFolderDrag = (srcCat == "FOLDER" || catId == "FOLDER");
                    if (isFolderDrag && srcCat != catId) { e.Effects = DragDropEffects.None; return; }

                    bool shiftMerge = !isFolderDrag && ((e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey);
                    if (shiftMerge && !catId.StartsWith("GROUP:"))
                    {
                        tileBg.BorderBrush = new SolidColorBrush(Color.FromRgb(145, 92, 232));
                        tileBg.Background = new SolidColorBrush(Color.FromArgb(46, 145, 92, 232));
                        mergeHint.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        tileBg.BorderBrush = AppleTheme.Accent;
                        tileBg.Background = AppleTheme.AccentSoftBg;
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
                        string newGrp = PromptGroupName("叠放新建软件分组", "", srcName + " + " + item.Name);
                        if (!string.IsNullOrWhiteSpace(newGrp)) { _dock.CreateGroup(newGrp, new[] { item.Name, srcName }); RebuildSections(); }
                        e.Handled = true; return;
                    }

                    if (srcCat == catId)
                    {
                        if (catId == "COMMON") _dock.ReorderCommonFromLaunchpad(srcName, item.Name);
                        else if (catId == "ARCHIVE") _dock.ReorderArchiveItem(srcName, item.Name);
                        else if (catId == "FOLDER") _dock.ReorderFolderItem(srcName, item.Name);
                        else if (catId.StartsWith("GROUP:")) _dock.ReorderInsideGroup(catId.Substring(6), srcName, item.Name);
                        RebuildSections(); e.Handled = true; return;
                    }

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
                        _dock.AssignAppToGroup(srcName, catId.Substring(6), null, insertBeforeApp: item.Name);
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
                Width = 390, CornerRadius = new CornerRadius(19), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(16), Padding = new Thickness(20, 16, 20, 18),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 8, Opacity = AppleTheme.IsLight ? 0.25 : 0.56, Color = Colors.Black }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = AppleTheme.TextPrimary });
            if (!string.IsNullOrEmpty(subHint))
                sp.Children.Add(new TextBlock { Text = "将合并：" + subHint, FontSize = 11.4, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });

            var inputBox = new TextBox
            {
                Text = initialValue ?? "", FontFamily = AppleTheme.FontCN, FontSize = 13.5,
                Foreground = AppleTheme.TextPrimary, CaretBrush = AppleTheme.Accent,
                Background = AppleTheme.CardBg, BorderBrush = AppleTheme.Accent, BorderThickness = new Thickness(1.2),
                Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 12, 0, 10)
            };
            sp.Children.Add(inputBox);

            sp.Children.Add(new TextBlock { Text = "常用分类", FontSize = 11, Foreground = AppleTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 6) });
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
            btnRow.Children.Add(cancelBtn); btnRow.Children.Add(okBtn);
            sp.Children.Add(btnRow);

            card.Child = sp; dlg.Content = card;
            dlg.Loaded += (s, e) => { inputBox.Focus(); inputBox.SelectAll(); };
            dlg.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) dlg.Close();
                else if (e.Key == Key.Enter) { string v = (inputBox.Text ?? "").Trim(); if (!string.IsNullOrEmpty(v)) { result = v; dlg.Close(); } }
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
                SizeToContent = SizeToContent.WidthAndHeight, FontFamily = AppleTheme.FontCN
            };
            bool closed = false;
            Action closePop = () =>
            {
                if (!closed) { closed = true; try { pop.Close(); } catch { } _suppressAutoClose = false; }
            };

            var card = new Border
            {
                Width = 272, CornerRadius = new CornerRadius(16), Background = AppleTheme.PanelBg,
                BorderBrush = AppleTheme.BorderRim, BorderThickness = new Thickness(1),
                Margin = new Thickness(12), Padding = new Thickness(6),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = AppleTheme.IsLight ? 0.25 : 0.55, Color = Colors.Black }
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
            { closePop(); SafeClose(); _dock.LaunchExternalItem(item, false, false); }));

            if (catId != "FOLDER")
            {
                sp.Children.Add(AppleTheme.MakeActionRow("＋", "新开窗口 / 新实例", "Shift", () =>
                { closePop(); SafeClose(); _dock.LaunchExternalItem(item, false, true); }));
                sp.Children.Add(AppleTheme.MakeActionRow("🛡", "以管理员身份运行", "Ctrl+Shift", () =>
                { closePop(); SafeClose(); _dock.LaunchExternalItem(item, true, true); }, accent: true));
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
                var groups = _dock.GetLaunchpadGroups();
                foreach (var g in groups.Take(5))
                {
                    string gName = g.Name;
                    if (catId == "GROUP:" + gName) continue;
                    sp.Children.Add(AppleTheme.MakeActionRow("🏷", "归入分组：" + gName, "", () =>
                    { closePop(); _dock.AssignAppToGroup(item.Name, gName); RebuildSections(); }));
                }
                sp.Children.Add(AppleTheme.MakeActionRow("＋", "归入新建分组...", "", () =>
                {
                    closePop();
                    string newGrp = PromptGroupName("新建分组并放入「" + item.Label + "」", "", null);
                    if (!string.IsNullOrWhiteSpace(newGrp)) { _dock.CreateGroup(newGrp, new[] { item.Name }); RebuildSections(); }
                }));

                if (catId.StartsWith("GROUP:"))
                {
                    sp.Children.Add(AppleTheme.MakeActionRow("↩", "移出此分组", "", () =>
                    { closePop(); _dock.RemoveAppFromAllGroups(item.Name); RebuildSections(); }));
                }

                if (!onDock)
                    sp.Children.Add(AppleTheme.MakeActionRow("⬆", "固定到 Dock 栏", "", () => { closePop(); _dock.PromoteArchiveItemToDock(item); RebuildSections(); }, accent: true));
                else
                    sp.Children.Add(AppleTheme.MakeActionRow("⬇", "仅在启动台显示", "", () => { closePop(); _dock.DemoteCommonItemToArchive(item, removeFromGroups: false); RebuildSections(); }));
                sp.Children.Add(AppleTheme.MakeActionRow("📌", "固定到 Dock 左侧常驻", "", () => { closePop(); _dock.SetLeftPinnedApp2(!string.IsNullOrEmpty(item.FullPath) ? item.FullPath : item.Name); RebuildSections(); }));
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
                sp.Children.Add(AppleTheme.MakeActionRow("⊞", "固定到「开始」菜单", "", () => { closePop(); NativeWin32.TryPinToStartMenu(item.FullPath); }));
                sp.Children.Add(AppleTheme.MakeActionRow("📂", "打开文件位置", "", () =>
                { closePop(); SafeClose(); try { Process.Start("explorer.exe", "/select,\"" + item.FullPath + "\""); } catch { } }));
                sp.Children.Add(new Rectangle { Height = 1, Fill = AppleTheme.SubtleLine, Margin = new Thickness(6, 3, 6, 3) });
                sp.Children.Add(AppleTheme.MakeActionRow("🗑", catId == "FOLDER" ? "移入回收站" : "删除图标", "", () =>
                {
                    closePop();
                    _suppressAutoClose = true;
                    bool ok = _dock.PromptDeleteItem(item, this);
                    _suppressAutoClose = false;
                    if (ok) RebuildSections();
                }, danger: true));
            }

            card.Child = sp; pop.Content = card;
            pop.Deactivated += (s, e) => closePop();
            pop.KeyDown += (s, e) => { if (e.Key == Key.Escape) closePop(); };
            pop.Show();
            pop.Left = Math.Max(16, Math.Min(SystemParameters.PrimaryScreenWidth - pop.ActualWidth - 16, Left + clickPt.X - 40));
            pop.Top = Math.Max(20, Math.Min(SystemParameters.PrimaryScreenHeight - pop.ActualHeight - 20, Top + clickPt.Y - 20));
            pop.Activate();
        }

        public void RenderStandalonePreview(string outPng, string backdropHex = null)
        {
            var fe = (FrameworkElement)Content;
            Content = null;
            int w = (int)Math.Ceiling(Width), h = (int)Math.Ceiling(Height);
            Brush bg = Brushes.Transparent;
            if (backdropHex == "auto")
            {
                string st = AppleTheme.NormalizeStyle(AppleTheme.CurrentStyle);
                if (st == "LiquidGlass")
                    bg = new LinearGradientBrush(Color.FromRgb(16, 18, 34), Color.FromRgb(38, 28, 48), new Point(0, 0), new Point(1, 1));
                else if (st == "IrisMist")
                    bg = new LinearGradientBrush(Color.FromRgb(210, 206, 245), Color.FromRgb(242, 212, 224), new Point(0, 0), new Point(1, 1));
                else if (st == "MaterialYou")
                bg = new SolidColorBrush(Color.FromRgb(233, 227, 246));
            else if (st == "MonoCoral")
                    bg = new LinearGradientBrush(Color.FromRgb(214, 218, 226), Color.FromRgb(192, 198, 208), new Point(0, 0), new Point(1, 1));
                else if (st == "PastelBento")
                    bg = new LinearGradientBrush(Color.FromRgb(228, 234, 246), Color.FromRgb(244, 234, 228), new Point(0, 0), new Point(1, 1));
                else
                    bg = new LinearGradientBrush(Color.FromRgb(26, 46, 78), Color.FromRgb(58, 96, 62), 90);
            }
            var host = new Grid { Width = w, Height = h, Background = bg };
            AppleTheme.ApplySoftTypography(host);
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
