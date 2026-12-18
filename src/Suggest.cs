using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace Apex
{
    // Fields that offer suggestions as you type (cities, addresses, search boxes). After typing into one, Apex waits for
    // the list, says what it offers, and with "pick" on the step chooses an entry, all in the same batch. Without this the
    // AI moved on before the list showed, and the open list then covered the next field: its click landed on the list.
    partial class Desktop
    {
        Item typedIn;                                     // the field the current type step typed into, when it is known
        HashSet<string> listBefore;                       // list entries that were by the field before the step touched it
        System.Windows.Rect openList;                     // a suggestion list left open by the last type step, in screen pixels
        Item openFor;                                     // the field it belongs to
        readonly HashSet<string> suggesters = new HashSet<string>(); // fields that showed a list before, in this session
        // A plain search box isn't a hint: many suggest nothing, and waiting on each would slow every search down. One
        // that does suggest says so in its ARIA properties.
        static readonly Regex SuggestHint = new Regex(@"autocomplete|typeahead|combobox|suggest", IC);
        static readonly ControlType[] Options = { ControlType.ListItem, ControlType.MenuItem, ControlType.DataItem, ControlType.TreeItem };
        public bool Suggesting = true; // tests: false types as before, without waiting for lists

        // The text field the last step clicked, for a type step that follows without naming a field: in a window that
        // isn't in front, the app often doesn't say which field has focus, and the typing would need the real keyboard.
        Item lastField;
        void NoteField(string a, Dictionary<string, object> s)
        {
            if (a == "click" && Touched != null && (Touched.Role == "edit" || Touched.Role == "spinner") && !Touched.Password) lastField = Touched;
            // Select-all leaves the focus where it is; any other key (tab, enter, arrows) may move it.
            else if (a != "wait" && !(a == "key" && Json.Str(s, "keys").Replace(" ", "").ToLowerInvariant() == "ctrl+a")) lastField = null;
        }
        string FieldKey(Item it) { return Native.Title(Target()) + "|" + it.Role + "|" + it.Name; }
        bool OnWeb() { return Browsers.Contains(Native.ProcName(Target())) || Native.PageAt(Target()) != IntPtr.Zero; }

        // The page marks the field as one with suggestions (ARIA, or the names its widget gives it), or it showed a list before.
        bool Suggests(Item it)
        {
            if (it == null || it.Password) return false;
            if (it.Role == "combobox" || suggesters.Contains(FieldKey(it))) return true;
            bool yes = false;
            Within(() =>
            {
                try
                {
                    var c = it.El.Current; string aria = Aria == null ? "" : it.El.GetCurrentPropertyValue(Aria, true) as string ?? "";
                    yes = Regex.IsMatch(aria, @"autocomplete=(list|both)|haspopup=(true|listbox|menu|grid|tree)", IC) || SuggestHint.IsMatch(c.ClassName ?? "") || SuggestHint.IsMatch(c.AutomationId ?? "");
                }
                catch (ElementNotAvailableException) { } catch (InvalidOperationException) { }
            }, 300);
            return yes;
        }

        // Before a type step touches its field: which list entries are already by it. A list that only just closed can
        // still be reported for a moment, and must not be taken for the one the typing opens.
        void NoteListBefore(Dictionary<string, object> s)
        {
            listBefore = null; Item f;
            if (!Suggesting || !s.ContainsKey("id") || !items.TryGetValue(Json.Int(s, "id", -1), out f)) return;
            if (!s.ContainsKey("pick") && !(OnWeb() && Suggests(f))) return;
            listBefore = new HashSet<string>(ListBy(f, PageOf(f), new HashSet<string>()).Select(EntryKey));
        }
        static string EntryKey(Item i) { return i.Key ?? (i.Role + "|" + i.Name + "|" + (int)i.Box.X + "," + (int)i.Box.Y); }

        // The page the field is in. Null when it isn't in one (the whole window is searched then).
        AutomationElement PageOf(Item field)
        {
            AutomationElement root = null;
            Within(() => { try { var walk = TreeWalker.ControlViewWalker; var e = field.El; for (int i = 0; i < 40 && e != null; i++) { if (e.Current.ControlType == ControlType.Document) { root = e; break; } e = walk.GetParent(e); } } catch { } }, 600);
            return root;
        }

        // List entries on screen beside the field (over it in width, within a list's reach above or below) that aren't in known.
        List<Item> ListBy(Item field, AutomationElement page, HashSet<string> known)
        {
            var now = new List<Item>(); IntPtr w = Target();
            var f = field.Box; try { var live = field.El.Current.BoundingRectangle; if (!live.IsEmpty) f = live; } catch { }
            var cond = new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new OrCondition(Options.Select(k => (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, k)).ToArray()));
            Within(() =>
            {
                var all = new List<AutomationElement>(); if (page != null) all.Add(page); else { var top = Safe(() => AutomationElement.FromHandle(w)); if (top != null) all.Add(top); }
                foreach (IntPtr p in Native.Popups(w)) { var pe = Safe(() => AutomationElement.FromHandle(p)); if (pe != null) all.Add(pe); } // a browser's own drop-down list is a window of its own
                var cr = new CacheRequest(); cr.TreeFilter = Automation.ControlViewCondition; cr.Add(AutomationElement.NameProperty); cr.Add(AutomationElement.ControlTypeProperty); cr.Add(AutomationElement.BoundingRectangleProperty);
                foreach (var r in all)
                {
                    AutomationElementCollection got; try { using (cr.Activate()) got = r.FindAll(TreeScope.Descendants, cond); } catch (ElementNotAvailableException) { continue; } catch (InvalidOperationException) { continue; }
                    foreach (AutomationElement e in got)
                    {
                        var c = e.Cached; var b = c.BoundingRectangle; string name = Clean(c.Name); if (name.Length == 0 || b.IsEmpty || b.Width < 4 || b.Height < 4) continue;
                        if (b.Right < f.Left - 40 || b.Left > f.Right + 40 || b.Top < f.Top - 420 || b.Bottom > f.Bottom + 520) continue;
                        string role = Role(c.ControlType), key = null; int[] rt = null; try { rt = e.GetRuntimeId(); } catch { }
                        if (rt != null && rt.Length > 0) key = string.Join(".", rt) + "|" + role + "|" + name;
                        var it = new Item { El = e, Role = role, Name = name, Box = b, Key = key, Order = 100000 + now.Count };
                        if (known.Contains(EntryKey(it)) || known.Contains(role + "|" + name + "|" + (int)b.X + "," + (int)b.Y)) continue;
                        now.Add(it);
                    }
                }
            }, 1500);
            return now;
        }

        // The entries of a list that opened by the field since the last control list was read. Empty when none did in time.
        List<Item> Suggestions(Item field, int cap, int epoch)
        {
            var found = new List<Item>(); var page = PageOf(field); var sw = Stopwatch.StartNew(); string last = null; bool early = false, first = true;
            var known = new HashSet<string>(items.Values.Where(i => !i.Far).Select(EntryKey));
            while (true)
            {
                Check(epoch); var now = ListBy(field, page, known); string sig = string.Join("\n", now.Select(EntryKey).ToArray());
                // A list already there the moment the typing ended may answer an earlier key press (pages wait a moment
                // before they look up what was typed, then swap the list). It is trusted only once it has outlasted that wait.
                if (first) { early = now.Count > 0; first = false; }
                // Exactly what was there before the step: a list that is still closing, or one the typing didn't change.
                // It is given until the end of the wait to change or go.
                bool asBefore = listBefore != null && now.Count > 0 && now.All(i => listBefore.Contains(EntryKey(i)));
                if (Program.Verbose) Log.Write("suggest look at " + sw.ElapsedMilliseconds + " ms: " + now.Count + (asBefore ? " as before" : "") + " [" + string.Join(" | ", now.Take(3).Select(EntryKey).ToArray()) + "] before=[" + (listBefore == null ? "-" : string.Join(" | ", listBefore.Take(3).ToArray())) + "]");
                if (sw.ElapsedMilliseconds >= cap) { found = now; break; }
                if (now.Count > 0 && !asBefore && sig == last && (!early || sw.ElapsedMilliseconds >= 400)) { found = now; break; } // shown, and the same on a second look: it has finished filling
                last = asBefore ? null : sig;
                Pause(now.Count > 0 ? 50 : 70, epoch);
            }
            Log.Write("suggestions: " + found.Count + " after " + sw.ElapsedMilliseconds + " ms" + (found.Count > 0 ? " (\"" + Clip(found[0].Name, 40) + "\"" + (found.Count > 1 ? ", ..." : "") + ")" : ""));
            return found;
        }

        static string Plain(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim(); }
        // The entry meant by the words given: the same text, then one that starts with it or holds it as a whole word, holds it at all, or holds all its words.
        // Nothing given: the first entry.
        static Item Choose(List<Item> list, string want)
        {
            string w = Plain(want); if (w.Length == 0) return list[0];
            var words = w.Split(' ');
            // A whole word beats the start of a longer one: "ABE" means "Allentown, PA (ABE)", not "Aberdeen, SD (ABR)".
            string raw = Regex.Escape(want.Trim()), edge = @"(?![\p{L}\p{N}])", lead = @"(?<![\p{L}\p{N}])";
            return list.FirstOrDefault(i => Plain(i.Name) == w)
                ?? list.FirstOrDefault(i => Regex.IsMatch(i.Name.TrimStart(), "^" + raw + edge, IC))
                ?? list.FirstOrDefault(i => Regex.IsMatch(i.Name, lead + raw + edge))
                ?? list.FirstOrDefault(i => Plain(i.Name).StartsWith(w))
                ?? list.FirstOrDefault(i => Regex.IsMatch(i.Name, lead + raw + edge, IC)) ?? list.FirstOrDefault(i => Plain(i.Name).Contains(w))
                ?? list.FirstOrDefault(i => { var have = Plain(i.Name).Split(' '); return words.All(x => have.Contains(x)); })
                ?? list.FirstOrDefault(i => { string have = Plain(i.Name); return words.All(x => have.Contains(x)); });
        }
        static string Offer(List<Item> list) { return string.Join(" | ", list.Take(6).Select(i => "\"" + Clip(i.Name, 44) + "\"").ToArray()) + (list.Count > 6 ? " (and " + (list.Count - 6) + " more)" : ""); }

        // Called after a type step put its text in. r is that step's result so far.
        string AfterTyping(Dictionary<string, object> s, string r, int epoch)
        {
            bool wants = s.ContainsKey("pick"); string pick = Json.Str(s, "pick"); if (pick.ToLowerInvariant() == "true") pick = "";
            if (!Suggesting || r == null) return r;
            if (Json.Str(s, "text").EndsWith("\n")) return r; // Enter was pressed: whatever list there was is gone
            if (r.Contains("before going on")) return r;       // the text didn't go in as meant; the AI looks first
            Item field = typedIn ?? Touched;
            if (field == null && wants) field = FocusedField(Background ? AgentFocus() : Focused());
            if (field == null) return wants ? r + ", but Apex couldn't tell which field has the list, so nothing was picked. Check it before going on." : r;
            if (!wants && !(OnWeb() && Suggests(field))) return r;
            Phase("typed"); var list = Suggestions(field, wants ? 1600 : 420, epoch); Phase("suggestions read");
            if (list.Count == 0) return wants ? r + ", but no suggestion list opened, so nothing was picked. Check the field before going on." : r;
            suggesters.Add(FieldKey(field));
            if (!wants)
            {
                // Left open for the AI to see. A later step in this batch aimed at something under it is stopped (ListInTheWay).
                var box = list[0].Box; foreach (var i in list) box.Union(i.Box); openList = box; openFor = field;
                return r + "; a suggestion list opened: " + Offer(list) + ". If this field needs one of them chosen, click it, or type with pick.";
            }
            var hit = Choose(list, pick);
            if (hit == null) return r + ", but none of the suggestions matches \"" + Clip(pick, 40) + "\". The list offers: " + Offer(list) + ". Check it before going on: click the one you mean.";
            int id = nextId++; items[id] = hit; var click = new Dictionary<string, object> { { "do", "click" }, { "id", id } };
            Before(); string how = null;
            if (Background) { how = Bg("click", click, epoch); if (how == null) { Log.Write("borrowed for click in " + Native.ProcName(AgentWin) + ": a suggestion"); how = Borrow(() => Act("click", click, epoch), epoch); } }
            else how = Act("click", click, epoch);
            string shows = null; try { object vp; if (field.El.TryGetCurrentPattern(ValuePattern.Pattern, out vp)) shows = ((ValuePattern)vp).Current.Value; } catch { }
            Log.Write("picked suggestion \"" + Clip(hit.Name, 50) + "\" of " + list.Count + (shows != null ? "; the field shows \"" + Clip(shows, 50) + "\"" : ""));
            return r + ", then picked \"" + Clip(hit.Name, 60) + "\"" + (list.Count > 1 ? " from " + list.Count + " suggestions" : "") + (shows != null && shows.Length > 0 ? " (the field now shows \"" + Clip(shows, 60) + "\")" : "");
        }

        // A suggestion list is still open from the last type step, and this step is aimed at something from before it opened
        // that the list now covers: its click would land on the list. The step is refused, with what to do instead.
        void ListInTheWay(string a, Dictionary<string, object> s)
        {
            if (openList.IsEmpty) return; var box = openList; var field = openFor;
            if (a == "key" || a == "wait" || a == "scroll") return; // working in the list, or not touching anything
            openList = System.Windows.Rect.Empty; openFor = null;
            System.Windows.Point at; Item it;
            if (s.ContainsKey("id"))
            {
                if (!items.TryGetValue(Json.Int(s, "id", -1), out it) || it.Order >= 100000 || it == field) return; // found by name just now: it may be one of the suggestions
                at = new System.Windows.Point(it.Box.X + it.Box.Width / 2, it.Box.Y + it.Box.Height / 2);
            }
            else if (s.ContainsKey("x")) { System.Drawing.Point p; try { p = FromShot(Json.Int(s, "x", -1), Json.Int(s, "y", -1)); } catch (StepException) { return; } at = new System.Windows.Point(p.X, p.Y); }
            else return;
            if (!box.Contains(at)) return;
            Log.Write("step refused: the open suggestion list covers its target");
            throw new StepException("The suggestion list that opened under \"" + Clip(field.Name.Length > 0 ? field.Name : field.Role, 40) + "\" is still open and covers this control, so nothing was done here. Choose a suggestion (click it, or type again with pick), or press escape to close the list, then go on.");
        }
    }
}
