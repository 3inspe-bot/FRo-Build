// FRo Snip: Win+Shift+S starts the screen snip of FRo Files, whether FRo Files
// is running or not. It runs on its own, small and in the background, from
// sign-in (HKCU Run), and does nothing but wait for that key.
//
//   FRo-Snip.exe            wait for Win+Shift+S (one copy per user session)
//   FRo-Snip.exe --now      start a snip at once, as the key does
//
// The snip itself is FRo Files' own, or the original rustyfiles' (its "--snip",
// for a Windows with the original apps in place of the FRo ones). With FRo Files,
// so that it comes at once, FRo Snip keeps
// one "FRoFiles.exe --snip-wait" in the background: FRo Files already started,
// with no window, waiting for the signal (the event Local\FRo.Snip.Go) that
// this program sets on the key. When no process waits, "FRoFiles.exe --snip"
// opens the snip as a separate process that ends when the snip is over (slower:
// a whole start of FRo Files), and the waiting one is started again for the next.
// The original has no waiting process: each snip is "rustyfiles.exe --snip".
// With neither installed the key is left to Windows.
//
// Built by FRo Setup with the C# compiler of the .NET Framework that every
// Windows has, so the playbook carries no ready-made program.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

[assembly: AssemblyTitle("FRo Snip")]
[assembly: AssemblyProduct("FRo")]
[assembly: AssemblyCompany("F4RIS")]
[assembly: AssemblyCopyright("© F4RIS")]
[assembly: AssemblyVersion("1.0.0.0")]

