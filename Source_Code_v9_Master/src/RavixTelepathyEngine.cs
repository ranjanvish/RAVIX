using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;


namespace RavixSuite.Cortex
{
    // =========================================================================
    // 1. LIVE PREMIERE PRO TIMELINE DOM SNAPSHOT MODEL
    // =========================================================================


    public sealed class RavixTimelineClipSummary
    {
        public string ClipName { get; set; }
        public string MediaPath { get; set; }
        public string TrackType { get; set; } // "VIDEO" or "AUDIO"
        public int TrackIndex { get; set; }   // 1-based (V1=1, V2=2, A1=1)
        public double StartSeconds { get; set; }
        public double EndSeconds { get; set; }
        public double DurationSeconds { get; set; }
        public bool IsSelected { get; set; }


        public RavixTimelineClipSummary()
        {
            ClipName = string.Empty;
            MediaPath = string.Empty;
            TrackType = "VIDEO";
            TrackIndex = 1;
            StartSeconds = 0.0;
            EndSeconds = 0.0;
            DurationSeconds = 0.0;
            IsSelected = false;
        }
    }


    public sealed class RavixTimelineLiveState
    {
        public bool IsPremiereConnected { get; set; }
        public bool HasActiveSequence { get; set; }
        public string ProjectName { get; set; }
        public string ProjectPath { get; set; }
        public string SequenceName { get; set; }
        public int FrameWidth { get; set; }
        public int FrameHeight { get; set; }
        public string AspectRatioLabel { get; set; }
        public double FrameRate { get; set; }
        public double PlayheadSeconds { get; set; }
        public string PlayheadTimecode { get; set; }
        public double SequenceEndSeconds { get; set; }
        public int TotalVideoTracks { get; set; }
        public int TotalAudioTracks { get; set; }
        public int HighestOccupiedVideoTrack { get; set; }
        public int HighestOccupiedAudioTrack { get; set; }
        public int NextFreeTopVideoTrack { get; set; }
        public int NextFreeAudioTrack { get; set; }
        public string SelectedClipName { get; set; }
        public int SelectedClipTrack { get; set; }
        public DateTime LastUpdatedUtc { get; set; }
        public List<int> TracksOccupiedAtPlayhead { get; set; }
        public List<RavixTimelineClipSummary> ClipsAtPlayhead { get; set; }


        public RavixTimelineLiveState()
        {
            IsPremiereConnected = true;
            HasActiveSequence = true;
            ProjectName = "Default_Project.prproj";
            ProjectPath = string.Empty;
            SequenceName = "Main_Sequence";
            FrameWidth = 1080;
            FrameHeight = 1920;
            AspectRatioLabel = "9:16";
            FrameRate = 60.0;
            PlayheadSeconds = 0.0;
            PlayheadTimecode = "00:00:00:00";
            SequenceEndSeconds = 0.0;
            TotalVideoTracks = 3;
            TotalAudioTracks = 3;
            HighestOccupiedVideoTrack = 1;
            HighestOccupiedAudioTrack = 1;
            NextFreeTopVideoTrack = 2; // HighestOccupiedTrack + 1
            NextFreeAudioTrack = 2;
            SelectedClipName = string.Empty;
            SelectedClipTrack = 1;
            LastUpdatedUtc = DateTime.UtcNow;
            TracksOccupiedAtPlayhead = new List<int>();
            ClipsAtPlayhead = new List<RavixTimelineClipSummary>();
        }
    }


    // =========================================================================
    // 2. RAVIX FLOW TELEPATHY JOB & AUTO-BRIDGE MODEL
    // =========================================================================


    public sealed class RavixFlowJobTelepathyRecord
    {
        public string JobId { get; set; }
        public string Prompt { get; set; }
        public string Mode { get; set; } // "image", "video", "image_to_video"
        public string AspectRatio { get; set; }
        public string Status { get; set; } // "QUEUED", "GENERATING", "DOWNLOADED", "BRIDGED_TO_STUDIO", "FAILED"
        public string LocalFilePath { get; set; }
        public bool AutoBridgeToStudio { get; set; }
        public string BridgeAction { get; set; } // e.g., "overlay_top_track", "insert_clip", "append_to_end"
        public string TargetPlayheadTime { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime CompletedUtc { get; set; }


        public RavixFlowJobTelepathyRecord()
        {
            JobId = string.Empty;
            Prompt = string.Empty;
            Mode = "video";
            AspectRatio = "9:16";
            Status = "QUEUED";
            LocalFilePath = string.Empty;
            AutoBridgeToStudio = false;
            BridgeAction = "overlay_top_track";
            TargetPlayheadTime = "@playhead";
            CreatedUtc = DateTime.UtcNow;
            CompletedUtc = DateTime.MinValue;
        }
    }


