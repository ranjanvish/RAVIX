using System;
using System.Collections.Generic;


namespace RavixSuite.Cortex
{
    public static class RavixKeywordMatrixA
    {
        private static bool _isLoaded = false;
        private static readonly object _loadLock = new object();


        // Bilingual Hinglish + English Editing Action Verbs for Combinatorial Expansion
        private static readonly string[] EditingVerbs = new string[]
        {
            "insert", "overlay", "place", "put", "add", "drop", "apply", "set", "make", "do",
            "cut", "trim", "slice", "split", "razor", "remove", "delete", "clear", "clean", "fix",
            "daalo", "dalo", "lagao", "laga", "kaato", "kato", "hatao", "hata", "banao", "karo",
            "kardo", "badhao", "ghatao", "kam", "zyada", "jodo", "chipkao", "milaao", "sync"
        };


        // Timeline Context & Positional Modifiers
        private static readonly string[] TimelineContexts = new string[]
        {
            "timeline", "sequence", "premiere", "ravix studio", "playhead", "cursor", "top track",
            "v1", "v2", "v3", "a1", "a2", "clip", "video", "audio", "track", "upar", "neeche",
            "beech", "start", "end", "abhi", "turant", "fatak", "instant", "batch"
        };


        public static void LoadAllIntoCortex()
        {
            if (_isLoaded)
            {
                return;
            }


            lock (_loadLock)
            {
                if (_isLoaded)
                {
                    return;
                }


                RegisterOverlayEngineIntents();
                RegisterSequenceArchitectIntents();
                RegisterSmartZoomIntents();
                RegisterTimelineSurgeonIntents();
                RegisterAudioAndSfxIntents();
                RegisterVisualEffectsAndTransitionsIntents();
                RegisterCaptionsMarkersAndExportIntents();


                _isLoaded = true;
            }
        }


        // =====================================================================
        // COMBINATORIAL EXPANDER (GENERATES 3,000+ EDITING PHRASE VARIATIONS)
        // =====================================================================


        private static string[] ExpandEditingTriggers(string[] corePhrases)
        {
            HashSet<string> expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (corePhrases == null)
            {
                return new string[0];
            }


            for (int i = 0; i < corePhrases.Length; i++)
            {
                string phrase = corePhrases[i];
                if (string.IsNullOrWhiteSpace(phrase))
                {
                    continue;
                }


                expanded.Add(phrase);


                for (int v = 0; v < EditingVerbs.Length; v++)
                {
                    expanded.Add(EditingVerbs[v] + " " + phrase);
                    expanded.Add(phrase + " " + EditingVerbs[v]);
                }


                for (int c = 0; c < TimelineContexts.Length; c++)
                {
                    expanded.Add(phrase + " " + TimelineContexts[c]);
                    expanded.Add(TimelineContexts[c] + " " + phrase);
                }
            }


            string[] result = new string[expanded.Count];
            expanded.CopyTo(result);
            return result;
        }


        private static void AddStudioIntent(
            string id,
            string title,
            string desc,
            string endpointPath,
            string payloadJson,
            int weight,
            string[] reqVars,
            string[] baseKeywords)
        {
            RavixIntentBlueprint bp = new RavixIntentBlueprint();
            bp.IntentId = id;
            bp.Title = title;
            bp.Description = desc;
            bp.TargetSystem = RavixTargetSystem.RavixStudio;
            bp.HttpMethod = "POST";
            bp.ExactEndpoint = "http://127.0.0.1:17841" + endpointPath;
            bp.ReadyPayloadJson = payloadJson;
            bp.BasePriorityWeight = weight;
            bp.RequiresActiveSequence = true;
            bp.RequiredVariables = reqVars ?? new string[0];
            bp.TriggerKeywords = ExpandEditingTriggers(baseKeywords);


            RavixOmniCortex.RegisterIntent(bp);
        }


        // =====================================================================
        // 1. MODULE [2/6]: TRUE TOP-STACK OVERLAY ENGINE INTENTS
        // =====================================================================


