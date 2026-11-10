using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;

namespace RAVIX
{
    public static class RavixHyperFrames
    {
        public static string Root { get { return Path.Combine(Path.GetDirectoryName(typeof(RavixHyperFrames).Assembly.Location), "HyperFrames by HeyGen"); } }
        public static string Cli { get { return Path.Combine(Root, @"node_modules\.bin\hyperframes.cmd"); } }
        public static string Browser { get { return Path.Combine(Root, @"browser\chrome-headless-shell.exe"); } }
        private static string Script { get { return Path.Combine(Root, "Manage-HyperFrames.ps1"); } }
        private static string StatusFile { get { return Path.Combine(Root, "status.json"); } }

        private static string FindOnPath(string name)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string folder in path.Split(Path.PathSeparator))
            {
                try { string file = Path.Combine(folder.Trim('"'), name); if (File.Exists(file)) return file; }
                catch { }
            }
            return "";
        }

        public static Dictionary<string, object> Status()
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            result["root"] = Root;
            result["cliPath"] = Cli;
            result["browserPath"] = Browser;
            result["nodeReady"] = !string.IsNullOrEmpty(FindOnPath("node.exe"));
            result["ffmpegReady"] = !string.IsNullOrEmpty(FindOnPath("ffmpeg.exe"));
            result["ffprobeReady"] = !string.IsNullOrEmpty(FindOnPath("ffprobe.exe"));
            result["cliReady"] = File.Exists(Cli);
            result["browserReady"] = File.Exists(Browser);
            result["managerReady"] = File.Exists(Script);
            result["ready"] = Convert.ToBoolean(result["nodeReady"]) && Convert.ToBoolean(result["ffmpegReady"]) && Convert.ToBoolean(result["ffprobeReady"]) && Convert.ToBoolean(result["cliReady"]) && Convert.ToBoolean(result["browserReady"]);
            result["version"] = File.Exists(Path.Combine(Root, "version.txt")) ? File.ReadAllText(Path.Combine(Root, "version.txt")).Trim() : "Not installed";
            result["installedVersion"] = result["version"];
            result["latestVersion"] = result["version"];
            result["updateAvailable"] = false;
            result["updateChecked"] = "";
            result["busy"] = false;
            result["phase"] = "Idle";
            result["message"] = Convert.ToBoolean(result["ready"]) ? "Installed. Run verification to check rendering." : "Setup needed.";
            try
            {
                if (File.Exists(StatusFile))
                {
                    var saved = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(StatusFile));
                    foreach (var item in saved) result[item.Key] = item.Value;
                }
            }
            catch { result["message"] = "Status file is unreadable. Run verification."; }
            return result;
        }

        public static string Start(string action)
        {
            if (action != "install" && action != "verify" && action != "prerequisites" && action != "check-update" && action != "update") return "Unknown HyperFrames action.";
            if (!File.Exists(Script)) return "HyperFrames manager is missing. Restore the HyperFrames by HeyGen folder.";
            if (Convert.ToBoolean(Status()["busy"])) return "HyperFrames setup or verification is already running.";
            ProcessStartInfo info = new ProcessStartInfo("powershell.exe");
            info.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + Script + "\" -Action " + action;
            info.WorkingDirectory = Root;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WindowStyle = ProcessWindowStyle.Hidden;
            try { Process.Start(info); return "HyperFrames " + action + " started. Live status will update here."; }
            catch (Exception ex) { return "Could not start HyperFrames " + action + ": " + ex.Message; }
        }
    }
}
