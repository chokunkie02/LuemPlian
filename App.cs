// LuemPlian (ลืมเปลี่ยน): fixes words typed with the wrong keyboard language (Thai / English). Everything stays on this PC;
// nothing that is typed is written to disk except words you choose to remember.
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Linq;
using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Forms; using System.Windows.Automation;

static class Win
{
    public delegate IntPtr HookProc(int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint tid);
    [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int n, [Out] IntPtr[] l);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int ToUnicodeEx(uint vk, uint sc, byte[] st, StringBuilder b, int n, uint fl, IntPtr hkl);
    [StructLayout(LayoutKind.Sequential)] public struct KB { public uint vk, scan, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KI { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MI { public int x, y; public uint d, f, t; public IntPtr e; }
    [StructLayout(LayoutKind.Explicit)] public struct U { [FieldOffset(0)] public MI m; [FieldOffset(0)] public KI k; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public U u; }
    [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] i, int size);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
    [StructLayout(LayoutKind.Sequential)] public struct GUI { public int size; public uint flags; public IntPtr active, focus, capture, menu, move, caret; public RECT rc; }
    [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint tid, ref GUI g);
    [StructLayout(LayoutKind.Sequential)] public struct LII { public uint c, t; }
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LII l);
    public static readonly IntPtr Mark = (IntPtr)0x524B31;   // our own key presses carry this
    public static readonly IntPtr Test = (IntPtr)0x524B32;   // presses the self-test makes count as a person's
    public static INPUT Key(ushort vk, ushort ch, uint f) { var x = new INPUT { type = 1 }; x.u.k = new KI { vk = vk, scan = ch, flags = f, extra = Mark }; return x; }
    public static void Send(List<INPUT> l) { if (l.Count > 0) SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf(typeof(INPUT))); }
    public static int IdleMs() { var l = new LII { c = 8 }; GetLastInputInfo(ref l); return (int)unchecked((uint)Environment.TickCount - l.t); }
}

struct Press { public int Vk, Scan; public bool Shift, Ctrl, Alt, Caps, Click, Manual; }

