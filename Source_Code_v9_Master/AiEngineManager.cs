// File: AiEngineManager.cs (v3.5 - Chrome-Style Downloader, Auto-Repair & Live System Matrix)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RAVIX
{
    public class ModelComponentItem
    {
        public int Number;
        public string Id;
        public string Title;
        public string Category;
        public bool IsMandatory;
        public string Description;
        public string DirectUrl;
        public string stringPipPackages;
        public string VerifyRelativePath;
        public string CustomPath;
        public string FixGuideSteps;

        // UI Controls bound to this item
        public Label StatusBadge;
        public TextBox PathBox;
        public ProgressBar ProgBar;
        public Label PercentLabel;
        public Button DownloadBtn;
        public Button RepairBtn;
        public volatile int DashboardPercent;
        public long DashboardReceivedBytes;
        public long DashboardTotalBytes;
        public volatile bool DashboardMeasured;
        public volatile bool DashboardBusy;
        public string DashboardStatus = "";
    }

    public static class AiEngineManager
    {
        public static string GlobalModelsRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RAVIX AI Models");
        public static string VoxDocRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vox-doc");
        public static List<ModelComponentItem> Catalog = new List<ModelComponentItem>();
        private static volatile bool _isBusy = false;
        public static string DashboardRepairMessage = "";

        public static string StartDashboardItem(string id, bool repair)
        {
            lock(UpdateLock) { if(Updating.Count>0) return "An update check or install is running. Try again shortly."; }
            if (id == "hyperframes_engine") return RavixHyperFrames.Start("install");
            ModelComponentItem item = Catalog.Find(x => x.Id == id);
            if (item == null) return "Unknown AI tool.";
            if (string.IsNullOrEmpty(item.DirectUrl)) return item.Title + " is a local asset. Check this folder: " + item.CustomPath + ". " + item.FixGuideSteps;
            if (_isBusy) return "Another AI tool is being installed. Try again when it finishes.";
            _isBusy = true;
            item.DashboardBusy = true;
            item.DashboardPercent = 0;
            item.DashboardReceivedBytes = 0;
            item.DashboardTotalBytes = 0;
            item.DashboardMeasured = false;
            item.DashboardStatus = repair ? "Repairing and reinstalling…" : "Starting download…";
            DashboardRepairMessage = item.DashboardStatus + " " + item.Title;
            ThreadPool.QueueUserWorkItem(delegate(object ignored)
            {
                try
                {
                    DownloadAndSetupSingleItemSync(item, null, repair);
                    if (IsItemLive(item))
                    {
                        item.DashboardPercent = 100;
                        item.DashboardStatus = "Ready and verified.";
                    }
                    else if (item.DashboardStatus.IndexOf("FAILED:", StringComparison.OrdinalIgnoreCase) < 0)
                        item.DashboardStatus = "Setup incomplete. " + item.FixGuideSteps;
                    DashboardRepairMessage = item.Title + ": " + item.DashboardStatus;
                }
                catch (Exception ex) { item.DashboardStatus = "FAILED: " + ex.Message + ". " + item.FixGuideSteps; DashboardRepairMessage = item.Title + ": " + item.DashboardStatus; }
                finally { item.DashboardBusy = false; _isBusy = false; }
            });
            return (repair ? "Repair" : "Download") + " started for " + item.Title + ". Progress appears here.";
        }

        private static readonly object UpdateLock = new object();
        private static readonly HashSet<string> Updating = new HashSet<string>();
        public static Dictionary<string,object> UpdateStatus(string id)
        {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data", "updates",id+".json");
            var result=new Dictionary<string,object>();
            try { if(File.Exists(path)) result=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path)); } catch {}
            lock(UpdateLock) { result["busy"]=Updating.Contains(id); }
            bool supported=id=="hyperframes_engine" || id=="whisperx_fast_2026" || id=="rembg_u2netp_2026" || id=="whisper_medium_legacy" || id=="yt_dlp" || id=="earshot_engine" || id=="real_sfx_engine" || id=="openverse_sound_library" || id=="agent_desktop_engine" || id=="agent_browser_engine" || id=="agent_skills_engine" || id=="mediapipe_cutout_2026" || id=="modnet_video_2026" || id=="rvm_video_2026" || id=="birefnet_lite_2026" || id=="awesome_prompts_engine";
            result["supported"]=supported;
            if(supported && (!File.Exists(path) || DateTime.UtcNow-File.GetLastWriteTimeUtc(path)>TimeSpan.FromHours(24))) StartUpdate(id,false);
            return result;
        }
        public static string StartUpdate(string id,bool install)
        {
            if(!Catalog.Exists(x=>x.Id==id)) return "Unknown tool";
            lock(UpdateLock) { if(Updating.Count>0 || _isBusy || Convert.ToBoolean(RavixHyperFrames.Status()["busy"])) return "Another setup or update is running."; Updating.Add(id); }
            ThreadPool.QueueUserWorkItem(delegate(object ignored) {
                try {
                    string script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"model_updates.py");
                    RunProcessCapture(FindPythonExe(),"\""+script+"\" "+id+(install?" --install":""),AppDomain.CurrentDomain.BaseDirectory);
                } catch(Exception ex) { DashboardRepairMessage="Update failed: "+ex.Message; }
                finally { lock(UpdateLock) Updating.Remove(id); }
            });
            return install ? "Updating and verifying. Status will refresh here." : "Checking official release versions…";
        }

        static AiEngineManager()
        {
            InitializeCatalog();
        }

        public static void InitializeCatalog()
        {
            Catalog.Clear();
            Catalog.Add(new ModelComponentItem { Number=8, Id="hyperframes_engine", Title="HyperFrames by HeyGen", Category="Video engine", DirectUrl="managed", CustomPath=RavixHyperFrames.Root, Description="HTML animation and video rendering", FixGuideSteps="Use Install / Repair or the HyperFrames tab." });
            Catalog.Add(new ModelComponentItem { Number=9, Id="yt_dlp", Title="yt-dlp Reference Downloader", Category="Core Tool", Description="Downloads reference videos for visual style study. Uses the existing RAVIX FFmpeg runtime.", DirectUrl="https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", VerifyRelativePath=@"yt-dlp\yt-dlp.exe", CustomPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RAVIX AI Models","yt-dlp"), FixGuideSteps="Check network access to GitHub, then click Repair / Reinstall. RAVIX verifies the official SHA-256 checksum and executable version." });

            Catalog.Add(new ModelComponentItem
            {
                Number = 1,
                Id = "whisperx_fast_2026",
                Title = "1. WhisperX + Whisper large-v3 (Hindi / English)",
                Category = "AI Model",
                IsMandatory = true,
                Description = "Whisper large-v3 multilingual transcription with Hindi and English word alignment. Review the transcript and timing.",
                DirectUrl = "https://huggingface.co/Systran/faster-whisper-large-v3/resolve/main/model.bin",
                stringPipPackages = "whisperx faster-whisper stable-ts-whisperless huggingface_hub[hf_xet]",
                VerifyRelativePath = @"WhisperX-Fast\models\faster-whisper-large-v3\model.bin",
                CustomPath = Path.Combine(GlobalModelsRoot, "WhisperX-Fast"),
                FixGuideSteps = "1. Close any running python.exe processes locking site-packages.\n2. Ensure FFmpeg is linked.\n3. Click 'Auto-Repair' to unlock files and re-verify model.bin + venv."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 2,
                Id = "wav2vec2_align_2026",
                Title = "2. ⭐ [MANDATORY] Wav2Vec2 Phoneme Aligner (Hindi + English Word Sync)",
                Category = "AI Model",
                IsMandatory = true,
                Description = "Standalone Hindi alignment model. Voice timing uses the Hindi and English aligners in the WhisperX large-v3 package.",
                DirectUrl = "https://huggingface.co/theainerd/Wav2Vec2-large-xlsr-hindi/resolve/main/pytorch_model.bin",
                stringPipPackages = "",
                VerifyRelativePath = @"Wav2Vec2-Align\pytorch_model.bin",
                CustomPath = Path.Combine(GlobalModelsRoot, "Wav2Vec2-Align"),
                FixGuideSteps = "1. Check internet connection to huggingface.co.\n2. Ensure target drive has 1.5 GB free space.\n3. Click 'Auto-Repair' to resume clean binary download."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 3,
                Id = "rembg_u2netp_2026",
                Title = "3. ⭐ [MANDATORY] Rembg u2netp ONNX (2026 Cutout & Subject Layering)",
                Category = "AI Model",
                IsMandatory = true,
                Description = "Ultra-fast background removal model for Vox cutouts, historical subjects, and parallax layers.",
                DirectUrl = "https://github.com/danielgatis/rembg/releases/download/v0.0.0/u2netp.onnx",
                stringPipPackages = "rembg onnxruntime pillow",
                VerifyRelativePath = @"Rembg-Cutout\u2netp.onnx",
                CustomPath = Path.Combine(GlobalModelsRoot, "Rembg-Cutout"),
                FixGuideSteps = "1. Downloads u2netp.onnx (4.5 MB) directly from GitHub releases.\n2. Installs rembg + onnxruntime in the shared Python runtime."
            });

            // ── NEW: Tier 1 — MediaPipe Image Segmenter (live preview, Apache-2.0) ──────
            Catalog.Add(new ModelComponentItem
            {
                Number = 3,
                Id = "mediapipe_cutout_2026",
                Title = "3a. ⚡ [FAST-PREVIEW] MediaPipe Image Segmenter (< 15 ms Live Cutout)",
                Category = "AI Model",
                IsMandatory = false,
                Description = "Ultra-fast portrait/object segmentation for live UI preview at 30-60 FPS. Apache-2.0 license. No GPU needed — runs entirely on CPU in real time.",
                DirectUrl = "",
                stringPipPackages = "mediapipe",
                VerifyRelativePath = @"MediaPipe-Cutout\mediapipe_check.ok",
                CustomPath = Path.Combine(GlobalModelsRoot, "MediaPipe-Cutout"),
                FixGuideSteps = "1. Installs mediapipe Python package via pip.\n2. Runs a quick segmentation self-test to verify model is functional.\n3. Writes mediapipe_check.ok on success."
            });

            // ── NEW: Tier 2a — MODNet Portrait Matting (video, Apache-2.0) ─────────────
            Catalog.Add(new ModelComponentItem
            {
                Number = 3,
                Id = "modnet_video_2026",
                Title = "3b. 🎬 [VIDEO] MODNet Portrait Matting (Smooth Video Cutout, Apache-2.0)",
                Category = "AI Model",
                IsMandatory = false,
                Description = "25 MB ONNX model for smooth portrait video background removal. DirectML-accelerated on Windows with RTX / AMD GPU. Apache-2.0 — safe for commercial use.",
                DirectUrl = "https://huggingface.co/TheEeeeLin/HivisionIDPhotos_matting/resolve/034769305faf641ad94edfac654aba13be06e816/modnet_photographic_portrait_matting.onnx",
                stringPipPackages = "onnxruntime pillow",
                VerifyRelativePath = @"MODNet-Video\modnet_photographic_portrait_matting.onnx",
                CustomPath = Path.Combine(GlobalModelsRoot, "MODNet-Video"),
                FixGuideSteps = "1. Downloads modnet_photographic_portrait_matting.onnx (~25 MB) from HuggingFace.\n2. Installs onnxruntime in the shared Python runtime.\n3. Tests DirectML acceleration if RAVIX detects a compatible GPU."
            });

            // ── NEW: Tier 2b — RobustVideoMatting FP16 (video, GPL-3.0 optional) ───────
            Catalog.Add(new ModelComponentItem
            {
                Number = 3,
                Id = "rvm_video_2026",
                Title = "3c. 🎬 [VIDEO-OPT] RobustVideoMatting MobileNetV3 FP16 (Zero-Flicker, GPL-3.0)",
                Category = "AI Model",
                IsMandatory = false,
                Description = "7.2 MB FP16 ONNX for temporal-consistent video matting — eliminates flicker between frames. Optional engine; GPL-3.0 license (not bundled in core RAVIX). DirectML on Windows.",
                DirectUrl = "https://github.com/PeterL1n/RobustVideoMatting/releases/download/v1.0.0/rvm_mobilenetv3_fp16.onnx",
                stringPipPackages = "",
                VerifyRelativePath = @"RVM-Video\rvm_mobilenetv3_fp16.onnx",
                CustomPath = Path.Combine(GlobalModelsRoot, "RVM-Video"),
                FixGuideSteps = "1. Downloads rvm_mobilenetv3_fp16.onnx (~7.2 MB) from HuggingFace.\n2. License: GPL-3.0 — this is an optional external engine, not embedded in RAVIX core.\n3. Enable DirectML acceleration by setting HYPERFRAMES_DML=1 environment variable."
            });

            // ── NEW: Tier 3 — BiRefNet_lite HD Photo Cutout (MIT) ────────────────────────
            Catalog.Add(new ModelComponentItem
            {
                Number = 3,
                Id = "birefnet_lite_2026",
                Title = "3d. 🖼️ [HD-PHOTO] BiRefNet_lite (Studio-Grade Photo Cutout, MIT)",
                Category = "AI Model",
                IsMandatory = false,
                Description = "90-100 MB FP16 ONNX for best-quality hair and fine-edge photo cutouts at 512×512. MIT License — safe for commercial use. CPU only; designed for single photos, not real-time video.",
                DirectUrl = "https://huggingface.co/onnx-community/BiRefNet_lite-ONNX/resolve/main/onnx/model.onnx",
                stringPipPackages = "onnxruntime pillow",
                VerifyRelativePath = @"BiRefNet-Lite\birefnet-lite.onnx",
                CustomPath = Path.Combine(GlobalModelsRoot, "BiRefNet-Lite"),
                FixGuideSteps = "1. Downloads birefnet-lite.onnx (~90-100 MB FP16) from HuggingFace.\n2. MIT License — fully commercial-safe.\n3. For still photos only; not for real-time or video processing."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 4,
                Id = "ffmpeg_engine",
                Title = "4. ⭐ [MANDATORY] FFmpeg + FFprobe Audio/Video Render & Elastic Sync Engine",
                Category = "Core Tool",
                IsMandatory = true,
                Description = "Required for WhisperX audio decoding (fixes libtorchcodec warning), elastic video stretch/trim, and SFX mixing.",
                DirectUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip",
                stringPipPackages = "",
                VerifyRelativePath = @"FFmpeg\ffmpeg.exe",
                CustomPath = Path.Combine(GlobalModelsRoot, "FFmpeg"),
                FixGuideSteps = "1. Verifies system PATH for ffmpeg.exe.\n2. Copies/links ffmpeg.exe & ffprobe.exe into WhisperX runtime Scripts folder so libtorchcodec never fails."
            });





            Catalog.Add(new ModelComponentItem
            {
                Number = 7,
                Id = "silero_vad_v5",
                Title = "7. [OPTIONAL] Silero VAD v5 (Voice Activity & Pacing Detector)",
                Category = "AI Model",
                IsMandatory = false,
                Description = "Detects exact speech pauses and breath gaps for tight documentary/facts pacing cuts.",
                DirectUrl = "https://raw.githubusercontent.com/snakers4/silero-vad/master/src/silero_vad/data/silero_vad.onnx",
                stringPipPackages = "",
                VerifyRelativePath = @"Silero-VAD\silero_vad.onnx",
                CustomPath = Path.Combine(GlobalModelsRoot, "Silero-VAD"),
                FixGuideSteps = "1. Downloads lightweight silero_vad.onnx (2 MB).\n2. Used for automatic silence trimming."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 10,
                Id = "earshot_engine",
                Title = "10. ⭐ [AUDIO AI] Leonxlnx Earshot (Perception, Sync & Audio Forge)",
                Category = "Audio AI",
                IsMandatory = true,
                Description = "Gives coding agents ears: audio waveform perception, cue sync verification, and procedural audio forge (whooshes, clicks, impacts).",
                DirectUrl = "https://github.com/Leonxlnx/earshot/archive/refs/heads/main.zip",
                stringPipPackages = "",
                VerifyRelativePath = @"Earshot\earshot\__init__.py",
                CustomPath = Path.Combine(GlobalModelsRoot, "Earshot"),
                FixGuideSteps = "1. Extracts earshot into RAVIX AI Models\\Earshot.\n2. Installs editable package in Python runtime.\n3. Enables MCP server and procedural forge."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 11,
                Id = "real_sfx_engine",
                Title = "11. ⭐ [AUDIO ENGINE] Real-SFX Motion Video Sound Designer",
                Category = "Audio Engine",
                IsMandatory = true,
                Description = "Motion video sound designer: extracts cues from HyperFrames and video frames, auto-places real sounds on exact beats, avoids doubling, and exports WAV stems.",
                DirectUrl = "managed",
                stringPipPackages = "",
                VerifyRelativePath = @"Real-SFX\library_index.json",
                CustomPath = Path.Combine(GlobalModelsRoot, "Real-SFX"),
                FixGuideSteps = "1. Uses Real-SFX engine inside RAVIX AI Models\\Real-SFX.\n2. Indexes Kenney CC0 and uisfx sounds.\n3. Click Repair to re-index."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 12,
                Id = "openverse_sound_library",
                Title = "12. ⭐ [AUDIO ASSETS] Openverse CC0 Sound Library & API",
                Category = "Audio Assets",
                IsMandatory = true,
                Description = "Access over 5,200,000 public domain and CC0 sound effects, foley, and ambiences (Freesound, Wikimedia, Jamendo) with zero-latency local caching.",
                DirectUrl = "https://api.openverse.org/v1/audio/stats/",
                stringPipPackages = "",
                VerifyRelativePath = @"Tools\openverse_client.py",
                CustomPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools"),
                FixGuideSteps = "1. Uses openverse_client.py in Tools folder.\n2. Verifies Openverse API connectivity.\n3. Click Repair to test connection."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 13,
                Id = "agent_desktop_engine",
                Title = "13. 🖥️ [COMPUTER USE] Vercel Agent Desktop (OS & UIA Native Automation)",
                Category = "Desktop Automation",
                IsMandatory = true,
                Description = "Reliable desktop computer use for AI agents via native Windows UI Automation (UIA) accessibility trees. Operates Premiere modals, CapCut, file dialogs, and native apps without mouse hijacking.",
                DirectUrl = "https://github.com/vercel-labs/agent-desktop",
                stringPipPackages = "",
                VerifyRelativePath = @"agent-desktop.cmd",
                CustomPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"),
                FixGuideSteps = "1. Installed globally via npm install -g agent-desktop.\n2. Uses native Windows UIA accessibility trees.\n3. Enables direct desktop app and modal automation."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 14,
                Id = "agent_browser_engine",
                Title = "14. 🌐 [AUTONOMOUS BROWSER] Vercel Agent Browser (CDP & Headless Web Scraping)",
                Category = "Web Automation",
                IsMandatory = true,
                Description = "Autonomous headless browser automation for web research, image/stock footage downloads, and web AI tools without touching your daily browser.",
                DirectUrl = "https://github.com/vercel-labs/agent-browser",
                stringPipPackages = "",
                VerifyRelativePath = @"agent-browser.cmd",
                CustomPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"),
                FixGuideSteps = "1. Installed globally via npm install -g agent-browser.\n2. Runs isolated Chrome instance in background.\n3. Enables autonomous media downloads & text scraping."
            });

            Catalog.Add(new ModelComponentItem
            {
                Number = 15,
                Id = "agent_skills_engine",
                Title = "15. ⚡ [SKILLS ECOSYSTEM] Vercel Agent Skills (Modular AI Capabilities & Package Manager)",
                Category = "Agent Skills",
                IsMandatory = true,
                Description = "Universal package manager and registry for AI agent skills. Install, update, and manage modular capabilities (SKILL.md) for Antigravity, Codex, and RAVIX.",
                DirectUrl = "https://github.com/vercel-labs/skills",
                stringPipPackages = "",
                VerifyRelativePath = @"skills.cmd",
                CustomPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"),
                FixGuideSteps = "1. Installed globally via npm install -g skills.\n2. Connects to skills.sh registry.\n3. Enables one-click installation of modular AI capabilities."
            });
            Catalog.Add(new ModelComponentItem
            {
                Number = 16,
                Id = "awesome_prompts_engine",
                Title = "16. 🎬 [PROMPT ENGINE] Awesome Image & Video Prompts (Hollywood & SOTA Multi-Model Library)",
                Category = "Prompt Engine",
                IsMandatory = true,
                Description = "Master prompt engineering & camera-motion recipes for Veo, Sora, Kling, Wan, Midjourney, and Flux. 100% copy-ready cinematography, lighting, and composition formulas.",
                DirectUrl = "https://github.com/ai-boost/awesome-image-video-prompts.git",
                VerifyRelativePath = @"awesome-image-video-prompts\README.md",
                CustomPath = Path.Combine(GlobalModelsRoot, "awesome-image-video-prompts"),
                FixGuideSteps = "Verified and live locally. Use Git pull or Repair / Reinstall to sync latest updates from GitHub."
            });


        }

        public static bool IsItemLive(ModelComponentItem item)
        {
            try
            {
                if (item.Id == "hyperframes_engine") return Convert.ToBoolean(RavixHyperFrames.Status()["ready"]);
                if (item.Id == "yt_dlp")
                {
                    string exe=Path.Combine(item.CustomPath,"yt-dlp.exe");
                    if(!File.Exists(exe)||new FileInfo(exe).Length<1000000)return false;
                    using(var process=new Process{StartInfo=new ProcessStartInfo(exe,"--version"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true}})
                    {process.Start();if(!process.WaitForExit(5000)){process.Kill();return false;}return process.ExitCode==0&&!String.IsNullOrWhiteSpace(process.StandardOutput.ReadToEnd());}
                }
                if (item.Id == "awesome_prompts_engine")
                {
                    string target = Path.Combine(item.CustomPath, "README.md");
                    return File.Exists(target) && (new FileInfo(target).Length > 50);
                }

                if (item.Id == "earshot_engine")
                {
                    string target = Path.Combine(item.CustomPath, @"earshot\__init__.py");
                    return File.Exists(target) && (new FileInfo(target).Length > 10);
                }
                if (item.Id == "real_sfx_engine")
                {
                    string target = Path.Combine(item.CustomPath, "library_index.json");
                    return File.Exists(target) && (new FileInfo(target).Length > 50);
                }
                                                if (item.Id == "agent_browser_engine")
                {
                    string npmGlobal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\agent-browser.cmd");
                    return File.Exists(npmGlobal) || IsCommandInPath("agent-browser.cmd");
                }
                if (item.Id == "awesome_prompts_engine")
                {
                    string target = Path.Combine(item.CustomPath, "README.md");
                    return File.Exists(target) && (new FileInfo(target).Length > 50);
                }
                if (item.Id == "agent_skills_engine")
                {
                    string npmGlobal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\skills.cmd");
                    return File.Exists(npmGlobal) || IsCommandInPath("skills.cmd");
                }

                if (item.Id == "agent_desktop_engine")
                {
                    string npmGlobal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\agent-desktop.cmd");
                    return File.Exists(npmGlobal) || IsCommandInPath("agent-desktop.cmd");
                }

                if (item.Id == "openverse_sound_library")
                {
                    string target = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Tools\openverse_client.py");
                    return File.Exists(target) && (new FileInfo(target).Length > 100);
                }
                if (item.Id == "ffmpeg_engine")
                {
                    string localFfmpeg = Path.Combine(item.CustomPath, "ffmpeg.exe");
                    if (File.Exists(localFfmpeg)) return true;
                    return IsCommandInPath("ffmpeg.exe");
                }
                
                if (item.Id == "earshot_engine")
                {
                    string target = Path.Combine(item.CustomPath, @"earshot\__init__.py");
                    return File.Exists(target) && (new FileInfo(target).Length > 10);
                }
                if (item.Id == "real_sfx_engine")
                {
                    string target = Path.Combine(item.CustomPath, "library_index.json");
                    return File.Exists(target) && (new FileInfo(target).Length > 50);
                }
                if (item.Id == "openverse_sound_library")
                {
                    string target = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Tools\openverse_client.py");
                    return File.Exists(target) && (new FileInfo(target).Length > 100);
                }
if (item.Id == "sfx_sound_engine")
                {
                    string sfxDir = Path.Combine(VoxDocRoot, @"skills\vox-doc-sound\sfx\Kenney_CC0");
                    return Directory.Exists(sfxDir);
                }
                if (item.Id == "mediapipe_cutout_2026")
                {
                    string target = Path.Combine(item.CustomPath, "mediapipe_check.ok");
                    return File.Exists(target);
                }
                if (item.Id == "modnet_video_2026")
                {
                    string target = Path.Combine(item.CustomPath, "modnet_photographic_portrait_matting.onnx");
                    return File.Exists(target) && (new FileInfo(target).Length > 1024 * 1024);
                }
                if (item.Id == "rvm_video_2026")
                {
                    string target = Path.Combine(item.CustomPath, "rvm_mobilenetv3_fp16.onnx");
                    return File.Exists(target) && (new FileInfo(target).Length > 1024 * 1024);
                }
                if (item.Id == "birefnet_lite_2026")
                {
                    string target = Path.Combine(item.CustomPath, "birefnet-lite.onnx");
                    return File.Exists(target) && (new FileInfo(target).Length > 1024 * 1024);
                }
                if (item.Id == "silero_vad_v5")
                {
                    string target = Path.Combine(item.CustomPath, "silero_vad.onnx");
                    return File.Exists(target) && (new FileInfo(target).Length > 1024 * 1024);
                }
                if (item.Id == "whisperx_fast_2026")
                {
                    string root = Path.Combine(GlobalModelsRoot, "WhisperX-Fast");
                    string venvPy = Path.Combine(root, @"runtime\Scripts\python.exe");
                    string asr = Path.Combine(root, @"models\faster-whisper-large-v3\model.bin");
                    string config = Path.Combine(root, @"models\faster-whisper-large-v3\config.json");
                    string tokenizer = Path.Combine(root, @"models\faster-whisper-large-v3\tokenizer.json");
                    string hindi = Path.Combine(root, @"models\hindi-align\pytorch_model.bin");
                    string english = Path.Combine(root, @"cache\wav2vec2_fairseq_large_lv60k_asr_ls960.pth");
                    return File.Exists(venvPy) && File.Exists(asr) && new FileInfo(asr).Length == 3087284237L
                        && File.Exists(config) && File.Exists(tokenizer) && (File.Exists(hindi) || File.Exists(Path.Combine(root, @"models\hindi-align\model.safetensors")))
                        && File.Exists(english) && new FileInfo(english).Length == 1262046195L;
                }
                string targetFile = Path.Combine(item.CustomPath, Path.GetFileName(item.VerifyRelativePath));
                return File.Exists(targetFile) && (new FileInfo(targetFile).Length > 1024);
            }
            catch { return false; }
        }

        private static bool IsCommandInPath(string exeName)
        {
            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] parts = pathEnv.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (!string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, exeName)))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static string FindSystemFfmpegPath()
        {
            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] parts = pathEnv.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (!string.IsNullOrEmpty(p))
                    {
                        string candidate = Path.Combine(p, "ffmpeg.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
            catch { }
            return null;
        }

        // Builds Tab 3: AI Models & Tools Manager (Global Path + Starred Batch Download + Chrome-Style Progress + Auto-Repair)
        public static void BuildAiModelsTabUI(Panel parent, Form ownerForm)
        {
            parent.Controls.Clear();
            parent.AutoScroll = true;

            // 1. TOP MASTER CONTROL BAR (Global Path + 1-Click Download All Mandatory *)
            Panel masterCard = new Panel();
            masterCard.Location = new Point(14, 10);
            masterCard.Size = new Size(Math.Max(870, parent.ClientSize.Width - 40), 118);
            masterCard.BackColor = Color.FromArgb(24, 30, 48);

            Label title = new Label();
            title.Text = "⭐ MASTER 2026 AI MODELS & TOOLS DOWNLOADER (ZERO-LAG DIRECT STREAM)";
            title.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(130, 230, 175);
            title.Location = new Point(14, 10);
            title.AutoSize = true;
            masterCard.Controls.Add(title);

            Label sub = new Label();
            sub.Text = "Items marked with ⭐ are MANDATORY for the 2026 Video Pipeline. Select one Global Folder Path below to download all starred items at once, or customize paths individually:";
            sub.Font = new Font("Segoe UI", 8.8F, FontStyle.Regular);
            sub.ForeColor = Color.LightGray;
            sub.Location = new Point(14, 34);
            sub.AutoSize = true;
            masterCard.Controls.Add(sub);

            TextBox globalPathBox = new TextBox();
            globalPathBox.Location = new Point(14, 64);
            globalPathBox.Size = new Size(430, 26);
            globalPathBox.BackColor = Color.FromArgb(14, 17, 26);
            globalPathBox.ForeColor = Color.White;
            globalPathBox.Text = GlobalModelsRoot;
            masterCard.Controls.Add(globalPathBox);

            Button browseGlobalBtn = MakeFlatButton("📁 Select Master Path...", new Point(452, 62), new Size(165, 30), Color.FromArgb(45, 54, 80));
            browseGlobalBtn.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = globalPathBox.Text;
                    if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        GlobalModelsRoot = fbd.SelectedPath;
                        globalPathBox.Text = GlobalModelsRoot;
                        for (int i = 0; i < Catalog.Count; i++)
                        {
                            if (Catalog[i].Id != "sfx_sound_engine" && Catalog[i].Id != "yt_dlp")
                            {
                                Catalog[i].CustomPath = Path.Combine(GlobalModelsRoot, Catalog[i].Id);
                                if (Catalog[i].PathBox != null) Catalog[i].PathBox.Text = Catalog[i].CustomPath;
                            }
                        }
                    }
                }
            };
            masterCard.Controls.Add(browseGlobalBtn);

            Button dlAllStarredBtn = MakeFlatButton("⭐ 1-Click Download All Mandatory (*)", new Point(626, 60), new Size(235, 34), Color.FromArgb(110, 72, 245));
            dlAllStarredBtn.Click += delegate(object s, EventArgs e)
            {
                if (_isBusy)
                {
                    MessageBox.Show("A download/repair task is currently in progress. Please wait for it to finish.", "Busy", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                ThreadPool.QueueUserWorkItem(delegate(object st)
                {
                    _isBusy = true;
                    try
                    {
                        for (int i = 0; i < Catalog.Count; i++)
                        {
                            if (Catalog[i].IsMandatory && !IsItemLive(Catalog[i]))
                            {
                                DownloadAndSetupSingleItemSync(Catalog[i], ownerForm, false);
                            }
                        }
                    }
                    finally { _isBusy = false; }
                });
            };
            masterCard.Controls.Add(dlAllStarredBtn);

            parent.Controls.Add(masterCard);

            // 2. INDIVIDUAL MODEL CARDS (1 to 7)
            int yOffset = 138;
            for (int i = 0; i < Catalog.Count; i++)
            {
                ModelComponentItem item = Catalog[i];
                bool live = IsItemLive(item);

                Panel card = new Panel();
                card.Location = new Point(14, yOffset);
                card.Size = new Size(Math.Max(870, parent.ClientSize.Width - 40), 126);
                card.BackColor = Color.FromArgb(22, 26, 39);

                Label nameLbl = new Label();
                nameLbl.Text = item.Title;
                nameLbl.Font = new Font("Segoe UI", 9.8F, FontStyle.Bold);
                nameLbl.ForeColor = item.IsMandatory ? Color.FromArgb(255, 215, 90) : Color.White;
                nameLbl.Location = new Point(14, 10);
                nameLbl.AutoSize = true;
                card.Controls.Add(nameLbl);

                Label badge = new Label();
                badge.Location = new Point(690, 10);
                badge.Size = new Size(170, 22);
                badge.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                badge.TextAlign = ContentAlignment.MiddleRight;
                badge.Text = live ? "🟢 LIVE (100% READY)" : "🔴 NOT READY / OFFLINE";
                badge.ForeColor = live ? Color.FromArgb(75, 235, 145) : Color.FromArgb(255, 95, 95);
                item.StatusBadge = badge;
                card.Controls.Add(badge);

                Label descLbl = new Label();
                descLbl.Text = item.Description;
                descLbl.Font = new Font("Segoe UI", 8.6F, FontStyle.Regular);
                descLbl.ForeColor = Color.FromArgb(180, 190, 215);
                descLbl.Location = new Point(14, 33);
                descLbl.AutoSize = true;
                card.Controls.Add(descLbl);

                TextBox pathBox = new TextBox();
                pathBox.Location = new Point(14, 58);
                pathBox.Size = new Size(365, 24);
                pathBox.BackColor = Color.FromArgb(14, 17, 26);
                pathBox.ForeColor = Color.White;
                pathBox.Text = item.CustomPath;
                if(item.Id=="yt_dlp")pathBox.ReadOnly=true;
                item.PathBox = pathBox;
                card.Controls.Add(pathBox);

                Button browseBtn = MakeFlatButton("📁 Path...", new Point(386, 56), new Size(86, 28), Color.FromArgb(40, 46, 68));
                if(item.Id=="yt_dlp")browseBtn.Enabled=false;
                browseBtn.Click += delegate(object s, EventArgs e)
                {
                    using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                    {
                        fbd.SelectedPath = item.PathBox.Text;
                        if (fbd.ShowDialog() == DialogResult.OK)
                        {
                            item.CustomPath = fbd.SelectedPath;
                            item.PathBox.Text = fbd.SelectedPath;
                        }
                    }
                };
                card.Controls.Add(browseBtn);

                Button dlBtn = MakeFlatButton(live ? "🔄 Re-Download" : "⬇ Download Now", new Point(480, 56), new Size(135, 28), Color.FromArgb(34, 139, 94));
                item.DownloadBtn = dlBtn;
                dlBtn.Click += delegate(object s, EventArgs e)
                {
                    if (_isBusy) return;
                    ThreadPool.QueueUserWorkItem(delegate(object st)
                    {
                        _isBusy = true;
                        try { DownloadAndSetupSingleItemSync(item, ownerForm, false); }
                        finally { _isBusy = false; }
                    });
                };
                card.Controls.Add(dlBtn);

                Button repairBtn = MakeFlatButton("🛠 Auto-Repair", new Point(622, 56), new Size(125, 28), Color.FromArgb(215, 115, 35));
                item.RepairBtn = repairBtn;
                repairBtn.Click += delegate(object s, EventArgs e)
                {
                    if (_isBusy) return;
                    ThreadPool.QueueUserWorkItem(delegate(object st)
                    {
                        _isBusy = true;
                        try { DownloadAndSetupSingleItemSync(item, ownerForm, true); }
                        finally { _isBusy = false; }
                    });
                };
                card.Controls.Add(repairBtn);

                Button guideBtn = MakeFlatButton("❓ Fix Steps", new Point(754, 56), new Size(105, 28), Color.FromArgb(55, 62, 88));
                guideBtn.Click += delegate(object s, EventArgs e)
                {
                    MessageBox.Show("Step-by-Step Diagnostic & Fix Guide for:\n" + item.Title + "\n\n" + item.FixGuideSteps, "Diagnostic & Fix Guide", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };
                card.Controls.Add(guideBtn);

                // Chrome-Style Progress Bar (Continuous 0-100%, NEVER Marquee!)
                ProgressBar pb = new ProgressBar();
                pb.Location = new Point(14, 92);
                pb.Size = new Size(458, 18);
                pb.Minimum = 0;
                pb.Maximum = 100;
                pb.Style = ProgressBarStyle.Continuous;
                pb.Value = live ? 100 : 0;
                item.ProgBar = pb;
                card.Controls.Add(pb);

                Label pctLbl = new Label();
                pctLbl.Location = new Point(482, 91);
                pctLbl.Size = new Size(375, 20);
                pctLbl.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
                pctLbl.ForeColor = live ? Color.FromArgb(75, 235, 145) : Color.LightGray;
                pctLbl.Text = live ? "100% • Installed & Verified Live" : "0% • Ready to download";
                item.PercentLabel = pctLbl;
                card.Controls.Add(pctLbl);

                parent.Controls.Add(card);
                yOffset += 134;
            }
        }

        // Builds Tab 4: LIVE SYSTEM MATRIX (Square Boxes Line-by-Line for Every Component, File, SFX, Model & Agent)
        public static void BuildLiveMatrixTabUI(Panel parent, Form ownerForm)
        {
            parent.Controls.Clear();
            parent.AutoScroll = true;

            int rowWidth = Math.Max(875, parent.ClientSize.Width - 36);

            // Top bar container so title and buttons NEVER overlap
            Panel topBar = new Panel();
            topBar.Location = new Point(14, 6);
            topBar.Size = new Size(rowWidth, 36);
            topBar.BackColor = Color.FromArgb(16, 20, 32);

            Label header = new Label();
            header.Text = "📊 LIVE SYSTEM MATRIX (MODELS, PREMIERE, SFX & SCRIPTS)";
            header.Font = new Font("Segoe UI", 9.8F, FontStyle.Bold);
            header.ForeColor = Color.FromArgb(135, 235, 180);
            header.Location = new Point(10, 8);
            header.Size = new Size(rowWidth - 460, 22);
            header.AutoSize = false;
            header.AutoEllipsis = true;
            topBar.Controls.Add(header);

            Button boostRamBtn = MakeFlatButton("🧹 Boost RAM", new Point(rowWidth - 440, 3), new Size(112, 30), Color.FromArgb(75, 45, 120));
            boostRamBtn.Click += delegate(object s, EventArgs e)
            {
                string message = VersionManager.CleanZombieProcessesAndBoostRam();
                MessageBox.Show(message, "RAVIX — RAM Booster", MessageBoxButtons.OK, MessageBoxIcon.Information);
                BuildLiveMatrixTabUI(parent, ownerForm);
            };
            topBar.Controls.Add(boostRamBtn);

            Button refreshBtn = MakeFlatButton("🔄 Refresh Matrix", new Point(rowWidth - 322, 3), new Size(142, 30), Color.FromArgb(34, 139, 94));
            refreshBtn.Click += delegate(object s, EventArgs e) { BuildLiveMatrixTabUI(parent, ownerForm); };
            topBar.Controls.Add(refreshBtn);

            Button resetAllBtn = MakeFlatButton("⚡ Reset Premiere Route", new Point(rowWidth - 174, 3), new Size(168, 30), Color.FromArgb(215, 110, 35));
            resetAllBtn.Click += delegate(object s, EventArgs e)
            {
                PremiereEngine.HardResetRouteAndQueue();
                BuildLiveMatrixTabUI(parent, ownerForm);
            };
            topBar.Controls.Add(resetAllBtn);

            parent.Controls.Add(topBar);

            // Collect every single component in the 2026 ecosystem
            List<string[]> rows = new List<string[]>();
            bool bridgeUp = HubServer.IsBridgeOnline();
            bool extUp;
            bool flowUp;
            string extensionVersion;
            ReadHubConnectionState(out extUp, out flowUp, out extensionVersion);
            bool cepOk = PremiereEngine.IsCepInstalled();
            bool routeOk = cepOk && string.IsNullOrEmpty(PremiereEngine.LastRouteError);

            rows.Add(new string[] { "AI AGENT BRIDGE", "Active AI Agents (" + HubServer.GetLiveAgentsDisplay() + ")", "true", "STDIO / Port 17841 Ready", "agent" });
            rows.Add(new string[] { "LOCAL HUB SERVER", "HTTP Payment-Gateway Server (127.0.0.1:17841)", bridgeUp ? "true" : "false", bridgeUp ? "0ms Long-Poll Active" : "Server Offline", "hub" });
            rows.Add(new string[] { "RAVIX FLOW", "RAVIX Flow v" + extensionVersion, extUp ? "true" : "false", extUp ? "Expand Chat Sync Ready" : "Reload Extension", "ext" });
            rows.Add(new string[] { "GOOGLE FLOW TAB", "Google Flow Studio Tab", flowUp ? "true" : "false", flowUp ? "Tab Open & Ready" : "Open flow.google.com", "flow" });
            rows.Add(new string[] { "PREMIERE COMPOSER", "Flow Premiere Composer .EXE + CEP Plugin (v24.4.1)", cepOk ? "true" : "false", cepOk ? "Installed & Ready (Standby)" : "Click Fix to Install", "premiere_install" });
            rows.Add(new string[] { "PREMIERE ROUTE", "Port 17841 <-> Premiere 24.4.1 Live Queue", routeOk ? "true" : "false", routeOk ? "Ready (On-Demand Mode)" : PremiereEngine.LastRouteError, "premiere_route" });
            rows.Add(new string[] { "SELF-HEAL ENGINE", "Backup + Circuit Breaker (" + SelfHealingEngine.TotalBugsSelfHealed.ToString() + " verified repairs)", "true", SelfHealingEngine.LastSelfHealSummary, "self_heal" });
            bool versionSynced = !extUp || VersionManager.IsExtensionVersionSynced(extensionVersion);
            rows.Add(new string[] { "SUITE VERSION", "RAVIX v" + VersionManager.CurrentVersion + " (App + Ext + Premiere)", versionSynced ? "true" : "false", (versionSynced ? "Synced" : "Extension reload pending") + " • Built " + VersionManager.LastBuildTimestamp, "version_sync" });

            for (int i = 0; i < Catalog.Count; i++)
            {
                bool ok = IsItemLive(Catalog[i]);
                rows.Add(new string[] { Catalog[i].Category.ToUpperInvariant(), Catalog[i].Title, ok ? "true" : "false", ok ? "100% Verified Ready" : "Missing / Needs Repair", "model_" + i.ToString() });
            }

            string[] scripts = { @"visual\align.py", @"visual\cutout.py", @"visual\elements.py", @"visual\render.py", @"visual\premiere_bridge.py", @"audio\mix.py" };
            foreach(string script in scripts) { string full=Path.Combine(VoxDocRoot,script); bool exists=File.Exists(full); rows.Add(new string[] { "PIPELINE ASSET", script, exists ? "true" : "false", exists ? "Ready in VideoTools" : "Path Missing", "asset" }); }

            int y = 48;
            int btnAreaWidth = 152;
            int statusColX = 475;
            int statusColW = Math.Max(220, rowWidth - statusColX - btnAreaWidth - 10);
            for (int i = 0; i < rows.Count; i++)
            {
                string[] r = rows[i];
                bool isOk = (r[2] == "true");
                string actionTag = r[4];

                Panel rowBox = new Panel();
                rowBox.Location = new Point(14, y);
                rowBox.Size = new Size(rowWidth, 38);
                rowBox.BackColor = isOk ? Color.FromArgb(20, 33, 30) : Color.FromArgb(48, 22, 28);
                rowBox.Tag = actionTag;

                // Square Status Indicator Box on Left
                Panel sq = new Panel();
                sq.Location = new Point(8, 8);
                sq.Size = new Size(22, 22);
                sq.BackColor = isOk ? Color.FromArgb(40, 210, 115) : Color.FromArgb(235, 65, 65);
                sq.Tag = "matrix_indicator";
                rowBox.Controls.Add(sq);

                Label catLbl = new Label();
                catLbl.Text = "[" + r[0] + "]";
                catLbl.Font = new Font("Consolas", 8.5F, FontStyle.Bold);
                catLbl.ForeColor = Color.FromArgb(165, 180, 215);
                catLbl.Location = new Point(36, 10);
                catLbl.Size = new Size(140, 20);
                catLbl.AutoEllipsis = true;
                rowBox.Controls.Add(catLbl);

                Label itemLbl = new Label();
                itemLbl.Text = r[1];
                itemLbl.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
                itemLbl.ForeColor = Color.White;
                itemLbl.Location = new Point(180, 9);
                itemLbl.Size = new Size(290, 20);
                itemLbl.AutoEllipsis = true;
                rowBox.Controls.Add(itemLbl);

                Label stateLbl = new Label();
                stateLbl.Text = isOk ? ("🟢 LIVE • " + r[3]) : ("🔴 ISSUE • " + r[3]);
                stateLbl.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                stateLbl.ForeColor = isOk ? Color.FromArgb(85, 240, 155) : Color.FromArgb(255, 115, 115);
                stateLbl.Location = new Point(statusColX, 10);
                stateLbl.Size = new Size(statusColW, 20);
                stateLbl.AutoEllipsis = true;
                stateLbl.Tag = "matrix_status";
                rowBox.Controls.Add(stateLbl);

                Button fixBtn = MakeFlatButton("🛠 Fix", new Point(rowWidth - 146, 5), new Size(76, 28), isOk ? Color.FromArgb(38, 48, 68) : Color.FromArgb(215, 95, 35));
                bool connectionRow = actionTag == "hub" || actionTag == "ext" || actionTag == "flow";
                if (connectionRow) fixBtn.Text = "Check";
                fixBtn.Tag = "matrix_fix";
                fixBtn.Click += delegate(object s, EventArgs e)
                {
                    if (connectionRow)
                    {
                        RefreshLiveMatrixTabUI(parent);
                        string checkMessage;
                        if (actionTag == "hub")
                            checkMessage = HubServer.IsBridgeOnline() ? "Local hub is responding on 127.0.0.1:17841." : "Local hub is not responding on 127.0.0.1:17841.";
                        else if (actionTag == "ext")
                        {
                            bool currentExt, currentFlow;
                            string currentVersion;
                            ReadHubConnectionState(out currentExt, out currentFlow, out currentVersion);
                            checkMessage = currentExt
                                ? "RAVIX Flow heartbeat is live."
                                : "Extension heartbeat is missing. Reload the browser extension.";
                        }
                        else
                        {
                            bool currentExt, currentFlow;
                            string currentVersion;
                            ReadHubConnectionState(out currentExt, out currentFlow, out currentVersion);
                            checkMessage = currentFlow ? "Google Flow tab is reported open by the extension." : "No Google Flow tab is reported open by the extension.";
                        }
                        MessageBox.Show(checkMessage, "Connection check", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else if (actionTag == "premiere_install" || actionTag == "premiere_route")
                    {
                        PremiereEngine.AutoRepairOrReinstall();
                        BuildLiveMatrixTabUI(parent, ownerForm);
                    }
                    else if (actionTag == "version_sync")
                    {
                        VersionManager.SyncVersionAcrossAllManifests(VersionManager.CurrentVersion);
                        BuildLiveMatrixTabUI(parent, ownerForm);
                    }
                    else if (actionTag == "self_heal")
                    {
                        SelfHealingEngine.ResetCircuitBreaker();
                        BuildLiveMatrixTabUI(parent, ownerForm);
                    }
                    else if (actionTag.StartsWith("model_"))
                    {
                        int mIdx = int.Parse(actionTag.Substring(6));
                        ModelComponentItem mItem = Catalog[mIdx];
                        ThreadPool.QueueUserWorkItem(delegate(object st) { DownloadAndSetupSingleItemSync(mItem, ownerForm, true); });
                    }
                    else
                    {
                        PremiereEngine.HardResetRouteAndQueue();
                        BuildLiveMatrixTabUI(parent, ownerForm);
                    }
                };
                rowBox.Controls.Add(fixBtn);

                Button rstBtn = MakeFlatButton(connectionRow ? "Refresh" : "🔄 Reset", new Point(rowWidth - 66, 5), new Size(60, 28), Color.FromArgb(55, 62, 88));
                rstBtn.Click += delegate(object s, EventArgs e)
                {
                    if (connectionRow) { RefreshLiveMatrixTabUI(parent); return; }
                    if (actionTag == "version_sync") VersionManager.SyncVersionAcrossAllManifests(VersionManager.CurrentVersion);
                    else if (actionTag == "self_heal") SelfHealingEngine.ResetCircuitBreaker();
                    else PremiereEngine.HardResetRouteAndQueue();
                    BuildLiveMatrixTabUI(parent, ownerForm);
                };
                rowBox.Controls.Add(rstBtn);

                parent.Controls.Add(rowBox);
                y += 42;
            }

            Panel healBanner = SelfHealingEngine.BuildSelfHealBannerCard(rowWidth, ownerForm, delegate { BuildLiveMatrixTabUI(parent, ownerForm); });
            healBanner.Location = new Point(14, y + 8);
            parent.Controls.Add(healBanner);
        }

        // Keep connection rows in step with the live dashboard without rebuilding model cards.
        public static void RefreshLiveMatrixTabUI(Panel parent)
        {
            if (parent == null || parent.IsDisposed) return;
            bool extensionLive;
            bool flowLive;
            string extensionVersion;
            ReadHubConnectionState(out extensionLive, out flowLive, out extensionVersion);
            bool hubLive = HubServer.IsBridgeOnline();
            foreach (Control control in parent.Controls)
            {
                Panel row = control as Panel;
                if (row == null) continue;
                string tag = row.Tag as string;
                if (tag != "hub" && tag != "ext" && tag != "flow") continue;
                bool live = tag == "hub" ? hubLive : (tag == "ext" ? extensionLive : flowLive);
                string detail = tag == "hub" ? (live ? "0ms Long-Poll Active" : "Server Offline")
                    : (tag == "ext" ? (live ? "Expand Chat Sync Ready" : "Reload Extension")
                    : (live ? "Tab Open & Ready" : "Open flow.google.com"));
                row.BackColor = live ? Color.FromArgb(20, 33, 30) : Color.FromArgb(48, 22, 28);
                foreach (Control child in row.Controls)
                {
                    string childTag = child.Tag as string;
                    if (childTag == "matrix_indicator")
                        child.BackColor = live ? Color.FromArgb(40, 210, 115) : Color.FromArgb(235, 65, 65);
                    else if (childTag == "matrix_status")
                    {
                        child.Text = live ? ("🟢 LIVE • " + detail) : ("🔴 ISSUE • " + detail);
                        child.ForeColor = live ? Color.FromArgb(85, 240, 155) : Color.FromArgb(255, 115, 115);
                    }
                    else if (childTag == "matrix_fix")
                        child.BackColor = live ? Color.FromArgb(38, 48, 68) : Color.FromArgb(215, 95, 35);
                }
            }
        }

        private static void ReadHubConnectionState(out bool extensionLive, out bool flowLive, out string extensionVersion)
        {
            extensionLive = false;
            flowLive = false;
            extensionVersion = VersionManager.CurrentVersion;
            try
            {
                string raw = HubServer.HttpGet(HubServer.BaseUrl + "/status");
                Dictionary<string, object> status = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
                if (status == null || !status.ContainsKey("ok") || !Convert.ToBoolean(status["ok"])) return;
                extensionLive = status.ContainsKey("extensionConnected") && Convert.ToBoolean(status["extensionConnected"]);
                flowLive = extensionLive && status.ContainsKey("flowTab") && Convert.ToBoolean(status["flowTab"]);
                if (status.ContainsKey("extensionVersion") && status["extensionVersion"] != null)
                    extensionVersion = Convert.ToString(status["extensionVersion"]);
            }
            catch { }
        }

        // Core Chrome-Style Downloader + Auto-Unlock + Auto-Repair / Reinstall Engine
        private static void DownloadAndSetupSingleItemSync(ModelComponentItem item, Form ownerForm, bool isRepair)
        {
            try
            {
                UpdateItemUI(ownerForm, item, 0, isRepair ? "Auto-Repairing: preparing files..." : "Preparing folder and checking locks...", Color.Gold, false);

                string targetDir = item.CustomPath;
                if (item.PathBox != null && !string.IsNullOrEmpty(item.PathBox.Text))
                    targetDir = item.PathBox.Text.Trim();

                // Fallback to C:\ if R:\ or another drive is inaccessible
                try
                {
                    Directory.CreateDirectory(targetDir);
                }
                catch
                {
                    targetDir = Path.Combine(GlobalModelsRoot, item.Id);
                    Directory.CreateDirectory(targetDir);
                    item.CustomPath = targetDir;
                }

                // WhisperX uses its dedicated setup, which installs and validates all three models.
                // Do not kill unrelated Python processes or download a lone model.bin into the root.
                if (item.Id == "whisperx_fast_2026")
                {
                    string setup = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model_setup.py");
                    string python = FindPythonExe();
                    if (string.IsNullOrEmpty(python) || !File.Exists(setup)) throw new IOException("Python or model_setup.py is missing.");
                    item.DashboardMeasured = false;
                    UpdateItemUI(ownerForm, item, 0, "Installing Whisper large-v3 and Hindi / English aligners...", Color.Gold, false);
                    RunProcessCapture(python, "\"" + setup + "\" --mode fast --target \"" + GlobalModelsRoot + "\"", AppDomain.CurrentDomain.BaseDirectory);
                    if (!IsItemLive(item)) throw new IOException("Whisper large-v3 or an alignment model is missing or incomplete. Check the setup log.");
                    UpdateItemUI(ownerForm, item, 100, "Installed: large-v3 and Hindi / English aligners", Color.FromArgb(75, 235, 145), true);
                    return;
                }

                // Step 1: Kill any locked python process inside runtime so [WinError 5] Access Denied NEVER happens
                if(item.Id!="yt_dlp")KillLockedRuntimePython(GlobalModelsRoot);

                                if (item.Id == "awesome_prompts_engine")
                {
                    item.DashboardMeasured = false;
                    UpdateItemUI(ownerForm, item, 0, "Indexing " + item.Title + "...", Color.Gold, false);
                    string indexScript = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "prompt_engine.py");
                    if (File.Exists(indexScript))
                    {
                        RunProcessCapture(FindPythonExe(), "\"" + indexScript + "\" --index", AppDomain.CurrentDomain.BaseDirectory);
                    }
                    if (!IsItemLive(item)) throw new IOException("Setup could not be verified for " + item.Title);
                    UpdateItemUI(ownerForm, item, 100, "100% • 🟢 LIVE & VERIFIED READY", Color.FromArgb(75, 235, 145), true);
                    return;
                }

                if (item.Id == "earshot_engine" || item.Id == "real_sfx_engine" || item.Id == "openverse_sound_library")
                {
                    item.DashboardMeasured = false;
                    UpdateItemUI(ownerForm, item, 0, "Setting up and verifying " + item.Title + "...", Color.Gold, false);
                    string updScript = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "model_updates.py");
                    RunProcessCapture(FindPythonExe(), "\"" + updScript + "\" " + item.Id + " --install", AppDomain.CurrentDomain.BaseDirectory);
                    if (!IsItemLive(item)) throw new IOException("Setup could not be verified for " + item.Title);
                    UpdateItemUI(ownerForm, item, 100, "100% • 🟢 LIVE & VERIFIED READY", Color.FromArgb(75, 235, 145), true);
                    return;
                }

                if(item.Id=="yt_dlp")
                {
                    string final=Path.Combine(targetDir,"yt-dlp.exe"),staged=final+".download";
                    try
                    {
                        DownloadFileWithExactPercentage(item.DirectUrl,staged,item,ownerForm);
                        using(var client=new WebClient())
                        {
                            string sums=client.DownloadString("https://github.com/yt-dlp/yt-dlp/releases/latest/download/SHA2-256SUMS");
                            var match=System.Text.RegularExpressions.Regex.Match(sums,@"(?im)^([a-f0-9]{64})\s+\*?yt-dlp\.exe\s*$");
                            if(!match.Success)throw new IOException("Official yt-dlp checksum unavailable; downloaded file was not installed.");
                            using(var stream=File.OpenRead(staged))using(var sha=System.Security.Cryptography.SHA256.Create())
                            {string actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");if(!actual.Equals(match.Groups[1].Value,StringComparison.OrdinalIgnoreCase))throw new IOException("yt-dlp SHA-256 checksum mismatch.");}
                        }
                        if(File.Exists(final))File.Replace(staged,final,null);else File.Move(staged,final);
                        if(!IsItemLive(item))throw new IOException("yt-dlp did not start after install.");
                        UpdateItemUI(ownerForm,item,100,"100% • SHA-256 verified and executable live",Color.FromArgb(75,235,145),true);
                        return;
                    }
                    finally{try{if(File.Exists(staged))File.Delete(staged);}catch{}}
                }

                // Step 2: Handle FFmpeg special linking (fixes libtorchcodec warning)
                if (item.Id == "ffmpeg_engine")
                {
                    string sysFfmpeg = FindSystemFfmpegPath();
                    string destFfmpeg = Path.Combine(targetDir, "ffmpeg.exe");
                    if (!string.IsNullOrEmpty(sysFfmpeg) && File.Exists(sysFfmpeg))
                    {
                        File.Copy(sysFfmpeg, destFfmpeg, true);
                        string runtimeScripts = Path.Combine(GlobalModelsRoot, @"WhisperX-Fast\runtime\Scripts");
                        if (Directory.Exists(runtimeScripts))
                            File.Copy(sysFfmpeg, Path.Combine(runtimeScripts, "ffmpeg.exe"), true);
                        UpdateItemUI(ownerForm, item, 100, "100% • Linked System FFmpeg (libtorchcodec Fixed!)", Color.FromArgb(75, 235, 145), true);
                        return;
                    }
                }

                // Step 3: Direct Binary File Download with Chrome-Style Percentage, MB/MB, and Speed
                if (!string.IsNullOrEmpty(item.DirectUrl))
                {
                    string fileName = Path.GetFileName(new Uri(item.DirectUrl).LocalPath);
                    if (string.IsNullOrEmpty(fileName)) fileName = "model.bin";
                    string destFile = Path.Combine(targetDir, fileName);

                    if (isRepair && File.Exists(destFile))
                    {
                        try { File.Delete(destFile); } catch { }
                    }

                    DownloadFileWithExactPercentage(item.DirectUrl, destFile, item, ownerForm);
                    if (item.Id == "ffmpeg_engine")
                    {
                        item.DashboardMeasured = false;
                        UpdateItemUI(ownerForm, item, 0, "Download finished. Installing FFmpeg and FFprobe…", Color.Gold, false);
                        using (FileStream zipStream = File.OpenRead(destFile))
                        using (ZipArchive archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                string name = Path.GetFileName(entry.FullName).ToLowerInvariant();
                                if (name != "ffmpeg.exe" && name != "ffprobe.exe") continue;
                                string output = Path.Combine(targetDir, name);
                                using (Stream source = entry.Open())
                                using (FileStream target = new FileStream(output, FileMode.Create, FileAccess.Write)) source.CopyTo(target);
                            }
                        }
                        if (!File.Exists(Path.Combine(targetDir, "ffmpeg.exe"))) throw new IOException("Downloaded FFmpeg archive does not contain ffmpeg.exe.");
                    }
                }

                // Step 4: If Python packages are required, install with HF_HUB_DISABLE_SYMLINKS_WARNING=1 and --prefer-binary
                if (!string.IsNullOrEmpty(item.stringPipPackages))
                {
                    item.DashboardMeasured = false;
                    UpdateItemUI(ownerForm, item, 0, "Configuring Python environment and packages...", Color.Gold, false);
                    RunSafePythonSetup(targetDir, item.stringPipPackages, item, ownerForm, isRepair);
                }

                // Step 5: Link FFmpeg into WhisperX runtime if available
                string ff = FindSystemFfmpegPath();
                string wxScripts = Path.Combine(GlobalModelsRoot, @"WhisperX-Fast\runtime\Scripts");
                if (!string.IsNullOrEmpty(ff) && Directory.Exists(wxScripts))
                {
                    try { File.Copy(ff, Path.Combine(wxScripts, "ffmpeg.exe"), true); } catch { }
                }

                bool finalOk = IsItemLive(item);
                if (finalOk)
                {
                    UpdateItemUI(ownerForm, item, 100, "100% • 🟢 LIVE & VERIFIED READY", Color.FromArgb(75, 235, 145), true);
                }
                else
                {
                    throw new Exception("Verification check failed after setup for " + item.Title);
                }
            }
            catch (Exception ex)
            {
                UpdateItemUI(ownerForm, item, 0, "🔴 FAILED: " + ex.Message, Color.FromArgb(255, 95, 95), false);
                if (ownerForm != null && !ownerForm.IsDisposed)
                {
                    ownerForm.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(
                            "❌ Download / Setup Error in:\n" + item.Title + "\n\n" +
                            "Exact Reason:\n" + ex.Message + "\n\n" +
                            "How to Fix / Auto-Repair:\n" + item.FixGuideSteps + "\n\n" +
                            "Tip: Click the '🛠 Auto-Repair' button on this card to automatically unlock and reinstall.",
                            "RAVIX — Model Setup Diagnostic Alert",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    });
                }
            }
        }

        private static void DownloadFileWithExactPercentage(string url, string destinationPath, ModelComponentItem item, Form ownerForm)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "RAVIX/3.5";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream netStream = resp.GetResponseStream())
            using (FileStream fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long totalBytes = resp.ContentLength;
                byte[] buffer = new byte[65536];
                long receivedBytes = 0;
                int bytesRead;
                Stopwatch sw = Stopwatch.StartNew();
                long lastUiUpdateMs = 0;

                while ((bytesRead = netStream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    fileStream.Write(buffer, 0, bytesRead);
                    receivedBytes += bytesRead;

                    if (sw.ElapsedMilliseconds - lastUiUpdateMs >= 180 || receivedBytes == totalBytes)
                    {
                        lastUiUpdateMs = sw.ElapsedMilliseconds;
                        double elapsedSec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
                        double speedMbps = (receivedBytes / 1048576.0) / elapsedSec;
                        double recMb = receivedBytes / 1048576.0;

                int pct = 0;
                        string statusText;
                        if (totalBytes > 0)
                        {
                            double totMb = totalBytes / 1048576.0;
                            pct = (int)Math.Min(99.0, Math.Floor(receivedBytes * 100.0 / totalBytes));
                            statusText = string.Format("{0}% ({1:0.0} MB / {2:0.0} MB, {3:0.0} MB left) • {4:0.00} MB/s", pct, recMb, totMb, Math.Max(0, totMb - recMb), speedMbps);
                        }
                        else
                        {
                            statusText = string.Format("Downloading: {0:0.0} MB • {1:0.00} MB/s", recMb, speedMbps);
                        }
                        item.DashboardReceivedBytes = receivedBytes;
                        item.DashboardTotalBytes = totalBytes > 0 ? totalBytes : 0;
                        item.DashboardMeasured = totalBytes > 0;
                        UpdateItemUI(ownerForm, item, pct, statusText, Color.FromArgb(110, 200, 255), false);
                    }
                }
            }
        }

        private static void RunSafePythonSetup(string targetDir, string packages, ModelComponentItem item, Form ownerForm, bool forceReinstall)
        {
            string pyExe = FindPythonExe();
            if (string.IsNullOrEmpty(pyExe))
                throw new Exception("Python 3.10+ was not found on this PC. Please install Python or check PATH.");

            string venvDir = Path.Combine(targetDir, "runtime");
            string venvPy = Path.Combine(venvDir, @"Scripts\python.exe");

            if (!File.Exists(venvPy))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(venvDir));
                RunProcessCapture(pyExe, "-m venv \"" + venvDir + "\"", targetDir);
            }

            string extraFlags = forceReinstall ? "--upgrade --force-reinstall --prefer-binary" : "--prefer-binary";
            string pipCmd = "-m pip install --disable-pip-version-check " + extraFlags + " " + packages;
            RunProcessCapture(venvPy, pipCmd, targetDir);
        }

        private static void RunProcessCapture(string exe, string args, string workDir)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = exe;
            psi.Arguments = args;
            psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.EnvironmentVariables["HF_HUB_DISABLE_SYMLINKS_WARNING"] = "1";

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0 && stderr.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    throw new Exception(stderr.Trim());
                }
            }
        }

        private static void KillLockedRuntimePython(string rootDir)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("python");
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].Kill(); } catch { }
                }
            }
            catch { }
        }

        private static string FindPythonExe()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates = new string[] {
                Path.Combine(localApp, @"Programs\Python\Python313\python.exe"),
                Path.Combine(localApp, @"Programs\Python\Python312\python.exe"),
                Path.Combine(localApp, @"Programs\Python\Python311\python.exe"),
                Path.Combine(localApp, @"Programs\Python\Python310\python.exe")
            };
            for (int i = 0; i < candidates.Length; i++)
                if (File.Exists(candidates[i])) return candidates[i];
            return "python.exe";
        }

        private static void UpdateItemUI(Form ownerForm, ModelComponentItem item, int pct, string text, Color textColor, bool isLive)
        {
            item.DashboardPercent = Math.Max(0, Math.Min(100, pct));
            item.DashboardStatus = text;
            if (ownerForm == null || ownerForm.IsDisposed) return;
            try
            {
                ownerForm.BeginInvoke((MethodInvoker)delegate
                {
                    if (item.ProgBar != null && !item.ProgBar.IsDisposed)
                    {
                        bool waiting = !isLive && !item.DashboardMeasured && text.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) < 0;
                        item.ProgBar.Style = waiting ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                        if (!waiting) item.ProgBar.Value = Math.Max(0, Math.Min(100, pct));
                    }
                    if (item.PercentLabel != null && !item.PercentLabel.IsDisposed)
                    {
                        item.PercentLabel.Text = text;
                        item.PercentLabel.ForeColor = textColor;
                    }
                    if (item.StatusBadge != null && !item.StatusBadge.IsDisposed)
                    {
                        item.StatusBadge.Text = isLive ? "🟢 LIVE (100% READY)" : (pct > 0 && pct < 100 ? "⏳ IN PROGRESS..." : "🔴 NEEDS REPAIR");
                        item.StatusBadge.ForeColor = isLive ? Color.FromArgb(75, 235, 145) : (pct > 0 && pct < 100 ? Color.Gold : Color.FromArgb(255, 95, 95));
                    }
                });
            }
            catch { }
        }

        private static Button MakeFlatButton(string text, Point loc, Size sz, Color bg)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }
}
