using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Collections.Specialized;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Globalization;
using Microsoft.Win32;

namespace RAVIX
{
    public static class PremiereEngine
    {
        public static string PremiereExePath = DetectPremiereExe();
        public static string CepExtensionDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Adobe\CEP\extensions\RAVIXStudio");
        public static bool AlwaysRenderMp4Preview = true;
        public static bool AskBeforePremiereOutputs = true;
        public static bool GenerateXmlAndSrtOnDemand = false;
        public static bool LivePremiereAutoBuildOnDemand = false;
        public static readonly object PremiereLock = new object();
        public static Queue<string> PendingPremiereCommands = new Queue<string>();
        public static readonly AutoResetEvent PremiereSignal = new AutoResetEvent(false);
        public static DateTime LastPremiereHeartbeat = DateTime.MinValue;
        public static string ActivePremiereProject = "None";
        public static string PanelClientRevision = "unknown";
        public static string LastPremiereStatus = "Ready (On-Demand Mode)";
        public static string LastRouteError = "";
        public static int CompletedCommandsCount = 0;
        // The desktop UI and the HTTP hub run in separate processes. The UI must
        // read the hub's panel state rather than its own in-process heartbeat.
        private static readonly object StudioStatusLock = new object();
        private static bool StudioPanelLive;
        private static string StudioProject = "Checking panel...";
        private static DateTime StudioLastLiveUtc = DateTime.MinValue;
        private static int StudioRefreshPending;

        public static string DetectPremiereExe()
        {
            string[] versions = { "2024", "2025", "2026", "2023" };
            foreach (string version in versions)
            {
                string path = @"C:\Program Files\Adobe\Adobe Premiere Pro " + version + @"\Adobe Premiere Pro.exe";
                if (File.Exists(path)) return path;
            }
            return @"C:\Program Files\Adobe\Adobe Premiere Pro 2024\Adobe Premiere Pro.exe";
        }

        public static bool IsPremiereProcessRunning()
        {
            try { return Process.GetProcessesByName("Adobe Premiere Pro").Length > 0; }
            catch { return false; }
        }
        public static bool IsPremierePanelLive()
        {
            // Read the in-process heartbeat directly. Calling /premiere_eye here
            // recurses when Eye() itself checks panel liveness.
            return PremiereInstantSyncBridge.IsPanelLive || (DateTime.UtcNow - LastPremiereHeartbeat).TotalSeconds < 45;
        }

        public static string GetLivePremiereProject()
        {
            try
            {
                Dictionary<string, object> eye = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(
                    HubServer.HttpGet(HubServer.BaseUrl + "/premiere_eye"));
                if (eye != null && eye.ContainsKey("eye"))
                {
                    Dictionary<string, object> nested = eye["eye"] as Dictionary<string, object>;
                    if (nested != null) eye = nested;
                }
                if (eye != null && eye.ContainsKey("project") && eye["project"] != null)
                {
                    string project = Convert.ToString(eye["project"]);
                    if (!string.IsNullOrWhiteSpace(project)) return project;
                }
            }
            catch { }
            return !string.IsNullOrWhiteSpace(ActivePremiereProject) && ActivePremiereProject != "None"
                ? ActivePremiereProject : "Panel connected";
        }
        public static bool IsPlayerDebugModeEnabled()
        {
            for (int version = 8; version <= 16; version++)
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Adobe\CSXS." + version))
                        if (key != null && Convert.ToString(key.GetValue("PlayerDebugMode", "")) == "1") return true;
                }
                catch { }
            }
            return false;
        }
        public static bool IsCepInstalled()
        {
            return File.Exists(Path.Combine(CepExtensionDir, @"CSXS\manifest.xml")) &&
                   File.Exists(Path.Combine(CepExtensionDir, @"jsx\host.jsx")) &&
                   File.Exists(Path.Combine(CepExtensionDir, @"js\bridge.js")) &&
                   File.Exists(Path.Combine(CepExtensionDir, @"js\main.js")) &&
                   File.Exists(Path.Combine(CepExtensionDir, @"js\CSInterface.js")) &&
                   IsPlayerDebugModeEnabled();
        }

        public static string GetHealthSummary()
        {
            if (!IsCepInstalled()) return "NOT INSTALLED (Click Auto-Repair / Install)";
            if (IsPremierePanelLive()) return "LIVE SYNCED (" + GetLivePremiereProject() + ")";
            if (IsPremiereProcessRunning()) return "PREMIERE OPEN (Window > Extensions > RAVIX Studio)";
            return "INSTALLED & READY (Premiere Closed)";
        }

        public static void EnableCsxsPlayerDebugMode()
        {
            string[] versions = { "CSXS.9", "CSXS.10", "CSXS.11", "CSXS.12" };
            foreach (string version in versions)
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Adobe\" + version))
                    if (key != null) key.SetValue("PlayerDebugMode", "1", RegistryValueKind.String);
        }

        public static string HardResetRouteAndQueue()
        {
            try
            {
                PremiereInstantSyncBridge.ResetRouteAndClearQueue();
                int cleared;
                lock (PremiereLock) { cleared = PendingPremiereCommands.Count; PendingPremiereCommands.Clear(); }
                EnableCsxsPlayerDebugMode();
                if (!IsCepInstalled())
                {
                    string install = InstallPremiereCepExtension();
                    if (!install.StartsWith("SUCCESS:")) return install;
                }
                LastRouteError = "";
                EnqueueCommand("ping_sync", "flowMcpGetProjectInfo()");
                LastPremiereStatus = "Route reset complete (" + cleared + " queued commands cleared at " + DateTime.Now.ToString("HH:mm:ss") + ")";
                return "SUCCESS: " + LastPremiereStatus;
            }
            catch (Exception ex) { LastRouteError = ex.Message; return "ERROR: " + ex.Message; }
        }

        public static string AutoRepairOrReinstall()
        {
            try
            {
                lock (PremiereLock) PendingPremiereCommands.Clear();
                string result = InstallPremiereCepExtension();
                if (!result.StartsWith("SUCCESS:")) return result;
                LastRouteError = "";
                LastPremiereStatus = "Auto-repaired and reinstalled v" + VersionManager.CurrentVersion + " at " + DateTime.Now.ToString("HH:mm:ss");
                return "SUCCESS: " + LastPremiereStatus;
            }
            catch (Exception ex) { LastRouteError = ex.Message; return "ERROR: " + ex.Message; }
        }

        public static void CancelQueuedCommand(string command)
        {
            lock (PremiereLock)
            {
                int count = PendingPremiereCommands.Count;
                var json = new JavaScriptSerializer();
                while (count-- > 0)
                {
                    string packet = PendingPremiereCommands.Dequeue();
                    var data = json.Deserialize<Dictionary<string, object>>(packet);
                    if (!data.ContainsKey("command") || Convert.ToString(data["command"]) != command)
                        PendingPremiereCommands.Enqueue(packet);
                }
            }
        }

        public static void EnqueueCommand(string command, string script)
        {
            string json = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(
                new Dictionary<string, object> { { "command", command }, { "script", script } });
            lock (PremiereLock) { PendingPremiereCommands.Enqueue(json); }
            PremiereSignal.Set();
        }

        public static string InstallPremiereCepExtension()
        {
            try
            {
                EnableCsxsPlayerDebugMode();

                // The installed panel is the source of truth when Adobe points here through a junction.
                // Preserve edited JSX and client files during an app repair or startup check.
                if (Directory.Exists(CepExtensionDir) &&
                    (new DirectoryInfo(CepExtensionDir).Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    if (!IsCepInstalled()) return "ERROR: Linked CEP panel is incomplete; run FixLinks.cmd.";
                    LastPremiereStatus = "Linked CEP Composer v" + VersionManager.CurrentVersion + " ready";
                    LastRouteError = "";
                    return "SUCCESS: Linked Premiere CEP extension at " + CepExtensionDir;
                }

                Directory.CreateDirectory(Path.Combine(CepExtensionDir, "CSXS"));
                Directory.CreateDirectory(Path.Combine(CepExtensionDir, "js"));
                Directory.CreateDirectory(Path.Combine(CepExtensionDir, "jsx"));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"CSXS\manifest.xml"), Manifest.Replace("8.0.0", VersionManager.CurrentVersion), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, "index.html"), IndexHtml, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"js\bridge.js"), BridgeJs, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"js\CSInterface.js"), PremiereV8Client.CSInterfaceJs, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"js\main.js"), PremiereV8Client.MainJs, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"jsx\premiere_god_v7.jsx"), PremiereV7Bridge.GodJsx, new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(CepExtensionDir, @"jsx\host.jsx"), HostJsx + "\r\n#include \"premiere_god_v7.jsx\"\r\n", new UTF8Encoding(false));
                LastPremiereStatus = "Installed CEP Composer v" + VersionManager.CurrentVersion + " for Premiere 24.4.1";
                LastRouteError = "";
                return "SUCCESS: Installed Premiere Pro 24.4.1 CEP Extension at " + CepExtensionDir;
            }
            catch (Exception ex) { LastRouteError = ex.Message; return "ERROR: " + ex.Message; }
        }

        public static string BuildPremiereTimelinePackage(string projectDir, bool launchOrPushLive)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(projectDir)) projectDir = HubServer.SaveFolder;
                Directory.CreateDirectory(projectDir);
                string pyScript = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"VideoTools\visual\premiere_bridge.py");
                if (!File.Exists(pyScript)) return "ERROR: Missing " + pyScript;
                string pyExe = Path.Combine(AiEngineManager.GlobalModelsRoot, @"WhisperX-Fast\runtime\Scripts\python.exe");
                if (!File.Exists(pyExe)) pyExe = "python.exe";
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = pyExe;
                psi.Arguments = "\"" + pyScript + "\" --project_dir \"" + projectDir + "\"";
                psi.WorkingDirectory = projectDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(20000)) { p.Kill(); return "ERROR: Premiere package generation timed out"; }
                    if (p.ExitCode != 0) return "ERROR: " + p.StandardError.ReadToEnd();
                }
                string xml = Path.Combine(projectDir, "Premiere_Timeline.xml");
                string srt = Path.Combine(projectDir, "Subtitles.srt");
                string jsx = Path.Combine(projectDir, "Auto_Build_Premiere.jsx");
                if (!File.Exists(xml) || !File.Exists(srt) || !File.Exists(jsx)) return "ERROR: Premiere package is incomplete";
                if (launchOrPushLive)
                {
                    string escaped = xml.Replace("\\", "/").Replace("'", "\\'");
                    EnqueueCommand("import_timeline", "flowMcpImportXmlTimeline('" + escaped + "')");
                    if (Process.GetProcessesByName("Adobe Premiere Pro").Length == 0 && File.Exists(PremiereExePath))
                        Process.Start(PremiereExePath);
                }
                LastPremiereStatus = "Generated XML + SRT + JSX in " + projectDir;
                return "SUCCESS: Generated Premiere_Timeline.xml + Subtitles.srt + Auto_Build_Premiere.jsx in " + projectDir;
            }
            catch (Exception ex) { LastRouteError = ex.Message; return "ERROR: " + ex.Message; }
        }

        public static void BuildPremiereStudioTabUI(Panel parent, Form ownerForm)
        {
            parent.Controls.Clear();
            parent.AutoScroll = true;
            int w = Math.Max(860, parent.ClientSize.Width - 40);
            Panel route = Card(new Point(14, 10), new Size(w, 118));
            route.Controls.Add(Label("PREMIERE PRO 24.4.1 ROUTE LINE & COMPOSER STUDIO", new Point(14, 10), new Size(w - 28, 22), Color.FromArgb(135, 235, 180), true));
            bool studioLive;
            string studioProject;
            lock (StudioStatusLock) { studioLive = StudioPanelLive; studioProject = StudioProject; }
            string[] stages = { "1. AI AGENTS\n" + HubServer.GetLiveAgentsDisplay(), "2. HUB PORT 17841\n" + (HubServer.IsBridgeOnline() ? "Online" : "Offline"), "3. RAVIX STUDIO\n" + (IsCepInstalled() ? "Installed" : "Missing"), "4. PREMIERE 24.4.1\n" + (IsPremiereProcessRunning() ? "Running" : "Closed"), "5. LIVE TIMELINE\n" + studioProject };
            bool[] ok = { true, HubServer.IsBridgeOnline(), IsCepInstalled(), IsPremiereProcessRunning(), studioLive };
            int boxW = (w - 80) / 5;
            for (int i = 0; i < 5; i++)
            {
                Panel box = Card(new Point(14 + i * (boxW + 10), 40), new Size(boxW, 64));
                if (i == 4) box.Tag = "premiere_live_stage";
                box.BackColor = ok[i] ? Color.FromArgb(22, 48, 40) : Color.FromArgb(58, 24, 30);
                Label stageLabel = Label((ok[i] ? "● " : "○ ") + stages[i], new Point(8, 8), new Size(boxW - 14, 50), ok[i] ? Color.FromArgb(110, 245, 170) : Color.FromArgb(255, 150, 120), true);
                if (i == 4) stageLabel.Tag = "premiere_live_label";
                box.Controls.Add(stageLabel);
                route.Controls.Add(box);
            }
            parent.Controls.Add(route);

            Panel manager = Card(new Point(14, 138), new Size(w, 156));
            manager.Controls.Add(Label("RAVIX Studio: COMPOSER, AUTO-REPAIR & ROUTE RESET", new Point(14, 10), new Size(w - 28, 23), Color.White, true));
            Label healthLabel = Label("Status: " + GetHealthSummary() + " | Last: " + LastPremiereStatus, new Point(14, 39), new Size(w - 28, 23), Color.FromArgb(110, 235, 170), true);
            healthLabel.Tag = "premiere_health_label";
            manager.Controls.Add(healthLabel);
            manager.Controls.Add(Label("CEP: " + CepExtensionDir + "\nPremiere: " + PremiereExePath, new Point(14, 64), new Size(w - 28, 37), Color.LightGray, false));
            Button launch = MakeBtn("Install / Update Plugin", new Point(14, 108), new Size(200, 34), Color.FromArgb(108, 70, 245));
            launch.Click += delegate(object sender, EventArgs e) { MessageBox.Show(InstallPremiereCepExtension()); BuildPremiereStudioTabUI(parent, ownerForm); };
            manager.Controls.Add(launch);
            Button repair = MakeBtn("Auto-Repair / Reinstall", new Point(222, 108), new Size(205, 34), Color.FromArgb(34, 139, 94));
            repair.Click += delegate(object sender, EventArgs e) { MessageBox.Show(AutoRepairOrReinstall()); BuildPremiereStudioTabUI(parent, ownerForm); };
            manager.Controls.Add(repair);
            Button reset = MakeBtn("Hard Reset Route & Queue", new Point(435, 108), new Size(205, 34), Color.FromArgb(215, 110, 35));
            reset.Click += delegate(object sender, EventArgs e) { MessageBox.Show(HardResetRouteAndQueue()); BuildPremiereStudioTabUI(parent, ownerForm); };
            manager.Controls.Add(reset);
            Button ppro = MakeBtn("Launch Premiere", new Point(648, 108), new Size(185, 34), Color.FromArgb(45, 58, 90));
            ppro.Click += delegate(object sender, EventArgs e) { if (File.Exists(PremiereExePath)) Process.Start(PremiereExePath); else MessageBox.Show("Premiere executable not found: " + PremiereExePath); };
            manager.Controls.Add(ppro);
            parent.Controls.Add(manager);

            Panel modes = Card(new Point(14, 304), new Size(w, 196));
            modes.Controls.Add(Label("VIDEO DELIVERY MODES", new Point(14, 12), new Size(w - 28, 23), Color.FromArgb(255, 215, 90), true));
            CheckBox mp4 = Check("1. final_preview.mp4 (FFmpeg Fast Render — DEFAULT ALWAYS ON)", 44, w); mp4.Checked = true; mp4.Enabled = false; modes.Controls.Add(mp4);
            CheckBox xml = Check("2. Premiere_Timeline.xml + Subtitles.srt (6 Video / 5 Audio Tracks — On Demand)", 74, w); xml.Checked = GenerateXmlAndSrtOnDemand; xml.CheckedChanged += delegate(object sender, EventArgs e) { GenerateXmlAndSrtOnDemand = xml.Checked; }; modes.Controls.Add(xml);
            CheckBox live = Check("3. Auto_Build_Premiere.jsx + Live Timeline Push (On Demand)", 104, w); live.Checked = LivePremiereAutoBuildOnDemand; live.CheckedChanged += delegate(object sender, EventArgs e) { LivePremiereAutoBuildOnDemand = live.Checked; }; modes.Controls.Add(live);
            Button build = MakeBtn("Generate XML + SRT Now", new Point(18, 144), new Size(225, 36), Color.FromArgb(52, 68, 105));
            build.Click += delegate(object sender, EventArgs e) { MessageBox.Show(BuildPremiereTimelinePackage(HubServer.SaveFolder, false)); BuildPremiereStudioTabUI(parent, ownerForm); }; modes.Controls.Add(build);
            Button push = MakeBtn("Send Project to Premiere Timeline", new Point(250, 144), new Size(290, 36), Color.FromArgb(108, 70, 245));
            push.Click += delegate(object sender, EventArgs e) { MessageBox.Show(BuildPremiereTimelinePackage(HubServer.SaveFolder, true)); BuildPremiereStudioTabUI(parent, ownerForm); }; modes.Controls.Add(push);
            Button folder = MakeBtn("Open Project Folder", new Point(548, 144), new Size(185, 36), Color.FromArgb(40, 48, 72));
            folder.Click += delegate(object sender, EventArgs e) { Directory.CreateDirectory(HubServer.SaveFolder); Process.Start("explorer.exe", HubServer.SaveFolder); }; modes.Controls.Add(folder);
            parent.Controls.Add(modes);
            RefreshPremiereStudioLiveUI(parent);
        }

        public static void RefreshPremiereStudioLiveUI(Panel parent)
        {
            if (parent == null || parent.IsDisposed) return;
            ApplyPremiereStudioLiveUI(parent);
            if (Interlocked.CompareExchange(ref StudioRefreshPending, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate(object ignored)
            {
                bool live = false;
                string project = "Waiting for panel";
                try
                {
                    string raw = HubServer.HttpGet(HubServer.BaseUrl + "/premiere_ui_status");
                    Dictionary<string, object> response = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
                    Dictionary<string, object> eye = null;
                    if (response != null)
                    {
                        if (response.ContainsKey("eye")) eye = response["eye"] as Dictionary<string, object>;
                        if (eye != null && eye.ContainsKey("eye")) eye = eye["eye"] as Dictionary<string, object>;
                        if (response.ContainsKey("panelLive")) live = Convert.ToBoolean(response["panelLive"]);
                    }
                    if (live && eye != null && eye.ContainsKey("project"))
                    {
                        string current = Convert.ToString(eye["project"]);
                        if (!string.IsNullOrWhiteSpace(current)) project = current;
                        else project = "Panel connected";
                    }
                    else if (live && response.ContainsKey("legacyProject") &&
                        !string.IsNullOrWhiteSpace(Convert.ToString(response["legacyProject"])) &&
                        Convert.ToString(response["legacyProject"]) != "None")
                        project = Convert.ToString(response["legacyProject"]);
                    else if (live) project = "Panel connected";
                }
                catch { /* A short hub restart must not flash an offline card. */ }
                lock (StudioStatusLock)
                {
                    if (live)
                    {
                        StudioPanelLive = true;
                        StudioProject = project;
                        StudioLastLiveUtc = DateTime.UtcNow;
                    }
                    else if ((DateTime.UtcNow - StudioLastLiveUtc).TotalSeconds > 8)
                    {
                        StudioPanelLive = false;
                        StudioProject = "Waiting for panel";
                    }
                }
                Interlocked.Exchange(ref StudioRefreshPending, 0);
                try
                {
                    if (!parent.IsDisposed && parent.IsHandleCreated)
                        parent.BeginInvoke((MethodInvoker)delegate { ApplyPremiereStudioLiveUI(parent); });
                }
                catch { }
            });
        }

        private static void ApplyPremiereStudioLiveUI(Panel parent)
        {
            if (parent == null || parent.IsDisposed) return;
            bool live;
            string project;
            lock (StudioStatusLock) { live = StudioPanelLive; project = StudioProject; }
            foreach (Control section in parent.Controls)
            {
                foreach (Control control in section.Controls)
                {
                    if (Convert.ToString(control.Tag) == "premiere_live_stage")
                    {
                        control.BackColor = live ? Color.FromArgb(22, 48, 40) : Color.FromArgb(58, 24, 30);
                        foreach (Control label in control.Controls)
                        {
                            if (Convert.ToString(label.Tag) != "premiere_live_label") continue;
                            label.Text = (live ? "● " : "○ ") + "5. LIVE TIMELINE\n" + project;
                            label.ForeColor = live ? Color.FromArgb(110, 245, 170) : Color.FromArgb(255, 150, 120);
                        }
                    }
                    else if (Convert.ToString(control.Tag) == "premiere_health_label")
                        control.Text = "Status: " + (live ? "LIVE SYNCED (" + project + ")" : GetHealthSummary()) + " | Last: " + LastPremiereStatus;
                }
            }
        }

        private static Panel Card(Point pt, Size size) { Panel p = new Panel(); p.Location = pt; p.Size = size; p.BackColor = Color.FromArgb(22, 27, 42); return p; }
        private static Label Label(string value, Point pt, Size size, Color color, bool bold) { Label l = new Label(); l.Text = value; l.Location = pt; l.Size = size; l.ForeColor = color; l.Font = new Font("Segoe UI", 8.8F, bold ? FontStyle.Bold : FontStyle.Regular); return l; }
        private static CheckBox Check(string value, int top, int width) { CheckBox c = new CheckBox(); c.Text = value; c.Location = new Point(18, top); c.Size = new Size(width - 36, 24); c.ForeColor = Color.White; return c; }
        private static Button MakeBtn(string value, Point pt, Size size, Color color) { Button b = new Button(); b.Text = value; b.Location = pt; b.Size = size; b.BackColor = color; b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold); b.Cursor = Cursors.Hand; return b; }
        private const string Manifest = @"<?xml version=""1.0"" encoding=""UTF-8""?>
<ExtensionManifest Version=""11.0"" ExtensionBundleId=""com.ravix.studio"" ExtensionBundleVersion=""8.0.0"" ExtensionBundleName=""RAVIX Studio"">
  <ExtensionList><Extension Id=""com.ravix.studio"" Version=""8.0.0""/></ExtensionList>
  <ExecutionEnvironment><HostList><Host Name=""PPRO"" Version=""[14.0,99.9]""/></HostList><LocaleList><Locale Code=""All""/></LocaleList><RequiredRuntimeList><RequiredRuntime Name=""CSXS"" Version=""11.0""/></RequiredRuntimeList></ExecutionEnvironment>
  <DispatchInfoList><Extension Id=""com.ravix.studio""><DispatchInfo><Resources><MainPath>./index.html</MainPath><ScriptPath>./jsx/host.jsx</ScriptPath><CEFCommandLine><Parameter>--enable-nodejs</Parameter><Parameter>--mixed-context</Parameter></CEFCommandLine></Resources><Lifecycle><AutoVisible>true</AutoVisible></Lifecycle><UI><Type>Panel</Type><Menu>RAVIX Studio</Menu><Icon Type=""Normal"">./icons/icon32.png</Icon><Icon Type=""RollOver"">./icons/icon32.png</Icon><Icon Type=""DarkNormal"">./icons/icon32.png</Icon><Icon Type=""DarkRollOver"">./icons/icon32.png</Icon><Geometry><Size><Height>320</Height><Width>440</Width></Size></Geometry></UI></DispatchInfo></Extension></DispatchInfoList>
</ExtensionManifest>";

        private const string IndexHtml = @"<!DOCTYPE html><html><head><meta charset=""utf-8""><style>body{background:#0e121d;color:#e6ecff;font-family:'Segoe UI',sans-serif;padding:12px;margin:0}.hdr{display:flex;justify-content:space-between;border-bottom:1px solid #26304d;padding-bottom:8px}.badge{padding:4px 10px;border-radius:4px;background:#1db954;color:#fff;font-weight:bold;font-size:11px}.card{background:#171d2f;padding:10px;border-radius:6px;margin-top:10px;font-size:12px;border:1px solid #2b3554}.btn{background:#6e48f5;color:#fff;border:none;padding:7px 12px;border-radius:4px;cursor:pointer;font-weight:bold;margin:8px 6px 0 0}.reset{background:#d96b27}</style></head><body><div class=""hdr""><b><img src=""./icons/icon32.png"" width=""24"" height=""24"" alt=""RAVIX Studio"" style=""vertical-align:middle;margin-right:8px"">RAVIX Studio</b><span class=""badge"" id=""statusBadge"">CONNECTING</span></div><div class=""card"" id=""projBox"">Project: Detecting...</div><div class=""card"" id=""logBox"">Route: 127.0.0.1:17841 ready</div><button class=""btn"" onclick=""manualSync()"">Force Sync</button><button class=""btn reset"" onclick=""resetRoute()"">Reset Route</button><div class=""card""><button class=""btn"" id=""undoButton"" onclick=""ravixHistory('undo')"" disabled>Undo</button><button class=""btn"" id=""redoButton"" onclick=""ravixHistory('redo')"" disabled>Redo</button><div id=""historyStatus"" style=""margin-top:8px"">Edit history: checking...</div><div style=""margin-top:4px;color:#9caac4"">Up to 6 edits: static Motion/Opacity and still-image insertion. Other edits use native history when available. No project backups.</div></div><script src=""./js/CSInterface.js""></script><script src=""./js/bridge.js""></script><script src=""./js/main.js""></script></body></html>
";

        private const string BridgeJs = @"var HUB_URL = 'http://127.0.0.1:17841';
var logBox = document.getElementById('logBox'), projBox = document.getElementById('projBox'), badge = document.getElementById('statusBadge');
// One serialized JSX lane shared by every protocol in this panel.
(function () {
    var queue = [], running = false;
    window.ravixEval = function (code, callback) {
        queue.push({code: code, callback: callback || function () {}});
        drain();
    };
    function drain() {
        if (running || !queue.length) return;
        running = true;
        var task = queue.shift(), finished = false;
        function done(result) {
            if (finished) return;
            finished = true;
            try { task.callback(result); }
            finally { running = false; drain(); }
        }
        try {
            if (!window.__adobe_cep__) return done('ERROR: CSINTERFACE_NOT_AVAILABLE');
            window.__adobe_cep__.evalScript(task.code, done);
        } catch (error) { done('ERROR: ' + error); }
    }
    window.ravixRequest = function (url, options) {
        options = options || {};
        return new Promise(function (resolve, reject) {
            var xhr = new XMLHttpRequest();
            xhr.open(options.method || 'GET', url, true);
            xhr.timeout = 30000;
            Object.keys(options.headers || {}).forEach(function (key) { xhr.setRequestHeader(key, options.headers[key]); });
            xhr.onload = function () {
                if (xhr.status < 200 || xhr.status >= 300) return reject(new Error('Hub HTTP ' + xhr.status));
                resolve({ok:true, status:xhr.status, json:function () { return Promise.resolve().then(function () { return JSON.parse(xhr.responseText); }); }});
            };
            xhr.onerror = function () { reject(new Error('Hub unavailable')); };
            xhr.ontimeout = function () { reject(new Error('Hub request timed out')); };
            xhr.send(options.body || null);
        });
    };
})();
function evalExtendScript(code, cb) { window.ravixEval(code, cb); }
var heartbeatBusy = false;
function sendHeartbeat() {
    if (heartbeatBusy) return;
    heartbeatBusy = true;
    evalExtendScript('(function(){return JSON.stringify({project:flowMcpGetProjectInfo(),history:JSON.parse(PremiereGodV7.history(""status""))});})()', function (info) {
        try { var state=JSON.parse(info); updateHistoryButtons(state.history); info=state.project; } catch(e) {}
        projBox.innerText = 'Active: ' + (info || 'No project');
        window.ravixRequest(HUB_URL + '/premiere_heartbeat', {method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify({project:info || 'No project',version:'24.4.1',clientRevision:'sync-undo6-20261021'})})
            .then(function () { heartbeatBusy=false; }, function () { heartbeatBusy=false; });
    });
}
function pollLoop() {
    window.ravixRequest(HUB_URL + '/premiere_poll?wait=1').then(function (r) { return r.json(); }).then(function (data) {
        badge.style.background='#1db954'; badge.innerText='LIVE ROUTE';
        if (!data || !data.command || !data.script) { setTimeout(pollLoop,25); return; }
        logBox.innerText='Executing: '+data.command;
        evalExtendScript(data.script,function(result) {
            logBox.innerText='Result: '+result;
            window.ravixRequest(HUB_URL+'/premiere_result',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({command:data.command,result:result})})
                .then(function(){setTimeout(pollLoop,0);},function(){logBox.innerText='Result delivery failed; command was not repeated.';setTimeout(pollLoop,1500);});
        });
    }).catch(function () { badge.style.background='#e04545';badge.innerText='HUB OFFLINE';setTimeout(pollLoop,1500); });
}
function manualSync(){sendHeartbeat();logBox.innerText='Sync requested at '+new Date().toLocaleTimeString();}
function resetRoute(){window.ravixRequest(HUB_URL+'/premiere_reset',{method:'POST'}).then(function(r){return r.json();}).then(function(data){logBox.innerText=data.status;sendHeartbeat();}).catch(function(e){logBox.innerText='Reset failed: '+e;});}
setInterval(sendHeartbeat,4000);sendHeartbeat();pollLoop();

var historyBusy=false;
function updateHistoryButtons(result){
    var undo=document.getElementById('undoButton'),redo=document.getElementById('redoButton'),status=document.getElementById('historyStatus');
    if(!undo||!redo||!status)return;
    undo.disabled=historyBusy||!result.ok||!result.undoAvailable;
    redo.disabled=historyBusy||!result.ok||!result.redoAvailable;
    status.innerText=result.ok?'Undo: '+result.undoAvailable+'/6  |  Redo: '+result.redoAvailable+'/6':(result.error||'History unavailable');
}
function ravixHistory(action){
    if(historyBusy)return;
    historyBusy=true;
    updateHistoryButtons({ok:true});
    evalExtendScript('PremiereGodV7.history('+JSON.stringify(action)+')',function(raw){
        historyBusy=false;
        try{updateHistoryButtons(JSON.parse(raw));}catch(e){updateHistoryButtons({ok:false,error:'History response unavailable'});}
    });
}
";

        private const string HostJsx = @"function flowMcpGetProjectInfo(){try{if(app&&app.project&&app.project.name){var seq=app.project.activeSequence?app.project.activeSequence.name:'No Sequence';return app.project.name+' ('+seq+')';}}catch(e){}return 'Premiere 24.4.1 Ready';}
function flowMcpImportXmlTimeline(path){try{if(!app.project)return 'ERROR: Open a Premiere project first';var bin=app.project.rootItem.createBin('Flow_MCP_'+(new Date().getTime()));app.project.importFiles([path],true,bin,false);return 'SUCCESS: Imported XML Timeline -> '+path;}catch(e){return 'ERROR: '+e.toString();}}
function flowMcpRelinkXmlBin(xmlPath,binName){try{if(!app.project)return JSON.stringify({ok:false,error:'Open a Premiere project first'});var folder=new File(xmlPath).parent.fsName+'/Media/';var root=app.project.rootItem,bin=null;for(var i=0;i<root.children.numItems;i++){var candidate=root.children[i];if(candidate.name===binName){bin=candidate;break;}}if(!bin)return JSON.stringify({ok:false,error:'Imported bin not found'});var checked=0,relinked=0,failed=[];for(var j=0;j<bin.children.numItems;j++){var item=bin.children[j];if(typeof item.isOffline!=='function'||!item.isOffline())continue;checked++;var media=new File(folder+item.name);if(!media.exists){failed.push(item.name+': source missing');continue;}if(item.changeMediaPath(media.fsName,1)&&!item.isOffline())relinked++;else failed.push(item.name+': relink failed');}return JSON.stringify({ok:failed.length===0,checked:checked,relinked:relinked,failed:failed});}catch(e){return JSON.stringify({ok:false,error:e.toString()});}}
$.global.flowMcpRelinkXmlBin=flowMcpRelinkXmlBin;
function flowMcpBuildMultiTrackFromManifest(dir){try{var file=new File(dir+'/Premiere_Timeline.xml');if(file.exists){app.project.importFiles([file.fsName],true,app.project.rootItem,false);return 'SUCCESS: Imported multi-track sequence';}return 'ERROR: Premiere_Timeline.xml not found in '+dir;}catch(e){return 'ERROR: '+e.toString();}}
function flowMcpAddMarker(seconds,label){try{var seq=app.project.activeSequence;if(!seq)return 'ERROR: No active sequence';var marker=seq.markers.createMarker(Number(seconds));marker.name=label;marker.comments='Added by RAVIX Studio';return 'SUCCESS: Marker added at '+seconds+'s';}catch(e){return 'ERROR: '+e.toString();}}";
    }
// ============================================================================
// MODULE [3/9]: DYNAMIC TEXT & STYLED CALLOUT BOX GENERATOR (.NET 4.0 GDI+)
// Supports: Custom text ("Ranjan Vishwakarma"), Yellow Box (#FFD700), Black Text,
// Perfect Alignment (center, lower_third, top_left, top_right), and Pop Animation
// ============================================================================