// Sees every key. The hook itself only notes the key and returns at once, so Windows has no reason to drop it;
// and it is put in again every so often in case Windows did.
class Keys2
{
    readonly BlockingCollection<Press> q; readonly bool test; Win.HookProc proc; IntPtr hook; DateTime since; bool manualDown;
    public volatile bool Holding, CanManual, Paused; public readonly ConcurrentQueue<Press> Held = new ConcurrentQueue<Press>(); public int Renewed;
    public Keys2(BlockingCollection<Press> q, bool test)
    {
        this.q = q; this.test = test;
        var t = new Thread(() =>
        {
            proc = Seen; Put(); var tm = new System.Windows.Forms.Timer { Interval = 5000 };
            tm.Tick += (s, e) => { if (Win.IdleMs() > 1500 && (DateTime.UtcNow - since).TotalSeconds > 25) Put(); };
            tm.Start(); Application.Run();
        }) { IsBackground = true, Priority = ThreadPriority.Highest };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Put() { var old = hook; hook = Win.SetWindowsHookEx(13, proc, Win.GetModuleHandle(null), 0); if (old != IntPtr.Zero) Win.UnhookWindowsHookEx(old); since = DateTime.UtcNow; Renewed++; }
    static bool Down(int vk) { return (Win.GetAsyncKeyState(vk) & 0x8000) != 0; }
    IntPtr Seen(int n, IntPtr w, IntPtr l)
    {
        if (n < 0 || Paused) return Win.CallNextHookEx(hook, n, w, l);
        var k = (Win.KB)Marshal.PtrToStructure(l, typeof(Win.KB)); int m = (int)w; bool down = m == 0x100 || m == 0x104;
        bool injected = (k.flags & 0x10) != 0;
        if (injected && !(test && k.extra == Win.Test)) return Win.CallNextHookEx(hook, n, w, l);
        int vk = (int)k.vk;
        if (!down) { if (vk == 8 && manualDown) { manualDown = false; return (IntPtr)1; } return Win.CallNextHookEx(hook, n, w, l); }
        if (vk == 0x10 || vk == 0x14 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C) return Win.CallNextHookEx(hook, n, w, l);
        var p = new Press { Vk = vk, Scan = (int)k.scan, Shift = Down(0x10), Ctrl = Down(0x11) || Down(0x5B) || Down(0x5C), Alt = Down(0x12), Caps = (Win.GetKeyState(0x14) & 1) != 0, Click = Win.GetAsyncKeyState(1) != 0 | Win.GetAsyncKeyState(2) != 0 };
        if (vk == 8 && p.Shift && !p.Ctrl && !p.Alt && CanManual && !p.Click) { p.Manual = true; manualDown = true; q.Add(p); return (IntPtr)1; }
        if (Holding && !p.Ctrl && !p.Alt) { Held.Enqueue(p); return (IntPtr)1; }       // typed while a word is being replaced: comes right after it
        q.Add(p); return Win.CallNextHookEx(hook, n, w, l);
    }
}

class Worker
{
    readonly BlockingCollection<Press> q = new BlockingCollection<Press>(); public readonly Keys2 Hook; public readonly Engine E; readonly string dir;
    public Action<string, string, bool, bool> Swapped = (from, to, toThai, manual) => { };
    public HashSet<string> Off = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public string FrontApp = ""; public volatile bool Auto = true;
    readonly StringBuilder run = new StringBuilder(); bool runThai, decided, editing, mid; IntPtr win;   // mid: typing goes on inside a Thai word, so there is no word start to judge by
    bool appOff; IntPtr hTh, hEn; DateTime last;
    public Worker(string dir, Engine e, bool test)
    {
        this.dir = dir; E = e; var l = new IntPtr[16]; int n = Win.GetKeyboardLayoutList(16, l);
        for (int i = 0; i < n; i++) { int id = (int)((long)l[i] & 0xffff); if (id == 0x41E && hTh == IntPtr.Zero) hTh = l[i]; if ((id & 0x3ff) == 9 && hEn == IntPtr.Zero) hEn = l[i]; }
        Hook = new Keys2(q, test);
        new Thread(() => { foreach (var p in q.GetConsumingEnumerable()) try { On(p); } catch (Exception x) { Clear(); Hook.Holding = false; Debug.WriteLine(x); } }) { IsBackground = true }.Start();
    }
    public bool Ready { get { return hTh != IntPtr.Zero && hEn != IntPtr.Zero; } }
    void Clear() { run.Clear(); decided = editing = mid = false; Hook.CanManual = false; }
    static IntPtr Focus(IntPtr w, uint tid) { var g = new Win.GUI { size = Marshal.SizeOf(typeof(Win.GUI)) }; return Win.GetGUIThreadInfo(tid, ref g) && g.focus != IntPtr.Zero ? g.focus : w; }
    static string Char(Press p, IntPtr hkl)
    {
        var st = new byte[256]; if (p.Shift) st[0x10] = 0x80; if (p.Caps) st[0x14] = 1; var b = new StringBuilder(8);
        int n = Win.ToUnicodeEx((uint)p.Vk, (uint)p.Scan, st, b, 8, 4, hkl); return n == 1 ? b.ToString(0, 1) : "";
    }
    void On(Press p)
    {
        IntPtr w = Win.GetForegroundWindow(); uint pid, tid = Win.GetWindowThreadProcessId(w, out pid);
        if (w != win)
        {
            win = w; Clear(); try { FrontApp = Process.GetProcessById((int)pid).ProcessName; } catch { FrontApp = ""; }
            appOff = Off.Contains(FrontApp);
        }
        if (appOff || !Ready) return;
        if (p.Click) Clear(); else if ((DateTime.UtcNow - last).TotalSeconds > 60) { bool inside = run.Length > 0 && run[run.Length - 1] != ' '; Clear(); mid = inside; }
        last = DateTime.UtcNow;
        if (p.Manual)
        {
            if (run.Length == 0) return; int at = decided || editing ? 0 : E.HandCut(run.ToString().TrimEnd(), runThai);
            if (at > 0) run.Remove(0, at); Swap(w, tid, "", true); return;
        }
        if (p.Ctrl || p.Alt) { Clear(); return; }
        if (p.Vk == 8) { if (run.Length == 0) mid = true; else { run.Length--; editing = true; if (run.Length == 0) { bool m = mid; Clear(); mid = m; } } return; }
        int id = (int)((long)Win.GetKeyboardLayout(tid) & 0xffff); bool thai = id == 0x41E; if (!thai && (id & 0x3ff) != 9) { Clear(); return; }
        string ch = Char(p, thai ? hTh : hEn);
        if (ch == "" || ch[0] < 32) { Clear(); mid = p.Vk == 0x25 || p.Vk == 0x27 || p.Vk == 0x2E; return; }   // Enter, Tab, Esc ...; Left, Right and Delete may leave the caret inside a word
        if (run.Length > 0 && thai != runThai) Clear();                      // language changed by hand
        if (ch == " ")
        {
            if (run.Length == 0 || run[run.Length - 1] == ' ') { Clear(); return; }
            if (Auto && !decided && !editing && !(mid && runThai) && E.Wrong(run.ToString(), runThai, true)) { Swap(w, tid, " ", false); }
            else { run.Append(' '); }                                      // the word can still be fixed by hand until the next one starts
            return;
        }
        if (run.Length > 0 && run[run.Length - 1] == ' ') Clear();
        if (run.Length == 0) runThai = thai;
        run.Append(ch); Hook.CanManual = true; if (run.Length > 200) { Clear(); mid = true; return; }
        if (Auto && !decided && !editing && !(mid && runThai) && run.Length <= Engine.Max && E.Wrong(run.ToString(), runThai, false)) Swap(w, tid, "", false);
    }
    // asked only when something is about to change, as it is slow
    static bool Password(IntPtr focus)
    {
        if ((Win.GetWindowLong(focus, -16) & 0x20) != 0) { if (Cls(focus).IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0) return true; }
        bool r = false; var t = new Thread(() => { try { r = AutomationElement.FocusedElement.Current.IsPassword; } catch { } }) { IsBackground = true }; t.Start(); t.Join(400); return r;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    static string Cls(IntPtr h) { var b = new StringBuilder(128); GetClassName(h, b, 128); return b.ToString(); }

    void Swap(IntPtr w, uint tid, string tail, bool manual)
    {
        IntPtr focus = Focus(w, tid); if (Password(focus)) { Clear(); return; }
        Hook.Holding = true;
        try
        {
            Press p; var early = new List<Press>(); while (q.TryTake(out p)) early.Add(p);     // keys that got through meanwhile: on screen already
            bool toThai = !runThai; string from = run.ToString() + tail; var extra = new StringBuilder(); bool stop = false; int cut = 0;
            foreach (var x in early)
            {
                if (x.Manual) continue; string c = x.Vk == 8 ? "\b" : x.Ctrl || x.Alt || x.Click ? "" : Char(x, runThai ? hTh : hEn);
                if (c == "\b") { if (extra.Length > 0) extra.Length--; else cut++; } else if (c == "" || c[0] < 32) { stop = true; break; } else extra.Append(c);
            }
            if (stop || cut > 0) { Clear(); return; }                          // moved on already: leave the text alone
            from += extra; string to = Engine.Convert(from, toThai);
            var l = new List<Win.INPUT>(); if (manual) foreach (ushort sh in new ushort[] { 0xA0, 0xA1 }) l.Add(Win.Key(sh, 0, 2));   // Shift is still down
            for (int i = 0; i < from.Length; i++) { l.Add(Win.Key(8, 0, 0)); l.Add(Win.Key(8, 0, 2)); }
            foreach (char c in to) { l.Add(Win.Key(0, c, 4)); l.Add(Win.Key(0, c, 6)); }
            Win.Send(l);
            IntPtr hkl = toThai ? hTh : hEn; Win.PostMessage(focus, 0x50, IntPtr.Zero, hkl);
            for (int i = 0; i < 40 && Win.GetKeyboardLayout(tid) != hkl; i++) Thread.Sleep(10);
            run.Clear(); run.Append(to); runThai = toThai; decided = true; Hook.CanManual = true;
            Swapped(from.Trim(), to.Trim(), toThai, manual);
            Release(toThai);
        }
        finally { Hook.Holding = false; Release(!runThai ? false : true); }
    }
    // keys held back during the swap go out in order, in the new language
    void Release(bool thai)
    {
        Press p;
        while (Hook.Held.TryDequeue(out p))
        {
            string c = p.Vk == 8 ? "" : Char(p, thai ? hTh : hEn); var l = new List<Win.INPUT>();
            if (c != "" && c[0] >= 32) { l.Add(Win.Key(0, c[0], 4)); l.Add(Win.Key(0, c[0], 6)); run.Append(c); }
            else { l.Add(Win.Key((ushort)p.Vk, 0, 0)); l.Add(Win.Key((ushort)p.Vk, 0, 2)); if (p.Vk == 8) { if (run.Length > 0) run.Length--; } else Clear(); }
            Win.Send(l);
        }
    }
    public void Remember(string word, bool thai)
    {
        word = word.Trim(" .,;:!?\"()".ToCharArray()).ToLowerInvariant(); if (word.Length < 2) return;
        if ((thai ? E.UserTh : E.UserEn).Has(word)) return;
        string f = Path.Combine(dir, thai ? "my-thai.txt" : "my-english.txt"); string lead = File.Exists(f) && File.ReadAllText(f).Length > 0 && !File.ReadAllText(f).EndsWith("\n") ? "\r\n" : "";
        File.AppendAllText(f, lead + word + "\r\n", new UTF8Encoding(false)); E.LoadUser(dir);
    }
}

// the little note after a swap; never takes the keyboard away from what you type in
class Note : Form
{
    readonly Label text = new Label { AutoSize = true, Location = new Point(Look.Px(18), Look.Px(14)), MaximumSize = new Size(Look.Px(420), 0) }; readonly Button yes = Btn("จำคำนี้"), no = Btn("ไม่ต้อง"); readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); Action onYes;
    static Button Btn(string s) { var b = new Button { Text = s, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 236, 214), Padding = new Padding(Look.Px(8), Look.Px(2), Look.Px(8), Look.Px(2)), TabStop = false }; b.FlatAppearance.BorderSize = 0; return b; }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x8; return c; } }
    public Note()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; BackColor = Color.FromArgb(255, 248, 239); ForeColor = Color.FromArgb(42, 26, 30); Font = new Font("Leelawadee UI", 11f); StartPosition = FormStartPosition.Manual;
        Controls.AddRange(new Control[] { text, yes, no }); yes.Click += (s, e) => { Hide(); if (onYes != null) onYes(); }; no.Click += (s, e) => Hide(); t.Tick += (s, e) => { if (!Bounds.Contains(Cursor.Position)) Hide(); };
    }
    public void Tell(string s, Action ask)
    {
        t.Stop(); onYes = ask; text.Text = s; yes.Visible = no.Visible = ask != null; int h = text.Bottom + Look.Px(14), w = text.Right + Look.Px(18);
        if (ask != null) { yes.Location = new Point(Look.Px(18), text.Bottom + Look.Px(10)); no.Location = new Point(yes.Right + Look.Px(8), yes.Top); h = yes.Bottom + Look.Px(14); w = Math.Max(w, no.Right + Look.Px(18)); }
        Size = new Size(w, h); var a = Screen.FromPoint(Cursor.Position).WorkingArea; Location = new Point(a.Right - w - Look.Px(16), a.Bottom - h - Look.Px(16)); Show(); t.Interval = ask != null ? 8000 : 2200; t.Start();
    }
}

