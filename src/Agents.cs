using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Apex
{
    // Lets other AI agents the user runs (Claude Code, Cursor, ...) hand Apex a task, as an MCP server on this PC.
    // Off unless the user turns it on in the tray. Each request needs the token in agent-token.txt in the data folder.
    // A task runs exactly as if the user had typed it: same permission mode, and any question goes to the user on the bar,
    // never back to the agent, so an agent can't approve its own steps.
    class AgentServer
    {
        public const int Port = 47800;
        public Func<string, string> Run;    // the task's words -> Apex's reply, once it has finished (set by the app)
        public Func<string> Status, Look;   // what Apex is doing; the active window's controls
        public Action Stop;
        HttpListener l; public bool On { get { return l != null; } }
        static string TokenFile { get { return Path.Combine(Log.Dir, "agent-token.txt"); } }
        public static string Token()
        {
            try { if (File.Exists(TokenFile)) { string t = File.ReadAllText(TokenFile).Trim(); if (t.Length >= 32) return t; } } catch { }
            var b = new byte[24]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            string n = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); File.WriteAllText(TokenFile, n); return n;
        }
        public static string Url { get { return "http://localhost:" + (Port + (Log.Instance.Length > 0 ? 1 : 0)) + "/mcp"; } }

        public bool Start()
        {
            if (l != null) return true;
            try
            {
                Token(); var x = new HttpListener(); x.Prefixes.Add(Url.Replace("/mcp", "/")); x.Start(); l = x;
                var t = new Thread(delegate() { while (true) { HttpListenerContext c; try { c = x.GetContext(); } catch { return; } ThreadPool.QueueUserWorkItem(delegate { Handle(c); }); } });
                t.IsBackground = true; t.Start(); Log.Write("agent server on " + Url); return true;
            }
            catch (Exception e) { Log.Write("agent server: " + e.Message); l = null; return false; }
        }
        public void End() { var x = l; l = null; if (x != null) try { x.Stop(); x.Close(); } catch { } Log.Write("agent server off"); }

        const string Tools = @"{""tools"":[
{""name"":""apex_run"",""description"":""Ask Apex to do something on the user's Windows PC, in plain words, as the user would say it: 'open the budget sheet and add a March column'. Waits until it is done and returns Apex's reply. Apex follows the user's permission mode; the user answers any question it asks, on their screen."",""inputSchema"":{""type"":""object"",""properties"":{""task"":{""type"":""string""}},""required"":[""task""]}},
{""name"":""apex_look"",""description"":""The active window on the user's PC as Apex reads it: title, open windows and its controls. Changes nothing."",""inputSchema"":{""type"":""object"",""properties"":{}}},
{""name"":""apex_status"",""description"":""What Apex is doing right now."",""inputSchema"":{""type"":""object"",""properties"":{}}},
{""name"":""apex_stop"",""description"":""Stop what Apex is doing."",""inputSchema"":{""type"":""object"",""properties"":{}}}
]}";

        void Handle(HttpListenerContext c)
        {
            try
            {
                // Only callers with the token, and never a web page (browsers send Origin).
                if (c.Request.Headers["Authorization"] != "Bearer " + Token() || c.Request.Headers["Origin"] != null) { c.Response.StatusCode = 403; c.Response.Close(); return; }
                if (c.Request.HttpMethod != "POST") { c.Response.StatusCode = 405; c.Response.Close(); return; }
                string body; using (var r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd();
                var m = Json.Parse(body); object id = Json.Get(m, "id"); if (id == null) { c.Response.StatusCode = 202; c.Response.Close(); return; }
                string method = Json.Str(m, "method"); var p = Json.Obj(m, "params"); object res = null, err = null;
                if (method == "initialize") res = Json.D("protocolVersion", Json.Str(p, "protocolVersion"), "capabilities", Json.D("tools", Json.D()), "serverInfo", Json.D("name", "apex", "version", Program.Version));
                else if (method == "tools/list") res = Json.Parse(Tools);
                else if (method == "tools/call") res = Call(Json.Str(p, "name"), Json.Obj(p, "arguments") ?? Json.D());
                else if (method == "ping") res = Json.D();
                else err = Json.D("code", -32601, "message", "Unknown method");
                var o = Json.D("jsonrpc", "2.0", "id", id); if (err != null) o["error"] = err; else o["result"] = res;
                var b = Encoding.UTF8.GetBytes(Json.Text(o)); c.Response.ContentType = "application/json"; c.Response.ContentLength64 = b.Length;
                c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
            }
            catch (Exception e) { Log.Write("agent server: " + e.Message); try { c.Response.Abort(); } catch { } }
        }
        object Call(string name, Dictionary<string, object> a)
        {
            string t;
            try
            {
                if (name == "apex_run") { string task = Json.Str(a, "task").Trim(); if (task.Length == 0) return Text("Say what to do.", true); Log.Write("agent asks: " + Desktop.Clip(task, 80)); t = Run(task); }
                else if (name == "apex_look") t = Look();
                else if (name == "apex_status") t = Status();
                else if (name == "apex_stop") { Stop(); t = "Stopped."; }
                else return Text("Unknown tool", true);
            }
            catch (Exception e) { return Text(e.Message, true); }
            return Text(t, false);
        }
        static object Text(string t, bool bad) { return Json.D("content", new object[] { Json.D("type", "text", "text", t ?? "") }, "isError", bad); }
    }
}
