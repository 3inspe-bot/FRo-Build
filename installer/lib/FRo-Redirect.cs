// FRo Redirect: Windows starts this in place of a Windows program it replaces
// (Image File Execution Options "Debugger"), and it opens the FRo app instead.
//
// Windows runs:  FRo-Redirect.exe <mode> <target> <the program asked for> [its arguments]
// A copy named notepad.exe works as "FRo-Redirect.exe exe FRoNotes.exe".
//   exe  <file>   starts <file> with the same arguments. A bare name such as
//                 FRoNotes.exe is looked up in the app aliases of the user
//                 (%LOCALAPPDATA%\Microsoft\WindowsApps), then in PATH.
//   open <appid>  opens each file argument with its default app (a FRo app);
//                 with no file, starts the packaged app shell:AppsFolder\<appid>.
//   block         starts nothing: a Windows program a gaming PC does not use
//                 (Narrator, Magnifier, ...) and its keys do nothing.
//
// Built by FRo Setup with the C# compiler of the .NET Framework that every
// Windows has, so the playbook carries no ready-made program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

[assembly: AssemblyTitle("FRo Redirect")]
[assembly: AssemblyProduct("FRo")]
[assembly: AssemblyCompany("F4RIS")]
[assembly: AssemblyCopyright("© F4RIS")]
[assembly: AssemblyVersion("1.0.0.0")]

static class FRoRedirect
{
    [STAThread]
    static int Main()
    {
        List<string> head;
        string rest = Split(Environment.CommandLine, 4, true, out head);
        string mode, target;
        string self = Path.GetFileName(Assembly.GetExecutingAssembly().Location);
        if (string.Equals(self, "notepad.exe", StringComparison.OrdinalIgnoreCase))
        {
            // copied in as notepad.exe (Windows' own is removed): "notepad <file>" in cmd,
            // Run and other programs opens FRo Notes with the same arguments
            rest = Split(Environment.CommandLine, 1, true, out head);
            mode = "exe";
            target = "FRoNotes.exe";
        }
        else
        {
            if (head.Count >= 2 && head[1] == "block") return 0;
            if (head.Count < 3) return 1;
            mode = head[1];
            target = head[2];
        }
        try
        {
            if (mode == "exe")
            {
                var psi = new ProcessStartInfo(Resolve(target), rest);
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Environment.CurrentDirectory;
                Process.Start(psi);
                return 0;
            }
            if (mode == "open")
            {
                List<string> args;
                Split(rest, int.MaxValue, false, out args);
                bool opened = false;
                foreach (string a in args)
                {
                    if (a.StartsWith("/") || a.StartsWith("-")) continue;
                    string path = a;
                    try { path = Path.GetFullPath(a); } catch { }
                    if (!File.Exists(path)) continue;
                    var psi = new ProcessStartInfo(path);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    opened = true;
                }
                if (!opened)
                {
                    var psi = new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + target);
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
                return 0;
            }
        }
        catch (Exception)
        {
            return 2;
        }
        return 1;
    }

    static string Resolve(string target)
    {
        if (Path.IsPathRooted(target)) return target;
        string alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft\\WindowsApps\\" + target);
        if (File.Exists(alias)) return alias;
        return target;
    }

    // The first n arguments of a command line, read as Windows reads them
    // (CommandLineToArgvW), and the rest of the line exactly as it was.
    static string Split(string s, int n, bool firstIsProgram, out List<string> tokens)
    {
        tokens = new List<string>();
        int i = 0, len = s.Length;
        while (tokens.Count < n)
        {
            while (i < len && (s[i] == ' ' || s[i] == '\t')) i++;
            if (i >= len) break;
            var sb = new StringBuilder();
            if (firstIsProgram && tokens.Count == 0)
            {
                // the program's own name: quotes only, a backslash is a backslash
                if (s[i] == '"')
                {
                    i++;
                    while (i < len && s[i] != '"') sb.Append(s[i++]);
                    if (i < len) i++;
                }
                else
                {
                    while (i < len && s[i] != ' ' && s[i] != '\t') sb.Append(s[i++]);
                }
                tokens.Add(sb.ToString());
                continue;
            }
            bool quoted = false;
            while (i < len)
            {
                char c = s[i];
                if (!quoted && (c == ' ' || c == '\t')) break;
                if (c == '\\')
                {
                    int count = 0;
                    while (i < len && s[i] == '\\') { count++; i++; }
                    if (i < len && s[i] == '"')
                    {
                        sb.Append('\\', count / 2);
                        if (count % 2 == 1) { sb.Append('"'); i++; }
                    }
                    else
                    {
                        sb.Append('\\', count);
                    }
                    continue;
                }
                if (c == '"')
                {
                    if (quoted && i + 1 < len && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                    quoted = !quoted;
                    i++;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            tokens.Add(sb.ToString());
        }
        while (i < len && (s[i] == ' ' || s[i] == '\t')) i++;
        return i < len ? s.Substring(i) : "";
    }
}
