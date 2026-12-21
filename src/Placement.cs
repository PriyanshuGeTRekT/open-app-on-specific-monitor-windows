using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace MonitorPin
{
    internal struct MoveResult
    {
        public bool Ok, Skipped;
        public string Note;
        public Rectangle Final;
        public static MoveResult Fail(string note) => new MoveResult { Note = note };
        public static MoveResult Skip(string note) => new MoveResult { Ok = true, Skipped = true, Note = note };
    }

    /// <summary>Where a window should go, and moving it there. All rectangles are physical pixels.</summary>
    internal static class Placement
    {
        /// <summary>
        /// Target for the window's visible frame (DWM extended frame bounds, i.e. without the invisible resize border).
        /// Pure function, so the math is testable without real monitors.
        /// </summary>
        public static Rectangle TargetFrame(PlaceMode mode, Rectangle frame, Rectangle srcWork, int srcDpi, Rectangle dstWork, int dstDpi, bool resizable)
        {
            double k = srcDpi > 0 ? (double)dstDpi / srcDpi : 1.0;
            int w, h, x, y;
            if (!resizable && (mode == PlaceMode.Fill || mode == PlaceMode.Maximize)) mode = PlaceMode.Center;
            switch (mode)
            {
                case PlaceMode.Fill:
                    return dstWork;
                case PlaceMode.Relative:
                    {
                        double fx = (frame.X - srcWork.X) / (double)Math.Max(1, srcWork.Width);
                        double fy = (frame.Y - srcWork.Y) / (double)Math.Max(1, srcWork.Height);
                        if (resizable)
                        {
                            w = (int)Math.Round(frame.Width * (double)dstWork.Width / Math.Max(1, srcWork.Width));
                            h = (int)Math.Round(frame.Height * (double)dstWork.Height / Math.Max(1, srcWork.Height));
                        }
                        else { w = (int)Math.Round(frame.Width * k); h = (int)Math.Round(frame.Height * k); }
                        x = dstWork.X + (int)Math.Round(fx * dstWork.Width);
                        y = dstWork.Y + (int)Math.Round(fy * dstWork.Height);
                        return Clamp(new Rectangle(x, y, w, h), dstWork);
                    }
                default: // Center, and the restored size behind Maximize
                    w = (int)Math.Round(frame.Width * k);
                    h = (int)Math.Round(frame.Height * k);
                    w = Math.Min(w, dstWork.Width); h = Math.Min(h, dstWork.Height);
                    return new Rectangle(dstWork.X + (dstWork.Width - w) / 2, dstWork.Y + (dstWork.Height - h) / 2, w, h);
            }
        }

        /// <summary>Keeps a rectangle fully inside an area (shrinking it if it is bigger).</summary>
        public static Rectangle Clamp(Rectangle r, Rectangle area)
        {
            int w = Math.Min(Math.Max(r.Width, 1), area.Width), h = Math.Min(Math.Max(r.Height, 1), area.Height);
            int x = Math.Max(area.Left, Math.Min(r.X, area.Right - w));
            int y = Math.Max(area.Top, Math.Min(r.Y, area.Bottom - h));
            return new Rectangle(x, y, w, h);
        }

        static void Frames(IntPtr hwnd, out Rectangle outer, out Rectangle frame)
        {
            Native.GetWindowRect(hwnd, out var o);
            outer = o.ToRectangle();
            frame = Native.DwmGetWindowAttribute(hwnd, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out Native.RECT f, Marshal.SizeOf(typeof(Native.RECT))) == 0
                ? f.ToRectangle() : outer;
            if (frame.Width <= 0 || frame.Height <= 0 || !outer.Contains(frame)) frame = outer;
        }

        /// <summary>Outer window rectangle whose visible frame lands exactly on <paramref name="targetFrame"/>.</summary>
        static Rectangle OuterFor(Rectangle targetFrame, Rectangle outer, Rectangle frame) =>
            Rectangle.FromLTRB(targetFrame.Left - (frame.Left - outer.Left), targetFrame.Top - (frame.Top - outer.Top),
                               targetFrame.Right + (outer.Right - frame.Right), targetFrame.Bottom + (outer.Bottom - frame.Bottom));

        public static MonitorInfo MonitorOf(IntPtr hwnd, IList<MonitorInfo> mons)
        {
            Frames(hwnd, out _, out var frame);
            return Monitors.ForRect(mons, frame);
        }

        /// <summary>Moves a window onto <paramref name="dst"/>. Handles maximized windows and monitors with different DPI.</summary>
        public static MoveResult Apply(IntPtr hwnd, PlaceMode mode, MonitorInfo dst, IList<MonitorInfo> mons)
        {
            if (!Native.IsWindow(hwnd)) return MoveResult.Skip("window closed");
            if (Native.IsIconic(hwnd)) return MoveResult.Skip("minimized");
            bool resizable = (Native.Style(hwnd) & Native.WS_THICKFRAME) != 0;
            bool wasMax = Native.IsZoomed(hwnd);
            Frames(hwnd, out var outer, out var frame);
            var src = Monitors.ForRect(mons, frame) ?? dst;

            if (src == dst)
            {
                if (mode == PlaceMode.Relative)
                {
                    if (wasMax || dst.WorkArea.Contains(frame)) return MoveResult.Skip("already on this monitor");
                    // Mostly on the target but hanging over the edge: pull it fully onto the target.
                    var inside = OuterFor(Clamp(frame, dst.WorkArea), outer, frame);
                    if (!Native.SetWindowPos(hwnd, IntPtr.Zero, inside.X, inside.Y, inside.Width, inside.Height,
                            Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER)) return Denied();
                    Frames(hwnd, out _, out var f2);
                    return new MoveResult { Ok = true, Final = f2 };
                }
                if (mode == PlaceMode.Maximize && wasMax) return MoveResult.Skip("already maximized here");
            }

            if (wasMax)
            {
                // Restore to the normal size first; its rectangle is what we place.
                Native.ShowWindow(hwnd, Native.SW_SHOWNOACTIVATE);
                Frames(hwnd, out outer, out frame);
                if (Monitors.ForRect(mons, frame) != src && mode == PlaceMode.Relative)
                    src = Monitors.ForRect(mons, frame) ?? src;
            }

            var srcWork = src.WorkArea;
            var target = TargetFrame(mode, frame, srcWork, src.Dpi, dst.WorkArea, dst.Dpi, resizable);
            const uint flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER;

            if (src.Dpi != dst.Dpi)
            {
                // Hop onto the target monitor first so the app handles WM_DPICHANGED and rescales itself,
                // then set the final rectangle with the new DPI's border sizes.
                var hop = OuterFor(new Rectangle(target.X, target.Y, Math.Min(frame.Width, target.Width), Math.Min(frame.Height, target.Height)), outer, frame);
                if (!Native.SetWindowPos(hwnd, IntPtr.Zero, hop.X, hop.Y, 0, 0, flags | Native.SWP_NOSIZE))
                    return Denied();
                Thread.Sleep(30);
                Frames(hwnd, out outer, out frame);
                if (mode == PlaceMode.Center || mode == PlaceMode.Maximize)
                {
                    // Keep the size the app chose for the new DPI, just center it.
                    target = TargetFrame(PlaceMode.Center, frame, dst.WorkArea, dst.Dpi, dst.WorkArea, dst.Dpi, resizable);
                }
            }

            var final = OuterFor(target, outer, frame);
            if (!resizable) final = new Rectangle(final.X, final.Y, outer.Width, outer.Height);
            if (!Native.SetWindowPos(hwnd, IntPtr.Zero, final.X, final.Y, final.Width, final.Height, flags))
                return Denied();

            if ((mode == PlaceMode.Maximize && resizable) || (mode == PlaceMode.Relative && wasMax))
                Native.ShowWindow(hwnd, Native.SW_SHOWMAXIMIZED);

            Frames(hwnd, out var outer2, out var frame2);
            return new MoveResult { Ok = true, Final = frame2 };
        }

        static MoveResult Denied()
        {
            int err = Marshal.GetLastWin32Error();
            return MoveResult.Fail(err == 5 ? "app runs as admin \u2013 start MonitorPin as admin" : "Windows refused the move (error " + err + ")");
        }
    }
}
