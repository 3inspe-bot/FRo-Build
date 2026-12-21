// FRo Toolbox, by F4RIS: theme and the small controls every page uses.
// Same look as FRo Wizard (dark, cyan accent, Inter with a Segoe UI fallback).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FRoToolbox
{
    static class Ui
    {
        public static readonly FontFamily AppFont = BuildFont();
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        static FontFamily BuildFont()
        {
            try
            {
                string dir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
                return new FontFamily(new Uri(dir + Path.DirectorySeparatorChar), "./#Inter, Segoe UI Variable Text, Segoe UI");
            }
            catch (Exception) { return new FontFamily("Segoe UI"); }
        }

        public static readonly Brush Bg        = B("#0E0E10");
        public static readonly Brush Rail      = B("#141417");
        public static readonly Brush CardBg    = B("#1C1C20");
        public static readonly Brush CardHover = B("#26262C");
        public static readonly Brush Field     = B("#121215");
        public static readonly Brush Line      = B("#2A2A31");
        public static readonly Brush Text1     = B("#ECECEC");
        public static readonly Brush Text2     = B("#9A9AA2");
        public static readonly Brush Text3     = B("#6A6A72");
        public static readonly Brush Accent    = B("#4CC2FF");
        public static readonly Brush AccentHi  = B("#6FD0FF");
        public static readonly Brush AccentDim = B("#1E3A47");
        public static readonly Brush Good      = B("#6CCB5F");
        public static readonly Brush Bad       = B("#FF6E6E");
        public static readonly Brush BadDim    = B("#3A1E22");
        public static readonly Brush Warn      = B("#F2C14E");
        public static readonly Brush WarnBg    = B("#241F14");
        public static readonly Brush Black     = Brushes.Black;

        public static SolidColorBrush B(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        // A thin dark scrollbar for the whole app. If the style can't be read, WPF's default stays.
        public static void InstallStyles(Application app)
        {
            const string xaml =
                "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
                " <Style TargetType=\"{x:Type ScrollBar}\">" +
                "  <Setter Property=\"Width\" Value=\"10\"/>" +
                "  <Setter Property=\"MinWidth\" Value=\"10\"/>" +
                "  <Setter Property=\"Background\" Value=\"Transparent\"/>" +
                "  <Setter Property=\"Template\"><Setter.Value>" +
                "   <ControlTemplate TargetType=\"{x:Type ScrollBar}\">" +
                "    <Track x:Name=\"PART_Track\" IsDirectionReversed=\"True\" Width=\"10\">" +
                "     <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\">" +
                "      <Border CornerRadius=\"4\" Background=\"#3A3A42\" Margin=\"2,2,2,2\"/>" +
                "     </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "    </Track>" +
                "   </ControlTemplate>" +
                "  </Setter.Value></Setter>" +
                " </Style>" +
                "</ResourceDictionary>";
            try { app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(xaml)); }
            catch (Exception) { }
        }

        public static TextBlock T(string text, double size, FontWeight weight, Brush fg, bool wrap = false)
        {
            return new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                FontWeight = weight,
                Foreground = fg,
                FontFamily = AppFont,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
            };
        }

        public static TextBlock Icon(string glyph, double size, Brush fg)
        {
            return new TextBlock
            {
                Text = glyph,
                FontFamily = Icons,
                FontSize = size,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
        }

        public static Border Card(UIElement child, Thickness padding)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = CardBg,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                Padding = padding,
                Child = child
            };
        }

        public static Border Clickable(UIElement content, Brush normal, Brush hover, double radius, Action onClick)
        {
            var b = new Border { CornerRadius = new CornerRadius(radius), Background = normal, Child = content, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Background = hover; };
            b.MouseLeave += delegate { b.Background = normal; };
            if (onClick != null) b.MouseLeftButtonUp += delegate (object o, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return b;
        }

        static Border MakeButton(string text, Brush bg, Brush hover, Brush fg, Brush border, double height, Action onClick)
        {
            var label = T(text, 12, FontWeights.SemiBold, fg);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(border == null ? 0 : 1),
                Height = height,
                Padding = new Thickness(14, 0, 14, 0),
                Child = label,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.MouseEnter += delegate { if (b.IsEnabled) b.Background = hover; };
            b.MouseLeave += delegate { b.Background = bg; };
            b.MouseLeftButtonUp += delegate { if (b.IsEnabled && onClick != null) onClick(); };
            b.IsEnabledChanged += delegate { b.Opacity = b.IsEnabled ? 1 : 0.45; };
            return b;
        }

        public static Border PrimaryButton(string text, Action onClick)
        {
            return MakeButton(text, Accent, AccentHi, Black, null, 34, onClick);
        }

        public static Border GhostButton(string text, Action onClick)
        {
            return MakeButton(text, CardBg, CardHover, Text1, Line, 34, onClick);
        }

        public static Border SmallButton(string text, Action onClick)
        {
            return MakeButton(text, CardBg, CardHover, Text1, Line, 28, onClick);
        }

        public static Border DangerButton(string text, Action onClick)
        {
            return MakeButton(text, BadDim, B("#4A242A"), Bad, B("#5A2A30"), 28, onClick);
        }

        public static Border Badge(string text, Brush fg, Brush bg)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = bg,
                Padding = new Thickness(7, 2, 7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = T(text, 10.5, FontWeights.SemiBold, fg)
            };
        }

        public static TextBox SearchBox(string placeholder, Action<string> onChange, out Grid host)
        {
            host = new Grid { Height = 34 };
            var frame = new Border { CornerRadius = new CornerRadius(7), Background = Field, BorderBrush = Line, BorderThickness = new Thickness(1) };
            host.Children.Add(frame);
            var icon = Icon("\uE721", 12, Text3);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.Margin = new Thickness(12, 0, 0, 0);
            host.Children.Add(icon);
            var hint = T(placeholder, 12, FontWeights.Normal, Text3);
            hint.VerticalAlignment = VerticalAlignment.Center;
            hint.Margin = new Thickness(34, 0, 0, 0);
            hint.IsHitTestVisible = false;
            host.Children.Add(hint);
            var box = new TextBox
            {
                Background = Brushes.Transparent,
                Foreground = Text1,
                CaretBrush = Text1,
                BorderThickness = new Thickness(0),
                FontFamily = AppFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(30, 0, 8, 0)
            };
            box.TextChanged += delegate
            {
                hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (onChange != null) onChange(box.Text.Trim());
            };
            host.Children.Add(box);
            return box;
        }

        public static TextBox NumberBox(string text, double width)
        {
            return new TextBox
            {
                Text = text,
                Width = width,
                Height = 28,
                Background = Field,
                Foreground = Text1,
                CaretBrush = Text1,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                FontFamily = AppFont,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
        }

        public static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer
            {
                Content = content,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false
            };
        }

        public static Grid Columns(params GridLength[] widths)
        {
            var g = new Grid();
            foreach (var w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            return g;
        }

        public static GridLength Star { get { return new GridLength(1, GridUnitType.Star); } }
        public static GridLength Auto { get { return GridLength.Auto; } }
        public static GridLength Px(double v) { return new GridLength(v); }

        public static T Put<T>(T e, int column) where T : UIElement
        {
            Grid.SetColumn(e, column);
            return e;
        }

        public static DropShadowEffect Shadow(double blur, double opacity)
        {
            return new DropShadowEffect { Color = Colors.Black, BlurRadius = blur, ShadowDepth = 0, Opacity = opacity };
        }

        // A small dark Yes/No dialog in the FRo look.
        public static bool Confirm(Window owner, string title, string text, string yes, bool danger)
        {
            var w = new Window
            {
                Owner = owner,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.Height,
                Width = 420,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false
            };
            bool result = false;
            var stack = new StackPanel { Margin = new Thickness(22) };
            stack.Children.Add(T(title, 15, FontWeights.SemiBold, Text1));
            var body = T(text, 12.5, FontWeights.Normal, Text2, true);
            body.Margin = new Thickness(0, 10, 0, 18);
            stack.Children.Add(body);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = GhostButton("Cancel", delegate { w.Close(); });
            cancel.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(cancel);
            Border ok = danger
                ? MakeButton(yes, Bad, B("#FF8A8A"), Black, null, 34, delegate { result = true; w.Close(); })
                : PrimaryButton(yes, delegate { result = true; w.Close(); });
            row.Children.Add(ok);
            stack.Children.Add(row);
            w.Content = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = CardBg,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                Effect = Shadow(24, 0.6),
                Child = stack
            };
            w.KeyDown += delegate (object s, KeyEventArgs e) { if (e.Key == Key.Escape) w.Close(); };
            w.ShowDialog();
            return result;
        }
    }

    // An on/off switch.
    class Toggle : Border
    {
        readonly Border knob;
        bool on;
        public event Action<bool> Changed;

        public Toggle(bool initial)
        {
            Width = 40; Height = 22;
            CornerRadius = new CornerRadius(11);
            BorderThickness = new Thickness(1);
            Cursor = Cursors.Hand;
            VerticalAlignment = VerticalAlignment.Center;
            knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), VerticalAlignment = VerticalAlignment.Center };
            Child = knob;
            On = initial;
            MouseLeftButtonUp += delegate
            {
                if (!IsEnabled) return;
                On = !on;
                if (Changed != null) Changed(on);
            };
            IsEnabledChanged += delegate { Opacity = IsEnabled ? 1 : 0.4; };
        }

        public bool On
        {
            get { return on; }
            set
            {
                on = value;
                Background = on ? Ui.Accent : Ui.Field;
                BorderBrush = on ? Ui.Accent : Ui.Text3;
                knob.Background = on ? Ui.Black : Ui.Text2;
                knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                knob.Margin = new Thickness(on ? 0 : 3, 0, on ? 3 : 0, 0);
            }
        }
    }

    // A row of choices where one is picked (like a small tab bar).
    class Segmented : Border
    {
        readonly List<Border> items = new List<Border>();
        int selected;
        public event Action<int> Picked;

        public Segmented(string[] labels, int initial)
        {
            CornerRadius = new CornerRadius(7);
            Background = Ui.Field;
            BorderBrush = Ui.Line;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(2);
            VerticalAlignment = VerticalAlignment.Center;
            HorizontalAlignment = HorizontalAlignment.Left;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var item = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(11, 4, 11, 5),
                    Cursor = Cursors.Hand,
                    Child = Ui.T(labels[i], 11.5, FontWeights.SemiBold, Ui.Text2)
                };
                item.MouseLeftButtonUp += delegate
                {
                    if (!IsEnabled || idx == selected) return;
                    Selected = idx;
                    if (Picked != null) Picked(idx);
                };
                items.Add(item);
                row.Children.Add(item);
            }
            Child = row;
            Selected = initial;
            IsEnabledChanged += delegate { Opacity = IsEnabled ? 1 : 0.4; };
        }

        public int Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                for (int i = 0; i < items.Count; i++)
                {
                    bool on = i == selected;
                    items[i].Background = on ? Ui.AccentDim : Brushes.Transparent;
                    ((TextBlock)items[i].Child).Foreground = on ? Ui.Accent : Ui.Text2;
                }
            }
        }
    }
}