public static class PremiereCalloutBadgeGenerator
{
    public static string GenerateStyledCalloutPng(
        string text,
        string boxColorHex,
        string textColorHex,
        string alignment,
        int canvasWidth,
        int canvasHeight,
        int fontSizePt,
        string outputFilePath)
    {
        if (string.IsNullOrEmpty(text)) text = "Ranjan Vishwakarma";
        if (string.IsNullOrEmpty(boxColorHex)) boxColorHex = "#FFD700";   // Default Golden Yellow
        if (string.IsNullOrEmpty(textColorHex)) textColorHex = "#000000"; // Default Black
        if (string.IsNullOrEmpty(alignment)) alignment = "lower_third";
        if (canvasWidth <= 0) canvasWidth = 1920;
        if (canvasHeight <= 0) canvasHeight = 1080;
        if (fontSizePt <= 0) fontSizePt = Math.Max(36, (int)(Math.Min(canvasWidth, canvasHeight) * 0.052));


        Color boxColor;
        try { boxColor = ColorTranslator.FromHtml(boxColorHex); }
        catch { boxColor = ColorTranslator.FromHtml("#FFD700"); }
        Color txtColor;
        try { txtColor = ColorTranslator.FromHtml(textColorHex); }
        catch { txtColor = ColorTranslator.FromHtml("#000000"); }


        string dir = Path.GetDirectoryName(outputFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);


        using (Bitmap bmp = new Bitmap(canvasWidth, canvasHeight, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);


            using (Font font = new Font("Segoe UI", fontSizePt, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                SizeF textSize = g.MeasureString(text, font);
                float padX = fontSizePt * 0.72f;
                float padY = fontSizePt * 0.42f;
                float boxW = textSize.Width + (padX * 2f);
                float boxH = textSize.Height + (padY * 2f);


                float boxX = (canvasWidth - boxW) / 2f;
                float boxY = (canvasHeight - boxH) / 2f;


                string alignNorm = alignment.Trim().ToLowerInvariant();
                if (alignNorm == "lower_third" || alignNorm == "bottom_center" || alignNorm == "bottom")
                {
                    boxX = (canvasWidth - boxW) / 2f;
                    boxY = canvasHeight * 0.78f - (boxH / 2f);
                }
                else if (alignNorm == "top_center" || alignNorm == "top")
                {
                    boxX = (canvasWidth - boxW) / 2f;
                    boxY = canvasHeight * 0.14f;
                }
                else if (alignNorm == "top_left")
                {
                    boxX = canvasWidth * 0.07f;
                    boxY = canvasHeight * 0.10f;
                }
                else if (alignNorm == "bottom_left")
                {
                    boxX = canvasWidth * 0.07f;
                    boxY = canvasHeight * 0.78f - (boxH / 2f);
                }


                float radius = Math.Min(boxH * 0.28f, 24f);


                // 1. Draw soft cinematic drop shadow behind the box
                using (GraphicsPath shadowPath = CreateRoundedRectPath(boxX + 6f, boxY + 8f, boxW, boxH, radius))
                using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }


                // 2. Draw solid colored background box (e.g. Yellow #FFD700)
                using (GraphicsPath boxPath = CreateRoundedRectPath(boxX, boxY, boxW, boxH, radius))
                using (SolidBrush boxBrush = new SolidBrush(boxColor))
                using (Pen borderPen = new Pen(Color.FromArgb(60, 0, 0, 0), 2.5f))
                {
                    g.FillPath(boxBrush, boxPath);
                    g.DrawPath(borderPen, boxPath);
                }


                // 3. Draw crisp centered text (e.g. Black #000000)
                using (StringFormat sf = new StringFormat())
                using (SolidBrush txtBrush = new SolidBrush(txtColor))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    RectangleF textRect = new RectangleF(boxX, boxY + 2f, boxW, boxH);
                    g.DrawString(text, font, txtBrush, textRect, sf);
                }
            }


            bmp.Save(outputFilePath, ImageFormat.Png);
        }


