using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace Apex
{
    // Apps that draw their own pointer. Most windows follow the real pointer: put it somewhere and a click lands there.
    // Some hide it and draw one of their own, moved by how far the mouse travels rather than by where the real pointer
    // is: many games, emulators, some remote-desktop and virtual-machine windows. Putting the real pointer on a spot
    // means nothing to them, and how far their pointer goes for a given movement differs from app to app and with speed.
    // So Apex steers it the way a person does: move the mouse, look where the pointer on the screen went, correct.
    partial class Desktop
    {
        public bool OwnPointers = true;                                     // tests: --noraw leaves every app to the real pointer
        readonly HashSet<IntPtr> drawsPointer = new HashSet<IntPtr>();      // windows found to draw their own
        sealed class Frame { public int[] Px; public int W, H; }
        // Where such a pointer was last seen: the box its picture fills, in pixels from the corner of Area. Even: it clicks
        // with its middle (a cross, a ring) and not its top left tip (an arrow). Gain: how far it goes for one unit of mouse movement.
        sealed class Tracked
        {
            public IntPtr Win; public Rectangle Area; public double Left, Top, W, H, GainX = 1, GainY = 1; public bool Even; public DateTime When; public bool[] Noisy;
            public double HotX { get { return Even ? Left + W / 2 : Left; } } public double HotY { get { return Even ? Top + H / 2 : Top; } }
        }
        Tracked tracked;
        // While such a pointer is steered and clicked, the real one is kept inside that window. It moves too, unseen and by
        // a different amount, and a click goes wherever the real one is: without this it could land in another app.
        bool confined; Native.RECT confinedWas;
        void Confine(Rectangle to) { if (confined) return; confinedWas = Native.Confine(Rectangle.Inflate(to, -2, -2)); confined = true; }
        void Unconfine() { if (!confined) return; confined = false; try { Native.Unconfine(confinedWas); } catch { } }
        const int Cell = 2; // frames are compared at every other pixel each way: a pointer is far bigger than that

        static Frame Shot(Rectangle area)
        {
            using (var b = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size);
                var d = b.LockBits(new Rectangle(0, 0, area.Width, area.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { var px = new int[area.Width * area.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); return new Frame { Px = px, W = area.Width, H = area.Height }; }
                finally { b.UnlockBits(d); }
            }
        }
        // The cells that differ between two frames, without those known to change by themselves. n: how many.
        // cx,cy: their middle, in pixels. box: what they span, in pixels.
        static bool[] Diff(Frame a, Frame b, bool[] noisy, out int n, out double cx, out double cy, out Rectangle box)
        {
            int cw = a.W / Cell, ch = a.H / Cell; var m = new bool[cw * ch]; n = 0; long sx = 0, sy = 0; int l = int.MaxValue, t = int.MaxValue, r = -1, bt = -1;
            for (int y = 0; y < ch; y++)
            {
                int row = y * Cell * a.W, at = y * cw;
                for (int x = 0; x < cw; x++)
                {
                    int p = a.Px[row + x * Cell], q = b.Px[row + x * Cell]; if (p == q || (noisy != null && noisy[at + x])) continue;
                    if (Math.Abs((p >> 16 & 255) - (q >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (q >> 8 & 255)) + Math.Abs((p & 255) - (q & 255)) <= 48) continue;
                    m[at + x] = true; n++; sx += x; sy += y; if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > bt) bt = y;
                }
            }
            cx = n == 0 ? 0 : sx * (double)Cell / n; cy = n == 0 ? 0 : sy * (double)Cell / n;
            box = n == 0 ? Rectangle.Empty : Rectangle.FromLTRB(l * Cell, t * Cell, (r + 1) * Cell, (bt + 1) * Cell);
            return m;
        }
        // What on the screen changes with nobody touching it (a flame, a blinking light, a clock), a little widened.
        // Null when that is too much of it to tell a pointer apart.
        bool[] Noise(Rectangle area, int epoch, out Frame last)
        {
            // Six looks, a moment apart: a flame flickers in a different place each time.
            last = Shot(area); int cw = area.Width / Cell, ch = area.Height / Cell; var seen = new bool[cw * ch]; int any = 0;
            for (int k = 0; k < 5; k++)
            {
                Pause(35, epoch); var f = Shot(area); int n; double x, y; Rectangle box; var d = Diff(last, f, null, out n, out x, out y, out box); last = f;
                if (n > 0) for (int i = 0; i < d.Length; i++) if (d[i] && !seen[i]) { seen[i] = true; any++; }
            }
            if (any > seen.Length / 5) return null;
            var wide = new bool[seen.Length]; const int R = 7;
            for (int cy = 0; cy < ch; cy++) for (int cx = 0; cx < cw; cx++)
            {
                if (!seen[cy * cw + cx]) continue;
                for (int dy = -R; dy <= R; dy++) for (int dx = -R; dx <= R; dx++) { int xx = cx + dx, yy = cy + dy; if (xx >= 0 && yy >= 0 && xx < cw && yy < ch) wide[yy * cw + xx] = true; }
            }
            return wide;
        }
        // Waits, for up to ms, until nothing on the screen changes but what is known to change by itself (a character
        // still walking after the last click, a menu sliding open). Gives the newest frame, and says whether it got still.
        Frame Still(Rectangle area, bool[] noisy, int ms, int epoch, out bool still)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); var a = Shot(area);
            while (true)
            {
                Pause(60, epoch); var b = Shot(area); int n; double x, y; Rectangle box; Diff(a, b, noisy, out n, out x, out y, out box); a = b;
                if (n < 3) { still = true; return b; }
                if (sw.ElapsedMilliseconds > ms) { still = false; return b; }
            }
        }
        // The frame after the app has had time to draw, and what changed since `before`.
        Frame Next(Tracked t, Frame before, int epoch, out int n, out double cx, out double cy, out Rectangle box) { bool[] cells; return Next(t, before, epoch, out n, out cx, out cy, out box, out cells); }
        Frame Next(Tracked t, Frame before, int epoch, out int n, out double cx, out double cy, out Rectangle box, out bool[] cells)
        {
            Pause(55, epoch); var f = Shot(t.Area); cells = Diff(before, f, t.Noisy, out n, out cx, out cy, out box);
            if (n < 3) { Pause(80, epoch); f = Shot(t.Area); cells = Diff(before, f, t.Noisy, out n, out cx, out cy, out box); } // a slow frame
            return f;
        }
        // The changed cells that lie inside `within` and outside `not`: how many, what they span and their middle, in pixels.
        static int CellsIn(bool[] cells, int cw, RectangleF within, RectangleF not, out RectangleF box, out double cx, out double cy)
        {
            int n = 0, l = int.MaxValue, t = int.MaxValue, r = -1, b = -1; long sx = 0, sy = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!cells[i]) continue; int x = i % cw, y = i / cw; if (!within.Contains(x * Cell, y * Cell) || not.Contains(x * Cell, y * Cell)) continue;
                n++; sx += x; sy += y; if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y;
            }
            box = n == 0 ? RectangleF.Empty : RectangleF.FromLTRB(l * Cell, t * Cell, (r + 1) * Cell, (b + 1) * Cell); cx = n == 0 ? 0 : sx * (double)Cell / n; cy = n == 0 ? 0 : sy * (double)Cell / n;
            return n;
        }
        // Finds the app's pointer: the mouse is moved twice by the same amount, and what went along both times, by the
        // same distance, is the pointer. That also tells how far it goes for a given movement, and how big its picture is.
        bool Find(Tracked t, ref Frame cur, int epoch)
        {
            var seen = Rectangle.Empty;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int dx = attempt == 0 || attempt == 2 ? 40 : -40, dy = attempt == 0 || attempt == 3 ? 30 : -30; // other ways when it is against an edge
                int n1, n2; double x1, y1, x2, y2; Rectangle b1, b2;
                // Something moved with the mouse last time but not as one pointer would: it may sit where the app changes its
                // shape (the edge of a toolbar or a text box), or against the edge of the window. The middle of the window is
                // the likeliest place to be clear of both, and the last change shows roughly where it is now.
                if (!seen.IsEmpty)
                {
                    int mx = (int)((t.Area.Width / 2 - (seen.Left + seen.Width / 2)) / 1.3), my = (int)((t.Area.Height / 2 - (seen.Top + seen.Height / 2)) / 1.3);
                    if (Math.Abs(mx) + Math.Abs(my) > 80) { Log.Write("own pointer: moving it toward the middle to look again"); Native.MoveBy(mx, my); bool quiet; cur = Still(t.Area, t.Noisy, 600, epoch, out quiet); }
                    seen = Rectangle.Empty;
                }
                // A first move that is not measured: against an edge the pointer is half off the screen, and nothing shows where it left from.
                Native.MoveBy(dx, dy); cur = Next(t, cur, epoch, out n1, out x1, out y1, out b1); if (n1 < 3) continue;
                Native.MoveBy(dx, dy); cur = Next(t, cur, epoch, out n1, out x1, out y1, out b1);
                Native.MoveBy(dx, dy); cur = Next(t, cur, epoch, out n2, out x2, out y2, out b2);
                if (Program.Verbose) Log.Write("own pointer: probe " + dx + "," + dy + " changed " + n1 + " cells in " + b1 + ", then " + n2 + " in " + b2);
                if (n1 < 3 || n2 < 3) continue;
                seen = b2;
                // Each change spans the pointer where it was and where it went, so the two are the same size, one step apart.
                double vx = x2 - x1, vy = y2 - y1;
                // Not to the pixel: over a board or a map a pointer may jump from tile to tile.
                bool alike = Math.Abs(b1.Width - b2.Width) <= 18 && Math.Abs(b1.Height - b2.Height) <= 18 && Math.Abs(b2.Left - b1.Left - vx) <= 18 && Math.Abs(b2.Top - b1.Top - vy) <= 18;
                if (!alike || vx * dx <= 0 || vy * dy <= 0 || Math.Abs(vx) < 8 || Math.Abs(vy) < 6 || Math.Abs(vx) > 200 || Math.Abs(vy) > 160) { Log.Write("own pointer: what changed went " + (int)vx + "," + (int)vy + " for " + dx + "," + dy + ", not a pointer"); continue; }
                double w = b2.Width - Math.Abs(vx), h = b2.Height - Math.Abs(vy);
                if (w < 3 || h < 3 || w > 200 || h > 200) { Log.Write("own pointer: what moved is " + (int)w + "x" + (int)h + ", not a pointer"); continue; }
                t.W = w; t.H = h; t.Left = vx > 0 ? b2.Right - w : b2.Left; t.Top = vy > 0 ? b2.Bottom - h : b2.Top;
                t.GainX = Math.Max(0.3, Math.Min(4, Math.Abs(vx / dx))); t.GainY = Math.Max(0.3, Math.Min(4, Math.Abs(vy / dy)));
                // It clicks with its top left tip when its picture is lopsided (an arrow), with its middle when it is even (a cross, a ring).
                double fx = (x2 + vx / 2 - t.Left) / w, fy = (y2 + vy / 2 - t.Top) / h; t.Even = Math.Abs(fx - 0.5) < 0.12 && Math.Abs(fy - 0.5) < 0.12;
                Log.Write("own pointer: found at " + (int)t.HotX + "," + (int)t.HotY + ", " + (int)w + "x" + (int)h + (t.Even ? " (even)" : " (arrow)") + ", goes " + t.GainX.ToString("0.00") + "x " + t.GainY.ToString("0.00") + "x");
                return true;
            }
            return false;
        }
        // Steers the app's own pointer onto p (screen pixels). Null when it is there; otherwise why not.
        string Steer(IntPtr win, System.Drawing.Point p, int epoch, out string note)
        {
            // Only the inside of the window is watched: beside its borders, whatever is behind it shows through and may be changing.
            note = null; var inside = Native.Inside(win); if (inside.IsEmpty) return "its window is gone";
            var area = Rectangle.Intersect(inside, System.Windows.Forms.Screen.FromPoint(p).Bounds);
            if (area.Width < 40 || area.Height < 40 || !area.Contains(p)) return "that spot is not on its window";
            Confine(area);
            double tx = p.X - area.Left, ty = p.Y - area.Top; Frame cur; var t = tracked; int moves = 0, lost = 0, stuck = 0, near = 0, since = 0; double best = 1e9;
            // Where it was last time still holds if nobody has touched the mouse since.
            bool known = t != null && t.Win == win && t.Area == area && (DateTime.UtcNow - t.When).TotalSeconds < 30 && Native.LastPhysical < t.When;
            bool still;
            if (known)
            {
                // Something may still be moving from the last step, or the screen may show something else by now, with
                // other things changing by themselves.
                cur = Still(area, t.Noisy, 2500, epoch, out still);
                if (!still) { t.Noisy = Noise(area, epoch, out cur); if (t.Noisy == null) return "too much of the screen is moving to tell its pointer apart"; }
            }
            else
            {
                t = new Tracked { Win = win, Area = area }; t.Noisy = Noise(area, epoch, out cur);
                if (t.Noisy == null) return "too much of the screen is moving to tell its pointer apart";
                cur = Still(area, t.Noisy, 2000, epoch, out still); if (!still) { t.Noisy = Noise(area, epoch, out cur); if (t.Noisy == null) return "too much of the screen is moving to tell its pointer apart"; }
                if (!Find(t, ref cur, epoch)) return "nothing on the screen moved with the mouse the way a pointer would";
            }
            tracked = null;
            for (int i = 0; i < 12; i++)
            {
                Check(epoch); double rx = tx - t.HotX, ry = ty - t.HotY;
                if (Math.Abs(rx) <= 3 && Math.Abs(ry) <= 3) { t.When = DateTime.UtcNow; tracked = t; note = moves + (moves == 1 ? " move" : " moves"); return null; }
                // A pointer that jumps from tile to tile never lands on the exact spot: once it stops getting nearer, the
                // nearest it has been is as near as it goes.
                double err = Math.Max(Math.Abs(rx), Math.Abs(ry)); if (err < best - 1) { best = err; since = 0; } else since++;
                if (since >= 2 && err <= best + 1 && best <= 26) { t.When = DateTime.UtcNow; tracked = t; note = moves + " moves, as near as its pointer goes"; return null; }
                int mx = (int)Math.Round(rx / t.GainX), my = (int)Math.Round(ry / t.GainY); if (mx == 0 && Math.Abs(rx) > 3) mx = Math.Sign(rx); if (my == 0 && Math.Abs(ry) > 3) my = Math.Sign(ry);
                int n; double cx, cy; Rectangle all; bool[] cells; Native.MoveBy(mx, my); moves++; cur = Next(t, cur, epoch, out n, out cx, out cy, out all, out cells);
                // Only what changed along the way it should have gone counts: where it was, where it should be now, and
                // some room around both, since how far it goes is never exact. Something moving elsewhere is not it.
                var was = new RectangleF((float)t.Left, (float)t.Top, (float)t.W, (float)t.H); double ex = mx * t.GainX, ey = my * t.GainY;
                var gate = RectangleF.Union(was, new RectangleF((float)(t.Left + ex), (float)(t.Top + ey), (float)t.W, (float)t.H)); gate.Inflate((float)(Math.Abs(ex) * 0.9 + 40), (float)(Math.Abs(ey) * 0.9 + 40));
                RectangleF boxF; if (n >= 3) n = CellsIn(cells, area.Width / Cell, gate, RectangleF.Empty, out boxF, out cx, out cy); else boxF = RectangleF.Empty;
                var box = Rectangle.Round(boxF);
                if (n < 3)
                {
                    // Nothing changed: the step was too small to show, the pointer only moves in steps (from one tile of a
                    // board to the next), or it is against an edge.
                    bool close = Math.Abs(rx) <= 22 && Math.Abs(ry) <= 22;
                    if ((Math.Abs(rx) <= 6 && Math.Abs(ry) <= 6) || (close && ++near >= 2)) { t.When = DateTime.UtcNow; tracked = t; note = moves + " moves"; return null; }
                    if (!close && ++stuck >= 2) return "its pointer stopped moving before it got there";
                    continue;
                }
                // What changed spans the pointer where it was and where it is now. It was at a known place, so the far
                // side of the change, the way the mouse went, is where it is now.
                double nl = mx > 0 && box.Right > was.Right + 1 ? box.Right - t.W : mx < 0 && box.Left < was.Left - 1 ? box.Left : t.Left;
                double nt = my > 0 && box.Bottom > was.Bottom + 1 ? box.Bottom - t.H : my < 0 && box.Top < was.Top - 1 ? box.Top : t.Top;
                // Gone clear of where it was: what changed over there is its whole picture, which may have a new shape by
                // now (an arrow over buttons, a cross over a map).
                RectangleF now; double sx, sy; double nw = t.W, nh = t.H; bool even = t.Even;
                if (CellsIn(cells, t.Area.Width / Cell, gate, RectangleF.Inflate(was, 4, 4), out now, out sx, out sy) >= 3 && !RectangleF.Inflate(was, 4, 4).IntersectsWith(now) && now.Width >= 3 && now.Height >= 3 && now.Width <= 200 && now.Height <= 200)
                {
                    nl = now.Left; nt = now.Top; nw = now.Width; nh = now.Height; double fx = (sx - now.Left) / nw, fy = (sy - now.Top) / nh; even = Math.Abs(fx - 0.5) < 0.12 && Math.Abs(fy - 0.5) < 0.12;
                }
                double gx = nl - t.Left, gy = nt - t.Top;
                if (Program.Verbose) Log.Write("own pointer: moved the mouse " + mx + "," + my + ", change in " + box + ", pointer went " + (int)gx + "," + (int)gy);
                bool wild = !RectangleF.Inflate(was, 10, 10).IntersectsWith(box) || Math.Abs(gx) > 3 * Math.Abs(ex) + 60 || Math.Abs(gy) > 3 * Math.Abs(ey) + 60 || box.Width > t.W + Math.Abs(gx) + 40 || box.Height > t.H + Math.Abs(gy) + 40;
                if (wild)
                {
                    // Something else changed too, or it was not where it was thought to be: look for it afresh.
                    if (++lost > 2) return "the screen kept changing while its pointer was being steered";
                    Log.Write("own pointer: lost it, looking again"); cur = Still(area, t.Noisy, 2000, epoch, out still); t.Noisy = Noise(area, epoch, out cur); if (t.Noisy == null || !Find(t, ref cur, epoch)) return "its pointer could not be found again";
                    best = 1e9; since = 0;
                    continue;
                }
                if (Math.Abs(mx) >= 10 && Math.Abs(gx) > 2) t.GainX = (t.GainX + Math.Max(0.3, Math.Min(4, Math.Abs(gx / mx)))) / 2;
                if (Math.Abs(my) >= 10 && Math.Abs(gy) > 2) t.GainY = (t.GainY + Math.Max(0.3, Math.Min(4, Math.Abs(gy / my)))) / 2;
                t.Left = nl; t.Top = nt; t.W = nw; t.H = nh; t.Even = even;
            }
            return "its pointer would not settle on the spot";
        }
        // Puts the pointer on p for a step. An app that hides the real pointer over itself is taken to draw its own, and
        // that one is steered there instead. Returns words for the step's result when it was, else "".
        string PointAt(System.Drawing.Point p, int epoch)
        {
            IntPtr w = WinAt(p); bool own = OwnPointers && w != IntPtr.Zero && Native.ProcName(w) != Native.Me;
            if (own && drawsPointer.Contains(w))
            {
                string n, why = Steer(w, p, epoch, out n);
                if (why != null) throw new StepException("This app draws its own pointer and ignores where the real one is. Apex steers that pointer by watching the screen, and this time could not: " + why + ". Try the step again, or zoom in on its pointer, nudge it onto the spot and click with here:true, or use the app's keyboard shortcuts.");
                ClearUnderPointer(epoch); return " (this app draws its own pointer, which Apex steered there in " + n + ")";
            }
            Native.Move(p.X, p.Y); Pause(20, epoch);
            if (!own || Native.PointerShown()) return "";
            Pause(70, epoch); if (Native.PointerShown() || !Native.SameWindow(Native.GetForegroundWindow(), w)) return ""; // some apps take a moment to show it
            string note, fail = Steer(w, p, epoch, out note);
            if (fail != null) { Unconfine(); Native.Move(p.X, p.Y); Log.Write("own pointer: hidden over " + Native.ProcName(w) + ", but " + fail + "; left to the real pointer"); return ""; }
            drawsPointer.Add(w); Log.Write("own pointer: " + Native.ProcName(w) + " draws its own"); ClearUnderPointer(epoch);
            return " (this app draws its own pointer, which Apex steered there in " + note + ")";
        }
        // A press lands on whatever window is under the real pointer. Over an app that draws its own pointer the real one
        // is hidden, somewhere else on that window than the spot aimed at, and Apex's bar may be lying right there.
        void ClearUnderPointer(int epoch)
        {
            Native.POINT c; Native.GetCursorPos(out c); int moved = RoomMoves; Room(new System.Drawing.Point(c.X, c.Y)); if (RoomMoves != moved) Pause(60, epoch);
        }
        // The window whose own pointer the mouse is driving now, if it draws one: known from an earlier step, or hiding the
        // real pointer while it is in front.
        IntPtr OwnPointerWindow()
        {
            if (!OwnPointers) return IntPtr.Zero; IntPtr w = Target(); if (w == IntPtr.Zero || Native.ProcName(w) == Native.Me) return IntPtr.Zero;
            if (drawsPointer.Contains(w)) return w;
            return !Native.PointerShown() && Native.SameWindow(Native.GetForegroundWindow(), w) ? w : IntPtr.Zero;
        }
        // Keeps the real pointer on an own-pointer window for the rest of the step, so a press cannot land in another app.
        bool KeepOn(IntPtr w)
        {
            var inside = Native.Inside(w); if (inside.IsEmpty) return false;
            var area = Rectangle.Intersect(inside, System.Windows.Forms.Screen.FromHandle(w).Bounds); if (area.Width < 40 || area.Height < 40) return false;
            Confine(area); return true;
        }
        // Moves the pointer by dx,dy screen pixels from wherever it is, without looking for it. The real pointer goes exactly
        // that far. An app's own pointer goes as far as the app decides, so the caller looks at the screen to see.
        string Nudge(double dx, double dy, int epoch)
        {
            IntPtr w = OwnPointerWindow();
            if (w != IntPtr.Zero && KeepOn(w))
            {
                var t = tracked; bool known = t != null && t.Win == w; double gx = known ? t.GainX : 1, gy = known ? t.GainY : 1;
                int mx = (int)Math.Round(dx / gx), my = (int)Math.Round(dy / gy); if (mx == 0 && dx != 0) mx = Math.Sign(dx); if (my == 0 && dy != 0) my = Math.Sign(dy);
                Native.MoveBy(mx, my);
                if (known) { t.Left += dx; t.Top += dy; }
                Log.Write("own pointer: nudged the mouse " + mx + "," + my + " for " + (int)dx + "," + (int)dy);
                return "moved the mouse; this app draws its own pointer and decides how far that goes, so check where it is in the picture before pressing";
            }
            Native.POINT c; Native.GetCursorPos(out c); Native.Move(c.X + (int)Math.Round(dx), c.Y + (int)Math.Round(dy)); Pause(20, epoch);
            return "moved the pointer";
        }
        // Where the real pointer is, for a press that does not move it. Over an own-pointer window it is first kept on that window.
        System.Drawing.Point Here()
        {
            IntPtr w = OwnPointerWindow(); if (w != IntPtr.Zero && KeepOn(w)) { drawsPointer.Add(w); ClearUnderPointer(Epoch); }
            Native.POINT c; Native.GetCursorPos(out c); return new System.Drawing.Point(c.X, c.Y);
        }
        // A mouse button pressed and let go. An app that reads the mouse itself looks at it only so often, so for those it is held a moment.
        void Press(bool right, int times, System.Drawing.Point p, int epoch)
        {
            bool held = drawsPointer.Contains(WinAt(p));
            for (int i = 0; i < times; i++) { Native.Button(right, false); if (held) Pause(60, epoch); Native.Button(right, true); if (held) Pause(60, epoch); }
        }
        // Tests: point at a spot and click it, as a click step would. Says how the pointer got there.
        public string TestPoint(System.Drawing.Point p) { int e = Epoch; try { string how = PointAt(p, e); Press(false, 1, p, e); return how.Length == 0 ? "the real pointer" : how.Trim(); } finally { Unconfine(); } }
    }
}
