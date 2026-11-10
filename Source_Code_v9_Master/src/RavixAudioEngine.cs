using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace RAVIX
{
    public static class RavixAudioEngine
    {
        private static readonly object Gate = new object();
        private static DateTime _lastStatusCheck = DateTime.MinValue;
        private static Dictionary<string, object> _cachedStatus = null;

        private static string Root
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        private static string FindPythonExe()
        {
            string localPy = Path.Combine(Root, @"RAVIX AI Models\WhisperX-Fast\runtime\Scripts\python.exe");
            if (File.Exists(localPy)) return localPy;
            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string candidate = Path.Combine(p.Trim('"'), "python.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return "python.exe";
        }

        public static string RunBridge(string args, int timeoutMs = 25000)
        {
            string script = Path.Combine(Root, @"Tools\sfx_bridge.py");
            if (!File.Exists(script)) return "{\"ok\":false,\"error\":\"sfx_bridge.py missing\"}";
            try
            {
                var psi = new ProcessStartInfo(FindPythonExe(), "\"" + script + "\" " + args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Root
                };
                using (var p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    string error = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return "{\"ok\":false,\"error\":\"Bridge timeout\"}"; }
                    return string.IsNullOrWhiteSpace(output) ? "{\"ok\":false,\"error\":\"" + error.Replace("\"", "'").Replace("\r", "").Replace("\n", " ") + "\"}" : output;
                }
            }
            catch (Exception ex)
            {
                return "{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}";
            }
        }

        public static object Handle(Dictionary<string, object> payload)
        {
            if (payload == null) payload = new Dictionary<string, object>();
            var serializer = new JavaScriptSerializer();
            string route = payload.ContainsKey("route") ? Convert.ToString(payload["route"]) : "/sfx";
            string action = payload.ContainsKey("action") ? Convert.ToString(payload["action"]) : "";

            if (route == "/openverse" || action == "openverse_search" || action == "search")
            {
                if (action == "download" || payload.ContainsKey("url"))
                {
                    string url = payload.ContainsKey("url") ? Convert.ToString(payload["url"]) : "";
                    string name = payload.ContainsKey("name") ? Convert.ToString(payload["name"]) : "";
                    string outDir = payload.ContainsKey("out") ? Convert.ToString(payload["out"]) : "";
                    string args = "download \"" + url + "\"";
                    if (!string.IsNullOrEmpty(name)) args += " --name \"" + name + "\"";
                    if (!string.IsNullOrEmpty(outDir)) args += " --out \"" + outDir + "\"";
                    string raw = RunBridge(args, 40000);
                    try { return serializer.Deserialize<Dictionary<string, object>>(raw); } catch { return new { ok = false, raw = raw }; }
                }
                else
                {
                    string q = payload.ContainsKey("q") ? Convert.ToString(payload["q"]) : (payload.ContainsKey("query") ? Convert.ToString(payload["query"]) : "hit");
                    int page = payload.ContainsKey("page") ? Convert.ToInt32(payload["page"]) : 1;
                    int size = payload.ContainsKey("size") ? Convert.ToInt32(payload["size"]) : 12;
                    string args = "search \"" + q + "\" --page " + page + " --size " + size;
                    string raw = RunBridge(args, 25000);
                    try { return serializer.Deserialize<Dictionary<string, object>>(raw); } catch { return new { ok = false, raw = raw }; }
                }
            }

            if (route == "/earshot" || action == "earshot_forge" || action == "forge")
            {
                if (action == "list" || action == "forge_list")
                {
                    string raw = RunBridge("forge_list", 10000);
                    try { return serializer.Deserialize<Dictionary<string, object>>(raw); } catch { return new { ok = false, raw = raw }; }
                }
                string soundId = payload.ContainsKey("sound_id") ? Convert.ToString(payload["sound_id"]) : (payload.ContainsKey("id") ? Convert.ToString(payload["id"]) : "whoosh_big/jet");
                string outPath = payload.ContainsKey("out") ? Convert.ToString(payload["out"]) : "";
                string args = "forge \"" + soundId + "\"";
                if (!string.IsNullOrEmpty(outPath)) args += " --out \"" + outPath + "\"";
                string rawForge = RunBridge(args, 15000);
                try { return serializer.Deserialize<Dictionary<string, object>>(rawForge); } catch { return new { ok = false, raw = rawForge }; }
            }

            // Default: Status
            lock (Gate)
            {
                if (_cachedStatus == null || (DateTime.UtcNow - _lastStatusCheck).TotalSeconds > 25)
                {
                    string rawStatus = RunBridge("status", 10000);
                    try
                    {
                        _cachedStatus = serializer.Deserialize<Dictionary<string, object>>(rawStatus);
                        _lastStatusCheck = DateTime.UtcNow;
                    }
                    catch
                    {
                        _cachedStatus = new Dictionary<string, object> { { "ok", false }, { "error", "Failed to deserialize status" } };
                    }
                }
                return _cachedStatus;
            }
        }
    }
}
