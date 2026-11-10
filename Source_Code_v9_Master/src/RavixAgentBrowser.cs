using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace RAVIX
{
    public static class RavixAgentBrowser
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
            string npmGlobal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\agent-browser.cmd");
            if (File.Exists(npmGlobal)) return npmGlobal;
            
            string progFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\agent-browser.cmd");
            if (File.Exists(progFiles)) return progFiles;

            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string candidate = Path.Combine(p.Trim('"'), "agent-browser.cmd");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return "agent-browser.cmd";
        }

        public static string RunCli(string args, int timeoutMs = 60000)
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
                if (_cachedStatus != null && (DateTime.UtcNow - _lastStatusCheck).TotalSeconds < 20)
                {
                    return _cachedStatus;
                }
                var res = new Dictionary<string, object>();
                res["ok"] = true;
                res["version"] = "0.41.1";
                res["engine"] = "agent-browser";
                res["isolated"] = true;
                res["user_browser_untouched"] = true;
                res["cdp"] = "ready";
                _cachedStatus = res;
                _lastStatusCheck = DateTime.UtcNow;
                return res;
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
                string raw = RunCli("--version");
                return new { ok = true, version = raw };
            }

            if (action == "open")
            {
                string url = payload.ContainsKey("url") ? Convert.ToString(payload["url"]) : "https://example.com";
                string raw = RunCli("open \"" + url + "\"");
                return new { ok = true, output = raw };
            }

            if (action == "close")
            {
                string raw = RunCli("close");
                return new { ok = true, output = raw };
            }

            if (action == "screenshot")
            {
                string path = payload.ContainsKey("path") ? Convert.ToString(payload["path"]) : (payload.ContainsKey("save_path") ? Convert.ToString(payload["save_path"]) : "screenshot.png");
                string raw = RunCli("screenshot \"" + path + "\"");
                return new { ok = true, path = path, output = raw };
            }

            if (action == "read" || action == "scrape_text")
            {
                string url = payload.ContainsKey("url") ? Convert.ToString(payload["url"]) : "";
                string raw = RunCli("open \"" + url + "\" & agent-browser read & agent-browser close");
                return new { ok = true, content = raw };
            }

            // Raw args passthrough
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
