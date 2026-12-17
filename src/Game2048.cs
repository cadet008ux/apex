using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;

namespace Apex
{
    // 2048: reads the board from a picture of the window and picks moves with an expectimax search over a 64-bit board
    // (16 cells of 4 bits, each the power of two). The search and its scoring follow the well-known approach of
    // nneonneo's 2048 AI: precomputed row moves and row scores, chance nodes for the new 2 or 4 tile.
    static class Game2048
    {
        public static readonly string[] Keys = { "up", "down", "left", "right" };

        // ---- the search ----
        static readonly ushort[] rowLeft = new ushort[65536], rowRight = new ushort[65536];
        static readonly ulong[] colUp = new ulong[65536], colDown = new ulong[65536];
        static readonly float[] heur = new float[65536];
        static bool built;
        static void Build()
        {
            if (built) return;
            for (int row = 0; row < 65536; row++)
            {
                int[] line = { row & 0xf, (row >> 4) & 0xf, (row >> 8) & 0xf, (row >> 12) & 0xf };
                // Scoring: empty cells, possible merges, rows in order, and big tiles cost a little (so they get merged).
                double sum = 0; int empty = 0, merges = 0, prev = 0, counter = 0;
                for (int i = 0; i < 4; i++)
                {
                    int r = line[i]; sum += Math.Pow(r, 3.5);
                    if (r == 0) empty++;
                    else { if (prev == r) counter++; else if (counter > 0) { merges += 1 + counter; counter = 0; } prev = r; }
                }
                if (counter > 0) merges += 1 + counter;
                double ml = 0, mr = 0;
                for (int i = 1; i < 4; i++)
                    if (line[i - 1] > line[i]) ml += Math.Pow(line[i - 1], 4) - Math.Pow(line[i], 4);
                    else mr += Math.Pow(line[i], 4) - Math.Pow(line[i - 1], 4);
                heur[row] = (float)(200000 + 270.0 * empty + 700.0 * merges - 47.0 * Math.Min(ml, mr) - 11.0 * sum);

                // Sliding the row to the left.
                for (int i = 0; i < 3; i++)
                {
                    int j; for (j = i + 1; j < 4; j++) if (line[j] != 0) break;
                    if (j == 4) break;
                    if (line[i] == 0) { line[i] = line[j]; line[j] = 0; i--; }
                    else if (line[i] == line[j]) { if (line[i] != 0xf) line[i]++; line[j] = 0; }
                }
                int result = line[0] | (line[1] << 4) | (line[2] << 8) | (line[3] << 12);
                int rev = Reverse(row), revResult = Reverse(result);
                rowLeft[row] = (ushort)(row ^ result); rowRight[rev] = (ushort)(rev ^ revResult);
                colUp[row] = Unpack(row) ^ Unpack(result); colDown[rev] = Unpack(rev) ^ Unpack(revResult);
            }
            built = true;
        }
        static int Reverse(int r) { return ((r >> 12) & 0xf) | ((r >> 4) & 0xf0) | ((r << 4) & 0xf00) | ((r << 12) & 0xf000); }
        static ulong Unpack(int row) { ulong t = (ulong)row; return (t | (t << 12) | (t << 24) | (t << 36)) & 0x000F000F000F000FUL; }
        static ulong Transpose(ulong x)
        {
            ulong a1 = x & 0xF0F00F0FF0F00F0FUL, a2 = x & 0x0000F0F00000F0F0UL, a3 = x & 0x0F0F00000F0F0000UL;
            ulong a = a1 | (a2 << 12) | (a3 >> 12);
            ulong b1 = a & 0xFF00FF0000FF00FFUL, b2 = a & 0x00FF00FF00000000UL, b3 = a & 0x00000000FF00FF00UL;
            return b1 | (b2 >> 24) | (b3 << 24);
        }
        // 0 up, 1 down, 2 left, 3 right. Row 0 is the top row, cell 0 of a row is its left end.
        public static ulong Move(ulong b, int dir)
        {
            Build(); ulong r = b;
            if (dir < 2)
            {
                ulong t = Transpose(b); var tab = dir == 0 ? colUp : colDown;
                for (int i = 0; i < 4; i++) r ^= tab[(t >> (16 * i)) & 0xffff] << (4 * i);
            }
            else
            {
                var tab = dir == 2 ? rowLeft : rowRight;
                for (int i = 0; i < 4; i++) r ^= (ulong)tab[(b >> (16 * i)) & 0xffff] << (16 * i);
            }
            return r;
        }
        static float Score(ulong b)
        {
            ulong t = Transpose(b); float s = 0;
            for (int i = 0; i < 4; i++) s += heur[(b >> (16 * i)) & 0xffff] + heur[(t >> (16 * i)) & 0xffff];
            return s;
        }
        static int Empty(ulong b)
        {
            int n = 0; for (int i = 0; i < 16; i++) if (((b >> (4 * i)) & 0xf) == 0) n++;
            return n;
        }
        static int Distinct(ulong b)
        {
            int seen = 0; for (int i = 0; i < 16; i++) seen |= 1 << (int)((b >> (4 * i)) & 0xf);
            seen >>= 1; int n = 0; while (seen != 0) { n += seen & 1; seen >>= 1; }
            return n;
        }

