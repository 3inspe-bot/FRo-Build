// FRo Wizard, by F4RIS: the window that runs an FRo playbook (.apbx).
//
// It is our own front end on the open-source AME Wizard Core
// (Ameliorated LLC, MIT — https://github.com/Ameliorated-LLC/trusted-uninstaller-cli).
// The Core does all the work on Windows; FRo Wizard only opens the playbook, shows its
// pages and hands the chosen options to the Core. The Core is shipped unchanged, and its
// "© Ameliorated LLC — AME Wizard Core (MIT)" credit is shown on this window and kept in About.
//
// What it does when you open an .apbx:
//   1. extracts it to a temp folder with the playbook password (see PlaybookPassword);
//   2. reads playbook.conf (Name, Title, Description, Details, FeaturePages);
//   3. shows the feature pages (checkboxes and radio choices) as controls;
//   4. on Run, launches the Core (TrustedUninstaller.CLI.exe) as administrator with the
//      extracted folder and the chosen option names, and streams its output here.
//
// FRo playbooks are packed with a password that AME Wizard does not know, so AME Wizard
// will not open them; FRo Wizard knows it and opens them. The password is in this source
// because the program must carry it to extract the file — the same way AME Wizard's own
// open-source code carries "malte". It does not keep anyone with FRo Wizard from reading it.
//
// Compiled on GitHub with the .NET Framework C# compiler (C# 5), WinForms only, no extra
// libraries. The Core (CLI-Standalone) is placed next to FRo-Wizard.exe in the release zip.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

namespace FRo
{
    static class Config
    {
        // The password FRo playbooks are packed with. See the file header.
        public const string PlaybookPassword = "5UnduJZzeoP8dpz7ZDE8EATuBj3iz9g7UhruEVcE";
        // The AME Wizard Core console program, shipped next to FRo-Wizard.exe.
        public const string CoreExe = "TrustedUninstaller.CLI.exe";
        public const string CoreCredit = "Runs on AME Wizard Core \u00A9 Ameliorated LLC (MIT)";
    }

    // One option on a feature page.
    class Opt
    {
        public string Name, Text, DependsOn, WindowsVersion;
        public bool IsChecked = true, IsEnabled = true;
    }

    // One feature page: a set of checkboxes, or a radio/radio-image choice.
    class Page
    {
        public string Kind;           // "Checkbox", "Radio", "RadioImage"
        public string DependsOn, WindowsVersion, DefaultOption;
        public string TopLine, BottomLine;
        public List<Opt> Options = new List<Opt>();
    }

    class Book
    {
        public string Name, Username, Title, ShortDescription, Description, Details, Version;
        public List<Page> Pages = new List<Page>();
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // The Core writes to Program Files and HKLM and needs TrustedInstaller: run elevated.
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    var psi = new ProcessStartInfo(Application.ExecutablePath,
                        args.Length > 0 ? "\"" + args[0] + "\"" : "");
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception) { }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WizardForm(args.Length > 0 ? args[0] : null));
        }
    }
}
