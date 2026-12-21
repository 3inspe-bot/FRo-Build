// FRo Toolbox, by F4RIS: Apps. Remove Windows apps (Appx) and installed programs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace FRoToolbox
{
    class AppsPage : ToolPage
    {
        public override string Title { get { return "Apps"; } }
        public override string Subtitle { get { return "Remove Windows apps for every user, or uninstall programs."; } }
        public override string Glyph { get { return "\uE71D"; } }

        class App
        {
            public string Name, Display, Detail, Uninstall;
            public bool IsAppx, Locked;
            public UIElement Row;
        }

        List<App> appx = new List<App>(), programs = new List<App>();
        StackPanel list;
        TextBlock summary;
        Segmented tabs;
        string filter = "";
        bool appxLoaded, programsLoaded;

        protected override UIElement Build()
        {
            var g = new Grid { Margin = new Thickness(30, 0, 30, 0) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = Ui.Columns(Ui.Auto, Ui.Px(14), Ui.Star, Ui.Px(10), Ui.Auto);
            tabs = new Segmented(new[] { "Windows apps", "Programs" }, 0);
            tabs.Picked += delegate { ShowList(); };
            bar.Children.Add(tabs);
            Grid search;
            Ui.SearchBox("Search apps", s => { filter = s; ShowList(); }, out search);
            bar.Children.Add(Ui.Put(search, 2));
            bar.Children.Add(Ui.Put(Ui.SmallButton("Refresh", delegate { if (tabs.Selected == 0) LoadAppx(); else LoadPrograms(); }), 4));
            g.Children.Add(bar);

            summary = Ui.T("", 12, FontWeights.Normal, Ui.Text2);
            summary.Margin = new Thickness(0, 10, 0, 10);
            Grid.SetRow(summary, 1);
            g.Children.Add(summary);

            list = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
            var sv = Ui.Scroll(list);
            Grid.SetRow(sv, 2);
            g.Children.Add(sv);
            return g;
        }

        protected override void FirstShow()
        {
            LoadAppx();
            LoadPrograms();
        }

        void ShowList()
        {
            list.Children.Clear();
            bool isAppx = tabs.Selected == 0;
            var src = isAppx ? appx : programs;
            if (!(isAppx ? appxLoaded : programsLoaded)) { summary.Text = "Loading\u2026"; return; }
            int shown = 0;
            foreach (var a in src)
            {
                if (filter.Length > 0 && a.Display.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && a.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (a.Row == null) a.Row = Row(a);
                list.Children.Add(a.Row);
                shown++;
            }
            summary.Text = src.Count + (isAppx ? " Windows apps" : " programs") + (filter.Length > 0 ? "  \u2022  " + shown + " match" : "");
        }

        // ------------------------------------------------------------ Appx
        async void LoadAppx()
        {
            appxLoaded = false;
            if (tabs.Selected == 0) ShowList();
            Host.Status("Reading Windows apps\u2026");
            const string script =
                "$t = [char]9; Get-AppxPackage -AllUsers | Where-Object { -not $_.IsFramework -and -not $_.IsResourcePackage -and $_.SignatureKind -ne 'System' } | " +
                "Sort-Object Name -Unique | ForEach-Object { $_.Name + $t + $_.Version + $t + [int][bool]$_.NonRemovable }";
            var r = await Sys.PowerShell(script);
            appx = Sys.Rows(r.Out, 3).Select(c => new App
            {
                Name = c[0],
                Display = Pretty(c[0]),
                Detail = c[0] + "  \u2022  " + c[1],
                IsAppx = true,
                Locked = c[2].Trim() == "1"
            }).OrderBy(a => a.Display, StringComparer.OrdinalIgnoreCase).ToList();
            appxLoaded = true;
            if (tabs.Selected == 0) ShowList();
            if (appx.Count == 0 && r.Err.Length > 0) Host.Error("Could not read Windows apps: " + FirstLine(r.Err));
            else Host.Status("Ready");
        }

        // "Microsoft.WindowsCalculator" -> "Windows Calculator"
        static string Pretty(string name)
        {
            string s = name;
            int dot = s.IndexOf('.');
            if (dot > 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
            s = s.Replace('.', ' ');
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        static string FirstLine(string s)
        {
            s = (s ?? "").Trim();
            int n = s.IndexOf('\n');
            return n > 0 ? s.Substring(0, n).Trim() : s;
        }

        // ------------------------------------------------------- Programs
        async void LoadPrograms()
        {
            programsLoaded = false;
            if (tabs.Selected == 1) ShowList();
            programs = await Task.Run(() => ReadPrograms());
            programsLoaded = true;
            if (tabs.Selected == 1) ShowList();
        }

        static List<App> ReadPrograms()
        {
            var found = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
            Read(found, Sys.Hklm, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            Read(found, Sys.Hklm, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            Read(found, Sys.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\Uninstall");
            return found.Values.OrderBy(a => a.Display, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static void Read(Dictionary<string, App> found, RegistryKey root, string path)
        {
            try
            {
                using (var u = root.OpenSubKey(path))
                {
                    if (u == null) return;
                    foreach (string id in u.GetSubKeyNames())
                    {
                        try
                        {
                            using (var k = u.OpenSubKey(id))
                            {
                                if (k == null) continue;
                                string name = Convert.ToString(k.GetValue("DisplayName"));
                                string un = Convert.ToString(k.GetValue("UninstallString"));
                                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(un)) continue;
                                if (Convert.ToString(k.GetValue("SystemComponent")) == "1") continue;
                                if (k.GetValue("ParentKeyName") != null || k.GetValue("ReleaseType") != null) continue;
                                string ver = Convert.ToString(k.GetValue("DisplayVersion"));
                                string pub = Convert.ToString(k.GetValue("Publisher"));
                                double kb = 0;
                                try { kb = Convert.ToDouble(k.GetValue("EstimatedSize") ?? 0); } catch (Exception) { }
                                var parts = new List<string>();
                                if (ver.Length > 0) parts.Add(ver);
                                if (pub.Length > 0) parts.Add(pub);
                                if (kb > 0) parts.Add(Sys.FormatSize(kb * 1024));
                                if (found.ContainsKey(name)) continue;
                                found[name] = new App { Name = name, Display = name, Detail = string.Join("  \u2022  ", parts), Uninstall = un };
                            }
                        }
                        catch (Exception) { }
                    }
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------- rows
        UIElement Row(App a)
        {
            var g = Ui.Columns(Ui.Star, Ui.Auto);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            texts.Children.Add(Ui.T(a.Display, 13, FontWeights.SemiBold, Ui.Text1));
            var d = Ui.T(a.Detail, 11, FontWeights.Normal, Ui.Text3);
            d.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(d);
            g.Children.Add(texts);

            Border btn;
            if (a.IsAppx && a.Locked)
                btn = Ui.Badge("Part of Windows", Ui.Text3, Ui.Field);
            else
                btn = Ui.DangerButton(a.IsAppx ? "Remove" : "Uninstall", delegate { if (a.IsAppx) RemoveAppx(a); else UninstallProgram(a); });
            g.Children.Add(Ui.Put(btn, 1));

            var card = Ui.Card(g, new Thickness(16, 10, 10, 10));
            card.Margin = new Thickness(0, 0, 0, 6);
            return card;
        }

        async void RemoveAppx(App a)
        {
            if (!Ui.Confirm(Host, "Remove " + a.Display + "?",
                "It is removed for every user and won't come back for new users. Some apps can only be brought back from the Microsoft Store.", "Remove", true)) return;
            Host.Status("Removing " + a.Display + "\u2026");
            if (a.Row != null) a.Row.IsEnabled = false;
            string n = Sys.Ps(a.Name);
            string script =
                "$n = " + n + "; " +
                "Get-AppxPackage -AllUsers -Name $n | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue; " +
                "Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -eq $n } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null; " +
                "if (Get-AppxPackage -AllUsers -Name $n) { exit 1 } else { exit 0 }";
            var r = await Sys.PowerShell(script);
            if (r.Ok)
            {
                appx.Remove(a);
                ShowList();
                Host.Status("Removed " + a.Display);
            }
            else
            {
                if (a.Row != null) a.Row.IsEnabled = true;
                Host.Error("Could not remove " + a.Display + (r.Err.Length > 0 ? ": " + FirstLine(r.Err) : ". Windows keeps it."));
            }
        }

        async void UninstallProgram(App a)
        {
            if (!Ui.Confirm(Host, "Uninstall " + a.Display + "?", "The program's own uninstaller opens. Follow it to the end.", "Uninstall", true)) return;
            string cmd = a.Uninstall.Trim();
            // Windows Installer entries often say /I (repair); /X uninstalls.
            if (cmd.StartsWith("MsiExec", StringComparison.OrdinalIgnoreCase)) cmd = cmd.Replace("/I{", "/X{").Replace("/i{", "/X{");
            Host.Status("Uninstalling " + a.Display + "\u2026");
            await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/s /c \"" + cmd + "\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi)) p.WaitForExit();
                }
                catch (Exception) { }
            });
            LoadPrograms();
            Host.Status("Ready");
        }
    }
}