// the tray menu, in the style of modern Windows apps: white, roomy, an icon on every line, rounded corners
static class Look
{
    static readonly Color Ink = Color.FromArgb(32, 32, 32), Soft = Color.FromArgb(96, 96, 96), Hover = Color.FromArgb(240, 240, 240), Line = Color.FromArgb(229, 229, 229);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    // screen scale (1.25 at 125%); the app tells Windows it draws for the real DPI, so pixel sizes are scaled here
    public static float S = 1f;
    public static int Px(int v) { return (int)Math.Round(v * S); }
    // solid icons (Material Design Icons, Apache 2.0), kept in the exe and drawn at 16 px times the screen scale
    public static Bitmap Glyph(string name)
    {
        using (var f = typeof(Look).Assembly.GetManifestResourceStream("ic-" + name + ".png")) using (var big = new Bitmap(f)) return Shrink(big, Px(16));
    }
    // the app's own กA logo, drawn pixel-exact at 16/20/24/32; picks the one for this screen scale
    public static Bitmap Logo()
    {
        int want = Px(16), have = 32; foreach (int n in new[] { 16, 20, 24, 32 }) if (n >= want) { have = n; break; }
        using (var f = typeof(Look).Assembly.GetManifestResourceStream("logo-" + have + ".png")) using (var big = new Bitmap(f)) return have == want ? new Bitmap(big) : Shrink(big, want);
    }
    public static Bitmap Shrink(Image src, int n)
    {
        var b = new Bitmap(n, n);
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; g.DrawImage(src, 0, 0, n, n); }
        return b;
    }
    public static ContextMenuStrip Menu()
    {
        var m = new ContextMenuStrip { Renderer = new R(), Font = new Font("Leelawadee UI", 9.75f), ShowImageMargin = true, ImageScalingSize = new Size(Px(16), Px(16)), BackColor = Color.White, Padding = new Padding(Px(2), Px(4), Px(2), Px(4)), MinimumSize = new Size(Px(190), 0), DropShadowEnabled = true };
        m.Opened += (s, e) => { int round = 2; DwmSetWindowAttribute(m.Handle, 33, ref round, 4); };
        return m;
    }
    public static ToolStripMenuItem Item(ContextMenuStrip m, string glyph, string text, EventHandler click)
    {
        var i = new ToolStripMenuItem(text, Glyph(glyph)) { Padding = new Padding(Px(4), Px(3), Px(30), Px(3)), ForeColor = Ink };
        if (click != null) i.Click += click;
        m.Items.Add(i); return i;
    }
    class R : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Color.White); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Line)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { e.Graphics.DrawImage(e.Image, e.ImageRectangle); }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) { e.Graphics.DrawImage(e.Image, e.ImageRectangle); }   // no box behind a ticked line's icon
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var mi = e.Item as ToolStripMenuItem;
            if (e.Item.Selected && e.Item.Enabled) Fill(e);
            if (mi != null && mi.Checked)   // a quiet tick at the end of the line, instead of the old boxed check
            {
                int x = e.Item.Width - Px(26), y = e.Item.Height / 2; e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var p = new Pen(Color.FromArgb(0, 103, 192), 1.8f * S)) e.Graphics.DrawLines(p, new[] { new Point(x - Px(5), y), new Point(x - Px(1), y + Px(4)), new Point(x + Px(6), y - Px(4)) });
            }
        }
        static void Fill(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(Px(4), 1, e.Item.Width - Px(8), e.Item.Height - 2);
            using (var path = new System.Drawing.Drawing2D.GraphicsPath()) using (var b = new SolidBrush(Hover))
            { int d = Px(8); path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90); path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
              e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.FillPath(b, path); }
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Line)) e.Graphics.DrawLine(p, Px(12), e.Item.Height / 2, e.Item.Width - Px(12), e.Item.Height / 2); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Ink; e.TextRectangle = new Rectangle(e.TextRectangle.X + Px(2), e.TextRectangle.Y, e.TextRectangle.Width, e.TextRectangle.Height); base.OnRenderItemText(e);
        }
    }
}

