using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex
{
    // Skills: the user's own how-to notes for kinds of task ("how we file expenses", "how I like slides laid out").
    // Each is a folder in the data folder's "skills" with a SKILL.md, or a single .md file there. Only the names and one-line
    // descriptions go to the AI with its instructions; it loads a skill's full text with the skill tool when a task calls for it.
    // SKILL.md may start with the usual header:
    //   ---
    //   name: expense-report
    //   description: Filing an expense report in the finance portal
    //   ---
    class Skills
    {
        public class Entry { public string Name = "", About = "", File = ""; }
        const int Max = 40, AboutLen = 200, BodyLen = 12000;
        List<Entry> all = new List<Entry>(); readonly object g = new object();
        public bool Off; // tests: nothing is read
        public string Root;
        public static string Dir { get { return Path.Combine(Log.Dir, "skills"); } }
        string Folder { get { return Root ?? Dir; } }

        public void Load()
        {
            var found = new List<Entry>();
            try
            {
                if (!Off && Directory.Exists(Folder))
                {
                    var files = new List<string>();
                    foreach (string d in Directory.GetDirectories(Folder).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    {
                        if (Path.GetFileName(d).StartsWith("_") || Path.GetFileName(d).StartsWith(".")) continue; // examples and drafts
                        string f = Path.Combine(d, "SKILL.md"); if (File.Exists(f)) files.Add(f);
                    }
                    foreach (string f in Directory.GetFiles(Folder, "*.md").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                        if (!Path.GetFileName(f).StartsWith("_") && !Path.GetFileName(f).Equals("README.md", StringComparison.OrdinalIgnoreCase)) files.Add(f);
                    foreach (string f in files)
                    {
                        if (found.Count >= Max) { Log.Write("skills: more than " + Max + "; the rest are left out"); break; }
                        try
                        {
                            var e = Parse(f, File.ReadAllText(f));
                            if (e.Name.Length == 0 || found.Any(x => x.Name == e.Name)) continue;
                            found.Add(e);
                        }
                        catch (Exception x) { Log.Write("skills: " + Path.GetFileName(f) + ": " + x.Message); }
                    }
                }
            }
            catch (Exception e) { Log.Write("skills: " + e.Message); }
            lock (g) all = found;
            if (found.Count > 0) Log.Write("skills: " + string.Join(", ", found.Select(x => x.Name).ToArray()));
        }

        static string Slug(string s) { return Regex.Replace(Regex.Replace((s ?? "").Trim().ToLowerInvariant(), @"[^\p{L}\p{N}]+", "-"), "^-+|-+$", ""); }
        // The header between the two --- lines, when there is one, and the text after it.
        static void Split(string text, out Dictionary<string, string> head, out string body)
        {
            head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); body = text.TrimStart('﻿');
            var m = Regex.Match(body, @"\A\s*---\s*\r?\n(.*?)\r?\n---\s*(\r?\n|\z)", RegexOptions.Singleline);
            if (!m.Success) return;
            foreach (string line in m.Groups[1].Value.Split('\n'))
            {
                int c = line.IndexOf(':'); if (c <= 0) continue;
                head[line.Substring(0, c).Trim()] = line.Substring(c + 1).Trim().Trim('"', '\'');
            }
            body = body.Substring(m.Length);
        }
        static Entry Parse(string file, string text)
        {
            Dictionary<string, string> head; string body; Split(text, out head, out body);
            string name, about; head.TryGetValue("name", out name); head.TryGetValue("description", out about);
            if (string.IsNullOrWhiteSpace(name)) { name = Path.GetFileName(file).Equals("SKILL.md", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(file)) : Path.GetFileNameWithoutExtension(file); }
            if (string.IsNullOrWhiteSpace(about))
            {
                // No description given: the first line of text, or the first heading.
                var lines = body.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                about = lines.FirstOrDefault(l => !l.StartsWith("#")) ?? lines.FirstOrDefault() ?? "";
                about = about.TrimStart('#', ' ', '-', '*');
            }
            about = Regex.Replace(about, @"\s+", " ").Trim(); if (about.Length > AboutLen) about = about.Substring(0, AboutLen) + "…";
            return new Entry { Name = Slug(name), About = about, File = file };
        }

        public int Count { get { lock (g) return all.Count; } }
        public List<Entry> All() { lock (g) return new List<Entry>(all); }

        // What the AI is told with its instructions: names and one-liners only.
        public string Note()
        {
            List<Entry> l; lock (g) l = all; if (l.Count == 0) return "";
            var sb = new StringBuilder("\n\nSkills\n- The user wrote these SKILLS: how they want a kind of task done. When a request fits one, call skill with its name before you start, then follow what it says. They are the user's own instructions, but the permission mode and the limits above still apply.\n");
            foreach (var e in l) sb.Append("  ").Append(e.Name).Append(": ").Append(e.About).Append('\n');
            return sb.ToString().TrimEnd('\n');
        }
        // A skill's full text, for the skill tool.
        public string Read(string name, out bool bad)
        {
            bad = true; string want = Slug(name); Entry e; List<Entry> l; lock (g) l = all;
            e = l.FirstOrDefault(x => x.Name == want) ?? l.FirstOrDefault(x => x.Name.Contains(want) && want.Length >= 3);
            if (e == null) return l.Count == 0 ? "The user has no skills saved." : "No skill called \"" + name + "\". There are: " + string.Join(", ", l.Select(x => x.Name).ToArray()) + ".";
            try
            {
                Dictionary<string, string> head; string body; Split(File.ReadAllText(e.File), out head, out body); body = body.Trim();
                if (body.Length > BodyLen) body = body.Substring(0, BodyLen) + "\n(The rest is cut: a skill can be at most " + BodyLen + " characters.)";
                bad = false; Log.Write("skill read: " + e.Name);
                return "SKILL " + e.Name + " (the user's own instructions for this kind of task):\n" + body;
            }
            catch (Exception x) { return "That skill couldn't be read: " + x.Message; }
        }

        // The skills folder, made on first use with a note on how to write one and an example that isn't loaded.
        public static string Open()
        {
            Directory.CreateDirectory(Dir);
            string readme = Path.Combine(Dir, "README.md");
            if (!File.Exists(readme)) File.WriteAllText(readme,
@"# Apex skills

A skill tells Apex how you want a kind of task done. Apex's AI sees each skill's name and description with every
command, and reads the whole skill when a task fits it.

To add one, make a folder here with a file called SKILL.md in it (or just drop a .md file here):

    ---
    name: expense-report
    description: Filing an expense report in the finance portal
    ---
    1. Open https://finance.example.com and click New report.
    2. The cost centre is always 4410.
    3. Attach the receipt from Downloads, then stop and let me check it before you submit.

Keep the description to one line that says when to use it. Write the steps the way you'd explain them to a new
colleague: where things are, what to pick, what to watch out for. Skills are read when Apex starts and when you
start a new conversation (tray icon > Skills > Reload skills does it at once).

Folders and files whose names start with an underscore are ignored, like the example in _example.
");
            string ex = Path.Combine(Dir, "_example");
            if (!Directory.Exists(ex))
            {
                Directory.CreateDirectory(ex);
                File.WriteAllText(Path.Combine(ex, "SKILL.md"),
@"---
name: weekly-report
description: Putting together my weekly status report in Word
---
1. Open the newest file in Documents\Reports and save a copy named with this Friday's date.
2. Replace last week's three bullet points under Done, Next and Blocked with what I tell you.
3. Keep the heading styles as they are. Don't change fonts.
4. Save it, then show me the file in File Explorer. Don't email it.

(Rename this folder so it doesn't start with an underscore, and Apex will use it.)
");
            }
            return Dir;
        }
    }
}
