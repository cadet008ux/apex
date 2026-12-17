using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Apex
{
    // Apps whose accessibility answers come slowly. Excel can take seconds over each question, and it answers one at a time:
    // a call Apex stopped waiting for keeps running, and every later question to that app queues behind it, so one slow
    // read could stall each step that followed for up to a minute. Apex notices, stops asking that app for a while, and
    // works from the text on screen (OCR) and the keyboard instead.
    static class Slow
    {
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        static readonly ConcurrentDictionary<uint, DateTime> until = new ConcurrentDictionary<uint, DateTime>(); // app -> slow until
        static readonly ConcurrentDictionary<uint, int> running = new ConcurrentDictionary<uint, int>();       // app -> calls still running past their time
        static readonly ConcurrentDictionary<uint, int> strikes = new ConcurrentDictionary<uint, int>();       // app -> times it has been slow
        // Then it is asked again, so an app that was only warming up (a browser turning accessibility on) gets its list back.
        // An app that keeps being slow is left alone longer each time: 1, 2, 4, 8, then 10 minutes.
        static int ForSeconds(int strike) { return Math.Min(600, 60 << Math.Min(4, strike - 1)); }

        static uint Pid(IntPtr w) { uint p = 0; if (w != IntPtr.Zero) GetWindowThreadProcessId(w, out p); return p; }

        // True while the window's app is known to be slow, or is still busy with a question Apex gave up on.
        public static bool Is(IntPtr w)
        {
            uint p = Pid(w); if (p == 0) return false; DateTime t; int n;
            return (until.TryGetValue(p, out t) && t > DateTime.UtcNow) || (running.TryGetValue(p, out n) && n > 0);
        }

        // Runs one accessibility call on the window's app, waiting at most ms. False when the app is slow (already known,
        // or found out now) or the call failed; the caller then goes without the answer.
        public static bool Ask(IntPtr w, Action a, int ms, string what)
        {
            if (Is(w)) return false;
            uint p = Pid(w); var t = Task.Run(a);
            try { if (t.Wait(ms)) return true; }
            catch (AggregateException) { return false; }
            running.AddOrUpdate(p, 1, (k, v) => v + 1);
            t.ContinueWith(delegate { running.AddOrUpdate(p, 0, (k, v) => Math.Max(0, v - 1)); });
            int n = strikes.AddOrUpdate(p, 1, (k, v) => v + 1), secs = ForSeconds(n);
            until[p] = DateTime.UtcNow.AddSeconds(secs);
            Log.Write("slow app: " + Native.ProcName(w) + " took over " + ms + " ms over " + what + "; using on-screen text and the keyboard for " + secs + " s");
            return false;
        }
        public static T Get<T>(IntPtr w, Func<T> f, int ms, string what) where T : class { T r = null; Ask(w, delegate { r = f(); }, ms, what); return r; }

        // One cheap question before reading a whole window: an app that is slow over one answer would take minutes over all of them.
        public static bool Quick(IntPtr w)
        {
            return Ask(w, delegate { var e = AutomationElement.FromHandle(w); TreeWalker.ControlViewWalker.GetFirstChild(e); }, 700, "its first control");
        }
    }
}
