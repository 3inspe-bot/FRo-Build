// FRo Toolbox, by F4RIS.
//
// One window for the things you change on a gaming PC after FRo is installed:
//   Home         what is in the PC, and a temp-file cleaner
//   Startup      what starts with Windows, on/off like Task Manager
//   Apps         remove Windows apps (Appx) and installed programs
//   Features     turn Windows optional features on and off
//   Performance  MSI mode, interrupt priority and CPU affinity per device
//   Power        power plans and the settings that matter for games
//
// Our own code, written for FRo. A WPF app compiled on GitHub with the .NET Framework
// C# compiler (C# 5), no XAML files and no extra libraries.
using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using System.Windows.Threading;

namespace FRoToolbox
{
    static class Program
    {
        public const string Version = "1.0";

        [STAThread]
        static void Main(string[] args)
        {
            // Startup, apps, features, devices and power plans all need administrator rights.
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    var psi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, string.Join(" ", args));
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception) { }   // the user said no to UAC
                return;
            }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate (object s, DispatcherUnhandledExceptionEventArgs e)
            {
                MessageBox.Show(e.Exception.Message, "FRo Toolbox", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };
            Ui.InstallStyles(app);
            app.Run(new MainWindow());
        }
    }

    // A page in the left rail. Built the first time it is opened.
    abstract class ToolPage
    {
        public MainWindow Host;
        UIElement view;
        bool loaded;

        public abstract string Title { get; }
        public abstract string Subtitle { get; }
        public abstract string Glyph { get; }

        public UIElement View
        {
            get
            {
                if (view == null) view = Build();
                return view;
            }
        }

        protected abstract UIElement Build();

        // Runs once, the first time the page is shown (pages load their lists here).
        protected virtual void FirstShow() { }

        public void Shown()
        {
            if (loaded) return;
            loaded = true;
            FirstShow();
        }
    }
}
