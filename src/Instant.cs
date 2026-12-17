using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Apex
{
    // Short commands that need no AI: "scroll down", "next tab", "zoom in", "press ctrl+t", "type hello", "open Chrome", "again".
    // They become ordinary steps and run through Desktop.Run, so the permission mode and own cursor apply as usual.
    // Anything that doesn't match exactly goes to the model.
    class Instant
    {
        public Func<string, bool> IsApp, IsWindow;  // set by the app: an installed app by that name, an open window with that in its title
        List<object> last; string lastWhat; DateTime lastAt;
        const RegexOptions IC = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        static Dictionary<string, object> Key(string keys, string why) { return Json.D("do", "key", "keys", keys, "why", why); }
        static List<object> One(Dictionary<string, object> s) { return new List<object> { s }; }

        // Fixed phrases and their keys. "this|the" and the like are stripped first.
        static readonly string[][] Keys = {
            new[] { @"(go to |switch to )?(the )?next tab|tab (right|forward)", "ctrl+tab", "Next tab" },
            new[] { @"(go to |switch to )?(the )?(previous|last|prior) tab|tab (left|back)", "ctrl+shift+tab", "Previous tab" },
            new[] { @"(open |make )?(a )?new tab", "ctrl+t", "New tab" },
            new[] { @"close (this |the |that )?tab", "ctrl+w", "Closed the tab" },
            new[] { @"(re ?open|bring back|restore) (the )?(closed |last )?tab", "ctrl+shift+t", "Reopened the tab" },
            new[] { @"zoom in|make (it|this|everything) bigger|bigger", "ctrl+=", "Zoomed in" },
            new[] { @"zoom out|make (it|this|everything) smaller|smaller", "ctrl+-", "Zoomed out" },
            new[] { @"(reset (the )?zoom|actual size|normal size|zoom (to )?100( percent|%)?)", "ctrl+0", "Reset the zoom" },
            new[] { @"(go )?back|previous page|back a page", "alt+left", "Went back" },
            new[] { @"(go )?forward|next page|forward a page", "alt+right", "Went forward" },
            new[] { @"(refresh|reload)( (the |this )?page)?", "f5", "Refreshed" },
            new[] { @"undo( that)?", "ctrl+z", "Undid it" },
            new[] { @"redo( that)?", "ctrl+y", "Redid it" },
            new[] { @"copy( (that|this|it))?", "ctrl+c", "Copied" },
            new[] { @"paste( (that|this|it))?", "ctrl+v", "Pasted" },
            new[] { @"cut( (that|this|it))?", "ctrl+x", "Cut" },
            new[] { @"select (all|everything)", "ctrl+a", "Selected all" },
            new[] { @"save( (that|this|it|the file|the document))?", "ctrl+s", "Saved" },
            new[] { @"(go )?(to )?(the )?(top|start) of (the )?(page|document)|scroll to (the )?(top|start)|go to (the )?top", "ctrl+home", "Went to the top" },
            new[] { @"(go )?(to )?(the )?(bottom|end) of (the )?(page|document)|scroll to (the )?(bottom|end)|go to (the )?bottom", "ctrl+end", "Went to the bottom" },
            new[] { @"page down", "pagedown", "Page down" },
            new[] { @"page up", "pageup", "Page up" },
            new[] { @"(go )?full ?screen|exit full ?screen", "f11", "Toggled full screen" },
            new[] { @"show (me )?(the )?desktop|minimi[sz]e everything", "win+d", "Showed the desktop" },
        };

        static readonly Dictionary<string, int> Numbers = new Dictionary<string, int> {
            {"one",1},{"once",1},{"two",2},{"twice",2},{"three",3},{"four",4},{"five",5},{"six",6},{"seven",7},{"eight",8},{"nine",9},{"ten",10},{"fifteen",15},{"twenty",20} };
        static int Count(string s, int def) { int n; if (string.IsNullOrEmpty(s)) return def; s = s.Trim().ToLowerInvariant(); if (int.TryParse(s, out n)) return n; return Numbers.TryGetValue(s, out n) ? n : def; }

        // Speech recognition adds capitals and a full stop, and people add "please".
        static string Tidy(string t)
        {
            t = t.Trim().Trim('.', '!', '?', ',', ' ');
            t = Regex.Replace(t, @"^(ok(ay)?|hey|please|can you|could you|would you|now|and|just|then)[, ]+", "", IC);
            t = Regex.Replace(t, @"^(please|can you|could you|now|just)[, ]+", "", IC);
            t = Regex.Replace(t, @"[, ]+(please|for me|now|thanks|thank you)$", "", IC);
            return Regex.Replace(t, @"\s+", " ").Trim().Trim('.', '!', '?', ',', ' ');
        }

        // Steps for the command, or null when it is for the model. what: the result in a few words.
        public List<object> Match(string said, out string what)
        {
            what = null; var r = Find(Tidy(said), out what);
            if (what == "again") what = lastWhat;
            if (r != null) { last = r; lastWhat = what; lastAt = DateTime.UtcNow; }
            return r;
        }

        List<object> Find(string t, out string what)
        {
            what = null; Match m;
            if (t.Length == 0 || t.Length > 120) return null;

            // "again", "a little more": the last instant command, within 20 seconds.
            m = Regex.Match(t, @"^((do (it|that) )?again|more|(a )?(little|bit|tiny bit) more|once more|one more time|keep (going|scrolling)|(scroll )?(some )?more)$", IC);
            if (m.Success)
            {
                if (last == null || (DateTime.UtcNow - lastAt).TotalSeconds > 20) return null;
                lastAt = DateTime.UtcNow; what = "again";
                var s = new Dictionary<string, object>((Dictionary<string, object>)last[0]);
                if (Regex.IsMatch(t, "little|bit", IC) && Json.Str(s, "do") == "scroll") s["amount"] = Math.Max(1, Json.Int(s, "amount", 5) / 2);
                return One(s);
            }

            // Scrolling.
            m = Regex.Match(t, @"^(scroll|go|move|page) (up|down|left|right)(( by)? (a (little|bit)|a little bit|slightly|a tiny bit|a lot|lots|loads|way|much more|(\d+|\w+)( times| clicks| notches)?))?$", IC);
            if (m.Success && !(m.Groups[1].Value.ToLowerInvariant() == "page" && (m.Groups[2].Value == "left" || m.Groups[2].Value == "right")))
            {
                string dir = m.Groups[2].Value.ToLowerInvariant(), how = m.Groups[5].Value.ToLowerInvariant();
                if (m.Groups[1].Value.ToLowerInvariant() == "page") { what = "Page " + dir; return One(Key(dir == "down" ? "pagedown" : "pageup", what)); }
                int amt = how.Length == 0 ? 5 : Regex.IsMatch(how, "little|bit|slightly|tiny") ? 2 : Regex.IsMatch(how, "lot|lots|loads|way|much") ? 15 : Count(m.Groups[7].Value, -1);
                if (amt < 1) return null; amt = Math.Min(30, amt);
                what = "Scrolled " + dir; return One(Json.D("do", "scroll", "direction", dir, "amount", amt, "why", what));
            }

            // Fixed shortcuts.
            foreach (var k in Keys)
                if (Regex.IsMatch(t, "^(" + k[0] + ")$", IC)) { what = k[2]; return One(Key(k[1], k[2])); }

            // "press ctrl t", "hit enter twice", "press the escape key".
            m = Regex.Match(t, @"^(press|hit|push|tap) (the )?(.+?)( key| keys| button)?( (\d+|\w+) times| twice)?$", IC);
            if (m.Success)
            {
                string keys = m.Groups[3].Value.ToLowerInvariant();
                keys = Regex.Replace(keys, @"\b(control)\b", "ctrl"); keys = Regex.Replace(keys, @"\b(the|key)\b", " ");
                keys = Regex.Replace(keys, @"\b(page) (up|down)\b", "page$2"); keys = Regex.Replace(keys, @"\bf (\d+)\b", "f$1");
                keys = Regex.Replace(keys.Trim(), @"\s*(\+|\bplus\b|\band\b|\s)\s*", "+").Trim('+');
                int times = m.Groups[5].Value.Trim() == "twice" ? 2 : Count(m.Groups[6].Value, 1);
                if (keys.Length == 0 || times < 1 || times > 50) return null;
                try { Native.ParseChord(keys); } catch (StepException) { return null; }
                what = "Pressed " + keys + (times > 1 ? " x" + times : "");
                var s = Key(keys, what); if (times > 1) s["times"] = times; return One(s);
            }

            // "type hello world", "type 'see you at 5, ok' and press enter". Unquoted text only when it's short and isn't a writing task.
            m = Regex.Match(t, @"^(type|write|enter)( in| out)? (.+?)(,? (and|then) (press|hit) (enter|return))?$", IC);
            if (m.Success)
            {
                string text = m.Groups[3].Value.Trim(); bool enter = m.Groups[4].Success && m.Groups[4].Value.Length > 0;
                var q = Regex.Match(text, "^[\"“'‘](.*)[\"”'’]$");
                if (q.Success) text = q.Groups[1].Value;
                else
                {
                    if (text.Split(' ').Length > 6) return null;
                    if (Regex.IsMatch(text, @"\b(a|an|the|my|some|reply|email|message|letter|note|essay|paragraph|response|summary|saying|says|that|about|something|password)\b", IC)) return null;
                }
                if (text.Length == 0) return null;
                what = "Typed \"" + Desktop.Clip(text, 40) + "\"" + (enter ? " and pressed Enter" : "");
                return One(Json.D("do", "type", "text", text + (enter ? "\n" : ""), "why", "Typing"));
            }

            // "open github.com", "open the downloads folder", "open Excel". Apps must be installed and named outright.
            m = Regex.Match(t, @"^(open( up)?|launch|start|go to|visit|bring up) (.+)$", IC);
            if (m.Success)
            {
                string x = m.Groups[3].Value.Trim(), verb = m.Groups[1].Value.ToLowerInvariant();
                string site = Regex.Replace(x, @"\s+dot\s+", ".", IC).Replace(" ", "").ToLowerInvariant();
                if (Regex.IsMatch(site, @"^(https?://)?[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}(/\S*)?$"))
                {
                    string url = site.StartsWith("http") ? site : "https://" + site; what = "Opened " + site;
                    return One(Json.D("do", "open", "target", url, "why", "Opening " + site));
                }
                string f = Regex.Replace(x.ToLowerInvariant(), @"^(my|the|a)\s+", ""); f = Regex.Replace(f, @"\s+(folder|directory)$", "");
                string dir = Folder(f);
                if (dir != null && (Regex.IsMatch(x, @"\b(folder|directory)\b", IC) || verb.StartsWith("open"))) { what = "Opened " + Path.GetFileName(dir); return One(Json.D("do", "open", "target", dir, "why", "Opening " + Path.GetFileName(dir))); }
                if (verb == "go to" || verb == "visit") return null;
                string app = Regex.Replace(x, @"^(the|my)\s+", "", IC); app = Regex.Replace(app, @"\s+(app|application|program)$", "", IC);
                if (app.Split(' ').Length > 3 || Regex.IsMatch(app, @"\b(and|then|with|for|to|in|on|from|that|my|last|latest|new)\b", IC)) return null;
                if (IsApp != null && IsApp(app)) { what = "Opened " + app; return One(Json.D("do", "open", "target", app, "why", "Opening " + app)); }
                return null;
            }

            // "switch to Excel": an open window, brought to the front.
            m = Regex.Match(t, @"^(switch|go|change|jump) (back )?to (the )?(.+?)( window| app)?$", IC);
            if (m.Success)
            {
                string w = m.Groups[4].Value.Trim(); if (w.Split(' ').Length > 4 || IsWindow == null || !IsWindow(w)) return null;
                what = "Switched to " + w; return One(Json.D("do", "focus", "target", w, "show", true, "why", "Switching to " + w));
            }
            return null;
        }

        static string Folder(string f)
        {
            string u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            switch (f)
            {
                case "downloads": case "download": return Path.Combine(u, "Downloads");
                case "documents": case "docs": return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                case "desktop": return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                case "pictures": case "photos": return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                case "music": return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                case "videos": return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                default: return null;
            }
        }
    }
}
