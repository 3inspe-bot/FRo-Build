// FRo Toolbox, by F4RIS: Features. Windows optional features on and off.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace FRoToolbox
{
    class FeaturesPage : ToolPage
    {
        public override string Title { get { return "Features"; } }
        public override string Subtitle { get { return "Windows optional features. Most changes finish after a restart."; } }
        public override string Glyph { get { return "\uEA86"; } }

        class Feature
        {
            public string Name, Caption;
            public int State;   // 1 on, 2 off, 3 files removed
            public UIElement Row;
        }

        List<Feature> features = new List<Feature>();
        StackPanel list;
        TextBlock summary;
        string filter = "";
        bool busy;

        protected override UIElement Build()
        {
            var g = new Grid { Margin = new Thickness(30, 0, 30, 0) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = Ui.Columns(Ui.Star, Ui.Px(10), Ui.Auto);
            Grid search;
            Ui.SearchBox("Search features", s => { filter = s; ShowList(); }, out search);
            bar.Children.Add(search);
            bar.Children.Add(Ui.Put(Ui.SmallButton("Refresh", Reload), 2));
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

        protected override void FirstShow() { Reload(); }

        async void Reload()
        {
            summary.Text = "Loading\u2026";
            list.Children.Clear();
            Host.Status("Reading Windows features\u2026");
            features = await Task.Run(() => Read());
            ShowList();
            Host.Status("Ready");
        }

        static List<Feature> Read()
        {
            var l = new List<Feature>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, Caption, InstallState FROM Win32_OptionalFeature"))
                    foreach (ManagementBaseObject o in s.Get())
                    {
                        string name = Convert.ToString(o["Name"]);
                        string cap = Convert.ToString(o["Caption"]);
                        int state = 2;
                        try { state = Convert.ToInt32(o["InstallState"]); } catch (Exception) { }
                        l.Add(new Feature { Name = name, Caption = string.IsNullOrWhiteSpace(cap) ? name : cap, State = state });
                    }
            }
            catch (Exception) { }
            return l.OrderBy(f => f.Caption, StringComparer.OrdinalIgnoreCase).ToList();
        }

        void ShowList()
        {
            list.Children.Clear();
            int shown = 0;
            foreach (var f in features)
            {
                if (filter.Length > 0 && f.Caption.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && f.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (f.Row == null) f.Row = Row(f);
                list.Children.Add(f.Row);
                shown++;
            }
            int on = features.Count(x => x.State == 1);
            summary.Text = features.Count + " features  \u2022  " + on + " on" + (filter.Length > 0 ? "  \u2022  " + shown + " match" : "");
        }

        UIElement Row(Feature f)
        {
            var g = Ui.Columns(Ui.Px(56), Ui.Star, Ui.Auto);
            var tg = new Toggle(f.State == 1);
            g.Children.Add(tg);

            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            texts.Children.Add(Ui.T(f.Caption, 13, FontWeights.SemiBold, Ui.Text1));
            var n = Ui.T(f.Name, 11, FontWeights.Normal, Ui.Text3);
            n.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(n);
            g.Children.Add(Ui.Put(texts, 1));

            var badgeHost = new Border();
            if (f.State == 3) badgeHost.Child = Ui.Badge("Files removed", Ui.Warn, Ui.WarnBg);
            g.Children.Add(Ui.Put(badgeHost, 2));

            tg.Changed += async on =>
            {
                if (busy)
                {
                    tg.On = !on;
                    Host.Status("Wait for the change in progress to finish.");
                    return;
                }
                busy = true;
                tg.IsEnabled = false;
                Host.Status((on ? "Turning on " : "Turning off ") + f.Caption + "\u2026 (this can take a minute)");
                string name = Sys.Ps(f.Name);
                string script = on
                    ? "$r = Enable-WindowsOptionalFeature -Online -FeatureName " + name + " -All -NoRestart -WarningAction SilentlyContinue -ErrorAction Stop; if ($r.RestartNeeded) { 'RESTART' }"
                    : "$r = Disable-WindowsOptionalFeature -Online -FeatureName " + name + " -NoRestart -WarningAction SilentlyContinue -ErrorAction Stop; if ($r.RestartNeeded) { 'RESTART' }";
                var r = await Sys.PowerShell("try { " + script + " } catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }");
                tg.IsEnabled = true;
                busy = false;
                if (r.Ok)
                {
                    f.State = on ? 1 : 2;
                    badgeHost.Child = null;
                    if (r.Out.Contains("RESTART")) Host.NeedRestart("Restart Windows to finish turning features on or off.");
                    Host.Status((on ? "Turned on " : "Turned off ") + f.Caption);
                    ShowSummaryOnly();
                }
                else
                {
                    tg.On = !on;
                    string err = r.Err.Trim();
                    if (on && f.State == 3) err = "Its files were removed from this Windows; Windows Update could not bring them back. " + err;
                    Host.Error("Could not change " + f.Caption + ": " + err);
                }
            };

            var card = Ui.Card(g, new Thickness(14, 10, 14, 10));
            card.Margin = new Thickness(0, 0, 0, 6);
            return card;
        }

        void ShowSummaryOnly()
        {
            int on = features.Count(x => x.State == 1);
            summary.Text = features.Count + " features  \u2022  " + on + " on";
        }
    }
}
