using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Apex
{
    // Own cursor: Claude works in its own window in the background while the user keeps their mouse and keyboard.
    // Steps go through UI Automation (press, toggle, select, set text) or messages posted straight to the window.
    // When an app only listens to real input, Claude borrows the mouse for a moment, waits for the user to pause first,
    // and puts the cursor and the user's window back afterwards.
    partial class Desktop
    {
        public volatile bool OwnHands = true;
        public volatile bool Borrowing;      // true while the real mouse and keyboard are in use
        public IntPtr AgentWin;              // the window Claude works in
        public IntPtr Pinned;                // tests: always work in this window
        public int BorrowCount;              // for tests and the results
        public Func<bool> UserBusy;          // true while the user is typing or talking to Apex: the real mouse and keyboard stay theirs
        bool approved;                       // the user already answered for this step

        bool Background { get { return OwnHands && AgentWin != IntPtr.Zero && Native.IsWindow(AgentWin); } }

        // At the start of each request: the window the user was in when they asked.
        public void Claim()
        {
            lock (known) { known.Clear(); foreach (var x in Native.AppWindows()) known.Add(x); }
            if (Pinned != IntPtr.Zero && Native.IsWindow(Pinned)) { LastApp = Pinned; AgentWin = OwnHands ? Pinned : IntPtr.Zero; return; }
            if (!OwnHands) { AgentWin = IntPtr.Zero; return; }
            IntPtr f = Native.GetForegroundWindow();
            AgentWin = f != IntPtr.Zero && Native.ProcName(f) != Native.Me ? f : (Native.IsWindow(LastApp) ? LastApp : IntPtr.Zero);
        }

        // Windows that were open when the request began. A step that opens a new window of the same app (ctrl+n in Excel, a
        // new browser window) brings it to the front; the work then carries on there, not in the window it came from.
        readonly HashSet<IntPtr> known = new HashSet<IntPtr>();
        void FollowNewWindow()
        {
            if (!OwnHands || AgentWin == IntPtr.Zero) return;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == AgentWin || Native.SameWindow(fg, AgentWin) || Native.ProcName(fg) != Native.ProcName(AgentWin)) return;
            lock (known) { if (known.Contains(fg) || !Native.AppWindows().Contains(fg)) return; known.Add(fg); }
            Log.Write("following the new window \"" + Clip(Native.Title(fg), 60) + "\""); AgentWin = fg;
        }

        // The top-level window under a point: one of the agent window's popups, or the window itself.
        IntPtr TopAt(int x, int y)
        {
            if (!Background) return IntPtr.Zero;
            foreach (IntPtr p in Native.Popups(AgentWin)) if (Native.Contains(p, x, y)) return p;
            return Native.Contains(AgentWin, x, y) ? AgentWin : IntPtr.Zero;
        }

        static readonly string[] Moves = { "click", "doubleclick", "rightclick", "hover", "type", "key", "scroll", "drag" };

        // Null when it can't be done in the background; the caller then borrows the real mouse.
        // Word's page or Excel's grid to post keys and text to, when no dialog or menu of the app is open. Zero otherwise.
        IntPtr OfficeCanvas()
        {
            if (Native.Popups(AgentWin).Any(p => Native.GetWindow(p, 4) != IntPtr.Zero && Native.TakesKeys(p))) return IntPtr.Zero;
            return Native.Canvas(AgentWin);
        }
        bool keyTips; // a bare alt or F10 just went to the real keyboard: the letters after it pick ribbon key tips, so they need it too
        string Bg(string a, Dictionary<string, object> s, int epoch)
        {
            bool slowApp = Slow.Is(AgentWin); // its accessibility answers slowly: skip the routes that ask it questions
            if (a != "key") keyTips = false;
            switch (a)
            {
                case "click": case "doubleclick": case "rightclick":
                {
                    string label; Item it; var p = Locate(s, out label, out it, true);
                    GuardClick(p, label, it, Json.Bool(s, "confirm"), Json.Str(s, "why"));
                    if (it != null) p = Center(it);
                    Check(epoch); Show(it, p);
                    bool right = a == "rightclick"; int times = a == "doubleclick" ? 2 : 1; string how;
                    if (it != null && !right && times == 1 && !slowApp && ButtonClick(it.El, epoch)) return "\"" + Clip(label, 50) + "\"";
                    if (it != null && !right && !slowApp && Press(it.El, times == 2, out how)) { Settle(epoch); return "\"" + Clip(label, 50) + "\""; }
                    IntPtr top = TopAt(p.X, p.Y); if (top == IntPtr.Zero) return null;
                    IntPtr h = Native.ChildAt(top, p.X, p.Y); if (!Native.Postable(h)) { IntPtr pg = Native.PageAt(top, p.X, p.Y); if (pg != IntPtr.Zero) h = pg; }
                    if ((Native.Drawn(h) || Native.Drawn(top)) && !Native.Postable(h)) return null;
                    Native.PostClick(h, p.X, p.Y, right, times); Settle(epoch); return "\"" + Clip(label, 50) + "\"";
                }
                case "type":
                {
                    string text = Json.Str(s, "text").Replace("\r\n", "\n"); bool clear = Json.Bool(s, "clear") || SelectedAll();
                    Item it = null; string label = "";
                    Phase("background type"); if (slowApp) return null; // the real keyboard, without first asking the app where its focus is
                    if (s.ContainsKey("x") && !s.ContainsKey("id")) return null;
                    // No field named, right after a click on a text field: that field. Still there and on screen, or it isn't used.
                    Item clicked = !s.ContainsKey("id") && lastField != null && Safe(() => (object)Center(lastField)) != null ? lastField : null;
                    if (clicked != null) { it = clicked; label = it.Name; Touched = it; Log.Write("type: into the field just clicked, \"" + Clip(label, 40) + "\""); GuardClick(Center(it), label, it, false, Json.Str(s, "why")); }
                    else if (!s.ContainsKey("id")) NotOmnibox(AgentWin, AgentFocus);
                    if (s.ContainsKey("id")) { Locate(s, out label, out it); GuardClick(Center(it), label, it, false, Json.Str(s, "why")); }
                    GuardKeys(text.Contains("\n"), text, Json.Bool(s, "confirm"), false);
                    Check(epoch); if (it != null) Show(it, Center(it));
                    IntPtr h = IntPtr.Zero;
                    try { if (it != null) h = new IntPtr(it.El.Current.NativeWindowHandle); } catch (ElementNotAvailableException) { }
                    if (it == null) h = Native.FocusIn(AgentWin);
                    bool enter = text.EndsWith("\n"); string body = enter ? text.Substring(0, text.Length - 1) : text;
                    if (it == null)
                    {
                        // Word's page or Excel's grid, when that is where the typing goes (not a box or a dialog): posted characters.
                        IntPtr cv = OfficeCanvas(); bool grid = cv != IntPtr.Zero && Native.ProcName(AgentWin) == "excel";
                        if (cv != IntPtr.Zero && (h == cv || h == AgentWin || h == IntPtr.Zero) && !(clear && !grid))
                        {
                            if (clear && grid) Native.PostKey(cv, 0x2E); // Delete: empties the selected cells first
                            Native.PostChars(cv, text, grid, Math.Max(GridOpenMs, 50), Math.Max(GridMoveMs, 40)); // posted keys need a little longer than real ones
                            Settle(epoch, enter ? 200 : 30); return text.Length + " characters";
                        }
                    }
                    bool pick = s.ContainsKey("pick") && Suggesting; // a suggestion list only opens for real key presses, so the quiet ways of setting text are skipped
                    if (!pick && h != IntPtr.Zero && Native.IsEditClass(h) && (Native.Multiline(h) || !body.Contains("\n")))
                    {
                        if (clear) Native.SendText(h, 0x0C, 0, "");
                        else if (it != null) { int n = (int)Native.SendMessage(h, 0x0E, IntPtr.Zero, IntPtr.Zero); Native.SendMessage(h, 0xB1, new IntPtr(n), new IntPtr(n)); }
                        if (!Native.SendText(h, 0xC2, 1, body.Replace("\n", "\r\n"))) return null;
                        if (!Same(Native.Text(h), body)) return null;
                        if (enter) Native.PostKey(h, 0x0D);
                        Settle(epoch, enter ? 200 : 30); return text.Length + " characters";
                    }
                    AutomationElement e = it != null ? it.El : (h != IntPtr.Zero && h != AgentWin ? Safe(() => AutomationElement.FromHandle(h)) : null);
                    if (it == null && e != null && Safe(() => (object)e.Current.ControlType) == (object)ControlType.Document)
                    {
                        // Browsers and new apps keep one window: the field that has focus is inside it.
                        AutomationElement inner = null; var doc = e;
                        Within(() => inner = doc.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.HasKeyboardFocusProperty, true),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit))), 600);
                        if (inner != null) e = inner;
                    }
                    // A field in a web page: a posted click to put the caret there, then posted keystrokes.
                    // No field named: the field that has focus in the page, if there is one.
                    Item into = it ?? FocusedField(e);
                    if (into != null) { string web = WebType(into, body, clear, enter, epoch); if (web != null) return web; }
                    object pat; if (e == null || enter || pick || !e.TryGetCurrentPattern(ValuePattern.Pattern, out pat)) return null;
                    var v = (ValuePattern)pat; if (v.Current.IsReadOnly || e.Current.ControlType == ControlType.Document) return null;
                    string before = clear ? "" : (v.Current.Value ?? "");
                    string had = v.Current.Value ?? ""; bool secret = Safe(() => (object)e.Current.IsPassword) is bool && e.Current.IsPassword;
                    if (!Within(() => v.SetValue(before + body), 3000)) return null;
                    if (!secret)
                    {
                        // Some apps report the new value a moment late. Only redo it with the real keyboard if nothing changed,
                        // or the text would go in twice.
                        string now = had; for (int k = 0; k < 15 && !Same(now, body); k++) { Pause(25, epoch); now = v.Current.Value ?? ""; }
                        if (now == had) return null;
                        if (!Same(now, body)) { Settle(epoch, 30); return text.Length + " characters, but the field reads back as \"" + Clip(now, 80) + "\". Check it before going on."; }
                    }
                    Settle(epoch, 30); return text.Length + " characters";
                }
                case "key":
                {
                    var ch = Native.ParseChord(Json.Str(s, "keys")); int times = Math.Max(1, Math.Min(50, Json.Int(s, "times", 1)));
                    bool tipKey = ch.Count == 1 && ((ch[0] >= 0x30 && ch[0] <= 0x5A) || ch[0] == 0x0D || ch[0] == 0x1B || (ch[0] >= 0x25 && ch[0] <= 0x28));
                    if (keyTips && tipKey) { if (ch[0] == 0x0D || ch[0] == 0x1B) keyTips = false; return null; }
                    keyTips = (ch.Count == 1 && ch[0] == 0x12) || (ch.Count == 2 && ch[0] == 0x12 && ch[1] >= 0x41 && ch[1] <= 0x5A) || (ch.Count == 1 && ch[0] == 0x79);
                    if (keyTips) return null;
                    if (Native.ProcName(AgentWin) == "explorer" && Native.Class(AgentWin) == "CabinetWClass" && !Native.Popups(AgentWin).Any(Native.TakesKeys))
                    {
                        // File Explorer's own window shortcuts work posted to its frame: new folder, up, back and forward. (Its file
                        // list ignores posted keys, so selecting, cut and paste stay on the real keyboard.)
                        string kk = Json.Str(s, "keys").ToLowerInvariant().Replace(" ", "");
                        if (kk == "ctrl+shift+n" || kk == "alt+up" || kk == "alt+left" || kk == "alt+right")
                        {
                            GuardKeys(false, Json.Str(s, "keys"), Json.Bool(s, "confirm"), true);
                            for (int i = 0; i < times; i++) { Check(epoch); if (!Native.PostChord(AgentWin, ch)) return null; }
                            Aimed(Json.Str(s, "keys")); Settle(epoch); return Json.Str(s, "keys") + (times > 1 ? " x" + times : "");
                        }
                    }
                    {
                        // Word and Excel take ctrl shortcuts posted with ctrl held in their own key state; Excel shift ones too.
                        // Tested: Excel ctrl/shift letters, digits, arrows, Home/End, ctrl+a, ctrl+z; Word ctrl+letter (not shift: it moves without selecting).
                        // Copy, cut and paste stay on the real keyboard (not tested), as does anything with alt or the Windows key.
                        IntPtr cv = OfficeCanvas(); string app = cv == IntPtr.Zero ? "" : Native.ProcName(AgentWin);
                        ushort last = ch[ch.Count - 1];
                        bool mods = ch.Take(ch.Count - 1).All(k => k == 0x11 || (k == 0x10 && app == "excel")) && ch.Contains(0x11) || (app == "excel" && ch.Count == 2 && ch[0] == 0x10);
                        bool clip = ch.Contains(0x11) && (last == 'C' || last == 'V' || last == 'X');
                        if (cv == IntPtr.Zero && ch.Count >= 2 && (app.Length > 0 || Native.Canvas(AgentWin) != IntPtr.Zero)) Log.Write("key: " + Json.Str(s, "keys") + " on the real keyboard: a dialog or menu of the app is open: " + string.Join(", ", Native.Popups(AgentWin).Where(p => Native.GetWindow(p, 4) != IntPtr.Zero && Native.TakesKeys(p)).Select(p => Native.Class(p) + " \"" + Native.Title(p) + "\"").ToArray()));
                        IntPtr fo = cv == IntPtr.Zero ? IntPtr.Zero : Native.FocusIn(AgentWin);
                        if (cv != IntPtr.Zero && fo != cv && fo != AgentWin && fo != IntPtr.Zero) { Log.Write("key: " + Json.Str(s, "keys") + " on the real keyboard: the focus is in " + Native.Class(fo)); cv = IntPtr.Zero; }
                        if (cv != IntPtr.Zero && ch.Count >= 2 && mods && !clip && last != 0x10 && last != 0x11 && last != 0x12)
                        {
                            GuardKeys(false, Json.Str(s, "keys"), Json.Bool(s, "confirm"), true);
                            for (int i = 0; i < times; i++) { Check(epoch); if (!Native.PostChord(cv, ch)) { Log.Write("key: couldn't post " + Json.Str(s, "keys") + " in the background"); return null; } }
                            Aimed(Json.Str(s, "keys")); Settle(epoch); return Json.Str(s, "keys") + (times > 1 ? " x" + times : "");
                        }
                    }
                    if (ch.Count != 1 || ch[0] == 0x10 || ch[0] == 0x11 || ch[0] == 0x12 || ch[0] == 0x5B) return null; // chords need the real keyboard
                    IntPtr h = Native.FocusIn(AgentWin); if (h == IntPtr.Zero) h = AgentWin;
                    if (h == AgentWin) { IntPtr cv = OfficeCanvas(); if (cv != IntPtr.Zero) h = cv; }
                    if (!Native.Postable(h) && Native.PostableKey(ch[0])) { IntPtr pg = Native.PageAt(AgentWin); if (pg != IntPtr.Zero) h = pg; }
                    if ((Native.Drawn(h) || Native.Drawn(AgentWin)) && !(Native.Postable(h) && Native.PostableKey(ch[0]))) return null;
                    GuardKeys(ch[0] == 0x0D || ch[0] == 0x20, Json.Str(s, "keys"), Json.Bool(s, "confirm"), true);
                    for (int i = 0; i < times; i++) { Check(epoch); Native.PostKey(h, ch[0]); Thread.Sleep(25); }
                    Aimed(Json.Str(s, "keys")); Settle(epoch); return Json.Str(s, "keys") + (times > 1 ? " x" + times : "");
                }
                case "scroll":
                {
                    string dir = Json.Str(s, "direction"); int amt = Math.Max(1, Math.Min(30, Json.Int(s, "amount", 5)));
                    bool vertical = dir != "left" && dir != "right", forward = dir == "down" || dir == "right";
                    Item it = null; string label; System.Drawing.Point p;
                    bool spot = s.ContainsKey("x") && !s.ContainsKey("id");
                    if (spot && Json.Str(s, "label").Length == 0)
                    {
                        // A bare point is enough for scrolling: it is harmless, and the wheel goes to whatever is under it.
                        p = FromShot(Json.Int(s, "x", -1), Json.Int(s, "y", -1)); Room(p);
                    }
                    else if (s.ContainsKey("id") || s.ContainsKey("x")) p = Locate(s, out label, out it);
                    else { Native.RECT r; Native.GetWindowRect(AgentWin, out r); p = new System.Drawing.Point((r.L + r.R) / 2, (r.T + r.B) / 2); }
                    // At a point in a web page, the wheel is posted there, so the list or panel under the point scrolls
                    // and not the whole page.
                    if (spot)
                    {
                        IntPtr t0 = TopAt(p.X, p.Y), pg0 = t0 == IntPtr.Zero ? IntPtr.Zero : Native.PageAt(t0, p.X, p.Y);
                        if (Native.Postable(pg0)) { for (int i = 0; i < amt; i++) { Check(epoch); Native.PostWheel(pg0, p.X, p.Y, forward ? -120 : 120, !vertical); Thread.Sleep(12); } Settle(epoch); return dir + " " + amt; }
                    }
                    AutomationElement owner; var sp = Scroller(it != null ? it.El : Safe(() => AutomationElement.FromHandle(AgentWin)), vertical, it == null, out owner);
                    IntPtr bar = IntPtr.Zero;
                    if (owner != null) try { bar = new IntPtr(owner.Current.NativeWindowHandle); } catch (ElementNotAvailableException) { }
                    if (bar != IntPtr.Zero && !Native.Drawn(bar))
                    {
                        // Classic lists and edit boxes scroll from a message, instantly.
                        for (int i = 0; i < amt * 3; i++) { Check(epoch); Native.PostMessage(bar, vertical ? 0x115 : 0x114, new IntPtr(forward ? 1 : 0), IntPtr.Zero); }
                        Settle(epoch); return dir + " " + amt;
                    }
                    if (sp != null)
                    {
                        var step = forward ? ScrollAmount.SmallIncrement : ScrollAmount.SmallDecrement;
                        for (int i = 0; i < amt * 3; i++)
                        {
                            Check(epoch);
                            if (!Within(() => { if (vertical) sp.Scroll(ScrollAmount.NoAmount, step); else sp.Scroll(step, ScrollAmount.NoAmount); }, 2000)) break;
                        }
                        Settle(epoch); return dir + " " + amt;
                    }
                    IntPtr top = TopAt(p.X, p.Y); if (top == IntPtr.Zero) return null;
                    IntPtr h = Native.ChildAt(top, p.X, p.Y); if (!Native.Postable(h)) { IntPtr pg = Native.PageAt(top, p.X, p.Y); if (pg != IntPtr.Zero) h = pg; }
                    if ((Native.Drawn(h) || Native.Drawn(top)) && !Native.Postable(h)) return null;
                    for (int i = 0; i < amt; i++) { Check(epoch); Native.PostWheel(h, p.X, p.Y, forward ? -120 : 120, !vertical); Thread.Sleep(12); }
                    Settle(epoch); return dir + " " + amt;
                }
                case "hover":
                {
                    // Posted pointer moves reach classic windows. Web pages drop them (the real cursor is elsewhere), so there it takes
                    // the real mouse and leaves it parked over the item until the next batch, so a menu stays open while the AI looks.
                    string label; Item it; var p = Locate(s, out label, out it, true); if (it != null) p = Center(it);
                    { IntPtr t0 = TopAt(p.X, p.Y); if (t0 != IntPtr.Zero && (Native.Drawn(t0) || Native.PageAt(t0, p.X, p.Y) != IntPtr.Zero)) { parkCursor = true; parkedAt = DateTime.UtcNow; return null; } }
                    IntPtr top = TopAt(p.X, p.Y); if (top == IntPtr.Zero) return null;
                    IntPtr h = Native.ChildAt(top, p.X, p.Y); if (!Native.Postable(h)) { IntPtr pg = Native.PageAt(top, p.X, p.Y); if (pg != IntPtr.Zero) h = pg; }
                    if ((Native.Drawn(h) || Native.Drawn(top)) && !Native.Postable(h)) return null;
                    Check(epoch); Show(it, p); Native.PostMove(h, p.X - 3, p.Y); Pause(30, epoch); Native.PostMove(h, p.X, p.Y); Pause(350, epoch); Settle(epoch, 120); return "\"" + Clip(label, 50) + "\"";
                }
                case "drag":
                {
                    // Only into a page window; elsewhere a drag needs the real mouse.
                    string label; Item it; var p = DragFrom(s, out label, out it); var e = FromShot(Json.Int(s, "to_x", -1), Json.Int(s, "to_y", -1));
                    IntPtr top = TopAt(p.X, p.Y); if (top == IntPtr.Zero || TopAt(e.X, e.Y) != top) return null;
                    IntPtr h = Native.PageAt(top, p.X, p.Y); if (!Native.Postable(h) || Native.PageAt(top, e.X, e.Y) != h) return null;
                    GuardClick(p, label, it, Json.Bool(s, "confirm"), Json.Str(s, "why")); Check(epoch);
                    Native.PostDrag(h, p.X, p.Y, e.X, e.Y, ms => Pause(ms, epoch)); Settle(epoch); return "dragged";
                }
                default: return null;
            }
        }

        // The text field, spinner or combo box that has keyboard focus inside a page, as a listed control would be.
        Item FocusedField(AutomationElement doc)
        {
            if (doc == null) return null; AutomationElement f = null;
            var cond = new AndCondition(new PropertyCondition(AutomationElement.HasKeyboardFocusProperty, true),
                new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Spinner), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)));
            Within(() =>
            {
                var t = Safe(() => (object)doc.Current.ControlType);
                if (t == (object)ControlType.Document) f = doc.FindFirst(TreeScope.Descendants, cond);
                else if (t == (object)ControlType.Edit || t == (object)ControlType.Spinner || t == (object)ControlType.ComboBox) f = doc; // already the field
            }, 600);
            if (f == null) return null;
            try { var c = f.Current; return new Item { El = f, Role = Role(c.ControlType), Name = Clean(c.Name), Box = c.BoundingRectangle, Password = c.IsPassword }; } catch { return null; }
        }

        // Typing into a field of a web page in the background. Null when it isn't one, or nothing arrived (the caller then
        // tries the other ways; nothing was typed, so nothing goes in twice).
        string WebType(Item it, string body, bool clear, bool enter, int epoch)
        {
            if (Native.PostOff || (it.Role != "edit" && it.Role != "combobox" && it.Role != "spinner") || it.Password) { Log.Write("web type: not a text field (" + it.Role + ")"); return null; }
            var p = Center(it); IntPtr top = TopAt(p.X, p.Y); if (top == IntPtr.Zero) { Log.Write("web type: not over the window"); return null; }
            IntPtr pg = Native.PageAt(top, p.X, p.Y); if (!Native.Postable(pg)) { Log.Write("web type: no page window there (" + Native.Class(pg) + ")"); return null; }
            object pat; ValuePattern v = it.El.TryGetCurrentPattern(ValuePattern.Pattern, out pat) ? (ValuePattern)pat : null;
            string had = v == null ? null : Safe(() => v.Current.Value) ?? ""; bool readOnly = v != null && Safe(() => (object)v.Current.IsReadOnly) is bool && v.Current.IsReadOnly;
            typedIn = it;
            Check(epoch); Native.PostClick(pg, p.X, p.Y, false, 1);
            // Characters sent before the page has moved focus to the field go elsewhere: wait for it (at most 200 ms; a window
            // in the background may never report focus, and a dropped first letter is put back below anyway).
            for (int k = 0; k < 10; k++) { bool f = false; try { f = it.El.Current.HasKeyboardFocus; } catch (ElementNotAvailableException) { return null; } if (f) break; Pause(20, epoch); }
            Pause(120, epoch); // the page reports focus a moment before it sends keys to the field
            // Chrome drops the first character posted to a page in a window that isn't active, unless a key came first.
            // Shift down and up types nothing and wakes it.
            Native.PostKey(pg, 0x10); Pause(20, epoch);
            if (clear && v != null && !Within(() => v.SetValue(""), 1500)) return null;
            if (!clear) Native.PostKey(pg, 0x23); // End: add to what is there
            Native.PostChars(pg, body, ms => Pause(ms, epoch));
            string now = had;
            // Read back until the field shows the text. Text that arrived whole but for its first letter (see below) isn't
            // waited on any longer once it has held still for a few looks.
            string tail = body.Length > 1 ? Regex.Replace(body.Substring(1), @"\s+", "") : null; int lostFirst = 0;
            if (v != null) for (int k = 0; k < 24 && !Same(now, body) && lostFirst < 4; k++) { Pause(25, epoch); now = Safe(() => v.Current.Value) ?? ""; lostFirst = tail != null && Regex.Replace(now, @"\s+", "") == tail ? lostFirst + 1 : 0; }
            // Only the first letter lost (Chrome sometimes drops it): put it back the same way, at the start.
            if (v != null && body.Length > 0 && !Same(now, body) && (clear || had.Length == 0) && Regex.Replace(now, @"\s+", "") == Regex.Replace(body.Substring(1), @"\s+", ""))
            {
                Native.PostKey(pg, 0x24); Pause(20, epoch); Native.PostChars(pg, body.Substring(0, 1), ms => Pause(ms, epoch)); Native.PostKey(pg, 0x23);
                for (int k = 0; k < 12 && !Same(now, body); k++) { Pause(20, epoch); now = Safe(() => v.Current.Value) ?? ""; }
                Log.Write("web type: first letter put back" + (Same(now, body) ? "" : ", still \"" + Clip(now, 40) + "\""));
            }
            // The field reads as before, or empty: the page takes the keys itself (a terminal, a game, a custom editor).
            // Setting the value on top would type it twice, so say so and let the AI look.
            if (v != null && body.Length > 0 && (now == had || now.Length == 0))
            {
                Log.Write("web type: field unchanged" + (readOnly ? " (read only)" : "")); if (enter) Native.PostKey(pg, 0x0D); Settle(epoch, 120);
                if (readOnly) return body.Length + " characters typed, but this field is read only and takes no typing: it still reads \"" + Clip(now, 60) + "\". Clicking it has opened its picker if it has one; use that. Check the screen before going on.";
                return body.Length + " characters typed, but the field still reads \"" + Clip(now, 60) + "\": the page may take keys itself. Check the screen before going on.";
            }
            if (v != null && !Same(now, body)) Log.Write("web type: read back \"" + Clip(now, 40) + "\""); // reported below; masks and formatters change text on purpose
            if (enter) { Native.PostKey(pg, 0x0D); Settle(epoch, 200); } else Settle(epoch, 60);
            string n = body.Length + (enter ? 1 : 0) + " characters";
            return v == null || Same(now, body) ? n : n + ", but the field reads back as \"" + Clip(now, 80) + "\". Check it before going on.";
        }

        // Classic buttons and check boxes take a click message straight away; Automation can hang on them for seconds.
        bool ButtonClick(AutomationElement e, int epoch)
        {
            IntPtr own; object p; ToggleState before = ToggleState.Indeterminate; bool toggles;
            try
            {
                own = new IntPtr(e.Current.NativeWindowHandle);
                if (own == IntPtr.Zero || Native.Class(own).IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) < 0) return false;
                toggles = e.TryGetCurrentPattern(TogglePattern.Pattern, out p); if (toggles) before = ((TogglePattern)p).Current.ToggleState;
            }
            catch (ElementNotAvailableException) { return false; }
            Native.PostMessage(own, 0xF5, IntPtr.Zero, IntPtr.Zero); // BM_CLICK
            if (!toggles) { Settle(epoch); return true; }
            for (int i = 0; i < 25; i++) { try { if (((TogglePattern)p).Current.ToggleState != before) { Settle(epoch); return true; } } catch (ElementNotAvailableException) { return true; } Pause(20, epoch); }
            return false; // did not take; Automation next
        }

        static bool InMenu(AutomationElement e)
        {
            try
            {
                var w = TreeWalker.ControlViewWalker; var a = w.GetParent(e);
                for (int i = 0; i < 6 && a != null; i++, a = w.GetParent(a)) { var t = a.Current.ControlType; if (t == ControlType.Menu || t == ControlType.MenuItem) return true; if (t == ControlType.Window) return false; }
            }
            catch (ElementNotAvailableException) { }
            return false;
        }
        // Presses a control the way its app expects, through UI Automation. False when it has no such action.
        static bool Press(AutomationElement e, bool twice, out string how)
        {
            how = ""; object p; ControlType ct;
            try { ct = e.Current.ControlType; } catch (ElementNotAvailableException) { return false; }
            bool item = ct == ControlType.ListItem || ct == ControlType.TreeItem || ct == ControlType.DataItem || ct == ControlType.TabItem || ct == ControlType.RadioButton;
            if (twice) { if (item && e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) { how = "invoke"; return Within(((InvokePattern)p).Invoke, 800); } return false; }
            if (item && ct == ControlType.ListItem && InMenu(e))
            {
                // A choice in an open menu, such as Excel's Freeze Panes gallery: Select only highlights it, so run it, or else
                // leave it to a real click.
                if (e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) { how = "invoke"; return Within(((InvokePattern)p).Invoke, 800); }
                return false;
            }
            if (item && e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p))
            {
                // Some apps answer Select seconds late but update at once: stop waiting as soon as it shows as selected.
                var sel = (SelectionItemPattern)p; how = "select"; var t = Task.Run((Action)sel.Select);
                for (int i = 0; i < 16; i++)
                {
                    if (t.Wait(50)) return !t.IsFaulted;
                    try { if (sel.Current.IsSelected) return true; } catch (ElementNotAvailableException) { return true; }
                }
                return true;
            }
            if (e.TryGetCurrentPattern(TogglePattern.Pattern, out p) && ct != ControlType.Button) { how = "toggle"; return Within(((TogglePattern)p).Toggle, 800); }
            if (e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) { how = "invoke"; return Within(((InvokePattern)p).Invoke, 800); }
            if (e.TryGetCurrentPattern(TogglePattern.Pattern, out p)) { how = "toggle"; return Within(((TogglePattern)p).Toggle, 800); }
            if (e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out p))
            {
                var x = (ExpandCollapsePattern)p; how = "expand";
                return Within(() => { if (x.Current.ExpandCollapseState == ExpandCollapseState.Expanded) x.Collapse(); else x.Expand(); }, 800);
            }
            return false;
        }

        // The control (or one around it) that scrolls the way asked.
        static ScrollPattern Scroller(AutomationElement e, bool vertical, bool search, out AutomationElement owner)
        {
            owner = null; if (e == null) return null;
            try
            {
                for (var x = e; x != null; x = TreeWalker.ControlViewWalker.GetParent(x))
                {
                    object p; if (x.TryGetCurrentPattern(ScrollPattern.Pattern, out p)) { var sp = (ScrollPattern)p; if (vertical ? sp.Current.VerticallyScrollable : sp.Current.HorizontallyScrollable) { owner = x; return sp; } }
                    if (search) break;
                }
                if (search)
                {
                    var cond = new PropertyCondition(vertical ? ScrollPattern.VerticallyScrollableProperty : ScrollPattern.HorizontallyScrollableProperty, true);
                    var f = e.FindFirst(TreeScope.Descendants, cond); object q;
                    if (f != null && f.TryGetCurrentPattern(ScrollPattern.Pattern, out q)) { owner = f; return (ScrollPattern)q; }
                }
            }
            catch (ElementNotAvailableException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        // Runs an Automation call that may wait on the app (a button that opens a dialog). Past the timeout it is taken as done.
        static bool Within(Action a, int ms)
        {
            var t = Task.Run(a);
            try { t.Wait(ms); return true; }
            catch (AggregateException x) { Log.Write("automation: " + x.InnerException.Message); return false; }
        }
        static T Safe<T>(Func<T> f) where T : class { try { return f(); } catch { return null; } }
        static bool Same(string got, string want)
        {
            string w = Regex.Replace(want, @"\s+", ""); return w.Length == 0 || Regex.Replace(got ?? "", @"\s+", "").Contains(w);
        }

        // The real mouse and keyboard, lent for the rest of a batch of steps: taken once the user pauses, and given back
        // when the batch ends (GiveBack). Between steps the user can still use them; the next step then waits for a pause
        // and brings the agent window forward again. Taking it per step made the windows flash back and forth.
        bool lent; IntPtr lentUser; Native.POINT lentCursor; DateTime lentAt;
        DateTime parkedAt; // when a hover last left the real cursor over a web page
        bool parkCursor; // a hover in this batch: keep the real cursor (and the window) as they are until the next batch ends
        string Borrow(Func<string> f, int epoch)
        {
            var sw = Stopwatch.StartNew();
            while (((DateTime.UtcNow - Native.LastPhysical).TotalMilliseconds < 700 && sw.ElapsedMilliseconds < 5000) || (UserBusy != null && UserBusy())) Pause(50, epoch);
            Phase("waited for the user " + sw.ElapsedMilliseconds + " ms, borrowing at");
            IntPtr mine = Native.Popups(AgentWin).FirstOrDefault(h => Native.GetWindow(h, 4) != IntPtr.Zero); if (mine == IntPtr.Zero) mine = AgentWin;
            if (!lent) { Native.GetCursorPos(out lentCursor); lentUser = Native.GetForegroundWindow(); lentAt = DateTime.UtcNow; lent = true; BorrowCount++; }
            Borrowing = true; approved = true;
            try
            {
                IntPtr fg = Native.GetForegroundWindow();
                // Already in front, or one of its menus is: leave it, or the menu closes.
                if (fg != AgentWin && fg != mine && !Native.SameWindow(fg, AgentWin) && !Native.Focus(mine)) throw new StepException("Windows would not bring the window forward.");
                if (!Native.InputReady(mine, 800)) throw new StepException("The window came forward but didn't take the keyboard in time, so nothing was typed or clicked. Try again.");
                Phase("window forward"); return f() + " (used the real mouse and keyboard)";
            }
            finally { approved = false; Borrowing = false; }
        }
        // End of a batch: the user's window and cursor go back, unless the user has taken over in the meantime.
        void GiveBack()
        {
            if (parkCursor) { parkCursor = false; if (lent) { Log.Write("cursor left parked after a hover"); return; } }
            if (!lent) return; lent = false;
            try
            {
                bool userMoved = Native.LastPhysical > lentAt; IntPtr fg = Native.GetForegroundWindow();
                bool ours = fg == AgentWin || Native.GetWindow(fg, 4) == AgentWin;
                if (ours && lentUser != IntPtr.Zero && lentUser != AgentWin && Native.IsWindow(lentUser)) Native.Focus(lentUser);
                if (!userMoved) Native.Move(lentCursor.X, lentCursor.Y);
            }
            catch (StepException) { }
        }

        // What is inside the agent window that has keyboard focus, for the screen list.
        AutomationElement AgentFocus()
        {
            IntPtr h = Native.FocusIn(AgentWin);
            if (h != IntPtr.Zero && h != AgentWin) return Safe(() => AutomationElement.FromHandle(h));
            var f = Focused(); // the app may keep focus inside one window (browsers): only use it when that is the agent window
            try { if (f != null && Native.GetAncestor(new IntPtr(f.Current.NativeWindowHandle), 2) == AgentWin) return f; } catch { }
            return null;
        }

        // The agent window as it looks, even behind other windows.
        public Bitmap WindowShot(IntPtr w, out System.Drawing.Point origin)
        {
            Native.RECT r; origin = System.Drawing.Point.Empty;
            if (!Native.GetWindowRect(w, out r) || r.R - r.L < 20 || r.B - r.T < 20 || Native.Minimized(w)) return null;
            origin = new System.Drawing.Point(r.L, r.T);
            var b = new Bitmap(r.R - r.L, r.B - r.T);
            using (var g = Graphics.FromImage(b))
            {
                Paint(g, w, r, r);
                foreach (IntPtr p in Native.Popups(w)) { Native.RECT pr; if (Native.GetWindowRect(p, out pr)) Paint(g, p, pr, r); }
            }
            // A black image means the app can't be captured this way.
            for (int i = 1; i < 10; i++) { var c = b.GetPixel(b.Width * i / 10, b.Height * i / 10); if (c.R + c.G + c.B > 0) return b; }
            b.Dispose(); return null;
        }
        static void Paint(Graphics g, IntPtr w, Native.RECT r, Native.RECT into)
        {
            using (var part = new Bitmap(Math.Max(1, r.R - r.L), Math.Max(1, r.B - r.T)))
            {
                using (var pg = Graphics.FromImage(part)) { IntPtr dc = pg.GetHdc(); try { Native.PrintWindow(w, dc, 2); } finally { pg.ReleaseHdc(dc); } }
                g.DrawImage(part, r.L - into.L, r.T - into.T);
            }
        }
    }
}
