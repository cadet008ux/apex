using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Apex
{
    // One model reached over an OpenAI-style chat API: the local LM Studio one, or one of the user's with an API key.
    class Endpoint { public string Id, Name, Provider, BaseUrl, Model; }

    static class Providers
    {
        public const string Anthropic = "Anthropic", Custom = "Custom";
        // Name, OpenAI-compatible base address, where to get a key.
        public static readonly string[][] All = {
            new[] { Anthropic, "", "console.anthropic.com" },
            new[] { "OpenAI", "https://api.openai.com/v1", "platform.openai.com/api-keys" },
            new[] { "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "aistudio.google.com/apikey" },
            new[] { "OpenRouter", "https://openrouter.ai/api/v1", "openrouter.ai/keys" },
            new[] { "Groq", "https://api.groq.com/openai/v1", "console.groq.com/keys" },
            new[] { "xAI", "https://api.x.ai/v1", "console.x.ai" },
            new[] { "Mistral", "https://api.mistral.ai/v1", "console.mistral.ai/api-keys" },
            new[] { "DeepSeek", "https://api.deepseek.com/v1", "platform.deepseek.com/api_keys" },
            new[] { Custom, "", "any OpenAI-compatible server" } };
        public static string Base(string p) { var r = All.FirstOrDefault(x => x[0] == p); return r == null ? "" : r[1]; }
        public static string Where(string p) { var r = All.FirstOrDefault(x => x[0] == p); return r == null ? "" : r[2]; }
    }

    // Saved models and API keys, in %LOCALAPPDATA%\Apex\keys.json. Keys are encrypted for this Windows user (DPAPI).
    class KeyStore
    {
        static string File_ { get { return Path.Combine(Log.Dir, "keys.json"); } }
        readonly List<Endpoint> models = new List<Endpoint>(); readonly Dictionary<string, string> keys = new Dictionary<string, string>(); // provider (or model id for Custom) -> key
        public bool Off; // tests don't touch the user's file

        static string Lock(string s) { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser)); }
        static string Unlock(string s) { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); }

        public void Load()
        {
            if (Off || !File.Exists(File_)) return;
            try
            {
                var d = Json.Parse(File.ReadAllText(File_));
                foreach (object o in (Json.Get(d, "models") as IList ?? new object[0]))
                {
                    var m = o as Dictionary<string, object>;
                    models.Add(new Endpoint { Id = Json.Str(m, "id"), Name = Json.Str(m, "name"), Provider = Json.Str(m, "provider"), BaseUrl = Json.Str(m, "baseUrl"), Model = Json.Str(m, "model") });
                }
                var k = Json.Obj(d, "keys"); if (k != null) foreach (var kv in k) { try { keys[kv.Key] = Unlock(Convert.ToString(kv.Value)); } catch { Log.Write("a saved key couldn't be read"); } }
            }
            catch (Exception e) { Log.Write("keys: " + e.Message); }
        }
        void Save()
        {
            if (Off) return;
            try
            {
                var k = new Dictionary<string, object>(); foreach (var kv in keys) k[kv.Key] = Lock(kv.Value);
                File.WriteAllText(File_, Json.Text(Json.D("models", models.Select(m => (object)Json.D("id", m.Id, "name", m.Name, "provider", m.Provider, "baseUrl", m.BaseUrl, "model", m.Model)).ToArray(), "keys", k)));
            }
            catch (Exception e) { Log.Write("keys save: " + e.Message); }
        }

        public List<Endpoint> Models { get { return models.ToList(); } }
        public Endpoint Get(string id) { return models.FirstOrDefault(m => m.Id == id); }
        static string KeyName(Endpoint e) { return e.Provider == Providers.Custom ? "custom:" + e.Id : e.Provider; }
        public string KeyFor(Endpoint e) { string k; return keys.TryGetValue(KeyName(e), out k) ? k : ""; }
        public bool HasKey(string provider) { return keys.ContainsKey(provider); }
        public string ProviderKey(string provider) { string k; return keys.TryGetValue(provider, out k) ? k : ""; }
        public string AnthropicKey { get { string k; return keys.TryGetValue(Providers.Anthropic, out k) ? k : null; } }

        public void SetKey(string provider, string key) { if (key.Length == 0) keys.Remove(provider); else keys[provider] = key; Save(); }
        public Endpoint Add(string provider, string baseUrl, string model, string key)
        {
            var e = new Endpoint { Id = "api:" + Guid.NewGuid().ToString("N").Substring(0, 8), Provider = provider, BaseUrl = baseUrl.TrimEnd('/'), Model = model, Name = model + " (" + provider + ")" };
            models.Add(e); if (key.Length > 0) keys[KeyName(e)] = key; Save(); return e;
        }
        public void Remove(string id)
        {
            var e = Get(id); if (e == null) return; models.Remove(e);
            if (e.Provider == Providers.Custom) keys.Remove(KeyName(e));
            else if (!models.Any(m => m.Provider == e.Provider)) keys.Remove(e.Provider); // last model of that provider: forget its key too
            Save();
        }

        // The provider's model list, for picking. Throws with a readable reason.
        public static List<string> ListModels(string baseUrl, string key)
        {
            var r = (HttpWebRequest)WebRequest.Create(baseUrl.TrimEnd('/') + "/models"); r.Timeout = 15000; r.Proxy = null;
            if (key.Length > 0) r.Headers["Authorization"] = "Bearer " + key;
            try
            {
                using (var resp = r.GetResponse()) using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var d = Json.Parse(sr.ReadToEnd());
                    return (Json.Get(d, "data") as IList ?? new object[0]).Cast<object>().Select(x => Json.Str(x as Dictionary<string, object>, "id").Replace("models/", "")).Where(x => x.Length > 0).OrderBy(x => x).ToList();
                }
            }
            catch (WebException e)
            {
                var h = e.Response as HttpWebResponse;
                if (h != null && ((int)h.StatusCode == 401 || (int)h.StatusCode == 403)) throw new Exception("The key was refused.");
                throw new Exception(e.Message);
            }
        }
    }
}
