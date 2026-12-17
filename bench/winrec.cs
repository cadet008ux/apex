// Records one window to an mp4 through ffmpeg, from the window's own picture (PrintWindow), so windows in front of
// it don't get into the video. Frames come at a steady rate in real time (the last picture is repeated if a capture
// is slow), so the video's clock matches the task's.
// Usage: winrec "<part of the window title>" out.mp4 [fps]. Stops when out.mp4.stop appears.
using System; using System.Diagnostics; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading;
static class WinRec
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    struct R { public int L, T, Rt, B; }
    static int Main(string[] a)
    {
        SetProcessDPIAware();
        string title = a[0], outFile = a[1]; int fps = a.Length > 2 ? int.Parse(a[2]) : 20; string stop = outFile + ".stop";
        IntPtr w = IntPtr.Zero;
        for (int i = 0; i < 100 && w == IntPtr.Zero; i++)
        {
            EnumWindows((h, l) => { var s = new StringBuilder(512); GetWindowText(h, s, 512); if (IsWindowVisible(h) && s.ToString().Contains(title)) { w = h; return false; } return true; }, IntPtr.Zero);
            if (w == IntPtr.Zero) Thread.Sleep(100);
        }
        if (w == IntPtr.Zero) { Console.Error.WriteLine("no window: " + title); return 1; }
        R r; GetWindowRect(w, out r);
        // Inside Windows' invisible resize border (8 px at the sides and bottom at 100%; scaled).
        int edge = 0; using (var g = Graphics.FromHwnd(IntPtr.Zero)) edge = (int)Math.Round(7 * g.DpiX / 96.0);
        int W = (r.Rt - r.L - 2 * edge) & ~1, H = (r.B - r.T - edge) & ~1;
        var psi = new ProcessStartInfo("ffmpeg", "-y -loglevel error -f rawvideo -pix_fmt bgra -s " + W + "x" + H + " -r " + fps + " -i - -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p \"" + outFile + "\"")
        { UseShellExecute = false, RedirectStandardInput = true };
        var ff = Process.Start(psi); var input = ff.StandardInput.BaseStream;
        var full = new Bitmap(r.Rt - r.L, r.B - r.T, PixelFormat.Format32bppArgb); var frame = new byte[W * H * 4];
        var canvas = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        var sw = Stopwatch.StartNew(); long n = 0;
        while (!File.Exists(stop))
        {
            // The window may be resized or maximized: the picture is fitted into the video's size.
            R now; GetWindowRect(w, out now);
            if (now.Rt - now.L != full.Width || now.B - now.T != full.Height) { full.Dispose(); full = new Bitmap(Math.Max(1, now.Rt - now.L), Math.Max(1, now.B - now.T), PixelFormat.Format32bppArgb); }
            using (var g = Graphics.FromImage(full)) { IntPtr dc = g.GetHdc(); PrintWindow(w, dc, 2); g.ReleaseHdc(dc); }
            using (var g = Graphics.FromImage(canvas))
            {
                int sw2 = full.Width - 2 * edge, sh2 = full.Height - edge; double k = Math.Min(W / (double)sw2, H / (double)sh2);
                int dw = (int)(sw2 * k), dh = (int)(sh2 * k);
                g.Clear(Color.Black); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(full, new Rectangle((W - dw) / 2, (H - dh) / 2, dw, dh), new Rectangle(edge, 0, sw2, sh2), GraphicsUnit.Pixel);
            }
            var d = canvas.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < H; y++) Marshal.Copy(d.Scan0 + y * d.Stride, frame, y * W * 4, W * 4);
            canvas.UnlockBits(d);
            // As many frames as real time calls for by now.
            long due = sw.ElapsedMilliseconds * fps / 1000 + 1;
            while (n < due) { input.Write(frame, 0, frame.Length); n++; }
            int wait = (int)((n * 1000 / fps) - sw.ElapsedMilliseconds); if (wait > 0) Thread.Sleep(wait);
        }
        input.Close(); ff.WaitForExit(); File.Delete(stop);
        Console.WriteLine("recorded " + n + " frames, " + (n / (double)fps).ToString("0.0") + " s");
        return 0;
    }
}