        class Search { public int depth, limit; public Dictionary<ulong, KeyValuePair<int, float>> cache = new Dictionary<ulong, KeyValuePair<int, float>>(); }
        static float MoveNode(Search s, ulong b, float p)
        {
            float best = 0; s.depth++;
            for (int d = 0; d < 4; d++) { ulong n = Move(b, d); if (n != b) best = Math.Max(best, ChanceNode(s, n, p)); }
            s.depth--; return best;
        }
        static float ChanceNode(Search s, ulong b, float p)
        {
            if (p < 0.0001f || s.depth >= s.limit) return Score(b);
            KeyValuePair<int, float> hit;
            if (s.depth < 15 && s.cache.TryGetValue(b, out hit) && hit.Key <= s.depth) return hit.Value;
            int open = Empty(b); if (open == 0) return Score(b);
            p /= open; float res = 0;
            for (int i = 0; i < 16; i++)
            {
                if (((b >> (4 * i)) & 0xf) != 0) continue;
                ulong t = 1UL << (4 * i);
                res += MoveNode(s, b | t, p * 0.9f) * 0.9f + MoveNode(s, b | (t << 1), p * 0.1f) * 0.1f;
            }
            res /= open;
            if (s.depth < 15) s.cache[b] = new KeyValuePair<int, float>(s.depth, res);
            return res;
        }
        // The best move (0 up, 1 down, 2 left, 3 right), or -1 when none moves the board.
        public static int Best(ulong b)
        {
            Build(); int best = -1; float bestScore = 0;
            for (int d = 0; d < 4; d++)
            {
                ulong n = Move(b, d); if (n == b) continue;
                var s = new Search { limit = Math.Min(6, Math.Max(3, Distinct(b) - 2)) };
                float sc = ChanceNode(s, n, 1f) + 1e-6f;
                if (sc > bestScore) { bestScore = sc; best = d; }
            }
            return best;
        }
        public static ulong Pack(int[,] v)
        {
            ulong b = 0;
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++)
            {
                int x = v[r, c], k = 0; while (x > 1) { x >>= 1; k++; }
                b |= (ulong)Math.Min(15, k) << (4 * (4 * r + c));
            }
            return b;
        }
        public static int MaxTile(int[,] v) { int m = 0; foreach (int x in v) m = Math.Max(m, x); return m; }
        public static string Show(int[,] v)
        {
            var l = new List<string>();
            for (int r = 0; r < 4; r++) { var row = new List<string>(); for (int c = 0; c < 4; c++) row.Add(v[r, c] == 0 ? "." : v[r, c].ToString()); l.Add(string.Join(" ", row)); }
            return string.Join(" / ", l);
        }

