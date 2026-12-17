using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

namespace Apex
{
    partial class Desktop
    {
        // Plays 2048 in the agent window by itself: read the board, search for the best move, press it, until a 2048 tile
        // shows up (or keep_going: until the game is over), the move limit, or Stop.
        string Play2048(Dictionary<string, object> s, int epoch)
        {
            IntPtr w = Target(); int limit = Math.Max(1, Math.Min(20000, Json.Int(s, "moves", 5000))); bool keep = Json.Bool(s, "keep_going");
            Game2048.Forget(); Game2048.Board bd = null; int moves = 0, stuck = 0; var sw = Stopwatch.StartNew();
            int[,] v = ReadBoard(w, ref bd, epoch);
            if (v == null) return "Couldn't find a 2048 board in the window: it needs the whole 4 by 4 grid in view. Scroll it into view, or use screenshot to check.";
            Log.Write("2048: board at " + bd.Area + ", " + Game2048.Show(v));
            IntPtr page = Native.PageAt(w); if (!Native.Postable(page)) page = IntPtr.Zero;
            var first = Quick(w); System.Drawing.Color[] before = first != null ? Game2048.Samples(first, bd) : new System.Drawing.Color[16];
            string end = "stopped at the move limit";
            while (true)
            {
                if (!keep && Game2048.MaxTile(v) >= 2048) { end = "won: a 2048 tile is on the board"; break; }
                if (moves >= limit) break;
                int d = Game2048.Best(Game2048.Pack(v));
                if (d < 0) { end = "the game is over: no move changes the board"; break; }
                // Straight to the page where keys can be posted (Chromium browsers); otherwise the usual key step.
                if (page != IntPtr.Zero && Background) Native.PostKey(page, new ushort[] { 0x26, 0x28, 0x25, 0x27 }[d]);
                else { var k = Json.D("do", "key", "keys", Game2048.Keys[d]); if (!Background || Bg("key", k, epoch) == null) { if (Background) Borrow(() => Act("key", k, epoch), epoch); else Act("key", k, epoch); } }
                moves++;
                if (moves % 25 == 0 && Doing != null) Doing("Playing 2048: move " + moves + ", best tile " + Game2048.MaxTile(v));
                // Wait for the board to change and settle: one quick picture after another, read once two in a row
                // agree and differ from the board before the move.
                int[,] next = null; var t = Stopwatch.StartNew(); System.Drawing.Color[] last = null;
                ulong moved = Game2048.Move(Game2048.Pack(v), d);
                while (t.ElapsedMilliseconds < 1500)
                {
                    Check(epoch); var pic = Quick(w); if (pic == null) break;
                    var now = Game2048.Samples(pic, bd);
                    // Quick way: the picture already shows the board the move makes, plus its new tile.
                    var known = Game2048.ReadKnown(pic, bd);
                    if (known != null && Game2048.Follows(known, moved)) { next = known; before = now; break; }
                    if (last != null && Game2048.Same(now, last) && !Game2048.Same(now, before))
                    {
                        var r = Game2048.Read(pic, bd, Log.Write);
                        if (r != null && Game2048.Pack(r) != Game2048.Pack(v)) { next = r; before = now; break; }
                    }
                    last = now; Thread.Sleep(15);
                }
                if (next == null) { next = ReadBoard(w, ref bd, epoch); if (next != null) { var p2 = Quick(w); if (p2 != null) before = Game2048.Samples(p2, bd); } }
                if (next == null || Game2048.Pack(next) == Game2048.Pack(v))
                {
                    if (++stuck >= 4) { end = "stopped: the board stopped changing after a key press (the page may need a click, or a message covers it)"; break; }
                    continue;
                }
                stuck = 0; v = next;
                if (moves % 50 == 0) Log.Write("2048: move " + moves + " " + Game2048.Show(v));
            }
            Log.Write("2048: " + end + " after " + moves + " moves, " + sw.ElapsedMilliseconds + " ms. " + Game2048.Show(v));
            return "Played " + moves + " moves in " + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s: " + end + ". Best tile " + Game2048.MaxTile(v) +
                   ". Board, top row first: " + Game2048.Show(v) + ". The score is on the page.";
        }
        // The window's picture, into one bitmap used again and again (a move needs several).
        Bitmap quick;
        Bitmap Quick(IntPtr w)
        {
            Native.RECT r; if (!Native.GetWindowRect(w, out r) || r.R - r.L < 20 || r.B - r.T < 20 || Native.Minimized(w)) return null;
            if (quick == null || quick.Width != r.R - r.L || quick.Height != r.B - r.T) { if (quick != null) quick.Dispose(); quick = new Bitmap(r.R - r.L, r.B - r.T); }
            using (var g = Graphics.FromImage(quick)) { IntPtr dc = g.GetHdc(); try { Native.PrintWindow(w, dc, 2); } finally { g.ReleaseHdc(dc); } }
            return quick;
        }
        // A picture of the board, read once two pictures a moment apart agree (tiles slide and pop for a moment after a move).
        int[,] ReadBoard(IntPtr w, ref Game2048.Board bd, int epoch)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                System.Drawing.Point o;
                using (var a = WindowShot(w, out o))
                {
                    if (a == null) return null;
                    if (bd == null || bd.Area.Right >= a.Width || bd.Area.Bottom >= a.Height) { bd = Game2048.Find(a); if (bd == null) { try { a.Save(Path.Combine(Log.Dir, "2048-not-found.png")); } catch { } return null; } }
                    var first = Game2048.Samples(a, bd);
                    Pause(45, epoch);
                    using (var b = WindowShot(w, out o))
                    {
                        if (b == null) return null;
                        if (!Game2048.Same(first, Game2048.Samples(b, bd))) continue;
                        var v = Game2048.Read(b, bd, Log.Write);
                        if (v != null) return v;
                    }
                }
                if (tries == 6) bd = null; // look for the board again: the page may have moved
            }
            return null;
        }
    }
}
