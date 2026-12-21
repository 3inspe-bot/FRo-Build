// FRo Toolbox, by F4RIS: Startup. What starts with Windows.
//
// On/off works the way Task Manager does it (the StartupApproved keys), so what you turn
// off here shows as off in Task Manager too, and nothing is deleted unless you press Remove.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace FRoToolbox
{
    class StartupPage : ToolPage
    {
        public override string Title { get { return "Startup"; } }
        public override string Subtitle { get { return "Programs that start when you sign in. Turned off here, they stay off in Task Manager too."; } }
        public override string Glyph { get { return "\uE768"; } }

        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        class Entry
        {
            public string Name, Command, Source;
            public bool Machine;          // HKLM / all users, else HKCU / this user
            public string RunKey;         // registry Run key, or null for a Startup-folder file
            public string FilePath;       // Startup-folder file
            public string ApprovedSub;    // Run, Run32 or StartupFolder
            public bool Enabled;
        }

        StackPanel list;
        TextBlock summary;

        protected override UIElement Build()
        {
            var g = new Grid { Margin = new Thickness(30, 0, 30, 0) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = Ui.Columns(Ui.Star, Ui.Auto);
            summary = Ui.T("", 12, FontWeights.Normal, Ui.Text2);
            summary.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(summary);
            bar.Children.Add(Ui.Put(Ui.SmallButton("Refresh", Reload), 1));
            bar.Margin = new Thickness(0, 0, 0, 10);
            g.Children.Add(bar);

            list = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
            var sv = Ui.Scroll(list);
            Grid.SetRow(sv, 1);
            g.Children.Add(sv);
            return g;
        }

        protected override void FirstShow() { Reload(); }

        async void Reload()
        {
            Host.Status("Reading startup items\u2026");
            List<Entry> items = await Task.Run(() => Collect());
            list.Children.Clear();
            foreach (var e in items) list.Children.Add(Row(e));
            int on = items.Count(x => x.Enabled);
            summary.Text = items.Count + " items  \u2022  " + on + " on  \u2022  " + (items.Count - on) + " off";
            if (items.Count == 0) list.Children.Add(Ui.T("Nothing starts with Windows.", 12.5, FontWeights.Normal, Ui.Text2));
            Host.Status("Ready");
        }

        static List<Entry> Collect()
        {
            var all = new List<Entry>();
            AddRun(all, false, @"Software\Microsoft\Windows\CurrentVersion\Run", "Run", "This user");
            AddRun(all, true, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Run", "All users");
            AddRun(all, true, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32", "All users (32-bit)");
            AddFolder(all, false, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Startup folder");
            AddFolder(all, true, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Startup folder (all users)");
            return all.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static RegistryKey Root(bool machine) { return machine ? Sys.Hklm : Sys.Hkcu; }

        static bool IsEnabled(bool machine, string sub, string name)
        {
            try
            {
                using (var k = Root(machine).OpenSubKey(Approved + sub))
                {
                    var b = k == null ? null : k.GetValue(name) as byte[];
                    return b == null || b.Length == 0 || (b[0] & 1) == 0;   // 02/06 = on, 03/07 = off
                }
            }
            catch (Exception) { return true; }
        }

        static void AddRun(List<Entry> all, bool machine, string path, string sub, string source)
        {
            try
            {
                using (var k = Root(machine).OpenSubKey(path))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        if (name.Length == 0) continue;
                        all.Add(new Entry
                        {
                            Name = name,
                            Command = Convert.ToString(k.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames)),
                            Source = source,
                            Machine = machine,
                            RunKey = path,
                            ApprovedSub = sub,
                            Enabled = IsEnabled(machine, sub, name)
                        });
                    }
                }
            }
            catch (Exception) { }
        }

        static void AddFolder(List<Entry> all, bool machine, string dir, string source)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                foreach (string f in Directory.GetFiles(dir))
                {
                    string file = Path.GetFileName(f);
                    if (file.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    all.Add(new Entry
                    {
                        Name = Path.GetFileNameWithoutExtension(f),
                        Command = f,
                        Source = source,
                        Machine = machine,
                        FilePath = f,
                        ApprovedSub = "StartupFolder",
                        Enabled = IsEnabled(machine, "StartupFolder", file)
                    });
                }
            }
            catch (Exception) { }
        }

        static string ApprovedName(Entry e) { return e.FilePath != null ? Path.GetFileName(e.FilePath) : e.Name; }

        static void SetEnabled(Entry e, bool on)
        {
            var data = new byte[12];
            data[0] = on ? (byte)2 : (byte)3;
            if (!on) Array.Copy(BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()), 0, data, 4, 8);
            using (var k = Root(e.Machine).CreateSubKey(Approved + e.ApprovedSub))
                k.SetValue(ApprovedName(e), data, RegistryValueKind.Binary);
            e.Enabled = on;
        }

        static void Remove(Entry e)
        {
            if (e.FilePath != null) File.Delete(e.FilePath);
            else
                using (var k = Root(e.Machine).OpenSubKey(e.RunKey, true))
                    if (k != null) k.DeleteValue(e.Name, false);
            try
            {
                using (var k = Root(e.Machine).OpenSubKey(Approved + e.ApprovedSub, true))
                    if (k != null) k.DeleteValue(ApprovedName(e), false);
            }
            catch (Exception) { }
        }

        UIElement Row(Entry e)
        {
            var g = Ui.Columns(Ui.Px(56), Ui.Star, Ui.Auto, Ui.Auto);
            var tg = new Toggle(e.Enabled);
            g.Children.Add(tg);

            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var name = Ui.T(e.Name, 13, FontWeights.SemiBold, e.Enabled ? Ui.Text1 : Ui.Text3);
            var cmd = Ui.T(e.Command, 11, FontWeights.Normal, Ui.Text3);
            cmd.ToolTip = e.Command;
            cmd.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(name);
            texts.Children.Add(cmd);
            g.Children.Add(Ui.Put(texts, 1));

            var badge = Ui.Badge(e.Source, Ui.Text2, Ui.Field);
            badge.Margin = new Thickness(0, 0, 10, 0);
            g.Children.Add(Ui.Put(badge, 2));

            Border card = null;
            var del = Ui.DangerButton("Remove", delegate
            {
                if (!Ui.Confirm(Host, "Remove " + e.Name + "?", "It is taken out of startup for good. To only stop it, turn it off instead.", "Remove", true)) return;
                try
                {
                    Remove(e);
                    list.Children.Remove(card);
                    Host.Status("Removed " + e.Name);
                }
                catch (Exception ex) { Host.Error("Could not remove " + e.Name + ": " + ex.Message); }
            });
            g.Children.Add(Ui.Put(del, 3));

            tg.Changed += on =>
            {
                try
                {
                    SetEnabled(e, on);
                    name.Foreground = on ? Ui.Text1 : Ui.Text3;
                    Host.Status((on ? "Turned on " : "Turned off ") + e.Name);
                }
                catch (Exception ex)
                {
                    tg.On = !on;
                    Host.Error("Could not change " + e.Name + ": " + ex.Message);
                }
            };

            card = Ui.Card(g, new Thickness(14, 10, 10, 10));
            card.Margin = new Thickness(0, 0, 0, 6);
            return card;
        }
    }
}
