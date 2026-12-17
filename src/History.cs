using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Apex
{
    // Past commands and their replies, kept in %LOCALAPPDATA%\Apex\history.json (newest last).
    class History
    {
        public class Entry { public DateTime When; public string Said = "", Reply = "", Model = ""; public bool Ok = true, Finished; public List<string> Steps = new List<string>(); }
        const int Max = 200;
        static string File_ { get { return Path.Combine(Log.Dir, "history.json"); } }
        readonly List<Entry> list = new List<Entry>(); readonly object g = new object(); public bool Off; // Off: tests don't touch the user's history

        public void Load()
        {
            if (Off || !File.Exists(File_)) return;
            try
            {
                var d = Json.Parse(File.ReadAllText(File_)); var items = Json.Get(d, "items") as IList; if (items == null) return;
                lock (g) foreach (object o in items)
                {
                    var e = o as Dictionary<string, object>; DateTime w;
                    DateTime.TryParse(Json.Str(e, "when"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out w);
                    var en = new Entry { When = w, Said = Json.Str(e, "said"), Reply = Json.Str(e, "reply"), Model = Json.Str(e, "model"), Ok = Json.Str(e, "ok") != "False" && Json.Str(e, "ok") != "false", Finished = true };
                    foreach (object st in (Json.Get(e, "steps") as IList ?? new object[0])) en.Steps.Add(Convert.ToString(st));
                    list.Add(en);
                }
            }
            catch (Exception e) { Log.Write("history: " + e.Message); }
        }
        void Save()
        {
            if (Off) return;
            try
            {
                object[] items; lock (g) items = list.Select(e => (object)Json.D("when", e.When.ToString("o"), "said", e.Said, "reply", e.Reply, "model", e.Model, "ok", e.Ok, "steps", e.Steps.ToArray())).ToArray();
                File.WriteAllText(File_, Json.Text(Json.D("items", items)));
            }
            catch (Exception e) { Log.Write("history save: " + e.Message); }
        }

        public void Add(string said, string model)
        {
            lock (g) { list.Add(new Entry { When = DateTime.Now, Said = said, Model = model }); while (list.Count > Max) list.RemoveAt(0); }
            Save();
        }
        // Fills in the reply of the newest command that hasn't finished yet.
        public void Finish(bool ok, string reply)
        {
            lock (g) { var e = list.LastOrDefault(x => !x.Finished); if (e == null) return; e.Finished = true; e.Ok = ok; e.Reply = reply ?? ""; }
            Save();
        }
        // A step of the newest unfinished command; kept to the first 60.
        public void Step(string s) { lock (g) { var e = list.LastOrDefault(x => !x.Finished); if (e != null && e.Steps.Count < 60) e.Steps.Add(s); } }
        public void Clear() { lock (g) list.Clear(); Save(); }
        // Newest first, without repeats of the same words.
        public List<Entry> Recent(int n)
        {
            lock (g)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var r = new List<Entry>();
                for (int i = list.Count - 1; i >= 0 && r.Count < n; i--) if (seen.Add(list[i].Said.Trim())) r.Add(list[i]);
                return r;
            }
        }
        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "just now"; if (d.TotalHours < 1) return (int)d.TotalMinutes + " min ago";
            if (t.Date == DateTime.Today) return t.ToString("h:mm tt"); if (t.Date == DateTime.Today.AddDays(-1)) return "yesterday " + t.ToString("h:mm tt");
            return t.ToString("MMM d, h:mm tt");
        }
    }
}
