using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Apex
{
    // What the AI learned about an app in earlier sessions ("in this app, type the digit after clicking a cell"), saved with
    // the lesson tool and sent with later requests while that app is the window it works in. lessons.json in the data folder.
    class Lessons
    {
        public class Entry { public string App = "", Text = ""; public DateTime When; }
        const int PerApp = 8, General = 12, MaxLen = 240;
        public const string Any = "any"; // preferences that hold in every app ("always reply in a friendly tone")
        readonly List<Entry> all = new List<Entry>(); readonly object g = new object();
        public bool Off; // tests: nothing is read or saved
        static string FileName { get { return Path.Combine(Log.Dir, "lessons.json"); } }

        public void Load()
        {
            if (Off || !File.Exists(FileName)) return;
            try
            {
                foreach (object o in (Json.Get(Json.Parse(File.ReadAllText(FileName)), "lessons") as System.Collections.IList ?? new object[0]))
                {
                    var d = o as Dictionary<string, object>; DateTime w; DateTime.TryParse(Json.Str(d, "when"), out w);
                    all.Add(new Entry { App = Json.Str(d, "app"), Text = Json.Str(d, "text"), When = w });
                }
            }
            catch (Exception e) { Log.Write("lessons: " + e.Message); }
        }
        void Save()
        {
            if (Off) return;
            try { File.WriteAllText(FileName, Json.Text(Json.D("lessons", all.Select(e => (object)Json.D("app", e.App, "text", e.Text, "when", e.When.ToString("s"))).ToArray()))); }
            catch (Exception e) { Log.Write("lessons: " + e.Message); }
        }
        public string Add(string app, string text)
        {
            text = (text ?? "").Trim(); app = (app ?? "").Trim().ToLowerInvariant();
            if (text.Length < 8) return "A lesson needs a sentence.";
            if (text.Length > MaxLen) text = text.Substring(0, MaxLen);
            lock (g)
            {
                if (all.Any(e => e.App == app && string.Equals(e.Text, text, StringComparison.OrdinalIgnoreCase))) return "Already saved.";
                all.Add(new Entry { App = app, Text = text, When = DateTime.Now });
                var mine = all.Where(e => e.App == app).OrderBy(e => e.When).ToList();
                foreach (var old in mine.Take(Math.Max(0, mine.Count - (app == Any ? General : PerApp)))) all.Remove(old);
                Save();
            }
            Log.Write("lesson saved for " + app); return app == Any ? "Saved as a preference. It comes with every request." : "Saved for " + app + ". It comes with requests while you work in it.";
        }
        public List<string> For(string app)
        {
            app = (app ?? "").ToLowerInvariant();
            lock (g) return all.Where(e => e.App == app).OrderBy(e => e.When).Select(e => e.Text).ToList();
        }
        public int Count { get { lock (g) return all.Count; } }
        public void Clear() { lock (g) { all.Clear(); Save(); } }
    }
}
