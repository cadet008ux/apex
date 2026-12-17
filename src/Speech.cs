using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Apex
{
    // Microphone capture. The device is open only while the user is talking.
    class Mic
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct WFX { public ushort tag, ch; public uint rate, bps; public ushort align, bits, cb; }
        [StructLayout(LayoutKind.Sequential)] struct HDR { public IntPtr data; public uint len, rec; public IntPtr user; public uint flags, loops; public IntPtr next, res; }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int dev, ref WFX f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int s);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int s);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int s);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        public Action<double> Level;
        public Action AutoStop;
        public Action<int> Paused;      // the speaker paused: the audio up to here (bytes) is worth transcribing now
        public double Peak;
        public volatile int VoiceEnd;   // bytes of audio up to the end of the last loud stretch
        public const int PauseMs = 300; // a pause this long starts an early transcription
        volatile bool run; volatile bool handsFree; Thread th; MemoryStream pcm; readonly object pg = new object();
        double floor; bool spoke, asked, early; Stopwatch quiet, total;

        public void Start(bool untilSilence)
        {
            Reset(untilSilence);
            var ready = new ManualResetEvent(false); Exception err = null;
            th = new Thread(delegate() { try { Loop(ready); } catch (Exception e) { err = e; ready.Set(); } });
            th.IsBackground = true; th.Start(); ready.WaitOne(3000);
            if (err != null) { run = false; throw err; }
        }
        void Reset(bool untilSilence)
        {
            handsFree = untilSilence; run = true; Peak = 0; lock (pg) pcm = new MemoryStream(); VoiceEnd = 0;
            floor = 0.004; spoke = asked = early = false; quiet = Stopwatch.StartNew(); total = Stopwatch.StartNew();
        }
        public void HandsFree() { handsFree = true; }
        public byte[] Stop() { run = false; if (th != null) th.Join(1500); lock (pg) return pcm.ToArray(); }
        // The first n bytes heard so far.
        public byte[] Upto(int n) { lock (pg) { var b = pcm.ToArray(); if (b.Length <= n) return b; var c = new byte[n]; Array.Copy(b, c, n); return c; } }
        // Tests: audio from a file, fed at the speed it was spoken, through the same checks as the microphone.
        public void StartFake(byte[] audio, bool untilSilence)
        {
            Reset(untilSilence); th = null;
            var t = new Thread(delegate()
            {
                for (int i = 0; run; i += 1600)
                {
                    var buf = new byte[1600]; if (i < audio.Length) Array.Copy(audio, i, buf, 0, Math.Min(1600, audio.Length - i));
                    Feed(buf); Thread.Sleep(50);
                    if (i > audio.Length + 32000 * 8) break;
                }
            });
            t.IsBackground = true; t.Start(); th = t;
        }
        // One buffer of 16 kHz mono audio: kept, measured, and checked for the end of speech.
        void Feed(byte[] buf)
        {
            int len; lock (pg) { pcm.Write(buf, 0, buf.Length); len = (int)pcm.Length; }
            double s = 0; for (int i = 0; i + 1 < buf.Length; i += 2) { double v = BitConverter.ToInt16(buf, i) / 32768.0; s += v * v; }
            double rms = Math.Sqrt(s / Math.Max(1, buf.Length / 2)); if (rms > Peak) Peak = rms;
            if (Level != null) Level(rms);
            if (rms > Math.Max(0.012, floor * 3)) { spoke = true; quiet.Restart(); VoiceEnd = len; early = false; } else floor = floor * 0.95 + rms * 0.05;
            if (spoke && !early && quiet.ElapsedMilliseconds >= PauseMs) { early = true; if (Paused != null) Paused(len); }
            bool done = handsFree && ((spoke && quiet.ElapsedMilliseconds > 1100) || (!spoke && total.ElapsedMilliseconds > 6000));
            if ((done || total.ElapsedMilliseconds > 29000) && !asked) { asked = true; if (AutoStop != null) AutoStop(); }
        }

        void Loop(ManualResetEvent ready)
        {
            var f = new WFX(); f.tag = 1; f.ch = 1; f.rate = 16000; f.bits = 16; f.align = 2; f.bps = 32000;
            IntPtr h; int rc = waveInOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (rc == 2) throw new Exception("No microphone is connected. Plug one in, or type your command.");
            if (rc == 4) throw new Exception("Another app is using the microphone. Close it, or type your command.");
            if (rc != 0) throw new Exception("Windows wouldn't open the microphone (code " + rc + "). Check Settings > Privacy > Microphone, or type your command.");
            int hs = Marshal.SizeOf(typeof(HDR)), n = 8, size = 1600; var hdrs = new IntPtr[n];
            for (int i = 0; i < n; i++)
            {
                var d = new HDR(); d.data = Marshal.AllocHGlobal(size); d.len = (uint)size;
                hdrs[i] = Marshal.AllocHGlobal(hs); Marshal.StructureToPtr(d, hdrs[i], false);
                waveInPrepareHeader(h, hdrs[i], hs); waveInAddBuffer(h, hdrs[i], hs);
            }
            waveInStart(h); ready.Set();
            int next = 0; quiet.Restart(); total.Restart();
            while (run)
            {
                var d = (HDR)Marshal.PtrToStructure(hdrs[next], typeof(HDR));
                if ((d.flags & 1) == 0) { Thread.Sleep(8); continue; }
                var buf = new byte[d.rec]; Marshal.Copy(d.data, buf, 0, buf.Length); Feed(buf);
                waveInAddBuffer(h, hdrs[next], hs); next = (next + 1) % n;
            }
            waveInReset(h);
            foreach (IntPtr p in hdrs) { var d = (HDR)Marshal.PtrToStructure(p, typeof(HDR)); waveInUnprepareHeader(h, p, hs); Marshal.FreeHGlobal(d.data); Marshal.FreeHGlobal(p); }
            waveInClose(h);
        }
    }

    // Local whisper.cpp server on 127.0.0.1. Audio never leaves this PC.
    class Whisper
    {
        int port; string vocab = ""; Process p;
        public bool AnyLanguage; // running the model that understands many languages, and working out which one is spoken
        // anyModel: the full path of the many-language model, to use it instead of the English one.
        public void Start(string root, string anyModel = null)
        {
            End();
            string exe = Path.Combine(root, @"whisper\bin\Release\whisper-server.exe"), model = anyModel ?? Path.Combine(root, @"whisper\" + SpeechSetup.EnFile);
            if (!File.Exists(exe) || !File.Exists(model)) throw new Exception("Speech isn't set up. Use Set up speech in the tray menu, or type.");
            string v = Path.Combine(root, "vocab.txt"); if (File.Exists(v)) vocab = File.ReadAllText(v).Trim();
            port = Program.FreePort(); AnyLanguage = anyModel != null;
            var i = new ProcessStartInfo(exe, "-m \"" + model + "\" --host 127.0.0.1 --port " + port + " -t 6 -nt -bo 1 -nf" + (AnyLanguage ? " -l auto" : ""));
            i.UseShellExecute = false; i.CreateNoWindow = true; i.WorkingDirectory = Path.GetDirectoryName(exe);
            p = Process.Start(i); Native.Tie(p); Log.Write("speech model " + Path.GetFileName(model));
        }
        public void End() { var old = p; p = null; if (old != null) try { if (!old.HasExited) old.Kill(); } catch { } }
        public bool WaitReady(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                try { new System.Net.Sockets.TcpClient("127.0.0.1", port).Close(); return true; }
                catch { if (p.HasExited) return false; Thread.Sleep(150); }
            }
            return false;
        }
        public string Transcribe(byte[] pcm)
        {
            double secs = pcm.Length / 32000.0;
            // Whisper's cost scales with its audio window, so size it to the clip instead of the full 30 s.
            int ctx = Math.Min(1500, Math.Max(400, (int)(secs * 50) + 128));
            string b = "----ff" + Guid.NewGuid().ToString("N"); var ms = new MemoryStream();
            Action<string> w = delegate(string s) { var x = Encoding.UTF8.GetBytes(s); ms.Write(x, 0, x.Length); };
            w("--" + b + "\r\nContent-Disposition: form-data; name=\"response_format\"\r\n\r\njson\r\n");
            w("--" + b + "\r\nContent-Disposition: form-data; name=\"audio_ctx\"\r\n\r\n" + ctx + "\r\n");
            if (vocab.Length > 0) w("--" + b + "\r\nContent-Disposition: form-data; name=\"prompt\"\r\n\r\n" + vocab + "\r\n");
            w("--" + b + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
            var wav = Wav(pcm); ms.Write(wav, 0, wav.Length); w("\r\n--" + b + "--\r\n");
            var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/inference");
            r.Method = "POST"; r.ContentType = "multipart/form-data; boundary=" + b; r.Timeout = 40000; r.Proxy = null; r.ServicePoint.Expect100Continue = false;
            using (var s = r.GetRequestStream()) ms.WriteTo(s);
            using (var resp = r.GetResponse()) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                var d = Json.Parse(sr.ReadToEnd());
                return Regex.Replace(Json.Str(d, "text"), @"\[[^\]]*\]|\([^)]*\)", "").Replace("\n", " ").Trim();
            }
        }
        static byte[] Wav(byte[] pcm)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length); w.Write(pcm); return m.ToArray();
        }
    }
}
