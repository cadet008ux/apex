using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;

namespace Apex
{
    // On-screen keypads (a calculator, a dial pad). Asked to click digit buttons by id, the AI now and then hits the
    // button next to the one it meant: the ids are numbers too, and sit right beside the digits. So text typed with no
    // field named is pressed on the keypad by Apex, button by button, by name.
    partial class Desktop
    {
        static readonly string[] DigitWords = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
        // The names a keypad button for this character goes by, in lower case.
        static string[] KeyNames(char c)
        {
            if (c >= '0' && c <= '9') return new[] { c.ToString(), DigitWords[c - '0'] };
            switch (c)
            {
                case '+': return new[] { "+", "plus", "add" };
                case '-': case '−': return new[] { "-", "−", "minus", "subtract" };
                case '*': case 'x': case 'X': case '×': return new[] { "×", "*", "x", "multiply by", "multiply", "times" };
                case '/': case '÷': return new[] { "÷", "/", "divide by", "divide" };
                case '=': case '\n': return new[] { "=", "equals", "equal" };
                case '.': return new[] { ".", "decimal separator", "decimal point", "point" };
                case '%': return new[] { "%", "percent" };
                case '(': return new[] { "(", "left parenthesis", "open parenthesis" };
                case ')': return new[] { ")", "right parenthesis", "close parenthesis" };
            }
            return null;
        }

        // A type step with no field named, in a window that has a keypad with a button for every character typed, and no
        // text field in focus: the ids of those buttons, in order. Null when the text should be typed as usual.
        List<int> KeypadKeys(Dictionary<string, object> s)
        {
            if (s.ContainsKey("id") || s.ContainsKey("x") || s.ContainsKey("pick") || Json.Bool(s, "clear")) return null;
            string keys = Json.Str(s, "text").Replace("\r", "").Replace(" ", "");
            if (keys.Length == 0 || keys.Length > 80 || !keys.Any(char.IsDigit)) return null;
            var buttons = new Dictionary<string, int>();
            foreach (var kv in items)
            {
                if (kv.Value.Role != "button" || kv.Value.Far) continue;
                string n = (kv.Value.Name ?? "").Trim().ToLowerInvariant(); if (n.Length > 0 && !buttons.ContainsKey(n)) buttons[n] = kv.Key;
            }
            // A real keypad has all ten digits. A calendar's day buttons or a page's numbered links don't.
            for (char d = '0'; d <= '9'; d++) if (!KeyNames(d).Any(buttons.ContainsKey)) return null;
            var ids = new List<int>();
            foreach (char c in keys)
            {
                var names = KeyNames(c); string hit = names == null ? null : names.FirstOrDefault(buttons.ContainsKey);
                if (hit == null) return null;
                ids.Add(buttons[hit]);
            }
            // With a text field in focus the typing is meant for that field.
            var f = Background ? AgentFocus() : Focused();
            if (f != null)
            {
                try { var ct = f.Current.ControlType; if (ct == ControlType.Edit || ct == ControlType.ComboBox || ct == ControlType.Spinner) return null; }
                catch (ElementNotAvailableException) { } catch (InvalidOperationException) { }
                if (FocusedField(f) != null) return null;
            }
            return ids;
        }

        // Presses them, each as a click on that button. The user is asked about it once at most, not for every key.
        string PressKeypad(List<int> ids, Dictionary<string, object> s, int epoch)
        {
            var names = new List<string>(); bool asked = approved;
            try
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    Check(epoch); if (i > 0) { approved = true; Before(); }
                    Item it; names.Add(items.TryGetValue(ids[i], out it) ? it.Name : "?");
                    var click = new Dictionary<string, object> { { "do", "click" }, { "id", ids[i] } };
                    if (s.ContainsKey("why")) click["why"] = s["why"];
                    Dispatch("click", click, epoch);
                }
            }
            finally { approved = asked; }
            Log.Write("keypad: " + string.Join(" ", names.ToArray()));
            return ids.Count + " keys pressed on the on-screen keypad: " + string.Join(", ", names.ToArray());
        }
    }
}