static class FRoSnip
{
    const int WH_KEYBOARD_LL = 13;
    const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    const int WM_APP_SNIP = 0x8001;
    const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_S = 0x53;
    // An unassigned key, pressed and let go when S is taken: Windows then sees Win used with
    // another key, so letting go of Win does not open Start.
    const ushort VK_MASK = 0xE8;
    const uint LLKHF_INJECTED = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }

    // INPUT with the keyboard member; padded to the size of the union's largest member (MOUSEINPUT)
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct INPUT64 { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Explicit, Size = 28)]
    struct INPUT32 { [FieldOffset(0)] public uint type; [FieldOffset(4)] public KEYBDINPUT ki; }

    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint SendInput64(uint n, INPUT64[] inputs, int size);
    [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint SendInput32(uint n, INPUT32[] inputs, int size);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr OpenEvent(uint access, bool inherit, string name);
    [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    // the signal of the waiting FRo Files (rf_win::snip::standby::EVENT); EVENT_MODIFY_STATE is enough to set it
    const string GO = @"Local\FRo.Snip.Go";
    const uint EVENT_MODIFY_STATE = 0x0002;

    static HookProc proc;   // kept: the hook calls it for as long as the program runs
    static uint mainThread;
    static bool lwin, rwin, shift, ctrl, alt;
    static bool sTaken;     // the S key went to the snip: its repeats and its release go nowhere
    // the app that takes the snip, looked for every few seconds off the hook (a hook must answer at
    // once: no disk there); null: none installed, the key is Windows'
    static volatile string app;
    static bool IsFRo(string exe) { return exe != null && Path.GetFileName(exe).Equals("FRoFiles.exe", StringComparison.OrdinalIgnoreCase); }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--now") return StartSnip() ? 0 : 1;

        bool first;
        using (var one = new Mutex(true, @"Local\FRo.Snip", out first))
        {
            if (!first) return 0;
            mainThread = GetCurrentThreadId();
            proc = Hook;
            IntPtr hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) return 2;
            app = FindFiles();
            new Thread(() => { while (true) { Thread.Sleep(5000); app = FindFiles(); } }) { IsBackground = true }.Start();
            // the waiting FRo Files, ready for the first press
            if (IsFRo(app) && !Waiting()) Run("--snip-wait");
            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.hwnd == IntPtr.Zero && msg.message == WM_APP_SNIP) StartSnip();
            }
        }
        return 0;
    }

    static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            int m = wParam.ToInt32();
            bool down = m == WM_KEYDOWN || m == WM_SYSKEYDOWN;
            bool up = m == WM_KEYUP || m == WM_SYSKEYUP;
            if ((k.flags & LLKHF_INJECTED) == 0 || k.vkCode != VK_MASK)
            {
                switch ((int)k.vkCode)
                {
                    case VK_LWIN: lwin = down || (!up && lwin); break;
                    case VK_RWIN: rwin = down || (!up && rwin); break;
                    case VK_SHIFT: case 0xA0: case 0xA1: shift = down || (!up && shift); break;
                    case VK_CONTROL: case 0xA2: case 0xA3: ctrl = down || (!up && ctrl); break;
                    case VK_MENU: case 0xA4: case 0xA5: alt = down || (!up && alt); break;
                }
            }
            if (k.vkCode == VK_S && (k.flags & LLKHF_INJECTED) == 0)
            {
                if (down)
                {
                    if (sTaken) return (IntPtr)1;   // a repeat of the held key
                    // the state seen by the hook, checked against the system's (a key let go
                    // while another program had the input would otherwise stay "down" here)
                    bool win = (lwin || rwin) && (Held(VK_LWIN) || Held(VK_RWIN));
                    bool sh = shift && Held(VK_SHIFT);
                    if (win && sh && !ctrl && !alt && app != null)
                    {
                        sTaken = true;
                        Mask();
                        // the snip is started from the message loop: a hook must answer at once
                        PostThreadMessage(mainThread, WM_APP_SNIP, IntPtr.Zero, IntPtr.Zero);
                        return (IntPtr)1;
                    }
                }
                else if (up && sTaken)
                {
                    sTaken = false;
                    return (IntPtr)1;
                }
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    static bool Held(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

    static void Mask()
    {
        const uint KEYUP = 2;
        if (IntPtr.Size == 8)
        {
            var i = new INPUT64[2];
            i[0].type = 1; i[0].ki.wVk = VK_MASK;
            i[1].type = 1; i[1].ki.wVk = VK_MASK; i[1].ki.dwFlags = KEYUP;
            SendInput64(2, i, Marshal.SizeOf(typeof(INPUT64)));
        }
        else
        {
            var i = new INPUT32[2];
            i[0].type = 1; i[0].ki.wVk = VK_MASK;
            i[1].type = 1; i[1].ki.wVk = VK_MASK; i[1].ki.dwFlags = KEYUP;
            SendInput32(2, i, Marshal.SizeOf(typeof(INPUT32)));
        }
    }

    static DateTime last = DateTime.MinValue;

    static bool StartSnip()
    {
        // one snip at a time: a second press while the first is still opening is dropped
        if ((DateTime.UtcNow - last).TotalMilliseconds < 800) return true;
        last = DateTime.UtcNow;
        string exe = app ?? FindFiles();
        if (exe == null) return false;
        // the original: a snip of its own each time
        if (!IsFRo(exe)) return Run("--snip");
        // the fast way: the waiting FRo Files takes the snip at once
        IntPtr go = OpenEvent(EVENT_MODIFY_STATE, false, GO);
        if (go != IntPtr.Zero)
        {
            bool set = SetEvent(go);
            CloseHandle(go);
            if (set) return true;
        }
        // nobody waits (it was closed, or not started yet): a snip of its own now, and the waiting one again a little later, so
        // that the two starts do not slow each other down
        if (!Run("--snip")) return false;
        new Thread(() => { Thread.Sleep(4000); if (!Waiting()) Run("--snip-wait"); }) { IsBackground = true }.Start();
        return true;
    }

    static bool Waiting()
    {
        IntPtr go = OpenEvent(EVENT_MODIFY_STATE, false, GO);
        if (go == IntPtr.Zero) return false;
        CloseHandle(go);
        return true;
    }

    static bool Run(string arg)
    {
        string exe = FindFiles();
        if (exe == null) return false;
        try
        {
            var psi = new ProcessStartInfo(exe, arg);
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    static string FindFiles()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] places = {
            Path.Combine(local, @"Programs\FRo Files\FRoFiles.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"FRo Files\FRoFiles.exe"),
            // a copy kept together, as in the test kit
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FRoFiles.exe"),
            // the original rustyfiles, as its own setup installs it (Velopack, per user)
            Path.Combine(local, @"rustyfiles\current\rustyfiles.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"rustyfiles\rustyfiles.exe"),
        };
        foreach (string p in places) if (File.Exists(p)) return p;
        return null;
    }
}
