using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MonitorPin
{
    /// <summary>Owner-drawn tray menu (a ContextMenuStrip can't be themed this far or rendered for screenshots).</summary>
    internal sealed class TrayMenuForm : CanvasForm
    {
        readonly AppController app;
        const float W = 330, HeaderH = 30, RuleH = 40, ItemH = 36, SepH = 11, Pad = 6;
        const int MaxRules = 6;

        public TrayMenuForm(AppController app)
        {
            this.app = app;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Text = "MonitorPin menu";
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; cp.ClassStyle |= Native.CS_DROPSHADOW; return cp; }
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Hide(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void ShowAt(Point anchor)
        {
            app.RefreshMonitors();
            if (!IsHandleCreated) CreateHandle();
            UiScale = Native.DpiScaleAt(anchor);
            var ps = PixelSize;
            var wa = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X - ps.Width, y = anchor.Y - ps.Height;
            if (x < wa.Left) x = anchor.X;
            if (y < wa.Top) y = anchor.Y;
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - ps.Width));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - ps.Height));
            Bounds = new Rectangle(x, y, ps.Width, ps.Height);
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        int RuleRows => Math.Max(1, Math.Min(MaxRules, app.Settings.Rules.Count));
        public override SizeF LogicalSize => new SizeF(W, Pad * 2 + HeaderH + RuleRows * RuleH + SepH * 3 + ItemH * 6);

        void Do(Action a) { Hide(); a(); }

        protected override void Render(Graphics g)
        {
            g.Clear(Color.FromArgb(0x16, 0x18, 0x2B));
            float y = Pad;
            Theme.Text(g, "PINNED APPS", Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(18, y, 200, HeaderH));
            y += HeaderH;
            if (app.Settings.Rules.Count == 0)
            {
                Theme.Text(g, "No rules yet", Theme.Ui(12.5f), Theme.SubText, new RectangleF(18, y, W - 36, RuleH));
                y += RuleH;
            }
            foreach (var r in app.Settings.Rules.Take(MaxRules))
            {
                string key = "r_" + r.Id;
                var rr = new RectangleF(Pad, y, W - 2 * Pad, RuleH);
                if (IsHover(key)) Theme.Fill(g, rr, 7, Theme.CardHover);
                var icon = WinUtil.AppIcon(r.ExePath);
                var ir = new RectangleF(rr.X + 12, rr.Y + 10, 20, 20);
                if (icon != null) g.DrawImage(icon, ir); else Theme.Glyph(g, Theme.GApps, 13, Theme.SubText, ir);
                var mon = r.ResolveMonitor(app.Monitors);
                Theme.Text(g, r.Label, Theme.Ui(13, true), r.Enabled ? Theme.Fg : Theme.Faint, new RectangleF(rr.X + 44, rr.Y + 3, 150, 20));
                Theme.Text(g, "\u2192 " + (mon != null ? mon.ToString() : "not connected") + "  \u00B7  " + Rule.ModeName(r.Mode), Theme.Ui(11),
                    mon == null ? Theme.Warn : Theme.Faint, new RectangleF(rr.X + 44, rr.Y + 21, 210, 16));
                Theme.Toggle(g, new RectangleF(rr.Right - 12 - 34, rr.Y + (RuleH - 18) / 2, 34, 18), r.Enabled, IsHover(key));
                AddHit(rr, key, () => { app.SetEnabled(r, !r.Enabled); Invalidate(); });
                y += RuleH;
            }
            y = Sep(g, y);
            Item(g, ref y, Theme.GMove, "Move pinned apps now", () => app.MoveAllNow(), app.ActiveRuleCount > 0);
            Item(g, ref y, Theme.GAdd, "Add rule\u2026", () => { app.ShowMain(); app.EditRule(null); });
            y = Sep(g, y);
            Item(g, ref y, Theme.GOpen, "Open MonitorPin", app.ShowMain);
            bool paused = app.Settings.Paused;
            Item(g, ref y, Theme.GPause, "Pause pinning", () => app.SetPaused(!paused), toggle: paused);
            bool startup = Startup.IsEnabled;
            Item(g, ref y, Theme.GRecent, "Start with Windows", () => Startup.Set(!startup), toggle: startup);
            y = Sep(g, y);
            Item(g, ref y, Theme.GPower, "Exit", app.ExitApp);
        }

        float Sep(Graphics g, float y)
        {
            using (var p = new Pen(Color.FromArgb(0x2A, 0x2E, 0x4D), 1f)) g.DrawLine(p, 14, y + SepH / 2, W - 14, y + SepH / 2);
            return y + SepH;
        }

        void Item(Graphics g, ref float y, string glyph, string text, Action act, bool enabled = true, bool? toggle = null)
        {
            string key = "i_" + text;
            var r = new RectangleF(Pad, y, W - 2 * Pad, ItemH);
            if (IsHover(key) && enabled) Theme.Fill(g, r, 7, Theme.CardHover);
            Theme.Glyph(g, glyph, 14, enabled ? Theme.SubText : Color.FromArgb(0x4A, 0x50, 0x78), new RectangleF(r.X + 10, r.Y, 26, ItemH));
            Theme.Text(g, text, Theme.Ui(13), enabled ? Theme.Fg : Theme.Faint, new RectangleF(r.X + 44, r.Y, 200, ItemH));
            if (toggle.HasValue)
                Theme.Toggle(g, new RectangleF(r.Right - 12 - 34, r.Y + (ItemH - 18) / 2, 34, 18), toggle.Value, IsHover(key));
            if (enabled) AddHit(r, key, () => Do(act));
            y += ItemH;
        }
    }
}