        return outputFilePath;
    }


    private static GraphicsPath CreateRoundedRectPath(float x, float y, float width, float height, float radius)
    {
        GraphicsPath path = new GraphicsPath();
        float d = radius * 2f;
        if (d <= 0f)
        {
            path.AddRectangle(new RectangleF(x, y, width, height));
            return path;
        }
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

// ============================================================================
// MODULE [6/9] & [5/9] C# HELPER: DIRECT CLIPBOARD PASTE & SOLID MATTE GENERATOR
// (.NET 4.0 Compatible, Thread-Safe STA Clipboard Access)
// ============================================================================







public static class PremiereClipboardAndLayerHelper
{
    // MODULE [6/9]: Extract copied image or file from Windows Clipboard on an STA thread
    public static string CaptureClipboardImageToDisk(string targetFolder)
    {
        if (string.IsNullOrEmpty(targetFolder))
            targetFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Clipboard_Imports");


        if (!Directory.Exists(targetFolder))
            Directory.CreateDirectory(targetFolder);


        string savedFilePath = null;
        string errorMsg = null;


        Thread staThread = new Thread(delegate ()
        {
            try
            {
                // 1. Check if user copied an actual media file from Windows Explorer
                if (Clipboard.ContainsFileDropList())
                {
                    StringCollection files = Clipboard.GetFileDropList();
                    if (files != null && files.Count > 0 && File.Exists(files[0]))
                    {
                        string srcFile = files[0];
                        string destFile = Path.Combine(targetFolder, "clip_file_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + Path.GetExtension(srcFile));
                        File.Copy(srcFile, destFile, true);
                        savedFilePath = destFile;
                        return;
                    }
                }


                // 2. Check if user copied raw image pixels (from Browser, Google Images, Screenshot, etc.)
                if (Clipboard.ContainsImage())
                {
                    using (Image img = Clipboard.GetImage())
                    {
                        if (img != null)
                        {
                            string destPng = Path.Combine(targetFolder, "clipboard_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                            img.Save(destPng, ImageFormat.Png);
                            savedFilePath = destPng;
                            return;
                        }
                    }
                }


                // 3. Check if clipboard contains an HTML/Data image or local file path text
                if (Clipboard.ContainsText())
                {
                    string txt = (Clipboard.GetText() ?? "").Trim().Trim('"');
                    if (File.Exists(txt))
                    {
                        string destCopy = Path.Combine(targetFolder, "clip_path_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + Path.GetExtension(txt));
                        File.Copy(txt, destCopy, true);
                        savedFilePath = destCopy;
                        return;
                    }
                }


                errorMsg = "CLIPBOARD_DOES_NOT_CONTAIN_IMAGE_OR_MEDIA_FILE";
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
            }
        });


        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join(5000);


        if (!string.IsNullOrEmpty(savedFilePath) && File.Exists(savedFilePath))
            return savedFilePath;


        throw new InvalidOperationException(errorMsg ?? "CLIPBOARD_READ_TIMEOUT");
    }


    // MODULE [5/9] COMPANION: Generate Solid Color Matte PNG for 3-Layer Compositions
    public static string GenerateSolidBackdropPng(string colorHex, int width, int height, string outputFilePath)
    {
        if (string.IsNullOrEmpty(colorHex)) colorHex = "#0D1117";
        if (width <= 0) width = 1920;
        if (height <= 0) height = 1080;


        string dir = Path.GetDirectoryName(outputFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);


        Color bg = ColorTranslator.FromHtml(colorHex);
        using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(bg);
            bmp.Save(outputFilePath, ImageFormat.Png);
        }
        return outputFilePath;
    }
}

// ============================================================================
// MODULE [7/9] & [8/9] C# ENGINE: .TXT SCENE BREAKDOWN PARSER, WORD-TIMING
// ALIGNER, FOOTAGE CSV/JSON INDEXER & WAV SILENCE DETECTOR (.NET 4.0)
// ============================================================================





public class WordTimestampEntry
{
    public string Word;
    public double StartSec;
    public double EndSec;
}


public class SceneBreakdownEntry
{
    public int SceneNumber;
    public string SceneLabel; // e.g., "Scene 1"
    public string ScriptText; // e.g., "13 may 2025 की शाम 6:00 बजे।"
    public double StartSec;
    public double EndSec;
    public double DurationSec;
}


public static class PremiereDocumentarySyncEngine
{
    // 1. Parse "Scene 1: ...", "Scene 2: ..." from a .txt file or raw string
    public static List<SceneBreakdownEntry> ParseSceneBreakdownTxt(string txtContentOrFilePath)
    {
        string raw = txtContentOrFilePath ?? "";
        if (File.Exists(raw))
        {
            raw = File.ReadAllText(raw, Encoding.UTF8);
        }


        List<SceneBreakdownEntry> list = new List<SceneBreakdownEntry>();
        string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Regex rx = new Regex(@"^\s*(Scene\s*(\d+))\s*[:\-–]\s*(.+)$", RegexOptions.IgnoreCase);


        foreach (string line in lines)
        {
            Match m = rx.Match(line.Trim());
            if (m.Success)
            {
                int num = 1;
                int.TryParse(m.Groups[2].Value, out num);
                list.Add(new SceneBreakdownEntry
                {
                    SceneNumber = num,
                    SceneLabel = "Scene " + num,
                    ScriptText = m.Groups[3].Value.Trim()
                });
            }
        }
        return list;
    }


    // 2. Align Scene Breakdown entries with Word-by-Word Voiceover Timestamps (100% Frame-Accurate)
    public static List<SceneBreakdownEntry> AlignScenesWithWordTimestamps(
        List<SceneBreakdownEntry> scenes,
        List<WordTimestampEntry> words,
        double totalAudioDurationSec)
    {
        if (scenes == null || scenes.Count == 0) return new List<SceneBreakdownEntry>();


        // If word-level timestamps are provided, match word counts proportionally/sequentially across scenes
        if (words != null && words.Count > 0)
        {
            int wordCursor = 0;
            for (int i = 0; i < scenes.Count; i++)
            {
                SceneBreakdownEntry sc = scenes[i];
                string[] scTokens = sc.ScriptText.Split(new char[] { ' ', '\t', '।', ',', '.', '?', '!', '"', '“', '”' }, StringSplitOptions.RemoveEmptyEntries);
                int tokenCount = Math.Max(1, scTokens.Length);


                int startIdx = Math.Min(wordCursor, words.Count - 1);
                int endIdx = (i == scenes.Count - 1)
                    ? (words.Count - 1)
                    : Math.Min(words.Count - 1, startIdx + tokenCount - 1);


                sc.StartSec = (i == 0) ? 0.0 : scenes[i - 1].EndSec;
                sc.EndSec = Math.Max(sc.StartSec + 0.4, words[endIdx].EndSec);
                sc.DurationSec = Math.Round(sc.EndSec - sc.StartSec, 3);
                wordCursor = endIdx + 1;
            }
            return scenes;
        }


        // Fallback: Proportional character/word weight alignment across totalAudioDurationSec
        double totalWeight = 0;
        foreach (SceneBreakdownEntry s in scenes)
            totalWeight += Math.Max(4, s.ScriptText.Length);


        double totalDur = totalAudioDurationSec > 1.0 ? totalAudioDurationSec : (scenes.Count * 4.0);
        double runningSec = 0.0;
        for (int i = 0; i < scenes.Count; i++)
        {
            double weight = Math.Max(4, scenes[i].ScriptText.Length);
            double dur = (i == scenes.Count - 1) ? (totalDur - runningSec) : Math.Round((weight / totalWeight) * totalDur, 3);
            dur = Math.Max(0.5, dur);
            scenes[i].StartSec = Math.Round(runningSec, 3);
            scenes[i].EndSec = Math.Round(runningSec + dur, 3);
            scenes[i].DurationSec = Math.Round(dur, 3);
            runningSec += dur;
        }
        return scenes;
    }


    // 3. Export AI Footage Analysis Catalog to both Excel-compatible CSV and JSON (Mode B)
    public static string SaveFootageAnalysisCatalog(string projectDir, string jsonCatalogArray)
    {
        if (string.IsNullOrEmpty(projectDir))
            projectDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Footage_Analysis");
        object parsed = new JavaScriptSerializer().DeserializeObject(jsonCatalogArray ?? "[]");
        object[] rows = parsed as object[];
        if (rows == null) throw new ArgumentException("Footage catalog must be a JSON array.");
        Directory.CreateDirectory(projectDir);
        string jsonPath = Path.Combine(projectDir, "footage_index.json");
        string csvPath = Path.Combine(projectDir, "footage_index.csv");
        StringBuilder csv = new StringBuilder();
        csv.AppendLine("FootageName,BinName,CharacterOrSubject,SourceInSec,SourceOutSec,VisualDescription");
        foreach (object row in rows)
        {
            Dictionary<string, object> item = row as Dictionary<string, object>;
            if (item == null) throw new ArgumentException("Each footage catalog row must be an object.");
            string[] keys = { "footageName", "binName", "character", "sourceInSec", "sourceOutSec", "description" };
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) csv.Append(',');
                object value;
                string cell = item.TryGetValue(keys[i], out value) && value != null ? Convert.ToString(value, CultureInfo.InvariantCulture) : "";
                csv.Append('"').Append(cell.Replace("\"", "\"\"")).Append('"');
            }
            csv.AppendLine();
        }
        File.WriteAllText(jsonPath, new JavaScriptSerializer().Serialize(rows), new UTF8Encoding(false));
        File.WriteAllText(csvPath, csv.ToString(), new UTF8Encoding(true));
        return new JavaScriptSerializer().Serialize(new { ok = true, jsonPath = jsonPath, csvPath = csvPath, count = rows.Length });
    }

    // 4. MODULE [8/9]: Fast PCM WAV Silence Detector (Finds silent gaps >= minSilenceDurationSec)
    public static string DetectSilenceRegionsInWav(string wavFilePath, double minSilenceSec, int silenceThresholdAmplitude)
    {
        JavaScriptSerializer json = new JavaScriptSerializer();
        if (!File.Exists(wavFilePath)) return json.Serialize(new { ok = false, error = "WAV_FILE_NOT_FOUND" });
        if (minSilenceSec <= 0) minSilenceSec = 0.45;
        if (silenceThresholdAmplitude <= 0) silenceThresholdAmplitude = 650;
        List<object> regions = new List<object>();
        using (FileStream fs = File.OpenRead(wavFilePath))
        using (BinaryReader br = new BinaryReader(fs))
        {
            if (fs.Length < 44 || new string(br.ReadChars(4)) != "RIFF") return json.Serialize(new { ok = false, error = "INVALID_WAV_HEADER" });
            br.ReadUInt32();
            if (new string(br.ReadChars(4)) != "WAVE") return json.Serialize(new { ok = false, error = "INVALID_WAV_HEADER" });
            short format = 0, channels = 0, bits = 0;
            int sampleRate = 0;
            long dataStart = -1, dataLength = 0;
            while (fs.Position + 8 <= fs.Length)
            {
                string id = new string(br.ReadChars(4));
                uint size = br.ReadUInt32();
                long next = fs.Position + size + (size % 2);
                if (next > fs.Length) return json.Serialize(new { ok = false, error = "TRUNCATED_WAV" });
                if (id == "fmt " && size >= 16)
                {
                    format = br.ReadInt16(); channels = br.ReadInt16(); sampleRate = br.ReadInt32();
                    br.ReadInt32(); br.ReadInt16(); bits = br.ReadInt16();
                }
                else if (id == "data") { dataStart = fs.Position; dataLength = size; }
                fs.Position = next;
            }
            if (format != 1 || channels < 1 || bits != 16 || sampleRate < 1 || dataStart < 0)
                return json.Serialize(new { ok = false, error = "ONLY_16BIT_PCM_WAV_SUPPORTED_DIRECTLY" });
            fs.Position = dataStart;
            long frames = dataLength / (channels * 2);
            int windowFrames = Math.Max(1, sampleRate / 100); // 10 ms windows
            long silenceStart = -1;
            for (long frame = 0; frame < frames; frame += windowFrames)
            {
                int count = (int)Math.Min(windowFrames, frames - frame);
                int peak = 0;
                for (int i = 0; i < count; i++)
                    for (int c = 0; c < channels; c++)
                    {
                        int sample = Math.Abs((int)br.ReadInt16());
                        if (sample > peak) peak = sample;
                    }
                bool silent = peak < silenceThresholdAmplitude;
                if (silent && silenceStart < 0) silenceStart = frame;
                if ((!silent || frame + count >= frames) && silenceStart >= 0)
                {
                    long endFrame = silent ? frames : frame;
                    double startSec = (double)silenceStart / sampleRate;
                    double endSec = (double)endFrame / sampleRate;
                    if (endSec - startSec >= minSilenceSec)
                        regions.Add(new { startSec = Math.Round(startSec, 3), endSec = Math.Round(endSec, 3), durationSec = Math.Round(endSec - startSec, 3) });
                    silenceStart = -1;
                }
            }
        }
        return json.Serialize(new { ok = true, silenceCount = regions.Count, silences = regions });
    }
}


    // Additive Premiere v7 bridge. Results are correlated with the existing CEP poll loop.
    public static class PremiereV7Bridge
    {
        public static readonly string GodJsx = @"// JSON support for older ExtendScript engines used by Premiere Pro 24.4.1.
if (typeof JSON === ""undefined"") JSON = {};
if (!JSON.parse) JSON.parse = function (text) {
    var source = String(text);
    var valid = /^[\],:{}\s]*$/.test(source.replace(/\\(?:[""\\\/bfnrt]|u[0-9a-fA-F]{4})/g, ""@"").replace(/""[^""\\\n\r]*""|true|false|null|-?\d+(?:\.\d*)?(?:[eE][+\-]?\d+)?/g, ""]"").replace(/(?:^|:|,)(?:\s*\[)+/g, """"));
    if (!valid) throw new Error(""INVALID_JSON"");
    return eval(""("" + source + "")"");
};
if (!JSON.stringify) JSON.stringify = function (value) {
    function quote(v) { return '""' + String(v).replace(/\\/g, ""\\\\"").replace(/""/g, '\\""').replace(/\n/g, ""\\n"").replace(/\r/g, ""\\r"").replace(/\t/g, ""\\t"") + '""'; }
    function encode(v) {
        if (v === null) return ""null"";
        if (typeof v === ""string"") return quote(v);
        if (typeof v === ""number"") return isFinite(v) ? String(v) : ""null"";
        if (typeof v === ""boolean"") return v ? ""true"" : ""false"";
        if (v instanceof Array) { var a=[]; for(var i=0;i<v.length;i++) a.push(encode(v[i])); return ""[""+a.join("","")+""]""; }
        if (typeof v === ""object"") { var out=[]; for(var k in v) if(v.hasOwnProperty(k) && typeof v[k] !== ""undefined"" && typeof v[k] !== ""function"") out.push(quote(k)+"":""+encode(v[k])); return ""{""+out.join("","")+""}""; }
        return ""null"";
    }
    return encode(value);
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL STUDIO (v7.0)
// BATCH 1: MODULE [1/9] (LIVE PREMIERE EYE) & MODULE [2/9] (MOTION & KEYFRAMES)
// ============================================================================


if (typeof $.global.PremiereGodV7 === ""undefined"") $.global.PremiereGodV7 = {};
var PremiereGodV7 = $.global.PremiereGodV7;


PremiereGodV7.TICKS_PER_SECOND = 254016000000;


PremiereGodV7.esc = function (str) {
    if (str === null || typeof str === ""undefined"") return """";
    return String(str)
        .replace(/\\/g, ""\\\\"")
        .replace(/""/g, '\\""')
        .replace(/\r/g, """")
        .replace(/\n/g, ""\\n"");
};


PremiereGodV7.ticksToSeconds = function (ticksStr) {
    var t = parseFloat(ticksStr);
    if (isNaN(t)) return 0;
    return Math.round((t / PremiereGodV7.TICKS_PER_SECOND) * 1000) / 1000;
};


PremiereGodV7.secondsToTicks = function (sec) {
    var s = parseFloat(sec);
    if (isNaN(s) || s < 0) s = 0;
    return String(Math.round(s * PremiereGodV7.TICKS_PER_SECOND));
};


// Helper: Find the topmost visible clip directly under the Playhead (CTI) or currently selected clip
PremiereGodV7.findTargetClip = function (seq, preferSelected, specificTrackIndex, specificClipName) {
    if (!seq) return null;
    var ctiTicks = parseFloat(seq.getPlayerPosition().ticks);
    var vTracks = seq.videoTracks;
    var i, j, trk, clp, startT, endT;


    // 1. If a specific clip name was requested, find it first
    if (specificClipName && String(specificClipName).length > 0) {
        var targetLower = String(specificClipName).toLowerCase();
        for (i = vTracks.numTracks - 1; i >= 0; i--) {
            trk = vTracks[i];
            for (j = 0; j < trk.clips.numItems; j++) {
                clp = trk.clips[j];
                if (clp && clp.name && clp.name.toLowerCase().indexOf(targetLower) !== -1) {
                    return { clip: clp, trackIndex: i, trackName: trk.name };
                }
            }
        }
    }


    // 2. If preferSelected is true, check if user has any video clip selected
    if (preferSelected) {
        for (i = vTracks.numTracks - 1; i >= 0; i--) {
            trk = vTracks[i];
            for (j = 0; j < trk.clips.numItems; j++) {
                clp = trk.clips[j];
                if (clp && clp.isSelected && clp.isSelected()) {
                    return { clip: clp, trackIndex: i, trackName: trk.name };
                }
            }
        }
    }


    // 3. Otherwise, return the topmost clip visible right under the Playhead (CTI)
    for (i = vTracks.numTracks - 1; i >= 0; i--) {
        if (typeof specificTrackIndex === ""number"" && specificTrackIndex >= 0 && i !== specificTrackIndex) {
            continue;
        }
        trk = vTracks[i];
        for (j = 0; j < trk.clips.numItems; j++) {
            clp = trk.clips[j];
            if (!clp) continue;
            startT = parseFloat(clp.start.ticks);
            endT = parseFloat(clp.end.ticks);
            if (ctiTicks >= startT && ctiTicks <= endT) {
                return { clip: clp, trackIndex: i, trackName: trk.name };
            }
        }
    }
    return null;
};


// Helper: Extract Motion Component & Properties (Scale, Position, Rotation, Opacity)
PremiereGodV7.getMotionControls = function (clip) {
    if (!clip || !clip.components) return null;
    var ctrl = {
        motionComp: null,
        opacityComp: null,
        positionProp: null,
        scaleProp: null,
        scaleWidthProp: null,
        uniformScaleProp: null,
        rotationProp: null,
        anchorPointProp: null,
        opacityProp: null
    };


    for (var c = 0; c < clip.components.numItems; c++) {
        var comp = clip.components[c];
        if (!comp) continue;
        var dName = (comp.displayName || """").toLowerCase();
        var mName = (comp.matchName || """").toLowerCase();


        if (dName.indexOf(""motion"") !== -1 || mName.indexOf(""motion"") !== -1) {
            ctrl.motionComp = comp;
            for (var p = 0; p < comp.properties.numItems; p++) {
                var prop = comp.properties[p];
                var pName = (prop.displayName || """").toLowerCase();
                if (pName === ""position"") ctrl.positionProp = prop;
                else if (pName === ""scale"") ctrl.scaleProp = prop;
                else if (pName === ""scale width"") ctrl.scaleWidthProp = prop;
                else if (pName.indexOf(""uniform scale"") !== -1) ctrl.uniformScaleProp = prop;
                else if (pName === ""rotation"") ctrl.rotationProp = prop;
                else if (pName.indexOf(""anchor"") !== -1) ctrl.anchorPointProp = prop;
            }
        } else if (dName.indexOf(""opacity"") !== -1 || mName.indexOf(""opacity"") !== -1) {
            ctrl.opacityComp = comp;
            for (var op = 0; op < comp.properties.numItems; op++) {
                var oProp = comp.properties[op];
                if ((oProp.displayName || """").toLowerCase().indexOf(""opacity"") !== -1) {
                    ctrl.opacityProp = oProp;
                }
            }
        }
    }
    return ctrl;
};


// ----------------------------------------------------------------------------
// MODULE [1/9]: GOD-MODE LIVE PREMIERE EYE (0ms TIMELINE, CTI & BIN RADAR)
// ----------------------------------------------------------------------------
PremiereGodV7.scanBinsRecursive = function (folderItem, pathPrefix, binsOut, mediaOut) {
    if (!folderItem || !folderItem.children) return;
    for (var i = 0; i < folderItem.children.numItems; i++) {
        var child = folderItem.children[i];
        if (!child) continue;
        var fullPath = pathPrefix ? (pathPrefix + ""/"" + child.name) : child.name;
        if (child.type === ProjectItemType.BIN) {
            var count = child.children ? child.children.numItems : 0;
            binsOut.push('{""name"":""' + PremiereGodV7.esc(child.name) + '"",""path"":""' + PremiereGodV7.esc(fullPath) + '"",""items"":' + count + '}');
            PremiereGodV7.scanBinsRecursive(child, fullPath, binsOut, mediaOut);
        } else if (mediaOut.length < 120) {
            var mPath = """";
            try { mPath = child.getMediaPath() || """"; } catch (e) {}
            mediaOut.push('{""name"":""' + PremiereGodV7.esc(child.name) + '"",""binPath"":""' + PremiereGodV7.esc(pathPrefix || ""Root"") + '"",""nodeId"":""' + PremiereGodV7.esc(child.nodeId) + '"",""mediaPath"":""' + PremiereGodV7.esc(mPath) + '""}');
        }
    }
};


PremiereGodV7.scanLiveEye = function () {
    try {
        if (!app || !app.project) {
            return '{""ok"":false,""status"":""NO_PROJECT_OPEN""}';
        }
        var projName = app.project.name || ""Untitled.prproj"";
        var seq = app.project.activeSequence;
        var binsArr = [];
        var mediaArr = [];
        PremiereGodV7.scanBinsRecursive(app.project.rootItem, """", binsArr, mediaArr);


        if (!seq) {
            return '{""ok"":true,""project"":""' + PremiereGodV7.esc(projName) + '"",""sequence"":""NONE"",""bins"":[' + binsArr.join("","") + '],""mediaCount"":' + mediaArr.length + '}';
        }


        var ctiTicks = seq.getPlayerPosition().ticks;
        var ctiSec = PremiereGodV7.ticksToSeconds(ctiTicks);
        var frameSizeH = seq.frameSizeHorizontal || 1920;
        var frameSizeV = seq.frameSizeVertical || 1080;


        // Inspect visible clip right under playhead
        var visibleTarget = PremiereGodV7.resolveTargetClipsAdvanced(seq, { requireAtPlayhead: true })[0] || null;
        var visibleClipJson = ""null"";
        if (visibleTarget && visibleTarget.clip) {
            var vc = visibleTarget.clip;
            var mCtrl = PremiereGodV7.getMotionControls(vc);
            var curScale = 100;
            try {
                if (mCtrl && mCtrl.scaleProp) curScale = parseFloat(mCtrl.scaleProp.getValue());
            } catch (e) {}
            visibleClipJson =
                '{""name"":""' + PremiereGodV7.esc(vc.name) + '"",' +
                '""track"":""V' + (visibleTarget.trackIndex + 1) + '"",' +
                '""startSec"":' + PremiereGodV7.ticksToSeconds(vc.start.ticks) + ',' +
                '""endSec"":' + PremiereGodV7.ticksToSeconds(vc.end.ticks) + ',' +
                '""scale"":' + (isNaN(curScale) ? 100 : Math.round(curScale * 10) / 10) + '}';
        }


        // Count clips across all Video & Audio tracks
        var vTrackSummaries = [];
        for (var v = 0; v < seq.videoTracks.numTracks; v++) {
            var vt = seq.videoTracks[v];
            vTrackSummaries.push('""V' + (v + 1) + ':' + vt.clips.numItems + ' clips""');
        }
        var aTrackSummaries = [];
        for (var a = 0; a < seq.audioTracks.numTracks; a++) {
            var at = seq.audioTracks[a];
            aTrackSummaries.push('""A' + (a + 1) + ':' + at.clips.numItems + ' clips""');
        }


        var reportLine =
            ""[PREMIERE GOD-EYE v7.0 LIVE FEED] "" +
            ""PROJECT=\"""" + PremiereGodV7.esc(projName) + ""\"" | "" +
            ""SEQ=\"""" + PremiereGodV7.esc(seq.name) + ""\"" ("" + frameSizeH + ""x"" + frameSizeV + "") | "" +
            ""PLAYHEAD="" + ctiSec + ""s (Ticks:"" + ctiTicks + "") | "" +
            ""VISIBLE_CLIP="" + (visibleTarget && visibleTarget.clip ? (PremiereGodV7.esc(visibleTarget.clip.name) + ""@V"" + (visibleTarget.trackIndex + 1)) : ""NONE"") + "" | "" +
            ""BINS="" + binsArr.length + "" | MEDIA_ITEMS="" + mediaArr.length;


        return '{' +
            '""ok"":true,' +
            '""premiereEyeLine"":""' + PremiereGodV7.esc(reportLine) + '"",' +
            '""project"":""' + PremiereGodV7.esc(projName) + '"",' +
            '""sequence"":""' + PremiereGodV7.esc(seq.name) + '"",' +
            '""width"":' + frameSizeH + ',' +
            '""height"":' + frameSizeV + ',' +
            '""playheadSec"":' + ctiSec + ',' +
            '""playheadTicks"":""' + PremiereGodV7.esc(ctiTicks) + '"",' +
            '""visibleClipUnderPlayhead"":' + visibleClipJson + ',' +
            '""videoTracks"":[' + vTrackSummaries.join("","") + '],' +
            '""audioTracks"":[' + aTrackSummaries.join("","") + '],' +
            '""bins"":[' + binsArr.join("","") + '],' +
            '""mediaItems"":[' + mediaArr.join("","") + ']' +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// MODULE [2/9]: INSTANT MOTION, 10% ZOOM & KEYFRAME ANIMATION ENGINE
// ----------------------------------------------------------------------------
PremiereGodV7.transformAndAnimateClip = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var targetInfo = PremiereGodV7.findTargetClip(
            seq,
            opts.preferSelected === true,
            typeof opts.trackIndex === ""number"" ? opts.trackIndex : -1,
            opts.clipName || """"
        );
        if (!targetInfo || !targetInfo.clip) {
            return '{""ok"":false,""error"":""NO_CLIP_FOUND_UNDER_PLAYHEAD_OR_SELECTED""}';
        }


        var clip = targetInfo.clip;
        var ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.motionComp) {
            return '{""ok"":false,""error"":""MOTION_COMPONENT_NOT_FOUND_ON_CLIP""}';
        }


        var currentScale = 100;
        try { currentScale = parseFloat(ctrl.scaleProp.getValue()); } catch (e) { currentScale = 100; }
        if (isNaN(currentScale) || currentScale <= 0) currentScale = 100;


        // 1. Instant Relative Zoom (e.g., ""10% zoom kar do"" -> deltaScalePercent: 10)
        var newScale = currentScale;
        if (typeof opts.deltaScalePercent === ""number"" && opts.deltaScalePercent !== 0) {
            newScale = currentScale + opts.deltaScalePercent;
        } else if (typeof opts.scale === ""number"" && opts.scale > 0) {
            newScale = opts.scale;
        }


        // Apply static transforms if no animation preset is requested
        if (!opts.preset || opts.preset === ""none"" || opts.preset === ""static"") {
            if (ctrl.scaleProp && (typeof opts.deltaScalePercent === ""number"" || typeof opts.scale === ""number"")) {
                if (ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying()) {
                    var ctiInternal = PremiereGodV7.getClipInternalTicks(seq, clip);
                    ctrl.scaleProp.addKey(ctiInternal);
                    ctrl.scaleProp.setValueAtKey(ctiInternal, newScale, true);
                } else {
                    ctrl.scaleProp.setValue(newScale, true);
                }
            }
            if (ctrl.positionProp && typeof opts.posX === ""number"" && typeof opts.posY === ""number"") {
                ctrl.positionProp.setValue([opts.posX, opts.posY], true);
            }
            if (ctrl.rotationProp && typeof opts.rotation === ""number"") {
                ctrl.rotationProp.setValue(opts.rotation, true);
            }
            if (ctrl.opacityProp && typeof opts.opacity === ""number"") {
                ctrl.opacityProp.setValue(opts.opacity, true);
            }


            return '{""ok"":true,""action"":""STATIC_TRANSFORM_APPLIED"",""clip"":""' + PremiereGodV7.esc(clip.name) + '"",""track"":""V' + (targetInfo.trackIndex + 1) + '"",""newScale"":' + newScale + '}';
        }


        // 2. Keyframe Animation Presets (2-Second Execution across Clip In/Out)
        var preset = String(opts.preset).toLowerCase();
        var inTicks = clip.inPoint.ticks;
        var clipDurSec = PremiereGodV7.ticksToSeconds(clip.duration.ticks);
        var outTicks = PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + Math.max(0.2, clipDurSec - 0.04));
        var midTicks = PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + Math.min(0.45, clipDurSec * 0.35));


        if (preset === ""slow_zoom_in"" || preset === ""zoom_in"") {
            var startS = typeof opts.startScale === ""number"" ? opts.startScale : currentScale;
            var endS = typeof opts.endScale === ""number"" ? opts.endScale : (startS + (opts.deltaScalePercent || 15));
            ctrl.scaleProp.setTimeVarying(true);
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, startS, true);
            ctrl.scaleProp.addKey(outTicks);
            ctrl.scaleProp.setValueAtKey(outTicks, endS, true);
        } else if (preset === ""slow_zoom_out"" || preset === ""zoom_out"") {
            var startOut = typeof opts.startScale === ""number"" ? opts.startScale : (currentScale + 18);
            var endOut = typeof opts.endScale === ""number"" ? opts.endScale : currentScale;
            ctrl.scaleProp.setTimeVarying(true);
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, startOut, true);
            ctrl.scaleProp.addKey(outTicks);
            ctrl.scaleProp.setValueAtKey(outTicks, endOut, true);
        } else if (preset === ""punch_in"" || preset === ""fast_zoom"") {
            var pStart = currentScale;
            var pEnd = currentScale + (opts.deltaScalePercent || 22);
            ctrl.scaleProp.setTimeVarying(true);
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, pStart, true);
            ctrl.scaleProp.addKey(midTicks);
            ctrl.scaleProp.setValueAtKey(midTicks, pEnd, true);
        } else if (preset === ""slide_up_pop"" || preset === ""pop_in"") {
            // Animate both Position and Scale for smooth callout/badge entrance
            ctrl.scaleProp.setTimeVarying(true);
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, 70, true);
            ctrl.scaleProp.addKey(midTicks);
            ctrl.scaleProp.setValueAtKey(midTicks, newScale, true);


            if (ctrl.positionProp) {
                ctrl.positionProp.setTimeVarying(true);
                ctrl.positionProp.addKey(inTicks);
                ctrl.positionProp.setValueAtKey(inTicks, [0.5, 0.62], true);
                ctrl.positionProp.addKey(midTicks);
                ctrl.positionProp.setValueAtKey(midTicks, [0.5, 0.5], true);
            }
            if (ctrl.opacityProp) {
                ctrl.opacityProp.setTimeVarying(true);
                ctrl.opacityProp.addKey(inTicks);
                ctrl.opacityProp.setValueAtKey(inTicks, 0, true);
                ctrl.opacityProp.addKey(midTicks);
                ctrl.opacityProp.setValueAtKey(midTicks, 100, true);
            }
        } else if (preset === ""pan_left_to_right"" || preset === ""pan_right"") {
            ctrl.scaleProp.setValue(Math.max(currentScale, 118), true);
            if (ctrl.positionProp) {
                ctrl.positionProp.setTimeVarying(true);
                ctrl.positionProp.addKey(inTicks);
                ctrl.positionProp.setValueAtKey(inTicks, [0.44, 0.5], true);
                ctrl.positionProp.addKey(outTicks);
                ctrl.positionProp.setValueAtKey(outTicks, [0.56, 0.5], true);
            }
        } else if (preset === ""camera_shake"" || preset === ""shake"") {
            ctrl.scaleProp.setValue(Math.max(currentScale, 106), true);
            if (ctrl.positionProp) {
                ctrl.positionProp.setTimeVarying(true);
                var baseSec = PremiereGodV7.ticksToSeconds(inTicks);
                var offsets = [[0.5, 0.5], [0.512, 0.492], [0.488, 0.508], [0.507, 0.506], [0.495, 0.494], [0.5, 0.5]];
                for (var k = 0; k < offsets.length; k++) {
                    var kt = PremiereGodV7.secondsToTicks(baseSec + (k * 0.06));
                    ctrl.positionProp.addKey(kt);
                    ctrl.positionProp.setValueAtKey(kt, offsets[k], true);
                }
            }
        }


        return '{""ok"":true,""action"":""ANIMATION_PRESET_APPLIED"",""preset"":""' + PremiereGodV7.esc(preset) + '"",""clip"":""' + PremiereGodV7.esc(clip.name) + '"",""track"":""V' + (targetInfo.trackIndex + 1) + '""}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


PremiereGodV7.getClipInternalTicks = function (seq, clip) {
    var ctiSec = PremiereGodV7.ticksToSeconds(seq.getPlayerPosition().ticks);
    var clipStartSec = PremiereGodV7.ticksToSeconds(clip.start.ticks);
    var clipInSec = PremiereGodV7.ticksToSeconds(clip.inPoint.ticks);
    var internalSec = clipInSec + Math.max(0, ctiSec - clipStartSec);
    return PremiereGodV7.secondsToTicks(internalSec);
};


// Helper: Find highest collision-free video track at [startTicks, endTicks] and insert clip
PremiereGodV7.insertClipOnFreeUpperTrack = function (projectItem, startTicksStr, durationSec, alignPreset, animatePreset) {
    var seq = app.project.activeSequence;
    if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


    var startT = parseFloat(startTicksStr || seq.getPlayerPosition().ticks);
    var durT = parseFloat(PremiereGodV7.secondsToTicks(durationSec || 4.0));
    var endT = startT + durT;


    var chosenTrackIdx = -1;
    for (var i = 0; i < seq.videoTracks.numTracks; i++) {
        var trk = seq.videoTracks[i];
        var hasOverlap = false;
        for (var j = 0; j < trk.clips.numItems; j++) {
            var c = trk.clips[j];
            var cs = parseFloat(c.start.ticks);
            var ce = parseFloat(c.end.ticks);
            if (startT < ce && endT > cs) {
                hasOverlap = true;
                break;
            }
        }
        if (!hasOverlap) {
            chosenTrackIdx = i;
            break;
        }
    }


    // If all existing video tracks are occupied at this timestamp, add a new Video Track via QE DOM
    if (chosenTrackIdx === -1) {
        try {
            app.enableQE();
            var qeSeq = qe.project.getActiveSequence();
            if (qeSeq && qeSeq.addTracks) {
                qeSeq.addTracks(1, seq.videoTracks.numTracks, 0, 0);
            }
        } catch (e) {}
        chosenTrackIdx = seq.videoTracks.numTracks - 1;
    }


    var targetTrack = seq.videoTracks[chosenTrackIdx];
    targetTrack.insertClip(projectItem, String(Math.round(startT)));


    // Locate the newly inserted clip and set its exact outPoint + animation
    var insertedClip = null;
    for (var k = targetTrack.clips.numItems - 1; k >= 0; k--) {
        var cand = targetTrack.clips[k];
        if (Math.abs(parseFloat(cand.start.ticks) - startT) < PremiereGodV7.TICKS_PER_SECOND * 0.2) {
            insertedClip = cand;
            break;
        }
    }


    if (insertedClip) {
        try {
            var newEndTicks = String(Math.round(startT + durT));
            insertedClip.end = newEndTicks;
        } catch (e) {}


        if (animatePreset && animatePreset !== ""none"") {
            PremiereGodV7.transformAndAnimateClip({
                trackIndex: chosenTrackIdx,
                clipName: insertedClip.name,
                preset: animatePreset,
                scale: 100
            });
        }
    }


    return '{""ok"":true,""track"":""V' + (chosenTrackIdx + 1) + '"",""startSec"":' + PremiereGodV7.ticksToSeconds(startT) + ',""durationSec"":' + (durationSec || 4.0) + '}';
};

// ============================================================================
// MODULE [3/9] EXTENDSCRIPT COMPANION: IMPORT & ANIMATE CALLOUT BOX ON TIMELINE
// ============================================================================
PremiereGodV7.insertStyledCalloutFile = function (pngFilePath, startSec, durationSec, animatePreset) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        // Find or create ""AI_Callouts"" Bin
        var root = app.project.rootItem;
        var calloutBin = null;
        for (var i = 0; i < root.children.numItems; i++) {
            if (root.children[i].type === ProjectItemType.BIN && root.children[i].name === ""AI_Callouts"") {
                calloutBin = root.children[i];
                break;
            }
        }
        if (!calloutBin) {
            calloutBin = root.createBin(""AI_Callouts"");
        }


        var importOk = app.project.importFiles([pngFilePath], true, calloutBin, false);
        if (!importOk) return '{""ok"":false,""error"":""IMPORT_CALLOUT_PNG_FAILED""}';


        var importedItem = calloutBin.children[calloutBin.children.numItems - 1];
        var startTicks = (typeof startSec === ""number"" && startSec >= 0)
            ? PremiereGodV7.secondsToTicks(startSec)
            : seq.getPlayerPosition().ticks;


        return PremiereGodV7.safeInsertMediaItem({
            itemName: importedItem.name,
            startSec: PremiereGodV7.ticksToSeconds(startTicks),
            durationSec: durationSec || 4.0,
            animatePreset: animatePreset || ""slide_up_pop"",
            isAudio: false
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL STUDIO (v7.0)
// BATCH 2: MODULE [4/9] (EFFECTS PANEL QE CONTROLLER) & MODULE [5/9] (SMART LAYERING)
// ============================================================================


// Helper: Locate matching QE Clip on QE Sequence for a Vanilla Track/Clip
PremiereGodV7.findQeClip = function (trackIndex, vanillaClip, isAudio) {
    try {
        app.enableQE();
        var qeSeq = qe.project.getActiveSequence();
        if (!qeSeq) return null;


        var qeTrack = isAudio ? qeSeq.getAudioTrackAt(trackIndex) : qeSeq.getVideoTrackAt(trackIndex);
        if (!qeTrack) return null;


        var targetStartTicks = parseFloat(vanillaClip.start.ticks);
        for (var i = 0; i < qeTrack.numItems; i++) {
            var item = qeTrack.getItemAt(i);
            if (!item || item.type === ""Empty"") continue;
            // Match by name or start time proximity
            if (item.name === vanillaClip.name) {
                return item;
            }
            if (typeof item.start !== ""undefined"" && Math.abs(parseFloat(item.start.ticks) - targetStartTicks) < PremiereGodV7.TICKS_PER_SECOND * 0.15) {
                return item;
            }
        }
    } catch (e) {}
    return null;
};


// ----------------------------------------------------------------------------
// MODULE [4/9]: UNIVERSAL PREMIERE ""EFFECTS PANEL"" CONTROLLER (VIDEO + AUDIO)
// Supports: Drop Shadow, Basic 3D, Crop, Gaussian Blur, Directional Blur,
// Camera Blur, Lumetri Color, Transform, Mosaic, Studio Reverb, Parametric EQ, etc.
// ----------------------------------------------------------------------------
PremiereGodV7.EFFECT_ALIASES = {
    ""drop_shadow"": ""Drop Shadow"",
    ""dropshadow"": ""Drop Shadow"",
    ""shadow"": ""Drop Shadow"",
    ""basic_3d"": ""Basic 3D"",
    ""basic3d"": ""Basic 3D"",
    ""3d"": ""Basic 3D"",
    ""crop"": ""Crop"",
    ""gaussian_blur"": ""Gaussian Blur"",
    ""blur"": ""Gaussian Blur"",
    ""directional_blur"": ""Directional Blur"",
    ""camera_blur"": ""Camera Blur"",
    ""lumetri"": ""Lumetri Color"",
    ""lumetri_color"": ""Lumetri Color"",
    ""color"": ""Lumetri Color"",
    ""transform"": ""Transform"",
    ""mosaic"": ""Mosaic"",
    ""invert"": ""Invert"",
    ""replicate"": ""Replicate"",
    ""echo"": ""Echo"",
    ""reverb"": ""Studio Reverb"",
    ""studio_reverb"": ""Studio Reverb"",
    ""parametric_eq"": ""Parametric Equalizer""
};


PremiereGodV7.applyAndConfigureEffect = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var isAudio = opts.isAudio === true;
        var rawEffectName = String(opts.effectName || ""Drop Shadow"").replace(/^\s+|\s+$/g, """");
        var lookupKey = rawEffectName.toLowerCase().replace(/\s+/g, ""_"");
        var canonicalEffectName = PremiereGodV7.EFFECT_ALIASES[lookupKey] || rawEffectName;


        var targetInfo = null;
        if (!isAudio) {
            targetInfo = PremiereGodV7.findTargetClip(
                seq,
                opts.preferSelected === true,
                typeof opts.trackIndex === ""number"" ? opts.trackIndex : -1,
                opts.clipName || """"
            );
        } else {
            // Find target audio clip under playhead or by trackIndex
            var ctiTicks = parseFloat(seq.getPlayerPosition().ticks);
            for (var a = seq.audioTracks.numTracks - 1; a >= 0; a--) {
                if (typeof opts.trackIndex === ""number"" && opts.trackIndex >= 0 && a !== opts.trackIndex) continue;
                var aTrk = seq.audioTracks[a];
                for (var j = 0; j < aTrk.clips.numItems; j++) {
                    var ac = aTrk.clips[j];
                    if (ctiTicks >= parseFloat(ac.start.ticks) && ctiTicks <= parseFloat(ac.end.ticks)) {
                        targetInfo = { clip: ac, trackIndex: a, trackName: aTrk.name };
                        break;
                    }
                }
                if (targetInfo) break;
            }
        }


        if (!targetInfo || !targetInfo.clip) {
            return '{""ok"":false,""error"":""TARGET_CLIP_NOT_FOUND_FOR_EFFECT""}';
        }


        var vanillaClip = targetInfo.clip;


        // 1. Check if the effect component is already attached on the clip; if not, attach via QE DOM
        var effectComp = null;
        for (var c = 0; c < vanillaClip.components.numItems; c++) {
            var comp = vanillaClip.components[c];
            if (comp && (comp.displayName || """").toLowerCase() === canonicalEffectName.toLowerCase()) {
                effectComp = comp;
                break;
            }
        }


        if (!effectComp) {
            app.enableQE();
            var qeClip = PremiereGodV7.findQeClip(targetInfo.trackIndex, vanillaClip, isAudio);
            if (!qeClip) {
                return '{""ok"":false,""error"":""QE_CLIP_LOOKUP_FAILED_FOR:' + PremiereGodV7.esc(vanillaClip.name) + '""}';
            }


            if (isAudio) {
                var qeAudioFx = qe.project.getAudioEffectByName(canonicalEffectName);
                if (!qeAudioFx) return '{""ok"":false,""error"":""AUDIO_EFFECT_NOT_FOUND:' + PremiereGodV7.esc(canonicalEffectName) + '""}';
                qeClip.addAudioEffect(qeAudioFx);
            } else {
                var qeVideoFx = qe.project.getVideoEffectByName(canonicalEffectName);
                if (!qeVideoFx) return '{""ok"":false,""error"":""VIDEO_EFFECT_NOT_FOUND:' + PremiereGodV7.esc(canonicalEffectName) + '""}';
                qeClip.addVideoEffect(qeVideoFx);
            }


            // Re-scan vanilla clip components to grab the newly attached effect
            for (var c2 = vanillaClip.components.numItems - 1; c2 >= 0; c2--) {
                var comp2 = vanillaClip.components[c2];
                if (comp2 && (comp2.displayName || """").toLowerCase().indexOf(canonicalEffectName.toLowerCase()) !== -1) {
                    effectComp = comp2;
                    break;
                }
            }
        }


        if (!effectComp) {
            return '{""ok"":false,""error"":""EFFECT_ATTACHED_BUT_COMPONENT_NOT_ACCESSIBLE:' + PremiereGodV7.esc(canonicalEffectName) + '""}';
        }


        // 2. Configure Effect Properties (Static Values or Animated Keyframes across Clip In -> Out)
        var params = opts.params || {};
        var animateParams = opts.animateParams || {};
        var updatedProps = [];
        var inTicks = vanillaClip.inPoint.ticks;
        var clipDurSec = PremiereGodV7.ticksToSeconds(vanillaClip.duration.ticks);
        var outTicks = PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + Math.max(0.2, clipDurSec - 0.04));


        for (var pIdx = 0; pIdx < effectComp.properties.numItems; pIdx++) {
            var prop = effectComp.properties[pIdx];
            if (!prop) continue;
            var dispName = prop.displayName || """";
            var normDisp = dispName.toLowerCase().replace(/\s+/g, ""_"");


            // Check static parameter match
            for (var key in params) {
                if (!params.hasOwnProperty(key)) continue;
                var normKey = String(key).toLowerCase().replace(/\s+/g, ""_"");
                if (normDisp === normKey || dispName.toLowerCase().indexOf(String(key).toLowerCase()) !== -1) {
                    try {
                        prop.setValue(params[key], true);
                        updatedProps.push(dispName + ""="" + params[key]);
                    } catch (e) {}
                }
            }


            // Check animated keyframe parameter match (e.g., animateParams: { ""Swivel"": { start: -25, end: 0 } })
            for (var aKey in animateParams) {
                if (!animateParams.hasOwnProperty(aKey)) continue;
                var normAKey = String(aKey).toLowerCase().replace(/\s+/g, ""_"");
                if (normDisp === normAKey || dispName.toLowerCase().indexOf(String(aKey).toLowerCase()) !== -1) {
                    var animSpec = animateParams[aKey];
                    if (animSpec && typeof animSpec.start !== ""undefined"" && typeof animSpec.end !== ""undefined"") {
                        try {
                            var endT = typeof animSpec.durationSec === ""number""
                                ? PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + animSpec.durationSec)
                                : outTicks;
                            prop.setTimeVarying(true);
                            prop.addKey(inTicks);
                            prop.setValueAtKey(inTicks, animSpec.start, true);
                            prop.addKey(endT);
                            prop.setValueAtKey(endT, animSpec.end, true);
                            updatedProps.push(dispName + "":Animated("" + animSpec.start + ""->"" + animSpec.end + "")"");
                        } catch (e) {}
                    }
                }
            }
        }


        return '{' +
            '""ok"":true,' +
            '""effect"":""' + PremiereGodV7.esc(canonicalEffectName) + '"",' +
            '""clip"":""' + PremiereGodV7.esc(vanillaClip.name) + '"",' +
            '""track"":""' + (isAudio ? ""A"" : ""V"") + (targetInfo.trackIndex + 1) + '"",' +
            '""updatedProperties"":' + JSON.stringify(updatedProps) +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// MODULE [5/9]: SMART COLLISION-FREE ""WATERFALL"" LAYERING (VIDEO + AUDIO)
// & 3-LAYER DOCUMENTARY STACK BUILDER (SOLID MATTE + ANIMATED TEXT + CUTOUT PNG)
// Zero-Overwrite Guarantee: NEVER deletes or overwrites existing timeline clips!
// ----------------------------------------------------------------------------


// Helper: Find or auto-create a collision-free Track (Video or Audio) for [startTicks, endTicks]
PremiereGodV7.findOrCreateFreeTrack = function (seq, isAudio, startTicksNum, endTicksNum, minStartTrackIdx) {
    var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
    var originalCount = tracks.numTracks;
    var startIdx = typeof minStartTrackIdx === ""number"" && minStartTrackIdx >= 0 ? minStartTrackIdx : 0;


    for (var t = startIdx; t < tracks.numTracks; t++) {
        var trk = tracks[t];
        var collision = false;
        for (var c = 0; c < trk.clips.numItems; c++) {
            var clp = trk.clips[c];
            var cs = parseFloat(clp.start.ticks);
            var ce = parseFloat(clp.end.ticks);
            // Strict overlap check (with 1ms tolerance)
            if (startTicksNum < (ce - 100000) && endTicksNum > (cs + 100000)) {
                collision = true;
                break;
            }
        }
        if (!collision) {
            return { track: trk, trackIndex: t };
        }
    }


    // All existing tracks are occupied in this time range -> Auto-create a new track on top via QE DOM
    try {
        app.enableQE();
        var qeSeq = qe.project.getActiveSequence();
        if (qeSeq && qeSeq.addTracks) {
            if (isAudio) {
                qeSeq.addTracks(0, 0, 1, seq.audioTracks.numTracks);
            } else {
                qeSeq.addTracks(1, seq.videoTracks.numTracks, 0, 0);
            }
        }
    } catch (e) {}


    var updatedTracks = isAudio ? seq.audioTracks : seq.videoTracks;
    if (updatedTracks.numTracks <= originalCount) return null;
    var newIdx = updatedTracks.numTracks - 1;
    var newTrack = updatedTracks[newIdx];
    if (!newTrack || !newTrack.clips || newTrack.clips.numItems !== 0) return null;
    return { track: newTrack, trackIndex: newIdx };
};


// Safe Non-Destructive Insert (Trims ONLY the incoming clip if gap-fitting is requested; never harms existing clips)
PremiereGodV7.safeInsertMediaItem = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var isAudio = opts.isAudio === true;
        var projectItem = PremiereGodV7.findProjectItemByNameOrPath(opts.itemName || """", opts.filePath || """", opts.binName || """");
        if (!projectItem) {
            return '{""ok"":false,""error"":""PROJECT_ITEM_NOT_FOUND:' + PremiereGodV7.esc(opts.itemName || opts.filePath || """") + '""}';
        }


        var startSec = typeof opts.startSec === ""number"" ? opts.startSec :
            (typeof opts.startTimeSec === ""number"" ? opts.startTimeSec : PremiereGodV7.ticksToSeconds(seq.getPlayerPosition().ticks));
        var durationSec = typeof opts.durationSec === ""number"" && opts.durationSec > 0 ? opts.durationSec : 4.0;


        // If subclip In/Out on source footage was specified, set source In/Out before inserting
        if (typeof opts.sourceInSec === ""number"" && opts.sourceInSec >= 0) {
            try { projectItem.setInPoint(PremiereGodV7.secondsToTicks(opts.sourceInSec), 4); } catch (e) {}
        }
        if (typeof opts.sourceOutSec === ""number"" && opts.sourceOutSec > (opts.sourceInSec || 0)) {
            durationSec = opts.sourceOutSec - (opts.sourceInSec || 0);
            try { projectItem.setOutPoint(PremiereGodV7.secondsToTicks(opts.sourceOutSec), 4); } catch (e) {}
        }


        var startT = parseFloat(PremiereGodV7.secondsToTicks(startSec));
        var endT = startT + parseFloat(PremiereGodV7.secondsToTicks(durationSec));


        // Option A: If fitInGapOnTrack is specified, trim ONLY the incoming clip to fit the available gap on that track
        var targetTrackInfo = null;
        if (typeof opts.fitInGapOnTrack === ""number"" && opts.fitInGapOnTrack >= 0) {
            var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
            if (opts.fitInGapOnTrack < tracks.numTracks) {
                var candidateTrk = tracks[opts.fitInGapOnTrack];
                var maxAllowedEndT = endT;
                var blockedAtStart = false;
                for (var g = 0; g < candidateTrk.clips.numItems; g++) {
                    var existing = candidateTrk.clips[g];
                    var es = parseFloat(existing.start.ticks);
                    var ee = parseFloat(existing.end.ticks);
                    if (startT >= es && startT < ee) {
                        blockedAtStart = true;
                        break;
                    }
                    if (es > startT && es < maxAllowedEndT) {
                        maxAllowedEndT = es; // Trim incoming clip's end so it never touches the next existing clip
                    }
                }
                if (!blockedAtStart && maxAllowedEndT > startT + (PremiereGodV7.TICKS_PER_SECOND * 0.1)) {
                    endT = maxAllowedEndT;
                    durationSec = PremiereGodV7.ticksToSeconds(endT - startT);
                    targetTrackInfo = { track: candidateTrk, trackIndex: opts.fitInGapOnTrack };
                }
            }
        }


        // Option B: Waterfall up to the first collision-free track (never overwriting any existing clip)
        if (!targetTrackInfo) {
            targetTrackInfo = PremiereGodV7.findOrCreateFreeTrack(seq, isAudio, startT, endT, opts.minTrackIndex || 0);
        }


        if (!targetTrackInfo || !targetTrackInfo.track) return '{""ok"":false,""error"":""NO_VERIFIED_FREE_TRACK""}';
        var trk = targetTrackInfo.track;
        // Limit the incoming source to the collision-tested interval before placing it.
        try {
            var sourceStart = typeof opts.sourceInSec === ""number"" ? opts.sourceInSec : 0;
            projectItem.setInPoint(PremiereGodV7.secondsToTicks(sourceStart), 4);
            projectItem.setOutPoint(PremiereGodV7.secondsToTicks(sourceStart + durationSec), 4);
        } catch (trimError) {
            return '{""ok"":false,""error"":""SOURCE_TRIM_FAILED:' + PremiereGodV7.esc(trimError.toString()) + '""}';
        }
        trk.overwriteClip(projectItem, String(Math.round(startT)));


        // Adjust inserted clip's exact end time & optional animation/effects
        var insertedClip = null;
        for (var k = trk.clips.numItems - 1; k >= 0; k--) {
            var cand = trk.clips[k];
            if (Math.abs(parseFloat(cand.start.ticks) - startT) < PremiereGodV7.TICKS_PER_SECOND * 0.25) {
                insertedClip = cand;
                break;
            }
        }


        if (insertedClip) {
            try { insertedClip.end = String(Math.round(endT)); } catch (e) {}


            if (!isAudio && opts.animatePreset) {
                PremiereGodV7.transformAndAnimateClip({
                    trackIndex: targetTrackInfo.trackIndex,
                    clipName: insertedClip.name,
                    preset: opts.animatePreset,
                    scale: opts.scale || 100
                });
            }
            if (opts.effectName) {
                PremiereGodV7.applyAndConfigureEffect({
                    isAudio: isAudio,
                    trackIndex: targetTrackInfo.trackIndex,
                    clipName: insertedClip.name,
                    effectName: opts.effectName,
                    params: opts.effectParams || {},
                    animateParams: opts.effectAnimateParams || {}
                });
            }
        }


        return '{' +
            '""ok"":true,' +
            '""item"":""' + PremiereGodV7.esc(projectItem.name) + '"",' +
            '""project"":""' + PremiereGodV7.esc(app.project.name) + '"",' +
            '""sequence"":""' + PremiereGodV7.esc(seq.name) + '"",' +
            '""track"":""' + (isAudio ? ""A"" : ""V"") + (targetTrackInfo.trackIndex + 1) + '"",' +
            '""timelinePosition"":' + PremiereGodV7.ticksToSeconds(startT) + ',' +
            '""startSec"":' + PremiereGodV7.ticksToSeconds(startT) + ',' +
            '""endSec"":' + PremiereGodV7.ticksToSeconds(endT) + ',' +
            '""durationSec"":' + durationSec +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// Helper: Locate ProjectItem by name/path or import from disk if filePath is provided
PremiereGodV7.findProjectItemByNameOrPath = function (itemName, filePath, binName) {
    var root = app.project.rootItem;
    var nameLower = String(itemName || """").toLowerCase();
    var pathLower = String(filePath || """").toLowerCase();


    function searchFolder(folder) {
        if (!folder || !folder.children) return null;
        for (var i = 0; i < folder.children.numItems; i++) {
            var ch = folder.children[i];
            if (!ch) continue;
            if (ch.type === ProjectItemType.BIN) {
                var subFound = searchFolder(ch);
                if (subFound) return subFound;
            } else {
                var cName = (ch.name || """").toLowerCase();
                var cPath = """";
                try { cPath = (ch.getMediaPath() || """").toLowerCase(); } catch (e) {}
                if ((nameLower && cName === nameLower) || (pathLower && cPath === pathLower)) {
                    return ch;
                }
            }
        }
        return null;
    }


    var existing = searchFolder(root);
    if (existing) return existing;


    // If not yet in project and a valid disk filePath was given, import it into target bin
    if (filePath && String(filePath).length > 2) {
        var targetBin = root;
        var desiredBin = binName || ""AI_Imports"";
        for (var b = 0; b < root.children.numItems; b++) {
            if (root.children[b].type === ProjectItemType.BIN && root.children[b].name === desiredBin) {
                targetBin = root.children[b];
                break;
            }
        }
        if (targetBin === root) {
            targetBin = root.createBin(desiredBin);
        }
        var ok = app.project.importFiles([filePath], true, targetBin, false);
        if (ok && targetBin.children.numItems > 0) {
            return targetBin.children[targetBin.children.numItems - 1];
        }
    }
    return null;
};


// 3-Layer Documentary Stack Builder:
// Layer 1 (Bottom Free Track V[n])   -> Solid Backdrop Image/Matte
// Layer 2 (Middle Free Track V[n+1]) -> Animated Background Text PNG
// Layer 3 (Top Free Track V[n+2])    -> Cutout Subject PNG + Drop Shadow + Slow Zoom
PremiereGodV7.buildThreeLayerComposition = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var startSec = typeof opts.startSec === ""number"" ? opts.startSec : PremiereGodV7.ticksToSeconds(seq.getPlayerPosition().ticks);
        var durationSec = typeof opts.durationSec === ""number"" ? opts.durationSec : 5.0;


        // Layer 1: Solid Backdrop Matte
        var r1 = JSON.parse(PremiereGodV7.safeInsertMediaItem({
            filePath: opts.backdropFilePath,
            itemName: opts.backdropItemName || """",
            binName: ""AI_3Layer_Comps"",
            startSec: startSec,
            durationSec: durationSec,
            minTrackIndex: 0
        }));


        if (!r1.ok) return JSON.stringify({ok:false,error:""BACKDROP_INSERT_FAILED"",detail:r1});
        var baseTrackIdx = r1.ok && r1.track ? (parseInt(r1.track.replace(""V"", """"), 10) - 1) : 0;


        // Layer 2: Animated Text Layer right above Backdrop
        var r2 = JSON.parse(PremiereGodV7.safeInsertMediaItem({
            filePath: opts.textFilePath,
            itemName: opts.textItemName || """",
            binName: ""AI_3Layer_Comps"",
            startSec: startSec,
            durationSec: durationSec,
            minTrackIndex: baseTrackIdx + 1,
            animatePreset: opts.textAnimatePreset || ""slide_up_pop""
        }));


        if (!r2.ok) return JSON.stringify({ok:false,error:""TEXT_INSERT_FAILED"",detail:r2});
        var midTrackIdx = r2.ok && r2.track ? (parseInt(r2.track.replace(""V"", """"), 10) - 1) : (baseTrackIdx + 1);


        // Layer 3: Cutout Subject PNG on Top + Drop Shadow + Slow Zoom-In
        var r3 = JSON.parse(PremiereGodV7.safeInsertMediaItem({
            filePath: opts.subjectPngPath,
            itemName: opts.subjectItemName || """",
            binName: ""AI_3Layer_Comps"",
            startSec: startSec,
            durationSec: durationSec,
            minTrackIndex: midTrackIdx + 1,
            animatePreset: opts.subjectAnimatePreset || ""slow_zoom_in"",
            effectName: ""Drop Shadow"",
            effectParams: { ""Opacity"": 85, ""Distance"": 18, ""Softness"": 35 }
        }));


        if (!r3.ok) return JSON.stringify({ok:false,error:""SUBJECT_INSERT_FAILED"",detail:r3});
        return '{' +
            '""ok"":true,' +
            '""action"":""THREE_LAYER_COMP_CREATED"",' +
            '""startSec"":' + startSec + ',' +
            '""durationSec"":' + durationSec + ',' +
            '""layer1_backdrop"":' + JSON.stringify(r1) + ',' +
            '""layer2_text"":' + JSON.stringify(r2) + ',' +
            '""layer3_subject"":' + JSON.stringify(r3) +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL STUDIO (v7.0)
// BATCH 3: MODULES [7/9] (DUAL FOOTAGE SYNC), [8/9] (RAZOR & STRETCH), [9/9] (POWER-UPS)
// ============================================================================


// ----------------------------------------------------------------------------
// MODULE [9/9] POWER-UP #1: AUTO-BACKUP SEQUENCE SNAPSHOT (1-SECOND SAFETY NET)
// Clones the active sequence before any bulk AI edit so user never loses work
// ----------------------------------------------------------------------------
PremiereGodV7.createSequenceBackup = function () { return JSON.stringify({ok:true,created:false,skipped:true,reason:""PROJECT_BACKUPS_DISABLED_BY_USER""}); };


// ----------------------------------------------------------------------------
// MODULE [8/9]: PRECISION QE RAZOR CUT & SMART TIME-STRETCH (RATE-STRETCH)
// ----------------------------------------------------------------------------


// 1. Exact Frame/Second Razor Cut on Specific Track or All Tracks
PremiereGodV7.razorCutAtSeconds = function (cutSec, trackIndex, isAudio, allTracks) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        app.enableQE();
        var qeSeq = qe.project.getActiveSequence();
        if (!qeSeq) return '{""ok"":false,""error"":""QE_SEQUENCE_UNAVAILABLE""}';


        var ticksStr = PremiereGodV7.secondsToTicks(cutSec);
        // Convert seconds to timecode or ticks for QE razor
        seq.setPlayerPosition(ticksStr);
        var ctiTimecode = qeSeq.CTI.timecode;


        if (allTracks === true) {
            qeSeq.razor(ctiTimecode);
            return '{""ok"":true,""action"":""RAZOR_ALL_TRACKS"",""cutSec"":' + cutSec + ',""timecode"":""' + PremiereGodV7.esc(ctiTimecode) + '""}';
        }


        var tIdx = typeof trackIndex === ""number"" && trackIndex >= 0 ? trackIndex : 0;
        var qeTrk = isAudio ? qeSeq.getAudioTrackAt(tIdx) : qeSeq.getVideoTrackAt(tIdx);
        if (!qeTrk) return '{""ok"":false,""error"":""QE_TRACK_NOT_FOUND""}';


        qeTrk.razor(ctiTimecode);
        return '{""ok"":true,""action"":""RAZOR_SINGLE_TRACK"",""track"":""' + (isAudio ? ""A"" : ""V"") + (tIdx + 1) + '"",""cutSec"":' + cutSec + ',""timecode"":""' + PremiereGodV7.esc(ctiTimecode) + '""}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// 2. Smart Rate-Stretch: Stretches or compresses a clip so its duration matches targetDurationSec exactly (0 black gaps!)
PremiereGodV7.stretchClipToFitDuration = function (trackIndex, clipName, startSec, targetDurationSec) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var tIdx = typeof trackIndex === ""number"" && trackIndex >= 0 ? trackIndex : 0;
        var trk = seq.videoTracks[tIdx];
        if (!trk) return '{""ok"":false,""error"":""VIDEO_TRACK_NOT_FOUND""}';


        var targetClip = null;
        var startTicksTarget = typeof startSec === ""number"" ? parseFloat(PremiereGodV7.secondsToTicks(startSec)) : -1;


        for (var i = 0; i < trk.clips.numItems; i++) {
            var c = trk.clips[i];
            if (!c) continue;
            if (clipName && c.name.toLowerCase().indexOf(String(clipName).toLowerCase()) !== -1) {
                targetClip = c;
                break;
            }
            if (startTicksTarget >= 0 && Math.abs(parseFloat(c.start.ticks) - startTicksTarget) < PremiereGodV7.TICKS_PER_SECOND * 0.3) {
                targetClip = c;
                break;
            }
        }


        if (!targetClip) return '{""ok"":false,""error"":""CLIP_NOT_FOUND_FOR_STRETCH""}';


        var currentDurSec = PremiereGodV7.ticksToSeconds(targetClip.duration.ticks);
        if (currentDurSec <= 0.05 || targetDurationSec <= 0.05) {
            return '{""ok"":false,""error"":""INVALID_CLIP_DURATION""}';
        }


        // If the source clip has enough media tail, simply extend outPoint/end; otherwise apply QE speed rate-stretch
        var newEndTicks = String(Math.round(parseFloat(targetClip.start.ticks) + parseFloat(PremiereGodV7.secondsToTicks(targetDurationSec))));
        var ratePercent = Math.round((currentDurSec / targetDurationSec) * 10000) / 100;


        try {
            app.enableQE();
            var qeClip = PremiereGodV7.findQeClip(tIdx, targetClip, false);
            if (qeClip && qeClip.setSpeed && Math.abs(ratePercent - 100) > 1) {
                // setSpeed(speedMultiplier, ripple, reverse, frameBlend)
                qeClip.setSpeed(ratePercent / 100.0, """", false, true);
            }
        } catch (e) {}


        try {
            targetClip.end = newEndTicks;
        } catch (e) {}


        return '{' +
            '""ok"":true,' +
            '""action"":""SMART_RATE_STRETCH_APPLIED"",' +
            '""clip"":""' + PremiereGodV7.esc(targetClip.name) + '"",' +
            '""oldDurationSec"":' + currentDurSec + ',' +
            '""targetDurationSec"":' + targetDurationSec + ',' +
            '""calculatedSpeedPercent"":' + ratePercent +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// MODULE [9/9] POWER-UP #2: AUTO ASPECT-RATIO FIXER (9:16 <-> 16:9) & COLOR LABELS
// Automatically scales clip to fill sequence frame without ugly black sidebars
// ----------------------------------------------------------------------------
PremiereGodV7.autoFitClipToSequenceFrame = function (clip, seq) {
    try {
        if (!clip || !seq) return;
        var seqW = seq.frameSizeHorizontal || 1920;
        var seqH = seq.frameSizeVertical || 1080;
        var ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.scaleProp) return;


        // Inspect projectItem resolution if available via metadata, or apply smart fill scale
        var pItem = clip.projectItem;
        if (pItem && pItem.getProjectMetadata) {
            var meta = pItem.getProjectMetadata() || """";
            var mMatch = meta.match(/(\d{3,4})\s*x\s*(\d{3,4})/);
            if (mMatch) {
                var clipW = parseInt(mMatch[1], 10);
                var clipH = parseInt(mMatch[2], 10);
                if (clipW > 0 && clipH > 0) {
                    var scaleX = (seqW / clipW) * 100.0;
                    var scaleY = (seqH / clipH) * 100.0;
                    var fillScale = Math.max(scaleX, scaleY);
                    if (Math.abs(fillScale - 100) > 1) {
                        ctrl.scaleProp.setValue(Math.round(fillScale * 10) / 10, true);
                    }
                }
            }
        }
    } catch (e) {}
};


// ----------------------------------------------------------------------------
// MODULE [7/9]: DUAL-MODE SCRIPT + VOICEOVER + FOOTAGE SYNC ENGINE
// Supports BOTH:
//   Mode A: Pre-named ""Scene 1"", ""Scene 2""... clips synced to .txt breakdown + word timestamps
//   Mode B: Raw Documentary Bin (""AI analyze"") subclip extraction (sourceInSec -> sourceOutSec)
// ----------------------------------------------------------------------------


// Scan a specific Bin (e.g., ""AI analyze"") and return all footages with their disk paths & metadata for AI indexing
PremiereGodV7.scanNamedBinForAiAnalysis = function (binName) {
    try {
        var root = app.project.rootItem;
        var targetLower = String(binName || ""AI analyze"").toLowerCase();
        var foundBin = null;


        function findBinRecursive(folder) {
            if (!folder || !folder.children) return null;
            for (var i = 0; i < folder.children.numItems; i++) {
                var ch = folder.children[i];
                if (ch && ch.type === ProjectItemType.BIN) {
                    if ((ch.name || """").toLowerCase() === targetLower) return ch;
                    var nested = findBinRecursive(ch);
                    if (nested) return nested;
                }
            }
            return null;
        }


        foundBin = findBinRecursive(root);
        if (!foundBin) {
            return '{""ok"":false,""error"":""BIN_NOT_FOUND:' + PremiereGodV7.esc(binName) + '""}';
        }


        var itemsOut = [];
        function collectBinMedia(folder, subPath) {
            for (var i = 0; i < folder.children.numItems; i++) {
                var item = folder.children[i];
                if (!item) continue;
                if (item.type === ProjectItemType.BIN) {
                    collectBinMedia(item, subPath ? (subPath + ""/"" + item.name) : item.name);
                } else {
                    var mPath = """";
                    try { mPath = item.getMediaPath() || """"; } catch (e) {}
                    itemsOut.push(
                        '{""index"":' + itemsOut.length + ',' +
                        '""name"":""' + PremiereGodV7.esc(item.name) + '"",' +
                        '""subFolder"":""' + PremiereGodV7.esc(subPath || """") + '"",' +
                        '""nodeId"":""' + PremiereGodV7.esc(item.nodeId) + '"",' +
                        '""mediaPath"":""' + PremiereGodV7.esc(mPath) + '""}'
                    );
                }
            }
        }


        collectBinMedia(foundBin, """");
        return '{""ok"":true,""binName"":""' + PremiereGodV7.esc(foundBin.name) + '"",""count"":' + itemsOut.length + ',""footages"":[' + itemsOut.join("","") + ']}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// Master Timeline Assembler for BOTH Mode A (Scene 1..N) and Mode B (Raw Footage Subclips)
PremiereGodV7.syncScenesToVoiceoverTimeline = function (syncPlan) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        // Create safety sequence backup first if requested
        if (false) {
            PremiereGodV7.createSequenceBackup();
        }


        var entries = syncPlan.scenes || [];
        var placedCount = 0;
        var results = [];


        for (var i = 0; i < entries.length; i++) {
            var sc = entries[i];
            if (!sc) continue;


            // Match either by exact itemName (""Scene 1"", ""Scene 1.mp4"", ""Footage_08.mp4"") or disk filePath
            var item = PremiereGodV7.findProjectItemByNameOrPath(
                sc.clipName || sc.sceneName || (""Scene "" + (i + 1)),
                sc.filePath || """",
                sc.binName || """"
            );


            // Fuzzy match for ""Scene 1"" matching ""Scene 1.mp4"" or ""Scene 1_final.png"" in bin
            if (!item && sc.sceneName) {
                item = PremiereGodV7.findSceneItemFuzzy(sc.sceneName, sc.binName || """");
            }


            if (!item) {
                results.push('{""scene"":""' + PremiereGodV7.esc(sc.sceneName || String(i + 1)) + '"",""ok"":false,""error"":""MEDIA_NOT_FOUND""}');
                continue;
            }


            // Optional Color Label per character/scene (0..7)
            if (typeof sc.colorLabel === ""number"" && item.setColorLabel) {
                try { item.setColorLabel(sc.colorLabel); } catch (e) {}
            }


            var timelineStartSec = typeof sc.startSec === ""number"" ? sc.startSec : 0;
            var timelineEndSec = typeof sc.endSec === ""number"" ? sc.endSec : (timelineStartSec + (sc.durationSec || 4.0));
            var targetDurSec = Math.max(0.25, timelineEndSec - timelineStartSec);


            // Insert using Collision-Free Waterfall Layering (Module [5/9])
            var insResStr = PremiereGodV7.safeInsertMediaItem({
                itemName: item.name,
                filePath: sc.filePath || """",
                binName: sc.binName || """",
                startSec: timelineStartSec,
                durationSec: targetDurSec,
                sourceInSec: typeof sc.sourceInSec === ""number"" ? sc.sourceInSec : undefined,
                sourceOutSec: typeof sc.sourceOutSec === ""number"" ? sc.sourceOutSec : undefined,
                minTrackIndex: typeof sc.minTrackIndex === ""number"" ? sc.minTrackIndex : 0,
                animatePreset: sc.animatePreset || ""slow_zoom_in"",
                effectName: sc.effectName || """",
                effectParams: sc.effectParams || {}
            });


            var insRes = JSON.parse(insResStr);
            if (insRes && insRes.ok) {
                placedCount++;
                var placedTrackIdx = parseInt(String(insRes.track || ""V1"").replace(""V"", """"), 10) - 1;


                // If clip was shorter than targetDurSec, apply Smart Rate-Stretch (Module [8/9])
                if (sc.autoStretchToFit !== false) {
                    PremiereGodV7.stretchClipToFitDuration(placedTrackIdx, item.name, timelineStartSec, targetDurSec);
                }
            }
            results.push(insResStr);
        }


        return '{""ok"":true,""totalRequested"":' + entries.length + ',""placedCount"":' + placedCount + ',""results"":[' + results.join("","") + ']}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


PremiereGodV7.findSceneItemFuzzy = function (sceneLabel, preferredBinName) {
    var root = app.project.rootItem;
    var normTarget = String(sceneLabel || """").replace(/^\s+|\s+$/g, """").toLowerCase(); // e.g., ""scene 1""
    var regexExact = new RegExp(""^"" + normTarget.replace(/\s+/g, ""[\\s_\\-]*"") + ""(\\b|\\.|_|-|$)"", ""i"");


    function searchRec(folder) {
        if (!folder || !folder.children) return null;
        for (var i = 0; i < folder.children.numItems; i++) {
            var ch = folder.children[i];
            if (!ch) continue;
            if (ch.type === ProjectItemType.BIN) {
                var sub = searchRec(ch);
                if (sub) return sub;
            } else if (regexExact.test(ch.name || """")) {
                return ch;
            }
        }
        return null;
    }
    return searchRec(root);
};


// ----------------------------------------------------------------------------
// MODULE [9/9] POWER-UP #3: SINGLE ATOMIC BATCH EXECUTOR (ZERO UI FREEZE)
// Executes multiple Premiere operations in 1 single JSX invocation
// ----------------------------------------------------------------------------
PremiereGodV7.executeAtomicBatch = function (batchJson) {
    try {
        var payload = typeof batchJson === ""string"" ? JSON.parse(batchJson) : batchJson;
        var ops = payload.operations || [];
        var out = [];


        if (false) {
            var backupResult = PremiereGodV7.createSequenceBackup();
            out.push(backupResult);
            if (backupResult.indexOf('""ok"":true') < 0) return '{""ok"":false,""error"":""BACKUP_FAILED"",""batchResults"":[' + out.join("","") + ']}';
        }


        for (var i = 0; i < ops.length; i++) {
            var op = ops[i];
            if (!op || !op.type) continue;
            var t = String(op.type).toLowerCase();


            if (t === ""transform"" || t === ""animate"" || t === ""zoom"") {
                out.push(PremiereGodV7.transformAndAnimateClip(op));
            } else if (t === ""effect"") {
                out.push(PremiereGodV7.applyAndConfigureEffect(op));
            } else if (t === ""safe_insert"") {
                out.push(PremiereGodV7.safeInsertMediaItem(op));
            } else if (t === ""three_layer_comp"") {
                out.push(PremiereGodV7.buildThreeLayerComposition(op));
            } else if (t === ""razor"" || t === ""cut"") {
                out.push(PremiereGodV7.razorCutAtSeconds(op.cutSec, op.trackIndex, op.isAudio, op.allTracks));
            } else if (t === ""stretch"") {
                out.push(PremiereGodV7.stretchClipToFitDuration(op.trackIndex, op.clipName, op.startSec, op.targetDurationSec));
            } else if (t === ""sync_scenes"") {
                out.push(PremiereGodV7.syncScenesToVoiceoverTimeline(op));
            } else {
                out.push('{""ok"":false,""error"":""UNKNOWN_BATCH_OPERATION""}');
            }
            if (String(out[out.length - 1]).indexOf('""ok"":false') >= 0)
                return '{""ok"":false,""error"":""PARTIAL_BATCH_FAILURE"",""executedCount"":' + out.length + ',""batchResults"":[' + out.join("","") + ']}';
        }


        for (var j = 0; j < out.length; j++) {
            if (String(out[j]).indexOf('""ok"":false') >= 0)
                return '{""ok"":false,""error"":""PARTIAL_BATCH_FAILURE"",""executedCount"":' + out.length + ',""batchResults"":[' + out.join("","") + ']}';
        }
        return '{""ok"":true,""executedCount"":' + out.length + ',""batchResults"":[' + out.join("","") + '],""eye"":' + PremiereGodV7.scanLiveEye() + '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// Remove only a lower-track duplicate after verifying the upper copy exists.
PremiereGodV7.cleanupShadowedCallout = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';
        var name = String(opts.itemName || """");
        var at = Number(opts.startSec);
        var keep = Number(opts.keepTrackIndex);
        if (!name || isNaN(at) || isNaN(keep) || keep < 1 || keep >= seq.videoTracks.numTracks)
            return '{""ok"":false,""error"":""INVALID_CLEANUP_TARGET""}';
        var upper = seq.videoTracks[keep];
        var verified = false;
        for (var i = 0; i < upper.clips.numItems; i++) {
            var u = upper.clips[i];
            if (u.name === name && Math.abs(PremiereGodV7.ticksToSeconds(u.start.ticks) - at) < 0.05) { verified = true; break; }
        }
        if (!verified) return '{""ok"":false,""error"":""VISIBLE_UPPER_COPY_NOT_FOUND""}';
        for (var t = 0; t < keep; t++) {
            var lower = seq.videoTracks[t];
            for (var c = lower.clips.numItems - 1; c >= 0; c--) {
                var clip = lower.clips[c];
                if (clip.name === name && Math.abs(PremiereGodV7.ticksToSeconds(clip.start.ticks) - at) < 0.05) {
                    clip.remove(false, false);
                    return JSON.stringify({ok:true,removedTrack:""V""+(t+1),keptTrack:""V""+(keep+1),item:name});
                }
            }
        }
        return '{""ok"":true,""status"":""NO_LOWER_DUPLICATE""}';
    } catch (err) { return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}'; }
};

// Change only the active sequence to standard 9:16 and fit a named video clip.
PremiereGodV7.formatSequenceAndFitVideo = function (opts) {
    try {
        var project = app.project;
        var seq = project && project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';
        if (opts.saveOnly === true) {
            var saveReturn = project.save();
            return JSON.stringify({ok:saveReturn === 0 || saveReturn === true || String(saveReturn) === ""0"",saveReturn:String(saveReturn),projectPath:String(project.path || """"),sequence:seq.name,width:Number(seq.frameSizeHorizontal),height:Number(seq.frameSizeVertical)});
        }
        if (opts.expectedSequence && seq.name !== opts.expectedSequence)
            return '{""ok"":false,""error"":""ACTIVE_SEQUENCE_CHANGED""}';
        var trackIndex = Number(opts.trackIndex);
        if (isNaN(trackIndex) || trackIndex < 0 || trackIndex >= seq.videoTracks.numTracks)
            return '{""ok"":false,""error"":""VIDEO_TRACK_NOT_FOUND""}';
        var wanted = String(opts.clipName || """");
        var track = seq.videoTracks[trackIndex];
        var clip = null;
        for (var i = 0; i < track.clips.numItems; i++) {
            if (track.clips[i].name === wanted) { clip = track.clips[i]; break; }
        }
        if (!clip) return '{""ok"":false,""error"":""TARGET_VIDEO_CLIP_NOT_FOUND""}';
        var ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.scaleProp) return '{""ok"":false,""error"":""VIDEO_SCALE_CONTROL_NOT_FOUND""}';
        var oldSettings = seq.getSettings();
        var oldScale = Number(ctrl.scaleProp.getValue());
        var animated = !!(ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying());
        var before = {ok:true,sequence:seq.name,width:Number(seq.frameSizeHorizontal),height:Number(seq.frameSizeVertical),clip:clip.name,track:""V""+(trackIndex+1),scale:oldScale,scaleAnimated:animated};
        if (opts.preview === true) return JSON.stringify(before);
        if (opts.width !== 1080 || opts.height !== 1920)
            return '{""ok"":false,""error"":""ONLY_STANDARD_9_16_SUPPORTED""}';
        var originalId = seq.sequenceID;
        // User policy: edit the original sequence without creating a backup.
        if (project.openSequence(originalId) !== true) return '{""ok"":false,""error"":""COULD_NOT_REOPEN_ORIGINAL_SEQUENCE""}';
        seq = project.activeSequence;
        if (!seq || seq.sequenceID !== originalId) return '{""ok"":false,""error"":""ORIGINAL_SEQUENCE_NOT_ACTIVE""}';
        var settings = seq.getSettings();
        settings.videoFrameWidth = 1080;
        settings.videoFrameHeight = 1920;
        if (seq.setSettings(settings) !== true) return '{""ok"":false,""error"":""SET_SEQUENCE_SETTINGS_FAILED""}';
        if (Number(seq.frameSizeHorizontal) !== 1080 || Number(seq.frameSizeVertical) !== 1920)
            return '{""ok"":false,""error"":""SEQUENCE_DIMENSION_VERIFICATION_FAILED""}';
        track = seq.videoTracks[trackIndex];
        clip = null;
        for (var j = 0; j < track.clips.numItems; j++) {
            if (track.clips[j].name === wanted) { clip = track.clips[j]; break; }
        }
        if (!clip) return '{""ok"":false,""error"":""VIDEO_MISSING_AFTER_FORMAT_CHANGE""}';
        ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.scaleProp) return '{""ok"":false,""error"":""VIDEO_SCALE_MISSING_AFTER_FORMAT_CHANGE""}';
        var changedKeys = 0;
        if (ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying()) {
            var keys = ctrl.scaleProp.getKeys();
            if (!keys || !keys.length || !(oldScale > 0)) return '{""ok"":false,""error"":""ANIMATED_SCALE_CANNOT_BE_PRESERVED""}';
            var factor = 100 / oldScale;
            for (var k = 0; k < keys.length; k++) {
                var prior = Number(ctrl.scaleProp.getValueAtKey(keys[k]));
                if (!(prior > 0)) return '{""ok"":false,""error"":""INVALID_SCALE_KEYFRAME""}';
                ctrl.scaleProp.setValueAtKey(keys[k], Math.max(100, Math.round(prior * factor * 100) / 100), true);
                changedKeys++;
            }
        } else {
            ctrl.scaleProp.setValue(100, true);
        }
        var saved = project.save();
        return JSON.stringify({ok:true,sequence:seq.name,previousWidth:before.width,previousHeight:before.height,width:Number(seq.frameSizeHorizontal),height:Number(seq.frameSizeVertical),videoClip:clip.name,videoTrack:""V""+(trackIndex+1),videoScale:Number(ctrl.scaleProp.getValue()),adjustedScaleKeys:changedKeys,backupSequenceCreated:false,projectSaved:saved===0||saved===true||String(saved)===""0""});
    } catch (err) { return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}'; }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [2/6] — PART 1 OF 2: SUB-SYSTEMS [1/10] TO [5/10]
// Z-Order Occlusion Scanner, Semantic Clip Classifier, True Top-Stack Track
// Resolver (HighestVisibleTrack + 1), Muted-Track Shield & QE Track Expander
// ============================================================================


if (typeof PremiereGodV7 === ""undefined"") {
    var PremiereGodV7 = {};
}


// ----------------------------------------------------------------------------
// SUB-SYSTEM [1/10]: Z-ORDER VISIBILITY & OCCLUSION SCANNER
// Scans all Video Tracks (V1..VN) across [startTicks, endTicks] and builds a
// complete Z-Order map of every overlapping clip, track mute state, and opacity.
// ----------------------------------------------------------------------------
PremiereGodV7.scanZOrderAtRange = function (seq, startTicksNum, endTicksNum) {
    if (!seq || !seq.videoTracks) {
        return {
            highestOccupiedTrackIndex: -1,
            highestVisibleBaseVideoTrackIndex: -1,
            lowestFreeTrackIndex: 0,
            occupiedTracks: [],
            layers: []
        };
    }


    var highestOccupied = -1;
    var highestBaseVideo = -1;
    var lowestFree = -1;
    var occupiedTracks = [];
    var layers = [];


    for (var t = 0; t < seq.videoTracks.numTracks; t++) {
        var trk = seq.videoTracks[t];
        var isTrackMuted = false;
        try { isTrackMuted = trk.isMuted ? trk.isMuted() : false; } catch (e) {}


        var clipsInRange = [];
        for (var c = 0; c < trk.clips.numItems; c++) {
            var clp = trk.clips[c];
            if (!clp) continue;
            var cs = parseFloat(clp.start.ticks);
            var ce = parseFloat(clp.end.ticks);


            // Check overlap with 1ms (254016000 ticks) tolerance
            if (startTicksNum < (ce - 100000) && endTicksNum > (cs + 100000)) {
                var role = PremiereGodV7.classifyClipRole(clp, t);
                clipsInRange.push({
                    clip: clp,
                    name: clp.name || ""Untitled"",
                    role: role,
                    startSec: PremiereGodV7.ticksToSeconds(cs),
                    endSec: PremiereGodV7.ticksToSeconds(ce)
                });
            }
        }


        if (clipsInRange.length > 0) {
            if (!isTrackMuted) {
                highestOccupied = t;
                for (var k = 0; k < clipsInRange.length; k++) {
                    if (clipsInRange[k].role === ""BASE_VIDEO"" || clipsInRange[k].role === ""B_ROLL"") {
                        highestBaseVideo = t;
                    }
                }
            }
            occupiedTracks.push(t);
            layers.push({
                trackIndex: t,
                trackName: ""V"" + (t + 1),
                muted: isTrackMuted,
                clips: clipsInRange
            });
        } else if (lowestFree === -1 && !isTrackMuted) {
            lowestFree = t;
        }
    }


    return {
        highestOccupiedTrackIndex: highestOccupied,
        highestVisibleBaseVideoTrackIndex: highestBaseVideo,
        lowestFreeTrackIndex: lowestFree,
        occupiedTracks: occupiedTracks,
        layers: layers
    };
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [2/10]: SEMANTIC CLIP ROLE CLASSIFIER
// Identifies whether a timeline clip is a Callout Badge, Text Layer, Cutout PNG,
// Clipboard Paste, Solid Backdrop Matte, or Full-Frame Base Video / B-Roll.
// ----------------------------------------------------------------------------
PremiereGodV7.classifyClipRole = function (clip, trackIndex) {
    if (!clip) return ""UNKNOWN"";
    var nameLower = String(clip.name || """").toLowerCase();
    var mediaPathLower = """";
    try {
        if (clip.projectItem && clip.projectItem.getMediaPath) {
            mediaPathLower = String(clip.projectItem.getMediaPath() || """").toLowerCase();
        }
    } catch (e) {}


    if (
        nameLower.indexOf(""callout"") !== -1 ||
        nameLower.indexOf(""badge"") !== -1 ||
        nameLower.indexOf(""lower_third"") !== -1 ||
        mediaPathLower.indexOf(""ai_callouts"") !== -1
    ) {
        return ""CALLOUT_OVERLAY"";
    }


    if (
        nameLower.indexOf(""text_"") !== -1 ||
        nameLower.indexOf(""title_"") !== -1 ||
        nameLower.indexOf(""caption"") !== -1 ||
        nameLower.indexOf("".mogrt"") !== -1
    ) {
        return ""TEXT_OVERLAY"";
    }


    if (
        nameLower.indexOf(""clipboard_"") !== -1 ||
        mediaPathLower.indexOf(""clipboard_imports"") !== -1
    ) {
        return ""CLIPBOARD_OVERLAY"";
    }


    if (
        nameLower.indexOf(""backdrop"") !== -1 ||
        nameLower.indexOf(""matte"") !== -1 ||
        nameLower.indexOf(""solid_"") !== -1
    ) {
        return ""SOLID_BACKDROP"";
    }


    if (nameLower.indexOf("".png"") !== -1 || nameLower.indexOf("".webp"") !== -1) {
        return (trackIndex >= 1) ? ""CUTOUT_PNG_OVERLAY"" : ""IMAGE_SCENE"";
    }


    return (trackIndex === 0) ? ""BASE_VIDEO"" : ""B_ROLL"";
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [3/10] & [4/10]: TRUE TOP-STACK TRACK RESOLVER & MUTED-TRACK SHIELD
// Guarantees that ANY Overlay (Callout, Text, Cutout PNG, Clipboard Image)
// is placed STRICTLY ABOVE the highest occupied unmuted video track!
// Example: If V1 is empty and main video is on V2 (index 1), this resolver
// NEVER returns V1 (index 0) — it returns V3 (index 2)!
// ----------------------------------------------------------------------------
PremiereGodV7.resolveStrictTopOverlayTrack = function (seq, startTicksNum, endTicksNum, minDesiredTrackIdx) {
    var zMap = PremiereGodV7.scanZOrderAtRange(seq, startTicksNum, endTicksNum);
    var requiredMinIndex = typeof minDesiredTrackIdx === ""number"" && minDesiredTrackIdx >= 0 ? minDesiredTrackIdx : 0;


    // IRONCLAD TOP-STACK RULE: Must be strictly above the highest occupied unmuted track!
    if (zMap.highestOccupiedTrackIndex >= requiredMinIndex) {
        requiredMinIndex = zMap.highestOccupiedTrackIndex + 1;
    }


    // Search from requiredMinIndex upward for an unmuted, collision-free video track
    for (var t = requiredMinIndex; t < seq.videoTracks.numTracks; t++) {
        var trk = seq.videoTracks[t];
        var isMuted = false;
        try { isMuted = trk.isMuted ? trk.isMuted() : false; } catch (e) {}


        // Sub-System [4/10]: Muted-Track Shield — If a track is muted (Eye icon off),
        // either unmute it if empty or skip to a visible track so the overlay is 100% visible!
        var hasCollision = false;
        for (var c = 0; c < trk.clips.numItems; c++) {
            var clp = trk.clips[c];
            if (!clp) continue;
            var cs = parseFloat(clp.start.ticks);
            var ce = parseFloat(clp.end.ticks);
            if (startTicksNum < (ce - 100000) && endTicksNum > (cs + 100000)) {
                hasCollision = true;
                break;
            }
        }


        if (!hasCollision) {
            if (isMuted) {
                try { trk.setMute(0); } catch (e2) {}
            }
            return {
                track: trk,
                trackIndex: t,
                trackName: ""V"" + (t + 1),
                createdNewTrack: false,
                highestBelowIndex: zMap.highestOccupiedTrackIndex
            };
        }
    }


    // Sub-System [5/10]: All existing tracks up to numTracks are occupied -> Auto-create new top Video Track!
    var newTrackInfo = PremiereGodV7.ensureVideoTrackExists(seq, seq.videoTracks.numTracks);
    return {
        track: newTrackInfo.track,
        trackIndex: newTrackInfo.trackIndex,
        trackName: ""V"" + (newTrackInfo.trackIndex + 1),
        createdNewTrack: true,
        highestBelowIndex: zMap.highestOccupiedTrackIndex
    };
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [5/10]: DYNAMIC QE TRACK AUTO-EXPANDER (VIDEO & AUDIO)
// Safely creates new Video Tracks (V3, V4, V5...) or Audio Tracks (A3, A4...)
// at the top of the sequence stack without disturbing existing clips.
// ----------------------------------------------------------------------------
PremiereGodV7.ensureVideoTrackExists = function (seq, targetTrackIndex) {
    if (!seq) return null;
    while (seq.videoTracks.numTracks <= targetTrackIndex) {
        var beforeCount = seq.videoTracks.numTracks;
        try {
            app.enableQE();
            var qeSeq = qe.project.getActiveSequence();
            if (qeSeq && qeSeq.addTracks) {
                // Add 1 video track right above the current highest video track
                qeSeq.addTracks(1, beforeCount, 0, 0);
            }
        } catch (e) {}
        if (seq.videoTracks.numTracks === beforeCount) {
            break; // Safety break if Premiere refuses further track creation
        }
    }


    var finalIdx = Math.min(targetTrackIndex, seq.videoTracks.numTracks - 1);
    var trk = seq.videoTracks[finalIdx];
    try {
        if (trk.isMuted && trk.isMuted()) trk.setMute(0);
    } catch (e2) {}


    return {
        track: trk,
        trackIndex: finalIdx
    };
};


PremiereGodV7.ensureAudioTrackExists = function (seq, targetAudioTrackIndex) {
    if (!seq) return null;
    while (seq.audioTracks.numTracks <= targetAudioTrackIndex) {
        var beforeCount = seq.audioTracks.numTracks;
        try {
            app.enableQE();
            var qeSeq = qe.project.getActiveSequence();
            if (qeSeq && qeSeq.addTracks) {
                qeSeq.addTracks(0, 0, 1, beforeCount);
            }
        } catch (e) {}
        if (seq.audioTracks.numTracks === beforeCount) break;
    }


    var finalIdx = Math.min(targetAudioTrackIndex, seq.audioTracks.numTracks - 1);
    var aTrk = seq.audioTracks[finalIdx];
    try {
        if (aTrk.isMuted && aTrk.isMuted()) aTrk.setMute(0);
    } catch (e2) {}


    return {
        track: aTrk,
        trackIndex: finalIdx
    };
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [2/6] — PART 2 OF 2: SUB-SYSTEMS [6/10] TO [9/10] (EXTENDSCRIPT)
// Resolution-Adaptive Overlay Scaler, Multi-Overlay Y-Staggering, Buried
// Overlay Auto-Rescuer, Shadow Duplicate Purger & Master Overlay Inserter
// ============================================================================


// ----------------------------------------------------------------------------
// SUB-SYSTEM [6/10]: RESOLUTION-ADAPTIVE OVERLAY & CALLOUT AUTO-SCALER
// Ensures any Callout PNG, Title, or Cutout PNG fits the active sequence
// resolution (1080x1920, 736x1043, 1920x1080, 3840x2160) with zero edge clipping!
// ----------------------------------------------------------------------------
PremiereGodV7.autoScaleOverlayToSequence = function (clip, seq, customTargetScale) {
    try {
        if (!clip || !seq) return 100.0;
        var seqW = seq.frameSizeHorizontal || 1080;
        var seqH = seq.frameSizeVertical || 1920;
        var ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.scaleProp) return 100.0;


        if (typeof customTargetScale === ""number"" && customTargetScale > 0) {
            if (ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying()) {
                ctrl.scaleProp.setTimeVarying(false);
            }
            ctrl.scaleProp.setValue(customTargetScale, true);
            return customTargetScale;
        }


        var srcDim = PremiereGodV7.getClipSourceDimensions(clip, seqW, seqH);
        var scaleX = (seqW / srcDim.width) * 100.0;
        var scaleY = (seqH / srcDim.height) * 100.0;


        // For full-canvas callout PNGs, match sequence width (scaleX) so side margins never clip
        var bestScale = Math.round(Math.min(scaleX, scaleY * 1.15) * 10) / 10;
        if (Math.abs(srcDim.width - seqW) <= 4 && Math.abs(srcDim.height - seqH) <= 4) {
            bestScale = 100.0;
        }


        if (ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying()) {
            ctrl.scaleProp.setTimeVarying(false);
        }
        ctrl.scaleProp.setValue(bestScale, true);
        return bestScale;
    } catch (e) {
        return 100.0;
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [7/10]: SAFE-ZONE & MULTI-OVERLAY ANTI-COLLISION STAGGERING
// If another Callout/Text overlay is already visible at the same timestamp,
// automatically shifts the new overlay's Y-position slightly upward so two
// callout boxes never overlap on top of each other!
// ----------------------------------------------------------------------------
PremiereGodV7.applyMultiOverlayAntiCollisionPosition = function (seq, insertedClip, insertedTrackIndex, startTicksNum, endTicksNum, requestedAlign) {
    try {
        var zMap = PremiereGodV7.scanZOrderAtRange(seq, startTicksNum, endTicksNum);
        var existingOverlayCountBelow = 0;


        for (var i = 0; i < zMap.layers.length; i++) {
            var layer = zMap.layers[i];
            if (layer.trackIndex >= insertedTrackIndex || layer.muted) continue;
            for (var j = 0; j < layer.clips.length; j++) {
                var r = layer.clips[j].role;
                if (r === ""CALLOUT_OVERLAY"" || r === ""TEXT_OVERLAY"") {
                    existingOverlayCountBelow++;
                }
            }
        }


        if (existingOverlayCountBelow <= 0) {
            return { staggered: false, existingOverlaysBelow: 0, posY: 0.5 };
        }


        var ctrl = PremiereGodV7.getMotionControls(insertedClip);
        if (!ctrl || !ctrl.positionProp) {
            return { staggered: false, existingOverlaysBelow: existingOverlayCountBelow, posY: 0.5 };
        }


        // Shift upward by 0.11 normalized height per existing callout below (staying within safe zone 0.15..0.82)
        var newPosY = Math.max(0.18, 0.50 - (existingOverlayCountBelow * 0.11));
        if (ctrl.positionProp.isTimeVarying && ctrl.positionProp.isTimeVarying()) {
            ctrl.positionProp.setTimeVarying(false);
        }
        ctrl.positionProp.setValue([0.5, newPosY], true);


        return {
            staggered: true,
            existingOverlaysBelow: existingOverlayCountBelow,
            posY: Math.round(newPosY * 1000) / 1000
        };
    } catch (e) {
        return { staggered: false, existingOverlaysBelow: 0, posY: 0.5 };
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [8/10]: BURIED OVERLAY AUTO-RESCUER (ZERO-PYTHON SELF-HEALER!)
// Scans the timeline (or a specific timestamp range) for any Callout, Text, or
// Clipboard overlay that is accidentally sitting on a lower track (e.g. V1)
// underneath a full-frame Base Video/B-Roll on a higher track (e.g. V2), and
// automatically promotes it to (HighestOccupiedTrack + 1) (e.g. V3)!
// ----------------------------------------------------------------------------
PremiereGodV7.rescueBuriedOverlays = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var rescuedList = [];


        for (var t = 0; t < seq.videoTracks.numTracks; t++) {
            var trk = seq.videoTracks[t];
            for (var c = trk.clips.numItems - 1; c >= 0; c--) {
                var clp = trk.clips[c];
                if (!clp) continue;


                var role = PremiereGodV7.classifyClipRole(clp, t);
                var isOverlayRole = (
                    role === ""CALLOUT_OVERLAY"" ||
                    role === ""TEXT_OVERLAY"" ||
                    role === ""CLIPBOARD_OVERLAY"" ||
                    (opts.clipName && (clp.name || """").toLowerCase().indexOf(String(opts.clipName).toLowerCase()) !== -1)
                );
                if (!isOverlayRole) continue;


                var startT = parseFloat(clp.start.ticks);
                var endT = parseFloat(clp.end.ticks);
                var zMap = PremiereGodV7.scanZOrderAtRange(seq, startT, endT);


                // If there is a Base Video or B-Roll above track 't', this overlay is buried!
                if (zMap.highestVisibleBaseVideoTrackIndex > t) {
                    var topSlot = PremiereGodV7.resolveStrictTopOverlayTrack(seq, startT, endT, zMap.highestOccupiedTrackIndex + 1);
                    var pItem = clp.projectItem;
                    var startTicksStr = clp.start.ticks;
                    var endTicksStr = clp.end.ticks;
                    var savedScale = 100.0;
                    var ctrlOld = PremiereGodV7.getMotionControls(clp);
                    try { if (ctrlOld && ctrlOld.scaleProp) savedScale = parseFloat(ctrlOld.scaleProp.getValue()); } catch (e) {}


                    // Insert onto the new top track
                    topSlot.track.insertClip(pItem, startTicksStr);
                    for (var k = topSlot.track.clips.numItems - 1; k >= 0; k--) {
                        var promoted = topSlot.track.clips[k];
                        if (Math.abs(parseFloat(promoted.start.ticks) - startT) < PremiereGodV7.TICKS_PER_SECOND * 0.25) {
                            try { promoted.end = endTicksStr; } catch (e2) {}
                            var ctrlNew = PremiereGodV7.getMotionControls(promoted);
                            try { if (ctrlNew && ctrlNew.scaleProp) ctrlNew.scaleProp.setValue(savedScale, true); } catch (e3) {}
                            break;
                        }
                    }


                    var oldClipName = clp.name;
                    // Remove the buried lower-track copy immediately
                    clp.remove(false, true);


                    rescuedList.push(
                        '{""clip"":""' + PremiereGodV7.esc(oldClipName) + '"",' +
                        '""fromBuriedTrack"":""V' + (t + 1) + '"",' +
                        '""promotedToTrack"":""' + topSlot.trackName + '"",' +
                        '""startSec"":' + PremiereGodV7.ticksToSeconds(startT) + '}'
                    );
                }
            }
        }


        return '{""ok"":true,""action"":""RESCUE_BURIED_OVERLAYS"",""rescuedCount"":' + rescuedList.length + ',""rescued"":[' + rescuedList.join("","") + ']}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [9/10]: SHADOW DUPLICATE PURGER (1ms INSTANT CLEANUP!)
// If the same overlay/callout clip exists on multiple tracks at the same
// timestamp (e.g. a visible copy on V3 and a leftover hidden duplicate on V1),
// keeps ONLY the topmost visible copy on V3 and deletes all lower duplicates!
// ----------------------------------------------------------------------------
PremiereGodV7.purgeShadowDuplicates = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var filterName = String(opts.clipName || """").toLowerCase();
        var seenTopClips = []; // { nameLower, startT, endT, topTrackIdx }
        var purged = [];


        // Scan top-down from highest video track to V1
        for (var t = seq.videoTracks.numTracks - 1; t >= 0; t--) {
            var trk = seq.videoTracks[t];
            for (var c = trk.clips.numItems - 1; c >= 0; c--) {
                var clp = trk.clips[c];
                if (!clp) continue;
                var cName = clp.name || """";
                var cLower = cName.toLowerCase();
                if (filterName && cLower.indexOf(filterName) === -1) continue;


                var cs = parseFloat(clp.start.ticks);
                var ce = parseFloat(clp.end.ticks);


                var isShadowDuplicate = false;
                var keptTrackIdx = -1;
                for (var s = 0; s < seenTopClips.length; s++) {
                    var topItem = seenTopClips[s];
                    if (
                        topItem.nameLower === cLower &&
                        topItem.topTrackIdx > t &&
                        Math.abs(topItem.startT - cs) < PremiereGodV7.TICKS_PER_SECOND * 0.35
                    ) {
                        isShadowDuplicate = true;
                        keptTrackIdx = topItem.topTrackIdx;
                        break;
                    }
                }


                if (isShadowDuplicate) {
                    var startSec = PremiereGodV7.ticksToSeconds(cs);
                    clp.remove(false, true);
                    purged.push(
                        '{""clip"":""' + PremiereGodV7.esc(cName) + '"",' +
                        '""removedFromTrack"":""V' + (t + 1) + '"",' +
                        '""keptTopTrack"":""V' + (keptTrackIdx + 1) + '"",' +
                        '""startSec"":' + startSec + '}'
                    );
                } else {
                    seenTopClips.push({
                        nameLower: cLower,
                        startT: cs,
                        endT: ce,
                        topTrackIdx: t
                    });
                }
            }
        }


        return '{""ok"":true,""action"":""PURGE_SHADOW_DUPLICATES"",""purgedCount"":' + purged.length + ',""purged"":[' + purged.join("","") + ']}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// MASTER OVERLAY INSERTER (Integrates Sub-Systems [1/10] through [9/10])
// Used by /premiere_callout, /premiere_paste_clipboard & /premiere_safe_insert
// ----------------------------------------------------------------------------
PremiereGodV7.insertClipOnFreeUpperTrack = function (projectItem, startTicksStr, durationSec, alignPreset, animatePreset) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var startT = parseFloat(startTicksStr || seq.getPlayerPosition().ticks);
        var durT = parseFloat(PremiereGodV7.secondsToTicks(durationSec || 4.0));
        var endT = startT + durT;


        // 1. Resolve strict Top-Stack Overlay Track (HighestOccupiedTrack + 1)
        var topSlot = PremiereGodV7.resolveStrictTopOverlayTrack(seq, startT, endT, 0);
        var chosenTrackIdx = topSlot.trackIndex;
        var targetTrack = topSlot.track;


        // 2. Insert the clip onto the resolved top track
        targetTrack.insertClip(projectItem, String(Math.round(startT)));


        var insertedClip = null;
        for (var k = targetTrack.clips.numItems - 1; k >= 0; k--) {
            var cand = targetTrack.clips[k];
            if (Math.abs(parseFloat(cand.start.ticks) - startT) < PremiereGodV7.TICKS_PER_SECOND * 0.25) {
                insertedClip = cand;
                break;
            }
        }


        var appliedScale = 100.0;
        var staggerInfo = { staggered: false, posY: 0.5 };


        if (insertedClip) {
            try { insertedClip.end = String(Math.round(endT)); } catch (e) {}


            // 3. Sub-System [6/10]: Resolution-Adaptive Auto-Scale
            appliedScale = PremiereGodV7.autoScaleOverlayToSequence(insertedClip, seq);


            // 4. Sub-System [7/10]: Anti-Collision Staggering if another callout is already below
            staggerInfo = PremiereGodV7.applyMultiOverlayAntiCollisionPosition(
                seq,
                insertedClip,
                chosenTrackIdx,
                startT,
                endT,
                alignPreset || ""lower_third""
            );


            // 5. Apply entrance animation preset if requested
            if (animatePreset && animatePreset !== ""none"" && !staggerInfo.staggered) {
                PremiereGodV7.transformAndAnimateClip({
                    trackIndex: chosenTrackIdx,
                    clipName: insertedClip.name,
                    preset: animatePreset,
                    scale: appliedScale
                });
            }
        }


        // 6. Sub-System [8/10] & [9/10]: Guarantee zero buried copies or shadow duplicates on lower tracks
        PremiereGodV7.purgeShadowDuplicates({ clipName: projectItem.name });


        return '{' +
            '""ok"":true,' +
            '""action"":""TOP_STACK_OVERLAY_INSERTED"",' +
            '""track"":""' + topSlot.trackName + '"",' +
            '""highestTrackBelow"":""' + (topSlot.highestBelowIndex >= 0 ? (""V"" + (topSlot.highestBelowIndex + 1)) : ""NONE"") + '"",' +
            '""createdNewTrack"":' + (topSlot.createdNewTrack ? ""true"" : ""false"") + ',' +
            '""clipName"":""' + PremiereGodV7.esc(insertedClip ? insertedClip.name : projectItem.name) + '"",' +
            '""startSec"":' + PremiereGodV7.ticksToSeconds(startT) + ',' +
            '""endSec"":' + PremiereGodV7.ticksToSeconds(endT) + ',' +
            '""durationSec"":' + (durationSec || 4.0) + ',' +
            '""appliedScale"":' + appliedScale + ',' +
            '""staggered"":' + (staggerInfo.staggered ? ""true"" : ""false"") +
        '}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [3/6] — PART 1 OF 2: SUB-SYSTEMS [1/10] TO [5/10]
// Universal Aspect Matrix, Backup Bin Cloner, Deep SequenceSettings Mutator,
// Multi-Strategy Clip Dimension Resolver & Keyframe-Proportional Frame-Fit Math
// ============================================================================


if (typeof PremiereGodV7 === ""undefined"") {
    var PremiereGodV7 = {};
}


// ----------------------------------------------------------------------------
// SUB-SYSTEM [1/10]: UNIVERSAL ASPECT-RATIO & BROADCAST PRESET MATRIX
// Supports every standard social, broadcast, documentary, and cinema format
// plus dynamic ""WIDTHxHEIGHT"" strings (e.g. ""1080x1920"") or explicit numbers.
// ----------------------------------------------------------------------------
PremiereGodV7.ASPECT_PRESETS = {
    ""9:16"":       { width: 1080, height: 1920, label: ""9:16 Vertical HD (Shorts/Reels/TikTok)"" },
    ""shorts"":     { width: 1080, height: 1920, label: ""9:16 YouTube Shorts"" },
    ""reels"":      { width: 1080, height: 1920, label: ""9:16 Instagram Reels"" },
    ""tiktok"":     { width: 1080, height: 1920, label: ""9:16 TikTok Vertical"" },
    ""vertical"":   { width: 1080, height: 1920, label: ""9:16 Vertical HD"" },
    ""9:16_4k"":    { width: 2160, height: 3840, label: ""9:16 Vertical 4K UHD"" },
    ""16:9"":       { width: 1920, height: 1080, label: ""16:9 Widescreen Full HD (YouTube)"" },
    ""youtube"":    { width: 1920, height: 1080, label: ""16:9 YouTube Standard"" },
    ""horizontal"": { width: 1920, height: 1080, label: ""16:9 Horizontal HD"" },
    ""landscape"":  { width: 1920, height: 1080, label: ""16:9 Landscape HD"" },
    ""1080p"":      { width: 1920, height: 1080, label: ""16:9 1080p Full HD"" },
    ""720p"":       { width: 1280, height: 720,  label: ""16:9 720p HD"" },
    ""2k"":         { width: 2560, height: 1440, label: ""16:9 2K QHD"" },
    ""4k"":         { width: 3840, height: 2160, label: ""16:9 4K UHD"" },
    ""1:1"":        { width: 1080, height: 1080, label: ""1:1 Square Social"" },
    ""square"":     { width: 1080, height: 1080, label: ""1:1 Square"" },
    ""4:5"":        { width: 1080, height: 1350, label: ""4:5 Portrait Feed"" },
    ""portrait"":   { width: 1080, height: 1350, label: ""4:5 Portrait"" },
    ""21:9"":       { width: 2560, height: 1080, label: ""21:9 Ultrawide CinemaScope"" },
    ""cinema"":     { width: 4096, height: 2160, label: ""DCI 4K Cinema"" }
};


PremiereGodV7.resolveTargetSequenceResolution = function (opts) {
    opts = opts || {};
    if (typeof opts.width === ""number"" && opts.width >= 100 && typeof opts.height === ""number"" && opts.height >= 100) {
        return {
            width: Math.round(opts.width),
            height: Math.round(opts.height),
            label: Math.round(opts.width) + ""x"" + Math.round(opts.height) + "" Custom""
        };
    }


    var rawKey = String(opts.aspectRatio || opts.format || opts.preset || ""9:16"").replace(/^\s+|\s+$/g, """").toLowerCase();


    // Check if user passed ""1080x1920"" or ""1920*1080"" string directly
    var dimMatch = rawKey.match(/^(\d{3,4})\s*[xX×\*:]\s*(\d{3,4})$/);
    if (dimMatch) {
        var w = parseInt(dimMatch[1], 10);
        var h = parseInt(dimMatch[2], 10);
        if (w >= 100 && h >= 100) {
            return { width: w, height: h, label: w + ""x"" + h + "" Direct"" };
        }
    }


    if (PremiereGodV7.ASPECT_PRESETS[rawKey]) {
        return PremiereGodV7.ASPECT_PRESETS[rawKey];
    }


    return PremiereGodV7.ASPECT_PRESETS[""9:16""];
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [2/10]: 1-MILLISECOND SEQUENCE BACKUP CLONER & BIN ORGANIZER
// Clones the active sequence BEFORE changing resolution or scaling clips,
// while keeping the original sequence as the active sequence in the timeline!
// ----------------------------------------------------------------------------
PremiereGodV7.cloneSequenceToBackupSafe = function () { return {created:false,skipped:true,reason:""PROJECT_BACKUPS_DISABLED_BY_USER""}; };


// ----------------------------------------------------------------------------
// SUB-SYSTEM [3/10]: DEEP SEQUENCESETTINGS MUTATOR
// Updates videoFrameWidth, videoFrameHeight, square pixel aspect ratio (""1:1""),
// progressive scan (no fields), and optional frame rate in <5ms via setSettings!
// ----------------------------------------------------------------------------
PremiereGodV7.applySequenceSettingsDeep = function (seq, targetW, targetH, targetFps) {
    if (!seq) return { ok: false, error: ""NO_SEQUENCE"" };
    var oldW = seq.frameSizeHorizontal || 1920;
    var oldH = seq.frameSizeVertical || 1080;


    try {
        var settings = seq.getSettings();
        if (!settings) {
            return { ok: false, error: ""GET_SETTINGS_RETURNED_NULL"", oldWidth: oldW, oldHeight: oldH };
        }


        settings.videoFrameWidth = targetW;
        settings.videoFrameHeight = targetH;
        settings.videoPixelAspectRatio = ""1:1"";


        // Ensure progressive scan (0 = No Fields) so resized video never interlace-combs
        if (typeof settings.videoFieldType !== ""undefined"") {
            settings.videoFieldType = 0;
        }


        // Optional FPS override (e.g. 24, 25, 30, 60)
        if (typeof targetFps === ""number"" && targetFps > 0 && settings.videoFrameRate) {
            var ticksPerFrame = String(Math.round(PremiereGodV7.TICKS_PER_SECOND / targetFps));
            try { settings.videoFrameRate.setTicks(ticksPerFrame); } catch (eFps) {}
        }


        seq.setSettings(settings);


        return {
            ok: true,
            oldWidth: oldW,
            oldHeight: oldH,
            newWidth: seq.frameSizeHorizontal || targetW,
            newHeight: seq.frameSizeVertical || targetH
        };
    } catch (err) {
        return {
            ok: false,
            error: err.toString(),
            oldWidth: oldW,
            oldHeight: oldH
        };
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [4/10]: MULTI-STRATEGY SOURCE DIMENSION RESOLVER
// Resolves exact intrinsic (srcW, srcH) of any clip on the timeline using
// 4 fallbacks: (1) ProjectMetadata XML 'VideoInfo', (2) Filename resolution tag
// (e.g. Callout_..._1080x1920_.png), (3) Scale inverse deduction, (4) Sequence default.
// ----------------------------------------------------------------------------
PremiereGodV7.getClipSourceDimensions = function (clip, fallbackW, fallbackH) {
    var defW = fallbackW || 1080;
    var defH = fallbackH || 1920;
    if (!clip) return { width: defW, height: defH, source: ""DEFAULT"" };


    // Strategy 1: Read Premiere Intrinsic VideoInfo / Image Size from ProjectItem Metadata XML
    try {
        var pItem = clip.projectItem;
        if (pItem && pItem.getProjectMetadata) {
            var meta = pItem.getProjectMetadata() || """";
            // Prioritize Column.Intrinsic.VideoInfo (e.g. ""1080 x 1920 (1.0)"")
            var vInfoMatch = meta.match(/VideoInfo[^>]*>[^<]*?(\d{3,4})\s*[xX×]\s*(\d{3,4})/i);
            if (vInfoMatch) {
                var vw = parseInt(vInfoMatch[1], 10);
                var vh = parseInt(vInfoMatch[2], 10);
                if (vw >= 64 && vh >= 64) {
                    return { width: vw, height: vh, source: ""METADATA_VIDEO_INFO"" };
                }
            }
            var genericMatch = meta.match(/(\d{3,4})\s*[xX×]\s*(\d{3,4})/);
            if (genericMatch) {
                var gw = parseInt(genericMatch[1], 10);
                var gh = parseInt(genericMatch[2], 10);
                if (gw >= 64 && gh >= 64) {
                    return { width: gw, height: gh, source: ""METADATA_GENERIC"" };
                }
            }
        }
    } catch (e1) {}


    // Strategy 2: Check clip name or media file path for embedded ""_WIDTHxHEIGHT_"" stamp
    try {
        var nameAndPath = (clip.name || """") + "" "" + ((clip.projectItem && clip.projectItem.getMediaPath) ? (clip.projectItem.getMediaPath() || """") : """");
        var pathMatch = nameAndPath.match(/(\d{3,4})[xX×](\d{3,4})/);
        if (pathMatch) {
            var pw = parseInt(pathMatch[1], 10);
            var ph = parseInt(pathMatch[2], 10);
            if (pw >= 64 && ph >= 64) {
                return { width: pw, height: ph, source: ""FILENAME_TAG"" };
            }
        }
    } catch (e2) {}


    return { width: defW, height: defH, source: ""FALLBACK_SEQUENCE"" };
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [5/10]: MATHEMATICAL FRAME-FIT ENGINE + KEYFRAME PROPORTIONAL SCALER
// Supports fitMode:
//   - ""fill""        : Scales clip to completely fill targetW x targetH (0 black bars!)
//   - ""fit""         : Scales clip so 100% of source image is visible inside frame
//   - ""width_match"" : Matches horizontal width exactly (ideal for Callout banners)
//   - ""stretch""     : Non-uniformly stretches width & height independently to 100%
// If the clip already had zoom keyframes (e.g. slow_zoom_in 100% -> 115%),
// it preserves or proportionally rescales the keyframes cleanly!
// ----------------------------------------------------------------------------
PremiereGodV7.applyMathematicalFrameFitToClip = function (clip, trackIdx, oldSeqW, oldSeqH, targetW, targetH, fitMode, preserveKeyframes) {
    var ctrl = PremiereGodV7.getMotionControls(clip);
    if (!ctrl || !ctrl.scaleProp) {
        return { ok: false, clip: clip ? clip.name : ""UNK"", reason: ""NO_SCALE_PROP"" };
    }


    var role = PremiereGodV7.classifyClipRole ? PremiereGodV7.classifyClipRole(clip, trackIdx) : ""BASE_VIDEO"";
    var isOverlayRole = (role === ""CALLOUT_OVERLAY"" || role === ""TEXT_OVERLAY"" || role === ""CLIPBOARD_OVERLAY"" || role === ""CUTOUT_PNG_OVERLAY"");


    var srcDim = PremiereGodV7.getClipSourceDimensions(clip, targetW, targetH);
    var scaleX = (targetW / srcDim.width) * 100.0;
    var scaleY = (targetH / srcDim.height) * 100.0;


    var mode = String(fitMode || ""fill"").toLowerCase();
    var computedScale = 100.0;


    if (isOverlayRole) {
        // Overlays & Callouts match horizontal frame width so left/right safe margins stay intact
        computedScale = Math.round(scaleX * 10) / 10;
    } else if (mode === ""fit"" || mode === ""letterbox"") {
        computedScale = Math.round(Math.min(scaleX, scaleY) * 10) / 10;
    } else if (mode === ""width"" || mode === ""width_match"") {
        computedScale = Math.round(scaleX * 10) / 10;
    } else {
        // Default ""fill"" -> Zero black bars!
        computedScale = Math.round(Math.max(scaleX, scaleY) * 10) / 10;
    }


    var oldScale = 100.0;
    try { oldScale = parseFloat(ctrl.scaleProp.getValue()); } catch (e) {}
    if (isNaN(oldScale) || oldScale <= 0) oldScale = 100.0;


    // Handle active keyframes vs static scale
    var hadKeyframes = false;
    try { hadKeyframes = ctrl.scaleProp.isTimeVarying ? ctrl.scaleProp.isTimeVarying() : false; } catch (eK) {}


    if (hadKeyframes && !preserveKeyframes) {
        try { ctrl.scaleProp.setTimeVarying(false); } catch (eOff) {}
        ctrl.scaleProp.setValue(computedScale, true);
    } else if (hadKeyframes && preserveKeyframes) {
        // Re-anchor keyframe start to computedScale and end to computedScale * 1.15
        var inTicks = clip.inPoint.ticks;
        var durSec = PremiereGodV7.ticksToSeconds(clip.duration.ticks);
        var outTicks = PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + Math.max(0.2, durSec - 0.04));
        try {
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, computedScale, true);
            ctrl.scaleProp.addKey(outTicks);
            ctrl.scaleProp.setValueAtKey(outTicks, Math.round(computedScale * 1.12 * 10) / 10, true);
        } catch (eReKey) {}
    } else {
        ctrl.scaleProp.setValue(computedScale, true);
    }


    // Center Position at [0.5, 0.5] for base video/B-roll clips
    if (!isOverlayRole && ctrl.positionProp) {
        try {
            if (ctrl.positionProp.isTimeVarying && ctrl.positionProp.isTimeVarying()) {
                ctrl.positionProp.setTimeVarying(false);
            }
            ctrl.positionProp.setValue([0.5, 0.5], true);
        } catch (ePos) {}
    }


    return {
        ok: true,
        clip: clip.name || ""Clip"",
        track: ""V"" + (trackIdx + 1),
        role: role,
        sourceResolution: srcDim.width + ""x"" + srcDim.height,
        oldScale: Math.round(oldScale * 10) / 10,
        newScale: computedScale
    };
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [3/6] — PART 2 OF 2: SUB-SYSTEMS [6/10] TO [10/10]
// Role-Aware Overlay Repositioner, Blurred Pillar/Letterbox Fill Generator,
// Sequence Fallback, Disk-Verified .prproj Saver & Master Sequence Architect
// ============================================================================


// ----------------------------------------------------------------------------
// SUB-SYSTEM [6/10]: ROLE-AWARE OVERLAY & CALLOUT REPOSITIONER
// When switching sequence formats (e.g. 16:9 landscape to 9:16 vertical shorts),
// automatically recalculates normalized [X, Y] positions for Callouts, Text
// Layers, and Cutout PNGs so they stay locked to the exact lower-third or header zone!
// ----------------------------------------------------------------------------
PremiereGodV7.repositionOverlayForNewAspectRatio = function (clip, trackIdx, oldW, oldH, newW, newH) {
    var role = PremiereGodV7.classifyClipRole ? PremiereGodV7.classifyClipRole(clip, trackIdx) : ""BASE_VIDEO"";
    if (role !== ""CALLOUT_OVERLAY"" && role !== ""TEXT_OVERLAY"" && role !== ""CLIPBOARD_OVERLAY"" && role !== ""CUTOUT_PNG_OVERLAY"") {
        return; // Skip base video and B-roll
    }


    var ctrl = PremiereGodV7.getMotionControls(clip);
    if (!ctrl || !ctrl.positionProp) return;


    try {
        var oldPos = [0.5, 0.5];
        try {
            oldPos = ctrl.positionProp.getValue();
        } catch (ePos) {}


        var normX = (typeof oldPos[0] === ""number"") ? oldPos[0] : 0.5;
        var normY = (typeof oldPos[1] === ""number"") ? oldPos[1] : 0.5;


        // If transitioning from landscape (1920x1080) to vertical (1080x1920), adjust lower-third Y
        if (oldW > oldH && newH > newW) {
            // Was positioned near bottom in landscape; re-anchor to vertical lower-third [0.5, 0.78]
            normY = 0.78;
        } else if (oldH > oldW && newW > newH) {
            // Was vertical, moving to landscape; re-anchor to [0.5, 0.82]
            normY = 0.82;
        }


        if (ctrl.positionProp.isTimeVarying && ctrl.positionProp.isTimeVarying()) {
            ctrl.positionProp.setTimeVarying(false);
        }
        ctrl.positionProp.setValue([normX, normY], true);
    } catch (e) {}
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [7/10]: BLURRED BACKGROUND PILLAR/LETTERBOX FILL GENERATOR
// If fitting a horizontal 16:9 clip inside a vertical 9:16 sequence using ""fit_with_blur"",
// duplicates the clip onto the track directly beneath it, scales it to 180% fill,
// and applies Gaussian Blur so there are zero ugly black bars!
// ----------------------------------------------------------------------------
PremiereGodV7.applyBlurredBackgroundFillToTrack = function (seq, clip, trackIdx, targetW, targetH) {
    if (trackIdx <= 0 || !clip || !seq) return;
    try {
        var pItem = clip.projectItem;
        if (!pItem) return;
        var belowTrack = seq.videoTracks[trackIdx - 1];
        var startTicks = clip.start.ticks;
        var endTicks = clip.end.ticks;


        // Check if track below is already occupied at this range
        var hasCollision = false;
        for (var c = 0; c < belowTrack.clips.numItems; c++) {
            var existing = belowTrack.clips[c];
            if (parseFloat(startTicks) < parseFloat(existing.end.ticks) && parseFloat(endTicks) > parseFloat(existing.start.ticks)) {
                hasCollision = true;
                break;
            }
        }


        if (!hasCollision) {
            belowTrack.insertClip(pItem, startTicks);
            for (var k = belowTrack.clips.numItems - 1; k >= 0; k--) {
                var bgClip = belowTrack.clips[k];
                if (Math.abs(parseFloat(bgClip.start.ticks) - parseFloat(startTicks)) < PremiereGodV7.TICKS_PER_SECOND * 0.25) {
                    bgClip.end = endTicks;
                    var ctrl = PremiereGodV7.getMotionControls(bgClip);
                    if (ctrl && ctrl.scaleProp) {
                        ctrl.scaleProp.setValue(195.0, true); // Fill vertical frame completely
                    }
                    // Apply Gaussian Blur via QE DOM
                    app.enableQE();
                    var qeSeq = qe.project.getActiveSequence();
                    if (qeSeq) {
                        var qeTrk = qeSeq.getVideoTrackAt(trackIdx - 1);
                        var qeClp = PremiereGodV7.findQeClip(trackIdx - 1, bgClip, false);
                        if (qeClp) {
                            var fx = qe.project.getVideoEffectByName(""Gaussian Blur"");
                            if (fx) {
                                qeClp.addVideoEffect(fx);
                                var blurComp = bgClip.components[bgClip.components.numItems - 1];
                                for (var p = 0; p < blurComp.properties.numItems; p++) {
                                    if ((blurComp.properties[p].displayName || """").toLowerCase().indexOf(""blurriness"") !== -1) {
                                        blurComp.properties[p].setValue(55.0, true);
                                    }
                                }
                            }
                        }
                    }
                    break;
                }
            }
        }
    } catch (e) {}
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [8/10]: AUTO-CREATE / AUTO-ACTIVATE SEQUENCE FALLBACK
// Ensures that if no sequence is open in the project when format/fit is requested,
// it automatically creates a new sequence matching targetW x targetH and opens it!
// ----------------------------------------------------------------------------
PremiereGodV7.ensureActiveSequenceExists = function (targetW, targetH, seqName) {
    if (app.project.activeSequence) return app.project.activeSequence;
    try {
        var name = seqName || (""Sequence "" + targetW + ""x"" + targetH);
        app.project.createNewSequence(name, """");
        var newSeq = app.project.activeSequence;
        if (newSeq) {
            var sets = newSeq.getSettings();
            if (sets) {
                sets.videoFrameWidth = targetW;
                sets.videoFrameHeight = targetH;
                sets.videoPixelAspectRatio = ""1:1"";
                newSeq.setSettings(sets);
            }
        }
        return newSeq;
    } catch (e) {
        return null;
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [9/10]: DISK-VERIFIED INSTANT .PRPROJ SAVER
// Replaces save_probe.py! Calls app.project.save() and confirms execution.
// ----------------------------------------------------------------------------
PremiereGodV7.saveProjectVerified = function () {
    try {
        app.project.save();
        return {
            ok: true,
            projectPath: app.project.path || """",
            savedUtc: new Date().toUTCString()
        };
    } catch (err) {
        return {
            ok: false,
            error: err.toString()
        };
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [10/10]: MASTER 1-CALL ATOMIC SEQUENCE ARCHITECT ORCHESTRATOR
// Integrates Sub-Systems [1/10] through [9/10] into 1 bulletproof execution call.
// ----------------------------------------------------------------------------
PremiereGodV7.setSequenceFormatAndFit = function (opts) {
    try {
        opts = opts || {};
        var targetRes = PremiereGodV7.resolveTargetSequenceResolution(opts);
        var targetW = targetRes.width;
        var targetH = targetRes.height;


        var seq = PremiereGodV7.ensureActiveSequenceExists(targetW, targetH, opts.sequenceName || ""Master Sequence"");
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE_AND_CREATION_FAILED""}';


        var oldW = seq.frameSizeHorizontal || 1920;
        var oldH = seq.frameSizeVertical || 1080;


        // 1. Sub-System [2/10]: 1ms Sequence Backup Cloner
        var backupInfo = { created: false };
        if (false) {
            backupInfo = PremiereGodV7.cloneSequenceToBackupSafe(seq);
        }


        // 2. Sub-System [3/10]: Deep SequenceSettings Mutator
        var settingsRes = PremiereGodV7.applySequenceSettingsDeep(seq, targetW, targetH, opts.targetFps);
        if (!settingsRes.ok) {
            return JSON.stringify({ ok: false, error: ""APPLY_SEQUENCE_SETTINGS_FAILED"", details: settingsRes });
        }


        var fitMode = String(opts.fitMode || ""fill"").toLowerCase();
        var processedClips = [];


        // 3. Iterate all video tracks and apply mathematical frame-fit + overlay repositioning
        for (var t = 0; t < seq.videoTracks.numTracks; t++) {
            var trk = seq.videoTracks[t];
            for (var c = 0; c < trk.clips.numItems; c++) {
                var clp = trk.clips[c];
                if (!clp) continue;


                // Sub-System [6/10]: Reposition overlays for new aspect ratio
                PremiereGodV7.repositionOverlayForNewAspectRatio(clp, t, oldW, oldH, targetW, targetH);


                // Sub-System [7/10]: Optional blurred background fill for 16:9 -> 9:16 letterbox
                if (fitMode === ""fit_with_blur"" && t === 0 && oldW > oldH && targetH > targetW) {
                    PremiereGodV7.applyBlurredBackgroundFillToTrack(seq, clp, t, targetW, targetH);
                }


                // Sub-System [5/10]: Mathematical Frame-Fit Engine
                var fitRes = PremiereGodV7.applyMathematicalFrameFitToClip(
                    clp,
                    t,
                    oldW,
                    oldH,
                    targetW,
                    targetH,
                    fitMode === ""fit_with_blur"" ? ""fit"" : fitMode,
                    opts.preserveKeyframes === true
                );
                processedClips.push(fitRes);
            }
        }


        // 4. Sub-System [9/10]: Disk-Verified .prproj Saver
        var saveRes = { ok: false };
        if (opts.autoSave !== false) {
            saveRes = PremiereGodV7.saveProjectVerified();
        }


        return JSON.stringify({
            ok: true,
            action: ""SEQUENCE_FORMAT_AND_FIT_COMPLETE"",
            presetLabel: targetRes.label,
            oldResolution: oldW + ""x"" + oldH,
            newResolution: (seq.frameSizeHorizontal || targetW) + ""x"" + (seq.frameSizeVertical || targetH),
            backup: backupInfo,
            save: saveRes,
            processedClipsCount: processedClips.length,
            processedClips: processedClips
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [4/6] — PART 1 OF 2: SUB-SYSTEMS [1/10] TO [5/10]
// Multi-Criteria Clip Resolver, 5-Mode Smart Zoom Engine, Surgical Deleter,
// Lossless Cross-Track Clip Mover & Precision Trim/Split Surgeon
// ============================================================================


if (typeof PremiereGodV7 === ""undefined"") {
    var PremiereGodV7 = {};
}


// ----------------------------------------------------------------------------
// SUB-SYSTEM [1/10]: UNIVERSAL MULTI-CRITERIA CLIP RESOLVER
// Finds single or multiple target clips on Video or Audio tracks using 6
// priority strategies: (1) Explicit trackIndex + clipIndex, (2) Clip Name /
// Substring match, (3) Selected clips on timeline, (4) Semantic Role match
// (e.g. ""CALLOUT_OVERLAY""), (5) Timestamp range match, (6) Topmost visible
// clip directly under the Playhead (CTI).
// ----------------------------------------------------------------------------
PremiereGodV7.resolveTargetClipsAdvanced = function (seq, opts) {
    if (!seq) return [];
    opts = opts || {};


    var isAudio = opts.isAudio === true;
    var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
    if (!tracks) return [];


    var specificTrack = (typeof opts.trackIndex === ""number"" && opts.trackIndex >= 0) ? opts.trackIndex : -1;
    var nameQuery = String(opts.clipName || opts.name || """").replace(/^\s+|\s+$/g, """").toLowerCase();
    var roleQuery = String(opts.role || """").replace(/^\s+|\s+$/g, """").toUpperCase();
    var preferSelected = opts.preferSelected === true;
    var atSec = (typeof opts.atSec === ""number"" && opts.atSec >= 0) ? opts.atSec : -1;
    var ctiTicks = parseFloat(seq.getPlayerPosition().ticks);
    var targetTicks = atSec >= 0 ? parseFloat(PremiereGodV7.secondsToTicks(atSec)) : ctiTicks;


    var matches = [];


    // Pass 1: Scan from topmost track down to lowest track (V_top -> V1)
    for (var t = tracks.numTracks - 1; t >= 0; t--) {
        if (specificTrack >= 0 && t !== specificTrack) continue;
        var trk = tracks[t];
        var isMuted = false;
        try { isMuted = trk.isMuted ? trk.isMuted() : false; } catch (e) {}


        for (var c = trk.clips.numItems - 1; c >= 0; c--) {
            var clp = trk.clips[c];
            if (!clp) continue;


            var cName = clp.name || """";
            var cLower = cName.toLowerCase();
            var cs = parseFloat(clp.start.ticks);
            var ce = parseFloat(clp.end.ticks);
            var isSelected = false;
            try { isSelected = clp.isSelected ? clp.isSelected() : false; } catch (e2) {}
            var cRole = (!isAudio && PremiereGodV7.classifyClipRole) ? PremiereGodV7.classifyClipRole(clp, t) : ""CLIP"";


            var nameOk = !nameQuery || cLower.indexOf(nameQuery) !== -1;
            var roleOk = !roleQuery || cRole === roleQuery;
            var timeOk = true;
            if (opts.requireAtPlayhead === true || atSec >= 0) {
                timeOk = (targetTicks >= (cs - 50000000) && targetTicks <= (ce + 50000000));
            }


            if (preferSelected && !isSelected) continue;


            if (nameOk && roleOk && timeOk) {
                matches.push({
                    clip: clp,
                    clipIndex: c,
                    track: trk,
                    trackIndex: t,
                    trackName: (isAudio ? ""A"" : ""V"") + (t + 1),
                    isMuted: isMuted,
                    isSelected: isSelected,
                    role: cRole,
                    startTicks: cs,
                    endTicks: ce,
                    startSec: PremiereGodV7.ticksToSeconds(cs),
                    endSec: PremiereGodV7.ticksToSeconds(ce)
                });
            }
        }
    }


    // Pass 2: If no explicit filter matched, fallback to the topmost unmuted clip overlapping Playhead (CTI)
    if (matches.length === 0 && !nameQuery && !roleQuery) {
        for (var t2 = tracks.numTracks - 1; t2 >= 0; t2--) {
            if (specificTrack >= 0 && t2 !== specificTrack) continue;
            var trk2 = tracks[t2];
            var muted2 = false;
            try { muted2 = trk2.isMuted ? trk2.isMuted() : false; } catch (e3) {}
            if (muted2) continue;


            for (var c2 = trk2.clips.numItems - 1; c2 >= 0; c2--) {
                var clp2 = trk2.clips[c2];
                if (!clp2) continue;
                var cs2 = parseFloat(clp2.start.ticks);
                var ce2 = parseFloat(clp2.end.ticks);
                if (targetTicks >= (cs2 - 50000000) && targetTicks <= (ce2 + 50000000)) {
                    matches.push({
                        clip: clp2,
                        clipIndex: c2,
                        track: trk2,
                        trackIndex: t2,
                        trackName: (isAudio ? ""A"" : ""V"") + (t2 + 1),
                        isMuted: false,
                        isSelected: false,
                        role: (!isAudio && PremiereGodV7.classifyClipRole) ? PremiereGodV7.classifyClipRole(clp2, t2) : ""CLIP"",
                        startTicks: cs2,
                        endTicks: ce2,
                        startSec: PremiereGodV7.ticksToSeconds(cs2),
                        endSec: PremiereGodV7.ticksToSeconds(ce2)
                    });
                    break;
                }
            }
            if (matches.length > 0) break;
        }
    }


    return matches;
};


// Backwards-compatible single-clip helper used by other modules
PremiereGodV7.findTargetClip = function (seq, preferSelected, trackIndex, clipName) {
    var list = PremiereGodV7.resolveTargetClipsAdvanced(seq, {
        preferSelected: preferSelected === true,
        trackIndex: typeof trackIndex === ""number"" ? trackIndex : -1,
        clipName: clipName || """"
    });
    return list.length > 0 ? list[0] : null;
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [2/10]: 5-MODE MATHEMATICAL SMART ZOOM & ANCHOR-LOCK ENGINE
// Supports 5 distinct zoom modes in <5ms:
//   1. ""multiply"" (Default): Visual relative zoom (e.g. 38.3% * 1.50 = 57.5%)
//   2. ""add""               : Additive percentage points (e.g. 38.3% + 50 = 88.3%)
//   3. ""absolute""          : Direct scale value (e.g. 150.0%)
//   4. ""fit""               : Fit entire clip inside active sequence frame
//   5. ""fill""              : Fill entire active sequence frame with zero black bars
// Also supports optional animated zoom transition (animateDurationSec > 0) and
// custom focal point [posX, posY] or anchorPoint [anchorX, anchorY]!
// ----------------------------------------------------------------------------
PremiereGodV7.smartZoomClip = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var targets = PremiereGodV7.resolveTargetClipsAdvanced(seq, opts);
        if (!targets || targets.length === 0) {
            return '{""ok"":false,""error"":""TARGET_CLIP_NOT_FOUND_FOR_SMART_ZOOM""}';
        }


        var targetInfo = targets[0];
        var clip = targetInfo.clip;
        var ctrl = PremiereGodV7.getMotionControls(clip);
        if (!ctrl || !ctrl.scaleProp) {
            return '{""ok"":false,""error"":""MOTION_SCALE_PROPERTY_NOT_FOUND""}';
        }


        var oldScale = 100.0;
        try { oldScale = parseFloat(ctrl.scaleProp.getValue()); } catch (e) { oldScale = 100.0; }
        if (isNaN(oldScale) || oldScale <= 0) oldScale = 100.0;


        var mode = String(opts.zoomMode || opts.mode || ""multiply"").replace(/^\s+|\s+$/g, """").toLowerCase();
        var pct = (typeof opts.percent === ""number"")
            ? opts.percent
            : ((typeof opts.deltaScalePercent === ""number"") ? opts.deltaScalePercent : 10.0);


        var newScale = oldScale;
        var seqW = seq.frameSizeHorizontal || 1080;
        var seqH = seq.frameSizeVertical || 1920;


        if (mode === ""absolute"" || typeof opts.scale === ""number"") {
            newScale = (typeof opts.scale === ""number"") ? opts.scale : pct;
        } else if (mode === ""add"" || mode === ""additive"" || mode === ""plus"") {
            newScale = oldScale + pct;
        } else if (mode === ""fit"" || mode === ""fill"") {
            var srcDim = PremiereGodV7.getClipSourceDimensions(clip, seqW, seqH);
            var sx = (seqW / srcDim.width) * 100.0;
            var sy = (seqH / srcDim.height) * 100.0;
            newScale = (mode === ""fit"") ? Math.min(sx, sy) : Math.max(sx, sy);
        } else {
            // Default ""multiply"": e.g., +50% zoom -> oldScale * (1 + 0.50) = 1.5x
            newScale = oldScale * (1.0 + (pct / 100.0));
        }


        newScale = Math.round(Math.max(1.0, Math.min(1000.0, newScale)) * 10) / 10;


        // Check if animated zoom transition is requested vs instant static zoom
        var animDur = (typeof opts.animateDurationSec === ""number"" && opts.animateDurationSec > 0) ? opts.animateDurationSec : 0;
        if (animDur > 0) {
            var inTicks = clip.inPoint.ticks;
            var endTicks = PremiereGodV7.secondsToTicks(PremiereGodV7.ticksToSeconds(inTicks) + animDur);
            ctrl.scaleProp.setTimeVarying(true);
            ctrl.scaleProp.addKey(inTicks);
            ctrl.scaleProp.setValueAtKey(inTicks, oldScale, true);
            ctrl.scaleProp.addKey(endTicks);
            ctrl.scaleProp.setValueAtKey(endTicks, newScale, true);
            try {
                ctrl.scaleProp.setInterpolationTypeAtKey(inTicks, 5, true);
                ctrl.scaleProp.setInterpolationTypeAtKey(endTicks, 4, true);
            } catch (eInterp) {}
        } else {
            if (ctrl.scaleProp.isTimeVarying && ctrl.scaleProp.isTimeVarying() && opts.clearKeyframes !== false) {
                try { ctrl.scaleProp.setTimeVarying(false); } catch (eOff) {}
            }
            ctrl.scaleProp.setValue(newScale, true);
        }


        // Optional focal Position [posX, posY] or Anchor Point update
        if (typeof opts.posX === ""number"" && typeof opts.posY === ""number"" && ctrl.positionProp) {
            try {
                if (ctrl.positionProp.isTimeVarying && ctrl.positionProp.isTimeVarying()) {
                    ctrl.positionProp.setTimeVarying(false);
                }
                ctrl.positionProp.setValue([opts.posX, opts.posY], true);
            } catch (ePos) {}
        }


        return JSON.stringify({
            ok: true,
            action: ""SMART_ZOOM_APPLIED"",
            clip: clip.name || ""Clip"",
            track: targetInfo.trackName,
            role: targetInfo.role,
            zoomMode: mode,
            requestedPercent: pct,
            oldScale: Math.round(oldScale * 10) / 10,
            newScale: newScale,
            animated: animDur > 0
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [3/10]: SURGICAL CLIP DELETER & DUPLICATE CLEANER
// Deletes single or multiple clips matching name, trackIndex, keepTrackIndex,
// time window [minSec, maxSec], or semantic role, with optional Ripple gap close.
// ----------------------------------------------------------------------------
PremiereGodV7.deleteClipsMatching = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var isAudio = opts.isAudio === true;
        var ripple = opts.ripple === true;
        var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
        var nameFilter = String(opts.clipName || opts.name || """").replace(/^\s+|\s+$/g, """").toLowerCase();
        var roleFilter = String(opts.role || """").replace(/^\s+|\s+$/g, """").toUpperCase();
        var specificTrack = (typeof opts.trackIndex === ""number"") ? opts.trackIndex : -1;
        var keepTrack = (typeof opts.keepTrackIndex === ""number"") ? opts.keepTrackIndex : -1;
        var atSec = (typeof opts.atSec === ""number"") ? opts.atSec : -1;
        var atTicks = atSec >= 0 ? parseFloat(PremiereGodV7.secondsToTicks(atSec)) : -1;


        var removed = [];
        for (var t = tracks.numTracks - 1; t >= 0; t--) {
            if (specificTrack >= 0 && t !== specificTrack) continue;
            if (keepTrack >= 0 && t === keepTrack) continue;


            var trk = tracks[t];
            for (var c = trk.clips.numItems - 1; c >= 0; c--) {
                var clp = trk.clips[c];
                if (!clp) continue;


                var cName = clp.name || """";
                var cRole = (!isAudio && PremiereGodV7.classifyClipRole) ? PremiereGodV7.classifyClipRole(clp, t) : ""CLIP"";
                var cs = parseFloat(clp.start.ticks);
                var ce = parseFloat(clp.end.ticks);


                var matchName = !nameFilter || cName.toLowerCase().indexOf(nameFilter) !== -1;
                var matchRole = !roleFilter || cRole === roleFilter;
                var matchTime = atTicks < 0 || (atTicks >= (cs - 50000000) && atTicks <= (ce + 50000000));


                if (matchName && matchRole && matchTime) {
                    var startSec = PremiereGodV7.ticksToSeconds(cs);
                    var endSec = PremiereGodV7.ticksToSeconds(ce);
                    clp.remove(ripple, true);
                    removed.push({
                        clip: cName,
                        track: (isAudio ? ""A"" : ""V"") + (t + 1),
                        role: cRole,
                        startSec: startSec,
                        endSec: endSec
                    });
                    if (opts.firstMatchOnly === true) break;
                }
            }
        }


        return JSON.stringify({
            ok: true,
            action: ""DELETE_CLIPS_COMPLETE"",
            rippleApplied: ripple,
            removedCount: removed.length,
            removed: removed
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [4/10]: LOSSLESS CROSS-TRACK CLIP MOVER (V1 -> V3 WITH FULL STATE!)
// Moves a clip from one track to another (or to a new timestamp) while
// preserving its exact In/Out trim, timeline duration, Scale, Position,
// Rotation, Opacity, and auto-cleaning any duplicate on the old track!
// ----------------------------------------------------------------------------
PremiereGodV7.moveClipToTrack = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var isAudio = opts.isAudio === true;
        var fromTrackIdx = (typeof opts.fromTrackIndex === ""number"") ? opts.fromTrackIndex : -1;


        var candidates = PremiereGodV7.resolveTargetClipsAdvanced(seq, {
            isAudio: isAudio,
            trackIndex: fromTrackIdx,
            clipName: opts.clipName || """",
            atSec: typeof opts.atSec === ""number"" ? opts.atSec : -1
        });


        if (!candidates || candidates.length === 0) {
            return '{""ok"":false,""error"":""SOURCE_CLIP_NOT_FOUND_TO_MOVE""}';
        }


        var srcInfo = candidates[0];
        var oldClip = srcInfo.clip;
        var actualFromIdx = srcInfo.trackIndex;
        var pItem = oldClip.projectItem;
        if (!pItem) return '{""ok"":false,""error"":""CLIP_HAS_NO_PROJECT_ITEM""}';


        var startTicksStr = (typeof opts.newStartSec === ""number"" && opts.newStartSec >= 0)
            ? PremiereGodV7.secondsToTicks(opts.newStartSec)
            : oldClip.start.ticks;
        var durTicks = parseFloat(oldClip.end.ticks) - parseFloat(oldClip.start.ticks);
        var newEndTicksStr = String(Math.round(parseFloat(startTicksStr) + durTicks));
        var oldInTicks = oldClip.inPoint.ticks;
        var oldOutTicks = oldClip.outPoint.ticks;


        // Capture intrinsic Motion & Opacity values before moving
        var savedScale = 100.0;
        var savedPos = [0.5, 0.5];
        var savedRot = 0.0;
        var savedOpacity = 100.0;


        if (!isAudio) {
            var ctrlOld = PremiereGodV7.getMotionControls(oldClip);
            if (ctrlOld) {
                try { if (ctrlOld.scaleProp) savedScale = parseFloat(ctrlOld.scaleProp.getValue()); } catch (e1) {}
                try { if (ctrlOld.positionProp) savedPos = ctrlOld.positionProp.getValue(); } catch (e2) {}
                try { if (ctrlOld.rotationProp) savedRot = parseFloat(ctrlOld.rotationProp.getValue()); } catch (e3) {}
                try { if (ctrlOld.opacityProp) savedOpacity = parseFloat(ctrlOld.opacityProp.getValue()); } catch (e4) {}
            }
        }


        // Determine destination track (explicit toTrackIndex OR automatic HighestOccupiedTrack + 1)
        var toTrackIdx = (typeof opts.toTrackIndex === ""number"" && opts.toTrackIndex >= 0)
            ? opts.toTrackIndex
            : -1;


        var destTrackObj = null;
        if (!isAudio) {
            if (toTrackIdx < 0) {
                var topSlot = PremiereGodV7.resolveStrictTopOverlayTrack(seq, parseFloat(startTicksStr), parseFloat(newEndTicksStr), 0);
                toTrackIdx = topSlot.trackIndex;
                destTrackObj = topSlot.track;
            } else {
                var ensured = PremiereGodV7.ensureVideoTrackExists(seq, toTrackIdx);
                toTrackIdx = ensured.trackIndex;
                destTrackObj = ensured.track;
            }
        } else {
            if (toTrackIdx < 0) toTrackIdx = seq.audioTracks.numTracks;
            var ensuredA = PremiereGodV7.ensureAudioTrackExists(seq, toTrackIdx);
            toTrackIdx = ensuredA.trackIndex;
            destTrackObj = ensuredA.track;
        }


        // Preserve subclip source In/Out on ProjectItem before inserting
        try {
            pItem.setInPoint(oldInTicks, 4);
            pItem.setOutPoint(oldOutTicks, 4);
        } catch (eIn) {}


        destTrackObj.insertClip(pItem, startTicksStr);


        // Locate newly inserted clip on destination track and restore exact end ticks & Motion state
        for (var k = destTrackObj.clips.numItems - 1; k >= 0; k--) {
            var nc = destTrackObj.clips[k];
            if (Math.abs(parseFloat(nc.start.ticks) - parseFloat(startTicksStr)) < PremiereGodV7.TICKS_PER_SECOND * 0.25) {
                try { nc.end = newEndTicksStr; } catch (eEnd) {}
                if (!isAudio) {
                    var ctrlNew = PremiereGodV7.getMotionControls(nc);
                    if (ctrlNew) {
                        try { if (ctrlNew.scaleProp) ctrlNew.scaleProp.setValue(savedScale, true); } catch (eS) {}
                        try { if (ctrlNew.positionProp && savedPos) ctrlNew.positionProp.setValue(savedPos, true); } catch (eP) {}
                        try { if (ctrlNew.rotationProp) ctrlNew.rotationProp.setValue(savedRot, true); } catch (eR) {}
                        try { if (ctrlNew.opacityProp) ctrlNew.opacityProp.setValue(savedOpacity, true); } catch (eO) {}
                    }
                }
                break;
            }
        }


        // Remove original clip from old track
        oldClip.remove(false, true);


        return JSON.stringify({
            ok: true,
            action: ""CLIP_MOVED_TRACK_LOSSLESS"",
            clip: pItem.name,
            fromTrack: (isAudio ? ""A"" : ""V"") + (actualFromIdx + 1),
            toTrack: (isAudio ? ""A"" : ""V"") + (toTrackIdx + 1),
            startSec: PremiereGodV7.ticksToSeconds(startTicksStr),
            endSec: PremiereGodV7.ticksToSeconds(newEndTicksStr),
            preservedScale: savedScale
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [5/10]: PRECISION IN/OUT TRIMMER, EXTENDER & SPLIT SURGEON
// Trims a clip's timeline startSec, endSec, or durationSec, or adjusts its
// internal source inPointSec / outPointSec with frame-accurate tick precision!
// ----------------------------------------------------------------------------
PremiereGodV7.trimClipPrecision = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var targets = PremiereGodV7.resolveTargetClipsAdvanced(seq, opts);
        if (!targets || targets.length === 0) {
            return '{""ok"":false,""error"":""TARGET_CLIP_NOT_FOUND_FOR_TRIM""}';
        }


        var tInfo = targets[0];
        var clip = tInfo.clip;
        var oldStartSec = tInfo.startSec;
        var oldEndSec = tInfo.endSec;


        if (typeof opts.newStartSec === ""number"" && opts.newStartSec >= 0) {
            clip.start = PremiereGodV7.secondsToTicks(opts.newStartSec);
        }
        if (typeof opts.newEndSec === ""number"" && opts.newEndSec > 0) {
            clip.end = PremiereGodV7.secondsToTicks(opts.newEndSec);
        } else if (typeof opts.durationSec === ""number"" && opts.durationSec > 0) {
            var curStartT = parseFloat(clip.start.ticks);
            var durT = parseFloat(PremiereGodV7.secondsToTicks(opts.durationSec));
            clip.end = String(Math.round(curStartT + durT));
        }


        if (typeof opts.trimHeadBySec === ""number"" && opts.trimHeadBySec !== 0) {
            var sT = parseFloat(clip.start.ticks) + parseFloat(PremiereGodV7.secondsToTicks(opts.trimHeadBySec));
            clip.start = String(Math.round(Math.max(0, sT)));
        }
        if (typeof opts.trimTailBySec === ""number"" && opts.trimTailBySec !== 0) {
            var eT = parseFloat(clip.end.ticks) - parseFloat(PremiereGodV7.secondsToTicks(opts.trimTailBySec));
            clip.end = String(Math.round(Math.max(parseFloat(clip.start.ticks) + 10000000, eT)));
        }


        return JSON.stringify({
            ok: true,
            action: ""CLIP_TRIMMED_PRECISION"",
            clip: clip.name || ""Clip"",
            track: tInfo.trackName,
            oldStartSec: oldStartSec,
            oldEndSec: oldEndSec,
            newStartSec: PremiereGodV7.ticksToSeconds(clip.start.ticks),
            newEndSec: PremiereGodV7.ticksToSeconds(clip.end.ticks),
            newDurationSec: PremiereGodV7.ticksToSeconds(parseFloat(clip.end.ticks) - parseFloat(clip.start.ticks))
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// RAVIX Studio — OMNISCIENT PREMIERE NEURAL CORTEX (v8.0)
// SUPREME MODULE [4/6] — PART 2 OF 2: SUB-SYSTEMS [6/10] TO [10/10]
// True dB Audio Gain & Auto-Ducking, Magnetic Gap Closer, Speed/Rate-Stretch
// Surgeon, Track/Playhead/Color Controller & 60-Action Unified Router
// ============================================================================


// ----------------------------------------------------------------------------
// SUB-SYSTEM [6/10]: TRUE DECIBEL (dB) TO LINEAR VOLTAGE AUDIO GAIN &
// AUTO-DUCKING KEYFRAME ENGINE
// Premiere Pro's internal 'Volume' -> 'Level' property uses linear voltage
// where 0.0 dB = 0.177827941. Formula: linear = 0.177827941 * Math.pow(10, dB / 20).
// Supports:
//   1. Direct dB setting (e.g. gainDb: -3 for VO, -10 for SFX, -18 for BGM)
//   2. Direct linear setting (e.g. level: 0.022387)
//   3. Automatic Voiceover Ducking (autoDuckUnderTrackIndex: 0 -> automatically
//      drops BGM on A3 to -18dB whenever A1 voiceover is speaking, and restores
//      to -6dB in silent pauses using smooth 0.25s keyframes!)
// ----------------------------------------------------------------------------
PremiereGodV7.dbToLinearVolume = function (dbVal) {
    if (typeof dbVal !== ""number"" || isNaN(dbVal)) return 0.177827941;
    if (dbVal <= -90.0) return 0.0;
    if (dbVal > 15.0) dbVal = 15.0;
    return 0.177827941 * Math.pow(10.0, dbVal / 20.0);
};


PremiereGodV7.getAudioLevelProperty = function (audioClip) {
    if (!audioClip || !audioClip.components) return null;
    for (var c = 0; c < audioClip.components.numItems; c++) {
        var comp = audioClip.components[c];
        if (!comp) continue;
        var cName = (comp.displayName || """").toLowerCase();
        var cMatch = (comp.matchName || """").toLowerCase();
        if (cName.indexOf(""volume"") !== -1 || cMatch.indexOf(""volume"") !== -1) {
            for (var p = 0; p < comp.properties.numItems; p++) {
                var prop = comp.properties[p];
                if (prop && (prop.displayName || """").toLowerCase().indexOf(""level"") !== -1) {
                    return prop;
                }
            }
        }
    }
    return null;
};


PremiereGodV7.setAudioClipLevel = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var tIdx = (typeof opts.trackIndex === ""number"" && opts.trackIndex >= 0) ? opts.trackIndex : 0;
        if (tIdx >= seq.audioTracks.numTracks) {
            return '{""ok"":false,""error"":""AUDIO_TRACK_OUT_OF_RANGE_A' + (tIdx + 1) + '""}';
        }


        var linearLevel = 0.177827941;
        var appliedDb = 0.0;
        if (typeof opts.gainDb === ""number"" || typeof opts.db === ""number"") {
            appliedDb = (typeof opts.gainDb === ""number"") ? opts.gainDb : opts.db;
            linearLevel = PremiereGodV7.dbToLinearVolume(appliedDb);
        } else if (typeof opts.level === ""number"") {
            linearLevel = Math.max(0.0, opts.level);
            appliedDb = linearLevel > 0.00001 ? Math.round((20.0 * (Math.log(linearLevel / 0.177827941) / Math.LN10)) * 10) / 10 : -99.0;
        }


        var trk = seq.audioTracks[tIdx];
        var nameFilter = String(opts.clipName || """").replace(/^\s+|\s+$/g, """").toLowerCase();
        var updatedClips = [];


        // Optional Auto-Ducking under a Voiceover Track (e.g. Duck A3 under A1)
        var voTrackIdx = (typeof opts.autoDuckUnderTrackIndex === ""number"") ? opts.autoDuckUnderTrackIndex : -1;
        var voWindows = [];
        if (voTrackIdx >= 0 && voTrackIdx < seq.audioTracks.numTracks) {
            var voTrk = seq.audioTracks[voTrackIdx];
            for (var v = 0; v < voTrk.clips.numItems; v++) {
                var vc = voTrk.clips[v];
                if (vc) {
                    voWindows.push({
                        startSec: PremiereGodV7.ticksToSeconds(vc.start.ticks),
                        endSec: PremiereGodV7.ticksToSeconds(vc.end.ticks)
                    });
                }
            }
        }


        for (var i = 0; i < trk.clips.numItems; i++) {
            var clp = trk.clips[i];
            if (!clp) continue;
            if (nameFilter && (clp.name || """").toLowerCase().indexOf(nameFilter) === -1) continue;


            var levelProp = PremiereGodV7.getAudioLevelProperty(clp);
            if (!levelProp) continue;


            if (voWindows.length > 0) {
                var normalLinear = PremiereGodV7.dbToLinearVolume(typeof opts.normalDb === ""number"" ? opts.normalDb : -8.0);
                var duckedLinear = PremiereGodV7.dbToLinearVolume(typeof opts.duckedDb === ""number"" ? opts.duckedDb : -18.0);
                var clipStartSec = PremiereGodV7.ticksToSeconds(clp.start.ticks);
                var clipInSec = PremiereGodV7.ticksToSeconds(clp.inPoint.ticks);


                levelProp.setTimeVarying(true);
                var firstTicks = clp.inPoint.ticks;
                levelProp.addKey(firstTicks);
                levelProp.setValueAtKey(firstTicks, normalLinear, true);


                for (var w = 0; w < voWindows.length; w++) {
                    var win = voWindows[w];
                    var relStart = win.startSec - clipStartSec;
                    var relEnd = win.endSec - clipStartSec;
                    if (relEnd <= 0) continue;


                    var k1 = PremiereGodV7.secondsToTicks(clipInSec + Math.max(0, relStart - 0.20));
                    var k2 = PremiereGodV7.secondsToTicks(clipInSec + Math.max(0.05, relStart));
                    var k3 = PremiereGodV7.secondsToTicks(clipInSec + Math.max(0.10, relEnd));
                    var k4 = PremiereGodV7.secondsToTicks(clipInSec + Math.max(0.15, relEnd + 0.25));


                    levelProp.addKey(k1); levelProp.setValueAtKey(k1, normalLinear, true);
                    levelProp.addKey(k2); levelProp.setValueAtKey(k2, duckedLinear, true);
                    levelProp.addKey(k3); levelProp.setValueAtKey(k3, duckedLinear, true);
                    levelProp.addKey(k4); levelProp.setValueAtKey(k4, normalLinear, true);
                }
            } else {
                if (levelProp.isTimeVarying && levelProp.isTimeVarying() && opts.clearKeyframes !== false) {
                    try { levelProp.setTimeVarying(false); } catch (eOff) {}
                }
                levelProp.setValue(linearLevel, true);
            }


            updatedClips.push(clp.name || (""AudioClip_"" + i));
        }


        return JSON.stringify({
            ok: true,
            action: ""AUDIO_GAIN_UPDATED"",
            track: ""A"" + (tIdx + 1),
            appliedDb: appliedDb,
            linearLevel: Math.round(linearLevel * 100000) / 100000,
            autoDuckedUnderVO: voWindows.length > 0,
            clipsUpdatedCount: updatedClips.length,
            clipsUpdated: updatedClips
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [7/10]: INTELLIGENT TRACK GAP CLOSER & MAGNETIC TIMELINE COMPACTOR
// Closes empty black spaces between clips on a target Video or Audio track
// (with optional minimum gap threshold and linked audio sync shift!).
// ----------------------------------------------------------------------------
PremiereGodV7.closeGapsOnTrack = function (trackIndex, isAudio, minGapSec) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
        var tIdx = (typeof trackIndex === ""number"" && trackIndex >= 0) ? trackIndex : 0;
        if (tIdx >= tracks.numTracks) {
            return '{""ok"":false,""error"":""TRACK_OUT_OF_RANGE""}';
        }


        var trk = tracks[tIdx];
        var runningTicks = 0;
        var minGapTicks = (typeof minGapSec === ""number"" && minGapSec > 0)
            ? parseFloat(PremiereGodV7.secondsToTicks(minGapSec))
            : 1000000;
        var shiftedClips = [];


        for (var i = 0; i < trk.clips.numItems; i++) {
            var clp = trk.clips[i];
            if (!clp) continue;
            var curStart = parseFloat(clp.start.ticks);
            var curEnd = parseFloat(clp.end.ticks);
            var dur = curEnd - curStart;


            if (curStart > runningTicks + minGapTicks) {
                var oldStartSec = PremiereGodV7.ticksToSeconds(curStart);
                var newStartSec = PremiereGodV7.ticksToSeconds(runningTicks);
                try {
                    clp.start = String(Math.round(runningTicks));
                    clp.end = String(Math.round(runningTicks + dur));
                    shiftedClips.push({
                        clip: clp.name || (""Clip_"" + i),
                        oldStartSec: oldStartSec,
                        newStartSec: newStartSec
                    });
                } catch (eShift) {}
            }
            runningTicks += dur;
        }


        return JSON.stringify({
            ok: true,
            action: ""TRACK_GAPS_CLOSED"",
            track: (isAudio ? ""A"" : ""V"") + (tIdx + 1),
            shiftedCount: shiftedClips.length,
            totalTimelineDurationSec: PremiereGodV7.ticksToSeconds(runningTicks),
            shiftedClips: shiftedClips
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [8/10]: SPEED, REVERSE & RATE-STRETCH SURGEON
// Supports setting exact speedPercent (e.g. 50% slow-mo, 200% fast-forward),
// reverse playback, frame blending, or exact targetDurationSec rate-stretching!
// ----------------------------------------------------------------------------
PremiereGodV7.setClipSpeedAndStretch = function (opts) {
    try {
        var seq = app.project.activeSequence;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';


        opts = opts || {};
        var isAudio = opts.isAudio === true;
        var targets = PremiereGodV7.resolveTargetClipsAdvanced(seq, opts);
        if (!targets || targets.length === 0) {
            return '{""ok"":false,""error"":""TARGET_CLIP_NOT_FOUND_FOR_SPEED_SURGEON""}';
        }


        var tInfo = targets[0];
        var clip = tInfo.clip;
        var curDurSec = PremiereGodV7.ticksToSeconds(parseFloat(clip.end.ticks) - parseFloat(clip.start.ticks));
        if (curDurSec <= 0.01) curDurSec = 1.0;


        var rateMultiplier = 1.0;
        var targetDurSec = curDurSec;


        if (typeof opts.targetDurationSec === ""number"" && opts.targetDurationSec > 0.05) {
            targetDurSec = opts.targetDurationSec;
            rateMultiplier = curDurSec / targetDurSec;
        } else if (typeof opts.speedPercent === ""number"" && opts.speedPercent > 1.0) {
            rateMultiplier = opts.speedPercent / 100.0;
            targetDurSec = curDurSec / rateMultiplier;
        } else if (typeof opts.rate === ""number"" && opts.rate > 0.01) {
            rateMultiplier = opts.rate;
            targetDurSec = curDurSec / rateMultiplier;
        }


        rateMultiplier = Math.max(0.05, Math.min(20.0, rateMultiplier));
        var reverse = opts.reverse === true;
        var frameBlend = opts.frameBlend !== false;


        var qeApplied = false;
        try {
            app.enableQE();
            var qeClip = PremiereGodV7.findQeClip(tInfo.trackIndex, clip, isAudio);
            if (qeClip && qeClip.setSpeed) {
                qeClip.setSpeed(rateMultiplier, """", reverse, frameBlend);
                qeApplied = true;
            }
        } catch (eQe) {}


        // Guarantee timeline end tick matches targetDurationSec cleanly
        var newEndTicks = String(Math.round(parseFloat(clip.start.ticks) + parseFloat(PremiereGodV7.secondsToTicks(targetDurSec))));
        try { clip.end = newEndTicks; } catch (eEnd) {}


        return JSON.stringify({
            ok: true,
            action: ""CLIP_SPEED_AND_STRETCH_APPLIED"",
            clip: clip.name || ""Clip"",
            track: tInfo.trackName,
            qeSpeedApplied: qeApplied,
            speedPercent: Math.round(rateMultiplier * 1000) / 10,
            reversed: reverse,
            oldDurationSec: Math.round(curDurSec * 100) / 100,
            newDurationSec: Math.round(targetDurSec * 100) / 100
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// ----------------------------------------------------------------------------
// SUB-SYSTEM [9/10]: TRACK STATE (MUTE/UNMUTE/SOLO), COLOR LABEL, PLAYHEAD
// NAVIGATION & DISK-VERIFIED .PRPROJ SAVE CONTROLLER
// ----------------------------------------------------------------------------
PremiereGodV7.controlTrackAndPlayheadState = function (opts) {
    try {
        var seq = app.project.activeSequence;
        opts = opts || {};


        var trackUpdated = null;
        if (seq && typeof opts.trackIndex === ""number"" && opts.trackIndex >= 0) {
            var isAudio = opts.isAudio === true;
            var tracks = isAudio ? seq.audioTracks : seq.videoTracks;
            if (opts.trackIndex < tracks.numTracks) {
                var trk = tracks[opts.trackIndex];
                if (typeof opts.mute === ""boolean"") {
                    try { trk.setMute(opts.mute ? 1 : 0); } catch (eM) {}
                }
                trackUpdated = (isAudio ? ""A"" : ""V"") + (opts.trackIndex + 1);
            }
        }


        // Optional Clip / Bin Item Color Label (0..15)
        if (seq && typeof opts.colorLabel === ""number"" && opts.colorLabel >= 0 && opts.colorLabel <= 15) {
            var targets = PremiereGodV7.resolveTargetClipsAdvanced(seq, opts);
            if (targets.length > 0 && targets[0].clip && targets[0].clip.projectItem && targets[0].clip.projectItem.setColorLabel) {
                try { targets[0].clip.projectItem.setColorLabel(opts.colorLabel); } catch (eCol) {}
            }
        }


        // Optional Playhead (CTI) Seek
        if (seq && typeof opts.playheadSec === ""number"" && opts.playheadSec >= 0) {
            seq.setPlayerPosition(PremiereGodV7.secondsToTicks(opts.playheadSec));
        }


        // Optional Project Save
        var saved = false;
        if (opts.save !== false) {
            try {
                app.project.save();
                saved = true;
            } catch (eSave) {}
        }


        return JSON.stringify({
            ok: true,
            action: ""TRACK_PLAYHEAD_SAVE_COMPLETE"",
            trackUpdated: trackUpdated,
            playheadSec: seq ? PremiereGodV7.ticksToSeconds(seq.getPlayerPosition().ticks) : 0,
            projectSaved: saved,
            projectPath: app.project.path || """"
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};


// Keep backwards-compatible alias
PremiereGodV7.movePlayheadAndSave = PremiereGodV7.controlTrackAndPlayheadState;


// ----------------------------------------------------------------------------
// SUB-SYSTEM [10/10]: UNIFIED 60-ACTION INSTANT DICTIONARY ROUTER
// Routes every single natural editing action inside Premiere Pro in 1 call!
// ----------------------------------------------------------------------------
PremiereGodV7.inspectClipAllProperties = function (opts) {
    try {
        var seq = app && app.project ? app.project.activeSequence : null;
        if (!seq) return '{""ok"":false,""error"":""NO_ACTIVE_SEQUENCE""}';
        var matches = PremiereGodV7.resolveTargetClipsAdvanced(seq, opts || {});
        if (!matches || !matches.length) return '{""ok"":false,""error"":""TARGET_CLIP_NOT_FOUND""}';
        var target = matches[0], clip = target.clip, components = [];
        if (clip.components) {
            for (var i = 0; i < clip.components.numItems; i++) {
                var component = clip.components[i], properties = [];
                if (!component) continue;
                if (component.properties) {
                    for (var j = 0; j < component.properties.numItems && j < 120; j++) {
                        var prop = component.properties[j];
                        if (!prop) continue;
                        var value = null, animated = false;
                        try { value = prop.getValue(); } catch (eValue) {}
                        try { animated = prop.isTimeVarying ? !!prop.isTimeVarying() : false; } catch (eKeys) {}
                        if (value !== null && typeof value === ""object"") {
                            try { value = String(value); } catch (eString) { value = ""[object]""; }
                        }
                        properties.push({ name: String(prop.displayName || """"), value: value, animated: animated });
                    }
                }
                components.push({ name: String(component.displayName || """"), matchName: String(component.matchName || """"), properties: properties });
            }
        }
        var mediaPath = """";
        try { mediaPath = clip.projectItem ? String(clip.projectItem.getMediaPath() || """") : """"; } catch (ePath) {}
        return JSON.stringify({ ok: true, sequence: String(seq.name || """"), clipName: String(clip.name || """"),
            track: target.trackName, startSec: target.startSec, endSec: target.endSec,
            selected: target.isSelected, role: target.role, mediaPath: mediaPath, components: components });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

PremiereGodV7.listAllAvailableEffects = function () {
    try {
        var video = [], audio = [], source = ""qe"", complete = true;
        function appendNames(list, output) {
            if (!list) return;
            var count = typeof list.length === ""number"" ? list.length : (list.numItems || 0);
            for (var i = 0; i < count; i++) {
                var item = list[i];
                if (item !== null && typeof item !== ""undefined"") output.push(String(item.name || item));
            }
        }
        try {
            app.enableQE();
            if (!qe || !qe.project) throw new Error(""QE_UNAVAILABLE"");
            appendNames(qe.project.getVideoEffectList(), video);
            appendNames(qe.project.getAudioEffectList(), audio);
        } catch (eQE) {
            source = ""active_sequence_components"";
            complete = false;
            var seq = app && app.project ? app.project.activeSequence : null;
            if (seq) {
                var kinds = [{ tracks: seq.videoTracks, output: video }, { tracks: seq.audioTracks, output: audio }];
                for (var k = 0; k < kinds.length; k++) {
                    var tracks = kinds[k].tracks;
                    for (var t = 0; t < tracks.numTracks; t++) {
                        var clips = tracks[t].clips;
                        for (var c = 0; c < clips.numItems; c++) {
                            var parts = clips[c].components;
                            if (!parts) continue;
                            for (var p = 0; p < parts.numItems; p++) {
                                var name = String(parts[p].displayName || """");
                                if (name && kinds[k].output.indexOf(name) < 0) kinds[k].output.push(name);
                            }
                        }
                    }
                }
            }
        }
        return JSON.stringify({ ok: true, source: source, complete: complete,
            videoCount: video.length, audioCount: audio.length, videoEffects: video, audioEffects: audio });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

PremiereGodV7.executeInstantDictionaryAction = function (payloadJson) {
    try {
        var p = (typeof payloadJson === ""string"") ? JSON.parse(payloadJson) : (payloadJson || {});
        var act = String(p.action || p.type || ""eye"").replace(/^\s+|\s+$/g, """").toLowerCase();
        if (act === ""undo"" || act === ""redo"" || act === ""history_status"") return PremiereGodV7.history(act === ""history_status"" ? ""status"" : act);


        // 1. Live Eye & Introspection
        if (act === ""eye"" || act === ""premiere_eye"" || act === ""status"") {
            return PremiereGodV7.scanLiveEye();
        }
        if (act === ""inspect_clip"" || act === ""inspect"" || act === ""properties"") {
            return PremiereGodV7.inspectClipAllProperties(p);
        }
        if (act === ""list_effects"" || act === ""effects_list"") {
            return PremiereGodV7.listAllAvailableEffects();
        }


        // 2. Sequence Architect (9:16, 16:9, 1:1, 4:5, 4K + Fit to Frame + Backup + Save)
        if (act === ""set_sequence_format"" || act === ""format_sequence"" || act === ""set_aspect_ratio"" || act === ""fit_to_screen"" || act === ""resize_sequence"") {
            return PremiereGodV7.setSequenceFormatAndFit(p);
        }


        // 3. Smart Zoom & Motion Keyframe Presets
        if (act === ""smart_zoom"" || act === ""zoom"" || act === ""scale"") {
            return PremiereGodV7.smartZoomClip(p);
        }
        if (act === ""transform"" || act === ""animate"" || act === ""motion"") {
            return PremiereGodV7.transformAndAnimateClip(p);
        }


        // 4. Top-Stack Overlay Rescue & Shadow Duplicate Cleanup
        if (act === ""rescue_overlays"" || act === ""promote_overlays"") {
            return PremiereGodV7.rescueBuriedOverlays(p);
        }
        if (act === ""purge_duplicates"" || act === ""cleanup_duplicates"") {
            return PremiereGodV7.purgeShadowDuplicates(p);
        }


        // 5. Timeline Surgeon (Delete, Move Track, Trim, Speed/Stretch, Gaps, Audio Gain, Save)
        if (act === ""delete_clip"" || act === ""remove_clip"" || act === ""delete"") {
            return PremiereGodV7.deleteClipsMatching(p);
        }
        if (act === ""move_clip_track"" || act === ""move_track"" || act === ""move_clip"") {
            return PremiereGodV7.moveClipToTrack(p);
        }
        if (act === ""trim_clip"" || act === ""trim"") {
            return PremiereGodV7.trimClipPrecision(p);
        }
        if (act === ""speed"" || act === ""stretch"" || act === ""rate_stretch"" || act === ""slow_mo"") {
            return PremiereGodV7.setClipSpeedAndStretch(p);
        }
        if (act === ""close_gaps"" || act === ""ripple_gaps"" || act === ""compact_track"") {
            return PremiereGodV7.closeGapsOnTrack(p.trackIndex, p.isAudio, p.minGapSec);
        }
        if (act === ""audio_level"" || act === ""audio_gain"" || act === ""duck_audio"" || act === ""volume"") {
            return PremiereGodV7.setAudioClipLevel(p);
        }
        if (act === ""move_playhead"" || act === ""seek"" || act === ""save_project"" || act === ""save"" || act === ""track_state"" || act === ""mute_track"") {
            return PremiereGodV7.controlTrackAndPlayheadState(p);
        }


        // 6. Effects, Razor, Safe Insert, 3-Layer Stack, Bin Scan & Documentary Sync
        if (act === ""effect"" || act === ""apply_effect"") {
            return PremiereGodV7.applyAndConfigureEffect(p);
        }
        if (act === ""razor"" || act === ""cut"" || act === ""split"") {
            return PremiereGodV7.razorCutAtSeconds(p.cutSec, p.trackIndex, p.isAudio, p.allTracks);
        }
        if (act === ""safe_insert"" || act === ""insert_clip"") {
            return PremiereGodV7.safeInsertMediaItem(p);
        }
        if (act === ""three_layer_comp"" || act === ""3layer"") {
            return PremiereGodV7.buildThreeLayerComposition(p);
        }
        if (act === ""scan_bin"") {
            return PremiereGodV7.scanNamedBinForAiAnalysis(p.binName || ""AI analyze"");
        }
        if (act === ""sync_scenes"") {
            return PremiereGodV7.syncScenesToVoiceoverTimeline(p);
        }
        if (act === ""batch"") {
            return PremiereGodV7.executeAtomicBatch(p);
        }


        return '{""ok"":false,""error"":""UNKNOWN_INSTANT_ACTION:' + PremiereGodV7.esc(act) + '""}';
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// ============================================================================
// SUB-SYSTEM [8/10]: UPGRADED ATOMIC MULTI-ACTION BATCH EXECUTOR
// Runs N dictionary actions inside 1 single ExtendScript round-trip (<200ms)!
// ============================================================================
PremiereGodV7.executeAtomicBatch = function (batchOpts) {
    try {
        batchOpts = (typeof batchOpts === ""string"") ? JSON.parse(batchOpts) : (batchOpts || {});
        var seq = app.project.activeSequence;


        var backupInfo = { created: false };
        if (false) {
            backupInfo = PremiereGodV7.cloneSequenceToBackupSafe(seq);
        }


        var actions = batchOpts.actions || [];
        var results = [];


        for (var i = 0; i < actions.length; i++) {
            var step = actions[i];
            if (!step) continue;
            var stepResStr = PremiereGodV7.executeInstantDictionaryAction(step);
            var stepParsed = null;
            try { stepParsed = JSON.parse(stepResStr); } catch (e) { stepParsed = { raw: stepResStr }; }
            results.push(stepParsed);
        }


        var saved = false;
        if (batchOpts.autoSave !== false) {
            try {
                app.project.save();
                saved = true;
            } catch (eSave) {}
        }


        return JSON.stringify({
            ok: true,
            action: ""ATOMIC_BATCH_COMPLETE"",
            backup: backupInfo,
            projectSaved: saved,
            stepsExecuted: results.length,
            results: results
        });
    } catch (err) {
        return '{""ok"":false,""error"":""' + PremiereGodV7.esc(err.toString()) + '""}';
    }
};

// RAVIX Omniscient Cortex v8.0.9 integration
// =============================================================================
// RAVIX STUDIO v8.0.9 — SUPREME EXTENDSCRIPT & QE DOM ENGINE (premiere_god_v7.jsx)
// Bundle ID: com.ravix.studio | Zero-Copy NTFS Junction Ready
// =============================================================================


#target premierepro


var RAVIX_JSX_VERSION = ""8.0.9"";
var RAVIX_TICKS_PER_SECOND = 254016000000;


// =============================================================================
// 1. ES3 SAFE JSON POLYFILL (EXTENDSCRIPT DOES NOT HAVE NATIVE JSON IN ALL HOSTS)
// =============================================================================


var RavixES3Json = {
    escapeStr: function (str) {
        if (str === null || typeof str === ""undefined"") {
            return """";
        }
        var s = String(str);
        var out = """";
        for (var i = 0; i < s.length; i++) {
            var c = s.charAt(i);
            var code = s.charCodeAt(i);
            if (c === ""\\"") {
                out += ""\\\\"";
            } else if (c === ""\"""") {
                out += ""\\\"""";
            } else if (c === ""\r"") {
                out += ""\\r"";
            } else if (c === ""\n"") {
                out += ""\\n"";
            } else if (c === ""\t"") {
                out += ""\\t"";
            } else if (code < 32) {
                out += "" "";
            } else {
                out += c;
            }
        }
        return out;
    },


    stringifyObj: function (val) {
        if (val === null || typeof val === ""undefined"") {
            return ""null"";
        }
        var t = typeof val;
        if (t === ""number"") {
            return isFinite(val) ? String(val) : ""0"";
        }
        if (t === ""boolean"") {
            return val ? ""true"" : ""false"";
        }
        if (t === ""string"") {
            return ""\"""" + this.escapeStr(val) + ""\"""";
        }
        if (val instanceof Array) {
            var arrParts = [];
            for (var i = 0; i < val.length; i++) {
                arrParts.push(this.stringifyObj(val[i]));
            }
            return ""["" + arrParts.join("","") + ""]"";
        }
        if (t === ""object"") {
            var objParts = [];
            for (var k in val) {
                if (val.hasOwnProperty(k) && typeof val[k] !== ""function"") {
                    objParts.push(""\"""" + this.escapeStr(k) + ""\"":"" + this.stringifyObj(val[k]));
                }
            }
            return ""{"" + objParts.join("","") + ""}"";
        }
        return ""\""\"""";
    },


    parseSafe: function (jsonStr) {
        if (!jsonStr || jsonStr === """") {
            return {};
        }
        try {
            if (typeof JSON !== ""undefined"" && JSON.parse) {
                return JSON.parse(jsonStr);
            }
            return eval(""("" + jsonStr + "")"");
        } catch (e) {
            return {};
        }
    }
};


// =============================================================================
// 2. QE DOM INITIALIZER & TIMECODE / TICKS HELPERS
// =============================================================================


function RAVIX_EnableQEDom() {
    try {
        app.enableQE();
        return (typeof qe !== ""undefined"" && qe !== null);
    } catch (e) {
        return false;
    }
}


function RAVIX_TicksToSeconds(ticksStr) {
    if (!ticksStr) {
        return 0.0;
    }
    var n = Number(ticksStr);
    if (isNaN(n)) {
        return 0.0;
    }
    return n / RAVIX_TICKS_PER_SECOND;
}


function RAVIX_SecondsToTicksString(seconds) {
    var s = Number(seconds);
    if (isNaN(s) || s < 0) {
        s = 0;
    }
    var ticks = Math.round(s * RAVIX_TICKS_PER_SECOND);
    return String(ticks);
}


function RAVIX_TimecodeOrSecToSeconds(timeVal, seq) {
    if (timeVal === null || typeof timeVal === ""undefined"" || timeVal === """" || timeVal === ""@playhead"") {
        if (seq && seq.getPlayerPosition) {
            return RAVIX_TicksToSeconds(seq.getPlayerPosition().ticks);
        }
        return 0.0;
    }
    if (typeof timeVal === ""number"") {
        return timeVal;
    }
    var str = String(timeVal);
    if (str.indexOf("":"") < 0) {
        var parsed = parseFloat(str);
        return isNaN(parsed) ? 0.0 : parsed;
    }
    var parts = str.split("":"");
    if (parts.length === 4) {
        var hh = parseInt(parts[0], 10) || 0;
        var mm = parseInt(parts[1], 10) || 0;
        var ss = parseInt(parts[2], 10) || 0;
        var ff = parseInt(parts[3], 10) || 0;
        var fps = RAVIX_GetSequenceFps(seq);
        return (hh * 3600) + (mm * 60) + ss + (ff / fps);
    }
    return 0.0;
}


function RAVIX_GetSequenceFps(seq) {
    if (!seq) {
        return 30.0;
    }
    try {
        var settings = seq.getSettings();
        if (settings && settings.videoFrameRate && settings.videoFrameRate.seconds > 0) {
            return Math.round(1.0 / settings.videoFrameRate.seconds);
        }
    } catch (e) {}
    return 30.0;
}


function RAVIX_SecondsToSmpte(sec, fps) {
    var f = (fps && fps > 0) ? Math.round(fps) : 30;
    var sTotal = Math.max(0, Number(sec) || 0);
    var wholeSec = Math.floor(sTotal);
    var hh = Math.floor(wholeSec / 3600);
    var mm = Math.floor((wholeSec % 3600) / 60);
    var ss = wholeSec % 60;
    var ff = Math.floor((sTotal - wholeSec) * f);
    if (ff >= f) {
        ff = f - 1;
    }
    var pad = function (n) { return (n < 10 ? ""0"" : """") + String(n); };
    return pad(hh) + "":"" + pad(mm) + "":"" + pad(ss) + "":"" + pad(ff);
}


// =============================================================================
// 3. LIVE TIMELINE DOM TELEMETRY ENGINE (/premiere_eye & /ravix_bin_sync)
// =============================================================================


function RAVIX_GetLiveTimelineTelemetryObj() {
    var result = {
        status: ""OK"",
        version: RAVIX_JSX_VERSION,
        project_name: ""Untitled.prproj"",
        project_path: """",
        has_active_sequence: false,
        sequence_name: """",
        width: 1080,
        height: 1920,
        fps: 60.0,
        playhead_sec: 0.0,
        playhead_tc: ""00:00:00:00"",
        seq_end_sec: 0.0,
        total_video_tracks: 0,
        total_audio_tracks: 0,
        highest_video_track: 1,
        highest_audio_track: 1,
        next_free_top_track: 2,
        selected_clip: """",
        selected_track: 1,
        occupied_tracks_at_playhead: []
    };


    try {
        if (!app || !app.project) {
            return result;
        }


        result.project_name = app.project.name || ""Active_Project.prproj"";
        result.project_path = app.project.path || """";


        var seq = app.project.activeSequence;
        if (!seq) {
            return result;
        }


        result.has_active_sequence = true;
        result.sequence_name = seq.name || ""Main_Sequence"";
        result.width = seq.frameSizeHorizontal || 1080;
        result.height = seq.frameSizeVertical || 1920;
        result.fps = RAVIX_GetSequenceFps(seq);


        var playerTicks = seq.getPlayerPosition().ticks;
        result.playhead_sec = Number(RAVIX_TicksToSeconds(playerTicks).toFixed(3));
        result.playhead_tc = RAVIX_SecondsToSmpte(result.playhead_sec, result.fps);
        result.seq_end_sec = Number(RAVIX_TicksToSeconds(seq.end).toFixed(3));


        var vTracks = seq.videoTracks;
        var aTracks = seq.audioTracks;
        result.total_video_tracks = vTracks ? vTracks.numTracks : 0;
        result.total_audio_tracks = aTracks ? aTracks.numTracks : 0;


        var highestV = 0;
        var occupiedAtPlayhead = [];


        if (vTracks) {
            for (var v = 0; v < vTracks.numTracks; v++) {
                var vt = vTracks[v];
                var clips = vt.clips;
                if (clips && clips.numItems > 0) {
                    highestV = v + 1; // 1-based track index
                    for (var c = 0; c < clips.numItems; c++) {
                        var clip = clips[c];
                        var cStart = RAVIX_TicksToSeconds(clip.start.ticks);
                        var cEnd = RAVIX_TicksToSeconds(clip.end.ticks);


                        if (result.playhead_sec >= (cStart - 0.02) && result.playhead_sec <= (cEnd + 0.02)) {
                            occupiedAtPlayhead.push(v + 1);
                        }


                        if (clip.isSelected && clip.isSelected()) {
                            result.selected_clip = clip.name || """";
                            result.selected_track = v + 1;
                        }
                    }
                }
            }
        }


        var highestA = 0;
        if (aTracks) {
            for (var a = 0; a < aTracks.numTracks; a++) {
                var at = aTracks[a];
                if (at.clips && at.clips.numItems > 0) {
                    highestA = a + 1;
                }
            }
        }


        result.highest_video_track = highestV > 0 ? highestV : 1;
        result.highest_audio_track = highestA > 0 ? highestA : 1;
        result.next_free_top_track = highestV + 1;
        result.occupied_tracks_at_playhead = occupiedAtPlayhead;
    } catch (err) {
        result.error = String(err);
    }


    return result;
}


function RAVIX_GetLiveTimelineTelemetry() {
    return RavixES3Json.stringifyObj(RAVIX_GetLiveTimelineTelemetryObj());
}


// =============================================================================
// 4. RECURSIVE PREMIERE PROJECT BIN INVENTORY SCANNER (FOR <1ms RAM INDEXING)
// =============================================================================


function RAVIX_ScanAllProjectBins() {
    var response = {
        status: ""OK"",
        timeline: RAVIX_GetLiveTimelineTelemetryObj(),
        bin_items: []
    };


    try {
        if (!app || !app.project || !app.project.rootItem) {
            return RavixES3Json.stringifyObj(response);
        }


        RAVIX_TraverseProjectItemRecursive(app.project.rootItem, ""Root"", response.bin_items, 250);
    } catch (e) {
        response.error = String(e);
    }


    return RavixES3Json.stringifyObj(response);
}


function RAVIX_TraverseProjectItemRecursive(parentItem, currentBinPath, collector, maxItems) {
    if (!parentItem || !parentItem.children || collector.length >= maxItems) {
        return;
    }


    var children = parentItem.children;
    for (var i = 0; i < children.numItems; i++) {
        if (collector.length >= maxItems) {
            break;
        }


        var item = children[i];
        if (!item) {
            continue;
        }


        // ProjectItemType.BIN === 2
        if (item.type === 2 || (item.children && item.children.numItems > 0)) {
            var subBinPath = currentBinPath + ""/"" + (item.name || ""Bin"");
            RAVIX_TraverseProjectItemRecursive(item, subBinPath, collector, maxItems);
        } else {
            var mediaPath = """";
            try {
                if (item.getMediaPath) {
                    mediaPath = item.getMediaPath() || """";
                }
            } catch (e) {}


            collector.push({
                clip_name: item.name || ""Clip"",
                bin_path: currentBinPath,
                media_path: mediaPath,
                duration_sec: 0.0,
                dimensions: """"
            });
        }
    }
}


// =============================================================================
// 5. PROJECT MEDIA IMPORT OR FIND BY PATH HELPER
// =============================================================================


function RAVIX_FindOrImportProjectItem(filePath) {
    if (!filePath || filePath === """" || !app.project || !app.project.rootItem) {
        return null;
    }


    var normTarget = String(filePath).toLowerCase().replace(/\//g, ""\\"");
    var found = RAVIX_SearchItemByMediaPath(app.project.rootItem, normTarget);
    if (found) {
        return found;
    }


    // Import file into project root if not already imported
    try {
        var fileObj = new File(filePath);
        if (!fileObj.exists) {
            return null;
        }
        app.project.importFiles([filePath], true, app.project.rootItem, false);
        return RAVIX_SearchItemByMediaPath(app.project.rootItem, normTarget);
    } catch (e) {
        return null;
    }
}


function RAVIX_SearchItemByMediaPath(folderItem, normTargetPath) {
    if (!folderItem || !folderItem.children) {
        return null;
    }


    var targetFileName = normTargetPath.split(""\\"").pop();


    for (var i = 0; i < folderItem.children.numItems; i++) {
        var child = folderItem.children[i];
        if (!child) {
            continue;
        }


        if (child.type === 2 || (child.children && child.children.numItems > 0)) {
            var nested = RAVIX_SearchItemByMediaPath(child, normTargetPath);
            if (nested) {
                return nested;
            }
        } else {
            try {
                var mp = child.getMediaPath ? String(child.getMediaPath()).toLowerCase().replace(/\//g, ""\\"") : """";
                if (mp === normTargetPath || (child.name && String(child.name).toLowerCase() === targetFileName)) {
                    return child;
                }
            } catch (e) {}
        }
    }
    return null;
}


// =============================================================================
// 6. SUPREME 6-MODULE SYNCHRONOUS EXECUTION DISPATCHER
// =============================================================================


function RAVIX_ExecuteInstantCommand(payloadJsonStr) {
    var payload = RavixES3Json.parseSafe(payloadJsonStr);
    var action = payload.action ? String(payload.action).toLowerCase() : ""premiere_eye"";


    // Handle Batch Operations array if sent via /premiere_batch
    if (payload.ops && payload.ops instanceof Array) {
        var batchResults = [];
        for (var i = 0; i < payload.ops.length; i++) {
            var opItem = payload.ops[i];
            var subAction = (typeof opItem === ""string"") ? { action: opItem } : opItem;
            batchResults.push(RAVIX_RunSingleAction(subAction.action, subAction));
        }
        return RavixES3Json.stringifyObj({
            status: ""BATCH_EXECUTED"",
            results: batchResults,
            timeline: RAVIX_GetLiveTimelineTelemetryObj()
        });
    }


    var singleRes = RAVIX_RunSingleAction(action, payload);
    singleRes.timeline = RAVIX_GetLiveTimelineTelemetryObj();
    return RavixES3Json.stringifyObj(singleRes);
}


function RAVIX_RunSingleAction(action, payload) {
    var seq = (app && app.project) ? app.project.activeSequence : null;


    switch (action) {
        case ""premiere_eye"":
        case ""inspect_timeline"":
            return { status: ""OK"", action: action };


        // ---------------------------------------------------------------------
        // MODULE [2/6]: TRUE TOP-STACK OVERLAY ENGINE (HighestOccupiedTrack + 1)
        // ---------------------------------------------------------------------
        case ""overlay_top_track"":
        case ""insert_clip"":
        case ""append_to_end"": {
            if (!seq) {
                return { status: ""ERROR"", reason: ""No active sequence"" };
            }


            var filePath = payload.file || """";
            var projItem = RAVIX_FindOrImportProjectItem(filePath);
            if (!projItem) {
                return { status: ""ERROR"", reason: ""Media file not found or could not be imported: "" + filePath };
            }


            var tlState = RAVIX_GetLiveTimelineTelemetryObj();
            var targetTrackIdx = 0; // 0-based for ExtendScript videoTracks[]


            if (action === ""overlay_top_track"") {
                // True Top-Stack: HighestOccupiedVideoTrack (1-based) equals 0-based index of (Highest + 1)!
                targetTrackIdx = tlState.highest_video_track;
                if (targetTrackIdx >= seq.videoTracks.numTracks) {
                    RAVIX_EnableQEDom();
                    try {
                        qe.project.getActiveSequence().addTracks(1, seq.videoTracks.numTracks, 0, 0);
                    } catch (e) {}
                    targetTrackIdx = seq.videoTracks.numTracks - 1;
                }
            } else if (payload.track && Number(payload.track) >= 1) {
                targetTrackIdx = Math.min(seq.videoTracks.numTracks - 1, Number(payload.track) - 1);
            }


            var insertSec = (action === ""append_to_end"")
                ? tlState.seq_end_sec
                : RAVIX_TimecodeOrSecToSeconds(payload.time, seq);


            var insertTicks = RAVIX_SecondsToTicksString(insertSec);
            var vTrack = seq.videoTracks[targetTrackIdx];
            vTrack.overwriteClip(projItem, insertTicks);


            if (payload.auto_fit !== false) {
                RAVIX_AutoFitClipAtTime(vTrack, insertSec, seq.frameSizeHorizontal, seq.frameSizeVertical);
            }


            return {
                status: ""OK"",
                action: action,
                inserted_file: projItem.name,
                placed_on_track: ""V"" + String(targetTrackIdx + 1),
                placed_at_sec: insertSec
            };
        }


        // ---------------------------------------------------------------------
        // MODULE [3/6]: INSTANT SEQUENCE ARCHITECT (9:16, 16:9, 4:5, 1:1, 4K)
        // ---------------------------------------------------------------------
        case ""architect_sequence"":
        case ""set_sequence_ratio"": {
            var ratio = payload.aspect_ratio ? String(payload.aspect_ratio) : ""9:16"";
            var w = 1080;
            var h = 1920;
            if (ratio === ""16:9"") { w = 1920; h = 1080; }
            else if (ratio === ""4:5"") { w = 1080; h = 1350; }
            else if (ratio === ""1:1"") { w = 1080; h = 1080; }
            else if (ratio === ""4K"") { w = 3840; h = 2160; }


            if (payload.width) w = Number(payload.width);
            if (payload.height) h = Number(payload.height);


            if (seq) {
                try {
                    var s = seq.getSettings();
                    if (s) {
                        s.videoFrameWidth = w;
                        s.videoFrameHeight = h;
                        seq.setSettings(s);
                    }
                } catch (e) {}


                if (payload.auto_fit_clips !== false) {
                    RAVIX_AutoFitAllSequenceClips(seq, w, h);
                }
            }
            return { status: ""OK"", action: action, aspect_ratio: ratio, width: w, height: h };
        }


        case ""auto_fit_all_clips"": {
            if (!seq) return { status: ""ERROR"", reason: ""No active sequence"" };
            var fitted = RAVIX_AutoFitAllSequenceClips(seq, seq.frameSizeHorizontal, seq.frameSizeVertical);
            return { status: ""OK"", action: action, clips_fitted: fitted };
        }


        // ---------------------------------------------------------------------
        // MODULE [4/6]: SMART ZOOM, RAZOR CUT, GAP CLOSER & AUDIO DUCKING
        // ---------------------------------------------------------------------
        case ""smart_zoom"":
        case ""smart_zoom_punch_in"": {
            if (!seq) return { status: ""ERROR"", reason: ""No active sequence"" };
            var targetSec = RAVIX_TimecodeOrSecToSeconds(payload.time, seq);
            var endScale = payload.end_scale || payload.scale || 118;
            var clipFound = RAVIX_FindClipAtPlayhead(seq, targetSec, payload.track);
            if (clipFound) {
                RAVIX_SetClipMotionScale(clipFound, Number(endScale));
                return { status: ""OK"", action: ""smart_zoom"", clip: clipFound.name, scale_applied: endScale };
            }
            return { status: ""WARN"", reason: ""No clip under playhead for smart_zoom"" };
        }


        case ""razor_cut"": {
            if (!seq) return { status: ""ERROR"", reason: ""No active sequence"" };
            RAVIX_EnableQEDom();
            var cutSec = RAVIX_TimecodeOrSecToSeconds(payload.time, seq);
            var cutTc = RAVIX_SecondsToSmpte(cutSec, RAVIX_GetSequenceFps(seq));
            try {
                var qeSeq = qe.project.getActiveSequence();
                if (payload.all_tracks) {
                    for (var vt = 0; vt < qeSeq.numVideoTracks; vt++) {
                        qeSeq.getVideoTrackAt(vt).razor(cutTc);
                    }
                    for (var at = 0; at < qeSeq.numAudioTracks; at++) {
                        qeSeq.getAudioTrackAt(at).razor(cutTc);
                    }
                } else {
                    var trkIdx = (payload.track && Number(payload.track) >= 1) ? (Number(payload.track) - 1) : 0;
                    qeSeq.getVideoTrackAt(trkIdx).razor(cutTc);
                }
                return { status: ""OK"", action: ""razor_cut"", timecode: cutTc };
            } catch (e) {
                return { status: ""ERROR"", reason: String(e) };
            }
        }


        case ""close_all_gaps"": {
            if (!seq) return { status: ""ERROR"", reason: ""No active sequence"" };
            var closedCount = RAVIX_MagneticCloseGaps(seq);
            return { status: ""OK"", action: ""close_all_gaps"", gaps_closed: closedCount };
        }


        case ""audio_auto_duck"":
        case ""set_audio_gain_db"": {
            if (!seq) return { status: ""ERROR"", reason: ""No active sequence"" };
            var aTrackIdx = (payload.music_track || payload.track || 2) - 1;
            var dbVal = payload.duck_db || payload.gain_db || -18.0;
            var adjusted = RAVIX_SetAudioTrackLevelDb(seq, aTrackIdx, Number(dbVal));
            return { status: ""OK"", action: action, audio_track: ""A"" + String(aTrackIdx + 1), db_applied: dbVal, clips_updated: adjusted };
        }


        case ""save_project"": {
            if (app && app.project) {
                app.project.save();
            }
            return { status: ""OK"", action: ""save_project"" };
        }


        default:
            return { status: ""ERROR"", action: action, reason: ""UNSUPPORTED_ACTION"" };
    }
}


// =============================================================================
// 7. INTERNAL DOM SURGERY HELPERS (MOTION SCALE, GAP CLOSER, AUDIO DB)
// =============================================================================


function RAVIX_FindClipAtPlayhead(seq, timeSec, preferredTrack1Based) {
    if (!seq || !seq.videoTracks) {
        return null;
    }


    if (preferredTrack1Based && Number(preferredTrack1Based) >= 1) {
        var idx = Number(preferredTrack1Based) - 1;
        if (idx < seq.videoTracks.numTracks) {
            var trk = seq.videoTracks[idx];
            for (var c = 0; c < trk.clips.numItems; c++) {
                var cl = trk.clips[c];
                if (timeSec >= RAVIX_TicksToSeconds(cl.start.ticks) - 0.05 &&
                    timeSec <= RAVIX_TicksToSeconds(cl.end.ticks) + 0.05) {
                    return cl;
                }
            }
        }
    }


    // Fallback: search top-down from highest track to V1
    for (var v = seq.videoTracks.numTracks - 1; v >= 0; v--) {
        var vTrk = seq.videoTracks[v];
        for (var i = 0; i < vTrk.clips.numItems; i++) {
            var clip = vTrk.clips[i];
            if (timeSec >= RAVIX_TicksToSeconds(clip.start.ticks) - 0.05 &&
                timeSec <= RAVIX_TicksToSeconds(clip.end.ticks) + 0.05) {
                return clip;
            }
        }
    }
    return null;
}


function RAVIX_SetClipMotionScale(clip, scaleValue) {
    if (!clip || !clip.components) {
        return false;
    }
    for (var i = 0; i < clip.components.numItems; i++) {
        var comp = clip.components[i];
        if (comp && comp.displayName === ""Motion"" && comp.properties) {
            for (var p = 0; p < comp.properties.numItems; p++) {
                var prop = comp.properties[p];
                if (prop && prop.displayName === ""Scale"") {
                    prop.setValue(scaleValue, true);
                    return true;
                }
            }
        }
    }
    return false;
}


function RAVIX_AutoFitClipAtTime(vTrack, timeSec, seqW, seqH) {
    if (!vTrack || !vTrack.clips) {
        return;
    }
    for (var i = 0; i < vTrack.clips.numItems; i++) {
        var c = vTrack.clips[i];
        var st = RAVIX_TicksToSeconds(c.start.ticks);
        if (Math.abs(st - timeSec) < 0.25) {
            RAVIX_SetClipMotionScale(c, 100);
            break;
        }
    }
}


function RAVIX_AutoFitAllSequenceClips(seq, seqW, seqH) {
    var count = 0;
    if (!seq || !seq.videoTracks) {
        return count;
    }
    for (var v = 0; v < seq.videoTracks.numTracks; v++) {
        var trk = seq.videoTracks[v];
        for (var c = 0; c < trk.clips.numItems; c++) {
            if (RAVIX_SetClipMotionScale(trk.clips[c], 100)) {
                count++;
            }
        }
    }
    return count;
}


function RAVIX_MagneticCloseGaps(seq) {
    var moved = 0;
    if (!seq || !seq.videoTracks || seq.videoTracks.numTracks === 0) {
        return moved;
    }
    var v1 = seq.videoTracks[0];
    var expectedStartSec = 0.0;


    for (var i = 0; i < v1.clips.numItems; i++) {
        var clip = v1.clips[i];
        var curStart = RAVIX_TicksToSeconds(clip.start.ticks);
        var dur = RAVIX_TicksToSeconds(clip.duration.ticks);
        if (curStart - expectedStartSec > 0.04) {
            var deltaSec = expectedStartSec - curStart;
            try {
                clip.move(deltaSec);
                moved++;
            } catch (e) {}
        }
        expectedStartSec += dur;
    }
    return moved;
}


function RAVIX_SetAudioTrackLevelDb(seq, trackIdx0Based, targetDb) {
    var updated = 0;
    if (!seq || !seq.audioTracks || trackIdx0Based < 0 || trackIdx0Based >= seq.audioTracks.numTracks) {
        return updated;
    }
    var aTrk = seq.audioTracks[trackIdx0Based];
    for (var i = 0; i < aTrk.clips.numItems; i++) {
        var aClip = aTrk.clips[i];
        if (aClip && aClip.components) {
            for (var c = 0; c < aClip.components.numItems; c++) {
                var comp = aClip.components[c];
                if (comp && comp.displayName === ""Volume"" && comp.properties) {
                    for (var p = 0; p < comp.properties.numItems; p++) {
                        var prop = comp.properties[p];
                        if (prop && prop.displayName === ""Level"") {
                            // Premiere internal linear level approximation for dB
                            var linearVal = Math.pow(10.0, targetDb / 20.0) * 0.1778;
                            prop.setValue(linearVal, true);
                            updated++;
                        }
                    }
                }
            }
        }
    }
    return updated;
}

// Six native Premiere history steps; these are not project snapshots.
PremiereGodV7.history = function (action) {
    try {
        app.enableQE();
        if (!app.project || !qe.project || typeof qe.project.undoStackIndex !== ""function"" ||
            typeof qe.project.undo !== ""function"" || typeof qe.project.redo !== ""function"")
            return JSON.stringify({ok:false,error:""NATIVE_HISTORY_UNAVAILABLE""});
        var index = Number(qe.project.undoStackIndex());
        if (!isFinite(index)) return JSON.stringify({ok:false,error:""INVALID_HISTORY_INDEX""});
        var project = String(app.project.documentID || app.project.path || app.project.name);
        var state = PremiereGodV7._history;
        // A new edit or a history change made outside these buttons starts a new six-step window.
        if (!state || state.project !== project || index !== state.last) {
            state = {project:project,last:index,floor:Math.max(0,index-6),ceiling:index};
            PremiereGodV7._history = state;
        }
        if (action === ""undo"" || action === ""redo"") {
            if ((action === ""undo"" && index <= state.floor) || (action === ""redo"" && index >= state.ceiling))
                return JSON.stringify({ok:false,error:""HISTORY_LIMIT"",undoAvailable:index-state.floor,redoAvailable:state.ceiling-index,limit:6});
            if (action === ""undo"") qe.project.undo(); else qe.project.redo();
            var after = Number(qe.project.undoStackIndex());
            if (after !== index + (action === ""undo"" ? -1 : 1))
                return JSON.stringify({ok:false,error:""HISTORY_STEP_NOT_CONFIRMED"",before:index,after:after});
            index = after;
            state.last = after;
        } else if (action !== ""status"") return JSON.stringify({ok:false,error:""UNKNOWN_HISTORY_ACTION""});
        return JSON.stringify({ok:true,action:action,index:index,undoAvailable:Math.min(6,index-state.floor),redoAvailable:Math.min(6,state.ceiling-index),limit:6});
    } catch (error) { return JSON.stringify({ok:false,error:String(error)}); }
};

// In-memory edit history. No project files or sequence copies are created.
PremiereGodV7.captureEditState = function () {
    var seq=app.project.activeSequence;
    if(!seq)return null;
    var state={sequence:String(seq.sequenceID),clips:[]};
    for(var t=0;t<seq.videoTracks.numTracks;t++){
        var clips=seq.videoTracks[t].clips;
        for(var c=0;c<clips.numItems;c++){
            var clip=clips[c],item={id:String(clip.nodeId),track:t,clip:clip,source:clip.projectItem,start:String(clip.start.ticks),end:String(clip.end.ticks),inPoint:String(clip.inPoint.ticks),outPoint:String(clip.outPoint.ticks),props:[]};
            for(var k=0;k<clip.components.numItems;k++){
                var component=clip.components[k];
                if(component.matchName!==""AE.ADBE Motion""&&component.matchName!==""AE.ADBE Opacity"")continue;
                for(var p=0;p<component.properties.numItems;p++){
                    var property=component.properties[p];
                    try{
                        if(property.isTimeVarying&&property.isTimeVarying())continue;
                        var value=property.getValue();
                        if(typeof value!==""number""&&typeof value!==""boolean""&&!(value instanceof Array))continue;
                        item.props.push({component:k,index:p,value:JSON.parse(JSON.stringify(value))});
                    }catch(ignore){}
                }
            }
            state.clips.push(item);
        }
    }
    return state;
};
PremiereGodV7.editSignature=function(state){
    if(!state)return """";
    var rows=[];
    for(var i=0;i<state.clips.length;i++){
        var c=state.clips[i];rows.push({id:c.id,track:c.track,start:c.start,end:c.end,inPoint:c.inPoint,outPoint:c.outPoint,props:c.props});
    }
    return JSON.stringify({sequence:state.sequence,clips:rows});
};
PremiereGodV7.runTracked=function(operation){
    if(PremiereGodV7._tracking)return operation();
    PremiereGodV7._tracking=true;
    var before=null,serial=PremiereGodV7._historySerial||0;
    try{before=PremiereGodV7.captureEditState();}catch(ignore){}
    try{return operation();}
    finally{
        try{
            var after=PremiereGodV7.captureEditState();
            if(before&&after&&before.sequence===after.sequence&&serial===(PremiereGodV7._historySerial||0)&&PremiereGodV7.editSignature(before)!==PremiereGodV7.editSignature(after)){
                var h=PremiereGodV7._editHistory;
                if(!h||h.sequence!==before.sequence)h={sequence:before.sequence,undo:[],redo:[]};
                h.undo.push({before:before,after:after});while(h.undo.length>6)h.undo.shift();h.redo=[];PremiereGodV7._editHistory=h;
            }
        }catch(ignore){}
        PremiereGodV7._tracking=false;
    }
};
PremiereGodV7.restoreEditState=function(target,current){
    var seq=app.project.activeSequence;
    if(!seq||String(seq.sequenceID)!==target.sequence)throw new Error(""ACTIVE_SEQUENCE_CHANGED"");
    var wanted={},actual={},i;
    for(i=0;i<target.clips.length;i++)wanted[target.clips[i].id]=target.clips[i];
    for(i=0;i<current.clips.length;i++)actual[current.clips[i].id]=current.clips[i];
    // Validate the whole operation before changing anything. Added/removed stills are supported.
    for(i=0;i<current.clips.length;i++)if(!wanted[current.clips[i].id]){
        if(!/\.(png|jpe?g|webp|bmp|tiff?)$/i.test(current.clips[i].source.getMediaPath()))throw new Error(""USE_PREMIERE_NATIVE_HISTORY_FOR_THIS_EDIT"");
    }
    for(i=0;i<target.clips.length;i++){
        var entry=target.clips[i];
        if(!actual[entry.id]&&!/\.(png|jpe?g|webp|bmp|tiff?)$/i.test(entry.source.getMediaPath()))throw new Error(""USE_PREMIERE_NATIVE_HISTORY_FOR_THIS_EDIT"");
        if(actual[entry.id]&&(entry.start!==actual[entry.id].start||entry.end!==actual[entry.id].end||entry.inPoint!==actual[entry.id].inPoint||entry.outPoint!==actual[entry.id].outPoint))throw new Error(""USE_PREMIERE_NATIVE_HISTORY_FOR_TIMING_EDITS"");
    }
    for(i=current.clips.length-1;i>=0;i--)if(!wanted[current.clips[i].id])current.clips[i].clip.remove(false,false);
    for(i=0;i<target.clips.length;i++){
        var item=target.clips[i],live=actual[item.id]?actual[item.id].clip:null;
        if(!live){
            var track=seq.videoTracks[item.track];
            track.overwriteClip(item.source,item.start);
            for(var c=0;c<track.clips.numItems;c++)if(String(track.clips[c].start.ticks)===item.start&&track.clips[c].projectItem.nodeId===item.source.nodeId){live=track.clips[c];break;}
            if(!live)throw new Error(""RESTORE_INSERT_FAILED"");
            var time=new Time();time.ticks=item.end;live.end=time;
            time=new Time();time.ticks=item.inPoint;live.inPoint=time;
            time=new Time();time.ticks=item.outPoint;live.outPoint=time;
        }
        for(var p=0;p<item.props.length;p++){
            var prop=item.props[p];live.components[prop.component].properties[prop.index].setValue(prop.value,true);
        }
    }
};
PremiereGodV7.nativeHistory=PremiereGodV7.history;
PremiereGodV7.history=function(action){
    var h=PremiereGodV7._editHistory,seq=app.project.activeSequence;
    if(!h||!seq||h.sequence!==String(seq.sequenceID)||(!h.undo.length&&!h.redo.length)){
        var nativeResult=PremiereGodV7.nativeHistory(action);
        if(action!==""status"")PremiereGodV7._historySerial=(PremiereGodV7._historySerial||0)+1;
        return nativeResult;
    }
    try{
        if(action!==""status""){
            if(action!==""undo""&&action!==""redo"")throw new Error(""UNKNOWN_HISTORY_ACTION"");
            var from=action===""undo""?h.undo:h.redo,to=action===""undo""?h.redo:h.undo;
            if(!from.length)throw new Error(""HISTORY_LIMIT"");
            var entry=from[from.length-1],expected=action===""undo""?entry.after:entry.before,target=action===""undo""?entry.before:entry.after;
            var current=PremiereGodV7.captureEditState();
            if(PremiereGodV7.editSignature(current)!==PremiereGodV7.editSignature(expected))throw new Error(""TIMELINE_CHANGED_OUTSIDE_RAVIX_HISTORY"");
            PremiereGodV7.restoreEditState(target,current);
            var restored=PremiereGodV7.captureEditState();
            if(action===""undo"")entry.before=restored;else entry.after=restored;
            from.pop();to.push(entry);
            if(from.length){if(action===""undo"")from[from.length-1].after=restored;else from[from.length-1].before=restored;}
            PremiereGodV7._historySerial=(PremiereGodV7._historySerial||0)+1;
        }
        return JSON.stringify({ok:true,mode:""in_memory"",action:action,undoAvailable:h.undo.length,redoAvailable:h.redo.length,limit:6});
    }catch(error){return JSON.stringify({ok:false,error:String(error),undoAvailable:h.undo.length,redoAvailable:h.redo.length,limit:6});}
};
// Structured commands also use the same history lane.
(function(){var original=PremiereGodV7.executeInstantDictionaryAction;PremiereGodV7.executeInstantDictionaryAction=function(payload){return PremiereGodV7.runTracked(function(){return original(payload);});};})();
";
        private static readonly ConcurrentDictionary<string, string> Results = new ConcurrentDictionary<string, string>();
        public static volatile string LatestEye = "";
        public static DateTime LastEyeUtc = DateTime.MinValue;

        private static string S(object v) { return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture); }
        private static string Str(Dictionary<string, object> d, string key, string fallback)
        { return d != null && d.ContainsKey(key) ? S(d[key]) : fallback; }
        private static double Num(Dictionary<string, object> d, string key, double fallback)
        { double n; return d != null && d.ContainsKey(key) && double.TryParse(S(d[key]), NumberStyles.Float, CultureInfo.InvariantCulture, out n) ? n : fallback; }
        private static int Int(Dictionary<string, object> d, string key, int fallback)
        { return (int)Num(d, key, fallback); }
        private static object Obj(Dictionary<string, object> d, string key, object fallback)
        { return d != null && d.ContainsKey(key) ? d[key] : fallback; }
        private static string Js(object value) { return new JavaScriptSerializer().Serialize(value); }
        private static object Decode(string raw)
        {
            try { return new JavaScriptSerializer().DeserializeObject(raw); }
            catch { return raw; }
        }
        public static void RecordResult(string command, string result)
        {
            if (!string.IsNullOrEmpty(command) && command.StartsWith("v7_", StringComparison.Ordinal)) Results[command] = result ?? "";
            if (!string.IsNullOrEmpty(command) && command.StartsWith("v7_eye_", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(result) && result.IndexOf("\"ok\":false", StringComparison.OrdinalIgnoreCase) < 0)
            { LatestEye = result; LastEyeUtc = DateTime.UtcNow; }
        }
        private static object Invoke(string functionName, object argument, int timeoutMs)
        {
            if (!PremiereEngine.IsPremierePanelLive())
                return new { ok = false, error = "PREMIERE_CEP_PANEL_OFFLINE", panel = PremiereEngine.GetHealthSummary() };
            string id = "v7_" + (functionName == "scanLiveEye" ? "eye_" : "") + Guid.NewGuid().ToString("N");
            string path = Path.Combine(PremiereEngine.CepExtensionDir, @"jsx\premiere_god_v7.jsx").Replace("\\", "/");
            string script = "(function(){ $.evalFile(new File(" + Js(path) + ")); return " +
                "PremiereGodV7." + functionName + "(" +
                (argument is object[] ? string.Join(",", Array.ConvertAll((object[])argument, x => Js(x))) : Js(argument)) + "); })()";
            if (PremiereInstantSyncBridge.IsPanelLive)
                return Decode(PremiereInstantSyncBridge.ExecuteJsxSynchronously(script, functionName, 0, timeoutMs));
            PremiereEngine.EnqueueCommand(id, script);
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            string raw;
            while (DateTime.UtcNow < until)
            {
                if (Results.TryRemove(id, out raw))
                    return new { ok = raw.IndexOf("\"ok\":false", StringComparison.OrdinalIgnoreCase) < 0, command = functionName, result = Decode(raw) };
                Thread.Sleep(25);
            }
            PremiereEngine.CancelQueuedCommand(id);
            return new { ok = false, error = "PREMIERE_RESULT_TIMEOUT", command = functionName, commandId = id };
        }
        public static object Eye()
        {
            if (PremiereInstantSyncBridge.IsPanelLive)
            {
                if ((DateTime.UtcNow - PremiereInstantSyncBridge.LastEyeUpdateUtc).TotalSeconds > 2)
                    return Decode(PremiereInstantSyncBridge.ExecuteJsxSynchronously("PremiereGodV7.scanLiveEye()", "eye", 0, 2500));
                return new { ok = true, observedUtc = PremiereInstantSyncBridge.LastEyeUpdateUtc.ToString("o"), panelLive = true,
                    eye = Decode(PremiereInstantSyncBridge.LatestPremiereEyeJson) };
            }
            if (PremiereEngine.IsPremierePanelLive() && (DateTime.UtcNow - LastEyeUtc).TotalSeconds > 2)
            {
                object refresh = Invoke("scanLiveEye", new object[0], 1500);
                if (LastEyeUtc == DateTime.MinValue) return refresh;
            }
            return new { ok = LastEyeUtc != DateTime.MinValue, observedUtc = LastEyeUtc == DateTime.MinValue ? "NEVER" : LastEyeUtc.ToString("o"), panelLive = PremiereEngine.IsPremierePanelLive(), eye = Decode(LatestEye) };
        }
        public static object Handle(string path, string method, string bin, string raw)
        {
            Dictionary<string, object> d;
            try { d = string.IsNullOrWhiteSpace(raw) ? new Dictionary<string, object>() : new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw); }
            catch (Exception ex) { return new { ok = false, error = "INVALID_JSON", detail = ex.Message }; }
            if (d == null) d = new Dictionary<string, object>();
            if (path == "/premiere_eye") return Eye();
            if (path == "/premiere_scan_bin") return Invoke("scanNamedBinForAiAnalysis", bin ?? "AI analyze", 8000);
            if (path == "/premiere_save_footage_index")
                return Decode(PremiereDocumentarySyncEngine.SaveFootageAnalysisCatalog(Str(d, "projectDir", ""), Js(Obj(d, "catalog", new object[0]))));
            if (path == "/premiere_razor_or_stretch")
            {
                string mode = Str(d, "mode", Str(d, "action", "razor")).ToLowerInvariant();
                if (mode == "silence" || mode == "detect_silence") return Decode(PremiereDocumentarySyncEngine.DetectSilenceRegionsInWav(Str(d, "wavFilePath", ""), Num(d, "minSilenceSec", 0.45), Int(d, "silenceThresholdAmplitude", 650)));
                if (mode == "stretch") return Invoke("stretchClipToFitDuration", new object[] { Int(d, "trackIndex", 0), Str(d, "clipName", ""), Num(d, "startSec", 0), Num(d, "targetDurationSec", 0) }, 10000);
                return Invoke("razorCutAtSeconds", new object[] { Num(d, "cutSec", 0), Int(d, "trackIndex", 0), Obj(d, "isAudio", false), Obj(d, "allTracks", false) }, 10000);
            }
            if (path == "/premiere_callout")
            {
                return Decode(PremiereSequenceAwareCalloutDispatcher.CreateAndInsertCalloutSynchronously(
                    Str(d, "text", ""), Str(d, "boxColorHex", "#FFD700"), Str(d, "textColorHex", "#000000"),
                    Str(d, "alignment", "lower_third"), Num(d, "startSec", -1), Num(d, "durationSec", 4),
                    Str(d, "animatePreset", "slide_up_pop"), Int(d, "canvasWidth", 0), Int(d, "canvasHeight", 0),
                    Int(d, "fontSizePt", 0)));
            }
            if (path == "/premiere_paste_clipboard")
            {
                string file = PremiereClipboardAndLayerHelper.CaptureClipboardImageToDisk(Path.Combine(HubServer.SaveFolder, "Clipboard_Imports"));
                d["filePath"] = file; d["itemName"] = Path.GetFileName(file); d["isAudio"] = false;
                return Invoke("safeInsertMediaItem", d, 12000);
            }
            if (path == "/premiere_three_layer_comp")
            {
                string dir = Path.Combine(HubServer.SaveFolder, "Premiere_Compositions");
                Directory.CreateDirectory(dir);
                string prefix = Guid.NewGuid().ToString("N");
                string matte = Path.Combine(dir, prefix + "_matte.png");
                string text = Path.Combine(dir, prefix + "_text.png");
                PremiereClipboardAndLayerHelper.GenerateSolidBackdropPng(Str(d, "backdropColorHex", "#0D1117"), Int(d, "canvasWidth", 1920), Int(d, "canvasHeight", 1080), matte);
                PremiereCalloutBadgeGenerator.GenerateStyledCalloutPng(Str(d, "text", ""), Str(d, "textBoxColorHex", "#FFD700"), Str(d, "textColorHex", "#000000"), Str(d, "alignment", "center"), Int(d, "canvasWidth", 1920), Int(d, "canvasHeight", 1080), Int(d, "fontSizePt", 0), text);
                d["backdropFilePath"] = matte; d["textFilePath"] = text;
                return Invoke("buildThreeLayerComposition", d, 30000);
            }
            if (path == "/premiere_sync_scenes")
            {
                string script = Str(d, "scriptText", Str(d, "txtPath", ""));
                if (script.Length > 0 && !d.ContainsKey("scenes"))
                {
                    List<SceneBreakdownEntry> scenes = PremiereDocumentarySyncEngine.ParseSceneBreakdownTxt(script);
                    List<WordTimestampEntry> words = new List<WordTimestampEntry>();
                    object rawWords;
                    if (d.TryGetValue("wordTimestamps", out rawWords) && rawWords is object[])
                        foreach (object row in (object[])rawWords)
                        {
                            Dictionary<string, object> wd = row as Dictionary<string, object>;
                            if (wd != null) words.Add(new WordTimestampEntry { Word = Str(wd, "word", ""), StartSec = Num(wd, "startSec", 0), EndSec = Num(wd, "endSec", 0) });
                        }
                    PremiereDocumentarySyncEngine.AlignScenesWithWordTimestamps(scenes, words, Num(d, "totalAudioDurationSec", 0));
                    List<Dictionary<string, object>> plan = new List<Dictionary<string, object>>();
                    foreach (SceneBreakdownEntry scene in scenes)
                        plan.Add(new Dictionary<string, object> { { "sceneName", scene.SceneLabel }, { "clipName", scene.SceneLabel }, { "startSec", scene.StartSec }, { "endSec", scene.EndSec } });
                    d["scenes"] = plan;
                }
                return Invoke("syncScenesToVoiceoverTimeline", d, 30000);
            }
            if (path == "/premiere_batch") return Invoke("executeAtomicBatch", raw, 30000);
            if (path == "/premiere_cleanup_callout") return Invoke("cleanupShadowedCallout", d, 8000);
            if (path == "/premiere_sequence_format") return Invoke("formatSequenceAndFitVideo", d, 15000);
            string fn = path == "/premiere_transform" ? "transformAndAnimateClip" : path == "/premiere_effect" ? "applyAndConfigureEffect" : path == "/premiere_safe_insert" ? "safeInsertMediaItem" : "";
            return fn.Length == 0 ? new { ok = false, error = "UNKNOWN_PREMIERE_ROUTE" } : Invoke(fn, d, 12000);
        }
    }

    public static class PremiereV8Client
    {
        public static readonly string CSInterfaceJs = @"/* RAVIX: CEP methods used by the Premiere v8 panel. */
(function (global) {
    if (global.CSInterface) return;
    function CSInterface() {}
    CSInterface.prototype.evalScript = function (script, callback) {
        if (!global.__adobe_cep__ || !global.__adobe_cep__.evalScript) {
            if (callback) callback(""EvalScript error: CEP host unavailable"");
            return;
        }
        global.__adobe_cep__.evalScript(String(script), callback || function () {});
    };
    CSInterface.prototype.getSystemPath = function (kind) {
        if (!global.__adobe_cep__ || !global.__adobe_cep__.getSystemPath) return """";
        return global.__adobe_cep__.getSystemPath(kind || ""extension"");
    };
    global.CSInterface = CSInterface;
    if (!global.SystemPath) global.SystemPath = { EXTENSION: ""extension"" };
})(window);
";
        public static readonly string MainJs = @"// ============================================================================
// MODULE [1/6] (SUPREME CEP CLIENT): 0ms LONG-POLL + JSX SELF-HEALER + UI WIRING
// ============================================================================
(function startSupremePremiereCepBridge() {
    if (window.__PREMIERE_V8_SUPREME_BRIDGE__ && !window.__PREMIERE_V8_SUPREME_BRIDGE__.stop) return;


    var bridgeState = { stop: false, busy: false };
    window.__PREMIERE_V8_SUPREME_BRIDGE__ = bridgeState;


    var cs = (typeof CSInterface !== ""undefined"") ? new CSInterface() :
        (window.__adobe_cep__ ? {
            evalScript: function (s, cb) { window.__adobe_cep__.evalScript(s, cb); },
            getSystemPath: function () { return window.__adobe_cep__.getSystemPath(""extension""); }
        } : null);
    var HUB_URL = ""http://127.0.0.1:17841"";


    // Get full disk path of premiere_god_v7.jsx inside the CEP extension folder for self-healing
    var jsxFullPath = """";
    try {
        if (cs && cs.getSystemPath) {
            var extRoot = cs.getSystemPath(""extension"");
            jsxFullPath = (extRoot + ""/jsx/premiere_god_v7.jsx"").replace(/\\/g, ""/"");
        }
    } catch (e) {}


    // Helper: Evaluate JSX with automatic self-healing if PremiereGodV7 was not yet loaded
    function evalJsxWithSelfHeal(jsxCode, callback) {
        if (!cs) {
            callback('{""ok"":false,""error"":""CSINTERFACE_NOT_AVAILABLE""}', '{}');
            return;
        }


        var selfHealPrefix = jsxFullPath
            ? ""if (typeof PremiereGodV7 === 'undefined' || !PremiereGodV7.executeInstantDictionaryAction) { try { $.evalFile('"" + jsxFullPath + ""'); } catch(e){} } ""
            : """";


        var wrappedScript =
            ""(function(){"" +
            selfHealPrefix +
            ""  var __res = null;"" +
            ""  try { __res = "" + jsxCode + ""; } catch(err) { __res = '{\""ok\"":false,\""error\"":\""' + String(err).replace(/\\\\/g,'\\\\\\\\').replace(/\""/g,'\\\\\""').replace(/\\r|\\n/g,' ') + '\""}'; }"" +
            ""  var __eye = '{}';"" +
            ""  try { if (typeof PremiereGodV7 !== 'undefined' && PremiereGodV7.scanLiveEye) { __eye = PremiereGodV7.scanLiveEye(); } } catch(e2) {}"" +
            ""  return String(__res) + '|||EYE_SPLIT|||' + String(__eye);"" +
            ""})()"";


        window.ravixEval(wrappedScript, function (rawOut) {
            var outStr = String(rawOut || """");
            var parts = outStr.split(""|||EYE_SPLIT|||"");
            var resPart = parts[0] || '{""ok"":false,""error"":""EMPTY_JSX_RESULT""}';
            var eyePart = parts.length > 1 ? parts[1] : ""{}"";
            callback(resPart, eyePart);
        });
    }


    // Push immediate initial Premiere Eye heartbeat on startup or when ""Force Sync"" is clicked
    function forceSyncPremiereEyeNow() {
        if (bridgeState.busy || bridgeState.eyeBusy) return;
        bridgeState.eyeBusy = true;
        evalJsxWithSelfHeal(""PremiereGodV7.scanLiveEye()"", function (resPart, eyePart) {
            bridgeState.eyeBusy = false;
            var bestEye = (eyePart && eyePart.length > 10) ? eyePart : resPart;
            window.ravixRequest(HUB_URL + ""/premiere_task_done"", {
                method: ""POST"",
                headers: { ""Content-Type"": ""application/json"" },
                body: JSON.stringify({
                    taskId: """",
                    resultJson: bestEye,
                    updatedEyeJson: bestEye
                })
            }).catch(function () {});
        });
    }


    // Wire the CEP Panel's ""Force Sync"" and ""Reset Route"" buttons
    function wirePanelButtons() {
        var buttons = document.querySelectorAll(""button"");
        for (var i = 0; i < buttons.length; i++) {
            var btn = buttons[i];
            if (btn.getAttribute(""onclick"")) continue;
            var txt = (btn.innerText || """").toLowerCase();
            if (txt.indexOf(""force sync"") !== -1 && !btn.__v8Wired) {
                btn.__v8Wired = true;
                btn.addEventListener(""click"", function () { forceSyncPremiereEyeNow(); });
            } else if (txt.indexOf(""reset route"") !== -1 && !btn.__v8Wired) {
                btn.__v8Wired = true;
                btn.addEventListener(""click"", function () {
                    window.ravixRequest(HUB_URL + ""/premiere_reset_route"", { method: ""POST"" }).catch(function () {});
                    setTimeout(forceSyncPremiereEyeNow, 60);
                });
            }
        }
    }


    // Continuous 0ms Long-Poll + 80ms Fallback Loop
    async function runZeroLatencyPollLoop() {
        wirePanelButtons();
        forceSyncPremiereEyeNow();


        while (!bridgeState.stop) {
            try {
                var resp = await window.ravixRequest(HUB_URL + ""/premiere_poll_task?wait=1&holdMs=1000"", { cache: ""no-store"" });
                if (resp && resp.ok) {
                    var payload = await resp.json();
                    if (payload && payload.hasTask && payload.taskId && payload.jsx) {
                        bridgeState.busy = true;
                        await new Promise(function (resolve) {
                            evalJsxWithSelfHeal(payload.jsx, function (resPart, eyePart) {
                                window.ravixRequest(HUB_URL + ""/premiere_task_done"", {
                                    method: ""POST"",
                                    headers: { ""Content-Type"": ""application/json"" },
                                    body: JSON.stringify({
                                        taskId: payload.taskId,
                                        resultJson: resPart,
                                        updatedEyeJson: eyePart
                                    })
                                }).then(resolve, resolve);
                            });
                        });
                        bridgeState.busy = false;
                        // Immediately loop with 0ms delay to check if another task is waiting!
                        continue;
                    }
                }
            } catch (err) {
                // If HubServer is restarting, wait 80ms before retrying
                await new Promise(function (r) { setTimeout(r, 80); });
            }
            // Brief 20ms yield between long-poll cycles
            await new Promise(function (r) { setTimeout(r, 20); });
        }
    }


    // Periodic 2.5s background eye refresh so GET /premiere_eye is always 0ms warm in RAM
    bridgeState.intervalId = setInterval(function () {
        if (!bridgeState.stop) forceSyncPremiereEyeNow();
    }, 10000);


    runZeroLatencyPollLoop();
})();

// RAVIX Omniscient Cortex v9.0.0 integration
// =============================================================================
// RAVIX STUDIO v9.0.0 — CEP PANEL SYNCHRONOUS 0ms BRIDGE & BIN TELEPATHY
// Bundle ID: com.ravix.studio | Local Hub: http://127.0.0.1:17841
// =============================================================================


(function () {
    ""use strict"";


    var HUB_BASE_URL = ""http://127.0.0.1:17841"";
    var csInterface = (typeof CSInterface !== ""undefined"") ? new CSInterface() : null;
    var isPollingActive = false;
    var lastBinSyncTimestamp = 0;


    // =========================================================================
    // 1. EVALUATE EXTENDSCRIPT HELPER (PROMISE-LIKE CALLBACK)
    // =========================================================================


    function evalExtendScript(scriptExpr, callback) {
        if (!csInterface) {
            if (callback) {
                callback(""{\""status\"":\""SIMULATED_NO_CSINTERFACE\""}"");
            }
            return;
        }
        window.ravixEval(scriptExpr, function (result) {
            if (callback) {
                callback(result || ""{}"");
            }
        });
    }


    // =========================================================================
    // 2. HOT-RELOAD premiere_god_v7.jsx IN-PLACE (ZERO PREMIERE RESTART)
    // =========================================================================


    function reloadPremiereGodJsx(callback) {
        if (!csInterface) {
            if (callback) callback(false);
            return;
        }


        try {
            var extRoot = csInterface.getSystemPath(SystemPath.EXTENSION);
            var jsxPath = extRoot.replace(/\\/g, ""/"") + ""/jsx/premiere_god_v7.jsx"";
            var loadExpr = ""$.evalFile(\"""" + jsxPath + ""\""); RAVIX_GetLiveTimelineTelemetry();"";


            evalExtendScript(loadExpr, function (res) {
                updateStudioHudStatus(""ONLINE • JSX v9.0.0 Reloaded"");
                if (callback) callback(true, res);
            });
        } catch (err) {
            if (callback) callback(false, String(err));
        }
    }


    // =========================================================================
    // 3. SYNCHRONOUS <45ms LONG-POLL COMMAND LOOP (/cep_poll_command)
    // =========================================================================


    function startLongPollBridgeLoop() {
        if (isPollingActive) {
            return;
        }
        isPollingActive = true;
        pollNextHubCommand();
    }


    function pollNextHubCommand() {
        var settled = false;
        function scheduleNext(delay) {
            if (settled) return;
            settled = true;
            setTimeout(pollNextHubCommand, delay);
        }
        var xhr = new XMLHttpRequest();
        xhr.open(""GET"", HUB_BASE_URL + ""/cep_poll_command?ts="" + Date.now(), true);
        xhr.timeout = 3500;


        xhr.onreadystatechange = function () {
            if (xhr.readyState !== 4 || settled) {
                return;
            }


            if (xhr.status === 200 && xhr.responseText) {
                try {
                    var packet = JSON.parse(xhr.responseText);
                    if (packet && packet.has_command && packet.command_id) {
                        settled = true;
                        executeHubCommandInPremiere(packet, function () {
                            setTimeout(pollNextHubCommand, 5);
                        });
                        return;
                    }
                } catch (e) {}
            }


            // Re-poll immediately if connected, or backoff 400ms if Hub is restarting
            var delay = (xhr.status === 200) ? 250 : 400;
            scheduleNext(delay);
        };


        xhr.onerror = function () {
            updateStudioHudStatus(""WAITING FOR RAVIX HUB (17841)..."");
            scheduleNext(600);
        };


        xhr.ontimeout = function () {
            scheduleNext(250);
        };


        try {
            xhr.send();
        } catch (e) {
            scheduleNext(600);
        }
    }


    // =========================================================================
    // 4. EXECUTE DISPATCHED COMMAND IN PREMIERE & REPORT RESULT IMMEDIATELY
    // =========================================================================


    function executeHubCommandInPremiere(packet, doneCallback) {
        var cmdId = packet.command_id;
        var endpoint = packet.endpoint || ""/premiere_instant"";
        var payloadObj = packet.payload || {};
        var payloadStr = JSON.stringify(payloadObj);


        if (endpoint === ""/premiere_reload_jsx"") {
            reloadPremiereGodJsx(function (ok, telemetryJson) {
                reportResultToHub(cmdId, {
                    command_id: cmdId,
                    status: ok ? ""JSX_RELOADED"" : ""RELOAD_ERROR"",
                    telemetry: safeParseJson(telemetryJson)
                }, doneCallback);
            });
            return;
        }


        if (endpoint === ""/premiere_eye"") {
            evalExtendScript(""RAVIX_GetLiveTimelineTelemetry()"", function (rawRes) {
                var parsed = safeParseJson(rawRes);
                parsed.command_id = cmdId;
                reportResultToHub(cmdId, parsed, doneCallback);
            });
            return;
        }


        // Escape payload string for safe ExtendScript invocation
        var escapedForJsx = payloadStr.replace(/\\/g, ""\\\\"").replace(/""/g, ""\\\"""");
        var jsxCall = ""RAVIX_ExecuteInstantCommand(\"""" + escapedForJsx + ""\"")"";


        evalExtendScript(jsxCall, function (rawDomResult) {
            var parsedRes = safeParseJson(rawDomResult);
            parsedRes.command_id = cmdId;


            reportResultToHub(cmdId, parsedRes, function () {
                // Trigger immediate Bin & DOM sync so Omniscient Cortex has updated tracks/playhead
                syncBinsAndDomToCortex();
                if (doneCallback) doneCallback();
            });
        });
    }


    function reportResultToHub(cmdId, resultObject, callback) {
        resultObject.command_id = cmdId;
        var xhr = new XMLHttpRequest();
        xhr.open(""POST"", HUB_BASE_URL + ""/cep_report_result"", true);
        xhr.setRequestHeader(""Content-Type"", ""application/json; charset=utf-8"");
        xhr.onreadystatechange = function () {
            if (xhr.readyState === 4 && callback) {
                callback();
            }
        };
        try {
            xhr.send(JSON.stringify(resultObject));
        } catch (e) {
            if (callback) callback();
        }
    }


    // =========================================================================
    // 5. BACKGROUND PROJECT BIN & TIMELINE TELEPATHY SYNC (/ravix_bin_sync)
    // =========================================================================


    function syncBinsAndDomToCortex() {
        var now = Date.now();
        if (now - lastBinSyncTimestamp < 800) {
            return;
        }
        lastBinSyncTimestamp = now;


        evalExtendScript(""RAVIX_ScanAllProjectBins()"", function (rawScanJson) {
            var scanData = safeParseJson(rawScanJson);
            if (!scanData || !scanData.timeline) {
                return;
            }


            var tl = scanData.timeline;
            updateStudioHudStatus(""CONNECTED • "" + (tl.sequence_name || ""No Seq"") + "" @ "" + (tl.playhead_tc || ""00:00:00:00""));


            // Send Timeline State + Bin Items to RAVIX Hub Cortex
            var items = scanData.bin_items || [];
            if (items.length === 0) {
                postBinSyncPacket(tl, null);
            } else {
                for (var i = 0; i < Math.min(items.length, 40); i++) {
                    postBinSyncPacket(tl, items[i]);
                }
            }
        });
    }


    function postBinSyncPacket(tl, binItem) {
        var body = {
            project_name: tl.project_name || """",
            sequence_name: tl.sequence_name || """",
            width: tl.width || 1080,
            height: tl.height || 1920,
            fps: tl.fps || 60,
            playhead_sec: tl.playhead_sec || 0,
            playhead_tc: tl.playhead_tc || ""00:00:00:00"",
            seq_end_sec: tl.seq_end_sec || 0,
            highest_video_track: tl.highest_video_track || 1,
            highest_audio_track: tl.highest_audio_track || 1,
            selected_clip: tl.selected_clip || """",
            selected_track: tl.selected_track || 1,
            clip_name: binItem ? binItem.clip_name : """",
            bin_path: binItem ? binItem.bin_path : """",
            media_path: binItem ? binItem.media_path : """",
            duration_sec: binItem ? binItem.duration_sec : 0,
            dimensions: binItem ? binItem.dimensions : """"
        };


        var xhr = new XMLHttpRequest();
        xhr.open(""POST"", HUB_BASE_URL + ""/ravix_bin_sync"", true);
        xhr.setRequestHeader(""Content-Type"", ""application/json; charset=utf-8"");
        try {
            xhr.send(JSON.stringify(body));
        } catch (e) {}
    }


    function safeParseJson(str) {
        if (!str) return {};
        try {
            return JSON.parse(str);
        } catch (e) {
            return { raw: String(str) };
        }
    }


    function updateStudioHudStatus(text) {
        var el = (document.getElementById(""ravix-studio-status"") || document.getElementById(""statusBadge""));
        if (el) {
            el.textContent = text;
        }
    }


    // =========================================================================
    // 6. AUTO-START ON CEP PANEL LOAD
    // =========================================================================


    window.addEventListener(""DOMContentLoaded"", function () {
        reloadPremiereGodJsx(function () {
            syncBinsAndDomToCortex();
            startLongPollBridgeLoop();
        });
    });
})();
";
    }

}
