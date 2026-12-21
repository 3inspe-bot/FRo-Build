// FRo Snip: Win+Shift+S, a screen snip at once, like Windows' own. It runs on
// its own, small and in the background, from sign-in, and waits for that key.
//
//   FRo-Snip.exe            wait for Win+Shift+S (one copy per user session)
//   FRo-Snip.exe --now      start a snip at once, as the key does
//
// The snip is FRo Snip's own: the screen is taken the moment the key is pressed
// and shown, dimmed, over everything; a rectangle drawn with the mouse is copied
// to the clipboard and saved to Pictures\Screenshots, and a small notice shows it
// (a click opens it). A click with no rectangle, or Enter, takes the whole screen
// the pointer is on; Esc or the right button cancels. Nothing has to start first,
// so it comes as fast as Windows' own.
//
// With FRo Files (the FRo build) installed, its own snip is used instead: FRo Snip
// keeps one "FRoFiles.exe --snip-wait" in the background (FRo Files started, no
// window), waiting for the signal (the event Local\FRo.Snip.Go) set on the key.
//
// Built by FRo Setup with the C# compiler of the .NET Framework that every
// Windows has, so the playbook carries no ready-made program.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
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
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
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
        // the screen in its real pixels, each monitor at its own scale (else a scaled screen is taken blurred and shifted)
        try { if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware(); }
        catch { try { SetProcessDPIAware(); } catch { } }
        if (args.Length > 0 && args[0] == "--now")
        {
            nowMode = true;
            return StartSnip() ? 0 : 1;
        }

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
                else { TranslateMessage(ref msg); DispatchMessage(ref msg); }   // the notice's window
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
                    if (win && sh && !ctrl && !alt)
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

    static bool nowMode;   // --now: no message loop of our own, the notice gets one

    static bool StartSnip()
    {
        // one snip at a time: a second press while the first is still opening is dropped
        if ((DateTime.UtcNow - last).TotalMilliseconds < 800) return true;
        last = DateTime.UtcNow;
        string exe = app ?? FindFiles();
        if (IsFRo(exe))
        {
            // FRo Files: the waiting one takes the snip at once
            IntPtr go = OpenEvent(EVENT_MODIFY_STATE, false, GO);
            if (go != IntPtr.Zero)
            {
                bool set = SetEvent(go);
                CloseHandle(go);
                if (set) return true;
            }
            // nobody waits (it was closed, or not started yet): our own snip now, and the waiting one again a little later
            new Thread(() => { Thread.Sleep(4000); if (!Waiting()) Run("--snip-wait"); }) { IsBackground = true }.Start();
        }
        try { return Snip.Take(nowMode); }
        catch { return false; }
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
        };
        foreach (string p in places) if (File.Exists(p)) return p;
        return null;
    }
}

// The snip itself: the screen as it was at the key, dimmed, a rectangle drawn on it
static class Snip
{
    public static bool Take(bool now)
    {
        Rectangle virt = SystemInformation.VirtualScreen;
        Bitmap shot = new Bitmap(virt.Width, virt.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(virt.Location, Point.Empty, virt.Size, CopyPixelOperation.SourceCopy);
        Bitmap result;
        using (SnipForm f = new SnipForm(shot, virt))
        {
            f.ShowDialog();
            result = f.Result;
        }
        shot.Dispose();
        if (result == null) return true;   // cancelled
        CopyToClipboard(result);
        string file = Save(result);
        Notice n = new Notice(result, file);
        if (now) Application.Run(n); else n.Show();
        return true;
    }

    static void CopyToClipboard(Bitmap b)
    {
        for (int i = 0; i < 5; i++)
        {
            try { Clipboard.SetDataObject(new DataObject(DataFormats.Bitmap, b), true, 3, 100); return; }
            catch { Thread.Sleep(100); }
        }
    }

    static string Save(Bitmap b)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
            Directory.CreateDirectory(dir);
            string name = "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HHmmss");
            string file = Path.Combine(dir, name + ".png");
            for (int i = 2; File.Exists(file); i++) file = Path.Combine(dir, name + " (" + i + ").png");
            b.Save(file, ImageFormat.Png);
            return file;
        }
        catch { return null; }
    }
}

