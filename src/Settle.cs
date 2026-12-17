using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Apex
{
    // Waiting only as long as a step needs: the window is watched until it has taken the step.
    partial class Desktop
    {
        public int LastSettleMs; // for the benchmark
        ulong before; bool haveBefore; // how the window looked when the step began

        // Called as each step begins, so a change the app makes at once still counts.
        void Before() { before = Print(Target()); haveBefore = true; }

        // Done once the window changed and then held still for a moment, or stayed still long enough that nothing
        // is coming. A busy app (not answering) or a window still changing keeps it waiting, up to max.
        void Settle(int epoch, int quiet = 200, int max = 2500)
        {
            var sw = Stopwatch.StartNew(); IntPtr w = Target();
            ulong last = haveBefore ? before : Print(w); haveBefore = false; bool changed = false; long still = 0;
            while (sw.ElapsedMilliseconds < max)
            {
                Pause(10, epoch);
                bool busy = w != IntPtr.Zero && !Native.Responds(w, 50); ulong f = Print(w);
                if (f != last || busy) { if (f != last) changed = true; last = f; still = sw.ElapsedMilliseconds; continue; }
                if (sw.ElapsedMilliseconds - still >= (changed ? 30 : quiet)) break;
            }
            LastSettleMs = (int)sw.ElapsedMilliseconds;
        }

        // A fingerprint of how the window and its popups look right now.
        ulong Print(IntPtr w)
        {
            Native.RECT r; if (w == IntPtr.Zero || !Native.IsWindow(w) || Native.Minimized(w) || !Native.GetWindowRect(w, out r)) return 0;
            ulong h = 14695981039346656037UL;
            foreach (IntPtr p in Native.Popups(w)) { Native.RECT pr; Native.GetWindowRect(p, out pr); h = Mix(h, (ulong)p.ToInt64()); h = Mix(h, (ulong)(pr.L * 31 + pr.T * 17 + pr.R * 7 + pr.B)); }
            try
            {
                Bitmap b;
                if (Background && Native.GetForegroundWindow() != w)
                {
                    if (r.R - r.L < 2 || r.B - r.T < 2) return h;
                    b = new Bitmap(r.R - r.L, r.B - r.T);
                    using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); try { Native.PrintWindow(w, dc, 2); } finally { g.ReleaseHdc(dc); } }
                }
                else
                {
                    var scr = System.Windows.Forms.Screen.FromHandle(w).Bounds; var box = Rectangle.Intersect(scr, Rectangle.FromLTRB(r.L, r.T, r.R, r.B));
                    if (box.Width < 2 || box.Height < 2) return h;
                    b = new Bitmap(box.Width, box.Height);
                    using (var g = Graphics.FromImage(b)) g.CopyFromScreen(box.Location, System.Drawing.Point.Empty, box.Size);
                }
                using (b)
                {
                    var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        var px = new int[d.Stride / 4 * d.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length);
                        for (int i = 0; i < px.Length; i++) h = (h ^ (uint)px[i]) * 1099511628211UL;
                    }
                    finally { b.UnlockBits(d); }
                }
            }
            catch (Exception) { } // a window closing mid-capture
            return h;
        }
        static ulong Mix(ulong h, ulong v) { return (h ^ v) * 1099511628211UL; }
    }
}
