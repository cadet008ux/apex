using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace Apex
{
    // Off: the AI reads the screen as text only. Steps: a picture of the window it works in comes back with every batch of steps.
    // On: a screenshot goes with every command and every batch of steps.
    // Live: the screen is also watched about once a second, and recent changes go along as extra frames.
    enum Sight { Off, Steps, On, Live }

    // One screen image to send with a command or a tool result.
    class Picture { public byte[] Jpg; public string Label; }

    // Watches the screen for Live vision. Frames stay in memory, a minute at most, and leave only with a command.
    class Watcher
    {
        class Frame { public DateTime At; public byte[] Jpg; public byte[] Thumb; }
        const int MaxSide = 960, Quality = 55, Keep = 6, IntervalMs = 1000;
        readonly Desktop pc; readonly List<Frame> frames = new List<Frame>(); readonly object g = new object();
        volatile bool on; volatile int run; Thread th; byte[] lastThumb; // run: each Start gets its own number, so an old loop that is still asleep quits

        public Watcher(Desktop d) { pc = d; }
        public bool Running { get { return on; } }

        public void Start()
        {
            if (on) return; on = true; int mine = ++run;
            th = new Thread(delegate() { while (on && run == mine) { var t = DateTime.UtcNow; try { Tick(mine); } catch (Exception e) { Log.Write("watch: " + e.Message); } Thread.Sleep(Math.Max(100, IntervalMs - (int)(DateTime.UtcNow - t).TotalMilliseconds)); } });
            th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Start(); Log.Write("live vision on");
        }
        public void Stop() { if (!on) return; on = false; run++; lock (g) { frames.Clear(); lastThumb = null; } Log.Write("live vision off"); }

        void Tick(int mine)
        {
            double k; Point at;
            using (var b = pc.Grab(MaxSide, out k, out at, pc.Private)) // private mode: only the window the AI works in
            {
                if (b == null) return; // an off-limits window is in front: nothing is kept
                var thumb = Thumb(b);
                lock (g)
                {
                    if (run != mine) return; // stopped while capturing: keep nothing
                    if (lastThumb != null && Changed(thumb, lastThumb) < 2) return; // nothing changed
                    lastThumb = thumb;
                    frames.Add(new Frame { At = DateTime.UtcNow, Jpg = Desktop.Jpeg(b, Quality), Thumb = thumb });
                    frames.RemoveAll(f => (DateTime.UtcNow - f.At).TotalSeconds > 60);
                    while (frames.Count > Keep) frames.RemoveAt(0);
                }
            }
        }

        // Up to max frames where the screen changed since a moment, oldest first, labelled with how long ago.
        public List<Picture> ChangesSince(DateTime since, int max)
        {
            lock (g)
            {
                var now = DateTime.UtcNow;
                // The last second or so is left out: the full-size "screen now" image covers it.
                return frames.Where(f => f.At >= since && (now - f.At).TotalMilliseconds > 1500).Reverse().Take(max).Reverse()
                    .Select(f => new Picture { Jpg = f.Jpg, Label = "Screen " + Math.Max(1, (int)Math.Round((now - f.At).TotalSeconds)) + " s ago (smaller, for what changed)" }).ToList();
            }
        }

        // A 160x90 greyscale sketch of the screen: fine enough that one typed character shows up.
        const int TW = 160, TH = 90;
        static byte[] Thumb(Bitmap b)
        {
            using (var t = new Bitmap(TW, TH, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var gr = Graphics.FromImage(t)) { gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear; gr.DrawImage(b, 0, 0, TW, TH); }
                var d = t.LockBits(new Rectangle(0, 0, TW, TH), System.Drawing.Imaging.ImageLockMode.ReadOnly, t.PixelFormat);
                var raw = new byte[d.Stride * TH]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, raw, 0, raw.Length); t.UnlockBits(d);
                var r = new byte[TW * TH];
                for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++) { int i = y * d.Stride + x * 3; r[y * TW + x] = (byte)((raw[i] + raw[i + 1] * 6 + raw[i + 2] * 3) / 10); }
                return r;
            }
        }
        // How many sketch pixels clearly changed.
        static int Changed(byte[] a, byte[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > 14) n++; return n; }
    }
}
