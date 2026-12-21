// FRo Toolbox, by F4RIS: running programs, PowerShell, the registry and the power API.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace FRoToolbox
{
    class RunResult
    {
        public int Code;
        public string Out = "";
        public string Err = "";
        public bool Ok { get { return Code == 0; } }
    }

    static class Sys
    {
        public static readonly string PowerShellExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");

        public static RunResult RunSync(string exe, string args, Encoding enc)
        {
            var r = new RunResult();
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = enc,
                    StandardErrorEncoding = enc
                };
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEndAsync();
                    r.Out = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    r.Err = err.Result;
                    r.Code = p.ExitCode;
                }
            }
            catch (Exception e)
            {
                r.Code = -1;
                r.Err = e.Message;
            }
            return r;
        }

        public static Task<RunResult> Run(string exe, string args)
        {
            Encoding oem;
            try { oem = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
            catch (Exception) { oem = Encoding.Default; }
            return Task.Run(() => RunSync(exe, args, oem));
        }

        // Runs a PowerShell script (UTF-8 output). The script is passed encoded, so quotes are safe.
        public static Task<RunResult> PowerShell(string script)
        {
            string full = "[Console]::OutputEncoding = [Text.Encoding]::UTF8; $ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'Continue'; " + script;
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
            return Task.Run(() => RunSync(PowerShellExe, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + enc, new UTF8Encoding(false)));
        }

        // A string safe inside single quotes in PowerShell.
        public static string Ps(string s)
        {
            return "'" + (s ?? "").Replace("'", "''") + "'";
        }

        public static RegistryKey Hklm { get { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); } }
        public static RegistryKey Hkcu { get { return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64); } }

        public static string ReadString(RegistryKey root, string path, string name)
        {
            try
            {
                using (var k = root.OpenSubKey(path))
                {
                    if (k == null) return null;
                    object v = k.GetValue(name);
                    return v == null ? null : v.ToString();
                }
            }
            catch (Exception) { return null; }
        }

        public static string FormatSize(double bytes)
        {
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (bytes >= 1024 && i < u.Length - 1) { bytes /= 1024; i++; }
            return bytes.ToString(i == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + " " + u[i];
        }

        // Splits tab-separated PowerShell output into rows.
        public static List<string[]> Rows(string output, int minColumns)
        {
            var list = new List<string[]>();
            foreach (string raw in (output ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] cols = line.Split('\t');
                if (cols.Length >= minColumns) list.Add(cols);
            }
            return list;
        }
    }

    // Windows power schemes through powrprof.dll: exact values, the same on any Windows language.
    static class PowerApi
    {
        const uint ACCESS_SCHEME = 16;
        const uint ERROR_NO_MORE_ITEMS = 259;

        [DllImport("powrprof.dll")]
        static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr sub, uint flags, uint index, byte[] buffer, ref uint size);
        [DllImport("powrprof.dll")]
        static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, ref uint size);
        [DllImport("powrprof.dll")]
        static extern uint PowerWriteFriendlyName(IntPtr root, ref Guid scheme, IntPtr sub, IntPtr setting, byte[] buffer, uint size);
        [DllImport("powrprof.dll")]
        static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr active);
        [DllImport("powrprof.dll")]
        static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")]
        static extern uint PowerDuplicateScheme(IntPtr root, ref Guid source, ref IntPtr dest);
        [DllImport("powrprof.dll")]
        static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")]
        static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")]
        static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")]
        static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("powrprof.dll")]
        static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);
        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr mem);

        public static List<Guid> Schemes()
        {
            var list = new List<Guid>();
            for (uint i = 0; ; i++)
            {
                var buf = new byte[16];
                uint size = 16;
                uint rc = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SCHEME, i, buf, ref size);
                if (rc == ERROR_NO_MORE_ITEMS || rc != 0) break;
                list.Add(new Guid(buf));
            }
            return list;
        }

        public static string Name(Guid scheme)
        {
            uint size = 0;
            PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if (size == 0) return scheme.ToString();
            var buf = new byte[size];
            if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buf, ref size) != 0) return scheme.ToString();
            return Encoding.Unicode.GetString(buf).TrimEnd('\0');
        }

        public static bool Rename(Guid scheme, string name)
        {
            byte[] buf = Encoding.Unicode.GetBytes(name + "\0");
            return PowerWriteFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buf, (uint)buf.Length) == 0;
        }

        public static Guid Active()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
            finally { LocalFree(p); }
        }

        public static bool SetActive(Guid scheme)
        {
            return PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;
        }

        public static Guid Duplicate(Guid source)
        {
            IntPtr dest = IntPtr.Zero;
            if (PowerDuplicateScheme(IntPtr.Zero, ref source, ref dest) != 0 || dest == IntPtr.Zero) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(dest, typeof(Guid)); }
            finally { LocalFree(dest); }
        }

        public static bool Delete(Guid scheme)
        {
            return PowerDeleteScheme(IntPtr.Zero, ref scheme) == 0;
        }

        // null when the setting isn't in this scheme.
        public static uint? ReadAc(Guid scheme, Guid sub, Guid setting)
        {
            uint v;
            return PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v) == 0 ? (uint?)v : null;
        }

        // Writes plugged-in and battery, then re-applies the scheme if it is the active one.
        public static bool Write(Guid scheme, Guid sub, Guid setting, uint value)
        {
            bool ok = PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value) == 0;
            PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value);
            if (ok && scheme == Active()) SetActive(scheme);
            return ok;
        }
    }
}
