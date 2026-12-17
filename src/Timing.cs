using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Apex
{
    // Where each command's time goes, one JSON line per command in timings.jsonl. Times and counts only: no words, no screen.
    // A round is one trip to the model: from sending (or from a tool's answer) until the model calls the next tool or answers.
    //   wait   the whole round, as Apex saw it
    //   first  until the model's reply began streaming (Claude Code only)
    //   write  the model writing its tool call (Claude Code only)
    //   hand   from the finished tool call until it reached Apex (Claude Code's own overhead)
    //   run    the tool itself; early = steps that began before the call arrived
    static class Timing
    {
        class Round { public long Start, First = -1, ToolStart = -1, ToolEnd = -1, Call = -1, Run; public int Steps, Early; public string Tool = ""; }
        static readonly object g = new object();
        static Stopwatch sw; static List<Round> rounds; static Round cur;
        static long firstAction = -1, prep = -1; static int speechMs = -1; static string kind = "", model = "";
        public static bool Off;
        public static string File { get { return Path.Combine(Log.Dir, "timings.jsonl"); } }

        static long T { get { return sw == null ? 0 : sw.ElapsedMilliseconds; } }
        public static void Begin(string k, string m, int speech)
        {
            lock (g) { sw = Stopwatch.StartNew(); rounds = new List<Round>(); cur = null; firstAction = -1; prep = -1; speechMs = speech; kind = k; model = m; }
        }
        public static void Sent() { lock (g) { if (sw == null) return; prep = T; cur = new Round { Start = T }; rounds.Add(cur); } }
        public static void FirstAction() { lock (g) { if (sw != null && firstAction < 0) firstAction = T; } }
        public static void Streamed() { lock (g) { if (cur != null && cur.First < 0) cur.First = T - cur.Start; } }
        public static void ToolWriting() { lock (g) { if (cur != null && cur.ToolStart < 0) cur.ToolStart = T - cur.Start; } }
        public static void ToolWritten() { lock (g) { if (cur != null) cur.ToolEnd = T - cur.Start; } }
        public static void CallIn(string tool) { lock (g) { if (cur == null) return; if (cur.Call < 0) cur.Call = T - cur.Start; cur.Tool = cur.Tool.Length == 0 ? tool : cur.Tool + "+" + tool; } }
        // A tool's answer goes back: the next round starts now.
        public static void CallOut(long runMs, int steps, int early)
        {
            lock (g) { if (cur == null) return; cur.Run += runMs; cur.Steps += steps; cur.Early += early; cur = new Round { Start = T }; rounds.Add(cur); }
        }
        public static void End(bool ok, long tokens, double cost)
        {
            string line;
            lock (g)
            {
                if (sw == null) return; long total = T;
                if (cur != null && cur.Call < 0 && rounds.Count > 0) cur.Run = 0; // the final answer
                var rs = rounds.Select(r => Json.D("wait", r.Call >= 0 ? r.Call : total - r.Start, "first", r.First, "write", r.ToolStart >= 0 && r.ToolEnd >= 0 ? r.ToolEnd - r.ToolStart : -1,
                    "hand", r.Call >= 0 && r.ToolEnd >= 0 ? r.Call - r.ToolEnd : -1, "run", r.Run, "tool", r.Tool, "steps", r.Steps, "early", r.Early)).ToArray();
                line = Json.Text(Json.D("at", DateTime.Now.ToString("s"), "kind", kind, "model", model, "ok", ok, "speech", speechMs, "prep", prep, "firstAction", firstAction, "total", total,
                    "rounds", rs, "tokens", tokens, "cost", Math.Round(cost, 5)));
                sw = null; cur = null;
            }
            Log.Write("timing " + line);
            if (!Off) try { System.IO.File.AppendAllText(File, line + "\n"); } catch (Exception e) { Log.Write("timings: " + e.Message); }
        }

        // A plain-text summary of the last n commands: medians, and the share of time in each part.
        public static string Report(int n)
        {
            if (!System.IO.File.Exists(File)) return "No commands timed yet.";
            var all = System.IO.File.ReadAllLines(File).Where(l => l.Trim().Length > 0).Select(l => { try { return Json.Parse(l); } catch { return null; } }).Where(d => d != null).ToList();
            var last = all.Skip(Math.Max(0, all.Count - n)).ToList(); var sb = new StringBuilder();
            Func<IEnumerable<double>, string> med = delegate(IEnumerable<double> xs) { var l = xs.Where(x => x >= 0).OrderBy(x => x).ToList(); return l.Count == 0 ? "-" : (l[l.Count / 2] / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " s"; };
            Func<Dictionary<string, object>, string, double> num = delegate(Dictionary<string, object> d, string k) { double v; return double.TryParse(Json.Str(d, k), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : -1; };
            foreach (var group in last.GroupBy(d => Json.Str(d, "kind")))
            {
                var l = group.ToList(); var rs = l.SelectMany(d => (Json.Get(d, "rounds") as System.Collections.IList ?? new object[0]).Cast<Dictionary<string, object>>()).ToList();
                sb.AppendLine((group.Key == "instant" ? "Instant commands (no AI)" : "AI commands") + ": " + l.Count + ", " + l.Count(d => Json.Bool(d, "ok")) + " finished");
                sb.AppendLine("  total            " + med(l.Select(d => num(d, "total"))));
                sb.AppendLine("  to first action  " + med(l.Select(d => num(d, "firstAction"))));
                if (group.Key == "instant") continue;
                sb.AppendLine("  speech to text   " + med(l.Select(d => num(d, "speech"))));
                sb.AppendLine("  reading screen   " + med(l.Select(d => num(d, "prep"))));
                sb.AppendLine("  model rounds     " + (rs.Count / Math.Max(1.0, l.Count)).ToString("0.0", CultureInfo.InvariantCulture) + " per command");
                sb.AppendLine("  per round: waiting on the model " + med(rs.Select(r => num(r, "wait"))) + " (reply starts after " + med(rs.Select(r => num(r, "first"))) + ", writing a tool call " + med(rs.Select(r => num(r, "write"))) + ", handing it over " + med(rs.Select(r => num(r, "hand"))) + ")");
                sb.AppendLine("  per round: running the tool     " + med(rs.Where(r => Json.Str(r, "tool").Length > 0).Select(r => num(r, "run"))));
                double steps = rs.Sum(r => num(r, "steps")), early = rs.Sum(r => num(r, "early"));
                if (steps > 0) sb.AppendLine("  steps started while the model was still writing: " + early + " of " + steps + " (" + (100 * early / steps).ToString("0") + "%)");
                double wait = rs.Sum(r => Math.Max(0, num(r, "wait"))), run = rs.Sum(r => Math.Max(0, num(r, "run"))), tot = l.Sum(d => Math.Max(0, num(d, "total")));
                if (tot > 0) sb.AppendLine("  share of total: model " + (100 * wait / tot).ToString("0") + "%, tools " + (100 * run / tot).ToString("0") + "%, the rest " + Math.Max(0, 100 - (int)(100 * (wait + run) / tot)) + "%");
            }
            return sb.ToString();
        }
    }
}
