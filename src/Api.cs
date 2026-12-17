using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Apex
{
    // Models reached with the user's API key over an OpenAI-style chat API (OpenAI, Gemini, OpenRouter, a custom server...).
    // Runs the same tools as Claude, with its own short memory of the conversation.
    class ApiBrain
    {
        const int MaxRounds = 40, KeepMessages = 14, WaitMs = 10 * 60000;
        readonly ToolServer tools; readonly Brain owner; string baseUrl, key = "", model; volatile bool cancel; Thread th; long tokens;
        readonly List<Dictionary<string, object>> history = new List<Dictionary<string, object>>(); string lastModel;
        static object toolDefs;
        public Func<Endpoint> Current; public Func<Endpoint, string> KeyOf; // set by the app: which model, and its key
        HttpWebRequest pending; // the request in flight, so a stop cuts it off
        public volatile string EndWith; // set by an act call that finishes the request: the closing sentence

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
            lastModel = model; EndWith = null;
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
                var msgs = new List<object> { Json.D("role", "system", "content", Prompts.Instructions + owner.More()) };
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
                // An act call carried the closing sentence and every step worked: no further round just to say it.
                if (EndWith != null && !cancel) { string say = EndWith; EndWith = null; owner.ApiSaid(say); owner.ApiDone(true, say, tokens); return; }
                Trim();
            }
            owner.ApiDone(true, "I stopped after " + MaxRounds + " rounds. Tell me how to carry on.", tokens);
        }

        // Keeps memory small: the latest messages, with old screens and screenshots replaced by a note.
        void Trim()
        {
            // Earlier commands go whole, oldest first, so memory starts on a real request, never a tool result.
            // The command in progress is never cut: its older screens are shortened below instead.
            int current = history.FindLastIndex(IsRequest);
            while (history.Count > KeepMessages && current > 0)
            {
                int next = history.FindIndex(1, IsRequest); if (next < 0 || next > current) next = current;
                history.RemoveRange(0, next); current -= next;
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
            for (int attempt = 1; ; attempt++)
            {
                if (cancel) throw new OperationCanceledException();
                // Streamed, so act steps can start while the model is still writing them, as with Claude. Servers that refuse it get a plain request.
                bool stream = tools.Streaming && !noStream.Contains(baseUrl);
                // No token limit or temperature: newer models reject the old parameters and pick sensible defaults.
                var body = Json.D("model", model, "messages", msgs, "tools", Tools(), "tool_choice", "auto", "stream", stream);
                if (stream) body["stream_options"] = Json.D("include_usage", true);
                var b = Encoding.UTF8.GetBytes(Json.Text(body));
                var r = (HttpWebRequest)WebRequest.Create(baseUrl + "/chat/completions");
                r.Method = "POST"; r.ContentType = "application/json"; r.Timeout = WaitMs; r.ReadWriteTimeout = WaitMs;
                if (key.Length > 0) r.Headers["Authorization"] = "Bearer " + key;
                r.Headers["X-Title"] = "Apex"; // shown in OpenRouter's activity list
                pending = r; HttpWebResponse resp = null;
                try
                {
                    using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length);
                    resp = (HttpWebResponse)r.GetResponse();
                }
                catch (WebException e)
                {
                    pending = null;
                    if (cancel) throw new OperationCanceledException();
                    string detail = ""; try { if (e.Response != null) using (var sr = new StreamReader(e.Response.GetResponseStream())) detail = sr.ReadToEnd(); } catch { }
                    var h = e.Response as HttpWebResponse; int code = h == null ? 0 : (int)h.StatusCode;
                    try { var m = Json.Str(Json.Obj(Json.Parse(detail), "error"), "message"); if (m.Length > 0) detail = m; } catch { }
                    bool broke = Regex.IsMatch(detail, @"quota|credit|billing|balance", RegexOptions.IgnoreCase); // out of money: waiting won't help
                    if (code == 401 || code == 403) throw new Exception("the API key was refused. Remove the model and add it again with a working key.");
                    if (stream && (code == 400 || code == 422) && Regex.IsMatch(detail, "stream", RegexOptions.IgnoreCase))
                    {
                        lock (noStream) noStream.Add(baseUrl); Log.Write("model api: streaming refused (" + Desktop.Clip(detail, 120) + "), asking without it"); attempt--; continue;
                    }
                    int wait = Transient(e, code) && !broke && attempt < Tries ? WaitBefore(attempt, h) : -1;
                    if (wait < 0)
                    {
                        if (code == 429) throw new Exception(broke ? "the provider says you're out of credit." : "the provider says you're over your rate limit. Wait a minute and try again.");
                        throw new Exception(e.Message + (detail.Length > 0 ? " " + Desktop.Clip(detail, 200) : ""));
                    }
                    Log.Write("model api: " + (code > 0 ? "HTTP " + code : e.Status.ToString()) + ", retry " + attempt + " in " + wait + " ms");
                    owner.Notice(code == 429 ? "The model's provider is rate limiting. Retrying…" : "The model's provider is busy. Retrying…");
                    for (int slept = 0; slept < wait; slept += 200) { if (cancel) throw new OperationCanceledException(); Thread.Sleep(200); }
                    continue;
                }
                // The reply itself is never retried: steps may already have run from it.
                try
                {
                    using (resp)
                    {
                        if (!(resp.ContentType ?? "").Contains("event-stream")) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return Json.Parse(sr.ReadToEnd());
                        return ReadStream(resp.GetResponseStream());
                    }
                }
                catch (Exception e)
                {
                    if (cancel) throw new OperationCanceledException();
                    if (e is IOException || e is WebException) throw new Exception("the connection to the model dropped partway through its reply (" + e.Message + ")");
                    throw;
                }
                finally { pending = null; }
            }
        }
        static readonly HashSet<string> noStream = new HashSet<string>(); // servers that refused a streamed request this run

        // One tool call as it arrives in pieces.
        class Partial { public string Id = "", Name = ""; public readonly StringBuilder Args = new StringBuilder(); public StepFeed Feed; }
        // Server-sent events from an OpenAI-style API, put back together as the same reply a plain request gets.
        // Each act call's arguments go to a StepFeed as they arrive, which runs each step once its JSON is complete.
        Dictionary<string, object> ReadStream(Stream s)
        {
            var said = new StringBuilder(); var calls = new SortedDictionary<int, Partial>(); object usage = null; Partial last = null; bool firstChunk = true;
            try
            {
                using (var sr = new StreamReader(s, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (cancel) throw new OperationCanceledException();
                        if (!line.StartsWith("data:")) continue; string data = line.Substring(5).Trim();
                        if (data == "[DONE]") break; if (data.Length == 0) continue;
                        var d = Json.Parse(data);
                        var err = Json.Obj(d, "error"); if (err != null) throw new Exception(Json.Str(err, "message").Length > 0 ? Json.Str(err, "message") : "the model's provider reported an error.");
                        if (Json.Get(d, "usage") != null) usage = Json.Get(d, "usage");
                        var choice = (Json.Get(d, "choices") as IList ?? new object[0]).Cast<object>().FirstOrDefault() as Dictionary<string, object>;
                        var delta = Json.Obj(choice, "delta"); if (delta == null) continue;
                        if (firstChunk) { firstChunk = false; Timing.Streamed(); }
                        string text = Json.Str(delta, "content"); if (text.Length > 0) said.Append(text);
                        foreach (object o in (Json.Get(delta, "tool_calls") as IList ?? new object[0]))
                        {
                            var tc = o as Dictionary<string, object>; int i = Json.Int(tc, "index", calls.Count == 0 ? 0 : calls.Keys.Max());
                            Partial p; if (!calls.TryGetValue(i, out p)) { calls[i] = p = new Partial(); Timing.ToolWriting(); }
                            if (last != null && last != p && last.Feed != null) last.Feed.Close(); // the previous call is finished
                            last = p;
                            if (Json.Str(tc, "id").Length > 0) p.Id = Json.Str(tc, "id");
                            var fn = Json.Obj(tc, "function"); string name = Json.Str(fn, "name"), args = Json.Str(fn, "arguments");
                            if (name.Length > 0 && p.Name.Length == 0) p.Name = name;
                            p.Args.Append(args);
                            if (p.Feed == null && p.Name == "act") { p.Feed = tools.StartFeed(); if (p.Feed != null) p.Feed.Append(p.Args.ToString()); }
                            else if (p.Feed != null && args.Length > 0) p.Feed.Append(args);
                        }
                    }
                }
            }
            finally { foreach (var p in calls.Values) if (p.Feed != null) p.Feed.Close(); }
            if (calls.Count > 0) Timing.ToolWritten();
            var msg = Json.D("role", "assistant", "content", said.ToString());
            if (calls.Count > 0)
                msg["tool_calls"] = calls.Select(kv => (object)Json.D("id", kv.Value.Id.Length > 0 ? kv.Value.Id : "call_" + kv.Key, "type", "function", "function", Json.D("name", kv.Value.Name, "arguments", kv.Value.Args.ToString()))).ToArray();
            var reply = Json.D("choices", new object[] { Json.D("message", msg) }); if (usage != null) reply["usage"] = usage;
            return reply;
        }

        const int Tries = 4;
        // Worth another try: rate limits, overloaded or restarting servers, dropped connections. Not a 10-minute timeout.
        static bool Transient(WebException e, int code)
        {
            if (code != 0) return code == 408 || code == 409 || code == 425 || code == 429 || code == 500 || code == 502 || code == 503 || code == 504 || code == 529;
            return e.Status == WebExceptionStatus.ConnectFailure || e.Status == WebExceptionStatus.ConnectionClosed || e.Status == WebExceptionStatus.ReceiveFailure ||
                   e.Status == WebExceptionStatus.SendFailure || e.Status == WebExceptionStatus.KeepAliveFailure || e.Status == WebExceptionStatus.PipelineFailure;
        }
        // The provider's Retry-After when it gives one (up to 30 s), otherwise 2, 5 then 10 seconds.
        static int WaitBefore(int attempt, HttpWebResponse h)
        {
            int s; string ra = h == null ? null : h.Headers["Retry-After"];
            if (ra != null && int.TryParse(ra.Trim(), out s) && s >= 0) return Math.Min(s, 30) * 1000;
            return new[] { 2000, 5000, 10000 }[Math.Min(attempt, 3) - 1];
        }
    }
}
