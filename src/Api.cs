using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace Apex
{
    // Models reached with the user's API key over an OpenAI-style chat API (OpenAI, Gemini, OpenRouter, a custom server...).
    // Runs the same tools as Claude, with its own short memory of the conversation.
    class ApiBrain
    {
        const int MaxRounds = 15, KeepMessages = 14, WaitMs = 10 * 60000;
        readonly ToolServer tools; readonly Brain owner; string baseUrl, key = "", model; volatile bool cancel; Thread th; long tokens;
        readonly List<Dictionary<string, object>> history = new List<Dictionary<string, object>>(); string lastModel;
        static object toolDefs;
        public Func<Endpoint> Current; public Func<Endpoint, string> KeyOf; // set by the app: which model, and its key
        HttpWebRequest pending; // the request in flight, so a stop cuts it off

        public ApiBrain(ToolServer t, Brain b) { tools = t; owner = b; }
        public void Cancel() { cancel = true; var r = pending; if (r != null) try { r.Abort(); } catch { } }
        public void Reset() { history.Clear(); lastModel = null; }

        public void Run(string text, List<Picture> pics)
        {
            cancel = false;
            th = new Thread(delegate()
            {
                try { Loop(text, pics); }
                catch (OperationCanceledException) { owner.ApiDone(true, "", tokens); }
                catch (Exception e) { Log.Write("model api: " + e.Message); owner.ApiDone(false, "The model's API failed: " + e.Message, tokens); }
            });
            th.IsBackground = true; th.Start();
        }

        static object Image(byte[] jpg) { return Json.D("type", "image_url", "image_url", Json.D("url", "data:image/jpeg;base64," + Convert.ToBase64String(jpg))); }
        // A user request: plain text, or text with screen images (Vision). Screenshot follow-ups are not requests.
        static bool IsRequest(Dictionary<string, object> m)
        {
            if (Json.Str(m, "role") != "user") return false; if (m["content"] is string) return true;
            var parts = m["content"] as object[]; return parts != null && parts.Any(p => Json.Str(p as Dictionary<string, object>, "text").Contains("USER SAYS"));
        }

        void Loop(string text, List<Picture> pics)
        {
            tokens = 0;
            var ep = Current != null ? Current() : null; if (ep == null) throw new Exception("this model is no longer saved. Pick another one.");
            model = ep.Model; baseUrl = ep.BaseUrl; key = KeyOf != null ? KeyOf(ep) : "";
            if (baseUrl.Length == 0) throw new Exception("this model has no API address.");
            if (lastModel != null && lastModel != model) history.Clear(); // a different model starts a fresh conversation
            lastModel = model;
            if (pics == null || pics.Count == 0) history.Add(Json.D("role", "user", "content", text));
            else
            {
                var parts = new List<object>();
                foreach (var p in pics) { parts.Add(Json.D("type", "text", "text", p.Label + ":")); parts.Add(Image(p.Jpg)); }
                parts.Add(Json.D("type", "text", "text", text)); history.Add(Json.D("role", "user", "content", parts.ToArray()));
            }
            Trim();
            for (int round = 0; round < MaxRounds; round++)
            {
                if (cancel) { owner.ApiDone(true, "", tokens); return; }
                var msgs = new List<object> { Json.D("role", "system", "content", Prompts.Instructions) };
                msgs.AddRange(history);
                var reply = Chat(msgs);
                var use = Json.Obj(reply, "usage"); if (use != null) tokens += Json.Int(use, "total_tokens", 0);
                if (cancel) { owner.ApiDone(true, "", tokens); return; }
                var msg = Json.Obj((Json.Get(reply, "choices") as IList ?? new object[0]).Cast<object>().Select(x => x as Dictionary<string, object>).FirstOrDefault(), "message");
                if (msg == null) throw new Exception("the model sent an empty reply.");
                string said = Json.Str(msg, "content").Trim(); var calls = Json.Get(msg, "tool_calls") as IList;
                var keep = Json.D("role", "assistant", "content", said); if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
                history.Add(keep);
                if (said.Length > 0) owner.ApiSaid(said);
                if (calls == null || calls.Count == 0)
                {
                    string hold = tools.HoldDone(); if (hold == null) { owner.ApiDone(true, said, tokens); return; }
                    history.Add(Json.D("role", "user", "content", hold)); continue; // check before finishing
                }
                foreach (object c in calls)
                {
                    var call = c as Dictionary<string, object>; var fn = Json.Obj(call, "function"); string name = Json.Str(fn, "name");
                    Dictionary<string, object> args; try { args = Json.Parse(Json.Str(fn, "arguments")); } catch { args = Json.D(); }
                    // The tool's first text is its answer; images and their labels go in a user message, since tool messages carry text only.
                    var result = tools.Call(name, args) as Dictionary<string, object>; string outText = null; var images = new List<object>(); bool anyImage = false;
                    foreach (object part in (Json.Get(result, "content") as IList ?? new object[0]))
                    {
                        var pd = part as Dictionary<string, object>; string type = Json.Str(pd, "type");
                        if (type == "text" && outText == null) outText = Json.Str(pd, "text");
                        else if (type == "text") images.Add(Json.D("type", "text", "text", Json.Str(pd, "text")));
                        else if (type == "image") { images.Add(Image(Convert.FromBase64String(Json.Str(pd, "data")))); anyImage = true; }
                    }
                    history.Add(Json.D("role", "tool", "tool_call_id", Json.Str(call, "id"), "content", string.IsNullOrWhiteSpace(outText) ? "done" : outText.Trim()));
                    if (anyImage) { images.Insert(0, Json.D("type", "text", "text", "Screen images from the " + name + " tool:")); history.Add(Json.D("role", "user", "content", images.ToArray())); }
                    if (cancel) break;
                }
                Trim();
            }
            owner.ApiDone(true, "I stopped after " + MaxRounds + " rounds. Tell me how to carry on.", tokens);
        }

        // Keeps memory small: the latest messages, with old screens and screenshots replaced by a note.
        void Trim()
        {
            while (history.Count > KeepMessages)
            {
                history.RemoveAt(0);
                while (history.Count > 0 && !IsRequest(history[0])) history.RemoveAt(0); // start on a real request, never a tool result
            }
            // Older messages lose their images and screen lists; the newest few keep everything.
            for (int i = 0; i < history.Count - 4; i++)
            {
                var m = history[i]; string role = Json.Str(m, "role");
                if (role == "user" && !(m["content"] is string))
                {
                    var parts = m["content"] as object[];
                    m["content"] = IsRequest(m) ? string.Join("\n", parts.Select(p => Json.Str(p as Dictionary<string, object>, "text")).Where(t => t.Contains("USER SAYS"))) : "(older screen images removed)";
                }
                if (role == "tool") { string c = m["content"] as string; int cut = c == null ? -1 : c.IndexOf("SCREEN"); if (cut >= 0 && c.Length > 600) m["content"] = c.Substring(0, cut) + "(older screen list removed)"; }
                else if (role == "user") { string c = (string)m["content"]; int s = c.IndexOf("SCREEN ("), u = c.IndexOf("USER SAYS:"); if (s >= 0 && u > s) m["content"] = c.Substring(0, s) + c.Substring(u); }
            }
        }

        static object Tools()
        {
            if (toolDefs != null) return toolDefs;
            var l = new List<object>();
            foreach (object t in (Json.Get(Json.Parse(Prompts.Tools), "tools") as IList))
            {
                var d = t as Dictionary<string, object>;
                l.Add(Json.D("type", "function", "function", Json.D("name", Json.Str(d, "name"), "description", Json.Str(d, "description"), "parameters", Json.Get(d, "inputSchema"))));
            }
            return toolDefs = l;
        }

        Dictionary<string, object> Chat(List<object> msgs)
        {
            // No token limit or temperature: newer models reject the old parameters and pick sensible defaults.
            var body = Json.Text(Json.D("model", model, "messages", msgs, "tools", Tools(), "tool_choice", "auto", "stream", false));
            var r = (HttpWebRequest)WebRequest.Create(baseUrl + "/chat/completions");
            r.Method = "POST"; r.ContentType = "application/json"; r.Timeout = WaitMs; r.ReadWriteTimeout = WaitMs;
            if (key.Length > 0) r.Headers["Authorization"] = "Bearer " + key;
            r.Headers["X-Title"] = "Apex"; // shown in OpenRouter's activity list
            var b = Encoding.UTF8.GetBytes(body); pending = r; if (cancel) throw new OperationCanceledException();
            using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
            try
            {
                using (var resp = r.GetResponse()) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return Json.Parse(sr.ReadToEnd());
            }
            catch (WebException e)
            {
                if (cancel) throw new OperationCanceledException();
                string detail = ""; if (e.Response != null) using (var sr = new StreamReader(e.Response.GetResponseStream())) detail = sr.ReadToEnd();
                var h = e.Response as HttpWebResponse; int code = h == null ? 0 : (int)h.StatusCode;
                if (code == 401 || code == 403) throw new Exception("the API key was refused. Remove the model and add it again with a working key.");
                if (code == 429) throw new Exception("the provider says you're over your rate limit or out of credit.");
                try { var m = Json.Str(Json.Obj(Json.Parse(detail), "error"), "message"); if (m.Length > 0) detail = m; } catch { }
                throw new Exception(e.Message + (detail.Length > 0 ? " " + Desktop.Clip(detail, 200) : ""));
            }
        }
    }
}
