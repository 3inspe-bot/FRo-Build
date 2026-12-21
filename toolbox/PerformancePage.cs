// FRo Toolbox, by F4RIS: Performance. MSI mode, interrupt priority and CPU affinity per device.
//
// Uses the documented per-device keys Windows reads at boot:
//   Enum\<device>\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties  MSISupported
//   Enum\<device>\Device Parameters\Interrupt Management\Affinity Policy  DevicePolicy, AssignmentSetOverride, DevicePriority
// MSI is offered only for devices whose driver says they support it (the key exists), so a
// device that can't do MSI is never switched to it. Every change takes effect after a restart.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace FRoToolbox
{
    class PerformancePage : ToolPage
    {
        public override string Title { get { return "Performance"; } }
        public override string Subtitle { get { return "MSI mode, interrupt priority and which CPU cores handle each device. Changes apply after a restart."; } }
        public override string Glyph { get { return "\uEC4A"; } }

        const int IrqPolicySpecifiedProcessors = 4;

        class Device
        {
            public string Id, Name, Class, Kind;
            public bool MsiSupported, MsiOn;
            public int Priority;     // 0 default, 1 low, 2 normal, 3 high
            public ulong Mask;       // 0 = Windows decides
            public string Key { get { return @"SYSTEM\CurrentControlSet\Enum\" + Id + @"\Device Parameters\Interrupt Management"; } }
        }

        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Display", "Graphics" }, { "Net", "Network" }, { "USB", "USB" }, { "MEDIA", "Audio" },
            { "SCSIAdapter", "Storage" }, { "HDC", "Storage" }
        };
        static readonly string[] Order = { "Graphics", "Network", "USB", "Audio", "Storage" };

        StackPanel list;
        int cores;

        protected override UIElement Build()
        {
            cores = Math.Min(Environment.ProcessorCount, 64);
            var stack = new StackPanel { Margin = new Thickness(30, 0, 30, 24) };

            var note = Ui.Columns(Ui.Auto, Ui.Star, Ui.Auto);
            var ic = Ui.Icon("\uE946", 14, Ui.Accent);
            ic.Margin = new Thickness(0, 0, 12, 0);
            note.Children.Add(ic);
            note.Children.Add(Ui.Put(Ui.T("Change one device at a time, restart, and check it. \"Default\" puts any setting back the way Windows had it.", 12, FontWeights.Normal, Ui.Text2, true), 1));
            note.Children.Add(Ui.Put(Ui.SmallButton("Refresh", Reload), 2));
            var noteCard = Ui.Card(note, new Thickness(14, 10, 10, 10));
            noteCard.Margin = new Thickness(0, 0, 0, 12);
            stack.Children.Add(noteCard);

            list = new StackPanel();
            stack.Children.Add(list);
            return Ui.Scroll(stack);
        }

        protected override void FirstShow() { Reload(); }

        async void Reload()
        {
            list.Children.Clear();
            list.Children.Add(Ui.T("Reading devices\u2026", 12.5, FontWeights.Normal, Ui.Text2));
            Host.Status("Reading devices\u2026");
            List<Device> devs = await Task.Run(() => Read());
            list.Children.Clear();
            foreach (string kind in Order)
            {
                var group = devs.Where(d => d.Kind == kind).ToList();
                if (group.Count == 0) continue;
                var h = Ui.T(kind, 12, FontWeights.SemiBold, Ui.Text2);
                h.Margin = new Thickness(2, 10, 0, 8);
                list.Children.Add(h);
                foreach (var d in group) list.Children.Add(Row(d));
            }
            if (devs.Count == 0) list.Children.Add(Ui.T("No devices found.", 12.5, FontWeights.Normal, Ui.Text2));
            Host.Status("Ready");
        }

        static List<Device> Read()
        {
            var devs = new List<Device>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'PCI%'"))
                    foreach (ManagementBaseObject o in s.Get())
                    {
                        string id = Convert.ToString(o["PNPDeviceID"]);
                        if (string.IsNullOrEmpty(id)) continue;
                        string cls = Sys.ReadString(Sys.Hklm, @"SYSTEM\CurrentControlSet\Enum\" + id, "Class") ?? "";
                        string kind;
                        if (!Kinds.TryGetValue(cls, out kind)) continue;
                        var d = new Device { Id = id, Name = Convert.ToString(o["Name"]), Class = cls, Kind = kind };
                        LoadState(d);
                        devs.Add(d);
                    }
            }
            catch (Exception) { }
            return devs.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static void LoadState(Device d)
        {
            try
            {
                using (var msi = Sys.Hklm.OpenSubKey(d.Key + @"\MessageSignaledInterruptProperties"))
                {
                    d.MsiSupported = msi != null;
                    d.MsiOn = msi != null && Convert.ToString(msi.GetValue("MSISupported")) == "1";
                }
                using (var aff = Sys.Hklm.OpenSubKey(d.Key + @"\Affinity Policy"))
                {
                    if (aff == null) return;
                    int pr;
                    if (int.TryParse(Convert.ToString(aff.GetValue("DevicePriority")), out pr) && pr >= 0 && pr <= 3) d.Priority = pr;
                    if (Convert.ToString(aff.GetValue("DevicePolicy")) == IrqPolicySpecifiedProcessors.ToString())
                    {
                        var b = aff.GetValue("AssignmentSetOverride") as byte[];
                        if (b != null)
                        {
                            var full = new byte[8];
                            Array.Copy(b, full, Math.Min(8, b.Length));
                            d.Mask = BitConverter.ToUInt64(full, 0);
                        }
                    }
                }
            }
            catch (Exception) { }
        }

        static RegistryKey Open(string path)
        {
            return Sys.Hklm.CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree);
        }

        void Saved(string what, Device d)
        {
            Host.Status(what + " for " + d.Name + ". Restart to apply.");
            Host.NeedRestart("Restart Windows to apply the device changes.");
        }

        UIElement Row(Device d)
        {
            var stack = new StackPanel();

            var head = Ui.Columns(Ui.Star, Ui.Auto);
            var texts = new StackPanel();
            texts.Children.Add(Ui.T(d.Name, 13, FontWeights.SemiBold, Ui.Text1));
            var id = Ui.T(d.Id, 10.5, FontWeights.Normal, Ui.Text3);
            id.Margin = new Thickness(0, 3, 0, 0);
            id.ToolTip = d.Id;
            texts.Children.Add(id);
            head.Children.Add(texts);
            head.Children.Add(Ui.Put(Ui.Badge(d.Kind, Ui.Accent, Ui.AccentDim), 1));
            stack.Children.Add(head);

            var controls = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };

            // MSI mode
            var msiBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 28, 8) };
            msiBox.Children.Add(Label("MSI mode"));
            if (d.MsiSupported)
            {
                var tg = new Toggle(d.MsiOn);
                tg.Changed += on =>
                {
                    try
                    {
                        using (var k = Open(d.Key + @"\MessageSignaledInterruptProperties")) k.SetValue("MSISupported", on ? 1 : 0, RegistryValueKind.DWord);
                        d.MsiOn = on;
                        Saved(on ? "MSI mode on" : "MSI mode off", d);
                    }
                    catch (Exception ex) { tg.On = !on; Host.Error("Could not change MSI mode: " + ex.Message); }
                };
                msiBox.Children.Add(tg);
            }
            else msiBox.Children.Add(Ui.T("Not supported by its driver", 11.5, FontWeights.Normal, Ui.Text3));
            controls.Children.Add(msiBox);

            // Priority
            var prBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 28, 8) };
            prBox.Children.Add(Label("Priority"));
            var pr = new Segmented(new[] { "Default", "Low", "Normal", "High" }, d.Priority);
            pr.Picked += i =>
            {
                try
                {
                    using (var k = Open(d.Key + @"\Affinity Policy"))
                    {
                        if (i == 0) k.DeleteValue("DevicePriority", false);
                        else k.SetValue("DevicePriority", i, RegistryValueKind.DWord);
                    }
                    d.Priority = i;
                    Saved("Priority set", d);
                }
                catch (Exception ex) { pr.Selected = d.Priority; Host.Error("Could not change priority: " + ex.Message); }
            };
            prBox.Children.Add(pr);
            controls.Children.Add(prBox);

            // CPU affinity
            var afBox = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            afBox.Children.Add(Label("CPU cores"));
            var af = new Segmented(new[] { "Default", "Choose" }, d.Mask == 0 ? 0 : 1);
            afBox.Children.Add(af);
            controls.Children.Add(afBox);
            stack.Children.Add(controls);

            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 0), Visibility = d.Mask == 0 ? Visibility.Collapsed : Visibility.Visible };
            var chipList = new List<Border>();
            for (int c = 0; c < cores; c++)
            {
                int core = c;
                var chip = new Border
                {
                    Width = 38, Height = 28,
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Child = Ui.T(core.ToString(), 11.5, FontWeights.SemiBold, Ui.Text2)
                };
                ((TextBlock)chip.Child).HorizontalAlignment = HorizontalAlignment.Center;
                ((TextBlock)chip.Child).VerticalAlignment = VerticalAlignment.Center;
                chip.ToolTip = "CPU " + core;
                chip.MouseLeftButtonUp += delegate
                {
                    ulong bit = 1UL << core;
                    ulong mask = d.Mask ^ bit;
                    if (WriteMask(d, mask)) Paint(chipList, d.Mask);
                };
                chipList.Add(chip);
                chips.Children.Add(chip);
            }
            Paint(chipList, d.Mask);
            stack.Children.Add(chips);

            af.Picked += i =>
            {
                if (i == 0)
                {
                    if (WriteMask(d, 0)) { chips.Visibility = Visibility.Collapsed; Paint(chipList, 0); }
                    else af.Selected = 1;
                }
                else
                {
                    chips.Visibility = Visibility.Visible;
                    Host.Status("Pick the cores for " + d.Name + ". Nothing changes until you pick one.");
                }
            };

            var card = Ui.Card(stack, new Thickness(16, 12, 16, 10));
            card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }

        // 0 = back to Windows' choice.
        bool WriteMask(Device d, ulong mask)
        {
            try
            {
                using (var k = Open(d.Key + @"\Affinity Policy"))
                {
                    if (mask == 0)
                    {
                        k.DeleteValue("DevicePolicy", false);
                        k.DeleteValue("AssignmentSetOverride", false);
                    }
                    else
                    {
                        k.SetValue("DevicePolicy", IrqPolicySpecifiedProcessors, RegistryValueKind.DWord);
                        k.SetValue("AssignmentSetOverride", BitConverter.GetBytes(mask), RegistryValueKind.Binary);
                    }
                }
                d.Mask = mask;
                Saved(mask == 0 ? "CPU cores back to default" : "CPU cores set", d);
                return true;
            }
            catch (Exception ex)
            {
                Host.Error("Could not change CPU cores: " + ex.Message);
                return false;
            }
        }

        static void Paint(List<Border> chips, ulong mask)
        {
            for (int i = 0; i < chips.Count; i++)
            {
                bool on = (mask & (1UL << i)) != 0;
                chips[i].Background = on ? Ui.AccentDim : Ui.Field;
                chips[i].BorderBrush = on ? Ui.Accent : Ui.Line;
                ((TextBlock)chips[i].Child).Foreground = on ? Ui.Accent : Ui.Text2;
            }
        }

        static TextBlock Label(string text)
        {
            var t = Ui.T(text, 12, FontWeights.Medium, Ui.Text2);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(0, 0, 12, 0);
            return t;
        }
    }
}
