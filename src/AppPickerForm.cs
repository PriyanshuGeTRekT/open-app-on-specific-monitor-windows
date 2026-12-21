using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MonitorPin
{
    /// <summary>Dropdown with every app that currently has a window open.</summary>
    internal sealed class AppPickerForm : CanvasForm
    {
        readonly List<RunningApp> apps;
        readonly Action<RunningApp> onPick;
        int scroll;
        const float W = 380, RowH = 46, HeadH = 34, Pad = 6;
        const int MaxRows = 8;

        public AppPickerForm(List<RunningApp> apps, Action<RunningApp> onPick)
        {
            this.apps = apps;
            this.onPick = onPick;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Text = "Running apps";
            foreach (var a in apps) WinUtil.AppIcon(a.ExePath, a.FirstWindow);
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; cp.ClassStyle |= Native.CS_DROPSHADOW; return cp; }
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); BeginInvoke((Action)Close); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int max = Math.Max(0, apps.Count - MaxRows);
            scroll = Math.Max(0, Math.Min(max, scroll - Math.Sign(e.Delta)));
            Invalidate();
        }

        public void ShowAt(Point topLeft, float scale)
        {
            if (!IsHandleCreated) CreateHandle();
            UiScale = scale;
            var ps = PixelSize;
            var wa = Screen.FromPoint(topLeft).WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(topLeft.X, wa.Right - ps.Width));
            int y = Math.Max(wa.Top, Math.Min(topLeft.Y, wa.Bottom - ps.Height));
            Bounds = new Rectangle(x, y, ps.Width, ps.Height);
            Show();
            Activate();
        }

        int VisibleRows => Math.Max(1, Math.Min(MaxRows, apps.Count));
        public override SizeF LogicalSize => new SizeF(W, Pad * 2 + HeadH + VisibleRows * RowH);

        protected override void Render(Graphics g)
        {
            g.Clear(Color.FromArgb(0x16, 0x18, 0x2B));
            float y = Pad;
            Theme.Text(g, "RUNNING APPS", Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(16, y, 200, HeadH));
            Theme.Text(g, apps.Count + (apps.Count == 1 ? " app" : " apps") + " with open windows", Theme.Ui(11), Theme.Faint, new RectangleF(W - 216, y, 200, HeadH), StringAlignment.Far);
            y += HeadH;
            if (apps.Count == 0)
            {
                Theme.Text(g, "No app windows are open", Theme.Ui(12.5f), Theme.SubText, new RectangleF(16, y, W - 32, RowH));
                return;
            }
            foreach (var a in apps.Skip(scroll).Take(MaxRows))
            {
                string key = "a_" + a.Process;
                var r = new RectangleF(Pad, y, W - 2 * Pad, RowH);
                if (IsHover(key)) Theme.Fill(g, r, 8, Theme.CardHover);
                var icon = WinUtil.AppIcon(a.ExePath, a.FirstWindow);
                var ir = new RectangleF(r.X + 10, r.Y + 9, 28, 28);
                if (icon != null) g.DrawImage(icon, ir); else Theme.Glyph(g, Theme.GApps, 15, Theme.SubText, ir);
                Theme.Text(g, a.Name, Theme.Ui(13, true), Theme.Fg, new RectangleF(r.X + 50, r.Y + 5, r.Width - 140, 20));
                Theme.Text(g, a.Process.ToLowerInvariant() + ".exe", Theme.Ui(11), Theme.Faint, new RectangleF(r.X + 50, r.Y + 24, r.Width - 140, 16));
                string n = a.Windows == 1 ? "1 window" : a.Windows + " windows";
                Theme.Pill(g, n, 0, -100, Theme.SubText, Theme.Chip, out float pw, 10);
                Theme.Pill(g, n, r.Right - 10 - pw, r.Y + (RowH - 18) / 2, Theme.SubText, Theme.Chip, out _, 10);
                AddHit(r, key, () => { onPick(a); Close(); });
                y += RowH;
            }
            if (apps.Count > MaxRows)
            {
                // scroll indicator
                float track = VisibleRows * RowH - 8, th = track * MaxRows / apps.Count;
                float ty = Pad + HeadH + 4 + (track - th) * scroll / Math.Max(1, apps.Count - MaxRows);
                Theme.Fill(g, new RectangleF(W - 4, ty, 2.5f, th), 1.2f, Color.FromArgb(0x4A, 0x50, 0x80));
            }
        }
    }
}