        // ---- reading the board ----
        // The board is the square whose gaps (the lines between the tiles) are one color running right across it:
        // five such lines each way. Tried for the most common colors of the picture.
        public class Board { public Rectangle Area; public int[] Xs = new int[5], Ys = new int[5]; } // the gap lines' centers
        public static Board Find(Bitmap bmp)
        {
            var px = Pixels(bmp); int w = bmp.Width, h = bmp.Height;
            var count = new Dictionary<int, int>();
            for (int y = 0; y < h; y += 3) for (int x = 0; x < w; x += 3) { int q = Quant(px[y * w + x]); int n; count.TryGetValue(q, out n); count[q] = n + 1; }
            foreach (var kv in count.OrderByDescending(k => k.Value).Take(10))
            {
                int q = kv.Key; int x0, y0, x1, y1;
                // The biggest connected patch of the color (buttons elsewhere on the page may share it).
                if (!Patch(px, w, h, q, out x0, out y0, out x1, out y1) || x1 - x0 < 80 || y1 - y0 < 80) continue;
                // The color may fill the page too (the background): then look for lines within its biggest square block.
                var b = Lines(px, w, q, x0, y0, x1, y1);
                if (b != null) return b;
            }
            return null;
        }
        static Board Lines(int[] px, int w, int q, int x0, int y0, int x1, int y1)
        {
            // Columns where the color runs (nearly) the whole height of the area, then rows the same way, within them.
            var xs = Runs(x => { int n = 0, t = 0; for (int y = y0; y <= y1; y += 2) { t++; if (Quant(px[y * w + x]) == q) n++; } return n >= t * 0.85; }, x0, x1);
            if (xs.Count != 5) return null;
            int bx0 = xs[0], bx1 = xs[4];
            var ys = Runs(y => { int n = 0, t = 0; for (int x = bx0; x <= bx1; x += 2) { t++; if (Quant(px[y * w + x]) == q) n++; } return n >= t * 0.85; }, y0, y1);
            if (ys.Count != 5) return null;
            int cw = (xs[4] - xs[0]) / 4, ch = (ys[4] - ys[0]) / 4;
            if (cw < 20 || ch < 20 || Math.Abs(cw - ch) > Math.Max(cw, ch) / 5) return null;
            for (int i = 1; i < 5; i++) if (Math.Abs(xs[i] - xs[i - 1] - cw) > cw / 6 || Math.Abs(ys[i] - ys[i - 1] - ch) > ch / 6) return null;
            return new Board { Area = Rectangle.FromLTRB(xs[0], ys[0], xs[4], ys[4]), Xs = xs.ToArray(), Ys = ys.ToArray() };
        }
        static bool Patch(int[] px, int w, int h, int q, out int x0, out int y0, out int x1, out int y1)
        {
            const int S = 3; int gw = w / S, gh = h / S; var seen = new bool[gw * gh]; int best = 0;
            x0 = y0 = x1 = y1 = 0; var stack = new Stack<int>();
            for (int i = 0; i < gw * gh; i++)
            {
                if (seen[i] || Quant(px[(i / gw) * S * w + (i % gw) * S]) != q) continue;
                int n = 0, a0 = gw, b0 = gh, a1 = -1, b1 = -1; stack.Push(i); seen[i] = true;
                while (stack.Count > 0)
                {
                    int j = stack.Pop(), gx = j % gw, gy = j / gw; n++;
                    a0 = Math.Min(a0, gx); a1 = Math.Max(a1, gx); b0 = Math.Min(b0, gy); b1 = Math.Max(b1, gy);
                    foreach (int k in new[] { j - 1, j + 1, j - gw, j + gw })
                    {
                        if (k < 0 || k >= gw * gh || seen[k] || (Math.Abs(k % gw - gx) > 1)) continue;
                        if (Quant(px[(k / gw) * S * w + (k % gw) * S]) != q) continue;
                        seen[k] = true; stack.Push(k);
                    }
                }
                if (n > best) { best = n; x0 = a0 * S; y0 = b0 * S; x1 = a1 * S; y1 = b1 * S; }
            }
            return best > 0;
        }
        static List<int> Runs(Func<int, bool> full, int from, int to)
        {
            var mids = new List<int>(); int start = -1;
            for (int i = from; i <= to + 1; i++)
            {
                bool f = i <= to && full(i);
                if (f && start < 0) start = i;
                if (!f && start >= 0) { mids.Add((start + i - 1) / 2); start = -1; }
            }
            return mids;
        }
        static int Quant(int c) { return ((c >> 20) & 0xf) << 8 | ((c >> 12) & 0xf) << 4 | ((c >> 4) & 0xf); }
        static int[] Pixels(Bitmap b)
        {
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var px = new int[b.Width * b.Height];
            for (int y = 0; y < b.Height; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, px, y * b.Width, b.Width);
            b.UnlockBits(d); return px;
        }

