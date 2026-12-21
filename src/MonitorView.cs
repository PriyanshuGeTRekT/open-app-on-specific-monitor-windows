using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace MonitorPin
{
    /// <summary>Draws the real monitor arrangement (like Windows' Display settings) and the placement previews.</summary>
    internal static class MonitorView
    {
        /// <summary>Draws every monitor scaled into <paramref name="area"/>; returns each monitor's on-canvas rectangle.</summary>
        public static List<(MonitorInfo mon, RectangleF r)> Draw(Graphics g, RectangleF area, IList<MonitorInfo> mons,
            Func<MonitorInfo, bool> selected, Func<MonitorInfo, bool> hover, Func<MonitorInfo, string> badge = null, bool compact = false)
        {
            var result = new List<(MonitorInfo, RectangleF)>();
            if (mons.Count == 0)
            {
                Theme.Text(g, "No monitors found", Theme.Ui(12.5f), Theme.SubText, area, StringAlignment.Center);
                return result;
            }
            int minX = mons.Min(m => m.Bounds.Left), minY = mons.Min(m => m.Bounds.Top);
            int maxX = mons.Max(m => m.Bounds.Right), maxY = mons.Max(m => m.Bounds.Bottom);
            float k = Math.Min(area.Width / Math.Max(1, maxX - minX), area.Height / Math.Max(1, maxY - minY));
            float ox = area.X + (area.Width - (maxX - minX) * k) / 2, oy = area.Y + (area.Height - (maxY - minY) * k) / 2;

            foreach (var m in mons)
            {
                var r = new RectangleF(ox + (m.Bounds.Left - minX) * k + 3, oy + (m.Bounds.Top - minY) * k + 3,
                                       m.Bounds.Width * k - 6, m.Bounds.Height * k - 6);
                bool sel = selected?.Invoke(m) ?? false, hov = hover?.Invoke(m) ?? false;
                DrawOne(g, r, m, sel, hov, badge?.Invoke(m), compact);
                result.Add((m, r));
            }
            return result;
        }

        static void DrawOne(Graphics g, RectangleF r, MonitorInfo m, bool sel, bool hov, string badge, bool compact)
        {
            float rad = 8;
            // bezel + screen
            Theme.Fill(g, new RectangleF(r.X, r.Y + 3, r.Width, r.Height), rad, Color.FromArgb(0x0A, 0x0B, 0x14));
            if (sel) Theme.FillGradient(g, r, rad, Color.FromArgb(0x3A, 0x1E, 0x2E), Color.FromArgb(0x2E, 0x1F, 0x22), 60f);
            else Theme.FillGradient(g, r, rad, hov ? Color.FromArgb(0x26, 0x2B, 0x4A) : Color.FromArgb(0x1E, 0x22, 0x3C), hov ? Color.FromArgb(0x1E, 0x22, 0x3C) : Color.FromArgb(0x17, 0x1A, 0x2E), 60f);

            // taskbar strip where the work area ends (real taskbar position/size)
            if (m.WorkArea != m.Bounds && m.Bounds.Height > 0)
            {
                float sx = r.Width / m.Bounds.Width, sy = r.Height / m.Bounds.Height;
                var wa = m.WorkArea;
                RectangleF tb = RectangleF.Empty;
                if (wa.Bottom < m.Bounds.Bottom) tb = new RectangleF(r.X, r.Y + (wa.Bottom - m.Bounds.Top) * sy, r.Width, (m.Bounds.Bottom - wa.Bottom) * sy);
                else if (wa.Top > m.Bounds.Top) tb = new RectangleF(r.X, r.Y, r.Width, (wa.Top - m.Bounds.Top) * sy);
                else if (wa.Left > m.Bounds.Left) tb = new RectangleF(r.X, r.Y, (wa.Left - m.Bounds.Left) * sx, r.Height);
                else if (wa.Right < m.Bounds.Right) tb = new RectangleF(r.X + (wa.Right - m.Bounds.Left) * sx, r.Y, (m.Bounds.Right - wa.Right) * sx, r.Height);
                if (!tb.IsEmpty)
                {
                    tb.Height = Math.Max(tb.Height, 4); tb.Width = Math.Max(tb.Width, 4);
                    var st = g.Save();
                    using (var clip = Theme.Round(r, rad)) g.SetClip(clip);
                    using (var b = new SolidBrush(Color.FromArgb(sel ? 70 : 90, 0, 0, 0))) g.FillRectangle(b, tb);
                    g.Restore(st);
                }
            }
            if (sel) Theme.Stroke(g, r, rad, Theme.Accent, 2f);
            else Theme.Stroke(g, r, rad, hov ? Color.FromArgb(0x4A, 0x50, 0x80) : Color.FromArgb(0x33, 0x38, 0x5E), 1f);

            // number badge
            float bs = compact ? 20 : 24;
            var br = new RectangleF(r.X + 10, r.Y + 10, bs, bs);
            if (sel) Theme.FillCircleGradient(g, br, Theme.Accent, Theme.Accent2);
            else Theme.Circle(g, br, Color.FromArgb(0x2C, 0x31, 0x55));
            Theme.Text(g, m.Number.ToString(), Theme.Ui(compact ? 11 : 12.5f, true), sel ? Color.White : Theme.Fg, br, StringAlignment.Center, StringAlignment.Center, false);
            if (m.Primary && r.Width > 150)
            {
                Theme.Pill(g, "MAIN", br.Right + 8, br.Y + (bs - 18) / 2, Theme.SubText, Color.FromArgb(0x2A, 0x2F, 0x52), out _, 9.5f);
            }
            if (m.Simulated && r.Width > 150)
                Theme.Pill(g, "SIMULATED", br.Right + 8, br.Y + (bs - 18) / 2, Theme.Warn, Color.FromArgb(0x3A, 0x32, 0x1A), out _, 9.5f);

            // name + spec in the middle
            float cy = r.Y + r.Height / 2;
            float nameH = compact ? 20 : 24;
            Theme.Text(g, m.DisplayName, Theme.Ui(compact ? 13 : 15, true), Theme.Fg, new RectangleF(r.X + 8, cy - nameH + (compact ? 2 : 0), r.Width - 16, nameH), StringAlignment.Center);
            Theme.Text(g, m.Spec, Theme.Ui(compact ? 11 : 12), sel ? Theme.AccentSoft : Theme.SubText, new RectangleF(r.X + 8, cy + (compact ? 2 : 4), r.Width - 16, 18), StringAlignment.Center);
            if (!string.IsNullOrEmpty(badge) && r.Height > 90)
            {
                var f = Theme.Ui(10.5f, true);
                float w = Theme.Measure(g, badge, f) + 18;
                var pr = new RectangleF(r.X + (r.Width - w) / 2, r.Bottom - 30, w, 20);
                Theme.Fill(g, pr, 10, sel ? Color.FromArgb(90, Theme.Accent) : Color.FromArgb(0x2A, 0x2F, 0x52));
                Theme.Text(g, badge, f, sel ? Color.White : Theme.SubText, pr, StringAlignment.Center, StringAlignment.Center, false);
            }
        }

        /// <summary>A tiny monitor with a window showing where the app will land for each placement mode.</summary>
        public static void DrawModePreview(Graphics g, RectangleF r, PlaceMode mode, bool on)
        {
            var scr = r;
            Theme.Fill(g, scr, 4, Color.FromArgb(0x0E, 0x10, 0x1D));
            Theme.Stroke(g, scr, 4, on ? Color.FromArgb(160, Theme.Accent) : Color.FromArgb(0x3A, 0x40, 0x68), 1.2f);
            var inner = RectangleF.Inflate(scr, -3, -3);
            inner.Height -= 4; // taskbar
            using (var tb = new SolidBrush(Color.FromArgb(0x2A, 0x2F, 0x52))) g.FillRectangle(tb, scr.X + 3, scr.Bottom - 6, scr.Width - 6, 3);
            RectangleF w;
            switch (mode)
            {
                case PlaceMode.Relative: w = new RectangleF(inner.X + inner.Width * 0.12f, inner.Y + inner.Height * 0.14f, inner.Width * 0.5f, inner.Height * 0.55f); break;
                case PlaceMode.Center: w = new RectangleF(inner.X + inner.Width * 0.25f, inner.Y + inner.Height * 0.2f, inner.Width * 0.5f, inner.Height * 0.6f); break;
                case PlaceMode.Fill: w = RectangleF.Inflate(inner, -1.5f, -1.5f); break;
                default: w = inner; break;
            }
            Color a = on ? Theme.Accent : Color.FromArgb(0x5A, 0x60, 0x8C), b = on ? Theme.Accent2 : Color.FromArgb(0x48, 0x4E, 0x78);
            float rad = mode == PlaceMode.Maximize ? 1 : 2.5f;
            Theme.Fill(g, w, rad, Color.FromArgb(on ? 0x5A : 0x40, a));
            Theme.FillGradient(g, new RectangleF(w.X, w.Y, w.Width, Math.Min(5, w.Height)), rad, a, b, 0f);
        }
    }
}
