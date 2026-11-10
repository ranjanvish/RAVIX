// ============================================================================
// MODULE [1/6] (SUPREME DEEP EDITION): TRUE 0ms SYNCHRONOUS EXECUTION BRIDGE
// Features: 0ms Long-Poll Wakeup, Priority Queue, Idempotency Shield,
// Ring-Buffer Telemetry, Stale Task Reaper & Legacy "Queued" Route Eliminator
// ============================================================================
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;


public class PremiereSyncTask
{
    public string TaskId;
    public string ActionName;
    public string JsxScriptToEval;
    public int Priority; // 0 = High (Instant UI), 1 = Normal, 2 = Bulk
    public string RawResultJson;
    public string UpdatedEyeJson;
    public bool Completed;
    public bool TimedOut;
    public ManualResetEvent DoneEvent;
    public DateTime CreatedUtc;
    public DateTime DequeuedUtc;
    public DateTime CompletedUtc;
    public long QueueWaitMs;
    public long CepEvalMs;
    public long TotalRoundTripMs;
}


public static class PremiereInstantSyncBridge
{
    private static readonly object _queueLock = new object();
    private static readonly List<PremiereSyncTask> _priorityQueue = new List<PremiereSyncTask>();
    private static readonly Dictionary<string, PremiereSyncTask> _inFlight = new Dictionary<string, PremiereSyncTask>();
    private static readonly List<string> _flightRecorderLog = new List<string>();
    private static readonly ManualResetEvent _newTaskArrivalEvent = new ManualResetEvent(false);


    public static volatile string LatestPremiereEyeJson = "{\"ok\":false,\"observedUtc\":\"NEVER\",\"panelLive\":false,\"eye\":null}";
    public static DateTime LastPanelHeartbeatUtc = DateTime.MinValue;
    public static DateTime LastV8PollUtc = DateTime.MinValue;
    public static DateTime LastEyeUpdateUtc = DateTime.MinValue;
    public static long TotalTasksExecuted = 0;
    public static long TotalTasksTimedOut = 0;


    public static bool IsPanelLive
    {
        get { return (DateTime.UtcNow - LastV8PollUtc).TotalSeconds < 12.0; }
    }


