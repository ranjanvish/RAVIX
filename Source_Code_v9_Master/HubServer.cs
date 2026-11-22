// File: HubServer.cs (v3.0 - Zero-Latency Payment-Gateway Engine + Scene Mapper)

using System;

using System.Collections.Concurrent;

using System.Collections.Generic;

using System.Diagnostics;

using System.IO;

using System.Net;

using System.Text;

using System.Threading;

using System.Web.Script.Serialization;



namespace RAVIX

{

    public class JobRecord

    {

        public string ravix_studio_premiere_hint { get { return "POST to http://127.0.0.1:17841/premiere_instant with filePath and startTimeSec to place on the Premiere timeline"; } }

        public string runId { get; set; }

        public string projectName { get; set; }

        public string sceneId { get; set; }

        public string timecode { get; set; }

        public string mode { get; set; }

        public string status { get; set; }

        public string mediaType { get; set; }

        public string requestedModel { get; set; }

        public string aspectRatio { get; set; }

        public bool aspectRatioExplicit { get; set; }

        public string prompt { get; set; }

        public List<string> prompts { get; set; }

        public List<string> files { get; set; }

        public List<string> skippedScenes { get; set; }

        public string browserPrompt { get; set; }
        public List<string> agentChatMessages { get; set; }

        public string lastAgentReply { get; set; }

        public bool hasError { get; set; }

        public bool agentChatOpen { get; set; }

        public int generatedCardCount { get; set; }

        public int progress { get; set; }

        public int dispatchAttempts { get; set; }

        public string message { get; set; }

        public long createdAt { get; set; }

        public long updatedAt { get; set; }

    }



    public class BulkDownloadRecord

    {

        public string bulkId { get; set; }

        public string projectName { get; set; }

        public string targetFolder { get; set; }

        public string status { get; set; }

        public List<string> sceneNames { get; set; }

        public List<string> prompts { get; set; }

        public List<string> files { get; set; }

        public string error { get; set; }

    }



    public static class HubServer

    {

        public const int Port = 17841;

        public static readonly string BaseUrl = "http://127.0.0.1:17841";

        private static HttpListener _listener;

        private static Thread _serverThread;

        private static volatile bool _running;

        private static readonly object ServerLock = new object();

        private static readonly string HubLog = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAVIX", "hub-recovery.log");



        // Route the imported Premiere catalog through RAVIX's existing panel bridge.
        private static string RunPremiereCatalogAdapter(Dictionary<string, object> request)
        {
            try
            {
                string installRoot = AppDomain.CurrentDomain.BaseDirectory;
                string pointer = Path.Combine(installRoot, "master-source.txt");
                string sourceRoot = File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : installRoot;
                string script = Path.Combine(sourceRoot, "ThirdParty", "PremiereMcpHetpatel", "ravix-adapter.mjs");
                if (!File.Exists(script)) return Json.Serialize(new { ok = false, error = "PREMIERE_ADAPTER_MISSING" });
                var start = new ProcessStartInfo("node", "\"" + script + "\"");
                start.UseShellExecute = false; start.CreateNoWindow = true;
                start.RedirectStandardInput = true; start.RedirectStandardOutput = true;
                start.WorkingDirectory = Path.GetDirectoryName(script);
                using (var child = Process.Start(start))
                {
                    child.StandardInput.WriteLine(Json.Serialize(request)); child.StandardInput.Close();
                    var read = child.StandardOutput.ReadLineAsync();
                    if (!read.Wait(70000)) { try { child.Kill(); } catch {} return Json.Serialize(new { ok = false, error = "ADAPTER_TIMEOUT_OUTCOME_UNKNOWN" }); }
                    string line = read.Result;
                    if (String.IsNullOrWhiteSpace(line)) return Json.Serialize(new { ok = false, error = "ADAPTER_NO_RESULT" });
                    return line;
                }
            }
            catch (Exception ex) { return Json.Serialize(new { ok = false, error = "ADAPTER_FAILED: " + ex.Message }); }
        }

        public static bool IsLocalListenerHealthy()

        {

            lock (ServerLock) return _running && _listener != null && _listener.IsListening && _serverThread != null && _serverThread.IsAlive;

        }



        private static void LogHubFailure(string message)

        {

            try

            {

                Directory.CreateDirectory(Path.GetDirectoryName(HubLog));

                File.AppendAllText(HubLog, DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);

            }

            catch { }

        }



        // Zero-Millisecond Instant Wake Signal (Payment-Gateway Push)

        private static readonly object JobClaimLock = new object();

        private static readonly AutoResetEvent _jobSignal = new AutoResetEvent(false);



        public static DateTime LastExtensionHeartbeat = DateTime.MinValue;

        public static DateTime LastPollHeartbeat = DateTime.MinValue;
        private static volatile bool LastWorkerBusy = false;
        private static string LastWorkerRunId = "";

        public static DateTime LastMcpHeartbeat = DateTime.MinValue;

        public static string ExtensionName = "RAVIX Flow";

        public static string ExtensionVersion = VersionManager.CurrentVersion;

        public static bool FlowTabOpen = false;

        public static bool FlowLoggedIn = false;

        private static readonly string OutputSettingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAVIX", "output-folder.txt");
        public static string SaveFolder { get { return LoadOutputFolder(); } }
        private static string LoadOutputFolder()
        {
            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RAVIX Outputs");
            try { if (File.Exists(OutputSettingsFile)) { string path = File.ReadAllText(OutputSettingsFile).Trim(); if (Path.IsPathRooted(path) && Directory.Exists(path)) return Path.GetFullPath(path); } }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Output folder settings: " + ex.Message); }
            return fallback;
        }
        public static void SetOutputFolder(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new ArgumentException("Choose an absolute folder path.");
            string full = Path.GetFullPath(path);
            if (!Directory.Exists(full)) throw new DirectoryNotFoundException("Selected folder does not exist.");
            string probe = Path.Combine(full, ".ravix-write-test-" + Guid.NewGuid().ToString("N"));
            try { using (FileStream stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { stream.WriteByte(1); } }
            finally { if (File.Exists(probe)) File.Delete(probe); }
            Directory.CreateDirectory(Path.GetDirectoryName(OutputSettingsFile));
            string temp = OutputSettingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temp, full); if (File.Exists(OutputSettingsFile)) File.Replace(temp, OutputSettingsFile, null); else File.Move(temp, OutputSettingsFile); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }



        // Dynamic Multi-Agent & Multi-Browser Tracking

        public static ConcurrentDictionary<string, DateTime> ActiveAgents = new ConcurrentDictionary<string, DateTime>();

        public static ConcurrentDictionary<string, DateTime> ActiveBrowsers = new ConcurrentDictionary<string, DateTime>();

        public static ConcurrentDictionary<string, JobRecord> Jobs = new ConcurrentDictionary<string, JobRecord>();

        public static ConcurrentDictionary<string, BulkDownloadRecord> BulkDownloads = new ConcurrentDictionary<string, BulkDownloadRecord>();

        private static readonly Queue<Dictionary<string, object>> ControlQueue = new Queue<Dictionary<string, object>>();

        private static readonly Dictionary<string, object> SuperActionResults = new Dictionary<string, object>();

        private static DateTime _lastGodEyePullUtc = DateTime.MinValue;

        private static readonly object ControlLock = new object();

        private static readonly ConcurrentDictionary<string, Dictionary<string, object>> AssetActions = new ConcurrentDictionary<string, Dictionary<string, object>>();

        private static List<string> LastAgentChatMessages = new List<string>();

        private static string LastAgentReply = "";

        private static bool LastAgentHasError = false;

        private static int LastGeneratedCardCount = 0;

        private static bool LastAgentChatOpen = false;



        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private static string mcpCatalog = "[]";

        private static StreamWriter McpOutput;



        private static long NowUnixMs()

        {

            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        }



        public static bool IsBridgeOnline()

        {

            try

            {

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(BaseUrl + "/health");

                req.Timeout = 500;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())

                {

                    return resp.StatusCode == HttpStatusCode.OK;

                }

            }

            catch { return false; }

        }



        public static void StartBackgroundServer()

        {

            RavixSuite.Cortex.RavixHttpServer.InitializeCortexEngines();

            lock (ServerLock)

            {

                if (_running && _listener != null && _listener.IsListening && _serverThread != null && _serverThread.IsAlive) return;

                if (IsBridgeOnline()) return;

                try

                {

                    _running = false;

                    if (_listener != null) { try { _listener.Close(); } catch { } }

                    Directory.CreateDirectory(SaveFolder);

                    _listener = new HttpListener();

                    _listener.Prefixes.Add(BaseUrl + "/");

                    _listener.Start();

                    _running = true;

                    _serverThread = new Thread(ListenLoop);

                    _serverThread.IsBackground = true;

                    _serverThread.Name = "RAVIX local hub";

                    _serverThread.Start();

                    LogHubFailure("Local hub listener started");

                }

                catch (Exception ex) { _running = false; LogHubFailure("Local hub start failed: " + ex); }

            }

        }



        public static void StopBackgroundServer()

        {

            _running = false;

            _jobSignal.Set();

            try { if (_listener != null && _listener.IsListening) _listener.Stop(); } catch { }

        }



        public static void DetectConfiguredAgents()

        {

            try

            {

                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);



                string codexCfg = Path.Combine(profile, @".codex\config.toml");

                if (IsRavixAgentConfig(codexCfg))

                    ActiveAgents["Codex"] = DateTime.UtcNow;



                string claudeCfg = Path.Combine(profile, ".claude.json");

                string claudeDesktop = Path.Combine(appData, @"Claude\claude_desktop_config.json");

                if (IsRavixAgentConfig(claudeCfg) || IsRavixAgentConfig(claudeDesktop))

                    ActiveAgents["Claude"] = DateTime.UtcNow;



                string agCfg = Path.Combine(profile, @".gemini\antigravity\mcp_config.json");

                string cursorCfg = Path.Combine(profile, @".cursor\mcp.json");

                if (IsRavixAgentConfig(agCfg) || IsRavixAgentConfig(cursorCfg))

                    ActiveAgents["Antigravity"] = DateTime.UtcNow;

            }

