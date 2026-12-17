using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Apex
{
    // Text read from a picture of the screen with Windows' own OCR, on this PC. For windows that don't describe their
    // controls (games, canvases, remote desktops, some web pages), so the AI can click words without being sent an image.
    static class Ocr
    {
        public class Phrase { public string Text; public Rectangle Box; }
        static OcrEngine engine; static bool tried; static readonly object g = new object();

        public static bool Available { get { return Engine() != null; } }
        static OcrEngine Engine()
        {
            lock (g)
            {
                if (!tried) { tried = true; try { engine = OcrEngine.TryCreateFromUserProfileLanguages(); } catch (Exception e) { Log.Write("ocr: " + e.Message); } }
                return engine;
            }
        }
        // WinRT calls without the Windows SDK's await helpers: wait for the result.
        static T Wait<T>(IAsyncOperation<T> op, int ms = 5000)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (op.Status == AsyncStatus.Started) { if (sw.ElapsedMilliseconds > ms) { op.Cancel(); throw new TimeoutException("OCR took too long"); } Thread.Sleep(2); }
            if (op.Status != AsyncStatus.Completed) throw new Exception("OCR " + op.Status + (op.ErrorCode != null ? ": " + op.ErrorCode.Message : ""));
            return op.GetResults();
        }

        // Phrases in the picture, with boxes in its pixels. Words on one line are split into phrases where the gap is wide,
        // so separate buttons on one row ("Play again   Settings") stay separate.
        public static List<Phrase> Read(Bitmap b)
        {
            var list = new List<Phrase>(); var eng = Engine(); if (eng == null || b == null) return list;
            // Small text reads much better enlarged: up to 3x, to about 2000 px, within what the engine takes.
            int big = Math.Max(b.Width, b.Height);
            double k = Math.Min((double)OcrEngine.MaxImageDimension / big, Math.Min(3.0, Math.Max(1.0, 2000.0 / big)));
            Bitmap use = b;
            if (Math.Abs(k - 1) > 0.01) { use = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))); using (var gr = Graphics.FromImage(use)) { gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; gr.DrawImage(b, 0, 0, use.Width, use.Height); } }
            try
            {
                var ms = new MemoryStream(); use.Save(ms, ImageFormat.Bmp);
                var s = new InMemoryRandomAccessStream(); var dw = new DataWriter(s); dw.WriteBytes(ms.ToArray()); Wait(dw.StoreAsync()); dw.DetachStream(); s.Seek(0);
                var dec = Wait(BitmapDecoder.CreateAsync(s));
                var sb = Wait(dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied));
                var res = Wait(eng.RecognizeAsync(sb));
                foreach (var line in res.Lines)
                {
                    Phrase cur = null; Rect last = new Rect();
                    foreach (var w in line.Words)
                    {
                        var r = w.BoundingRect; double gap = cur == null ? 0 : r.X - (last.X + last.Width);
                        if (cur == null || gap > Math.Max(r.Height, last.Height) * 0.8) { cur = new Phrase { Text = w.Text, Box = Box(r, k) }; list.Add(cur); }
                        else { cur.Text += " " + w.Text; cur.Box = Rectangle.Union(cur.Box, Box(r, k)); }
                        last = r;
                    }
                }
            }
            finally { if (use != b) use.Dispose(); }
            return list;
        }
        static Rectangle Box(Rect r, double k) { return new Rectangle((int)(r.X / k), (int)(r.Y / k), Math.Max(1, (int)(r.Width / k)), Math.Max(1, (int)(r.Height / k))); }
    }
}
