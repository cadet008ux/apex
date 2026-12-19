# A window that behaves like a game: it hides the real pointer, reads raw mouse movement and draws a pointer of its own,
# which travels further the faster the mouse moves. Four targets count the clicks that land on them (shown in the title).
# For `apex.exe --rawtest`. -Cross draws a ring with its click point in the middle instead of an arrow. Closes itself after 5 minutes.
param([switch]$Cross)
Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Windows.Forms;
public class RawForm : Form
{
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort usagePage, usage; public uint flags; public IntPtr target; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] data, ref uint size, uint headerSize);
    [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr c);
    public bool Cross; double px = 350, py = 250; int[] hits = new int[4]; int miss; bool lit; readonly Timer blink = new Timer(), end = new Timer();
    static readonly Rectangle[] Targets = { new Rectangle(60, 60, 150, 90), new Rectangle(490, 60, 150, 90), new Rectangle(60, 330, 150, 90), new Rectangle(490, 330, 150, 90) };
    public RawForm()
    {
        Text = "Apex raw pointer test"; ClientSize = new Size(700, 480); StartPosition = FormStartPosition.Manual; Location = new Point(240, 160);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; DoubleBuffered = true; BackColor = Color.FromArgb(24, 26, 32);
        blink.Interval = 60; blink.Tick += delegate { lit = !lit; Invalidate(new Rectangle(330, 20, 40, 24)); }; blink.Start(); // something that changes by itself
        end.Interval = 300000; end.Tick += delegate { Close(); }; end.Start();
        Move += delegate { Tell(); }; Shown += delegate { Tell(); };
    }
    // Where the targets are on the screen, for the test.
    void Tell()
    {
        try { using (var w = new StreamWriter(Path.Combine(Path.GetTempPath(), "apex-rawform.txt"))) for (int i = 0; i < 4; i++) { var c = PointToScreen(new Point(Targets[i].X + Targets[i].Width / 2, Targets[i].Y + Targets[i].Height / 2)); w.WriteLine((char)('A' + i) + " " + c.X + " " + c.Y); } } catch { }
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var d = new RAWINPUTDEVICE[1]; d[0].usagePage = 1; d[0].usage = 2; d[0].flags = 0; d[0].target = Handle; RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0020 && ((int)m.LParam & 0xFFFF) == 1) { SetCursor(IntPtr.Zero); m.Result = (IntPtr)1; return; } // no real pointer over the window
        if (m.Msg == 0x00FF)
        {
            uint size = 0, head = (uint)(8 + 2 * IntPtr.Size); GetRawInputData(m.LParam, 0x10000003, null, ref size, head);
            var b = new byte[size]; if (size > 0 && GetRawInputData(m.LParam, 0x10000003, b, ref size, head) == size && BitConverter.ToInt32(b, 0) == 0)
            {
                int o = (int)head; int buttons = BitConverter.ToUInt16(b, o + 4), dx = BitConverter.ToInt32(b, o + 12), dy = BitConverter.ToInt32(b, o + 16);
                if (dx != 0 || dy != 0)
                {
                    // Like many games, it takes every report as movement, and goes further for faster movement.
                    double gain = 0.7 + Math.Min(1.1, Math.Max(Math.Abs(dx), Math.Abs(dy)) * 0.11);
                    px = Math.Max(0, Math.Min(ClientSize.Width - 1, px + dx * gain)); py = Math.Max(0, Math.Min(ClientSize.Height - 1, py + dy * gain)); Invalidate();
                }
                if ((buttons & 1) != 0)
                {
                    int hit = -1; for (int i = 0; i < 4; i++) if (Targets[i].Contains((int)px, (int)py)) hit = i;
                    if (hit >= 0) hits[hit]++; else miss++;
                    Text = "Apex raw pointer test | A:" + hits[0] + " B:" + hits[1] + " C:" + hits[2] + " D:" + hits[3] + " miss:" + miss; Invalidate();
                }
            }
        }
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var f = new Font("Segoe UI", 20, FontStyle.Bold)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            for (int i = 0; i < 4; i++) { using (var br = new SolidBrush(hits[i] > 0 ? Color.FromArgb(31, 138, 76) : Color.FromArgb(60, 64, 78))) g.FillRectangle(br, Targets[i]); g.DrawString(((char)('A' + i)) + " " + hits[i], f, Brushes.White, Targets[i], sf); }
        using (var br = new SolidBrush(lit ? Color.Orange : Color.DarkRed)) g.FillRectangle(br, 336, 24, 28, 14);
        float x = (float)px, y = (float)py;
        if (Cross) { using (var p = new Pen(Color.Gold, 3)) { g.DrawEllipse(p, x - 12, y - 12, 24, 24); g.DrawLine(p, x - 16, y, x + 16, y); g.DrawLine(p, x, y - 16, x, y + 16); } }
        else g.FillPolygon(Brushes.Gold, new[] { new PointF(x, y), new PointF(x, y + 22), new PointF(x + 6, y + 17), new PointF(x + 11, y + 26), new PointF(x + 15, y + 24), new PointF(x + 10, y + 15), new PointF(x + 17, y + 15) });
    }
}
"@
$f = New-Object RawForm; $f.Cross = [bool]$Cross
[System.Windows.Forms.Application]::Run($f)