    // =========================================================================
    // 3. TRI-CORE TELEPATHY ENGINE & MAGIC VARIABLE RESOLVER
    // =========================================================================


    public static class RavixTelepathyEngine
    {
        private static RavixTimelineLiveState _liveTimelineState = new RavixTimelineLiveState();
        private static readonly ReaderWriterLockSlim _stateLock = new ReaderWriterLockSlim();


        // Active & Historical Flow Jobs for Instant Polling & Auto-Bridge
        private static readonly ConcurrentDictionary<string, RavixFlowJobTelepathyRecord> _flowJobs =
            new ConcurrentDictionary<string, RavixFlowJobTelepathyRecord>(StringComparer.OrdinalIgnoreCase);


        // Pending Auto-Bridge Payloads waiting to be dispatched to RAVIX Studio CEP Panel
        private static readonly ConcurrentQueue<string> _pendingStudioBridgePayloads =
            new ConcurrentQueue<string>();


        // Rolling History of Recently Generated/Downloaded Flow Assets (for multi-scene storyboards)
        private static readonly List<string> _recentFlowAssetsHistory = new List<string>();
        private static readonly object _historyLock = new object();


        private static string _latestFlowJobId = string.Empty;
        private static string _lastUserPrompt = string.Empty;


        // =====================================================================
        // A. LIVE TIMELINE TELEMETRY UPDATER (CALLED BY /premiere_eye & CEP)
        // =====================================================================


        public static void UpdateLiveTimelineState(
            string projectName,
            string sequenceName,
            int width,
            int height,
            double fps,
            double playheadSec,
            string playheadTc,
            double seqEndSec,
            int highestVideoTrack,
            int highestAudioTrack,
            string selectedClipName,
            int selectedClipTrack,
            int[] occupiedVideoTracksAtPlayhead)
        {
            RavixOmniCortex.InitializeCore();


            _stateLock.EnterWriteLock();
            try
            {
                _liveTimelineState.IsPremiereConnected = true;
                _liveTimelineState.HasActiveSequence = !string.IsNullOrWhiteSpace(sequenceName);
                if (!string.IsNullOrWhiteSpace(projectName))
                {
                    _liveTimelineState.ProjectName = projectName;
                }
                if (!string.IsNullOrWhiteSpace(sequenceName))
                {
                    _liveTimelineState.SequenceName = sequenceName;
                }


                if (width > 0 && height > 0)
                {
                    _liveTimelineState.FrameWidth = width;
                    _liveTimelineState.FrameHeight = height;
                    _liveTimelineState.AspectRatioLabel = ComputeCanonicalAspectLabel(width, height);
                }


                if (fps > 0.0)
                {
                    _liveTimelineState.FrameRate = fps;
                }


                _liveTimelineState.PlayheadSeconds = playheadSec >= 0.0 ? playheadSec : 0.0;
                _liveTimelineState.PlayheadTimecode = !string.IsNullOrWhiteSpace(playheadTc)
                    ? playheadTc
                    : FormatSecondsToTimecode(playheadSec, _liveTimelineState.FrameRate);


                _liveTimelineState.SequenceEndSeconds = seqEndSec >= 0.0 ? seqEndSec : 0.0;
                _liveTimelineState.HighestOccupiedVideoTrack = highestVideoTrack >= 1 ? highestVideoTrack : 1;
                _liveTimelineState.HighestOccupiedAudioTrack = highestAudioTrack >= 1 ? highestAudioTrack : 1;
                _liveTimelineState.NextFreeTopVideoTrack = _liveTimelineState.HighestOccupiedVideoTrack + 1;
                _liveTimelineState.NextFreeAudioTrack = _liveTimelineState.HighestOccupiedAudioTrack + 1;


                _liveTimelineState.SelectedClipName = selectedClipName ?? string.Empty;
                _liveTimelineState.SelectedClipTrack = selectedClipTrack >= 1 ? selectedClipTrack : 1;
                _liveTimelineState.LastUpdatedUtc = DateTime.UtcNow;


                _liveTimelineState.TracksOccupiedAtPlayhead.Clear();
                if (occupiedVideoTracksAtPlayhead != null)
                {
                    for (int i = 0; i < occupiedVideoTracksAtPlayhead.Length; i++)
                    {
                        _liveTimelineState.TracksOccupiedAtPlayhead.Add(occupiedVideoTracksAtPlayhead[i]);
                    }
                }
            }
            finally
            {
                _stateLock.ExitWriteLock();
            }


            // Synchronize Magic Variables in RavixOmniCortex RAM immediately
            SyncTimelineVariablesToCortex();
        }


