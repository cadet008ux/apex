using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Apex
{
    // Borrows the clipboard to place text in one go, then puts back what was there.
    class Borrowed : IDisposable
    {
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern int CountClipboardFormats();
        static readonly string[] Keep = { DataFormats.UnicodeText, DataFormats.Html, DataFormats.Rtf, DataFormats.FileDrop, DataFormats.Bitmap, DataFormats.CommaSeparatedValue };
        DataObject old; uint mark;

        static void Sta(Action a)
        {
            Exception err = null; var t = new Thread(delegate() { try { a(); } catch (Exception e) { err = e; } });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); if (!t.Join(3000)) throw new TimeoutException("clipboard busy"); if (err != null) throw err;
        }
        // Keeps these copies out of clipboard history (Win+V) and cloud sync.
        static void Quiet(DataObject d)
        {
            d.SetData("ExcludeClipboardContentFromMonitorProcessing", false, new MemoryStream(new byte[4]));
            d.SetData("CanIncludeInClipboardHistory", false, new MemoryStream(new byte[4]));
            d.SetData("CanUploadToCloudClipboard", false, new MemoryStream(new byte[4]));
        }

        // Null when the clipboard is busy or holds something that couldn't be put back.
        public static Borrowed Put(string text)
        {
            var b = new Borrowed();
            try
            {
                Sta(delegate
                {
                    if (CountClipboardFormats() > 0)
                    {
                        var have = Clipboard.GetDataObject(); var keep = new DataObject(); int n = 0;
                        foreach (string f in Keep) { if (have == null || !have.GetDataPresent(f, false)) continue; object v = have.GetData(f, false); if (v != null) { keep.SetData(f, v); n++; } }
                        if (n == 0) throw new InvalidOperationException("clipboard content can't be preserved");
                        Quiet(keep); b.old = keep;
                    }
                    var d = new DataObject(); d.SetData(DataFormats.UnicodeText, text.Replace("\n", "\r\n")); Quiet(d);
                    Clipboard.SetDataObject(d, true, 8, 40); b.mark = GetClipboardSequenceNumber();
                });
                return b;
            }
            catch (Exception e) { Log.Write("clipboard: " + e.Message); return null; }
        }
        public void Dispose()
        {
            try { Sta(delegate { if (GetClipboardSequenceNumber() != mark) return; if (old == null) Clipboard.Clear(); else Clipboard.SetDataObject(old, true, 8, 40); }); } // leave it if the user copied something meanwhile
            catch (Exception e) { Log.Write("clipboard restore: " + e.Message); }
        }
    }
}
