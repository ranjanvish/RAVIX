// Shared build version, manifest synchronization, and app-only memory cleanup.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RAVIX
{
    public static class VersionManager
    {
        public static readonly string BaseDir = ResolveBaseDir();
        public static readonly string VersionFilePath = Path.Combine(BaseDir, "hub-version.txt");
        public static readonly string BuildStampFilePath = Path.Combine(BaseDir, "hub-build-stamp.txt");
        public static readonly string ChangelogMdPath = Path.Combine(BaseDir, "VERSION_CHANGELOG.md");
        public static string CurrentVersion = LoadOrInitializeVersion();
        public static string LastBuildTimestamp = LoadBuildTimestamp();
        public static bool NeedsExtensionReload;
        private static readonly object ReloadLock = new object();
        private static string _lastReloadRequest = "";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr processHandle);

        private static string ResolveBaseDir()
        {
            string requested = Environment.GetEnvironmentVariable("RAVIX_VERSION_ROOT");
            if (!string.IsNullOrEmpty(requested) && Path.IsPathRooted(requested)) return Path.GetFullPath(requested).TrimEnd('\\');
            string directory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (string.Equals(Path.GetFileName(directory), "engine_src", StringComparison.OrdinalIgnoreCase))
            {
                string parent = Path.GetDirectoryName(directory);
                if (File.Exists(Path.Combine(parent, "hub-version.txt"))) return parent;
            }
            return directory;
        }

        public static string LoadOrInitializeVersion()
        {
            try
            {
                string raw = File.ReadAllText(VersionFilePath, Encoding.UTF8).Trim();
                if (Regex.IsMatch(raw, @"^\d+\.\d+\.\d+$")) return raw;
            }
            catch { }
            return "5.0.0";
        }

        public static string LoadBuildTimestamp()
        {
            try { return File.ReadAllText(BuildStampFilePath, Encoding.UTF8).Trim(); }
            catch { return "unknown"; }
        }

        public static string BumpPatchVersion(string changeNote)
        {
            string[] parts = LoadOrInitializeVersion().Split('.');
            int major, minor, patch;
            if (parts.Length != 3 || !int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor) || !int.TryParse(parts[2], out patch))
                throw new InvalidDataException("Invalid hub-version.txt SemVer value.");
            string version = major + "." + minor + "." + checked(patch + 1);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            File.WriteAllText(VersionFilePath, version, Utf8);
            File.WriteAllText(BuildStampFilePath, stamp, Utf8);
            CurrentVersion = version;
            LastBuildTimestamp = stamp;
            SyncVersionAcrossAllManifests(version);
            AppendChangelogEntry(version, stamp, string.IsNullOrWhiteSpace(changeNote)
                ? "Unified app, extension, Premiere, and Windows build" : changeNote.Trim());
            return version;
        }

        public static void SyncVersionAcrossAllManifests(string version)
        {
            if (!Regex.IsMatch(version ?? "", @"^\d+\.\d+\.\d+$")) throw new ArgumentException("Invalid version", "version");
            CurrentVersion = version;
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            HashSet<string> manifests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            manifests.Add(Path.Combine(BaseDir, @"extension\manifest.json"));
            manifests.Add(Path.Combine(local, @"Programs\RAVIX\extension\manifest.json"));
            foreach (string path in manifests)
            {
                if (!File.Exists(path)) continue;
                string source = File.ReadAllText(path, Encoding.UTF8);
                string updated = Regex.Replace(source, "\\\"version\\\"\\s*:\\s*\\\"[^\\\"]+\\\"", "\"version\": \"" + version + "\"", RegexOptions.None);
                if (!Regex.IsMatch(source, "\\\"version\\\"\\s*:\\s*\\\"[^\\\"]+\\\""))
                    throw new InvalidDataException("Extension version field missing: " + path);
                if (updated != source) File.WriteAllText(path, updated, Utf8);
            }
            string cep = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Adobe\CEP\extensions\RAVIXStudio\CSXS\manifest.xml");
            if (File.Exists(cep))
            {
                string source = File.ReadAllText(cep, Encoding.UTF8);
                string updated = Regex.Replace(source, "ExtensionBundleVersion=\"[^\"]+\"", "ExtensionBundleVersion=\"" + version + "\"");
                updated = Regex.Replace(updated, "(<ExtensionList>\\s*<Extension[^>]*Version=)\"[^\"]+\"", "${1}\"" + version + "\"");
                File.WriteAllText(cep, updated, Utf8);
            }
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(WindowsAppIntegrator.UninstallRegKeyPath, true))
                if (key != null) key.SetValue("DisplayVersion", version, RegistryValueKind.String);
            HubServer.ExtensionVersion = version;
        }

        public static void AppendChangelogEntry(string version, string timestamp, string summary)
        {
            if (!File.Exists(ChangelogMdPath))
                File.WriteAllText(ChangelogMdPath, "# RAVIX version history\r\n\r\n", Utf8);
            File.AppendAllText(ChangelogMdPath, "## v" + version + " (" + timestamp + ")\r\n- " + summary.Replace("\r", " ").Replace("\n", " ") + "\r\n\r\n", Utf8);
        }

        public static bool IsExtensionVersionSynced(string reported)
        {
            return !string.IsNullOrWhiteSpace(reported) &&
                string.Equals(reported.Trim().TrimStart('v', 'V'), CurrentVersion, StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryRequestExtensionReload(string reported)
        {
            lock (ReloadLock)
            {
                NeedsExtensionReload = !IsExtensionVersionSynced(reported);
                if (!NeedsExtensionReload || string.IsNullOrWhiteSpace(reported)) return false;
                string key = reported.Trim() + "->" + CurrentVersion;
                if (key == _lastReloadRequest) return false;
                _lastReloadRequest = key;
                return true;
            }
        }

        public static string GetPremiereVersion()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Adobe\CEP\extensions\RAVIXStudio\CSXS\manifest.xml");
            if (!File.Exists(path)) return "missing";
            Match match = Regex.Match(File.ReadAllText(path, Encoding.UTF8), "ExtensionBundleVersion=\"([^\"]+)\"");
            return match.Success ? match.Groups[1].Value : "unknown";
        }

        public static string CleanZombieProcessesAndBoostRam()
        {
            using (Process process = Process.GetCurrentProcess())
            {
                long before = process.WorkingSet64 / (1024 * 1024);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                EmptyWorkingSet(process.Handle);
                process.Refresh();
                long after = process.WorkingSet64 / (1024 * 1024);
                return "Flow app memory: " + before + " MB -> " + after + " MB (suite v" + CurrentVersion + ")";
            }
        }

        public static string GetVersionBadgeText()
        {
            return "v" + CurrentVersion + " (Built: " + LastBuildTimestamp + ")";
        }
    }
}
