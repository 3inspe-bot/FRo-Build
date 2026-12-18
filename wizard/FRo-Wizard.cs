// FRo Wizard, by F4RIS: the window that runs an FRo playbook (.apbx).
//
// It is our own front end on the open-source AME Wizard Core
// (Ameliorated LLC, MIT — https://github.com/Ameliorated-LLC/trusted-uninstaller-cli).
// The Core does all the work on Windows; FRo Wizard only opens the playbook, shows its
// pages and hands the chosen options to the Core. The Core is shipped unchanged, and its
// "© Ameliorated LLC — AME Wizard Core (MIT)" credit is shown on this window.
//
// What it does when you open an .apbx:
//   1. extracts it to a temp folder with the playbook password (see PlaybookPassword);
//   2. reads playbook.conf (Name, Title, Description, Details, FeaturePages);
//   3. walks you through its feature pages (checkboxes and gradient-tile choices);
//   4. on Install, launches the Core (TrustedUninstaller.CLI.exe) as administrator with the
//      extracted folder and the chosen option names, in its own console, and waits for it.
//
// FRo playbooks are packed with a password that AME Wizard does not know, so AME Wizard will
// not open them; FRo Wizard knows it and opens them. The password is in this source because
// the program must carry it to extract the file — the same way AME Wizard's own open-source
// code carries "malte". It does not keep anyone with FRo Wizard from reading it.
//
// A WPF app compiled on GitHub with the .NET Framework C# compiler (C# 5), no XAML and no
// extra libraries. The Core (CLI-Standalone) is placed next to FRo-Wizard.exe in the zip.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace FRo
{
    static class Config
    {
        // The password FRo playbooks are packed with. See the file header.
        public const string PlaybookPassword = "5UnduJZzeoP8dpz7ZDE8EATuBj3iz9g7UhruEVcE";
        // The AME Wizard Core console program, shipped next to FRo-Wizard.exe.
        public const string CoreExe = "TrustedUninstaller.CLI.exe";
        public const string CoreCredit = "Runs on AME Wizard Core \u00A9 Ameliorated LLC \u2022 MIT";
    }

    // One option on a feature page.
    class Opt
    {
        public string Name, Text, DependsOn, WindowsVersion, FileName, GradientTop, GradientBottom;
        public bool IsChecked = true, IsEnabled = true;
    }

    // One feature page: a set of checkboxes, or a radio/radio-image choice.
    class Page
    {
        public string Kind;           // "Checkbox", "Radio", "RadioImage"
        public string DependsOn, WindowsVersion, DefaultOption;
        public string TopLine, BottomLine;
        public bool IsRequired;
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
            string openPath = args.Length > 0 ? args[0] : null;

            // The Core writes to Program Files and HKLM and needs TrustedInstaller: run elevated.
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    string exe = Process.GetCurrentProcess().MainModule.FileName;
                    var psi = new ProcessStartInfo(exe, openPath != null ? "\"" + openPath + "\"" : "");
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception) { }
                return;
            }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            var win = new WizardWindow(openPath);
            app.Run(win);
        }
    }
}