        private static void SyncTimelineVariablesToCortex()
        {
            _stateLock.EnterReadLock();
            try
            {
                RavixOmniCortex.SetMagicVariable("@active_sequence", _liveTimelineState.SequenceName);
                RavixOmniCortex.SetMagicVariable("@seq_aspect", _liveTimelineState.AspectRatioLabel);
                RavixOmniCortex.SetMagicVariable("@playhead", _liveTimelineState.PlayheadTimecode);
                RavixOmniCortex.SetMagicVariable("@playhead_sec", _liveTimelineState.PlayheadSeconds.ToString("0.000", CultureInfo.InvariantCulture));
                RavixOmniCortex.SetMagicVariable("@seq_end_sec", _liveTimelineState.SequenceEndSeconds.ToString("0.000", CultureInfo.InvariantCulture));
                RavixOmniCortex.SetMagicVariable("@top_track", "V" + _liveTimelineState.NextFreeTopVideoTrack.ToString(CultureInfo.InvariantCulture));
                RavixOmniCortex.SetMagicVariable("@top_track_index", _liveTimelineState.NextFreeTopVideoTrack.ToString(CultureInfo.InvariantCulture));
                RavixOmniCortex.SetMagicVariable("@free_audio_track", "A" + _liveTimelineState.NextFreeAudioTrack.ToString(CultureInfo.InvariantCulture));
                RavixOmniCortex.SetMagicVariable("@selected_clip", _liveTimelineState.SelectedClipName);
            }
            finally
            {
                _stateLock.ExitReadLock();
            }
        }


        public static RavixTimelineLiveState GetTimelineStateSnapshot()
        {
            _stateLock.EnterReadLock();
            try
            {
                RavixTimelineLiveState copy = new RavixTimelineLiveState();
                copy.IsPremiereConnected = _liveTimelineState.IsPremiereConnected;
                copy.HasActiveSequence = _liveTimelineState.HasActiveSequence;
                copy.ProjectName = _liveTimelineState.ProjectName;
                copy.ProjectPath = _liveTimelineState.ProjectPath;
                copy.SequenceName = _liveTimelineState.SequenceName;
                copy.FrameWidth = _liveTimelineState.FrameWidth;
                copy.FrameHeight = _liveTimelineState.FrameHeight;
                copy.AspectRatioLabel = _liveTimelineState.AspectRatioLabel;
                copy.FrameRate = _liveTimelineState.FrameRate;
                copy.PlayheadSeconds = _liveTimelineState.PlayheadSeconds;
                copy.PlayheadTimecode = _liveTimelineState.PlayheadTimecode;
                copy.SequenceEndSeconds = _liveTimelineState.SequenceEndSeconds;
                copy.TotalVideoTracks = _liveTimelineState.TotalVideoTracks;
                copy.TotalAudioTracks = _liveTimelineState.TotalAudioTracks;
                copy.HighestOccupiedVideoTrack = _liveTimelineState.HighestOccupiedVideoTrack;
                copy.HighestOccupiedAudioTrack = _liveTimelineState.HighestOccupiedAudioTrack;
                copy.NextFreeTopVideoTrack = _liveTimelineState.NextFreeTopVideoTrack;
                copy.NextFreeAudioTrack = _liveTimelineState.NextFreeAudioTrack;
                copy.SelectedClipName = _liveTimelineState.SelectedClipName;
                copy.SelectedClipTrack = _liveTimelineState.SelectedClipTrack;
                copy.LastUpdatedUtc = _liveTimelineState.LastUpdatedUtc;
                copy.TracksOccupiedAtPlayhead.AddRange(_liveTimelineState.TracksOccupiedAtPlayhead);
                copy.ClipsAtPlayhead.AddRange(_liveTimelineState.ClipsAtPlayhead);
                return copy;
            }
            finally
            {
                _stateLock.ExitReadLock();
            }
        }


