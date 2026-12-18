using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Apex
{
    // One thing drawn on the screen for the user: a box, circle, arrow or highlight around a control, or a small number on it.
    // Box is in screen pixels.
    class GuideMark { public System.Drawing.Rectangle Box; public string Kind = "box", Label = ""; public int Step; }

    // A see-through window over one screen that the marks are drawn on. Clicks pass through it, it never takes focus,
    // and it is left out of the AI's screenshots, like the bar.
    class Guide
    {
        readonly Window win; readonly Canvas canvas = new Canvas(); IntPtr h; readonly DispatcherTimer timer = new DispatcherTimer();
        readonly List<GuideMark> marks = new List<GuideMark>(); System.Drawing.Rectangle screen;
        static readonly Brush Red = Frozen("#E5232F"), Ink = Frozen("#F20B0B0D"), White = Frozen("#FFFFFF"), Wash = Frozen("#47E5232F");
        static Brush Frozen(string c) { var b = (Brush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
        public static bool Capturable; // --showmarks: screen recorders (and the AI's screenshots) see the marks, for demo videos
        // For numbers: a picture of the screen taken before they are drawn, and the window they belong to (screen pixels).
        // A number goes beside its control only where the picture is blank, so it never covers the words next to a link,
        // and never outside the window.
        System.Drawing.Bitmap under; System.Drawing.Rectangle within;
        public void Show(List<GuideMark> more, bool add, int ms, System.Drawing.Bitmap picture, System.Drawing.Rectangle window)
        {
            if (under != null) under.Dispose(); under = picture; within = window; Show(more, add, ms);
        }
        bool Inside(Rect t, double k)
        {
            if (within.IsEmpty) return true;
            double x = screen.Left + t.X * k, y = screen.Top + t.Y * k;
            return x >= within.Left - 1 && y >= within.Top - 1 && x + t.Width * k <= within.Right + 1 && y + t.Height * k <= within.Bottom + 1;
        }
        // Nearly one flat colour: nothing is written or drawn there.
        bool Blank(Rect t, double k)
        {
            if (under == null) return true;
            int x0 = (int)(t.X * k) + 1, y0 = (int)(t.Y * k) + 1, x1 = (int)(t.Right * k) - 1, y1 = (int)(t.Bottom * k) - 1;
            if (x0 < 0 || y0 < 0 || x1 >= under.Width || y1 >= under.Height || x1 <= x0 || y1 <= y0) return false;
            var first = under.GetPixel(x0, y0); int odd = 0, all = 0;
            for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2)
            {
                var c = under.GetPixel(x, y); all++;
                if (Math.Abs(c.R - first.R) + Math.Abs(c.G - first.G) + Math.Abs(c.B - first.B) > 36) odd++;
            }
            return odd * 25 <= all; // up to 4% may differ: a hairline border or a stray dot
        }
        public bool Showing { get { return marks.Count > 0; } }
        public int Count { get { return marks.Count; } }

        public Guide()
        {
            win = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, Content = canvas, Left = -9000, Width = 10, Height = 10, IsHitTestVisible = false };
            timer.Tick += delegate { Hide(); };
        }

        // add: keep what is already drawn (on the same screen). ms: how long it stays.
        public void Show(List<GuideMark> more, bool add, int ms)
        {
            if (more == null || more.Count == 0) return;
            var scr = System.Windows.Forms.Screen.FromRectangle(more[0].Box).Bounds;
            if (!add || scr != screen) marks.Clear();
            screen = scr; marks.AddRange(more);
            win.Show();
            if (h == IntPtr.Zero)
            {
                h = new WindowInteropHelper(win).Handle; int s = Native.GetWindowLong(h, -20);
                Native.SetWindowLong(h, -20, s | 0x08000000 | 0x20 | 0x80); // no focus, clicks pass through, not in alt+tab
                if (!Capturable) Native.SetWindowDisplayAffinity(h, 0x11);
            }
            Native.SetWindowPos(h, new IntPtr(-1), scr.Left, scr.Top, scr.Width, scr.Height, 0x10);
            Draw(); timer.Stop(); timer.Interval = TimeSpan.FromMilliseconds(ms); timer.Start();
        }
        public void Hide() { timer.Stop(); if (under != null) { under.Dispose(); under = null; } if (marks.Count == 0 && !win.IsVisible) return; marks.Clear(); canvas.Children.Clear(); win.Hide(); }

        double Scale() { var src = PresentationSource.FromVisual(win); return src != null ? src.CompositionTarget.TransformToDevice.M11 : 1; }

        void Draw()
        {
            canvas.Children.Clear(); double k = Scale(); double W = screen.Width / k, H = screen.Height / k;
            canvas.Width = W; canvas.Height = H;
            // Everything below is in the window's own units, from the screen's top left corner.
            Func<GuideMark, Rect> where = m => new Rect((m.Box.Left - screen.Left) / k, (m.Box.Top - screen.Top) / k, Math.Max(2, m.Box.Width / k), Math.Max(2, m.Box.Height / k));
            var busy = marks.Select(where).ToList(); // labels and numbers keep off the things marked, and off each other
            var tags = new List<KeyValuePair<GuideMark, Rect>>(); var arrows = new Dictionary<GuideMark, Point>(); var shafts = new Dictionary<GuideMark, Rect>();
            foreach (var m in marks.Where(x => x.Kind == "number"))
            {
                // Beside the control when there is room (to its left, else just above it), so its own text stays readable.
                var r = where(m); string n = m.Step.ToString(); double bw = n.Length * 7.5 + 9, bh = r.Height < 15 ? Math.Max(11, Math.Floor(r.Height)) : 15; // rows of a tight list: no taller than the row
                double midY = r.Height < 44 ? r.Y + (r.Height - bh) / 2 : r.Y;
                var tries = new[] { new Rect(r.X - bw - 1, midY, bw, bh), new Rect(r.X, r.Y - bh - 1, bw, bh), new Rect(r.Right + 1, midY, bw, bh), new Rect(r.X, r.Y, bw, bh) };
                var at = tries[3];
                // A one-line control with no blank spot beside it (a link in a sentence) gets its number on its top edge, so its own words stay readable.
                if (under != null && r.Height < 30) at = new Rect(r.X, Math.Max(0, r.Y - bh * 0.55), bw, bh);
                foreach (var t in tries.Take(3)) if (t.X >= 0 && t.Y >= 0 && t.Right <= W && Inside(t, k) && !busy.Any(b => b != r && b.IntersectsWith(Rect.Inflate(t, -0.6, -0.6))) && Blank(t, k)) { at = t; break; } // touching is fine
                busy.Add(at); Badge(n, at.X, at.Y, false, bh);
            }
            foreach (var m in marks)
            {
                if (m.Kind == "number") continue;
                var r = where(m);
                var around = new Rect(r.X - 5, r.Y - 5, r.Width + 10, r.Height + 10); Point tagAt;
                if (m.Kind == "circle")
                {
                    // An ellipse that clears the corners of the box.
                    double ew = Math.Max(44, r.Width * 1.42 + 12), eh = Math.Max(44, r.Height * 1.42 + 12);
                    around = new Rect(r.X + r.Width / 2 - ew / 2, r.Y + r.Height / 2 - eh / 2, ew, eh);
                    Put(new Ellipse { Width = ew, Height = eh, Stroke = Red, StrokeThickness = 3.5 }, around.X, around.Y);
                    tagAt = new Point(around.X + ew / 2, around.Bottom + 4);
                }
                else if (m.Kind == "highlight")
                {
                    Put(new Rectangle { Width = around.Width, Height = around.Height, Fill = Wash, Stroke = Red, StrokeThickness = 1.5, RadiusX = 5, RadiusY = 5 }, around.X, around.Y);
                    tagAt = new Point(around.X + around.Width / 2, around.Bottom + 4);
                }
                else if (m.Kind == "arrow")
                {
                    // From whichever side has the most room, pointing at the nearest edge of the box.
                    double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2; const double len = 96;
                    bool fromLeft = cx > W / 2, fromTop = cy > H / 2;
                    double dx = fromLeft ? -1 : 1, dy = fromTop ? -1 : 1;
                    var tip = new Point(cx + dx * (r.Width / 2 + 7), cy + dy * (r.Height / 2 + 7));
                    var tail = new Point(tip.X + dx * len * 0.72, tip.Y + dy * len * 0.72);
                    Arrow(tail, tip);
                    Put(new Rectangle { Width = around.Width, Height = around.Height, Stroke = Red, StrokeThickness = 2, RadiusX = 6, RadiusY = 6, StrokeDashArray = new DoubleCollection { 3, 2 } }, around.X, around.Y);
                    tagAt = new Point(tail.X, fromTop ? tail.Y - 30 : tail.Y + 4); arrows[m] = tagAt;
                    shafts[m] = new Rect(tip, tail); busy.Add(shafts[m]);
                }
                else
                {
                    Put(new Rectangle { Width = around.Width, Height = around.Height, Stroke = Red, StrokeThickness = 3, RadiusX = 8, RadiusY = 8 }, around.X, around.Y);
                    tagAt = new Point(around.X + around.Width / 2, around.Bottom + 4);
                }
                busy.Add(around);
                if (m.Step > 0) { Badge(m.Step.ToString(), around.X - 13, around.Y - 13, true); busy.Add(new Rect(around.X - 13, around.Y - 13, 26, 26)); }
                if (m.Label.Length > 0) tags.Add(new KeyValuePair<GuideMark, Rect>(m, around));
            }
            // Labels go on last, each in the first free place beside its mark.
            foreach (var kv in tags) { Point at; bool fixedAt = arrows.TryGetValue(kv.Key, out at); Rect shaft; shafts.TryGetValue(kv.Key, out shaft); Tag(kv.Key.Label, kv.Value, fixedAt ? at : (Point?)null, shaft, busy, W, H); }
        }
        void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); canvas.Children.Add(e); }
        // A step number in a red disc (big), or a control's number in a small dark tag.
        void Badge(string n, double x, double y, bool big, double h = 15)
        {
            var t = new TextBlock { Text = n, Foreground = White, FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = big ? 14 : 11.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = big ? new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = Red, BorderBrush = White, BorderThickness = new Thickness(1.5), Child = t }
                        : new Border { Width = n.Length * 7.5 + 9, Height = h, CornerRadius = new CornerRadius(4), Background = Ink, BorderBrush = Red, BorderThickness = new Thickness(1.2), Child = t };
            if (!big) { t.FontSize = h < 14 ? 9.5 : 10.5; t.Margin = new Thickness(0, -1, 0, 0); }
            Put(b, x, y);
        }
        // at: where the label must go (an arrow's tail). Otherwise below the mark, then above, right or left of it: the first place
        // that is on the screen and covers nothing else that is marked.
        void Tag(string label, Rect around, Point? at, Rect shaft, List<Rect> busy, double W, double H)
        {
            var t = new TextBlock { Text = label.Length > 60 ? label.Substring(0, 60) + "…" : label, Foreground = White, FontFamily = new FontFamily("Segoe UI"), FontSize = 14, FontWeight = FontWeights.SemiBold };
            var b = new Border { Background = Red, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 4), Child = t };
            b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double w = b.DesiredSize.Width, hh = b.DesiredSize.Height;
            double cx = around.X + around.Width / 2 - w / 2, cy = around.Y + around.Height / 2 - hh / 2;
            var tries = new List<Rect>();
            if (at != null) tries.Add(new Rect(at.Value.X - w / 2, at.Value.Y, w, hh));
            tries.Add(new Rect(cx, around.Bottom + 4, w, hh)); tries.Add(new Rect(cx, around.Y - hh - 4, w, hh));
            tries.Add(new Rect(around.Right + 6, cy, w, hh)); tries.Add(new Rect(around.X - w - 6, cy, w, hh));
            tries.Add(new Rect(around.X, around.Bottom + 4, w, hh)); tries.Add(new Rect(around.Right - w, around.Y - hh - 4, w, hh));
            Func<Rect, Rect> onScreen = r => new Rect(Math.Max(2, Math.Min(W - w - 2, r.X)), Math.Max(2, Math.Min(H - hh - 2, r.Y)), w, hh);
            var pick = onScreen(tries[0]);
            foreach (var r0 in tries) { var r = onScreen(r0); if (r != r0 && at == null) continue; if (!busy.Any(x => x != around && x != shaft && x.IntersectsWith(r)) && !around.IntersectsWith(r)) { pick = r; break; } }
            busy.Add(pick); Put(b, pick.X, pick.Y);
        }
        void Arrow(Point from, Point to)
        {
            var d = to - from; d.Normalize(); var n = new Vector(-d.Y, d.X); var neck = to - d * 17;
            Put(new Line { X1 = from.X, Y1 = from.Y, X2 = neck.X, Y2 = neck.Y, Stroke = White, StrokeThickness = 8, StrokeStartLineCap = PenLineCap.Round }, 0, 0);
            Put(new Line { X1 = from.X, Y1 = from.Y, X2 = neck.X, Y2 = neck.Y, Stroke = Red, StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round }, 0, 0);
            Put(new Polygon { Points = new PointCollection { to, neck + n * 11, neck - n * 11 }, Fill = Red, Stroke = White, StrokeThickness = 1.5 }, 0, 0);
        }

        // Tests: the drawing as a PNG on a dark grey background (a screen capture can't show it: it is left out of captures).
        public void Snap(string file, System.Drawing.Rectangle part)
        {
            double k = Scale(); canvas.UpdateLayout();
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(screen.Width, screen.Height, 96 * k, 96 * k, PixelFormats.Pbgra32);
            var back = new DrawingVisual(); using (var c = back.RenderOpen()) c.DrawRectangle(Frozen("#30303A"), null, new Rect(0, 0, screen.Width / k, screen.Height / k));
            bmp.Render(back); bmp.Render(canvas);
            var crop = System.Drawing.Rectangle.Intersect(new System.Drawing.Rectangle(part.Left - screen.Left, part.Top - screen.Top, part.Width, part.Height), new System.Drawing.Rectangle(0, 0, screen.Width, screen.Height));
            System.Windows.Media.Imaging.BitmapSource src = bmp; if (crop.Width > 0 && crop.Height > 0) src = new System.Windows.Media.Imaging.CroppedBitmap(bmp, new Int32Rect(crop.X, crop.Y, crop.Width, crop.Height));
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(src)); using (var f = File.Create(file)) enc.Save(f);
        }
    }
}