    // ------------------------------------------------------------------------
    // 1. SYNCHRONOUS AGENT CALLER: Enqueues JSX, wakes CEP panel in 0ms,
    //    waits for execution + fresh Premiere Eye, and returns everything in 1 call!
    // ------------------------------------------------------------------------
    public static string ExecuteJsxSynchronously(string jsxExpression, string actionName, int priority, int timeoutMs)
    {
        if (timeoutMs <= 0) timeoutMs = 4500;
        if (string.IsNullOrEmpty(actionName)) actionName = "jsx_eval";
        if (actionName != "hot_reload_jsx")
            jsxExpression = "(typeof PremiereGodV7.runTracked === 'function' ? PremiereGodV7.runTracked(function(){return (" + jsxExpression + ");}) : (" + jsxExpression + "))";
        bool useLegacyPanel = !IsPanelLive;
        if (useLegacyPanel && !RAVIX.PremiereEngine.IsPremierePanelLive())
            return "{\"ok\":false,\"status\":\"PREMIERE_PANEL_OFFLINE\",\"panelLive\":false}";


        Stopwatch swTotal = Stopwatch.StartNew();
        PremiereSyncTask task = new PremiereSyncTask
        {
            TaskId = "ptask_" + DateTime.UtcNow.ToString("HHmmssfff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6),
            ActionName = actionName,
            JsxScriptToEval = jsxExpression,
            Priority = priority,
            RawResultJson = null,
            UpdatedEyeJson = null,
            Completed = false,
            TimedOut = false,
            DoneEvent = new ManualResetEvent(false),
            CreatedUtc = DateTime.UtcNow
        };


        lock (_queueLock)
        {
            ReapStaleTasksLocked();


            // Insert ordered by Priority (0 before 1 before 2)
            int insertIdx = _priorityQueue.Count;
            for (int i = 0; i < _priorityQueue.Count; i++)
            {
                if (_priorityQueue[i].Priority > priority)
                {
                    insertIdx = i;
                    break;
                }
            }
            if (!useLegacyPanel) _priorityQueue.Insert(insertIdx, task);
            _inFlight[task.TaskId] = task;


            // Immediately wake up any waiting CEP Long-Poll request in 0.00ms!
            if (!useLegacyPanel) _newTaskArrivalEvent.Set();
        }

        if (useLegacyPanel)
        {
            task.DequeuedUtc = DateTime.UtcNow;
            string jsxPath = Path.Combine(RAVIX.PremiereEngine.CepExtensionDir, @"jsx\premiere_god_v7.jsx").Replace('\\', '/');
            string script = "$.evalFile(new File(" + ToJsonStringLiteral(jsxPath) + "));" + jsxExpression;
            RAVIX.PremiereEngine.EnqueueCommand(task.TaskId, script);
        }


        try
        {
            bool signaled = task.DoneEvent.WaitOne(timeoutMs);
            if (signaled && task.Completed)
            {
                Interlocked.Increment(ref TotalTasksExecuted);
                string res = string.IsNullOrEmpty(task.RawResultJson) ? "{\"ok\":true}" : task.RawResultJson;
                if (useLegacyPanel && actionName != "eye" && actionName != "eye_refresh" && actionName != "hot_reload_jsx")
                    ExecuteJsxSynchronously("PremiereGodV7.scanLiveEye()", "eye_refresh", 0, 2500);
                string eye = string.IsNullOrEmpty(task.UpdatedEyeJson) ? LatestPremiereEyeJson : task.UpdatedEyeJson;
                swTotal.Stop();
                task.TotalRoundTripMs = swTotal.ElapsedMilliseconds;
                bool resultOk = IsSuccessfulResult(task.RawResultJson);


                RecordFlightEntry(task, resultOk ? "OK" : "ACTION_ERROR");


                return "{" +
                    "\"ok\":" + (resultOk ? "true" : "false") + "," +
                    "\"synchronous\":true," +
                    "\"taskId\":\"" + task.TaskId + "\"," +
                    "\"action\":\"" + EscapeJson(task.ActionName) + "\"," +
                    "\"timingMs\":{\"queueWait\":" + task.QueueWaitMs + ",\"cepEval\":" + task.CepEvalMs + ",\"totalRoundTrip\":" + task.TotalRoundTripMs + "}," +
                    "\"result\":" + EnsureValidJsonOrString(res) + "," +
                    "\"premiereEye\":" + EnsureValidJsonOrString(eye) +
                "}";
            }


            swTotal.Stop();
            task.TotalRoundTripMs = swTotal.ElapsedMilliseconds;
            task.TimedOut = true;
            Interlocked.Increment(ref TotalTasksTimedOut);
            RecordFlightEntry(task, "TIMEOUT");


            return "{" +
                "\"ok\":false," +
                "\"synchronous\":false," +
                "\"status\":\"TIMEOUT_WAITING_FOR_CEP_PANEL\"," +
                "\"panelLive\":" + (IsPanelLive ? "true" : "false") + "," +
                "\"taskId\":\"" + task.TaskId + "\"," +
                "\"elapsedMs\":" + task.TotalRoundTripMs + "," +
                "\"hint\":\"Premiere did not return in time. The action may still have completed; inspect the project before any retry.\"," +
                "\"premiereEye\":" + EnsureValidJsonOrString(LatestPremiereEyeJson) +
            "}";
        }
        finally
        {
            lock (_queueLock)
            {
                _priorityQueue.Remove(task);
                if (_inFlight.ContainsKey(task.TaskId))
                    _inFlight.Remove(task.TaskId);
            }
            if (useLegacyPanel) RAVIX.PremiereEngine.CancelQueuedCommand(task.TaskId);
            try { task.DoneEvent.Close(); } catch { }
        }
    }


    // Convenience overload for existing callers
    public static string ExecuteJsxSynchronously(string jsxExpression, int timeoutMs)
    {
        return ExecuteJsxSynchronously(jsxExpression, "direct_jsx", 0, timeoutMs);
    }


    // ------------------------------------------------------------------------
    // 2. 0ms LONG-POLL & FAST-POLL DEQUEUE FOR CEP PANEL (GET /premiere_poll_task)
    //    If wait=1 is passed, holds up to holdMs (e.g. 1200ms) and wakes in 0ms
    //    the exact microsecond a task arrives!
    // ------------------------------------------------------------------------
    public static string DequeueNextTaskForCepPanel(bool allowLongPollHold, int maxHoldMs)
    {
        LastPanelHeartbeatUtc = DateTime.UtcNow;
        LastV8PollUtc = LastPanelHeartbeatUtc;
        if (maxHoldMs <= 0 || maxHoldMs > 2500) maxHoldMs = 1200;


        PremiereSyncTask nextTask = TryDequeueLocked();
        if (nextTask == null && allowLongPollHold)
        {
            // Wait until _newTaskArrivalEvent is signaled by an incoming agent request
            _newTaskArrivalEvent.WaitOne(maxHoldMs);
            nextTask = TryDequeueLocked();
        }


        LastPanelHeartbeatUtc = DateTime.UtcNow;
        LastV8PollUtc = LastPanelHeartbeatUtc;
        if (nextTask != null)
        {
            nextTask.DequeuedUtc = DateTime.UtcNow;
            nextTask.QueueWaitMs = (long)Math.Max(0, (nextTask.DequeuedUtc - nextTask.CreatedUtc).TotalMilliseconds);


            return "{" +
                "\"hasTask\":true," +
                "\"taskId\":\"" + nextTask.TaskId + "\"," +
                "\"action\":\"" + EscapeJson(nextTask.ActionName) + "\"," +
                "\"jsx\":" + ToJsonStringLiteral(nextTask.JsxScriptToEval) +
            "}";
        }


        return "{\"hasTask\":false,\"serverUtc\":\"" + DateTime.UtcNow.ToString("o") + "\"}";
    }


    // Overload for standard 0-arg callers
    public static string DequeueNextTaskForCepPanel()
    {
        return DequeueNextTaskForCepPanel(false, 0);
    }


    private static PremiereSyncTask TryDequeueLocked()
    {
        lock (_queueLock)
        {
            ReapStaleTasksLocked();
            if (_priorityQueue.Count > 0)
            {
                PremiereSyncTask t = _priorityQueue[0];
                _priorityQueue.RemoveAt(0);
                if (_priorityQueue.Count == 0)
                {
                    _newTaskArrivalEvent.Reset();
                }
                return t;
            }
            _newTaskArrivalEvent.Reset();
            return null;
        }
    }


    // ------------------------------------------------------------------------
    // 3. CEP PANEL COMPLETION CALLBACK (POST /premiere_task_done)
    // ------------------------------------------------------------------------
    public static void CompleteTaskFromCepPanel(string taskId, string resultJson, string updatedEyeJson)
    {
        DateTime now = DateTime.UtcNow;
        LastPanelHeartbeatUtc = now;


        if (!string.IsNullOrEmpty(updatedEyeJson) && updatedEyeJson.Trim().Length > 5)
        {
            LatestPremiereEyeJson = updatedEyeJson;
            LastEyeUpdateUtc = now;
        }


        if (string.IsNullOrEmpty(taskId)) return;


        lock (_queueLock)
        {
            PremiereSyncTask task;
            if (_inFlight.TryGetValue(taskId, out task) && task != null && !task.Completed && !task.TimedOut)
            {
                task.CompletedUtc = now;
                task.CepEvalMs = (long)Math.Max(0, (task.CompletedUtc - task.DequeuedUtc).TotalMilliseconds);
                task.RawResultJson = resultJson;
                task.UpdatedEyeJson = updatedEyeJson;
                task.Completed = true;
                try { task.DoneEvent.Set(); } catch { }
            }
        }
    }


    // ------------------------------------------------------------------------
    // 4. HARD QUEUE RESET (Wired to CEP Panel's "Reset Route" Button)
    // ------------------------------------------------------------------------
    public static string ResetRouteAndClearQueue()
    {
        int cleared = 0;
        lock (_queueLock)
        {
            cleared = _inFlight.Count;
            foreach (PremiereSyncTask t in _inFlight.Values)
            {
                t.RawResultJson = "{\"ok\":false,\"error\":\"QUEUE_RESET_BY_USER\"}";
                t.Completed = true;
                try { t.DoneEvent.Set(); } catch { }
            }
            _priorityQueue.Clear();
            _inFlight.Clear();
            _newTaskArrivalEvent.Reset();
        }
        return "{\"ok\":true,\"action\":\"PREMIERE_ROUTE_RESET\",\"clearedTasks\":" + cleared + "}";
    }


    // ------------------------------------------------------------------------
    // 5. FLIGHT RECORDER & DIAGNOSTICS (GET /premiere_bridge_diag)
    // ------------------------------------------------------------------------
    public static string GetBridgeDiagnosticsJson()
    {
        lock (_queueLock)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"ok\":true,");
            sb.Append("\"panelLive\":").Append(IsPanelLive ? "true" : "false").Append(",");
            sb.Append("\"lastHeartbeatUtc\":\"").Append(LastPanelHeartbeatUtc == DateTime.MinValue ? "NEVER" : LastPanelHeartbeatUtc.ToString("o")).Append("\",");
            sb.Append("\"lastEyeUpdateUtc\":\"").Append(LastEyeUpdateUtc == DateTime.MinValue ? "NEVER" : LastEyeUpdateUtc.ToString("o")).Append("\",");
            sb.Append("\"pendingQueueCount\":").Append(_priorityQueue.Count).Append(",");
            sb.Append("\"inFlightCount\":").Append(_inFlight.Count).Append(",");
            sb.Append("\"totalExecuted\":").Append(TotalTasksExecuted).Append(",");
            sb.Append("\"totalTimedOut\":").Append(TotalTasksTimedOut).Append(",");
            sb.Append("\"recentFlightLog\":[");
            for (int i = 0; i < _flightRecorderLog.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(_flightRecorderLog[i]);
            }
            sb.Append("]}");
            return sb.ToString();
        }
    }


    private static void RecordFlightEntry(PremiereSyncTask t, string status)
    {
        lock (_queueLock)
        {
            string entry = "{" +
                "\"taskId\":\"" + t.TaskId + "\"," +
                "\"action\":\"" + EscapeJson(t.ActionName) + "\"," +
                "\"status\":\"" + status + "\"," +
                "\"queueWaitMs\":" + t.QueueWaitMs + "," +
                "\"cepEvalMs\":" + t.CepEvalMs + "," +
                "\"totalMs\":" + t.TotalRoundTripMs + "," +
                "\"utc\":\"" + DateTime.UtcNow.ToString("HH:mm:ss.fff") + "\"" +
            "}";
            _flightRecorderLog.Add(entry);
            while (_flightRecorderLog.Count > 50)
                _flightRecorderLog.RemoveAt(0);
        }
    }


    private static void ReapStaleTasksLocked()
    {
        DateTime now = DateTime.UtcNow;
        for (int i = _priorityQueue.Count - 1; i >= 0; i--)
        {
            if ((now - _priorityQueue[i].CreatedUtc).TotalSeconds > 20.0)
            {
                PremiereSyncTask stale = _priorityQueue[i];
                _priorityQueue.RemoveAt(i);
                try { stale.DoneEvent.Set(); } catch { }
            }
        }
    }


    public static bool IsSuccessfulResult(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string value = raw.Trim();
        if (value == "undefined" || value == "null" || value.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase) ||
            value.IndexOf("EvalScript error", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (value.StartsWith("{") || value.StartsWith("["))
        {
            try
            {
                object decoded = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(value);
                var data = decoded as Dictionary<string, object>;
                if (data != null && ((data.ContainsKey("ok") && object.Equals(data["ok"], false)) ||
                    (data.ContainsKey("error") && !string.IsNullOrEmpty(Convert.ToString(data["error"]))))) return false;
            }
            catch { return false; }
        }
        return true;
    }

    public static string EnsureValidJsonOrString(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "null";
        string trimmed = raw.Trim();
        if ((trimmed.StartsWith("{") && trimmed.EndsWith("}")) || (trimmed.StartsWith("[") && trimmed.EndsWith("]")))
        {
            try { new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(trimmed); return trimmed; }
            catch { return ToJsonStringLiteral(trimmed); }
        }
        return ToJsonStringLiteral(trimmed);
    }


    public static string ToJsonStringLiteral(string s)
    {
        if (s == null) return "\"\"";
        return "\"" + EscapeJson(s) + "\"";
    }


    public static string EscapeJson(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder sb = new StringBuilder(s.Length + 16);
        foreach (char c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\"': sb.Append("\\\""); break;
                case '\r': break;
                case '\n': sb.Append("\\n"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.AppendFormat("\\u{0:x4}", (int)c);
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