        public static string BuildLiveTimelineSummaryString()
        {
            RavixTimelineLiveState s = GetTimelineStateSnapshot();
            if (!s.HasActiveSequence)
            {
                return "Premiere Connected | No Active Sequence Open";
            }


            return string.Format(
                CultureInfo.InvariantCulture,
                "Active Sequence: {0} ({1} {2}x{3} @ {4:0}fps) | Playhead: {5} ({6:0.00}s) | Highest Occupied Track: V{7} | Next Free Top Track: V{8}",
                s.SequenceName,
                s.AspectRatioLabel,
                s.FrameWidth,
                s.FrameHeight,
                s.FrameRate,
                s.PlayheadTimecode,
                s.PlayheadSeconds,
                s.HighestOccupiedVideoTrack,
                s.NextFreeTopVideoTrack);
        }


        // =====================================================================
        // B. RAVIX FLOW TELEPATHY & ZERO-LATENCY STUDIO BRIDGE
        // =====================================================================


        public static RavixFlowJobTelepathyRecord RegisterFlowJob(
            string jobId,
            string prompt,
            string mode,
            string aspectRatio,
            bool autoBridgeToStudio,
            string bridgeAction)
        {
            RavixOmniCortex.InitializeCore();


            if (string.IsNullOrWhiteSpace(jobId))
            {
                jobId = "FLOW_JOB_" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            }


            RavixFlowJobTelepathyRecord record = new RavixFlowJobTelepathyRecord();
            record.JobId = jobId;
            record.Prompt = prompt ?? string.Empty;
            record.Mode = string.IsNullOrWhiteSpace(mode) ? "video" : mode.ToLowerInvariant();
            record.AspectRatio = string.IsNullOrWhiteSpace(aspectRatio) ? "9:16" : aspectRatio;
            record.Status = "GENERATING";
            record.AutoBridgeToStudio = autoBridgeToStudio;
            record.BridgeAction = string.IsNullOrWhiteSpace(bridgeAction) ? "overlay_top_track" : bridgeAction;
            record.TargetPlayheadTime = RavixOmniCortex.GetMagicVariable("@playhead");
            record.CreatedUtc = DateTime.UtcNow;


            _flowJobs[jobId] = record;
            _latestFlowJobId = jobId;


            if (!string.IsNullOrWhiteSpace(prompt))
            {
                _lastUserPrompt = prompt;
                RavixOmniCortex.SetMagicVariable("@user_prompt", prompt);
            }


            RavixOmniCortex.SetMagicVariable("@latest_job_id", jobId);
            return record;
        }


