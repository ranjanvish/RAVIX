using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RAVIX
{
    public class HealIncidentRecord
    {
        public string Timestamp, Component, ErrorMessage, FilePath, FixApplied;
        public int AttemptCount;
        public bool Resolved;
    }

    public class FeatureProposalRecord
    {
        public string Id, Title, Reason, Status;
    }

    public static class SelfHealingEngine
    {
        public static readonly object HealLock = new object();
        public static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string BackupDir = Path.Combine(BaseDir, "backups");
        public static readonly string HealHistoryMdPath = Path.Combine(BaseDir, "SELF_HEAL_HISTORY.md");
        public static readonly string LastIncidentJsonPath = Path.Combine(BaseDir, "last_incident.json");
        public const int MaxHealAttemptsPerError = 2;
        public static readonly Dictionary<string, int> ErrorAttemptCounter = new Dictionary<string, int>();
        public static readonly List<HealIncidentRecord> History = new List<HealIncidentRecord>();
        public static readonly List<FeatureProposalRecord> Proposals = new List<FeatureProposalRecord>();
        public static readonly Queue<string> PendingChatNotifications = new Queue<string>();
        private static readonly Dictionary<string, string> Backups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        public static int TotalBugsSelfHealed = 0;
        public static string LastSelfHealSummary = "0 bugs pending - backup and circuit breaker ready";

        static SelfHealingEngine()
        {
            try
            {
                Directory.CreateDirectory(BackupDir);
                if (!File.Exists(HealHistoryMdPath))
                    File.WriteAllText(HealHistoryMdPath, "# RAVIX - Self-Heal History\r\n\r\n", Encoding.UTF8);
            }
            catch { }
        }

        private static bool AllowedFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(BaseDir).TrimEnd('\\') + "\\";
            string vox = Path.GetFullPath(AiEngineManager.VoxDocRoot).TrimEnd('\\') + "\\";
            string pointer = Path.Combine(BaseDir, "master-source.txt");
            if (File.Exists(pointer))
            {
                string source = Path.GetFullPath(File.ReadAllText(pointer).Trim()).TrimEnd('\\') + "\\";
                string suite = Path.GetFullPath(Path.Combine(source, "..")).TrimEnd('\\') + "\\";
                if (File.Exists(Path.Combine(source, "RAVIX.cs")) && full.StartsWith(suite, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                   full.StartsWith(vox, StringComparison.OrdinalIgnoreCase);
        }

        public static string CreatePreHealBackup(string targetFilePath)
        {
            try
            {
                if (!AllowedFile(targetFilePath)) return "BACKUP_ERR: file must exist in the application or vox-doc directory";
                string full = Path.GetFullPath(targetFilePath);
                Directory.CreateDirectory(BackupDir);
                string dest = Path.Combine(BackupDir, Path.GetFileName(full) + "." + DateTime.UtcNow.Ticks.ToString() + ".bak");
                File.Copy(full, dest, false);
                lock (HealLock) Backups[full] = dest;
                return dest;
            }
            catch (Exception ex) { return "BACKUP_ERR: " + ex.Message; }
        }

        public static string RollbackLatestBackup(string targetFilePath)
        {
            try
            {
                string full = Path.GetFullPath(targetFilePath);
                string backup;
                lock (HealLock) if (!Backups.TryGetValue(full, out backup)) return "NO_BACKUP_FOUND";
                if (!File.Exists(backup)) return "NO_BACKUP_FOUND";
                File.Copy(backup, full, true);
                return "ROLLED_BACK: " + Path.GetFileName(full);
            }
            catch (Exception ex) { return "ROLLBACK_ERR: " + ex.Message; }
        }

        public static object ReportErrorForSelfHeal(string component, string errorMsg, string filePath)
        {
            lock (HealLock)
            {
                string sig = (component ?? "core") + "::" + (errorMsg ?? "unknown");
                if (sig.Length > 140) sig = sig.Substring(0, 140);
                int count;
                ErrorAttemptCounter.TryGetValue(sig, out count);
                count++;
                ErrorAttemptCounter[sig] = count;
                bool allowed = count <= MaxHealAttemptsPerError;
                LastSelfHealSummary = "Incident in " + component + " (attempt " + count + "/" + MaxHealAttemptsPerError + ")";
                Dictionary<string, object> result = new Dictionary<string, object> {
                    { "ok", false }, { "component", component ?? "" }, { "error", errorMsg ?? "" },
                    { "file_path", filePath ?? "" }, { "attempt", count },
                    { "max_attempts", MaxHealAttemptsPerError }, { "self_heal_allowed", allowed },
                    { "instruction", allowed ? "Back up before editing, apply a minimal fix, verify it, then commit." : "Circuit breaker tripped; stop retrying and report to the user." }
                };
                try { File.WriteAllText(LastIncidentJsonPath, Json.Serialize(result), Encoding.UTF8); } catch { }
                return result;
            }
        }

        private static bool SameBytes(string first, string second)
        {
            byte[] a = File.ReadAllBytes(first), b = File.ReadAllBytes(second);
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static bool VerifyPythonSyntax(string pyFile)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("python.exe", "-m py_compile \"" + pyFile + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(8000)) { p.Kill(); return false; }
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        public static object RecordSuccessfulSelfHeal(string component, string filePath, string rootCause, string fixSummary, bool verified)
        {
            lock (HealLock)
            {
                if (!verified) return new { ok = false, error = "Verification is required before committing a repair." };
                if (!AllowedFile(filePath)) return new { ok = false, error = "File is missing or outside the application workspace." };
                string full = Path.GetFullPath(filePath), backup;
                if (!Backups.TryGetValue(full, out backup) || !File.Exists(backup))
                    return new { ok = false, error = "Create a pre-heal backup before editing." };
                if (SameBytes(full, backup)) return new { ok = false, error = "No file change to commit." };
                if (full.EndsWith(".py", StringComparison.OrdinalIgnoreCase) && !VerifyPythonSyntax(full))
                {
                    string rollback = RollbackLatestBackup(full);
                    return new { ok = false, error = "Python syntax check failed", rollback = rollback };
                }
                HealIncidentRecord rec = new HealIncidentRecord {
                    Timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"), Component = component ?? "Pipeline",
                    ErrorMessage = rootCause ?? "Runtime error", FilePath = full,
                    FixApplied = fixSummary ?? "Verified repair", AttemptCount = 1, Resolved = true
                };
                History.Insert(0, rec);
                TotalBugsSelfHealed++;
                LastSelfHealSummary = "Self-healed " + rec.Component + ": " + rec.FixApplied;
                Backups.Remove(full);
                string report = "Self-Healed Bug: " + rec.ErrorMessage + " -> " + rec.FixApplied + " (" + full + ")";
                PendingChatNotifications.Enqueue(report);
                try { File.AppendAllText(HealHistoryMdPath, "## " + rec.Timestamp + " - " + rec.Component + "\r\n- File: `" + full + "`\r\n- Cause: " + rec.ErrorMessage + "\r\n- Fix: " + rec.FixApplied + "\r\n\r\n", Encoding.UTF8); } catch { }
                return new { ok = true, healed_count = TotalBugsSelfHealed, chat_report_required = report };
            }
        }

        public static object ProposeFeatureIdea(string title, string reason)
        {
            lock (HealLock)
            {
                FeatureProposalRecord p = new FeatureProposalRecord {
                    Id = "FEAT_" + (Proposals.Count + 1), Title = title ?? "Suggested enhancement",
                    Reason = reason ?? "Improve workflow", Status = "PENDING_USER_APPROVAL"
                };
                Proposals.Add(p);
                return new { ok = true, feature_id = p.Id, status = p.Status, title = p.Title, rule = "Ask the user before implementing this feature." };
            }
        }

        public static object GetUltraLightTextDiagnostic()
        {
            return new { app = "RAVIX", version = VersionManager.CurrentVersion, built = VersionManager.LastBuildTimestamp, hud = FlowHudAndZipBridge.LatestHudLine, tabs = 7, hub_17841 = HubServer.IsBridgeOnline(),
                chrome_ext = (DateTime.UtcNow - HubServer.LastExtensionHeartbeat).TotalSeconds < 45,
                premiere_cep_24_4_1 = PremiereEngine.IsCepInstalled(),
                bugs_self_healed = TotalBugsSelfHealed, last_heal = LastSelfHealSummary };
        }

        private static string Field(Dictionary<string, object> data, string key)
        {
            return data != null && data.ContainsKey(key) && data[key] != null ? Convert.ToString(data[key]) : "";
        }

        public static bool TryHandleHttpEndpoint(string path, string method, string body, out object response)
        {
            response = null;
            if (path == "/diag_text" && method == "GET") { response = GetUltraLightTextDiagnostic(); return true; }
            if (path != "/self_heal_report_error" && path != "/self_heal_backup" &&
                path != "/self_heal_commit" && path != "/feature_propose") return false;
            if (method != "POST") { response = new { ok = false, error = "POST required" }; return true; }
            Dictionary<string, object> data;
            try { data = Json.Deserialize<Dictionary<string, object>>(body); }
            catch { response = new { ok = false, error = "Invalid JSON" }; return true; }
            if (path == "/self_heal_report_error") response = ReportErrorForSelfHeal(Field(data, "component"), Field(data, "error"), Field(data, "file_path"));
            else if (path == "/self_heal_backup") { string b = CreatePreHealBackup(Field(data, "file_path")); response = new { ok = !b.StartsWith("BACKUP_ERR"), backup = b }; }
            else if (path == "/self_heal_commit") response = RecordSuccessfulSelfHeal(Field(data, "component"), Field(data, "file_path"), Field(data, "cause"), Field(data, "fix"), Field(data, "verified") == "True");
            else response = ProposeFeatureIdea(Field(data, "title"), Field(data, "reason"));
            return true;
        }

        public static void ResetCircuitBreaker()
        {
            lock (HealLock) ErrorAttemptCounter.Clear();
            LastSelfHealSummary = "Circuit breaker reset";
        }

        public static Panel BuildSelfHealBannerCard(int width, Form ownerForm, Action refreshCallback)
        {
            Panel card = new Panel(); card.Size = new Size(width, 76); card.BackColor = Color.FromArgb(20, 32, 46);
            Label title = new Label(); title.Text = "SELF-HEALING & FEATURE CO-PILOT"; title.Font = new Font("Segoe UI", 9.2F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(120, 235, 190); title.Location = new Point(12, 8); title.Size = new Size(width - 280, 20); card.Controls.Add(title);
            Label status = new Label(); status.Text = "Repairs: " + TotalBugsSelfHealed + " | " + LastSelfHealSummary;
            status.ForeColor = Color.White; status.Location = new Point(12, 30); status.Size = new Size(width - 280, 20); status.AutoEllipsis = true; card.Controls.Add(status);
            Label rule = new Label(); rule.Text = "Back up, verify, and report repairs. New features require user approval.";
            rule.ForeColor = Color.LightGray; rule.Location = new Point(12, 50); rule.Size = new Size(width - 280, 18); card.Controls.Add(rule);
            Button log = new Button(); log.Text = "View Heal Log"; log.Location = new Point(width - 255, 20); log.Size = new Size(120, 32);
            log.Click += delegate { if (File.Exists(HealHistoryMdPath)) Process.Start("notepad.exe", HealHistoryMdPath); }; card.Controls.Add(log);
            Button reset = new Button(); reset.Text = "Reset Breaker"; reset.Location = new Point(width - 128, 20); reset.Size = new Size(116, 32);
            reset.Click += delegate { ResetCircuitBreaker(); if (refreshCallback != null) refreshCallback(); }; card.Controls.Add(reset);
            return card;
        }
    }
}
