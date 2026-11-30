// File: RAVIX.cs (v3.0 - Studio Dashboard + Multi-Agent & Browser Live Names + 0ms Extension Executor)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Net;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace RAVIX
{
    public class MainForm : Form
    {
        private Panel _bodyPanel;
        private WebView2 _dashboardView;
        private bool _dashboardRefreshBusy;
        private Label _dashboardLoading;
        private bool _pipelineRefreshBusy;
        private Panel _workspaceContainer;
        private Button _backBtn;
        private Label _pageTitleLbl;
        private ComboBox _browserCombo;
        private ComboBox _langCombo;
        private TextBox _testPromptBox;
        private TextBox _testSceneIdBox;
        private ComboBox _testMediaCombo;
        private ComboBox _testRatioCombo;
        private Label _testResultLbl;
        private Label _diagnosticBanner;
        private Button _diagnosticActionBtn;
        private Label _footerStatus;
        private System.Windows.Forms.Timer _pollTimer;
        private System.Windows.Forms.Timer _modelProgressTimer;
        private Dictionary<string, ProgressBar> _modelBars = new Dictionary<string, ProgressBar>();
        private Dictionary<string, Label> _modelProgressLabels = new Dictionary<string, Label>();

        private Label[] _nodeStatus = new Label[5];
        private Panel[] _nodeCards = new Panel[5];
        private Button[] _navButtons = new Button[7];

        private bool _isHindi = false;
        private int _currentTab = 0;
        private string _lastTestRunId = "";
        private Stack<int> _history = new Stack<int>();
        private readonly string _appDir = AppDomain.CurrentDomain.BaseDirectory;

        private string GetExtensionDir() { return PortableDeployer.BrowserExtensionDir; }
        private string GetHostExePath() { return Path.Combine(Path.GetDirectoryName(PortableDeployer.MasterExePath), "RAVIX.McpHost.exe"); }

        [STAThread]
        public static void Main(string[] args)
        {
            WindowsAppIntegrator.TuneZeroLatencySockets();
            if (WindowsAppIntegrator.HasArg(args, "--bump-version"))
            {
                try
                {
                    string note = args != null && args.Length > 1 ? args[1] : "Automated build and sync update";
                    Console.WriteLine("BUMPED_VERSION=" + VersionManager.BumpPatchVersion(note));
                    Environment.ExitCode = 0;
                }
                catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
                return;
            }
            if (WindowsAppIntegrator.HasArg(args, "--uninstall"))
            {
                try { WindowsAppIntegrator.UnregisterWindowsApp(); Environment.ExitCode = 0; }
                catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
                return;
            }
            if (WindowsAppIntegrator.HasArg(args, "--register"))
            {
                try { WindowsAppIntegrator.RegisterAsOfficialWindowsApp(); Environment.ExitCode = 0; }
                catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
                return;
            }
            if (WindowsAppIntegrator.IsLaunchedByAiAgentStdio(args))
            {
                if (!WindowsAppIntegrator.EnsurePersistentBackgroundDaemonRunning())
                {
                    Console.Error.WriteLine("Flow daemon failed to start.");
                    Environment.ExitCode = 1;
                    return;
                }
                int hostArg = args == null ? -1 : Array.IndexOf(args, "--mcp-host");
                string agentHint = hostArg >= 0 && args.Length > hostArg + 1 ? args[hostArg + 1] : "Codex";
                HubServer.RunMcpStdioHost(agentHint);
                return;
            }
            PortableDeployer.EnsureSelfContainedEnvironment();
            // FastBuild owns manifest writes. Daemon and UI start together; writing the
            // same CEP manifest from both processes can crash one with a file lock.
            if (WindowsAppIntegrator.HasArg(args, "--bootstrap-only"))
            {
                Environment.ExitCode = string.IsNullOrEmpty(PortableDeployer.LastError) ? 0 : 1;
                return;
            }
            if (WindowsAppIntegrator.IsBackgroundDaemonFlag(args))
            {
                if (!WindowsAppIntegrator.TryAcquireDaemonLock()) return;
                HubServer.StartBackgroundServer();
                bool bridgeOk = false;
                for (int attempt = 0; attempt < 20; attempt++) { if (HubServer.IsBridgeOnline()) { bridgeOk = true; break; } Thread.Sleep(100); }
                if (!bridgeOk) { Environment.ExitCode = 1; return; }
                WindowsAppIntegrator.StartDaemonWakeListener();
                // A live daemon process is not proof that its HTTP listener is alive.
                // Recover it here without requiring the user to close and reopen RAVIX.
                while (true)
                {
                    Thread.Sleep(2000);
                    if (!HubServer.IsLocalListenerHealthy()) HubServer.StartBackgroundServer();
                }
            }
            WindowsAppIntegrator.EnsurePersistentBackgroundDaemonRunning();
            if (!WindowsAppIntegrator.TryAcquireSingleGuiLockAndStartWakeListener()) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!string.IsNullOrEmpty(PortableDeployer.LastError))
                MessageBox.Show(PortableDeployer.LastError, "RAVIX setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            MainForm form = new MainForm();
            WindowsAppIntegrator.AttachEnterpriseWindowBehavior(form);
            Application.Run(form);
        }

        public MainForm()
        {
            Text = "RAVIX v" + VersionManager.CurrentVersion + " — Production Studio (Built " + VersionManager.LastBuildTimestamp + ")";
            // Controls are created at runtime in pixel coordinates. Do not apply
            // the inherited font autoscale a second time to the shell.
            AutoScaleMode = AutoScaleMode.None;
            Size = new Size(1220, 820);
            MinimumSize = new Size(900, 640);
            FormBorderStyle = FormBorderStyle.Sizable;
            ResizeRedraw = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(13, 15, 23);
            ForeColor = Color.FromArgb(240, 244, 255);
            Font = new Font("Segoe UI", 10F, FontStyle.Regular);

            string icoPath = Path.Combine(_appDir, "ravix.ico");
            try { Icon = File.Exists(icoPath) ? new Icon(icoPath) : System.Drawing.Icon.ExtractAssociatedIcon(PortableDeployer.MasterExePath); } catch { }

            PatchBundledExtensionSilent();
            BuildDashboardView();

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 1500;
            _pollTimer.Tick += delegate(object s, EventArgs e)
            {
                if (_dashboardView != null && _dashboardView.Visible) PushDashboardState();
            };
            _pollTimer.Start();
            _modelProgressTimer = new System.Windows.Forms.Timer();
            _modelProgressTimer.Interval = 300;
            _modelProgressTimer.Tick += delegate(object s, EventArgs e) { RefreshModelProgress(); };
            _modelProgressTimer.Start();

            if (_dashboardView != null) _dashboardView.BringToFront();
        }



        private void BuildDashboardView()
        {
            try
            {
                System.Reflection.Assembly assembly = System.Reflection.Assembly.GetExecutingAssembly();
                if (assembly.GetManifestResourceInfo("RAVIX.Dashboard") == null) return;
                string html;
                using (Stream stream = assembly.GetManifestResourceStream("RAVIX.Dashboard"))
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) html = reader.ReadToEnd();
                html = html.Replace("v9.0.0", "v" + VersionManager.CurrentVersion);
                _dashboardView = new WebView2();
                _dashboardView.Bounds = ClientRectangle;
                _dashboardView.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                Controls.Add(_dashboardView);
                _dashboardView.BringToFront();
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Maximized;
                string spotlightBundle = RavixSuite.Cortex.RavixDashboardSpotlight.GetCompleteEmbeddableSpotlightBundle();
                string dashboardHtml = html.IndexOf("</body>", StringComparison.OrdinalIgnoreCase) >= 0
                    ? System.Text.RegularExpressions.Regex.Replace(html, "</body>",
                        delegate(System.Text.RegularExpressions.Match m) { return spotlightBundle + m.Value; },
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                    : html + spotlightBundle;
                _dashboardView.DefaultBackgroundColor = BackColor;
                _dashboardLoading = new Label { Dock = DockStyle.Fill, BackColor = BackColor,
                    ForeColor = ForeColor, TextAlign = ContentAlignment.MiddleCenter,
                    Text = "Loading RAVIX dashboard..." };
                _dashboardView.Controls.Add(_dashboardLoading);
                _dashboardLoading.Click += async delegate { await InitializeDashboardAsync(dashboardHtml); };
                Shown += async delegate { await InitializeDashboardAsync(dashboardHtml); };
            }
            catch (Exception ex) { Debug.WriteLine("Dashboard view unavailable: " + ex.Message); }
        }

        private bool _dashboardInitializing;
        private async System.Threading.Tasks.Task InitializeDashboardAsync(string html)
        {
            if (_dashboardInitializing || IsDisposed) return;
            _dashboardInitializing = true;
            _dashboardLoading.Text = "Loading RAVIX dashboard...";
            try
            {
                await _dashboardView.EnsureCoreWebView2Async();
                if (IsDisposed) return;
                _dashboardView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                _dashboardView.CoreWebView2.WebMessageReceived -= DashboardWebMessageReceived;
                _dashboardView.CoreWebView2.WebMessageReceived += DashboardWebMessageReceived;
                _dashboardView.CoreWebView2.NavigationCompleted -= DashboardNavigationCompleted;
                _dashboardView.CoreWebView2.NavigationCompleted += DashboardNavigationCompleted;
                _dashboardView.CoreWebView2.Navigate("http://127.0.0.1:17841/dashboard");
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Dashboard initialization failed: " + ex);
                if (!IsDisposed) _dashboardLoading.Text = "Dashboard could not load. Click here to retry.";
            }
            finally { _dashboardInitializing = false; }
        }

        private void DashboardNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            _dashboardLoading.Visible = !e.IsSuccess;
            if (e.IsSuccess) PushDashboardState();
            else _dashboardLoading.Text = "Dashboard could not load. Click here to retry.";
        }

        public void RestoreDashboard()
        {
            if (_dashboardView == null || _dashboardView.IsDisposed) return;
            _dashboardView.Visible = true;
            _dashboardView.BringToFront();
        }
        private async void DashboardWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                Dictionary<string, object> message = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString());
                string method = message.ContainsKey("method") ? Convert.ToString(message["method"]) : "";
                string arg = message.ContainsKey("arg") ? Convert.ToString(message["arg"]) : "";
                RavixDashboardBridge bridge = new RavixDashboardBridge(this);
                if (method == "WinAction") bridge.WinAction(arg);
                else if (method == "OpenFolder") bridge.OpenFolder(arg);
                else if (method == "SetProject") bridge.SetProject(arg);
                else if (method == "ChooseOutputFolder")
                {
                    using (var dialog = new FolderBrowserDialog())
                    {
                        dialog.Description = "Choose the RAVIX output folder";
                        dialog.SelectedPath = HubServer.SaveFolder;
                        if (dialog.ShowDialog(this) == DialogResult.OK)
                        {
                            HubServer.SetOutputFolder(dialog.SelectedPath);
                            PushDashboardState();
                            SendDashboardActionResult("Output folder saved: " + HubServer.SaveFolder);
                        }
                        else SendDashboardActionResult("Output folder unchanged.");
                    }
                }
                else if (method == "OpenClassicModule")
                {
                    OpenDashboardModule(arg);
                    FormBorderStyle = FormBorderStyle.Sizable;
                }
                else if (method == "RunAction") await RunDashboardAction(arg);
                else if (method == "SyncNow") SendDashboardActionResult(await System.Threading.Tasks.Task.Run(() => ExecuteDashboardSync()));
                else if (method == "GetDashboardState") PushDashboardState();
                else if (method == "CreatorAntigravity")
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(arg, @"\A[a-f0-9]{32}\z"))
                        throw new ArgumentException("Select a Creator project first.");
                    string dataRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
                    string cwd = Path.Combine(dataRoot, "workflows", arg);
                    string folderRecord = Path.Combine(dataRoot, "CreatorFolders", arg + ".json");
                    string hfRecord = Path.Combine(dataRoot, "hyperframes", "projects", arg + ".json");
                    if (File.Exists(folderRecord) || File.Exists(hfRecord)) {
                        bool owned = File.Exists(folderRecord);
                        var record = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(owned ? folderRecord : hfRecord));
                        if (Convert.ToString(record["id"]) != arg) throw new ArgumentException("Project identity mismatch.");
                        cwd = Convert.ToString(record[owned ? "folder" : "path"]);
                    } else if (!Directory.Exists(cwd)) {
                        cwd = Path.Combine(dataRoot, "AgentChat", "drafts", arg);
                        Directory.CreateDirectory(cwd);
                    }
                    if (!Directory.Exists(cwd)) throw new DirectoryNotFoundException("Project folder is unavailable.");
                    string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"agy\bin\agy.exe");
                    if (!File.Exists(exe)) throw new FileNotFoundException("Antigravity CLI is unavailable.");
                    Process.Start(new ProcessStartInfo(exe) { WorkingDirectory=cwd, UseShellExecute=true, WindowStyle=ProcessWindowStyle.Normal });
                }
                else if (method == "WorkflowBrowse") {
                    var picker=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(arg);
                    string[] paths=new string[0];
                    if(Convert.ToString(picker["kind"])=="folder") { using(var dialog=new FolderBrowserDialog()){dialog.Description="Choose RAVIX folder";if(dialog.ShowDialog(this)==DialogResult.OK)paths=new[]{dialog.SelectedPath};} }
                    else { using(var dialog=new OpenFileDialog()){dialog.Title="Attach files to RAVIX";dialog.Multiselect=true;dialog.InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+@"\Downloads";dialog.RestoreDirectory=true;if(dialog.ShowDialog(this)==DialogResult.OK)paths=dialog.FileNames;} }
                    var reply=new JavaScriptSerializer().Serialize(new {type="ravix-picker-result",id=picker["id"],paths=paths});
                    await _dashboardView.CoreWebView2.ExecuteScriptAsync("document.querySelector('iframe[title=\"RAVIX video workflow\"]').contentWindow.postMessage("+reply+",location.origin)");
                }
            }
            catch (Exception ex) { SendDashboardActionResult("Action failed: " + ex.Message); }
        }

        private async System.Threading.Tasks.Task RunDashboardAction(string json)
        {
            Dictionary<string, object> data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string action = data.ContainsKey("action") ? Convert.ToString(data["action"]) : "";
            if (action == "download-footages") {
                string url = data.ContainsKey("url") ? Convert.ToString(data["url"]) : "";
                string outDir = data.ContainsKey("output") ? Convert.ToString(data["output"]) : HubServer.SaveFolder;
                string mode = data.ContainsKey("mode") ? Convert.ToString(data["mode"]) : "auto";
                if (string.IsNullOrEmpty(url)) { SendDashboardActionResult("Please enter one or more URLs to download."); return; }
                string result = await System.Threading.Tasks.Task.Run(() => {
                    var scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools", "ravix_media_downloader.py");
                    var psi = new ProcessStartInfo("python.exe", "-X utf8 \"" + scriptPath + "\" \"" + url + "\" \"" + outDir + "\" " + mode);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = System.Text.Encoding.UTF8;
                    using(var p = Process.Start(psi)) {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                        return output;
                    }
                });
                SendDashboardActionResult(result);
                return;
            }
            if (action == "bitrate-export") {
                string rate=data.ContainsKey("mbps") ? Convert.ToString(data["mbps"]) : ""; double number;
                if(!Double.TryParse(rate,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out number)||number<0.1||number>200) {SendDashboardActionResult("Enter a video bitrate between 0.1 and 200 Mbps.");return;}
                string selected;using(var picker=new OpenFileDialog()){picker.Filter="Video files|*.mp4;*.mov;*.mkv;*.webm;*.avi|All files|*.*";if(picker.ShowDialog()!=DialogResult.OK)return;selected=picker.FileName;}
                string result=await System.Threading.Tasks.Task.Run(()=>{var psi=new ProcessStartInfo("python.exe","-X utf8 \""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VideoBitrate","control.py")+"\" \""+selected+"\" "+number.ToString(System.Globalization.CultureInfo.InvariantCulture));psi.UseShellExecute=false;psi.EnvironmentVariables["RAVIX_OUTPUT_FOLDER"]=HubServer.SaveFolder;psi.CreateNoWindow=true;psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;psi.StandardOutputEncoding=System.Text.Encoding.UTF8;using(var p=Process.Start(psi)){var err=p.StandardError.ReadToEndAsync();string output=p.StandardOutput.ReadToEnd();p.WaitForExit();return output;}});
                SendDashboardActionResult(result);return;
            }
            if (action == "metadata-inspect" || action == "metadata-clean") {
                string selected;
                using(var picker = new OpenFileDialog()) { picker.Filter="Images and videos|*.jpg;*.jpeg;*.png;*.webp;*.tif;*.tiff;*.bmp;*.gif;*.avif;*.heic;*.mp4;*.mov;*.m4v|All files|*.*"; if(picker.ShowDialog()!=DialogResult.OK)return; selected=picker.FileName; }
                string result=await System.Threading.Tasks.Task.Run(() => {
                    var psi=new ProcessStartInfo("python.exe", "-X utf8 \""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MetadataCleaner","control.py")+"\" "+(action=="metadata-clean"?"clean":"inspect")+" \""+selected+"\"");
                    psi.UseShellExecute=false;psi.EnvironmentVariables["RAVIX_OUTPUT_FOLDER"]=HubServer.SaveFolder;psi.CreateNoWindow=true;psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;psi.StandardOutputEncoding=System.Text.Encoding.UTF8;
                    using(var p=Process.Start(psi)){var err=p.StandardError.ReadToEndAsync();string output=p.StandardOutput.ReadToEnd();p.WaitForExit();return output;}
                });
                SendDashboardActionResult(result);return;
            }
            if (action == "silence-clean" || action == "silence-tight" || action == "silence-update") {
                string input = "";
                if (action != "silence-update") {
                    using (var picker = new OpenFileDialog()) {
                        picker.Filter = "Audio files|*.wav;*.mp3;*.m4a;*.flac;*.ogg;*.aac|All files|*.*";
                        if (picker.ShowDialog() != DialogResult.OK) return;
                        input = picker.FileName;
                    }
                }
                string selected = input;
                string result = await System.Threading.Tasks.Task.Run(() => {
                    var psi = new ProcessStartInfo("python.exe", "-X utf8 \"" + Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AutoEditor","control.py") + "\" " + (action == "silence-update" ? "check-update" : "clean \""+selected+"\" --preset "+(action=="silence-tight"?"tight":"natural")));
                    psi.UseShellExecute=false;psi.EnvironmentVariables["RAVIX_OUTPUT_FOLDER"]=HubServer.SaveFolder; psi.CreateNoWindow=true; psi.RedirectStandardOutput=true; psi.RedirectStandardError=true;
                    psi.StandardOutputEncoding=System.Text.Encoding.UTF8;
                    using(var process=Process.Start(psi)) { var stderr=process.StandardError.ReadToEndAsync(); string output=process.StandardOutput.ReadToEnd(); process.WaitForExit(); return output; }
                });
                SendDashboardActionResult(result); PushDashboardState(); return;
            }
            if (action == "workflow-open") { Process.Start("http://127.0.0.1:17841/workflow-ui"); }
            else if (action == "hyperframes-install" || action == "hyperframes-verify" || action == "hyperframes-prerequisites" || action == "hyperframes-check-update" || action == "hyperframes-update")
            {
                string mode = action == "hyperframes-install" ? "install" : action == "hyperframes-verify" ? "verify" : action == "hyperframes-check-update" ? "check-update" : action == "hyperframes-update" ? "update" : "prerequisites";
                SendDashboardActionResult(RavixHyperFrames.Start(mode));
                PushDashboardState();
            }
            else if (action == "hyperframes-open") { Directory.CreateDirectory(RavixHyperFrames.Root); Process.Start("explorer.exe", RavixHyperFrames.Root); }
            else if (action == "hyperframes-projects") { string path = Path.Combine(RavixHyperFrames.Root, "projects"); Directory.CreateDirectory(path); Process.Start("explorer.exe", path); }
            else if (action == "tesseract-install" || action == "tesseract-verify" || ((action == "download-model" || action == "repair-model") && data.ContainsKey("id") && Convert.ToString(data["id"]) == "tesseract_engine"))
            {
                var request = new {action=action == "tesseract-verify" ? "verify" : "install", request_id="ui-"+Guid.NewGuid().ToString("N")};
                SendDashboardActionResult(await System.Threading.Tasks.Task.Run(() => HubServer.HttpPost(HubServer.BaseUrl+"/tesseract",new JavaScriptSerializer().Serialize(request))));
                PushDashboardState();
            }
            else if (action == "tesseract-open") { Directory.CreateDirectory(RavixTesseract.Root); Process.Start("explorer.exe", RavixTesseract.Root); }
            else if (action == "connect-codex" || action == "connect-claude" || action == "connect-antigravity")
            {
                string agent = action == "connect-codex" ? "Codex" : action == "connect-claude" ? "Claude" : "Antigravity";
                AutoConnectSpecificAgent(agent);
                SendDashboardActionResult(agent + " connection requested.");
            }
            else if (action == "copy-agent-prompt")
            {
                CopyUniversalPrompt();
                SendDashboardActionResult("Setup prompt copied.");
            }
            else if (action == "launch-flow")
            {
                LaunchReadyBrowser();
                SendDashboardActionResult("Opening Google Flow.");
            }
            else if (action == "speech-sync")
            {
                string raw = await System.Threading.Tasks.Task.Run(() => HubServer.SpeechAdapter(new Dictionary<string, object> { { "action", "status" } }));
                var result = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
                SendDashboardActionResult(result != null && result.ContainsKey("ok") && Object.Equals(result["ok"], true) ? "Speech bridge is online. Checking extension heartbeat." : "Speech bridge could not start: " + (result != null && result.ContainsKey("error") ? Convert.ToString(result["error"]) : "unknown error"));
            }
            else if (action == "speech-open")
            {
                string exe = FindBrowserExe(0);
                if (string.IsNullOrEmpty(exe)) Process.Start("https://aistudio.google.com/generate-speech");
                else Process.Start(new ProcessStartInfo { FileName=exe, Arguments="--new-tab \"https://aistudio.google.com/generate-speech\"", UseShellExecute=true });
                SendDashboardActionResult("Opening Google AI Studio speech in the browser.");
            }
            else if (action == "speech-copy-path")
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Google-Speech-Generation", "RAVIX-Speech-Assistant");
                if (!File.Exists(Path.Combine(path, "manifest.json"))) throw new FileNotFoundException("Speech extension folder not found", path);
                Clipboard.SetText(path);
                SendDashboardActionResult("Speech extension folder path copied.");
            }
            else if (action == "copy-extension-path")
            {
                Clipboard.SetText(GetExtensionDir());
                SendDashboardActionResult("Extension path copied.");
            }
            else if (action == "repair-hub")
            {
                WindowsAppIntegrator.EnsurePersistentBackgroundDaemonRunning();
                SendDashboardActionResult(HubServer.IsBridgeOnline() ? "Local hub is online." : "Hub is still offline. Restart RAVIX and check port 17841.");
                PushDashboardState();
            }
            else if (action == "repair-extension")
            {
                SendDashboardActionResult((await System.Threading.Tasks.Task.Run(() => ExecuteDashboardSync())) + ". If still red, open Brave extensions and reload RAVIX Flow.");
                PushDashboardState();
            }
            else if (action == "repair-premiere-plugin")
            {
                SendDashboardActionResult(PremiereEngine.InstallPremiereCepExtension());
                PushDashboardState();
            }
            else if (action == "launch-premiere")
            {
                if (File.Exists(PremiereEngine.PremiereExePath)) { Process.Start(PremiereEngine.PremiereExePath); SendDashboardActionResult("Premiere opened. Then select Window > Extensions > RAVIX Studio."); }
                else SendDashboardActionResult("Premiere is not installed at " + PremiereEngine.PremiereExePath);
                PushDashboardState();
            }
            else if (action == "repair-premiere-panel")
            {
                string result = PremiereEngine.IsCepInstalled() ? "RAVIX Studio plugin is installed." : PremiereEngine.InstallPremiereCepExtension();
                if (!PremiereEngine.IsPremiereProcessRunning() && File.Exists(PremiereEngine.PremiereExePath)) Process.Start(PremiereEngine.PremiereExePath);
                SendDashboardActionResult(result + " Open Window > Extensions > RAVIX Studio in Premiere to connect the live timeline.");
                PushDashboardState();
            }
            else if (action == "reset-premiere-route")
            {
                SendDashboardActionResult(PremiereEngine.HardResetRouteAndQueue() + " This clears pending Premiere commands.");
                PushDashboardState();
            }
            else if (action == "build-premiere" || action == "send-premiere")
            {
                bool send = action == "send-premiere";
                string project = data.ContainsKey("project") ? Convert.ToString(data["project"]) : "Default_Project";
                if (!System.Text.RegularExpressions.Regex.IsMatch(project ?? "", @"^[A-Za-z0-9_-]{1,64}$")) project = "Default_Project";
                string folder = Path.Combine(HubServer.SaveFolder, project);
                SendDashboardActionResult(await System.Threading.Tasks.Task.Run(() => PremiereEngine.BuildPremiereTimelinePackage(folder, send)));
                PushDashboardState();
            }
            else if (action == "check-model-update" || action == "install-model-update")
            {
                string id=data.ContainsKey("id")?Convert.ToString(data["id"]):"";
                SendDashboardActionResult(AiEngineManager.StartUpdate(id,action=="install-model-update"));
                PushDashboardState();
            }
            else if (action == "repair-model" || action == "download-model")
            {
                string id = data.ContainsKey("id") ? Convert.ToString(data["id"]) : "";
                SendDashboardActionResult(AiEngineManager.StartDashboardItem(id, action == "repair-model"));
            }
            else if (action == "generate-test")
            {
                string prompt = data.ContainsKey("prompt") ? Convert.ToString(data["prompt"]).Trim() : "";
                if (prompt.Length == 0) { SendDashboardActionResult("Write a prompt first."); return; }
                string mode = data.ContainsKey("mode") && Convert.ToString(data["mode"]) == "direct" ? "direct" : "agent";
                string media = data.ContainsKey("media") && Convert.ToString(data["media"]) == "video" ? "video" : "image";
                string ratio = data.ContainsKey("ratio") ? Convert.ToString(data["ratio"]) : "1:1";
                if (ratio != "1:1" && ratio != "16:9" && ratio != "9:16") ratio = "1:1";
                string sceneId = data.ContainsKey("sceneId") ? Convert.ToString(data["sceneId"]) : "scene_01";
                if (!System.Text.RegularExpressions.Regex.IsMatch(sceneId, @"^[A-Za-z0-9_-]{1,64}$")) sceneId = "scene_01";
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["mode"] = mode; payload["media_type"] = media; payload["aspect_ratio"] = ratio;
                payload["scene_id"] = sceneId; payload["project_name"] = "Test_Studio";
                payload["prompt"] = prompt; payload["prompts"] = new string[] { prompt };
                string requestBody = new JavaScriptSerializer().Serialize(payload);
                string response = await System.Threading.Tasks.Task.Run(() => HubServer.HttpPost(HubServer.BaseUrl + "/enqueue", requestBody));
                SendDashboardActionResult("Scene request sent: " + response);
            }
        }

        private void SendDashboardActionResult(string message)
        {
            if (IsDisposed || _dashboardView == null || _dashboardView.IsDisposed || _dashboardView.CoreWebView2 == null) return;
            string quoted = new JavaScriptSerializer().Serialize(message);
            _dashboardView.CoreWebView2.ExecuteScriptAsync("window.ravixActionResult(" + quoted + ")");
        }

        private async void PushDashboardState()
        {
            if (_dashboardRefreshBusy || IsDisposed || _dashboardView == null || _dashboardView.CoreWebView2 == null) return;
            _dashboardRefreshBusy = true;
            try
            {
                string json = await System.Threading.Tasks.Task.Run(() => new RavixDashboardBridge(this).GetDashboardState(""));
                if (!IsDisposed && _dashboardView != null && !_dashboardView.IsDisposed && _dashboardView.CoreWebView2 != null)
                    await _dashboardView.CoreWebView2.ExecuteScriptAsync("window.applyDashboardState(" + json + ")");
            }
            catch (Exception ex) { Debug.WriteLine("Dashboard refresh: " + ex.Message); }
            finally { _dashboardRefreshBusy = false; }
        }

        public void OpenDashboardModule(string moduleKey)
        {
            string[] keys = { "overview", "agent-setup", "extension-sync", "test-studio", "tesseract", "ai-models", "system-matrix", "settings-pipeline", "ravix-studio" };
            if (_dashboardView == null || _dashboardView.IsDisposed || _dashboardView.CoreWebView2 == null) return;
            foreach (string key in keys)
                if (key == moduleKey)
                {
                    _dashboardView.Visible = true;
                    _dashboardView.BringToFront();
                    _dashboardView.CoreWebView2.ExecuteScriptAsync("window.triggerModule(" + new JavaScriptSerializer().Serialize(key) + ")");
                    return;
                }
        }

        public string ExecuteDashboardSync()
        {
            try { PatchBundledExtensionSilent(); return "RAVIX Flow sync requested; reload the browser extension if needed"; }
            catch (Exception ex) { return "Sync failed: " + ex.Message; }
        }

        private void BuildShellLayout()
        {
            Panel sidebar = new Panel();
            sidebar.Location = new Point(0, 0);
            sidebar.Size = new Size(235, 800);
            sidebar.Dock = DockStyle.Left;
            sidebar.BackColor = Color.FromArgb(19, 22, 34);

            sidebar.Controls.Add(MakeLabel("RAVIX", new Point(18, 20), 13F, FontStyle.Bold, Color.FromArgb(165, 130, 255)));
            sidebar.Controls.Add(MakeLabel("RAVIX Suite v" + VersionManager.CurrentVersion, new Point(20, 46), 8.5F, FontStyle.Regular, Color.FromArgb(140, 150, 175)));

            string[] navNames = new string[] {
                "⌂  Overview & Setup",
                "🔧  RAVIX Flow Auto-Sync",
                "🧪  Test Studio (Live)",
                "🤖  AI Models & Tools (*)",
                "📊  Live System Matrix",
                "⚙  Settings & Pipeline",
                "🎬  RAVIX Studio"
            };

            for (int i = 0; i < navNames.Length; i++)
            {
                int idx = i;
                Button btn = MakeButton(navNames[i], new Point(16, 92 + (i * 48)), new Size(202, 42), Color.FromArgb(28, 33, 50));
                btn.TextAlign = ContentAlignment.MiddleLeft;
                btn.Click += delegate(object s, EventArgs e) { NavigateTo(idx, true); };
                _navButtons[i] = btn;
                sidebar.Controls.Add(btn);
            }

            sidebar.Controls.Add(MakeLabel("Language / भाषा:", new Point(18, 590), 9.5F, FontStyle.Regular, Color.LightGray));

            _langCombo = new ComboBox();
            _langCombo.Location = new Point(18, 615);
            _langCombo.Width = 198;
            _langCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _langCombo.BackColor = Color.FromArgb(28, 33, 50);
            _langCombo.ForeColor = Color.White;
            _langCombo.Items.Add("English");
            _langCombo.Items.Add("हिंदी (Hindi)");
            _langCombo.SelectedIndex = 0;
            _langCombo.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                _isHindi = (_langCombo.SelectedIndex == 1);
                NavigateTo(_currentTab, false);
                RefreshPipelineLive();
            };
            sidebar.Controls.Add(_langCombo);

            Panel mainArea = new Panel();
            mainArea.AutoScroll = true;
            mainArea.BackColor = Color.FromArgb(13, 15, 23);
            _workspaceContainer = new Panel();
            _workspaceContainer.Size = new Size(920, 750);
            _workspaceContainer.BackColor = mainArea.BackColor;
            mainArea.Controls.Add(_workspaceContainer);
            _workspaceContainer.Location = new Point(16, 12);

            _backBtn = MakeButton("← Back", new Point(20, 14), new Size(90, 32), Color.FromArgb(32, 38, 56));
            _backBtn.Enabled = false;
            _backBtn.Click += delegate(object s, EventArgs e) { GoBack(); };
            _workspaceContainer.Controls.Add(_backBtn);

            _pageTitleLbl = MakeLabel("LIVE 5-STAGE CONNECTION PIPELINE", new Point(123, 18), 12F, FontStyle.Bold, Color.White);
            _workspaceContainer.Controls.Add(_pageTitleLbl);

            string[] stageTitles = new string[] {
                "1. AI AGENTS (LIVE)",
                "2. LOCAL HUB - 17841",
                "3. BROWSER PROFILE",
                "4. RAVIX FLOW",
                "5. GOOGLE FLOW"
            };

            for (int i = 0; i < 5; i++)
            {
                Panel card = new Panel();
                card.Location = new Point(8 + (i * 182), 56);
                card.Size = new Size(174, 88);
                card.BackColor = Color.FromArgb(22, 26, 40);

                Label head = MakeLabel(stageTitles[i], new Point(10, 8), 8F, FontStyle.Bold, Color.FromArgb(145, 160, 190));
                Label state = MakeLabel("● Checking...", new Point(10, 30), 9F, FontStyle.Bold, Color.Gold, new Size(154, 50));

                card.Controls.Add(head);
                card.Controls.Add(state);
                _nodeCards[i] = card;
                _nodeStatus[i] = state;
                _workspaceContainer.Controls.Add(card);
            }

            Panel diagPanel = new Panel();
            diagPanel.Location = new Point(5, 154);
            diagPanel.Size = new Size(910, 62);
            diagPanel.BackColor = Color.FromArgb(26, 31, 48);

            _diagnosticBanner = MakeLabel("Scanning live pipeline...", new Point(16, 12), 9.5F, FontStyle.Bold, Color.White, new Size(685, 40));
            _diagnosticActionBtn = MakeButton("⚡ Fix Now", new Point(710, 11), new Size(184, 40), Color.FromArgb(110, 72, 245));
            _diagnosticActionBtn.Click += delegate(object s, EventArgs e) { RunSmartFix(); };

            diagPanel.Controls.Add(_diagnosticBanner);
            diagPanel.Controls.Add(_diagnosticActionBtn);
            _workspaceContainer.Controls.Add(diagPanel);

            _bodyPanel = new Panel();
            _bodyPanel.Location = new Point(5, 228);
            _bodyPanel.Size = new Size(910, 470);
            _bodyPanel.BackColor = Color.FromArgb(18, 21, 32);
            _bodyPanel.AutoScroll = true;
            _workspaceContainer.Controls.Add(_bodyPanel);

            _footerStatus = MakeLabel("v" + VersionManager.CurrentVersion + " | 0ms Pass-Through Active", new Point(20, 708), 9F, FontStyle.Regular, Color.FromArgb(125, 138, 165));
            _workspaceContainer.Controls.Add(_footerStatus);

            Controls.Add(mainArea);
            Controls.Add(sidebar);
            sidebar.BringToFront();
            EventHandler layoutMain = delegate(object s, EventArgs e)
            {
                mainArea.Bounds = new Rectangle(sidebar.Width, 0,
                    Math.Max(1, ClientSize.Width - sidebar.Width), ClientSize.Height);
            };
            Resize += layoutMain;
            layoutMain(this, EventArgs.Empty);
            EventHandler resizeWorkspace = delegate(object s, EventArgs e)
            {
                int width = Math.Max(600, mainArea.ClientSize.Width - 32);
                _workspaceContainer.Location = new Point(16, 12);
                _workspaceContainer.Width = width;
                int cardWidth = (width - 16 - 32) / 5;
                for (int i = 0; i < _nodeCards.Length; i++)
                {
                    _nodeCards[i].Bounds = new Rectangle(8 + i * (cardWidth + 8), 56, cardWidth, 88);
                    _nodeStatus[i].Width = cardWidth - 20;
                }
                diagPanel.Width = width - 10;
                _diagnosticActionBtn.Left = diagPanel.Width - 200;
                _diagnosticBanner.Width = Math.Max(100, diagPanel.Width - 225);
                _bodyPanel.Width = width - 10;
            };
            mainArea.Resize += resizeWorkspace;
            resizeWorkspace(mainArea, EventArgs.Empty);
        }

        private void NavigateTo(int tabIndex, bool recordHistory)
        {
            if (_dashboardView != null) { _dashboardView.Visible = (tabIndex == 0); FormBorderStyle = FormBorderStyle.Sizable; }
            if (recordHistory && tabIndex != _currentTab) _history.Push(_currentTab);
            _currentTab = tabIndex;
            _backBtn.Enabled = (_history.Count > 0);

            for (int i = 0; i < _navButtons.Length; i++)
                _navButtons[i].BackColor = (i == tabIndex) ? Color.FromArgb(110, 72, 245) : Color.FromArgb(28, 33, 50);

            _bodyPanel.Controls.Clear();
            if (tabIndex == 0)
            {
                _pageTitleLbl.Text = _isHindi ? "ओवरव्यू और 1-क्लिक सेटअप (Overview & Setup)" : "OVERVIEW & 1-CLICK MULTI-AGENT SETUP";
                BuildOverviewTab();
            }
            else if (tabIndex == 1)
            {
                _pageTitleLbl.Text = _isHindi ? "एक्सटेंशन ऑटो-सिंक (RAVIX Flow)" : "EXTENSION ZERO-LATENCY SYNC CENTER";
                BuildExtensionTab();
            }
            else if (tabIndex == 2)
            {
                _pageTitleLbl.Text = _isHindi ? "बिल्ट-इन टेस्ट स्टूडियो (Built-in Test Studio)" : "BUILT-IN GOOGLE FLOW TEST STUDIO (0ms PUSH)";
                BuildTestStudioTab();
            }
            else if (tabIndex == 3)
            {
                _pageTitleLbl.Text = _isHindi ? "एआई मॉडल और टूल्स डाउनलोडर" : "2026 AI MODELS & TOOLS DOWNLOADER";
                AiEngineManager.BuildAiModelsTabUI(_bodyPanel, this);
            }
            else if (tabIndex == 4)
            {
                _pageTitleLbl.Text = _isHindi ? "लाइव सिस्टम मैट्रिक्स डैशबोर्ड" : "2026 AUTOMATION LIVE SYSTEM MATRIX";
                AiEngineManager.BuildLiveMatrixTabUI(_bodyPanel, this);
            }
            else if (tabIndex == 5)
            {
                _pageTitleLbl.Text = _isHindi ? "सेटिंग्स और वीडियो पाइपलाइन (Settings & Video Pipeline)" : "SETTINGS, SCENE MANIFEST & VIDEO PIPELINE";
                BuildSettingsTab();
            }
            else if (tabIndex == 6)
            {
                _pageTitleLbl.Text = "RAVIX STUDIO — PREMIERE VIDEO PIPELINE";
                PremiereEngine.BuildPremiereStudioTabUI(_bodyPanel, this);
            }
        }

        private void GoBack()
        {
            if (_history.Count > 0) NavigateTo(_history.Pop(), false);
        }

        private void BuildOverviewTab()
        {
            // Card 1: Browser Selector & Auto-Launch
            Panel c1 = MakeCard(new Point(18, 16), new Size(425, 215));
            c1.Controls.Add(MakeLabel(_isHindi ? "1. ब्राउज़र चुनें और एक्सटेंशन के साथ खोलें" : "1. Choose Browser & Auto-Launch Flow", new Point(16, 8), 10F, FontStyle.Bold, Color.White, new Size(398, 28)));
            c1.Controls.Add(MakeLabel(_isHindi ? "ब्राउज़र चुनें (Brave, Chrome, Edge, Opera)। लॉन्च दबाते ही एक्सटेंशन लोड होगा और उसका नाम ऊपर Box 3 में दिखेगा।" : "Select browser below. Launching loads RAVIX Flow and displays the live browser name in Box 3.", new Point(16, 38), 9F, FontStyle.Regular, Color.LightGray, new Size(392, 40)));

            _browserCombo = new ComboBox();
            _browserCombo.Location = new Point(16, 84);
            _browserCombo.Width = 390;
            _browserCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _browserCombo.BackColor = Color.FromArgb(16, 19, 29);
            _browserCombo.ForeColor = Color.White;
            _browserCombo.Items.Add("Brave Browser");
            _browserCombo.Items.Add("Google Chrome");
            _browserCombo.Items.Add("Microsoft Edge");
            _browserCombo.Items.Add("Opera Browser");
            _browserCombo.SelectedIndex = 0;
            c1.Controls.Add(_browserCombo);

            Button btnLaunch = MakeButton("🚀 Launch Browser + Extension + Flow", new Point(16, 122), new Size(390, 40), Color.FromArgb(34, 139, 94));
            btnLaunch.Click += delegate(object s, EventArgs e) { LaunchReadyBrowser(); };
            c1.Controls.Add(btnLaunch);

            Button btnCopyPath = MakeButton("📁 Copy Unpacked Extension Path", new Point(16, 170), new Size(390, 32), Color.FromArgb(40, 46, 68));
            btnCopyPath.Click += delegate(object s, EventArgs e)
            {
                Clipboard.SetText(GetExtensionDir());
                MessageBox.Show("Extension folder path copied:\n\n" + GetExtensionDir(), "Path Copied");
            };
            c1.Controls.Add(btnCopyPath);
            _bodyPanel.Controls.Add(c1);

            // Card 2: Connect Your AI Agent (3 Separate Buttons: Codex, Antigravity, Claude + Universal Prompt)
            Panel c2 = MakeCard(new Point(462, 16), new Size(430, 215));
            c2.Controls.Add(MakeLabel(_isHindi ? "2. अपने AI एजेंट्स को जोड़ें (Codex / Antigravity / Claude)" : "2. Connect Your AI Agent (1-Click Auto-Connect)", new Point(16, 8), 10F, FontStyle.Bold, Color.White, new Size(398, 28)));
            c2.Controls.Add(MakeLabel(_isHindi ? "जिस एजेंट को जोड़ना है उस पर क्लिक करें—कनेक्ट होते ही उसका नाम ऊपर Box 1 में Live दिखेगा:" : "Click any agent below to connect RAVIX—all connected agents appear live in Box 1:", new Point(16, 38), 9F, FontStyle.Regular, Color.LightGray, new Size(398, 38)));

            Button btnCodex = MakeButton("⚡ Auto-Connect Codex", new Point(16, 82), new Size(126, 40), Color.FromArgb(110, 72, 245));
            btnCodex.Click += delegate(object s, EventArgs e) { AutoConnectSpecificAgent("Codex"); };

            Button btnAntigravity = MakeButton("⚡ Auto-Connect Antigravity", new Point(150, 82), new Size(134, 40), Color.FromArgb(34, 139, 94));
            btnAntigravity.Click += delegate(object s, EventArgs e) { AutoConnectSpecificAgent("Antigravity"); };

            Button btnClaude = MakeButton("⚡ Auto-Connect Claude", new Point(292, 82), new Size(122, 40), Color.FromArgb(215, 115, 35));
            btnClaude.Click += delegate(object s, EventArgs e) { AutoConnectSpecificAgent("Claude"); };

            Button btnAll = MakeButton("🔗 Auto-Connect ALL 3 Agents at Once", new Point(16, 128), new Size(398, 34), Color.FromArgb(52, 62, 92));
            btnAll.Click += delegate(object s, EventArgs e)
            {
                AutoConnectSpecificAgent("Codex");
                AutoConnectSpecificAgent("Antigravity");
                AutoConnectSpecificAgent("Claude");
            };

            Button btnPrompt = MakeButton("📋 Copy Universal Setup Prompt (Works for Any Agent)", new Point(16, 168), new Size(398, 34), Color.FromArgb(40, 46, 68));
            btnPrompt.Click += delegate(object s, EventArgs e) { CopyUniversalPrompt(); };

            c2.Controls.Add(btnCodex);
            c2.Controls.Add(btnAntigravity);
            c2.Controls.Add(btnClaude);
            c2.Controls.Add(btnAll);
            c2.Controls.Add(btnPrompt);
            _bodyPanel.Controls.Add(c2);

            // Card 3: Zero-Latency Payment-Gateway Sync Bar
            Panel c3 = MakeCard(new Point(18, 246), new Size(874, 325));
            c3.Controls.Add(MakeLabel("3. Zero-Millisecond Pass-Through & Scene Auto-Downloader", new Point(16, 14), 11F, FontStyle.Bold, Color.White));
            c3.Controls.Add(MakeLabel(
                "• Payment-Gateway Sync: Agent prompts pass through Port 17841 in 0ms directly into RAVIX Flow.\n" +
                "• All Languages Supported: Hindi, English, Hinglish, and multiline prompts are injected as-is without 400 Bad Request.\n" +
                "• Scene Mapping: Auto-downloads files as scene_01_00-00_00-04.jpg/.mp4 and writes scenes_manifest.json. Use Open Output Folder to view the files.",
                new Point(16, 42), 9.2F, FontStyle.Regular, Color.FromArgb(180, 195, 225), new Size(840, 82)));

            Button b1 = MakeButton("🔧 Sync RAVIX Flow", new Point(16, 138), new Size(205, 44), Color.FromArgb(215, 115, 35));
            b1.Click += delegate(object s, EventArgs e)
            {
                PatchBundledExtensionSilent();
                MessageBox.Show("RAVIX Flow patched with 0ms Long-Poll Executor + Auto-Download!\nPlease click Reload on the extension card in brave://extensions or chrome://extensions.", "Extension Synced");
            };

            Button b2 = MakeButton("🧪 Open Test Studio", new Point(232, 138), new Size(200, 44), Color.FromArgb(110, 72, 245));
            b2.Click += delegate(object s, EventArgs e) { NavigateTo(2, true); };

            Button b3 = MakeButton("📂 Open Output Folder", new Point(443, 138), new Size(200, 44), Color.FromArgb(40, 46, 68));
            b3.Click += delegate(object s, EventArgs e)
            {
                Directory.CreateDirectory(HubServer.SaveFolder);
                Process.Start("explorer.exe", HubServer.SaveFolder);
            };

            Button b4 = MakeButton("🔄 Check Live Pipeline", new Point(654, 138), new Size(202, 44), Color.FromArgb(34, 139, 94));
            b4.Text = "↻ Reset Active Queue";
            b4.Click += delegate(object s, EventArgs e) { ResetActiveQueue(); };

            c3.Controls.Add(b1);
            c3.Controls.Add(b2);
            c3.Controls.Add(b3);
            c3.Controls.Add(b4);
            AddBulkDownloadControls(c3, 194);
            _bodyPanel.Controls.Add(c3);
        }

        private void BuildExtensionTab()
        {
            Panel c = MakeCard(new Point(18, 18), new Size(874, 430));
            c.Controls.Add(MakeLabel("🔧 RAVIX FLOW — ZERO-LATENCY AUTO-EXECUTOR", new Point(18, 18), 11.5F, FontStyle.Bold, Color.White));
            c.Controls.Add(MakeLabel(
                "How RAVIX Flow sync handles queued jobs and prompt delivery:\n\n" +
                "1. 0ms Instant Long-Poll Pipe: Extension holds an open pipe to http://127.0.0.1:17841/poll?wait=1.\n" +
                "2. Auto-Enter Project: If Google Flow is on the home screen ('+ New project'), the extension automatically opens the project editor.\n" +
                "3. Native UTF-8 Prompt Injection: Injects Hindi/English prompts directly into Google Flow's prompt box and clicks Generate.\n" +
                "4. Auto-Download & Scene Mapping: Captures generated images/videos and saves them with exact scene_id names.",
                new Point(18, 52), 9.5F, FontStyle.Regular, Color.LightGray, new Size(830, 185)));

            Button btnPatch = MakeButton("⚡ Sync RAVIX Flow Now", new Point(18, 255), new Size(280, 46), Color.FromArgb(110, 72, 245));
            btnPatch.Click += delegate(object s, EventArgs e)
            {
                PatchBundledExtensionSilent();
                MessageBox.Show("Patch injected into:\n" + GetExtensionDir() + "\n\nNow go to your browser extensions page and click Reload!", "Patched");
            };

            Button btnOpenFolder = MakeButton("📂 Open Extension Folder", new Point(312, 255), new Size(260, 46), Color.FromArgb(40, 46, 68));
            btnOpenFolder.Click += delegate(object s, EventArgs e)
            {
                if (Directory.Exists(GetExtensionDir())) Process.Start("explorer.exe", GetExtensionDir());
            };

            Button btnCopy = MakeButton("📋 Copy Extension Path", new Point(586, 255), new Size(260, 46), Color.FromArgb(40, 46, 68));
            btnCopy.Click += delegate(object s, EventArgs e)
            {
                Clipboard.SetText(GetExtensionDir());
                MessageBox.Show("Copied:\n" + GetExtensionDir(), "Copied");
            };

            c.Controls.Add(btnPatch);
            c.Controls.Add(btnOpenFolder);
            c.Controls.Add(btnCopy);
            _bodyPanel.Controls.Add(c);
        }

        private void BuildTestStudioTab()
        {
            Panel c = MakeCard(new Point(18, 16), new Size(874, 505));
            c.Controls.Add(MakeLabel("🧪 BUILT-IN TEST STUDIO (0ms Direct Push to RAVIX Flow)", new Point(18, 14), 11.5F, FontStyle.Bold, Color.White));
            c.Controls.Add(MakeLabel("Write any prompt in Hindi, English, or Hinglish—it executes immediately in Google Flow and auto-downloads:", new Point(18, 42), 9.2F, FontStyle.Regular, Color.LightGray));

            _testPromptBox = new TextBox();
            _testPromptBox.Multiline = true;
            _testPromptBox.Location = new Point(18, 70);
            _testPromptBox.Size = new Size(836, 95);
            _testPromptBox.BackColor = Color.FromArgb(14, 17, 26);
            _testPromptBox.ForeColor = Color.White;
            _testPromptBox.Font = new Font("Segoe UI", 10F);
            _testPromptBox.Text = "Create a respectful devotional portrait of Lord Shri Ram with bow and arrow, warm temple light, cinematic detail, 1:1 square.";
            c.Controls.Add(_testPromptBox);

            c.Controls.Add(MakeLabel("Scene ID:", new Point(18, 178), 9F, FontStyle.Bold, Color.LightGray));
            _testSceneIdBox = new TextBox();
            _testSceneIdBox.Location = new Point(88, 175);
            _testSceneIdBox.Width = 110;
            _testSceneIdBox.BackColor = Color.FromArgb(14, 17, 26);
            _testSceneIdBox.ForeColor = Color.White;
            _testSceneIdBox.Text = "scene_01";
            c.Controls.Add(_testSceneIdBox);

            c.Controls.Add(MakeLabel("Media:", new Point(215, 178), 9F, FontStyle.Bold, Color.LightGray));
            _testMediaCombo = new ComboBox();
            _testMediaCombo.Location = new Point(268, 174);
            _testMediaCombo.Width = 110;
            _testMediaCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _testMediaCombo.BackColor = Color.FromArgb(14, 17, 26);
            _testMediaCombo.ForeColor = Color.White;
            _testMediaCombo.Items.Add("image");
            _testMediaCombo.Items.Add("video");
            _testMediaCombo.SelectedIndex = 0;
            c.Controls.Add(_testMediaCombo);

            c.Controls.Add(MakeLabel("Aspect Ratio:", new Point(395, 178), 9F, FontStyle.Bold, Color.LightGray));
            _testRatioCombo = new ComboBox();
            _testRatioCombo.Location = new Point(490, 174);
            _testRatioCombo.Width = 100;
            _testRatioCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _testRatioCombo.BackColor = Color.FromArgb(14, 17, 26);
            _testRatioCombo.ForeColor = Color.White;
            _testRatioCombo.Items.Add("1:1");
            _testRatioCombo.Items.Add("16:9");
            _testRatioCombo.Items.Add("9:16");
            _testRatioCombo.SelectedIndex = 0;
            c.Controls.Add(_testRatioCombo);

            Button bAgent = MakeButton("▶ TEST AGENT MODE", new Point(18, 215), new Size(265, 44), Color.FromArgb(110, 72, 245));
            bAgent.Click += delegate(object s, EventArgs e) { SendTestPrompt("agent"); };

            Button bDirect = MakeButton("▶ TEST DIRECT MODE", new Point(298, 215), new Size(265, 44), Color.FromArgb(34, 139, 94));
            bDirect.Click += delegate(object s, EventArgs e) { SendTestPrompt("direct"); };

            Button bOut = MakeButton("📂 OPEN OUTPUT FOLDER", new Point(578, 215), new Size(276, 44), Color.FromArgb(40, 46, 68));
            bOut.Click += delegate(object s, EventArgs e)
            {
                Directory.CreateDirectory(HubServer.SaveFolder);
                Process.Start("explorer.exe", HubServer.SaveFolder);
            };

            Button bReset = MakeButton("↻ RESET ACTIVE QUEUE", new Point(578, 265), new Size(276, 36), Color.FromArgb(148, 65, 52));
            bReset.Click += delegate(object s, EventArgs e) { ResetActiveQueue(); };
            c.Controls.Add(bReset);

            _testResultLbl = MakeLabel("Ready. Click 'TEST AGENT MODE' or 'TEST DIRECT MODE' above to generate immediately.", new Point(18, 315), 9.5F, FontStyle.Bold, Color.FromArgb(75, 235, 145), new Size(836, 100));

            c.Controls.Add(bAgent);
            c.Controls.Add(bDirect);
            c.Controls.Add(bOut);
            c.Controls.Add(_testResultLbl);
            AddBulkDownloadControls(c, 365);
            _bodyPanel.Controls.Add(c);
        }

        private void AddBulkDownloadControls(Panel card, int top)
        {
            card.Controls.Add(MakeLabel("Project:", new Point(16, top), 9F, FontStyle.Bold, Color.LightGray));
            TextBox project = new TextBox();
            project.Location = new Point(85, top - 2);
            project.Width = 180;
            project.Text = "Default_Project";
            card.Controls.Add(project);
            card.Controls.Add(MakeLabel("📁 Download Folder Path", new Point(280, top), 9F, FontStyle.Bold, Color.LightGray));
            TextBox folder = new TextBox();
            folder.Location = new Point(16, top + 27);
            folder.Width = 615;
            folder.Text = HubServer.SaveFolder;
            card.Controls.Add(folder);
            Button browse = MakeButton("📁 Set Download Path", new Point(642, top + 25), new Size(210, 28), Color.FromArgb(40, 46, 68));
            browse.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    if (Directory.Exists(folder.Text)) dialog.SelectedPath = folder.Text;
                    if (dialog.ShowDialog() == DialogResult.OK) folder.Text = dialog.SelectedPath;
                }
            };
            card.Controls.Add(browse);
            Button download = MakeButton("📥 1-Click Download & Rename All Scenes", new Point(16, top + 64),
                new Size(390, 38), Color.FromArgb(34, 139, 94));
            download.Click += delegate(object s, EventArgs e)
            {
                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["project_name"] = project.Text.Trim();
                payload["target_folder"] = folder.Text.Trim();
                string result = HubServer.HttpPost(HubServer.BaseUrl + "/download_all_scenes", new JavaScriptSerializer().Serialize(payload));
                MessageBox.Show(result, "Scene download");
            };
            card.Controls.Add(download);
        }

        private void BuildSettingsTab()
        {
            Panel c = MakeCard(new Point(18, 18), new Size(874, 430));
            c.Controls.Add(MakeLabel("⚙ AUTONOMOUS VIDEO PIPELINE & OUTPUT SETTINGS", new Point(18, 16), 11.5F, FontStyle.Bold, Color.White));
            c.Controls.Add(MakeLabel(
                "Dual-Track Parallel Production Workflow:\n" +
                "• Track A (Visuals via Hub): Script breakdown -> Scene prompts -> Google Flow -> Auto-saved as scene_01_00-00_00-04.jpg/.mp4 + scenes_manifest.json + rembg cutout.\n" +
                "• Track B (Audio Alignment): Voiceover -> faster-whisper / stable-ts word-level timestamps -> Elastic FFmpeg speed/trim sync + Kenney_CC0 / StableAudio SFX mix.\n\n" +
                "Current Output Save Folder:\n" + HubServer.SaveFolder,
                new Point(18, 50), 9.5F, FontStyle.Regular, Color.LightGray, new Size(830, 195)));

            Button btnChangeFolder = MakeButton("📁 Change Output Save Folder", new Point(18, 265), new Size(280, 44), Color.FromArgb(110, 72, 245));
            btnChangeFolder.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = HubServer.SaveFolder;
                    if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        HubServer.SetOutputFolder(fbd.SelectedPath);
                        NavigateTo(4, false);
                    }
                }
            };
            c.Controls.Add(btnChangeFolder);
            _bodyPanel.Controls.Add(c);
            Panel premiere = MakeCard(new Point(18, 465), new Size(874, 285));
            premiere.Controls.Add(MakeLabel("PREMIERE PRO 24.4.1 TIMELINE OUTPUTS", new Point(18, 12), 11F, FontStyle.Bold, Color.White));
            CheckBox mp4 = new CheckBox();
            mp4.Text = "1. final_preview.mp4 (FFmpeg Fast Render — Default Always ON)";
            mp4.Checked = true; mp4.Enabled = false; mp4.ForeColor = Color.White;
            mp4.Location = new Point(18, 48); mp4.Size = new Size(810, 24);
            premiere.Controls.Add(mp4);
            CheckBox xml = new CheckBox();
            xml.Text = "2. Premiere_Timeline.xml + Subtitles.srt (6 Video / 5 Audio Tracks)";
            xml.Checked = PremiereEngine.GenerateXmlAndSrtOnDemand; xml.ForeColor = Color.White;
            xml.Location = new Point(18, 78); xml.Size = new Size(810, 24);
            xml.CheckedChanged += delegate(object s, EventArgs e) { PremiereEngine.GenerateXmlAndSrtOnDemand = xml.Checked; };
            premiere.Controls.Add(xml);
            CheckBox live = new CheckBox();
            live.Text = "3. Auto_Build_Premiere.jsx + Live Premiere Pro 24.4.1 Timeline Push";
            live.Checked = PremiereEngine.LivePremiereAutoBuildOnDemand; live.ForeColor = Color.White;
            live.Location = new Point(18, 108); live.Size = new Size(810, 24);
            live.CheckedChanged += delegate(object s, EventArgs e) { PremiereEngine.LivePremiereAutoBuildOnDemand = live.Checked; };
            premiere.Controls.Add(live);
            Button install = MakeButton("Install Premiere 24.4.1 CEP Bridge", new Point(18, 154), new Size(390, 38), Color.FromArgb(110, 72, 245));
            install.Click += delegate(object s, EventArgs e) { MessageBox.Show(PremiereEngine.InstallPremiereCepExtension(), "Premiere Bridge"); };
            premiere.Controls.Add(install);
            Button send = MakeButton("Send Project to Premiere Timeline", new Point(424, 154), new Size(390, 38), Color.FromArgb(34, 139, 94));
            send.Click += delegate(object s, EventArgs e) { MessageBox.Show(PremiereEngine.BuildPremiereTimelinePackage(HubServer.SaveFolder, true), "Premiere Timeline"); };
            premiere.Controls.Add(send);
            _bodyPanel.AutoScroll = true;
            _bodyPanel.Controls.Add(premiere);
        }

        private string AiModelsConfigPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAVIX");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "ai-model-paths.json");
        }

        private Dictionary<string, string> LoadAiModelPaths()
        {
            try
            {
                string file = AiModelsConfigPath();
                if (File.Exists(file))
                    return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(file, Encoding.UTF8));
            }
            catch { }
            return new Dictionary<string, string>();
        }

        private void SaveAiModelPath(string key, string path)
        {
            Dictionary<string, string> paths = LoadAiModelPaths();
            paths[key] = path;
            File.WriteAllText(AiModelsConfigPath(), new JavaScriptSerializer().Serialize(paths), Encoding.UTF8);
        }

        private void BuildAiModelsTab()
        {
            Dictionary<string, string> paths = LoadAiModelPaths();
            AddAiModelCard("fast", "Whisper large-v3 • Hindi / English",
                "Multilingual transcription with Hindi and English word alignment. Review recognized words and timing.",
                "WhisperX-Fast", 16, paths);
            RefreshModelProgress();
        }

        private void AddAiModelCard(string key, string title, string description, string folderName,
                                    int top, Dictionary<string, string> paths)
        {
            Panel card = MakeCard(new Point(18, top), new Size(Math.Max(560, _bodyPanel.ClientSize.Width - 42), 236));
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Label heading = MakeLabel(title, new Point(18, 14), 12F, FontStyle.Bold, Color.White);
            Label detail = MakeLabel(description, new Point(18, 43), 9.5F, FontStyle.Regular,
                                     Color.LightGray, new Size(card.Width - 36, 36));
            detail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            string saved = paths.ContainsKey(key) ? paths[key] : "";
            string marker = string.IsNullOrEmpty(saved) ? "" : Path.Combine(saved, folderName, "setup.ok");
            Label status = MakeLabel(File.Exists(marker) ? "Installed · " + File.ReadAllText(marker).Trim()
                : "Not installed · files are downloaded only when you click Setup",
                new Point(18, 74), 9F, FontStyle.Regular, Color.FromArgb(165, 210, 255),
                new Size(card.Width - 36, 26));
            status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            TextBox pathBox = new TextBox();
            pathBox.Location = new Point(18, 106);
            pathBox.Size = new Size(card.Width - 250, 28);
            pathBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            pathBox.Text = saved;
            Button browse = MakeButton("📁 Select Download Path...", new Point(card.Width - 222, 104),
                                       new Size(204, 30), Color.FromArgb(52, 62, 92));
            browse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            browse.Click += delegate(object sender, EventArgs args)
            {
                using (FolderBrowserDialog dialog = new FolderBrowserDialog())
                {
                    if (Directory.Exists(pathBox.Text)) dialog.SelectedPath = pathBox.Text;
                    if (dialog.ShowDialog() == DialogResult.OK)
                    {
                        pathBox.Text = dialog.SelectedPath;
                        SaveAiModelPath(key, dialog.SelectedPath);
                    }
                }
            };
            Button download = MakeButton("⬇ Download & Setup Model", new Point(18, 146),
                                         new Size(270, 36), Color.FromArgb(110, 72, 245));
            ProgressBar progress = new ProgressBar();
            progress.Location = new Point(18, 190);
            progress.Size = new Size(card.Width - 36, 17);
            progress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            progress.Minimum = 0;
            progress.Maximum = 100;
            Label percentage = MakeLabel("Download not started", new Point(18, 211), 8.5F,
                FontStyle.Regular, Color.FromArgb(165, 210, 255),
                new Size(card.Width - 36, 20));
            percentage.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _modelBars[key] = progress;
            _modelProgressLabels[key] = percentage;
            download.Click += delegate(object sender, EventArgs args)
            {
                if (string.IsNullOrWhiteSpace(pathBox.Text))
                {
                    browse.PerformClick();
                    if (string.IsNullOrWhiteSpace(pathBox.Text)) return;
                }
                if (!Path.IsPathRooted(pathBox.Text))
                {
                    MessageBox.Show("Select a full C: or R: folder path.", "AI Models");
                    return;
                }
                string selected = Path.GetFullPath(pathBox.Text.Trim());
                SaveAiModelPath(key, selected);
                string oldProgress = Path.Combine(selected, folderName, "progress.json");
                if (File.Exists(oldProgress)) File.Delete(oldProgress);
                download.Enabled = false;
                status.Text = "Setting up in background; this may take several minutes...";
                progress.Style = ProgressBarStyle.Marquee;
                percentage.Text = "Preparing setup...";
                ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    string message;
                    try
                    {
                        string helper = PortableDeployer.ModelSetupPath;
                        if (!File.Exists(helper)) throw new FileNotFoundException("Model setup script is missing.", helper);
                        ProcessStartInfo psi = new ProcessStartInfo("python",
                            "\"" + helper + "\" --mode " + key + " --target \"" + selected + "\"");
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        using (Process process = Process.Start(psi))
                        {
                            process.WaitForExit();
                            if (process.ExitCode != 0)
                                throw new InvalidOperationException("Setup failed. See setup.log in " +
                                    Path.Combine(selected, folderName));
                        }
                        message = "Installed · " + File.ReadAllText(Path.Combine(selected, folderName, "setup.ok")).Trim();
                    }
                    catch (Exception ex) { message = ex.Message; }
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke((MethodInvoker)delegate { if (!status.IsDisposed) status.Text = message;
                            if (!download.IsDisposed) download.Enabled = true; });
                });
            };
            card.Controls.Add(heading);
            card.Controls.Add(detail);
            card.Controls.Add(status);
            card.Controls.Add(pathBox);
            card.Controls.Add(browse);
            card.Controls.Add(download);
            card.Controls.Add(progress);
            card.Controls.Add(percentage);
            _bodyPanel.Controls.Add(card);
        }

        private void RefreshModelProgress()
        {
            if (_currentTab != 3) return;
            Dictionary<string, string> paths = LoadAiModelPaths();
            foreach (string key in new string[] { "fast", "legacy" })
            {
                if (!paths.ContainsKey(key) || !_modelBars.ContainsKey(key)) continue;
                ProgressBar bar = _modelBars[key];
                Label label = _modelProgressLabels[key];
                if (bar.IsDisposed || label.IsDisposed) continue;
                string folder = Path.Combine(paths[key], key == "fast" ? "WhisperX-Fast" : "Whisper-Medium");
                string file = Path.Combine(folder, "progress.json");
                if (!File.Exists(file)) continue;
                try
                {
                    Dictionary<string, object> data = new JavaScriptSerializer()
                        .Deserialize<Dictionary<string, object>>(File.ReadAllText(file, Encoding.UTF8));
                    string stage = Convert.ToString(data["stage"]);
                    long received = Convert.ToInt64(data["received"]);
                    long total = Convert.ToInt64(data["total"]);
                    if (total > 0)
                    {
                        int percent = Math.Max(0, Math.Min(100, (int)Math.Round(received * 100.0 / total)));
                        bar.Style = ProgressBarStyle.Continuous;
                        bar.Value = percent;
                        label.Text = stage + ": " + (received * 100.0 / total).ToString("0.0") +
                            "% (" + (received / 1000000.0).ToString("0.0") + " MB / " +
                            (total / 1000000.0).ToString("0.0") + " MB)";
                    }
                    else
                    {
                        bar.Style = stage.StartsWith("Failed") ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
                        if (stage.StartsWith("Failed")) bar.Value = 0;
                        label.Text = stage;
                    }
                }
                catch { /* A writer may be replacing the status file. Next tick retries. */ }
            }
        }

        private async void RefreshPipelineLive()
        {
            if (_pipelineRefreshBusy || IsDisposed) return;
            _pipelineRefreshBusy = true;
            try
            {
                string raw = await System.Threading.Tasks.Task.Run(() => HubServer.HttpGet(HubServer.BaseUrl + "/status"));
                if (IsDisposed) return;
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> data = ser.Deserialize<Dictionary<string, object>>(raw);

                bool bridgeUp = (data != null && data.ContainsKey("ok") && Convert.ToBoolean(data["ok"]));
                bool extUp = (bridgeUp && data.ContainsKey("extensionConnected") && Convert.ToBoolean(data["extensionConnected"]));
                bool polling = (extUp && data.ContainsKey("extensionPolling") && Convert.ToBoolean(data["extensionPolling"]));
                bool flowUp = (extUp && data.ContainsKey("flowTab") && Convert.ToBoolean(data["flowTab"]));
                string extVer = (data != null && data.ContainsKey("extensionVersion")) ? Convert.ToString(data["extensionVersion"]) : "2.7.4";
                string browsers = (data != null && data.ContainsKey("browser")) ? Convert.ToString(data["browser"]) : "Waiting...";
                string agents = (data != null && data.ContainsKey("agents")) ? Convert.ToString(data["agents"]) : "None live";
                int activeJobs = (data != null && data.ContainsKey("activeJobs")) ? Convert.ToInt32(data["activeJobs"]) : 0;

                // Box 1: Show ALL connected AI Agents dynamically
                SetNode(0, agents != "None live", agents == "None live" ? "⚪ None live" : "🟢 Live:\n" + agents);
                // Box 2: Local Hub
                SetNode(1, bridgeUp, bridgeUp ? "🟢 Port 17841\n0ms Push Ready" : "🔴 Stopped");
                // Box 3: Show exact connected Browser name (Brave / Chrome / Edge / Opera)
                SetNode(2, extUp, extUp ? ("🟢 Live:\n" + browsers) : "🟡 Waiting Browser");
                // Box 4: Show exact Extension name & version
                SetNode(3, extUp, extUp ? ("🟢 RAVIX Flow\nv" + extVer) : "🔴 Disconnected");
                // Box 5: Google Flow Tab
                SetNode(4, flowUp, flowUp ? "🟢 Flow Ready\nTab Open" : "🔴 Tab Closed");

                if (!string.IsNullOrEmpty(_lastTestRunId) && _testResultLbl != null)
                {
                    string runId = _lastTestRunId;
                    string jRaw = await System.Threading.Tasks.Task.Run(() => HubServer.HttpGet(HubServer.BaseUrl + "/job_status?run_id=" + Uri.EscapeDataString(runId)));
                    if (IsDisposed || _testResultLbl == null || _testResultLbl.IsDisposed || _lastTestRunId != runId) return;
                    Dictionary<string, object> jData = ser.Deserialize<Dictionary<string, object>>(jRaw);
                    if (jData != null && jData.ContainsKey("status"))
                    {
                        string st = Convert.ToString(jData["status"]);
                        string msg = jData.ContainsKey("message") ? Convert.ToString(jData["message"]) : "";
                        _testResultLbl.Text = "Run " + _lastTestRunId.Substring(0, 8) + " · Status: " + st.ToUpperInvariant() + "\n" + msg;
                    }
                }

                if (!bridgeUp)
                {
                    _diagnosticBanner.Text = "⚠️ Stage 2 Stopped: Local Hub Port 17841 is offline.";
                    _diagnosticActionBtn.Text = "⚡ Start Hub Server";
                }
                else if (!extUp)
                {
                    _diagnosticBanner.Text = "⚠️ Stage 3/4 Waiting: Reload extension in browser or click Launch Ready Browser.";
                    _diagnosticActionBtn.Text = "🚀 Launch Ready Browser";
                }
                else if (data.ContainsKey("extensionWorkerBusy") && Convert.ToBoolean(data["extensionWorkerBusy"]))
                {
                    _diagnosticBanner.Text = "⏳ Flow worker is busy with an active job. Check the run receipt before retrying.";
                    _diagnosticActionBtn.Text = "🧪 Test Studio";
                }
                else if (!polling)
                {
                    _diagnosticBanner.Text = "⚠️ Extension heartbeat is live, but its job poller stopped. Reload the browser extension.";
                    _diagnosticActionBtn.Text = "🚀 Launch Ready Browser";
                }
                else if (!flowUp)
                {
                    _diagnosticBanner.Text = "⚠️ Stage 5 Waiting: Extension is Live in " + browsers + ", but Google Flow tab is closed.";
                    _diagnosticActionBtn.Text = "🌐 Open Google Flow";
                }
                else
                {
                    _diagnosticBanner.Text = "✅ ALL 5 STAGES LIVE! Agents (" + agents + ") ➔ Hub ➔ " + browsers + " (RAVIX Flow) synced at 0ms.";
                    _diagnosticActionBtn.Text = "🧪 Test Studio";
                }

                if (_footerStatus != null)
                {
                    _footerStatus.Text = "v" + VersionManager.CurrentVersion + " | Synced: " + DateTime.Now.ToString("HH:mm:ss") + "  |  Agents: " + agents + "  |  Browser: " + browsers + "  |  Active Queue: " + activeJobs;
                }
            }
            catch { }
            finally { _pipelineRefreshBusy = false; }
        }

        private void SetNode(int idx, bool ok, string text)
        {
            if (_nodeStatus[idx] == null) return;
            _nodeStatus[idx].Text = text;
            _nodeStatus[idx].ForeColor = ok ? Color.FromArgb(75, 235, 145) : Color.FromArgb(255, 105, 105);
            _nodeCards[idx].BackColor = ok ? Color.FromArgb(20, 36, 32) : Color.FromArgb(42, 22, 28);
        }

        private void RunSmartFix()
        {
            string txt = _diagnosticActionBtn.Text;
            if (txt.Contains("Start")) HubServer.StartBackgroundServer();
            else if (txt.Contains("Launch")) LaunchReadyBrowser();
            else if (txt.Contains("Flow")) Process.Start("https://labs.google/fx/tools/flow");
            else if (txt.Contains("Test")) NavigateTo(2, true);
            RefreshPipelineLive();
        }

        private void LaunchReadyBrowser()
        {
            PatchBundledExtensionSilent();
            int idx = (_browserCombo != null) ? _browserCombo.SelectedIndex : 0;
            string exe = FindBrowserExe(idx);
            if (string.IsNullOrEmpty(exe))
            {
                Process.Start("https://labs.google/fx/tools/flow");
                return;
            }
            string args = "--load-extension=\"" + GetExtensionDir() + "\" \"https://labs.google/fx/tools/flow\"";
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.Arguments = args;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        private string FindBrowserExe(int idx)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates;
            if (idx == 0)
            {
                candidates = new string[] {
                    @"C:\Program Files\BraveSoftware\Brave-Browser\Application\brave.exe",
                    Path.Combine(localApp, @"BraveSoftware\Brave-Browser\Application\brave.exe")
                };
            }
            else if (idx == 1)
            {
                candidates = new string[] {
                    @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                    Path.Combine(localApp, @"Google\Chrome\Application\chrome.exe")
                };
            }
            else if (idx == 2)
            {
                candidates = new string[] {
                    @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                    @"C:\Program Files\Microsoft\Edge\Application\msedge.exe"
                };
            }
            else
            {
                candidates = new string[] {
                    Path.Combine(localApp, @"Programs\Opera\opera.exe"),
                    Path.Combine(localApp, @"Programs\Opera GX\opera.exe"),
                    Path.Combine(progFiles, @"Opera\opera.exe")
                };
            }

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return null;
        }

        private void AutoConnectSpecificAgent(string agentName)
        {
            try
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string escapedHost = GetHostExePath().Replace("\\", "\\\\");

                if (agentName == "Codex")
                {
                    string codexDir = Path.Combine(userProfile, ".codex");
                    Directory.CreateDirectory(codexDir);
                    string codexCfg = Path.Combine(codexDir, "config.toml");
                    string existing = File.Exists(codexCfg) ? File.ReadAllText(codexCfg) : "";
                    if (!existing.Contains("flow_connector_agent"))
                    {
                        string block = "\r\n[mcp_servers.flow_connector_agent]\r\ncommand = \"" + escapedHost + "\"\r\nargs = [\"--mcp-host\", \"Codex\"]\r\n";
                        File.AppendAllText(codexCfg, block, Encoding.UTF8);
                    }
                    MessageBox.Show("Codex connected (~/.codex/config.toml)!\nBox 1 now shows Codex as Live.", "Codex Connected");
                }
                else if (agentName == "Antigravity")
                {
                    string[] agDirs = new string[] {
                        Path.Combine(userProfile, @".gemini\antigravity"),
                        Path.Combine(userProfile, ".antigravity"),
                        Path.Combine(userProfile, ".cursor")
                    };
                    string jsonBlock = "{\r\n  \"mcpServers\": {\r\n    \"flow_connector_agent\": {\r\n      \"command\": \"" + escapedHost + "\",\r\n      \"args\": [\"--mcp-host\", \"Antigravity\"]\r\n    }\r\n  }\r\n}";
                    for (int i = 0; i < agDirs.Length; i++)
                    {
                        Directory.CreateDirectory(agDirs[i]);
                        string cfgFile = Path.Combine(agDirs[i], "mcp_config.json");
                        if (!File.Exists(cfgFile)) File.WriteAllText(cfgFile, jsonBlock, Encoding.UTF8);
                    }
                    MessageBox.Show("Antigravity MCP connected!\nBox 1 now shows Antigravity as Live.", "Antigravity Connected");
                }
                else if (agentName == "Claude")
                {
                    string claudeDir = Path.Combine(appData, "Claude");
                    Directory.CreateDirectory(claudeDir);
                    string claudeCfg = Path.Combine(claudeDir, "claude_desktop_config.json");
                    string jsonBlock = "{\r\n  \"mcpServers\": {\r\n    \"flow_connector_agent\": {\r\n      \"command\": \"" + escapedHost + "\",\r\n      \"args\": [\"--mcp-host\", \"Claude\"]\r\n    }\r\n  }\r\n}";
                    if (!File.Exists(claudeCfg)) File.WriteAllText(claudeCfg, jsonBlock, Encoding.UTF8);
                    MessageBox.Show("Claude connected!\nBox 1 now shows Claude as Live.", "Claude Connected");
                }
                RefreshPipelineLive();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error connecting " + agentName + ": " + ex.Message, "Error");
            }
        }

        private void CopyUniversalPrompt()
        {
            string prompt = "Configure the MCP server `flow_connector_agent` in my local MCP settings without removing any existing MCP servers. Use command: `" + GetHostExePath() + "` with args: `[\"--mcp-host\"]`. It provides RAVIX Flow generation and RAVIX Studio Premiere timeline tools via http://127.0.0.1:17841. When I say 'Premiere Pro mein same to same edit mode timeline par set karo', call `premiere_same_edit_timeline` with mode `guide`, create its manifest from the finished video and source assets, then call `plan` and `apply`. Inspect nested results. The workflow lives in the canonical application's PremiereTimelineWorkflow folder.";
            Clipboard.SetText(prompt);
            MessageBox.Show("Universal Setup Prompt copied!\nPaste it into Codex, Antigravity, or Claude.", "Copied");
        }

        private void ResetActiveQueue()
        {
            try
            {
                string response = HubServer.HttpPost(HubServer.BaseUrl + "/queue/reset", "{}");
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> result = serializer.Deserialize<Dictionary<string, object>>(response);
                if (result == null || !result.ContainsKey("ok") || !Convert.ToBoolean(result["ok"]))
                    throw new InvalidOperationException(result != null && result.ContainsKey("error") ? Convert.ToString(result["error"]) : response);
                int count = Convert.ToInt32(result["cancelled"]);
                _lastTestRunId = "";
                if (_testResultLbl != null) _testResultLbl.Text = "Queue reset: " + count + " pending/running Hub job(s) cancelled.";
                RefreshPipelineLive();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Queue reset failed: " + ex.Message, "RAVIX");
            }
        }

        private void SendTestPrompt(string mode)
        {
            string promptText = (_testPromptBox != null) ? _testPromptBox.Text : "Test image";
            string sceneId = (_testSceneIdBox != null && !string.IsNullOrEmpty(_testSceneIdBox.Text)) ? _testSceneIdBox.Text : "scene_01";
            string mediaType = (_testMediaCombo != null && _testMediaCombo.SelectedItem != null) ? _testMediaCombo.SelectedItem.ToString() : "image";
            string ratio = (_testRatioCombo != null && _testRatioCombo.SelectedItem != null) ? _testRatioCombo.SelectedItem.ToString() : "1:1";

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["mode"] = mode;
            payload["media_type"] = mediaType;
            payload["aspect_ratio"] = ratio;
            payload["scene_id"] = sceneId;
            payload["project_name"] = "Test_Studio";
            payload["prompt"] = promptText;
            payload["prompts"] = new string[] { promptText };

            JavaScriptSerializer ser = new JavaScriptSerializer();
            string resp = HubServer.HttpPost(HubServer.BaseUrl + "/enqueue", ser.Serialize(payload));
            try
            {
                Dictionary<string, object> rData = ser.Deserialize<Dictionary<string, object>>(resp);
                if (rData != null && rData.ContainsKey("run_id"))
                    _lastTestRunId = Convert.ToString(rData["run_id"]);
            }
            catch { }

            if (_testResultLbl != null)
                _testResultLbl.Text = "Dispatched (0ms Push) ➔ " + mode.ToUpperInvariant() + " MODE (" + mediaType + " " + ratio + "):\n" + resp;

            RefreshPipelineLive();
        }

        // Injects 0ms Long-Poll Executor + Browser Name Detector + Auto-Enter Flow Project + Auto-Downloader into Extension
        private void PatchBundledExtensionSilent()
        {
            try
            {
                string bgPath = Path.Combine(GetExtensionDir(), @"assets\flow-agent-background.js");
                if (File.Exists(bgPath))
                {
                    string content = File.ReadAllText(bgPath, Encoding.UTF8);
                    if (!content.Contains("FLOW_HUB_ZERO_LATENCY_V3"))
                    {
                        string patch = "\r\n// FLOW_HUB_ZERO_LATENCY_V3\r\n" +
                            "async function detectBrowserBrand() {\r\n" +
                            "  try {\r\n" +
                            "    if (navigator.brave && await navigator.brave.isBrave()) return 'Brave';\r\n" +
                            "    const ua = navigator.userAgent || '';\r\n" +
                            "    if (ua.includes('OPR/') || ua.includes('Opera')) return 'Opera';\r\n" +
                            "    if (ua.includes('Edg/')) return 'Edge';\r\n" +
                            "    return 'Chrome';\r\n" +
                            "  } catch (e) { return 'Brave'; }\r\n" +
                            "}\r\n" +
                            "async function executeFlowJobInTab(job) {\r\n" +
                            "  try {\r\n" +
                            "    let tabs = await chrome.tabs.query({});\r\n" +
                            "    let flowTab = tabs.find(t => (t.url || '').includes('labs.google/fx') || (t.url || '').includes('flow.google.com') || (t.url || '').includes('/flow'));\r\n" +
                            "    if (!flowTab) {\r\n" +
                            "      flowTab = await chrome.tabs.create({ url: 'https://labs.google/fx/tools/flow', active: true });\r\n" +
                            "      await new Promise(r => setTimeout(r, 5000));\r\n" +
                            "    }\r\n" +
                            "    await chrome.scripting.executeScript({\r\n" +
                            "      target: { tabId: flowTab.id },\r\n" +
                            "      func: async (jobData) => {\r\n" +
                            "        const sleep = ms => new Promise(r => setTimeout(r, ms));\r\n" +
                            "        // 1. If on landing page (+ New project), click it automatically\r\n" +
                            "        const newProjBtn = Array.from(document.querySelectorAll('button, a, div[role=\"button\"]')).find(el => /new project/i.test(el.textContent || ''));\r\n" +
                            "        if (newProjBtn && !document.querySelector('textarea, [contenteditable=\"true\"]')) {\r\n" +
                            "          newProjBtn.click();\r\n" +
                            "          await sleep(3500);\r\n" +
                            "        }\r\n" +
                            "        // 2. Find prompt input\r\n" +
                            "        let input = document.querySelector('textarea') || document.querySelector('[contenteditable=\"true\"]');\r\n" +
                            "        if (!input) { await sleep(2000); input = document.querySelector('textarea') || document.querySelector('[contenteditable=\"true\"]'); }\r\n" +
                            "        if (!input) return;\r\n" +
                            "        const promptText = (jobData.prompts && jobData.prompts[0]) ? jobData.prompts[0] : (jobData.prompt || '');\r\n" +
                            "        input.focus();\r\n" +
                            "        if (input.tagName === 'TEXTAREA' || input.tagName === 'INPUT') {\r\n" +
                            "          const setter = Object.getOwnPropertyDescriptor(window.HTMLTextAreaElement.prototype, 'value')?.set;\r\n" +
                            "          if (setter) setter.call(input, promptText); else input.value = promptText;\r\n" +
                            "        } else {\r\n" +
                            "          input.textContent = promptText;\r\n" +
                            "        }\r\n" +
                            "        input.dispatchEvent(new InputEvent('input', { bubbles: true, data: promptText }));\r\n" +
                            "        input.dispatchEvent(new Event('change', { bubbles: true }));\r\n" +
                            "        await sleep(400);\r\n" +
                            "        // 3. Click submit arrow or press Enter\r\n" +
                            "        const sendBtn = Array.from(document.querySelectorAll('button')).find(b => b.getAttribute('aria-label')?.toLowerCase().includes('send') || b.getAttribute('aria-label')?.toLowerCase().includes('generate') || (b.textContent || '').trim() === 'arrow_forward' || (b.textContent || '').trim() === '→');\r\n" +
                            "        if (sendBtn && !sendBtn.disabled) sendBtn.click();\r\n" +
                            "        else input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true }));\r\n" +
                            "      },\r\n" +
                            "      args: [job]\r\n" +
                            "    });\r\n" +
                            "  } catch (err) {}\r\n" +
                            "}\r\n" +
                            "let hubLoopRunning = false;\r\n" +
                            "async function zeroLatencyHubLoop() {\r\n" +
                            "  if (hubLoopRunning) return;\r\n" +
                            "  hubLoopRunning = true;\r\n" +
                            "  while (true) {\r\n" +
                            "    try {\r\n" +
                            "      const tabs = await chrome.tabs.query({});\r\n" +
                            "      const hasFlow = tabs.some(t => (t.url || '').includes('labs.google/fx') || (t.url || '').includes('flow.google.com') || (t.url || '').includes('/flow'));\r\n" +
                            "      const manifest = chrome.runtime.getManifest();\r\n" +
                            "      const bName = await detectBrowserBrand();\r\n" +
                            "      const res = await fetch('http://127.0.0.1:17841/poll?wait=1', {\r\n" +
                            "        method: 'POST',\r\n" +
                            "        headers: { 'Content-Type': 'application/json' },\r\n" +
                            "        body: JSON.stringify({ version: manifest.version, browser: bName, flowTab: hasFlow, loggedIn: hasFlow })\r\n" +
                            "      });\r\n" +
                            "      const data = await res.json();\r\n" +
                            "      if (data && data.job && data.job.runId) {\r\n" +
                            "        await executeFlowJobInTab(data.job);\r\n" +
                            "      }\r\n" +
                            "    } catch (e) {\r\n" +
                            "      await new Promise(r => setTimeout(r, 2000));\r\n" +
                            "    }\r\n" +
                            "  }\r\n" +
                            "}\r\n" +
                            "chrome.alarms.create('flowHubKeepAliveV3', { periodInMinutes: 0.25 });\r\n" +
                            "chrome.alarms.onAlarm.addListener(a => { if (a.name === 'flowHubKeepAliveV3') zeroLatencyHubLoop(); });\r\n" +
                            "zeroLatencyHubLoop();\r\n";
                        File.AppendAllText(bgPath, patch, Encoding.UTF8);
                    }
                }
            }
            catch { }
        }

        private Panel MakeCard(Point loc, Size sz)
        {
            Panel p = new Panel();
            p.Location = loc;
            p.Size = sz;
            p.BackColor = Color.FromArgb(25, 29, 44);
            return p;
        }

        private Label MakeLabel(string text, Point loc, float fontSize, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = loc;
            l.Font = new Font("Segoe UI", fontSize, style);
            l.ForeColor = color;
            l.AutoSize = true;
            return l;
        }

        private Label MakeLabel(string text, Point loc, float fontSize, FontStyle style, Color color, Size fixedSize)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = loc;
            l.Font = new Font("Segoe UI", fontSize, style);
            l.ForeColor = color;
            l.Size = fixedSize;
            return l;
        }

        private Button MakeButton(string text, Point loc, Size sz, Color bg)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }

    [ComVisible(true)]
    public class RavixDashboardBridge
    {
        private readonly MainForm _form;
        private static DateTime _mediaCountAt = DateTime.MinValue;
        private static int _image24h, _video24h;
        public RavixDashboardBridge(MainForm form) { _form = form; }

        private static void AddMatrixFile(List<Dictionary<string, object>> list, string category, string name, string path, bool folder, string repairAction)
        {
            bool ready = folder ? Directory.Exists(path) : File.Exists(path);
            list.Add(new Dictionary<string, object> { { "category", category }, { "name", name }, { "path", path },
                { "ready", ready }, { "action", repairAction ?? "" },
                { "help", ready ? "Installed and verified." : (string.IsNullOrEmpty(repairAction)
                    ? "Missing. Restore this file from the RAVIX installation package, then refresh checks."
                    : "Missing. Use the repair button, then refresh checks.") } });
        }

        private static Dictionary<string, object> ReadHub(string endpoint)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(HubServer.BaseUrl + endpoint);
            req.Timeout = 3000;
            req.ReadWriteTimeout = 3000;
                req.ConnectionGroupName="ravix-dashboard-status";
                req.ServicePoint.ConnectionLimit=16;
            req.Proxy = null;
            using (HttpWebResponse response = (HttpWebResponse)req.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
        }

        private static void CountRecentMedia()
        {
            if ((DateTime.UtcNow - _mediaCountAt).TotalSeconds < 30) return;
            int images = 0, videos = 0;
            try
            {
                if (Directory.Exists(HubServer.SaveFolder))
                    foreach (string file in Directory.EnumerateFiles(HubServer.SaveFolder, "*", SearchOption.AllDirectories))
                    {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp" && ext != ".mp4") continue;
                        if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddHours(-24)) continue;
                        if (Path.GetFileName(file).StartsWith("final_preview", StringComparison.OrdinalIgnoreCase)) continue;
                        if (ext == ".mp4") videos++; else images++;
                    }
            }
            catch { }
            _image24h = images; _video24h = videos; _mediaCountAt = DateTime.UtcNow;
        }

        public void WinAction(string command)
        {
            if (command == "min") _form.WindowState = FormWindowState.Minimized;
            else if (command == "max") _form.WindowState = _form.WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal : FormWindowState.Maximized;
            else if (command == "close") _form.Close();
        }

        public void OpenModule(string key) { _form.OpenDashboardModule(key); }

        public void OpenFolder(string unused)
        {
            string folder = HubServer.SaveFolder;
            Directory.CreateDirectory(folder);
            Process.Start("explorer.exe", "\"" + folder + "\"");
        }

        public void SetProject(string project)
        {
            if (string.IsNullOrEmpty(project) || !System.Text.RegularExpressions.Regex.IsMatch(project, @"^[A-Za-z0-9_-]{1,64}$")) return;
            Directory.CreateDirectory(Path.Combine(HubServer.SaveFolder, project));
        }

        public void SetLanguage(string language) { /* Dashboard labels follow the supplied design. */ }
        public string SyncNow(string unused) { return _form.ExecuteDashboardSync(); }

        private static DateTime _lastHubSuccess=DateTime.MinValue;
        public string GetDashboardState(string unused)
        {
            Dictionary<string, object> status = new Dictionary<string, object>();
            bool hub = false, browser = false, extension = false, flow = false;
            string agents = "";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:17841/status");
                req.Timeout = 3000;
                req.ReadWriteTimeout = 3000;
                req.ConnectionGroupName="ravix-dashboard-status";
                req.ServicePoint.ConnectionLimit=16;
                req.Proxy = null;
                using (HttpWebResponse response = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    Dictionary<string, object> live = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
                    hub = response.StatusCode == HttpStatusCode.OK;
                    if(hub)_lastHubSuccess=DateTime.UtcNow;
                    browser = live.ContainsKey("browser") && Convert.ToString(live["browser"]) != "None" && Convert.ToString(live["browser"]) != "";
                    extension = live.ContainsKey("extensionConnected") && Convert.ToBoolean(live["extensionConnected"]);
                    flow = live.ContainsKey("flowTab") && Convert.ToBoolean(live["flowTab"]);
                    agents = live.ContainsKey("agents") ? Convert.ToString(live["agents"]) : "";
                }
            }
            catch { }
            DriveInfo drive = new DriveInfo(Path.GetPathRoot(HubServer.SaveFolder));
            if (drive.IsReady && drive.TotalSize > 0)
            {
                long freeGb = drive.AvailableFreeSpace / 1073741824L;
                long totalGb = drive.TotalSize / 1073741824L;
                status["diskFreeText"] = freeGb + " GB free of " + totalGb + " GB";
                status["diskFreePct"] = (int)Math.Round((double)drive.AvailableFreeSpace / drive.TotalSize * 100);
            }
            string speechRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Google-Speech-Generation", "RAVIX-Speech-Assistant");
            status["speechBridgeOnline"] = false;
            try {
                HttpWebRequest speechReq = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:17842/handshake");
                speechReq.Proxy = null; speechReq.Timeout = 1200; speechReq.ReadWriteTimeout = 1200;
                using (var speechResponse = (HttpWebResponse)speechReq.GetResponse())
                using (var speechReader = new StreamReader(speechResponse.GetResponseStream())) {
                    var serializer = new JavaScriptSerializer { MaxJsonLength = 67108864 };
                    var speech = serializer.Deserialize<Dictionary<string, object>>(speechReader.ReadToEnd());
                    status["speechBridgeOnline"] = speech != null && speech.ContainsKey("ok") && Object.Equals(speech["ok"], true) && speech.ContainsKey("bridge") && Convert.ToString(speech["bridge"]) == "RAVIX-Speech-Bridge";
                    if (speech != null && speech.ContainsKey("client")) {
                        var client = speech["client"] as Dictionary<string, object>;
                        if (client != null) status["speechClient"] = new Dictionary<string, object> {
                            { "last_seen", client.ContainsKey("last_seen") ? client["last_seen"] : 0 },
                            { "url", client.ContainsKey("url") ? client["url"] : "" }
                        };
                    }
                }
            } catch { }
            status["speechFilesInstalled"] = File.Exists(Path.Combine(speechRoot, "manifest.json")) && File.Exists(Path.Combine(speechRoot, "bridge", "server.py"));
            status["speechCliInstalled"] = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SpeechControl", "speech-control.cjs"));
            status["hubOnline"] = hub;
            status["hubStatusKnown"] = hub;
            status["hubLastSuccess"] = _lastHubSuccess==DateTime.MinValue ? "" : _lastHubSuccess.ToString("o");
            status["browserOnline"] = browser;
            status["extensionOnline"] = extension;
            status["flowTabOpen"] = flow;
            status["agentsOnline"] = string.IsNullOrEmpty(agents) || agents == "None" ? "● No agent connected" : "● " + agents;
            status["allStagesOnline"] = hub && browser && extension && flow && !string.IsNullOrEmpty(agents) && agents != "None";
            status["outputFolder"] = HubServer.SaveFolder;
            bool premiereRunning = PremiereEngine.IsPremiereProcessRunning();
            bool premierePlugin = PremiereEngine.IsCepInstalled();
            bool panelLive = false;
            try { Dictionary<string, object> p = ReadHub("/premiere_ui_status"); panelLive = p.ContainsKey("panelLive") && Convert.ToBoolean(p["panelLive"]); } catch { }
            status["premiereRunning"] = premiereRunning;
            status["premiereInstalled"] = premierePlugin;
            status["premierePanelLive"] = panelLive;
            status["premierePath"] = PremiereEngine.PremiereExePath;
            status["premierePluginPath"] = PremiereEngine.CepExtensionDir;
            List<Dictionary<string, object>> models = new List<Dictionary<string, object>>();
            foreach (ModelComponentItem item in AiEngineManager.Catalog)
                models.Add(new Dictionary<string, object> { { "id", item.Id }, { "name", item.Title }, { "category", item.Category },
                    { "required", item.IsMandatory }, { "ready", AiEngineManager.IsItemLive(item) }, { "description", item.Description },
                    { "path", item.CustomPath }, { "guide", item.FixGuideSteps }, { "downloadable", !string.IsNullOrEmpty(item.DirectUrl) },
                    { "percent", item.DashboardPercent }, { "progressMeasured", item.DashboardMeasured }, { "receivedBytes", item.DashboardReceivedBytes }, { "totalBytes", item.DashboardTotalBytes }, { "busy", item.DashboardBusy }, { "progress", item.DashboardStatus }, { "update", AiEngineManager.UpdateStatus(item.Id) } });
            Dictionary<string,object> tess = new Dictionary<string,object>();
            try { tess = ReadHub("/tesseract"); } catch { tess["message"]="Tesseract hub route unavailable; restart RAVIX after update."; }
            status["tesseract"] = tess;
            status["hyperframes"] = RavixHyperFrames.Status();
            bool ti=tess.ContainsKey("installed") && Convert.ToBoolean(tess["installed"]);
            var tv=tess.ContainsKey("verification") ? tess["verification"] as Dictionary<string,object> : null;
            ti=ti && tv!=null && tv.ContainsKey("ok") && Convert.ToBoolean(tv["ok"]);
            bool tb=tess.ContainsKey("busy") && Convert.ToBoolean(tess["busy"]);
            models.Add(new Dictionary<string,object> { {"id","tesseract_engine"},{"name","Tesseract 0.4.0 editing engine"},{"category","Local render engine"},{"required",false},{"ready",ti},{"path",RavixTesseract.Root},{"downloadable",true},{"busy",tb},{"percent",0},{"progress",tess.ContainsKey("message")?tess["message"]:"Not checked"},{"guide","Official Windows runtime, SHA-256 checked. No extra AI model required. See Tesseract tab for render verification."} });
            models.Add(new Dictionary<string,object>{{"id","auto_editor"},{"name","Auto-Editor Silence Cleaner"},{"category","Local audio tool"},{"required",false},{"ready",File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AutoEditor","auto-editor.exe"))},{"path",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AutoEditor")},{"downloadable",false},{"busy",false},{"percent",0},{"progress","Installed 31.9.0; check updates in Silence Cleaner tab"},{"guide","Natural/Tight presets and official release check in Silence Cleaner. No AI model required."}});
            models.Add(new Dictionary<string,object>{{"id","metadata_cleaner"},{"name","Metadata Cleaner"},{"category","Local privacy tool"},{"required",false},{"ready",File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MetadataCleaner","control.py"))},{"path",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MetadataCleaner")},{"downloadable",false},{"busy",false},{"percent",0},{"progress","Local tool installed; see Metadata Cleaner tab"},{"guide","Inspect or remove supported EXIF, XMP and C2PA metadata from a copy. Invisible pixel watermarks are not verified."}});
            models.Add(new Dictionary<string,object>{{"id","video_bitrate"},{"name","Video Bitrate Export"},{"category","Local video tool"},{"required",false},{"ready",File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VideoBitrate","control.py"))},{"path",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VideoBitrate")},{"downloadable",false},{"busy",false},{"percent",0},{"progress","FFmpeg two-pass video export"},{"guide","Select target bitrate in Mbps; re-encoding cannot restore lost detail."}});
            status["models"] = models;
            status["modelRepairMessage"] = AiEngineManager.DashboardRepairMessage;
            List<Dictionary<string, object>> matrix = new List<Dictionary<string, object>>();
            string app = AppDomain.CurrentDomain.BaseDirectory;
            string vox = AiEngineManager.VoxDocRoot;
            AddMatrixFile(matrix, "App", "RAVIX application", Path.Combine(app, "RAVIX.exe"), false, "");
            AddMatrixFile(matrix, "App", "WebView2 renderer", Path.Combine(app, "Microsoft.Web.WebView2.Core.dll"), false, "");
            AddMatrixFile(matrix, "App", "AI models folder", AiEngineManager.GlobalModelsRoot, true, "");
            AddMatrixFile(matrix, "HyperFrames", "CLI", RavixHyperFrames.Cli, false, "hyperframes-install");
            AddMatrixFile(matrix, "HyperFrames", "Headless browser", RavixHyperFrames.Browser, false, "hyperframes-install");
            AddMatrixFile(matrix, "RAVIX Flow", "Extension manifest", Path.Combine(app, @"extension\manifest.json"), false, "repair-extension");
            AddMatrixFile(matrix, "RAVIX Flow", "Extension worker", Path.Combine(app, @"extension\service-worker-loader.js"), false, "repair-extension");
            AddMatrixFile(matrix, "Premiere", "Studio plugin manifest", Path.Combine(PremiereEngine.CepExtensionDir, @"CSXS\manifest.xml"), false, "repair-premiere-plugin");
            AddMatrixFile(matrix, "Premiere", "Studio bridge script", Path.Combine(PremiereEngine.CepExtensionDir, @"jsx\host.jsx"), false, "repair-premiere-plugin");
            string[] scripts = { @"visual\align.py", @"visual\cutout.py", @"visual\elements.py", @"visual\render.py", @"visual\premiere_bridge.py", @"audio\mix.py" };
            foreach (string script in scripts) AddMatrixFile(matrix, "Python pipeline", Path.GetFileName(script), Path.Combine(vox, script), false, "");
            foreach (ModelComponentItem item in AiEngineManager.Catalog)
                matrix.Add(new Dictionary<string, object> { { "category", item.Category }, { "name", item.Title }, { "path", item.CustomPath },
                    { "ready", AiEngineManager.IsItemLive(item) }, { "action", string.IsNullOrEmpty(item.DirectUrl) ? "" : "repair-model" },
                    { "id", item.Id }, { "help", item.FixGuideSteps } });
            status["matrixDetails"] = matrix;
            int submitted = 0, completed = 0, running = 0, pending = 0;
            try
            {
                Dictionary<string, object> jobs = ReadHub("/jobs");
                object[] list = jobs.ContainsKey("jobs") ? jobs["jobs"] as object[] : null;
                if (list != null)
                    foreach (object entry in list)
                    {
                        Dictionary<string, object> job = entry as Dictionary<string, object>;
                        if (job == null) continue;
                        int count = 1;
                        object[] prompts = job.ContainsKey("prompts") ? job["prompts"] as object[] : null;
                        if (prompts != null && prompts.Length > 0) count = prompts.Length;
                        object[] files = job.ContainsKey("files") ? job["files"] as object[] : null;
                        int done = Math.Min(count, files == null ? 0 : files.Length);
                        string state = job.ContainsKey("status") ? Convert.ToString(job["status"]).ToLowerInvariant() : "queued";
                        submitted += count; completed += done;
                        if (state == "running" || state == "processing" || state == "generating" || state == "claimed") running += Math.Max(0, count - done);
                        else if (state != "cancelled" && state != "failed" && state != "error") pending += Math.Max(0, count - done);
                    }
            }
            catch { }
            CountRecentMedia();
            status["generation"] = new Dictionary<string, object> { { "submitted", submitted }, { "completed", completed },
                { "running", running }, { "pending", pending }, { "images24h", _image24h }, { "videos24h", _video24h } };
            return new JavaScriptSerializer().Serialize(status);
        }
    }

}
