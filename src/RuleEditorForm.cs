using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MonitorPin
{
    /// <summary>Create or edit a rule: app â†’ monitor â†’ placement â†’ options.</summary>
    internal sealed class RuleEditorForm : CanvasForm
    {
        readonly AppController app;
        readonly Rule original;
        public readonly Rule Working;
        readonly TextBox titleBox;
        string error;
        AppPickerForm picker;
        bool picking;

        const float W = 640, Pad = 16;
        static readonly int[] Delays = { 0, 250, 500, 1000, 2000 };
        RectangleF titleField;

        public RuleEditorForm(AppController app, Rule rule)
        {
            this.app = app;
            original = rule;
            Working = rule?.Clone() ?? new Rule();
            DragHeight = 48;
            ShowInTaskbar = true;
            Icon = Theme.LoadIcon(32);
            KeyPreview = true;
            Text = rule == null ? "MonitorPin \u2013 new rule" : "MonitorPin \u2013 edit rule";

            if (rule == null || Working.ResolveMonitor(app.Monitors) == null)
            {
                // Default target: the first monitor that isn't the main one (the usual "open on my second screen").
                var m = app.Monitors.FirstOrDefault(x => !x.Primary) ?? app.Monitors.FirstOrDefault();
                if (m != null && rule == null) Working.SetMonitor(m);
            }

            titleBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(0x12, 0x14, 0x24),
                ForeColor = Theme.Fg,
                Text = Working.TitleContains ?? "",
            };
            titleBox.TextChanged += (s, e) => Working.TitleContains = titleBox.Text;
            Controls.Add(titleBox);
        }

        public void ShowNear(Form owner)
        {
            var pt = owner != null ? new Point(owner.Left + owner.Width / 2, owner.Top + 40) : Cursor.Position;
            UiScale = Native.DpiScaleAt(pt);
            var ps = PixelSize;
            var wa = Screen.FromPoint(pt).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - ps.Width) / 2, wa.Top + Math.Max(0, (wa.Height - ps.Height) / 2));
            ClientSize = ps;
            Show();
            ApplySize();
            ActiveControl = null;
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (titleBox == null || titleField.IsEmpty) return;
            titleBox.Font = new Font("Segoe UI", 13f * UiScale, GraphicsUnit.Pixel);
            int h = titleBox.PreferredHeight;
            titleBox.SetBounds((int)((titleField.X + 12) * UiScale), (int)((titleField.Y + titleField.Height / 2) * UiScale - h / 2f),
                (int)((titleField.Width - 24) * UiScale), h);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            if (keyData == Keys.Enter) { Save(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            picker?.Close();
            base.OnFormClosed(e);
        }

        public override SizeF LogicalSize => new SizeF(W, 870);

        void SetApp(string exePath, string process, IntPtr hwnd)
        {
            if (string.IsNullOrEmpty(process)) return;
            Working.Process = process;
            Working.ExePath = exePath ?? "";
            Working.AppName = WinUtil.FriendlyAppName(exePath, process);
            WinUtil.AppIcon(exePath, hwnd);
            error = null;
            Invalidate();
        }

        protected override void Render(Graphics g)
        {
            DrawTitleBar(g, original == null ? "New rule" : "Edit rule", "MonitorPin", false, Close);
            float y = 58;

            // 1. App ---------------------------------------------------------------------------------
            Step(g, "1", "App", y);
            y += 26;
            var card = new RectangleF(Pad, y, W - 2 * Pad, 64);
            Theme.Fill(g, card, 12, Theme.Card);
            bool has = !string.IsNullOrEmpty(Working.Process);
            var ir = new RectangleF(card.X + 14, card.Y + 12, 40, 40);
            Theme.Fill(g, ir, 9, Color.FromArgb(0x24, 0x28, 0x45));
            var icon = has ? WinUtil.AppIcon(Working.ExePath) : null;
            if (icon != null) g.DrawImage(icon, RectangleF.Inflate(ir, -6, -6));
            else Theme.Glyph(g, Theme.GApps, 16, Theme.SubText, ir);
            if (has)
            {
                Theme.Text(g, Working.Label, Theme.Ui(15, true), Theme.Fg, new RectangleF(card.X + 66, card.Y + 10, 300, 24));
                string path = string.IsNullOrEmpty(Working.ExePath) ? Working.ExeFile : WinUtil.PublicPath(Working.ExePath);
                Theme.Text(g, path, Theme.Ui(11.5f), Theme.SubText, new RectangleF(card.X + 66, card.Y + 34, card.Width - 80, 18));
                string pill = "matches " + Working.ExeFile.ToLowerInvariant();
                float pw = Theme.Measure(g, pill, Theme.Ui(10.5f, true)) + 14;
                Theme.Pill(g, pill, card.Right - 14 - pw, card.Y + 13, Theme.AccentSoft, Color.FromArgb(0x3A, 0x22, 0x30), out _);
            }
            else
            {
                Theme.Text(g, "Choose the app to pin", Theme.Ui(15, true), Theme.Fg, new RectangleF(card.X + 66, card.Y + 10, 400, 24));
                Theme.Text(g, "Pick it from your running apps, click one of its windows, or browse for its .exe", Theme.Ui(11.5f), Theme.SubText, new RectangleF(card.X + 66, card.Y + 34, card.Width - 80, 18));
            }
            y += 64 + 10;

            float bw = (W - 2 * Pad - 20) / 3;
            Button(g, new RectangleF(Pad, y, bw, 36), "running", Theme.GApps, "Running apps", ShowPicker, chevron: true);
            Button(g, new RectangleF(Pad + bw + 10, y, bw, 36), "pick", Theme.GPointer, "Pick a window", PickWindow);
            Button(g, new RectangleF(Pad + 2 * (bw + 10), y, bw, 36), "browse", Theme.GFile, "Browse for .exe", Browse);
            y += 36 + 14;

            Theme.Text(g, "Only windows whose title contains", Theme.Ui(12, true), Theme.SubText, new RectangleF(Pad + 2, y, 300, 18));
            Theme.Text(g, "optional \u2013 leave empty for every window", Theme.Ui(11.5f), Theme.Faint, new RectangleF(W - Pad - 300, y, 298, 18), StringAlignment.Far);
            y += 22;
            var tf = new RectangleF(Pad, y, W - 2 * Pad, 36);
            if (titleField != tf) { titleField = tf; OnResize(EventArgs.Empty); }
            Theme.Fill(g, tf, 8, Color.FromArgb(0x12, 0x14, 0x24));
            Theme.Stroke(g, tf, 8, titleBox.Focused ? Theme.Accent : Color.FromArgb(0x33, 0x38, 0x5E));
            string tt = Working.TitleContains ?? "";
            if (tt.Length == 0 && !titleBox.Focused)
                Theme.Text(g, "e.g. \u201CMicrosoft Teams\u201D or a document name", Theme.Ui(13), Color.FromArgb(0x55, 0x5A, 0x7E), new RectangleF(tf.X + 12, tf.Y, tf.Width - 24, tf.Height));
            else Theme.Text(g, tt, Theme.Ui(13), Theme.Fg, new RectangleF(tf.X + 12, tf.Y, tf.Width - 24, tf.Height));
            AddHit(tf, "titlefield", () => titleBox.Focus());
            y += 36 + 20;

            // 2. Monitor -----------------------------------------------------------------------------
            Step(g, "2", "Target monitor", y);
            var target = Working.ResolveMonitor(app.Monitors);
            Theme.Text(g, app.Monitors.Count == 1 ? "only one monitor is connected right now" : "click a monitor", Theme.Ui(11.5f), Theme.Faint,
                new RectangleF(W - Pad - 300, y, 298, 20), StringAlignment.Far);
            y += 26;
            var mc = new RectangleF(Pad, y, W - 2 * Pad, 172);
            Theme.Fill(g, mc, 12, Theme.Card);
            var drawn = MonitorView.Draw(g, RectangleF.Inflate(mc, -18, -14), app.Monitors, m => m == target, m => IsHover("mon_" + m.GdiName),
                m => m == target ? "pinned here" : null);
            foreach (var (mon, r) in drawn) AddHit(r, "mon_" + mon.GdiName, () => { Working.SetMonitor(mon); error = null; Invalidate(); });
            y += 172 + 20;

            // 3. Placement ---------------------------------------------------------------------------
            Step(g, "3", "Placement", y);
            y += 26;
            float ow = (W - 2 * Pad - 30) / 4;
            var modes = new[]
            {
                (PlaceMode.Maximize, "Maximize", "Full screen with title bar"),
                (PlaceMode.Fill, "Fill screen", "Covers the work area"),
                (PlaceMode.Center, "Center", "Keeps its size"),
                (PlaceMode.Relative, "Same spot", "Same position and size"),
            };
            for (int i = 0; i < modes.Length; i++)
            {
                var (mode, name, desc) = modes[i];
                var r = new RectangleF(Pad + i * (ow + 10), y, ow, 112);
                bool on = Working.Mode == mode;
                string key = "mode_" + mode;
                Theme.Fill(g, r, 12, on ? Color.FromArgb(0x2A, 0x1E, 0x30) : IsHover(key) ? Theme.CardHover : Theme.Card);
                if (on) Theme.Stroke(g, r, 12, Theme.Accent, 1.6f);
                MonitorView.DrawModePreview(g, new RectangleF(r.X + (r.Width - 64) / 2, r.Y + 14, 64, 40), mode, on);
                Theme.Text(g, name, Theme.Ui(13, true), on ? Theme.Fg : Color.FromArgb(0xD5, 0xD9, 0xF2), new RectangleF(r.X + 6, r.Y + 62, r.Width - 12, 20), StringAlignment.Center);
                Theme.Text(g, desc, Theme.Ui(11), on ? Theme.AccentSoft : Theme.Faint, new RectangleF(r.X + 4, r.Y + 82, r.Width - 8, 18), StringAlignment.Center);
                AddHit(r, key, () => { Working.Mode = mode; Invalidate(); });
            }
            y += 112 + 20;

            // Options --------------------------------------------------------------------------------
            SectionLabel(g, "Options", Pad + 2, y, 200);
            y += 24;
            var oc = new RectangleF(Pad, y, W - 2 * Pad, 112);
            Theme.Fill(g, oc, 12, Theme.Card);
            var tg = new RectangleF(oc.Right - 16 - 40, oc.Y + 15, 40, 22);
            Theme.Text(g, "Only the app's first window", Theme.Ui(13, true), Theme.Fg, new RectangleF(oc.X + 16, oc.Y + 8, 400, 20));
            Theme.Text(g, "Move the window it opens on start, leave later windows and dialogs alone", Theme.Ui(11.5f), Theme.SubText, new RectangleF(oc.X + 16, oc.Y + 28, 480, 18));
            Theme.Toggle(g, tg, Working.FirstWindowOnly, IsHover("first"));
            AddHit(new RectangleF(oc.X, oc.Y, oc.Width, 52), "first", () => { Working.FirstWindowOnly = !Working.FirstWindowOnly; Invalidate(); });
            using (var p = new Pen(Color.FromArgb(0x26, 0x2A, 0x48))) g.DrawLine(p, oc.X + 16, oc.Y + 56, oc.Right - 16, oc.Y + 56);

            Theme.Text(g, "Wait before moving", Theme.Ui(13, true), Theme.Fg, new RectangleF(oc.X + 16, oc.Y + 64, 300, 20));
            Theme.Text(g, "For apps that restore their own position", Theme.Ui(11.5f), Theme.SubText, new RectangleF(oc.X + 16, oc.Y + 84, 300, 18));
            float cx = oc.Right - 16;
            for (int i = Delays.Length - 1; i >= 0; i--)
            {
                int d = Delays[i];
                string label = d == 0 ? "None" : d >= 1000 ? d / 1000 + " s" : d + " ms";
                float cw = Theme.Measure(g, label, Theme.Ui(12, true)) + 22;
                cx -= cw;
                var r = new RectangleF(cx, oc.Y + 70, cw, 28);
                bool on = Working.DelayMs == d;
                string key = "delay_" + d;
                if (on) Theme.FillGradient(g, r, 14, Theme.Accent, Theme.Accent2, 0f);
                else Theme.Fill(g, r, 14, IsHover(key) ? Theme.CardHover : Theme.Chip);
                Theme.Text(g, label, Theme.Ui(12, true), on ? Color.White : Theme.SubText, r, StringAlignment.Center, StringAlignment.Center, false);
                AddHit(r, key, () => { Working.DelayMs = d; Invalidate(); });
                cx -= 6;
            }
            y += 112 + 18;

            // Footer ---------------------------------------------------------------------------------
            var save = new RectangleF(W - Pad - 140, y, 140, 38);
            var cancel = new RectangleF(save.X - 10 - 100, y, 100, 38);
            Theme.Fill(g, cancel, 9, IsHover("cancel") ? Theme.CardHover : Theme.Chip);
            Theme.Text(g, "Cancel", Theme.Ui(13, true), Theme.Fg, cancel, StringAlignment.Center, StringAlignment.Center, false);
            AddHit(cancel, "cancel", Close);
            if (IsHover("save")) Theme.FillGradient(g, save, 9, Theme.Mix(Theme.Accent, Color.White, 0.12f), Theme.Mix(Theme.Accent2, Color.White, 0.12f), 0f);
            else Theme.FillGradient(g, save, 9, Theme.Accent, Theme.Accent2, 0f);
            Theme.Glyph(g, Theme.GPin, 13, Color.White, new RectangleF(save.X + 14, save.Y, 20, save.Height));
            Theme.Text(g, original == null ? "Save rule" : "Save changes", Theme.Ui(13, true), Color.White, new RectangleF(save.X + 38, save.Y, save.Width - 42, save.Height));
            AddHit(save, "save", Save);

            if (!string.IsNullOrEmpty(error))
            {
                Theme.Glyph(g, Theme.GWarn, 13, Theme.Warn, new RectangleF(Pad, y, 20, 38));
                Theme.Text(g, error, Theme.Ui(12, true), Theme.Warn, new RectangleF(Pad + 24, y, cancel.X - Pad - 30, 38));
            }
            else if (has && target != null)
            {
                string s = $"{Working.Label} will open on {target.Number} \u00B7 {target.DisplayName}";
                Theme.Text(g, s, Theme.Ui(12), Theme.SubText, new RectangleF(Pad + 2, y, cancel.X - Pad - 12, 38));
            }
        }

        void Step(Graphics g, string n, string text, float y)
        {
            var c = new RectangleF(Pad + 2, y, 20, 20);
            Theme.FillCircleGradient(g, c, Theme.Accent, Theme.Accent2);
            Theme.Text(g, n, Theme.Ui(11, true), Color.White, c, StringAlignment.Center, StringAlignment.Center, false);
            Theme.Text(g, text.ToUpperInvariant(), Theme.Ui(11, true), Theme.SubText, new RectangleF(Pad + 30, y, 300, 20));
        }

        void Button(Graphics g, RectangleF r, string key, string glyph, string text, Action act, bool chevron = false)
        {
            bool hov = IsHover(key) || (key == "running" && picker != null && picker.Visible);
            Theme.Fill(g, r, 8, hov ? Theme.CardHover : Theme.Chip);
            Theme.Stroke(g, r, 8, Color.FromArgb(0x38, 0x3D, 0x63));
            float tw = Theme.Measure(g, text, Theme.Ui(12.5f, true));
            float total = 18 + 8 + tw + (chevron ? 18 : 0);
            float x = r.X + (r.Width - total) / 2;
            Theme.Glyph(g, glyph, 13, Theme.Accent, new RectangleF(x, r.Y, 18, r.Height));
            Theme.Text(g, text, Theme.Ui(12.5f, true), Theme.Fg, new RectangleF(x + 26, r.Y, tw + 8, r.Height), ellipsis: false);
            if (chevron) Theme.Glyph(g, Theme.GChevron, 9, Theme.SubText, new RectangleF(x + 26 + tw + 4, r.Y + 1, 14, r.Height));
            AddHit(r, key, act);
        }

        // ---- choosing the app ------------------------------------------------------------------------

        void ShowPicker()
        {
            if (picker != null && !picker.IsDisposed && picker.Visible) { picker.Hide(); return; }
            picker = new AppPickerForm(WinUtil.RunningApps(), a => SetApp(a.ExePath, a.Process, a.FirstWindow));
            var anchor = PointToScreen(new Point((int)(Pad * UiScale), (int)((58 + 26 + 64 + 10 + 36 + 6) * UiScale)));
            picker.ShowAt(anchor, UiScale);
            picker.FormClosed += (s, e) => Invalidate();
            picker.VisibleChanged += (s, e) => Invalidate();
        }

        void PickWindow()
        {
            if (picking) return;
            picking = true;
            Hide();
            var owner = app.MainVisibleForm;
            owner?.Hide();
            WindowPicker.Start(hwnd =>
            {
                picking = false;
                if (hwnd != IntPtr.Zero)
                {
                    var path = WinUtil.WindowProcessPath(hwnd, out _);
                    SetApp(path, WinUtil.ProcessNameFromPath(path), hwnd);
                    // Suggest the monitor the window is on only if nothing better was chosen.
                }
                owner?.Show();
                Show();
                ActiveControl = null;
                Activate();
                Native.SetForegroundWindow(Handle);
            });
        }

        void Browse()
        {
            using (var d = new OpenFileDialog
            {
                Title = "Choose the program to pin",
                Filter = "Programs (*.exe)|*.exe",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            })
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                    SetApp(d.FileName, Path.GetFileNameWithoutExtension(d.FileName), IntPtr.Zero);
            }
        }

        void Save()
        {
            if (string.IsNullOrEmpty(Working.Process)) { error = "Choose an app first"; Invalidate(); return; }
            if (Working.ResolveMonitor(app.Monitors) == null && string.IsNullOrEmpty(Working.MonitorName) && string.IsNullOrEmpty(Working.MonitorPath))
            { error = "Click the monitor the app should open on"; Invalidate(); return; }
            if (Working.Process.Equals("MonitorPin", StringComparison.OrdinalIgnoreCase)) { error = "MonitorPin can't pin itself"; Invalidate(); return; }
            Working.TitleContains = (titleBox.Text ?? "").Trim();
            app.SaveRule(Working, original);
            Close();
        }

        /// <summary>Screenshot mode: preselect an app without user input.</summary>
        public void Preset(string exePath, string process, IntPtr hwnd) => SetApp(exePath, process, hwnd);
    }
}
