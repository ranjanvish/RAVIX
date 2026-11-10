using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RAVIX
{
    // Compact browser state and bounded ZIP import. All existing routes remain intact.
    public static class FlowHudAndZipBridge
    {
        private static readonly object Gate = new object();
        private static string _line = "MODE:UNKNOWN CARDS:0 SEL:[] GEN:0 TOAST:NONE CHAT:IDLE";
        private static bool _directModeRateLimited;
        private static string _godEye = "[LIVE DOM MATRIX — LAST EXTENSION OBSERVATION]\nZONE_1_TOP_BAR    : Waiting for extension heartbeat...\nZONE_2_MODE_RAIL  : ActiveMode=UNKNOWN\nZONE_3_GRID_CARDS : Total=0 | Selected=[]\nZONE_4_AGENT_CHAT : Drawer=UNKNOWN\nZONE_5_POPUP_NET  : ContextMenu=[NONE]";
        public static string LatestGodEyeReport { get { lock (Gate) return _godEye; } }
        public static string FullGodEyeFeed { get { lock (Gate) return _godEye + "\nHUD_SUMMARY       : " + _line + "\nOBSERVED_UTC      : " + (LastGodEyeUpdateUtc == DateTime.MinValue ? "NEVER" : LastGodEyeUpdateUtc.ToString("o")); } }
        public static string UpdateGodEyeFromJson(string rawBody)
        {
            if (string.IsNullOrEmpty(rawBody)) return LatestHudLine;
            return UpdateHud(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(rawBody));
        }

        public static DateTime LastHudUpdateUtc = DateTime.MinValue;
        public static DateTime LastGodEyeUpdateUtc = DateTime.MinValue;
        public static string LatestHudLine { get { lock (Gate) return _line; } }
        public static bool DirectModeRateLimited { get { lock (Gate) return _directModeRateLimited; } }

        public static string UpdateHud(Dictionary<string, object> data)
        {
            string mode = Field(data, "mode", 16);
            string cards = Field(data, "cardCount", 5);
            string active = Field(data, "activeGen", 2);
            string toast = Field(data, "lastToast", 24).Replace(' ', '_');
            object rawToast;
            if (data != null && data.TryGetValue("lastToast", out rawToast) && rawToast != null &&
                System.Text.RegularExpressions.Regex.IsMatch(Convert.ToString(rawToast), "unusual activity|too quickly", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                lock (Gate) _directModeRateLimited = true;
            string chat = Field(data, "chatState", 8);
            string selected = "";
            object raw;
            if (data != null && data.TryGetValue("selectedIndices", out raw) && raw is object[])
            {
                List<string> indices = new List<string>();
                foreach (object item in (object[])raw)
                {
                    int index;
                    if (int.TryParse(Convert.ToString(item), out index) && index >= 0 && indices.Count < 12)
                        indices.Add(index.ToString());
                }
                selected = string.Join(",", indices.ToArray());
            }
            string line = "MODE:" + mode + " CARDS:" + cards + " SEL:[" + selected + "] GEN:" + active + " TOAST:" + toast + " CHAT:" + chat;
            object rawLine, rawReport;
            lock (Gate) {
                _line = data != null && data.TryGetValue("hudLine", out rawLine) && rawLine != null ? Convert.ToString(rawLine) : line;
                if (data != null && data.TryGetValue("godEyeReport", out rawReport) && rawReport != null && !string.IsNullOrWhiteSpace(Convert.ToString(rawReport)))
                {
                    _godEye = Convert.ToString(rawReport);
                    LastGodEyeUpdateUtc = DateTime.UtcNow;
                }
                LastHudUpdateUtc = DateTime.UtcNow;
            }
            return LatestHudLine;
        }

        private static string Field(Dictionary<string, object> data, string key, int length)
        {
            object value;
            string text = data != null && data.TryGetValue(key, out value) && value != null ? Convert.ToString(value) : "UNKNOWN";
            StringBuilder clean = new StringBuilder();
            foreach (char c in text)
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') clean.Append(c);
            return clean.Length > length ? clean.ToString(0, length) : clean.ToString();
        }

        public static object ExtractLatestFlowZip(string downloadsDir, string targetProjectDir)
        {
            string root = Path.GetFullPath(HubServer.SaveFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(targetProjectDir ?? Path.Combine(root, "ImportedScenes"));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Target must be inside RAVIX Outputs.");
            string downloads = Path.GetFullPath(downloadsDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            if (!Directory.Exists(downloads)) throw new DirectoryNotFoundException("Downloads folder is missing.");
            FileInfo zip = new DirectoryInfo(downloads).GetFiles("*.zip")
                .Where(f => (DateTime.UtcNow - f.LastWriteTimeUtc).TotalMinutes <= 15 && f.Length <= 1024L * 1024L * 1024L)
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            if (zip == null) throw new FileNotFoundException("No recent ZIP bundle was found.");
            Directory.CreateDirectory(target);
            string targetPrefix = target.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            List<string> extracted = new List<string>();
            using (FileStream zipStream = File.OpenRead(zip.FullName))
            using (ZipArchive archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
            {
                long total = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    total += entry.Length;
                    if (total > 2L * 1024L * 1024L * 1024L) throw new InvalidDataException("ZIP expanded size exceeds 2 GB.");
                    string destination = Path.GetFullPath(Path.Combine(target, entry.FullName));
                    if (!destination.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unsafe ZIP entry path.");
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (Stream input = entry.Open()) using (FileStream output = File.Create(destination)) input.CopyTo(output);
                    extracted.Add(destination);
                }
            }
            return new { ok = true, zipFile = zip.Name, files = extracted, hud = LatestHudLine };
        }
    }
}
