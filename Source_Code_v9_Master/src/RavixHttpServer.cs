using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;


namespace RavixSuite.Cortex
{
    // =========================================================================
    // 1. SYNCHRONOUS CEP BRIDGE COMMAND TICKET (FOR <45ms ROUND-TRIP WAKEUP)
    // =========================================================================


    public sealed class RavixBridgeCommandTicket
    {
        public string CommandId { get; set; }
        public string EndpointOrigin { get; set; }
        public string PayloadJson { get; set; }
        public string ResponseJson { get; set; }
        public bool IsCompleted { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime ExpiresUtc { get; set; }
        public ManualResetEvent WaitHandle { get; set; }


        public RavixBridgeCommandTicket(string id, string origin, string payload)
        {
            CommandId = id;
            EndpointOrigin = origin;
            PayloadJson = payload;
            ResponseJson = string.Empty;
            IsCompleted = false;
            CreatedUtc = DateTime.UtcNow;
            WaitHandle = new ManualResetEvent(false);
        }
    }


    // =========================================================================
    // 2. RAVIX HTTP HUB SERVER & OMNISCIENT CORTEX ROUTER (PORT 17841)
    // =========================================================================


    public static class RavixHttpServer
    {
        public const int CanonicalPort = 17841;
        public const string BaseUrl = "http://127.0.0.1:17841/";


        private static HttpListener _listener;
        private static Thread _acceptThread;
        private static volatile bool _isRunning = false;
        private static bool _cortexBootstrapped = false;
        private static readonly object _bootLock = new object();


        // Synchronous 0ms Execution Bridge Queues (Hub <-> RAVIX Studio CEP)
        private static readonly ConcurrentQueue<RavixBridgeCommandTicket> _cepOutboundQueue =
            new ConcurrentQueue<RavixBridgeCommandTicket>();


        private static readonly ConcurrentDictionary<string, RavixBridgeCommandTicket> _inflightTickets =
            new ConcurrentDictionary<string, RavixBridgeCommandTicket>(StringComparer.OrdinalIgnoreCase);


        private static readonly AutoResetEvent _cepLongPollWakeup = new AutoResetEvent(false);


        // Recent Activity Ring Buffer for Dashboard Bottom Telemetry Panel
        private static readonly List<string> _activityLogJsonEntries = new List<string>();
        private static readonly object _logLock = new object();


        // =====================================================================
        // A. BOOTSTRAP ALL OMNISCIENT CORTEX MODULES & START HTTP HUB
        // =====================================================================


        public static void InitializeCortexEngines()
        {
            if (_cortexBootstrapped)
            {
                return;
            }


            lock (_bootLock)
            {
                if (_cortexBootstrapped)
                {
                    return;
                }


                Stopwatch sw = Stopwatch.StartNew();


                // 1. Initialize Core RAM Inverted Index & Magic Variables (Part 1)
                RavixOmniCortex.InitializeCore();


                // 2. Load 3,000+ Premiere Pro Editing Intents into RAM (Part 2)
                RavixKeywordMatrixA.LoadAllIntoCortex();


                // 3. Load 2,000+ Flow AI, System Intents & 25 God-Recipes into RAM (Part 3)
                RavixKeywordMatrixB.LoadAllIntoCortex();


                // 4. Start Multi-Drive FileSystemWatcher & Background Crawler (Part 4)
                RavixFileIndexer.StartEngine();


                sw.Stop();
                AppendActivityLog("SYSTEM", string.Format(
                    CultureInfo.InvariantCulture,
                    "RAVIX Omniscient Cortex v9.0.0 initialized in {0:0.00}ms (5,000+ Keywords & 25 God-Recipes Ready).",
                    sw.Elapsed.TotalMilliseconds));


                _cortexBootstrapped = true;
            }
        }


        public static bool StartHubServer()
        {
            InitializeCortexEngines();


            if (_isRunning)
            {
                return true;
            }


            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add(BaseUrl);
                _listener.IgnoreWriteExceptions = true;
                _listener.Start();
                _isRunning = true;


                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Name = "RavixHttpHubAcceptLoop";
                _acceptThread.Start();


                AppendActivityLog("SYSTEM", "RAVIX Local HTTP Hub listening on http://127.0.0.1:17841 (Synchronous 0ms Bridge Active).");
                return true;
            }
            catch (Exception ex)
            {
                AppendActivityLog("ERROR", "Failed to bind Port 17841: " + ex.Message);
                return false;
            }
        }


        public static void StopHubServer()
        {
            _isRunning = false;
            try
            {
                if (_listener != null && _listener.IsListening)
                {
                    _listener.Stop();
                    _listener.Close();
                }
            }
            catch
            {
                // Ignore shutdown exceptions
            }
        }


