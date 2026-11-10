using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;


namespace RavixSuite.Cortex
{
    // =========================================================================
    // 1. SANITY AUDIT REPORT & DIAGNOSTIC MODELS
    // =========================================================================


    public enum RavixSanitySeverity
    {
        Info = 0,
        Suggestion = 1,
        AutoHealed = 2,
        Warning = 3,
        CriticalBlocker = 4
    }


    public sealed class RavixSanityIssue
    {
        public string GuardCode { get; set; }
        public RavixSanitySeverity Severity { get; set; }
        public string Message { get; set; }
        public string AutoFixApplied { get; set; }
        public string RecommendedEndpoint { get; set; }
        public string RecommendedPayloadJson { get; set; }


        public RavixSanityIssue()
        {
            GuardCode = "GUARD_OK";
            Severity = RavixSanitySeverity.Info;
            Message = string.Empty;
            AutoFixApplied = string.Empty;
            RecommendedEndpoint = string.Empty;
            RecommendedPayloadJson = "{}";
        }
    }


    public sealed class RavixSanityAuditResult
    {
        public bool IsSafeToExecute { get; set; }
        public bool WasAutoHealed { get; set; }
        public int TotalChecksRun { get; set; }
        public string TargetEndpoint { get; set; }
        public string OriginalPayloadJson { get; set; }
        public string HealedPayloadJson { get; set; }
        public string DidYouMeanSuggestion { get; set; }
        public List<RavixSanityIssue> Issues { get; set; }
        public List<string> ShadowWarnings { get; set; }
        public List<string> ProactiveNextSteps { get; set; }


        public RavixSanityAuditResult()
        {
            IsSafeToExecute = true;
            WasAutoHealed = false;
            TotalChecksRun = 12;
            TargetEndpoint = "http://127.0.0.1:17841/premiere_instant";
            OriginalPayloadJson = "{}";
            HealedPayloadJson = "{}";
            DidYouMeanSuggestion = string.Empty;
            Issues = new List<RavixSanityIssue>();
            ShadowWarnings = new List<string>();
            ProactiveNextSteps = new List<string>();
        }
    }


    // =========================================================================
    // 2. COMPLETE 12-GUARD PROACTIVE SHADOW SUGGESTIONS & SANITY ENGINE
    // =========================================================================


    public static class RavixSanityValidator
    {
        // ---------------------------------------------------------------------
        // A. MASTER ENRICHER FOR /ravix_omni_search AND /ravix_ask RESPONSES
        // ---------------------------------------------------------------------


        public static void EnrichAndValidateResponse(RavixOmniSearchResponse response)
        {
            if (response == null)
            {
                return;
            }


            RavixOmniCortex.InitializeCore();
            RavixTimelineLiveState tl = RavixTelepathyEngine.GetTimelineStateSnapshot();
            response.LiveTimelineSummary = RavixTelepathyEngine.BuildLiveTimelineSummaryString();


            // GUARD 12: "Did You Mean?" when query has no intent match or low confidence
            if (response.TopIntent == null || response.TopIntent.Blueprint == null)
            {
                string didYouMean = BuildDidYouMeanSuggestion(response.RawQuery, response.MatchedAssets);
                if (!string.IsNullOrEmpty(didYouMean))
                {
                    response.ShadowWarnings.Add(didYouMean);
                }
                return;
            }


            if (response.TopIntent.ConfidenceScore < 72.0 && response.AlternativeIntents.Count > 0)
            {
                RavixIntentBlueprint alt = response.AlternativeIntents[0].Blueprint;
                response.ShadowWarnings.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "SHADOW_HINT [DID_YOU_MEAN]: Top match is '{0}' ({1:0.0}%). Did you mean '{2}' ({3})?",
                    response.TopIntent.Blueprint.Title,
                    response.TopIntent.ConfidenceScore,
                    alt.Title,
                    alt.IntentId));
            }


            RavixIntentBlueprint bp = response.TopIntent.Blueprint;
            string payload = response.TopIntent.ResolvedPayloadJson ?? "{}";


            // Run full payload pre-flight audit and auto-healing
            RavixSanityAuditResult audit = AuditIntentAndPayload(bp, response.RawQuery, payload, response.MatchedAssets, tl);


            response.TopIntent.ResolvedPayloadJson = audit.HealedPayloadJson;


            for (int i = 0; i < audit.ShadowWarnings.Count; i++)
            {
                if (!response.ShadowWarnings.Contains(audit.ShadowWarnings[i]))
                {
                    response.ShadowWarnings.Add(audit.ShadowWarnings[i]);
                }
            }


            for (int i = 0; i < audit.ProactiveNextSteps.Count; i++)
            {
                string nextMsg = "NEXT_STEP_SUGGESTION: " + audit.ProactiveNextSteps[i];
                if (!response.ShadowWarnings.Contains(nextMsg))
                {
                    response.ShadowWarnings.Add(nextMsg);
                }
            }