static class App
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static Icon MakeIcon(bool on) { return MakeIcon(on, SystemInformation.SmallIconSize); }
    static Icon MakeIcon(bool on, Size z) { using (var f = typeof(App).Assembly.GetManifestResourceStream(on ? "app.ico" : "paused.ico")) return new Icon(f, z); }
    [STAThread] static void Main(string[] a)
    {
        SetProcessDPIAware(); using (var g = Graphics.FromHwnd(IntPtr.Zero)) Look.S = g.DpiX / 96f;   // draw sharp at 125%/150% instead of letting Windows stretch a blurry bitmap
        bool first; var one = new Mutex(true, "LuemPlian-one-copy", out first); if (!first) return;
        Application.EnableVisualStyles(); bool test = a.Contains("--test"); string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"), offF = Path.Combine(dir, "off-apps.txt");
        var w = new Worker(dir, Engine.Load(dir), test); if (File.Exists(offF)) w.Off = new HashSet<string>(File.ReadAllLines(offF).Where(x => x.Trim() != ""), StringComparer.OrdinalIgnoreCase);
        if (!w.Ready) { MessageBox.Show("ต้องมีแป้นพิมพ์ไทยและอังกฤษใน Windows ก่อน"); return; }
        var note = new Note(); var force = note.Handle; Icon on = MakeIcon(true), off = MakeIcon(false);
        w.Swapped = (from, to, th, manual) => note.BeginInvoke((Action)(() => { string s = from + "  →  " + to; if (manual) note.Tell(s + "\nครั้งหน้าให้ถือว่า \"" + to + "\" ถูกไหม?", () => w.Remember(to, th)); else note.Tell(s + "\nไม่ใช่? กด Shift + Backspace", null); }));
        var ic = new NotifyIcon { Icon = on, Text = "ลืมเปลี่ยน ทำงานอยู่", Visible = true }; var m = Look.Menu();
        var head = Look.Item(m, "power", "ลืมเปลี่ยน", null); head.Font = new Font(m.Font, FontStyle.Bold); head.Image = Look.Logo();   // the app's own กA logo heads the menu
        var pause = Look.Item(m, "pause", "หยุดชั่วคราว", (s, e) => { });
        pause.Click += (s, e) => { w.Hook.Paused = !w.Hook.Paused; bool p = w.Hook.Paused; ic.Icon = p ? off : on; ic.Text = p ? "ลืมเปลี่ยน หยุดอยู่" : "ลืมเปลี่ยน ทำงานอยู่"; pause.Text = p ? "ทำงานต่อ" : "หยุดชั่วคราว"; pause.Image = Look.Glyph(p ? "play" : "pause"); head.Text = p ? "ลืมเปลี่ยน (หยุดอยู่)" : "ลืมเปลี่ยน"; };
        var auto = Look.Item(m, "swap-horizontal-bold", "สลับให้อัตโนมัติ", null); auto.Checked = true; auto.Click += (s, e) => w.Auto = auto.Checked = !auto.Checked;
        var here = Look.Item(m, "cancel", "", null); here.Click += (s, e) => { string n = (string)here.Tag; if (!w.Off.Remove(n)) w.Off.Add(n); File.WriteAllLines(offF, w.Off); };
        m.Opening += (s, e) => { m.SuspendLayout(); string n = w.FrontApp; here.Tag = n; here.Visible = n != "" && n != "explorer"; here.Text = "ไม่ทำงานใน " + n; here.Checked = w.Off.Contains(n); m.ResumeLayout(true); m.PerformLayout(); };
        m.Items.Add(new ToolStripSeparator());
        foreach (var f in new[] { "my-thai.txt", "my-english.txt" }) { string p = Path.Combine(dir, f); Look.Item(m, "book-open-page-variant", f == "my-thai.txt" ? "คำไทยที่จำไว้" : "คำอังกฤษที่จำไว้", (s, e) => { if (!File.Exists(p)) File.WriteAllText(p, ""); Process.Start("notepad.exe", "\"" + p + "\""); }); }
        Look.Item(m, "refresh", "โหลดคำที่แก้ใหม่", (s, e) => w.E.LoadUser(dir)); m.Items.Add(new ToolStripSeparator());
        Look.Item(m, "power", "ออก", (s, e) => { ic.Visible = false; Application.Exit(); });
        ic.ContextMenuStrip = m; if (a.Contains("--paused")) pause.PerformClick(); if (test) { note.Tell("โหมดทดสอบ", null); }
        GC.Collect(); Application.Run(); GC.KeepAlive(one);
    }
}
