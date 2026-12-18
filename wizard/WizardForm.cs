// FRo Wizard main window. See FRo-Wizard.cs for what the program does.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;

namespace FRo
{
    class WizardForm : Form
    {
        static readonly Color Back = Color.FromArgb(12, 12, 12);
        static readonly Color Card = Color.FromArgb(24, 24, 24);
        static readonly Color Line = Color.FromArgb(40, 40, 40);
        static readonly Color Text1 = Color.FromArgb(236, 236, 236);
        static readonly Color Text2 = Color.FromArgb(150, 150, 150);
        static readonly Color Accent = Color.FromArgb(76, 194, 255);
        static readonly Color Good = Color.FromArgb(108, 203, 95);
        static readonly Color Bad = Color.FromArgb(255, 110, 110);

        readonly Label titleLabel, byLabel, descLabel, statusLabel, creditLabel;
        readonly Panel pagesPanel;
        readonly TextBox log;
        readonly ProgressBar progress;
        readonly Button openBtn, runBtn, closeBtn;

        Book book;
        string folder;                 // the extracted playbook folder
        Process core;
        bool busy;

        // option Name -> the control that holds its selection (CheckBox or RadioButton)
        readonly Dictionary<string, Control> optControls = new Dictionary<string, Control>();
        // page -> its container panel, for enable/disable by dependency
        readonly List<KeyValuePair<Page, Panel>> pagePanels = new List<KeyValuePair<Page, Panel>>();

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public WizardForm(string openPath)
        {
            Text = "FRo Wizard";
            BackColor = Back;
            ForeColor = Text1;
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 640);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            titleLabel = new Label { Text = "FRo Wizard", Font = new Font("Segoe UI Semibold", 20f), AutoSize = true, Location = new Point(24, 18), ForeColor = Text1 };
            byLabel = new Label { Text = "by F4RIS", AutoSize = true, Location = new Point(28, 62), ForeColor = Text2 };
            statusLabel = new Label { Text = "Open a playbook to begin.", AutoSize = false, Location = new Point(28, 90), Size = new Size(568, 22), ForeColor = Text2 };

            descLabel = new Label { AutoSize = false, Location = new Point(24, 116), Size = new Size(572, 54), ForeColor = Text2, Font = new Font("Segoe UI", 9f) };

            pagesPanel = new Panel { Location = new Point(24, 176), Size = new Size(572, 300), BackColor = Back, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };

            progress = new ProgressBar { Location = new Point(24, 486), Size = new Size(572, 6), Style = ProgressBarStyle.Continuous, Maximum = 100 };

