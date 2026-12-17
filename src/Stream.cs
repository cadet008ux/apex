using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Apex
{
    // The steps of one act call while the model is still writing it. Each step object is handed to Desktop.Run
    // the moment its closing brace arrives, so the first click happens while the model writes the second step.
    // When the finished tool call comes in, it is matched to this feed and gets the feed's result: nothing runs twice.
    class StepFeed : IEnumerable
    {
        readonly BlockingCollection<Dictionary<string, object>> q = new BlockingCollection<Dictionary<string, object>>();
        readonly StringBuilder buf = new StringBuilder();
        int pos = -1, depth, objStart = -1; bool inStr, esc;
        volatile bool quit;
        public readonly List<string> Seen = new List<string>(); // each step as JSON, to match the tool call
        public int Taken;                                      // steps handed to Run
        public Func<bool> Gone;                                // true once the user stopped or a new command began
        public readonly ManualResetEvent Finished = new ManualResetEvent(false);
        public string Result; public bool Claimed;
        public readonly System.Diagnostics.Stopwatch Age = System.Diagnostics.Stopwatch.StartNew();
        public long FirstStepMs = -1;                          // when Run took the first step, from the feed's start
        public long CallAt = -1;                               // when the finished tool call arrived, from the feed's start
        public readonly List<long> Starts = new List<long>();  // when each step was taken
        public int Early { get { lock (Starts) return CallAt < 0 ? Starts.Count : Starts.Count(x => x < CallAt); } }

        public void Append(string part)
        {
            lock (buf)
            {
                buf.Append(part);
                if (pos < 0)
                {
                    var m = Regex.Match(buf.ToString(), "\"steps\"\\s*:\\s*\\[");
                    if (!m.Success) return; pos = m.Index + m.Length;
                }
                for (; pos < buf.Length; pos++)
                {
                    char c = buf[pos];
                    if (inStr) { if (esc) esc = false; else if (c == '\\') esc = true; else if (c == '"') inStr = false; continue; }
                    if (c == '"') inStr = true;
                    else if (c == '{') { if (depth == 0) objStart = pos; depth++; }
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0 && objStart >= 0)
                        {
                            string j = buf.ToString(objStart, pos - objStart + 1); objStart = -1;
                            try { var d = Json.Parse(j); lock (Seen) Seen.Add(Json.Text(d)); if (!quit && !q.IsAddingCompleted) q.Add(d); }
                            catch (Exception e) { Log.Write("feed: " + e.Message); Close(); }
                        }
                    }
                    else if (c == ']' && depth == 0) { Close(); pos = int.MaxValue - 1; return; }
                }
            }
        }
        public void Close() { try { if (!q.IsAddingCompleted) q.CompleteAdding(); } catch (InvalidOperationException) { } }
        public void Quit() { quit = true; Close(); }
        public bool Matches(IList steps)
        {
            lock (Seen)
            {
                if (steps.Count != Seen.Count) return false;
                for (int i = 0; i < steps.Count; i++) if (Json.Text(steps[i]) != Seen[i]) return false;
                return true;
            }
        }

        public IEnumerator GetEnumerator()
        {
            var idle = System.Diagnostics.Stopwatch.StartNew();
            while (!quit)
            {
                Dictionary<string, object> d;
                if (q.TryTake(out d, 50)) { Taken++; long now = Age.ElapsedMilliseconds; lock (Starts) Starts.Add(now); if (FirstStepMs < 0) FirstStepMs = now; idle.Restart(); yield return d; continue; }
                if (q.IsCompleted || (Gone != null && Gone()) || idle.Elapsed.TotalSeconds > 20) yield break;
            }
        }
    }
}
