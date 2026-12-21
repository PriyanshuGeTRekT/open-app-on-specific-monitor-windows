using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorPin
{
    /// <summary>Owns settings, the monitor list, the window watcher, the tray icon and all windows.</summary>
    internal sealed class AppController : ApplicationContext
    {
        public readonly Settings Settings;
        public List<MonitorInfo> Monitors = new List<MonitorInfo>();
        public readonly Watcher Watcher;
        public event Action StateChanged;

        readonly bool screenshotMode;
        readonly SynchronizationContext ui;
        NotifyIcon tray;
        MainForm main;
        TrayMenuForm trayMenu;
        RuleEditorForm editor;
        readonly EventHandler displayChanged;

        public AppController(bool screenshotMode, bool startHidden)
        {
            this.screenshotMode = screenshotMode;
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            Settings = Settings.Load();
            if (screenshotMode) { Settings.ReadOnly = true; ActivityLog.ReadOnly = true; }
            ActivityLog.Load();
            RefreshMonitors();
            Watcher = new Watcher(Settings, () => Monitors);
            Watcher.Moved += e => ui.Post(_ => StateChanged?.Invoke(), null);
            if (screenshotMode) return;

            displayChanged = (s, e) => ui.Post(_ => RefreshMonitors(), null);
            SystemEvents.DisplaySettingsChanged += displayChanged;
            Watcher.Start();
            tray = new NotifyIcon { Icon = Theme.LoadIcon(SystemInformation.SmallIconSize.Width), Visible = true };
            tray.MouseUp += Tray_MouseUp;
            UpdateTray();
            if (!startHidden || Settings.IsNew) ShowMain();
        }

        public void RefreshMonitors()
        {
            try { Monitors = MonitorPin.Monitors.GetAll(); } catch { }
            StateChanged?.Invoke();
        }

        public int ActiveRuleCount => Settings.Rules.Count(r => r.Enabled);

        // ---- rules ---------------------------------------------------------------------------------

        public void SaveRule(Rule edited, Rule original)
        {
            int i = original == null ? -1 : Settings.Rules.IndexOf(original);
            if (i >= 0) Settings.Rules[i] = edited; else Settings.Rules.Add(edited);
            Commit();
        }

        public void DeleteRule(Rule r) { Settings.Rules.Remove(r); Commit(); }

        public void SetEnabled(Rule r, bool on) { r.Enabled = on; Commit(); }

        public void SetPaused(bool paused) { Settings.Paused = paused; Commit(); }

        void Commit()
        {
            Settings.Save();
            UpdateTray();
            StateChanged?.Invoke();
        }

        public void MoveNow(Rule r)
        {
            RefreshMonitors();
            Watcher.MoveNow(r, out _);
            StateChanged?.Invoke();
        }

        public void MoveAllNow()
        {
            RefreshMonitors();
            foreach (var r in Settings.Rules.Where(x => x.Enabled).ToList()) Watcher.MoveNow(r, out _);
            StateChanged?.Invoke();
        }

        // ---- tray & windows ------------------------------------------------------------------------

        void UpdateTray()
        {
            if (tray == null) return;
            int n = ActiveRuleCount;
            tray.Text = Settings.Paused ? "MonitorPin \u2013 paused" : $"MonitorPin \u2013 {n} rule{(n == 1 ? "" : "s")} active";
        }

        void Tray_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) ShowMain();
            else if (e.Button == MouseButtons.Right)
            {
                if (trayMenu == null || trayMenu.IsDisposed) trayMenu = new TrayMenuForm(this);
                trayMenu.ShowAt(Cursor.Position);
            }
        }

        public void ShowMain()
        {
            if (main == null || main.IsDisposed) main = new MainForm(this);
            main.ShowAndActivate();
        }

        public Form MainVisibleForm => main != null && !main.IsDisposed && main.Visible ? main : null;

        public void EditRule(Rule r)
        {
            if (editor != null && !editor.IsDisposed) editor.Close();
            RefreshMonitors();
            editor = new RuleEditorForm(this, r);
            editor.ShowNear(main != null && !main.IsDisposed && main.Visible ? main : null);
        }

        public void ExitApp()
        {
            if (displayChanged != null) SystemEvents.DisplaySettingsChanged -= displayChanged;
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Watcher.Dispose();
            editor?.Close();
            ExitThread();
        }
    }
}
