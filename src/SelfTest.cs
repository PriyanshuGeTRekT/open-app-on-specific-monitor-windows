using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MonitorPin
{
    /// <summary>
    /// --selftest &lt;report&gt;: checks the placement math on synthetic layouts, then runs the real watcher against
    /// real Notepad / File Explorer / Calculator windows. With only one physical monitor, the primary work area is
    /// split into two simulated halves so cross-monitor moves can be checked. Test windows are closed afterwards.
    /// Settings are kept in memory only.
    /// </summary>
    internal static class SelfTest
    {
        static readonly StringBuilder log = new StringBuilder();
        static int pass, fail;

        public static int Run(string reportPath)
        {
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            int code = 1;
            var ctx = new ApplicationContext();
            var t = new System.Windows.Forms.Timer { Interval = 10 };
            t.Tick += async (s, e) =>
            {
                t.Stop();
                try { await RunAll(); }
                catch (Exception ex) { Fail("exception", ex.ToString()); }
                Line($"\nRESULT: {pass} passed, {fail} failed");
                File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);
                code = fail == 0 ? 0 : 1;
                ctx.ExitThread();
            };
            t.Start();
            Application.Run(ctx);
            return code;
        }

        static void Line(string s) => log.AppendLine(s);
        static void Pass(string name, string detail = "") { pass++; Line("PASS  " + name + (detail.Length > 0 ? "  (" + detail + ")" : "")); }
        static void Fail(string name, string detail = "") { fail++; Line("FAIL  " + name + (detail.Length > 0 ? "  (" + detail + ")" : "")); }
        static void Check(bool ok, string name, string detail = "") { if (ok) Pass(name, detail); else Fail(name, detail); }
        static string R(Rectangle r) => $"{r.X},{r.Y} {r.Width}x{r.Height}";

        static async Task RunAll()
        {
            var real = Monitors.GetAll();
            Line("Real monitors (Screen.AllScreens = " + Screen.AllScreens.Length + "):");
            foreach (var m in real)
                Line($"  {m.Number}: {m.GdiName}  name='{m.FriendlyName}'  bounds={R(m.Bounds)}  work={R(m.WorkArea)}  dpi={m.Dpi}  {m.RefreshHz} Hz  primary={m.Primary}  hasPath={m.DevicePath.Length > 0}");
            Line("");

            MathTests();
            ResolveTests(real);
            StartupTest();
            await LiveTests(real);
        }

        // ---- pure placement math -----------------------------------------------------------------------

        static void MathTests()
        {
            Line("[placement math, synthetic layouts]");
            // A: 2560x1440 @100% (taskbar 48 px) ; B: 3840x2160 @150% to the right (taskbar 72 px); C: 1920x1080 @100% left, negative coords
            var aWork = new Rectangle(0, 0, 2560, 1392);
            var bWork = new Rectangle(2560, 0, 3840, 2088);
            var cWork = new Rectangle(-1920, 200, 1920, 1032);
            var frame = new Rectangle(100, 100, 1000, 700);

            var c = Placement.TargetFrame(PlaceMode.Center, frame, aWork, 96, bWork, 144, true);
            Check(c.Width == 1500 && c.Height == 1050 && c.X == 2560 + (3840 - 1500) / 2 && c.Y == (2088 - 1050) / 2,
                "Center 100% -> 150% scales size by DPI and centers", R(c));

            var rel = Placement.TargetFrame(PlaceMode.Relative, frame, aWork, 96, bWork, 144, true);
            Check(Math.Abs(rel.X - (2560 + 150)) <= 1 && Math.Abs(rel.Width - 1500) <= 1 && bWork.Contains(rel),
                "Same spot keeps relative position and size", R(rel));

            var fill = Placement.TargetFrame(PlaceMode.Fill, frame, aWork, 96, cWork, 96, true);
            Check(fill == cWork, "Fill = target work area (negative coordinates)", R(fill));

            var big = Placement.TargetFrame(PlaceMode.Center, new Rectangle(0, 0, 2500, 1380), aWork, 96, cWork, 96, true);
            Check(cWork.Contains(big), "Window bigger than target is shrunk to fit", R(big));

            var back = Placement.TargetFrame(PlaceMode.Center, new Rectangle(2700, 50, 1500, 1050), bWork, 144, aWork, 96, true);
            Check(back.Width == 1000 && back.Height == 700, "Center 150% -> 100% scales back down", R(back));

            var fixedSize = Placement.TargetFrame(PlaceMode.Fill, frame, aWork, 96, bWork, 96, false);
            Check(fixedSize.Size == frame.Size && bWork.Contains(fixedSize), "Non-resizable window: Fill falls back to Center", R(fixedSize));

            var offscreen = Placement.TargetFrame(PlaceMode.Relative, new Rectangle(2400, 1300, 800, 600), aWork, 96, cWork, 96, true);
            Check(cWork.Contains(offscreen), "Same spot never leaves the target work area", R(offscreen));
            Line("");
        }

        static void ResolveTests(List<MonitorInfo> real)
        {
            Line("[rule -> monitor matching]");
            var a = new MonitorInfo { GdiName = @"\\.\DISPLAY1", FriendlyName = "LG ULTRAGEAR", DevicePath = @"\\?\DISPLAY#GSM5B7F#1", Bounds = new Rectangle(0, 0, 2560, 1440) };
            var b = new MonitorInfo { GdiName = @"\\.\DISPLAY2", FriendlyName = "DELL U2723QE", DevicePath = @"\\?\DISPLAY#DELA1F2#2", Bounds = new Rectangle(2560, 0, 3840, 2160) };
            var rule = new Rule(); rule.SetMonitor(b);
            // Windows renumbers the monitors after re-plugging: DISPLAY2 becomes DISPLAY1 and vice versa.
            var a2 = new MonitorInfo { GdiName = @"\\.\DISPLAY2", FriendlyName = a.FriendlyName, DevicePath = a.DevicePath };
            var b2 = new MonitorInfo { GdiName = @"\\.\DISPLAY1", FriendlyName = b.FriendlyName, DevicePath = b.DevicePath };
            Check(rule.ResolveMonitor(new List<MonitorInfo> { a2, b2 }) == b2, "Rule follows the monitor when Windows swaps DISPLAY numbers");
            var b3 = new MonitorInfo { GdiName = @"\\.\DISPLAY3", FriendlyName = b.FriendlyName, DevicePath = @"\\?\DISPLAY#DELA1F2#7" };
            Check(rule.ResolveMonitor(new List<MonitorInfo> { a, b3 }) == b3, "Rule matches by EDID name when plugged into another port");
            Check(rule.ResolveMonitor(new List<MonitorInfo> { a }) == null, "Unplugged target monitor -> rule waits (no move)");
            if (real.Count > 0)
            {
                var rr = new Rule(); rr.SetMonitor(real[0]);
                Check(rr.ResolveMonitor(Monitors.GetAll()) != null, "Real monitor resolves from a saved rule", real[0].DisplayName);
            }
            Line("");
        }

        static void StartupTest()
        {
            Line("[start with Windows]");
            bool before = Startup.IsEnabled;
            Startup.Set(true);
            bool on = Startup.IsEnabled;
            Startup.Set(false);
            bool off = !Startup.IsEnabled;
            if (before) Startup.Set(true);
            Check(on && off, "HKCU Run entry is added and removed", "restored to " + (before ? "on" : "off"));
            Line("");
        }

        // ---- live tests with real windows -----------------------------------------------------------------

        static readonly List<IntPtr> opened = new List<IntPtr>();

        static async Task LiveTests(List<MonitorInfo> real)
        {
            Line("[live: real windows, real WinEvent hook]");
            var prim = real.First(m => m.Primary);
            var wa = prim.WorkArea;
            var simA = new MonitorInfo { GdiName = "SIM-A", FriendlyName = "Simulated left half", DevicePath = "sim-a", Simulated = true,
                Bounds = new Rectangle(wa.X, wa.Y, wa.Width / 2, wa.Height), WorkArea = new Rectangle(wa.X, wa.Y, wa.Width / 2, wa.Height), Dpi = prim.Dpi, Number = 1 };
            var simB = new MonitorInfo { GdiName = "SIM-B", FriendlyName = "Simulated right half", DevicePath = "sim-b", Simulated = true,
                Bounds = new Rectangle(wa.X + wa.Width / 2, wa.Y, wa.Width - wa.Width / 2, wa.Height), WorkArea = new Rectangle(wa.X + wa.Width / 2, wa.Y, wa.Width - wa.Width / 2, wa.Height), Dpi = prim.Dpi, Number = 2 };
            var sim = new List<MonitorInfo> { simA, simB };
            Line($"  simulated work areas: A={R(simA.WorkArea)}  B={R(simB.WorkArea)}");

            // Notepad and Calculator remember where their last window was closed. Note it now, put it back at the end.
            var remembered = new List<(string exe, string proc, Native.WINDOWPLACEMENT wp, bool max)>();
            foreach (var (exe, proc) in new[] { ("notepad.exe", "Notepad"), ("calc.exe", "CalculatorApp") })
            {
                var h = await Launch(exe, null, proc);
                if (h == IntPtr.Zero) continue;
                await Task.Delay(700);
                bool max = Native.IsZoomed(h);
                var wp = new Native.WINDOWPLACEMENT { length = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT)) };
                Native.GetWindowPlacement(h, ref wp);
                remembered.Add((exe, proc, wp, max));
                Line($"    remembered {proc} window: {R(wp.normalPos.ToRectangle())}{(max ? " maximized" : "")}");
                await CloseAndWait(h);
            }
            opened.Clear();

            var settings = new Settings { ReadOnly = true };
            ActivityLog.ReadOnly = true;
            List<MonitorInfo> source = sim;
            var watcher = new Watcher(settings, () => source);
            int moves = 0;
            watcher.Moved += e => { moves++; Line($"      activity: {(e.Ok ? "ok" : "FAIL")} {e.Process} -> {e.Monitor} [{e.Mode}] {e.Note}"); };
            watcher.Start();

            var notepad = new Rule { Process = "Notepad", AppName = "Notepad", Mode = PlaceMode.Relative };
            notepad.SetMonitor(simB);
            settings.Rules.Add(notepad);

            try
            {
                // 1. New Notepad window -> simulated B, same relative spot
                var h1 = await Launch("notepad.exe", null, "Notepad");
                if (h1 == IntPtr.Zero) { Fail("Notepad window appeared"); return; }
                await Task.Delay(1800);
                var f1 = Frame(h1);
                Check(simB.WorkArea.Contains(f1), "New Notepad window lands on target (Same spot)", R(f1));

                // 2. Move now -> Center on A
                notepad.Mode = PlaceMode.Center; notepad.SetMonitor(simA);
                watcher.Filter = h => h == h1;
                watcher.MoveNow(notepad, out int failed);
                watcher.Filter = null;
                await Task.Delay(300);
                var f2 = Frame(h1);
                var ca = new Point(simA.WorkArea.X + simA.WorkArea.Width / 2, simA.WorkArea.Y + simA.WorkArea.Height / 2);
                var cf = new Point(f2.X + f2.Width / 2, f2.Y + f2.Height / 2);
                Check(failed == 0 && simA.WorkArea.Contains(f2) && Math.Abs(ca.X - cf.X) <= 2 && Math.Abs(ca.Y - cf.Y) <= 2, "Move now + Center", R(f2));

                // 3. Move now -> Fill B (visible frame = work area)
                notepad.Mode = PlaceMode.Fill; notepad.SetMonitor(simB);
                watcher.Filter = h => h == h1;
                watcher.MoveNow(notepad, out failed);
                watcher.Filter = null;
                await Task.Delay(300);
                var f3 = Frame(h1);
                Check(Near(f3, simB.WorkArea, 2), "Move now + Fill screen (visible frame matches work area)", R(f3) + " vs " + R(simB.WorkArea));

                // 4. Maximize on the real monitor, through the watcher
                source = real;
                notepad.Mode = PlaceMode.Maximize; notepad.SetMonitor(prim);
                var h4 = await Launch("notepad.exe", null, "Notepad");
                if (h4 != IntPtr.Zero)
                {
                    await Task.Delay(1500);
                    Check(Native.IsZoomed(h4) && Placement.MonitorOf(h4, real) == prim, "New Notepad window is maximized on the real monitor");
                }
                else Fail("second Notepad window appeared");
                source = sim;

                // 5. Only first window: Notepad already has windows -> leave the new one alone
                notepad.FirstWindowOnly = true; notepad.Mode = PlaceMode.Fill; notepad.SetMonitor(simA);
                int before = moves;
                var h5 = await Launch("notepad.exe", null, "Notepad");
                if (h5 != IntPtr.Zero) { await Task.Delay(1500); Check(moves == before && !Near(Frame(h5), simA.WorkArea, 2), "Only first window: later windows are left alone"); }
                else Fail("third Notepad window appeared");
                notepad.FirstWindowOnly = false;

                // 6. Disabled rule and paused pinning do nothing
                notepad.Enabled = false;
                before = moves;
                var h6 = await Launch("notepad.exe", null, "Notepad");
                await Task.Delay(1200);
                Check(h6 != IntPtr.Zero && moves == before, "Disabled rule: window not moved");
                notepad.Enabled = true;
                settings.Paused = true;
                var h7 = await Launch("notepad.exe", null, "Notepad");
                await Task.Delay(1200);
                Check(h7 != IntPtr.Zero && moves == before, "Paused: window not moved");
                settings.Paused = false;
                foreach (var h in opened.ToList()) Close(h);
                await Task.Delay(800);

                // 7. Delay option: window is moved only after the delay
                notepad.Mode = PlaceMode.Fill; notepad.SetMonitor(simA); notepad.DelayMs = 1000;
                var h8 = await Launch("notepad.exe", null, "Notepad");
                if (h8 != IntPtr.Zero)
                {
                    await Task.Delay(300);
                    bool early = Near(Frame(h8), simA.WorkArea, 2);
                    await Task.Delay(1500);
                    Check(!early && Near(Frame(h8), simA.WorkArea, 2), "Delay 1 s: moved after the delay, not before");
                }
                else Fail("Notepad (delay test) appeared");
                notepad.DelayMs = 0;
                settings.Rules.Remove(notepad);

                // 8. Re-apply when an app moves itself right after opening (Electron/game behaviour)
                var self = new Rule { Process = "Notepad", AppName = "Notepad", Mode = PlaceMode.Fill };
                self.SetMonitor(simB);
                settings.Rules.Add(self);
                var h9 = await Launch("notepad.exe", null, "Notepad");
                if (h9 != IntPtr.Zero)
                {
                    await Task.Delay(250);
                    // pretend the app restored its old position on the other half
                    Native.SetWindowPos(h9, IntPtr.Zero, simA.WorkArea.X + 40, simA.WorkArea.Y + 40, 700, 500, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
                    await Task.Delay(1500);
                    Check(Near(Frame(h9), simB.WorkArea, 2), "Window that repositions itself is put back once", R(Frame(h9)));
                }
                else Fail("Notepad (self-move test) appeared");
                settings.Rules.Remove(self);

                // 9. File Explorer window -> Center on B
                var ex = new Rule { Process = "explorer", AppName = "File Explorer", Mode = PlaceMode.Center };
                ex.SetMonitor(simB);
                settings.Rules.Add(ex);
                var he = await Launch("explorer.exe", Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer");
                if (he != IntPtr.Zero)
                {
                    await Task.Delay(1500);
                    var fe = Frame(he);
                    Check(simB.WorkArea.Contains(fe), "New File Explorer window lands on target (Center)", R(fe));
                }
                else Fail("File Explorer window appeared");
                settings.Rules.Remove(ex);

                // 10. Calculator (Store app inside ApplicationFrameHost) -> Fill A
                var calc = new Rule { Process = "CalculatorApp", AppName = "Calculator", Mode = PlaceMode.Fill };
                calc.SetMonitor(simA);
                settings.Rules.Add(calc);
                var hc = await Launch("calc.exe", null, "CalculatorApp");
                if (hc != IntPtr.Zero)
                {
                    await Task.Delay(2500);
                    var fc = Frame(hc);
                    Check(Near(fc, simA.WorkArea, 3), "New Calculator (Store app) window lands on target (Fill)", R(fc));
                }
                else Fail("Calculator window appeared");
                settings.Rules.Remove(calc);
            }
            finally
            {
                watcher.Dispose();
                for (int i = 0; i < 5 && opened.Any(h => Native.IsWindow(h) && Native.IsWindowVisible(h)); i++)
                {
                    foreach (var h in opened) Close(h);
                    await Task.Delay(1500);
                }
                int left = opened.Count(h => Native.IsWindow(h) && Native.IsWindowVisible(h));
                Line($"  closed {opened.Count} test windows ({left} still open)");
                foreach (var (exe, proc, wp0, max) in remembered)
                {
                    var h = await Launch(exe, null, proc);
                    if (h == IntPtr.Zero) continue;
                    await Task.Delay(700);
                    var wp = wp0;
                    wp.showCmd = max ? Native.SW_SHOWMAXIMIZED : Native.SW_SHOWNORMAL;
                    Native.SetWindowPlacement(h, ref wp);
                    await Task.Delay(300);
                    await CloseAndWait(h);
                    Line($"  restored {proc}'s remembered window position");
                }
            }
        }

        static bool Near(Rectangle a, Rectangle b, int tol) =>
            Math.Abs(a.Left - b.Left) <= tol && Math.Abs(a.Top - b.Top) <= tol && Math.Abs(a.Right - b.Right) <= tol && Math.Abs(a.Bottom - b.Bottom) <= tol;

        static Rectangle Frame(IntPtr h)
        {
            Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT r, 16);
            return r.ToRectangle();
        }

        static async Task CloseAndWait(IntPtr h)
        {
            for (int i = 0; i < 6 && Native.IsWindow(h) && Native.IsWindowVisible(h); i++) { Close(h); await Task.Delay(800); }
        }

        static void Close(IntPtr h) { if (Native.IsWindow(h)) Native.PostMessage(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }

        /// <summary>Starts a program and waits for a new top-level window of <paramref name="process"/>.</summary>
        static async Task<IntPtr> Launch(string exe, string arg, string process)
        {
            var before = new HashSet<IntPtr>(WinUtil.TopLevelAppWindows());
            var psi = new ProcessStartInfo(exe) { UseShellExecute = true };
            if (arg != null) psi.Arguments = "\"" + arg + "\"";
            Process.Start(psi);
            for (int i = 0; i < 100; i++)
            {
                await Task.Delay(100);
                foreach (var h in WinUtil.TopLevelAppWindows())
                {
                    if (before.Contains(h)) continue;
                    var name = WinUtil.ProcessNameFromPath(WinUtil.WindowProcessPath(h, out bool pending));
                    if (pending) continue;
                    if (name.Equals(process, StringComparison.OrdinalIgnoreCase)) { opened.Add(h); Line($"    opened {process} window"); return h; }
                }
            }
            return IntPtr.Zero;
        }
    }
}