            // Also validate Matched Smart Recipe steps if a recipe was matched
            if (response.MatchedRecipe != null)
            {
                ValidateAndHealSmartRecipeInPlace(response.MatchedRecipe, response.RawQuery, response.MatchedAssets, tl, response.ShadowWarnings);
            }
        }


        // ---------------------------------------------------------------------
        // B. CORE 12-GUARD AUDITOR & PAYLOAD AUTO-HEALER
        // ---------------------------------------------------------------------


        public static RavixSanityAuditResult AuditIntentAndPayload(
            RavixIntentBlueprint bp,
            string rawQuery,
            string resolvedPayloadJson,
            List<RavixScoredAssetMatch> matchedAssets,
            RavixTimelineLiveState tl)
        {
            RavixSanityAuditResult audit = new RavixSanityAuditResult();
            audit.OriginalPayloadJson = string.IsNullOrWhiteSpace(resolvedPayloadJson) ? "{}" : resolvedPayloadJson;
            audit.HealedPayloadJson = RavixTelepathyEngine.ResolveAllTelepathyTokens(audit.OriginalPayloadJson, rawQuery);
            if (!string.Equals(audit.OriginalPayloadJson, audit.HealedPayloadJson, StringComparison.Ordinal))
            {
                audit.WasAutoHealed = true;
            }


            if (bp != null)
            {
                audit.TargetEndpoint = bp.ExactEndpoint;
            }


            if (tl == null)
            {
                tl = RavixTelepathyEngine.GetTimelineStateSnapshot();
            }


            string intentId = (bp != null && bp.IntentId != null) ? bp.IntentId : string.Empty;
            string currentJson = audit.HealedPayloadJson;


            // =================================================================
            // GUARD 01: ACTIVE SEQUENCE EXISTENCE GUARD
            // =================================================================
            if (bp != null && bp.RequiresActiveSequence && !tl.HasActiveSequence)
            {
                AddIssue(
                    audit,
                    "GUARD_01_NO_ACTIVE_SEQUENCE",
                    RavixSanitySeverity.Warning,
                    "Premiere Pro currently has no active sequence open. Any timeline surgery will fail until a sequence is created or opened.",
                    "Prepend 'architect_sequence' (9:16 or 16:9) before executing '" + intentId + "'.",
                    "POST http://127.0.0.1:17841/premiere_instant",
                    "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"9:16\",\"width\":1080,\"height\":1920,\"fps\":60}");
            }


            // =================================================================
            // GUARD 02: EMPTY TRACK / WRONG TRACK TARGET AT PLAYHEAD HEALER
            // =================================================================
            int requestedVideoTrack = ExtractRequestedVideoTrack(rawQuery, currentJson);
            if (requestedVideoTrack > 0 && IsClipModificationIntent(intentId, currentJson))
            {
                bool isOccupied = IsVideoTrackOccupiedAtPlayhead(tl, requestedVideoTrack);
                if (!isOccupied)
                {
                    int actualOccupiedTrack = GetBestOccupiedVideoTrackAtPlayhead(tl);
                    currentJson = ReplaceOrInjectJsonIntProperty(currentJson, "track", actualOccupiedTrack);
                    audit.WasAutoHealed = true;


                    AddIssue(
                        audit,
                        "GUARD_02_EMPTY_TRACK_HEALED",
                        RavixSanitySeverity.AutoHealed,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Track V{0} is empty at playhead ({1} / {2:0.00}s). Clip is actually on Track V{3}.",
                            requestedVideoTrack,
                            tl.PlayheadTimecode,
                            tl.PlayheadSeconds,
                            actualOccupiedTrack),
                        string.Format(CultureInfo.InvariantCulture, "Auto-healed payload property \"track\":{0} -> \"track\":{1}.", requestedVideoTrack, actualOccupiedTrack),
                        bp != null ? bp.ExactEndpoint : "POST http://127.0.0.1:17841/premiere_instant",
                        currentJson);
                }
            }


            // =================================================================
            // GUARD 03: BASE TRACK (V1) OVERWRITE PREVENTION ON OVERLAY
            // =================================================================
            bool isInsertOnV1 = string.Equals(intentId, "STUDIO_INSERT_BASE_TRACK_V1", StringComparison.OrdinalIgnoreCase) ||
                                (currentJson.IndexOf("\"action\":\"insert_clip\"", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                 ExtractIntProperty(currentJson, "track", 1) == 1);


            if (isInsertOnV1 && tl.HighestOccupiedVideoTrack >= 1 && tl.PlayheadSeconds < tl.SequenceEndSeconds && ContainsOverlayIntentHint(rawQuery))
            {
                int safeTopTrack = tl.NextFreeTopVideoTrack;
                currentJson = ReplaceOrInjectJsonStringProperty(currentJson, "action", "overlay_top_track");
                currentJson = ReplaceOrInjectJsonIntProperty(currentJson, "track", safeTopTrack);
                audit.WasAutoHealed = true;


                AddIssue(
                    audit,
                    "GUARD_03_OVERWRITE_PREVENTION",
                    RavixSanitySeverity.AutoHealed,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Track V1 is already occupied at playhead ({0}). Inserting B-Roll on V1 would split or overwrite primary A-Roll footage.",
                        tl.PlayheadTimecode),
                    string.Format(CultureInfo.InvariantCulture, "Promoted action to 'overlay_top_track' on HighestOccupiedTrack + 1 (V{0}).", safeTopTrack),
                    "POST http://127.0.0.1:17841/premiere_instant",
                    currentJson);
            }


            // =================================================================
            // GUARD 04: MISSING DISK FILE / UNRESOLVED @latest_flow_asset HEALER
            // =================================================================
            string payloadFilePath = ExtractStringProperty(currentJson, "file");
            if (string.IsNullOrEmpty(payloadFilePath))
            {
                payloadFilePath = ExtractStringProperty(currentJson, "source_image");
            }


            bool intentNeedsFile = RequiresMediaFile(bp, currentJson);
            if (intentNeedsFile)
            {
                bool fileMissingOrInvalid = string.IsNullOrWhiteSpace(payloadFilePath) ||
                                            payloadFilePath.StartsWith("@", StringComparison.Ordinal) ||
                                            (!payloadFilePath.StartsWith("PREMIERE_BIN://", StringComparison.OrdinalIgnoreCase) && !File.Exists(payloadFilePath));


                if (fileMissingOrInvalid)
                {
                    string bestFallbackPath = ResolveBestFallbackAssetPath(rawQuery, matchedAssets, intentId);
                    if (!string.IsNullOrWhiteSpace(bestFallbackPath))
                    {
                        if (currentJson.IndexOf("\"source_image\":", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            currentJson = ReplaceOrInjectJsonStringProperty(currentJson, "source_image", bestFallbackPath);
                        }
                        else
                        {
                            currentJson = ReplaceOrInjectJsonStringProperty(currentJson, "file", bestFallbackPath);
                        }
                        audit.WasAutoHealed = true;


                        AddIssue(
                            audit,
                            "GUARD_04_MISSING_FILE_AUTO_BOUND",
                            RavixSanitySeverity.AutoHealed,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Target file '{0}' was empty or missing on disk.",
                                string.IsNullOrEmpty(payloadFilePath) ? "@latest_flow_asset" : payloadFilePath),
                            string.Format(CultureInfo.InvariantCulture, "Auto-bound best matching RAM-indexed asset: '{0}'.", bestFallbackPath),
                            bp != null ? bp.ExactEndpoint : "POST http://127.0.0.1:17841/premiere_instant",
                            currentJson);
                    }
                    else
                    {
                        AddIssue(
                            audit,
                            "GUARD_04_NO_MEDIA_AVAILABLE",
                            RavixSanitySeverity.Warning,
                            "No valid local media file found in @latest_flow_asset or RAM Index for this operation.",
                            "Generate media first via POST /flow_generate or check indexed files via GET /ravix_locate?q=recent.",
                            "GET http://127.0.0.1:17841/ravix_locate?q=recent",
                            "{}");
                    }
                }
            }


            // =================================================================
            // GUARD 05: ASPECT RATIO MISMATCH & GAUSSIAN BLUR FILL ADVISOR
            // =================================================================
            if (tl.HasActiveSequence && matchedAssets != null && matchedAssets.Count > 0)
            {
                RavixIndexedAsset topAsset = matchedAssets[0].Asset;
                if (topAsset != null && (topAsset.Category == RavixAssetCategory.Video || topAsset.Category == RavixAssetCategory.Image))
                {
                    bool seqVertical = string.Equals(tl.AspectRatioLabel, "9:16", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(tl.AspectRatioLabel, "4:5", StringComparison.OrdinalIgnoreCase);
                    bool assetHorizontal = !string.IsNullOrEmpty(topAsset.DimensionsOrAspect) &&
                                           topAsset.DimensionsOrAspect.IndexOf("16:9", StringComparison.OrdinalIgnoreCase) >= 0;


                    if (seqVertical && assetHorizontal)
                    {
                        if (currentJson.IndexOf("\"auto_fit\":", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            currentJson = InjectJsonPropertyBeforeEnd(currentJson, "\"auto_fit\":true");
                            audit.WasAutoHealed = true;
                        }


                        AddIssue(
                            audit,
                            "GUARD_05_ASPECT_MISMATCH_ADVISORY",
                            RavixSanitySeverity.Suggestion,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Asset '{0}' is 16:9 widescreen, while active sequence '{1}' is {2} vertical.",
                                topAsset.FileName,
                                tl.SequenceName,
                                tl.AspectRatioLabel),
                            "Injected \"auto_fit\":true. For a blurred background look, run 'synthesize_blur_bg' (RECIPE_04_16_9_TO_9_16_BLUR_CONVERT).",
                            "POST http://127.0.0.1:17841/premiere_instant",
                            "{\"action\":\"synthesize_blur_bg\",\"blur_px\":45,\"bg_scale\":185,\"fg_scale\":100}");
                    }
                }
            }


            // =================================================================
            // GUARD 06: PLAYHEAD OUT-OF-BOUNDS CLAMPER
            // =================================================================
            if (tl.HasActiveSequence && tl.SequenceEndSeconds > 0.1 && IsPlayheadBoundsSensitive(intentId, currentJson))
            {
                if (tl.PlayheadSeconds > tl.SequenceEndSeconds)
                {
                    double clampedSec = Math.Max(0.0, tl.SequenceEndSeconds - 0.5);
                    string clampedTc = RavixTelepathyEngine.FormatSecondsToTimecode(clampedSec, tl.FrameRate);
                    currentJson = ReplaceOrInjectJsonStringProperty(currentJson, "time", clampedTc);
                    audit.WasAutoHealed = true;


                    AddIssue(
                        audit,
                        "GUARD_06_PLAYHEAD_PAST_SEQUENCE_END",
                        RavixSanitySeverity.AutoHealed,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "Playhead ({0:0.00}s / {1}) is beyond sequence out-point ({2:0.00}s).",
                            tl.PlayheadSeconds,
                            tl.PlayheadTimecode,
                            tl.SequenceEndSeconds),
                        string.Format(CultureInfo.InvariantCulture, "Clamped target timecode in payload to safe inside-bounds position '{0}' ({1:0.00}s).", clampedTc, clampedSec),
                        bp != null ? bp.ExactEndpoint : "POST http://127.0.0.1:17841/premiere_instant",
                        currentJson);
                }
            }


            // =================================================================
            // GUARD 07: DIGITAL AUDIO CLIPPING GUARD & AUTO-DUCKING ADVISOR
            // =================================================================
            if (currentJson.IndexOf("\"gain_db\":", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double requestedDb = ExtractDoubleProperty(currentJson, "gain_db", 0.0);
                if (requestedDb > 6.0)
                {
                    currentJson = ReplaceOrInjectJsonDoubleProperty(currentJson, "gain_db", 6.0);
                    audit.WasAutoHealed = true;


                    AddIssue(
                        audit,
                        "GUARD_07_AUDIO_CLIPPING_CLAMPED",
                        RavixSanitySeverity.AutoHealed,
                        string.Format(CultureInfo.InvariantCulture, "Requested audio gain (+{0:0.0}dB) risks harsh digital 0dBFS clipping in Premiere Pro.", requestedDb),
                        "Clamped \"gain_db\" to safe ceiling +6.0dB (use 'normalize_peak' to -1.5dB for louder clean speech).",
                        "POST http://127.0.0.1:17841/premiere_instant",
                        currentJson);
                }
                else if (requestedDb < -60.0)
                {
                    currentJson = ReplaceOrInjectJsonDoubleProperty(currentJson, "gain_db", -60.0);
                    audit.WasAutoHealed = true;
                }
            }


            if ((intentId.IndexOf("SFX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 intentId.IndexOf("MUSIC", StringComparison.OrdinalIgnoreCase) >= 0) &&
                tl.HighestOccupiedAudioTrack >= 1)
            {
                audit.ProactiveNextSteps.Add(
                    "Voiceover track A1 is active — run POST /premiere_instant {\"action\":\"audio_auto_duck\",\"voice_track\":1,\"music_track\":2,\"duck_db\":-18.0} to keep speech crystal clear.");
            }


            // =================================================================
            // GUARD 08: TRANSITION CUT-POINT PROXIMITY VERIFIER
            // =================================================================
            if (intentId.StartsWith("STUDIO_TRANSITION_", StringComparison.OrdinalIgnoreCase) ||
                currentJson.IndexOf("\"action\":\"apply_transition\"", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (tl.ClipsAtPlayhead != null && tl.ClipsAtPlayhead.Count > 0)
                {
                    RavixTimelineClipSummary clip = tl.ClipsAtPlayhead[0];
                    double distToStart = Math.Abs(tl.PlayheadSeconds - clip.StartSeconds);
                    double distToEnd = Math.Abs(clip.EndSeconds - tl.PlayheadSeconds);
                    double nearestCutDist = Math.Min(distToStart, distToEnd);


                    if (nearestCutDist > 1.0 && clip.DurationSeconds > 2.5)
                    {
                        string nearestCutTc = RavixTelepathyEngine.FormatSecondsToTimecode(
                            distToStart < distToEnd ? clip.StartSeconds : clip.EndSeconds,
                            tl.FrameRate);


                        AddIssue(
                            audit,
                            "GUARD_08_TRANSITION_MID_CLIP_WARNING",
                            RavixSanitySeverity.Suggestion,
                            string.Format(
                                CultureInfo.InvariantCulture,
                                "Playhead ({0:0.00}s) is in the middle of clip '{1}' ({2:0.00}s - {3:0.00}s), {4:0.00}s away from a cut point.",
                                tl.PlayheadSeconds,
                                clip.ClipName,
                                clip.StartSeconds,
                                clip.EndSeconds,
                                nearestCutDist),
                            string.Format(CultureInfo.InvariantCulture, "Either run 'razor_cut' at playhead first, or snap transition to nearest edit cut at {0}.", nearestCutTc),
                            "POST http://127.0.0.1:17841/premiere_instant",
                            "{\"action\":\"razor_cut\",\"time\":\"@playhead\",\"track\":1}");
                    }
                }
            }


            // =================================================================
            // GUARD 09: CAPTION & GRAPHIC SAFE-ZONE COORDINATE CLAMPER (9:16)
            // =================================================================
            if (string.Equals(tl.AspectRatioLabel, "9:16", StringComparison.OrdinalIgnoreCase) &&
                (intentId.IndexOf("TEXT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 intentId.IndexOf("CAPTION", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 currentJson.IndexOf("\"action\":\"insert_text_graphic\"", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                double posY = ExtractDoubleProperty(currentJson, "pos_y", 1320.0);
                if (posY < 280.0 || posY > 1520.0)
                {
                    double safeY = (posY < 280.0) ? 320.0 : 1380.0;
                    currentJson = ReplaceOrInjectJsonDoubleProperty(currentJson, "pos_y", safeY);
                    audit.WasAutoHealed = true;


                    AddIssue(
                        audit,
                        "GUARD_09_VERTICAL_SAFE_ZONE_CLAMPED",
                        RavixSanitySeverity.AutoHealed,
                        string.Format(CultureInfo.InvariantCulture, "Graphic Y-coordinate ({0:0}px) falls inside the Reels/Shorts/TikTok UI dead-zone.", posY),
                        string.Format(CultureInfo.InvariantCulture, "Clamped \"pos_y\" to safe visibility zone ({0:0}px).", safeY),
                        "POST http://127.0.0.1:17841/premiere_instant",
                        currentJson);
                }
            }


            // =================================================================
            // GUARD 10: SPEED-RAMP & DURATION ZERO/NEGATIVE SANITY CLAMPER
            // =================================================================
            if (currentJson.IndexOf("\"duration_sec\":", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double dur = ExtractDoubleProperty(currentJson, "duration_sec", 3.0);
                if (dur <= 0.05 || dur > 300.0)
                {
                    double clampedDur = (dur <= 0.05) ? 3.0 : 60.0;
                    currentJson = ReplaceOrInjectJsonDoubleProperty(currentJson, "duration_sec", clampedDur);
                    audit.WasAutoHealed = true;


                    AddIssue(
                        audit,
                        "GUARD_10_DURATION_CLAMPED",
                        RavixSanitySeverity.AutoHealed,
                        string.Format(CultureInfo.InvariantCulture, "Invalid clip duration ({0:0.00}s) detected in payload.", dur),
                        string.Format(CultureInfo.InvariantCulture, "Clamped \"duration_sec\" to {0:0.0}s.", clampedDur),
                        "POST http://127.0.0.1:17841/premiere_instant",
                        currentJson);
                }
            }


            if (currentJson.IndexOf("\"speed_percent\":", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double spd = ExtractDoubleProperty(currentJson, "speed_percent", 100.0);
                if (spd < 5.0 || spd > 2000.0)
                {
                    double clampedSpd = (spd < 5.0) ? 25.0 : 400.0;
                    currentJson = ReplaceOrInjectJsonDoubleProperty(currentJson, "speed_percent", clampedSpd);
                    audit.WasAutoHealed = true;
                }
            }


            // =================================================================
            // GUARD 11: FLOW GENERATION -> PREMIERE AUTO-BRIDGE PROACTIVE HINT
            // =================================================================
            if (bp != null && bp.TargetSystem == RavixTargetSystem.RavixFlow &&
                intentId.StartsWith("FLOW_GEN_", StringComparison.OrdinalIgnoreCase))
            {
                audit.ProactiveNextSteps.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "Set \"ravix_studio_bridge\":true in /flow_generate payload to auto-overlay the generated media onto Track V{0} at {1} in Premiere Pro with 0ms polling.",
                    tl.NextFreeTopVideoTrack,
                    tl.PlayheadTimecode));
            }


            audit.HealedPayloadJson = currentJson;
            return audit;
        }


        // ---------------------------------------------------------------------
        // C. DIRECT PAYLOAD & BATCH ARRAY VALIDATOR (FOR /premiere_instant & /premiere_batch)
        // ---------------------------------------------------------------------


        public static RavixSanityAuditResult ValidateAndHealDirectPayload(string rawPayloadJson)
        {
            RavixTimelineLiveState tl = RavixTelepathyEngine.GetTimelineStateSnapshot();
            return AuditIntentAndPayload(null, null, rawPayloadJson, null, tl);
        }


        public static void ValidateAndHealSmartRecipeInPlace(
            RavixSmartRecipe recipe,
            string rawQuery,
            List<RavixScoredAssetMatch> matchedAssets,
            RavixTimelineLiveState tl,
            List<string> warningCollector)
        {
            if (recipe == null || recipe.Steps == null)
            {
                return;
            }


            for (int i = 0; i < recipe.Steps.Count; i++)
            {
                RavixSmartRecipeStep step = recipe.Steps[i];
                if (step == null)
                {
                    continue;
                }


                string resolvedStepPayload = RavixTelepathyEngine.ResolveAllTelepathyTokens(step.PayloadTemplate, rawQuery);
                RavixSanityAuditResult stepAudit = AuditIntentAndPayload(null, rawQuery, resolvedStepPayload, matchedAssets, tl);
                step.PayloadTemplate = stepAudit.HealedPayloadJson;


                if (warningCollector != null && stepAudit.WasAutoHealed)
                {
                    for (int w = 0; w < stepAudit.ShadowWarnings.Count; w++)
                    {
                        string msg = "[RECIPE STEP " + step.StepOrder.ToString(CultureInfo.InvariantCulture) + "] " + stepAudit.ShadowWarnings[w];
                        if (!warningCollector.Contains(msg))
                        {
                            warningCollector.Add(msg);
                        }
                    }
                }
            }
        }


        // ---------------------------------------------------------------------
        // D. FAST JSON SERIALIZER FOR AUDIT REPORTS (/ravix_sanity_check)
        // ---------------------------------------------------------------------


        public static string SerializeAuditResultJson(RavixSanityAuditResult audit)
        {
            if (audit == null)
            {
                return "{\"status\":\"ERROR\",\"reason\":\"Null audit result\"}";
            }


            StringBuilder sb = new StringBuilder(1024);
            sb.Append("{");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"is_safe_to_execute\":{0},", audit.IsSafeToExecute ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"was_auto_healed\":{0},", audit.WasAutoHealed ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"total_checks_run\":{0},", audit.TotalChecksRun);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"target_endpoint\":\"{0}\",", RavixFastJson.Escape(audit.TargetEndpoint));
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"healed_payload\":{0},", string.IsNullOrWhiteSpace(audit.HealedPayloadJson) ? "{}" : audit.HealedPayloadJson);
            sb.AppendFormat(CultureInfo.InvariantCulture, "\"did_you_mean\":\"{0}\",", RavixFastJson.Escape(audit.DidYouMeanSuggestion));


            sb.Append("\"issues\":[");
            for (int i = 0; i < audit.Issues.Count; i++)
            {
                RavixSanityIssue iss = audit.Issues[i];
                if (i > 0) sb.Append(",");
                sb.Append("{");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"code\":\"{0}\",", RavixFastJson.Escape(iss.GuardCode));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"severity\":\"{0}\",", RavixFastJson.Escape(iss.Severity.ToString()));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"message\":\"{0}\",", RavixFastJson.Escape(iss.Message));
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"auto_fix\":\"{0}\"", RavixFastJson.Escape(iss.AutoFixApplied));
                sb.Append("}");
            }
            sb.Append("],");


            sb.Append("\"shadow_warnings\":[");
            for (int i = 0; i < audit.ShadowWarnings.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"{0}\"", RavixFastJson.Escape(audit.ShadowWarnings[i]));
            }
            sb.Append("],");


            sb.Append("\"proactive_next_steps\":[");
            for (int i = 0; i < audit.ProactiveNextSteps.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.AppendFormat(CultureInfo.InvariantCulture, "\"{0}\"", RavixFastJson.Escape(audit.ProactiveNextSteps[i]));
            }
            sb.Append("]}");
            return sb.ToString();
        }


        // ---------------------------------------------------------------------
        // E. INTERNAL BILINGUAL "DID YOU MEAN?" & JSON SURGERY UTILITIES
        // ---------------------------------------------------------------------


        private static void AddIssue(
            RavixSanityAuditResult audit,
            string code,
            RavixSanitySeverity severity,
            string message,
            string autoFix,
            string recEndpoint,
            string recPayload)
        {
            RavixSanityIssue issue = new RavixSanityIssue();
            issue.GuardCode = code;
            issue.Severity = severity;
            issue.Message = message;
            issue.AutoFixApplied = autoFix;
            issue.RecommendedEndpoint = recEndpoint;
            issue.RecommendedPayloadJson = recPayload;


            audit.Issues.Add(issue);
            audit.ShadowWarnings.Add(string.Format(
                CultureInfo.InvariantCulture,
                "{0} [{1}]: {2} {3}",
                severity == RavixSanitySeverity.AutoHealed ? "SHADOW_HEAL" : "SHADOW_GUARD",
                code,
                message,
                autoFix));
        }


        private static string BuildDidYouMeanSuggestion(string rawQuery, List<RavixScoredAssetMatch> matchedAssets)
        {
            if (matchedAssets != null && matchedAssets.Count > 0)
            {
                RavixIndexedAsset topFile = matchedAssets[0].Asset;
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "SHADOW_HINT [ASSET_FOUND_NO_ACTION]: Found local file '{0}' ({1}). Did you mean: 'overlay {0} on top track' (POST /premiere_instant {{\"action\":\"overlay_top_track\",\"file\":\"{2}\"}})?",
                    topFile.FileName,
                    topFile.Category,
                    RavixFastJson.Escape(topFile.FullDiskPath));
            }


            if (string.IsNullOrWhiteSpace(rawQuery))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Try 'overlay_top_track', 'viral_hook_setup', 'architect 9:16 sequence', 'audio_auto_duck', or 'flow_generate video'.";
            }


            string q = rawQuery.ToLowerInvariant();
            if (q.Contains("broll") || q.Contains("b-roll") || q.Contains("upar") || q.Contains("top") || q.Contains("stack"))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Did you mean 'STUDIO_OVERLAY_TOP_TRACK' (POST /premiere_instant -> places @latest_flow_asset on HighestOccupiedTrack + 1)?";
            }
            if (q.Contains("zoom") || q.Contains("punch") || q.Contains("pass") || q.Contains("creep"))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Did you mean 'smart_zoom' (modes: 'punch_in', 'punch_out', 'slow_creep', 'pan_left_right', 'reset')?";
            }
            if (q.Contains("flow") || q.Contains("generate") || q.Contains("ai") || q.Contains("photo") || q.Contains("banao"))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Did you mean 'FLOW_GEN_VIDEO_9_16' or 'FLOW_GEN_IMAGE_4_5' (POST /flow_generate via RAVIX Flow)?";
            }
            if (q.Contains("audio") || q.Contains("awaaz") || q.Contains("music") || q.Contains("bgm") || q.Contains("duck"))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Did you mean 'STUDIO_AUDIO_AUTO_DUCK' (-18dB under voiceover) or 'STUDIO_AUDIO_BOOST_VOICE' (-1.5dB peak normalize)?";
            }
            if (q.Contains("cut") || q.Contains("kaato") || q.Contains("trim") || q.Contains("gap") || q.Contains("khali"))
            {
                return "SHADOW_HINT [DID_YOU_MEAN]: Did you mean 'STUDIO_RAZOR_CUT_PLAYHEAD' or 'STUDIO_MAGNETIC_GAP_CLOSER' (close_all_gaps)?";
            }


            return "SHADOW_HINT [DID_YOU_MEAN]: No exact command matched '" + RavixFastJson.Escape(rawQuery.Trim()) + "'. Query GET /ravix_locate?q=" + RavixFastJson.Escape(rawQuery.Trim()) + " for files or GET /premiere_brain?topic=all for full DOM reference.";
        }


        private static bool IsVideoTrackOccupiedAtPlayhead(RavixTimelineLiveState tl, int trackIndex)
        {
            if (tl == null || trackIndex < 1)
            {
                return false;
            }


            if (tl.TracksOccupiedAtPlayhead != null && tl.TracksOccupiedAtPlayhead.Count > 0)
            {
                return tl.TracksOccupiedAtPlayhead.Contains(trackIndex);
            }


            return trackIndex <= tl.HighestOccupiedVideoTrack;
        }


        private static int GetBestOccupiedVideoTrackAtPlayhead(RavixTimelineLiveState tl)
        {
            if (tl != null && tl.TracksOccupiedAtPlayhead != null && tl.TracksOccupiedAtPlayhead.Count > 0)
            {
                return tl.TracksOccupiedAtPlayhead[0];
            }
            return 1;
        }


        private static int ExtractRequestedVideoTrack(string rawQuery, string payloadJson)
        {
            if (!string.IsNullOrWhiteSpace(rawQuery))
            {
                string lower = " " + rawQuery.ToLowerInvariant() + " ";
                for (int t = 1; t <= 9; t++)
                {
                    string vTok = " v" + t.ToString(CultureInfo.InvariantCulture) + " ";
                    string trkTok = " track " + t.ToString(CultureInfo.InvariantCulture) + " ";
                    if (lower.Contains(vTok) || lower.Contains(trkTok))
                    {
                        return t;
                    }
                }
            }


            return ExtractIntProperty(payloadJson, "track", 0);
        }


        private static bool IsClipModificationIntent(string intentId, string payloadJson)
        {
            if (!string.IsNullOrEmpty(intentId))
            {
                if (intentId.StartsWith("STUDIO_ZOOM_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_TRIM_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_RAZOR_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_COLOR_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_EFFECT_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_TRANSITION_", StringComparison.OrdinalIgnoreCase) ||
                    intentId.StartsWith("STUDIO_SPEED_", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(intentId, "STUDIO_RIPPLE_DELETE_CLIP", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }


            if (!string.IsNullOrEmpty(payloadJson))
            {
                return payloadJson.IndexOf("\"smart_zoom\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       payloadJson.IndexOf("\"razor_cut\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       payloadJson.IndexOf("\"precision_trim\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       payloadJson.IndexOf("\"color_grade\"", StringComparison.OrdinalIgnoreCase) >= 0;
            }


            return false;
        }


        private static bool IsPlayheadBoundsSensitive(string intentId, string payloadJson)
        {
            return IsClipModificationIntent(intentId, payloadJson);
        }


        private static bool ContainsOverlayIntentHint(string rawQuery)
        {
            if (string.IsNullOrWhiteSpace(rawQuery))
            {
                return false;
            }


            string lower = rawQuery.ToLowerInvariant();
            return lower.Contains("b-roll") || lower.Contains("broll") || lower.Contains("overlay") ||
                   lower.Contains("upar") || lower.Contains("top");
        }


        private static bool RequiresMediaFile(RavixIntentBlueprint bp, string payloadJson)
        {
            if (bp != null && bp.RequiredVariables != null)
            {
                for (int i = 0; i < bp.RequiredVariables.Length; i++)
                {
                    if (string.Equals(bp.RequiredVariables[i], "@latest_flow_asset", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }


            if (!string.IsNullOrEmpty(payloadJson))
            {
                return payloadJson.IndexOf("\"file\":", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       payloadJson.IndexOf("\"source_image\":", StringComparison.OrdinalIgnoreCase) >= 0;
            }


            return false;
        }


        private static string ResolveBestFallbackAssetPath(string rawQuery, List<RavixScoredAssetMatch> matchedAssets, string intentId)
        {
            if (matchedAssets != null && matchedAssets.Count > 0 && matchedAssets[0].Asset != null)
            {
                return matchedAssets[0].Asset.FullDiskPath;
            }


            string latestFlow = RavixOmniCortex.GetMagicVariable("@latest_flow_asset");
            if (!string.IsNullOrWhiteSpace(latestFlow) && File.Exists(latestFlow))
            {
                return latestFlow;
            }


            RavixOmniSearchResponse fallbackSearch = RavixOmniCortex.ExecuteOmniQuery(
                string.IsNullOrWhiteSpace(rawQuery) ? "video image recent" : rawQuery, 1);
            if (fallbackSearch.MatchedAssets != null && fallbackSearch.MatchedAssets.Count > 0)
            {
                return fallbackSearch.MatchedAssets[0].Asset.FullDiskPath;
            }


            return string.Empty;
        }


        private static string ExtractStringProperty(string json, string propName)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return string.Empty;
            }


            string keyToken = "\"" + propName + "\":\"";
            int idx = json.IndexOf(keyToken, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return string.Empty;
            }


            int start = idx + keyToken.Length;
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


        private static int ExtractIntProperty(string json, string propName, int defaultVal)
        {
            double d = ExtractDoubleProperty(json, propName, defaultVal);
            return (int)Math.Round(d);
        }


        private static double ExtractDoubleProperty(string json, string propName, double defaultVal)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return defaultVal;
            }


            string keyToken = "\"" + propName + "\":";
            int idx = json.IndexOf(keyToken, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return defaultVal;
            }


            int valStart = idx + keyToken.Length;
            int valEnd = valStart;
            while (valEnd < json.Length && (char.IsDigit(json[valEnd]) || json[valEnd] == '-' || json[valEnd] == '.' || json[valEnd] == ' '))
            {
                valEnd++;
            }


            string numStr = json.Substring(valStart, valEnd - valStart).Trim();
            double parsed;
            if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return defaultVal;
        }


        private static string ReplaceOrInjectJsonStringProperty(string json, string propName, string newValue)
        {
            string escapedVal = RavixFastJson.Escape(newValue ?? string.Empty);
            if (string.IsNullOrWhiteSpace(json))
            {
                return "{\"" + propName + "\":\"" + escapedVal + "\"}";
            }


            string keyToken = "\"" + propName + "\":\"";
            int idx = json.IndexOf(keyToken, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int valStart = idx + keyToken.Length;
                int valEnd = valStart;
                while (valEnd < json.Length)
                {
                    if (json[valEnd] == '\\')
                    {
                        valEnd += 2;
                        continue;
                    }
                    if (json[valEnd] == '\"')
                    {
                        break;
                    }
                    valEnd++;
                }
                return json.Substring(0, valStart) + escapedVal + json.Substring(valEnd);
            }


            return InjectJsonPropertyBeforeEnd(json, "\"" + propName + "\":\"" + escapedVal + "\"");
        }


        private static string ReplaceOrInjectJsonIntProperty(string json, string propName, int newValue)
        {
            string formatted = newValue.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(json))
            {
                return "{\"" + propName + "\":" + formatted + "}";
            }


            string keyToken = "\"" + propName + "\":";
            int idx = json.IndexOf(keyToken, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int valStart = idx + keyToken.Length;
                int valEnd = valStart;
                while (valEnd < json.Length && (char.IsDigit(json[valEnd]) || json[valEnd] == '-' || json[valEnd] == ' '))
                {
                    valEnd++;
                }
                return json.Substring(0, valStart) + formatted + json.Substring(valEnd);
            }


            return InjectJsonPropertyBeforeEnd(json, "\"" + propName + "\":" + formatted);
        }


        private static string ReplaceOrInjectJsonDoubleProperty(string json, string propName, double newValue)
        {
            string formatted = newValue.ToString("0.0", CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(json))
            {
                return "{\"" + propName + "\":" + formatted + "}";
            }


            string keyToken = "\"" + propName + "\":";
            int idx = json.IndexOf(keyToken, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int valStart = idx + keyToken.Length;
                int valEnd = valStart;
                while (valEnd < json.Length && (char.IsDigit(json[valEnd]) || json[valEnd] == '-' || json[valEnd] == '.' || json[valEnd] == ' '))
                {
                    valEnd++;
                }
                return json.Substring(0, valStart) + formatted + json.Substring(valEnd);
            }


            return InjectJsonPropertyBeforeEnd(json, "\"" + propName + "\":" + formatted);
        }


        private static string InjectJsonPropertyBeforeEnd(string json, string keyValueFragment)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return "{" + keyValueFragment + "}";
            }


            int lastBrace = json.LastIndexOf('}');
            if (lastBrace <= 0)
            {
                return "{" + keyValueFragment + "}";
            }


            string before = json.Substring(0, lastBrace).TrimEnd();
            bool hasExistingProps = before.Length > 1;
            return before + (hasExistingProps ? "," : "") + keyValueFragment + "}";
        }
    }
}
