// FRo Update, by F4RIS: updates the FRo apps to the newest FRo build
// (https://github.com/3inspe-bot/FRo-Build/releases): the original apps' newest code with the
// FRo changes, built on GitHub, so that each app stays FRo. It is a program of its own, not installed
// with the apps: FRo-Update.exe on the FRo releases page, run when you want to update (FRo Strong as
// well). It never runs by itself, and the apps have no update button of their own.
//
// Opened, it does it all by itself: it looks for the newest FRo build, updates every installed FRo app
// that has a newer one (or that is not as FRo installed it), checks each one, and says so. There is
// nothing to choose. When all is well it closes by itself after a few seconds; otherwise it stays open
// with what went wrong.
//
// The newest build of an app is the highest-numbered FRo build that has it: a published release
// (build-N) or a test build (test-N) (earlier, an automatic build, auto-N); the numbers are GitHub's run
// numbers, so a higher one is always newer. Builds older than FRo Update itself (FirstBuild) are
// never offered: their FRo Install cannot record a build, and their apps predate it. FRo Install
// (FRo-Install.ps1 of that build) installs it, and records the build in HKLM\SOFTWARE\FRo\Apps.
//
// Compiled on GitHub, for the releases page, with the .NET Framework's C# compiler (C# 5).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FRo
{
    class AppInfo
    {
        public string Key, Name;
        public bool Installed;
        public string InstalledTag;   // null: installed before FRo Update kept a record
        public string TargetTag;      // null: no build has it
        public string TargetDate;
        public string Problem;        // the check-up: null when the app matches what FRo installed
        public CheckBox Box;
        public Label State;
    }

    class Release
    {
        public string Tag, Date;
        public int Number;
        public HashSet<string> Assets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string app = null;
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], "--app", StringComparison.OrdinalIgnoreCase)) app = args[i + 1];

            // As administrator: the installers write to Program Files and HKLM
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    var psi = new ProcessStartInfo(Application.ExecutablePath, app != null ? "--app " + app : "");
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception) { }
                return;
            }
            // One window: a second start brings nothing new (the first one is already checking)
            bool first;
            using (var m = new Mutex(true, "Local\\FRo.Update", out first))
            {
                if (!first) return;
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new UpdateForm(app));
            }
        }
    }

    class UpdateForm : Form
    {
        const string Repo = "3inspe-bot/FRo-Build";
        static readonly Color Back = Color.FromArgb(12, 12, 12);
        static readonly Color Card = Color.FromArgb(24, 24, 24);
        static readonly Color Line = Color.FromArgb(40, 40, 40);
        static readonly Color Text1 = Color.FromArgb(236, 236, 236);
        static readonly Color Text2 = Color.FromArgb(150, 150, 150);
        static readonly Color Accent = Color.FromArgb(76, 194, 255);
        static readonly Color Good = Color.FromArgb(108, 203, 95);
        static readonly Color Bad = Color.FromArgb(255, 110, 110);

        readonly string asked;
        readonly List<AppInfo> apps = new List<AppInfo>();
        readonly Label status;
        readonly Panel list;
        readonly TextBox log;
        readonly Button update, close;
        bool busy;
        string afterUpdate;      // the check-up after an update, shown once by ShowResult
        bool afterUpdateOk;
        bool updateStarted;      // the update runs once, right after the first check

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public UpdateForm(string askedApp)
        {
            asked = askedApp;
            Text = "FRo Update";
            BackColor = Back;
            ForeColor = Text1;
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(600, 560);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var title = new Label { Text = "FRo Update", Font = new Font("Segoe UI Semibold", 20f), AutoSize = true, Location = new Point(24, 18), ForeColor = Text1 };
            var by = new Label { Text = "by F4RIS", AutoSize = true, Location = new Point(28, 62), ForeColor = Text2 };
            status = new Label { Text = "Looking for the newest FRo build…", AutoSize = false, Location = new Point(28, 92), Size = new Size(548, 22), ForeColor = Text2 };

            list = new Panel { Location = new Point(24, 122), Size = new Size(552, 6 * 46 + 2), BackColor = Line };

            log = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                BackColor = Card, ForeColor = Text2, BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 8.5f), Location = new Point(24, 412), Size = new Size(552, 88)
            };

            // (no Update button: FRo Update updates everything it finds by itself)
            update = MakeButton("Update", true);
            update.Visible = false;
            close = MakeButton("Close", false);
            close.Location = new Point(476, 512);
            close.Click += delegate { Close(); };

            Controls.AddRange(new Control[] { title, by, status, list, log, update, close });

            AddApp("TManager", "FRo TManager");
            AddApp("Files", "FRo Files");
            AddApp("Photos", "FRo Photos");
            AddApp("Notes", "FRo Notes");
            AddApp("Player", "FRo Player");
            AddApp("Mods", "FRo Mods");

            Shown += delegate { Check(); };
            FormClosing += delegate (object s, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;   // a dark title bar (Windows 10 2004 and later)
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch (Exception) { }
        }

        Button MakeButton(string text, bool accent)
        {
            var b = new Button
            {
                Text = text, Size = new Size(100, 34), FlatStyle = FlatStyle.Flat,
                BackColor = accent ? Accent : Card, ForeColor = accent ? Color.Black : Text1,
                Font = new Font("Segoe UI Semibold", 9.5f), Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = accent ? 0 : 1;
            b.FlatAppearance.BorderColor = Line;
            b.EnabledChanged += delegate
            {
                b.BackColor = b.Enabled ? (accent ? Accent : Card) : Color.FromArgb(36, 36, 36);
                b.ForeColor = b.Enabled ? (accent ? Color.Black : Text1) : Text2;
            };
            return b;
        }

        void AddApp(string key, string name)
        {
            var a = new AppInfo { Key = key, Name = name };
            int y = 1 + apps.Count * 46;
            var row = new Panel { Location = new Point(1, y), Size = new Size(550, 45), BackColor = Card };
            // (the box is not shown: it only marks what is updated, which FRo Update decides)
            a.Box = new CheckBox { Location = new Point(14, 13), Size = new Size(20, 20), BackColor = Card, Enabled = false, Visible = false };
            var n = new Label { Text = name, Location = new Point(16, 6), AutoSize = true, ForeColor = Text1, Font = new Font("Segoe UI Semibold", 10f) };
            a.State = new Label { Text = "…", Location = new Point(16, 25), Size = new Size(520, 16), ForeColor = Text2, Font = new Font("Segoe UI", 8.5f) };
            row.Controls.AddRange(new Control[] { a.Box, n, a.State });
            list.Controls.Add(row);
            apps.Add(a);
        }

        void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            if (line == null) return;
            log.AppendText(line.TrimEnd() + "\r\n");
        }

        void RefreshButton()
        {
            update.Enabled = !busy && apps.Any(a => a.Box.Checked && a.Box.Enabled);
        }

        // ------------------------------------------------------------------ what is installed

        static string InstalledTag(string key)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\FRo\Apps"))
            {
                var v = k == null ? null : k.GetValue(key) as string;
                return string.IsNullOrEmpty(v) ? null : v;
            }
        }

        static bool HasPackage(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                return k != null && k.GetSubKeyNames().Any(s => s.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase));
        }

        static bool HasUninstallEntry(string name)
        {
            foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                    using (var k = root.OpenSubKey(path))
                    {
                        if (k == null) continue;
                        foreach (var s in k.GetSubKeyNames())
                            using (var e = k.OpenSubKey(s))
                            {
                                var d = e == null ? null : e.GetValue("DisplayName") as string;
                                if (d != null && d.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                            }
                    }
            return false;
        }

        static bool IsInstalled(string key)
        {
            return InstalledTag(key) != null || OnDisk(key);
        }

        static bool OnDisk(string key)
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            switch (key)
            {
                case "TManager": return HasUninstallEntry("FRo TManager");
                case "Files": return File.Exists(Path.Combine(local, @"Programs\FRo Files\FRoFiles.exe"));
                case "Photos": return File.Exists(Path.Combine(pf, @"FRo Photos\FRoPhotos.exe"));
                case "Notes": return HasPackage("FRo.Notes");
                case "Player": return HasPackage("FRo.Player");
                case "Mods": return File.Exists(Path.Combine(pf, @"FRo Mods\FRoMods.exe"));
            }
            return false;
        }

        static string Recorded(string name)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\FRo\Apps"))
                return k == null ? null : k.GetValue(name) as string;
        }

        // The check-up: null when the app on this PC is the one FRo Install put there for its build,
        // or else what is wrong. FRo Install keeps the exe it installed and its SHA-256, so an exe
        // replaced afterwards (by an original app's own updater, say) shows here.
        static string Verify(string key)
        {
            if (!OnDisk(key)) return "it is not on this PC";
            string exe = Recorded(key + ".Exe"), want = Recorded(key + ".Sha256");
            if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(want)) return null;   // a package, or an older FRo Install
            if (!File.Exists(exe)) return "its program file is missing (" + exe + ")";
            try
            {
                using (var sha = SHA256.Create())
                using (var f = File.OpenRead(exe))
                    if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != want.ToLowerInvariant())
                        return "its program file was changed after FRo installed it";
            }
            catch (Exception e) { return "its program file can't be read: " + e.Message; }
            return null;
        }

        static int Number(string tag)
        {
            var m = tag == null ? null : Regex.Match(tag, @"^(?:test|build|auto)-(\d+)$");
            return m != null && m.Success ? int.Parse(m.Groups[1].Value) : -1;
        }

        // ------------------------------------------------------------------ the newest builds

        static string Get(string url)
        {
            using (var w = new WebClient())
            {
                w.Headers[HttpRequestHeader.UserAgent] = "FRo-Update";
                w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                w.Encoding = Encoding.UTF8;
                return w.DownloadString(url);
            }
        }

        static Release ToRelease(Dictionary<string, object> r)
        {
            var rel = new Release { Tag = r["tag_name"] as string };
            rel.Number = Number(rel.Tag);
            object d;
            if (r.TryGetValue("published_at", out d) && d is string)
            {
                DateTime t;
                if (DateTime.TryParse((string)d, out t)) rel.Date = t.ToLocalTime().ToString("yyyy-MM-dd");
            }
            object assets;
            if (r.TryGetValue("assets", out assets) && assets is ArrayList)
                foreach (Dictionary<string, object> a in (ArrayList)assets) rel.Assets.Add(a["name"] as string);
            return rel;
        }

        // The first FRo build with FRo Update (test-10): nothing older is ever installed by it.
        const int FirstBuild = 10;

        // The candidates: every FRo build (build-N, test-N, auto-N) from FirstBuild on, each with FRo Install
        static List<Release> Candidates()
        {
            var json = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
            var found = new List<Release>();
            for (int page = 1; page <= 4; page++)
            {
                var list = json.Deserialize<ArrayList>(Get("https://api.github.com/repos/" + Repo + "/releases?per_page=100&page=" + page));
                foreach (Dictionary<string, object> r in list)
                {
                    if (r["draft"] is bool && (bool)r["draft"]) continue;
                    var rel = ToRelease(r);
                    if (rel.Number >= FirstBuild && found.All(f => f.Tag != rel.Tag)) found.Add(rel);
                }
                if (list.Count < 100) break;
            }
            return found.Where(f => f.Assets.Contains("FRo-Installer.zip") && f.Assets.Contains("SHA256SUMS.txt")).ToList();
        }

        void Check()
        {
            busy = true;
            RefreshButton();
            status.Text = "Looking for the newest FRo build…";
            status.ForeColor = Text2;
            Task.Factory.StartNew(() =>
            {
                List<Release> builds = null;
                string error = null;
                try { builds = Candidates(); }
                catch (Exception e) { error = e.Message; }
                foreach (var a in apps)
                {
                    a.Installed = IsInstalled(a.Key);
                    a.InstalledTag = InstalledTag(a.Key);
                    a.Problem = a.Installed && a.InstalledTag != null ? Verify(a.Key) : null;
                    a.TargetTag = null;
                    if (builds == null) continue;
                    var best = builds.Where(b => b.Assets.Contains("FRo-" + a.Key + ".zip")).OrderByDescending(b => b.Number).FirstOrDefault();
                    if (best != null) { a.TargetTag = best.Tag; a.TargetDate = best.Date; }
                }
                BeginInvoke(new Action(() => ShowResult(builds, error)));
            });
        }

        void ShowResult(List<Release> builds, string error)
        {
            busy = false;
            if (error != null)
            {
                status.Text = "Could not reach GitHub: " + error;
                status.ForeColor = Bad;
            }
            else
            {
                var newest = builds.OrderByDescending(b => b.Number).FirstOrDefault();
                status.Text = newest == null ? "No FRo build is published yet." : "Newest FRo build: " + newest.Tag + (newest.Date != null ? "  ·  " + newest.Date : "");
                status.ForeColor = Text2;
            }
            foreach (var a in apps)
            {
                a.Box.Checked = false;
                a.Box.Enabled = false;
                a.State.ForeColor = Text2;
                if (!a.Installed) { a.State.Text = "Not installed"; continue; }
                string have = a.InstalledTag ?? "not known";
                if (a.TargetTag == null) { a.State.Text = "Installed: " + have + "  ·  no FRo build to update to"; continue; }
                if (a.InstalledTag != null && a.Problem != null)
                {
                    // the record says it's current, but the app on disk is not the one FRo installed: put back
                    a.Box.Enabled = true;
                    a.Box.Checked = true;
                    a.State.Text = "Not as FRo installed it (" + a.Problem + ")  →  reinstall " + a.TargetTag;
                    a.State.ForeColor = Bad;
                    continue;
                }
                if (a.InstalledTag != null && (a.InstalledTag == a.TargetTag || Number(a.InstalledTag) > Number(a.TargetTag)))
                {
                    a.State.Text = "Up to date  ·  " + a.InstalledTag;
                    a.State.ForeColor = Good;
                    continue;
                }
                a.Box.Enabled = true;
                if (a.InstalledTag == null)
                {
                    // installed before FRo Update kept a record (FRo Playbook 1.1.1 and older), so older than any build
                    // with one: ticked, as its own update button may still install the original app
                    a.State.Text = "Update: an older FRo build  →  " + a.TargetTag + (a.TargetDate != null ? " (" + a.TargetDate + ")" : "");
                    a.State.ForeColor = Accent;
                    a.Box.Checked = true;
                }
                else
                {
                    a.State.Text = "Update: " + a.InstalledTag + "  →  " + a.TargetTag + (a.TargetDate != null ? " (" + a.TargetDate + ")" : "");
                    a.State.ForeColor = Accent;
                    a.Box.Checked = true;
                }
            }
            RefreshButton();
            if (afterUpdate != null)
            {
                status.Text = afterUpdate;
                status.ForeColor = afterUpdateOk ? Good : Bad;
                afterUpdate = null;
                if (afterUpdateOk) CloseSoon();
            }
            else if (error == null && apps.All(a => !a.Box.Enabled))
            {
                status.Text = "Everything installed is up to date ✓";
                status.ForeColor = Good;
                CloseSoon();
            }
            else if (error == null && !updateStarted)
            {
                // the first check found something: it is updated now, all of it
                updateStarted = true;
                status.Text = "Updating " + string.Join(", ", apps.Where(a => a.Box.Checked && a.Box.Enabled).Select(a => a.Name)) + "…";
                status.ForeColor = Accent;
                BeginInvoke(new Action(StartUpdate));
            }
        }

        // All went well: the window closes by itself a few seconds later
        void CloseSoon()
        {
            var t = new System.Windows.Forms.Timer { Interval = 5000 };
            t.Tick += delegate { t.Stop(); if (!busy) Close(); };
            t.Start();
        }

        // ------------------------------------------------------------------ updating

        void StartUpdate()
        {
            var picked = apps.Where(a => a.Box.Checked && a.Box.Enabled).ToList();
            if (picked.Count == 0) return;
            busy = true;
            RefreshButton();
            close.Enabled = false;
            foreach (var a in apps) a.Box.Enabled = false;
            log.Clear();
            Task.Factory.StartNew(() =>
            {
                bool tmanagerWasOpen = Process.GetProcessesByName("FRoTManager").Length > 0;
                foreach (var group in picked.GroupBy(a => a.TargetTag))
                {
                    try { Install(group.Key, group.Select(a => a.Key).ToList()); }
                    catch (Exception e) { Log("[failed] " + e.Message); }
                }
                // FRo TManager was closed for its update: it is opened again, as the user (through Explorer)
                if (tmanagerWasOpen && picked.Any(a => a.Key == "TManager") && Process.GetProcessesByName("FRoTManager").Length == 0)
                {
                    var exe = FindTManager();
                    if (exe != null) try { Process.Start("explorer.exe", "\"" + exe + "\""); } catch (Exception) { }
                }
                // The check-up: each app is checked against the build it was updated to
                Log("");
                Log("Checking the updated apps…");
                var bad = new List<string>();
                foreach (var a in picked)
                {
                    string have = InstalledTag(a.Key);
                    string problem = have != a.TargetTag ? "FRo Install did not finish it (" + (have ?? "no build recorded") + ")" : Verify(a.Key);
                    if (problem == null) Log("  ✓ " + a.Name + ": " + a.TargetTag + ", checked");
                    else { Log("  ✗ " + a.Name + ": " + problem); bad.Add(a.Name); }
                }
                BeginInvoke(new Action(() =>
                {
                    close.Enabled = true;
                    afterUpdate = bad.Count == 0
                        ? "Updated ✓  " + string.Join(", ", picked.Select(a => a.Name)) + " match the FRo build"
                        : "Not updated: " + string.Join(", ", bad) + "  (log: C:\\FRo\\logs)";
                    afterUpdateOk = bad.Count == 0;
                    Check();
                }));
            });
        }

        static string FindTManager()
        {
            foreach (var dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Programs" })
                foreach (var name in new[] { "FRo TManager", "FRoTManager" })
                {
                    var p = Path.Combine(Path.Combine(dir, name), "FRoTManager.exe");
                    if (File.Exists(p)) return p;
                }
            return null;
        }

        void Install(string tag, List<string> keys)
        {
            string url = "https://github.com/" + Repo + "/releases/download/" + tag;
            string work = Path.Combine(Path.GetTempPath(), "FRo-Update-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(work);
            try
            {
                string zip = Path.Combine(work, "FRo-Installer.zip");
                Log("Downloading FRo Install of " + tag + "…");
                using (var w = new WebClient())
                {
                    w.Headers[HttpRequestHeader.UserAgent] = "FRo-Update";
                    w.DownloadFile(url + "/FRo-Installer.zip", zip);
                    // The same file as the build lists in SHA256SUMS.txt
                    var sums = w.DownloadString(url + "/SHA256SUMS.txt");
                    var line = sums.Split('\n').FirstOrDefault(l => Regex.IsMatch(l, @"\sFRo-Installer\.zip\s*$"));
                    string want = line == null ? "" : Regex.Split(line.Trim(), @"\s+")[0].ToLowerInvariant();
                    string have;
                    using (var sha = SHA256.Create())
                    using (var f = File.OpenRead(zip))
                        have = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                    if (want.Length == 0 || want != have) throw new Exception("FRo-Installer.zip does not match SHA256SUMS.txt");
                }
                string dir = Path.Combine(work, "installer");
                Directory.CreateDirectory(dir);
                Run("tar.exe", "-xf \"" + zip + "\" -C \"" + dir + "\"", false);
                string script = Path.Combine(dir, "FRo-Install.ps1");
                if (!File.Exists(script)) throw new Exception("FRo-Install.ps1 is missing from " + tag);
                Log("Installing " + string.Join(", ", keys) + " from " + tag + "…");
                // -Command, not -File: with -File, "-Apps Files,Notes" is one text, which the FRo Install of
                // earlier builds refused, so that none of the apps was updated
                Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"& '" + script.Replace("'", "''") + "' -Apps " + string.Join(",", keys) +
                    " -Release '" + url + "' -Tag '" + tag + "' -Update; exit $LASTEXITCODE\"", true);
            }
            finally
            {
                try { Directory.Delete(work, true); } catch (Exception) { }
            }
        }

        void Run(string exe, string arguments, bool showOutput)
        {
            var psi = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (s, e) => { if (showOutput && !string.IsNullOrWhiteSpace(e.Data)) Log(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Log(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                if (p.ExitCode != 0 && !showOutput) throw new Exception(exe + " failed (" + p.ExitCode + ")");
            }
        }
    }
}
