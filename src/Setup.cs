using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Apex
{
    // Downloads over HTTPS into a .part file, checks the SHA-256, then puts the file in place. A bad or cut-off download never lands.
    static class Fetch
    {
        public static void File_(string url, string to, string sha256, Action<long> got, Func<bool> cancel)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)); string part = to + ".part";
            var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Apex/" + Program.Version; r.Timeout = 30000; r.ReadWriteTimeout = 60000;
            string hex;
            using (var resp = r.GetResponse()) using (var s = resp.GetResponseStream()) using (var f = File.Create(part)) using (var h = SHA256.Create())
            {
                var buf = new byte[1 << 16]; int n; long total = 0; var tick = Stopwatch.StartNew();
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    if (cancel != null && cancel()) throw new OperationCanceledException();
                    f.Write(buf, 0, n); h.TransformBlock(buf, 0, n, null, 0); total += n;
                    if (got != null && tick.ElapsedMilliseconds > 250) { got(total); tick.Restart(); }
                }
                h.TransformFinalBlock(new byte[0], 0, 0); hex = BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant();
                if (got != null) got(total);
            }
            if (sha256 != null && hex != sha256.ToLowerInvariant())
            {
                try { File.Delete(part); } catch { }
                throw new Exception("the download of " + Path.GetFileName(to) + " was damaged or changed (its checksum didn't match). Nothing was installed.");
            }
            if (File.Exists(to)) File.Delete(to); File.Move(part, to);
        }
        public static string Text(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "Apex/" + Program.Version; r.Timeout = 20000; r.Accept = "application/vnd.github+json";
            using (var resp = r.GetResponse()) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
        }
        public static string Mb(long b) { return (b / 1048576.0).ToString("0") + " MB"; }
    }

    // Puts whisper.cpp and its English model in Apex's data folder, so speech works without any manual downloads.
    // Both files are pinned by version and checksum: Apex runs whisper-server.exe, so it must be exactly the build tested here.
    static class SpeechSetup
    {
        const string ZipUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip";
        const string ZipSha = "ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b"; const long ZipSize = 9168428;
        const string ModelUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.en-q5_1.bin";
        const string ModelSha = "bfdff4894dcb76bbf647d56263ea2a96645423f1669176f4844a1bf8e478ad30"; const long ModelSize = 190098681;
        public static string Size { get { return Fetch.Mb(ZipSize + ModelSize); } }
        public const string EnFile = "ggml-small.en-q5_1.bin";
        // The same size of model trained on about a hundred languages. Optional: a little less accurate for English.
        public const string AnyFile = "ggml-small-q5_1.bin";
        const string AnyUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin";
        const string AnySha = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb"; const long AnySize = 190085487;
        public static string AnySizeText { get { return Fetch.Mb(AnySize); } }
        // The many-language model's full path, next to apex.exe or in the data folder. Null when it isn't downloaded.
        public static string AnyModel()
        {
            foreach (string root in new[] { AppDomain.CurrentDomain.BaseDirectory, Log.Dir }) { string f = Path.Combine(root, "whisper", AnyFile); if (File.Exists(f)) return f; }
            return null;
        }
        public static string InstallAny(Action<double> progress, Func<bool> cancel)
        {
            string f = Path.Combine(Log.Dir, "whisper", AnyFile); Log.Write("speech setup: many-language model");
            Fetch.File_(AnyUrl, f, AnySha, delegate(long n) { progress(n / (double)AnySize); }, cancel);
            Log.Write("speech setup: many-language model done"); return f;
        }

        // Where the speech files are: next to apex.exe (set up by hand, as before) or in the data folder. Null when neither has them.
        public static string Find()
        {
            foreach (string root in new[] { AppDomain.CurrentDomain.BaseDirectory, Log.Dir })
                if (File.Exists(Path.Combine(root, @"whisper\bin\Release\whisper-server.exe")) && File.Exists(Path.Combine(root, @"whisper\ggml-small.en-q5_1.bin"))) return root;
            return null;
        }

        // Progress is the share done, 0 to 1. Installs into the data folder and returns it.
        public static string Install(Action<double> progress, Func<bool> cancel)
        {
            string root = Log.Dir, w = Path.Combine(root, "whisper"), bin = Path.Combine(w, @"bin\Release"), zip = Path.Combine(w, "whisper-bin-x64.zip");
            double all = ZipSize + ModelSize; Log.Write("speech setup: start");
            string model = Path.Combine(w, "ggml-small.en-q5_1.bin");
            if (!File.Exists(Path.Combine(bin, "whisper-server.exe")))
            {
                Fetch.File_(ZipUrl, zip, ZipSha, delegate(long n) { progress(n / all); }, cancel);
                Directory.CreateDirectory(bin);
                using (var z = ZipFile.OpenRead(zip))
                    foreach (var e in z.Entries)
                    {
                        string name = Path.GetFileName(e.FullName); // flat: only the server and the libraries it loads
                        if (name != "whisper-server.exe" && !name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
                        e.ExtractToFile(Path.Combine(bin, name), true);
                    }
                File.Delete(zip);
            }
            if (!File.Exists(model)) Fetch.File_(ModelUrl, model, ModelSha, delegate(long n) { progress((ZipSize + n) / all); }, cancel);
            Log.Write("speech setup: done"); return root;
        }
    }

    // Checks GitHub for a newer release of Apex, downloads apex.exe and checks it against the release's checksum,
    // then swaps it in on restart or quit. A running exe can be renamed on Windows, so the old one steps aside as apex.exe.old.
    class Updater
    {
        public static readonly string Feed = Environment.GetEnvironmentVariable("APEX_UPDATE_URL") ?? "https://api.github.com/repos/cadet008ux/apex/releases/latest";
        public volatile string Ready;   // the version downloaded and waiting to go in
        string waiting; volatile bool checking;
        static string Me { get { return Assembly.GetEntryAssembly().Location; } }

        // Off for builds run from a source checkout (unless a test feed is set), and where apex.exe's folder can't be written.
        public static string Unavailable()
        {
            string dir = Path.GetDirectoryName(Me);
            if (Environment.GetEnvironmentVariable("APEX_UPDATE_URL") == null && (Directory.Exists(Path.Combine(dir, ".git")) || File.Exists(Path.Combine(dir, "build.ps1")))) return "this is a development build";
            try { string t = Path.Combine(dir, ".apex-write-test"); File.WriteAllText(t, ""); File.Delete(t); }
            catch { return "Apex's folder (" + dir + ") can't be written to. Download the new version from GitHub instead"; }
            return null;
        }

        public static bool Newer(string tag, string mine)
        {
            Func<string, int[]> parts = delegate(string v) { return v.TrimStart('v', 'V').Split('-')[0].Split('.').Select(x => { int n; return int.TryParse(x, out n) ? n : 0; }).Concat(new[] { 0, 0, 0 }).Take(3).ToArray(); };
            int[] a = parts(tag), b = parts(mine);
            for (int i = 0; i < 3; i++) if (a[i] != b[i]) return a[i] > b[i];
            return false;
        }

        // Returns what happened, in a sentence. Ready is set when a newer version is downloaded and checked.
        public string Check()
        {
            if (Ready != null) return "Apex " + Ready + " is ready to install.";
            if (checking) return "Already checking."; checking = true;
            try
            {
                string no = Unavailable(); if (no != null) return "Updates are off: " + no + ".";
                var d = Json.Parse(Fetch.Text(Feed)); string tag = Json.Str(d, "tag_name"), v = tag.TrimStart('v', 'V');
                if (tag.Length == 0 || !Newer(tag, Program.Version)) { Log.Write("update: none (latest " + tag + ")"); return "Apex " + Program.Version + " is the newest version."; }
                Dictionary<string, object> exe = null, sum = null;
                foreach (object o in (Json.Get(d, "assets") as IList ?? new object[0]))
                {
                    var a = o as Dictionary<string, object>; string n = Json.Str(a, "name");
                    if (n == "apex.exe") exe = a; else if (n == "apex.exe.sha256") sum = a;
                }
                if (exe == null) return "Apex " + v + " is out, but its release has no apex.exe yet.";
                // GitHub's own checksum of the upload when it gives one; otherwise the release's .sha256 file.
                string sha = Json.Str(exe, "digest").StartsWith("sha256:") ? Json.Str(exe, "digest").Substring(7) : null;
                if (sha == null && sum != null) sha = Fetch.Text(Json.Str(sum, "browser_download_url")).Trim().Split(' ', '\t')[0];
                if (sha == null || sha.Length != 64) return "Apex " + v + " is out, but it has no checksum, so Apex won't install it. Download it from GitHub instead.";
                string to = Path.Combine(Log.Dir, "update", "apex-" + v + ".exe");
                Log.Write("update: downloading " + tag);
                Fetch.File_(Json.Str(exe, "browser_download_url"), to, sha, null, null);
                waiting = to; Ready = v; Log.Write("update: " + v + " ready");
                return "Apex " + v + " is ready to install.";
            }
            catch (Exception e) { Log.Write("update: " + e.Message); return "Couldn't check for updates: " + e.Message; }
            finally { checking = false; }
        }

        // Puts the new exe in place of the running one. True when done; the new version runs at the next start.
        public bool Swap()
        {
            if (waiting == null || !File.Exists(waiting)) return false;
            string me = Me, old = me + ".old";
            try
            {
                if (File.Exists(old)) File.Delete(old);
                File.Move(me, old);
                try { File.Copy(waiting, me); } catch { File.Move(old, me); throw; }
                File.Delete(waiting); waiting = null; Log.Write("update: swapped in " + Ready); return true;
            }
            catch (Exception e) { Log.Write("update swap: " + e.Message); return false; }
        }
        public static void Relaunch() { Process.Start(new ProcessStartInfo(Me, "--updated") { UseShellExecute = false }); }
        // The exe a previous update stepped aside; it can be deleted once the new one runs.
        public static void CleanUp() { try { string old = Me + ".old"; if (File.Exists(old)) File.Delete(old); } catch { } }
    }
}
