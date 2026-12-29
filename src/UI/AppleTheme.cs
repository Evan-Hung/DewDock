using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace DewDock.UI
{
    public static class AppleTheme
    {
        // All UI styles preserved:
        // "MaterialYou" (Google Chrome M3 soft lavender tonal), "LiquidGlass" (obsidian luminous glass),
        // "MonoCoral" (minimal pearl + charcoal rail + coral orange), "PastelBento" (warm cream + pastel bento),
        // "IrisMist" (aurora lavender glass), "Dark" (classic dark), "Light" (classic light)
        public static string CurrentStyle = "MaterialYou";
        public static string FontPreset = "Soft"; // "Soft", "Rounded", "Classic"

        public static bool IsLight
        {
            get
            {
                return string.Equals(CurrentStyle, "MaterialYou", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "Light", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "MonoCoral", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "PastelBento", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "IrisMist", StringComparison.OrdinalIgnoreCase);
            }
            set { CurrentStyle = value ? "Light" : "Dark"; }
        }

        public static bool UseLeftSidebar
        {
            get
            {
                return string.Equals(CurrentStyle, "MonoCoral", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "PastelBento", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static bool ShowAmbientOrbs
        {
            get
            {
                return string.Equals(CurrentStyle, "LiquidGlass", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(CurrentStyle, "IrisMist", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static string StyleDisplayName
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return "谷歌紫";
                    case "LiquidGlass": return "琉璃暗";
                    case "MonoCoral":   return "黑白橙";
                    case "PastelBento": return "奶油盒";
                    case "IrisMist":    return "雾紫光";
                    case "Light":       return "经典浅";
                    default:            return "经典深";
                }
            }
        }

        public static string NormalizeStyle(string style)
        {
            if (string.Equals(style, "MaterialYou", StringComparison.OrdinalIgnoreCase)) return "MaterialYou";
            if (string.Equals(style, "LiquidGlass", StringComparison.OrdinalIgnoreCase)) return "LiquidGlass";
            if (string.Equals(style, "MonoCoral", StringComparison.OrdinalIgnoreCase))   return "MonoCoral";
            if (string.Equals(style, "PastelBento", StringComparison.OrdinalIgnoreCase)) return "PastelBento";
            if (string.Equals(style, "IrisMist", StringComparison.OrdinalIgnoreCase))    return "IrisMist";
            if (string.Equals(style, "Light", StringComparison.OrdinalIgnoreCase))       return "Light";
            if (string.Equals(style, "Dark", StringComparison.OrdinalIgnoreCase))        return "Dark";
            return "MaterialYou";
        }

        private static readonly FontFamily _fontSoft = new FontFamily("Segoe UI Variable Text, Noto Sans SC, DengXian, Microsoft YaHei UI, Segoe UI");
        private static readonly FontFamily _fontRounded = new FontFamily("Segoe UI Variable Text, YouYuan, Noto Sans SC, DengXian, Microsoft YaHei UI, Segoe UI");
        private static readonly FontFamily _fontClassic = new FontFamily("Microsoft YaHei UI, Segoe UI");

        public static FontFamily FontCN
        {
            get
            {
                if (string.Equals(FontPreset, "Rounded", StringComparison.OrdinalIgnoreCase)) return _fontRounded;
                if (string.Equals(FontPreset, "Classic", StringComparison.OrdinalIgnoreCase)) return _fontClassic;
                return _fontSoft;
            }
        }

        public static void ApplySoftTypography(DependencyObject root)
        {
            if (root == null) return;
            // On transparent WPF layered windows (AllowsTransparency=True), ClearType subpixel AA falls back to aliased fringes on 24" 1080p monitors.
            // Display formatting + Grayscale AA + UseLayoutRounding produces razor-sharp, zero-jag text on all 1080p/2K/4K displays!
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Grayscale);
            var fe = root as FrameworkElement;
            if (fe != null) fe.UseLayoutRounding = true;
        }

        public static void ApplyThinScrollbar(ScrollViewer sv)
        {
            if (sv == null) return;
            try
            {
                string thumbColor = IsLight ? "#442A2E44" : "#4CDCE1F0";
                string thumbHover = IsLight ? "#7A2A2E44" : "#88EBF0FF";
                string xaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                    "<Setter Property='Width' Value='9'/>" +
                    "<Setter Property='MinWidth' Value='9'/>" +
                    "<Setter Property='Background' Value='Transparent'/>" +
                    "<Setter Property='Template'><Setter.Value>" +
                    "<ControlTemplate TargetType='ScrollBar'>" +
                    "<Grid Background='Transparent' SnapsToDevicePixels='True'>" +
                    "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                    "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                    "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                    "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                    "<Border x:Name='bd' CornerRadius='3' Margin='2,4,2,4' Background='" + thumbColor + "'/>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='" + thumbHover + "'/></Trigger>" +
                    "<Trigger Property='IsDragging' Value='True'><Setter TargetName='bd' Property='Background' Value='" + thumbHover + "'/></Trigger>" +
                    "</ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                    "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
                var sbStyle = System.Windows.Markup.XamlReader.Parse(xaml) as Style;
                if (sbStyle != null) sv.Resources[typeof(ScrollBar)] = sbStyle;
            }
            catch { }
        }

        public static Brush PanelBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou":
                        return new SolidColorBrush(Color.FromRgb(255, 255, 255));
                    case "LiquidGlass":
                        return new LinearGradientBrush(
                            Color.FromArgb(240, 17, 20, 34),
                            Color.FromArgb(244, 24, 24, 42),
                            new Point(0, 0), new Point(1, 1));
                    case "MonoCoral":
                        return new SolidColorBrush(Color.FromArgb(250, 244, 245, 247));
                    case "PastelBento":
                        return new SolidColorBrush(Color.FromArgb(250, 250, 249, 246));
                    case "IrisMist":
                        return new LinearGradientBrush(
                            Color.FromArgb(242, 238, 239, 252),
                            Color.FromArgb(244, 248, 239, 245),
                            new Point(0, 0), new Point(1, 1));
                    case "Light":
                        return new SolidColorBrush(Color.FromArgb(240, 245, 247, 252));
                    default:
                        return new SolidColorBrush(Color.FromArgb(238, 26, 28, 35));
                }
            }
        }

        public static Brush CardBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(242, 239, 248));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(105, 42, 46, 72));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(255, 255, 255, 255));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(182, 255, 255, 255));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(208, 255, 255, 255));
                    default:            return new SolidColorBrush(Color.FromArgb(148, 44, 48, 60));
                }
            }
        }

        public static Brush CardBgForSection(string catId, int groupIndex)
        {
            if (NormalizeStyle(CurrentStyle) == "PastelBento")
            {
                if (catId == "NEW")     return new SolidColorBrush(Color.FromRgb(233, 243, 255));
                if (catId == "COMMON")  return new SolidColorBrush(Color.FromRgb(239, 245, 255));
                if (catId == "ARCHIVE") return new SolidColorBrush(Color.FromRgb(255, 246, 232));
                if (catId == "FOLDER")  return new SolidColorBrush(Color.FromRgb(233, 249, 240));
                Color[] bentoColors = {
                    Color.FromRgb(243, 238, 255),
                    Color.FromRgb(255, 239, 234),
                    Color.FromRgb(232, 247, 250),
                    Color.FromRgb(252, 236, 244),
                    Color.FromRgb(240, 248, 232)
                };
                return new SolidColorBrush(bentoColors[Math.Abs(groupIndex) % bentoColors.Length]);
            }
            return CardBg;
        }

        public static Brush CardBorderForSection(string catId, int groupIndex)
        {
            if (NormalizeStyle(CurrentStyle) == "MaterialYou")
                return Brushes.Transparent;
            if (NormalizeStyle(CurrentStyle) == "PastelBento")
            {
                if (catId == "COMMON" || catId == "NEW") return new SolidColorBrush(Color.FromArgb(95, 160, 195, 245));
                if (catId == "ARCHIVE") return new SolidColorBrush(Color.FromArgb(115, 240, 200, 130));
                if (catId == "FOLDER")  return new SolidColorBrush(Color.FromArgb(100, 130, 210, 165));
                return new SolidColorBrush(Color.FromArgb(90, 185, 175, 225));
            }
            if (NormalizeStyle(CurrentStyle) == "LiquidGlass")
            {
                return new LinearGradientBrush(
                    Color.FromArgb(112, 255, 240, 244),
                    Color.FromArgb(30, 165, 175, 220),
                    new Point(0, 0), new Point(1, 1));
            }
            if (NormalizeStyle(CurrentStyle) == "IrisMist")
            {
                return new LinearGradientBrush(
                    Color.FromArgb(225, 255, 255, 255),
                    Color.FromArgb(115, 195, 192, 235),
                    new Point(0, 0), new Point(1, 1));
            }
            return SubtleLine;
        }

        public static Brush BorderRim
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou":
                        return new SolidColorBrush(Color.FromRgb(228, 224, 240));
                    case "LiquidGlass":
                        return new LinearGradientBrush(
                            Color.FromArgb(165, 255, 228, 225),
                            Color.FromArgb(52, 145, 160, 220),
                            new Point(0, 0), new Point(1, 1));
                    case "MonoCoral":
                        return new SolidColorBrush(Color.FromArgb(36, 20, 24, 30));
                    case "PastelBento":
                        return new SolidColorBrush(Color.FromArgb(32, 80, 90, 110));
                    case "IrisMist":
                        return new LinearGradientBrush(
                            Color.FromArgb(245, 255, 255, 255),
                            Color.FromArgb(115, 165, 160, 225),
                            new Point(0, 0), new Point(1, 1));
                    case "Light":
                        return new SolidColorBrush(Color.FromArgb(80, 0, 0, 0));
                    default:
                        return new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));
                }
            }
        }

        public static Brush SegTrackBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(233, 228, 247));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(118, 12, 14, 26));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromRgb(233, 235, 240));
                    case "PastelBento": return new SolidColorBrush(Color.FromRgb(237, 238, 244));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(128, 224, 224, 244));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(165, 224, 228, 236));
                    default:            return new SolidColorBrush(Color.FromArgb(142, 14, 16, 22));
                }
            }
        }

        public static Brush HoverBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(229, 222, 248));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(125, 240, 210, 220));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(22, 255, 107, 61));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(180, 255, 255, 255));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(190, 255, 255, 255));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(145, 218, 226, 240));
                    default:            return new SolidColorBrush(Color.FromArgb(182, 62, 68, 84));
                }
            }
        }

        public static Brush TileHoverBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(233, 226, 250));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(52, 255, 224, 226));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromRgb(244, 245, 248));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(190, 255, 255, 255));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(175, 255, 255, 255));
                    default:            return HoverBg;
                }
            }
        }

        public static Brush SubtleLine
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromArgb(24, 48, 38, 86));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(42, 255, 232, 236));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(22, 24, 28, 36));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(20, 40, 50, 72));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(32, 90, 88, 150));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(30, 0, 0, 0));
                    default:            return new SolidColorBrush(Color.FromArgb(32, 255, 255, 255));
                }
            }
        }

        public static Brush TextPrimary
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(31, 28, 42));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(248, 250, 248, 255));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(245, 28, 30, 36));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(245, 36, 42, 58));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(245, 42, 42, 68));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(240, 22, 26, 34));
                    default:            return new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
                }
            }
        }

        public static Brush TextSecondary
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(94, 88, 118));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(178, 212, 210, 232));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(175, 96, 102, 114));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(178, 100, 110, 130));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(180, 96, 98, 132));
                    case "Light":       return new SolidColorBrush(Color.FromArgb(170, 72, 82, 98));
                    default:            return new SolidColorBrush(Color.FromArgb(168, 225, 232, 245));
                }
            }
        }

        public static SolidColorBrush Accent
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(102, 74, 212));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromRgb(236, 188, 186));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromRgb(255, 107, 61));
                    case "PastelBento": return new SolidColorBrush(Color.FromRgb(78, 128, 245));
                    case "IrisMist":    return new SolidColorBrush(Color.FromRgb(110, 98, 235));
                    default:            return AppleBlue;
                }
            }
        }

        public static Brush AccentFgOnSolid
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "LiquidGlass") return new SolidColorBrush(Color.FromRgb(30, 22, 28));
                return Brushes.White;
            }
        }

        public static Brush AccentSoftBg
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(229, 221, 251));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromArgb(44, 236, 188, 186));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromArgb(28, 255, 107, 61));
                    case "PastelBento": return new SolidColorBrush(Color.FromArgb(28, 78, 128, 245));
                    case "IrisMist":    return new SolidColorBrush(Color.FromArgb(30, 110, 98, 235));
                    default:            return new SolidColorBrush(Color.FromArgb(IsLight ? (byte)30 : (byte)52, 10, 132, 255));
                }
            }
        }

        public static Brush AccentBorder
        {
            get
            {
                var c = Accent.Color;
                return new SolidColorBrush(Color.FromArgb(128, c.R, c.G, c.B));
            }
        }

        public static Brush AccentText
        {
            get
            {
                switch (NormalizeStyle(CurrentStyle))
                {
                    case "MaterialYou": return new SolidColorBrush(Color.FromRgb(64, 42, 148));
                    case "LiquidGlass": return new SolidColorBrush(Color.FromRgb(252, 214, 210));
                    case "MonoCoral":   return new SolidColorBrush(Color.FromRgb(226, 78, 34));
                    case "PastelBento": return new SolidColorBrush(Color.FromRgb(54, 102, 220));
                    case "IrisMist":    return new SolidColorBrush(Color.FromRgb(86, 74, 212));
                    default:            return IsLight ? AppleBlue : new SolidColorBrush(Color.FromRgb(135, 200, 255));
                }
            }
        }

        public static Brush SidebarBg
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "MonoCoral") return new SolidColorBrush(Color.FromRgb(34, 35, 40));
                return new SolidColorBrush(Color.FromRgb(255, 255, 255));
            }
        }
        public static Brush SidebarText
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "MonoCoral") return new SolidColorBrush(Color.FromRgb(242, 243, 246));
                return TextPrimary;
            }
        }
        public static Brush SidebarSubText
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "MonoCoral") return new SolidColorBrush(Color.FromRgb(155, 160, 172));
                return TextSecondary;
            }
        }
        public static Brush SidebarActiveBg
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "MonoCoral") return new SolidColorBrush(Color.FromRgb(255, 107, 61));
                return AccentSoftBg;
            }
        }
        public static Brush SidebarActiveFg
        {
            get
            {
                if (NormalizeStyle(CurrentStyle) == "MonoCoral") return Brushes.White;
                return AccentText;
            }
        }

        public static readonly SolidColorBrush AppleBlue = new SolidColorBrush(Color.FromRgb(10, 132, 255));
        public static readonly SolidColorBrush AppleGreen = new SolidColorBrush(Color.FromRgb(48, 209, 88));
        public static readonly SolidColorBrush AppleRed = new SolidColorBrush(Color.FromRgb(255, 69, 58));

        public static Border MakeAppleToggle(bool initialState, Action<bool> onChanged)
        {
            bool state = initialState;
            var onBg = (NormalizeStyle(CurrentStyle) == "Dark" || NormalizeStyle(CurrentStyle) == "Light") ? AppleGreen : Accent;
            var offBg = IsLight ? new SolidColorBrush(Color.FromArgb(180, 202, 206, 218)) : new SolidColorBrush(Color.FromArgb(120, 120, 125, 140));
            var track = new Border
            {
                Width = 40, Height = 22, CornerRadius = new CornerRadius(11),
                Background = state ? onBg : offBg,
                Cursor = Cursors.Hand, Padding = new Thickness(2)
            };
            var knob = new Ellipse
            {
                Width = 18, Height = 18,
                Fill = (state && NormalizeStyle(CurrentStyle) == "LiquidGlass") ? new SolidColorBrush(Color.FromRgb(30, 24, 30)) : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = new TranslateTransform(state ? 18 : 0, 0)
            };
            track.Child = knob;
            track.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            track.MouseLeftButtonUp += (s, e) =>
            {
                state = !state;
                track.Background = state ? onBg : offBg;
                knob.Fill = (state && NormalizeStyle(CurrentStyle) == "LiquidGlass") ? new SolidColorBrush(Color.FromRgb(30, 24, 30)) : Brushes.White;
                ((TranslateTransform)knob.RenderTransform).BeginAnimation(
                    TranslateTransform.XProperty,
                    new DoubleAnimation(state ? 18 : 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                onChanged(state);
                e.Handled = true;
            };
            return track;
        }

        public static Border MakeSegmentedControl<T>(Tuple<string, T>[] options, T current, Action<T> onSelect)
        {
            var outer = new Border
            {
                Background = SegTrackBg, CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3), BorderBrush = (NormalizeStyle(CurrentStyle) == "MaterialYou") ? Brushes.Transparent : SubtleLine, BorderThickness = new Thickness(1)
            };
            var grid = new UniformGrid { Rows = 1, Columns = options.Length };
            var pills = new List<Border>();
            var activeBg = Accent;
            var activeFg = AccentFgOnSolid;

            Action<int> highlight = (activeIdx) =>
            {
                for (int i = 0; i < pills.Count; i++)
                {
                    bool active = (i == activeIdx);
                    pills[i].Background = active ? activeBg : Brushes.Transparent;
                    var tb = (TextBlock)pills[i].Child;
                    tb.Foreground = active ? activeFg : TextSecondary;
                    tb.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                }
            };

            int initActive = 0;
            for (int i = 0; i < options.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(options[i].Item2, current)) initActive = i;
                int idx = i;
                var val = options[i].Item2;
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(7.5), Padding = new Thickness(4, 4.5, 4, 4.5), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = options[i].Item1, FontFamily = FontCN, FontSize = 11.2, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                pill.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                pill.MouseLeftButtonUp += (s, e) => { highlight(idx); onSelect(val); e.Handled = true; };
                pills.Add(pill);
                grid.Children.Add(pill);
            }
            highlight(initActive);
            outer.Child = grid;
            return outer;
        }

        public static FrameworkElement MakeThemeSwatchRow(string currentStyle, Action<string> onSelect)
        {
            string norm = NormalizeStyle(currentStyle);
            // (styleKey, label, topHalf, bottomLeft, bottomRight) — Chrome Settings 3-wedge swatch!
            var items = new[]
            {
                Tuple.Create("MaterialYou", "谷歌紫", Color.FromRgb(229, 220, 252), Color.FromRgb(102, 74, 212), Color.FromRgb(176, 156, 232)),
                Tuple.Create("LiquidGlass", "琉璃暗", Color.FromRgb(42, 46, 74),    Color.FromRgb(236, 188, 186), Color.FromRgb(118, 128, 225)),
                Tuple.Create("MonoCoral",   "黑白橙", Color.FromRgb(242, 243, 246), Color.FromRgb(34, 35, 40),    Color.FromRgb(255, 107, 61)),
                Tuple.Create("PastelBento", "奶油盒", Color.FromRgb(252, 244, 226), Color.FromRgb(78, 128, 245),  Color.FromRgb(150, 220, 184)),
                Tuple.Create("IrisMist",    "雾紫光", Color.FromRgb(242, 224, 236), Color.FromRgb(110, 98, 235),  Color.FromRgb(186, 218, 255)),
                Tuple.Create("Dark",        "深色",   Color.FromRgb(56, 62, 76),    Color.FromRgb(20, 22, 28),    Color.FromRgb(10, 132, 255)),
                Tuple.Create("Light",       "浅色",   Color.FromRgb(238, 242, 250), Color.FromRgb(10, 132, 255),  Color.FromRgb(196, 206, 226))
            };

            var row = new UniformGrid { Rows = 1, Columns = items.Length };
            foreach (var it in items)
            {
                string key = it.Item1;
                string tip = it.Item2;
                bool active = string.Equals(norm, key, StringComparison.OrdinalIgnoreCase);

                var card = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Background = active ? AccentSoftBg : (IsLight ? new SolidColorBrush(Color.FromArgb(14, 40, 44, 68)) : new SolidColorBrush(Color.FromArgb(24, 255, 255, 255))),
                    BorderBrush = active ? Accent : Brushes.Transparent,
                    BorderThickness = new Thickness(1.4),
                    Padding = new Thickness(2, 5, 2, 4),
                    Margin = new Thickness(2, 0, 2, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = tip
                };

                var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                var circleHost = new Grid { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Center };

                // 3-wedge Chrome palette circle via clipped Geometry
                var wheel = new Grid { Width = 26, Height = 26, Clip = new EllipseGeometry(new Point(13, 13), 13, 13) };
                wheel.Children.Add(new Rectangle { Width = 26, Height = 13, VerticalAlignment = VerticalAlignment.Top, Fill = new SolidColorBrush(it.Item3) });
                wheel.Children.Add(new Rectangle { Width = 13, Height = 13, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Fill = new SolidColorBrush(it.Item4) });
                wheel.Children.Add(new Rectangle { Width = 13, Height = 13, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Fill = new SolidColorBrush(it.Item5) });
                circleHost.Children.Add(wheel);

                if (active)
                {
                    var badge = new Border
                    {
                        Width = 12, Height = 12, CornerRadius = new CornerRadius(6),
                        Background = Accent, BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, -2, -2, 0),
                        Child = new TextBlock { Text = "✓", FontSize = 7.2, FontWeight = FontWeights.Bold, Foreground = AccentFgOnSolid, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -0.5, 0, 0) }
                    };
                    circleHost.Children.Add(badge);
                }

                sp.Children.Add(circleHost);
                sp.Children.Add(new TextBlock
                {
                    Text = tip, FontFamily = FontCN, FontSize = 9.0,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = active ? AccentText : TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0)
                });
                card.Child = sp;

                card.MouseEnter += (s, e) => { if (!active) card.Background = HoverBg; };
                card.MouseLeave += (s, e) => { if (!active) card.Background = IsLight ? new SolidColorBrush(Color.FromArgb(14, 40, 44, 68)) : new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)); };
                card.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                card.MouseLeftButtonUp += (s, e) => { onSelect(key); e.Handled = true; };
                row.Children.Add(card);
            }
            return row;
        }

        public static Border MakeActionRow(string iconGlyph, string label, string shortcut, Action onClick, bool danger = false, bool accent = false)
        {
            var row = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7.5, 10, 7.5), Margin = new Thickness(0, 1.5, 0, 1.5),
                Background = accent ? AccentSoftBg : Brushes.Transparent, Cursor = Cursors.Hand
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var ic = new TextBlock
            {
                Text = iconGlyph, FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI Emoji, Noto Sans SC, Microsoft YaHei UI"), FontSize = 13,
                Foreground = danger ? AppleRed : (accent ? AccentText : TextPrimary), VerticalAlignment = VerticalAlignment.Center
            };
            var txt = new TextBlock
            {
                Text = label, FontFamily = FontCN, FontSize = 12.4,
                FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = danger ? AppleRed : TextPrimary, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(ic, 0); Grid.SetColumn(txt, 1);
            g.Children.Add(ic); g.Children.Add(txt);

            if (!string.IsNullOrEmpty(shortcut))
            {
                var sc = new Border
                {
                    Background = IsLight ? new SolidColorBrush(Color.FromArgb(20, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(44, 255, 255, 255)),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1.5, 6, 1.5), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = shortcut, FontFamily = FontCN, FontSize = 10.2, Foreground = TextSecondary }
                };
                Grid.SetColumn(sc, 2);
                g.Children.Add(sc);
            }

            row.Child = g;
            var normalBg = row.Background;
            row.MouseEnter += (s, e) => row.Background = danger ? new SolidColorBrush(Color.FromArgb(38, 255, 69, 58)) : HoverBg;
            row.MouseLeave += (s, e) => row.Background = normalBg;
            row.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
            row.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            return row;
        }
    }
}