            log = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                BackColor = Card, ForeColor = Text2, BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 8.5f), Location = new Point(24, 500), Size = new Size(572, 88)
            };

            creditLabel = new Label { Text = Config.CoreCredit, AutoSize = true, Location = new Point(24, 596), ForeColor = Color.FromArgb(110, 110, 110), Font = new Font("Segoe UI", 8f) };

            openBtn = MakeButton("Open playbook…", false);
            openBtn.Location = new Point(256, 596);
            openBtn.Size = new Size(120, 32);
            openBtn.Click += delegate { OpenPlaybook(); };

            runBtn = MakeButton("Run", true);
            runBtn.Location = new Point(384, 596);
            runBtn.Enabled = false;
            runBtn.Click += delegate { Run(); };

            closeBtn = MakeButton("Close", false);
            closeBtn.Location = new Point(496, 596);
            closeBtn.Click += delegate { Close(); };

            Controls.AddRange(new Control[] { titleLabel, byLabel, statusLabel, descLabel, pagesPanel, progress, log, creditLabel, openBtn, runBtn, closeBtn });

            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (busy) { e.Cancel = true; return; }
                CleanUp();
            };

            if (!string.IsNullOrEmpty(openPath) && File.Exists(openPath))
                Shown += delegate { LoadPlaybook(openPath); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch (Exception) { }
        }

        Button MakeButton(string text, bool accent)
        {
            var b = new Button
            {
                Text = text, Size = new Size(100, 32), FlatStyle = FlatStyle.Flat,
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

        void Status(string s, Color c) { statusLabel.Text = s; statusLabel.ForeColor = c; }
        void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            if (line == null) return;
            log.AppendText(line.TrimEnd() + "\r\n");
        }

        // ------------------------------------------------------------------ open & extract

        void OpenPlaybook()
        {
            using (var d = new OpenFileDialog())
            {
                d.Title = "Open an FRo playbook";
                d.Filter = "FRo playbook (*.apbx)|*.apbx|All files (*.*)|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) LoadPlaybook(d.FileName);
            }
        }

        void LoadPlaybook(string apbx)
        {
            try
            {
                CleanUp();
                Status("Opening " + Path.GetFileName(apbx) + "…", Text2);
                folder = Path.Combine(Path.GetTempPath(), "FRo-Wizard", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                Extract(apbx, folder);

                string conf = Path.Combine(folder, "playbook.conf");
                if (!File.Exists(conf))
                    throw new Exception("playbook.conf was not found in the file. Is this an FRo playbook?");

                book = PlaybookReader.Read(conf);
                ShowBook();
                Status("Ready. Choose your options, then Run.", Text1);
                runBtn.Enabled = true;
            }
            catch (Exception e)
            {
                Status("Could not open the playbook.", Bad);
                Log(e.Message);
                MessageBox.Show(this, e.Message, "FRo Wizard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                runBtn.Enabled = false;
            }
        }

        void Extract(string apbx, string dir)
        {
            string sevenZip = Path.Combine(AppDir(), "7za.exe");
            if (!File.Exists(sevenZip)) sevenZip = Path.Combine(AppDir(), "7z.exe");
            if (!File.Exists(sevenZip))
                throw new Exception("7za.exe is missing next to FRo Wizard, so the playbook cannot be extracted.");

            var psi = new ProcessStartInfo(sevenZip,
                "x \"" + apbx + "\" -o\"" + dir + "\" -p\"" + Config.PlaybookPassword + "\" -y -aoa")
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
                throw new Exception("Extracting the playbook failed (7-Zip " + p.ExitCode + ").\r\n" + err.Trim());
            }
        }

        static string AppDir() { return Path.GetDirectoryName(Application.ExecutablePath); }

        // ------------------------------------------------------------------ show the playbook

        void ShowBook()
        {
            titleLabel.Text = string.IsNullOrEmpty(book.Title) ? "FRo Wizard" : book.Title;
            byLabel.Text = string.IsNullOrEmpty(book.Username) ? "" : "by " + book.Username
                + (string.IsNullOrEmpty(book.Version) ? "" : "   \u2022   " + book.Version);
            descLabel.Text = string.IsNullOrEmpty(book.Description) ? book.ShortDescription : book.Description;

            pagesPanel.Controls.Clear();
            optControls.Clear();
            pagePanels.Clear();

            int y = 8;
            foreach (var page in book.Pages)
            {
                var panel = new Panel { Location = new Point(8, y), Size = new Size(540, 10), BackColor = Back, AutoSize = false };
                int py = 0;

                if (!string.IsNullOrEmpty(page.TopLine))
                {
                    var h = new Label { Text = page.TopLine, AutoSize = true, Location = new Point(0, py), ForeColor = Accent, Font = new Font("Segoe UI Semibold", 10f) };
                    panel.Controls.Add(h); py += 26;
                }

                if (page.Kind == "Checkbox")
                {
                    foreach (var o in page.Options)
                    {
                        var cb = new CheckBox { Text = o.Text, Checked = o.IsChecked, Enabled = o.IsEnabled, AutoSize = true, Location = new Point(4, py), ForeColor = Text1, Tag = o };
                        cb.CheckedChanged += delegate { Recompute(); };
                        panel.Controls.Add(cb);
                        if (!string.IsNullOrEmpty(o.Name)) optControls[o.Name] = cb;
                        py += 26;
                    }
                }
                else // Radio or RadioImage
                {
                    foreach (var o in page.Options)
                    {
                        bool def = o.Name == page.DefaultOption || (page.DefaultOption == null && panel.Controls.OfType<RadioButton>().Count() == 0);
                        var rb = new RadioButton { Text = o.Text, Checked = def, Enabled = o.IsEnabled, AutoSize = true, Location = new Point(4, py), ForeColor = Text1, Tag = o };
                        rb.CheckedChanged += delegate { Recompute(); };
                        panel.Controls.Add(rb);
                        if (!string.IsNullOrEmpty(o.Name)) optControls[o.Name] = rb;
                        py += 26;
                    }
                }

                if (!string.IsNullOrEmpty(page.BottomLine))
                {
                    var f = new Label { Text = page.BottomLine, AutoSize = false, Location = new Point(4, py), Size = new Size(528, 32), ForeColor = Text2, Font = new Font("Segoe UI", 8f) };
                    panel.Controls.Add(f); py += 36;
                }

                py += 8;
                panel.Size = new Size(540, py);
                pagesPanel.Controls.Add(panel);
                pagePanels.Add(new KeyValuePair<Page, Panel>(page, panel));
                y += py + 6;
            }
            Recompute();
        }

        bool Selected(string name)
        {
            Control c;
            if (name == null || !optControls.TryGetValue(name, out c)) return false;
            var cb = c as CheckBox; if (cb != null) return cb.Checked && cb.Enabled;
            var rb = c as RadioButton; if (rb != null) return rb.Checked && rb.Enabled;
            return false;
        }

        // A page/option whose DependsOn is not selected is hidden/disabled, as the Core expects.
        void Recompute()
        {
            foreach (var kv in pagePanels)
            {
                bool on = string.IsNullOrEmpty(kv.Key.DependsOn) || Selected(kv.Key.DependsOn);
                kv.Value.Visible = on;
            }
        }

        // The option names to hand the Core: every selected option on an active page.
        List<string> ChosenOptions()
        {
            var chosen = new List<string>();
            foreach (var kv in pagePanels)
            {
                if (!kv.Value.Visible) continue;
                foreach (Control c in kv.Value.Controls)
                {
                    var o = c.Tag as Opt;
                    if (o == null || string.IsNullOrEmpty(o.Name)) continue;
                    if (Selected(o.Name)) chosen.Add(o.Name);
                }
            }
            return chosen;
        }

        // ------------------------------------------------------------------ run the Core

        void Run()
        {
            string coreExe = Path.Combine(AppDir(), Config.CoreExe);
            if (!File.Exists(coreExe))
            {
                MessageBox.Show(this, "The AME Wizard Core (" + Config.CoreExe + ") was not found next to FRo Wizard.\r\n" +
                    "The release zip ships it alongside FRo-Wizard.exe.", "FRo Wizard", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var chosen = ChosenOptions();
            var arg = new StringBuilder();
            arg.Append('"').Append(folder).Append('"');
            foreach (var o in chosen) arg.Append(' ').Append(o);

            busy = true;
            SetBusyUi(true);
            Status("Running in the AME Core window — follow its prompts there…", Accent);
            log.Clear();
            Log("Started the AME Wizard Core with: " + string.Join(" ", chosen.ToArray()));
            Log("Its own console window shows the progress and asks anything it needs.");
            progress.Style = ProgressBarStyle.Marquee;
            progress.MarqueeAnimationSpeed = 30;

            try
            {
                // The Core (CLI) is interactive — it prints its progress and asks for key presses
                // (Defender toggles, the restart). So it runs in its own console window, which the
                // user watches and answers, and FRo Wizard waits for it to finish.
                core = new Process();
                core.StartInfo = new ProcessStartInfo(coreExe, arg.ToString())
                {
                    UseShellExecute = false, CreateNoWindow = false,
                    WorkingDirectory = AppDir()
                };
                core.EnableRaisingEvents = true;
                core.Exited += (s, e) => BeginInvoke(new Action(OnCoreExit));
                core.Start();
            }
            catch (Exception e)
            {
                busy = false; SetBusyUi(false);
                progress.Style = ProgressBarStyle.Continuous; progress.MarqueeAnimationSpeed = 0;
                Status("Could not start the Core.", Bad);
                Log(e.Message);
            }
        }

        void OnCoreExit()
        {
            busy = false;
            SetBusyUi(false);
            progress.Style = ProgressBarStyle.Continuous;
            progress.MarqueeAnimationSpeed = 0;
            int code = -1;
            try { code = core.ExitCode; } catch (Exception) { }
            if (code == 0)
            {
                progress.Value = 100;
                Status("The playbook finished.", Good);
                Log("The AME Wizard Core finished (exit 0).");
            }
            else
            {
                progress.Value = 0;
                Status("The playbook ended with errors (code " + code + "). See the Core window.", Bad);
                Log("The AME Wizard Core ended with exit code " + code + ".");
            }
        }

        void SetBusyUi(bool on)
        {
            openBtn.Enabled = runBtn.Enabled = !on;
            closeBtn.Enabled = !on;
            foreach (var kv in pagePanels) kv.Value.Enabled = !on;
        }

        void CleanUp()
        {
            try { if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception) { }
            folder = null;
        }
    }
}
