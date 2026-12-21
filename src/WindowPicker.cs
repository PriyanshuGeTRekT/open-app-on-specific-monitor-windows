using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MonitorPin
{
    /// <summary>
    /// "Pick a window": outlines the window under the mouse and returns the one the user clicks
    /// (the click itself is swallowed so it doesn't reach the app). Esc or right-click cancels.
    /// </summary>
    internal static class WindowPicker
    {
        static IntPtr hook;
        static Native.LowLevelProc proc;
        static Highlight highlight;
        static PickBanner banner;
        static Timer timer;
        static Action<IntPtr> done;
        static IntPtr current;
        static bool swallowUp;
        static readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;

        public static bool Active => hook != IntPtr.Zero;

        public static void Start(Action<IntPtr> onDone)
        {
            if (Active) return;
            done = onDone;
            current = IntPtr.Zero;
            highlight = new Highlight();
            banner = new PickBanner();
            banner.ShowOn(Cursor.Position);
            proc = HookProc;
            hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, proc, Native.GetModuleHandle(null), 0);
            timer = new Timer { Interval = 40 };
            timer.Tick += (s, e) => Track();
            timer.Start();
        }

        static IntPtr Under(Point p)
        {
            var h = Native.WindowFromPoint(new Native.POINT(p.X, p.Y));
            if (h == IntPtr.Zero) return IntPtr.Zero;
            h = Native.GetAncestor(h, Native.GA_ROOT);
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (pid == ownPid) return IntPtr.Zero;
            return WinUtil.IsAppWindow(h) ? h : IntPtr.Zero;
        }

        static void Track()
        {
            if ((Native.GetAsyncKeyState(0x1B) & 0x8000) != 0) { Finish(IntPtr.Zero); return; }
            var h = Under(Cursor.Position);
            if (h == current) return;
            current = h;
            if (h == IntPtr.Zero) { highlight.Hide(); banner.SetTarget(null); return; }
            Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, Marshal.SizeOf(typeof(Native.RECT)));
            highlight.ShowAround(r.ToRectangle());
            var path = WinUtil.WindowProcessPath(h, out _);
            var name = WinUtil.ProcessNameFromPath(path);
            banner.SetTarget(name.Length == 0 ? null : WinUtil.FriendlyAppName(path, name) + "  (" + name.ToLowerInvariant() + ".exe)");
        }

        static IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN)
                {
                    var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                    var p = new Point(info.pt.X, info.pt.Y);
                    // Clicks on MonitorPin's own banner pass through (its Cancel button).
                    var raw = Native.GetAncestor(Native.WindowFromPoint(info.pt), Native.GA_ROOT);
                    if (banner != null && raw == banner.Handle) return Native.CallNextHookEx(hook, code, wParam, lParam);
                    swallowUp = true;
                    if (msg == Native.WM_RBUTTONDOWN) banner.BeginInvoke((Action)(() => Finish(IntPtr.Zero)));
                    else
                    {
                        var h = Under(p);
                        if (h != IntPtr.Zero) banner.BeginInvoke((Action)(() => Finish(h)));
                    }
                    return (IntPtr)1;
                }
                if ((msg == Native.WM_LBUTTONUP || msg == Native.WM_RBUTTONUP) && swallowUp) { swallowUp = false; return (IntPtr)1; }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        public static void Finish(IntPtr picked)
        {
            if (!Active) return;
            Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            timer.Stop(); timer.Dispose();
            highlight.Close(); banner.Close();
            var d = done; done = null;
            d?.Invoke(picked);
        }

        /// <summary>Screenshot mode: the banner as it looks while hovering a real app window.</summary>
        public static Bitmap RenderBanner(string target, float scale)
        {
            using (var b = new PickBanner()) { b.SetTarget(target); return b.RenderToBitmap(scale); }
        }

        /// <summary>Click-through accent outline around the window under the mouse.</summary>
        sealed class Highlight : Form
        {
            static readonly Color Key = Color.FromArgb(1, 2, 3);
            public Highlight()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                BackColor = Key;
                TransparencyKey = Key;
            }
            protected override bool ShowWithoutActivation => true;
            protected override CreateParams CreateParams
            {
                get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST; return cp; }
            }
            public void ShowAround(Rectangle r)
            {
                int t = 4;
                Bounds = Rectangle.Inflate(r, t, t);
                if (!Visible) Show();
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Key);
                int t = (int)Math.Max(3, 4 * Native.DpiScaleAt(Location));
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle, Theme.Accent, Theme.Accent2, 0f))
                using (var p = new Pen(b, t)) e.Graphics.DrawRectangle(p, t / 2, t / 2, Width - t, Height - t);
            }
        }

        /// <summary>Floating instructions at the top of the screen.</summary>
        sealed class PickBanner : CanvasForm
        {
            string target;
            public PickBanner() { ShowInTaskbar = false; TopMost = true; Text = "Pick a window"; }
            protected override bool ShowWithoutActivation => true;
            protected override CreateParams CreateParams
            {
                get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE; cp.ClassStyle |= Native.CS_DROPSHADOW; return cp; }
            }
            public override SizeF LogicalSize => new SizeF(520, 64);
            public void ShowOn(Point p)
            {
                if (!IsHandleCreated) CreateHandle();
                UiScale = Native.DpiScaleAt(p);
                var ps = PixelSize;
                var wa = Screen.FromPoint(p).WorkingArea;
                Bounds = new Rectangle(wa.Left + (wa.Width - ps.Width) / 2, wa.Top + (int)(24 * UiScale), ps.Width, ps.Height);
                Show();
            }
            public void SetTarget(string t) { if (t != target) { target = t; Invalidate(); } }
            protected override void Render(Graphics g)
            {
                g.Clear(Color.FromArgb(0x16, 0x18, 0x2B));
                var ic = new RectangleF(14, 14, 36, 36);
                Theme.FillCircleGradient(g, ic, Theme.Accent, Theme.Accent2);
                Theme.Glyph(g, Theme.GPointer, 16, Color.White, ic);
                Theme.Text(g, "Click the window you want to pin", Theme.Ui(14, true), Theme.Fg, new RectangleF(62, 10, 330, 22));
                Theme.Text(g, target != null ? "Under the mouse: " + target : "Move the mouse over any app window", Theme.Ui(11.5f), target != null ? Theme.AccentSoft : Theme.SubText,
                    new RectangleF(62, 32, 340, 20));
                var c = new RectangleF(520 - 14 - 96, 16, 96, 32);
                Theme.Fill(g, c, 8, IsHover("cancel") ? Theme.CardHover : Theme.Chip);
                Theme.Text(g, "Cancel  (Esc)", Theme.Ui(12, true), Theme.Fg, c, StringAlignment.Center, StringAlignment.Center, false);
                AddHit(c, "cancel", () => Finish(IntPtr.Zero));
            }
        }
    }
}
