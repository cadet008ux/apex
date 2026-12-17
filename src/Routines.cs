using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Apex
{
    // Commands saved by name ("save that as morning email") with the steps they took, so they run again with no AI.
    // Steps name controls by role and name, never by id or position. routines.json in the data folder.
    class Routines
    {
        public class Entry { public string Name = "", Said = "", App = ""; public List<object> Steps = new List<object>(); public DateTime When; }
        const int Max = 50;
        readonly List<Entry> all = new List<Entry>(); readonly object g = new object();
        public bool Off; // tests: nothing is read or saved
        static string FileName { get { return Path.Combine(Log.Dir, "routines.json"); } }

        public static string Key(string name) { return Regex.Replace((name ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim(); }

        public void Load()
        {
            if (Off || !File.Exists(FileName)) return;
            try
            {
                foreach (object o in (Json.Get(Json.Parse(File.ReadAllText(FileName)), "routines") as IList ?? new object[0]))
                {
                    var d = o as Dictionary<string, object>; DateTime w; DateTime.TryParse(Json.Str(d, "when"), out w);
                    var steps = (Json.Get(d, "steps") as IList ?? new object[0]).Cast<object>().ToList();
                    if (Json.Str(d, "name").Length > 0 && steps.Count > 0) all.Add(new Entry { Name = Json.Str(d, "name"), Said = Json.Str(d, "said"), App = Json.Str(d, "app"), Steps = steps, When = w });
                }
            }
            catch (Exception e) { Log.Write("routines: " + e.Message); }
        }
        void Save()
        {
            if (Off) return;
            try { File.WriteAllText(FileName, Json.Text(Json.D("routines", all.Select(e => (object)Json.D("name", e.Name, "said", e.Said, "app", e.App, "when", e.When.ToString("s"), "steps", e.Steps.ToArray())).ToArray()))); }
            catch (Exception e) { Log.Write("routines: " + e.Message); }
        }
        // Saves or replaces a routine. Returns false when the name is empty.
        public bool Add(string name, string said, string app, List<Dictionary<string, object>> steps)
        {
            name = Regex.Replace((name ?? "").Trim(), @"[.!?]+$", ""); if (Key(name).Length == 0 || steps.Count == 0) return false;
            lock (g)
            {
                all.RemoveAll(e => Key(e.Name) == Key(name));
                all.Add(new Entry { Name = name, Said = said, App = app, Steps = steps.Cast<object>().ToList(), When = DateTime.Now });
                while (all.Count > Max) all.RemoveAt(0);
                Save();
            }
            Log.Write("routine saved: " + name + ", " + steps.Count + " steps"); return true;
        }
        public Entry Find(string name) { string k = Key(name); lock (g) return k.Length == 0 ? null : all.FirstOrDefault(e => Key(e.Name) == k); }
        public bool Remove(string name) { string k = Key(name); lock (g) { int n = all.RemoveAll(e => Key(e.Name) == k); if (n > 0) Save(); return n > 0; } }
        public List<Entry> All() { lock (g) return all.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList(); }
        public int Count { get { lock (g) return all.Count; } }
    }
}