        private static void RegisterOverlayEngineIntents()
        {
            // 01. True Top-Stack Overlay (HighestOccupiedTrack + 1)
            AddStudioIntent(
                "STUDIO_OVERLAY_TOP_TRACK",
                "True Top-Stack Overlay on HighestOccupiedTrack + 1",
                "Calculates HighestOccupiedTrack + 1 at @playhead and overlays @latest_flow_asset or target clip without overwriting existing tracks.",
                "/premiere_instant",
                "{\"action\":\"overlay_top_track\",\"file\":\"@latest_flow_asset\",\"time\":\"@playhead\",\"track_mode\":\"highest_plus_one\",\"auto_fit\":true}",
                165,
                new string[] { "@latest_flow_asset", "@playhead" },
                new string[]
                {
                    "overlay_top_track", "put on top track", "b-roll upar daalo", "broll overlay",
                    "top track par lagao", "highest track overlay", "sabse upar wali track pe daalo",
                    "insert b-roll at playhead", "overlay latest flow asset", "bina overwrite kiye upar lagao",
                    "stack clip on top", "v2 ya v3 pe broll daalo"
                });


            // 02. Insert Main Footage on Primary Base Track (V1 / A1)
            AddStudioIntent(
                "STUDIO_INSERT_BASE_TRACK_V1",
                "Insert Clip on Primary Base Track (V1) at Playhead or Tail",
                "Places video/image asset directly onto V1 at @playhead and matches sequence frame size.",
                "/premiere_instant",
                "{\"action\":\"insert_clip\",\"file\":\"@latest_flow_asset\",\"track\":1,\"time\":\"@playhead\",\"auto_fit\":true}",
                150,
                new string[] { "@latest_flow_asset", "@playhead" },
                new string[]
                {
                    "insert on v1", "v1 par video daalo", "main track pe clip lagao", "base track insert",
                    "add video to timeline", "timeline mein video daalo", "place clip on track 1"
                });


            // 03. Append Clip to Sequence End (Tail Append)
            AddStudioIntent(
                "STUDIO_APPEND_TO_SEQUENCE_END",
                "Append Clip to the End of Active Sequence",
                "Finds the exact out-point of the sequence and appends @latest_flow_asset seamlessly at the end of V1.",
                "/premiere_instant",
                "{\"action\":\"append_to_end\",\"file\":\"@latest_flow_asset\",\"track\":1,\"auto_fit\":true}",
                145,
                new string[] { "@latest_flow_asset" },
                new string[]
                {
                    "append to end", "last mein video jodo", "sequence ke end mein daalo",
                    "aakhri mein clip lagao", "add clip at the end", "tail append video"
                });


            // 04. Replace Selected Clip on Timeline with Latest Asset
            AddStudioIntent(
                "STUDIO_REPLACE_SELECTED_CLIP",
                "Replace Selected Timeline Clip with @latest_flow_asset",
                "Swaps the currently selected timeline clip with @latest_flow_asset while preserving duration, keyframes, and effects.",
                "/premiere_instant",
                "{\"action\":\"replace_selected_clip\",\"file\":\"@latest_flow_asset\",\"preserve_effects\":true}",
                150,
                new string[] { "@latest_flow_asset" },
                new string[]
                {
                    "replace clip", "selected clip badlo", "is clip ki jagah naya video daalo",
                    "swap clip with flow asset", "replace footage keep effects"
                });


            // 05. Duplicate & Stack Purger (Clean Redundant Overlays)
            AddStudioIntent(
                "STUDIO_PURGE_DUPLICATE_STACKS",
                "Purge Accidental Duplicate Stacked Clips on Timeline",
                "Scans all video and audio tracks for identical overlapping duplicate clips and removes redundant copies.",
                "/premiere_instant",
                "{\"action\":\"purge_duplicates\",\"scan_all_tracks\":true}",
                140,
                null,
                new string[]
                {
                    "purge duplicates", "duplicate clips hatao", "do baar lag gaya hatao",
                    "remove stacked duplicates", "clean duplicate overlays", "extra copy delete karo"
                });


            // 06. Automatic Media Role Classifier (B-Roll / A-Roll / SFX / Music / Graphics)
            AddStudioIntent(
                "STUDIO_AUTO_CLASSIFY_ROLES",
                "Auto-Classify Project Clips & Color-Label by Role (A-Roll, B-Roll, SFX, BGM)",
                "Inspects all clips in active project/sequence, assigns canonical Premiere color labels, and sorts them into role bins.",
                "/premiere_instant",
                "{\"action\":\"classify_roles_and_labels\",\"organize_bins\":true}",
                135,
                null,
                new string[]
                {
                    "classify roles", "color label clips", "broll aroll alag karo",
                    "organize bins by role", "auto color code timeline"
                });
        }


        // =====================================================================
        // 2. MODULE [3/6]: INSTANT SEQUENCE ARCHITECT INTENTS
        // =====================================================================


