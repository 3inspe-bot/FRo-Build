// FRo Toolbox, by F4RIS: Power. Power plans and the settings that matter for games.
// Reads and writes through Windows' power API, so it works on any Windows language.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FRoToolbox
{
    class PowerPage : ToolPage
    {
        public override string Title { get { return "Power"; } }
        public override string Subtitle { get { return "Power plans, and the processor, USB and PCI Express settings games care about. Changes apply at once."; } }
        public override string Glyph { get { return "\uE7E8"; } }

        static readonly Guid SubProcessor = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        static readonly Guid SubUsb       = new Guid("2a737441-1930-4402-8d77-b2bebba308a3");
        static readonly Guid SubPci       = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20");
        static readonly Guid SubDisk      = new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442");
        static readonly Guid SubSleep     = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20");
        static readonly Guid SubVideo     = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        const string UltimateTemplate     = "e9a42b02-d5df-448d-aa00-03f14749eb61";

        enum Kind { Percent, Choice, Minutes }

        class Setting
        {
            public string Label, Help;
            public Guid Sub, Id;
            public Kind Kind;
            public string[] Choices;
            public uint[] Values;
        }

        static readonly Setting[] Settings =
        {
            new Setting { Label = "Minimum processor state", Help = "Lowest CPU speed allowed, in %. 100 keeps it at full speed.", Sub = SubProcessor, Id = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"), Kind = Kind.Percent },
            new Setting { Label = "Maximum processor state", Help = "Highest CPU speed allowed, in %. Under 100 turns boost off on most CPUs.", Sub = SubProcessor, Id = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"), Kind = Kind.Percent },
            new Setting { Label = "Core parking (minimum active cores)", Help = "Share of cores that always stay awake, in %. 100 turns core parking off.", Sub = SubProcessor, Id = new Guid("0cc5b647-c1df-4637-891a-dec35c318583"), Kind = Kind.Percent },
            new Setting { Label = "Processor boost", Help = "How the CPU boosts above its base clock.", Sub = SubProcessor, Id = new Guid("be337238-0d82-4146-a960-4f3749d470c7"), Kind = Kind.Choice, Choices = new[] { "Off", "On", "Aggressive" }, Values = new uint[] { 0, 1, 2 } },
            new Setting { Label = "Processor idle", Help = "Off keeps every core busy all the time: lowest latency, but much more heat and power.", Sub = SubProcessor, Id = new Guid("5d76a2ca-e8c0-402f-a133-2158492d58ad"), Kind = Kind.Choice, Choices = new[] { "On", "Off" }, Values = new uint[] { 0, 1 } },
            new Setting { Label = "USB selective suspend", Help = "Lets Windows put idle USB devices to sleep. Off for mice, keyboards and headsets.", Sub = SubUsb, Id = new Guid("48e6b7a6-50f5-4782-a5d4-53bb8f07e226"), Kind = Kind.Choice, Choices = new[] { "Off", "On" }, Values = new uint[] { 0, 1 } },
            new Setting { Label = "PCI Express link power", Help = "Power saving on the PCIe slots (graphics card, NVMe).", Sub = SubPci, Id = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5"), Kind = Kind.Choice, Choices = new[] { "Off", "Moderate", "Maximum" }, Values = new uint[] { 0, 1, 2 } },
            new Setting { Label = "Turn off the display after", Help = "Minutes. 0 = never.", Sub = SubVideo, Id = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"), Kind = Kind.Minutes },
            new Setting { Label = "Sleep after", Help = "Minutes. 0 = never.", Sub = SubSleep, Id = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da"), Kind = Kind.Minutes },
            new Setting { Label = "Turn off hard disks after", Help = "Minutes. 0 = never.", Sub = SubDisk, Id = new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e"), Kind = Kind.Minutes },
        };

        StackPanel plans, editor;
        TextBlock editorTitle;
        Guid selected = Guid.Empty;

        protected override UIElement Build()
        {
            var g = Ui.Columns(Ui.Px(300), Ui.Px(16), Ui.Star);
            g.Margin = new Thickness(30, 0, 30, 0);

            var left = new DockPanel();
            var leftHead = Ui.Columns(Ui.Star, Ui.Auto);
            var lh = Ui.T("Power plans", 12, FontWeights.SemiBold, Ui.Text2);
            lh.VerticalAlignment = VerticalAlignment.Center;
            leftHead.Children.Add(lh);
            leftHead.Children.Add(Ui.Put(Ui.SmallButton("Add Ultimate", AddUltimate), 1));
            leftHead.Margin = new Thickness(0, 0, 0, 10);
            DockPanel.SetDock(leftHead, Dock.Top);
            left.Children.Add(leftHead);
            plans = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
            left.Children.Add(Ui.Scroll(plans));
            g.Children.Add(left);

            var right = new DockPanel();
            editorTitle = Ui.T("", 12, FontWeights.SemiBold, Ui.Text2);
            editorTitle.Margin = new Thickness(0, 6, 0, 14);
            DockPanel.SetDock(editorTitle, Dock.Top);
            right.Children.Add(editorTitle);
            editor = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
            right.Children.Add(Ui.Scroll(editor));
            g.Children.Add(Ui.Put(right, 2));
            return g;
        }

        protected override void FirstShow() { Reload(); }

        void Reload()
        {
            plans.Children.Clear();
            Guid active = PowerApi.Active();
            var schemes = PowerApi.Schemes();
            if (selected == Guid.Empty || !schemes.Contains(selected)) selected = active;
            foreach (var s in schemes) plans.Children.Add(PlanRow(s, s == active));
            ShowEditor();
        }

        UIElement PlanRow(Guid scheme, bool active)
        {
            string name = PowerApi.Name(scheme);
            var stack = new StackPanel();
            var top = Ui.Columns(Ui.Star, Ui.Auto);
            top.Children.Add(Ui.T(name, 13, FontWeights.SemiBold, scheme == selected ? Ui.Accent : Ui.Text1));
            if (active) top.Children.Add(Ui.Put(Ui.Badge("Active", Ui.Good, Ui.B("#1C2E1A")), 1));
            stack.Children.Add(top);

            var btns = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (!active)
            {
                var use = Ui.SmallButton("Use", delegate
                {
                    if (PowerApi.SetActive(scheme)) Host.Status("Now using " + name);
                    else Host.Error("Could not switch to " + name);
                    Reload();
                });
                use.Margin = new Thickness(0, 0, 6, 0);
                btns.Children.Add(use);
            }
            var dup = Ui.SmallButton("Copy", delegate
            {
                Guid copy = PowerApi.Duplicate(scheme);
                if (copy == Guid.Empty) { Host.Error("Could not copy " + name); return; }
                PowerApi.Rename(copy, name + " (FRo)");
                selected = copy;
                Host.Status("Made a copy of " + name);
                Reload();
            });
            dup.Margin = new Thickness(0, 0, 6, 0);
            btns.Children.Add(dup);
            if (!active)
                btns.Children.Add(Ui.DangerButton("Delete", delegate
                {
                    if (!Ui.Confirm(Host, "Delete " + name + "?", "The plan and its settings are deleted.", "Delete", true)) return;
                    if (PowerApi.Delete(scheme)) Host.Status("Deleted " + name);
                    else Host.Error("Windows would not delete " + name);
                    Reload();
                }));
            stack.Children.Add(btns);

            var card = Ui.Card(stack, new Thickness(14, 12, 12, 12));
            card.Margin = new Thickness(0, 0, 0, 8);
            card.Cursor = Cursors.Hand;
            card.BorderBrush = scheme == selected ? Ui.Accent : Ui.Line;
            card.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs e)
            {
                if (selected == scheme) return;
                selected = scheme;
                Reload();
            };
            return card;
        }

        async void AddUltimate()
        {
            Host.Status("Adding the Ultimate Performance plan\u2026");
            var r = await Sys.Run("powercfg.exe", "-duplicatescheme " + UltimateTemplate);
            if (!r.Ok) { Host.Error("Windows could not add Ultimate Performance (" + r.Out.Trim() + r.Err.Trim() + ")"); return; }
            Host.Status("Added Ultimate Performance. Press Use to switch to it.");
            Reload();
        }

        void ShowEditor()
        {
            editor.Children.Clear();
            editorTitle.Text = "Settings of " + PowerApi.Name(selected) + (selected == PowerApi.Active() ? "  (active)" : "");
            foreach (var s in Settings) editor.Children.Add(SettingRow(s));
        }

        UIElement SettingRow(Setting s)
        {
            Guid scheme = selected;
            uint? cur = PowerApi.ReadAc(scheme, s.Sub, s.Id);

            var g = Ui.Columns(Ui.Star, Ui.Auto);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            texts.Children.Add(Ui.T(s.Label, 13, FontWeights.SemiBold, Ui.Text1));
            var help = Ui.T(s.Help, 11.5, FontWeights.Normal, Ui.Text3, true);
            help.Margin = new Thickness(0, 3, 0, 0);
            texts.Children.Add(help);
            g.Children.Add(texts);

            FrameworkElement control;
            if (cur == null)
            {
                control = Ui.T("Not in this plan", 11.5, FontWeights.Normal, Ui.Text3);
            }
            else if (s.Kind == Kind.Choice)
            {
                int idx = Array.IndexOf(s.Values, cur.Value);
                var seg = new Segmented(s.Choices, idx);
                seg.Picked += i =>
                {
                    if (PowerApi.Write(scheme, s.Sub, s.Id, s.Values[i])) Host.Status(s.Label + ": " + s.Choices[i]);
                    else { seg.Selected = idx; Host.Error("Could not change " + s.Label); }
                    idx = seg.Selected;
                };
                control = seg;
            }
            else
            {
                uint shown = s.Kind == Kind.Minutes ? cur.Value / 60 : cur.Value;
                var box = Ui.NumberBox(shown.ToString(CultureInfo.InvariantCulture), 64);
                var unit = Ui.T(s.Kind == Kind.Percent ? "%" : "min", 12, FontWeights.Normal, Ui.Text2);
                unit.VerticalAlignment = VerticalAlignment.Center;
                unit.Margin = new Thickness(8, 0, 0, 0);
                string last = box.Text;
                Action apply = delegate
                {
                    if (box.Text == last) return;
                    uint v;
                    if (!uint.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out v) || (s.Kind == Kind.Percent && v > 100))
                    {
                        Host.Error(s.Kind == Kind.Percent ? "Enter a number from 0 to 100." : "Enter a whole number of minutes.");
                        box.Text = last;
                        return;
                    }
                    uint raw = s.Kind == Kind.Minutes ? v * 60 : v;
                    if (PowerApi.Write(scheme, s.Sub, s.Id, raw)) { last = box.Text; Host.Status(s.Label + ": " + box.Text + (s.Kind == Kind.Percent ? "%" : " min")); }
                    else { box.Text = last; Host.Error("Could not change " + s.Label); }
                };
                box.KeyDown += delegate (object o, KeyEventArgs e) { if (e.Key == Key.Enter) apply(); };
                box.LostFocus += delegate { apply(); };
                var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(box);
                row.Children.Add(unit);
                control = row;
            }
            control.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(Ui.Put(control, 1));

            var card = Ui.Card(g, new Thickness(16, 12, 14, 12));
            card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }
    }
}
