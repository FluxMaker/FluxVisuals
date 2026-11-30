using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DeepVisuals
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.Run(new Overlay());
        }
    }

    /// <summary>Finds everything snow can lie on: windows, taskbar, taskbar icons, desktop icons.</summary>
    static class Scan
    {
        static readonly HashSet<string> Skip = new() { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" };
        static volatile List<RectangleF> icons = new(), desk = new();
        static int busy; static DateTime last;

        public static IntPtr Tray => N.FindWindow("Shell_TrayWnd", null);

        public static void Run(Engine e, IntPtr self, bool clear, int sw, int sh)
        {
            var wins = new List<RectangleF>(); var specs = new List<Spec>();
            N.EnumWindows((h, _) => // top-to-bottom z-order
            {
                if (h == self || !N.IsWindowVisible(h) || N.IsIconic(h)) return true;
                if ((N.GetWindowLong(h, -20) & (0x80 | 0x20 | 0x08000000)) != 0 || N.GetWindowTextLength(h) == 0) return true;
                N.DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (cloaked != 0) return true;
                var sb = new StringBuilder(64); N.GetClassName(h, sb, 64); if (Skip.Contains(sb.ToString())) return true;
                N.DwmGetWindowAttribute(h, 9, out N.RECT r, 16);
                int w = r.R - r.L, hh = r.B - r.T; if (w < 100 || hh < 50) return true;
                if (r.T > 24) specs.Add(new Spec { Key = "w" + h, X = r.L, Y = r.T, W = w, Cap = 13, Above = wins.Count });
                wins.Add(new RectangleF(r.L, r.T, w, hh));
                return true;
            }, IntPtr.Zero);

            var tb = Tray; N.RECT t = default; if (tb != IntPtr.Zero) N.GetWindowRect(tb, out t);
            Refresh(tb, clear);
            if (!clear && tb != IntPtr.Zero && t.T > sh / 2)
                specs.Add(new Spec { Key = "tb", X = t.L, Y = t.T, W = t.R - t.L, Cap = 9 });
            else
            {   // transparent taskbar: snow lies on icons, the rest falls to the bottom of the screen
                specs.Add(new Spec { Key = "floor", X = 0, Y = sh, W = sw, Cap = 6 });
                foreach (var q in icons) specs.Add(new Spec { Key = "t" + (int)(q.X / 6), X = q.X, Y = q.Y + 6, W = (int)q.Width, Cap = 10, Pass = true });
            }
            foreach (var q in desk) specs.Add(new Spec { Key = "d" + (int)q.X + "_" + (int)q.Y, X = q.X, Y = q.Y + 4, W = (int)q.Width, Cap = 8, Above = wins.Count });
            e.Sync(wins, specs);
        }

        static void Refresh(IntPtr tb, bool clear) // slow lookups run in the background
        {
            if ((DateTime.Now - last).TotalSeconds < 1.5 || System.Threading.Interlocked.Exchange(ref busy, 1) == 1) return;
            last = DateTime.Now;
            Task.Run(() =>
            {
                try { icons = clear && tb != IntPtr.Zero ? Icons(tb) : new List<RectangleF>(); desk = Desk(); }
                catch { }
                finally { busy = 0; }
            });
        }

        static List<RectangleF> Icons(IntPtr tb)
        {
            var l = new List<RectangleF>(); N.GetWindowRect(tb, out N.RECT t);
            var all = AutomationElement.FromHandle(tb).FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement b in all)
            {
                var q = b.Current.BoundingRectangle;
                if (q.IsEmpty || q.Width < 20 || q.Width > 140 || q.Y < t.T - 4 || q.Y > t.B) continue;
                l.Add(new RectangleF((float)q.X, (float)q.Y, (float)q.Width, (float)q.Height));
            }
            return l;
        }

        static List<RectangleF> Desk() // read desktop icon rects from Explorer's SysListView32
        {
            var l = new List<RectangleF>(); IntPtr lv = IntPtr.Zero;
            N.EnumWindows((h, _) =>
            {
                var v = N.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (v != IntPtr.Zero) { lv = N.FindWindowEx(v, IntPtr.Zero, "SysListView32", null); if (lv != IntPtr.Zero) return false; }
                return true;
            }, IntPtr.Zero);
            if (lv == IntPtr.Zero || !N.IsWindowVisible(lv)) return l;
            N.GetWindowThreadProcessId(lv, out uint pid);
            var proc = N.OpenProcess(0x38, false, pid); if (proc == IntPtr.Zero) return l;
            var mem = N.VirtualAllocEx(proc, IntPtr.Zero, new UIntPtr(16), 0x3000, 4);
            var org = new N.PT(); N.ClientToScreen(lv, ref org);
            int n = (int)N.SendMessage(lv, 0x1004, IntPtr.Zero, IntPtr.Zero); // LVM_GETITEMCOUNT
            var buf = new byte[16];
            for (int i = 0; i < n && i < 200; i++)
            {
                BitConverter.GetBytes(1).CopyTo(buf, 0); // LVIR_ICON
                N.WriteProcessMemory(proc, mem, buf, 16, out _);
                N.SendMessage(lv, 0x100E, (IntPtr)i, mem); // LVM_GETITEMRECT
                N.ReadProcessMemory(proc, mem, buf, 16, out _);
                int left = BitConverter.ToInt32(buf, 0), top = BitConverter.ToInt32(buf, 4), right = BitConverter.ToInt32(buf, 8);
                l.Add(new RectangleF(org.X + left, org.Y + top, right - left, 0));
            }
            N.VirtualFreeEx(proc, mem, UIntPtr.Zero, 0x8000); N.CloseHandle(proc);
            return l;
        }
    }

    /// <summary>Full-screen, click-through, per-pixel-alpha window that draws everything.</summary>
    class Overlay : Form
    {
        readonly Engine eng; readonly int W, H;
        readonly IntPtr memDc, dib, old; readonly Bitmap bmp; readonly Graphics g;
        readonly NotifyIcon tray = new(); readonly System.Windows.Forms.Timer timer = new();
        readonly N.HookProc hookProc; IntPtr hook;
        readonly System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        bool clear; int tick; double last;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8; return cp; } // layered, transparent, toolwindow, noactivate, topmost
        }
        protected override bool ShowWithoutActivation => true;

        public Overlay()
        {
            var b = Screen.PrimaryScreen.Bounds; W = b.Width; H = b.Height;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = b; TopMost = true;
            eng = new Engine(W, H);

            var bi = new N.BMI { Size = 40, W = W, H = -H, Planes = 1, Bpp = 32 };
            var sdc = N.GetDC(IntPtr.Zero); memDc = N.CreateCompatibleDC(sdc);
            dib = N.CreateDIBSection(sdc, ref bi, 0, out var bits, IntPtr.Zero, 0);
            old = N.SelectObject(memDc, dib); N.ReleaseDC(IntPtr.Zero, sdc);
            bmp = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bits);
            g = Graphics.FromImage(bmp); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            hookProc = HookCb; hook = N.SetWindowsHookEx(14, hookProc, N.GetModuleHandle(null), 0);

            var menu = new ContextMenuStrip();
            var ti = new ToolStripMenuItem("Transparent taskbar") { CheckOnClick = true };
            ti.CheckedChanged += (s, e) => { clear = ti.Checked; if (!clear) Accent(0); };
            menu.Items.Add(ti);
            menu.Items.Add("Clear all snow", null, (s, e) => eng.Clear());
            menu.Items.Add("Call snowplow", null, (s, e) => eng.StartPlow());
            menu.Items.Add("Exit", null, (s, e) => Close());
            tray.Icon = SystemIcons.Application; tray.Text = "DeepVisuals"; tray.ContextMenuStrip = menu; tray.Visible = true;

            timer.Interval = 30; timer.Tick += Tick; timer.Start();
        }

        void Tick(object s, EventArgs e)
        {
            double now = sw.Elapsed.TotalSeconds; float dt = (float)Math.Min(now - last, 0.05); last = now;
            if (tick++ % 15 == 0) { N.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); if (clear) Accent(2); }
            Scan.Run(eng, Handle, clear, W, H);
            eng.Update(dt);
            g.Clear(Color.Transparent); eng.Draw(g);
            var pos = new N.PT { X = Left, Y = Top }; var size = new N.SZ { W = W, H = H }; var src = new N.PT();
            var bl = new N.BLEND { Op = 0, Flags = 0, Alpha = 255, Fmt = 1 };
            N.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, memDc, ref src, 0, ref bl, 2);
        }

        IntPtr HookCb(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int m = (int)w; var p = Marshal.PtrToStructure<N.MSLL>(l).Pt;
                if (m == 0x201) { if ((N.GetAsyncKeyState(0x11) & 0x8000) != 0 && (N.GetAsyncKeyState(0x12) & 0x8000) != 0 && eng.Down(p.X, p.Y)) return (IntPtr)1; }
                else if (m == 0x200) eng.Move(p.X, p.Y);
                else if (m == 0x202 && eng.Up()) return (IntPtr)1;
            }
            return N.CallNextHookEx(hook, code, w, l);
        }

        static void Accent(int state) // 2 = fully transparent taskbar, 0 = back to normal
        {
            var tb = Scan.Tray; if (tb == IntPtr.Zero) return;
            var p = new N.ACCENT { State = state, Flags = 2 };
            int sz = Marshal.SizeOf(p); var ptr = Marshal.AllocHGlobal(sz); Marshal.StructureToPtr(p, ptr, false);
            var d = new N.WCAD { Attr = 19, Data = ptr, Size = sz };
            N.SetWindowCompositionAttribute(tb, ref d); Marshal.FreeHGlobal(ptr);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop(); N.UnhookWindowsHookEx(hook); if (clear) Accent(0);
            tray.Visible = false; tray.Dispose();
            g.Dispose(); bmp.Dispose(); N.SelectObject(memDc, old); N.DeleteObject(dib); N.DeleteDC(memDc);
            base.OnFormClosed(e);
        }
    }
}