        private static void RegisterSequenceArchitectIntents()
        {
            // 07. Architect 9:16 Vertical Sequence (1080x1920 Shorts/Reels/TikTok)
            AddStudioIntent(
                "STUDIO_ARCHITECT_SEQ_9_16",
                "Architect 9:16 Vertical Sequence (1080x1920 @ 60fps)",
                "Creates or reformats the active sequence to 1080x1920 (9:16 vertical) and auto-scales clips to fill vertical frame.",
                "/premiere_instant",
                "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"9:16\",\"width\":1080,\"height\":1920,\"fps\":60,\"auto_fit_clips\":true}",
                165,
                null,
                new string[]
                {
                    "9:16 sequence", "vertical sequence banao", "shorts sequence", "reels size timeline",
                    "1080x1920 sequence", "make timeline vertical", "portrait sequence 9:16",
                    "youtube shorts format", "tiktok ratio 9:16", "lamba sequence banao"
                });


            // 08. Architect 16:9 Widescreen Sequence (1920x1080 Full HD)
            AddStudioIntent(
                "STUDIO_ARCHITECT_SEQ_16_9",
                "Architect 16:9 Widescreen Sequence (1920x1080 @ 60fps)",
                "Creates or reformats the active sequence to 1920x1080 (16:9 landscape) and auto-fits timeline media.",
                "/premiere_instant",
                "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"16:9\",\"width\":1920,\"height\":1080,\"fps\":60,\"auto_fit_clips\":true}",
                160,
                null,
                new string[]
                {
                    "16:9 sequence", "widescreen sequence banao", "youtube long video size",
                    "1920x1080 sequence", "horizontal timeline", "landscape ratio 16:9", "full hd sequence"
                });


            // 09. Architect 4:5 Viral Portrait Sequence (1080x1350 Devotional / Instagram Feed)
            AddStudioIntent(
                "STUDIO_ARCHITECT_SEQ_4_5",
                "Architect 4:5 Portrait Sequence (1080x1350 @ 30fps)",
                "Creates or reformats the active sequence to 1080x1350 (4:5 portrait) ideal for viral devotional and Instagram feed videos.",
                "/premiere_instant",
                "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"4:5\",\"width\":1080,\"height\":1350,\"fps\":30,\"auto_fit_clips\":true}",
                160,
                null,
                new string[]
                {
                    "4:5 sequence", "1080x1350 sequence", "instagram feed ratio 4:5",
                    "devotional post sequence", "4 by 5 timeline banao", "portrait 4:5 format"
                });


            // 10. Architect 1:1 Square Sequence (1080x1080)
            AddStudioIntent(
                "STUDIO_ARCHITECT_SEQ_1_1",
                "Architect 1:1 Square Sequence (1080x1080 @ 30fps)",
                "Creates or reformats the active sequence to 1080x1080 square aspect ratio.",
                "/premiere_instant",
                "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"1:1\",\"width\":1080,\"height\":1080,\"fps\":30,\"auto_fit_clips\":true}",
                145,
                null,
                new string[]
                {
                    "1:1 sequence", "square sequence banao", "1080x1080 timeline", "chaukhandi video size"
                });


            // 11. Architect 4K Ultra-HD Sequence (3840x2160)
            AddStudioIntent(
                "STUDIO_ARCHITECT_SEQ_4K",
                "Architect 4K UHD Sequence (3840x2160 @ 60fps)",
                "Creates or upgrades active sequence to 3840x2160 4K Ultra-HD resolution.",
                "/premiere_instant",
                "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"4K\",\"width\":3840,\"height\":2160,\"fps\":60,\"auto_fit_clips\":true}",
                150,
                null,
                new string[]
                {
                    "4k sequence", "3840x2160 timeline", "ultra hd sequence banao", "4k resolution set karo"
                });


            // 12. Auto-Fit & Scale All Clips to Frame Size (No Black Bars)
            AddStudioIntent(
                "STUDIO_AUTOFIT_ALL_CLIPS",
                "Auto-Fit & Scale All Timeline Clips to Fill Sequence Frame",
                "Calculates exact aspect ratio mismatch on all clips and scales them so zero black bars remain.",
                "/premiere_instant",
                "{\"action\":\"auto_fit_all_clips\",\"mode\":\"fill_frame\",\"center_anchor\":true}",
                155,
                null,
                new string[]
                {
                    "auto fit clips", "scale to frame size", "fill screen", "black bars hatao",
                    "video poori screen pe fit karo", "fit to sequence", "chhota dikh raha hai bada karo"
                });


            // 13. Synthesize Gaussian Blurred Background Fill (16:9 in 9:16 Frame)
            AddStudioIntent(
                "STUDIO_SYNTHESIZE_BLUR_BG",
                "Synthesize Blurred Background Fill for Horizontal Clips in Vertical Frame",
                "Duplicates clip to V1 background (185% scale + 45px Gaussian Blur) and centers sharp foreground clip on V2.",
                "/premiere_instant",
                "{\"action\":\"synthesize_blur_bg\",\"blur_px\":45,\"bg_scale\":185,\"fg_scale\":100}",
                155,
                null,
                new string[]
                {
                    "blurred background fill", "peeche blur lagao", "blur background vertical",
                    "gaussian blur background synthesis", "16:9 in 9:16 blur", "dhundhla background banao"
                });
        }


        // =====================================================================
        // 3. MODULE [4/6] PART A: 5-MODE SMART ZOOM ENGINE
        // =====================================================================


