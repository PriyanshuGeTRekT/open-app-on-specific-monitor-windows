using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace MonitorPin
{
    /// <summary>A program with at least one normal top-level window (for the "Running apps" list).</summary>
    internal sealed class RunningApp
    {
        public string Process = "", ExePath = "", Name = "";
        public int Windows;
        public IntPtr FirstWindow;
    }

    internal static class WinUtil
    {
        public static string ProcessPath(uint pid)
        {
            var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int n = sb.Capacity;
                return Native.QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : "";
            }
            finally { Native.CloseHandle(h); }
        }

        /// <summary>Real owning process of a window. Store (UWP) apps live in ApplicationFrameHost; their CoreWindow child names the app.</summary>
        public static uint WindowPid(IntPtr hwnd, out bool uwpPending)
        {
            uwpPending = false;
            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            if (Native.ClassOf(hwnd) != "ApplicationFrameWindow") return pid;
            uint inner = 0;
            Native.EnumChildWindows(hwnd, (c, l) =>
            {
                Native.GetWindowThreadProcessId(c, out uint cp);
                if (cp != pid) { inner = cp; return false; }
                return true;
            }, IntPtr.Zero);
            if (inner != 0) return inner;
            uwpPending = true;
            return pid;
        }

        public static string WindowProcessPath(IntPtr hwnd, out bool uwpPending) => ProcessPath(WindowPid(hwnd, out uwpPending));

        public static string ProcessNameFromPath(string path) => string.IsNullOrEmpty(path) ? "" : Path.GetFileNameWithoutExtension(path);

        /// <summary>A normal app window: top-level, visible, has a caption, not a tool/child/owned popup.</summary>
        public static bool IsAppWindow(IntPtr h, bool requireVisible = true)
        {
            if (h == IntPtr.Zero || !Native.IsWindow(h)) return false;
            if (Native.GetAncestor(h, Native.GA_ROOT) != h) return false;
            if (requireVisible && !Native.IsWindowVisible(h)) return false;
            if (h == Native.GetShellWindow()) return false;
            long st = Native.Style(h), ex = Native.ExStyle(h);
            if ((st & Native.WS_CHILD) != 0) return false;
            if ((ex & Native.WS_EX_TOOLWINDOW) != 0 && (ex & Native.WS_EX_APPWINDOW) == 0) return false;
            if ((ex & Native.WS_EX_NOACTIVATE) != 0) return false;
            bool caption = (st & Native.WS_CAPTION) == Native.WS_CAPTION;
            if (!caption && (ex & Native.WS_EX_APPWINDOW) == 0) return false;
            if (Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero && (ex & Native.WS_EX_APPWINDOW) == 0) return false;
            string cls = Native.ClassOf(h);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                cls == "Windows.UI.Core.CoreWindow" || cls == "#32770" && Native.GetWindow(h, Native.GW_OWNER) != IntPtr.Zero) return false;
            if (Native.GetWindowRect(h, out var r) && (r.Right - r.Left < 120 || r.Bottom - r.Top < 60)) return false;
            return true;
        }

        public static List<IntPtr> TopLevelAppWindows()
        {
            var list = new List<IntPtr>();
            Native.EnumWindows((h, l) => { if (IsAppWindow(h) && !Native.IsCloaked(h)) list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        public static List<RunningApp> RunningApps()
        {
            var own = (uint)Process.GetCurrentProcess().Id;
            var map = new Dictionary<string, RunningApp>(StringComparer.OrdinalIgnoreCase);
            var order = new List<RunningApp>();
            foreach (var h in TopLevelAppWindows())
            {
                uint pid = WindowPid(h, out _);
                if (pid == own) continue;
                var path = ProcessPath(pid);
                var name = ProcessNameFromPath(path);
                if (name.Length == 0 || name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("TextInputHost", StringComparison.OrdinalIgnoreCase)) continue;
                if (!map.TryGetValue(name, out var a))
                {
                    a = new RunningApp { Process = name, ExePath = path, Name = FriendlyAppName(path, name), FirstWindow = h };
                    map[name] = a; order.Add(a);
                }
                a.Windows++;
            }
            return order.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static readonly Dictionary<string, string> nameCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>"Notepad", "File Explorer", ... from the exe's version info, falling back to the file name.</summary>
        public static string FriendlyAppName(string path, string process)
        {
            if (process.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return "File Explorer";
            if (process.Equals("CalculatorApp", StringComparison.OrdinalIgnoreCase)) return "Calculator";
            if (string.IsNullOrEmpty(path)) return Pretty(process);
            if (nameCache.TryGetValue(path, out var n)) return n;
            n = null;
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(path);
                n = vi.FileDescription;
                if (string.IsNullOrWhiteSpace(n) || n.Length > 40 || n.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) >= 0) n = vi.ProductName;
                if (string.IsNullOrWhiteSpace(n) || n.Length > 40 || n.StartsWith("Microsoft\u00AE Windows\u00AE", StringComparison.Ordinal)) n = null;
            }
            catch { }
            n = (n ?? Pretty(process)).Trim();
            nameCache[path] = n;
            return n;
        }

        static string Pretty(string p) => p.Length > 0 ? char.ToUpperInvariant(p[0]) + p.Substring(1) : p;

        static readonly Dictionary<string, Bitmap> iconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The program's icon (from the exe, or the window as a fallback for Store apps whose files are locked).</summary>
        public static Bitmap AppIcon(string exePath, IntPtr hwnd = default)
        {
            string key = exePath ?? "";
            if (key.Length > 0 && iconCache.TryGetValue(key, out var b)) return b;
            b = null;
            try
            {
                if (key.Length > 0 && File.Exists(key))
                    using (var ic = Icon.ExtractAssociatedIcon(key)) if (ic != null) b = LargeIcon(key) ?? ic.ToBitmap();
            }
            catch { }
            if (b == null && hwnd != IntPtr.Zero) b = WindowIcon(hwnd);
            if (key.Length > 0 && b != null) iconCache[key] = b;
            return b;
        }

        static Bitmap LargeIcon(string path)
        {
            // ExtractAssociatedIcon gives 32 px; ask the shell for the 48 px version when it exists.
            try
            {
                var h = Native.ExtractIcon(IntPtr.Zero, path, 0);
                if (h == IntPtr.Zero || h == (IntPtr)1) return null;
                using (var ic = Icon.FromHandle(h))
                {
                    var bmp = ic.ToBitmap();
                    Native.DestroyIcon(h);
                    return bmp;
                }
            }
            catch { return null; }
        }

        static Bitmap WindowIcon(IntPtr hwnd)
        {
            try
            {
                IntPtr h;
                Native.SendMessageTimeout(hwnd, Native.WM_GETICON, (IntPtr)1 /*ICON_BIG*/, IntPtr.Zero, 2, 200, out h);
                if (h == IntPtr.Zero) h = Native.GetClassLongPtr(hwnd, -14 /*GCLP_HICON*/);
                if (h == IntPtr.Zero) return null;
                using (var ic = Icon.FromHandle(h)) return ic.ToBitmap();
            }
            catch { return null; }
        }

        public static void CacheIcon(string exePath, Bitmap b) { if (!string.IsNullOrEmpty(exePath) && b != null) iconCache[exePath] = b; }

        /// <summary>Paths shown in the UI never reveal the Windows user name.</summary>
        public static string PublicPath(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            var prof = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(prof) && p.StartsWith(prof, StringComparison.OrdinalIgnoreCase))
                p = @"C:\Users\You" + p.Substring(prof.Length);
            var user = Environment.UserName;
            if (!string.IsNullOrEmpty(user) && user.Length > 2)
                p = System.Text.RegularExpressions.Regex.Replace(p, System.Text.RegularExpressions.Regex.Escape(user), "You", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return p;
        }
    }
}
