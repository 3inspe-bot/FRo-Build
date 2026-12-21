// FRo Toolbox, by F4RIS: Home. What is in the PC, and a temp-file cleaner.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace FRoToolbox
{
    class HomePage : ToolPage
    {
        public override string Title { get { return "Home"; } }
        public override string Subtitle { get { return "What is in this PC."; } }
        public override string Glyph { get { return "\uE80F"; } }

        class InfoCard { public TextBlock Value, Sub; }
        readonly Dictionary<string, InfoCard> cards = new Dictionary<string, InfoCard>();
        Border cleanButton;
        TextBlock cleanText;

        [DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        protected override UIElement Build()
        {
            var stack = new StackPanel { Margin = new Thickness(30, 0, 30, 24) };
            var grid = new UniformGrid { Columns = 2 };
            grid.Children.Add(MakeCard("os", "\uE7F8", "Windows"));
            grid.Children.Add(MakeCard("cpu", "\uE950", "Processor"));
            grid.Children.Add(MakeCard("gpu", "\uE7F4", "Graphics"));
            grid.Children.Add(MakeCard("ram", "\uE964", "Memory"));
            grid.Children.Add(MakeCard("board", "\uE839", "Motherboard"));
            grid.Children.Add(MakeCard("disk", "\uEDA2", "System drive"));
            stack.Children.Add(grid);

            // Temp-file cleaner
            var row = Ui.Columns(Ui.Auto, Ui.Star, Ui.Auto);
            var icon = Ui.Icon("\uE74D", 18, Ui.Accent);
            icon.Margin = new Thickness(0, 0, 14, 0);
            row.Children.Add(icon);
            var texts = new StackPanel();
            texts.Children.Add(Ui.T("Clean temporary files", 13.5, FontWeights.SemiBold, Ui.Text1));
            cleanText = Ui.T("Empties your temp folder and Windows' temp folder. Files in use are skipped.", 12, FontWeights.Normal, Ui.Text2, true);
            cleanText.Margin = new Thickness(0, 3, 12, 0);
            texts.Children.Add(cleanText);
            row.Children.Add(Ui.Put(texts, 1));
            cleanButton = Ui.PrimaryButton("Clean", Clean);
            row.Children.Add(Ui.Put(cleanButton, 2));
            var cleanCard = Ui.Card(row, new Thickness(18, 14, 14, 14));
            cleanCard.Margin = new Thickness(6, 8, 6, 0);
            stack.Children.Add(cleanCard);

            return Ui.Scroll(stack);
        }

        UIElement MakeCard(string key, string glyph, string label)
        {
            var s = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Ui.Icon(glyph, 14, Ui.Accent);
            ic.Margin = new Thickness(0, 0, 8, 0);
            head.Children.Add(ic);
            head.Children.Add(Ui.T(label, 12, FontWeights.Medium, Ui.Text2));
            s.Children.Add(head);
            var c = new InfoCard
            {
                Value = Ui.T("\u2026", 15, FontWeights.SemiBold, Ui.Text1, true),
                Sub = Ui.T("", 12, FontWeights.Normal, Ui.Text2, true)
            };
            c.Value.Margin = new Thickness(0, 10, 0, 0);
            c.Sub.Margin = new Thickness(0, 4, 0, 0);
            s.Children.Add(c.Value);
            s.Children.Add(c.Sub);
            cards[key] = c;
            var card = Ui.Card(s, new Thickness(18, 14, 18, 16));
            card.Margin = new Thickness(6);
            card.MinHeight = 108;
            return card;
        }

        protected override async void FirstShow()
        {
            Host.Status("Reading this PC\u2026");
            Dictionary<string, string[]> info = await Task.Run(() => Collect());
            foreach (var kv in info)
            {
                InfoCard c;
                if (!cards.TryGetValue(kv.Key, out c)) continue;
                c.Value.Text = kv.Value[0];
                c.Sub.Text = kv.Value[1];
            }
            Host.Status("Ready");
        }

        static IEnumerable<ManagementBaseObject> Wmi(string query)
        {
            var list = new List<ManagementBaseObject>();
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                    foreach (ManagementBaseObject o in s.Get()) list.Add(o);
            }
            catch (Exception) { }
            return list;
        }

        static string Str(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; return v == null ? "" : v.ToString().Trim(); }
            catch (Exception) { return ""; }
        }

        static double Num(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; return v == null ? 0 : Convert.ToDouble(v); }
            catch (Exception) { return 0; }
        }

        static Dictionary<string, string[]> Collect()
        {
            var d = new Dictionary<string, string[]>();

            // Windows
            try
            {
                const string nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                string product = Sys.ReadString(Sys.Hklm, nt, "ProductName") ?? "Windows";
                string build = Sys.ReadString(Sys.Hklm, nt, "CurrentBuildNumber") ?? "";
                string ubr = Sys.ReadString(Sys.Hklm, nt, "UBR") ?? "";
                string ver = Sys.ReadString(Sys.Hklm, nt, "DisplayVersion") ?? Sys.ReadString(Sys.Hklm, nt, "ReleaseId") ?? "";
                int b;
                if (int.TryParse(build, out b) && b >= 22000) product = product.Replace("Windows 10", "Windows 11");
                var up = TimeSpan.FromMilliseconds(GetTickCount64());
                string upText = up.TotalDays >= 1 ? string.Format("{0}d {1}h", (int)up.TotalDays, up.Hours) : string.Format("{0}h {1}m", up.Hours, up.Minutes);
                d["os"] = new[] { product, "Version " + ver + "  \u2022  Build " + build + (ubr.Length > 0 ? "." + ubr : "") + "  \u2022  Up " + upText };
            }
            catch (Exception) { }

            // Processor
            foreach (var p in Wmi("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
            {
                double mhz = Num(p, "MaxClockSpeed");
                d["cpu"] = new[]
                {
                    Str(p, "Name"),
                    string.Format("{0} cores  \u2022  {1} threads  \u2022  {2:0.0} GHz base", Num(p, "NumberOfCores"), Num(p, "NumberOfLogicalProcessors"), mhz / 1000.0)
                };
                break;
            }

            // Graphics: names and memory from the display-adapter driver keys (WMI caps memory at 4 GB).
            var gpus = new List<string>();
            var gpuSubs = new List<string>();
            try
            {
                using (var cls = Sys.Hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls != null)
                        foreach (string sub in cls.GetSubKeyNames())
                        {
                            if (sub.Length != 4) continue;
                            try
                            {
                                using (var k = cls.OpenSubKey(sub))
                                {
                                    if (k == null) continue;
                                    string name = Convert.ToString(k.GetValue("DriverDesc"));
                                    if (string.IsNullOrEmpty(name) || name.Contains("Basic Display") || name.Contains("Basic Render")) continue;
                                    double mem = MemValue(k.GetValue("HardwareInformation.qwMemorySize"));
                                    if (mem <= 0) mem = MemValue(k.GetValue("HardwareInformation.MemorySize"));
                                    string drv = Convert.ToString(k.GetValue("DriverVersion"));
                                    if (gpus.Contains(name)) continue;
                                    gpus.Add(name);
                                    gpuSubs.Add((mem > 0 ? Sys.FormatSize(mem) + " VRAM  \u2022  " : "") + "Driver " + drv);
                                }
                            }
                            catch (Exception) { }
                        }
                }
            }
            catch (Exception) { }
            if (gpus.Count > 0) d["gpu"] = new[] { string.Join(" + ", gpus), string.Join("   |   ", gpuSubs) };

            // Memory
            double total = 0, speed = 0; int sticks = 0;
            foreach (var m in Wmi("SELECT Capacity, ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
            {
                total += Num(m, "Capacity");
                speed = Math.Max(speed, Math.Max(Num(m, "ConfiguredClockSpeed"), Num(m, "Speed")));
                sticks++;
            }
            if (total > 0)
                d["ram"] = new[] { Sys.FormatSize(total), sticks + (sticks == 1 ? " stick" : " sticks") + (speed > 0 ? "  \u2022  " + speed + " MT/s" : "") };

            // Motherboard
            string board = "", bios = "";
            foreach (var m in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard")) { board = (Str(m, "Manufacturer") + " " + Str(m, "Product")).Trim(); break; }
            foreach (var m in Wmi("SELECT SMBIOSBIOSVersion FROM Win32_BIOS")) { bios = Str(m, "SMBIOSBIOSVersion"); break; }
            if (board.Length > 0) d["board"] = new[] { board, bios.Length > 0 ? "BIOS " + bios : "" };

            // System drive
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double used = drive.TotalSize - drive.TotalFreeSpace;
                d["disk"] = new[]
                {
                    drive.Name.TrimEnd('\\') + "  " + Sys.FormatSize(used) + " used of " + Sys.FormatSize(drive.TotalSize),
                    Sys.FormatSize(drive.TotalFreeSpace) + " free  \u2022  " + drive.DriveFormat
                };
            }
            catch (Exception) { }
            return d;
        }

        static double MemValue(object v)
        {
            if (v == null) return 0;
            if (v is long) return (long)v;
            if (v is int) return (uint)(int)v;
            var bytes = v as byte[];
            if (bytes != null)
            {
                if (bytes.Length >= 8) return BitConverter.ToUInt64(bytes, 0);
                if (bytes.Length >= 4) return BitConverter.ToUInt32(bytes, 0);
            }
            return 0;
        }

        async void Clean()
        {
            cleanButton.IsEnabled = false;
            Host.Status("Cleaning temporary files\u2026");
            long freed = await Task.Run(() =>
            {
                long sum = 0;
                foreach (string dir in new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") })
                    sum += EmptyFolder(dir);
                return sum;
            });
            cleanText.Text = "Freed " + Sys.FormatSize(freed) + ". Files in use were skipped.";
            Host.Status("Freed " + Sys.FormatSize(freed));
            cleanButton.IsEnabled = true;
        }

        static long EmptyFolder(string dir)
        {
            long sum = 0;
            if (!Directory.Exists(dir)) return 0;
            string[] files, dirs;
            try { files = Directory.GetFiles(dir); dirs = Directory.GetDirectories(dir); }
            catch (Exception) { return 0; }
            foreach (string f in files)
            {
                try
                {
                    var fi = new FileInfo(f);
                    long len = fi.Length;
                    if ((fi.Attributes & FileAttributes.ReadOnly) != 0) fi.Attributes = FileAttributes.Normal;
                    fi.Delete();
                    sum += len;
                }
                catch (Exception) { }
            }
            foreach (string sub in dirs)
            {
                try
                {
                    if ((new DirectoryInfo(sub).Attributes & FileAttributes.ReparsePoint) != 0) continue;   // don't follow links
                    sum += EmptyFolder(sub);
                    Directory.Delete(sub, false);
                }
                catch (Exception) { }
            }
            return sum;
        }
    }
}
