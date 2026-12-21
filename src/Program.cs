using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace MonitorPin
{
    internal static class Program
    {
        const string MutexName = "Local\\MonitorPin.SingleInstance.8c41d2";
        const string ShowEventName = "Local\\MonitorPin.Show.8c41d2";
        const string QuitEventName = "Local\\MonitorPin.Quit.8c41d2";

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            int si = Array.FindIndex(args, a => a.Equals("--screenshot", StringComparison.OrdinalIgnoreCase));
            if (si >= 0)
            {
                string dir = si + 1 < args.Length ? args[si + 1] : "docs";
                return Screenshots.Run(Path.GetFullPath(dir));
            }
            int ti = Array.FindIndex(args, a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
            if (ti >= 0)
            {
                string file = ti + 1 < args.Length ? args[ti + 1] : "selftest.txt";
                return SelfTest.Run(Path.GetFullPath(file));
            }

            bool quit = args.Any(a => a.Equals("--quit", StringComparison.OrdinalIgnoreCase));
            bool background = args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase) ||
                                            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    try { using (var ev = EventWaitHandle.OpenExisting(quit ? QuitEventName : ShowEventName)) ev.Set(); } catch { }
                    return 0;
                }
                if (quit) return 0;

                using (var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                using (var quitEv = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName))
                {
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    var app = new AppController(false, background);
                    var ui = SynchronizationContext.Current;
                    var waiter = new Thread(() =>
                    {
                        var handles = new WaitHandle[] { showEv, quitEv };
                        while (true)
                        {
                            int i;
                            try { i = WaitHandle.WaitAny(handles); } catch { return; }
                            if (i == 0) ui.Post(_ => app.ShowMain(), null);
                            else { ui.Post(_ => app.ExitApp(), null); return; }
                        }
                    }) { IsBackground = true, Name = "MonitorPin instance signal" };
                    waiter.Start();
                    Application.Run(app);
                }
            }
            return 0;
        }
    }

    /// <summary>--screenshot &lt;folder&gt;: renders the real UI with this PC's real monitors and running apps to PNG at 2x, then exits.</summary>
    internal static class Screenshots
    {
        public static int Run(string dir)
        {
            Directory.CreateDirectory(dir);
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var app = new AppController(true, true);
            const float S = 2f;

            // With no saved rules, show rules for apps that really exist on this PC (in memory only, never saved).
            if (app.Settings.Rules.Count == 0 && app.Monitors.Count > 0)
            {
                var mon = app.Monitors.FirstOrDefault(m => !m.Primary) ?? app.Monitors[0];
                string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                void Add(string exe, string process, string name, PlaceMode mode, bool first = false, int delay = 0, bool on = true)
                {
                    if (!File.Exists(exe)) return;
                    var r = new Rule { Process = process, ExePath = exe, AppName = name, Mode = mode, FirstWindowOnly = first, DelayMs = delay, Enabled = on };
                    r.SetMonitor(mon);
                    app.Settings.Rules.Add(r);
                }
                Add(Path.Combine(sys, "notepad.exe"), "Notepad", "Notepad", PlaceMode.Maximize);
                Add(Path.Combine(win, "explorer.exe"), "explorer", "File Explorer", PlaceMode.Center);
                Add(Path.Combine(sys, "calc.exe"), "CalculatorApp", "Calculator", PlaceMode.Relative, delay: 500);
                Add(Path.Combine(sys, "mspaint.exe"), "mspaint", "Paint", PlaceMode.Fill, first: true, on: false);
            }

            using (var main = new MainForm(app)) Save(main.RenderToBitmap(S), Path.Combine(dir, "main.png"));

            var rule = app.Settings.Rules.FirstOrDefault();
            using (var ed = new RuleEditorForm(app, rule)) Save(ed.RenderToBitmap(S), Path.Combine(dir, "rule-editor.png"));

            var apps = WinUtil.RunningApps();
            using (var picker = new AppPickerForm(apps, _ => { })) Save(picker.RenderToBitmap(S), Path.Combine(dir, "app-picker.png"));

            var hovered = apps.FirstOrDefault(a => a.Process.Equals("Notepad", StringComparison.OrdinalIgnoreCase)) ?? apps.FirstOrDefault();
            if (hovered != null)
                Save(WindowPicker.RenderBanner(hovered.Name + "  (" + hovered.Process.ToLowerInvariant() + ".exe)", S), Path.Combine(dir, "pick-window.png"));

            using (var menu = new TrayMenuForm(app)) Save(menu.RenderToBitmap(S, 8), Path.Combine(dir, "tray-menu.png"));
            return 0;
        }

        static void Save(Bitmap b, string path)
        {
            using (b) b.Save(path, ImageFormat.Png);
        }
    }
}