sealed class SnipForm : Form
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    readonly Bitmap shot, dimmed;
    readonly Rectangle virt;
    readonly Pen edge = new Pen(Color.White, 1);
    Point start;
    Rectangle sel;
    bool dragging;
    public Bitmap Result;

    public SnipForm(Bitmap shot, Rectangle virt)
    {
        this.shot = shot;
        this.virt = virt;
        // the dimmed screen, made once: a move then only paints what changed
        dimmed = new Bitmap(shot);
        using (Graphics g = Graphics.FromImage(dimmed))
        using (Brush dim = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
            g.FillRectangle(dim, 0, 0, dimmed.Width, dimmed.Height);
        Text = "FRo Snip";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        Bounds = virt;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; }   // WM_DPICHANGED: the window stays in real pixels
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = virt;
        // in front, with the keyboard (Esc, Enter): the key's thread may hand it over
        IntPtr fg = GetForegroundWindow();
        uint fgThread = GetWindowThreadProcessId(fg, IntPtr.Zero), me = GetCurrentThreadId();
        if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, true);
        SetForegroundWindow(Handle);
        Activate();
        if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle clip = e.ClipRectangle;
        g.DrawImage(dimmed, clip, clip, GraphicsUnit.Pixel);
        if (sel.Width > 0 && sel.Height > 0)
        {
            Rectangle lit = Rectangle.Intersect(sel, clip);
            if (lit.Width > 0 && lit.Height > 0) g.DrawImage(shot, lit, lit, GraphicsUnit.Pixel);
            g.DrawRectangle(edge, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        if (e.Button != MouseButtons.Left) return;
        dragging = true;
        start = e.Location;
        Select(Rectangle.Empty);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging) return;
        int x = Math.Min(start.X, e.X), y = Math.Min(start.Y, e.Y);
        Select(new Rectangle(x, y, Math.Abs(e.X - start.X) + 1, Math.Abs(e.Y - start.Y) + 1));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !dragging) return;
        dragging = false;
        if (sel.Width >= 4 && sel.Height >= 4) Finish(sel);
        else Finish(ScreenUnderPointer());   // a click: the whole screen it is on
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.KeyCode == Keys.Enter) Finish(ScreenUnderPointer());
    }

    Rectangle ScreenUnderPointer()
    {
        Rectangle b = Screen.FromPoint(Cursor.Position).Bounds;
        b.Offset(-virt.X, -virt.Y);
        return Rectangle.Intersect(b, new Rectangle(0, 0, shot.Width, shot.Height));
    }

    void Select(Rectangle r)
    {
        Rectangle old = sel;
        sel = r;
        Rectangle dirty = old.IsEmpty ? r : (r.IsEmpty ? old : Rectangle.Union(old, r));
        if (dirty.IsEmpty) return;
        dirty.Inflate(2, 2);
        Invalidate(dirty);
    }

    void Finish(Rectangle r)
    {
        if (r.Width > 0 && r.Height > 0) Result = shot.Clone(r, PixelFormat.Format32bppArgb);
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { dimmed.Dispose(); edge.Dispose(); }
        base.Dispose(disposing);
    }
}

// "Copied and saved": a small window at the corner for a few seconds; a click opens the picture
sealed class Notice : Form
{
    readonly Bitmap thumb;
    readonly string file;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

    public Notice(Bitmap picture, string file)
    {
        this.file = file;
        Text = "FRo Snip";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(24, 24, 24);
        Cursor = Cursors.Hand;
        float scale = DeviceDpi / 96f;
        int pad = (int)(12 * scale), tw = (int)(96 * scale), th = (int)(64 * scale);
        // the picture, fitted into the thumbnail box
        double k = Math.Min((double)tw / picture.Width, (double)th / picture.Height);
        int w = Math.Max(1, (int)(picture.Width * k)), h = Math.Max(1, (int)(picture.Height * k));
        thumb = new Bitmap(w, h);
        using (Graphics g = Graphics.FromImage(thumb))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(picture, 0, 0, w, h);
        }
        var pic = new PictureBox { Image = thumb, SizeMode = PictureBoxSizeMode.CenterImage, Bounds = new Rectangle(pad, pad, tw, th), BackColor = BackColor };
        var title = new Label { Text = "Snip copied", ForeColor = Color.White, AutoSize = true, Font = new Font("Segoe UI Semibold", 14f * scale, GraphicsUnit.Pixel), Location = new Point(pad * 2 + tw, pad + (int)(6 * scale)), BackColor = BackColor };
        var sub = new Label { Text = file != null ? "Saved to Pictures\\Screenshots" : "Not saved", ForeColor = Color.FromArgb(170, 170, 170), AutoSize = true, Font = new Font("Segoe UI", 12f * scale, GraphicsUnit.Pixel), Location = new Point(pad * 2 + tw, pad + (int)(32 * scale)), BackColor = BackColor };
        Controls.Add(pic); Controls.Add(title); Controls.Add(sub);
        ClientSize = new Size(pad * 3 + tw + (int)(230 * scale), pad * 2 + th);
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.Right - Width - pad, wa.Bottom - Height - pad);
        foreach (Control c in Controls) c.Click += (s, e) => OpenAndClose();
        Click += (s, e) => OpenAndClose();
        timer.Interval = 4000;
        timer.Tick += (s, e) => Close();
        timer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    void OpenAndClose()
    {
        if (file != null) { try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch { } }
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); thumb.Dispose(); }
        base.Dispose(disposing);
    }
}
