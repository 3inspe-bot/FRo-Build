// Small WPF helpers and the FRo Wizard theme. Keeps WizardWindow.cs readable.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FRo
{
    static class Ui
    {
        // AME Wizard uses the Inter typeface; we ship it next to the exe (OFL) and fall back to
        // Windows' own modern UI font if it is not there. Learned from the design, not copied.
        public static readonly FontFamily AppFont = BuildFont();
        static FontFamily BuildFont()
        {
            try
            {
                string dir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
                return new FontFamily(new Uri(dir + Path.DirectorySeparatorChar), "./#Inter, Segoe UI Variable Text, Segoe UI");
            }
            catch (Exception) { return new FontFamily("Segoe UI"); }
        }
        // Palette — dark, with a cyan accent (the FRo accent, as in FRo Update).
        public static readonly Brush Bg        = B("#0E0E10");
        public static readonly Brush Rail      = B("#141417");
        public static readonly Brush Card      = B("#1C1C20");
        public static readonly Brush CardHover = B("#26262C");
        public static readonly Brush Line      = B("#2A2A31");
        public static readonly Brush Text1     = B("#ECECEC");
        public static readonly Brush Text2     = B("#9A9AA2");
        public static readonly Brush Text3     = B("#6A6A72");
        public static readonly Brush Accent    = B("#4CC2FF");
        public static readonly Brush AccentDim = B("#1E3A47");
        public static readonly Brush Good      = B("#6CCB5F");
        public static readonly Brush Bad       = B("#FF6E6E");
        public static readonly Brush WarnBg    = B("#241A1A");
        public static readonly Brush WarnLine  = B("#6E3A3A");
        public static readonly Brush Black     = Brushes.Black;

        public static SolidColorBrush B(string hex)
        {
            return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
        }

        public static TextBlock T(string text, double size, FontWeight weight, Brush fg, bool wrap = false)
        {
            var t = new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                FontWeight = weight,
                Foreground = fg,
                FontFamily = AppFont,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap
            };
            return t;
        }

        public static Border Round(double radius, Brush bg)
        {
            return new Border { CornerRadius = new CornerRadius(radius), Background = bg };
        }

        // A clickable card/button: a rounded border that lights up on hover and runs onClick.
        public static Border Clickable(UIElement content, Brush normal, Brush hover, double radius, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(radius),
                Background = normal,
                Child = content,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = normal; };
            if (onClick != null)
                b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        // Primary (accent) button.
        public static Border PrimaryButton(string text, Action onClick)
        {
            var label = T(text, 12.5, FontWeights.SemiBold, Black);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = Accent,
                Height = 38,
                MinWidth = 120,
                Padding = new Thickness(18, 0, 18, 0),
                Child = label,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += delegate { b.Background = B("#6FD0FF"); };
            b.MouseLeave += delegate { b.Background = Accent; };
            if (onClick != null) b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        // Ghost (outline) button.
        public static Border GhostButton(string text, Action onClick)
        {
            var label = T(text, 12.5, FontWeights.SemiBold, Text1);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = Card,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                Height = 38,
                MinWidth = 104,
                Padding = new Thickness(16, 0, 16, 0),
                Child = label,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += delegate { b.Background = CardHover; };
            b.MouseLeave += delegate { b.Background = Card; };
            if (onClick != null) b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        public static DropShadowEffect Shadow(double blur, double opacity)
        {
            return new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = blur,
                ShadowDepth = 0,
                Opacity = opacity
            };
        }
    }
}
