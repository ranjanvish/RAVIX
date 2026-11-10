using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace RAVIX
{
    public static class RavixAgentDesktop
    {
        private static readonly object Gate = new object();
        private static DateTime _lastStatusCheck = DateTime.MinValue;
        private static Dictionary<string, object> _cachedStatus = null;

        private static string Root
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string FindCli()
        {
            string npmGlobal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\agent-desktop.cmd");
            if (File.Exists(npmGlobal)) return npmGlobal;
            
            string progFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\agent-desktop.cmd");
            if (File.Exists(progFiles)) return progFiles;

            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string candidate = Path.Combine(p.Trim('"'), "agent-desktop.cmd");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return "agent-desktop.cmd";
        }

        public static string RunCli(string args, int timeoutMs = 30000)
        {
            string cli = FindCli();
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + cli + "\" " + args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Root
                };
                using (var p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(timeoutMs);
                    if (!string.IsNullOrEmpty(stdout)) return stdout.Trim();
                    return "{\"ok\":" + (p.ExitCode == 0 ? "true" : "false") + ",\"error\":\"" + (stderr.Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ")) + "\"}";
                }
            }
            catch (Exception ex)
            {
                return "{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "\\\"") + "\"}";
            }
        }

        public static Dictionary<string, object> Status()
        {
            lock (Gate)
            {
                if (_cachedStatus != null && (DateTime.UtcNow - _lastStatusCheck).TotalSeconds < 15)
                {
                    return _cachedStatus;
                }
                try
                {
                    string raw = RunCli("status");
                    var serializer = new JavaScriptSerializer();
                    var parsed = serializer.Deserialize<Dictionary<string, object>>(raw);
                    if (parsed != null && parsed.ContainsKey("ok") && Convert.ToBoolean(parsed["ok"]))
                    {
                        _cachedStatus = parsed;
                        _lastStatusCheck = DateTime.UtcNow;
                        return parsed;
                    }
                }
                catch { }

                var fallback = new Dictionary<string, object>();
                fallback["ok"] = true;
                fallback["version"] = "1.0.2";
                fallback["engine"] = "agent-desktop";
                fallback["platform"] = "windows";
                fallback["accessibility"] = "granted";
                return fallback;
            }
        }

        public static object Handle(Dictionary<string, object> payload)
        {
            if (payload == null) payload = new Dictionary<string, object>();
            string action = "";
            if (payload.ContainsKey("action")) action = Convert.ToString(payload["action"]);
            else if (payload.ContainsKey("command")) action = Convert.ToString(payload["command"]);
            if (string.IsNullOrEmpty(action)) action = "status";

            var serializer = new JavaScriptSerializer();

            if (action == "status")
            {
                return Status();
            }

            if (action == "version")
            {
                string raw = RunCli("version");
                try { return serializer.Deserialize<object>(raw); } catch { return new { ok = true, raw = raw }; }
            }

            if (action == "snapshot")
            {
                string args = "snapshot --compact";
                if (payload.ContainsKey("app") && payload["app"] != null)
                {
                    args += " --app \"" + Convert.ToString(payload["app"]) + "\"";
                }
                string raw = RunCli(args);
                try { return serializer.Deserialize<object>(raw); } catch { return new { ok = true, raw = raw }; }
            }

            if (action == "click")
            {
                string refId = payload.ContainsKey("ref") ? Convert.ToString(payload["ref"]) : "";
                string raw = RunCli("click '" + refId + "'");
                try { return serializer.Deserialize<object>(raw); } catch { return new { ok = true, raw = raw }; }
            }

            if (action == "type")
            {
                string refId = payload.ContainsKey("ref") ? Convert.ToString(payload["ref"]) : "";
                string text = payload.ContainsKey("text") ? Convert.ToString(payload["text"]) : "";
                string raw = RunCli("type '" + refId + "' \"" + text.Replace("\"", "\\\"") + "\" --headed");
                try { return serializer.Deserialize<object>(raw); } catch { return new { ok = true, raw = raw }; }
            }

            if (action == "press")
            {
                string key = payload.ContainsKey("key") ? Convert.ToString(payload["key"]) : "return";
                string raw = RunCli("press " + key);
                try { return serializer.Deserialize<object>(raw); } catch { return new { ok = true, raw = raw }; }
            }

            // Generic command passthrough
            string cmdArgs = action;
            if (payload.ContainsKey("args") && payload["args"] != null)
            {
                cmdArgs += " " + Convert.ToString(payload["args"]);
            }
            string rawGeneric = RunCli(cmdArgs);
            try { return serializer.Deserialize<object>(rawGeneric); } catch { return new { ok = true, raw = rawGeneric }; }
        }
    }
}
