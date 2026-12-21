using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MonitorPin
{
    internal sealed class MainForm : CanvasForm
    {
        readonly AppController app;
        readonly Timer clock;
        Rule armedDelete;
        DateTime armedAt;

        const float W = 720, Pad = 16, RuleH = 68, RuleGap = 8, ActH = 30, MonH = 168;
        const int MaxActivity = 5;

        public MainForm(AppController app)
        {
            this.app = app;
            DragHeight = 48;
            ShowInTaskbar = true;
            Icon = Theme.LoadIcon(32);
            KeyPreview = true;
            Text = "MonitorPin";
            app.StateChanged += OnState;
            clock = new Timer { Interval = 1000 };
            clock.Tick += (s, e) => { if (armedDelete != null && (DateTime.Now - armedAt).TotalSeconds > 3) { armedDelete = null; Invalidate(); } };
        }

        void OnState()
        {
            if (IsDisposed) return;
            ApplySize();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) { app.RefreshMonitors(); clock.Start(); } else clock.Stop();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { app.StateChanged -= OnState; clock.Dispose(); }
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Hide(); return true; }
            if (keyData == (Keys.Control | Keys.N)) { app.EditRule(null); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public void ShowAndActivate()
        {
            if (!Visible)
            {
                var pt = Cursor.Position;
                UiScale = Native.DpiScaleAt(pt);
                var ps = PixelSize;
                var wa = Screen.FromPoint(pt).WorkingArea;
                Location = new Point(wa.Left + (wa.Width - ps.Width) / 2, wa.Top + Math.Max(0, (wa.Height - ps.Height) / 2));
                ClientSize = ps;
                Show();
                ApplySize();
            }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        float RulesTop => 56 + 76 + 22 + 22 + MonH + 20 + 34;
        float RulesH => app.Settings.Rules.Count == 0 ? 104 : app.Settings.Rules.Count * (RuleH + RuleGap) - RuleGap;
        int ActCount => Math.Max(1, Math.Min(MaxActivity, ActivityLog.Items.Count));

        public override SizeF LogicalSize => new SizeF(W, RulesTop + RulesH + 22 + 26 + ActCount * ActH + 16 + 56 + 16);

        protected override void Render(Graphics g)
        {
            DrawTitleBar(g, "MonitorPin", "pin apps to monitors", true, Hide);
            float y = 56;
            DrawStatus(g, y);
            y += 76 + 22;

            SectionLabel(g, "Your monitors", Pad + 2, y, 200);
            Theme.Text(g, app.Monitors.Count == 1 ? "1 monitor connected" : $"{app.Monitors.Count} monitors connected", Theme.Ui(11.5f), Theme.Faint,
                new RectangleF(W - Pad - 220, y, 218, 18), StringAlignment.Far);
            y += 22;
            var card = new RectangleF(Pad, y, W - 2 * Pad, MonH);
            Theme.Fill(g, card, 12, Theme.Card);
            MonitorView.Draw(g, RectangleF.Inflate(card, -18, -14), app.Monitors,
                m => app.Settings.Rules.Any(r => r.Enabled && r.ResolveMonitor(app.Monitors) == m),
                m => false,
                m =>
                {
                    int n = app.Settings.Rules.Count(r => r.Enabled && r.ResolveMonitor(app.Monitors) == m);
                    return n == 0 ? "no apps pinned" : n == 1 ? "1 app pinned" : n + " apps pinned";
                });
            y += MonH + 20;

            SectionLabel(g, "Rules", Pad + 2, y + 6, 200);
            var add = new RectangleF(W - Pad - 116, y, 116, 30);
            if (IsHover("add")) Theme.FillGradient(g, add, 8, Theme.Mix(Theme.Accent, Color.White, 0.12f), Theme.Mix(Theme.Accent2, Color.White, 0.12f), 0f);
            else Theme.FillGradient(g, add, 8, Theme.Accent, Theme.Accent2, 0f);
            Theme.Glyph(g, Theme.GAdd, 12, Color.White, new RectangleF(add.X + 10, add.Y, 18, add.Height));
            Theme.Text(g, "Add rule", Theme.Ui(12.5f, true), Color.White, new RectangleF(add.X + 32, add.Y, add.Width - 36, add.Height));
            AddHit(add, "add", () => app.EditRule(null));
            y += 34;

            y = RulesTop;
            if (app.Settings.Rules.Count == 0)
            {
                var r = new RectangleF(Pad, y, W - 2 * Pad, 104);
                Theme.Fill(g, r, 12, Theme.Card);
                Theme.Stroke(g, RectangleF.Inflate(r, -0.5f, -0.5f), 12, Color.FromArgb(0x2E, 0x33, 0x55));
                Theme.Glyph(g, Theme.GPin, 22, Theme.Accent, new RectangleF(r.X, r.Y + 14, r.Width, 30));
                Theme.Text(g, "No rules yet", Theme.Ui(14, true), Theme.Fg, new RectangleF(r.X, r.Y + 46, r.Width, 22), StringAlignment.Center);
                Theme.Text(g, "Add a rule to make an app always open on the monitor you pick.", Theme.Ui(12), Theme.SubText, new RectangleF(r.X, r.Y + 68, r.Width, 20), StringAlignment.Center);
                AddHit(r, "add_empty", () => app.EditRule(null));
                y += 104;
            }
            foreach (var rule in app.Settings.Rules.ToList())
            {
                DrawRule(g, rule, new RectangleF(Pad, y, W - 2 * Pad, RuleH));
                y += RuleH + RuleGap;
            }
            if (app.Settings.Rules.Count > 0) y -= RuleGap;
            y += 22;

            SectionLabel(g, "Recent activity", Pad + 2, y, 200);
            y += 26;
            DrawActivity(g, y);
            y += ActCount * ActH + 16;

            DrawFooter(g, new RectangleF(Pad, y, W - 2 * Pad, 56));
        }

        void DrawStatus(Graphics g, float y)
        {
            var r = new RectangleF(Pad, y, W - 2 * Pad, 76);
            bool on = !app.Settings.Paused;
            Theme.Fill(g, r, 12, Theme.Card);
            if (on) Theme.FillGradient(g, new RectangleF(r.X, r.Y, r.Width, r.Height), 12, Color.FromArgb(0x2A, 0x1B, 0x2B), Color.FromArgb(0x1A, 0x1D, 0x33), 0f);
            var ic = new RectangleF(r.X + 16, r.Y + 16, 44, 44);
            if (on) Theme.FillCircleGradient(g, ic, Theme.Accent, Theme.Accent2);
            else Theme.Circle(g, ic, Color.FromArgb(0x2C, 0x31, 0x55));
            Theme.Glyph(g, on ? Theme.GPin : Theme.GPause, 18, on ? Color.White : Theme.SubText, ic);

            int active = app.ActiveRuleCount, total = app.Settings.Rules.Count;
            Theme.Text(g, on ? "Pinning is on" : "Pinning is paused", Theme.Ui(16, true), Theme.Fg, new RectangleF(r.X + 74, r.Y + 14, 300, 26));
            string sub = on
                ? (total == 0 ? "Add a rule below to get started" : $"Watching for new windows  \u00B7  {active} of {total} rule{(total == 1 ? "" : "s")} on")
                : "New windows open wherever their app puts them";
            Theme.Text(g, sub, Theme.Ui(12), Theme.SubText, new RectangleF(r.X + 74, r.Y + 40, 340, 20));

            var mv = new RectangleF(r.Right - 16 - 44 - 14 - 128, r.Y + 22, 128, 32);
            bool canMove = active > 0;
            Theme.Fill(g, mv, 8, IsHover("moveall") && canMove ? Theme.CardHover : Theme.Chip);
            Theme.Stroke(g, mv, 8, Color.FromArgb(0x38, 0x3D, 0x63));
            Theme.Glyph(g, Theme.GMove, 13, canMove ? Theme.Accent : Theme.Faint, new RectangleF(mv.X + 8, mv.Y, 22, mv.Height));
            Theme.Text(g, "Move all now", Theme.Ui(12.5f, true), canMove ? Theme.Fg : Theme.Faint, new RectangleF(mv.X + 32, mv.Y, mv.Width - 34, mv.Height));
            if (canMove) AddHit(mv, "moveall", app.MoveAllNow);

            var tg = new RectangleF(r.Right - 16 - 44, r.Y + 27, 44, 22);
            Theme.Toggle(g, tg, on, IsHover("pause"));
            AddHit(RectangleF.Inflate(tg, 6, 8), "pause", () => app.SetPaused(on));
        }

        void DrawRule(Graphics g, Rule rule, RectangleF r)
        {
            string k = rule.Id;
            bool en = rule.Enabled;
            Theme.Fill(g, r, 12, IsHover("rule_" + k) ? Theme.CardHover : Theme.Card);
            AddHit(r, "rule_" + k, () => app.EditRule(rule));
            Color fg = en ? Theme.Fg : Theme.Faint, sub = en ? Theme.SubText : Color.FromArgb(0x55, 0x5A, 0x7E);

            // app icon
            var ir = new RectangleF(r.X + 14, r.Y + (r.Height - 40) / 2, 40, 40);
            Theme.Fill(g, ir, 9, Color.FromArgb(0x24, 0x28, 0x45));
            var icon = WinUtil.AppIcon(rule.ExePath);
            if (icon != null)
            {
                var st = g.Save();
                if (!en) { using (var ia = Dim()) g.DrawImage(icon, Rectangle.Round(RectangleF.Inflate(ir, -6, -6)), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, ia); }
                else g.DrawImage(icon, RectangleF.Inflate(ir, -6, -6));
                g.Restore(st);
            }
            else Theme.Glyph(g, Theme.GApps, 16, sub, ir);

            Theme.Text(g, rule.Label, Theme.Ui(14, true), fg, new RectangleF(r.X + 66, r.Y + 13, 164, 22));
            string s2 = rule.ExeFile.ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(rule.TitleContains)) s2 += "  \u00B7  title has \u201C" + rule.TitleContains.Trim() + "\u201D";
            Theme.Text(g, s2, Theme.Ui(11.5f), sub, new RectangleF(r.X + 66, r.Y + 35, 164, 18));

            // target
            float tx = r.X + 236;
            Theme.Glyph(g, Theme.GArrow, 12, en ? Theme.Accent : Theme.Faint, new RectangleF(tx, r.Y + 13, 16, 22));
            var mon = rule.ResolveMonitor(app.Monitors);
            string target = mon != null ? mon.ToString() : (string.IsNullOrEmpty(rule.MonitorName) ? "Monitor" : rule.MonitorName);
            Theme.Text(g, target, Theme.Ui(13, true), fg, new RectangleF(tx + 20, r.Y + 13, 150, 22));
            var bits = new List<string> { Rule.ModeName(rule.Mode) };
            if (rule.FirstWindowOnly) bits.Add("1st window");
            if (rule.DelayMs > 0) bits.Add("+" + (rule.DelayMs >= 1000 ? (rule.DelayMs / 1000.0).ToString("0.#") + " s" : rule.DelayMs + " ms"));
            if (mon == null) Theme.Text(g, "monitor not connected", Theme.Ui(11.5f, true), Theme.Warn, new RectangleF(tx + 20, r.Y + 35, 150, 18));
            else Theme.Text(g, string.Join("  \u00B7  ", bits), Theme.Ui(11.5f), sub, new RectangleF(tx + 20, r.Y + 35, 150, 18));

            // actions
            float bx = r.Right - 14 - 40;
            var tg = new RectangleF(bx, r.Y + (r.Height - 22) / 2, 40, 22);
            Theme.Toggle(g, tg, en, IsHover("tg_" + k));
            AddHit(RectangleF.Inflate(tg, 6, 10), "tg_" + k, () => app.SetEnabled(rule, !en));

            bool armed = armedDelete == rule;
            bx -= 12 + (armed ? 64 : 32);
            var del = new RectangleF(bx, r.Y + (r.Height - 32) / 2, armed ? 64 : 32, 32);
            if (armed) { Theme.Fill(g, del, 8, Color.FromArgb(0xC4, 0x2B, 0x1C)); Theme.Text(g, "Delete", Theme.Ui(12, true), Color.White, del, StringAlignment.Center, StringAlignment.Center, false); }
            else
            {
                if (IsHover("del_" + k)) Theme.Fill(g, del, 8, Color.FromArgb(0x3A, 0x22, 0x2C));
                Theme.Glyph(g, Theme.GDelete, 13, IsHover("del_" + k) ? Theme.Danger : Theme.SubText, del);
            }
            AddHit(del, "del_" + k, () =>
            {
                if (armedDelete == rule) { armedDelete = null; app.DeleteRule(rule); }
                else { armedDelete = rule; armedAt = DateTime.Now; Invalidate(); }
            });

            bx -= 4 + 32;
            var ed = new RectangleF(bx, r.Y + (r.Height - 32) / 2, 32, 32);
            if (IsHover("ed_" + k)) Theme.Fill(g, ed, 8, Color.FromArgb(0x2C, 0x31, 0x55));
            Theme.Glyph(g, Theme.GEdit, 13, IsHover("ed_" + k) ? Theme.Fg : Theme.SubText, ed);
            AddHit(ed, "ed_" + k, () => app.EditRule(rule));

            bx -= 6 + 100;
            var mv = new RectangleF(bx, r.Y + (r.Height - 32) / 2, 100, 32);
            bool canMove = en && mon != null;
            Theme.Fill(g, mv, 8, IsHover("mv_" + k) && canMove ? Color.FromArgb(0x33, 0x2A, 0x46) : Theme.Chip);
            Theme.Glyph(g, Theme.GMove, 12, canMove ? Theme.Accent : Theme.Faint, new RectangleF(mv.X + 8, mv.Y, 22, mv.Height));
            Theme.Text(g, "Move now", Theme.Ui(12, true), canMove ? Theme.Fg : Theme.Faint, new RectangleF(mv.X + 32, mv.Y, mv.Width - 32, mv.Height), ellipsis: false);
            if (canMove) AddHit(mv, "mv_" + k, () => app.MoveNow(rule));
        }

        static System.Drawing.Imaging.ImageAttributes Dim()
        {
            var ia = new System.Drawing.Imaging.ImageAttributes();
            var cm = new System.Drawing.Imaging.ColorMatrix(new[]
            {
                new float[] { .3f, .3f, .3f, 0, 0 }, new float[] { .3f, .3f, .3f, 0, 0 }, new float[] { .3f, .3f, .3f, 0, 0 },
                new float[] { 0, 0, 0, .55f, 0 }, new float[] { 0, 0, 0, 0, 1 },
            });
            ia.SetColorMatrix(cm);
            return ia;
        }

        void DrawActivity(Graphics g, float y)
        {
            var card = new RectangleF(Pad, y - 6, W - 2 * Pad, ActCount * ActH + 12);
            Theme.Fill(g, card, 12, Theme.Card);
            if (ActivityLog.Items.Count == 0)
            {
                Theme.Text(g, "Nothing moved yet. Open a pinned app and it shows up here.", Theme.Ui(12), Theme.Faint, new RectangleF(Pad + 16, y, W - 2 * Pad - 32, ActH));
                return;
            }
            foreach (var e in ActivityLog.Items.Take(MaxActivity))
            {
                var row = new RectangleF(Pad + 14, y, W - 2 * Pad - 28, ActH);
                Theme.Text(g, e.Time.ToString("HH:mm:ss"), Theme.Ui(11.5f), Theme.Faint, new RectangleF(row.X, row.Y, 62, ActH));
                Color c = !e.Ok ? Theme.Danger : e.Note.StartsWith("already") ? Theme.SubText : Theme.Ok;
                Theme.Glyph(g, !e.Ok ? Theme.GWarn : Theme.GCheck, 11, c, new RectangleF(row.X + 64, row.Y, 18, ActH));
                string verb = !e.Ok ? "Couldn't move" : e.Note.StartsWith("already") ? "Left" : "Moved";
                string text = $"{verb} {e.AppName}  \u2192  {e.Monitor}";
                Theme.Text(g, text, Theme.Ui(12.5f), Theme.Fg, new RectangleF(row.X + 88, row.Y, 340, ActH));
                Theme.Text(g, e.Ok ? e.Mode + "  \u00B7  " + e.Note : e.Note, Theme.Ui(11.5f), e.Ok ? Theme.Faint : Theme.Danger,
                    new RectangleF(row.Right - 220, row.Y, 220, ActH), StringAlignment.Far);
                y += ActH;
            }
        }

        void DrawFooter(Graphics g, RectangleF r)
        {
            Theme.Fill(g, r, 12, Theme.Card);
            bool st = Startup.IsEnabled;
            var tg = new RectangleF(r.X + 16, r.Y + (r.Height - 22) / 2, 40, 22);
            Theme.Toggle(g, tg, st, IsHover("startup"));
            Theme.Text(g, "Start with Windows", Theme.Ui(13, true), Theme.Fg, new RectangleF(tg.Right + 12, r.Y + 8, 200, 22));
            Theme.Text(g, "Runs quietly in the tray after you sign in", Theme.Ui(11.5f), Theme.SubText, new RectangleF(tg.Right + 12, r.Y + 28, 260, 18));
            AddHit(new RectangleF(r.X + 8, r.Y + 6, 300, r.Height - 12), "startup", () => { Startup.Set(!st); Invalidate(); });

            string tip = "Tip: pick a window with the Pick button, or press Ctrl+N";
            Theme.Text(g, tip, Theme.Ui(11.5f), Theme.Faint, new RectangleF(r.Right - 336, r.Y, 320, r.Height), StringAlignment.Far);
        }
    }
}