        private static void RegisterSmartZoomIntents()
        {
            // 14. Smart Zoom Mode 1: Fast Punch-In (100% -> 118%)
            AddStudioIntent(
                "STUDIO_ZOOM_PUNCH_IN",
                "Smart Zoom [1/5]: Dynamic Punch-In (100% to 118%)",
                "Applies an energetic ease-out punch-in zoom on the clip at @playhead for retention emphasis.",
                "/premiere_instant",
                "{\"action\":\"smart_zoom\",\"mode\":\"punch_in\",\"start_scale\":100,\"end_scale\":118,\"time\":\"@playhead\"}",
                160,
                new string[] { "@playhead" },
                new string[]
                {
                    "punch in zoom", "zoom maro", "zoom in karo", "fast zoom in", "118% zoom",
                    "jump zoom", "retention punch in", "face par zoom karo", "pass lao"
                });


            // 15. Smart Zoom Mode 2: Dynamic Punch-Out (120% -> 100%)
            AddStudioIntent(
                "STUDIO_ZOOM_PUNCH_OUT",
                "Smart Zoom [2/5]: Dynamic Punch-Out (120% to 100%)",
                "Applies a smooth punch-out zoom from 120% back to 100% on the active clip at @playhead.",
                "/premiere_instant",
                "{\"action\":\"smart_zoom\",\"mode\":\"punch_out\",\"start_scale\":120,\"end_scale\":100,\"time\":\"@playhead\"}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "punch out zoom", "zoom out karo", "peeche zoom lao", "120 to 100 zoom",
                    "reveal zoom out", "wapas normal zoom"
                });


            // 16. Smart Zoom Mode 3: Slow Cinematic Creep Zoom (100% -> 114% over full clip)
            AddStudioIntent(
                "STUDIO_ZOOM_SLOW_CREEP",
                "Smart Zoom [3/5]: Slow Cinematic Creep Zoom (100% to 114%)",
                "Animates a continuous slow tension creep zoom across the entire duration of the clip at @playhead.",
                "/premiere_instant",
                "{\"action\":\"smart_zoom\",\"mode\":\"slow_creep\",\"start_scale\":100,\"end_scale\":114,\"time\":\"@playhead\"}",
                160,
                new string[] { "@playhead" },
                new string[]
                {
                    "slow creep zoom", "dheere dheere zoom", "cinematic slow zoom", "ken burns zoom in",
                    "smooth tension zoom", "continuous slow zoom"
                });


            // 17. Smart Zoom Mode 4: Smooth Horizontal Pan & Scan (115% Left-to-Right)
            AddStudioIntent(
                "STUDIO_ZOOM_PAN_SCAN",
                "Smart Zoom [4/5]: Smooth Pan & Scan (115% Scale + X-Axis Motion)",
                "Scales clip to 115% and smoothly pans across the frame from left to right.",
                "/premiere_instant",
                "{\"action\":\"smart_zoom\",\"mode\":\"pan_left_right\",\"scale\":115,\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "pan and scan", "left to right pan", "side mein move karo", "camera pan effect",
                    "horizontal slide zoom"
                });


