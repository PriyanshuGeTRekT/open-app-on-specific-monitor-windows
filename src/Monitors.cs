using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

namespace MonitorPin
{
    /// <summary>One connected display, in physical pixels (MonitorPin is per-monitor DPI aware).</summary>
    internal sealed class MonitorInfo
    {
        public IntPtr Handle;
        /// <summary>GDI name, e.g. \\.\DISPLAY2. Can change when monitors are re-plugged.</summary>
        public string GdiName = "";
        /// <summary>Monitor name from its EDID, e.g. "DELL U2723QE". Empty for some laptop panels.</summary>
        public string FriendlyName = "";
        /// <summary>Stable per-monitor device path (includes the EDID product id and connector instance).</summary>
        public string DevicePath = "";
        public Rectangle Bounds, WorkArea;
        public bool Primary;
        public int Dpi = 96;
        public int RefreshHz;
        /// <summary>1-based position in a left-to-right, top-to-bottom order (what the UI shows).</summary>
        public int Number;
        /// <summary>Not a real monitor: used only by --selftest to emulate a second work area.</summary>
        public bool Simulated;

        public int ScalePercent => (int)Math.Round(Dpi * 100.0 / 96);
        public string DisplayName => !string.IsNullOrWhiteSpace(FriendlyName) ? FriendlyName : (Primary ? "Built-in / generic display" : "Display " + Number);
        public string Resolution => $"{Bounds.Width} \u00D7 {Bounds.Height}";
        public string Spec => Resolution + (RefreshHz > 0 ? $"  \u00B7  {RefreshHz} Hz" : "") + $"  \u00B7  {ScalePercent}%";
        public override string ToString() => $"{Number} \u00B7 {DisplayName}";
    }

    internal static class Monitors
    {
        public static List<MonitorInfo> GetAll()
        {
            var list = new List<MonitorInfo>();
            Native.MonitorEnumProc cb = (IntPtr h, IntPtr hdc, ref Native.RECT r, IntPtr d) =>
            {
                var mi = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX)) };
                if (Native.GetMonitorInfo(h, ref mi))
                {
                    var m = new MonitorInfo
                    {
                        Handle = h,
                        GdiName = mi.szDevice ?? "",
                        Bounds = mi.rcMonitor.ToRectangle(),
                        WorkArea = mi.rcWork.ToRectangle(),
                        Primary = (mi.dwFlags & 1) != 0,
                    };
                    try { if (Native.GetDpiForMonitor(h, 0, out uint dx, out _) == 0 && dx > 0) m.Dpi = (int)dx; } catch { }
                    list.Add(m);
                }
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);

            try
            {
                foreach (var t in QueryTargets())
                {
                    var m = list.FirstOrDefault(x => x.GdiName.Equals(t.gdi, StringComparison.OrdinalIgnoreCase));
                    if (m == null || m.DevicePath.Length > 0) continue;
                    m.FriendlyName = t.name ?? "";
                    m.DevicePath = t.path ?? "";
                    m.RefreshHz = t.hz;
                }
            }
            catch { }

            Number(list);
            return list;
        }

        public static void Number(List<MonitorInfo> list)
        {
            int i = 1;
            foreach (var m in list.OrderBy(m => m.Bounds.Left).ThenBy(m => m.Bounds.Top)) m.Number = i++;
            list.Sort((a, b) => a.Number.CompareTo(b.Number));
        }

        static IEnumerable<(string gdi, string name, string path, int hz)> QueryTargets()
        {
            if (Native.GetDisplayConfigBufferSizes(Native.QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm) != 0) yield break;
            var paths = new Native.DISPLAYCONFIG_PATH_INFO[np];
            var modes = new Native.DISPLAYCONFIG_MODE_INFO[nm];
            if (Native.QueryDisplayConfig(Native.QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) yield break;
            for (int i = 0; i < np; i++)
            {
                var p = paths[i];
                var src = new Native.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                src.header.type = 1; // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                src.header.size = (uint)Marshal.SizeOf(typeof(Native.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                src.header.adapterId = p.sourceInfo.adapterId;
                src.header.id = p.sourceInfo.id;
                if (Native.DisplayConfigGetDeviceInfo(ref src) != 0) continue;

                var tgt = new Native.DISPLAYCONFIG_TARGET_DEVICE_NAME();
                tgt.header.type = 2; // DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME
                tgt.header.size = (uint)Marshal.SizeOf(typeof(Native.DISPLAYCONFIG_TARGET_DEVICE_NAME));
                tgt.header.adapterId = p.targetInfo.adapterId;
                tgt.header.id = p.targetInfo.id;
                string name = null, path = null;
                if (Native.DisplayConfigGetDeviceInfo(ref tgt) == 0) { name = tgt.monitorFriendlyDeviceName; path = tgt.monitorDevicePath; }
                var rr = p.targetInfo.refreshRate;
                int hz = rr.Denominator > 0 ? (int)Math.Round((double)rr.Numerator / rr.Denominator) : 0;
                yield return (src.viewGdiDeviceName, name, path, hz);
            }
        }

        /// <summary>The monitor that holds the largest part of a rectangle (nearest one if it overlaps none).</summary>
        public static MonitorInfo ForRect(IList<MonitorInfo> list, Rectangle r)
        {
            MonitorInfo best = null; long bestArea = -1;
            foreach (var m in list)
            {
                var i = Rectangle.Intersect(m.Bounds, r);
                long a = i.IsEmpty ? 0 : (long)i.Width * i.Height;
                if (a > bestArea) { bestArea = a; best = m; }
            }
            if (bestArea > 0 || list.Count == 0) return best;
            var c = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
            return list.OrderBy(m => Dist2(m.Bounds, c)).First();
        }

        static long Dist2(Rectangle b, Point p)
        {
            long dx = Math.Max(0, Math.Max(b.Left - p.X, p.X - b.Right));
            long dy = Math.Max(0, Math.Max(b.Top - p.Y, p.Y - b.Bottom));
            return dx * dx + dy * dy;
        }
    }
}
