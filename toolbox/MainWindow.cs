// FRo Toolbox, by F4RIS: the window. Borderless and rounded, a page rail on the left.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FRoToolbox
{
    class MainWindow : Window
    {
        readonly List<ToolPage> pages = new List<ToolPage>();
        readonly List<Border> navItems = new List<Border>();
        readonly Grid content = new Grid();
        TextBlock pageTitle, pageSub, statusText;
        Border restartBar;
        TextBlock restartText;
        int current = -1;

        public MainWindow()
        {
            Title = "FRo Toolbox";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            Width = 1100; Height = 720;
            MinWidth = 900; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Ui.AppFont;

            pages.Add(new HomePage());
            pages.Add(new StartupPage());
            pages.Add(new AppsPage());
            pages.Add(new FeaturesPage());
            pages.Add(new PerformancePage());
            pages.Add(new PowerPage());
            foreach (var p in pages) p.Host = this;

            var frame = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Ui.Bg,
                BorderBrush = Ui.Line,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(10),
                Effect = Ui.Shadow(22, 0.55)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.SizeChanged += delegate { grid.Clip = new RectangleGeometry(new Rect(0, 0, grid.ActualWidth, grid.ActualHeight), 11, 11); };

            grid.Children.Add(BuildTitleBar());

            var body = Ui.Columns(Ui.Px(220), Ui.Star);
            Grid.SetRow(body, 1);
            body.Children.Add(BuildRail());
            body.Children.Add(Ui.Put(BuildContentArea(), 1));
            grid.Children.Add(body);

            var status = BuildStatusBar();
            Grid.SetRow(status, 2);
            grid.Children.Add(status);

            frame.Child = grid;
            Content = frame;

            Loaded += delegate { Show(0); };
        }

        UIElement BuildTitleBar()
        {
            var bar = new Grid { Background = Brushes.Transparent };
            bar.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) { ToggleMax(); return; }
                if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (Exception) { }
            };
            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = Ui.Accent, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center });
            left.Children.Add(Ui.T("FRo Toolbox", 12.5, FontWeights.SemiBold, Ui.Text1));
            var by = Ui.T("  by F4RIS", 12, FontWeights.Normal, Ui.Text3);
            left.Children.Add(by);
            bar.Children.Add(left);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            btns.Children.Add(WinButton("\uE921", delegate { WindowState = WindowState.Minimized; }, false));
            btns.Children.Add(WinButton("\uE922", ToggleMax, false));
            btns.Children.Add(WinButton("\uE8BB", Close, true));
            bar.Children.Add(btns);
            return bar;
        }

        void ToggleMax()
        {
            if (WindowState == WindowState.Maximized) { WindowState = WindowState.Normal; return; }
            // A borderless window would cover the taskbar: keep it inside the work area.
            MaxHeight = SystemParameters.WorkArea.Height + 20;
            WindowState = WindowState.Maximized;
        }

        Border WinButton(string glyph, Action onClick, bool danger)
        {
            var t = Ui.Icon(glyph, 10, Ui.Text2);
            var b = new Border { Width = 34, Height = 28, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Child = t, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Background = danger ? Ui.B("#C42B1C") : Ui.CardHover; t.Foreground = Ui.Text1; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; t.Foreground = Ui.Text2; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        UIElement BuildRail()
        {
            var rail = new Border { Background = Ui.Rail, BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 1, 1, 0) };
            var dock = new DockPanel { LastChildFill = false };
            var stack = new StackPanel { Margin = new Thickness(10, 14, 10, 0) };
            for (int i = 0; i < pages.Count; i++)
            {
                int idx = i;
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var icon = Ui.Icon(pages[i].Glyph, 15, Ui.Text2);
                icon.Width = 20;
                icon.Margin = new Thickness(0, 0, 12, 0);
                row.Children.Add(icon);
                row.Children.Add(Ui.T(pages[i].Title, 13, FontWeights.Medium, Ui.Text2));
                var item = new Border { Height = 40, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 4), Child = row, Cursor = Cursors.Hand, Background = Brushes.Transparent };
                item.MouseEnter += delegate { if (idx != current) item.Background = Ui.CardBg; };
                item.MouseLeave += delegate { if (idx != current) item.Background = Brushes.Transparent; };
                item.MouseLeftButtonUp += delegate { Show(idx); };
                navItems.Add(item);
                stack.Children.Add(item);
            }
            DockPanel.SetDock(stack, Dock.Top);
            dock.Children.Add(stack);

            var foot = Ui.T("FRo Toolbox " + Program.Version, 11, FontWeights.Normal, Ui.Text3);
            foot.Margin = new Thickness(22, 0, 0, 14);
            DockPanel.SetDock(foot, Dock.Bottom);
            dock.Children.Add(foot);
            rail.Child = dock;
            return rail;
        }

        UIElement BuildContentArea()
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 0) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var head = new StackPanel { Margin = new Thickness(30, 22, 30, 14) };
            pageTitle = Ui.T("", 22, FontWeights.SemiBold, Ui.Text1);
            pageSub = Ui.T("", 12.5, FontWeights.Normal, Ui.Text2, true);
            pageSub.Margin = new Thickness(0, 4, 0, 0);
            head.Children.Add(pageTitle);
            head.Children.Add(pageSub);
            g.Children.Add(head);

            restartText = Ui.T("", 12, FontWeights.Medium, Ui.Warn);
            restartText.VerticalAlignment = VerticalAlignment.Center;
            var rgrid = Ui.Columns(Ui.Auto, Ui.Star, Ui.Auto);
            var wi = Ui.Icon("\uE7BA", 14, Ui.Warn);
            wi.Margin = new Thickness(0, 0, 10, 0);
            rgrid.Children.Add(wi);
            rgrid.Children.Add(Ui.Put(restartText, 1));
            rgrid.Children.Add(Ui.Put(Ui.SmallButton("Restart now", RestartPc), 2));
            restartBar = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Ui.WarnBg,
                BorderBrush = Ui.B("#4A3E1E"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 8, 8, 8),
                Margin = new Thickness(30, 0, 30, 12),
                Child = rgrid,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(restartBar, 1);
            g.Children.Add(restartBar);

            Grid.SetRow(content, 2);
            g.Children.Add(content);
            return g;
        }

        UIElement BuildStatusBar()
        {
            statusText = Ui.T("Ready", 11.5, FontWeights.Normal, Ui.Text3);
            statusText.VerticalAlignment = VerticalAlignment.Center;
            return new Border
            {
                Height = 30,
                Background = Ui.Rail,
                BorderBrush = Ui.Line,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 0, 24, 0),
                Child = statusText
            };
        }

        void Show(int idx)
        {
            if (idx == current) return;
            current = idx;
            for (int i = 0; i < navItems.Count; i++)
            {
                bool on = i == idx;
                navItems[i].Background = on ? Ui.CardBg : Brushes.Transparent;
                var row = (StackPanel)navItems[i].Child;
                ((TextBlock)row.Children[0]).Foreground = on ? Ui.Accent : Ui.Text2;
                ((TextBlock)row.Children[1]).Foreground = on ? Ui.Text1 : Ui.Text2;
            }
            var page = pages[idx];
            pageTitle.Text = page.Title;
            pageSub.Text = page.Subtitle;
            content.Children.Clear();
            content.Children.Add(page.View);
            page.Shown();
        }

        public void Status(string text)
        {
            statusText.Foreground = Ui.Text3;
            statusText.Text = text;
        }

        public void Error(string text)
        {
            statusText.Foreground = Ui.Bad;
            statusText.Text = text;
        }

        // Shows the "restart to apply" strip; it stays until FRo Toolbox is closed.
        public void NeedRestart(string why)
        {
            restartText.Text = why;
            restartBar.Visibility = Visibility.Visible;
        }

        void RestartPc()
        {
            if (!Ui.Confirm(this, "Restart Windows?", "Save your work first. Windows restarts right away.", "Restart", false)) return;
            try { Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false }); }
            catch (Exception e) { Error("Could not restart: " + e.Message); }
        }
    }
}