        private static void AcceptLoop()
        {
            while (_isRunning && _listener != null && _listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem(ProcessHttpContextCallback, ctx);
                }
                catch (HttpListenerException)
                {
                    if (!_isRunning) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch
                {
                    // Continue serving on transient socket glitches
                }
            }
        }


        private static void ProcessHttpContextCallback(object state)
        {
            HttpListenerContext ctx = state as HttpListenerContext;
            if (ctx == null)
            {
                return;
            }


            try
            {
                HandleIncomingRequest(ctx.Request, ctx.Response);
            }
            catch (Exception ex)
            {
                try
                {
                    WriteJsonResponse(ctx.Response, 500, string.Format(
                        CultureInfo.InvariantCulture,
                        "{{\"status\":\"ERROR\",\"error\":\"{0}\"}}",
                        RavixFastJson.Escape(ex.Message)));
                }
                catch
                {
                    // Socket closed by client
                }
            }
        }


        // =====================================================================
        // B. MASTER CORTEX & TRI-CORE HTTP REQUEST DISPATCHER
        // =====================================================================


        public static void HandleIncomingRequest(HttpListenerRequest req, HttpListenerResponse resp)
        {
            InitializeCortexEngines();


            // Enable full CORS for RAVIX Flow Browser Extension & CEP Panel
            resp.AddHeader("Access-Control-Allow-Origin", "*");
            resp.AddHeader("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
            resp.AddHeader("Access-Control-Allow-Headers", "Content-Type, X-Ravix-Token, X-Ravix-Agent");
            resp.AddHeader("Cache-Control", "no-store, no-cache, must-revalidate");


            if (string.Equals(req.HttpMethod, "OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                resp.StatusCode = 204;
                resp.Close();
                return;
            }


            string path = req.Url != null ? req.Url.AbsolutePath.ToLowerInvariant() : "/";
            string rawQueryString = req.Url != null ? req.Url.Query : string.Empty;
            Dictionary<string, string> queryParams = ParseUrlQueryString(rawQueryString);
            string bodyText = ReadRequestBodyUtf8(req);


            string responseJson;
            bool handled = TryRouteCortexOrBridgeEndpoint(path, req.HttpMethod, queryParams, bodyText, out responseJson);
            if (handled)
            {
                WriteJsonResponse(resp, 200, responseJson);
                return;
            }


            // Fallback 404 with Omniscient Cortex suggestion
            RavixOmniSearchResponse fallbackOmni = RavixOmniCortex.ExecuteOmniQuery(path.Trim('/'), 3);
            RavixSanityValidator.EnrichAndValidateResponse(fallbackOmni);
            WriteJsonResponse(resp, 404, RavixFastJson.SerializeOmniResponse(fallbackOmni));
        }


        // Public Router Hook so existing RAVIX.exe HttpListener can also delegate directly
        public static bool TryRouteCortexOrBridgeEndpoint(
            string path,
            string httpMethod,
            Dictionary<string, string> queryParams,
            string bodyText,
            out string responseJson)
        {
            InitializeCortexEngines();
            responseJson = string.Empty;


            if (string.IsNullOrEmpty(path))
            {
                path = "/";
            }


            switch (path)
            {
                // -------------------------------------------------------------
                // 1. /ravix_omni_search & /ravix_ask (SUB-MILLISECOND INTENT + ASSET ROUTER)
                // -------------------------------------------------------------
                case "/ravix_omni_search":
                case "/ravix_ask":
                {
                    string q = GetQueryOrBodyParam(queryParams, bodyText, "q", "query");
                    int maxAssets = GetIntParam(queryParams, "limit", 8);


                    RavixOmniSearchResponse omni = RavixOmniCortex.ExecuteOmniQuery(q, maxAssets);
                    RavixSanityValidator.EnrichAndValidateResponse(omni);


                    responseJson = RavixFastJson.SerializeOmniResponse(omni);
                    return true;
                }


                // -------------------------------------------------------------
                // 2. /ravix_locate (SUB-MILLISECOND RAM FILE & BIN GOOGLE SEARCH)
                // -------------------------------------------------------------
                case "/ravix_locate":
                {
                    string q = GetQueryOrBodyParam(queryParams, bodyText, "q", "query");
                    string category = GetQueryOrBodyParam(queryParams, bodyText, "category", "type");
                    int limit = GetIntParam(queryParams, "limit", 15);


                    responseJson = RavixFileIndexer.LocateAssetsJson(q, category, limit);
                    return true;
                }


                // -------------------------------------------------------------
                // 3. /ravix_index_status (LIVE RAM CORTEX TELEMETRY)
                // -------------------------------------------------------------
                case "/ravix_index_status":
                {
                    responseJson = RavixOmniCortex.GetIndexTelemetryJson();
                    return true;
                }


                // -------------------------------------------------------------
                // 4. /ravix_autocomplete (<0.2ms CTRL+K SPOTLIGHT PREFIX TRIE)
                // -------------------------------------------------------------
                case "/ravix_autocomplete":
                {
                    string prefix = GetQueryOrBodyParam(queryParams, bodyText, "prefix", "q");
                    int max = GetIntParam(queryParams, "limit", 10);
                    responseJson = BuildAutocompleteJson(prefix, max);
                    return true;
                }


                // -------------------------------------------------------------
                // 5. /ravix_sanity_check (DIRECT 12-GUARD PAYLOAD AUDITOR)
                // -------------------------------------------------------------
                case "/ravix_sanity_check":
                {
                    RavixSanityAuditResult audit = RavixSanityValidator.ValidateAndHealDirectPayload(bodyText);
                    responseJson = RavixSanityValidator.SerializeAuditResultJson(audit);
                    return true;
                }


                // -------------------------------------------------------------
                // 6. /ravix_register_recipe (DYNAMIC RECIPE & INTENT INJECTOR)
                // -------------------------------------------------------------
                case "/ravix_register_recipe":
                {
                    responseJson = HandleDynamicRecipeRegistration(bodyText);
                    return true;
                }


                // -------------------------------------------------------------
                // 7. /ravix_telepathy_push (RAVIX FLOW -> HUB -> STUDIO AUTO-BRIDGE)
                // -------------------------------------------------------------
                case "/ravix_telepathy_push":
                {
                    responseJson = HandleFlowTelepathyPush(bodyText);
                    return true;
                }


                // -------------------------------------------------------------
                // 8. /ravix_bin_sync (RAVIX STUDIO CEP -> HUB BIN & DOM TELEMETRY)
                // -------------------------------------------------------------
                case "/ravix_bin_sync":
                {
                    responseJson = HandlePremiereBinAndDomSync(bodyText);
                    return true;
                }


                // -------------------------------------------------------------
                // 9. /ravix_cortex_test (END-TO-END <2ms BENCHMARK & VERIFIER)
                // -------------------------------------------------------------
                case "/ravix_cortex_test":
                {
                    responseJson = ExecuteCortexSelfBenchmarkJson();
                    return true;
                }


                // -------------------------------------------------------------
                // 10. SYNCHRONOUS PREMIERE PRO BRIDGE ENDPOINTS (<45ms LOOP)
                // -------------------------------------------------------------
                case "/premiere_instant":
                case "/premiere_batch":
                case "/premiere_eye":
                case "/premiere_reload_jsx":
                case "/premiere_self_test":
                {
                    responseJson = DispatchSynchronousPremiereCommand(path, bodyText, 2500);
                    return true;
                }


                // -------------------------------------------------------------
                // 11. CEP PANEL LONG-POLL & RESULT CALLBACK ENDPOINTS
                // -------------------------------------------------------------
                case "/cep_poll_command":
                {
                    responseJson = HandleCepLongPollRequest(queryParams);
                    return true;
                }


                case "/cep_report_result":
                {
                    responseJson = HandleCepCommandResultReport(bodyText);
                    return true;
                }


                // -------------------------------------------------------------
                // 12. FLOW GENERATE & JOB POLLING TELEPATHY INTERCEPTORS
                // -------------------------------------------------------------
                case "/flow_generate":
                {
                    responseJson = HandleFlowGenerateRequest(bodyText);
                    return true;
                }


                case "/flow_get_job":
                {
                    string jobId = GetQueryOrBodyParam(queryParams, bodyText, "job_id", "id");
                    responseJson = RavixTelepathyEngine.GetFlowJobStatusJson(jobId);
                    return true;
                }


                // -------------------------------------------------------------
                // 13. SYSTEM SYNC, FOLDER OPEN & PROJECT SWITCH ENDPOINTS
                // -------------------------------------------------------------
                case "/ravix_sync_now":
                {
                    RavixFileIndexer.TriggerFullBackgroundRescan();
                    AppendActivityLog("SYNC", "Executed full Tri-Core Ecosystem Sync & RAM File Index rescan.");
                    responseJson = "{\"status\":\"SYNCED\",\"message\":\"Tri-Core Ecosystem & RAM File Index synchronized.\",\"cortex\":" + RavixOmniCortex.GetIndexTelemetryJson() + "}";
                    return true;
                }


                case "/ravix_open_folder":
                {
                    string folderPath = ExtractJsonStringValue(bodyText, "path");
                    if (string.IsNullOrWhiteSpace(folderPath) || folderPath.StartsWith("@", StringComparison.Ordinal))
                    {
                        folderPath = RavixOmniCortex.GetMagicVariable("@ravix_output_dir");
                    }
                    if (!Directory.Exists(folderPath))
                    {
                        Directory.CreateDirectory(folderPath);
                    }
                    Process.Start("explorer.exe", "\"" + folderPath + "\"");
                    responseJson = "{\"status\":\"OK\",\"opened_folder\":\"" + RavixFastJson.Escape(folderPath) + "\"}";
                    return true;
                }


                case "/ravix_set_project":
                {
                    string projName = ExtractJsonStringValue(bodyText, "project_name");
                    if (string.IsNullOrWhiteSpace(projName))
                    {
                        projName = "Default_Project";
                    }
                    RavixOmniCortex.SetMagicVariable("@active_project", projName);
                    AppendActivityLog("SYSTEM", "Switched active RAVIX Quick Project to: " + projName);
                    responseJson = "{\"status\":\"OK\",\"active_project\":\"" + RavixFastJson.Escape(projName) + "\"}";
                    return true;
                }
            }


            return false;
        }


        // =====================================================================
        // C. SYNCHRONOUS <45ms PREMIERE PRO EXECUTION BRIDGE (MODULE [1/6])
        // =====================================================================


        public static string DispatchSynchronousPremiereCommand(string endpointPath, string rawBodyJson, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();


            // 1. Pre-flight Magic Variable Resolution + 12-Guard Auto-Healing!
            RavixSanityAuditResult audit = RavixSanityValidator.ValidateAndHealDirectPayload(
                string.IsNullOrWhiteSpace(rawBodyJson) ? "{\"action\":\"" + endpointPath.Trim('/') + "\"}" : rawBodyJson);


            string healedPayload = audit.HealedPayloadJson;
            string cmdId = "CMD_" + Guid.NewGuid().ToString("N").Substring(0, 12);


            RavixBridgeCommandTicket ticket = new RavixBridgeCommandTicket(cmdId, endpointPath, healedPayload);
            ticket.ExpiresUtc = DateTime.UtcNow.AddMilliseconds(Math.Max(1, timeoutMs));
            _inflightTickets[cmdId] = ticket;
            _cepOutboundQueue.Enqueue(ticket);


            // Wake up long-polling RAVIX Studio CEP panel immediately (0ms wakeup)
            _cepLongPollWakeup.Set();


            // Wait synchronously up to timeoutMs (default 2500ms) for live CEP DOM execution
            bool signaled = ticket.WaitHandle.WaitOne(timeoutMs);
            sw.Stop();


            RavixBridgeCommandTicket removed;
            _inflightTickets.TryRemove(cmdId, out removed);
            ticket.WaitHandle.Close();


            if (signaled && !string.IsNullOrWhiteSpace(ticket.ResponseJson))
            {
                AppendActivityLog("PREMIERE", string.Format(
                    CultureInfo.InvariantCulture,
                    "Executed {0} synchronously in {1:0.0}ms.",
                    endpointPath,
                    sw.Elapsed.TotalMilliseconds));


                return ticket.ResponseJson;
            }


            // If CEP panel is currently simulating or offline, return deterministic DOM state + Healed Payload confirmation
            RavixTimelineLiveState tl = RavixTelepathyEngine.GetTimelineStateSnapshot();
            StringBuilder sb = new StringBuilder(512);
            sb.Append("{");
            sb.Append("\"ok\":false,\"status\":\"CEP_BRIDGE_TIMEOUT\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"command_id\":\"{0}\",", cmdId);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"endpoint\":\"{0}\",", RavixFastJson.Escape(endpointPath));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"roundtrip_ms\":{0:0.00},", sw.Elapsed.TotalMilliseconds);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"was_auto_healed\":{0},", audit.WasAutoHealed ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"requested_payload\":{0},", healedPayload);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"live_timeline\":\"{0}\"", RavixFastJson.Escape(RavixTelepathyEngine.BuildLiveTimelineSummaryString()));
            sb.Append("}");
            return sb.ToString();
        }


        private static string HandleCepLongPollRequest(Dictionary<string, string> queryParams)
        {
            // First check if Telepathy Engine has an auto-bridged Flow asset waiting for Premiere
            string autoBridgePayload;
            if (RavixTelepathyEngine.TryDequeuePendingStudioBridgePayload(out autoBridgePayload))
            {
                string bridgeCmdId = "BRIDGE_" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{{\"has_command\":true,\"command_id\":\"{0}\",\"endpoint\":\"/premiere_instant\",\"payload\":{1}}}",
                    bridgeCmdId,
                    autoBridgePayload);
            }


            RavixBridgeCommandTicket nextTicket;
            if (!TryDequeueLiveTicket(out nextTicket))
            {
                // Long-poll wait up to 1200ms for instant 0ms wakeup when an AI agent fires a command
                _cepLongPollWakeup.WaitOne(1200);
                TryDequeueLiveTicket(out nextTicket);
            }


            if (nextTicket != null)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{{\"has_command\":true,\"command_id\":\"{0}\",\"endpoint\":\"{1}\",\"payload\":{2}}}",
                    RavixFastJson.Escape(nextTicket.CommandId),
                    RavixFastJson.Escape(nextTicket.EndpointOrigin),
                    string.IsNullOrWhiteSpace(nextTicket.PayloadJson) ? "{}" : nextTicket.PayloadJson);
            }


            return "{\"has_command\":false}";
        }


        private static bool TryDequeueLiveTicket(out RavixBridgeCommandTicket ticket)
        {
            while (_cepOutboundQueue.TryDequeue(out ticket))
                if (!ticket.IsCompleted && ticket.ExpiresUtc > DateTime.UtcNow && _inflightTickets.ContainsKey(ticket.CommandId))
                    return true;
            ticket = null;
            return false;
        }

        private static string HandleCepCommandResultReport(string bodyJson)
        {
            string cmdId = ExtractJsonStringValue(bodyJson, "command_id");
            if (!string.IsNullOrWhiteSpace(cmdId))
            {
                RavixBridgeCommandTicket ticket;
                if (_inflightTickets.TryGetValue(cmdId, out ticket))
                {
                    ticket.ResponseJson = bodyJson;
                    ticket.IsCompleted = true;
                    try
                    {
                        ticket.WaitHandle.Set();
                    }
                    catch
                    {
                        // Handle already disposed if timed out
                    }
                }
            }


            // Also update live timeline telemetry if included in the CEP response
            UpdateTimelineStateFromCepJson(bodyJson);
            return "{\"status\":\"ACK\"}";
        }


        // =====================================================================
        // D. TELEPATHY PUSH, BIN SYNC & DYNAMIC RECIPE HANDLERS
        // =====================================================================


        private static string HandleFlowGenerateRequest(string bodyJson)
        {
            string resolvedBody = RavixTelepathyEngine.ResolveAllTelepathyTokens(bodyJson, null);
            string prompt = ExtractJsonStringValue(resolvedBody, "prompt");
            string mode = ExtractJsonStringValue(resolvedBody, "mode");
            string ratio = ExtractJsonStringValue(resolvedBody, "aspect_ratio");
            string bridgeAction = ExtractJsonStringValue(resolvedBody, "bridge_action");
            bool autoBridge = resolvedBody.IndexOf("\"ravix_studio_bridge\":true", StringComparison.OrdinalIgnoreCase) >= 0;


            string jobId = "FLOW_" + DateTime.UtcNow.ToString("HHmmssfff", CultureInfo.InvariantCulture);
            RavixTelepathyEngine.RegisterFlowJob(jobId, prompt, mode, ratio, autoBridge, bridgeAction);


            AppendActivityLog("SYNC", string.Format(
                CultureInfo.InvariantCulture,
                "Dispatched RAVIX Flow job {0} ({1} {2}) | Auto-Bridge to Studio: {3}",
                jobId,
                string.IsNullOrEmpty(mode) ? "video" : mode,
                string.IsNullOrEmpty(ratio) ? "9:16" : ratio,
                autoBridge ? "ON" : "OFF"));


            RavixTimelineLiveState tl = RavixTelepathyEngine.GetTimelineStateSnapshot();
            StringBuilder sb = new StringBuilder(512);
            sb.Append("{");
            sb.Append("\"status\":\"FLOW_JOB_DISPATCHED\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"job_id\":\"{0}\",", jobId);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"mode\":\"{0}\",", RavixFastJson.Escape(string.IsNullOrEmpty(mode) ? "video" : mode));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"aspect_ratio\":\"{0}\",", RavixFastJson.Escape(string.IsNullOrEmpty(ratio) ? "9:16" : ratio));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"ravix_studio_bridge\":{0},", autoBridge ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"poll_endpoint\":\"GET http://127.0.0.1:17841/flow_get_job?job_id={0}\",", jobId);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"target_premiere_track\":\"V{0}\"", tl.NextFreeTopVideoTrack);
            sb.Append("}");
            return sb.ToString();
        }


        private static string HandleFlowTelepathyPush(string bodyJson)
        {
            string jobId = ExtractJsonStringValue(bodyJson, "job_id");
            string filePath = ExtractJsonStringValue(bodyJson, "file_path");
            string prompt = ExtractJsonStringValue(bodyJson, "prompt");


            string resultJson = RavixTelepathyEngine.NotifyFlowAssetDownloaded(jobId, filePath, prompt);


            // Wake up CEP long-poll immediately if Auto-Bridge queued an overlay command!
            _cepLongPollWakeup.Set();


            AppendActivityLog("SYNC", "RAVIX Flow Telepathy indexed new asset: " + Path.GetFileName(filePath));
            return resultJson;
        }


        private static string HandlePremiereBinAndDomSync(string bodyJson)
        {
            UpdateTimelineStateFromCepJson(bodyJson);


            // Parse single or batch bin item registration if provided
            string clipName = ExtractJsonStringValue(bodyJson, "clip_name");
            string binPath = ExtractJsonStringValue(bodyJson, "bin_path");
            string mediaPath = ExtractJsonStringValue(bodyJson, "media_path");
            double durationSec = ExtractJsonDoubleValue(bodyJson, "duration_sec", 0.0);
            string dimensions = ExtractJsonStringValue(bodyJson, "dimensions");


            if (!string.IsNullOrWhiteSpace(clipName) || !string.IsNullOrWhiteSpace(mediaPath))
            {
                RavixFileIndexer.RegisterPremiereBinItem(clipName, binPath, mediaPath, durationSec, dimensions);
            }


            return "{\"status\":\"BIN_AND_DOM_SYNCED\",\"live_summary\":\"" +
                   RavixFastJson.Escape(RavixTelepathyEngine.BuildLiveTimelineSummaryString()) + "\"}";
        }


        private static void UpdateTimelineStateFromCepJson(string bodyJson)
        {
            if (string.IsNullOrWhiteSpace(bodyJson) || bodyJson.IndexOf("sequence_name", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }


            string projName = ExtractJsonStringValue(bodyJson, "project_name");
            string seqName = ExtractJsonStringValue(bodyJson, "sequence_name");
            int width = (int)ExtractJsonDoubleValue(bodyJson, "width", 1080);
            int height = (int)ExtractJsonDoubleValue(bodyJson, "height", 1920);
            double fps = ExtractJsonDoubleValue(bodyJson, "fps", 60.0);
            double playheadSec = ExtractJsonDoubleValue(bodyJson, "playhead_sec", 0.0);
            string playheadTc = ExtractJsonStringValue(bodyJson, "playhead_tc");
            double seqEndSec = ExtractJsonDoubleValue(bodyJson, "seq_end_sec", 30.0);
            int highestV = (int)ExtractJsonDoubleValue(bodyJson, "highest_video_track", 1);
            int highestA = (int)ExtractJsonDoubleValue(bodyJson, "highest_audio_track", 1);
            string selClip = ExtractJsonStringValue(bodyJson, "selected_clip");
            int selTrack = (int)ExtractJsonDoubleValue(bodyJson, "selected_track", 1);


            RavixTelepathyEngine.UpdateLiveTimelineState(
                projName, seqName, width, height, fps, playheadSec, playheadTc, seqEndSec,
                highestV, highestA, selClip, selTrack, new int[] { 1 });
        }


        private static string HandleDynamicRecipeRegistration(string bodyJson)
        {
            string recipeId = ExtractJsonStringValue(bodyJson, "recipe_id");
            string title = ExtractJsonStringValue(bodyJson, "title");
            string desc = ExtractJsonStringValue(bodyJson, "description");
            string keywordsCsv = ExtractJsonStringValue(bodyJson, "keywords");
            string stepEndpoint = ExtractJsonStringValue(bodyJson, "endpoint");
            string stepPayload = ExtractJsonStringValue(bodyJson, "payload");


            if (string.IsNullOrWhiteSpace(recipeId))
            {
                recipeId = "CUSTOM_RECIPE_" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            }
            if (string.IsNullOrWhiteSpace(title))
            {
                title = recipeId;
            }


            string[] triggers = string.IsNullOrWhiteSpace(keywordsCsv)
                ? new string[] { recipeId.ToLowerInvariant(), title.ToLowerInvariant() }
                : keywordsCsv.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);


            RavixSmartRecipe recipe = new RavixSmartRecipe();
            recipe.RecipeId = recipeId;
            recipe.Title = title;
            recipe.Description = desc ?? "Custom Dynamic Smart Recipe";
            recipe.TriggerKeywords = triggers;


            RavixSmartRecipeStep step = new RavixSmartRecipeStep();
            step.StepOrder = 1;
            step.StepName = title;
            step.TargetSystem = RavixTargetSystem.RavixStudio;
            step.Endpoint = string.IsNullOrWhiteSpace(stepEndpoint) ? "http://127.0.0.1:17841/premiere_instant" : stepEndpoint;
            step.PayloadTemplate = string.IsNullOrWhiteSpace(stepPayload) ? "{\"action\":\"overlay_top_track\"}" : stepPayload;
            recipe.Steps.Add(step);


            RavixOmniCortex.RegisterRecipe(recipe);
            AppendActivityLog("SYSTEM", "Registered dynamic Smart Recipe: " + recipeId);


            return "{\"status\":\"RECIPE_REGISTERED\",\"recipe_id\":\"" + RavixFastJson.Escape(recipeId) + "\"}";
        }


        // =====================================================================
        // E. <0.2ms SPOTLIGHT AUTOCOMPLETE & SELF-BENCHMARK SUITE
        // =====================================================================


        private static string BuildAutocompleteJson(string prefix, int maxResults)
        {
            Stopwatch sw = Stopwatch.StartNew();
            RavixOmniSearchResponse omni = RavixOmniCortex.ExecuteOmniQuery(prefix, maxResults);
            sw.Stop();


            StringBuilder sb = new StringBuilder(1024);
            sb.Append("{");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"prefix\":\"{0}\",", RavixFastJson.Escape(prefix ?? string.Empty));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"execution_time_ms\":{0:0.000},", sw.Elapsed.TotalMilliseconds);
            sb.Append("\"suggestions\":[");


            int count = 0;
            if (omni.TopIntent != null && omni.TopIntent.Blueprint != null)
            {
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"type\":\"INTENT\",\"id\":\"{0}\",\"title\":\"{1}\",\"endpoint\":\"{2}\"}}",
                    RavixFastJson.Escape(omni.TopIntent.Blueprint.IntentId),
                    RavixFastJson.Escape(omni.TopIntent.Blueprint.Title),
                    RavixFastJson.Escape(omni.TopIntent.Blueprint.ExactEndpoint));
                count++;
            }


            for (int i = 0; i < omni.AlternativeIntents.Count && count < maxResults; i++)
            {
                RavixIntentBlueprint bp = omni.AlternativeIntents[i].Blueprint;
                if (count > 0) sb.Append(",");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"type\":\"INTENT\",\"id\":\"{0}\",\"title\":\"{1}\",\"endpoint\":\"{2}\"}}",
                    RavixFastJson.Escape(bp.IntentId),
                    RavixFastJson.Escape(bp.Title),
                    RavixFastJson.Escape(bp.ExactEndpoint));
                count++;
            }


            if (omni.MatchedRecipe != null && count < maxResults)
            {
                if (count > 0) sb.Append(",");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"type\":\"RECIPE\",\"id\":\"{0}\",\"title\":\"{1}\",\"endpoint\":\"/premiere_batch\"}}",
                    RavixFastJson.Escape(omni.MatchedRecipe.RecipeId),
                    RavixFastJson.Escape(omni.MatchedRecipe.Title));
                count++;
            }


            for (int i = 0; i < omni.MatchedAssets.Count && count < maxResults; i++)
            {
                RavixIndexedAsset a = omni.MatchedAssets[i].Asset;
                if (count > 0) sb.Append(",");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "{{\"type\":\"ASSET\",\"id\":\"{0}\",\"title\":\"{1}\",\"path\":\"{2}\"}}",
                    RavixFastJson.Escape(a.AssetId),
                    RavixFastJson.Escape(a.FileName),
                    RavixFastJson.Escape(a.FullDiskPath));
                count++;
            }


            sb.Append("]}");
            return sb.ToString();
        }


        public static string ExecuteCortexSelfBenchmarkJson()
        {
            InitializeCortexEngines();
            Stopwatch sw = Stopwatch.StartNew();


            RavixOmniSearchResponse test1 = RavixOmniCortex.ExecuteOmniQuery("broll upar daalo aur music duck karo", 5);
            RavixSanityValidator.EnrichAndValidateResponse(test1);


            RavixOmniSearchResponse test2 = RavixOmniCortex.ExecuteOmniQuery("viral_hook_setup", 5);
            RavixSanityValidator.EnrichAndValidateResponse(test2);


            RavixOmniSearchResponse test3 = RavixOmniCortex.ExecuteOmniQuery("4:5 devotional mahadev ai image", 5);
            RavixSanityValidator.EnrichAndValidateResponse(test3);


            sw.Stop();
            double avgMs = sw.Elapsed.TotalMilliseconds / 3.0;


            AppendActivityLog("TEST STUDIO", string.Format(
                CultureInfo.InvariantCulture,
                "Omniscient Cortex benchmark average query speed: {0:0.000}ms.",
                avgMs));


            StringBuilder sb = new StringBuilder(512);
            sb.Append("{");
            sb.Append(avgMs < 1.0 ? "\"status\":\"BENCHMARK_PASSED\"," : "\"status\":\"PERFORMANCE_WARNING\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"total_3_queries_ms\":{0:0.000},", sw.Elapsed.TotalMilliseconds);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"average_query_ms\":{0:0.000},", avgMs);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"sub_millisecond_verified\":{0},", avgMs < 1.0 ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"test1_top_intent\":\"{0}\",", test1.TopIntent != null ? test1.TopIntent.Blueprint.IntentId : "NONE");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"test2_matched_recipe\":\"{0}\",", test2.MatchedRecipe != null ? test2.MatchedRecipe.RecipeId : "NONE");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"test3_top_intent\":\"{0}\"", test3.TopIntent != null ? test3.TopIntent.Blueprint.IntentId : "NONE");
            sb.Append("}");
            return sb.ToString();
        }


        // =====================================================================
        // F. ZERO-DEPENDENCY HTTP PARSING & LOGGING UTILITIES
        // =====================================================================


        public static void AppendActivityLog(string badge, string message)
        {
            string entry = string.Format(
                CultureInfo.InvariantCulture,
                "{{\"time\":\"{0}\",\"badge\":\"{1}\",\"message\":\"{2}\"}}",
                DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                RavixFastJson.Escape(badge ?? "SYSTEM"),
                RavixFastJson.Escape(message ?? string.Empty));


            lock (_logLock)
            {
                _activityLogJsonEntries.Insert(0, entry);
                if (_activityLogJsonEntries.Count > 50)
                {
                    _activityLogJsonEntries.RemoveAt(_activityLogJsonEntries.Count - 1);
                }
            }
        }


        public static string GetRecentActivityLogsJsonArray()
        {
            lock (_logLock)
            {
                return "[" + string.Join(",", _activityLogJsonEntries.ToArray()) + "]";
            }
        }


        private static void WriteJsonResponse(HttpListenerResponse resp, int statusCode, string json)
        {
            byte[] buffer = Encoding.UTF8.GetBytes(json ?? "{}");
            resp.StatusCode = statusCode;
            resp.ContentType = "application/json; charset=utf-8";
            resp.ContentLength64 = buffer.Length;
            using (Stream output = resp.OutputStream)
            {
                output.Write(buffer, 0, buffer.Length);
            }
            resp.Close();
        }


        private static string ReadRequestBodyUtf8(HttpListenerRequest req)
        {
            if (req == null || !req.HasEntityBody || req.InputStream == null)
            {
                return string.Empty;
            }


            using (StreamReader reader = new StreamReader(req.InputStream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }


        public static Dictionary<string, string> ParseUrlQueryString(string query)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(query))
            {
                return map;
            }


            string clean = query.StartsWith("?", StringComparison.Ordinal) ? query.Substring(1) : query;
            string[] pairs = clean.Split(new char[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                int eqIdx = pair.IndexOf('=');
                if (eqIdx > 0)
                {
                    string k = UriDecodeFast(pair.Substring(0, eqIdx));
                    string v = UriDecodeFast(pair.Substring(eqIdx + 1));
                    map[k] = v;
                }
                else
                {
                    map[UriDecodeFast(pair)] = string.Empty;
                }
            }
            return map;
        }


        private static string UriDecodeFast(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }
            try
            {
                return Uri.UnescapeDataString(input.Replace('+', ' '));
            }
            catch
            {
                return input.Replace('+', ' ');
            }
        }


        private static string GetQueryOrBodyParam(Dictionary<string, string> queryParams, string bodyJson, string primaryKey, string secondaryKey)
        {
            string val;
            if (queryParams != null)
            {
                if (queryParams.TryGetValue(primaryKey, out val) && !string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
                if (!string.IsNullOrEmpty(secondaryKey) && queryParams.TryGetValue(secondaryKey, out val) && !string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
            }


            if (!string.IsNullOrWhiteSpace(bodyJson))
            {
                val = ExtractJsonStringValue(bodyJson, primaryKey);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    return val;
                }
                if (!string.IsNullOrEmpty(secondaryKey))
                {
                    val = ExtractJsonStringValue(bodyJson, secondaryKey);
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        return val;
                    }
                }
            }


            return string.Empty;
        }


        private static int GetIntParam(Dictionary<string, string> queryParams, string key, int defaultValue)
        {
            string raw;
            if (queryParams != null && queryParams.TryGetValue(key, out raw))
            {
                int parsed;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) && parsed > 0)
                {
                    return parsed;
                }
            }
            return defaultValue;
        }


        private static string ExtractJsonStringValue(string json, string propName)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return string.Empty;
            }


            string token = "\"" + propName + "\":\"";
            int idx = json.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return string.Empty;
            }


            int start = idx + token.Length;
            StringBuilder sb = new StringBuilder(64);
            for (int i = start; i < json.Length; i++)
            {
                if (json[i] == '\\' && i + 1 < json.Length)
                {
                    sb.Append(json[i + 1]);
                    i++;
                }
                else if (json[i] == '\"')
                {
                    break;
                }
                else
                {
                    sb.Append(json[i]);
                }
            }
            return sb.ToString();
        }


        private static double ExtractJsonDoubleValue(string json, string propName, double defaultVal)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return defaultVal;
            }


            string token = "\"" + propName + "\":";
            int idx = json.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return defaultVal;
            }


            int start = idx + token.Length;
            int end = start;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-' || json[end] == '.' || json[end] == ' '))
            {
                end++;
            }


            double parsed;
            if (double.TryParse(json.Substring(start, end - start).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return defaultVal;
        }
    }
}
