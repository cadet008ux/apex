using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Apex
{
    class StepException : Exception { public StepException(string m) : base(m) { } }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public int data; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public INPUTUNION u; }

        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] p, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern short VkKeyScan(char c);
        [DllImport("user32.dll")] static extern short GetKeyState(int vk);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        public static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush(); // waits until what is on screen has been redrawn once
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r); [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern bool ClipCursor(ref RECT r); [DllImport("user32.dll", EntryPoint = "ClipCursor")] static extern bool ClipCursorNone(IntPtr none); [DllImport("user32.dll")] static extern bool GetClipCursor(out RECT r);
        // Keeps the real pointer inside this part of the screen, and gives back what it was kept to before (for Unconfine).
        public static RECT Confine(System.Drawing.Rectangle to) { RECT was; GetClipCursor(out was); var r = new RECT { L = to.Left, T = to.Top, R = to.Right, B = to.Bottom }; ClipCursor(ref r); return was; }
        public static void Unconfine(RECT was)
        {
            // The whole desktop means it was free.
            if (was.L <= GetSystemMetrics(76) && was.T <= GetSystemMetrics(77) && was.R >= GetSystemMetrics(76) + GetSystemMetrics(78) && was.B >= GetSystemMetrics(77) + GetSystemMetrics(79)) ClipCursorNone(IntPtr.Zero);
            else ClipCursor(ref was);
        }
        // The inside of a window (no title bar or borders), in screen pixels. Empty when it can't be had.
        public static System.Drawing.Rectangle Inside(IntPtr h) { RECT r; var p = new POINT(); if (!GetClientRect(h, out r) || !ClientToScreen(h, ref p)) return System.Drawing.Rectangle.Empty; return new System.Drawing.Rectangle(p.X, p.Y, r.R - r.L, r.B - r.T); }

        public static string Title(IntPtr h) { var s = new StringBuilder(400); GetWindowText(h, s, 400); return s.ToString(); }
        public static string Class(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
        // This program's own process name, so its windows are recognised whatever the exe is called.
        public static readonly string Me = Process.GetCurrentProcess().ProcessName.ToLowerInvariant();
        public static string ProcName(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName.ToLowerInvariant(); } catch { return ""; }
        }

        public static List<IntPtr> AppWindows()
        {
            var list = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                int cloaked;
                if (!IsWindowVisible(h) || Title(h).Length == 0 || GetWindow(h, 4) != IntPtr.Zero) return true;
                if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                if ((GetWindowLong(h, -20) & 0x80) != 0 || Class(h) == "Progman") return true;
                list.Add(h); return true;
            }, IntPtr.Zero);
            return list;
        }

        // Menus, dialogs and drop-downs live in their own top-level windows.
        public static List<IntPtr> Popups(IntPtr main)
        {
            uint pid; GetWindowThreadProcessId(main, out pid);
            var list = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if (p != pid || h == main || !IsWindowVisible(h)) return true;
                string c = Class(h); RECT r; GetWindowRect(h, out r);
                if (r.R - r.L < 20 || r.B - r.T < 12) return true;
                // Owned by any window of the app: Excel's dialogs belong to a hidden second main window, not the visible one.
                IntPtr owner = GetWindow(h, 4); uint op = 0; if (owner != IntPtr.Zero) GetWindowThreadProcessId(owner, out op);
                if (c == "#32768" || c.Contains("Popup") || c.Contains("DropDown") || c == "ComboLBox" || owner == main || (owner != IntPtr.Zero && op == pid)) list.Add(h);
                return list.Count < 4;
            }, IntPtr.Zero);
            return list;
        }

        public static bool Focus(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, 9);
            for (int i = 0; i < 6; i++)
            {
                if (GetForegroundWindow() == h) return true;
                // A neutral injected key lifts Windows' foreground lock for this process.
                Key(0xE8, false); Key(0xE8, true);
                SetForegroundWindow(h);
                Thread.Sleep(50);
            }
            return GetForegroundWindow() == h;
        }

        public static int Injected;   // real input events sent; the own-cursor test checks this stays 0
        static void Send(params INPUT[] a)
        {
            Injected += a.Length;
            if (SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT))) != a.Length)
                throw new StepException("Windows blocked the input. The window may be running as administrator.");
        }
        static INPUT Mouse(uint f, int x, int y, int d)
        {
            var i = new INPUT(); i.type = 0; i.u.mi.flags = f; i.u.mi.dx = x; i.u.mi.dy = y; i.u.mi.data = d; return i;
        }
        static INPUT KeyIn(ushort vk, ushort scan, uint f)
        {
            var i = new INPUT(); i.type = 1; i.u.ki.vk = vk; i.u.ki.scan = scan; i.u.ki.flags = f; return i;
        }
        public static void Move(int x, int y)
        {
            int l = GetSystemMetrics(76), t = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79);
            int ax = (int)Math.Round((x - l + 0.5) * 65536.0 / w), ay = (int)Math.Round((y - t + 0.5) * 65536.0 / h);
            Send(Mouse(0x0001 | 0x8000 | 0x4000, ax, ay, 0));
        }
        // The mouse moved by this much, the way a real one reports it (a distance, not a place on the screen), in small
        // steps about a thousand times a second. For apps that read the mouse's movement and draw their own pointer.
        public static void MoveBy(int dx, int dy)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); double next = 0;
            while (dx != 0 || dy != 0)
            {
                int sx = Math.Max(-8, Math.Min(8, dx)), sy = Math.Max(-8, Math.Min(8, dy)); Send(Mouse(0x0001, sx, sy, 0)); dx -= sx; dy -= sy;
                next += 0.8; while (sw.Elapsed.TotalMilliseconds < next) Thread.SpinWait(40);
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int size, flags; public IntPtr cursor; public POINT at; }
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO c);
        // False when the app under the real pointer has hidden it (it draws its own, or wants none).
        public static bool PointerShown() { var c = new CURSORINFO(); c.size = Marshal.SizeOf(typeof(CURSORINFO)); return !GetCursorInfo(ref c) || ((c.flags & 1) != 0 && c.cursor != IntPtr.Zero); }
        public static void Button(bool right, bool up) { Send(Mouse(right ? (up ? 0x10u : 0x08u) : (up ? 0x04u : 0x02u), 0, 0, 0)); }
        public static void Wheel(int amount, bool horizontal) { Send(Mouse(horizontal ? 0x1000u : 0x0800u, 0, 0, amount)); }
        public static void Char(char c)
        {
            if (c == '\n') { Key(0x0D, false); Key(0x0D, true); return; }
            if (c == '\t') { Key(0x09, false); Key(0x09, true); return; }
            // Real keystrokes where the keyboard has the character. Windows 11 Notepad and similar editors
            // scramble fast Unicode packets (a run of them all come out as the latest character).
            short sc = VkKeyScan(c); int mods = (sc >> 8) & 0xFF;
            if (sc != -1 && mods <= 1)
            {
                ushort vk = (ushort)(sc & 0xFF); bool shift = mods == 1; if (char.IsLetter(c) && (GetKeyState(0x14) & 1) != 0) shift = !shift;
                if (shift) Send(KeyIn(0x10, 0x2A, 0), KeyIn(vk, 0, 0), KeyIn(vk, 0, 2), KeyIn(0x10, 0x2A, 2)); else Send(KeyIn(vk, 0, 0), KeyIn(vk, 0, 2));
                return;
            }
            Thread.Sleep(40); Send(KeyIn(0, c, 4), KeyIn(0, c, 6)); Thread.Sleep(40);
        }
        // Types characters from s starting at i, up to max of them, and returns how many went.
        // Characters the keyboard has go together as real keystrokes in one packet; any other character goes alone,
        // since editors like Windows 11 Notepad scramble runs of Unicode packets.
        public static int Chars(string s, int i, int max)
        {
            var l = new List<INPUT>(); int n = 0;
            for (; n < max && i + n < s.Length; n++)
            {
                char c = s[i + n]; ushort vk; bool shift;
                if (c == '\n') { vk = 0x0D; shift = false; }
                else if (c == '\t') { vk = 0x09; shift = false; }
                else
                {
                    short sc = VkKeyScan(c); int mods = (sc >> 8) & 0xFF;
                    if (sc == -1 || mods > 1) break;
                    vk = (ushort)(sc & 0xFF); shift = mods == 1; if (char.IsLetter(c) && (GetKeyState(0x14) & 1) != 0) shift = !shift;
                }
                if (shift) l.Add(KeyIn(0x10, 0x2A, 0));
                l.Add(KeyIn(vk, 0, 0)); l.Add(KeyIn(vk, 0, 2));
                if (shift) l.Add(KeyIn(0x10, 0x2A, 2));
            }
            if (n > 0) { Send(l.ToArray()); return n; }
            char u = s[i]; Thread.Sleep(15); Send(KeyIn(0, u, 4), KeyIn(0, u, 6)); Thread.Sleep(15); return 1;
        }
        static bool Extended(ushort vk) { return (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5D; }
        public static void Key(ushort vk, bool up) { Send(KeyIn(vk, 0, (up ? 2u : 0u) | (Extended(vk) ? 1u : 0u))); }

        static readonly Dictionary<string, ushort> Names = new Dictionary<string, ushort> {
            {"ctrl",0x11},{"control",0x11},{"shift",0x10},{"alt",0x12},{"win",0x5B},{"windows",0x5B},{"enter",0x0D},{"return",0x0D},
            {"tab",0x09},{"esc",0x1B},{"escape",0x1B},{"space",0x20},{"backspace",0x08},{"delete",0x2E},{"del",0x2E},{"insert",0x2D},
            {"home",0x24},{"end",0x23},{"pageup",0x21},{"pagedown",0x22},{"left",0x25},{"up",0x26},{"right",0x27},{"down",0x28},{"menu",0x5D}};
        public static List<ushort> ParseChord(string s)
        {
            var r = new List<ushort>(); s = s.Trim().ToLowerInvariant();
            if (s.Length == 0) throw new StepException("keys is empty.");
            foreach (string part in (s == "+" ? new[] { "+" } : s.Split('+')))
            {
                string k = part.Trim(); ushort v; int f;
                if (Names.TryGetValue(k, out v)) r.Add(v);
                else if (k.Length > 1 && k[0] == 'f' && int.TryParse(k.Substring(1), out f) && f >= 1 && f <= 24) r.Add((ushort)(0x6F + f));
                else if (k.Length == 1)
                {
                    short sc = VkKeyScan(k[0]); if (sc == -1) throw new StepException("Unknown key: " + k);
                    if ((sc & 0x100) != 0 && !r.Contains(0x10)) r.Add(0x10);
                    r.Add((ushort)(sc & 0xFF));
                }
                else throw new StepException("Unknown key: " + k);
            }
            return r;
        }
        public static void Chord(List<ushort> keys)
        {
            int down = 0;
            try { foreach (ushort k in keys) { Key(k, false); down++; } }
            finally { for (int i = down - 1; i >= 0; i--) Key(keys[i], true); }
        }

        // ---- background input: messages straight to a window, without the real cursor or keyboard ----
        [StructLayout(LayoutKind.Sequential)] public struct GUITHREADINFO { public int cbSize, flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] public static extern IntPtr SendMessageText(IntPtr h, int m, IntPtr w, string l, int flags, int timeout, out IntPtr result);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO i);
        [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern IntPtr ChildWindowFromPointEx(IntPtr h, POINT p, uint f);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint c, uint t);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
        // False while the window's app is too busy to answer (still working on the last step).
        public static bool Responds(IntPtr h, int ms) { IntPtr r; return SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 2, ms, out r) != IntPtr.Zero; }
        public static bool Minimized(IntPtr h) { return IsIconic(h); }
        public static void Restore(IntPtr h) { if (IsIconic(h)) ShowWindow(h, 4); } // shown again without taking focus
        public static bool Contains(IntPtr h, int x, int y) { RECT r; return GetWindowRect(h, out r) && x >= r.L && x < r.R && y >= r.T && y < r.B; }

        // The window that keeps keyboard focus inside h's thread, even while h is in the background.
        // Waits until the keyboard really goes to window h (or a popup it owns). Bringing a window forward finishes a moment
        // after it is reported done, and keys sent in between land in the window that was in front before.
        // The same window, or a popup it owns (Excel shows small ones while a cell is edited).
        public static bool SameWindow(IntPtr a, IntPtr b) { return a == b || (a != IntPtr.Zero && b != IntPtr.Zero && GetAncestor(a, 3) == GetAncestor(b, 3)); }
        public static bool InputReady(IntPtr h, int ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); IntPtr root = GetAncestor(h, 3);
            while (true)
            {
                var i = new GUITHREADINFO(); i.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
                if (GetGUIThreadInfo(0, ref i) && i.hwndActive != IntPtr.Zero && (i.hwndActive == h || GetAncestor(i.hwndActive, 3) == root) && GetForegroundWindow() == i.hwndActive)
                { if (sw.ElapsedMilliseconds > 0) System.Threading.Thread.Sleep(30); return true; }
                if (sw.ElapsedMilliseconds >= ms) return false;
                System.Threading.Thread.Sleep(15);
            }
        }
        public static IntPtr FocusIn(IntPtr h)
        {
            uint pid; var i = new GUITHREADINFO(); i.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
            return GetGUIThreadInfo(GetWindowThreadProcessId(h, out pid), ref i) ? i.hwndFocus : IntPtr.Zero;
        }
        // The deepest visible child of top under a screen point.
        public static IntPtr ChildAt(IntPtr top, int x, int y)
        {
            IntPtr h = top;
            for (int i = 0; i < 12; i++)
            {
                var p = new POINT(); p.X = x; p.Y = y; ScreenToClient(h, ref p);
                IntPtr c = ChildWindowFromPointEx(h, p, 0x1 | 0x4); // skip invisible and transparent
                if (c == IntPtr.Zero || c == h) break;
                h = c;
            }
            return h;
        }
        static IntPtr Pos(IntPtr h, int x, int y) { var p = new POINT(); p.X = x; p.Y = y; ScreenToClient(h, ref p); return new IntPtr((p.Y << 16) | (p.X & 0xFFFF)); }
        public static void PostClick(IntPtr h, int x, int y, bool right, int times)
        {
            IntPtr at = Pos(h, x, y); int down = right ? 0x204 : 0x201, up = down + 1, dbl = down + 2; IntPtr held = new IntPtr(right ? 2 : 1);
            PostMessage(h, 0x200, IntPtr.Zero, at);
            for (int i = 0; i < times; i++) { PostMessage(h, i == 1 ? dbl : down, held, at); PostMessage(h, up, IntPtr.Zero, at); }
        }
        public static void PostMove(IntPtr h, int x, int y) { PostMessage(h, 0x200, IntPtr.Zero, Pos(h, x, y)); }
        public static void PostWheel(IntPtr h, int x, int y, int amount, bool horizontal)
        {
            PostMessage(h, horizontal ? 0x20E : 0x20A, new IntPtr(amount << 16), new IntPtr((y << 16) | (x & 0xFFFF)));
        }
        // Text as posted characters, for web pages: they see typing (input events), so autocomplete lists and input masks
        // react. Only WM_CHAR: a posted key down is turned into a character of its own by the window's message loop.
        public static void PostChars(IntPtr h, string text, Action<int> pause)
        {
            int n = 0;
            foreach (char c in text)
            {
                if (c == '\r') continue;
                if (c == '\n') { PostKey(h, 0x0D); pause(30); continue; }
                short k = VkKeyScan(c); uint sc = k == -1 ? 0 : MapVirtualKey((uint)(k & 0xFF), 0);
                PostMessage(h, 0x102, new IntPtr(c), new IntPtr(1 | (int)(sc << 16)));
                // Paced a little, like quick typing: pages that redraw on every key (suggestion lists) can drop keys sent in a burst.
                ++n; if (text.Length <= 60 || n % 4 == 0) pause(8);
            }
        }
        // ---- Office in the background: typing and shortcuts without the real keyboard ----
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
        [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] s);
        [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] s);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        // A dialog or menu that takes the keyboard: a dialog class, a menu, or a window with a title bar.
        public static bool TakesKeys(IntPtr h)
        {
            string c = Class(h);
            return c == "#32770" || (c == "NUIDialog" && Title(h).Length > 0) || c == "#32768" || c == "Net UI Tool Window" || c.StartsWith("bosa_sdm") || (GetWindowLong(h, -16) & 0x00C00000) == 0x00C00000;
        }
        // The window Word or Excel types into: Word's page (_WwG) or Excel's grid (EXCEL7). Zero for other apps.
        public static IntPtr Canvas(IntPtr top)
        {
            string want = ProcName(top) == "winword" ? "_WwG" : ProcName(top) == "excel" ? "EXCEL7" : null; if (want == null) return IntPtr.Zero;
            IntPtr found = IntPtr.Zero;
            EnumChildWindows(top, delegate(IntPtr h, IntPtr l) { if (IsWindowVisible(h) && Class(h) == want) { found = h; return false; } return true; }, IntPtr.Zero);
            return found;
        }
        // Waits until the app has handled what was posted to it. An app answers a sent message (WM_NULL) between posted ones, so
        // each answered round lets at least one posted message through: n rounds cover n posted messages.
        public static void Drain(IntPtr h, int n) { for (int i = 0; i < n; i++) if (!Responds(h, 3000)) return; }
        // Text as posted characters. Excel moves between cells on Tab and Enter keys, so those go as keys there, and a cell's
        // first character waits until Excel has moved and then until it has opened the cell (otherwise it is dropped), the same
        // pauses as typing with the real keyboard (openMs, moveMs).
        public static void PostChars(IntPtr h, string text, bool grid, int openMs, int moveMs)
        {
            bool cellStart = true, newRow = false;
            foreach (char c in text.Replace("\r\n", "\n"))
            {
                if (grid && (c == '\t' || c == '\n')) { PostKey(h, (ushort)(c == '\t' ? 0x09 : 0x0D)); cellStart = true; newRow = c == '\n'; continue; }
                // A new row can bring up Excel's Quick Analysis button, which briefly takes the next key: wait it out.
                if (grid && cellStart) { Drain(h, 6); Thread.Sleep(newRow ? moveMs * 3 : moveMs); Drain(h, 2); }
                if (grid && cellStart && PostTyped(h, c)) { }  // a cell starts editing on a key press; a bare character is sometimes dropped
                else PostMessage(h, 0x102, new IntPtr(c == '\n' ? '\r' : c), new IntPtr(1));
                if (grid && cellStart) { Drain(h, 4); Thread.Sleep(openMs); cellStart = false; }
            }
            Drain(h, text.Length * 3 + 4); // keys become key down, character and key up
        }
        // One character as a key press (down and up), with shift marked as held for capitals and symbols, so the app turns it
        // into the character itself. False for characters the keyboard layout can't type that way.
        public static bool PostTyped(IntPtr h, char c)
        {
            short k = VkKeyScan(c); if (k == -1 || (k & 0x600) != 0) return false;
            ushort vk = (ushort)(k & 0xFF);
            if ((k & 0x100) != 0) return PostChord(h, new List<ushort> { 0x10, vk });
            PostKey(h, vk); return true;
        }
        // A shortcut such as ctrl+s, posted with its modifiers marked as held in the app's own keyboard state only (our thread
        // shares that state while attached to the app's), then put back once the app has handled it. The user's keyboard is untouched.
        public static bool PostChord(IntPtr h, List<ushort> keys)
        {
            uint pid, app = GetWindowThreadProcessId(h, out pid), me = GetCurrentThreadId();
            if (!AttachThreadInput(me, app, true)) return false;
            var before = new byte[256]; GetKeyboardState(before);
            try
            {
                var held = (byte[])before.Clone(); ushort key = 0;
                foreach (ushort k in keys)
                {
                    if (k == 0x11) { held[0x11] = 0x80; held[0xA2] = 0x80; } else if (k == 0x10) { held[0x10] = 0x80; held[0xA0] = 0x80; } else if (k == 0x12) { held[0x12] = 0x80; held[0xA4] = 0x80; } else key = k;
                }
                if (key == 0) return false;
                Drain(h, 4); SetKeyboardState(held);
                if (keys.Contains(0x12) && !keys.Contains(0x11))
                {
                    uint sc = MapVirtualKey(key, 0); int ext = Extended(key) ? 1 << 24 : 0;
                    PostMessage(h, 0x104, new IntPtr(key), new IntPtr(1 | (int)(sc << 16) | ext | (1 << 29)));
                    PostMessage(h, 0x105, new IntPtr(key), new IntPtr(unchecked((int)(1 | (sc << 16) | (uint)ext | (1u << 29) | 0xC0000000))));
                }
                else PostKey(h, key);
                Drain(h, 8); // the modifiers stay marked as held until the app has handled the key
                return true;
            }
            finally { SetKeyboardState(before); AttachThreadInput(me, app, false); }
        }
        public static void PostKey(IntPtr h, ushort vk)
        {
            uint sc = MapVirtualKey(vk, 0); int ext = Extended(vk) ? 1 << 24 : 0;
            PostMessage(h, 0x100, new IntPtr(vk), new IntPtr(1 | (int)(sc << 16) | ext));
            PostMessage(h, 0x101, new IntPtr(vk), new IntPtr(unchecked((int)(1 | (sc << 16) | (uint)ext | 0xC0000000))));
        }
        // Classic edit boxes take text straight in, at their own caret.
        public static bool IsEditClass(IntPtr h) { string c = Class(h); return c == "Edit" || c.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) || c.StartsWith("WindowsForms10.EDIT", StringComparison.OrdinalIgnoreCase) || c.StartsWith("WindowsForms10.RichEdit", StringComparison.OrdinalIgnoreCase); }
        public static bool Multiline(IntPtr h) { return (GetWindowLong(h, -16) & 0x4) != 0; }
        public static bool SendText(IntPtr h, int msg, int w, string text) { IntPtr r; return SendMessageText(h, msg, new IntPtr(w), text, 0x2, 3000, out r) != IntPtr.Zero; }
        public static string Text(IntPtr h)
        {
            int n = (int)SendMessage(h, 0x0E, IntPtr.Zero, IntPtr.Zero); if (n <= 0) return "";
            IntPtr buf = Marshal.AllocHGlobal((n + 1) * 2);
            try { SendMessage(h, 0x0D, new IntPtr(n + 1), buf); return Marshal.PtrToStringUni(buf) ?? ""; } finally { Marshal.FreeHGlobal(buf); }
        }
        // Apps that draw everything themselves ignore posted mouse and key messages.
        // Chromium's page window (Chrome, Edge, Brave and Electron apps such as VS Code, Slack and Discord) draws its own controls,
        // but takes posted mouse, wheel and non-character key messages without the real cursor or focus.
        public static bool PostOff; // tests: web pages get the real mouse, as before
        public static bool Postable(IntPtr h) { return !PostOff && h != IntPtr.Zero && Class(h) == "Chrome_RenderWidgetHostHWND"; }
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
        // The page window inside a Chromium window: the visible one under the point, or with no point the biggest.
        public static IntPtr PageAt(IntPtr top, int x = int.MinValue, int y = 0)
        {
            if (top == IntPtr.Zero || !Class(top).StartsWith("Chrome_WidgetWin")) return IntPtr.Zero;
            IntPtr best = IntPtr.Zero; long area = 0;
            EnumChildWindows(top, delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || Class(h) != "Chrome_RenderWidgetHostHWND") return true;
                RECT r; if (!GetWindowRect(h, out r)) return true; long a = (long)(r.R - r.L) * (r.B - r.T);
                if (x != int.MinValue && !(x >= r.L && x < r.R && y >= r.T && y < r.B)) return true;
                if (a > area) { area = a; best = h; } return true;
            }, IntPtr.Zero);
            return best;
        }
        // Keys a page window acts on from a posted key-down alone. Letters, digits and space need real typing (or a field's text pattern).
        public static bool PostableKey(ushort vk) { return vk == 0x08 || vk == 0x09 || vk == 0x0D || vk == 0x1B || (vk >= 0x21 && vk <= 0x28) || vk == 0x2E || (vk >= 0x70 && vk <= 0x87); }
        public static void PostDrag(IntPtr h, int x1, int y1, int x2, int y2, Action<int> pause)
        {
            PostMessage(h, 0x200, IntPtr.Zero, Pos(h, x1, y1)); PostMessage(h, 0x201, new IntPtr(1), Pos(h, x1, y1)); pause(30);
            for (int i = 1; i <= 14; i++) { PostMessage(h, 0x200, new IntPtr(1), Pos(h, x1 + (x2 - x1) * i / 14, y1 + (y2 - y1) * i / 14)); pause(12); }
            PostMessage(h, 0x202, IntPtr.Zero, Pos(h, x2, y2));
        }
        public static bool Drawn(IntPtr h)
        {
            string c = Class(h);
            return c.StartsWith("Chrome_") || c == "Windows.UI.Core.CoreWindow" || c == "ApplicationFrameWindow" || c.StartsWith("Microsoft.UI.") || c == "InputSite" ||
                   c.Contains("HwndWrapper") || c == "MozillaWindowClass" || c.StartsWith("Qt") || c == "UnityWndClass" || c.StartsWith("SDL_");
        }
        // ---- hooks: physical input only (injected events are ignored) ----
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        static HookProc kp, mp;
        public static DateTime LastPhysical;          // the user's own last key or mouse event
        public static Action<int, bool> OnKey;
        public static Action<int, int> OnMouse;
        public static Action<int, bool> OnMouseButton; // side buttons: 1 = back, 2 = forward; true = pressed
        public static void StartHooks()
        {
            var t = new Thread(delegate()
            {
                kp = delegate(int c, IntPtr w, IntPtr l)
                {
                    if (c >= 0 && (Marshal.ReadInt32(l, 8) & 0x10) == 0) LastPhysical = DateTime.UtcNow;
                    if (c >= 0 && (Marshal.ReadInt32(l, 8) & 0x10) == 0 && OnKey != null)
                    { int m = w.ToInt32(); OnKey(Marshal.ReadInt32(l), m == 0x100 || m == 0x104); }
                    return CallNextHookEx(IntPtr.Zero, c, w, l);
                };
                mp = delegate(int c, IntPtr w, IntPtr l)
                {
                    int msg = w.ToInt32(); bool real = c >= 0 && (Marshal.ReadInt32(l, 12) & 1) == 0; if (real) LastPhysical = DateTime.UtcNow;
                    if (real && msg == 0x200 && OnMouse != null) OnMouse(Marshal.ReadInt32(l), Marshal.ReadInt32(l, 4));
                    else if (real && (msg == 0x20B || msg == 0x20C) && OnMouseButton != null) OnMouseButton((Marshal.ReadInt32(l, 8) >> 16) & 0xFFFF, msg == 0x20B);
                    return CallNextHookEx(IntPtr.Zero, c, w, l);
                };
                IntPtr mod = GetModuleHandle(null);
                if (SetWindowsHookEx(13, kp, mod, 0) == IntPtr.Zero || SetWindowsHookEx(14, mp, mod, 0) == IntPtr.Zero)
                    Log.Write("HOOK FAILED " + Marshal.GetLastWin32Error());
                System.Windows.Forms.Application.Run();
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Priority = ThreadPriority.Highest; t.Start();
        }

        // ---- job object: helper processes end when Apex ends, even after a crash ----
        [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, IntPtr i, uint l);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        static IntPtr job = IntPtr.Zero;
        public static void Tie(Process p)
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObject(IntPtr.Zero, null);
                int size = 144; IntPtr m = Marshal.AllocHGlobal(size);
                for (int i = 0; i < size; i++) Marshal.WriteByte(m, i, 0);
                Marshal.WriteInt32(m, 16, 0x2000);
                if (!SetInformationJobObject(job, 9, m, (uint)size)) Log.Write("job limit not set");
                Marshal.FreeHGlobal(m);
            }
            if (!AssignProcessToJobObject(job, p.Handle)) Log.Write("job assign failed");
        }
    }
}