            catch { }

        }



        private static bool IsRavixAgentConfig(string path)

        {

            if (!File.Exists(path)) return false;

            string content = File.ReadAllText(path);

            return content.IndexOf("RAVIX.exe", StringComparison.OrdinalIgnoreCase) >= 0;

        }



        public static string GetLiveAgentsDisplay()

        {

            List<string> names = new List<string>();

            try

            {

                foreach (Process process in Process.GetProcesses())

                {

                    string name = process.ProcessName.ToLowerInvariant();

                    string agent = name.Contains("antigravity") ? "Antigravity" :

                        name.StartsWith("claude") ? "Claude" : name.StartsWith("codex") ? "Codex" : "";

                    if (agent.Length > 0 && !names.Contains(agent)) names.Add(agent);

                    process.Dispose();

                }

            }

            catch { }

            foreach (KeyValuePair<string, DateTime> kv in ActiveAgents)

            {

                if ((kv.Key == "Codex" || kv.Key == "Antigravity" || kv.Key == "Claude") &&

                    (DateTime.UtcNow - kv.Value).TotalSeconds <= 90 && !names.Contains(kv.Key))

                    names.Add(kv.Key);

            }

            if (names.Count == 0) return "None live";

            return string.Join(", ", names.ToArray());

        }



        public static string GetLiveBrowsersDisplay()

        {

            List<string> names = new List<string>();

            foreach (KeyValuePair<string, DateTime> kv in ActiveBrowsers)

            {

                if ((DateTime.UtcNow - kv.Value).TotalSeconds < 40 && !names.Contains(kv.Key))

                    names.Add(kv.Key);

            }

            if (names.Count == 0) return "Waiting...";

            return string.Join(" + ", names.ToArray());

        }



        private static void ListenLoop()

        {

            while (_running && _listener != null && _listener.IsListening)

            {

                try

                {

                    HttpListenerContext ctx = _listener.GetContext();

                    ThreadPool.QueueUserWorkItem(delegate(object s) {

                        try { HandleHttp((HttpListenerContext)s); }

                        catch (Exception ex) {

                            LogHubFailure("HTTP request failed without stopping hub: " + ex);

                            try { ((HttpListenerContext)s).Response.Abort(); } catch { }

                        }

                    }, ctx);

                }

                catch (Exception ex)

                {

                    if (!_running) break;

                    LogHubFailure("Local hub listener stopped: " + ex);

                    _running = false;

                    break;

                }

            }

        }



        private static bool IsCortexPremierePayload(string body)

        {

            if (string.IsNullOrEmpty(body)) return false;

            try

            {

                Dictionary<string, object> payload = Json.Deserialize<Dictionary<string, object>>(body);

                if (payload == null) return false;

                if (payload.ContainsKey("ops")) return true;

                string action = payload.ContainsKey("action") ? Convert.ToString(payload["action"]) : "";

                return new HashSet<string>(StringComparer.OrdinalIgnoreCase) {

                    "overlay_top_track", "append_to_end", "architect_sequence", "set_sequence_ratio",

                    "auto_fit_all_clips", "synthesize_blur_bg", "precision_trim", "close_all_gaps",

                    "audio_auto_duck", "set_audio_gain_db", "insert_sfx", "apply_transition",

                    "color_grade", "razor_cut", "export_frame_png", "add_sequence_marker",

                    "apply_preset", "classify_roles_and_labels", "insert_text_graphic",

                    "mute_broll_audio", "replace_selected_clip", "ripple_delete_clip",

                    "set_clip_duration", "set_clip_speed", "apply_ultra_key", "batch_smart_zoom",

                    "build_ken_burns_montage", "cinematic_reveal", "configure_pip",

                    "create_adjustment_layer", "create_infinite_loop", "enforce_safe_zone",

                    "export_sequence", "freeze_frame_highlight", "hide_jump_cuts",

                    "insert_and_zoom", "master_vocal_chain", "organize_project_bins",

                    "purge_duplicates_and_empty_tracks", "speed_ramp", "split_screen_vertical",

                    "strip_silence_and_close_gaps", "voice_safe_mix"

                }.Contains(action);

            }

            catch { return false; }

        }



        private static void HandleHttp(HttpListenerContext ctx)

        {

            HttpListenerRequest req = ctx.Request;

            HttpListenerResponse res = ctx.Response;

            res.Headers.Add("Access-Control-Allow-Origin", "*");

            res.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");

            res.Headers.Add("Access-Control-Allow-Headers", "Content-Type, X-Agent-Name, X-Browser-Name");

            res.Headers.Add("X-Flow-HUD", FlowHudAndZipBridge.LatestHudLine);



            if (req.HttpMethod == "OPTIONS")

            {

                res.StatusCode = 200;

                res.Close();

                return;

            }



            string path = req.Url.AbsolutePath.ToLowerInvariant();

            // Binary chat uploads must reach the streaming handler before text body decoding.

            if (path == "/agent-chat/upload")

            {

                if (RavixAgentChat.HandleUpload(req, res)) return;

            }

            string body = "";

            if (req.HasEntityBody)

            {

                using (StreamReader sr = new StreamReader(req.InputStream, Encoding.UTF8))

                    body = sr.ReadToEnd();

            }



            try

            {

                if (RavixAgentChat.Handle(req,res,path,body)) return;
                if ((path == "/download_media" || path == "/footages_download") && req.HttpMethod == "POST")
                {
                    var pData = Json.DeserializeObject(body) as Dictionary<string, object> ?? new Dictionary<string, object>();
                    string targetUrl = pData.ContainsKey("url") ? Convert.ToString(pData["url"]) : "";
                    string outDir = pData.ContainsKey("output_dir") ? Convert.ToString(pData["output_dir"]) : SaveFolder;
                    string mediaType = pData.ContainsKey("media_type") ? Convert.ToString(pData["media_type"]) : "auto";
                    if (string.IsNullOrEmpty(targetUrl))
                    {
                        res.StatusCode = 400; WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "error", "Missing 'url' parameter" } });
                        return;
                    }
                    string scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools", "ravix_media_downloader.py");
                    var psi = new ProcessStartInfo("python.exe", "-X utf8 \"" + scriptPath + "\" \"" + targetUrl + "\" \"" + outDir + "\" " + mediaType);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8;
                    using (var p = Process.Start(psi))
                    {
                        string outText = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                        try { WriteJson(res, Json.DeserializeObject(outText)); }
                        catch { WriteJson(res, new Dictionary<string, object> { { "ok", p.ExitCode == 0 }, { "raw", outText } }); }
                        return;
                    }
                }

                if (path.StartsWith("/ravix_", StringComparison.Ordinal) ||

                    path.StartsWith("/cep_", StringComparison.Ordinal) ||

                    path == "/flow_get_job")

                {

                    string cortexJson;

                    if (RavixSuite.Cortex.RavixHttpServer.TryRouteCortexOrBridgeEndpoint(

                        path, req.HttpMethod,

                        RavixSuite.Cortex.RavixHttpServer.ParseUrlQueryString(req.Url.Query),

                        body, out cortexJson))

                    {

                        WriteJson(res, Json.DeserializeObject(cortexJson));

                        return;

                    }

                }

                // Route only new Cortex action names through its CEP bridge. Existing

                // PremiereGodV7 commands keep their established production path.

                if (req.HttpMethod == "POST" && (path == "/premiere_instant" || path == "/premiere_batch") &&

                    IsCortexPremierePayload(body))

                {

                    string cortexResult = RavixSuite.Cortex.RavixHttpServer.DispatchSynchronousPremiereCommand(path, body, 2500);

                    WriteJson(res, Json.DeserializeObject(cortexResult));

                    return;

                }

                if (path.StartsWith("/brands/") && req.HttpMethod == "GET") {

                    string brandFile = Path.GetFileName(req.Url.AbsolutePath);

                    string brandPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "public", "brands", brandFile);

                    if (!File.Exists(brandPath)) brandPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "brands", brandFile);

                    if (File.Exists(brandPath) && brandPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) {

                        byte[] svgBytes = File.ReadAllBytes(brandPath);

                        res.Headers["Cache-Control"] = "public, max-age=3600";

                        res.ContentType = "image/svg+xml; charset=utf-8";

                        res.ContentLength64 = svgBytes.Length;

                        res.OutputStream.Write(svgBytes, 0, svgBytes.Length);

                        res.Close();

                        return;

                    }

                }

                if (path == "/video-creator" && req.HttpMethod == "GET") {

                    byte[] content=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"workflow-ui.html"));

                    res.ContentType="text/html; charset=utf-8";

                    res.ContentLength64=content.Length;res.OutputStream.Write(content,0,content.Length);res.Close();return;

                }

                if (path == "/video-creator-media" && req.HttpMethod == "GET") {

                    string id=req.QueryString["project_id"]??"", rel=req.QueryString["file"]??"";

                    if (!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-f0-9]{32}$") || rel.Length==0 || Path.IsPathRooted(rel)) {res.StatusCode=400;res.Close();return;}

                    string registry=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","hyperframes","projects",id+".json");

                    if (!File.Exists(registry)) {res.StatusCode=404;res.Close();return;}

                    var entry=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(registry));

                    string root=Path.GetFullPath(Convert.ToString(entry["path"]));

                    string file=Path.GetFullPath(Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar)));

                    string ext=Path.GetExtension(file).ToLowerInvariant();

                    if (!file.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !File.Exists(file) || Array.IndexOf(new[]{".mp4",".webm",".png",".jpg",".jpeg",".webp",".gif",".mp3",".wav",".m4a"},ext)<0) {res.StatusCode=404;res.Close();return;}

                    res.ContentType=ext==".mp4"?"video/mp4":ext==".webm"?"video/webm":ext==".png"?"image/png":ext==".webp"?"image/webp":ext==".gif"?"image/gif":ext==".mp3"?"audio/mpeg":ext==".wav"?"audio/wav":ext==".m4a"?"audio/mp4":"image/jpeg";

                    res.Headers["Accept-Ranges"]="bytes";

                    using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {

                        long start=0,end=stream.Length-1;string range=req.Headers["Range"];

                        var match=System.Text.RegularExpressions.Regex.Match(range??"",@"^bytes=(\d+)-(\d*)$");

                        if(match.Success){start=long.Parse(match.Groups[1].Value);if(match.Groups[2].Value.Length>0)end=Math.Min(end,long.Parse(match.Groups[2].Value));if(start>=stream.Length||end<start){res.StatusCode=416;res.Close();return;}res.StatusCode=206;res.Headers["Content-Range"]="bytes "+start+"-"+end+"/"+stream.Length;}

                        res.ContentLength64=end-start+1;stream.Position=start;byte[] buffer=new byte[65536];long remaining=end-start+1;

                        while(remaining>0){int read=stream.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));if(read<=0)break;res.OutputStream.Write(buffer,0,read);remaining-=read;}

                    }

                    res.Close();return;

                }

                if ((path == "/caption-preview" || path == "/caption-preview-script.js") && req.HttpMethod == "GET") {

                    string id=req.QueryString["id"] ?? "";

                    if (!System.Text.RegularExpressions.Regex.IsMatch(id,@"^caption-[a-z0-9-]{1,100}$")) {res.StatusCode=400;res.Close();return;}

                    string pack=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Codex","2026-10-28","c","outputs","HyperFrames-data-pack");

                    string indexFile=Path.Combine(pack,"captions","caption-index.json");

                    object[] entries=Json.DeserializeObject(File.ReadAllText(indexFile)) as object[];

                    string relative=null;

                    foreach (object entry in entries ?? new object[0]) {

                        var row=entry as Dictionary<string,object>;

                        if (row!=null && Convert.ToString(row["id"])==id) {relative=Convert.ToString(row["file"]);break;}

                    }

                    if (relative==null) {res.StatusCode=404;res.Close();return;}

                    string file=Path.GetFullPath(Path.Combine(pack,relative.Replace('/',Path.DirectorySeparatorChar)));

                    if (!file.StartsWith(Path.GetFullPath(pack)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) {res.StatusCode=404;res.Close();return;}

                    string html=File.ReadAllText(file);

                    if (Path.GetExtension(file).Equals(".json",StringComparison.OrdinalIgnoreCase)) html=Convert.ToString((Json.DeserializeObject(html) as Dictionary<string,object>)["html"]);

                    var scripts=System.Text.RegularExpressions.Regex.Matches(html,@"(?s)<script[^>]*>(.*?)</script>");

                    if (path == "/caption-preview-script.js") {

                        int part;

                        if (!int.TryParse(req.QueryString["part"],out part) || part<0 || part>=scripts.Count) {res.StatusCode=404;res.Close();return;}

                        string code=scripts[part].Groups[1].Value.Replace("start(json || HF_DEMO_DATA)","start(HF_DEMO_DATA)");

                        if (part==scripts.Count-1) code+="\n(function(){let n=0;const timer=setInterval(function(){const tl=Object.values(window.__timelines||{})[0];if(tl){tl.render(1.2,true,true);clearInterval(timer);}if(++n>100)clearInterval(timer);},100);})();";

                        byte[] js=Encoding.UTF8.GetBytes(code);res.ContentType="application/javascript; charset=utf-8";res.ContentLength64=js.Length;res.OutputStream.Write(js,0,js.Length);res.Close();return;

                    }

                    int scriptIndex=0;

                    html=System.Text.RegularExpressions.Regex.Replace(html,@"(?s)<script[^>]*>.*?</script>",m=>"<script charset=\"utf-8\" src=\"/caption-preview-script.js?id="+id+"&amp;part="+(scriptIndex++)+"\"></script>");

                    byte[] content=Encoding.UTF8.GetBytes(html);res.Headers["Content-Security-Policy"]="sandbox allow-scripts";res.ContentType="text/html; charset=utf-8";res.ContentLength64=content.Length;res.OutputStream.Write(content,0,content.Length);res.Close();return;

                }

                if ((path == "/hyperframes-ui" || path == "/hyperframes-editor" || path == "/studio") && req.HttpMethod == "GET") {

                    string targetFile = (path == "/hyperframes-editor" || path == "/studio") ? "hyperframes-editor.html" : "hyperframes-ui.html";

                    byte[] html=System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,targetFile)));

                    res.ContentType="text/html; charset=utf-8";res.ContentLength64=html.Length;res.OutputStream.Write(html,0,html.Length);res.Close();return;

                }

                if (path == "/hyperframes" && (req.HttpMethod == "GET" || req.HttpMethod == "POST")) {

                    string origin=req.Headers["Origin"];Uri u;

                    if(!string.IsNullOrEmpty(origin) && (!Uri.TryCreate(origin,UriKind.Absolute,out u)||!u.IsLoopback)) {res.StatusCode=403;WriteJson(res,new {ok=false,error="Local RAVIX clients only"});return;}

                    var payload=req.HttpMethod=="GET"?new Dictionary<string,object>{{"action","status"}}:Json.Deserialize<Dictionary<string,object>>(body);

                    WriteJson(res,RavixHyperFramesAgent.Handle(payload));return;

                }

                if (path == "/tesseract" && (req.HttpMethod == "GET" || req.HttpMethod == "POST"))

                {

                    string origin = req.Headers["Origin"];

                    if (!string.IsNullOrEmpty(origin)) { Uri u; if (!Uri.TryCreate(origin, UriKind.Absolute, out u) || !u.IsLoopback) { res.StatusCode=403; WriteJson(res,new {ok=false,error="Local RAVIX clients only"}); return; } }

                    var payload = req.HttpMethod == "GET" ? new Dictionary<string,object>() : Json.Deserialize<Dictionary<string,object>>(body);

                    WriteJson(res, RavixTesseract.Handle(payload)); return;

                }

                                                if ((path == "/agent_browser" || path == "/agent_browser_action") && (req.HttpMethod == "GET" || req.HttpMethod == "POST"))

                {

                    string origin = req.Headers["Origin"];

                    if (!string.IsNullOrEmpty(origin)) { Uri u; if (!Uri.TryCreate(origin, UriKind.Absolute, out u) || !u.IsLoopback) { res.StatusCode=403; WriteJson(res,new {ok=false,error="Local RAVIX clients only"}); return; } }

                    var payload = req.HttpMethod == "GET" ? new Dictionary<string,object>() : Json.Deserialize<Dictionary<string,object>>(body);

                    if (payload == null) payload = new Dictionary<string,object>();

                    foreach(string key in req.QueryString.AllKeys) { if (!string.IsNullOrEmpty(key)) payload[key] = req.QueryString[key]; }

                    WriteJson(res, RavixAgentBrowser.Handle(payload));

                    return;

                }

                if ((path == "/agent_skills" || path == "/agent_skills_action") && (req.HttpMethod == "GET" || req.HttpMethod == "POST"))

                {

                    string origin = req.Headers["Origin"];

                    if (!string.IsNullOrEmpty(origin)) { Uri u; if (!Uri.TryCreate(origin, UriKind.Absolute, out u) || !u.IsLoopback) { res.StatusCode=403; WriteJson(res,new {ok=false,error="Local RAVIX clients only"}); return; } }

                    var payload = req.HttpMethod == "GET" ? new Dictionary<string,object>() : Json.Deserialize<Dictionary<string,object>>(body);

                    if (payload == null) payload = new Dictionary<string,object>();

                    foreach(string key in req.QueryString.AllKeys) { if (!string.IsNullOrEmpty(key)) payload[key] = req.QueryString[key]; }

                    WriteJson(res, RavixAgentSkills.Handle(payload));

                    return;

                }

                if ((path == "/agent_desktop" || path == "/agent_desktop_action" || path == "/desktop_automation") && (req.HttpMethod == "GET" || req.HttpMethod == "POST"))

                {

                    string origin = req.Headers["Origin"];

                    if (!string.IsNullOrEmpty(origin)) { Uri u; if (!Uri.TryCreate(origin, UriKind.Absolute, out u) || !u.IsLoopback) { res.StatusCode=403; WriteJson(res,new {ok=false,error="Local RAVIX clients only"}); return; } }

                    var payload = req.HttpMethod == "GET" ? new Dictionary<string,object>() : Json.Deserialize<Dictionary<string,object>>(body);

                    if (payload == null) payload = new Dictionary<string,object>();

                    foreach(string key in req.QueryString.AllKeys) { if (!string.IsNullOrEmpty(key)) payload[key] = req.QueryString[key]; }

                    WriteJson(res, RavixAgentDesktop.Handle(payload));

                    return;

                }

                if ((path == "/sfx" || path == "/audio_engine" || path == "/openverse" || path == "/earshot") && (req.HttpMethod == "GET" || req.HttpMethod == "POST"))

                {

                    string origin = req.Headers["Origin"];

                    if (!string.IsNullOrEmpty(origin)) { Uri u; if (!Uri.TryCreate(origin, UriKind.Absolute, out u) || !u.IsLoopback) { res.StatusCode=403; WriteJson(res,new {ok=false,error="Local RAVIX clients only"}); return; } }

                    var payload = req.HttpMethod == "GET" ? new Dictionary<string,object>() : Json.Deserialize<Dictionary<string,object>>(body);

                    if (payload == null) payload = new Dictionary<string,object>();

                    foreach(string key in req.QueryString.AllKeys) { if (!string.IsNullOrEmpty(key)) payload[key] = req.QueryString[key]; }

                    payload["route"] = path;

                    WriteJson(res, RavixAudioEngine.Handle(payload));

                    return;

                }

                object healResponse;

                if (SelfHealingEngine.TryHandleHttpEndpoint(path, req.HttpMethod, body, out healResponse))

                {

                    if (path == "/diag_text" && healResponse != null)

                    {

                        Dictionary<string, object> diagnostic = Json.Deserialize<Dictionary<string, object>>(Json.Serialize(healResponse));

                        diagnostic["godEyeReport"] = FlowHudAndZipBridge.LatestGodEyeReport;

                        diagnostic["premiereEye"] = PremiereV7Bridge.Eye();

                        diagnostic["hudObservedUtc"] = FlowHudAndZipBridge.LastHudUpdateUtc.ToString("o");

                        healResponse = diagnostic;

                    }

                    WriteJson(res, healResponse);

                    return;

                }

                if ((path == "/flow-control" || path == "/flow-control/catalog") && req.HttpMethod == "GET")
                {
                    string installRoot = AppDomain.CurrentDomain.BaseDirectory;
                    string pointer = Path.Combine(installRoot, "master-source.txt");
                    string sourceRoot = File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : installRoot;
                    string name = path == "/flow-control" ? "panel.html" : "catalog.json";
                    string file = Path.Combine(sourceRoot, "FlowControl", name);
                    if (!File.Exists(file)) file = Path.Combine(installRoot, "FlowControl", name);
                    if (!File.Exists(file)) { WriteJson(res, new { ok=false, error="FLOW_CONTROL_FILE_MISSING" }); return; }
                    res.Headers["Cache-Control"] = "no-store";
                    byte[] content = File.ReadAllBytes(file);
                    res.ContentType = path == "/flow-control" ? "text/html; charset=utf-8" : "application/json; charset=utf-8";
                    res.ContentLength64 = content.Length; res.OutputStream.Write(content, 0, content.Length); res.Close(); return;
                }

                if (path == "/flow_guide" && req.HttpMethod == "GET")

                {

                    string installRoot = AppDomain.CurrentDomain.BaseDirectory;

                    string pointer = Path.Combine(installRoot, "master-source.txt");

                    string sourceRoot = File.Exists(pointer) ? File.ReadAllText(pointer).Trim() : installRoot;

                    string guidePath = Path.Combine(sourceRoot, "FLOW_GUIDE.md");

                    if (!File.Exists(guidePath)) guidePath = Path.Combine(installRoot, "FLOW_GUIDE.md");

                    if (!File.Exists(guidePath)) { WriteJson(res, new { ok = false, error = "FLOW_GUIDE_MISSING" }); return; }

                    string categoryGuide = Path.Combine(sourceRoot, "FlowControl", "AGENT_GUIDE.md");
                    if (!File.Exists(categoryGuide)) categoryGuide = Path.Combine(installRoot, "FlowControl", "AGENT_GUIDE.md");
                    string guide = File.ReadAllText(guidePath, Encoding.UTF8);
                    if (File.Exists(categoryGuide)) guide += "\n\n" + File.ReadAllText(categoryGuide, Encoding.UTF8);
                    WriteJson(res, new { ok = true, guide = guide, hud = FlowHudAndZipBridge.LatestHudLine });

                    return;

                }

                if (path == "/update_hud" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> state = Json.Deserialize<Dictionary<string, object>>(body);

                    string line = FlowHudAndZipBridge.UpdateHud(state);

                    WriteJson(res, new { ok = true, hud = line });

                    return;

                }

                if ((path == "/hud_state" || path == "/god_eye") && req.HttpMethod == "GET")

                {

                    if (FlowHudAndZipBridge.LastGodEyeUpdateUtc == DateTime.MinValue)

                    {

                        lock (ControlLock)

                        {

                            if ((DateTime.UtcNow - _lastGodEyePullUtc).TotalMilliseconds > 1200)

                            {

                                _lastGodEyePullUtc = DateTime.UtcNow;

                                string actionId = Guid.NewGuid().ToString("N");

                                ControlQueue.Enqueue(new Dictionary<string, object> {

                                    { "type", "super_action" }, { "action", "god_eye" },

                                    { "arguments", new Dictionary<string, object> { { "action", "god_eye" } } },

                                    { "actionId", actionId }

                                });

                            }

                        }

                        int waitedMs = 0;

                        while (FlowHudAndZipBridge.LastGodEyeUpdateUtc == DateTime.MinValue && waitedMs < 1200)

                        {

                            Thread.Sleep(50);

                            waitedMs += 50;

                        }

                    }

                    WriteText(res, FlowHudAndZipBridge.LastGodEyeUpdateUtc == DateTime.MinValue

                        ? "FLOW_TAB_OBSERVATION_UNAVAILABLE: No God-Eye snapshot received within 1200ms.\nOBSERVED_UTC      : NEVER\nHUD_SUMMARY       : " + FlowHudAndZipBridge.LatestHudLine

                        : FlowHudAndZipBridge.FullGodEyeFeed);

                    return;

                }

                if (path == "/self_heal/backup" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string backup = SelfHealingEngine.CreatePreHealBackup(Convert.ToString(data["file_path"]));

                    WriteJson(res, new { ok = !backup.StartsWith("BACKUP_ERR"), backup = backup });

                    return;

                }

                if (path == "/self_heal/commit" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    WriteJson(res, SelfHealingEngine.RecordSuccessfulSelfHeal(Convert.ToString(data["component"]), Convert.ToString(data["file_path"]),

                        Convert.ToString(data["cause"]), Convert.ToString(data["fix"]), Convert.ToBoolean(data["verified"])));

                    return;

                }

                if (path == "/flow_instant_action" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string action = data != null && data.ContainsKey("action") ? Convert.ToString(data["action"]).Trim().ToLowerInvariant() : "";

                    string[] allowed = { "open_agent_expanded", "open_agent_mode", "agent_mode", "switch_to_agent", "open_direct_mode", "direct_mode", "switch_to_direct", "close_agent_mode", "switch_mode", "send_batch_scenes", "smart_route_scenes", "build_contact_sheet", "select_cards_ctrl", "rename_selected_only", "download_selected_zip", "god_eye", "hud_state", "page_vision", "status", "inspect_ui", "click_target", "set_target", "open_section", "set_checked", "scroll_target", "batch_agent_generate" };

                    if (Array.IndexOf(allowed, action) < 0) { WriteJson(res, new { ok = false, error = "Unknown action" }); return; }

                    string actionId = Guid.NewGuid().ToString("N");

                    lock (SuperActionResults) SuperActionResults[actionId] = new { ok = true, status = "queued", action_id = actionId };

                    lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> { { "type", "super_action" }, { "action", action }, { "arguments", data }, { "actionId", actionId } });

                    WriteJson(res, new { ok = true, status = "queued", action_id = actionId });

                    return;

                }

                if (path == "/flow_instant_action/result" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string actionId = data != null && data.ContainsKey("actionId") ? Convert.ToString(data["actionId"]) : "";

                    Guid parsedActionId;

                    if (!Guid.TryParseExact(actionId, "N", out parsedActionId)) { WriteJson(res, new { ok = false, error = "Invalid actionId" }); return; }

                    if (data.ContainsKey("contactSheetDataUrl") && data["contactSheetDataUrl"] != null)

                    {

                        string image = Convert.ToString(data["contactSheetDataUrl"]);

                        int comma = image.IndexOf(',');

                        if (!image.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase) || comma < 0)

                            throw new InvalidDataException("Invalid contact sheet image.");

                        byte[] bytes = Convert.FromBase64String(image.Substring(comma + 1));

                        if (bytes.Length > 5 * 1024 * 1024) throw new InvalidDataException("Contact sheet exceeds 5 MB.");

                        string folder = Path.Combine(SaveFolder, "contact_sheets");

                        Directory.CreateDirectory(folder);

                        string imagePath = Path.Combine(folder, "contact_sheet_" + actionId + ".jpg");

                        File.WriteAllBytes(imagePath, bytes);

                        data.Remove("contactSheetDataUrl");

                        data["contactSheetPath"] = imagePath;

                    }

                    if (data.ContainsKey("exported") && data["exported"] is System.Collections.IEnumerable)

                    {

                        string folder = Path.Combine(SaveFolder, "action_exports", actionId);

                        Directory.CreateDirectory(folder);

                        List<string> paths = new List<string>();

                        foreach (object entry in (System.Collections.IEnumerable)data["exported"])

                        {

                            Dictionary<string, object> asset = entry as Dictionary<string, object>;

                            if (asset == null || !asset.ContainsKey("dataUrl")) continue;

                            string encoded = Convert.ToString(asset["dataUrl"]);

                            try

                            {

                                int comma = encoded.IndexOf(',');

                                if (comma < 0 || !encoded.Substring(0, comma).EndsWith(";base64")) throw new InvalidDataException("Invalid media data URL");

                                string mime = encoded.Substring(5, comma - 5).Split(';')[0];

                                string ext = mime == "image/webp" ? ".webp" : mime == "image/png" ? ".png" : mime == "image/jpeg" ? ".jpg" : mime == "video/mp4" ? ".mp4" : null;

                                if (ext == null) throw new InvalidDataException("Unsupported export type");

                                byte[] bytes = Convert.FromBase64String(encoded.Substring(comma + 1));

                                if (bytes.Length == 0 || bytes.Length > 100 * 1024 * 1024) throw new InvalidDataException("Invalid export size");

                                string file = Path.Combine(folder, "card_" + Convert.ToInt32(asset["index"]).ToString("D3") + ext);

                                File.WriteAllBytes(file + ".tmp", bytes);

                                if (File.Exists(file)) File.Delete(file);

                                File.Move(file + ".tmp", file);

                                asset["filePath"] = file;

                                paths.Add(file);

                            }

                            catch (Exception ex) { asset["error"] = ex.Message; data["ok"] = false; data["status"] = "PARTIAL_EXPORT"; }

                            finally { asset.Remove("dataUrl"); }

                        }

                        data["files"] = paths;

                        data["count"] = paths.Count;

                    }

                    lock (SuperActionResults) SuperActionResults[actionId] = data;

                    WriteJson(res, new { ok = true });

                    return;

                }

                if (path == "/flow_instant_action/status" && req.HttpMethod == "GET")

                {

                    string actionId = req.QueryString["action_id"] ?? "";

                    object result;

                    lock (SuperActionResults) if (!SuperActionResults.TryGetValue(actionId, out result)) result = new { ok = false, error = "Unknown action_id" };

                    WriteJson(res, result);

                    return;

                }

                if (path == "/extract_flow_zip" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string downloads = data != null && data.ContainsKey("downloadsDir") ? Convert.ToString(data["downloadsDir"]) : null;

                    string target = data != null && data.ContainsKey("targetDir") ? Convert.ToString(data["targetDir"]) : null;

                    WriteJson(res, FlowHudAndZipBridge.ExtractLatestFlowZip(downloads, target));

                    return;

                }

                if (path == "/creator-health" && req.HttpMethod == "GET") {

                    bool flow=(DateTime.UtcNow-LastExtensionHeartbeat).TotalSeconds<40 && (DateTime.UtcNow-LastPollHeartbeat).TotalSeconds<25 && FlowTabOpen && FlowLoggedIn;

                    WriteJson(res,RavixCreatorHealth.Snapshot(flow));return;

                }

                if (path == "/workflow-preview" && req.HttpMethod == "GET") { RavixWorkflow.Preview(req,res);return; }

                if (path == "/workflow-revision" && req.HttpMethod == "GET") {

                    string id=req.QueryString["run_id"] ?? "";

                    if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-f0-9]{32}$")) { WriteJson(res,new {ok=false,error="Invalid project"}); return; }

                    string marker=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","workflows",id,"revision.txt");

                    string value=File.Exists(marker)?File.ReadAllText(marker).Trim():"-1";

                    int revision;

                    if(!int.TryParse(value,out revision))revision=-1;

                    WriteJson(res,new {ok=true,run_id=id,revision=revision}); return;

                }

                if (path == "/workflow" && req.HttpMethod == "POST") {

                    var workflowRequest=Json.Deserialize<Dictionary<string,object>>(body);

                    if(workflowRequest != null && workflowRequest.ContainsKey("action") && Convert.ToString(workflowRequest["action"])=="open_premiere") {

                        string origin=req.Headers["Origin"] ?? "";

                        if(origin.Length>0 && origin!="http://127.0.0.1:17841" && origin!="http://localhost:17841") { WriteJson(res,new {ok=false,error="Open Premiere from the local RAVIX page"}); return; }

                    }

                    WriteJson(res,RavixWorkflow.Handle(workflowRequest)); return;

                }

                if ((path == "/workflow-ui" || path == "/dashboard") && req.HttpMethod == "GET") {

                    string page;

                    if(path=="/dashboard") {

                      using(var resource=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("RAVIX.Dashboard"))

                      using(var reader=new StreamReader(resource,Encoding.UTF8)) page=reader.ReadToEnd();

                      page=page.Replace("v9.0.0","v"+VersionManager.CurrentVersion).Replace("</body>",RavixSuite.Cortex.RavixDashboardSpotlight.GetCompleteEmbeddableSpotlightBundle()+"</body>");

                    } else page=File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"workflow-ui.html"));

                    res.Headers["Cache-Control"]="no-store";

                    byte[] html=Encoding.UTF8.GetBytes(page);

                    res.ContentType="text/html; charset=utf-8";res.ContentLength64=html.Length;res.OutputStream.Write(html,0,html.Length);res.Close();return;

                }

                if (path == "/voice-timing-export.js" && req.HttpMethod == "GET") {

                    byte[] script=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-timing-export.js"));

                    res.Headers["Cache-Control"]="no-store";

                    res.ContentType="application/javascript; charset=utf-8";

                    res.ContentLength64=script.Length;res.OutputStream.Write(script,0,script.Length);res.Close();return;

                }

                if (path == "/workflow-ui-sidebar.js" && req.HttpMethod == "GET") {

                    byte[] script=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"workflow-ui-sidebar.js"));

                    res.Headers["Cache-Control"]="no-store";

                    res.ContentType="application/javascript; charset=utf-8";

                    res.ContentLength64=script.Length;res.OutputStream.Write(script,0,script.Length);res.Close();return;

                }

                if (path == "/production/start" && req.HttpMethod == "POST")

                {

                    WriteJson(res, ProductionCoordinator.Start(Json.Deserialize<Dictionary<string, object>>(body)));

                    return;

                }

                if (path == "/production/status" && req.HttpMethod == "GET")

                {

                    WriteJson(res, ProductionCoordinator.Snapshot(req.QueryString["production_id"]));

                    return;

                }

                if (path == "/show_ui" && req.HttpMethod == "POST")

                {

                    bool signaled = WindowsAppIntegrator.SignalExistingInstanceToOpenUI();

                    WriteJson(res, new Dictionary<string, object> { { "ok", signaled }, { "signaled", signaled }, { "status", signaled ? "RAVIX window requested" : "Studio wake signal unavailable" } });

                    return;

                }

                if (path == "/premiere_poll_task" && req.HttpMethod == "GET")

                {

                    int holdMs;

                    if (!int.TryParse(req.QueryString["holdMs"], out holdMs)) holdMs = 1200;

                    WriteJson(res, Json.DeserializeObject(PremiereInstantSyncBridge.DequeueNextTaskForCepPanel(req.QueryString["wait"] == "1", holdMs)));

                    return;

                }

                if (path == "/premiere_task_done" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    if (data == null) data = new Dictionary<string, object>();

                    PremiereInstantSyncBridge.CompleteTaskFromCepPanel(

                        data.ContainsKey("taskId") ? Convert.ToString(data["taskId"]) : "",

                        data.ContainsKey("resultJson") ? Convert.ToString(data["resultJson"]) : "",

                        data.ContainsKey("updatedEyeJson") ? Convert.ToString(data["updatedEyeJson"]) : "");

                    WriteJson(res, new { ok = true });

                    return;

                }

                if (path == "/premiere_reset_route" && req.HttpMethod == "POST")

                {

                    WriteJson(res, Json.DeserializeObject(PremiereInstantSyncBridge.ResetRouteAndClearQueue()));

                    return;

                }

                if (path == "/premiere_bridge_diag" && req.HttpMethod == "GET")

                {

                    WriteJson(res, Json.DeserializeObject(PremiereInstantSyncBridge.GetBridgeDiagnosticsJson()));

                    return;

                }

                if (path == "/premiere_ui_status" && req.HttpMethod == "GET")

                {

                    // The desktop window is a separate process from this hub. Serve

                    // its card from the hub's cached CEP telemetry without queuing JSX.

                    bool panelLive = PremiereInstantSyncBridge.IsPanelLive ||

                        (DateTime.UtcNow - PremiereEngine.LastPremiereHeartbeat).TotalSeconds < 12;

                    object eye = null;

                    try { eye = Json.DeserializeObject(PremiereInstantSyncBridge.LatestPremiereEyeJson); }

                    catch { }

                    WriteJson(res, new { ok = true, panelLive = panelLive, clientRevision = PremiereEngine.PanelClientRevision, eye = eye,

                        legacyProject = PremiereEngine.ActivePremiereProject,

                        observedUtc = PremiereInstantSyncBridge.LastEyeUpdateUtc == DateTime.MinValue ?

                            "NEVER" : PremiereInstantSyncBridge.LastEyeUpdateUtc.ToString("o") });

                    return;

                }

                if (path == "/premiere_brain" && req.HttpMethod == "GET")

                {

                    WriteText(res, PremiereBrainEncyclopedia.GetMatrixBrainManual(req.QueryString["topic"] ?? "all"));

                    return;

                }

                if (path == "/premiere_self_test" && req.HttpMethod == "GET")

                {

                    WriteJson(res, Json.DeserializeObject(PremiereCepAutoDeployer.RunTenPointSelfTest()));

                    return;

                }

                if (path == "/premiere_reload_jsx" && req.HttpMethod == "POST")

                {

                    WriteJson(res, Json.DeserializeObject(PremiereCepAutoDeployer.HotReloadJsxInRunningPremiere(PremiereEngine.CepExtensionDir, PremiereCepAutoDeployer.DefaultExtensionFolderName)));

                    return;

                }

                if (path == "/premiere_editable_timeline" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> request = Json.Deserialize<Dictionary<string, object>>(body);

                    WriteJson(res, RavixPremiereTimelineWorkflow.Handle(request));

                    return;

                }

                if (path == "/premiere_tool_catalog" && req.HttpMethod == "POST")
                {
                    var request = Json.Deserialize<Dictionary<string, object>>(body);
                    if (request == null || !request.ContainsKey("action") || Convert.ToString(request["action"]) != "catalog")
                    { WriteJson(res, new { ok = false, error = "CATALOG_ONLY" }); return; }
                    WriteJson(res, Json.DeserializeObject(RunPremiereCatalogAdapter(request)));
                    return;
                }

                if (path == "/premiere_live_command" && req.HttpMethod == "POST")

                {

                    var data = Json.Deserialize<Dictionary<string, object>>(body);

                    string command = data != null && data.ContainsKey("command") ? Convert.ToString(data["command"]) : "";

                    string script = data != null && data.ContainsKey("script") ? Convert.ToString(data["script"]) : "";

                    if (string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(script))

                    { WriteJson(res, new { ok = false, error = "command and script required" }); return; }

                    WriteJson(res, Json.DeserializeObject(PremiereInstantSyncBridge.ExecuteJsxSynchronously(script, command, 0, 60000)));

                    return;

                }

                if (path == "/premiere_instant" && req.HttpMethod == "POST")

                {

                    try

                    {

                        if (body.IndexOf('@') >= 0)

                            body = RavixSuite.Cortex.RavixSanityValidator.ValidateAndHealDirectPayload(body).HealedPayloadJson;

                        Dictionary<string, object> action = Json.Deserialize<Dictionary<string, object>>(body);

                        if (action == null) throw new ArgumentException("Missing action payload");

                        string actionName = action.ContainsKey("action") ? Convert.ToString(action["action"]) : "eye";

                        if (!action.ContainsKey("action") && action.ContainsKey("filePath"))

                        {

                            actionName = "safe_insert";

                            action["action"] = actionName;

                        }

                        string jsx = "PremiereGodV7.executeInstantDictionaryAction(" + Json.Serialize(Json.Serialize(action)) + ")";

                        string result = PremiereInstantSyncBridge.ExecuteJsxSynchronously(jsx, actionName, 0, 2500);

                        Dictionary<string, object> envelope = Json.Deserialize<Dictionary<string, object>>(result);

                        if (envelope == null) throw new InvalidOperationException("Invalid Premiere bridge result");

                        Dictionary<string, object> timeline = envelope.ContainsKey("result") ? envelope["result"] as Dictionary<string, object> : null;

                        if (timeline != null)

                        {

                            foreach (string key in new string[] { "project", "sequence", "track", "timelinePosition" })

                                if (timeline.ContainsKey(key)) envelope[key] = timeline[key];

                        }

                        WriteJson(res, envelope);

                    }

                    catch (Exception ex) { WriteJson(res, new { ok = false, error = ex.Message }); }

                    return;

                }

                if (path == "/premiere_eye" || path == "/premiere_scan_bin" || path == "/premiere_transform" ||

                    path == "/premiere_callout" || path == "/premiere_effect" || path == "/premiere_safe_insert" ||

                    path == "/premiere_three_layer_comp" || path == "/premiere_paste_clipboard" ||

                    path == "/premiere_save_footage_index" || path == "/premiere_sync_scenes" ||

                    path == "/premiere_razor_or_stretch" || path == "/premiere_batch" || path == "/premiere_cleanup_callout" || path == "/premiere_sequence_format")

                {

                    bool readRoute = path == "/premiere_eye" || path == "/premiere_scan_bin";

                    if (req.HttpMethod != (readRoute ? "GET" : "POST"))

                    { res.StatusCode = 405; WriteJson(res, new { ok = false, error = "METHOD_NOT_ALLOWED" }); return; }

                    try { WriteJson(res, PremiereV7Bridge.Handle(path, req.HttpMethod, req.QueryString["bin"], body)); }

                    catch (Exception ex) { WriteJson(res, new { ok = false, error = ex.Message }); }

                    return;

                }

                if (path == "/premiere_heartbeat" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    PremiereEngine.LastPremiereHeartbeat = DateTime.UtcNow;

                    if (data != null && data.ContainsKey("clientRevision"))

                        PremiereEngine.PanelClientRevision = Convert.ToString(data["clientRevision"]);

                    PremiereEngine.ActivePremiereProject = data != null && data.ContainsKey("project") ? Convert.ToString(data["project"]) : "None";

                    WriteJson(res, new Dictionary<string, object> { { "ok", true } });

                    return;

                }

                if (path == "/premiere_poll" && req.HttpMethod == "GET")

                {

                    string command = null;

                    DateTime deadline = DateTime.UtcNow.AddSeconds(req.QueryString["wait"] == "1" ? 25 : 0);

                    do

                    {

                        lock (PremiereEngine.PremiereLock)

                            if (PremiereEngine.PendingPremiereCommands.Count > 0)

                                command = PremiereEngine.PendingPremiereCommands.Dequeue();

                        if (command != null || DateTime.UtcNow >= deadline) break;

                        PremiereEngine.PremiereSignal.WaitOne(250);

                    } while (true);

                    if (command == null) WriteJson(res, new Dictionary<string, object> { { "ok", true } });

                    else WriteJson(res, Json.Deserialize<Dictionary<string, object>>(command));

                    return;

                }

                if (path == "/premiere_reset" && req.HttpMethod == "POST")

                {

                    string status = PremiereEngine.HardResetRouteAndQueue();

                    WriteJson(res, new Dictionary<string, object> { { "ok", status.StartsWith("SUCCESS:") }, { "status", status } });

                    return;

                }

                if (path == "/premiere_result" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string result = data != null && data.ContainsKey("result") ? Convert.ToString(data["result"]) : "";

                    PremiereEngine.LastPremiereStatus = result;

                    PremiereV7Bridge.RecordResult(data != null && data.ContainsKey("command") ? Convert.ToString(data["command"]) : "", result);

                    if (data != null && data.ContainsKey("command") && Convert.ToString(data["command"]).StartsWith("ptask_", StringComparison.Ordinal))

                        PremiereInstantSyncBridge.CompleteTaskFromCepPanel(Convert.ToString(data["command"]), result,

                            result.IndexOf("\"project\"", StringComparison.OrdinalIgnoreCase) >= 0 ? result : "");

                    if (!PremiereInstantSyncBridge.IsSuccessfulResult(result)) PremiereEngine.LastRouteError = result;

                    else PremiereEngine.CompletedCommandsCount++;

                    Console.Error.WriteLine("Premiere result: " + result);

                    WriteJson(res, new Dictionary<string, object> { { "ok", true } });

                    return;

                }

                if (path == "/premiere_build" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string dir = data != null && data.ContainsKey("project_dir") ? Convert.ToString(data["project_dir"]) : "";

                    bool live = data != null && data.ContainsKey("live") && Convert.ToBoolean(data["live"]);

                    string status = PremiereEngine.BuildPremiereTimelinePackage(dir, live);

                    WriteJson(res, new Dictionary<string, object> { { "ok", status.StartsWith("SUCCESS:") }, { "status", status } });

                    return;

                }



                // 1. Unified Health & Status

                if (path == "/health" || path == "/status" || path == "/flow_status")

                {

                    bool extAlive = (DateTime.UtcNow - LastExtensionHeartbeat).TotalSeconds < 40;

                    Dictionary<string, object> payload = new Dictionary<string, object>();

                    payload["ok"] = true;

                    payload["ready"] = true;

                    payload["setup"] = true;

                    payload["bridge"] = "up";

                    payload["bridgeVersion"] = VersionManager.CurrentVersion;

                    payload["hubVersion"] = VersionManager.CurrentVersion;

                    payload["extensionConnected"] = extAlive;

                    payload["extensionPolling"] = (DateTime.UtcNow - LastPollHeartbeat).TotalSeconds < 25;
                    payload["extensionWorkerBusy"] = extAlive && LastWorkerBusy;
                    payload["extensionWorkerState"] = !extAlive ? "offline" : LastWorkerBusy ? "busy" : ((DateTime.UtcNow - LastPollHeartbeat).TotalSeconds < 25 ? "polling" : "not_polling");
                    payload["activeWorkerRunId"] = extAlive ? LastWorkerRunId : "";

                    payload["extensionName"] = ExtensionName;

                    payload["extensionVersion"] = ExtensionVersion;

                    payload["browser"] = GetLiveBrowsersDisplay();

                    payload["agents"] = GetLiveAgentsDisplay();

                    payload["flowTab"] = FlowTabOpen;

                    payload["loggedIn"] = (FlowLoggedIn || FlowTabOpen);

                    payload["mcpConnected"] = true;

                    payload["activeJobs"] = CountActiveJobs();

                    payload["godEyeReport"] = FlowHudAndZipBridge.LatestGodEyeReport;

                    payload["hudObservedUtc"] = FlowHudAndZipBridge.LastHudUpdateUtc.ToString("o");

                    payload["saveFolder"] = SaveFolder;

                    payload["agentDesktop"] = true;

                    payload["agentDesktopVersion"] = "1.0.2";

                    payload["agentBrowser"] = true;

                    payload["agentBrowserVersion"] = "0.41.1";

                    payload["agentSkills"] = true;

                    payload["agentSkillsVersion"] = "1.7.6";

                    WriteJson(res, payload);

                    return;

                }



                // 2. Zero-Latency Long-Poll & Heartbeat Endpoint for Extension

                if (path == "/heartbeat" || path == "/poll" || path == "/next" || path == "/claim" || path == "/runs/next")

                {

                    LastExtensionHeartbeat = DateTime.UtcNow;

                    if (!string.IsNullOrEmpty(body))

                    {

                        try

                        {

                            Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                            if (data != null)

                            {

                                if (data.ContainsKey("version") && data["version"] != null)

                                {

                                    string reportedVersion = Convert.ToString(data["version"]);

                                    ExtensionVersion = reportedVersion;

                                    if (CountActiveJobs() == 0 && VersionManager.TryRequestExtensionReload(reportedVersion))

                                        lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> { { "type", "reload_extension" }, { "expectedVersion", VersionManager.CurrentVersion } });

                                }

                                if (data.ContainsKey("browser") && data["browser"] != null)

                                {

                                    string bName = Convert.ToString(data["browser"]);

                                    if (!string.IsNullOrEmpty(bName)) ActiveBrowsers[bName] = DateTime.UtcNow;

                                }

                                if (data.ContainsKey("flowTab") && data["flowTab"] != null)

                                    FlowTabOpen = Convert.ToBoolean(data["flowTab"]);

                                if (data.ContainsKey("loggedIn") && data["loggedIn"] != null)

                                    FlowLoggedIn = Convert.ToBoolean(data["loggedIn"]);

                                if (data.ContainsKey("workerBusy")) LastWorkerBusy = Convert.ToBoolean(data["workerBusy"]);
                                if (data.ContainsKey("activeRunId")) LastWorkerRunId = Convert.ToString(data["activeRunId"]);
                                ApplyChatSnapshot(data, null);

                            }

                        }

                        catch { }

                    }



                    if (path == "/heartbeat")

                    {

                        WriteJson(res, new Dictionary<string, object> { { "ok", true } });

                        return;

                    }

                    LastPollHeartbeat = DateTime.UtcNow;

                    // If long-poll requested (?wait=1), wait up to 12s for instant 0ms push

                    JobRecord nextJob = ClaimNextQueuedJob();

                    if (nextJob == null && req.QueryString["wait"] == "1")

                    {

                        _jobSignal.WaitOne(12000);

                        nextJob = ClaimNextQueuedJob();

                    }



                    Dictionary<string, object> reply = new Dictionary<string, object>();

                    reply["ok"] = true;

                    reply["ready"] = true;

                    reply["job"] = nextJob;

                    reply["run"] = nextJob;

                    WriteJson(res, reply);

                    return;

                }



                if (path == "/reload_extension" && req.HttpMethod == "POST")

                {

                    lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> {

                        { "type", "reload_extension" }, { "expectedVersion", VersionManager.CurrentVersion + "-reload" }, { "force", true } });

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "status", "RAVIX Flow reload requested" } });

                    return;

                }

                if (path == "/control_poll")

                {

                    Dictionary<string, object> control = null;

                    lock (ControlLock) { if (ControlQueue.Count > 0) control = ControlQueue.Dequeue(); }

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "control", control } });

                    return;

                }



                if (path == "/asset_action" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string action = data.ContainsKey("action") ? Convert.ToString(data["action"]) : "tag";

                    string source = data.ContainsKey("source_tab") ? Convert.ToString(data["source_tab"]).ToLowerInvariant() : "all";

                    string asset = data.ContainsKey("asset_name") ? Convert.ToString(data["asset_name"]) : "";

                    string newName = data.ContainsKey("new_name") ? Convert.ToString(data["new_name"]) : "";

                    if (string.IsNullOrWhiteSpace(asset) || (action == "rename" && string.IsNullOrWhiteSpace(newName)) ||

                        (action != "tag" && action != "rename" && action != "animate") ||

                        (action == "tag" && source != "card_menu" && source != "all" && source != "images" && source != "characters" && source != "uploads"))

                    {

                        WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "error", "Invalid asset action arguments" } }); return;

                    }

                    string actionId = Guid.NewGuid().ToString();

                    AssetActions[actionId] = new Dictionary<string, object> { { "ok", true }, { "action_id", actionId }, { "status", "queued" } };

                    lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> {

                        { "type", "asset" }, { "actionId", actionId }, { "action", action },

                        { "source_tab", source }, { "asset_name", asset }, { "new_name", newName } });

                    WriteJson(res, AssetActions[actionId]); return;

                }

                if (path == "/asset_action/result" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string actionId = data.ContainsKey("actionId") ? Convert.ToString(data["actionId"]) : "";

                    if (!AssetActions.ContainsKey(actionId)) { WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "error", "Unknown action_id" } }); return; }

                    AssetActions[actionId] = data;

                    WriteJson(res, new Dictionary<string, object> { { "ok", true } }); return;

                }

                if (path == "/asset_action/status")

                {

                    Dictionary<string, object> result;

                    string actionId = req.QueryString["action_id"] ?? "";

                    WriteJson(res, AssetActions.TryGetValue(actionId, out result) ? (object)result :

                        new Dictionary<string, object> { { "ok", false }, { "error", "Unknown action_id" } }); return;

                }



                if (path == "/agent_chat_sync")

                {

                    Dictionary<string, object> data = string.IsNullOrEmpty(body) ? new Dictionary<string, object>() : Json.Deserialize<Dictionary<string, object>>(body);

                    string runId = data.ContainsKey("run_id") ? Convert.ToString(data["run_id"]) : (req.QueryString["run_id"] ?? "");

                    if (req.HttpMethod == "POST" && data.ContainsKey("message") && data["message"] != null)

                    {

                        string message = Convert.ToString(data["message"]);

                        if (!string.IsNullOrWhiteSpace(message))

                        {

                            lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> {

                                { "type", "chat" }, { "runId", runId }, { "text", message } });

                        }

                    }

                    else if (req.HttpMethod == "GET")

                    {

                        lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> {

                            { "type", "sync" }, { "runId", runId } });

                    }

                    JobRecord chatJob = null;

                    if (!string.IsNullOrEmpty(runId)) Jobs.TryGetValue(runId, out chatJob);

                    WriteJson(res, new Dictionary<string, object> {

                        { "ok", true }, { "run_id", runId }, { "queued", req.HttpMethod == "POST" && data.ContainsKey("message") },

                        { "agentChatMessages", chatJob != null ? chatJob.agentChatMessages : LastAgentChatMessages },

                        { "lastAgentReply", chatJob != null ? chatJob.lastAgentReply : LastAgentReply },

                        { "hasError", chatJob != null ? chatJob.hasError : LastAgentHasError },

                        { "generatedCardCount", chatJob != null ? chatJob.generatedCardCount : LastGeneratedCardCount },

                        { "agentChatOpen", chatJob != null ? chatJob.agentChatOpen : LastAgentChatOpen }

                    });

                    return;

                }



                if (path == "/download_all_scenes" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string projectName = data.ContainsKey("project_name") ? Convert.ToString(data["project_name"]) : "Default_Project";

                    string targetFolder = data.ContainsKey("target_folder") ? Convert.ToString(data["target_folder"]) : "";

                    if (string.IsNullOrWhiteSpace(targetFolder)) targetFolder = Path.Combine(SaveFolder, SanitizeFileName(projectName));

                    targetFolder = Path.GetFullPath(targetFolder);

                    Directory.CreateDirectory(targetFolder);

                    List<JobRecord> projectJobs = new List<JobRecord>();

                    foreach (JobRecord item in Jobs.Values)

                        if (string.Equals(item.projectName, projectName, StringComparison.OrdinalIgnoreCase)) projectJobs.Add(item);

                    if (projectJobs.Count == 0)

                    {

                        string oldManifest = Path.Combine(SaveFolder, SanitizeFileName(projectName), "scenes_manifest.json");

                        if (File.Exists(oldManifest))

                            try { projectJobs = Json.Deserialize<List<JobRecord>>(File.ReadAllText(oldManifest, Encoding.UTF8)); } catch { }

                    }

                    projectJobs.Sort(delegate(JobRecord a, JobRecord b) { return a.createdAt.CompareTo(b.createdAt); });

                    List<string> names = new List<string>();

                    List<string> prompts = new List<string>();

                    List<string> sources = new List<string>();

                    foreach (JobRecord item in projectJobs)

                    {

                        if (item.status == "failed" || item.status == "cancelled") continue;

                        int count = Math.Max(item.prompts == null ? 1 : item.prompts.Count, item.files == null ? 0 : item.files.Count);

                        for (int i = 0; i < count; i++)

                        {

                            string curPrompt = item.prompts != null && i < item.prompts.Count ? item.prompts[i] : (item.prompt ?? "");

                            System.Text.RegularExpressions.Match sm = System.Text.RegularExpressions.Regex.Match(curPrompt, @"\bScene\s+(\d+)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                            string sceneName = sm.Success ? ("scene_" + int.Parse(sm.Groups[1].Value).ToString("D2")) : (count > 1 ? ("scene_" + (i + 1).ToString("D2")) : (string.IsNullOrEmpty(item.sceneId) ? ("scene_" + (i + 1).ToString("D2")) : item.sceneId));

                            names.Add(sceneName);

                            prompts.Add(curPrompt);

                            sources.Add(item.files != null && i < item.files.Count ? item.files[i] : "");

                        }

                    }

                    if (data.ContainsKey("scene_names") && data["scene_names"] is System.Collections.IEnumerable)

                    {

                        List<string> requested = new List<string>();

                        foreach (object item in (System.Collections.IEnumerable)data["scene_names"])

                            if (item != null && !string.IsNullOrWhiteSpace(Convert.ToString(item))) requested.Add(SanitizeFileName(Convert.ToString(item)));

                        if (requested.Count > 0) names = requested;

                    }

                    if (names.Count == 0) throw new InvalidOperationException("No scenes found; provide scene_names or generate scenes first.");

                    if (new HashSet<string>(names, StringComparer.OrdinalIgnoreCase).Count != names.Count)

                        throw new InvalidOperationException("Scene names must be unique.");

                    if (data.ContainsKey("indices") && data["indices"] != null)

                    {

                        List<int> indices = new List<int>();

                        foreach (object index in (System.Collections.IEnumerable)data["indices"]) indices.Add(Convert.ToInt32(index));

                        if (indices.Count != names.Count || new HashSet<int>(indices).Count != indices.Count || indices.Exists(delegate(int i) { return i < 0; }))

                            throw new InvalidOperationException("Provide one unique nonnegative card index per scene name.");

                        // Explicit current-card mapping overrides cached files from earlier jobs.

                        sources.Clear();

                    }

                    while (prompts.Count < names.Count) prompts.Add("");

                    while (sources.Count < names.Count) sources.Add("");

                    BulkDownloadRecord bulk = new BulkDownloadRecord { bulkId = Guid.NewGuid().ToString(), projectName = projectName,

                        targetFolder = targetFolder, sceneNames = names, prompts = prompts, files = new List<string>(), status = "running", error = "" };

                    for (int i = 0; i < names.Count; i++)

                    {

                        string source = sources[i];

                        string destination = "";

                        if (!string.IsNullOrEmpty(source) && File.Exists(source))

                        {

                            destination = Path.Combine(targetFolder, SanitizeFileName(names[i]) + Path.GetExtension(source));

                            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))

                                File.Copy(source, destination, true);

                        }

                        bulk.files.Add(destination);

                    }

                    BulkDownloads[bulk.bulkId] = bulk;

                    WriteBulkManifest(bulk);

                    if (bulk.files.Contains(""))

                    {

                        List<int> missing = new List<int>();

                        for (int i = 0; i < bulk.files.Count; i++) if (string.IsNullOrEmpty(bulk.files[i])) missing.Add(i);

                        lock (ControlLock) ControlQueue.Enqueue(new Dictionary<string, object> {

                            { "type", "bulk" }, { "bulkId", bulk.bulkId }, { "missing", missing }, { "indices", data.ContainsKey("indices") ? data["indices"] : null } });

                    }

                    else bulk.status = "completed";

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "bulk_id", bulk.bulkId }, { "status", bulk.status },

                        { "target_folder", bulk.targetFolder }, { "files", bulk.files } });

                    return;

                }



                if (path == "/download_all_scenes/status")

                {

                    BulkDownloadRecord bulk = null;

                    BulkDownloads.TryGetValue(req.QueryString["bulk_id"] ?? "", out bulk);

                    WriteJson(res, bulk == null ? (object)new Dictionary<string, object> { { "ok", false }, { "error", "Unknown bulk_id" } } : bulk);

                    return;

                }



                if (path == "/download_all_scenes/error" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    BulkDownloadRecord bulk;

                    if (BulkDownloads.TryGetValue(Convert.ToString(data["bulkId"]), out bulk))

                    {

                        bulk.error = Convert.ToString(data["error"]);

                        bulk.status = bulk.files.Contains("") ? "needs_attention" : "completed";

                    }

                    WriteJson(res, new Dictionary<string, object> { { "ok", bulk != null } });

                    return;

                }



                if (path == "/download_all_scenes/media" && req.HttpMethod == "POST")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    BulkDownloadRecord bulk;

                    if (!BulkDownloads.TryGetValue(Convert.ToString(data["bulkId"]), out bulk)) throw new InvalidOperationException("Unknown bulk_id");

                    int index = Convert.ToInt32(data["index"]);

                    if (index < 0 || index >= bulk.sceneNames.Count) throw new InvalidOperationException("Scene index out of range");

                    if (string.IsNullOrEmpty(bulk.files[index]))

                    {

                        string encoded = Convert.ToString(data["base64Data"]);

                        string mime = data.ContainsKey("mediaType") ? Convert.ToString(data["mediaType"]).ToLowerInvariant() : "";

                        int comma = encoded.IndexOf(',');

                        if (encoded.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)

                        {

                            mime = encoded.Substring(5, comma - 5).ToLowerInvariant();

                            encoded = encoded.Substring(comma + 1);

                        }

                        string ext = mime.Contains("video") ? ".mp4" : mime.Contains("png") ? ".png" : mime.Contains("webp") ? ".webp" : ".jpg";

                        string destination = Path.Combine(bulk.targetFolder, SanitizeFileName(bulk.sceneNames[index]) + ext);

                        File.WriteAllBytes(destination, Convert.FromBase64String(encoded));

                        bulk.files[index] = destination;

                        if (!bulk.files.Contains("")) bulk.status = "completed";

                        WriteBulkManifest(bulk);

                    }

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "status", bulk.status }, { "filePath", bulk.files[index] } });

                    return;

                }



                // 3. Universal Enqueue / Generate (Never throws 400 Bad Request, Supports All Languages UTF-8)

                if (path == "/enqueue" || path == "/generate" || path == "/runs" || path == "/agent/generate" || path == "/direct/generate" || path == "/flow_generate")

                {

                    Dictionary<string, object> data = null;

                    if (!string.IsNullOrEmpty(body))

                    {

                        try { data = Json.Deserialize<Dictionary<string, object>>(body); }

                        catch

                        {

                            data = new Dictionary<string, object>();

                            /* Invalid JSON cannot authorize generation. */

                        }

                    }

                    if (data == null) data = new Dictionary<string, object>();



                    if (data.ContainsKey("agent_name") && data["agent_name"] != null)

                        ActiveAgents[Convert.ToString(data["agent_name"])] = DateTime.UtcNow;



                    List<string> prompts;
                    if (!TryGenerationPrompts(data, out prompts)) {
                        WriteJson(res, new { ok=false, error="INVALID_PROMPT: supply prompt or a nonempty prompts array of real text; message and generic placeholders are not accepted." }); return;
                    }
                    string runId = Guid.NewGuid().ToString();

                    JobRecord job = new JobRecord();

                    job.runId = runId;

                    job.projectName = (data.ContainsKey("project_name") && data["project_name"] != null) ? Convert.ToString(data["project_name"]) : "Default_Project";

                    job.sceneId = (data.ContainsKey("scene_id") && data["scene_id"] != null) ? Convert.ToString(data["scene_id"]) : ("scene_" + (Jobs.Count + 1).ToString("D2"));

                    job.timecode = (data.ContainsKey("timecode") && data["timecode"] != null) ? Convert.ToString(data["timecode"]) : "00-00_00-05";

                    string requestedMode = data.ContainsKey("mode") && data["mode"] != null ? Convert.ToString(data["mode"]).ToLowerInvariant() : "";

                    job.mode = path == "/direct/generate" ? "direct" :

                        path == "/agent/generate" ? "agent" :

                        path == "/flow_generate"

                            ? (data.ContainsKey("execution_mode") && data["execution_mode"] != null ? Convert.ToString(data["execution_mode"]).ToLowerInvariant() : (requestedMode == "direct" ? "direct" : "agent"))

                            : (requestedMode.Length > 0 ? requestedMode : "agent");

                    bool forceAgentMode = data.ContainsKey("forceAgentMode") && data["forceAgentMode"] != null && Convert.ToBoolean(data["forceAgentMode"]);

                    bool explicitMode = path == "/direct/generate" || path == "/agent/generate" || path == "/flow_generate" || requestedMode == "direct" || requestedMode == "agent";

                    if (!explicitMode && (prompts.Count >= 3 || forceAgentMode || (job.mode == "direct" && FlowHudAndZipBridge.DirectModeRateLimited))) job.mode = "agent";

                    job.status = "queued";

                    string rawMediaType = null;
                    if (data.ContainsKey("media_type") && data["media_type"] != null) rawMediaType = Convert.ToString(data["media_type"]).Trim().ToLowerInvariant();
                    else if (data.ContainsKey("mediaType") && data["mediaType"] != null) rawMediaType = Convert.ToString(data["mediaType"]).Trim().ToLowerInvariant();
                    else if (requestedMode == "image" || requestedMode == "video") rawMediaType = requestedMode;

                    if (string.IsNullOrEmpty(rawMediaType) || (rawMediaType != "image" && rawMediaType != "video"))
                    {
                        WriteJson(res, new { ok = false, error = "INVALID_MEDIA_TYPE: Explicit 'media_type' must be specified as 'image' or 'video' before generation submit. Silent defaults are disabled." });
                        return;
                    }

                    job.mediaType = rawMediaType;
                    job.requestedModel = data.ContainsKey("model") && data["model"] != null ? Convert.ToString(data["model"]).Trim() : "";
                    if (job.requestedModel.Length > 120 || job.requestedModel.IndexOfAny(new[] {'\r','\n'}) >= 0) {
                        WriteJson(res, new { ok=false, error="INVALID_MODEL: model must be a single line up to 120 characters." }); return;
                    }
                    if (job.mode == "direct" && job.requestedModel.Length > 0) {
                        WriteJson(res, new { ok=false, error="MODEL_SELECTION_UNSUPPORTED: Direct Mode model selection must be set and verified in Flow before submission." }); return;
                    }

                    job.aspectRatio = (data.ContainsKey("aspect_ratio") && data["aspect_ratio"] != null) ? Convert.ToString(data["aspect_ratio"]) : ((data.ContainsKey("aspectRatio") && data["aspectRatio"] != null) ? Convert.ToString(data["aspectRatio"]) : "1:1");

                    job.aspectRatioExplicit = (data.ContainsKey("aspect_ratio") && data["aspect_ratio"] != null && !String.IsNullOrWhiteSpace(Convert.ToString(data["aspect_ratio"]))) || (data.ContainsKey("aspectRatio") && data["aspectRatio"] != null && !String.IsNullOrWhiteSpace(Convert.ToString(data["aspectRatio"])));

                    job.prompt = prompts[0];

                    job.prompts = prompts;

                    job.files = new List<string>();

                    job.skippedScenes = new List<string>();

                    job.agentChatMessages = new List<string>();

                    job.lastAgentReply = "";

                    job.progress = 5;

                    job.message = (DateTime.UtcNow - LastPollHeartbeat).TotalSeconds < 25

                        ? "Queued for connected Flow worker" : "Waiting for a worker heartbeat. Check this run ID before retrying.";

                    job.createdAt = NowUnixMs();

                    job.updatedAt = NowUnixMs();



                    Jobs[runId] = job;

                    bool autoBridgeToStudio = data.ContainsKey("ravix_studio_bridge") && data["ravix_studio_bridge"] != null && Convert.ToBoolean(data["ravix_studio_bridge"]);

                    string bridgeAction = data.ContainsKey("bridge_action") && data["bridge_action"] != null ? Convert.ToString(data["bridge_action"]) : "overlay_top_track";

                    RavixSuite.Cortex.RavixTelepathyEngine.RegisterFlowJob(runId, job.prompt, job.mediaType, job.aspectRatio, autoBridgeToStudio, bridgeAction);



                    // Wake extension long-poll in 0 milliseconds!

                    _jobSignal.Set();



                    Dictionary<string, object> reply = new Dictionary<string, object>();

                    reply["ok"] = true;

                    reply["run_id"] = runId;

                    reply["runId"] = runId;

                    if (path == "/flow_generate") { reply["job_id"] = runId; reply["poll_endpoint"] = "/flow_get_job?job_id=" + runId; reply["ravix_studio_bridge"] = autoBridgeToStudio; }

                    reply["scene_id"] = job.sceneId;

                    reply["project_name"] = job.projectName;

                    reply["mode"] = job.mode;

                    reply["status"] = job.status;

                    reply["prompt_count"] = prompts.Count; reply["prompts"] = prompts;

                    reply["message"] = job.message;

                    WriteJson(res, reply);

                    return;

                }



                // 4. Job Update & Deterministic Scene File Saving + scenes_manifest.json

                if (path == "/job_update" || path == "/complete" || path == "/result")

                {

                    Dictionary<string, object> data = Json.Deserialize<Dictionary<string, object>>(body);

                    string runId = (data != null && data.ContainsKey("runId")) ? Convert.ToString(data["runId"]) : ((data != null && data.ContainsKey("run_id")) ? Convert.ToString(data["run_id"]) : "");

                    JobRecord job = null;

                    if (!string.IsNullOrEmpty(runId) && Jobs.TryGetValue(runId, out job))

                    {

                        lock (job)

                        {

                        if (job.status == "cancelled")

                        {

                            WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "cancelled", true }, { "error", "Job was cancelled by queue reset." } });

                            return;

                        }

                        if (job.status == "completed" || job.status == "failed" || job.status == "stopped")

                        {

                            WriteJson(res, new { ok = true, ignored = true, status = job.status });

                            return;

                        }

                        string nextStatus = data.ContainsKey("status") && data["status"] != null ? Convert.ToString(data["status"]) : job.status;

                        if (data.ContainsKey("progress") && data["progress"] != null) job.progress = Convert.ToInt32(data["progress"]);

                        if(data.ContainsKey("browserPrompt")) job.browserPrompt=Convert.ToString(data["browserPrompt"]);
                        if (data.ContainsKey("message") && data["message"] != null) job.message = Convert.ToString(data["message"]);

                        if (data.ContainsKey("skippedScenes") && data["skippedScenes"] is System.Collections.IEnumerable)

                        {

                            job.skippedScenes = new List<string>();

                            foreach (object skipped in (System.Collections.IEnumerable)data["skippedScenes"])

                                if (skipped != null && job.skippedScenes.Count < job.prompts.Count) job.skippedScenes.Add(Convert.ToString(skipped));

                        }

                        ApplyChatSnapshot(data, job);



                        string projDir = Path.Combine(SaveFolder, SanitizeFileName(job.projectName));

                        Directory.CreateDirectory(projDir);

                        string ext = (job.mediaType == "video") ? ".mp4" : ".jpg";

                        string sceneTag = job.sceneId;
                        if (data.ContainsKey("scene_id") && data["scene_id"] != null && !string.IsNullOrWhiteSpace(Convert.ToString(data["scene_id"])))
                        {
                            sceneTag = Convert.ToString(data["scene_id"]).Trim();
                        }
                        else if (data.ContainsKey("sceneIndex") && data["sceneIndex"] != null)
                        {
                            int sIdx = Convert.ToInt32(data["sceneIndex"]);
                            if (job.prompts != null && sIdx >= 0 && sIdx < job.prompts.Count)
                            {
                                var m = System.Text.RegularExpressions.Regex.Match(job.prompts[sIdx], @"^\s*Scene\s+(\d+)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                sceneTag = m.Success ? ("scene_" + int.Parse(m.Groups[1].Value).ToString("D2")) : ("scene_" + (sIdx + 1).ToString("D2"));
                            }
                        }

                        string cleanScene = SanitizeFileName(sceneTag + "_" + job.timecode);

                        string targetFile = Path.Combine(projDir, cleanScene + "_" + runId.Substring(0, 6) + ext);

                        string savedFile = null;



                        // Save Base64 or Image URL from Extension

                        if (data.ContainsKey("base64Data") && data["base64Data"] != null)

                        {

                            string b64 = Convert.ToString(data["base64Data"]);

                            string mime = "";

                            int comma = b64.IndexOf(',');

                            if (b64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0)

                            {

                                mime = b64.Substring(5, comma - 5).ToLowerInvariant();

                                b64 = b64.Substring(comma + 1);

                            }

                            if (data.ContainsKey("mediaType") && data["mediaType"] != null)

                            {

                                string declared = Convert.ToString(data["mediaType"]).ToLowerInvariant();

                                if (string.IsNullOrEmpty(mime)) mime = declared;

                            }

                            if (mime.Contains("video/") || mime == "video") ext = ".mp4";

                            else if (mime.Contains("image/png")) ext = ".png";

                            else if (mime.Contains("image/webp")) ext = ".webp";

                            // Guard: Prevent saving video thumbnail images as .mp4 files
                            if (job.mediaType == "video" && (mime.Contains("image/") || mime.Contains("jpeg") || mime.Contains("jpg") || mime.Contains("png") || mime.Contains("webp")) && !mime.Contains("video/"))
                            {
                                ext = mime.Contains("png") ? ".png" : (mime.Contains("webp") ? ".webp" : ".jpg");
                                targetFile = Path.Combine(projDir, cleanScene + "_" + runId.Substring(0, 6) + "_thumb" + ext);
                                byte[] tbytes = Convert.FromBase64String(b64);
                                File.WriteAllBytes(targetFile, tbytes);
                                job.message = "Saved video thumbnail preview (awaiting full video MP4): " + targetFile;
                                WriteJson(res, new { ok = true, file = targetFile, is_thumbnail = true });
                                return;
                            }

                            targetFile = Path.Combine(projDir, cleanScene + "_" + runId.Substring(0, 6) +

                                (job.files.Count == 0 ? "" : "_" + (job.files.Count + 1).ToString("D2")) + ext);

                            byte[] bytes = Convert.FromBase64String(b64);

                            File.WriteAllBytes(targetFile, bytes);

                            if (!job.files.Contains(targetFile)) job.files.Add(targetFile);

                            savedFile = targetFile;

                            job.message = "Saved: " + targetFile;

                        }

                        else if (data.ContainsKey("mediaUrl") && data["mediaUrl"] != null)

                        {

                            string mediaUrl = Convert.ToString(data["mediaUrl"]);

                            if (mediaUrl.StartsWith("http"))

                            {

                                try

                                {

                                    // Guard: When job expects video, inspect remote headers/URL to prevent saving image thumbnail as completed video
                                    if (job.mediaType == "video")
                                    {
                                        string declaredMime = data.ContainsKey("mediaType") && data["mediaType"] != null ? Convert.ToString(data["mediaType"]).ToLowerInvariant() : "";
                                        bool isImageSrc = declaredMime.Contains("image/") || mediaUrl.Contains("/asb/") || mediaUrl.EndsWith(".jpg") || mediaUrl.EndsWith(".jpeg") || mediaUrl.EndsWith(".png") || mediaUrl.EndsWith(".webp");
                                        if (isImageSrc && !declaredMime.Contains("video/"))
                                        {
                                            string thumbExt = mediaUrl.EndsWith(".png") ? ".png" : (mediaUrl.EndsWith(".webp") ? ".webp" : ".jpg");
                                            string thumbFile = Path.Combine(projDir, cleanScene + "_" + runId.Substring(0, 6) + "_thumb" + thumbExt);
                                            using (WebClient wc = new WebClient()) { wc.DownloadFile(mediaUrl, thumbFile); }
                                            job.message = "Saved video thumbnail preview (awaiting full video MP4): " + thumbFile;
                                            WriteJson(res, new { ok = true, file = thumbFile, is_thumbnail = true });
                                            return;
                                        }
                                    }

                                    using (WebClient wc = new WebClient())

                                    {

                                        wc.DownloadFile(mediaUrl, targetFile);

                                    }

                                    if (!job.files.Contains(targetFile)) job.files.Add(targetFile);

                                    savedFile = targetFile;

                                    job.message = "Downloaded: " + targetFile;

                                }

                                catch { }

                            }

                        }

                        else if (data.ContainsKey("filePath") && data["filePath"] != null)

                        {

                            string fp = Convert.ToString(data["filePath"]);

                            if (!Path.IsPathRooted(fp) || !File.Exists(fp)) throw new IOException("Downloaded file is missing: " + fp);

                            string actualExt = Path.GetExtension(fp).ToLowerInvariant();

                            if (actualExt != ".jpg" && actualExt != ".jpeg" && actualExt != ".png" && actualExt != ".webp" && actualExt != ".mp4") throw new IOException("Unsupported generated media format.");

                            string mappedFile = Path.Combine(projDir, cleanScene + "_" + runId.Substring(0, 6) + "_" + (job.files.Count + 1).ToString("D2") + actualExt);

                            File.Copy(fp, mappedFile, true);

                            job.files.Add(mappedFile);

                            savedFile = mappedFile;

                        }



                        if (nextStatus == "completed" && job.files.Count == 0)
                        {
                            bool liveReady = data.ContainsKey("liveReady") && Object.Equals(data["liveReady"], true);
                            int observed = 0;
                            if (data.ContainsKey("observedMedia")) Int32.TryParse(Convert.ToString(data["observedMedia"]), out observed);
                            int expected = Math.Max(1, (job.prompts == null ? 1 : job.prompts.Count) - (job.skippedScenes == null ? 0 : job.skippedScenes.Count));
                            if (!liveReady || observed < expected)
                                throw new InvalidDataException("Cannot complete without a saved file or sufficient run-associated live results.");
                        }

                        job.status = nextStatus;

                        if (job.status == "completed") job.progress = 100;

                        job.updatedAt = NowUnixMs();

                        if (!string.IsNullOrEmpty(savedFile))

                            RavixSuite.Cortex.RavixTelepathyEngine.NotifyFlowAssetDownloaded(runId, savedFile, job.prompt);

                        UpdateProjectManifest(projDir, job);

                        }

                    }



                    if (job == null)

                    {

                        res.StatusCode = 404;

                        WriteJson(res, new { ok = false, error = "UNKNOWN_RUN_ID" });

                        return;

                    }

                    Dictionary<string, object> okReply = new Dictionary<string, object>();

                    okReply["ok"] = true;

                    if (job != null && !string.IsNullOrEmpty(runId) && Jobs.ContainsKey(runId))

                    {

                        okReply["files"] = job.files;

                        if (job.files.Count > 0) okReply["filePath"] = job.files[job.files.Count - 1];

                    }

                    WriteJson(res, okReply);

                    return;

                }



                if (path == "/queue/reset")

                {

                    if (req.HttpMethod != "POST")

                    {

                        res.StatusCode = 405;

                        WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "error", "POST required" } });

                        return;

                    }

                    List<string> cancelled = new List<string>();

                    lock (JobClaimLock)

                    {

                        foreach (JobRecord item in Jobs.Values)

                        {

                            if (item.status != "queued" && item.status != "running") continue;

                            item.status = "cancelled";

                            item.message = "Cancelled by queue reset. A request already accepted by Google Flow may still finish there.";

                            item.updatedAt = NowUnixMs();

                            cancelled.Add(item.runId);

                        }

                    }

                    _jobSignal.Set();

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "cancelled", cancelled.Count }, { "runIds", cancelled } });

                    return;

                }



                if (path == "/jobs")

                {

                    WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "jobs", new List<JobRecord>(Jobs.Values) } });

                    return;

                }

                // 5. Job Status Check

                if (path == "/job_status")

                {

                    string runId = req.QueryString["run_id"] ?? req.QueryString["runId"];

                    JobRecord target = null;

                    if (!string.IsNullOrEmpty(runId))

                    {

                        Jobs.TryGetValue(runId, out target);

                    }

                    else

                    {

                        foreach (JobRecord j in Jobs.Values)

                        {

                            if (target == null || j.createdAt > target.createdAt) target = j;

                        }

                    }



                    if (target == null)

                    {

                        Dictionary<string, object> idle = new Dictionary<string, object>();

                        idle["ok"] = true;

                        idle["status"] = "idle";

                        idle["message"] = "No active jobs";

                        WriteJson(res, idle);

                    }

                    else

                    {

                        WriteJson(res, target);

                    }

                    return;

                }



                if (path == "/mcp_ping")

                {

                    LastMcpHeartbeat = DateTime.UtcNow;

                    string ag = req.QueryString["agent"];

                    if (!string.IsNullOrEmpty(ag)) ActiveAgents[ag] = DateTime.UtcNow;

                    WriteJson(res, new Dictionary<string, object> { { "ok", true } });

                    return;

                }



                if ((path == "/" || path == "") && req.HttpMethod == "GET" && (req.Headers["Accept"] ?? "").Contains("text/html"))

                {

                    res.Redirect("/dashboard");

                    res.Close();

                    return;

                }



                WriteJson(res, new Dictionary<string, object> { { "ok", true }, { "ready", true } });

            }

            catch (Exception ex)

            {

                try { WriteJson(res, new Dictionary<string, object> { { "ok", false }, { "error", ex.Message } }); }

                catch (Exception replyError) { LogHubFailure("HTTP error reply failed: " + replyError.Message); }

            }

        }



        private static JobRecord ClaimNextQueuedJob()

        {

            lock (JobClaimLock)

            {

                long now = NowUnixMs();

                foreach (JobRecord job in Jobs.Values)

                {

                    if (job.status != "running" || job.progress != 10 || now - job.updatedAt < 25000) continue;

                    if (job.dispatchAttempts >= 2)

                    {

                        job.status = "failed";

                        job.message = "Flow extension claimed the job twice but did not acknowledge it; reload the browser extension.";

                    }

                    else

                    {

                        job.status = "queued";

                        job.message = "Retrying after Flow extension lost the claim.";

                    }

                    job.updatedAt = now;

                }

                JobRecord next = null;

                foreach (JobRecord job in Jobs.Values)

                    if (job.status == "queued" && (next == null || job.createdAt < next.createdAt)) next = job;

                if (next == null) return null;

                next.status = "running";

                next.progress = 10;

                next.dispatchAttempts++;

                next.message = "Claimed by extension; preparing Flow page...";

                next.updatedAt = NowUnixMs();

                return next;

            }

        }



        private static void ApplyChatSnapshot(Dictionary<string, object> data, JobRecord job)

        {

            if (data == null) return;

            if (data.ContainsKey("agentChatMessages") && data["agentChatMessages"] is System.Collections.IEnumerable)

            {

                List<string> messages = new List<string>();

                foreach (object item in (System.Collections.IEnumerable)data["agentChatMessages"])

                    if (item != null) messages.Add(Convert.ToString(item));

                LastAgentChatMessages = messages;

                if (job != null) job.agentChatMessages = messages;

            }

            if (data.ContainsKey("lastAgentReply") && data["lastAgentReply"] != null)

            {

                LastAgentReply = Convert.ToString(data["lastAgentReply"]);

                if (job != null) job.lastAgentReply = LastAgentReply;

            }

            if (data.ContainsKey("hasError") && data["hasError"] != null)

            {

                LastAgentHasError = Convert.ToBoolean(data["hasError"]);

                if (job != null) job.hasError = LastAgentHasError;

            }

            if (data.ContainsKey("generatedCardCount") && data["generatedCardCount"] != null)

            {

                LastGeneratedCardCount = Convert.ToInt32(data["generatedCardCount"]);

                if (job != null) job.generatedCardCount = LastGeneratedCardCount;

            }

            if (data.ContainsKey("agentChatOpen") && data["agentChatOpen"] != null)

            {

                LastAgentChatOpen = Convert.ToBoolean(data["agentChatOpen"]);

                if (job != null) job.agentChatOpen = LastAgentChatOpen;

            }

        }



        private static void UpdateProjectManifest(string projDir, JobRecord job)

        {

            try

            {

                string manifestPath = Path.Combine(projDir, "scenes_manifest.json");

                List<JobRecord> allProjectJobs = new List<JobRecord>();

                foreach (JobRecord j in Jobs.Values)

                {

                    if (string.Equals(j.projectName, job.projectName, StringComparison.OrdinalIgnoreCase))

                        allProjectJobs.Add(j);

                }

                allProjectJobs.Sort(delegate(JobRecord a, JobRecord b) { return string.Compare(a.sceneId, b.sceneId, StringComparison.Ordinal); });

                File.WriteAllText(manifestPath, Json.Serialize(allProjectJobs), Encoding.UTF8);

            }

            catch { }

        }



        private static void WriteBulkManifest(BulkDownloadRecord bulk)

        {

            List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();

            for (int i = 0; i < bulk.sceneNames.Count; i++)

                entries.Add(new Dictionary<string, object> {

                    { "scene_id", bulk.sceneNames[i] },

                    { "prompt", i < bulk.prompts.Count ? bulk.prompts[i] : "" },

                    { "filePath", i < bulk.files.Count ? bulk.files[i] : "" }

                });

            File.WriteAllText(Path.Combine(bulk.targetFolder, "scenes_manifest.json"), Json.Serialize(entries), Encoding.UTF8);

        }



        private static string SanitizeFileName(string name)

        {

            if (string.IsNullOrEmpty(name)) return "scene";

            foreach (char c in Path.GetInvalidFileNameChars())

                name = name.Replace(c, '_');

            return name.Replace(' ', '_').Replace(':', '-');

        }



        private static int CountActiveJobs()

        {

            int c = 0;

            foreach (JobRecord j in Jobs.Values)

                if (j.status == "queued" || j.status == "running") c++;

            return c;

        }



        private static void WriteText(HttpListenerResponse res, string value)

        {

            byte[] bytes = Encoding.UTF8.GetBytes(value);

            res.StatusCode = 200;

            res.ContentType = "text/plain; charset=utf-8";

            res.ContentLength64 = bytes.Length;

            res.OutputStream.Write(bytes, 0, bytes.Length);

            res.Close();

        }



        private static void WriteJson(HttpListenerResponse res, object obj)

        {

            byte[] buf = Encoding.UTF8.GetBytes(Json.Serialize(obj));

            try {

                res.StatusCode = 200;

                res.ContentType = "application/json; charset=utf-8";

                res.ContentLength64 = buf.Length;

                res.OutputStream.Write(buf, 0, buf.Length);

                res.Close();

            }

            catch (HttpListenerException) { try { res.Abort(); } catch { } }

            catch (IOException) { try { res.Abort(); } catch { } }

            catch (ObjectDisposedException) { }

            catch (InvalidOperationException) { try { res.Abort(); } catch { } }

        }



        // Unified STDIO MCP Host (Works for Codex, Antigravity, and Claude Simultaneously)

        public static void RunMcpStdioHost(string agentHint)

        {

            StreamReader mcpInput = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));

            McpOutput = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));

            McpOutput.AutoFlush = true;

            // The persistent daemon owns port 17841; MCP stdio probes never own the HTTP listener.



            string currentAgent = string.IsNullOrEmpty(agentHint) ? "Codex" : agentHint;

            HttpGet(BaseUrl + "/mcp_ping?agent=" + Uri.EscapeDataString(currentAgent));



            string line;

            while ((line = mcpInput.ReadLine()) != null)

            {

                try { File.AppendAllText(@"C:\Users\ranja\AppData\Local\RAVIX\mcp-debug.log", DateTime.UtcNow.ToString("o") + " [IN] " + line + "\r\n"); } catch {}

                if (string.IsNullOrWhiteSpace(line)) continue;

                try

                {

                    Dictionary<string, object> msg = Json.Deserialize<Dictionary<string, object>>(line);

                    string method = (msg != null && msg.ContainsKey("method")) ? Convert.ToString(msg["method"]) : "";

                    object id = (msg != null && msg.ContainsKey("id")) ? msg["id"] : null;



                    if (method == "initialize" || method == "server/discover")

                    {

                        try

                        {

                            Dictionary<string, object> prms = msg.ContainsKey("params") ? msg["params"] as Dictionary<string, object> : null;

                            Dictionary<string, object> cInfo = (prms != null && prms.ContainsKey("clientInfo")) ? prms["clientInfo"] as Dictionary<string, object> : null;

                            if (cInfo != null && cInfo.ContainsKey("name") && cInfo["name"] != null)

                            {

                                string rawName = Convert.ToString(cInfo["name"]);

                                if (rawName.IndexOf("claude", StringComparison.OrdinalIgnoreCase) >= 0) currentAgent = "Claude";

                                else if (rawName.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0 || rawName.IndexOf("gemini", StringComparison.OrdinalIgnoreCase) >= 0) currentAgent = "Antigravity";

                                else if (rawName.IndexOf("codex", StringComparison.OrdinalIgnoreCase) >= 0 || rawName.IndexOf("openai", StringComparison.OrdinalIgnoreCase) >= 0) currentAgent = "Codex";

                                else currentAgent = rawName;

                            }

                        }

                        catch { }



                        HttpGet(BaseUrl + "/mcp_ping?agent=" + Uri.EscapeDataString(currentAgent));



                        Dictionary<string, object> r = new Dictionary<string, object>();

                        r["protocolVersion"] = "2024-11-05";

                        r["capabilities"] = new Dictionary<string, object> { { "tools", new Dictionary<string, object>() } };

                        r["serverInfo"] = new Dictionary<string, object> { { "name", "ravix" }, { "version", VersionManager.CurrentVersion } };
                        r["instructions"] = "Start with tools/list and ravix_tool_catalog. Search by task, inspect the returned input schema and tool guide, then use the matching tool. Catalog reports actual registered MCP tools; Premiere catalog provides its separate commands. For standalone footage cutting use ravix_workflow clip_guide; no voiceover required.";

                        SendMcpResponse(id, r);

                    }

                    else if (method == "ping")

                    {

                        SendMcpResponse(id, new Dictionary<string, object>());

                    }

                    else if (method == "resources/list")

                    {

                        SendMcpResponse(id, new Dictionary<string, object> { { "resources", new object[0] } });

                    }

                    else if (method == "prompts/list")

                    {

                        SendMcpResponse(id, new Dictionary<string, object> { { "prompts", new object[0] } });

                    }

                    else if (method == "tools/list")

                    {

                        Dictionary<string, object> promptProp = new Dictionary<string, object>();

                        promptProp["prompt"] = new Dictionary<string, object> { { "type", "string" }, { "description", "Prompt in any language (Hindi/English/etc.) sent as-is to Google Flow" } };

                        promptProp["prompts"] = new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "string" } } } };

                        promptProp["mode"] = new Dictionary<string, object> { { "type", "string" }, { "description", "agent by default; direct only on explicit request" } };

                        promptProp["model"] = new Dictionary<string, object> { { "type", "string" }, { "description", "Exact user-requested model; omit if unspecified. Agent Mode verifies Flow before credit approval." } };

                        promptProp["media_type"] = new Dictionary<string, object> { { "type", "string" }, { "description", "image or video" } };

                        promptProp["aspect_ratio"] = new Dictionary<string, object> { { "type", "string" }, { "description", "1:1, 16:9, or 9:16" } };

                        promptProp["scene_id"] = new Dictionary<string, object> { { "type", "string" }, { "description", "Scene identifier e.g. scene_01 for exact file mapping" } };

                        promptProp["timecode"] = new Dictionary<string, object> { { "type", "string" }, { "description", "Audio timecode range e.g. 00-00_00-04" } };

                        promptProp["project_name"] = new Dictionary<string, object> { { "type", "string" }, { "description", "Project folder name under RAVIX Outputs" } };



                        object[] tools = new object[]

                        {

                            new Dictionary<string, object> {

                                { "name", "flow_production_start" },

                                { "description", "Legacy parallel production. For aligned video projects use ravix_workflow instead: it enforces alignment before scene media and review before handoff." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "script", new Dictionary<string, object> { { "type", "string" } } },

                                    { "voiceover_path", new Dictionary<string, object> { { "type", "string" } } },

                                    { "project_name", new Dictionary<string, object> { { "type", "string" } } },

                                    { "media_type", new Dictionary<string, object> { { "type", "string" } } },

                                    { "preview_only", new Dictionary<string, object> { { "type", "boolean" } } },

                                    { "production_id", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "script" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_production_status" },

                                { "description", "Read parallel visual queue and voiceover alignment status for a production" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "production_id", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "production_id" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_guide" },

                                { "description", "Read the maintained RAVIX Flow and Google Flow guide for navigation, settings, batches, or troubleshooting. Simple explicit image generation can use flow_generate or flow_agent_generate immediately." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_hud_state" },

                                { "description", "Read compact live Google Flow HUD state without a screenshot" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_instant_action" },

                                { "description", "Queue a Flow action; poll action_id with this same tool. Start with flow_guide. inspect_ui lists visible controls, values and checked states. open_section takes a category section ID in targetId (see flow_guide). click_target, set_target, set_checked and scroll_target require a fresh returned targetId. set_checked value is true/false; scroll_target value is up/down. set_target edits text but does not submit. For download_selected_zip supply explicit indices and expected_names from a fresh HUD. Never resubmit generation solely because capture timed out." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "action", new Dictionary<string, object> { { "type", "string" } } },

                                    { "action_id", new Dictionary<string, object> { { "type", "string" } } },

                                    { "targetId", new Dictionary<string, object> { { "type", "string" } } },

                                    { "value", new Dictionary<string, object> { { "type", "string" } } },

                                    { "mode", new Dictionary<string, object> { { "type", "string" } } },

                                    { "forceAgentMode", new Dictionary<string, object> { { "type", "boolean" } } },

                                    { "indices", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "integer" } } } } },

                                    { "expected_names", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "string" } } } } },

                                    { "scenes", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "string" } } } } }

                                } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_extract_zip" },

                                { "description", "Extract the latest recent Flow ZIP into a folder under RAVIX Outputs" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "downloadsDir", new Dictionary<string, object> { { "type", "string" } } },

                                    { "targetDir", new Dictionary<string, object> { { "type", "string" } } }

                                } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_open_ui_window" },

                                { "description", "Open and focus the RAVIX desktop window only when explicitly requested" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_status" },

                                { "description", "Check live status of the RAVIX desktop hub, connected AI agents, RAVIX Flow extension, browser profile, and Google Flow tab" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_generate" },

                                { "description", "Queue RAVIX Flow generation in Agent Mode by default (Direct Mode only on explicit request). Explicit media_type ('image' or 'video') is required before submission. Record run_id and poll flow_get_job." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", promptProp }, { "required", new[] { "media_type" } }, { "anyOf", new object[]{ new { required=new[]{"prompt"} },new { required=new[]{"prompts"} } } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_agent_generate" },

                                { "description", "Immediately queue RAVIX Flow Agent Mode generation. Explicit media_type ('image' or 'video') is required before submission. For image pass media_type=image, for video pass media_type=video; record run_id and poll flow_get_job." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", promptProp }, { "required", new[] { "media_type" } }, { "anyOf", new object[]{ new { required=new[]{"prompt"} },new { required=new[]{"prompts"} } } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_smart_generate" },

                                { "description", "Use Agent Mode by default for any prompt count; use mode=direct only when requested. Explicit media_type ('image' or 'video') is required before submission. Optionally queue an exact named consistency reference first." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "prompt", new Dictionary<string, object> { { "type", "string" } } },

                                    { "prompts", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "string" } } } } },

                                    { "media_type", new Dictionary<string, object> { { "type", "string" }, { "description", "Explicit 'image' or 'video' required" } } },

                                    { "aspect_ratio", new Dictionary<string, object> { { "type", "string" } } },

                                    { "scene_id", new Dictionary<string, object> { { "type", "string" } } },

                                    { "project_name", new Dictionary<string, object> { { "type", "string" } } },

                                    { "reference_asset_name", new Dictionary<string, object> { { "type", "string" } } },

                                    { "source_tab", new Dictionary<string, object> { { "type", "string" } } },

                                    { "forceAgentMode", new Dictionary<string, object> { { "type", "boolean" } } },
                                    { "mode", new Dictionary<string, object> { { "type", "string" }, { "description", "agent by default; direct only on explicit request" } } }

                                } }, { "required", new[] { "media_type" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_tag_asset" },

                                { "description", "Attach an existing Flow asset by exact name from card_menu, all, images, characters, or uploads" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "source_tab", new Dictionary<string, object> { { "type", "string" } } },

                                    { "asset_name", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "asset_name" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_rename_asset" },

                                { "description", "Rename a Flow asset card using More, Rename, and Save" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "asset_name", new Dictionary<string, object> { { "type", "string" } } },

                                    { "new_name", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "asset_name", "new_name" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_asset_action_status" },

                                { "description", "Check a queued tag or rename action by action_id" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "action_id", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "action_id" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_agent_status" },

                                { "description", "RAVIX Flow (Google Flow Image/Video Generator): get job status and downloaded file path. The response includes the RAVIX Studio timeline handoff hint." },

                                { "inputSchema", new Dictionary<string, object> {

                                    { "type", "object" },

                                    { "properties", new Dictionary<string, object> {

                                        { "run_id", new Dictionary<string, object> { { "type", "string" } } }

                                    }}

                                }}

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_get_job" },

                                { "description", "RAVIX Flow (Google Flow Image/Video Generator): get job result and file path, with the RAVIX Studio Premiere handoff hint." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "run_id", new Dictionary<string, object> { { "type", "string" } } }

                                } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_agent_chat_sync" },

                                { "description", "Read live Google Flow Agent chat, failures and card count; optionally send a chat message" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" },

                                    { "properties", new Dictionary<string, object> {

                                        { "run_id", new Dictionary<string, object> { { "type", "string" } } },

                                        { "message", new Dictionary<string, object> { { "type", "string" } } }

                                    } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "premiere_install_cep_bridge" },

                                { "description", "Install the local Premiere Pro CEP bridge" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "premiere_export_xml_srt" },

                                { "description", "Generate XML, SRT and JSX timeline package for a project folder" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> { { "project_dir", new Dictionary<string, object> { { "type", "string" } } } } }, { "required", new string[] { "project_dir" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "premiere_same_edit_timeline" },

                                { "description", "RAVIX Studio editable timeline workflow. Trigger when the user says 'Premiere Pro mein same to same edit mode timeline par set karo' or asks for every video element to be editable. Call mode=guide first to read the workflow and schema, create its manifest from render assets, then call mode=plan followed by mode=apply. Detects reference-video fps and frame size, synchronizes the active original sequence, places separate image clips with zoom/color/fades, voiceover and native editable SRT captions, verifies and saves. Never resend apply blindly after a partial failure." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "manifest_path", new Dictionary<string, object> { { "type", "string" } } },

                                    { "mode", new Dictionary<string, object> { { "type", "string" }, { "enum", new string[] { "guide", "plan", "apply" } } } }

                                } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "premiere_live_command" },

                                { "description", "RAVIX Studio (Adobe Premiere Pro Direct Timeline Bridge - 127.0.0.1:17841). CRITICAL: Always use RAVIX Studio (127.0.0.1:17841) for ANY Premiere Pro task. Use the direct bridge; do not scan AppData or use Computer Use. Never create Premiere project or sequence backups. Edit the active original timeline directly. Undo/Redo supports up to 6 tracked edits (static Motion/Opacity, still-image inserts); other operations need native history when available. Access it via PremiereGodV7.history('undo'), history('redo'), or history('status'); not every operation is undoable. Report nested failures rather than claiming success." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> { { "command", new Dictionary<string, object> { { "type", "string" } } }, { "script", new Dictionary<string, object> { { "type", "string" } } } } }, { "required", new string[] { "command", "script" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_self_heal_diagnose" },

                                { "description", "Read compact text diagnostics for the Hub and self-heal engine" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object>() } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_self_heal_backup" },

                                { "description", "Back up an application file before a surgical repair" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> { { "file_path", new Dictionary<string, object> { { "type", "string" } } } } }, { "required", new string[] { "file_path" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_self_heal_commit" },

                                { "description", "Record a changed, verified repair after a pre-heal backup" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "component", new Dictionary<string, object> { { "type", "string" } } },

                                    { "file_path", new Dictionary<string, object> { { "type", "string" } } },

                                    { "cause", new Dictionary<string, object> { { "type", "string" } } },

                                    { "fix", new Dictionary<string, object> { { "type", "string" } } },

                                    { "verified", new Dictionary<string, object> { { "type", "boolean" } } }

                                } }, { "required", new string[] { "file_path", "verified" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_propose_feature" },

                                { "description", "Record a feature proposal pending user approval" },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" }, { "properties", new Dictionary<string, object> {

                                    { "title", new Dictionary<string, object> { { "type", "string" } } },

                                    { "reason", new Dictionary<string, object> { { "type", "string" } } }

                                } }, { "required", new string[] { "title" } } } }

                            },

                            new Dictionary<string, object> {

                                { "name", "flow_download_all_scenes" },

                                { "description", "Download project visuals to an exact folder. Supply indices in scene_names order for uncaptured cards; do not infer order from the project title. Poll bulk_id for pending capture." },

                                { "inputSchema", new Dictionary<string, object> { { "type", "object" },

                                    { "properties", new Dictionary<string, object> {

                                        { "project_name", new Dictionary<string, object> { { "type", "string" } } },

                                        { "target_folder", new Dictionary<string, object> { { "type", "string" } } },

                                        { "scene_names", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "string" } } } } },

                                        { "bulk_id", new Dictionary<string, object> { { "type", "string" } } },

                                        { "indices", new Dictionary<string, object> { { "type", "array" }, { "items", new Dictionary<string, object> { { "type", "integer" } } } } }

                                    } } } }

                            }

                        };

                        var extended = new List<object>(tools);
                        extended.Add(new {name="ravix_premiere_catalog",description="Search and invoke the imported Premiere command catalog through RAVIX Studio. Use action catalog to discover names; action call accepts name and arguments. Results retain upstream limitations; check nested success and never retry an uncertain mutation blindly.",inputSchema=new {type="object",properties=new {action=new {type="string", @enum=new[]{"catalog","call"}},name=new {type="string"},args=new {type="object",additionalProperties=true}},required=new[]{"action"}}});

                        extended.Add(new {name="ravix_workflow",description="RAVIX durable video workflow for Antigravity and Codex. Call current to read the selected UI project or synced draft, then guide and scene_profile; resume via list/status/next. Drafts are not yet production projects. Core Scene Breakdown Example 1 uses short semantic visual beats. Never show scene/page numbers in rendered video unless requested. Mutations need request_id; poll returned job_id with action=job. Three narrated project modes: ai_video, named_clips, footage_edit. For standalone footage extraction without voiceover call clip_guide, clip_probe and clip_cut; visually inspect source ranges and outputs.",inputSchema=new {type="object",properties=new {action=new{type="string"},project=new{type="string"},sequence=new{type="string"},video_track=new{type="integer"},audio_track=new{type="integer"},run_id=new{type="string"},job_id=new{type="string"},request_id=new{type="string"},fps=new{type="number"},size=new{type="array",items=new{type="integer"}},mode=new{type="string"},name=new{type="string"},audio=new{type="string"},script=new{type="string"},clips=new{type="array",items=new{type="string"}},scenes=new{type="array",items=new{type="object"}},data=new{type="object"}},required=new[]{"action"}}});

                        extended.Add(new {name="ravix_hyperframes",description="RAVIX Motion Studio: control embedded HyperFrames editor and editable local video projects. Call guide first. Read files/history before changes. Actions configure/register/create/write_file/import_asset/preview/check/snapshot/timeline/render/stop_preview require unique request_id; poll job_id. Write requires expected_sha256 from read_file. Use RAVIX Flow for generated media. Render completion is not visual/audio review approval.",inputSchema=new {type="object",properties=new {action=new {type="string",@enum=new[]{"guide","status","configure","list","register","create","files","read_file","write_file","import_asset","preview","stop_preview","check","snapshot","timeline","history","render","desktop_open","job"}},project_id=new {type="string"},request_id=new {type="string"},job_id=new {type="string"},data=new {type="object",additionalProperties=true}},required=new[]{"action"}}});

                        extended.Add(new { name="ravix_tesseract", description="RAVIX private local editing/rendering engine. Call action=guide first. status is read-only. install downloads pinned engine; verify renders a real check. command executes CLI args, plan/build use an absolute manifest_path. Mutations require unique request_id; poll action=job with job_id. Do not resubmit uncertain jobs. Native advanced effects are editable in Tesseract; Premiere handoff must pass the existing same-edit plan and report unsupported effects.", inputSchema=new { type="object", properties=new { action=new {type="string", @enum=new[]{"status","guide","install","verify","command","plan","build","job"}}, request_id=new{type="string"}, job_id=new{type="string"}, args=new{type="array",items=new{type="string"}}, working_directory=new{type="string"}, manifest_path=new{type="string"} }, required=new[]{"action"} } });

                        extended.Add(new {name="ravix_speech",description="Control the existing Google Speech Generation extension through its local browser bridge. For explicitly authorized generation enqueue setup_and_run with the turns payload: it verifies setup and clicks Run once in one job. Poll that job by ID, then download and verify before the next batch. Use setup_screenplay only for setup without running. A timeout is an unknown state: inspect the same job rather than repeating generation. This uses the signed-in AI Studio browser, not an API key.",inputSchema=new {type="object",properties=new {action=new {type="string",@enum=new[]{"guide","status","enqueue","job"}},command=new {type="string"},job_id=new {type="string"},payload=new {type="object",additionalProperties=true}},required=new[]{"action"}}});

                        extended.Add(new {name="ravix_download_media",description="Unified Quad-Engine media ingestion system (yt-dlp + curl_cffi + gallery-dl + FFmpeg). Downloads videos, photos, galleries, and audio with automatic anti-bot and Cloudflare JA3 bypass and muxing. Saves to Downloads or specified folder.",inputSchema=new {type="object",properties=new {url=new {type="string",description="Single URL or newline-separated list of media URLs to download"},output_dir=new {type="string",description="Optional directory to save downloads (defaults to Downloads)"},media_type=new {type="string",@enum=new[]{"auto","video","image"},description="Ingestion mode: auto (smart routing), video (yt-dlp), image (curl_cffi/gallery-dl)"}},required=new[]{"url"}}});
                        extended.Add(new {name="ravix_tool_catalog",description="Search the live registered RAVIX MCP tools by name or purpose; returns descriptions and input schemas. Use an empty query for all tools. For detailed Premiere commands use ravix_premiere_catalog; read each selected tool's guide before use.",inputSchema=new {type="object",properties=new {query=new {type="string",description="Optional words from a task, tool name or description"}}}});
                        mcpCatalog = Json.Serialize(extended);
                        SendMcpResponse(id, new Dictionary<string, object> { { "tools", extended } });

                    }

                    else if (method == "tools/call")

                    {

                        HttpGet(BaseUrl + "/mcp_ping?agent=" + Uri.EscapeDataString(currentAgent));

                        Dictionary<string, object> prms = msg["params"] as Dictionary<string, object>;

                        string toolName = (prms != null && prms.ContainsKey("name")) ? Convert.ToString(prms["name"]) : "";

                        Dictionary<string, object> args = (prms != null && prms.ContainsKey("arguments")) ? prms["arguments"] as Dictionary<string, object> : new Dictionary<string, object>();

                        if (args == null) args = new Dictionary<string, object>();

                        args["agent_name"] = currentAgent;



                        string resultJson = "{}";

                        if (toolName == "ravix_download_media") {
                            string url = args.ContainsKey("url") ? Convert.ToString(args["url"]) : "";
                            string outDir = args.ContainsKey("output_dir") ? Convert.ToString(args["output_dir"]) : SaveFolder;
                            string mediaType = args.ContainsKey("media_type") ? Convert.ToString(args["media_type"]) : "auto";
                            if (string.IsNullOrEmpty(url)) {
                                resultJson = Json.Serialize(new { ok = false, error = "Missing 'url' parameter" });
                            } else {
                                string scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools", "ravix_media_downloader.py");
                                var psi = new ProcessStartInfo("python.exe", "-X utf8 \"" + scriptPath + "\" \"" + url + "\" \"" + outDir + "\" " + mediaType);
                                psi.UseShellExecute = false;
                                psi.CreateNoWindow = true;
                                psi.RedirectStandardOutput = true;
                                psi.RedirectStandardError = true;
                                psi.StandardOutputEncoding = Encoding.UTF8;
                                using (var p = Process.Start(psi)) {
                                    resultJson = p.StandardOutput.ReadToEnd();
                                    p.WaitForExit();
                                }
                            }
                        }
                        else if (toolName == "ravix_tool_catalog") {
                            var catalog = Json.DeserializeObject(mcpCatalog) as object[];
                            string query = args.ContainsKey("query") ? Convert.ToString(args["query"]).Trim() : "";
                            var matches = new List<object>();
                            if (catalog != null) foreach (object entry in catalog) {
                                var item = entry as Dictionary<string,object>;
                                if (item == null) continue;
                                string haystack = Convert.ToString(item["name"]) + " " + Convert.ToString(item["description"]);
                                bool found = query.Length == 0;
                                foreach (string term in query.Split(new[]{' '}, StringSplitOptions.RemoveEmptyEntries))
                                    if (haystack.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) found = true;
                                if (found) matches.Add(item);
                            }
                            resultJson=Json.Serialize(new {ok=true, count=matches.Count, tools=matches, note="Live registered MCP tools only. For Premiere's separately imported command catalog use ravix_premiere_catalog. Call tool guides for detailed contracts; external integrations need their own discovery."});
                        }
                        else if (toolName == "ravix_speech") { resultJson = SpeechAdapter(args); }

                        else if (toolName == "ravix_premiere_catalog") { resultJson = RunPremiereCatalogAdapter(args); }

                        else if (toolName == "ravix_workflow") { resultJson=HttpPost(BaseUrl+"/workflow",Json.Serialize(args)); }

                        else if (toolName == "ravix_hyperframes") { resultJson = HttpPost(BaseUrl + "/hyperframes", Json.Serialize(args)); }

                        else if (toolName == "ravix_tesseract") { resultJson = HttpPost(BaseUrl + "/tesseract", Json.Serialize(args)); }

                        else if (toolName == "flow_production_start")

                        {

                            resultJson = HttpPost(BaseUrl + "/production/start", Json.Serialize(args));

                        }

                        else if (toolName == "flow_production_status")

                        {

                            resultJson = HttpGet(BaseUrl + "/production/status?production_id=" + Uri.EscapeDataString(args.ContainsKey("production_id") ? Convert.ToString(args["production_id"]) : ""));

                        }

                        else if (toolName == "flow_guide")

                        {

                            resultJson = HttpGet(BaseUrl + "/flow_guide");

                        }

                        else if (toolName == "flow_hud_state")

                        {

                            resultJson = HttpGet(BaseUrl + "/hud_state");

                        }

                        else if (toolName == "flow_instant_action")

                        {

                            resultJson = args.ContainsKey("action_id") ?

                                HttpGet(BaseUrl + "/flow_instant_action/status?action_id=" + Uri.EscapeDataString(Convert.ToString(args["action_id"]))) :

                                HttpPost(BaseUrl + "/flow_instant_action", Json.Serialize(args));

                        }

                        else if (toolName == "flow_extract_zip")

                        {

                            resultJson = HttpPost(BaseUrl + "/extract_flow_zip", Json.Serialize(args));

                        }

                        else if (toolName == "flow_open_ui_window")

                        {

                            resultJson = HttpPost(BaseUrl + "/show_ui", "{}");

                        }

                        else if (toolName == "flow_status")

                        {

                            resultJson = HttpGet(BaseUrl + "/status");

                        }

                        else if (toolName == "flow_generate")

                        {

                            string mtype = args.ContainsKey("media_type") && args["media_type"] != null ? Convert.ToString(args["media_type"]).Trim().ToLowerInvariant() : "";
                            if (string.IsNullOrEmpty(mtype) || (mtype != "image" && mtype != "video")) throw new ArgumentException("INVALID_MEDIA_TYPE: Explicit 'media_type' must be specified as 'image' or 'video' before generation submit. Silent defaults are disabled.");

                            args["mode"] = args.ContainsKey("mode") && String.Equals(Convert.ToString(args["mode"]), "direct", StringComparison.OrdinalIgnoreCase) ? "direct" : "agent";

                            resultJson = HttpPost(BaseUrl + "/enqueue", Json.Serialize(args));

                        }

                        else if (toolName == "flow_agent_generate")

                        {

                            string mtype = args.ContainsKey("media_type") && args["media_type"] != null ? Convert.ToString(args["media_type"]).Trim().ToLowerInvariant() : "";
                            if (string.IsNullOrEmpty(mtype) || (mtype != "image" && mtype != "video")) throw new ArgumentException("INVALID_MEDIA_TYPE: Explicit 'media_type' must be specified as 'image' or 'video' before generation submit. Silent defaults are disabled.");

                            args["mode"] = "agent";

                            resultJson = HttpPost(BaseUrl + "/enqueue", Json.Serialize(args));

                        }

                        else if (toolName == "flow_smart_generate")

                        {

                            string mtype = args.ContainsKey("media_type") && args["media_type"] != null ? Convert.ToString(args["media_type"]).Trim().ToLowerInvariant() : "";
                            if (string.IsNullOrEmpty(mtype) || (mtype != "image" && mtype != "video")) throw new ArgumentException("INVALID_MEDIA_TYPE: Explicit 'media_type' must be specified as 'image' or 'video' before generation submit. Silent defaults are disabled.");

                            List<string> validated;
                            if(!TryGenerationPrompts(args,out validated)) throw new ArgumentException("INVALID_PROMPT: supply prompt or prompts before requesting generation.");
                            int count = 0;

                            if (args.ContainsKey("prompts") && args["prompts"] is System.Collections.IEnumerable && !(args["prompts"] is string))

                                foreach (object promptItem in (System.Collections.IEnumerable)args["prompts"])

                                    if (promptItem != null && !string.IsNullOrWhiteSpace(Convert.ToString(promptItem))) count++;

                            bool forceAgent = args.ContainsKey("forceAgentMode") && args["forceAgentMode"] != null && Convert.ToBoolean(args["forceAgentMode"]);

                            args["mode"] = args.ContainsKey("mode") && String.Equals(Convert.ToString(args["mode"]), "direct", StringComparison.OrdinalIgnoreCase) ? "direct" : "agent";

                            string reference = args.ContainsKey("reference_asset_name") ? Convert.ToString(args["reference_asset_name"]) : "";

                            if (!string.IsNullOrWhiteSpace(reference))

                            {

                                Dictionary<string, object> tag = new Dictionary<string, object> {

                                    { "action", "tag" }, { "asset_name", reference },

                                    { "source_tab", args.ContainsKey("source_tab") ? args["source_tab"] : "all" } };

                                string tagReply = HttpPost(BaseUrl + "/asset_action", Json.Serialize(tag));

                                Dictionary<string, object> tagStatus = Json.Deserialize<Dictionary<string, object>>(tagReply);

                                if (tagStatus == null || !tagStatus.ContainsKey("ok") || !Convert.ToBoolean(tagStatus["ok"]))

                                {

                                    resultJson = tagReply;

                                }

                                else

                                {

                                    string jobReply = EnqueueSmartJobs(args, count);

                                    Dictionary<string, object> jobStatus = Json.Deserialize<Dictionary<string, object>>(jobReply);

                                    jobStatus["reference_action_id"] = tagStatus["action_id"];

                                    resultJson = Json.Serialize(jobStatus);

                                }

                            }

                            else resultJson = EnqueueSmartJobs(args, count);

                        }

                        else if (toolName == "flow_tag_asset" || toolName == "flow_rename_asset")

                        {

                            args["action"] = toolName == "flow_rename_asset" ? "rename" : "tag";

                            resultJson = HttpPost(BaseUrl + "/asset_action", Json.Serialize(args));

                        }

                        else if (toolName == "flow_asset_action_status")

                        {

                            string actionId = args.ContainsKey("action_id") ? Convert.ToString(args["action_id"]) : "";

                            resultJson = HttpGet(BaseUrl + "/asset_action/status?action_id=" + Uri.EscapeDataString(actionId));

                        }

                        else if (toolName == "flow_agent_status" || toolName == "flow_get_job")

                        {

                            string rid = args.ContainsKey("run_id") ? Convert.ToString(args["run_id"]) : "";

                            resultJson = HttpGet(BaseUrl + "/job_status?run_id=" + Uri.EscapeDataString(rid));

                        }

                        else if (toolName == "flow_agent_chat_sync")

                        {

                            resultJson = args.ContainsKey("message") ? HttpPost(BaseUrl + "/agent_chat_sync", Json.Serialize(args)) :

                                HttpGet(BaseUrl + "/agent_chat_sync?run_id=" + Uri.EscapeDataString(args.ContainsKey("run_id") ? Convert.ToString(args["run_id"]) : ""));

                        }

                        else if (toolName == "premiere_install_cep_bridge")

                        {

                            resultJson = Json.Serialize(new Dictionary<string, object> { { "status", PremiereEngine.InstallPremiereCepExtension() } });

                        }

                        else if (toolName == "premiere_export_xml_srt")

                        {

                            string dir = args.ContainsKey("project_dir") ? Convert.ToString(args["project_dir"]) : "";

                            resultJson = HttpPost(BaseUrl + "/premiere_build", Json.Serialize(new Dictionary<string, object> { { "project_dir", dir }, { "live", false } }));

                        }

                        else if (toolName == "premiere_live_command")

                        {

                            string command = args.ContainsKey("command") ? Convert.ToString(args["command"]) : "";

                            string script = args.ContainsKey("script") ? Convert.ToString(args["script"]) : "";

                            if (command.Length == 0 || script.Length == 0) resultJson = Json.Serialize(new Dictionary<string, object> { { "ok", false }, { "error", "command and script required" } });

                            else resultJson = HttpPost(BaseUrl + "/premiere_live_command", Json.Serialize(args));

                        }

                        else if (toolName == "premiere_same_edit_timeline")

                        {

                            resultJson = HttpPost(BaseUrl + "/premiere_editable_timeline", Json.Serialize(args));

                        }

                        else if (toolName == "flow_self_heal_diagnose")

                        {

                            resultJson = HttpGet(BaseUrl + "/diag_text");

                        }

                        else if (toolName == "flow_self_heal_backup")

                        {

                            resultJson = HttpPost(BaseUrl + "/self_heal/backup", Json.Serialize(args));

                        }

                        else if (toolName == "flow_self_heal_commit")

                        {

                            resultJson = HttpPost(BaseUrl + "/self_heal/commit", Json.Serialize(args));

                        }

                        else if (toolName == "flow_propose_feature")

                        {

                            string title = args.ContainsKey("title") ? Convert.ToString(args["title"]) : "";

                            string reason = args.ContainsKey("reason") ? Convert.ToString(args["reason"]) : "";

                            resultJson = Json.Serialize(SelfHealingEngine.ProposeFeatureIdea(title, reason));

                        }

                        else if (toolName == "flow_download_all_scenes")

                        {

                            resultJson = args.ContainsKey("bulk_id") ?

                                HttpGet(BaseUrl + "/download_all_scenes/status?bulk_id=" + Uri.EscapeDataString(Convert.ToString(args["bulk_id"]))) :

                                HttpPost(BaseUrl + "/download_all_scenes", Json.Serialize(args));

                        }



                        // The MCP host is a separate process: its static HUD is stale.

                        // Explicit status/HUD tools already return the daemon's live state.

                        object[] contentArr = new object[] { new Dictionary<string, object> { { "type", "text" }, { "text", resultJson } } };

                        SendMcpResponse(id, new Dictionary<string, object> { { "content", contentArr } });

                    }

                }

                catch { }

            }

        }



        private static bool TryGenerationPrompts(Dictionary<string,object> args, out List<string> values) {
            values=new List<string>();
            if(args.ContainsKey("message")) return false;
            object value;
            if(args.TryGetValue("prompts",out value)) {
                var list=value as System.Collections.IEnumerable;
                if(list==null || value is string || value is System.Collections.IDictionary) return false;
                foreach(object item in list) { if(!(item is string)) return false; values.Add((string)item); }
                if(args.ContainsKey("prompt") && (values.Count!=1 || !object.Equals(args["prompt"],values[0]))) return false;
            } else if(args.TryGetValue("prompt",out value) && value is string) values.Add((string)value);
            foreach(string item in values)
                if(string.IsNullOrWhiteSpace(item) || System.Text.RegularExpressions.Regex.IsMatch(item, @"^\s*(?:Scene\s+\d+[:. -]*)?Create a high quality visual scene[.!]?\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return false;
            return values.Count>0;
        }
        private static string EnqueueSmartJobs(Dictionary<string, object> args, int count)

        {

            if (count != 2 || (args.ContainsKey("mode") && Convert.ToString(args["mode"]) == "agent")) return HttpPost(BaseUrl + "/enqueue", Json.Serialize(args));

            List<object> jobs = new List<object>();

            int index = 0;

            foreach (object item in (System.Collections.IEnumerable)args["prompts"])

            {

                if (item == null || string.IsNullOrWhiteSpace(Convert.ToString(item))) continue;

                Dictionary<string, object> single = new Dictionary<string, object>(args);

                single.Remove("prompts");

                string visual = Convert.ToString(item).Trim();

                int sceneNumber = ++index;

                single["prompt"] = System.Text.RegularExpressions.Regex.IsMatch(visual, @"^Scene\s+\d+\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)

                    ? visual : "Scene " + sceneNumber + " " + visual;

                single["mode"] = "direct";

                single["scene_id"] = "Scene " + sceneNumber;

                jobs.Add(Json.DeserializeObject(HttpPost(BaseUrl + "/enqueue", Json.Serialize(single))));

            }

            return Json.Serialize(new Dictionary<string, object> { { "ok", true }, { "mode", "direct" }, { "jobs", jobs } });

        }



        private static void SendMcpResponse(object id, object result)

        {

            if (id == null) return;

            Dictionary<string, object> pkt = new Dictionary<string, object>();

            pkt["jsonrpc"] = "2.0";

            pkt["id"] = id;

            pkt["result"] = result;

            string _mcpPkt = Json.Serialize(pkt);

            try { File.AppendAllText(@"C:\Users\ranja\AppData\Local\RAVIX\mcp-debug.log", DateTime.UtcNow.ToString("o") + " [OUT] " + _mcpPkt + "\r\n"); } catch {}

            McpOutput.WriteLine(_mcpPkt);

        }



        public static string SpeechAdapter(Dictionary<string, object> args)
        {
            try {
                string action = args.ContainsKey("action") ? Convert.ToString(args["action"]) : "";
                if (action == "guide") return Json.Serialize(new {ok=true, description="Uses the existing Google Speech Generation extension and signed-in AI Studio tab. The local bridge starts when needed. For authorized generation use enqueue setup_and_run with the same turns payload to verify setup and click Run in one job without a second round trip. Record the job ID and inspect it before retrying. Download and verify each output before the next batch. setupToRunClickMs is not total latency.",commands=new[]{"scan","setup_screenplay","setup_and_run","run","get_audio","download","generate_screenplay"}});
                if (action != "status" && action != "enqueue" && action != "job") throw new ArgumentException("Use guide, status, enqueue or job");
                string status = HttpGet("http://127.0.0.1:17842/handshake");
                var parsed = Json.DeserializeObject(status) as Dictionary<string, object>;
                if (parsed == null || !parsed.ContainsKey("ok") || !Object.Equals(parsed["ok"], true)) {
                    string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "RAVIX");
                    string script = Path.Combine(root, "Google-Speech-Generation", "RAVIX-Speech-Assistant", "bridge", "server.py");
                    if (!File.Exists(script)) throw new FileNotFoundException("Speech bridge is not installed", script);
                    Process.Start(new ProcessStartInfo { FileName="pythonw.exe", Arguments="\"" + script + "\"", UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=root });
                    for (int i=0; i<30; i++) {
                        Thread.Sleep(200);
                        status=HttpGet("http://127.0.0.1:17842/handshake");
                        parsed=Json.DeserializeObject(status) as Dictionary<string, object>;
                        if (parsed != null && parsed.ContainsKey("ok") && Object.Equals(parsed["ok"], true)) break;
                    }
                    if (parsed == null || !parsed.ContainsKey("ok") || !Object.Equals(parsed["ok"], true)) throw new InvalidOperationException("Speech bridge did not start; check Python and port 17842");
                }
                if (action == "status") return Json.Serialize(new {
                    ok=true,
                    bridge="RAVIX-Speech-Bridge",
                    client=parsed.ContainsKey("client") ? parsed["client"] : null,
                    guidance="Poll individual jobs by ID."
                });
                if (action == "job") {
                    string id=args.ContainsKey("job_id") ? Convert.ToString(args["job_id"]) : "";
                    if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-f0-9]{32}$")) throw new ArgumentException("Expected a 32-character job_id");
                    return HttpGet("http://127.0.0.1:17842/job/"+id);
                }
                string cmd=args.ContainsKey("command") ? Convert.ToString(args["command"]) : "";
                if (Array.IndexOf(new[]{"scan","setup_screenplay","setup_and_run","run","get_audio","download","generate_screenplay"},cmd)<0) throw new ArgumentException("Unsupported speech command");
                object payload=args.ContainsKey("payload") ? args["payload"] : new Dictionary<string,object>();
                if (!(payload is Dictionary<string,object>)) throw new ArgumentException("payload must be an object");
                return HttpPost("http://127.0.0.1:17842/enqueue",Json.Serialize(new {action=cmd,payload=payload}));
            } catch (Exception ex) { return Json.Serialize(new {ok=false,error=ex.Message}); }
        }

        public static string HttpGet(string url)

        {

            try

            {

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                req.Timeout = 2000;

                using (WebResponse resp = req.GetResponse())

                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))

                    return sr.ReadToEnd();

            }

            catch (Exception ex) { return "{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}"; }

        }



        public static string HttpPost(string url, string jsonBody)

        {

            try

            {

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                req.Method = "POST";

                req.ContentType = "application/json; charset=utf-8";

                req.Timeout = url.Contains("/download_all_scenes") || url.Contains("/premiere_editable_timeline") ? 120000 : url.Contains("/premiere_live_command") ? 70000 : 4000;

                byte[] data = Encoding.UTF8.GetBytes(jsonBody);

                req.ContentLength = data.Length;

                using (Stream st = req.GetRequestStream()) st.Write(data, 0, data.Length);

                using (WebResponse resp = req.GetResponse())

                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))

                    return sr.ReadToEnd();

            }

            catch (Exception ex) { return "{\"ok\":false,\"error\":\"" + ex.Message.Replace("\"", "'") + "\"}"; }

        }

    }

}