            // 18. Smart Zoom Mode 5: Reset All Transform & Motion Keyframes (100% Center)
            AddStudioIntent(
                "STUDIO_ZOOM_RESET_DEFAULT",
                "Smart Zoom [5/5]: Reset Scale & Position to 100% Default",
                "Clears all scale/position keyframes on the clip at @playhead and resets scale to 100% centered.",
                "/premiere_instant",
                "{\"action\":\"smart_zoom\",\"mode\":\"reset\",\"scale\":100,\"time\":\"@playhead\"}",
                145,
                new string[] { "@playhead" },
                new string[]
                {
                    "reset zoom", "zoom hatao", "normal size karo", "clear motion keyframes", "100% scale reset"
                });
        }


        // =====================================================================
        // 4. MODULE [4/6] PART B: TIMELINE SURGEON (CUT, TRIM, MOVE, GAPS)
        // =====================================================================


        private static void RegisterTimelineSurgeonIntents()
        {
            // 19. Precision Razor Cut at Playhead (All or Target Track)
            AddStudioIntent(
                "STUDIO_RAZOR_CUT_PLAYHEAD",
                "Precision Razor Split at Playhead",
                "Splits clip(s) at the exact @playhead frame using QE DOM razor surgery.",
                "/premiere_instant",
                "{\"action\":\"razor_cut\",\"time\":\"@playhead\",\"all_tracks\":false,\"track\":1}",
                160,
                new string[] { "@playhead" },
                new string[]
                {
                    "razor cut", "split clip at playhead", "yahan se kaato", "cut maro",
                    "beech se kaato", "blade cut playhead", "divide clip"
                });


            // 20. Razor Cut Across ALL Video & Audio Tracks at Playhead
            AddStudioIntent(
                "STUDIO_RAZOR_CUT_ALL_TRACKS",
                "Global Razor Split Across All Tracks at Playhead",
                "Slices every occupied video and audio track at the current @playhead position.",
                "/premiere_instant",
                "{\"action\":\"razor_cut\",\"time\":\"@playhead\",\"all_tracks\":true}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "cut all tracks", "saare tracks kaato", "global split playhead", "sabko beech se kaato"
                });


            // 21. Ripple Trim Clip Head (Trim Start to Playhead)
            AddStudioIntent(
                "STUDIO_TRIM_HEAD_TO_PLAYHEAD",
                "Precision Trim Clip Start (In-Point) to Playhead",
                "Trims the start of the active clip up to @playhead and ripples subsequent clips left.",
                "/premiere_instant",
                "{\"action\":\"precision_trim\",\"side\":\"in_point\",\"time\":\"@playhead\",\"ripple\":true}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "trim start to playhead", "aage ka hissa kaato", "trim head", "shuruat se chhota karo",
                    "ripple trim in"
                });


            // 22. Ripple Trim Clip Tail (Trim End to Playhead)
            AddStudioIntent(
                "STUDIO_TRIM_TAIL_TO_PLAYHEAD",
                "Precision Trim Clip End (Out-Point) to Playhead",
                "Trims the tail/end of the active clip back to @playhead and closes the trailing gap.",
                "/premiere_instant",
                "{\"action\":\"precision_trim\",\"side\":\"out_point\",\"time\":\"@playhead\",\"ripple\":true}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "trim end to playhead", "peeche ka hissa kaato", "trim tail", "aakhri se chhota karo",
                    "ripple trim out"
                });


            // 23. Set Exact Clip Duration (e.g., 3.0 Seconds)
            AddStudioIntent(
                "STUDIO_SET_EXACT_DURATION",
                "Set Selected Clip Duration to Exact Seconds",
                "Adjusts the out-point of the clip at @playhead so its exact duration is 3.0 seconds.",
                "/premiere_instant",
                "{\"action\":\"set_clip_duration\",\"time\":\"@playhead\",\"duration_sec\":3.0}",
                145,
                new string[] { "@playhead" },
                new string[]
                {
                    "set clip duration", "3 second ka clip karo", "change length of clip", "duration fix karo"
                });


            // 24. Magnetic Gap Closer (Close All Empty Spaces on Timeline)
            AddStudioIntent(
                "STUDIO_MAGNETIC_GAP_CLOSER",
                "Magnetic Gap Closer (Eliminate All Empty Timeline Gaps)",
                "Scans V1 and A1 for empty spaces between clips and magnetically snaps all clips together without losing sync.",
                "/premiere_instant",
                "{\"action\":\"close_all_gaps\",\"tracks\":[\"V1\",\"A1\"],\"preserve_sync\":true}",
                165,
                null,
                new string[]
                {
                    "close all gaps", "magnetic gap closer", "khali jagah hatao", "gaps band karo",
                    "clips ko chipkao", "remove empty spaces", "ripple delete all gaps"
                });


            // 25. Lossless Track Mover (Move Clip Up/Down Without Losing Effects)
            AddStudioIntent(
                "STUDIO_LOSSLESS_TRACK_MOVER",
                "Lossless Track Mover (Move Clip to Target Track Preserving Effects/Keyframes)",
                "Moves the clip at @playhead to HighestOccupiedTrack + 1 or specified track with 100% effect and keyframe retention.",
                "/premiere_instant",
                "{\"action\":\"move_clip_track\",\"time\":\"@playhead\",\"direction\":\"up\",\"preserve_keyframes\":true}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "move clip up", "clip ko upar wali track pe bhejo", "lossless track mover",
                    "change track of clip", "shift clip to v2"
                });


            // 26. Delete Selected Clip & Ripple Close Gap
            AddStudioIntent(
                "STUDIO_RIPPLE_DELETE_CLIP",
                "Ripple Delete Clip at Playhead",
                "Removes the clip at @playhead and automatically shifts remaining clips left to fill the gap.",
                "/premiere_instant",
                "{\"action\":\"ripple_delete_clip\",\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "ripple delete", "clip delete karo aur gap bharo", "remove clip at playhead",
                    "yeh clip hatao"
                });
        }


        // =====================================================================
        // 5. MODULE [4/6] PART C: TRUE dB AUDIO GAIN, AUTO-DUCKING & SFX
        // =====================================================================


        private static void RegisterAudioAndSfxIntents()
        {
            // 27. Voiceover Auto-Ducking Engine (Duck BGM on A2 under Voice on A1)
            AddStudioIntent(
                "STUDIO_AUDIO_AUTO_DUCK",
                "Automatic Background Music Ducking (-18dB under Voiceover)",
                "Analyzes dialogue/voiceover phrases on A1 and automatically keyframes background music on A2 down to -18dB during speech.",
                "/premiere_instant",
                "{\"action\":\"audio_auto_duck\",\"voice_track\":1,\"music_track\":2,\"duck_db\":-18.0,\"fade_ms\":250}",
                165,
                null,
                new string[]
                {
                    "audio_auto_duck", "duck music", "bgm ki awaaz kam karo", "auto ducking lagao",
                    "voice ke neeche music dabaao", "background music low karo", "lower music volume during speech"
                });


            // 28. True dB Audio Gain Boost (+4dB / Normalize Voiceover to -1.5dB)
            AddStudioIntent(
                "STUDIO_AUDIO_BOOST_VOICE",
                "True dB Audio Gain: Normalize & Boost Voiceover (-1.5dB Peak)",
                "Applies true logarithmic dB gain calculation on A1 voiceover clips so speech is loud, clear, and peaks safely at -1.5dB.",
                "/premiere_instant",
                "{\"action\":\"set_audio_gain_db\",\"track\":1,\"target_peak_db\":-1.5,\"mode\":\"normalize_peak\"}",
                160,
                null,
                new string[]
                {
                    "boost voiceover", "awaaz badhao", "audio loud karo", "normalize voice db",
                    "dialogue volume tez karo", "increase audio gain"
                });


            // 29. Set Background Music Safe Level (-20dB Constant Bed)
            AddStudioIntent(
                "STUDIO_AUDIO_SET_BGM_SAFE_DB",
                "Set Background Music Track to Safe -20dB Level",
                "Sets all music clips on A2 to a clean -20dB background level so they never overpower the narrator.",
                "/premiere_instant",
                "{\"action\":\"set_audio_gain_db\",\"track\":2,\"gain_db\":-20.0,\"mode\":\"absolute_db\"}",
                155,
                null,
                new string[]
                {
                    "set bgm -20db", "music -20db karo", "gaana dheema karo", "safe background music level"
                });


            // 30. Insert Whoosh Transition SFX at Playhead
            AddStudioIntent(
                "STUDIO_INSERT_SFX_WHOOSH",
                "Insert Cinematic Whoosh SFX at Playhead (-3.5dB)",
                "Locates the best whoosh SFX from the RAM Index and drops it on the next available audio track at @playhead.",
                "/premiere_instant",
                "{\"action\":\"insert_sfx\",\"sfx_type\":\"whoosh\",\"time\":\"@playhead\",\"gain_db\":-3.5}",
                160,
                new string[] { "@playhead" },
                new string[]
                {
                    "insert whoosh sfx", "whoosh sound daalo", "transition sound lagao",
                    "swish sound effect", "hawa wala sound"
                });


            // 31. Insert Deep Sub-Bass Hit / Boom Impact SFX at Playhead
            AddStudioIntent(
                "STUDIO_INSERT_SFX_BOOM_HIT",
                "Insert Cinematic Sub-Bass Boom / Impact Hit SFX at Playhead",
                "Places a cinematic bass impact/boom sound effect at @playhead on an open SFX track.",
                "/premiere_instant",
                "{\"action\":\"insert_sfx\",\"sfx_type\":\"boom_impact\",\"time\":\"@playhead\",\"gain_db\":-2.5}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "insert boom sfx", "bass drop sound", "dhamaka sound daalo", "impact hit sfx",
                    "cinematic boom lagao", "thud sound effect"
                });


            // 32. Insert Suspense Riser SFX Leading Into Playhead
            AddStudioIntent(
                "STUDIO_INSERT_SFX_RISER",
                "Insert Tension Riser SFX Peaking Exactly at Playhead",
                "Back-times a cinematic riser sound effect so its peak hits the exact cut at @playhead.",
                "/premiere_instant",
                "{\"action\":\"insert_sfx\",\"sfx_type\":\"tension_riser\",\"align\":\"peak_at_playhead\",\"time\":\"@playhead\",\"gain_db\":-4.0}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "insert riser sfx", "riser sound lagao", "build up sound effect", "suspense riser daalo"
                });


            // 33. Insert Divine Temple Bell / Shankh Devotional SFX
            AddStudioIntent(
                "STUDIO_INSERT_SFX_DEVOTIONAL_BELL",
                "Insert Divine Temple Bell / Shankh SFX at Playhead",
                "Drops a pure temple bell or conch (shankh) devotional sound effect at @playhead.",
                "/premiere_instant",
                "{\"action\":\"insert_sfx\",\"sfx_type\":\"temple_bell_shankh\",\"time\":\"@playhead\",\"gain_db\":-4.0}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "temple bell sound", "mandir ki ghanti", "shankh sound daalo", "devotional sfx lagao",
                    "divine bell effect"
                });


            // 34. Mute / Unmute Audio Track
            AddStudioIntent(
                "STUDIO_MUTE_ORIGINAL_CLIP_AUDIO",
                "Mute Original B-Roll Clip Audio on Track A2/A3",
                "Mutes noisy embedded camera audio on B-Roll overlays while keeping main voiceover and SFX untouched.",
                "/premiere_instant",
                "{\"action\":\"mute_broll_audio\",\"time\":\"@playhead\"}",
                145,
                new string[] { "@playhead" },
                new string[]
                {
                    "mute broll audio", "clip ki awaaz band karo", "mute video sound", "silence overlay audio"
                });
        }


        // =====================================================================
        // 6. VISUAL EFFECTS, COLOR GRADING & TRANSITIONS
        // =====================================================================


        private static void RegisterVisualEffectsAndTransitionsIntents()
        {
            // 35. Apply Smooth Cross-Dissolve / Film Dissolve Transition
            AddStudioIntent(
                "STUDIO_TRANSITION_FILM_DISSOLVE",
                "Apply 16-Frame Smooth Film Dissolve Transition at Playhead",
                "Adds a smooth film dissolve transition across the cut point nearest to @playhead.",
                "/premiere_instant",
                "{\"action\":\"apply_transition\",\"type\":\"film_dissolve\",\"frames\":16,\"time\":\"@playhead\"}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "film dissolve", "cross dissolve lagao", "smooth fade transition",
                    "do clip ke beech transition", "soft cut dissolve"
                });


            // 36. Apply Dip to Black / Fade to Black Transition
            AddStudioIntent(
                "STUDIO_TRANSITION_DIP_TO_BLACK",
                "Apply Dip-to-Black Cinematic Fade Transition",
                "Applies a clean dip-to-black fade transition at @playhead or sequence end.",
                "/premiere_instant",
                "{\"action\":\"apply_transition\",\"type\":\"dip_to_black\",\"frames\":20,\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "dip to black", "fade to black", "andhera wala transition", "black fade out"
                });


            // 37. Apply Whip Pan / Push Slide Transition
            AddStudioIntent(
                "STUDIO_TRANSITION_WHIP_SLIDE",
                "Apply Fast Whip-Pan / Push Slide Transition at Cut",
                "Adds a high-energy motion blur whip-slide transition at @playhead.",
                "/premiere_instant",
                "{\"action\":\"apply_transition\",\"type\":\"whip_slide\",\"frames\":10,\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "whip pan transition", "slide transition lagao", "fast swipe cut", "push transition"
                });


            // 38. Apply Divine Golden Glow & Warmth Color Grade
            AddStudioIntent(
                "STUDIO_COLOR_DIVINE_GOLDEN_GLOW",
                "Apply Divine Golden Glow & Warm Cinematic Color Grade",
                "Applies warm golden highlights, rich contrast, and soft bloom glow to the clip at @playhead.",
                "/premiere_instant",
                "{\"action\":\"color_grade\",\"preset\":\"divine_golden_glow\",\"intensity\":0.8,\"time\":\"@playhead\"}",
                160,
                new string[] { "@playhead" },
                new string[]
                {
                    "golden glow effect", "chamkao video", "divine glow lagao", "warm golden color grade",
                    "bhakti glow filter", "sunlight bloom effect"
                });


            // 39. Apply High-Contrast Punchy Viral Look (Vibrant Saturation + Sharpness)
            AddStudioIntent(
                "STUDIO_COLOR_PUNCHY_VIRAL",
                "Apply High-Contrast Punchy Viral Color Grade (+25 Contrast, +18 Vibrance, +15 Sharpen)",
                "Enhances dull footage with crisp contrast, vibrant skin-safe saturation, and subtle sharpening.",
                "/premiere_instant",
                "{\"action\":\"color_grade\",\"preset\":\"punchy_viral_ crisp\",\"contrast\":25,\"vibrance\":18,\"sharpen\":15,\"time\":\"@playhead\"}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "punchy color grade", "video vibrant karo", "color pop lagao", "sharp and colorful",
                    "enhance video quality", "lumetri viral look"
                });


            // 40. Apply Camera Impact Shake Effect
            AddStudioIntent(
                "STUDIO_EFFECT_CAMERA_SHAKE",
                "Apply Energetic Camera Impact Shake at Playhead",
                "Adds a 12-frame decaying camera impact shake on the clip at @playhead.",
                "/premiere_instant",
                "{\"action\":\"apply_preset\",\"preset\":\"camera_impact_shake\",\"frames\":12,\"time\":\"@playhead\"}",
                155,
                new string[] { "@playhead" },
                new string[]
                {
                    "camera shake", "hilne wala effect", "earthquake shake effect", "impact shake lagao",
                    "screen shake"
                });


            // 41. Apply Gaussian Blur / Privacy Blur on Clip
            AddStudioIntent(
                "STUDIO_EFFECT_GAUSSIAN_BLUR",
                "Apply Gaussian Blur (35px) on Selected Clip",
                "Applies GPU-accelerated Gaussian Blur on the active clip at @playhead.",
                "/premiere_instant",
                "{\"action\":\"apply_effect\",\"effect\":\"gaussian_blur\",\"blurriness\":35,\"repeat_edge_pixels\":true,\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "gaussian blur", "clip blur karo", "dhundhla karo", "blur effect lagao"
                });


            // 42. Apply Black & White Monochrome Dramatic Tint
            AddStudioIntent(
                "STUDIO_COLOR_BLACK_AND_WHITE",
                "Apply High-Contrast Black & White Monochrome Look",
                "Desaturates clip to 0% and boosts contrast for a dramatic archival/flashback look.",
                "/premiere_instant",
                "{\"action\":\"color_grade\",\"preset\":\"dramatic_bw\",\"saturation\":0,\"contrast\":40,\"time\":\"@playhead\"}",
                145,
                new string[] { "@playhead" },
                new string[]
                {
                    "black and white", "kaala safed karo", "monochrome effect", "b&w filter lagao"
                });


            // 43. Change Clip Playback Speed (2x Fast Forward / 0.5x Slow Motion)
            AddStudioIntent(
                "STUDIO_SPEED_CHANGE_CLIP",
                "Adjust Clip Playback Speed (Slow-Mo or Fast-Forward)",
                "Changes speed/duration of the clip at @playhead with ripple shift protection.",
                "/premiere_instant",
                "{\"action\":\"set_clip_speed\",\"speed_percent\":150,\"ripple\":true,\"time\":\"@playhead\"}",
                150,
                new string[] { "@playhead" },
                new string[]
                {
                    "change clip speed", "video fast karo", "slow motion karo", "2x speed", "50% slow mo"
                });
        }


        // =====================================================================
        // 7. CAPTIONS, TIMELINE MARKERS, SNAPSHOTS & PROJECT SAVE
        // =====================================================================


        private static void RegisterCaptionsMarkersAndExportIntents()
        {
            // 44. Insert Animated Text / Hook Title Graphic at Playhead
            AddStudioIntent(
                "STUDIO_INSERT_HOOK_TEXT_GRAPHIC",
                "Insert Bold Viral Hook Text Overlay on Top Track",
                "Creates a high-contrast yellow/white stroked text graphic on HighestOccupiedTrack+1 in the 9:16 safe zone.",
                "/premiere_instant",
                "{\"action\":\"insert_text_graphic\",\"text\":\"@user_prompt\",\"style\":\"viral_yellow_stroke\",\"time\":\"@playhead\",\"duration_sec\":3.0}",
                160,
                new string[] { "@user_prompt", "@playhead" },
                new string[]
                {
                    "insert text overlay", "text likho screen par", "add caption title", "yellow hook text",
                    "subtitle daalo", "heading lagao"
                });


            // 45. Add Timeline Beat / Chapter Marker at Playhead
            AddStudioIntent(
                "STUDIO_ADD_TIMELINE_MARKER",
                "Add Color-Coded Timeline Marker at Playhead",
                "Drops a green/red sequence marker at @playhead with custom note for beat-sync or edit review.",
                "/premiere_instant",
                "{\"action\":\"add_sequence_marker\",\"time\":\"@playhead\",\"color\":\"green\",\"comment\":\"RAVIX Beat Marker\"}",
                140,
                new string[] { "@playhead" },
                new string[]
                {
                    "add marker", "marker lagao", "nishan lagao timeline pe", "beat marker drop"
                });


            // 46. Move Playhead to Exact Timecode or Seconds
            AddStudioIntent(
                "STUDIO_MOVE_PLAYHEAD_TIME",
                "Move Sequence Playhead to Target Time / Start / End",
                "Jumps the active sequence playhead immediately to 00:00:00:00 or target second.",
                "/premiere_instant",
                "{\"action\":\"move_playhead\",\"target_seconds\":0.0}",
                145,
                null,
                new string[]
                {
                    "move playhead to start", "shuru mein jao", "playhead 0 par lao", "jump to timecode"
                });


            // 47. Export High-Res Frame Snapshot PNG from Playhead
            AddStudioIntent(
                "STUDIO_EXPORT_FRAME_PNG",
                "Export Current Playhead Frame as PNG to RAVIX Outputs",
                "Captures the exact video frame at @playhead and saves a lossless PNG into @ravix_output_dir.",
                "/premiere_instant",
                "{\"action\":\"export_frame_png\",\"time\":\"@playhead\",\"output_dir\":\"@ravix_output_dir\"}",
                150,
                new string[] { "@playhead", "@ravix_output_dir" },
                new string[]
                {
                    "export frame png", "screenshot lo timeline ka", "save frame as image",
                    "thumbnail photo nikalo", "capture frame at playhead"
                });


            // 48. Save Active Premiere Pro Project (.prproj) Immediately
            AddStudioIntent(
                "STUDIO_SAVE_PREMIERE_PROJECT",
                "Save Active Adobe Premiere Pro Project (.prproj)",
                "Executes immediate non-blocking project save in Premiere Pro and confirms disk write.",
                "/premiere_instant",
                "{\"action\":\"save_project\"}",
                155,
                null,
                new string[]
                {
                    "save project", "premiere project save karo", "ctrl s maro", "kaam save karo"
                });
        }
    }
}
