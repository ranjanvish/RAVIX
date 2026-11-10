using System;
using System.Collections.Generic;


namespace RavixSuite.Cortex
{
    public static class RavixKeywordMatrixB
    {
        private static bool _isLoaded = false;
        private static readonly object _loadLock = new object();


        // Combinatorial Hinglish & English Action Modifiers for 5,000+ Permutation Expansion
        private static readonly string[] ActionVerbs = new string[]
        {
            "generate", "create", "make", "build", "render", "synthesize", "produce", "banao",
            "banado", "nikalo", "run", "execute", "trigger", "fire", "start", "launch", "chalo",
            "chalao", "fetch", "get", "check", "verify", "sync", "reload", "open", "kholo",
            "set", "update", "bridge", "transfer", "insert", "daalo", "lagao", "apply"
        };


        private static readonly string[] DomainModifiers = new string[]
        {
            "ai", "flow", "google flow", "ravix flow", "ravix studio", "ravix hub", "premiere",
            "timeline", "sequence", "instant", "fast", "auto", "automatic", "cinematic", "hd",
            "4k", "vertical", "9:16", "16:9", "4:5", "shorts", "reels", "viral", "god", "supreme",
            "abhi", "turant", "fatak", "jaldi", "mcp", "extension", "browser", "local", "hub"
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


                RegisterAllFlowIntents();
                RegisterAllSystemAndHubIntents();
                RegisterAll25GodComboRecipes();


                _isLoaded = true;
            }
        }


        // =====================================================================
        // COMBINATORIAL EXPANDER (GENERATES MASSIVE HINGLISH/ENGLISH COVERAGE)
        // =====================================================================


        private static string[] ExpandTriggers(string[] coreKeywords, bool includeActionPermutations)
        {
            HashSet<string> expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (coreKeywords == null)
            {
                return new string[0];
            }


            for (int i = 0; i < coreKeywords.Length; i++)
            {
                string kw = coreKeywords[i];
                if (string.IsNullOrWhiteSpace(kw))
                {
                    continue;
                }


                expanded.Add(kw);


                if (includeActionPermutations)
                {
                    for (int v = 0; v < ActionVerbs.Length; v++)
                    {
                        expanded.Add(ActionVerbs[v] + " " + kw);
                        expanded.Add(kw + " " + ActionVerbs[v]);
                    }


                    for (int d = 0; d < DomainModifiers.Length; d++)
                    {
                        expanded.Add(DomainModifiers[d] + " " + kw);
                    }
                }
            }


            string[] finalArray = new string[expanded.Count];
            expanded.CopyTo(finalArray);
            return finalArray;
        }


        private static void AddIntent(
            string id,
            string title,
            string desc,
            RavixTargetSystem target,
            string method,
            string endpoint,
            string payloadJson,
            int weight,
            bool reqSeq,
            string[] reqVars,
            string[] baseKeywords)
        {
            RavixIntentBlueprint bp = new RavixIntentBlueprint();
            bp.IntentId = id;
            bp.Title = title;
            bp.Description = desc;
            bp.TargetSystem = target;
            bp.HttpMethod = method;
            bp.ExactEndpoint = endpoint;
            bp.ReadyPayloadJson = payloadJson;
            bp.BasePriorityWeight = weight;
            bp.RequiresActiveSequence = reqSeq;
            bp.RequiredVariables = reqVars ?? new string[0];
            bp.TriggerKeywords = ExpandTriggers(baseKeywords, true);


            RavixOmniCortex.RegisterIntent(bp);
        }


        // =====================================================================
        // SECTION 1: RAVIX FLOW (GOOGLE FLOW AI IMAGE/VIDEO GENERATION INTENTS)
        // =====================================================================


        private static void RegisterAllFlowIntents()
        {
            // 1. Flow AI Image Generation (16:9 Cinematic Landscape)
            AddIntent(
                "FLOW_GEN_IMAGE_16_9",
                "Generate 16:9 Cinematic AI Image via RAVIX Flow",
                "Dispatches a prompt to RAVIX Flow to generate a high-res 16:9 widescreen image.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"image\",\"aspect_ratio\":\"16:9\",\"count\":1,\"auto_download\":true,\"prompt\":\"@user_prompt\"}",
                140,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "flow_generate image", "generate ai image", "widescreen ai image", "16:9 image banao",
                    "google flow photo", "cinematic image generate", "youtube thumbnail ai photo",
                    "landscape photo banao", "ai tasveer", "ai pic generate", "flow image 16:9",
                    "b-roll image generate", "ai background image", "prompt se photo banao"
                });


