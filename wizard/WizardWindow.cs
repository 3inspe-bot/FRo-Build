// FRo Wizard — the window. A borderless, dark, step-by-step wizard on the AME Wizard Core.
// Pure WPF built in code (no XAML). See FRo-Wizard.cs for what the program does.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FRo
{
    class WizardWindow : Window
    {
        // ---- model & state ----
        Book book;
        string folder;                 // extracted playbook folder
        Process core;
        bool busy;

        readonly Dictionary<string, Opt> optByName = new Dictionary<string, Opt>();
        readonly Dictionary<string, Page> pageByOpt = new Dictionary<string, Page>();
        readonly Dictionary<Page, string> radioChoice = new Dictionary<Page, string>();

        enum Stage { Landing, Overview, PageView, Confirm, Install }
        Stage stage = Stage.Landing;
        int pageIdx = -1;

        // ---- chrome references ----
        TextBlock headerTitle, headerSub;
        Border bodyHost;               // its Child is swapped per screen
        Grid footerHost;
        readonly List<Border> railDots = new List<Border>();
        readonly List<TextBlock> railLabels = new List<TextBlock>();

        public WizardWindow(string openPath)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 980; Height = 664;
            Title = "FRo Wizard";
            AllowDrop = true;
            Drop += OnDrop;

            Content = BuildChrome();
            GoLanding();

            if (!string.IsNullOrEmpty(openPath) && File.Exists(openPath))
                Loaded += delegate { LoadPlaybook(openPath); };
        }

        // ---------------------------------------------------------------- chrome

        UIElement BuildChrome()
        {
            var root = new Border
            {
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(12),
                Background = Ui.Bg,
                BorderBrush = Ui.Line,
                BorderThickness = new Thickness(1),
                Effect = Ui.Shadow(24, 0.55)
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });   // title bar
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            grid.Children.Add(BuildTitleBar());

            var bodyCols = new Grid { Margin = new Thickness(0) };
            Grid.SetRow(bodyCols, 1);
            bodyCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            bodyCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bodyCols.Children.Add(BuildRail());
            bodyCols.Children.Add(BuildMain());
            grid.Children.Add(bodyCols);

            // clip the inner content to the window's rounded corners (Border doesn't clip children)
            root.Child = grid;
            grid.SizeChanged += delegate { grid.Clip = new RectangleGeometry(new Rect(0, 0, grid.ActualWidth, grid.ActualHeight), 11, 11); };
            return root;
        }

        UIElement BuildTitleBar()
        {
            var bar = new Grid { Background = Brushes.Transparent };
            bar.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            { if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch (Exception) { } };

            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            var dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = Ui.Accent, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(dot);
            left.Children.Add(Ui.T("FRo Wizard", 11.5, FontWeights.SemiBold, Ui.Text2));
            bar.Children.Add(left);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            btns.Children.Add(WinButton("\uE921", delegate { WindowState = WindowState.Minimized; }, false)); // min
            btns.Children.Add(WinButton("\uE8BB", delegate { TryClose(); }, true));                            // close
            bar.Children.Add(btns);
            return bar;
        }

        Border WinButton(string glyph, Action onClick, bool danger)
        {
            var t = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, Foreground = Ui.Text2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Width = 34, Height = 28, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Child = t, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { b.Background = danger ? Ui.B("#C33") : Ui.CardHover; if (danger) t.Foreground = Ui.Text1; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; t.Foreground = Ui.Text2; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        UIElement BuildRail()
        {
            var rail = new Border { Background = Ui.Rail, BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
            var sp = new StackPanel { Margin = new Thickness(24, 10, 20, 20) };

            sp.Children.Add(Ui.T("FRo", 30, FontWeights.Bold, Ui.Text1));
            var w2 = Ui.T("WIZARD", 12, FontWeights.SemiBold, Ui.Accent); w2.Margin = new Thickness(2, -4, 0, 0);
            sp.Children.Add(w2);
            var by = Ui.T("by F4RIS", 11, FontWeights.Normal, Ui.Text3); by.Margin = new Thickness(2, 6, 0, 0);
            sp.Children.Add(by);

            var steps = new StackPanel { Margin = new Thickness(0, 34, 0, 0) };
            string[] names = { "Playbook", "Options", "Confirm", "Install" };
            for (int i = 0; i < names.Length; i++)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
                var num = Ui.T((i + 1).ToString(), 11, FontWeights.SemiBold, Ui.Text2);
                num.HorizontalAlignment = HorizontalAlignment.Center; num.VerticalAlignment = VerticalAlignment.Center;
                var dot = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Ui.Card, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Child = num, Margin = new Thickness(0, 0, 12, 0) };
                var lbl = Ui.T(names[i], 13, FontWeights.Normal, Ui.Text2); lbl.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(dot); row.Children.Add(lbl);
                railDots.Add(dot); railLabels.Add(lbl);
                steps.Children.Add(row);
            }
            sp.Children.Add(steps);

            var spacer = new Border { Height = 10 };
            sp.Children.Add(spacer);

            var credit = Ui.T(Config.CoreCredit, 9.5, FontWeights.Normal, Ui.Text3, true);
            credit.Margin = new Thickness(0, 120, 0, 0);
            sp.Children.Add(credit);

            rail.Child = sp;
            return rail;
        }

        UIElement BuildMain()
        {
            var dock = new DockPanel { LastChildFill = true };
            Grid.SetColumn(dock, 1);

            // header
            var header = new StackPanel { Margin = new Thickness(36, 26, 36, 0) };
            DockPanel.SetDock(header, Dock.Top);
            headerTitle = Ui.T("", 23, FontWeights.SemiBold, Ui.Text1);
            headerSub = Ui.T("", 12.5, FontWeights.Normal, Ui.Text2, true);
            headerSub.Margin = new Thickness(0, 4, 0, 0);
            header.Children.Add(headerTitle);
            header.Children.Add(headerSub);
            var hr = new Border { Height = 1, Background = Ui.Line, Margin = new Thickness(36, 18, 36, 0) };
            DockPanel.SetDock(hr, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(hr);

            // footer
            footerHost = new Grid { Margin = new Thickness(36, 14, 36, 22), Height = 44 };
            DockPanel.SetDock(footerHost, Dock.Bottom);
            dock.Children.Add(footerHost);

            // body (scrollable, swapped per screen)
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(36, 18, 30, 6), Padding = new Thickness(0, 0, 6, 0) };
            bodyHost = new Border { Background = Brushes.Transparent };
            scroll.Content = bodyHost;
            dock.Children.Add(scroll);
            return dock;
        }

        // ---------------------------------------------------------------- screen swap

        void SetScreen(string title, string sub, UIElement content, UIElement[] footer)
        {
            headerTitle.Text = title ?? "";
            headerSub.Text = sub ?? "";
            bodyHost.Child = content;
            bodyHost.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));

            footerHost.Children.Clear();
            footerHost.ColumnDefinitions.Clear();
            if (footer != null)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                foreach (var f in footer) { if (f is FrameworkElement) ((FrameworkElement)f).Margin = new Thickness(10, 0, 0, 0); row.Children.Add(f); }
                footerHost.Children.Add(row);
            }
            UpdateRail();
        }

        void UpdateRail()
        {
            int active = stage == Stage.Landing || stage == Stage.Overview ? 0
                       : stage == Stage.PageView ? 1
                       : stage == Stage.Confirm ? 2 : 3;
            for (int i = 0; i < railDots.Count; i++)
            {
                bool isActive = i == active;
                bool isDone = i < active;
                railDots[i].Background = isActive ? Ui.Accent : (isDone ? Ui.AccentDim : Ui.Card);
                railDots[i].BorderBrush = isActive ? Ui.Accent : Ui.Line;
                var num = (TextBlock)railDots[i].Child;
                if (isDone) { num.Text = "\u2713"; num.FontFamily = new FontFamily("Segoe UI"); num.Foreground = Ui.Accent; }
                else { num.Text = (i + 1).ToString(); num.Foreground = isActive ? Ui.Black : Ui.Text2; }
                railLabels[i].Foreground = isActive ? Ui.Text1 : (isDone ? Ui.Text2 : Ui.Text3);
                railLabels[i].FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        // ---------------------------------------------------------------- Landing

        void GoLanding()
        {
            stage = Stage.Landing;
            var panel = new StackPanel();

            var drop = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = Ui.Card,
                BorderBrush = Ui.Line,
                BorderThickness = new Thickness(1),
                Height = 240,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var inner = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var icon = Ui.T("\uE8E5", 40, FontWeights.Normal, Ui.Accent); icon.FontFamily = new FontFamily("Segoe MDL2 Assets"); icon.HorizontalAlignment = HorizontalAlignment.Center;
            inner.Children.Add(icon);
            var l1 = Ui.T("Drop an FRo playbook here", 15, FontWeights.SemiBold, Ui.Text1); l1.HorizontalAlignment = HorizontalAlignment.Center; l1.Margin = new Thickness(0, 14, 0, 0);
            inner.Children.Add(l1);
            var l2 = Ui.T("a .apbx file — or browse for it", 12, FontWeights.Normal, Ui.Text2); l2.HorizontalAlignment = HorizontalAlignment.Center; l2.Margin = new Thickness(0, 4, 0, 16);
            inner.Children.Add(l2);
            var browse = Ui.PrimaryButton("Browse…", OpenPlaybook); browse.HorizontalAlignment = HorizontalAlignment.Center;
            inner.Children.Add(browse);
            drop.Child = inner;
            panel.Children.Add(drop);

            SetScreen("Run a playbook", "Open an FRo playbook to set up Windows and install the FRo apps.", panel, null);
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            if (busy) return;
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0) LoadPlaybook(files[0]);
            }
        }

        void OpenPlaybook()
        {
            var d = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Open an FRo playbook",
                Filter = "FRo playbook (*.apbx)|*.apbx|All files (*.*)|*.*"
            };
            if (d.ShowDialog(this) == true) LoadPlaybook(d.FileName);
        }

        // ---------------------------------------------------------------- load & parse

        void LoadPlaybook(string apbx)
        {
            try
            {
                CleanUp();
                folder = Path.Combine(Path.GetTempPath(), "FRo-Wizard", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                Extract(apbx, folder);

                string conf = Path.Combine(folder, "playbook.conf");
                if (!File.Exists(conf)) throw new Exception("playbook.conf was not found. Is this an FRo playbook?");
                book = PlaybookReader.Read(conf);

                optByName.Clear(); pageByOpt.Clear(); radioChoice.Clear();
                foreach (var p in book.Pages)
                {
                    foreach (var o in p.Options)
                        if (!string.IsNullOrEmpty(o.Name)) { optByName[o.Name] = o; pageByOpt[o.Name] = p; }
                    if (p.Kind != "Checkbox")
                        radioChoice[p] = p.DefaultOption ?? (p.Options.Count > 0 ? p.Options[0].Name : null);
                }
                GoOverview();
            }
            catch (Exception e)
            {
                MessageBox.Show(this, e.Message, "FRo Wizard", MessageBoxButton.OK, MessageBoxImage.Warning);
                GoLanding();
            }
        }

        void Extract(string apbx, string dir)
        {
            string exeDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            string sevenZip = Path.Combine(exeDir, "7z.exe");
            if (!File.Exists(sevenZip)) sevenZip = Path.Combine(exeDir, "7za.exe");
            if (!File.Exists(sevenZip)) throw new Exception("7z.exe is missing next to FRo Wizard, so the playbook cannot be opened.");

            var psi = new ProcessStartInfo(sevenZip, "x \"" + apbx + "\" -o\"" + dir + "\" -p\"" + Config.PlaybookPassword + "\" -y -aoa")
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            var p = Process.Start(psi);
            string outp = p.StandardOutput.ReadToEnd();
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
            {
                if ((outp + err).IndexOf("Wrong password", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new Exception("The playbook password did not match. This FRo Wizard is for FRo playbooks of its own version.");
                throw new Exception("Opening the playbook failed (7-Zip " + p.ExitCode + ").\r\n" + err.Trim());
            }
        }

        // ---------------------------------------------------------------- Overview

        void GoOverview()
        {
            stage = Stage.Overview;
            var panel = new StackPanel();

            if (!string.IsNullOrEmpty(book.Description))
                panel.Children.Add(Ui.T(book.Description, 13.5, FontWeights.Normal, Ui.Text2, true));

            if (!string.IsNullOrEmpty(book.Details))
            {
                var warn = new Border { CornerRadius = new CornerRadius(10), Background = Ui.WarnBg, BorderBrush = Ui.WarnLine, BorderThickness = new Thickness(1), Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(16) };
                var wp = new StackPanel();
                var wt = new StackPanel { Orientation = Orientation.Horizontal };
                var wi = Ui.T("\uE7BA", 14, FontWeights.Normal, Ui.Bad); wi.FontFamily = new FontFamily("Segoe MDL2 Assets"); wi.Margin = new Thickness(0, 0, 8, 0);
                wt.Children.Add(wi);
                wt.Children.Add(Ui.T("Read before you run", 12.5, FontWeights.SemiBold, Ui.Bad));
                wp.Children.Add(wt);
                var wb = Ui.T(book.Details, 12.5, FontWeights.Normal, Ui.Text2, true); wb.Margin = new Thickness(0, 8, 0, 0);
                wp.Children.Add(wb);
                warn.Child = wp;
                panel.Children.Add(warn);
            }

            var next = Ui.PrimaryButton("Next", GoFirstPage);
            var open = Ui.GhostButton("Open another", OpenPlaybook);
            SetScreen(string.IsNullOrEmpty(book.Title) ? "Playbook" : book.Title,
                      (string.IsNullOrEmpty(book.Username) ? "" : "by " + book.Username) + (string.IsNullOrEmpty(book.Version) ? "" : "   \u2022   v" + book.Version),
                      panel, new UIElement[] { open, next });
        }

        // ---------------------------------------------------------------- feature pages

        bool PageActive(Page p)
        {
            return string.IsNullOrEmpty(p.DependsOn) || Selected(p.DependsOn);
        }

        bool Selected(string name)
        {
            Opt o; Page p;
            if (name == null || !optByName.TryGetValue(name, out o) || !pageByOpt.TryGetValue(name, out p)) return false;
            if (!PageActive(p)) return false;
            if (p.Kind == "Checkbox") return o.IsChecked;
            string chosen; return radioChoice.TryGetValue(p, out chosen) && chosen == name;
        }

        void GoFirstPage()
        {
            for (int i = 0; i < book.Pages.Count; i++)
                if (PageActive(book.Pages[i])) { ShowPage(i); return; }
            GoConfirm();
        }

        void NextFromPage()
        {
            for (int i = pageIdx + 1; i < book.Pages.Count; i++)
                if (PageActive(book.Pages[i])) { ShowPage(i); return; }
            GoConfirm();
        }

        void BackFromPage()
        {
            for (int i = pageIdx - 1; i >= 0; i--)
                if (PageActive(book.Pages[i])) { ShowPage(i); return; }
            GoOverview();
        }

        void ShowPage(int idx)
        {
            stage = Stage.PageView;
            pageIdx = idx;
            var page = book.Pages[idx];
            var panel = new StackPanel();

            if (page.Kind == "RadioImage")
            {
                var wrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
                foreach (var o in page.Options) wrap.Children.Add(Tile(page, o));
                panel.Children.Add(wrap);
            }
            else if (page.Kind == "Radio")
            {
                foreach (var o in page.Options) panel.Children.Add(ChoiceRow(page, o, true));
            }
            else // Checkbox
            {
                foreach (var o in page.Options) panel.Children.Add(ChoiceRow(page, o, false));
            }

            if (!string.IsNullOrEmpty(page.BottomLine))
            {
                var note = Ui.T(page.BottomLine, 11.5, FontWeights.Normal, Ui.Text3, true);
                note.Margin = new Thickness(2, 14, 0, 0);
                panel.Children.Add(note);
            }

            var next = Ui.PrimaryButton("Next", NextFromPage);
            var back = Ui.GhostButton("Back", BackFromPage);
            SetScreen(string.IsNullOrEmpty(page.TopLine) ? "Options" : StripHint(page.TopLine),
                      "Choose what FRo sets up.", panel, new UIElement[] { back, next });
        }

        static string StripHint(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int i = s.IndexOf(" (");
            return i > 0 ? s.Substring(0, i) : s;
        }

        // A checkbox/radio row card.
        UIElement ChoiceRow(Page page, Opt o, bool radio)
        {
            var grid = new Grid { Margin = new Thickness(14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var txt = Ui.T(o.Text, 13.5, FontWeights.SemiBold, Ui.Text1, true);
            txt.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(txt);

            bool on = radio ? (radioChoice.ContainsKey(page) && radioChoice[page] == o.Name) : o.IsChecked;
            Border mark;
            if (radio)
            {
                mark = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), BorderBrush = on ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(on ? 6 : 2), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
            }
            else
            {
                var chk = Ui.T("\u2713", 12, FontWeights.Bold, Ui.Black); chk.HorizontalAlignment = HorizontalAlignment.Center; chk.VerticalAlignment = VerticalAlignment.Center;
                mark = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Background = on ? Ui.Accent : Brushes.Transparent, BorderBrush = on ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(on ? 0 : 2), Child = on ? chk : null, VerticalAlignment = VerticalAlignment.Center };
            }
            Grid.SetColumn(mark, 1);
            grid.Children.Add(mark);

            Action click = delegate
            {
                if (!o.IsEnabled) return;
                if (radio) radioChoice[page] = o.Name;
                else o.IsChecked = !o.IsChecked;
                ShowPage(pageIdx);
            };
            var card = Ui.Clickable(grid, on ? Ui.CardHover : Ui.Card, Ui.CardHover, 9, click);
            card.BorderBrush = on ? Ui.Accent : Ui.Line;
            card.BorderThickness = new Thickness(on ? 1.5 : 1);
            card.Margin = new Thickness(0, 0, 0, 10);
            if (!o.IsEnabled) { card.Opacity = 0.5; card.Cursor = Cursors.Arrow; }
            return card;
        }

        // A gradient tile for a RadioImage option (the browser picker).
        UIElement Tile(Page page, Opt o)
        {
            bool on = radioChoice.ContainsKey(page) && radioChoice[page] == o.Name;

            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            g.GradientStops.Add(new GradientStop(ColorOr(o.GradientTop, "#3A3A42"), 0));
            g.GradientStops.Add(new GradientStop(ColorOr(o.GradientBottom, "#1C1C20"), 1));

            var label = Ui.T(o.Text, 13.5, FontWeights.SemiBold, Brushes.White);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Bottom;
            label.Margin = new Thickness(6, 0, 6, 12);
            label.TextAlignment = TextAlignment.Center;
            label.Effect = Ui.Shadow(6, 0.8);

            var tile = new Border
            {
                Width = 150, Height = 94, CornerRadius = new CornerRadius(10),
                Background = g, Margin = new Thickness(0, 0, 12, 12),
                BorderBrush = on ? Ui.Accent : Ui.Line, BorderThickness = new Thickness(on ? 2.5 : 1),
                Child = label, Cursor = Cursors.Hand
            };
            if (on) tile.Effect = Ui.Shadow(16, 0.9);
            tile.MouseLeftButtonUp += delegate { radioChoice[page] = o.Name; ShowPage(pageIdx); };
            return tile;
        }

        static Color ColorOr(string hex, string fallback)
        {
            try { if (!string.IsNullOrEmpty(hex)) return (Color)ColorConverter.ConvertFromString(hex); } catch (Exception) { }
            return (Color)ColorConverter.ConvertFromString(fallback);
        }

        // ---------------------------------------------------------------- Confirm

        List<string> ChosenOptions()
        {
            var chosen = new List<string>();
            foreach (var p in book.Pages)
            {
                if (!PageActive(p)) continue;
                if (p.Kind == "Checkbox")
                {
                    foreach (var o in p.Options) if (o.IsChecked && !string.IsNullOrEmpty(o.Name)) chosen.Add(o.Name);
                }
                else
                {
                    string c; if (radioChoice.TryGetValue(p, out c) && !string.IsNullOrEmpty(c)) chosen.Add(c);
                }
            }
            return chosen;
        }

        void GoConfirm()
        {
            stage = Stage.Confirm;
            var panel = new StackPanel();
            panel.Children.Add(Ui.T("FRo will set up Windows and apply your choices:", 13.5, FontWeights.Normal, Ui.Text2, true));

            var card = new Border { CornerRadius = new CornerRadius(10), Background = Ui.Card, BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(18, 14, 18, 14) };
            var list = new StackPanel();
            foreach (var p in book.Pages)
            {
                if (!PageActive(p)) continue;
                var picked = new List<string>();
                if (p.Kind == "Checkbox") { foreach (var o in p.Options) if (o.IsChecked) picked.Add(o.Text); }
                else { string c; if (radioChoice.TryGetValue(p, out c)) { var o = p.Options.FirstOrDefault(x => x.Name == c); if (o != null) picked.Add(o.Text); } }
                if (picked.Count == 0) continue;
                string head = StripHint(p.TopLine);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
                var ic = Ui.T("\uE73E", 13, FontWeights.Normal, Ui.Good); ic.FontFamily = new FontFamily("Segoe MDL2 Assets"); ic.Margin = new Thickness(0, 1, 10, 0);
                row.Children.Add(ic);
                row.Children.Add(Ui.T((string.IsNullOrEmpty(head) ? "" : head + ":  ") + string.Join(", ", picked.ToArray()), 12.5, FontWeights.Normal, Ui.Text1, true));
                list.Children.Add(row);
            }
            card.Child = list;
            panel.Children.Add(card);

            var install = Ui.PrimaryButton("Install", StartRun);
            var back = Ui.GhostButton("Back", delegate { for (int i = book.Pages.Count - 1; i >= 0; i--) if (PageActive(book.Pages[i])) { ShowPage(i); return; } GoOverview(); });
            SetScreen("Confirm", "Review your choices, then install.", panel, new UIElement[] { back, install });
        }

        // ---------------------------------------------------------------- Install / run

        TextBlock runStatus;
        ProgressBar runBar;
        TextBox runLog;
        Border runPrimary;

        void StartRun()
        {
            string exeDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            string coreExe = Path.Combine(exeDir, Config.CoreExe);
            if (!File.Exists(coreExe))
            {
                MessageBox.Show(this, "The AME Wizard Core (" + Config.CoreExe + ") was not found next to FRo Wizard.", "FRo Wizard", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            stage = Stage.Install;
            var chosen = ChosenOptions();

            var panel = new StackPanel();
            runStatus = Ui.T("Running in the AME Core window — follow its prompts there…", 13.5, FontWeights.SemiBold, Ui.Accent, true);
            panel.Children.Add(runStatus);
            runBar = new ProgressBar { IsIndeterminate = true, Height = 6, Margin = new Thickness(0, 16, 0, 0), Foreground = Ui.Accent, Background = Ui.Line, BorderThickness = new Thickness(0) };
            panel.Children.Add(runBar);
            runLog = new TextBox
            {
                IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Ui.Card, Foreground = Ui.Text2, BorderThickness = new Thickness(1), BorderBrush = Ui.Line,
                FontFamily = new FontFamily("Consolas"), FontSize = 11, Height = 150, Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(10)
            };
            panel.Children.Add(runLog);

            runPrimary = Ui.PrimaryButton("Finish", TryClose);
            runPrimary.IsEnabled = false; runPrimary.Opacity = 0.5;
            SetScreen("Installing", "The AME Wizard Core is doing the work.", panel, new UIElement[] { runPrimary });

            LogLine("Started the AME Wizard Core with: " + string.Join(" ", chosen.ToArray()));
            LogLine("Its own console window shows the progress and asks anything it needs.");

            var arg = new StringBuilder();
            arg.Append('"').Append(folder).Append('"');
            foreach (var o in chosen) arg.Append(' ').Append(o);

            busy = true;
            try
            {
                core = new Process();
                core.StartInfo = new ProcessStartInfo(coreExe, arg.ToString()) { UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = exeDir };
                core.EnableRaisingEvents = true;
                core.Exited += delegate { Dispatcher.BeginInvoke(new Action(OnCoreExit)); };
                core.Start();
            }
            catch (Exception e)
            {
                busy = false;
                runBar.IsIndeterminate = false;
                runStatus.Text = "Could not start the Core.";
                runStatus.Foreground = Ui.Bad;
                LogLine(e.Message);
                runPrimary.IsEnabled = true; runPrimary.Opacity = 1;
            }
        }

        void OnCoreExit()
        {
            busy = false;
            runBar.IsIndeterminate = false;
            int code = -1;
            try { code = core.ExitCode; } catch (Exception) { }
            if (code == 0)
            {
                runBar.Value = 100;
                runStatus.Text = "The playbook finished.";
                runStatus.Foreground = Ui.Good;
                LogLine("The AME Wizard Core finished (exit 0).");
            }
            else
            {
                runBar.Value = 0;
                runStatus.Text = "The playbook ended with errors (code " + code + "). See the Core window.";
                runStatus.Foreground = Ui.Bad;
                LogLine("The AME Wizard Core ended with exit code " + code + ".");
            }
            runPrimary.IsEnabled = true; runPrimary.Opacity = 1;
            UpdateRail();
        }

        void LogLine(string s)
        {
            if (runLog == null || s == null) return;
            runLog.AppendText(s.TrimEnd() + "\r\n");
            runLog.ScrollToEnd();
        }

        // ---------------------------------------------------------------- close / cleanup

        void TryClose()
        {
            if (busy)
            {
                MessageBox.Show(this, "The playbook is still running. Please wait for it to finish.", "FRo Wizard", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Close();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (busy) { e.Cancel = true; return; }
            CleanUp();
            base.OnClosing(e);
        }

        void CleanUp()
        {
            try { if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception) { }
            folder = null;
        }
    }
}