        // Each tile color stands for one number: learned by reading the number (OCR) the first time the color shows up.
        // A color with no number on it is an empty cell.
        static readonly List<KeyValuePair<Color, int>> known = new List<KeyValuePair<Color, int>>();
        public static void Forget() { known.Clear(); }
        // The tile's own color: a spot in from its corner, clear of the rounded edge and of the digits.
        public static Color[] Samples(Bitmap bmp, Board bd)
        {
            var s = new Color[16];
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++)
            {
                int l = bd.Xs[c], t = bd.Ys[r], cw = bd.Xs[c + 1] - l, ch = bd.Ys[r + 1] - t;
                int x = l + cw * 18 / 100, y = t + ch * 18 / 100;
                s[r * 4 + c] = x < bmp.Width && y < bmp.Height ? bmp.GetPixel(x, y) : Color.Black;
            }
            return s;
        }
        public static bool Same(Color[] a, Color[] b) { for (int i = 0; i < 16; i++) if (Dist(a[i], b[i]) > 6) return false; return true; }
        // Only colors already learned (no OCR): for pictures taken while tiles may still be moving.
        public static int[,] ReadKnown(Bitmap bmp, Board bd)
        {
            var v = new int[4, 4]; var cols = Samples(bmp, bd);
            for (int i = 0; i < 16; i++)
            {
                int val = -1; foreach (var k in known) if (Dist(k.Key, cols[i]) < 10) { val = k.Value; break; }
                if (val < 0) return null; v[i / 4, i % 4] = val;
            }
            return v;
        }
        // The board after a move is known but for the new tile: one cell empty before now holds a 2 or a 4.
        public static bool Follows(int[,] read, ulong moved)
        {
            ulong b = Pack(read); if (b == moved) return false; int diff = 0;
            for (int i = 0; i < 16; i++)
            {
                ulong x = (b >> (4 * i)) & 0xf, y = (moved >> (4 * i)) & 0xf;
                if (x == y) continue;
                if (y != 0 || (x != 1 && x != 2) || ++diff > 1) return false;
            }
            return diff == 1;
        }
        public static int[,] Read(Bitmap bmp, Board bd, Action<string> log)
        {
            var v = new int[4, 4]; var cols = Samples(bmp, bd);
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++)
            {
                int l = bd.Xs[c], t = bd.Ys[r], cw = bd.Xs[c + 1] - l, ch = bd.Ys[r + 1] - t;
                var col = cols[r * 4 + c];
                int val = -1;
                foreach (var k in known) if (Dist(k.Key, col) < 10) { val = k.Value; break; }
                if (val < 0)
                {
                    string seen; val = Ocr1(bmp, new Rectangle(l + cw / 10, t + ch / 10, cw * 8 / 10, ch * 8 / 10), out seen);
                    if (val < 0) { if (log != null) log("2048: couldn't read the tile at row " + (r + 1) + ", column " + (c + 1) + " (OCR: \"" + seen + "\")"); return null; } // the tile may be moving
                    known.Add(new KeyValuePair<Color, int>(col, val));
                    if (log != null) log("2048: color #" + col.R.ToString("x2") + col.G.ToString("x2") + col.B.ToString("x2") + " is " + (val == 0 ? "empty" : val.ToString()));
                }
                v[r, c] = val;
            }
            return v;
        }
        static int Dist(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); }
        static int Ocr1(Bitmap bmp, Rectangle r, out string text)
        {
            text = "";
            using (var crop = bmp.Clone(r, PixelFormat.Format32bppArgb))
            {
                // A plain cell has one color all over; a tile has its number on it.
                var px = Pixels(crop); var first = Color.FromArgb(px[0]); bool plain = true;
                for (int i = 0; i < px.Length; i += 7) if (Dist(Color.FromArgb(px[i]), first) > 40) { plain = false; break; }
                if (plain) return 0;
                // OCR misses a lone big digit on a colored tile. So: the digits in black on white (anything far from the
                // tile's own color), at ordinary text size, after a printed word, as a line of text.
                int W = crop.Width, H = crop.Height; string all = "";
                // A few tries: how far from the tile color counts as ink, and how big the digits are drawn.
                foreach (int cut in new[] { 90, 60, 130 })
                foreach (int size in new[] { 80, 50, 120 })
                {
                    int v = OcrLine(px, W, H, first, cut, size, out text); all += "[" + text + "]";
                    if (v > 0) return v;
                }
                text = all; return -1;
            }
        }
        static int OcrLine(int[] px, int W, int H, Color bg, int cut, int size, out string text)
        {
            using (var bw = new Bitmap(W, H))
            {
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) bw.SetPixel(x, y, Dist(Color.FromArgb(px[y * W + x]), bg) > cut ? Color.Black : Color.White);
                using (var line = new Bitmap(200 + size * W / H + 40, size + 30))
                {
                    using (var g = Graphics.FromImage(line))
                    using (var f = new Font("Arial", 28, FontStyle.Bold))
                    {
                        g.Clear(Color.White); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        g.DrawString("Tile", f, Brushes.Black, 10, (size + 30) / 2 - 22);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(bw, new Rectangle(110, 15, size * W / H, size));
                    }
                    text = string.Join(" ", Ocr.Read(line).Select(p => p.Text));
                }
            }
            {
                text = text.Replace("Tile", "").Replace("tile", "").Replace(" ", "").Replace("O", "0").Replace("o", "0").Replace("l", "1").Replace("I", "1").Replace("S", "5").Replace("B", "8");
                var m = Regex.Match(text, @"\d+"); int n;
                if (!m.Success || !int.TryParse(m.Value, out n) || n < 2 || (n & (n - 1)) != 0) return -1;
                return n;
            }
        }
    }
}