            // 2. Flow AI Image Generation (9:16 Vertical Shorts/Reels)
            AddIntent(
                "FLOW_GEN_IMAGE_9_16",
                "Generate 9:16 Vertical AI Image for Shorts/Reels via RAVIX Flow",
                "Generates a vertical 9:16 AI image in Google Flow and auto-indexes it as @latest_flow_asset.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"image\",\"aspect_ratio\":\"9:16\",\"count\":1,\"auto_download\":true,\"prompt\":\"@user_prompt\"}",
                145,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "vertical ai image", "9:16 image generate", "shorts photo banao", "reels ai image",
                    "portrait ai photo", "mobile size ai image", "9:16 flow image", "vertical broll photo",
                    "story image generate", "tiktok image ai", "lamba photo banao"
                });


            // 3. Flow AI Image Generation (4:5 Viral Devotional / Instagram Portrait)
            AddIntent(
                "FLOW_GEN_IMAGE_4_5",
                "Generate 4:5 Viral Devotional / Feed AI Image via RAVIX Flow",
                "Generates a 4:5 portrait AI image tailored for Instagram feed and viral Hindu devotional posts.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"image\",\"aspect_ratio\":\"4:5\",\"count\":1,\"auto_download\":true,\"prompt\":\"@user_prompt\"}",
                145,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "4:5 image generate", "devotional post image", "instagram 4:5 photo", "mahadev ai image",
                    "krishna ai photo", "hanuman ji ai image", "bhakti post photo", "4:5 flow generate",
                    "trending hindu post image", "divine cinematic portrait 4:5"
                });


            // 4. Flow AI Video Generation (16:9 Cinematic Motion Clip)
            AddIntent(
                "FLOW_GEN_VIDEO_16_9",
                "Generate 16:9 AI Video Clip via RAVIX Flow (Veo / Google Flow)",
                "Triggers Google Flow AI Video synthesis in 16:9 widescreen format and returns a job_id for polling.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"video\",\"aspect_ratio\":\"16:9\",\"duration_sec\":5,\"auto_download\":true,\"ravix_studio_bridge\":false,\"prompt\":\"@user_prompt\"}",
                150,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "flow_generate video", "generate ai video", "google flow video banao", "ai b-roll video",
                    "16:9 ai video", "cinematic video generate", "text to video flow", "prompt se video banao",
                    "veo video generate", "motion clip ai", "widescreen ai footage"
                });


            // 5. Flow AI Video Generation (9:16 Vertical Shorts/Reels Video)
            AddIntent(
                "FLOW_GEN_VIDEO_9_16",
                "Generate 9:16 Vertical AI Video Clip via RAVIX Flow",
                "Triggers Google Flow 9:16 vertical video generation for Shorts/Reels B-Roll.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"video\",\"aspect_ratio\":\"9:16\",\"duration_sec\":5,\"auto_download\":true,\"ravix_studio_bridge\":false,\"prompt\":\"@user_prompt\"}",
                150,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "9:16 ai video", "vertical ai video", "shorts ai video banao", "reels video generate",
                    "flow vertical video", "9:16 b-roll generate", "portrait ai video clip", "mobile ai footage"
                });


            // 6. Flow AI Image-to-Video Animation (Animate Existing Asset)
            AddIntent(
                "FLOW_ANIMATE_IMAGE_TO_VIDEO",
                "Animate Static Image into AI Video via RAVIX Flow",
                "Uploads @latest_flow_asset or specified image to Google Flow and animates it into a smooth video clip.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"image_to_video\",\"source_image\":\"@latest_flow_asset\",\"motion_prompt\":\"@user_prompt\",\"auto_download\":true}",
                140,
                false,
                new string[] { "@latest_flow_asset", "@user_prompt" },
                new string[]
                {
                    "image to video", "animate image in flow", "photo ko video banao", "animate photo",
                    "static image motion", "tasveer mein jaan daalo", "moving photo ai", "flow image animation"
                });


            // 7. Flow Batch Variant Generation (4x Variations)
            AddIntent(
                "FLOW_GEN_BATCH_4X",
                "Generate 4x AI Variations in Parallel via RAVIX Flow",
                "Generates 4 simultaneous visual variations in Google Flow and downloads all 4 to RAVIX Outputs.",
                RavixTargetSystem.RavixFlow,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"image\",\"aspect_ratio\":\"9:16\",\"count\":4,\"auto_download\":true,\"prompt\":\"@user_prompt\"}",
                130,
                false,
                new string[] { "@user_prompt" },
                new string[]
                {
                    "4 variations generate", "batch ai images", "char photo banao", "multiple options flow",
                    "4x flow generate", "bulk ai generation", "four variants prompt"
                });


            // 8. Flow Job Status Polling & Auto-Chaining Check (flow_get_job)
            AddIntent(
                "FLOW_GET_JOB_STATUS",
                "Poll Google Flow Generation Job & Retrieve Output Path",
                "Checks the status of an active or latest RAVIX Flow job and returns the local downloaded file path plus ravix_studio_bridge hint.",
                RavixTargetSystem.RavixFlow,
                "GET",
                "http://127.0.0.1:17841/flow_get_job?job_id=@latest_job_id",
                "{}",
                155,
                false,
                new string[] { "@latest_job_id" },
                new string[]
                {
                    "flow_get_job", "check flow job", "is video ready", "flow status check",
                    "generation hua kya", "kitna time lagega flow", "poll flow job", "get generated file",
                    "download complete check", "flow result lao"
                });


            // 9. Tri-Core Auto-Bridge: Generate in Flow & Immediately Overlay on Premiere Top Track
            AddIntent(
                "TRICORE_FLOW_TO_PREMIERE_TOP_TRACK",
                "Tri-Core Bridge: Generate AI Visual in Flow & Auto-Overlay on Premiere Top Track",
                "Generates media in RAVIX Flow, waits for download, and automatically inserts it at @playhead on HighestOccupiedTrack + 1 in Premiere Pro.",
                RavixTargetSystem.TriCoreCombo,
                "POST",
                "http://127.0.0.1:17841/flow_generate",
                "{\"mode\":\"video\",\"aspect_ratio\":\"9:16\",\"auto_download\":true,\"ravix_studio_bridge\":true,\"bridge_action\":\"overlay_top_track\",\"target_time\":\"@playhead\",\"prompt\":\"@user_prompt\"}",
                165,
                true,
                new string[] { "@user_prompt", "@playhead" },
                new string[]
                {
                    "generate and put on timeline", "flow se bana kar premiere mein daalo",
                    "auto bridge flow to premiere", "generate b-roll and overlay", "ai video banao aur top track pe lagao",
                    "ravix_studio_bridge", "direct timeline ai generation", "flow to studio sync"
                });
        }


        // =====================================================================
        // SECTION 2: RAVIX HUB & SYSTEM TELEMETRY INTENTS (PORT 17841)
        // =====================================================================


        private static void RegisterAllSystemAndHubIntents()
        {
            // 10. Premiere Eye — Live Synchronous Timeline DOM Inspection
            AddIntent(
                "HUB_PREMIERE_EYE_STATE",
                "Inspect Live Premiere Pro Timeline DOM (/premiere_eye)",
                "Synchronously queries RAVIX Studio CEP panel (<45ms) for active sequence, playhead position, tracks, clips, and selection.",
                RavixTargetSystem.RavixStudio,
                "GET",
                "http://127.0.0.1:17841/premiere_eye",
                "{}",
                160,
                false,
                null,
                new string[]
                {
                    "premiere_eye", "inspect timeline", "timeline mein kya hai", "check active sequence",
                    "playhead kahan hai", "get timeline state", "read premiere dom", "kitne tracks hain",
                    "selected clip konsa hai", "sequence info dikhao", "live timeline telemetry"
                });


            // 11. Mahagyani Premiere Brain Encyclopedia (/premiere_brain?topic=all)
            AddIntent(
                "HUB_PREMIERE_BRAIN_ENCYCLOPEDIA",
                "Query Mahagyani Premiere Pro Matrix Encyclopedia (/premiere_brain)",
                "Retrieves complete in-memory API, DOM, QE DOM, and effect parameter signatures from RAVIX Hub.",
                RavixTargetSystem.RavixHub,
                "GET",
                "http://127.0.0.1:17841/premiere_brain?topic=all",
                "{}",
                150,
                false,
                null,
                new string[]
                {
                    "premiere_brain", "mahagyani encyclopedia", "premiere api docs", "qe dom reference",
                    "effect parameter names", "how to call premiere api", "command list dikhao",
                    "matrix encyclopedia", "all premiere endpoints"
                });


            // 12. Hot-Reload ExtendScript Engine (/premiere_reload_jsx)
            AddIntent(
                "HUB_RELOAD_PREMIERE_JSX",
                "Hot-Reload premiere_god_v7.jsx in RAVIX Studio (/premiere_reload_jsx)",
                "Reloads the NTFS-junctioned ExtendScript engine inside Adobe Premiere Pro in 0ms without restarting Premiere.",
                RavixTargetSystem.RavixStudio,
                "POST",
                "http://127.0.0.1:17841/premiere_reload_jsx",
                "{\"force\":true}",
                155,
                false,
                null,
                new string[]
                {
                    "premiere_reload_jsx", "reload jsx", "refresh premiere script", "update extendscript",
                    "premiere_god_v7 reload", "cep script reload karo", "hot reload studio"
                });


            // 13. Full End-to-End Automated Self-Test (/premiere_self_test)
            AddIntent(
                "HUB_RUN_SELF_TEST",
                "Execute Full 6-Module Diagnostic Self-Test (/premiere_self_test)",
                "Runs automated verification across Local Hub, CEP Bridge latency (<45ms), QE DOM, and Flow Extension connectivity.",
                RavixTargetSystem.RavixHub,
                "POST",
                "http://127.0.0.1:17841/premiere_self_test",
                "{\"mode\":\"full_diagnostic\"}",
                145,
                false,
                null,
                new string[]
                {
                    "premiere_self_test", "run self test", "test studio chalao", "check all 5 stages",
                    "system health check", "verify bridge latency", "sab kaam kar raha hai kya",
                    "diagnostic test run"
                });


            // 14. Dashboard State & 5-Stage Pipeline Status (/ravix_dashboard_state)
            AddIntent(
                "HUB_GET_DASHBOARD_STATE",
                "Fetch Live 5-Stage Pipeline & Dashboard Telemetry (/ravix_dashboard_state)",
                "Returns JSON status of AI Agents, Port 17841 Hub, Brave Browser, RAVIX Flow v9.0.0, Google Flow, and Premiere Studio.",
                RavixTargetSystem.RavixHub,
                "GET",
                "http://127.0.0.1:17841/ravix_dashboard_state",
                "{}",
                140,
                false,
                null,
                new string[]
                {
                    "ravix_dashboard_state", "dashboard status", "5 stage pipeline status", "all systems online check",
                    "extension connected hai kya", "hub status", "system matrix state"
                });


            // 15. Force Tri-Core Sync Now (/ravix_sync_now)
            AddIntent(
                "HUB_FORCE_SYNC_NOW",
                "Force Immediate Tri-Core Ecosystem Sync (/ravix_sync_now)",
                "Synchronizes RAVIX.exe Hub, RAVIX Flow extension, RAVIX Studio CEP panel, CSXS registry keys, and RAM File Index.",
                RavixTargetSystem.RavixHub,
                "POST",
                "http://127.0.0.1:17841/ravix_sync_now",
                "{\"rescan_files\":true,\"sync_bins\":true,\"verify_csxs\":true}",
                150,
                false,
                null,
                new string[]
                {
                    "ravix_sync_now", "sync all systems", "teeno ko sync karo", "extension auto sync",
                    "refresh file index", "force sync ravix", "rescan folders"
                });


            // 16. Open Output / Project Folder in Explorer (/ravix_open_folder)
            AddIntent(
                "HUB_OPEN_OUTPUT_FOLDER",
                "Open RAVIX Outputs or Project Directory (/ravix_open_folder)",
                "Opens C:\\Users\\ranja\\Documents\\RAVIX Outputs or the specified folder directly in Windows Explorer.",
                RavixTargetSystem.RavixHub,
                "POST",
                "http://127.0.0.1:17841/ravix_open_folder",
                "{\"path\":\"@ravix_output_dir\"}",
                130,
                false,
                new string[] { "@ravix_output_dir" },
                new string[]
                {
                    "ravix_open_folder", "open output folder", "outputs folder kholo", "show downloaded files",
                    "open project folder", "explorer mein dikhao", "kahan save hua"
                });


            // 17. Switch Active Quick Project (/ravix_set_project)
            AddIntent(
                "HUB_SET_ACTIVE_PROJECT",
                "Set Active RAVIX Workspace Project (/ravix_set_project)",
                "Updates the active project context across RAVIX Hub, output sub-directories, and Premiere Bin mappings.",
                RavixTargetSystem.RavixHub,
                "POST",
                "http://127.0.0.1:17841/ravix_set_project",
                "{\"project_name\":\"Default_Project\"}",
                130,
                false,
                null,
                new string[]
                {
                    "ravix_set_project", "change active project", "switch project", "naya project set karo",
                    "quick project change"
                });


            // 18. Query Omniscient Cortex Index Telemetry (/ravix_index_status)
            AddIntent(
                "HUB_CORTEX_INDEX_STATUS",
                "Check RAM Inverted Index & Magic Variable Status (/ravix_index_status)",
                "Returns exact counts of indexed files, keywords, recipes, queries served, and active @latest_flow_asset.",
                RavixTargetSystem.RavixHub,
                "GET",
                "http://127.0.0.1:17841/ravix_index_status",
                "{}",
                140,
                false,
                null,
                new string[]
                {
                    "ravix_index_status", "kitni files index hain", "cortex status", "ram search stats",
                    "magic variables dikhao", "latest flow asset kya hai"
                });
        }


        // =====================================================================
        // SECTION 3: 25 SUPREME "GOD-COMBO" SMART RECIPES (MULTI-STEP MACROS)
        // =====================================================================


        private static void RegisterAll25GodComboRecipes()
        {
            // RECIPE 01: Viral 3-Second Retention Hook Setup
            AddRecipe(
                "RECIPE_01_VIRAL_HOOK_SETUP",
                "Viral 3-Second Retention Hook Setup (Zoom + Whoosh + Shake + Duck)",
                "Applies punch-in 118% dynamic zoom on V1, inserts heavy whoosh SFX at playhead, adds subtle camera impact shake, and ducks background music by -18dB.",
                new string[] { "viral_hook_setup", "viral hook banao", "3 second hook edit", "retention hook combo", "opening hook धमाका" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 118% Punch-In Smart Zoom at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"smart_zoom\",\"mode\":\"punch_in\",\"scale\":118,\"duration_sec\":2.5}"),
                    Step(2, "Overlay Whoosh Transition SFX on Free Audio Track", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"whoosh_heavy\",\"time\":\"@playhead\",\"gain_db\":-3.0}"),
                    Step(3, "Apply Subtle Camera Impact Shake on V1", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"apply_preset\",\"preset\":\"impact_shake_subtle\",\"time\":\"@playhead\"}"),
                    Step(4, "Auto-Duck Background Music Track under Voiceover", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"audio_auto_duck\",\"voice_track\":1,\"music_track\":2,\"duck_db\":-18.0}")
                });


            // RECIPE 02: Viral 4:5 Hindu Devotional Post Complete Pipeline
            AddRecipe(
                "RECIPE_02_DEVOTIONAL_4_5_PIPELINE",
                "Viral 4:5 Hindu Devotional Cinematic Post & Sequence Builder",
                "Generates a 4:5 divine deity portrait in RAVIX Flow, creates a 1080x1350 (4:5) Premiere sequence, imports the artwork, adds warm golden glow, and overlays subtle temple bells.",
                new string[] { "devotional_cinematic_build", "devotional post banao", "4:5 hindu post pipeline", "mahadev viral post combo", "bhakti reel setup" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Generate 4:5 Divine Cinematic Deity Portrait in RAVIX Flow", RavixTargetSystem.RavixFlow, "http://127.0.0.1:17841/flow_generate", "{\"mode\":\"image\",\"aspect_ratio\":\"4:5\",\"auto_download\":true,\"prompt\":\"@user_prompt\"}"),
                    Step(2, "Architect 4:5 (1080x1350) Sequence in Premiere Pro", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"4:5\",\"fps\":30,\"name\":\"Devotional_4x5_Post\"}"),
                    Step(3, "Insert @latest_flow_asset on V1 with Slow Ken Burns Creep Zoom", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_and_zoom\",\"file\":\"@latest_flow_asset\",\"mode\":\"slow_creep\",\"start_scale\":100,\"end_scale\":112}"),
                    Step(4, "Apply Divine Golden Glow & Warmth Grade", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"color_grade\",\"preset\":\"divine_golden_glow\",\"intensity\":0.75}")
                });


            // RECIPE 03: Precise Facts Short-Form Retention Video Assembly
            AddRecipe(
                "RECIPE_03_PRECISE_FACTS_SHORT_BUILDER",
                "Precise Facts 9:16 Retention Edit (Magnetic Gap Close + Voice Safe Mix + Pacing Cuts)",
                "Architects a 9:16 sequence, closes all timeline gaps magnetically, normalizes voiceover to -1.5dB peak, ducks BGM to -20dB, and applies alternating smart zooms.",
                new string[] { "precise_facts_edit", "facts video edit karo", "retention facts short", "voiceover sync edit", "facts channel combo" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Verify or Architect 9:16 Vertical Sequence (1080x1920)", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"architect_sequence\",\"aspect_ratio\":\"9:16\",\"fps\":60}"),
                    Step(2, "Execute Magnetic Gap Closer Across V1 & A1", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"close_all_gaps\",\"tracks\":[\"V1\",\"A1\"]}"),
                    Step(3, "Normalize Voiceover on A1 & Duck Music on A2 (-20dB)", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"voice_safe_mix\",\"vo_track\":1,\"vo_target_db\":-1.5,\"bgm_track\":2,\"bgm_duck_db\":-20.0}"),
                    Step(4, "Apply Alternating Smart Zooms on V1 Clips for Visual Retention", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"batch_smart_zoom\",\"track\":1,\"pattern\":\"alternate_in_out\"}")
                });


            // RECIPE 04: Instant 16:9 to 9:16 Blurred Background Vertical Converter
            AddRecipe(
                "RECIPE_04_16_9_TO_9_16_BLUR_CONVERT",
                "Convert Horizontal 16:9 Sequence to 9:16 Shorts with Gaussian Blurred Background Fill",
                "Reformats active sequence to 1080x1920, duplicates V1 to V2, scales V1 to fill vertical frame with Gaussian Blur (45px), and centers V2 foreground with drop shadow.",
                new string[] { "horizontal_to_vertical_blur", "16:9 ko 9:16 blur banao", "blurred background shorts", "landscape to reels convert", "blur fill vertical" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Reformat Active Sequence to 9:16 (1080x1920)", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"set_sequence_ratio\",\"aspect_ratio\":\"9:16\"}"),
                    Step(2, "Synthesize Blurred Background Track on V1 & Foreground on V2", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"synthesize_blur_bg\",\"blur_amount\":45,\"bg_scale\":185,\"fg_scale\":100}")
                });


            // RECIPE 05: True Top-Stack B-Roll Overlay + Riser/Hit SFX Combo
            AddRecipe(
                "RECIPE_05_TOP_STACK_BROLL_WITH_SFX",
                "Overlay Latest B-Roll on HighestOccupiedTrack+1 with Riser & Impact SFX",
                "Calculates HighestOccupiedTrack+1, places @latest_flow_asset at @playhead, trims to 3.5 seconds, and aligns a riser + boom SFX underneath.",
                new string[] { "broll_with_sfx_overlay", "broll aur sound lagao", "top track broll combo", "cinematic broll drop" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Overlay @latest_flow_asset on HighestOccupiedTrack + 1", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"overlay_top_track\",\"file\":\"@latest_flow_asset\",\"time\":\"@playhead\",\"duration_sec\":3.5,\"auto_fit\":true}"),
                    Step(2, "Place Riser & Sub-Hit SFX at Clip In-Point", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"riser_sub_hit\",\"time\":\"@playhead\",\"gain_db\":-4.5}")
                });


            // RECIPE 06: Podcast / Talking-Head Silence & Dead-Air Surgeon
            AddRecipe(
                "RECIPE_06_PODCAST_SILENCE_SURGEON",
                "Podcast & Talking-Head Dead-Air Cutter + Magnetic Ripple + Jump-Cut Zoom Hider",
                "Detects silent pauses below -42dB longer than 0.35s, razor-cuts and removes dead air, closes gaps magnetically, and applies 112% scale on every second cut to hide jump-cuts.",
                new string[] { "podcast_silence_surgeon", "khali jagah kaato", "remove silence and zoom", "jump cut fix combo", "talking head fast edit" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Strip Silence & Close Timeline Gaps Magnetically", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"strip_silence_and_close_gaps\",\"threshold_db\":-42.0,\"min_silence_sec\":0.35}"),
                    Step(2, "Hide Jump Cuts via Alternating 100% / 112% Seamless Crop", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"hide_jump_cuts\",\"track\":1,\"zoom_scale\":112}")
                });


            // RECIPE 07: AI Storyboard 3-Scene Rapid Generator & Timeline Assembler
            AddRecipe(
                "RECIPE_07_3_SCENE_AI_STORYBOARD",
                "Generate 3 Sequential AI Scenes in Flow & Assemble on Premiere Timeline",
                "Dispatches 3 consecutive scene prompts to RAVIX Flow, auto-downloads all 3, and places them sequentially on V1 with cross-dissolves.",
                new string[] { "3_scene_storyboard", "teen scene bana kar jodo", "ai story sequence build", "multi scene flow to premiere" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Generate 3 Scene Clips in RAVIX Flow Queue", RavixTargetSystem.RavixFlow, "http://127.0.0.1:17841/flow_generate", "{\"mode\":\"video\",\"aspect_ratio\":\"9:16\",\"count\":3,\"auto_download\":true,\"prompt\":\"@user_prompt\"}"),
                    Step(2, "Assemble Downloaded Scenes Sequentially on V1 with Smooth Dissolves", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_batch", "{\"ops\":[\"append_recent_flow_assets\",\"apply_default_transitions\"]}")
                });


            // RECIPE 08: Dark Moody Documentary Grade + Vignette + Film Grain
            AddRecipe(
                "RECIPE_08_DARK_DOCUMENTARY_LOOK",
                "Apply Dark Moody Documentary Color Grade, Soft Vignette & 35mm Film Overlay",
                "Creates an Adjustment Layer on HighestOccupiedTrack+1, applies high-contrast desaturated documentary Lumetri grade, darkens edges, and sets blend mode.",
                new string[] { "dark_documentary_look", "dark cinematic grade", "documentary style color", "crime story look lagao", "moody film look" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Create Top-Stack Adjustment Layer Across Sequence", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"create_adjustment_layer\",\"target\":\"top_track\"}"),
                    Step(2, "Apply Dark Documentary Lumetri Look & Vignette (-1.8 Amount)", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"color_grade\",\"preset\":\"dark_documentary_vignette\",\"saturation\":78,\"contrast\":35}")
                });


            // RECIPE 09: Duplicate Purger & Timeline Hygiene Sanitizer
            AddRecipe(
                "RECIPE_09_TIMELINE_HYGIENE_SANITIZER",
                "Purge Duplicate Overlays, Delete Empty Tracks & Consolidate Project Bins",
                "Scans active sequence for accidental stacked duplicate clips, removes redundant instances, deletes unused empty tracks, and organizes bins into Video/Audio/AI_Flow.",
                new string[] { "timeline_sanitizer", "clean timeline", "duplicate clips hatao", "project organize karo", "kachra saaf karo" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Purge Duplicate Stacked Clips & Empty Tracks", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"purge_duplicates_and_empty_tracks\"}"),
                    Step(2, "Auto-Classify Project Items into Canonical Bins", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"organize_project_bins\"}")
                });


            // RECIPE 10: Dramatic Glitch & Bass-Drop Beat Transition
            AddRecipe(
                "RECIPE_10_GLITCH_BASS_DROP_TRANSITION",
                "Apply RGB Glitch Split + Sub Bass Drop at Playhead Cut",
                "Cuts clip at playhead, applies 8-frame chromatic aberration glitch shake, and drops a deep sub-bass impact on the audio track.",
                new string[] { "glitch_bass_drop", "glitch transition lagao", "bass drop cut", "attitude edit transition", "rgb shake cut" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 8-Frame RGB Glitch Transition at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"apply_transition\",\"type\":\"rgb_glitch_8f\",\"time\":\"@playhead\"}"),
                    Step(2, "Insert Sub-Bass Impact SFX at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"sub_bass_drop\",\"time\":\"@playhead\",\"gain_db\":-2.0}")
                });


            // RECIPE 11: Cinematic Letterbox (2.35:1 Anamorphic Bars) + Slow Zoom Out
            AddRecipe(
                "RECIPE_11_CINEMATIC_LETTERBOX_OPENING",
                "Add 2.35:1 Cinema Scope Black Bars + Slow Dramatic Zoom-Out Reveal",
                "Applies 12% top/bottom cinema crop bars and animates scale from 120% down to 100% over 4 seconds.",
                new string[] { "cinematic_letterbox_opening", "black bars lagao", "movie style opening", "cinema crop reveal" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 2.35:1 Anamorphic Letterbox Crop & 120-to-100 Zoom Out", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"cinematic_reveal\",\"crop_top_bottom\":12,\"start_scale\":120,\"end_scale\":100,\"duration_sec\":4.0}")
                });


            // RECIPE 12: Flash Frame White Pop Cut (Flashback / Photo Reveal)
            AddRecipe(
                "RECIPE_12_FLASH_FRAME_REVEAL",
                "4-Frame White Flash Pop + Camera Shutter SFX at Playhead",
                "Creates a 4-frame white dip-to-white flash transition with a crisp DSLR camera shutter sound effect.",
                new string[] { "flash_frame_reveal", "white flash transition", "camera shutter cut", "photo click effect" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 4-Frame White Flash at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"apply_transition\",\"type\":\"dip_to_white_4f\",\"time\":\"@playhead\"}"),
                    Step(2, "Insert Camera Shutter Click SFX", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"camera_shutter\",\"time\":\"@playhead\",\"gain_db\":-3.0}")
                });


            // RECIPE 13: Picture-in-Picture (PiP) Corner Explainer Layout
            AddRecipe(
                "RECIPE_13_PIP_CORNER_EXPLAINER",
                "Scale Selected Clip into Bottom-Right PiP Box over Fullscreen B-Roll",
                "Moves talking head to HighestOccupiedTrack+1, scales to 35% in bottom-right corner with border/shadow, and places screen recording or B-Roll underneath.",
                new string[] { "pip_corner_layout", "chhota corner video", "picture in picture banao", "reaction video layout" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Configure Bottom-Right 35% PiP Transform on Top Track", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"configure_pip\",\"corner\":\"bottom_right\",\"scale\":35,\"drop_shadow\":true}")
                });


            // RECIPE 14: Split-Screen Dual Comparison (Top/Bottom for 9:16)
            AddRecipe(
                "RECIPE_14_VERTICAL_SPLIT_SCREEN",
                "50/50 Top & Bottom Vertical Split-Screen Builder (9:16 Shorts)",
                "Crops and positions V1 clip in the top half (Y: 480) and V2 clip in the bottom half (Y: 1440) with a clean 6px neon divider line.",
                new string[] { "vertical_split_screen", "upar neeche do video", "top bottom split screen", "comparison reel layout" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 50/50 Vertical Split-Screen Transform on V1 & V2", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"split_screen_vertical\",\"v1_pos\":\"top\",\"v2_pos\":\"bottom\",\"divider_px\":6}")
                });


            // RECIPE 15: Instant Speed-Ramp (Slow-Mo Impact to Fast Whip)
            AddRecipe(
                "RECIPE_15_SPEED_RAMP_IMPACT",
                "Velocity Speed-Ramp (250% Fast Entry -> 40% Smooth Slow-Mo Impact)",
                "Applies time-remapping velocity curve on selected clip with optical flow interpolation and whoosh sound.",
                new string[] { "speed_ramp_impact", "slow fast motion", "velocity edit karo", "smooth slow mo ramp" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 250%-to-40% Velocity Ramp at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"speed_ramp\",\"entry_speed\":250,\"impact_speed\":40,\"optical_flow\":true}")
                });


            // RECIPE 16: High-Contrast Yellow/White Safe-Zone Caption Guide Check
            AddRecipe(
                "RECIPE_16_CAPTION_SAFE_ZONE_GUARD",
                "Verify & Reposition Graphics/Captions into 9:16 Center-Bottom Safe Zone",
                "Scans all graphic/caption items on upper tracks and ensures none overlap the TikTok/Reels UI dead-zones.",
                new string[] { "caption_safe_zone", "text sahi jagah lagao", "reels safe zone check", "subtitle position fix" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Enforce 9:16 Safe-Zone Coordinates on Graphic Tracks", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"enforce_safe_zone\",\"safe_y_min\":320,\"safe_y_max\":1480}")
                });


            // RECIPE 17: Green-Screen Ultra-Key One-Click Removal
            AddRecipe(
                "RECIPE_17_GREEN_SCREEN_CHROMA_KEY",
                "Instant Chroma Key (#00FF00) Removal + Spill Suppression on Top Track",
                "Applies Ultra Key effect on the top-most clip at playhead, sets aggressive matte cleanup and spill suppression.",
                new string[] { "green_screen_remove", "hara parda hatao", "chroma key lagao", "ultra key green screen" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply Ultra Key & Spill Suppression on Active Overlay", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"apply_ultra_key\",\"key_color\":\"#00FF00\",\"preset\":\"aggressive\"}")
                });


            // RECIPE 18: Tension Heartbeat & Vignette Pulse Build-Up
            AddRecipe(
                "RECIPE_18_SUSPENSE_HEARTBEAT_BUILD",
                "Suspense Climax Builder (Slow Zoom + Dark Vignette + Heartbeat Riser SFX)",
                "Builds dramatic suspense over 5 seconds before a major reveal in fact or storytelling videos.",
                new string[] { "suspense_heartbeat_build", "suspense banao", "tension music aur zoom", "thriller buildup combo" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 5-Second Slow Creep Zoom & Dark Vignette", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"smart_zoom\",\"mode\":\"slow_creep\",\"scale\":116,\"duration_sec\":5.0,\"vignette\":-2.2}"),
                    Step(2, "Insert Heartbeat & Low Tension Drone SFX", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"heartbeat_tension_riser\",\"time\":\"@playhead\",\"gain_db\":-5.0}")
                });


            // RECIPE 19: Freeze-Frame Record-Scratch Highlight Callout
            AddRecipe(
                "RECIPE_19_FREEZE_FRAME_CALLOUT",
                "2-Second Freeze-Frame + Desaturate Background + Record Scratch SFX",
                "Freezes video at playhead for 2 seconds, applies B&W tint with high contrast, and triggers a record-scratch or pop sound.",
                new string[] { "freeze_frame_callout", "video roko aur zoom karo", "freeze frame effect", "pause highlight combo" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Insert 2-Second Monochrome Freeze Frame at Playhead", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"freeze_frame_highlight\",\"duration_sec\":2.0,\"monochrome\":true,\"scale\":110}"),
                    Step(2, "Insert Record Scratch / Pop Callout SFX", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"insert_sfx\",\"query\":\"record_scratch_pop\",\"time\":\"@playhead\",\"gain_db\":-3.5}")
                });


            // RECIPE 20: Seamless Infinite Loop Connector for Shorts/Reels
            AddRecipe(
                "RECIPE_20_SEAMLESS_INFINITE_LOOP",
                "Build Seamless Infinite Loop (Match End Frame & Audio Crossfade to Start)",
                "Trims tail silence and overlaps the last 12 frames with the opening frame so the Short loops seamlessly on YouTube/Instagram.",
                new string[] { "seamless_infinite_loop", "infinite loop short", "end ko start se milaao", "looping reel setup" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply 12-Frame Seamless Loop Bridge at Sequence Tail", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"create_infinite_loop\",\"overlap_frames\":12}")
                });


            // RECIPE 21: Master Audio Loudness Polish (-14 LUFS Broadcast/YouTube Ready)
            AddRecipe(
                "RECIPE_21_MASTER_AUDIO_POLISH",
                "Master Audio Chain: Vocal Presence Boost + Hard Limiter (-1.0dB) + Auto-Duck",
                "Polishes all dialogue and music tracks so voice cuts through clearly on phone speakers without clipping.",
                new string[] { "master_audio_polish", "awaaz saaf aur crisp karo", "audio mastering combo", "voice boost and limit" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Apply Vocal Presence EQ, De-Esser & -1.0dB Brickwall Limiter on A1", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"master_vocal_chain\",\"track\":1,\"ceiling_db\":-1.0}"),
                    Step(2, "Balance & Duck Background Music on A2", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"audio_auto_duck\",\"voice_track\":1,\"music_track\":2,\"duck_db\":-19.0}")
                });


            // RECIPE 22: 4K Ultra-HD Master Export Queue to RAVIX Outputs
            AddRecipe(
                "RECIPE_22_EXPORT_FINAL_MASTER",
                "Render & Export Active Sequence to RAVIX Outputs (H.264 High Bitrate)",
                "Saves project and triggers direct H.264 hardware-accelerated export into C:\\Users\\ranja\\Documents\\RAVIX Outputs.",
                new string[] { "export_final_master", "video export karo", "render final mp4", "save in ravix outputs" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Save Premiere Project & Trigger Direct H.264 Export to @ravix_output_dir", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"export_sequence\",\"format\":\"H.264\",\"output_dir\":\"@ravix_output_dir\",\"bitrate_mbps\":25}")
                });


            // RECIPE 23: Full Ecosystem Emergency Recovery & Bridge Reset
            AddRecipe(
                "RECIPE_23_EMERGENCY_BRIDGE_RESET",
                "Zero-Downtime Ecosystem Recovery (Reload JSX + Re-Sync Flow + Flush Queue)",
                "Clears stuck HTTP bridge queues, hot-reloads premiere_god_v7.jsx, verifies CSXS PlayerDebugMode=1, and refreshes RAM index.",
                new string[] { "emergency_bridge_reset", "fix stuck premiere", "reset ravix bridge", "reload everything" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Hot-Reload ExtendScript Engine in RAVIX Studio", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_reload_jsx", "{\"force\":true}"),
                    Step(2, "Force Full Tri-Core Sync & Queue Flush", RavixTargetSystem.RavixHub, "http://127.0.0.1:17841/ravix_sync_now", "{\"flush_queue\":true,\"rescan_files\":true}")
                });


            // RECIPE 24: Cinematic Ken Burns Photo Slideshow Builder
            AddRecipe(
                "RECIPE_24_KEN_BURNS_SLIDESHOW",
                "Assemble Selected Images with Alternating Ken Burns Pan/Zoom & Cross-Dissolves",
                "Places multiple images on V1, sets 3.0s duration per image, applies smooth pan-and-zoom, and adds film dissolve transitions.",
                new string[] { "ken_burns_slideshow", "photos se video banao", "image slideshow with zoom", "smooth photo montage" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Build Alternating Ken Burns Montage on V1", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_instant", "{\"action\":\"build_ken_burns_montage\",\"clip_duration_sec\":3.0,\"transition\":\"film_dissolve\"}")
                });


            // RECIPE 25: Complete AI-to-Export Autonomous Short Factory
            AddRecipe(
                "RECIPE_25_AUTONOMOUS_SHORT_FACTORY",
                "God-Mode Autonomous Pipeline: Generate Visual in Flow -> Bridge to 9:16 Sequence -> Hook Zoom + SFX -> Export Ready",
                "End-to-end Tri-Core workflow that generates AI footage in Google Flow, drops it into a 9:16 sequence, applies retention zoom + audio ducking, and prepares for export.",
                new string[] { "autonomous_short_factory", "full automatic short banao", "end to end ai video edit", "god mode short pipeline" },
                new RavixSmartRecipeStep[]
                {
                    Step(1, "Generate 9:16 Visual in RAVIX Flow & Bridge to Studio", RavixTargetSystem.TriCoreCombo, "http://127.0.0.1:17841/flow_generate", "{\"mode\":\"video\",\"aspect_ratio\":\"9:16\",\"auto_download\":true,\"ravix_studio_bridge\":true,\"prompt\":\"@user_prompt\"}"),
                    Step(2, "Overlay on Top Track, Apply Hook Zoom & Auto-Duck Audio", RavixTargetSystem.RavixStudio, "http://127.0.0.1:17841/premiere_batch", "{\"ops\":[\"overlay_top_track\",\"smart_zoom_punch_in\",\"audio_auto_duck\"]}")
                });
        }


        private static RavixSmartRecipeStep Step(int order, string name, RavixTargetSystem target, string endpoint, string payload)
        {
            RavixSmartRecipeStep s = new RavixSmartRecipeStep();
            s.StepOrder = order;
            s.StepName = name;
            s.TargetSystem = target;
            s.Endpoint = endpoint;
            s.PayloadTemplate = payload;
            return s;
        }


        private static void AddRecipe(string id, string title, string desc, string[] baseTriggers, RavixSmartRecipeStep[] steps)
        {
            RavixSmartRecipe r = new RavixSmartRecipe();
            r.RecipeId = id;
            r.Title = title;
            r.Description = desc;
            r.TriggerKeywords = ExpandTriggers(baseTriggers, true);
            if (steps != null)
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    r.Steps.Add(steps[i]);
                }
            }
            RavixOmniCortex.RegisterRecipe(r);
        }
    }
}