        public static string NotifyFlowAssetDownloaded(string jobId, string fullLocalFilePath, string promptText)
        {
            RavixOmniCortex.InitializeCore();


            if (string.IsNullOrWhiteSpace(fullLocalFilePath))
            {
                return "{\"status\":\"ERROR\",\"reason\":\"Empty file path\"}";
            }


            // 1. Immediately index the new file in RAM File Indexer (0ms)
            RavixIndexedAsset indexed = RavixFileIndexer.IndexSingleFileFromDisk(fullLocalFilePath, true);


            // 2. Promote Magic Variables based on media type
            RavixOmniCortex.SetMagicVariable("@latest_flow_asset", fullLocalFilePath);
            if (indexed != null)
            {
                if (indexed.Category == RavixAssetCategory.Video)
                {
                    RavixOmniCortex.SetMagicVariable("@latest_video", fullLocalFilePath);
                }
                else if (indexed.Category == RavixAssetCategory.Image)
                {
                    RavixOmniCortex.SetMagicVariable("@latest_image", fullLocalFilePath);
                }
            }


            lock (_historyLock)
            {
                if (!_recentFlowAssetsHistory.Contains(fullLocalFilePath))
                {
                    _recentFlowAssetsHistory.Add(fullLocalFilePath);
                    if (_recentFlowAssetsHistory.Count > 25)
                    {
                        _recentFlowAssetsHistory.RemoveAt(0);
                    }
                }
            }


            // 3. Check if a Flow Job was waiting for this asset and has AutoBridgeToStudio enabled
            string targetJobId = !string.IsNullOrWhiteSpace(jobId) ? jobId : _latestFlowJobId;
            RavixFlowJobTelepathyRecord jobRecord = null;
            if (!string.IsNullOrWhiteSpace(targetJobId))
            {
                _flowJobs.TryGetValue(targetJobId, out jobRecord);
            }


            string autoBridgePayload = string.Empty;
            if (jobRecord != null)
            {
                jobRecord.LocalFilePath = fullLocalFilePath;
                jobRecord.CompletedUtc = DateTime.UtcNow;
                jobRecord.Status = "DOWNLOADED";


                if (jobRecord.AutoBridgeToStudio)
                {
                    RavixTimelineLiveState tl = GetTimelineStateSnapshot();
                    int targetTrack = tl.NextFreeTopVideoTrack;
                    string playhead = !string.IsNullOrWhiteSpace(jobRecord.TargetPlayheadTime)
                        ? jobRecord.TargetPlayheadTime
                        : tl.PlayheadTimecode;


                    autoBridgePayload = string.Format(
                        CultureInfo.InvariantCulture,
                        "{{\"action\":\"{0}\",\"file\":\"{1}\",\"time\":\"{2}\",\"track\":{3},\"auto_fit\":true,\"source\":\"ravix_telepathy_bridge\"}}",
                        RavixFastJson.Escape(jobRecord.BridgeAction),
                        RavixFastJson.Escape(fullLocalFilePath),
                        RavixFastJson.Escape(playhead),
                        targetTrack);


                    _pendingStudioBridgePayloads.Enqueue(autoBridgePayload);
                    jobRecord.Status = "BRIDGED_TO_STUDIO";
                }
            }


            StringBuilder sb = new StringBuilder(512);
            sb.Append("{");
            sb.Append("\"status\":\"TELEPATHY_SYNCED\",");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"job_id\":\"{0}\",", RavixFastJson.Escape(targetJobId ?? "DIRECT_DROP"));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"latest_flow_asset\":\"{0}\",", RavixFastJson.Escape(fullLocalFilePath));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"auto_bridged\":{0},", (!string.IsNullOrEmpty(autoBridgePayload)) ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"studio_bridge_payload\":{0}", string.IsNullOrEmpty(autoBridgePayload) ? "null" : autoBridgePayload);
            sb.Append("}");
            return sb.ToString();
        }


        public static bool TryDequeuePendingStudioBridgePayload(out string payloadJson)
        {
            return _pendingStudioBridgePayloads.TryDequeue(out payloadJson);
        }


        public static string GetFlowJobStatusJson(string jobId)
        {
            string lookupId = !string.IsNullOrWhiteSpace(jobId) && !string.Equals(jobId, "@latest_job_id", StringComparison.OrdinalIgnoreCase)
                ? jobId
                : _latestFlowJobId;


            RavixFlowJobTelepathyRecord rec;
            if (!string.IsNullOrWhiteSpace(lookupId) && _flowJobs.TryGetValue(lookupId, out rec))
            {
                RavixTimelineLiveState tl = GetTimelineStateSnapshot();
                StringBuilder sb = new StringBuilder(512);
                sb.Append("{");
                sb.Append("\"status\":\"OK\",");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"job_id\":\"{0}\",", RavixFastJson.Escape(rec.JobId));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"job_state\":\"{0}\",", RavixFastJson.Escape(rec.Status));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"mode\":\"{0}\",", RavixFastJson.Escape(rec.Mode));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"aspect_ratio\":\"{0}\",", RavixFastJson.Escape(rec.AspectRatio));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"local_file_path\":\"{0}\",", RavixFastJson.Escape(rec.LocalFilePath));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"auto_bridged\":{0},", rec.AutoBridgeToStudio ? "true" : "false");
                sb.Append("\"ravix_studio_bridge\":{");
                sb.Append("\"ready_endpoint\":\"POST http://127.0.0.1:17841/premiere_instant\",");
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    "\"recommended_payload\":{{\"action\":\"overlay_top_track\",\"file\":\"{0}\",\"time\":\"{1}\",\"track\":{2},\"auto_fit\":true}}",
                    RavixFastJson.Escape(string.IsNullOrEmpty(rec.LocalFilePath) ? "@latest_flow_asset" : rec.LocalFilePath),
                    RavixFastJson.Escape(tl.PlayheadTimecode),
                    tl.NextFreeTopVideoTrack);
                sb.Append("}}");
                return sb.ToString();
            }


            // Fallback to @latest_flow_asset if no explicit job record was found
            string latestAsset = RavixOmniCortex.GetMagicVariable("@latest_flow_asset");
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"status\":\"OK\",\"job_id\":\"LATEST\",\"job_state\":\"{0}\",\"local_file_path\":\"{1}\"}}",
                string.IsNullOrEmpty(latestAsset) ? "IDLE" : "DOWNLOADED",
                RavixFastJson.Escape(latestAsset));
        }


        // =====================================================================
        // C. DEEP MAGIC VARIABLE & DYNAMIC ASSET TOKEN RESOLVER
        // =====================================================================


        public static string ResolveAllTelepathyTokens(string rawPayloadOrQuery, string explicitUserQuery)
        {
            RavixOmniCortex.InitializeCore();
            SyncTimelineVariablesToCortex();


            if (string.IsNullOrEmpty(rawPayloadOrQuery))
            {
                return "{}";
            }


            if (!string.IsNullOrWhiteSpace(explicitUserQuery))
            {
                _lastUserPrompt = explicitUserQuery.Trim();
                RavixOmniCortex.SetMagicVariable("@user_prompt", _lastUserPrompt);
            }


            string resolved = RavixOmniCortex.ResolveMagicVariablesInPayload(rawPayloadOrQuery);


            // Handle dynamic inline search tokens like @asset(mahadev) or @sfx(whoosh)
            int dynamicIdx = resolved.IndexOf("@asset(", StringComparison.OrdinalIgnoreCase);
            if (dynamicIdx >= 0)
            {
                resolved = ResolveInlineSearchMacro(resolved, "@asset(", null);
            }


            int sfxIdx = resolved.IndexOf("@sfx(", StringComparison.OrdinalIgnoreCase);
            if (sfxIdx >= 0)
            {
                resolved = ResolveInlineSearchMacro(resolved, "@sfx(", "sfx");
            }


            return resolved;
        }


        private static string ResolveInlineSearchMacro(string input, string macroPrefix, string categoryHint)
        {
            StringBuilder output = new StringBuilder(input.Length + 128);
            int cursor = 0;


            while (cursor < input.Length)
            {
                int start = input.IndexOf(macroPrefix, cursor, StringComparison.OrdinalIgnoreCase);
                if (start < 0)
                {
                    output.Append(input.Substring(cursor));
                    break;
                }


                output.Append(input.Substring(cursor, start - cursor));
                int keywordStart = start + macroPrefix.Length;
                int closeParen = input.IndexOf(')', keywordStart);
                if (closeParen < 0)
                {
                    output.Append(input.Substring(start));
                    break;
                }


                string searchTerm = input.Substring(keywordStart, closeParen - keywordStart).Trim();
                RavixOmniSearchResponse omni = RavixOmniCortex.ExecuteOmniQuery(searchTerm + (categoryHint != null ? " " + categoryHint : ""), 1);
                if (omni.MatchedAssets != null && omni.MatchedAssets.Count > 0)
                {
                    output.Append(RavixFastJson.Escape(omni.MatchedAssets[0].Asset.FullDiskPath));
                }
                else
                {
                    output.Append(RavixFastJson.Escape(RavixOmniCortex.GetMagicVariable("@latest_flow_asset")));
                }


                cursor = closeParen + 1;
            }


            return output.ToString();
        }


        // =====================================================================
        // D. HELPER UTILITIES (ASPECT RATIO & SMPTE TIMECODE FORMATTER)
        // =====================================================================


        private static string ComputeCanonicalAspectLabel(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return "16:9";
            }


            double ratio = (double)width / (double)height;
            if (Math.Abs(ratio - (9.0 / 16.0)) < 0.05) return "9:16";
            if (Math.Abs(ratio - (16.0 / 9.0)) < 0.05) return (width >= 3840) ? "4K (16:9)" : "16:9";
            if (Math.Abs(ratio - (4.0 / 5.0)) < 0.05) return "4:5";
            if (Math.Abs(ratio - 1.0) < 0.05) return "1:1";
            return width.ToString(CultureInfo.InvariantCulture) + "x" + height.ToString(CultureInfo.InvariantCulture);
        }


        public static string FormatSecondsToTimecode(double totalSeconds, double fps)
        {
            if (totalSeconds < 0.0 || double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds))
            {
                totalSeconds = 0.0;
            }


            int roundedFps = (fps > 0.0) ? (int)Math.Round(fps) : 30;
            if (roundedFps <= 0)
            {
                roundedFps = 30;
            }


            int totalWholeSeconds = (int)Math.Floor(totalSeconds);
            int hours = totalWholeSeconds / 3600;
            int minutes = (totalWholeSeconds % 3600) / 60;
            int seconds = totalWholeSeconds % 60;
            int frames = (int)Math.Floor((totalSeconds - totalWholeSeconds) * roundedFps);
            if (frames >= roundedFps)
            {
                frames = roundedFps - 1;
            }


            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}:{2:00}:{3:00}",
                hours,
                minutes,
                seconds,
                frames);
        }
    }
}
