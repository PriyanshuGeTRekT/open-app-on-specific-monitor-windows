using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace MonitorPin
{
    /// <summary>
    /// Watches for new top-level windows (SetWinEventHook: EVENT_OBJECT_SHOW / UNCLOAKED / DESTROY, out of context,
    /// on the UI thread) and moves the ones that match a rule. Each window is handled once, on its first appearance,
    /// so the user can still move it afterwards.
    /// </summary>
    internal sealed class Watcher : IDisposable
    {
        readonly Settings settings;
        readonly Func<List<MonitorInfo>> monitorSource;
        readonly Native.WinEventProc proc;
        readonly List<IntPtr> hooks = new List<IntPtr>();
        readonly HashSet<IntPtr> seen = new HashSet<IntPtr>();
        readonly List<(DateTime due, Action act)> jobs = new List<(DateTime, Action)>();
        readonly System.Windows.Forms.Timer timer;
        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;

        public event Action<ActivityEntry> Moved;
        /// <summary>Optional filter used by --selftest so only its own test windows are touched.</summary>
        public Func<IntPtr, bool> Filter;
        public int EventsSeen;

        public Watcher(Settings settings, Func<List<MonitorInfo>> monitorSource)
        {
            this.settings = settings;
            this.monitorSource = monitorSource;
            proc = OnEvent;
            timer = new System.Windows.Forms.Timer { Interval = 25 };
            timer.Tick += (s, e) => RunJobs();
        }

        public bool Running => hooks.Count > 0;

        public void Start()
        {
            if (Running) return;
            // Windows that already exist are not "new": never move them on start-up.
            foreach (var h in WinUtil.TopLevelAppWindows()) seen.Add(h);
            Hook(Native.EVENT_OBJECT_DESTROY, Native.EVENT_OBJECT_SHOW);   // DESTROY (0x8001) .. SHOW (0x8002)
            Hook(Native.EVENT_OBJECT_UNCLOAKED, Native.EVENT_OBJECT_UNCLOAKED);
        }

        void Hook(uint min, uint max)
        {
            var h = Native.SetWinEventHook(min, max, IntPtr.Zero, proc, 0, 0, Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
            if (h != IntPtr.Zero) hooks.Add(h);
        }

        public void Stop()
        {
            foreach (var h in hooks) Native.UnhookWinEvent(h);
            hooks.Clear();
            jobs.Clear();
            timer.Stop();
        }

        public void Dispose() { Stop(); timer.Dispose(); }

        void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != Native.OBJID_WINDOW || idChild != Native.CHILDID_SELF || hwnd == IntPtr.Zero) return;
            if (evt == Native.EVENT_OBJECT_DESTROY) { seen.Remove(hwnd); return; }
            if (seen.Contains(hwnd)) return;
            if (!WinUtil.IsAppWindow(hwnd)) return;
            if (Native.IsCloaked(hwnd)) return; // wait for EVENT_OBJECT_UNCLOAKED (Store apps, new Notepad, ...)
            seen.Add(hwnd);
            EventsSeen++;
            if (settings.Paused || !settings.Rules.Any(r => r.Enabled)) return;
            if (Filter != null && !Filter(hwnd)) return;
            Consider(hwnd, 0);
        }

        /// <summary>Find the rule for a new window. Retries briefly for Store apps (frame shows before the app attaches) and late titles.</summary>
        void Consider(IntPtr hwnd, int attempt)
        {
            if (!Native.IsWindow(hwnd)) return;
            uint pid = WinUtil.WindowPid(hwnd, out bool uwpPending);
            if (pid == ownPid) return;
            if (uwpPending && attempt < 20) { Schedule(100, () => Consider(hwnd, attempt + 1)); return; }
            string process = WinUtil.ProcessNameFromPath(WinUtil.ProcessPath(pid));
            if (process.Length == 0) return;
            string title = Native.TitleOf(hwnd);
            var rule = settings.Rules.FirstOrDefault(r => r.Enabled && r.Matches(process, title));
            if (rule == null)
            {
                // A title rule may match once the app sets its caption.
                bool titleRuleForApp = settings.Rules.Any(r => r.Enabled && !string.IsNullOrWhiteSpace(r.TitleContains) && (r.Process ?? "").Equals(process, StringComparison.OrdinalIgnoreCase));
                if (titleRuleForApp && attempt < 10) Schedule(200, () => Consider(hwnd, attempt + 1));
                return;
            }
            if (rule.FirstWindowOnly && OtherWindowsOf(process, hwnd)) return;
            Schedule(Math.Max(0, rule.DelayMs), () => Place(hwnd, rule, process, verifyRound: 0));
        }

        bool OtherWindowsOf(string process, IntPtr except)
        {
            foreach (var h in WinUtil.TopLevelAppWindows())
            {
                if (h == except) continue;
                if (WinUtil.ProcessNameFromPath(WinUtil.WindowProcessPath(h, out _)).Equals(process, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        void Place(IntPtr hwnd, Rule rule, string process, int verifyRound)
        {
            if (!Native.IsWindow(hwnd)) return;
            if (!settings.Rules.Contains(rule) || !rule.Enabled || settings.Paused) return;
            var mons = monitorSource();
            var dst = rule.ResolveMonitor(mons);
            if (dst == null)
            {
                if (verifyRound == 0) Log(rule, process, rule.MonitorName, new MoveResult { Note = "target monitor is not connected" });
                return;
            }
            if (verifyRound > 0)
            {
                // Some apps (Electron, games) restore their own saved position right after showing. Put them back once.
                if (Native.IsIconic(hwnd)) return;
                bool onTarget = Placement.MonitorOf(hwnd, mons) == dst;
                bool maxOk = rule.Mode != PlaceMode.Maximize || Native.IsZoomed(hwnd) || (Native.Style(hwnd) & Native.WS_THICKFRAME) == 0;
                if (onTarget && maxOk)
                {
                    if (verifyRound < 2) Schedule(1000, () => Place(hwnd, rule, process, verifyRound + 1));
                    return;
                }
            }
            var res = Placement.Apply(hwnd, rule.Mode, dst, mons);
            if (verifyRound == 0 || !res.Skipped) Log(rule, process, dst.ToString(), res, verifyRound > 0);
            if (verifyRound < 2 && res.Ok) Schedule(verifyRound == 0 ? 400 : 1000, () => Place(hwnd, rule, process, verifyRound + 1));
        }

        /// <summary>"Move now": puts every open window of the rule's app on its monitor.</summary>
        public int MoveNow(Rule rule, out int failed)
        {
            failed = 0;
            var mons = monitorSource();
            var dst = rule.ResolveMonitor(mons);
            if (dst == null) { Log(rule, rule.Process, rule.MonitorName, new MoveResult { Note = "target monitor is not connected" }); failed = 1; return 0; }
            int n = 0;
            foreach (var h in WinUtil.TopLevelAppWindows())
            {
                if (Filter != null && !Filter(h)) continue;
                string process = WinUtil.ProcessNameFromPath(WinUtil.WindowProcessPath(h, out _));
                if (!rule.Matches(process, Native.TitleOf(h))) continue;
                var res = Placement.Apply(h, rule.Mode, dst, mons);
                if (!res.Ok) failed++;
                else if (!res.Skipped) n++;
                Log(rule, process, dst.ToString(), res, false, manual: true);
            }
            return n;
        }

        void Log(Rule rule, string process, string monitor, MoveResult res, bool retry = false, bool manual = false)
        {
            var e = new ActivityEntry
            {
                Time = DateTime.Now,
                Process = process,
                AppName = rule.Label,
                Monitor = monitor,
                Mode = Rule.ModeName(rule.Mode),
                Ok = res.Ok,
                Note = res.Ok ? (res.Skipped ? res.Note : (manual ? "moved now" : retry ? "moved back after the app repositioned itself" : "new window")) : res.Note,
            };
            ActivityLog.Add(e);
            Moved?.Invoke(e);
        }

        // ---- tiny scheduler on the UI thread -----------------------------------------------------------

        void Schedule(int ms, Action a)
        {
            jobs.Add((DateTime.UtcNow.AddMilliseconds(ms), a));
            if (!timer.Enabled) timer.Start();
            if (ms == 0) RunJobs();
        }

        void RunJobs()
        {
            var now = DateTime.UtcNow;
            var due = jobs.Where(j => j.due <= now).ToList();
            foreach (var j in due) jobs.Remove(j);
            foreach (var j in due) { try { j.act(); } catch { } }
            if (jobs.Count == 0) timer.Stop();
        }
    }
}
